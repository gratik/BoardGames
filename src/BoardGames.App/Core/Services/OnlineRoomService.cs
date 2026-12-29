using BoardGames.App.Core.GamesNight;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.App.Core.Services;

/// <summary>The server won't open another room: too many are open, or this player already has several.</summary>
public sealed class RoomLimitException(string message) : InvalidOperationException(message);

/// <summary>
/// Online rooms: a seat for each player (two to six) plus any number of spectators. Each room owns a game engine (in its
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
    private readonly ConcurrentDictionary<string, ConcurrentQueue<DateTime>> _limits = new(StringComparer.Ordinal);
    private readonly object _createLock = new();
    private readonly SemaphoreSlim _matching = new(1, 1);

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

    /// <summary>Create/quick-match requests one browser may make each minute.</summary>
    public int MaxCreatesPerMinute { get; init; } = 12;

    /// <summary>Join-by-code requests one browser may make each minute.</summary>
    public int MaxJoinsPerMinute { get; init; } = 40;

    /// <summary>
    /// Creates a room with a seat for each of <c>config.Players</c>, seats the host first and starts the
    /// chosen game. <paramref name="difficulty"/> is how well computers play if the host gives them seats.
    /// </summary>
    /// <exception cref="RoomLimitException">Too many rooms are open, or this player hosts too many.</exception>
    public async Task<OnlineRoom> CreateAsync(string clientId, string hostName, GameType game, BoardConfiguration config, string? connection = null,
        Difficulty difficulty = Difficulty.Medium, string? pin = null)
    {
        if (GameCatalog.IsSolo(game)) throw new RoomLimitException($"{GameCatalog.DisplayName(game)} is played alone, so it can't be played online.");
        string key = RoomSnapshot.ClientKey(clientId);
        if (!AllowRate(key, "create", MaxCreatesPerMinute, TimeSpan.FromMinutes(1)))
        {
            _logger.LogWarning("Rate-limited room creation for client key {ClientKey}.", key);
            throw new RoomLimitException("Too many room requests in a short time. Wait a minute and try again.");
        }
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
            room = new OnlineRoom(code, scope, scope.ServiceProvider.GetRequiredService<IGameEngine>(), config.Players, difficulty, RoomSnapshot.PinKey(pin));
            room.SeatKey(Player.X, key, hostName, connection ?? clientId);
            _rooms[code] = room;
        }
        await room.RestartAsync(game, config);
        _logger.LogInformation("Room {Code} created for game {Game} with {Players} seats.", room.Code, game, config.Players);
        Watch(room);
        SaveSoon(room);
        return room;
    }

    /// <summary>
    /// Enters a room by code: back into your own seat if you hold one, else a free seat (or one a
    /// computer is playing, which you take over), else as a spectator. Returns null only for an unknown code.
    /// </summary>
    public OnlineRoom? Join(string code, string clientId, string name, string? connection = null, string? pin = null)
    {
        string key = RoomSnapshot.ClientKey(clientId);
        if (!AllowRate(key, "join", MaxJoinsPerMinute, TimeSpan.FromMinutes(1)))
        {
            _logger.LogWarning("Rate-limited room join for client key {ClientKey}.", key);
            throw new RoomLimitException("Too many join attempts in a short time. Wait a minute and try again.");
        }
        code = code.Trim();
        if (!_rooms.TryGetValue(code, out var room))
        {
            _logger.LogInformation("Join failed for unknown room code {Code}.", code);
            return null;
        }
        connection ??= clientId;
        if (room.SeatOfKey(key) != Player.None)
        {
            room.ReturnKey(key, connection);
            _logger.LogInformation("Client rejoined room {Code}.", room.Code);
            return room;
        }
        if (room.IsProtected && !room.AcceptsPin(pin))
        {
            _logger.LogInformation("Join refused for protected room {Code}: wrong or missing PIN.", room.Code);
            throw new RoomLimitException("That room is protected. Enter the room PIN.");
        }
        if (room.TakeSeat(key, seat => seat == Player.O ? name : $"{name} {(int)seat - 1}", connection) == Player.None)
        {
            room.AddSpectator(connection);
            _logger.LogInformation("Client joined room {Code} as spectator.", room.Code);
        }
        else _logger.LogInformation("Client joined room {Code} as player.", room.Code);
        return room;
    }

    // ── Quick match ─────────────────────────────────────────────────

    /// <summary>
    /// Pairs this player with someone waiting for the same game, or opens a room for the next one to find.
    /// Someone waiting with the same settings comes first; failing that, anyone waiting for the game, on
    /// their settings. Only one match is made at a time, so two people asking together find each other.
    /// </summary>
    /// <exception cref="RoomLimitException">Nobody is waiting, and another room can't be opened.</exception>
    public async Task<OnlineRoom> QuickMatchAsync(string clientId, GameType game, BoardConfiguration config, string? connection = null,
        Difficulty difficulty = Difficulty.Medium)
    {
        string key = RoomSnapshot.ClientKey(clientId);
        if (!AllowRate(key, "create", MaxCreatesPerMinute, TimeSpan.FromMinutes(1)))
        {
            _logger.LogWarning("Rate-limited quick-match request for client key {ClientKey}.", key);
            throw new RoomLimitException("Too many room requests in a short time. Wait a minute and try again.");
        }
        await _matching.WaitAsync();
        try
        {
            var waiting = WaitingRooms(key).Where(r => r.Engine.GameType == game)
                .OrderByDescending(r => r.Engine.CurrentConfiguration == config)
                .ThenBy(r => r.EmptySeats)
                .ThenBy(r => r.CreatedUtc);
            foreach (var found in waiting)
                if (found.TakeSeat(key, _ => found.NextPlayerName(), connection ?? clientId, computersToo: false) != Player.None) return found;

            var room = await CreateAsync(clientId, "Player 1", game, config, connection, difficulty);
            room.IsOpen = true;
            SaveSoon(room);
            WaitingChanged?.Invoke();
            return room;
        }
        finally { _matching.Release(); }
    }

    /// <summary>The games someone is waiting to play with anyone, longest wait first (not counting this player's own rooms).</summary>
    public IReadOnlyList<GameType> WaitingGames(string clientId) =>
        [.. WaitingRooms(RoomSnapshot.ClientKey(clientId)).OrderBy(r => r.CreatedUtc).Select(r => r.Engine.GameType).Distinct()];

    private IEnumerable<OnlineRoom> WaitingRooms(string key) => _rooms.Values.Where(r => r.IsWaitingForAnyone && r.SeatOfKey(key) == Player.None);

    /// <summary>Raised when the rooms waiting for a quick match may have changed.</summary>
    public event Action? WaitingChanged;

    /// <summary>Back into a room you hold a seat in (after a refresh or a restart); null if the seat is gone.</summary>
    public OnlineRoom? Rejoin(string code, string clientId, string connection)
    {
        string key = RoomSnapshot.ClientKey(clientId);
        if (!_rooms.TryGetValue(code.Trim(), out var room) || room.SeatOfKey(key) == Player.None) return null;
        room.ReturnKey(key, connection);
        return room;
    }

    /// <summary>Back to watching a room after a refresh; null if it has closed meanwhile.</summary>
    public OnlineRoom? WatchAgain(string code, string connection)
    {
        if (!_rooms.TryGetValue(code.Trim(), out var room)) return null;
        room.AddSpectator(connection);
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
        _logger.LogInformation("Client left room {Code}.", room.Code);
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
            _logger.LogInformation("Client disconnected from room {Code}; seat freed immediately.", room.Code);
            CloseIfEmpty(room);
            return;
        }
        _logger.LogInformation("Client disconnected from room {Code}; seat held for {Seconds}s.", room.Code, ReconnectGrace.TotalSeconds);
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
            _logger.LogInformation("Room {Code} closed (empty).", room.Code);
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
        room.SeatsChanged += () =>
        {
            SaveSoon(room);
            if (room.IsOpen) WaitingChanged?.Invoke();
        };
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
        var seats = saved.AllSeats();
        if (seats.All(s => s.Key is null)) return false;
        var difficulty = Enum.TryParse<Difficulty>(saved.Difficulty, out var d) ? d : Difficulty.Medium;
        var scope = _scopes.CreateScope();
        var room = new OnlineRoom(saved.Code, scope, scope.ServiceProvider.GetRequiredService<IGameEngine>(), config.Players, difficulty, saved.PinHash);
        try
        {
            // Each move goes through the same check as live play, so a damaged or altered save can't set up an illegal position.
            await room.Engine.StartGame(game, GameMode.Online, difficulty, config);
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
        room.IsOpen = saved.Open;
        _rooms[saved.Code] = room;
        Watch(room);
        foreach (var key in room.SeatedKeys())
            _ = ExpireAsync(room, key, RestoredGrace);
        return true;
    }

    private bool AllowRate(string key, string action, int max, TimeSpan window)
    {
        var queue = _limits.GetOrAdd($"{action}:{key}", _ => new ConcurrentQueue<DateTime>());
        var now = DateTime.UtcNow;
        while (queue.TryPeek(out var first) && now - first > window) queue.TryDequeue(out _);
        if (queue.Count >= max) return false;
        queue.Enqueue(now);
        return true;
    }
}

/// <summary>A short-lived emoji sent to everyone in a room.</summary>
public sealed record RoomReaction(long Id, Player From, string Name, string Emoji)
{
    /// <summary>Whether it is one of the phrases rather than an emoji.</summary>
    public bool IsPhrase => OnlineRoom.ReactionPhrases.Contains(Emoji);
}

/// <summary>
/// One online game: a seat for each player the game takes (two to six), spectators, a shared engine
/// and a lock so moves apply one at a time. Seats nobody has taken can be given to computers, which
/// the room plays itself; a friend arriving later takes over a computer's seat.
/// </summary>
public sealed class OnlineRoom : IDisposable
{
    /// <summary>The reactions players and spectators can send.</summary>
    public static readonly IReadOnlyList<string> ReactionEmoji = ["👍", "👏", "😮", "😂", "🔥", "🤝"];

    /// <summary>The phrases a player can send. A fixed list, so there is no typing and nothing to moderate.</summary>
    public static readonly IReadOnlyList<string> ReactionPhrases = ["Hello!", "Good luck!", "Nice move!", "Your turn!", "Thinking…", "Oops!", "Good game!", "One more?"];

    private static readonly TimeSpan ReactionCooldown = TimeSpan.FromMilliseconds(700);

    /// <summary>
    /// A seat: who holds it (as a <see cref="RoomSnapshot.ClientKey"/>), their page's connection, how
    /// long it's held while they're away, and whether a computer plays it instead.
    /// </summary>
    private sealed class SeatState
    {
        public string? Key;
        public string? Connection;
        public DateTime? AwaySince;
        public DateTime? HeldUntil;
        public string Name = "";
        public bool Computer;

        /// <summary>The number on a games night of whoever sits here; it moves round the table with them.</summary>
        public int NightPlayer;

        public bool Taken => Key is not null || Computer;
    }

    private readonly IServiceScope _scope;
    private readonly string? _pinHash;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly object _seatLock = new();
    private Dictionary<Player, SeatState> _seats = [];
    private readonly HashSet<string> _spectators = [];
    private readonly Dictionary<string, DateTime> _lastReaction = [];
    private long _reactionId;
    private DateTime _updated = DateTime.UtcNow;
    private int _computerRunning;

    internal OnlineRoom(string code, IServiceScope scope, IGameEngine engine, int players = 2, Difficulty difficulty = Difficulty.Medium, string? pinHash = null)
    {
        Code = code;
        _scope = scope;
        _pinHash = pinHash;
        Engine = engine;
        Difficulty = difficulty;
        ResizeSeats(players);
        Engine.GameStateChanged += () =>
        {
            _lastMove = Stopwatch.GetTimestamp();
            NoteNightResult();
            NoteQuestion();
            RunComputersSoon();
            RunShow();
            return Task.CompletedTask;
        };
    }

    /// <summary>In a quiz, avoids questions a player at this table has been shown before.</summary>
    public void AddQuestionsShown(IReadOnlyList<int> shown)
    {
        if (Engine.Rules is IRemembersQuestions quiz) quiz.QuestionsShown.Merge(shown);
    }

    private void NoteQuestion()
    {
        if (Engine.Rules is IRemembersQuestions quiz && Engine.MoveHistory.Count > 0
            && quiz.QuestionAsked(Engine.MoveHistory[^1] / 10000 - 1) is { } question) quiz.QuestionsShown.Add(question);
    }

    public string Code { get; }
    public bool IsProtected => _pinHash is not null;

    internal bool AcceptsPin(string? pin) => _pinHash is null || RoomSnapshot.PinKey(pin) == _pinHash;

    /// <summary>True when the room was opened by a quick match: anyone may be given a free seat, without the code.</summary>
    public bool IsOpen { get; internal set; }

    internal DateTime CreatedUtc { get; } = DateTime.UtcNow;

    /// <summary>
    /// True when a quick match may seat someone here: an open room with an empty seat, a game that hasn't
    /// begun, and at least one player who is here now (not one who has dropped out and may never return).
    /// </summary>
    internal bool IsWaitingForAnyone
    {
        get
        {
            if (!IsOpen || IsDisposed || Engine.MoveHistory.Count > 0) return false;
            lock (_seatLock) return _seats.Values.Any(s => !s.Taken) && _seats.Values.Any(s => s.Key is not null && s.AwaySince is null);
        }
    }

    /// <summary>The first "Player n" that nobody at the table is called (names move round with a rematch).</summary>
    internal string NextPlayerName()
    {
        lock (_seatLock)
        {
            var used = _seats.Values.Where(s => s.Taken).Select(s => s.Name).ToHashSet();
            return Enumerable.Range(1, _seats.Count + 1).Select(n => $"Player {n}").First(n => !used.Contains(n));
        }
    }
    public IGameEngine Engine { get; }

    /// <summary>How well the computers in empty seats play (the host's level when the room was made).</summary>
    public Difficulty Difficulty { get; }

    /// <summary>How long a computer seat waits before it moves, so people can follow the play.</summary>
    public TimeSpan ComputerDelay { get; init; } = TimeSpan.FromMilliseconds(700);

    /// <summary>The seats at the table, in turn order.</summary>
    public IReadOnlyList<Player> Seats { get { lock (_seatLock) return [.. _seats.Keys.OrderBy(p => p)]; } }

    public string XName => NameOf(Player.X);
    public string OName => NameOf(Player.O);

    /// <summary>The name of whoever sits in <paramref name="seat"/> (or last sat there).</summary>
    public string NameOf(Player seat)
    {
        lock (_seatLock) return _seats.TryGetValue(seat, out var state) ? state.Name : "";
    }

    /// <summary>True when every seat has a player or a computer in it, so the game can go on.</summary>
    public bool IsFull { get { lock (_seatLock) return _seats.Values.All(s => s.Taken); } }

    /// <summary>Seats nobody has taken yet.</summary>
    public int EmptySeats { get { lock (_seatLock) return _seats.Values.Count(s => !s.Taken); } }

    internal bool IsEmpty { get { lock (_seatLock) return _seats.Values.All(s => s.Key is null) && _spectators.Count == 0; } }
    internal bool IsDisposed { get; private set; }
    public int SpectatorCount { get { lock (_seatLock) return _spectators.Count; } }

    /// <summary>Raised when someone joins, leaves, drops out or comes back (moves use the engine's own event).</summary>
    public event Action? SeatsChanged;

    /// <summary>Raised when anyone in the room sends a reaction.</summary>
    public event Action<RoomReaction>? Reacted;

    private SeatState? StateOf(string key) => _seats.Values.FirstOrDefault(s => s.Key == key);

    private void ResizeSeats(int players)
    {
        lock (_seatLock)
        {
            var seats = new Dictionary<Player, SeatState>();
            foreach (var side in PlayerTurns.InPlay(players))
                seats[side] = _seats.TryGetValue(side, out var kept) ? kept : new SeatState { Name = DefaultName(side) };
            _seats = seats;
        }
    }

    private static string DefaultName(Player seat) => seat switch
    {
        Player.X => "Host",
        Player.O => "Guest",
        _ => $"Guest {(int)seat - 1}",
    };

    private void Changed()
    {
        _updated = DateTime.UtcNow;
        SeatsChanged?.Invoke();
        RunComputersSoon();
        RunShow();
    }

    /// <summary>
    /// Seats a newcomer: in the first seat nobody has, else (with <paramref name="computersToo"/>) the first
    /// a computer is keeping warm. Finding and taking the seat is one step, so two arrivals can't get the
    /// same one. Returns the seat, or <see cref="Player.None"/> if there is none.
    /// </summary>
    internal Player TakeSeat(string key, Func<Player, string> name, string connection, bool computersToo = true)
    {
        Player seat;
        lock (_seatLock)
        {
            var order = _seats.OrderBy(s => s.Key).ToList();
            seat = order.FirstOrDefault(s => !s.Value.Taken).Key;
            if (seat == Player.None && computersToo) seat = order.FirstOrDefault(s => s.Value.Computer).Key;
            if (seat == Player.None) return seat;
            Sit(_seats[seat], key, name(seat), connection);
        }
        Changed();
        return seat;
    }

    private static void Sit(SeatState state, string key, string name, string connection)
    {
        state.Key = key;
        state.Connection = connection;
        state.AwaySince = null;
        state.HeldUntil = null;
        state.Computer = false;
        state.Name = name;
    }

    internal void SeatKey(Player seat, string key, string name, string connection)
    {
        lock (_seatLock)
        {
            if (!_seats.TryGetValue(seat, out var state)) return;
            Sit(state, key, name, connection);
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
        RunShow(); // if that was the last person watching, the show waits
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
            _rematch = null; // an offer needs everyone who agreed to it
        }
        Changed();
    }

    /// <summary>
    /// Puts computers in every empty seat, so the game can start without waiting for more friends.
    /// Only the host (the first seat) may. Returns false if there was nothing to fill.
    /// </summary>
    public bool FillWithComputers(Player by)
    {
        lock (_seatLock)
        {
            if (by != Player.X || !_seats.TryGetValue(Player.X, out var host) || host.Key is null) return false;
            var empty = _seats.Where(s => !s.Value.Taken).OrderBy(s => s.Key).ToList();
            if (empty.Count == 0) return false;
            int n = _seats.Values.Count(s => s.Computer);
            foreach (var (_, state) in empty)
            {
                state.Computer = true;
                state.Name = $"Computer {++n}";
            }
        }
        Changed();
        return true;
    }

    /// <summary>True when a computer plays <paramref name="seat"/>.</summary>
    public bool IsComputer(Player seat)
    {
        lock (_seatLock) return _seats.TryGetValue(seat, out var state) && state.Computer;
    }

    /// <summary>After a restart: the saved players hold their seats, all away until they come back; computers keep theirs.</summary>
    internal void RestoreSeats(RoomSnapshot saved, TimeSpan hold)
    {
        lock (_seatLock)
        {
            var now = DateTime.UtcNow;
            foreach (var seat in saved.AllSeats())
            {
                if (!Enum.TryParse<Player>(seat.Side, out var side) || !_seats.TryGetValue(side, out var state)) continue;
                state.Key = seat.Computer ? null : seat.Key;
                state.Computer = seat.Computer;
                state.Name = seat.Name;
                state.NightPlayer = seat.NightPlayer;
                state.Connection = null;
                state.AwaySince = state.Key is null ? null : now;
                state.HeldUntil = state.Key is null ? null : now + hold;
            }
            _updated = saved.UpdatedUtc;
            // A night naming a game this version doesn't have is dropped; the room itself still works.
            if (saved.NightGames is { Length: > 0 } names && names.All(n => Enum.TryParse<GameType>(n, out _)))
            {
                _night = new NightRun([.. names.Select(Enum.Parse<GameType>)], [.. _seats.Values.Select(s => s.Name)], saved.NightWinners ?? []);
                _nightPlaying = saved.NightPlaying;
            }
        }
    }

    /// <summary>The room as saved: the game, its moves and who sits where (hashed).</summary>
    internal RoomSnapshot Snapshot()
    {
        var config = Engine.CurrentConfiguration;
        lock (_seatLock)
        {
            var seats = _seats.OrderBy(s => s.Key)
                .Select(s => new RoomSnapshot.SeatSnapshot(s.Key.ToString(), s.Value.Key, s.Value.Name, s.Value.Computer, s.Value.NightPlayer)).ToList();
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
                Difficulty = Difficulty.ToString(),
                PinHash = _pinHash,
                Moves = [.. Engine.MoveHistory],
                XKey = _seats.GetValueOrDefault(Player.X)?.Key,
                OKey = _seats.GetValueOrDefault(Player.O)?.Key,
                XName = _seats.GetValueOrDefault(Player.X)?.Name ?? "Host",
                OName = _seats.GetValueOrDefault(Player.O)?.Name ?? "Guest",
                Seats = seats,
                NightGames = _night is null ? null : [.. _night.Games.Select(g => g.ToString())],
                NightWinners = _night is null ? null : [.. _night.Winners],
                NightPlaying = _nightPlaying,
                Open = IsOpen,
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
        lock (_seatLock) return _seats.FirstOrDefault(s => s.Value.Key == key).Key;
    }

    /// <summary>The keys of the people seated (not computers).</summary>
    internal IReadOnlyList<string> SeatedKeys()
    {
        lock (_seatLock) return [.. _seats.Values.Select(s => s.Key).OfType<string>()];
    }

    public Player SeatOf(string clientId) => SeatOfKey(RoomSnapshot.ClientKey(clientId));

    /// <summary>True when a person (not a computer) holds <paramref name="seat"/>.</summary>
    public bool IsSeated(Player seat)
    {
        lock (_seatLock) return _seats.TryGetValue(seat, out var state) && state.Key is not null;
    }

    /// <summary>When the player in <paramref name="seat"/> dropped out, or null if they're here (or the seat is empty).</summary>
    public DateTime? AwaySince(Player seat)
    {
        lock (_seatLock) return _seats.TryGetValue(seat, out var state) ? state.AwaySince : null;
    }

    /// <summary>Until when an away player's seat is kept for them, or null.</summary>
    public DateTime? HeldUntil(Player seat)
    {
        lock (_seatLock) return _seats.TryGetValue(seat, out var state) ? state.HeldUntil : null;
    }

    /// <summary>Sends a reaction from <paramref name="connection"/>; ignored if unknown or sent too quickly.</summary>
    public bool React(string connection, Player from, string name, string emoji)
    {
        if (!ReactionEmoji.Contains(emoji) && !ReactionPhrases.Contains(emoji)) return false;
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

    /// <summary>
    /// Applies a move for <paramref name="seat"/> if it is that seat's turn; in a hosted game
    /// (<see cref="IHostedPlay"/>), if the move is that seat's to make. Two buzzes at once are taken in the
    /// order they reach the server, so the second finds the buzzers closed.
    /// </summary>
    public async Task<bool> MoveAsync(Player seat, int from, int to)
    {
        await _lock.WaitAsync();
        try
        {
            if (Engine.Result != GameResult.InProgress || !IsFull || !IsSeated(seat)) return false;
            if (Engine.Rules is IHostedPlay show)
            {
                // The host's own moves are only for people when the show is waiting for one (to start it).
                var owner = show.SeatOf(Engine.Board, from);
                if (owner != seat && (owner != Player.None || show.NextHostMove(Engine.Board, LevelOf) is not null)) return false;
                from = show.Stamp(Engine.Board, from, SinceLastMove);
            }
            else if (Engine.Rules is FirebreakRules && FirebreakRules.EventHolder(Engine.Board, from, to) is var holder && holder != Player.None)
            {
                if (holder != seat) return false;
            }
            else if (Engine.CurrentPlayer != seat && !CanDealForComputer(seat)) return false;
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
        try { await Engine.StartGame(game, GameMode.Online, Difficulty, config); }
        finally { _lock.Release(); }
    }

    // ── Computer seats ──────────────────────────────────────────────

    // When the next dealer is a computer, let a seated person dismiss the
    // showdown. The deal itself still belongs to the scheduled dealer.
    private bool WaitingAtShowdown => Engine.GameType.WaitingForDeal(Engine.Board)
        && IsComputer(Engine.CurrentPlayer) && Seats.Any(IsSeated);

    public bool CanDealForComputer(Player seat) => WaitingAtShowdown && IsSeated(seat);

    private bool ComputerToMove()
    {
        if (IsDisposed || Engine.Result != GameResult.InProgress || !IsFull || Engine.Rules is IHostedPlay || Engine.ComputerStuck) return false;
        return IsComputer(Engine.CurrentPlayer) && !WaitingAtShowdown;
    }

    /// <summary>Starts the computers playing if one is to move; only one run at a time.</summary>
    private void RunComputersSoon()
    {
        if (!ComputerToMove() || Interlocked.Exchange(ref _computerRunning, 1) == 1) return;
        _ = RunComputersAsync();
    }

    private async Task RunComputersAsync()
    {
        try
        {
            while (ComputerToMove())
            {
                var pause = ComputerDelay;
                if (pause > TimeSpan.Zero && Engine.Rules is IPacedPlay paced)
                    pause = TimeSpan.FromMilliseconds(Math.Max(pause.TotalMilliseconds, paced.PauseBeforeComputer(Engine.Board)));
                await Task.Delay(pause);
                await _lock.WaitAsync();
                try
                {
                    if (!ComputerToMove()) break;
                    _updated = DateTime.UtcNow;
                    if (!await Engine.TakeComputerTurn()) SeatsChanged?.Invoke(); // so that everyone at the table is told
                }
                finally { if (!IsDisposed) _lock.Release(); }
            }
        }
        catch (ObjectDisposedException) { /* the room closed mid-move */ }
        finally
        {
            Interlocked.Exchange(ref _computerRunning, 0);
        }
        RunComputersSoon(); // a move that landed as the run was ending
    }

    /// <summary>Waits until no computer is to move (tests).</summary>
    internal async Task WaitForComputersAsync(TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while ((ComputerToMove() || Volatile.Read(ref _computerRunning) == 1) && DateTime.UtcNow < deadline) await Task.Delay(10);
    }

    // ── Hosted games: the room keeps the show's time ────────────────

    private long _lastMove = Stopwatch.GetTimestamp();
    private CancellationTokenSource? _showTimer;
    private bool _showRunning;
    private readonly object _showLock = new();

    /// <summary>How fast the show runs: 1 in real time (tests run it faster).</summary>
    internal double ShowSpeed { get; set; } = 1;

    private TimeSpan SinceLastMove => Stopwatch.GetElapsedTime(_lastMove) * ShowSpeed;

    private Difficulty? LevelOf(Player seat) => IsComputer(seat) ? Difficulty : null;

    /// <summary>The show goes on while every seat is taken and at least one of the people is here.</summary>
    private bool ShowCanRun()
    {
        if (IsDisposed || Engine.Rules is not IHostedPlay || Engine.Result != GameResult.InProgress) return false;
        lock (_seatLock) return _seats.Values.All(s => s.Taken) && _seats.Values.Any(s => s.Key is not null && s.AwaySince is null);
    }

    /// <summary>Sets the timer for the show's next move. Safe to call at any time: the time already gone is counted.</summary>
    private void RunShow()
    {
        lock (_showLock)
        {
            _showTimer?.Cancel();
            _showTimer = null;
            if (!ShowCanRun()) { _showRunning = false; return; }
            if (!_showRunning) _lastMove = Stopwatch.GetTimestamp(); // it stood still until now
            _showRunning = true;
            if (((IHostedPlay)Engine.Rules).NextHostMove(Engine.Board, LevelOf) is not { } next) return;
            _showTimer = new CancellationTokenSource();
            _ = PlayHostMoveAsync(next, Engine.MoveHistory.Count, _showTimer.Token);
        }
    }

    private async Task PlayHostMoveAsync(HostMove next, int moves, CancellationToken stop)
    {
        try
        {
            double wait = (next.DelayMs - SinceLastMove.TotalMilliseconds) / ShowSpeed;
            await Task.Delay(Math.Max(1, (int)wait), stop);
            await _lock.WaitAsync(stop);
            try
            {
                if (stop.IsCancellationRequested || !ShowCanRun() || Engine.MoveHistory.Count != moves) return;
                _updated = DateTime.UtcNow;
                await Engine.HostMove(next.From, next.To);
            }
            finally { if (!IsDisposed) _lock.Release(); }
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException) { /* someone acted first, or the room closed */ }
    }

    // ── Rematches ───────────────────────────────────────────────────

    private (Player From, GameType Game, BoardConfiguration Config, HashSet<Player> Agreed)? _rematch;

    /// <summary>The seat that has offered a rematch (or a new game mid-game), or <see cref="Player.None"/>.</summary>
    public Player RematchOfferedBy { get { lock (_seatLock) return _rematch?.From ?? Player.None; } }

    /// <summary>True when <paramref name="seat"/> has asked for, or agreed to, the rematch on offer.</summary>
    public bool HasAgreedToRematch(Player seat)
    {
        lock (_seatLock) return _rematch?.Agreed.Contains(seat) == true;
    }

    /// <summary>
    /// Offers a rematch from <paramref name="seat"/>, or agrees to the offer on the table. Nobody can
    /// wipe the board alone: a new game starts only once every player seated has asked (computers
    /// always agree), and then everyone moves one seat round the table, so the first to move changes.
    /// Returns true if it started.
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
                if (!_seats.TryGetValue(seat, out var mine) || mine.Key is null || !_seats.Values.All(s => s.Taken)) return false;
                if (_night is { } night)
                {
                    // The night says what is next: not a game of one player's choosing.
                    if (night.Current is not { } tonight) return false;
                    (game, config) = (tonight, NightCatalog.Configuration(tonight, _seats.Count));
                }
                _rematch ??= (seat, game, config, []);
                _rematch.Value.Agreed.Add(seat);
                var people = _seats.Where(s => s.Value.Key is not null).Select(s => s.Key);
                if (people.All(_rematch.Value.Agreed.Contains))
                {
                    start = (_rematch.Value.Game, _rematch.Value.Config);
                    _rematch = null;
                    RotateSeats();
                }
            }
            Changed();
            if (start is not { } next) return false;
            if (next.Config.Players != _seats.Count) ResizeSeats(next.Config.Players);
            _nightPlaying = _night is { IsOver: false };
            await Engine.StartGame(next.Game, GameMode.Online, Difficulty, next.Config);
            return true;
        }
        finally { _lock.Release(); }
    }

    // ── Games night ─────────────────────────────────────────────────

    private NightRun? _night;
    private bool _nightPlaying; // the night's current game is on the board, without a result yet

    /// <summary>The games night this room is playing, with the players' names as they are now; null when there is none.</summary>
    public NightRun? Night
    {
        get
        {
            lock (_seatLock)
                return _night is null ? null : _night with { Players = [.. _seats.Values.OrderBy(s => s.NightPlayer).Select(s => s.Taken ? s.Name : "Waiting…")] };
        }
    }

    public bool NightPlaying { get { lock (_seatLock) return _nightPlaying; } }

    /// <summary>The games-night number of whoever sits in <paramref name="seat"/>.</summary>
    public int NightPlayerAt(Player seat)
    {
        lock (_seatLock) return _seats.TryGetValue(seat, out var state) ? state.NightPlayer : NightRun.Drawn;
    }

    /// <summary>Makes this a games night, its first game being the one just set up.</summary>
    internal void BeginNight(IReadOnlyList<GameType> games)
    {
        if (games.Any(GameCatalog.Cooperative)) return;
        lock (_seatLock)
        {
            int n = 0;
            foreach (var state in _seats.OrderBy(s => s.Key).Select(s => s.Value)) state.NightPlayer = n++;
            _night = new NightRun(games, [.. _seats.Values.Select(s => s.Name)], []);
            _nightPlaying = true;
        }
        Changed();
    }

    private void NoteNightResult()
    {
        lock (_seatLock)
        {
            if (!_nightPlaying || _night is null || Engine.Result.IsShared() || Engine.Result == GameResult.InProgress) return;
            _nightPlaying = false;
            _night = _night.With(_seats.TryGetValue(Engine.Result.Winner(), out var winner) ? winner.NightPlayer : NightRun.Drawn);
        }
    }

    /// <summary>Adds a game to settle a tied night; any player may.</summary>
    public void AddNightDecider(Player seat)
    {
        lock (_seatLock)
        {
            if (!_seats.ContainsKey(seat) || _night is not { IsTied: true }) return;
            _night = _night.WithDecider(Random.Shared);
        }
        Changed();
    }

    /// <summary>Ends the night (or closes a finished one); the room stays open for ordinary games. Any player may.</summary>
    public void EndNight(Player seat)
    {
        lock (_seatLock)
        {
            if (!_seats.ContainsKey(seat) || _night is null) return;
            (_night, _nightPlaying, _rematch) = (null, false, null);
        }
        Changed();
    }

    /// <summary>Everyone moves one seat on in turn order (the last to the first): with two, they swap sides.</summary>
    private void RotateSeats()
    {
        var order = _seats.Keys.OrderBy(p => p).ToList();
        var states = order.Select(p => _seats[p]).ToList();
        for (int i = 0; i < order.Count; i++) _seats[order[(i + 1) % order.Count]] = states[i];
    }

    /// <summary>Withdraws or turns down the rematch offer; any player may.</summary>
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
        lock (_showLock) _showTimer?.Cancel();
        _scope.Dispose();
        _lock.Dispose();
    }
}
