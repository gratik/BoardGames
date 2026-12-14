using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Online rooms: two seats plus any number of spectators. Each room owns a game engine (in its
/// own DI scope) that every circuit in it subscribes to, so each move is pushed to all browsers
/// over their Blazor SignalR connections. Registered as a singleton.
/// </summary>
/// <remarks>
/// A player is identified by a client id that the browser keeps in localStorage, and each page
/// load (circuit) gets its own connection id. When a player's circuit goes away their seat is
/// held for <see cref="ReconnectGrace"/>, so a refresh or a dropped connection can rejoin the game.
/// </remarks>
public sealed class OnlineRoomService
{
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // no I/O/0/1
    private readonly IServiceScopeFactory _scopes;
    private readonly ConcurrentDictionary<string, OnlineRoom> _rooms = new(StringComparer.OrdinalIgnoreCase);

    public OnlineRoomService(IServiceScopeFactory scopes) => _scopes = scopes;

    /// <summary>How long a dropped player's seat is kept for them.</summary>
    public TimeSpan ReconnectGrace { get; init; } = TimeSpan.FromMinutes(2);

    /// <summary>Creates a room, seats the host as X and starts the chosen game.</summary>
    public async Task<OnlineRoom> CreateAsync(string clientId, string hostName, GameType game, BoardConfiguration config, string? connection = null)
    {
        string code;
        do code = string.Concat(Enumerable.Range(0, 5).Select(_ => CodeAlphabet[Random.Shared.Next(CodeAlphabet.Length)]));
        while (_rooms.ContainsKey(code));

        var scope = _scopes.CreateScope();
        var room = new OnlineRoom(code, scope, scope.ServiceProvider.GetRequiredService<IGameEngine>());
        room.Seat(Player.X, clientId, hostName, connection ?? clientId);
        _rooms[code] = room;
        await room.RestartAsync(game, config);
        return room;
    }

    /// <summary>
    /// Enters a room by code: back into your own seat if you hold one, else the free seat, else as a
    /// spectator. Returns null only for an unknown code.
    /// </summary>
    public OnlineRoom? Join(string code, string clientId, string name, string? connection = null)
    {
        if (!_rooms.TryGetValue(code.Trim(), out var room)) return null;
        connection ??= clientId;
        if (room.SeatOf(clientId) != Player.None)
        {
            room.Return(clientId, connection);
            return room;
        }
        var seat = room.FreeSeat();
        if (seat != Player.None) room.Seat(seat, clientId, name, connection);
        else room.AddSpectator(connection);
        return room;
    }

    /// <summary>Back into a room you hold a seat in (after a refresh); null if the seat is gone.</summary>
    public OnlineRoom? Rejoin(string code, string clientId, string connection)
    {
        if (!_rooms.TryGetValue(code.Trim(), out var room) || room.SeatOf(clientId) == Player.None) return null;
        room.Return(clientId, connection);
        return room;
    }

    /// <summary>
    /// The same page's connection came back (Blazor reconnected): back into the held seat, or back
    /// to watching. Returns false if the seat was given up meanwhile.
    /// </summary>
    public bool Resume(OnlineRoom room, string clientId, string connection, Player seat)
    {
        if (seat == Player.None)
        {
            room.AddSpectator(connection);
            return true;
        }
        if (room.SeatOf(clientId) != seat) return false;
        room.Return(clientId, connection);
        return true;
    }

    /// <summary>Leaves on purpose: the seat (or spectator place) is freed now; an empty room closes.</summary>
    public void Leave(OnlineRoom room, string clientId, string? connection = null)
    {
        room.RemoveSpectator(connection ?? clientId);
        room.Unseat(clientId);
        CloseIfEmpty(room);
    }

    /// <summary>
    /// The connection went away without leaving (tab closed, network lost): the seat is held for
    /// <see cref="ReconnectGrace"/>, then freed if its owner hasn't come back.
    /// </summary>
    public void Disconnect(OnlineRoom room, string clientId, string connection)
    {
        room.RemoveSpectator(connection);
        if (!room.MarkAway(clientId, connection))
        {
            CloseIfEmpty(room);
            return;
        }
        _ = ExpireAsync(room, clientId);
    }

    private async Task ExpireAsync(OnlineRoom room, string clientId)
    {
        await Task.Delay(ReconnectGrace);
        if (room.IsAwayClient(clientId))
        {
            room.Unseat(clientId);
            CloseIfEmpty(room);
        }
    }

    private void CloseIfEmpty(OnlineRoom room)
    {
        if (room.IsEmpty && _rooms.TryRemove(room.Code, out _))
            room.Dispose();
    }

    public int RoomCount => _rooms.Count;
}

/// <summary>A short-lived emoji sent to everyone in a room.</summary>
public sealed record RoomReaction(long Id, Player From, string Name, string Emoji);

/// <summary>One online game: two seats, spectators, a shared engine and a lock so moves apply one at a time.</summary>
public sealed class OnlineRoom : IDisposable
{
    /// <summary>The reactions players and spectators can send.</summary>
    public static readonly IReadOnlyList<string> ReactionEmoji = ["👍", "👏", "😮", "😂", "🔥", "🤝"];

    private static readonly TimeSpan ReactionCooldown = TimeSpan.FromMilliseconds(700);

    private sealed class SeatState
    {
        public string? Client;
        public string? Connection;
        public DateTime? AwaySince;
    }

    private readonly IServiceScope _scope;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly object _seatLock = new();
    private readonly SeatState _x = new(), _o = new();
    private readonly HashSet<string> _spectators = [];
    private readonly Dictionary<string, DateTime> _lastReaction = [];
    private long _reactionId;

    internal OnlineRoom(string code, IServiceScope scope, IGameEngine engine)
    {
        Code = code;
        _scope = scope;
        Engine = engine;
    }

    public string Code { get; }
    public IGameEngine Engine { get; }
    public string XName { get; private set; } = "Host";
    public string OName { get; private set; } = "Guest";
    public bool IsFull { get { lock (_seatLock) return _x.Client is not null && _o.Client is not null; } }
    internal bool IsEmpty { get { lock (_seatLock) return _x.Client is null && _o.Client is null && _spectators.Count == 0; } }
    public int SpectatorCount { get { lock (_seatLock) return _spectators.Count; } }

    /// <summary>Raised when someone joins, leaves, drops out or comes back (moves use the engine's own event).</summary>
    public event Action? SeatsChanged;

    /// <summary>Raised when anyone in the room sends a reaction.</summary>
    public event Action<RoomReaction>? Reacted;

    private SeatState? StateOf(string clientId) => _x.Client == clientId ? _x : _o.Client == clientId ? _o : null;

    internal Player FreeSeat()
    {
        lock (_seatLock) return _x.Client is null ? Player.X : _o.Client is null ? Player.O : Player.None;
    }

    internal void Seat(Player seat, string clientId, string name, string connection)
    {
        lock (_seatLock)
        {
            var state = seat == Player.X ? _x : _o;
            state.Client = clientId;
            state.Connection = connection;
            state.AwaySince = null;
            if (seat == Player.X) XName = name; else OName = name;
        }
        SeatsChanged?.Invoke();
    }

    internal void Return(string clientId, string connection)
    {
        lock (_seatLock)
        {
            if (StateOf(clientId) is not { } state) return;
            state.Connection = connection;
            state.AwaySince = null;
        }
        SeatsChanged?.Invoke();
    }

    /// <summary>Marks the seat held by this connection as away; false if the connection holds no seat.</summary>
    internal bool MarkAway(string clientId, string connection)
    {
        lock (_seatLock)
        {
            if (StateOf(clientId) is not { } state || state.Connection != connection) return false;
            state.AwaySince = DateTime.UtcNow;
        }
        SeatsChanged?.Invoke();
        return true;
    }

    internal bool IsAwayClient(string clientId)
    {
        lock (_seatLock) return StateOf(clientId)?.AwaySince is not null;
    }

    internal void Unseat(string clientId)
    {
        lock (_seatLock)
        {
            if (StateOf(clientId) is not { } state) return;
            state.Client = null;
            state.Connection = null;
            state.AwaySince = null;
            _rematch = null; // an offer needs both players
        }
        SeatsChanged?.Invoke();
    }

    internal void AddSpectator(string connection)
    {
        lock (_seatLock) _spectators.Add(connection);
        SeatsChanged?.Invoke();
    }

    internal void RemoveSpectator(string connection)
    {
        bool removed;
        lock (_seatLock) removed = _spectators.Remove(connection);
        if (removed) SeatsChanged?.Invoke();
    }

    public Player SeatOf(string clientId)
    {
        lock (_seatLock) return _x.Client == clientId ? Player.X : _o.Client == clientId ? Player.O : Player.None;
    }

    public bool IsSeated(Player seat)
    {
        lock (_seatLock) return (seat == Player.X ? _x : _o).Client is not null;
    }

    /// <summary>When the player in <paramref name="seat"/> dropped out, or null if they're here (or the seat is empty).</summary>
    public DateTime? AwaySince(Player seat)
    {
        lock (_seatLock) return seat switch { Player.X => _x.AwaySince, Player.O => _o.AwaySince, _ => null };
    }

    /// <summary>Sends a reaction from <paramref name="connection"/>; ignored if unknown or sent too quickly.</summary>
    public bool React(string connection, Player from, string name, string emoji)
    {
        if (!ReactionEmoji.Contains(emoji)) return false;
        RoomReaction reaction;
        lock (_seatLock)
        {
            var now = DateTime.UtcNow;
            if (_lastReaction.TryGetValue(connection, out var last) && now - last < ReactionCooldown) return false;
            _lastReaction[connection] = now;
            reaction = new RoomReaction(++_reactionId, from, name, emoji);
        }
        Reacted?.Invoke(reaction);
        return true;
    }

    /// <summary>Applies a move for <paramref name="seat"/> if it is that seat's turn.</summary>
    public async Task<bool> MoveAsync(Player seat, int from, int to)
    {
        await _lock.WaitAsync();
        try
        {
            if (Engine.Result != GameResult.InProgress || Engine.CurrentPlayer != seat || !IsFull) return false;
            int before = Engine.MoveHistory.Count;
            await Engine.HumanMove(from, to);
            return Engine.MoveHistory.Count > before;
        }
        finally { _lock.Release(); }
    }

    /// <summary>Starts a fresh game in the room, same seats (used when the room is created).</summary>
    public async Task RestartAsync(GameType game, BoardConfiguration config)
    {
        await _lock.WaitAsync();
        try { await Engine.StartGame(game, GameMode.Online, Difficulty.Medium, config); }
        finally { _lock.Release(); }
    }

    private (Player From, GameType Game, BoardConfiguration Config)? _rematch;

    /// <summary>The seat that has offered a rematch (or a new game mid-game), or <see cref="Player.None"/>.</summary>
    public Player RematchOfferedBy { get { lock (_seatLock) return _rematch?.From ?? Player.None; } }

    /// <summary>
    /// Offers a rematch from <paramref name="seat"/>, or accepts the other player's offer. Neither
    /// player can wipe the board alone: a new game starts only once both have asked, and then the
    /// players swap sides, so whoever moved second last time moves first. Returns true if it started.
    /// </summary>
    public async Task<bool> RequestRematchAsync(Player seat, GameType game, BoardConfiguration config)
    {
        if (seat == Player.None) return false;
        await _lock.WaitAsync();
        try
        {
            (GameType Game, BoardConfiguration Config)? start = null;
            lock (_seatLock)
            {
                if (_x.Client is null || _o.Client is null) return false;
                if (_rematch is not { } offer || offer.From == seat)
                {
                    _rematch = (seat, game, config);
                }
                else
                {
                    start = (offer.Game, offer.Config);
                    _rematch = null;
                    (_x.Client, _o.Client) = (_o.Client, _x.Client);
                    (_x.Connection, _o.Connection) = (_o.Connection, _x.Connection);
                    (_x.AwaySince, _o.AwaySince) = (_o.AwaySince, _x.AwaySince);
                    (XName, OName) = (OName, XName);
                }
            }
            SeatsChanged?.Invoke();
            if (start is not { } next) return false;
            await Engine.StartGame(next.Game, GameMode.Online, Difficulty.Medium, next.Config);
            return true;
        }
        finally { _lock.Release(); }
    }

    /// <summary>Withdraws or turns down the rematch offer; either player may.</summary>
    public void DeclineRematch(Player seat)
    {
        if (seat == Player.None) return;
        lock (_seatLock)
        {
            if (_rematch is null) return;
            _rematch = null;
        }
        SeatsChanged?.Invoke();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _lock.Dispose();
    }
}
