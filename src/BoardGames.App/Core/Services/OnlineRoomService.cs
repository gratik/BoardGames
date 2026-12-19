using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.App.Core.Services;

/// <summary>The server won't open another room: too many are open, or this player already has several.</summary>
public sealed class RoomLimitException(string message) : InvalidOperationException(message);

/// <summary>
/// Online rooms: two seats plus any number of spectators. Each room owns a game engine (in its
/// own DI scope) that every circuit in it subscribes to, so each move is pushed to all browsers
/// over their Blazor SignalR connections. Registered as a singleton.
/// </summary>
/// <remarks>
/// <para>A player is identified by a client id that the browser keeps, and each page load (circuit)
/// gets its own connection id. When a player's circuit goes away their seat is held for
/// <see cref="ReconnectGrace"/>, so a refresh or a dropped connection can rejoin the game.</para>
/// <para>Every room is saved to an <see cref="IRoomStore"/> as it changes, and <see cref="RestoreAllAsync"/>
/// brings them back when the server starts again (after a deploy, or after the host scaled to zero),
/// with both seats held for <see cref="RestoredGrace"/> for their players to come back to. Seats are
/// matched on a hash of the client id; the id itself is never stored.</para>
/// </remarks>
public sealed class OnlineRoomService
{
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // no I/O/0/1
    private readonly IServiceScopeFactory _scopes;
    private readonly IRoomStore _store;
    private readonly ILogger _logger;
    private readonly ConcurrentDictionary<string, OnlineRoom> _rooms = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, Task> _saving = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _createLock = new();

    public OnlineRoomService(IServiceScopeFactory scopes, IRoomStore? store = null, ILogger<OnlineRoomService>? logger = null)
    {
        _scopes = scopes;
        _store = store ?? new NoRoomStore();
        _logger = (ILogger?)logger ?? NullLogger.Instance;
    }

    /// <summary>How long a dropped player's seat is kept for them.</summary>
    public TimeSpan ReconnectGrace { get; init; } = TimeSpan.FromMinutes(2);

    /// <summary>How long seats in a room brought back after a restart are kept for their players.</summary>
    public TimeSpan RestoredGrace { get; init; } = TimeSpan.FromDays(1);

    /// <summary>A saved room nobody has moved or sat down in for this long is not brought back.</summary>
    public TimeSpan RoomLifetime { get; init; } = TimeSpan.FromDays(7);

    /// <summary>The most rooms open at once, so nobody can fill the server's memory or disk.</summary>
    public int MaxRooms { get; init; } = 500;

    /// <summary>The most rooms one player may be hosting at once.</summary>
    public int MaxRoomsPerClient { get; init; } = 3;

    /// <summary>Creates a room, seats the host as X and starts the chosen game.</summary>
    /// <exception cref="RoomLimitException">Too many rooms are open, or this player hosts too many.</exception>
    public async Task<OnlineRoom> CreateAsync(string clientId, string hostName, GameType game, BoardConfiguration config, string? connection = null)
    {
        if (GameCatalog.IsSolo(game)) throw new RoomLimitException($"{GameCatalog.DisplayName(game)} is played alone, so it can't be played online.");
        string key = RoomSnapshot.ClientKey(clientId);
        OnlineRoom room;
        lock (_createLock)
        {
            if (_rooms.Count >= MaxRooms) throw new RoomLimitException("The server has as many games as it can take just now. Try again later.");
            if (_rooms.Values.Count(r => r.SeatOfKey(key) != Player.None) >= MaxRoomsPerClient)
                throw new RoomLimitException("You already have several rooms open. Leave one first.");
            string code;
            do code = string.Concat(Enumerable.Range(0, 5).Select(_ => CodeAlphabet[Random.Shared.Next(CodeAlphabet.Length)]));
            while (_rooms.ContainsKey(code));

            var scope = _scopes.CreateScope();
            room = new OnlineRoom(code, scope, scope.ServiceProvider.GetRequiredService<IGameEngine>());
            room.SeatKey(Player.X, key, hostName, connection ?? clientId);
            _rooms[code] = room;
        }
        await room.RestartAsync(game, config);
        Watch(room);
        SaveSoon(room);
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
        string key = RoomSnapshot.ClientKey(clientId);
        if (room.SeatOfKey(key) != Player.None)
        {
            room.ReturnKey(key, connection);
            return room;
        }
        var seat = room.FreeSeat();
        if (seat != Player.None) room.SeatKey(seat, key, name, connection);
        else room.AddSpectator(connection);
        return room;
    }

    /// <summary>Back into a room you hold a seat in (after a refresh or a restart); null if the seat is gone.</summary>
    public OnlineRoom? Rejoin(string code, string clientId, string connection)
    {
        string key = RoomSnapshot.ClientKey(clientId);
        if (!_rooms.TryGetValue(code.Trim(), out var room) || room.SeatOfKey(key) == Player.None) return null;
        room.ReturnKey(key, connection);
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
        string key = RoomSnapshot.ClientKey(clientId);
        if (room.SeatOfKey(key) != seat) return false;
        room.ReturnKey(key, connection);
        return true;
    }

    /// <summary>Leaves on purpose: the seat (or spectator place) is freed now; an empty room closes.</summary>
    public void Leave(OnlineRoom room, string clientId, string? connection = null)
    {
        room.RemoveSpectator(connection ?? clientId);
        room.UnseatKey(RoomSnapshot.ClientKey(clientId));
        CloseIfEmpty(room);
    }

    /// <summary>
    /// The connection went away without leaving (tab closed, network lost): the seat is held for
    /// <see cref="ReconnectGrace"/>, then freed if its owner hasn't come back.
    /// </summary>
    public void Disconnect(OnlineRoom room, string clientId, string connection)
    {
        room.RemoveSpectator(connection);
        string key = RoomSnapshot.ClientKey(clientId);
        if (!room.MarkAway(key, connection, ReconnectGrace))
        {
            CloseIfEmpty(room);
            return;
        }
        _ = ExpireAsync(room, key, ReconnectGrace);
    }

    private async Task ExpireAsync(OnlineRoom room, string key, TimeSpan after)
    {
        await Task.Delay(after);
        if (room.HoldExpired(key))
        {
            room.UnseatKey(key);
            CloseIfEmpty(room);
        }
    }

    private void CloseIfEmpty(OnlineRoom room)
    {
        if (room.IsEmpty && _rooms.TryRemove(room.Code, out _))
        {
            room.Dispose();
            Chain(room.Code, () => _store.DeleteAsync(room.Code));
        }
    }

    public int RoomCount => _rooms.Count;

    public OnlineRoom? Find(string code) => _rooms.TryGetValue(code.Trim(), out var room) ? room : null;

    // ── Saving and restoring ────────────────────────────────────────

    /// <summary>Saves the room whenever a move is made or someone sits down, stands up or swaps sides.</summary>
    private void Watch(OnlineRoom room)
    {
        room.SeatsChanged += () => SaveSoon(room);
        room.Engine.GameStateChanged += () =>
        {
            SaveSoon(room);
            return Task.CompletedTask;
        };
    }

    private void SaveSoon(OnlineRoom room)
    {
        if (_store is NoRoomStore || room.IsDisposed) return;
        Chain(room.Code, async () =>
        {
            if (room.IsDisposed || !_rooms.ContainsKey(room.Code)) return;
            await _store.SaveAsync(room.Snapshot());
        });
    }

    /// <summary>Runs store work for one room in order, one piece at a time; failures are logged, never thrown at players.</summary>
    private void Chain(string code, Func<Task> work)
    {
        _saving.AddOrUpdate(code, _ => Run(Task.CompletedTask), (_, previous) => Run(previous));

        async Task Run(Task previous)
        {
            try { await previous; } catch { /* logged by the run that failed */ }
            try { await work(); }
            catch (Exception ex) { _logger.LogWarning(ex, "Saving online room {Code} failed.", code); }
        }
    }

    /// <summary>Waits for every save and delete started so far (tests, and shutting down).</summary>
    public Task FlushAsync() => Task.WhenAll(_saving.Values);

    /// <summary>
    /// Brings back the rooms saved before the server last stopped: each replays its moves, and both
    /// seats are held for <see cref="RestoredGrace"/>. Rooms idle longer than <see cref="RoomLifetime"/>,
    /// and any that no longer replay (a game whose rules changed), are dropped.
    /// </summary>
    public async Task<int> RestoreAllAsync(CancellationToken cancellationToken = default)
    {
        int restored = 0;
        IReadOnlyList<RoomSnapshot> all;
        try { all = await _store.LoadAllAsync(cancellationToken); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Saved online rooms couldn't be read; starting without them.");
            return 0;
        }
        foreach (var saved in all.OrderByDescending(r => r.UpdatedUtc))
        {
            if (_rooms.ContainsKey(saved.Code)) continue;
            if (DateTime.UtcNow - saved.UpdatedUtc > RoomLifetime || restored >= MaxRooms || !await TryRestoreAsync(saved))
            {
                await _store.DeleteAsync(saved.Code, cancellationToken);
                continue;
            }
            restored++;
        }
        if (restored > 0) _logger.LogInformation("Brought back {Count} online rooms.", restored);
        return restored;
    }

    private async Task<bool> TryRestoreAsync(RoomSnapshot saved)
    {
        if (!Enum.TryParse<GameType>(saved.Game, out var game) || saved.Configuration() is not { } config) return false;
        if (saved.XKey is null && saved.OKey is null) return false;
        var scope = _scopes.CreateScope();
        var room = new OnlineRoom(saved.Code, scope, scope.ServiceProvider.GetRequiredService<IGameEngine>());
        try
        {
            // Each move goes through the same check as live play, so a damaged or altered save can't set up an illegal position.
            await room.Engine.StartGame(game, GameMode.Online, Difficulty.Medium, config);
            foreach (var move in saved.Moves)
            {
                int before = room.Engine.MoveHistory.Count;
                if (room.Engine.Result == GameResult.InProgress) await room.Engine.HumanMove(move / 10000 - 1, move % 10000);
                if (room.Engine.MoveHistory.Count != before + 1) throw new InvalidOperationException($"Move {before + 1} is no longer legal.");
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Online room {Code} couldn't be brought back.", saved.Code);
            room.Dispose();
            return false;
        }
        room.RestoreSeats(saved, RestoredGrace);
        _rooms[saved.Code] = room;
        Watch(room);
        foreach (var key in new[] { saved.XKey, saved.OKey }.OfType<string>())
            _ = ExpireAsync(room, key, RestoredGrace);
        return true;
    }
}

/// <summary>A short-lived emoji sent to everyone in a room.</summary>
public sealed record RoomReaction(long Id, Player From, string Name, string Emoji);

/// <summary>One online game: two seats, spectators, a shared engine and a lock so moves apply one at a time.</summary>
public sealed class OnlineRoom : IDisposable
{
    /// <summary>The reactions players and spectators can send.</summary>
    public static readonly IReadOnlyList<string> ReactionEmoji = ["👍", "👏", "😮", "😂", "🔥", "🤝"];

    private static readonly TimeSpan ReactionCooldown = TimeSpan.FromMilliseconds(700);

    /// <summary>A seat: who holds it (as a <see cref="RoomSnapshot.ClientKey"/>), their page's connection, and how long it's held while they're away.</summary>
    private sealed class SeatState
    {
        public string? Key;
        public string? Connection;
        public DateTime? AwaySince;
        public DateTime? HeldUntil;
    }

    private readonly IServiceScope _scope;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly object _seatLock = new();
    private readonly SeatState _x = new(), _o = new();
    private readonly HashSet<string> _spectators = [];
    private readonly Dictionary<string, DateTime> _lastReaction = [];
    private long _reactionId;
    private DateTime _updated = DateTime.UtcNow;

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
    public bool IsFull { get { lock (_seatLock) return _x.Key is not null && _o.Key is not null; } }
    internal bool IsEmpty { get { lock (_seatLock) return _x.Key is null && _o.Key is null && _spectators.Count == 0; } }
    internal bool IsDisposed { get; private set; }
    public int SpectatorCount { get { lock (_seatLock) return _spectators.Count; } }

    /// <summary>Raised when someone joins, leaves, drops out or comes back (moves use the engine's own event).</summary>
    public event Action? SeatsChanged;

    /// <summary>Raised when anyone in the room sends a reaction.</summary>
    public event Action<RoomReaction>? Reacted;

    private SeatState? StateOf(string key) => _x.Key == key ? _x : _o.Key == key ? _o : null;

    private void Changed()
    {
        _updated = DateTime.UtcNow;
        SeatsChanged?.Invoke();
    }

    internal Player FreeSeat()
    {
        lock (_seatLock) return _x.Key is null ? Player.X : _o.Key is null ? Player.O : Player.None;
    }

    internal void SeatKey(Player seat, string key, string name, string connection)
    {
        lock (_seatLock)
        {
            var state = seat == Player.X ? _x : _o;
            state.Key = key;
            state.Connection = connection;
            state.AwaySince = null;
            state.HeldUntil = null;
            if (seat == Player.X) XName = name; else OName = name;
        }
        Changed();
    }

    internal void ReturnKey(string key, string connection)
    {
        lock (_seatLock)
        {
            if (StateOf(key) is not { } state) return;
            state.Connection = connection;
            state.AwaySince = null;
            state.HeldUntil = null;
        }
        Changed();
    }

    /// <summary>Marks the seat held by this connection as away for <paramref name="hold"/>; false if the connection holds no seat.</summary>
    internal bool MarkAway(string key, string connection, TimeSpan hold)
    {
        lock (_seatLock)
        {
            if (StateOf(key) is not { } state || state.Connection != connection) return false;
            state.AwaySince = DateTime.UtcNow;
            state.HeldUntil = state.AwaySince + hold;
        }
        SeatsChanged?.Invoke();
        return true;
    }

    /// <summary>True when the seat's player is still away and its hold has run out (a later, longer hold keeps it).</summary>
    internal bool HoldExpired(string key)
    {
        lock (_seatLock) return StateOf(key) is { AwaySince: not null, HeldUntil: { } until } && until <= DateTime.UtcNow.AddMilliseconds(50);
    }

    internal void UnseatKey(string key)
    {
        lock (_seatLock)
        {
            if (StateOf(key) is not { } state) return;
            state.Key = null;
            state.Connection = null;
            state.AwaySince = null;
            state.HeldUntil = null;
            _rematch = null; // an offer needs both players
        }
        Changed();
    }

    /// <summary>After a restart: the saved players hold their seats, both away until they come back.</summary>
    internal void RestoreSeats(RoomSnapshot saved, TimeSpan hold)
    {
        lock (_seatLock)
        {
            var now = DateTime.UtcNow;
            foreach (var (state, key) in new[] { (_x, saved.XKey), (_o, saved.OKey) })
            {
                state.Key = key;
                state.Connection = null;
                state.AwaySince = key is null ? null : now;
                state.HeldUntil = key is null ? null : now + hold;
            }
            XName = saved.XName;
            OName = saved.OName;
            _updated = saved.UpdatedUtc;
        }
    }

    /// <summary>The room as saved: the game, its moves and who sits where (hashed).</summary>
    internal RoomSnapshot Snapshot()
    {
        var config = Engine.CurrentConfiguration;
        lock (_seatLock)
        {
            return new RoomSnapshot
            {
                Code = Code,
                Game = Engine.GameType.ToString(),
                Size = config.Size,
                WinLength = config.WinLength,
                Depth = config.Depth,
                Players = config.Players,
                Variant = config.Variant,
                Clock = config.Clock?.Name,
                Moves = [.. Engine.MoveHistory],
                XKey = _x.Key,
                OKey = _o.Key,
                XName = XName,
                OName = OName,
                UpdatedUtc = DateTime.UtcNow > _updated ? DateTime.UtcNow : _updated,
            };
        }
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

    internal Player SeatOfKey(string key)
    {
        lock (_seatLock) return _x.Key == key ? Player.X : _o.Key == key ? Player.O : Player.None;
    }

    public Player SeatOf(string clientId) => SeatOfKey(RoomSnapshot.ClientKey(clientId));

    public bool IsSeated(Player seat)
    {
        lock (_seatLock) return (seat == Player.X ? _x : _o).Key is not null;
    }

    /// <summary>When the player in <paramref name="seat"/> dropped out, or null if they're here (or the seat is empty).</summary>
    public DateTime? AwaySince(Player seat)
    {
        lock (_seatLock) return seat switch { Player.X => _x.AwaySince, Player.O => _o.AwaySince, _ => null };
    }

    /// <summary>Until when an away player's seat is kept for them, or null.</summary>
    public DateTime? HeldUntil(Player seat)
    {
        lock (_seatLock) return seat switch { Player.X => _x.HeldUntil, Player.O => _o.HeldUntil, _ => null };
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
            _updated = DateTime.UtcNow;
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
                if (_x.Key is null || _o.Key is null) return false;
                if (_rematch is not { } offer || offer.From == seat)
                {
                    _rematch = (seat, game, config);
                }
                else
                {
                    start = (offer.Game, offer.Config);
                    _rematch = null;
                    (_x.Key, _o.Key) = (_o.Key, _x.Key);
                    (_x.Connection, _o.Connection) = (_o.Connection, _x.Connection);
                    (_x.AwaySince, _o.AwaySince) = (_o.AwaySince, _x.AwaySince);
                    (_x.HeldUntil, _o.HeldUntil) = (_o.HeldUntil, _x.HeldUntil);
                    (XName, OName) = (OName, XName);
                }
            }
            Changed();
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
        if (IsDisposed) return;
        IsDisposed = true;
        _scope.Dispose();
        _lock.Dispose();
    }
}
