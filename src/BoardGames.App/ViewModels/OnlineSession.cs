using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Infrastructure;
using Microsoft.JSInterop;

namespace BoardGames.App.ViewModels;

/// <summary>
/// Owns online-room session state and orchestration for one browser tab (circuit):
/// room creation, joining, quick match, reconnect/rejoin, invite sharing, reactions,
/// rate-limited room code guessing, and away-opponent grace countdowns.
/// </summary>
internal sealed class OnlineSession : IDisposable
{
    private const string ClientIdKey = "bg_client_id";
    private const string RoomKey = "bg_online_room";
    private const string Watching = ":watching"; // after the code of a room this tab only watches
    private const int ReactionMs = 2600;

    /// <summary>Wrong codes allowed before this page must wait <see cref="CodeGuessWait"/> between tries.</summary>
    internal const int FreeWrongCodes = 5;
    internal static readonly TimeSpan CodeGuessWait = TimeSpan.FromSeconds(30);

    private readonly OnlineRoomService? _rooms;
    private readonly IBrowserStorage _storage;
    private readonly IJSRuntime _js;
    private readonly string _connectionId;
    private readonly Func<int, Task<bool>> _delayAsync;
    private readonly CancellationToken _lifetimeToken;
    private readonly Action _notifyStateChanged;

    private readonly List<RoomReaction> _reactions = [];
    private int _wrongCodes;
    private DateTime _lastWrongCode;
    private bool _matching;
    private bool _ticking;

    private Action? _onSeatsChanged;
    private Action<RoomReaction>? _onReacted;
    private Func<Task>? _onRoomStateChanged;

    public OnlineSession(
        OnlineRoomService? rooms,
        IBrowserStorage storage,
        IJSRuntime js,
        string clientId,
        string connectionId,
        Func<int, Task<bool>> delayAsync,
        CancellationToken lifetimeToken,
        Action notifyStateChanged)
    {
        _rooms = rooms;
        _storage = storage;
        _js = js;
        ClientId = clientId;
        _connectionId = connectionId;
        _delayAsync = delayAsync;
        _lifetimeToken = lifetimeToken;
        _notifyStateChanged = notifyStateChanged;
    }

    public string ClientId { get; private set; }
    public bool Available => _rooms is not null;
    public OnlineRoom? Room { get; private set; }
    public Player Seat { get; private set; } = Player.None;
    public string? Error { get; private set; }
    public bool InviteCopied { get; private set; }
    public bool ShowInviteLink { get; private set; }
    public IReadOnlyList<RoomReaction> Reactions => [.. _reactions];

    public event Action? WaitingChanged;

    public void SubscribeWaiting(Action handler)
    {
        if (_rooms is null) return;
        WaitingChanged += handler;
        _rooms.WaitingChanged += OnRoomsWaitingChanged;
    }

    private void OnRoomsWaitingChanged() => WaitingChanged?.Invoke();

    public void ClearError() => Error = null;

    public IReadOnlyList<GameType> WaitingGames() => _rooms?.WaitingGames(ClientId) ?? [];

    public bool IsWaitingForMatch(GameType game) => _rooms?.WaitingGames(ClientId).Contains(game) == true;

    public string? InviteLink(string baseUri) =>
        Room is { } room ? $"{baseUri.TrimEnd('/')}/?room={room.Code}" : null;

    public Player AwayOpponent => Room is { } room && Seat != Player.None
        ? room.Seats.FirstOrDefault(s => s != Seat && room.AwaySince(s) is not null) : Player.None;

    public DateTime? OpponentAwaySince =>
        AwayOpponent is var away and not Player.None ? Room!.AwaySince(away) : null;

    public int OpponentGraceSeconds =>
        AwayOpponent is var away and not Player.None && Room?.HeldUntil(away) is { } until
            ? Math.Max(0, (int)Math.Min(int.MaxValue, Math.Ceiling((until - DateTime.UtcNow).TotalSeconds)))
            : 0;

    public void FillWithComputers()
    {
        if (Room is { IsFull: false } room && Seat == Player.X && room.Seats.Count > 2)
            room.FillWithComputers(Seat);
    }

    public void DeclineRematch() => Room?.DeclineRematch(Seat);

    public void SendReaction(string emoji)
    {
        if (Room is not { } room) return;
        var name = Seat == Player.None ? "Spectator" : room.NameOf(Seat);
        room.React(_connectionId, Seat, name, emoji);
    }

    public async Task LoadClientIdAsync()
    {
        var stored = await ReadAsync(ClientIdKey);
        if (!string.IsNullOrEmpty(stored)) ClientId = stored;
        else await StoreAsync(ClientIdKey, ClientId);
    }

    public async Task<OnlineRoom?> CreateRoomAsync(GameType game, BoardConfiguration config, Difficulty difficulty, string? pin, Action detachAndLeave)
    {
        if (_rooms is null) return null;
        detachAndLeave();
        try
        {
            return await _rooms.CreateAsync(ClientId, "Host", game, config, _connectionId, difficulty, pin);
        }
        catch (RoomLimitException ex)
        {
            Error = ex.Message;
            _notifyStateChanged();
            return null;
        }
    }

    public async Task<OnlineRoom?> QuickMatchAsync(
        GameType? requestedGame,
        GameType currentGame,
        Func<GameType, Task> switchGameAsync,
        Func<BoardConfiguration> getConfig,
        Difficulty difficulty,
        Action detachAndLeave)
    {
        if (_rooms is null || _matching) return null; // a double click asks once
        _matching = true;
        try
        {
            detachAndLeave();
            if (requestedGame is { } other && other != currentGame) await switchGameAsync(other);
            OnlineRoom room;
            try
            {
                room = await _rooms.QuickMatchAsync(ClientId, requestedGame ?? currentGame, getConfig(), _connectionId, difficulty);
            }
            catch (RoomLimitException ex)
            {
                Error = ex.Message;
                _notifyStateChanged();
                return null;
            }
            if (_lifetimeToken.IsCancellationRequested) // the page went away while we looked
            {
                _rooms.Leave(room, ClientId, _connectionId);
                return null;
            }
            return room;
        }
        finally { _matching = false; }
    }

    public OnlineRoom? JoinRoom(string? code, string? pin, bool fromInvite, Action detachAndLeave)
    {
        if (_rooms is null || string.IsNullOrWhiteSpace(code)) return null;
        if (_wrongCodes >= FreeWrongCodes && DateTime.UtcNow - _lastWrongCode < CodeGuessWait)
        {
            Error = "Too many wrong codes: wait half a minute, then check the code with your friend.";
            _notifyStateChanged();
            return null;
        }
        detachAndLeave();
        OnlineRoom? room;
        try
        {
            room = _rooms.Join(code, ClientId, "Guest", _connectionId, pin);
        }
        catch (RoomLimitException ex)
        {
            Error = ex.Message;
            _notifyStateChanged();
            return null;
        }
        if (room is null)
        {
            _wrongCodes++;
            _lastWrongCode = DateTime.UtcNow;
            Error = fromInvite
                ? $"The invite to room {code} has expired. Ask for a fresh link or create a new room."
                : "No room with that code.";
            _notifyStateChanged();
            return null;
        }
        return room;
    }

    public async Task<OnlineRoom?> TryRejoinRoomAsync()
    {
        if (_rooms is null) return null;
        var code = await ReadAsync(RoomKey);
        if (string.IsNullOrEmpty(code)) return null;
        // Whoever only watched goes back to watching, even if a seat has come free: a reload isn't asking to play.
        var room = code.EndsWith(Watching, StringComparison.Ordinal)
            ? _rooms.WatchAgain(code[..^Watching.Length], _connectionId)
            : _rooms.Rejoin(code, ClientId, _connectionId);
        if (room is null)
        {
            await StoreAsync(RoomKey, null);
            return null;
        }
        return room;
    }

    public Player SeatOfClient(OnlineRoom room) => room.SeatOf(ClientId);

    public bool ShouldMatchAgainIfAlone() =>
        Room is { IsOpen: true, IsWaitingForAnyone: true } room
        && room.SeatedKeys().Count == 1
        && IsWaitingForMatch(room.Engine.GameType);

    public async Task ShareInviteAsync(string baseUri, GameType selectedGame)
    {
        if (InviteLink(baseUri) is not { } link) return;
        var how = await _js.TryInvokeAsync<string>("bgShare.invite", link, $"Play {GameCatalog.DisplayName(selectedGame)} with me");
        if (how.Value == "shared") return;
        if (how.Value != "copied")
        {
            ShowInviteLink = true; // no clipboard here (permissions, an old browser): copy it by hand
            _notifyStateChanged();
            return;
        }
        InviteCopied = true;
        _notifyStateChanged();
        if (!await _delayAsync(2000)) return;
        InviteCopied = false;
        _notifyStateChanged();
    }

    public async Task AttachAsync(
        OnlineRoom room,
        Player seat,
        Action onSeatsChanged,
        Action<RoomReaction> onReacted,
        Func<Task> onRoomStateChanged)
    {
        Error = null;
        Room = room;
        Seat = seat;
        _onSeatsChanged = onSeatsChanged;
        _onReacted = onReacted;
        _onRoomStateChanged = onRoomStateChanged;
        room.SeatsChanged += onSeatsChanged;
        room.Reacted += onReacted;
        room.Engine.GameStateChanged += onRoomStateChanged;
        await StoreAsync(RoomKey, seat == Player.None ? room.Code + Watching : room.Code);
    }

    public OnlineRoom? Detach()
    {
        if (Room is not { } room) return null;
        if (_onSeatsChanged is not null) room.SeatsChanged -= _onSeatsChanged;
        if (_onReacted is not null) room.Reacted -= _onReacted;
        if (_onRoomStateChanged is not null) room.Engine.GameStateChanged -= _onRoomStateChanged;
        _onSeatsChanged = null;
        _onReacted = null;
        _onRoomStateChanged = null;
        Room = null;
        Seat = Player.None;
        ShowInviteLink = false;
        _reactions.Clear();
        return room;
    }

    public void Leave(Action? onDetached = null)
    {
        var room = Detach();
        if (room is null) return;
        onDetached?.Invoke();
        _rooms?.Leave(room, ClientId, _connectionId);
        _ = StoreAsync(RoomKey, null);
        _notifyStateChanged();
    }

    public void FollowSeatOnRematch()
    {
        if (Room is { } room && Seat != Player.None && room.SeatOf(ClientId) is var seat and not Player.None)
            Seat = seat;
    }

    public void StartGraceTickIfNeeded()
    {
        if (OpponentAwaySince is not null) _ = TickGraceAsync();
    }

    private async Task TickGraceAsync()
    {
        if (_ticking) return;
        _ticking = true;
        try
        {
            while (OpponentAwaySince is not null && OpponentGraceSeconds > 0 && await _delayAsync(1000))
                _notifyStateChanged();
        }
        finally { _ticking = false; }
    }

    public async Task AddReactionAsync(RoomReaction reaction)
    {
        _reactions.Add(reaction);
        if (_reactions.Count > 6) _reactions.RemoveAt(0);
        _notifyStateChanged();
        if (!await _delayAsync(ReactionMs)) return; // as long as the bubble's animation
        _reactions.Remove(reaction);
        _notifyStateChanged();
    }

    public void OnConnectionDown()
    {
        if (Room is { } room) _rooms?.Disconnect(room, ClientId, _connectionId);
    }

    public bool TryResumeConnection(Action onLostSeat)
    {
        if (Room is not { } room || _rooms is null) return true;
        if (_rooms.Resume(room, ClientId, _connectionId, Seat)) return true;
        Detach();
        Error = "You were away too long and your seat was given up.";
        _ = StoreAsync(RoomKey, null);
        onLostSeat();
        _notifyStateChanged();
        return false;
    }

    public async Task ClearRoomParamAsync() => await _js.TryInvokeVoidAsync("bgShare.clearRoomParam");

    // Per tab (sessionStorage): a refresh keeps the same player; another tab is someone else.
    private Task<string?> ReadAsync(string key) => _storage.GetAsync(key, StorageArea.Session);

    private Task StoreAsync(string key, string? value) => value is null
        ? _storage.RemoveAsync(key, StorageArea.Session)
        : _storage.WriteAsync(key, value, StorageArea.Session);

    public void Dispose()
    {
        if (_rooms is not null) _rooms.WaitingChanged -= OnRoomsWaitingChanged;
        if (Room is { } room)
        {
            Detach();
            _rooms?.Disconnect(room, ClientId, _connectionId);
        }
    }
}
