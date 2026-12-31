using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Tutorials;
using BoardGames.App.Core.Puzzles;
using BoardGames.App.Core.Progress;
using BoardGames.App.Infrastructure;
using System.Text.Json;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel : IDisposable
{
    private IGameEngine _engine;              // the live engine: local, or the online room's
    private readonly IGameEngine _localEngine;
    private readonly OnlineRoomService? _rooms;
    private readonly OnlineSession _online;
    private readonly MoveInteraction _moves;
    private readonly PersistenceCoordinator _persistence;
    private string _clientId => _online.ClientId;
    private readonly string _connectionId = Guid.NewGuid().ToString("N"); // this page load
    private readonly IAiPlayer _aiPlayer;
    private readonly IStatsService _statsService;
    private readonly IJSRuntime _js;
    private readonly IBrowserStorage _storage;
    private readonly ILogger<HomeViewModel> _logger;
    private readonly CvcScheduler _cvcScheduler;
    private readonly CameraOverlayManager _cameraOverlay;

    public HomeViewModel(
        IGameEngine engine,
        IAiPlayer aiPlayer,
        IStatsService statsService,
        IBrowserStorage storage,
        IJSRuntime js,
        ILogger<HomeViewModel> logger,
        ILogger<CvcScheduler> cvcLogger,
        ILogger<CameraOverlayManager> cameraLogger,
        OnlineRoomService? rooms = null,
        IProgressService? progress = null)
    {
        _engine = engine;
        _progress = progress;
        _localEngine = engine;
        _rooms = rooms;
        _aiPlayer = aiPlayer;
        _statsService = statsService;
        _js = js;
        _storage = storage;
        _logger = logger;
        _cvcScheduler = new CvcScheduler(cvcLogger);
        _cameraOverlay = new CameraOverlayManager(cameraLogger);
        _online = new OnlineSession(
            rooms,
            storage,
            js,
            Guid.NewGuid().ToString("N"),
            _connectionId,
            DelayAsync,
            _lifetime.Token,
            NotifyStateChanged);
        _moves = new MoveInteraction(js);
        _persistence = new PersistenceCoordinator(storage, statsService, progress);

        _engine.GameStateChanged += OnLocalStateChanged;
        _online.SubscribeWaiting(OnWaitingChanged);
    }

    public event Action? StateChanged;
    public event Func<Task>? StatsRefreshRequested;

    // State properties
    public bool SecretHomeworlds => _engine.GameType == GameType.Homeworlds && HomeworldsRules.SecretGame(_engine.Board);
    public IGameEngine Engine => _engine;
    public GameMode Mode { get; private set; } = GameMode.PvP;

    /// <summary>Which side the human plays against the computer (PvC only).</summary>
    public Player HumanSide { get; private set; } = Player.X;

    public GameType SelectedGame { get; private set; } = GameType.TicTacToe;
    public Difficulty Difficulty { get; private set; } = Difficulty.Medium;
    public int BoardSize { get; private set; } = 3;
    public bool Is3D { get; private set; }
    public bool Is3DSupported => GameCatalog.Get(SelectedGame).Adjustable;
    public bool IsBoardSizeSupported => GameCatalog.Get(SelectedGame).Adjustable;
    public bool ShowShake { get; private set; }
    public bool ShowResetAnim { get; private set; }
    public bool IsAiThinking { get; private set; }
    public bool ShowAiVisualization { get; private set; }
    public string VisualizationMode { get; private set; } = "Heatmap";
    public int StepIndex { get; private set; }
    public bool StepPlay { get; private set; }

    /// <summary>How many players take part (more than two only where the game allows it, and never online).</summary>
    public int PlayerCount { get; private set; } = 2;

    /// <summary>The chosen rules variant, for games that offer several (<see cref="GameDescriptor.Variants"/>).</summary>
    public int Variant { get; private set; }

    /// <summary>The chosen time control, or null for no clock. Played only where <see cref="IsClockSupported"/>.</summary>
    public TimeControl? Clock { get; private set; }

    /// <summary>Clocks are for two players taking turns: not against each other's computers, nor in a lesson or puzzle.</summary>
    public bool IsClockSupported => !GameCatalog.IsHosted(SelectedGame) && Mode != GameMode.CvC && !IsSolo && PlayerCount == 2 && Tutorial is null && Puzzle is null && SharedView is null;

    private TimeControl? ClockFor(GameMode mode, int players) => !IsSolo && !Practice && mode != GameMode.CvC && players == 2 && !GameCatalog.IsHosted(SelectedGame) ? Clock : null;
    public IReadOnlyList<GameVariant> Variants => GameCatalog.Get(SelectedGame).Variants ?? [];
    public bool IsVariantSupported => Variants.Count > 1 && !IsOnline;

    /// <summary>A game played alone (patience): you play it, or watch the computer play it; never online.</summary>
    public bool IsSolo => GameCatalog.IsSolo(SelectedGame);

    public bool IsOnlinePlayable => GameCatalog.IsOnlinePlayable(SelectedGame);

    /// <summary>The player counts the current game offers; the header shows a picker when there is a choice.</summary>
    public IReadOnlyList<int> PlayerCounts => GameCatalog.Get(SelectedGame).PlayerCountsFor(Variant);
    public bool IsPlayerCountSupported => PlayerCounts.Count > 1 && Room is null; // a room keeps the count it was made with

    private BoardConfiguration BoardConfig
    {
        get
        {
            var game = GameCatalog.Get(SelectedGame);
            bool standardLesson = Tutorial is not null && SelectedGame != GameType.OrchardEcho;
            int variant = standardLesson ? 0 : Variant;
            int size = game.Variants is null && Tutorial == null ? BoardSize : game.BoardSizeFor(variant);
            int winLength = game.WinLength ?? size;
            int depth = game.Depth > 1 ? game.Depth : Is3D && Tutorial == null ? size : 1;
            int players = standardLesson ? game.DefaultPlayers : PlayerCount;
            return new BoardConfiguration(size, winLength, depth) { Players = players, Variant = variant, Clock = Tutorial is null && Puzzle is null ? ClockFor(Mode, players) : null };
        }
    }

    public async Task InitializeAsync()
    {
        await InitializeMuteAsync();
        await RefreshProgressAsync();
        _ = NewRewards(); // what was earned before this visit is no news
        await LoadClientIdAsync();
        await LoadGraphicsAsync();
        await LoadTodayAsync();
        await LoadFavouritesAsync();
        await LoadMetAsync();
        await LoadQuestionsAsync();
        AssignAiNamesIfNeeded();
        await LoadShelfAsync();
        await LoadGameStateAsync();
        await LoadGauntletAsync();
        await LoadNightAsync();
        
        // If no game was restored, start a default one
        if (_engine.Board == null || (_engine.MoveHistory.Count == 0 && _engine.Board.GetAvailableMoves().Count == _engine.Board.CellCount))
        {
            await _engine.StartGame(SelectedGame, Mode, Difficulty, BoardConfig);
        }

        // Open on the start screen unless there's a game in progress to come back to.
        ShowLobby = (_engine.MoveHistory?.Count ?? 0) == 0;
        await TryRejoinRoomAsync();
    }

    /// <summary>True while the start screen (a card for every game) replaces the board.</summary>
    public bool ShowLobby { get; private set; }

    /// <summary>Currently open standalone LCD/VFD/Vectrex cartridge inside the unified cabinet wrapper.</summary>
    public BoardGames.App.Core.Handhelds.Handheld? ActiveArcade { get; private set; }

    /// <summary>Opens a handheld, tabletop, or Vectrex cartridge inside the app shell's iframe cabinet.</summary>
    public void OpenArcade(BoardGames.App.Core.Handhelds.Handheld game)
    {
        ActiveArcade = game;
        ShowLobby = false;
        NotifyStateChanged();
    }

    /// <summary>Opens an arcade cartridge by catalog ID (e.g. from /?arcade=id); ignores unknown IDs.</summary>
    public bool OpenArcadeById(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return false;
        var match = BoardGames.App.Core.Handhelds.HandheldCatalog.Every
            .FirstOrDefault(h => string.Equals(h.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));
        if (match is null) return false;
        OpenArcade(match);
        return true;
    }

    /// <summary>Closes the arcade cabinet wrapper and returns to the unified lobby deck.</summary>
    public void CloseArcade()
    {
        ActiveArcade = null;
        ShowLobby = true;
        NotifyStateChanged();
    }

    /// <summary>Shows the start screen.</summary>
    public async Task OpenLobbyAsync()
    {
        ActiveArcade = null;
        if (Practice)
        {
            await LeavePracticeAsync();
            return;
        }
        if (IsWatchingTv)
        {
            await StopTvAsync(); // puts your own game back, on the start screen
            return;
        }
        bool learning = Tutorial != null || Puzzle != null;
        EndTutorial();
        EndPuzzle();
        if (learning) await LoadGameStateAsync();
        if (!IsOnline) await LoadShelfAsync();
        ShowLobby = true;
        NotifyStateChanged();
    }

    /// <summary>
    /// Goes to <paramref name="type"/> from a start-screen card or the header's game menu, leaving the
    /// start screen if it is showing: the current game carries on where it was; any other game starts fresh.
    /// </summary>
    public async Task PlayFromLobbyAsync(GameType type)
    {
        ActiveArcade = null;
        if (IsWatchingTv) await StopTvAsync(); // back to your own settings first
        await NoteRecentAsync(type);
        ShowLobby = false;
        if (type != SelectedGame || Practice || (_engine.Result != GameResult.InProgress && !IsOnline && LocalSeries == null))
            await HandleGameTypeChangedAsync(type);
        else NotifyStateChanged();
        await _js.TryInvokeVoidAsync("scrollTo", 0, 0); // the start screen may have been scrolled far down
    }

    /// <summary>The computer's score for each move in the position, while AI visuals are on and the game is going.</summary>
    private void RefreshAiEvaluations() =>
        // Not where pieces are hidden: the scores come from a search of the real board, secrets and all.
        AiMoveEvaluations = ShowAiVisualization && !IsOnline && _engine.Result == GameResult.InProgress
            && !SecretHomeworlds && !Core.Services.PieceVisibility.HidesInformation(_engine.GameType, _engine.Board.Variant)
            ? _aiPlayer.GetMoveEvaluations(_engine.Board.Clone(), _engine.CurrentPlayer, Difficulty, _engine.Rules)
            : null;

    /// <summary>Whether the start screen shows the world tour instead of the grid of games.</summary>
    public bool ShowTour { get; private set; }

    public void SetShowTour(bool show)
    {
        ShowTour = show;
        NotifyStateChanged();
    }

    /// <summary>
    /// Plays a world-tour stop: against the computer, since a stop is cleared by winning. A game against
    /// the computer already in progress carries on; from hot-seat or computer-vs-computer play it starts afresh.
    /// </summary>
    public async Task PlayTourStopAsync(GameType type)
    {
        if (Mode != GameMode.PvC) await HandleModeChangedAsync(GameMode.PvC);
        await PlayFromLobbyAsync(type);
    }

    /// <summary>
    /// The local engine's changes. Most come from this circuit (a click, the computer's move); a clock
    /// running out comes from its timer, so all are handed to the circuit's dispatcher (inline when
    /// already on it).
    /// </summary>
    private Task OnLocalStateChanged() => DispatchAsync(OnGameStateChanged);

    /// <summary>Chess, Xiangqi or Shogi, with the side to move in check.</summary>
    private bool SideToMoveInCheck() => InCheck(_engine.Board, _engine.CurrentPlayer);

    private bool InCheck(Board board, Player side) =>
        _engine.GameType == GameType.Chess && ChessRules.IsInCheck(board, side)
        || _engine.Rules is PalaceChessRules palace && palace.IsInCheck(board, side)
        || _engine.Rules is HeritageChessRules heritage && heritage.IsInCheck(board, side)
        || _engine.Rules is ShogiRules shogi && shogi.IsInCheck(board, side);

    private async Task OnGameStateChanged()
    {
        try
        {
            _sinceLastMove.Restart();
            FollowRoomGame();
            FollowMarble();
            ExitReplay();
            UpdateHandoff();
            CheckAttempt();
            ComputeSpecialHighlights();
            if (HandOff) Announcement = $"Pass to {NameOf(_engine.CurrentPlayer)}.";
            else AnnounceLastMove();
            if (!ResultHeld) UpdateBanter();
            if (_running.Count == 0) UpdateCommentary();
            if (Puzzle is { Status: PuzzleStatus.Playing } puzzle && puzzle.Update(_engine) == PuzzleStatus.Solved)
                await MarkPuzzleSolvedAsync(puzzle);
            await SaveGameStateAsync();
            await FollowRoundAsync();
            await FollowMoveClockAsync();
            await NoteQuestionsAsync();

            RefreshAiEvaluations();

            if (_engine.Result == GameResult.InProgress && SideToMoveInCheck())
                await PlaySoundAsync("check");

            if (_engine.Result != GameResult.InProgress)
            {
                if (_restoring) return;
                await PersistResultAsync();
                if (!Practice)
                {
                    await RecordGauntletResultAsync();
                    await RecordNightResultAsync();
                    await RecordChallengeAsync();
                }
                if (!ResultHeld) await ShowResultAsync();
            }
            else if (Show is not null && Mode is GameMode.PvP or GameMode.PvC)
            {
                ScheduleShow();
            }
            else if (Mode == GameMode.PvC && IsAiTurn && (Tutorial is null || Tutorial.IsFreePlay) && Puzzle is not { Status: not PuzzleStatus.Playing }) // lessons drive the opponent until free play
            {
                ScheduleComputer(ComputerPause(400));
            }
            else if (IsWatchingTv && _engine.MoveHistory.Count >= TvMoveCap)
            {
                ScheduleNextTvGame("Too long to watch: moved on");
            }
            else if (Mode == GameMode.CvC)
            {
                var lastPlayer = _engine.MoveMovers.Count > 0 ? _engine.MoveMovers[^1] : Player.X;
                if (TryTriggerForkHighlight(lastPlayer))
                    _cameraOverlay.SetCueMessage($"{GetPlayerLabel(lastPlayer)} is setting up a fork", NotifyStateChanged);
                else
                    _cameraOverlay.ClearCueMessage(); // a note about the last move, not one from moves ago
                ScheduleComputer(ComputerPause(_cvcMoveDelay));
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Unhandled exception while updating game state.");
        }
        finally
        {
            NotifyStateChanged();
        }
    }

    private async Task TriggerShakeAsync()
    {
        if (Graphics.ReduceMotion) return;
        ShowShake = true;
        NotifyStateChanged();
        await Task.Delay(500);
        ShowShake = false;
        NotifyStateChanged();
    }

    private void NotifyStateChanged() => StateChanged?.Invoke();

    private void ResetSession()
    {
        LocalSeries = null;
        HandOff = false;
        Practice = false;
        FriendChallenge = null;
        _returnToTv = false;
        _originalMove = null;
        BranchFeedback = null;
    }

    public async Task StartNewGameAsync()
    {
        if (IsOnline)
        {
            // Online "new game" offers a rematch (or accepts one); it starts once both players agree.
            if (Night is { IsOver: true }) Room!.EndNight(Seat); // the night is done: back to ordinary games
            if (Room is not null && Seat != Player.None) await Room.RequestRematchAsync(Seat, SelectedGame, BoardConfig);
            return;
        }

        _cvcScheduler.Cancel();
        bool privateTurn = HandOff;
        if (!_startingSession || LocalSeries is not { Round: > 0 }) _saveId = Guid.NewGuid();
        if (!_startingSession)
        {
            if (LocalSeries != null) AssignAiNamesIfNeeded();
            ResetSession();
        }
        UsedHint = false;
        if (!_startingTutorial) EndTutorial();
        EndPuzzle();
        CancelReview();
        if (SharedView is not null) AssignAiNamesIfNeeded(); // the shared game's names go with it
        EndSharedView();
        if (!privateTurn && !Graphics.ReduceMotion) // with reduced motion the clearing animation doesn't play: don't wait for it
        {
            ShowResetAnim = true;
            NotifyStateChanged();
            await Task.Delay(350);
            ShowResetAnim = false;
        }
        EndTv(); // a new game of your own: TV is over
        VoiceFeedback = null;
        _moveProblem = null;
        if (!_gauntletStarting) await DropGauntletAsync(); // and so is the gauntlet, unless this is its next game
        // Starting a night's game over (a misclick, a false start) keeps the night; another game ends it.
        if (!_nightStarting && !(_nightPlaying && Mode == GameMode.PvP && SelectedGame == _night?.Current && PlayerCount == _night.Players.Count)) await DropNightAsync();
        _cvcScheduler.Cancel();
        _cvcScheduler.ClearPause(); // a new game plays
        _cameraOverlay.Reset();
        await StopConfettiAsync();
        _resultPersisted = false;
        RetryNote = null;
        _cvcMoveDelay = CvcStartDelay;
        
        HintIndex = null;
        SelectedSourceIndex = null;
        PendingPromotion = null;
        ValidDestinations = null;
        HintExplanation = null;
        AiMoveEvaluations = null;
        ForkCells = null;
        BlockCells = null;
        DrawCells = null;

        _engine.HumanSide = HumanSide;
        await _engine.StartGame(SelectedGame, Mode, Difficulty, BoardConfig);

        if (Mode == GameMode.CvC)
            ScheduleComputer(_cvcMoveDelay);
        else if (IsAiTurn && Tutorial is null)
            ScheduleComputer(600);
        
        NotifyStateChanged();
    }

    public async Task HandleModeChangedAsync(GameMode mode)
    {
        if (IsSolo && mode is GameMode.PvP or GameMode.Online) mode = GameMode.PvC; // played alone: "Play" is the computer-free PvC
        if (mode != GameMode.Online) LeaveRoom();
        EndTv();
        await DropGauntletAsync();
        if (!_nightStarting) await DropNightAsync();
        EndTutorial();
        EndPuzzle();
        Mode = mode;
        _cameraOverlay.Reset(); // CvC's camera notes don't belong to other modes
        if (mode == GameMode.Online)
        {
            ResetSession();
            // Show the lobby; the game starts when a room is created or joined.
            _cvcScheduler.Cancel();
            _cvcScheduler.ClearPause();
            OnlineError = null;
            NotifyStateChanged();
            return;
        }
        AssignAiNamesIfNeeded(); // computer names, or back to the saved PvP names
        await StartNewGameAsync();
    }

    /// <summary>What everyone may see of a finished game: the record, the tune, and what comes next.</summary>
    private async Task ShowResultAsync()
    {
        if (StatsRefreshRequested != null)
            await StatsRefreshRequested();
        await CelebrateAsync();

        if (IsWatchingTv)
        {
            ScheduleNextTvGame(ResultTitle);
        }
        else if (Mode == GameMode.CvC)
        {
            var dramaticHold = _dramaticWinPending;
            _cvcMoveDelay = Math.Max(CvcMinDelay, (int)(_cvcMoveDelay * CvcDecayFactor));
            var resultLabel = SecretHomeworlds || _engine.Result.IsShared() || _engine.EncajeLoser() != Player.None ? ResultTitle : _engine.Result.IsWin() ? $"{GetPlayerLabel(_engine.Result.Winner())} wins" : "A draw";
            _cameraOverlay.SetCueMessage($"{resultLabel}. Next game shortly", NotifyStateChanged);

            if (dramaticHold && _engine.Result.IsWin())
                _cameraOverlay.ShowVictory("Victory!", $"{resultLabel}. Next game shortly", VictoryHoldDurationMs, NotifyStateChanged);

            ScheduleCvcRestart(dramaticHold);
        }
    }

    /// <summary>The tune, confetti and shake at the end of a game.</summary>
    private async Task CelebrateAsync()
    {
        if (SharedView is not null) return; // someone else's finished game, opened to look at: nothing to celebrate
        if (_engine.Result.IsWin())
        {
            string sound = ResultSound();
            await PlaySoundAsync(sound);
            if (sound == "loss" && _engine.EncajeLoser() != Player.None) return; // nobody won, and you lost
            if (!Graphics.ReduceMotion && !(IsSolo && _engine.Result == GameResult.OWins))
            {
                await _js.TryInvokeVoidAsync("tttEffects.triggerConfetti");
                await TriggerShakeAsync();
            }
        }
        else if (_engine.Result == GameResult.SharedLoss) await PlaySoundAsync("loss");
        else if (_engine.Result == GameResult.Draw)
        {
            await PlaySoundAsync("draw");
            await TriggerShakeAsync();
        }
    }

    /// <summary>Plays a cue from sound.js in the current game's style ("move", "win", "loss", "check"…).</summary>
    private Task<bool> PlaySoundAsync(string name) => _js.TryInvokeVoidAsync("tttSound.play", name, SelectedGame.ToString());

    /// <summary>
    /// "win", or "loss" when the side you play lost: against the computer, or online. In PvP and CvC
    /// every result is somebody's win.
    /// </summary>
    private string ResultSound()
    {
        Player? me = Mode == GameMode.PvC ? HumanSide : Mode == GameMode.Online && Seat != Player.None ? Seat : null;
        return me is null || _engine.WonBy(me.Value) ? "win" : "loss";
    }

    /// <summary>Choose which side the human plays against the computer, then start a new game.</summary>
    public async Task HandleHumanSideChangedAsync(Player side)
    {
        EndTutorial();
        EndPuzzle();
        HumanSide = PlayerTurns.InPlay(PlayerCount).Contains(side) && !IsSolo ? side : Player.X;
        AssignAiNamesIfNeeded();
        await StartNewGameAsync();
    }

    /// <summary>Choose how many play (games for more than two), then start a new game.</summary>
    public async Task HandlePlayerCountChangedAsync(int players)
    {
        if (players == PlayerCount || !PlayerCounts.Contains(players)) return;
        EndTutorial();
        EndPuzzle();
        PlayerCount = players;
        // Keep the human's seat if it is still at the table.
        if (!PlayerTurns.InPlay(PlayerCount).Contains(HumanSide)) HumanSide = Player.X;
        AssignAiNamesIfNeeded();
        await StartNewGameAsync();
    }

    /// <summary>Choose a time control ("5+3"), or none, then start a new game.</summary>
    public async Task HandleClockChangedAsync(string? name)
    {
        var clock = TimeControl.Parse(name);
        if (clock == Clock || Room is not null) return;
        EndTutorial();
        EndPuzzle();
        Clock = clock;
        await StartNewGameAsync();
    }

    /// <summary>Choose a game's rules variant, then start a new game.</summary>
    public async Task HandleVariantChangedAsync(int variant)
    {
        if (variant == Variant || variant < 0 || variant >= Variants.Count) return;
        EndTutorial();
        EndPuzzle();
        Variant = variant;
        BoardSize = GameCatalog.Get(SelectedGame).BoardSizeFor(variant);
        if (!PlayerCounts.Contains(PlayerCount)) // rules for another number of players
        {
            PlayerCount = PlayerCounts.Contains(GameCatalog.Get(SelectedGame).DefaultPlayers) ? GameCatalog.Get(SelectedGame).DefaultPlayers : PlayerCounts.Min();
            if (!PlayerTurns.InPlay(PlayerCount).Contains(HumanSide)) HumanSide = Player.X;
            AssignAiNamesIfNeeded();
        }
        await StartNewGameAsync();
    }

    public async Task HandleGameTypeChangedAsync(GameType type)
    {
        SelectGame(type);
        await StartNewGameAsync();
    }

    /// <summary>Puts <paramref name="type"/> on the table at its usual settings, without starting it yet.</summary>
    private void SelectGame(GameType type)
    {
        EndTutorial();
        EndPuzzle();
        CancelReview();
        ShowLobby = false;
        var game = GameCatalog.Get(type);
        SelectedGame = type;
        RefreshPvpNames(); // White and Black in Chess, Blue and Red in Backgammon…
        Variant = 0;
        BoardSize = game.BoardSize;
        if (!game.Adjustable) Is3D = false;
        if (game.Solo)
        {
            // Played alone: you take the cards (X), never online, and "PvP" means the same as playing.
            if (Mode == GameMode.Online) LeaveRoom();
            if (Mode is GameMode.PvP or GameMode.Online) Mode = GameMode.PvC;
            HumanSide = Player.X;
        }
        if (!game.PlayerCountsFor(Variant).Contains(PlayerCount))
        {
            PlayerCount = game.DefaultPlayers;
            if (HumanSide > Player.O) HumanSide = Player.X;
            AssignAiNamesIfNeeded();
        }
    }

    public async Task HandleBoardSizeChangedAsync(int size)
    {
        if (size == BoardSize || !IsBoardSizeSupported) return;
        BoardSize = size;
        await StartNewGameAsync();
    }

    public async Task Handle3DToggledAsync(bool is3D)
    {
        if (is3D == Is3D || !Is3DSupported) return;
        Is3D = is3D;
        if (!Is3D) IsPerspective = false;
        await StartNewGameAsync();
    }

    public async Task HandleDifficultyChangedAsync(Difficulty difficulty)
    {
        EndTutorial();
        EndPuzzle();
        Difficulty = difficulty;
        Personality = null; // the plain levels
        MatchLevel = false;
        ApplyPersonality();
        await StartNewGameAsync();
    }

    public void Dispose()
    {
        _lifetime.Cancel(); // stops replay, step play, reactions and countdowns, and refuses dispatched work
        _online.Dispose();
        _engine = _localEngine;
        _engine.GameStateChanged -= OnLocalStateChanged;
        _cvcScheduler.Dispose();
        _cameraOverlay.Dispose();
    }
}
