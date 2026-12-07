using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Two-player online rooms. Each room owns a game engine (in its own DI scope) that both
/// players' circuits subscribe to, so every move is pushed to both browsers over their
/// Blazor SignalR connections. Registered as a singleton.
/// </summary>
public sealed class OnlineRoomService
{
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // no I/O/0/1
    private readonly IServiceScopeFactory _scopes;
    private readonly ConcurrentDictionary<string, OnlineRoom> _rooms = new(StringComparer.OrdinalIgnoreCase);

    public OnlineRoomService(IServiceScopeFactory scopes) => _scopes = scopes;

    /// <summary>Creates a room, seats the host as X and starts the chosen game.</summary>
    public async Task<OnlineRoom> CreateAsync(string clientId, string hostName, GameType game, BoardConfiguration config)
    {
        string code;
        do code = string.Concat(Enumerable.Range(0, 5).Select(_ => CodeAlphabet[Random.Shared.Next(CodeAlphabet.Length)]));
        while (_rooms.ContainsKey(code));

        var scope = _scopes.CreateScope();
        var room = new OnlineRoom(code, scope, scope.ServiceProvider.GetRequiredService<IGameEngine>());
        room.Seat(Player.X, clientId, hostName);
        _rooms[code] = room;
        await room.RestartAsync(game, config);
        return room;
    }

    /// <summary>Takes the free seat in an existing room, or returns null if it's full or unknown.</summary>
    public OnlineRoom? Join(string code, string clientId, string name)
    {
        if (!_rooms.TryGetValue(code.Trim(), out var room)) return null;
        var seat = room.FreeSeat();
        if (seat == Player.None) return null;
        room.Seat(seat, clientId, name);
        return room;
    }

    /// <summary>Frees the client's seat; an empty room is closed.</summary>
    public void Leave(OnlineRoom room, string clientId)
    {
        room.Unseat(clientId);
        if (room.IsEmpty && _rooms.TryRemove(room.Code, out _))
            room.Dispose();
    }

    public int RoomCount => _rooms.Count;
}

/// <summary>One online game: two seats, a shared engine and a lock so moves apply one at a time.</summary>
public sealed class OnlineRoom : IDisposable
{
    private readonly IServiceScope _scope;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly object _seatLock = new();
    private string? _xClient, _oClient;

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
    public bool IsFull { get { lock (_seatLock) return _xClient is not null && _oClient is not null; } }
    internal bool IsEmpty { get { lock (_seatLock) return _xClient is null && _oClient is null; } }

    /// <summary>Raised when someone joins or leaves (game moves use the engine's own event).</summary>
    public event Action? SeatsChanged;

    internal Player FreeSeat()
    {
        lock (_seatLock) return _xClient is null ? Player.X : _oClient is null ? Player.O : Player.None;
    }

    internal void Seat(Player seat, string clientId, string name)
    {
        lock (_seatLock)
        {
            if (seat == Player.X) { _xClient = clientId; XName = name; }
            else { _oClient = clientId; OName = name; }
        }
        SeatsChanged?.Invoke();
    }

    internal void Unseat(string clientId)
    {
        lock (_seatLock)
        {
            if (_xClient == clientId) _xClient = null;
            if (_oClient == clientId) _oClient = null;
        }
        SeatsChanged?.Invoke();
    }

    public Player SeatOf(string clientId)
    {
        lock (_seatLock) return _xClient == clientId ? Player.X : _oClient == clientId ? Player.O : Player.None;
    }

    public bool IsSeated(Player seat)
    {
        lock (_seatLock) return seat == Player.X ? _xClient is not null : _oClient is not null;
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

    /// <summary>Starts a fresh game in the room (either player may ask for a rematch).</summary>
    public async Task RestartAsync(GameType game, BoardConfiguration config)
    {
        await _lock.WaitAsync();
        try { await Engine.StartGame(game, GameMode.Online, Difficulty.Medium, config); }
        finally { _lock.Release(); }
    }

    public void Dispose()
    {
        _scope.Dispose();
        _lock.Dispose();
    }
}
