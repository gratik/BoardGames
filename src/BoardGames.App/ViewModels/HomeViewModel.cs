using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Tutorials;
using BoardGames.App.Core.Puzzles;
using BoardGames.App.Core.Progress;
using System.Text.Json;

namespace BoardGames.App.ViewModels;

public sealed class HomeViewModel : IDisposable
{
    private IGameEngine _engine;              // the live engine: local, or the online room's
    private readonly IGameEngine _localEngine;
    private readonly OnlineRoomService? _rooms;
    private string _clientId = Guid.NewGuid().ToString("N"); // replaced by the browser's stored id on load
    private readonly string _connectionId = Guid.NewGuid().ToString("N"); // this page load
    private readonly IAiPlayer _aiPlayer;
    private readonly IStatsService _statsService;
    private readonly IJSRuntime _js;
    private readonly ILogger<HomeViewModel> _logger;
    private readonly CvcScheduler _cvcScheduler;
    private readonly CameraOverlayManager _cameraOverlay;

    public HomeViewModel(
        IGameEngine engine,
        IAiPlayer aiPlayer,
        IStatsService statsService,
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
        _logger = logger;
        _cvcScheduler = new CvcScheduler(cvcLogger);
        _cameraOverlay = new CameraOverlayManager(cameraLogger);

        _engine.GameStateChanged += OnGameStateChanged;
    }

    public event Action? StateChanged;
    public event Func<Task>? StatsRefreshRequested;

    // State properties
    public IGameEngine Engine => _engine;
    public GameMode Mode { get; private set; } = GameMode.PvP;

    /// <summary>Which side the human plays against the computer (PvC only).</summary>
    public Player HumanSide { get; private set; } = Player.X;

    /// <summary>True when the computer should make the next move.</summary>
    private bool IsAiTurn => _engine.Result == GameResult.InProgress
        && (Mode == GameMode.CvC || (Mode == GameMode.PvC && _engine.CurrentPlayer != HumanSide));
    public GameType SelectedGame { get; private set; } = GameType.TicTacToe;
    public Difficulty Difficulty { get; private set; } = Difficulty.Medium;
    public int BoardSize { get; private set; } = 3;
    public bool Is3D { get; private set; }
    public bool Is3DSupported => GameCatalog.Get(SelectedGame).Adjustable;
    public bool IsBoardSizeSupported => GameCatalog.Get(SelectedGame).Adjustable;
    public bool IsPerspective { get; private set; }
    public int PerspectiveRotationX { get; private set; } = 45;
    public int PerspectiveRotationZ { get; private set; } = -35;
    public int PerspectiveSpacing { get; private set; } = -140;
    public bool Muted { get; private set; }
    public bool ShowHelp { get; private set; }
    public bool ShowShake { get; private set; }
    public bool ShowResetAnim { get; private set; }
    public bool IsAiThinking { get; private set; }
    public bool ShowAiVisualization { get; private set; }
    public string VisualizationMode { get; private set; } = "Heatmap";
    public int StepIndex { get; private set; }
    public bool StepPlay { get; private set; }
    public string PlayerXName { get; private set; } = "Player X";
    public string PlayerOName { get; private set; } = "Player O";
    public string PlayerXColor { get; private set; } = "#1976d2";
    public string PlayerOColor { get; private set; } = "#d32f2f";
    public int? HintIndex { get; private set; }
    public int? SelectedSourceIndex { get; private set; }
    public IReadOnlyList<int>? ValidDestinations { get; private set; }
    public int? HoveredIndex { get; private set; }
    public IReadOnlyList<int>? HoveredValidDestinations { get; private set; }
    public string? HintExplanation { get; private set; }
    public IReadOnlyList<AiMoveEvaluation>? AiMoveEvaluations { get; private set; }
    public IReadOnlyList<int>? ForkCells { get; private set; }
    public IReadOnlyList<int>? BlockCells { get; private set; }
    public IReadOnlyList<int>? DrawCells { get; private set; }

    public string CameraOverlayClass => _cameraOverlay.ShowCameraFlash ? "active flash" : _cameraOverlay.ShowVictoryHold ? "active hold" : string.Empty;
    public bool CameraOverlayActive => _cameraOverlay.ShowCameraFlash || _cameraOverlay.ShowVictoryHold;
    public string? CameraCueMessage => _cameraOverlay.CueMessage;
    public string? CameraOverlayText => _cameraOverlay.OverlayText;

    private BoardConfiguration BoardConfig
    {
        get
        {
            var game = GameCatalog.Get(SelectedGame);
            int winLength = game.WinLength ?? BoardSize;
            int depth = game.Depth > 1 ? game.Depth : Is3D ? BoardSize : 1;
            return new BoardConfiguration(BoardSize, winLength, depth);
        }
    }
    private bool _resultPersisted;
    private int _cvcMoveDelay = 600;
    private bool _dramaticWinPending;

    private const int CvcStartDelay = 600;
    private const int CvcMinDelay = 30;
    private const double CvcDecayFactor = 0.75;
    private const int CameraFlashDurationMs = 1400;
    private const int VictoryHoldDurationMs = 1000;
    private const int DramaticHoldBonusMs = 600;

    private static readonly string[] AiNames =
    [
        "AIDEN", "NEXUS", "CIPHER", "ORION", "VERTEX",
        "AXIOM", "PULSE", "ECHO", "NOVA", "ZENITH",
        "QUBIT", "LYRA", "TITAN", "VEGA", "HELIX",
        "ARGO", "SYREN", "OBERON", "KIRA", "DRACO"
    ];

    private record GameState(GameType GameType, GameMode Mode, Difficulty Difficulty, int Size, int WinLength, int Depth, List<int> History, bool IsPerspective = false, int RotX = 45, int RotZ = -35, int Spacing = -140, Player HumanSide = Player.X);

    public async Task InitializeAsync()
    {
        await InitializeMuteAsync();
        await RefreshProgressAsync();
        await LoadClientIdAsync();
        await LoadGraphicsAsync();
        AssignAiNamesIfNeeded();
        await LoadGameStateAsync();
        
        // If no game was restored, start a default one
        if (_engine.Board == null || _engine.Board.GetAvailableMoves().Count == _engine.Board.CellCount)
        {
            await _engine.StartGame(SelectedGame, Mode, Difficulty, BoardConfig);
        }

        // Open on the start screen unless there's a game in progress to come back to.
        ShowLobby = (_engine.MoveHistory?.Count ?? 0) == 0;
        await TryRejoinRoomAsync();
    }

    /// <summary>True while the start screen (a card for every game) replaces the board.</summary>
    public bool ShowLobby { get; private set; }

    /// <summary>Shows the start screen.</summary>
    public void OpenLobby()
    {
        EndTutorial();
        EndPuzzle();
        ShowLobby = true;
        NotifyStateChanged();
    }

    /// <summary>
    /// Leaves the start screen for <paramref name="type"/>: the current game carries on where it was;
    /// any other game starts fresh.
    /// </summary>
    public async Task PlayFromLobbyAsync(GameType type)
    {
        ShowLobby = false;
        if (type != SelectedGame) await HandleGameTypeChangedAsync(type);
        else NotifyStateChanged();
    }

    private async Task OnGameStateChanged()
    {
        try
        {
            ExitReplay();
            ComputeSpecialHighlights();
            AnnounceLastMove();
            if (Puzzle is { Status: PuzzleStatus.Playing } puzzle && puzzle.Update(_engine) == PuzzleStatus.Solved)
                await MarkPuzzleSolvedAsync(puzzle.Puzzle);
            await SaveGameStateAsync();

            if (ShowAiVisualization && _engine.Result == GameResult.InProgress)
            {
                AiMoveEvaluations = _aiPlayer.GetMoveEvaluations(_engine.Board.Clone(), _engine.CurrentPlayer, Difficulty, _engine.Rules);
            }
            else
            {
                AiMoveEvaluations = null;
            }

            if (_engine.Result != GameResult.InProgress)
            {
                await PersistResultAsync();
                if (StatsRefreshRequested != null)
                    await StatsRefreshRequested();

                if (_engine.Result == GameResult.XWins || _engine.Result == GameResult.OWins)
                {
                    await _js.InvokeVoidAsync("tttSound.play", "win");
                    if (!Graphics.ReduceMotion)
                    {
                        await _js.InvokeVoidAsync("tttEffects.triggerConfetti");
                        await TriggerShakeAsync();
                    }
                }
                else if (_engine.Result == GameResult.Draw)
                {
                    await _js.InvokeVoidAsync("tttSound.play", "draw");
                    await TriggerShakeAsync();
                }

                if (Mode == GameMode.CvC)
                {
                    var dramaticHold = _dramaticWinPending;
                    _cvcMoveDelay = Math.Max(CvcMinDelay, (int)(_cvcMoveDelay * CvcDecayFactor));
                    var resultLabel = _engine.Result switch
                    {
                        GameResult.XWins => GetPlayerLabel(Player.X),
                        GameResult.OWins => GetPlayerLabel(Player.O),
                        _ => "Draw"
                    };
                    _cameraOverlay.SetCueMessage($"Camera hold: {resultLabel} – next cycle {_cvcMoveDelay}ms", NotifyStateChanged);

                    if (dramaticHold && (_engine.Result == GameResult.XWins || _engine.Result == GameResult.OWins))
                        _cameraOverlay.ShowVictory("Victory hold", $"Camera hold: {resultLabel} wins", VictoryHoldDurationMs, NotifyStateChanged);

                    ScheduleCvcRestart(dramaticHold);
                }
            }
            else if (Mode == GameMode.PvC && IsAiTurn && (Tutorial is null || Tutorial.IsFreePlay) && Puzzle is not { Status: not PuzzleStatus.Playing }) // lessons drive the opponent until free play
            {
                _cvcScheduler.Schedule(400, TriggerAiMoveWithIndicatorAsync);
            }
            else if (Mode == GameMode.CvC)
            {
                var lastPlayer = _engine.CurrentPlayer == Player.X ? Player.O : Player.X;
                if (TryTriggerForkHighlight(lastPlayer))
                    _cameraOverlay.SetCueMessage($"{GetPlayerLabel(lastPlayer)} is setting up a fork", NotifyStateChanged);
                _cvcScheduler.Schedule(_cvcMoveDelay, TriggerAiMoveWithIndicatorAsync);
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

    public async Task StartNewGameAsync()
    {
        if (IsOnline)
        {
            // Online "new game" is a rematch in the shared room (no room yet: the lobby is showing).
            if (Room is not null && Seat != Player.None) await Room.RestartAsync(SelectedGame, BoardConfig);
            return;
        }

        if (!_startingTutorial) EndTutorial();
        EndPuzzle();
        ShowResetAnim = true;
        NotifyStateChanged();
        await Task.Delay(350);
        ShowResetAnim = false;
        _cvcScheduler.Cancel();
        _cameraOverlay.Cancel();
        _resultPersisted = false;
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
            _cvcScheduler.Schedule(_cvcMoveDelay, TriggerAiMoveWithIndicatorAsync);
        else if (IsAiTurn && Tutorial is null)
            _cvcScheduler.Schedule(600, TriggerAiMoveWithIndicatorAsync);
        
        NotifyStateChanged();
    }

    public async Task InitializeMuteAsync()
    {
        try
        {
            var mutedStr = await _js.InvokeAsync<string>("localStorage.getItem", "ttt_muted");
            Muted = mutedStr?.ToLowerInvariant() == "true";
            AmbientOn = await _js.InvokeAsync<string?>("localStorage.getItem", "bg_ambient") != "off";
        }
        catch { }
    }

    /// <summary>The backdrop's ambient soundscape (its own switch; Mute silences it too).</summary>
    public bool AmbientOn { get; private set; } = true;

    public async Task ToggleAmbientAsync()
    {
        AmbientOn = !AmbientOn;
        try { await _js.InvokeVoidAsync("bgAmbience.setEnabled", AmbientOn); }
        catch (Exception ex) when (ex is JSException or InvalidOperationException) { }
        NotifyStateChanged();
    }

    public async Task ToggleMuteAsync()
    {
        Muted = !Muted;
        try
        {
            await _js.InvokeVoidAsync("localStorage.setItem", "ttt_muted", Muted.ToString().ToLowerInvariant());
            await _js.InvokeVoidAsync("bgAmbience.refresh");
        }
        catch { }
        NotifyStateChanged();
    }

    public void ToggleHelp()
    {
        ShowHelp = !ShowHelp;
        NotifyStateChanged();
    }

    /// <summary>A chess pawn move to the last rank waiting for the player to pick a piece.</summary>
    public (int From, int To)? PendingPromotion { get; private set; }

    public async Task PromoteAsync(PieceType piece)
    {
        if (PendingPromotion is not { } move) return;
        PendingPromotion = null;
        await PlayMoveAsync(move.From, ChessRules.PromotionMove(move.To, piece));
        NotifyStateChanged();
    }

    public void CancelPromotion()
    {
        PendingPromotion = null;
        NotifyStateChanged();
    }

    /// <summary>Destinations that are real cells (chess under-promotions are encoded beyond the board).</summary>
    private IReadOnlyList<int> OnBoard(IReadOnlyList<int> destinations) =>
        destinations.Where(d => d < _engine.Board.CellCount).ToList();

    public async Task HandleHumanMoveAsync(int index)
    {
        if (_engine.Result != GameResult.InProgress || Mode == GameMode.CvC) return;
        if (IsAiTurn || InputLocked) return;

        HintIndex = null;
        HintExplanation = null;
        AiMoveEvaluations = null;
        HoveredIndex = null;
        HoveredValidDestinations = null;

        var availableMoves = _engine.GetAvailableMoves();

        // Some actions can also be triggered from the board (clicking Backgammon's dice rolls them).
        if (Actions.FirstOrDefault(a => a.Cell == index) is { } cellAction)
        {
            await PerformActionAsync(cellAction);
            return;
        }

        // Tic-Tac-Toe or other placement games (from == -1)
        if (availableMoves.Contains(-1))
        {
            await PlayMoveAsync(-1, index);
        }
        else // Movement games
        {
            if (SelectedSourceIndex == null)
            {
                if (availableMoves.Contains(index))
                {
                    SelectedSourceIndex = index;
                    ValidDestinations = OnBoard(_engine.GetValidDestinations(index));
                    AnnounceSelection(index);
                    NotifyStateChanged();
                    return;
                }
            }
            else
            {
                var destinations = _engine.GetValidDestinations(SelectedSourceIndex.Value);
                // Chess: a pawn reaching the last rank offers under-promotions; ask which piece first.
                if (_engine.GameType == GameType.Chess && destinations.Contains(index + ChessRules.PromotionStride))
                {
                    PendingPromotion = (SelectedSourceIndex.Value, index);
                    SelectedSourceIndex = null;
                    ValidDestinations = null;
                    NotifyStateChanged();
                    return;
                }
                if (destinations.Contains(index))
                {
                    await PlayMoveAsync(SelectedSourceIndex.Value, index);
                    SelectedSourceIndex = null;
                    ValidDestinations = null;
                }
                else
                {
                    // If clicked another own piece, re-select
                    if (availableMoves.Contains(index))
                    {
                        SelectedSourceIndex = index;
                        ValidDestinations = OnBoard(_engine.GetValidDestinations(index));
                        AnnounceSelection(index);
                    }
                    else
                    {
                        SelectedSourceIndex = null;
                        ValidDestinations = null;
                    }
                    NotifyStateChanged();
                    return;
                }
            }
        }

        await _js.InvokeVoidAsync("tttSound.play", "move");
        // The computer's reply is scheduled from OnGameStateChanged once it is actually its turn
        // (turns don't always alternate: passes, multi-click Code Breaker guesses, ...).
    }

    public void HandleHoverStart(int index)
    {
        if (_engine.Result != GameResult.InProgress || Mode == GameMode.CvC) return;
        if (IsAiTurn || InputLocked) return;

        HoveredIndex = index;
        var availableMoves = _engine.GetAvailableMoves() ?? Array.Empty<int>();
        
        if (!availableMoves.Contains(-1)) // Movement game
        {
             if (availableMoves.Contains(index))
             {
                 HoveredValidDestinations = OnBoard(_engine.GetValidDestinations(index));
             }
             else
             {
                 HoveredValidDestinations = null;
             }
        }
        else // Placement game
        {
            var destinations = _engine.GetValidDestinations(-1);
            HoveredValidDestinations = destinations.Contains(index)
                ? new List<int> { index }
                : null;
        }
        NotifyStateChanged();
    }

    public void HandleHoverEnd()
    {
        if (HoveredIndex == null) return;
        HoveredIndex = null;
        HoveredValidDestinations = null;
        NotifyStateChanged();
    }

    public async Task HandleUndoMoveAsync()
    {
        if (!_engine.CanUndo || IsOnline || Tutorial is not null || Puzzle is not null) return;
        IsAiThinking = false;
        _cvcScheduler.Cancel();
        await _engine.UndoMove();
        NotifyStateChanged();
    }

    private async Task TriggerAiMoveWithIndicatorAsync()
    {
        if (!IsAiTurn) return;
        
        IsAiThinking = true;
        NotifyStateChanged();
        
        try
        {
            await _engine.TriggerAiMove();
        }
        finally
        {
            IsAiThinking = false;
            NotifyStateChanged();
        }
    }

    public async Task HandleModeChangedAsync(GameMode mode)
    {
        if (mode != GameMode.Online) LeaveRoom();
        EndTutorial();
        EndPuzzle();
        Mode = mode;
        if (mode == GameMode.Online)
        {
            // Show the lobby; the game starts when a room is created or joined.
            _cvcScheduler.Cancel();
            OnlineError = null;
            NotifyStateChanged();
            return;
        }
        if (mode != GameMode.PvP) AssignAiNamesIfNeeded(); // keep custom PvP names
        await StartNewGameAsync();
    }

    /// <summary>What the human should do next in games with a setup phase (fleet placement, code setting).</summary>
    public string? PhaseHint =>
        Mode != GameMode.CvC && !IsAiTurn && !InputLocked && _engine.Result == GameResult.InProgress
            ? (_engine.Rules as BoardGames.App.Core.Interfaces.IPhaseDescriber)?.DescribePhase(_engine.Board, _engine.CurrentPlayer)
            : null;

    /// <summary>
    /// Buttons the rules offer the human right now (Pass, Roll dice, Random fleet…), from
    /// <see cref="BoardGames.App.Core.Interfaces.IGameActions"/>. Empty while the computer is to move.
    /// </summary>
    public IReadOnlyList<GameAction> Actions =>
        Mode != GameMode.CvC && !IsAiTurn && !InputLocked && _engine.Result == GameResult.InProgress
        && _engine.Rules is BoardGames.App.Core.Interfaces.IGameActions provider
            ? provider.GetActions(_engine.Board, _engine.CurrentPlayer)
            : [];

    /// <summary>Plays an action's move, if it is still legal (the button may be from an older render).</summary>
    public async Task PerformActionAsync(GameAction action)
    {
        if (Mode == GameMode.CvC || IsAiTurn || InputLocked || _engine.Result != GameResult.InProgress) return;
        if (!_engine.GetValidDestinations(action.From).Contains(action.To)) return;
        SelectedSourceIndex = null;
        ValidDestinations = null;
        await PlayMoveAsync(action.From, action.To);
        await _js.InvokeVoidAsync("tttSound.play", "move");
    }

    /// <summary>Friendly name for a side in the current game, used by the "play as" picker.</summary>
    public string SideLabel(Player side) => GameCatalog.SideLabel(SelectedGame, side);

    /// <summary>Choose which side the human plays against the computer, then start a new game.</summary>
    public async Task HandleHumanSideChangedAsync(Player side)
    {
        EndTutorial();
        EndPuzzle();
        HumanSide = side == Player.O ? Player.O : Player.X;
        AssignAiNamesIfNeeded();
        await StartNewGameAsync();
    }

    public async Task HandleGameTypeChangedAsync(GameType type)
    {
        EndTutorial();
        EndPuzzle();
        ShowLobby = false;
        var game = GameCatalog.Get(type);
        SelectedGame = type;
        BoardSize = game.BoardSize;
        if (!game.Adjustable) Is3D = false;
        await StartNewGameAsync();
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

    public void HandlePerspectiveToggled(bool value)
    {
        IsPerspective = value;
        NotifyStateChanged();
    }

    public void HandlePerspectiveRotationXChanged(int value)
    {
        PerspectiveRotationX = value;
        NotifyStateChanged();
    }

    public void HandlePerspectiveRotationZChanged(int value)
    {
        PerspectiveRotationZ = value;
        NotifyStateChanged();
    }

    public void HandlePerspectiveSpacingChanged(int value)
    {
        PerspectiveSpacing = value;
        NotifyStateChanged();
    }

    public void HandlePerspectiveReset()
    {
        PerspectiveRotationX = 45;
        PerspectiveRotationZ = -35;
        PerspectiveSpacing = -140;
        NotifyStateChanged();
    }

    public async Task HandleDifficultyChangedAsync(Difficulty difficulty)
    {
        EndTutorial();
        EndPuzzle();
        Difficulty = difficulty;
        await StartNewGameAsync();
    }

    public void HandleHintRequested()
    {
        if (Mode != GameMode.PvC || _engine.Result != GameResult.InProgress)
            return;

        var move = _aiPlayer.ChooseMove(_engine.Board.Clone(), _engine.CurrentPlayer, Difficulty, _engine.Rules);
        HintIndex = move % 10000 % _engine.Board.CellCount;
        HintExplanation = Difficulty switch
        {
            Difficulty.Hard => "This move is optimal according to AI analysis.",
            Difficulty.Medium => "This move is a strong strategic choice.",
            _ => "This move is chosen to keep the game interesting."
        };
        NotifyStateChanged();
    }

    // ── Screen-reader announcements ─────────────────────────────────

    /// <summary>The latest move, selection or result, read out by a polite live region.</summary>
    public string? Announcement { get; private set; }

    /// <summary>Escape on the board: drop the selected piece.</summary>
    public void ClearSelection()
    {
        if (SelectedSourceIndex is null && PendingPromotion is null) return;
        SelectedSourceIndex = null;
        ValidDestinations = null;
        PendingPromotion = null;
        Announcement = "Selection cleared.";
        NotifyStateChanged();
    }

    private void AnnounceSelection(int index)
    {
        var board = _engine.Board;
        var what = CellDescription.Describe(_engine.GameType, index, board.Size, board[index], board.GetPiece(index), board.GetCount(index));
        int n = ValidDestinations?.Count ?? 0;
        Announcement = $"Selected {what}. {(n == 1 ? "1 move" : $"{n} moves")}.";
    }

    private void AnnounceLastMove()
    {
        var notations = _engine.MoveNotations;
        if (notations.Count == 0)
        {
            Announcement = _engine.Result == GameResult.InProgress ? $"New game of {GameCatalog.DisplayName(SelectedGame)}." : null;
            return;
        }
        var mover = _engine.MoveMovers[^1] == Player.X ? PlayerXName : PlayerOName;
        var text = $"{mover}: {notations[^1]}.";
        text += _engine.Result switch
        {
            GameResult.XWins => $" {PlayerXName} wins{(_engine.ResultReason is { } r ? $" ({r})" : "")}.",
            GameResult.OWins => $" {PlayerOName} wins{(_engine.ResultReason is { } r ? $" ({r})" : "")}.",
            GameResult.Draw => " It's a draw.",
            _ when Mode == GameMode.PvP => $" {(_engine.CurrentPlayer == Player.X ? PlayerXName : PlayerOName)} to move.",
            _ => _engine.CurrentPlayer == ViewerSide && Mode != GameMode.CvC ? " Your turn." : "",
        };
        Announcement = text;
    }

    public void ClearHint()
    {
        HintIndex = null;
        HintExplanation = null;
        NotifyStateChanged();
    }

    public void HandleVisualizationModeChanged(string mode)
    {
        VisualizationMode = mode;
        StepIndex = 0;
        StepPlay = false;
        NotifyStateChanged();
    }

    public void HandleStepIndexChanged(int index)
    {
        if (AiMoveEvaluations is null || AiMoveEvaluations.Count == 0) return;
        StepIndex = Math.Max(0, Math.Min(index, AiMoveEvaluations.Count - 1));
        NotifyStateChanged();
    }

    public void HandleStepPlayChanged(bool play)
    {
        StepPlay = play;
        if (play) StartStepPlayLoop();
        NotifyStateChanged();
    }

    private async void StartStepPlayLoop()
    {
        while (StepPlay && AiMoveEvaluations != null && StepIndex < AiMoveEvaluations.Count - 1)
        {
            await Task.Delay(700);
            if (!StepPlay) break;
            StepIndex++;
            NotifyStateChanged();
        }
        StepPlay = false;
        NotifyStateChanged();
    }

    public async Task SetPlayerXNameAsync(string name) { PlayerXName = name; await SavePlayerPrefsAsync(); NotifyStateChanged(); }
    public async Task SetPlayerONameAsync(string name) { PlayerOName = name; await SavePlayerPrefsAsync(); NotifyStateChanged(); }
    public async Task SetPlayerXColorAsync(string color) { PlayerXColor = color; await SavePlayerPrefsAsync(); NotifyStateChanged(); }
    public async Task SetPlayerOColorAsync(string color) { PlayerOColor = color; await SavePlayerPrefsAsync(); NotifyStateChanged(); }
    public void SetShowAiVisualization(bool value) { ShowAiVisualization = value; NotifyStateChanged(); }

    // ── Online play ─────────────────────────────────────────────────

    public bool OnlineAvailable => _rooms is not null;
    public bool IsOnline => Mode == GameMode.Online;
    public OnlineRoom? Room { get; private set; }
    public Player Seat { get; private set; } = Player.None;
    public string? OnlineError { get; private set; }
    public bool OnlineWaiting => IsOnline && Room is { IsFull: false };

    /// <summary>The side whose view the board shows (hidden pieces, whose turn is "yours").</summary>
    public Player ViewerSide => IsOnline ? (Seat == Player.None ? Player.X : Seat) : HumanSide;

    /// <summary>True when this browser may not move right now (replaying, or not your online turn).</summary>
    public bool InputLocked => IsReplaying || TutorialBusy || Puzzle is { Status: not PuzzleStatus.Playing }
        || (IsOnline && (Room is null || !Room.IsFull || _engine.CurrentPlayer != Seat));

    private const string ClientIdKey = "bg_client_id";
    private const string RoomKey = "bg_online_room";
    private const int ReactionMs = 2600;
    private readonly List<RoomReaction> _reactions = [];

    /// <summary>True when this browser is watching a full room rather than playing.</summary>
    public bool IsSpectator => IsOnline && Room is not null && Seat == Player.None;

    /// <summary>When the other player dropped out (their seat is being held), or null.</summary>
    public DateTime? OpponentAwaySince => Room is { } room && Seat != Player.None ? room.AwaySince(Seat == Player.X ? Player.O : Player.X) : null;

    /// <summary>Whole seconds left before an away opponent's seat is given up.</summary>
    public int OpponentGraceSeconds => OpponentAwaySince is { } since && _rooms is not null
        ? Math.Max(0, (int)Math.Ceiling((_rooms.ReconnectGrace - (DateTime.UtcNow - since)).TotalSeconds))
        : 0;

    /// <summary>Reactions currently floating over the board (newest last).</summary>
    public IReadOnlyList<RoomReaction> Reactions { get { lock (_reactions) return [.. _reactions]; } }

    /// <summary>Creates a room for the selected game and seats this player as X.</summary>
    public async Task CreateRoomAsync()
    {
        if (_rooms is null) return;
        LeaveRoom();
        var room = await _rooms.CreateAsync(_clientId, "Host", SelectedGame, BoardConfig, _connectionId);
        await AttachRoomAsync(room, Player.X);
    }

    /// <summary>Joins a friend's room by its code (to play if a seat is free, otherwise to watch).</summary>
    public async Task JoinRoomAsync(string? code)
    {
        if (_rooms is null || string.IsNullOrWhiteSpace(code)) return;
        LeaveRoom();
        var room = _rooms.Join(code, _clientId, "Guest", _connectionId);
        if (room is null)
        {
            OnlineError = "No room with that code.";
            NotifyStateChanged();
            return;
        }
        await AttachRoomAsync(room, room.SeatOf(_clientId));
    }

    /// <summary>Sends a reaction to everyone in the room.</summary>
    public void SendReaction(string emoji)
    {
        if (Room is not { } room) return;
        var name = Seat == Player.X ? room.XName : Seat == Player.O ? room.OName : "Spectator";
        room.React(_connectionId, Seat, name, emoji);
    }

    private async Task AttachRoomAsync(OnlineRoom room, Player seat)
    {
        _cvcScheduler.Cancel();
        ExitReplay();
        EndTutorial();
        EndPuzzle();
        OnlineError = null;
        _engine.GameStateChanged -= OnGameStateChanged;
        _engine = room.Engine;
        _engine.GameStateChanged += OnGameStateChanged;
        Room = room;
        Seat = seat;
        room.SeatsChanged += OnSeatsChanged;
        room.Reacted += OnReacted;
        SelectedGame = room.Engine.GameType;
        BoardSize = room.Engine.CurrentConfiguration.Size;
        _resultPersisted = room.Engine.Result != GameResult.InProgress;
        HintIndex = null;
        SelectedSourceIndex = null;
        PendingPromotion = null;
        ValidDestinations = null;
        SyncOnlineNames();
        NotifyStateChanged();
        await StoreAsync(RoomKey, room.Code);
    }

    /// <summary>Leaves the current room (if any) and returns to this browser's own engine.</summary>
    public void LeaveRoom()
    {
        if (Room is null) return;
        var room = Room;
        DetachRoom();
        _rooms?.Leave(room, _clientId, _connectionId);
        _ = StoreAsync(RoomKey, null);
        NotifyStateChanged();
    }

    private void DetachRoom()
    {
        if (Room is null) return;
        Room.SeatsChanged -= OnSeatsChanged;
        Room.Reacted -= OnReacted;
        _engine.GameStateChanged -= OnGameStateChanged;
        Room = null;
        Seat = Player.None;
        _reactions.Clear();
        _engine = _localEngine;
        _engine.GameStateChanged += OnGameStateChanged;
    }

    /// <summary>After a refresh or a dropped connection: back into the room this browser was playing in.</summary>
    private async Task TryRejoinRoomAsync()
    {
        if (_rooms is null) return;
        var code = await ReadAsync(RoomKey);
        if (string.IsNullOrEmpty(code)) return;
        var room = _rooms.Rejoin(code, _clientId, _connectionId);
        if (room is null)
        {
            await StoreAsync(RoomKey, null);
            return;
        }
        Mode = GameMode.Online;
        ShowLobby = false;
        await AttachRoomAsync(room, room.SeatOf(_clientId));
    }

    private async Task LoadClientIdAsync()
    {
        var stored = await ReadAsync(ClientIdKey);
        if (!string.IsNullOrEmpty(stored)) _clientId = stored;
        else await StoreAsync(ClientIdKey, _clientId);
    }

    // Per tab (sessionStorage): a refresh keeps the same player; another tab is someone else.
    private async Task<string?> ReadAsync(string key)
    {
        try { return await _js.InvokeAsync<string?>("sessionStorage.getItem", key); }
        catch (Exception ex) when (ex is JSException or InvalidOperationException or TaskCanceledException) { return null; }
    }

    private async Task StoreAsync(string key, string? value)
    {
        try
        {
            if (value is null) await _js.InvokeVoidAsync("sessionStorage.removeItem", key);
            else await _js.InvokeVoidAsync("sessionStorage.setItem", key, value);
        }
        catch (Exception ex) when (ex is JSException or InvalidOperationException or TaskCanceledException or ObjectDisposedException) { }
    }

    private void OnSeatsChanged()
    {
        SyncOnlineNames();
        NotifyStateChanged();
        if (OpponentAwaySince is not null) _ = TickGraceAsync();
    }

    private bool _ticking;

    // Counts the away opponent's grace period down once a second while it runs.
    private async Task TickGraceAsync()
    {
        if (_ticking) return;
        _ticking = true;
        try
        {
            while (OpponentAwaySince is not null && OpponentGraceSeconds > 0)
            {
                await Task.Delay(1000);
                NotifyStateChanged();
            }
        }
        finally { _ticking = false; }
    }

    private void OnReacted(RoomReaction reaction)
    {
        lock (_reactions)
        {
            _reactions.Add(reaction);
            if (_reactions.Count > 6) _reactions.RemoveAt(0);
        }
        NotifyStateChanged();
        _ = Task.Delay(ReactionMs).ContinueWith(_ =>
        {
            lock (_reactions) _reactions.Remove(reaction);
            NotifyStateChanged();
        }, TaskScheduler.Default);
    }

    /// <summary>This page's connection dropped (CircuitHandler): hold the seat until it comes back.</summary>
    public void OnConnectionDown()
    {
        if (Room is { } room) _rooms?.Disconnect(room, _clientId, _connectionId);
    }

    /// <summary>The connection came back: reclaim the seat, or say it was given up.</summary>
    public void OnConnectionUp()
    {
        if (Room is not { } room || _rooms is null) return;
        if (_rooms.Resume(room, _clientId, _connectionId, Seat)) return;
        DetachRoom();
        OnlineError = "You were away too long and your seat was given up.";
        _ = StoreAsync(RoomKey, null);
        NotifyStateChanged();
    }

    private void SyncOnlineNames()
    {
        if (Room is null) return;
        // The room bar says which side is yours; names stay short so avatar initials read well.
        PlayerXName = Room.IsSeated(Player.X) ? Room.XName : "Waiting…";
        PlayerOName = Room.IsSeated(Player.O) ? Room.OName : "Waiting…";
    }

    /// <summary>Plays a move on the live engine, or through the room so it is checked and shared.</summary>
    private async Task PlayMoveAsync(int from, int to)
    {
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

    // ── Tutorials ───────────────────────────────────────────────────

    private const int TutorialPauseMs = 550;
    private bool _startingTutorial;
    private (GameMode Mode, Player Side)? _beforeTutorial;

    /// <summary>The guided lesson in progress, if any (played against the computer, learner as X).</summary>
    public TutorialSession? Tutorial { get; private set; }

    /// <summary>True while the tutorial's opponent is moving or the next step is being set up.</summary>
    public bool TutorialBusy { get; private set; }

    /// <summary>Whether the selected game has a lesson (every game does today).</summary>
    public bool HasTutorial => !IsOnline && TutorialCatalog.For(SelectedGame) is not null;

    /// <summary>Cells the current step points at (the move to make, or every move allowed).</summary>
    public IReadOnlyList<int>? TutorialSpotlight =>
        Tutorial is { } t && !TutorialBusy && !IsReplaying ? t.Spotlight(_engine) : null;

    /// <summary>Starts the selected game's lesson from a fresh board.</summary>
    public async Task StartTutorialAsync()
    {
        if (TutorialCatalog.For(SelectedGame) is not { } lesson || IsOnline) return;
        EndPuzzle();
        _beforeTutorial ??= (Mode, HumanSide);
        ShowLobby = false;
        Mode = GameMode.PvC;
        HumanSide = TutorialSession.Learner;
        var session = new TutorialSession(lesson);
        Tutorial = session;
        _startingTutorial = true;
        try { await StartNewGameAsync(); }
        finally { _startingTutorial = false; }
        if (Tutorial != session) return;

        // Some games open with the other side (Code Breaker: the code maker sets the code).
        TutorialBusy = true;
        try { await session.RunOpponentAsync(_engine, TriggerAiMoveWithIndicatorAsync, () => Task.Delay(TutorialPauseMs)); }
        finally { TutorialBusy = false; }
        session.Begin(_engine);
        NotifyStateChanged();
    }

    /// <summary>Next on a reading step; Finish on the last one.</summary>
    public async Task TutorialNextAsync()
    {
        if (Tutorial is not { } t || TutorialBusy) return;
        if (t.IsLastStep)
        {
            if (_progress is not null) await AnnounceAsync(await _progress.CompleteTutorialAsync(t.Tutorial.Game));
            await ExitTutorialAsync();
            return;
        }
        if (!t.Step.IsInfo) return;
        t.Advance(_engine);
        NotifyStateChanged();
    }

    /// <summary>Leaves the lesson, puts the previous mode back and starts a normal game.</summary>
    public async Task ExitTutorialAsync()
    {
        if (Tutorial is null) return;
        EndTutorial();
        await StartNewGameAsync();
    }

    private void EndTutorial()
    {
        if (Tutorial is null) return;
        Tutorial = null;
        TutorialBusy = false;
        if (_beforeTutorial is { } before)
        {
            Mode = before.Mode;
            HumanSide = before.Side;
            _engine.HumanSide = HumanSide;
        }
        _beforeTutorial = null;
    }

    /// <summary>After the learner's move: when the step is done, the opponent answers and the next step opens.</summary>
    private async Task AdvanceTutorialAsync()
    {
        if (Tutorial is not { } t) return;
        if (t.IsFreePlay) { NotifyStateChanged(); return; } // the computer answers as in a normal game
        if (!t.IsStepComplete(_engine)) { NotifyStateChanged(); return; }

        TutorialBusy = true;
        NotifyStateChanged();
        try
        {
            await t.RunOpponentAsync(_engine, TriggerAiMoveWithIndicatorAsync, () => Task.Delay(TutorialPauseMs), t.Step.Reply);
            if (Tutorial != t) return;
            t.Advance(_engine);
            // A finished game skips straight to the closing explanation.
            while (_engine.Result != GameResult.InProgress && !t.IsLastStep) t.Advance(_engine);
        }
        finally
        {
            TutorialBusy = false;
            NotifyStateChanged();
        }
    }

    // ── Puzzles ─────────────────────────────────────────────────────

    private (GameMode Mode, Player Side, Difficulty Difficulty)? _beforePuzzle;
    private HashSet<string>? _solvedPuzzles;

    /// <summary>The puzzle being attempted, if any (against the Hard computer).</summary>
    public PuzzleSession? Puzzle { get; private set; }

    /// <summary>Whether the selected game has puzzles.</summary>
    public bool HasPuzzles => !IsOnline && PuzzleCatalog.For(SelectedGame).Count > 0;

    /// <summary>Ids of puzzles solved in this browser.</summary>
    public IReadOnlySet<string> SolvedPuzzles => _solvedPuzzles ?? [];

    /// <summary>Cells the hint or solution points at.</summary>
    public IReadOnlyList<int>? PuzzleSpotlight => Puzzle is { } p && !IsReplaying ? p.Spotlight : null;

    /// <summary>Opens the first unsolved puzzle of the selected game (the first one if all are solved).</summary>
    public async Task StartPuzzlesAsync()
    {
        await LoadSolvedPuzzlesAsync();
        var set = PuzzleCatalog.For(SelectedGame);
        int first = set.ToList().FindIndex(p => !SolvedPuzzles.Contains(p.Id));
        await StartPuzzleAsync(Math.Max(0, first));
    }

    /// <summary>Sets up puzzle <paramref name="index"/> of the selected game's set.</summary>
    public async Task StartPuzzleAsync(int index)
    {
        var set = PuzzleCatalog.For(SelectedGame);
        if (IsOnline || index < 0 || index >= set.Count) return;
        await LoadSolvedPuzzlesAsync();
        EndTutorial();
        var puzzle = set[index];
        _beforePuzzle ??= (Mode, HumanSide, Difficulty);
        ShowLobby = false;
        Mode = GameMode.PvC;
        Difficulty = Difficulty.Hard;
        HumanSide = puzzle.Learner;
        _engine.HumanSide = puzzle.Learner;

        _cvcScheduler.Cancel();
        _cameraOverlay.Cancel();
        _resultPersisted = false;
        HintIndex = null;
        SelectedSourceIndex = null;
        PendingPromotion = null;
        ValidDestinations = null;
        HintExplanation = null;
        AiMoveEvaluations = null;
        ForkCells = null;
        BlockCells = null;
        DrawCells = null;

        Puzzle = new PuzzleSession(set, index);
        await _engine.RestoreGame(puzzle.Game, Mode, Difficulty, BoardConfig, puzzle.SetupHistory);
        NotifyStateChanged();
    }

    public Task RetryPuzzleAsync() => Puzzle is { } p ? StartPuzzleAsync(p.Index) : Task.CompletedTask;

    public Task NextPuzzleAsync() => Puzzle is { HasNext: true } p ? StartPuzzleAsync(p.Index + 1) : Task.CompletedTask;

    public void ShowPuzzleHint()
    {
        Puzzle?.ShowHint();
        NotifyStateChanged();
    }

    public void ShowPuzzleSolution()
    {
        Puzzle?.ShowSolution();
        NotifyStateChanged();
    }

    /// <summary>Leaves the puzzles, puts the previous mode back and starts a normal game.</summary>
    public async Task ExitPuzzleAsync()
    {
        if (Puzzle is null) return;
        await StartNewGameAsync(); // ends the puzzle first
    }

    private void EndPuzzle()
    {
        if (Puzzle is null) return;
        Puzzle = null;
        if (_beforePuzzle is { } before)
        {
            Mode = before.Mode;
            HumanSide = before.Side;
            Difficulty = before.Difficulty;
            _engine.HumanSide = HumanSide;
        }
        _beforePuzzle = null;
    }

    private async Task LoadSolvedPuzzlesAsync()
    {
        if (_solvedPuzzles is not null) return;
        if (_progress is not null) await RefreshProgressAsync();
        _solvedPuzzles = [.. Progress.PuzzlesSolved];
    }

    private async Task MarkPuzzleSolvedAsync(Puzzle puzzle)
    {
        _solvedPuzzles ??= [];
        if (!_solvedPuzzles.Add(puzzle.Id)) return;
        if (_progress is not null) await AnnounceAsync(await _progress.SolvePuzzleAsync(puzzle.Id));
    }

    // ── Progress and achievements ───────────────────────────────────

    private readonly IProgressService? _progress;
    private readonly Queue<Achievement> _toasts = new();
    private bool _showingToasts;
    private const int ToastMs = 4500;

    /// <summary>Per-game records, tutorials, puzzles and achievements (empty until loaded).</summary>
    public PlayerProgress Progress { get; private set; } = PlayerProgress.Empty;

    /// <summary>The achievement being announced right now, if any.</summary>
    public Achievement? AchievementToast { get; private set; }

    /// <summary>Whether the achievements list is open.</summary>
    public bool ShowAchievements { get; private set; }

    public void ToggleAchievements()
    {
        ShowAchievements = !ShowAchievements;
        NotifyStateChanged();
    }

    public void DismissAchievementToast()
    {
        AchievementToast = null;
        NotifyStateChanged();
    }

    /// <summary>Clears this browser's per-game records.</summary>
    public async Task ResetRecordsAsync()
    {
        if (_progress is null) return;
        await _progress.ResetRecordsAsync();
        await RefreshProgressAsync();
        NotifyStateChanged();
    }

    private async Task RefreshProgressAsync()
    {
        if (_progress is null) return;
        try { Progress = await _progress.GetAsync(); }
        catch (Exception ex) { _logger.LogWarning(ex, "Unable to load progress."); }
    }

    /// <summary>Refreshes the progress and shows each newly unlocked achievement in turn.</summary>
    private async Task AnnounceAsync(IReadOnlyList<Achievement> earned)
    {
        await RefreshProgressAsync();
        foreach (var a in earned) _toasts.Enqueue(a);
        if (_showingToasts || _toasts.Count == 0) return;
        _ = ShowToastsAsync(); // runs on after this move has been handled
    }

    private async Task ShowToastsAsync()
    {
        _showingToasts = true;
        try
        {
            while (_toasts.TryDequeue(out var next))
            {
                AchievementToast = next;
                NotifyStateChanged();
                try { await _js.InvokeVoidAsync("tttSound.play", "win"); } catch (Exception ex) when (ex is JSException or InvalidOperationException) { }
                await Task.Delay(ToastMs);
                AchievementToast = null;
                NotifyStateChanged();
                await Task.Delay(250);
            }
        }
        finally { _showingToasts = false; }
    }

    // ── Replay ──────────────────────────────────────────────────────

    /// <summary>Number of moves shown while replaying; null when showing the live game.</summary>
    public int? ReplayIndex { get; private set; }
    public bool IsReplaying => ReplayIndex.HasValue;
    public Board? ReplayBoard { get; private set; }
    public Player? ReplayToMove { get; private set; }
    public bool ReplayPlaying => _replayCts is not null;
    private CancellationTokenSource? _replayCts;
    private const int ReplayStepMs = 900;

    /// <summary>Show the position after <paramref name="moves"/> moves (the full count returns to live play).</summary>
    public void ReplayGoTo(int moves)
    {
        int total = _engine.MoveHistory.Count;
        moves = Math.Clamp(moves, 0, total);
        if (moves == total)
        {
            ExitReplay();
            return;
        }
        ReplayIndex = moves;
        (var board, var toMove) = _engine.GetPositionAfter(moves);
        ReplayBoard = board;
        ReplayToMove = toMove;
        HintIndex = null;
        SelectedSourceIndex = null;
        PendingPromotion = null;
        ValidDestinations = null;
        HoveredValidDestinations = null;
        NotifyStateChanged();
    }

    public void ReplayStep(int delta) => ReplayGoTo((ReplayIndex ?? _engine.MoveHistory.Count) + delta);

    public void ExitReplay()
    {
        StopReplayPlayback();
        if (ReplayIndex is null) return;
        ReplayIndex = null;
        ReplayBoard = null;
        ReplayToMove = null;
        NotifyStateChanged();
    }

    /// <summary>Plays the game back from the start (or from the current replay position).</summary>
    public void ToggleReplayPlayback()
    {
        if (_replayCts is not null)
        {
            StopReplayPlayback();
            NotifyStateChanged();
            return;
        }
        if (!IsReplaying) ReplayGoTo(0);
        var cts = _replayCts = new CancellationTokenSource();
        NotifyStateChanged();
        _ = Task.Run(async () =>
        {
            try
            {
                while (!cts.IsCancellationRequested && IsReplaying)
                {
                    await Task.Delay(ReplayStepMs, cts.Token);
                    ReplayStep(+1);
                }
            }
            catch (OperationCanceledException) { }
            finally
            {
                if (ReferenceEquals(_replayCts, cts)) { _replayCts = null; NotifyStateChanged(); }
                cts.Dispose();
            }
        });
    }

    private void StopReplayPlayback()
    {
        var cts = _replayCts;
        _replayCts = null;
        cts?.Cancel();
    }

    /// <summary>3D quality switches (saved in the browser).</summary>
    public GraphicsSettings Graphics { get; private set; } = new();

    public async Task SetGraphicsAsync(GraphicsSettings graphics)
    {
        // A new palette brings its own player colours (they can still be changed afterwards).
        if (graphics.Palette != Graphics.Palette)
        {
            (PlayerXColor, PlayerOColor) = Palettes.PlayerColours(graphics.Palette);
            await SavePlayerPrefsAsync();
        }
        Graphics = graphics;
        await ApplyMotionAndPaletteAsync();
        NotifyStateChanged();
        try { await _js.InvokeVoidAsync("localStorage.setItem", "ttt_graphics", JsonSerializer.Serialize(graphics)); }
        catch { }
    }

    private async Task LoadGraphicsAsync()
    {
        try
        {
            var json = await _js.InvokeAsync<string>("localStorage.getItem", "ttt_graphics");
            if (!string.IsNullOrWhiteSpace(json) && JsonSerializer.Deserialize<GraphicsSettings>(json) is { } saved)
                Graphics = saved;
            else if (await _js.InvokeAsync<bool>("tttEffects.prefersReducedMotion"))
                Graphics = Graphics with { ReduceMotion = true }; // first visit: follow the system setting
        }
        catch { }
        await ApplyMotionAndPaletteAsync();
    }

    /// <summary>Page-wide classes for the palette and reduced motion (CSS animations, focus rings).</summary>
    private async Task ApplyMotionAndPaletteAsync()
    {
        try { await _js.InvokeVoidAsync("tttEffects.setPageMode", Graphics.Palette, Graphics.ReduceMotion); }
        catch (Exception ex) when (ex is JSException or InvalidOperationException or TaskCanceledException) { }
    }

    private void ComputeSpecialHighlights()
    {
        if (SelectedGame != GameType.TicTacToe)
        {
            ForkCells = null;
            BlockCells = null;
            DrawCells = null;
            return;
        }

        var board = _engine.Board;
        var rules = _engine.Rules;
        var current = _engine.CurrentPlayer;
        var opponent = current == Player.X ? Player.O : Player.X;
        var destinations = rules.GetValidDestinations(board, -1, current);
        var opponentDestinations = rules.GetValidDestinations(board, -1, opponent);

        var forkCells = new List<int>();
        foreach (var to in destinations)
        {
            int winCount = 0;
            var clone = board.Clone();
            rules.ExecuteMove(clone, -1, to, current);
            if (rules.CheckResult(clone) == (current == Player.X ? GameResult.XWins : GameResult.OWins)) continue;
            
            var nextDests = rules.GetValidDestinations(clone, -1, current);
            foreach (var nextTo in nextDests)
            {
                var forkClone = clone.Clone();
                rules.ExecuteMove(forkClone, -1, nextTo, current);
                if (rules.CheckResult(forkClone) == (current == Player.X ? GameResult.XWins : GameResult.OWins))
                    winCount++;
            }
            if (winCount >= 2) forkCells.Add(to);
        }

        var blockCells = new List<int>();
        foreach (var to in opponentDestinations)
        {
            var clone = board.Clone();
            rules.ExecuteMove(clone, -1, to, opponent);
            if (rules.CheckResult(clone) == (opponent == Player.X ? GameResult.XWins : GameResult.OWins))
                blockCells.Add(to);
        }

        DrawCells = _engine.Result == GameResult.Draw ? Enumerable.Range(0, board.CellCount).ToList() : null;
        ForkCells = forkCells.Count > 0 ? forkCells : null;
        BlockCells = blockCells.Count > 0 ? blockCells : null;
    }

    public async Task SavePlayerPrefsAsync()
    {
        try
        {
            var prefs = JsonSerializer.Serialize(new { _playerXName = PlayerXName, _playerOName = PlayerOName, _playerXColor = PlayerXColor, _playerOColor = PlayerOColor });
            await _js.InvokeVoidAsync("localStorage.setItem", "ttt_player_prefs", prefs);
        }
        catch { }
    }

    private async Task SaveGameStateAsync()
    {
        if (IsOnline) return; // online games live in the room, not in this browser
        try
        {
            var state = new GameState(
                SelectedGame,
                Mode,
                Difficulty,
                _engine.CurrentConfiguration.Size,
                _engine.CurrentConfiguration.WinLength,
                _engine.CurrentConfiguration.Depth,
                _engine.MoveHistory.ToList(),
                IsPerspective,
                PerspectiveRotationX,
                PerspectiveRotationZ,
                PerspectiveSpacing,
                HumanSide);

            var json = JsonSerializer.Serialize(state);
            await _js.InvokeVoidAsync("localStorage.setItem", "ttt_game_state", json);
        }
        catch { }
    }

    private async Task LoadGameStateAsync()
    {
        try
        {
            var json = await _js.InvokeAsync<string>("localStorage.getItem", "ttt_game_state");
            if (string.IsNullOrWhiteSpace(json)) return;

            var state = JsonSerializer.Deserialize<GameState>(json);
            if (state == null || state.History == null) return;
            // A save from before the game's board gained layers (e.g. Battleship's two oceans) can't be replayed.
            var game = GameCatalog.Get(state.GameType);
            if (game.Depth > 1 && state.Depth != game.Depth) return;

            SelectedGame = state.GameType;
            Mode = state.Mode;
            Difficulty = state.Difficulty;
            BoardSize = state.Size;
            Is3D = state.Depth > 1;
            IsPerspective = state.IsPerspective;
            PerspectiveRotationX = state.RotX;
            PerspectiveRotationZ = state.RotZ;
            PerspectiveSpacing = state.Spacing;
            HumanSide = state.HumanSide == Player.O ? Player.O : Player.X;
            _engine.HumanSide = HumanSide;
            AssignAiNamesIfNeeded();

            var config = new BoardConfiguration(state.Size, state.WinLength, state.Depth);
            await _engine.RestoreGame(SelectedGame, Mode, Difficulty, config, state.History);
        }
        catch { }
    }

    public async Task LoadPlayerPrefsAsync()
    {
        try
        {
            var prefsJson = await _js.InvokeAsync<string>("localStorage.getItem", "ttt_player_prefs");
            if (!string.IsNullOrWhiteSpace(prefsJson))
            {
                var prefs = JsonSerializer.Deserialize<Dictionary<string, string>>(prefsJson);
                if (prefs != null)
                {
                    if (prefs.TryGetValue("_playerXName", out var xName)) PlayerXName = xName;
                    if (prefs.TryGetValue("_playerOName", out var oName)) PlayerOName = oName;
                    if (prefs.TryGetValue("_playerXColor", out var xColor)) PlayerXColor = xColor;
                    if (prefs.TryGetValue("_playerOColor", out var oColor)) PlayerOColor = oColor;
                }
            }
        }
        catch { }
        NotifyStateChanged();
    }

    private async Task PersistResultAsync()
    {
        if (_resultPersisted) return;
        _resultPersisted = true;
        if (Tutorial is not null || Puzzle is not null) return; // practice games don't count
        if (Mode == GameMode.Online && Seat == Player.None) return; // spectators only watch
        // PvC stats are from the human's point of view; PvP/CvC keep X as the reference side.
        var reference = Mode == GameMode.PvC ? HumanSide : Mode == GameMode.Online ? Seat : Player.X;
        var referenceWins = reference == Player.X ? GameResult.XWins : GameResult.OWins;
        switch (_engine.Result)
        {
            case GameResult.Draw: await _statsService.IncrementDrawAsync(Mode); break;
            case var r when r == referenceWins: await _statsService.IncrementWinAsync(Mode); break;
            case GameResult.XWins or GameResult.OWins: await _statsService.IncrementLossAsync(Mode); break;
        }

        // Per-game records only count games that are yours to win: against the computer or online.
        if (_progress is not null && Mode is GameMode.PvC or GameMode.Online)
        {
            var outcome = _engine.Result == GameResult.Draw ? Outcome.Draw : _engine.Result == referenceWins ? Outcome.Win : Outcome.Loss;
            await AnnounceAsync(await _progress.RecordGameAsync(SelectedGame, outcome, _engine.MoveHistory.Count, Difficulty, Mode));
        }
    }

    private void ScheduleCvcRestart(bool dramaticHold = false)
    {
        int pauseMs = Math.Max(120, _cvcMoveDelay * 3);
        if (dramaticHold) pauseMs += DramaticHoldBonusMs;
        _cvcScheduler.Cancel();
        _cameraOverlay.Cancel();
        _cvcScheduler.Schedule(pauseMs, async () =>
        {
            if (Mode != GameMode.CvC) return;
            _resultPersisted = false;
            _cameraOverlay.Cancel();
            AssignAiNamesIfNeeded();
            await _engine.StartGame(SelectedGame, GameMode.CvC, Difficulty, BoardConfig);
            NotifyStateChanged();
            _cvcScheduler.Schedule(_cvcMoveDelay, TriggerAiMoveWithIndicatorAsync);
        });
        _dramaticWinPending = false;
    }

    private bool TryTriggerForkHighlight(Player player)
    {
        if (!HasForkOpportunity(player)) return false;
        _dramaticWinPending = true;
        _cameraOverlay.TriggerFlash("Strategic fork", $"{GetPlayerLabel(player)} is creating a fork", CameraFlashDurationMs, NotifyStateChanged);
        return true;
    }

    private bool HasForkOpportunity(Player player)
    {
        if (SelectedGame != GameType.TicTacToe) return false;
        var board = _engine.Board;
        var rules = _engine.Rules;
        var availableMoves = rules.GetValidDestinations(board, -1, player);
        if (availableMoves.Count < 2) return false;
        var winningResult = player == Player.X ? GameResult.XWins : GameResult.OWins;
        int winCount = 0;
        foreach (var to in availableMoves)
        {
            var clone = board.Clone();
            rules.ExecuteMove(clone, -1, to, player);
            if (rules.CheckResult(clone) == winningResult)
            {
                winCount++;
                if (winCount >= 2) return true;
            }
        }
        return false;
    }

    private void AssignAiNamesIfNeeded()
    {
        var rng = new Random();
        if (Mode == GameMode.CvC) { PlayerXName = PickAiName(rng, string.Empty); PlayerOName = PickAiName(rng, PlayerXName); }
        else if (Mode == GameMode.PvC && HumanSide == Player.O) { PlayerXName = PickAiName(rng, string.Empty); PlayerOName = "Player"; }
        else if (Mode == GameMode.PvC) { PlayerXName = "Player"; PlayerOName = PickAiName(rng, string.Empty); }
        else { PlayerXName = "Player X"; PlayerOName = "Player O"; }
    }

    private static string PickAiName(Random rng, string exclude)
    {
        var name = AiNames[rng.Next(AiNames.Length)];
        while (name == exclude) name = AiNames[rng.Next(AiNames.Length)];
        return name;
    }

    private static string GetPlayerLabel(Player player) => player == Player.X ? "X (AI)" : "O (AI)";

    public void Dispose()
    {
        // The page went away without leaving: hold the seat so a refresh or reconnect can rejoin.
        if (Room is { } room)
        {
            DetachRoom();
            _rooms?.Disconnect(room, _clientId, _connectionId);
        }
        _engine.GameStateChanged -= OnGameStateChanged;
        _cvcScheduler.Dispose();
        _cameraOverlay.Dispose();
    }
}
