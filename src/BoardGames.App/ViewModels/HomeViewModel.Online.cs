using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Services.Cards;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Puzzles;
using BoardGames.App.Core.Progress;
using BoardGames.App.Infrastructure;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── Online play (delegates room orchestration to OnlineSession) ──

    public bool OnlineAvailable => _online.Available;
    public bool IsOnline => Mode == GameMode.Online;
    public OnlineRoom? Room => _online.Room;
    public Player Seat => _online.Seat;
    public string? OnlineError
    {
        get => _online.Error;
        private set
        {
            if (value is null) _online.ClearError();
        }
    }
    public bool OnlineWaiting => IsOnline && Room is { IsFull: false };

    /// <summary>The side whose view the board shows (hidden pieces, whose turn is "yours").</summary>
    public Player ViewerSide => IsOnline ? Seat : HumanSide; // a spectator is no one: they see no hidden pieces

    /// <summary>True when this browser may not move right now (replaying, or not your online turn).</summary>
    public bool InputLocked => _openingGame || ShowResetAnim || HandOff || IsReplaying || TutorialBusy || Puzzle is { Status: not PuzzleStatus.Playing } || SharedView is not null
        || (IsOnline && (Room is null || !Room.IsFull || (Show is null ? _engine.CurrentPlayer != Seat && !Room.CanDealForComputer(Seat) : Seat == Player.None)));

    /// <summary>True when this browser is watching a full room rather than playing.</summary>
    public bool IsSpectator => IsOnline && Room is not null && Seat == Player.None;

    /// <summary>When another player dropped out (their seat is being held), or null.</summary>
    public DateTime? OpponentAwaySince => _online.OpponentAwaySince;

    /// <summary>Whole seconds left before an away opponent's seat is given up.</summary>
    public int OpponentGraceSeconds => _online.OpponentGraceSeconds;

    /// <summary>Who is away: "your opponent" with two at the table, else their name.</summary>
    private string AwayWho => Room is { Seats.Count: > 2 } ? NameOf(_online.AwayOpponent) : "your opponent";

    /// <summary>What the room bar says while another player is away: a countdown, or after a restart, how long their seat is kept.</summary>
    public string OpponentAwayMessage => OpponentGraceSeconds switch
    {
        <= 300 and var s => $"{Capitalise(AwayWho)} lost their connection: holding their seat for {s}s.",
        <= 7200 and var s => $"Waiting for {AwayWho} to come back: their seat is kept for {(s + 59) / 60} minutes.",
        var s => $"Waiting for {AwayWho} to come back: their seat is kept for {(s + 3599) / 3600} hours.",
    };

    private static string Capitalise(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    /// <summary>Empty seats still to fill before the game can go on.</summary>
    public int OnlineSeatsToFill => Room?.EmptySeats ?? 0;

    /// <summary>The host of a room for three or more can put computers in the seats nobody has taken.</summary>
    public bool CanFillWithComputers => IsOnline && Room is { IsFull: false } room && Seat == Player.X && room.Seats.Count > 2;

    /// <summary>Puts computers in the empty seats (the host only); friends who arrive later take them over.</summary>
    public void FillWithComputers() => _online.FillWithComputers();

    /// <summary>This browser's seat in the room bar ("you play X", or "you play 3rd" at a bigger table).</summary>
    public string OnlineSeatLabel => Room is { Seats.Count: > 2 } ? PlayerTurns.SeatLabel(Seat)["Play ".Length..] : Seat == Player.X ? "X" : "O";

    /// <summary>Wrong codes allowed before this page must wait <see cref="CodeGuessWait"/> between tries.</summary>
    internal const int FreeWrongCodes = OnlineSession.FreeWrongCodes;
    internal static readonly TimeSpan CodeGuessWait = OnlineSession.CodeGuessWait;

    /// <summary>Reactions currently floating over the board (newest last).</summary>
    public IReadOnlyList<RoomReaction> Reactions => _online.Reactions;

    /// <summary>Creates a room for the selected game and seats this player as X.</summary>
    public async Task CreateRoomAsync(string? pin = null)
    {
        if (await _online.CreateRoomAsync(SelectedGame, BoardConfig, Difficulty, pin, LeaveRoom) is { } room)
            await AttachRoomAsync(room, Player.X);
    }

    /// <summary>
    /// Plays whoever is waiting for this game (the selected one, unless <paramref name="game"/> names
    /// another), or waits for the next player to ask. Leaves any room this page is in first.
    /// </summary>
    public async Task QuickMatchAsync(GameType? game = null)
    {
        var room = await _online.QuickMatchAsync(
            game,
            SelectedGame,
            HandleGameTypeChangedAsync,
            () => BoardConfig,
            Difficulty,
            LeaveRoom);
        if (room is not null)
            await AttachRoomAsync(room, _online.SeatOfClient(room));
    }

    /// <summary>Games someone is waiting to play with anyone, for the online panel before a room is opened.</summary>
    public IReadOnlyList<GameType> WaitingGames => IsOnline && Room is null ? _online.WaitingGames() : [];

    /// <summary>In a quick match whose game has begun or ended and whose other player has left: offer to look for another.</summary>
    public bool CanFindSomeoneNew => OnlineWaiting && Seat != Player.None && Room is { IsOpen: true } room && room.Engine.MoveHistory.Count > 0;

    /// <summary>The rules a quick match is played by, where the game has a choice (they may be the other player's).</summary>
    public string? QuickMatchRules => Room is { IsOpen: true } room && GameCatalog.Get(room.Engine.GameType).Variants is { Count: > 1 } variants
        && room.Engine.CurrentConfiguration.Variant is var v && v < variants.Count ? variants[v].Name : null;

    private void OnWaitingChanged()
    {
        if (IsOnline && Room is null) _ = DispatchAsync(NotifyStateChanged);
    }

    /// <summary>
    /// While this player was away nobody could be paired with them, so someone else may have started
    /// waiting for the same game. Back again and still alone, join them rather than both wait.
    /// </summary>
    private async Task MatchAgainIfAloneAsync()
    {
        if (_online.ShouldMatchAgainIfAlone() && Room is { } room)
            await QuickMatchAsync(room.Engine.GameType);
    }

    /// <summary>Joins a friend's room by its code (to play if a seat is free, otherwise to watch).</summary>
    public async Task JoinRoomAsync(string? code, string? pin = null, bool fromInvite = false)
    {
        if (_online.JoinRoom(code, pin, fromInvite, LeaveRoom) is { } room)
            await AttachRoomAsync(room, _online.SeatOfClient(room));
    }

    /// <summary>Opens the room an invite link names (<c>/?room=CODE</c>): online mode, then join it.</summary>
    public async Task JoinFromLinkAsync(string? code)
    {
        if (!_online.Available || string.IsNullOrWhiteSpace(code)) return;
        code = code.Trim().ToUpperInvariant();
        if (Room?.Code == code) return; // already there (the refresh rejoin got here first)
        if (Mode != GameMode.Online) await HandleModeChangedAsync(GameMode.Online);
        ShowLobby = false;
        await JoinRoomAsync(code, fromInvite: true);
        await _online.ClearRoomParamAsync();
        NotifyStateChanged();
    }

    /// <summary>The address that opens this room for a friend.</summary>
    public string? InviteLink(string baseUri) => _online.InviteLink(baseUri);

    /// <summary>True for a moment after the invite link was copied.</summary>
    public bool InviteCopied => _online.InviteCopied;

    /// <summary>True when the browser wouldn't copy or share the link, so it is shown to copy by hand.</summary>
    public bool ShowInviteLink => _online.ShowInviteLink;

    /// <summary>Shares the invite link (the phone's share sheet where there is one, else the clipboard).</summary>
    public Task ShareInviteAsync(string baseUri) => _online.ShareInviteAsync(baseUri, SelectedGame);

    /// <summary>Who has offered a rematch in this room (<see cref="Player.None"/> if nobody).</summary>
    public Player RematchOfferedBy => Room?.RematchOfferedBy ?? Player.None;

    /// <summary>True when the other player has asked for a rematch and this player can accept.</summary>
    public bool OpponentOffersRematch => Seat != Player.None && RematchOfferedBy is not Player.None && Room?.HasAgreedToRematch(Seat) == false;

    /// <summary>True when this player has asked for (or agreed to) a rematch and is waiting for the others.</summary>
    public bool RematchPending => Seat != Player.None && Room?.HasAgreedToRematch(Seat) == true;

    /// <summary>Turns down the other player's rematch offer, or withdraws your own.</summary>
    public void DeclineRematch() => _online.DeclineRematch();

    /// <summary>Sends a reaction to everyone in the room.</summary>
    public void SendReaction(string emoji) => _online.SendReaction(emoji);

    private async Task AttachRoomAsync(OnlineRoom room, Player seat)
    {
        EndSharedView();
        ResetSession();
        _cvcScheduler.Cancel();
        ExitReplay();
        EndTutorial();
        EndPuzzle();
        _engine.GameStateChanged -= OnLocalStateChanged;
        _engine = room.Engine;
        await _online.AttachAsync(room, seat, OnRoomSeatsChanged, OnRoomReacted, OnRoomStateChanged);
        ShowRoomGame();
        _resultPersisted = room.Engine.Result != GameResult.InProgress;
        HintIndex = null;
        SelectedSourceIndex = null;
        PendingPromotion = null;
        ValidDestinations = null;
        SyncOnlineNames();
        UseQuestionMemory();
        NotifyStateChanged();
    }

    /// <summary>Leaves the current room (if any) and returns to this browser's own engine.</summary>
    public void LeaveRoom()
    {
        if (Room is null) return;
        _online.Leave(RestoreLocalEngine);
    }

    private void DetachRoom()
    {
        if (_online.Detach() is null) return;
        RestoreLocalEngine();
    }

    private void RestoreLocalEngine()
    {
        _engine = _localEngine;
        _engine.GameStateChanged += OnLocalStateChanged;
    }

    /// <summary>After a refresh or a dropped connection: back into the room this tab was playing in or watching.</summary>
    private async Task TryRejoinRoomAsync()
    {
        if (await _online.TryRejoinRoomAsync() is not { } room) return;
        Mode = GameMode.Online;
        ShowLobby = false;
        await AttachRoomAsync(room, _online.SeatOfClient(room));
        await MatchAgainIfAloneAsync();
    }

    private Task LoadClientIdAsync() => _online.LoadClientIdAsync();

    // A room's events are raised on the circuit that caused them (the other player's move, a reaction):
    // hand them to this circuit's dispatcher. The room doesn't wait for other players' pages to catch up.
    private Task OnRoomStateChanged()
    {
        _ = DispatchAsync(OnGameStateChanged);
        return Task.CompletedTask;
    }

    /// <summary>A new game in the room: it may be a different one (a games night), and it counts afresh.</summary>
    private void FollowRoomGame()
    {
        if (Room is null || _engine.MoveHistory.Count > 0) return;
        _resultPersisted = false;
        ShowRoomGame();
    }

    private void ShowRoomGame()
    {
        SelectedGame = _engine.GameType;
        BoardSize = _engine.CurrentConfiguration.Size;
        PlayerCount = _engine.CurrentConfiguration.Players;
        Variant = _engine.CurrentConfiguration.Variant;
    }

    private void OnRoomSeatsChanged() => _ = DispatchAsync(OnSeatsChanged);
    private void OnRoomReacted(RoomReaction reaction) => _ = DispatchAsync(() => _online.AddReactionAsync(reaction));

    private void OnSeatsChanged()
    {
        _online.FollowSeatOnRematch();
        SyncOnlineNames();
        if (_engine.ComputerStuck) Announcement = MoveProblem;
        NotifyStateChanged();
        _online.StartGraceTickIfNeeded();
    }

    /// <summary>This page's connection dropped (CircuitHandler): hold the seat until it comes back.</summary>
    public void OnConnectionDown() => _online.OnConnectionDown();

    /// <summary>The connection came back: reclaim the seat, or say it was given up.</summary>
    public void OnConnectionUp()
    {
        if (_online.TryResumeConnection(RestoreLocalEngine) && Room is not null)
            _ = DispatchAsync(MatchAgainIfAloneAsync);
    }

    private void SyncOnlineNames()
    {
        if (Room is null) return;
        // The room bar says which side is yours; names stay short so avatar initials read well.
        string Name(Player seat) => Room.IsSeated(seat) || Room.IsComputer(seat) ? Room.NameOf(seat) : "Waiting…";
        PlayerXName = Name(Player.X);
        PlayerOName = Name(Player.O);
        _extraNames.Clear();
        foreach (var seat in Room.Seats.Skip(2)) _extraNames[seat] = Name(seat);
    }

    /// <summary>Plays a move on the live engine, or through the room so it is checked and shared.</summary>
    // This preference lives only in the current player's view until the card is played.
    private (Board Board, int Move)? _quietWeis;
    public bool OfferQuietWeis => _engine.Rules is JassRules && !InputLocked && !IsAiTurn && Mode != GameMode.CvC
        && _engine.Result == GameResult.InProgress && JassRules.CanKeepQuiet(CardTable.Load(_engine.Board));
    public bool QuietWeis
    {
        get => _quietWeis == (_engine.Board, _engine.MoveHistory.Count);
        set => _quietWeis = value ? (_engine.Board, _engine.MoveHistory.Count) : null;
    }

    /// <summary>What to tell the player when their last move failed, or the computer can't move; gone once a move is played.</summary>
    public string? MoveProblem => _engine.ComputerStuck
        ? _engine.CanUndo && !IsOnline && Tutorial is null && Puzzle is null ? "The computer can't move. Undo or start a new game." : "The computer can't move. Start a new game."
        : _moveProblem is { } p && p.At == _engine.MoveHistory.Count ? p.Text : null;
    private (string Text, int At)? _moveProblem;

    /// <summary>
    /// Plays a person's move, however they made it (a click, a button, a drag, by voice). Returns false if the rules
    /// refused one they had offered: a mistake in the rules, which is logged and must not end the page.
    /// </summary>
    private async Task<bool> PlayMoveAsync(int from, int to)
    {
        _moveProblem = null;
        (HintIndex, HintExplanation) = (null, null); // a button takes the hint away, as a tap on the board does
        try
        {
            await SendMoveAsync(from, to);
            return true;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            _logger.LogError(ex, "{Game}, rule set {Variant}: the move {From} to {To} was offered but failed.", _engine.GameType, _engine.Board.Variant, from, to);
            SelectedSourceIndex = null;
            ValidDestinations = null;
            _moveProblem = ("That move isn't possible now. Try another.", _engine.MoveHistory.Count);
            Announcement = _moveProblem.Value.Text;
            NotifyStateChanged();
            return false;
        }
    }

    private async Task SendMoveAsync(int from, int to)
    {
        if (_quietWeis != null)
        {
            if (QuietWeis && CardTable.IsHandCell(from) && OfferQuietWeis) from += JassRules.SilentFrom;
            _quietWeis = null;
        }
        if (IsOnline)
        {
            if (Room is not null) await Room.MoveAsync(Seat, from, to);
            return;
        }
        if (Tutorial is { } tutorial && !tutorial.Allows(from, to))
        {
            SelectedSourceIndex = null;
            ValidDestinations = null;
            await TriggerShakeAsync();
            return;
        }
        await _engine.HumanMove(from, to);
        if (Tutorial is not null) await AdvanceTutorialAsync();
    }
}
