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

public sealed partial class HomeViewModel : IDisposable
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

    /// <summary>How many players take part (more than two only where the game allows it, and never online).</summary>
    public int PlayerCount { get; private set; } = 2;

    /// <summary>The chosen rules variant, for games that offer several (<see cref="GameDescriptor.Variants"/>).</summary>
    public int Variant { get; private set; }
    public IReadOnlyList<GameVariant> Variants => GameCatalog.Get(SelectedGame).Variants ?? [];
    public bool IsVariantSupported => Variants.Count > 1 && !IsOnline;

    /// <summary>The player counts the current game offers; the header shows a picker when there is a choice.</summary>
    public IReadOnlyList<int> PlayerCounts => GameCatalog.Get(SelectedGame).SupportedPlayerCounts;
    public bool IsPlayerCountSupported => PlayerCounts.Count > 1 && Mode != GameMode.Online;

    /// <summary>Current names for players 3–6 (computer names in PvC/CvC).</summary>
    private readonly Dictionary<Player, string> _extraNames = new();

    /// <summary>
    /// Names the players chose for PvP (X, O and 3–6), and colours for players 3–6. Only these are saved
    /// with the player prefs, so the computer's names in PvC/CvC never replace them.
    /// </summary>
    private readonly Dictionary<Player, string> _customNames = new();
    private readonly Dictionary<Player, string> _extraColours = new();

    /// <summary>The players in the current game, in turn order, with their names and colours.</summary>
    public IReadOnlyList<PlayerInfo> PlayersInPlay =>
        PlayerTurns.InPlay(_engine.Board.Players).Select(p => new PlayerInfo(p, NameOf(p), ColourOf(p))).ToList();

    public string NameOf(Player side) => side switch
    {
        Player.X => PlayerXName,
        Player.O => PlayerOName,
        _ => _extraNames.TryGetValue(side, out var name) ? name
            : _customNames.TryGetValue(side, out var custom) ? custom
            : PlayerTurns.DefaultName(side),
    };

    public string ColourOf(Player side) => side switch
    {
        Player.X => PlayerXColor,
        Player.O => PlayerOColor,
        _ => _extraColours.TryGetValue(side, out var colour) ? colour : PlayerTurns.DefaultColour(side),
    };

    /// <summary>Rename or recolour player 3–6 (X and O have their own setters).</summary>
    public async Task SetExtraPlayerAsync(PlayerInfo player)
    {
        if (player.Side < Player.P3) return;
        var name = string.IsNullOrWhiteSpace(player.Name) ? PlayerTurns.DefaultName(player.Side) : player.Name.Trim();
        if (Mode == GameMode.PvP) _customNames[player.Side] = name;
        _extraNames[player.Side] = name;
        _extraColours[player.Side] = player.Colour;
        await SavePlayerPrefsAsync();
        NotifyStateChanged();
    }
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
            int variant = Tutorial is null ? Variant : 0; // lessons use the standard rules
            int size = game.Variants is null ? BoardSize : game.BoardSizeFor(variant);
            int winLength = game.WinLength ?? size;
            int depth = game.Depth > 1 ? game.Depth : Is3D ? size : 1;
            return new BoardConfiguration(size, winLength, depth) { Players = Mode == GameMode.Online ? 2 : PlayerCount, Variant = variant };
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

    private record GameState(GameType GameType, GameMode Mode, Difficulty Difficulty, int Size, int WinLength, int Depth, List<int> History, bool IsPerspective = false, int RotX = 45, int RotZ = -35, int Spacing = -140, Player HumanSide = Player.X, int Players = 2, int Variant = 0);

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
    /// Goes to <paramref name="type"/> from a start-screen card or the header's game menu, leaving the
    /// start screen if it is showing: the current game carries on where it was; any other game starts fresh.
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

            if (_engine.Result == GameResult.InProgress
                && (_engine.GameType == GameType.Chess && ChessRules.IsInCheck(_engine.Board, _engine.CurrentPlayer)
                    || _engine.Rules is PalaceChessRules palace && palace.IsInCheck(_engine.Board, _engine.CurrentPlayer)
                    || _engine.Rules is ShogiRules shogi && shogi.IsInCheck(_engine.Board, _engine.CurrentPlayer)))
                await PlaySoundAsync("check");

            if (_engine.Result != GameResult.InProgress)
            {
                await PersistResultAsync();
                if (StatsRefreshRequested != null)
                    await StatsRefreshRequested();

                if (_engine.Result.IsWin())
                {
                    await PlaySoundAsync(ResultSound());
                    if (!Graphics.ReduceMotion)
                    {
                        await _js.InvokeVoidAsync("tttEffects.triggerConfetti");
                        await TriggerShakeAsync();
                    }
                }
                else if (_engine.Result == GameResult.Draw)
                {
                    await PlaySoundAsync("draw");
                    await TriggerShakeAsync();
                }

                if (Mode == GameMode.CvC)
                {
                    var dramaticHold = _dramaticWinPending;
                    _cvcMoveDelay = Math.Max(CvcMinDelay, (int)(_cvcMoveDelay * CvcDecayFactor));
                    var resultLabel = _engine.Result.IsWin() ? GetPlayerLabel(_engine.Result.Winner()) : "Draw";
                    _cameraOverlay.SetCueMessage($"Camera hold: {resultLabel} – next cycle {_cvcMoveDelay}ms", NotifyStateChanged);

                    if (dramaticHold && _engine.Result.IsWin())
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
                var lastPlayer = _engine.MoveMovers.Count > 0 ? _engine.MoveMovers[^1] : Player.X;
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
        _cameraOverlay.Reset();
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
        }
        catch { }
    }

    public async Task ToggleMuteAsync()
    {
        Muted = !Muted;
        try
        {
            await _js.InvokeVoidAsync("localStorage.setItem", "ttt_muted", Muted.ToString().ToLowerInvariant());
            await _js.InvokeVoidAsync("bgAmbience.refresh");
            await _js.InvokeVoidAsync("bgMusic.refresh");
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
        int movesBefore = _engine.MoveHistory.Count;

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

        if (_engine.MoveHistory.Count != movesBefore) await PlaySoundAsync("move");
        // Nothing happened: a full square, or one of your pieces that can't move, gets a soft buzz.
        else if (availableMoves.Contains(-1) || (index < _engine.Board.CellCount && _engine.Board[index] == _engine.CurrentPlayer))
            await PlaySoundAsync("illegal");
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
        _cameraOverlay.Reset(); // CvC's camera notes don't belong to other modes
        if (mode == GameMode.Online)
        {
            // Show the lobby; the game starts when a room is created or joined.
            _cvcScheduler.Cancel();
            OnlineError = null;
            NotifyStateChanged();
            return;
        }
        AssignAiNamesIfNeeded(); // computer names, or back to the saved PvP names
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
        await PlaySoundAsync("move");
    }

    /// <summary>Plays a cue from sound.js in the current game's style ("move", "win", "loss", "check"…).</summary>
    private ValueTask PlaySoundAsync(string name) => _js.InvokeVoidAsync("tttSound.play", name, SelectedGame.ToString());

    /// <summary>
    /// "win", or "loss" when the side you play lost: against the computer, or online. In PvP and CvC
    /// every result is somebody's win.
    /// </summary>
    private string ResultSound()
    {
        Player? me = Mode == GameMode.PvC ? HumanSide : Mode == GameMode.Online && Seat != Player.None ? Seat : null;
        return me is null || _engine.Result == me.Value.WinFor() ? "win" : "loss";
    }

    /// <summary>Friendly name for a side in the current game, used by the "play as" picker.</summary>
    public string SideLabel(Player side) => PlayerCount > 2 ? PlayerTurns.SeatLabel(side) : GameCatalog.SideLabel(SelectedGame, side);

    /// <summary>The seats the human can take against the computer.</summary>
    public IReadOnlyList<Player> Seats => PlayerTurns.InPlay(PlayerCount);

    /// <summary>Choose which side the human plays against the computer, then start a new game.</summary>
    public async Task HandleHumanSideChangedAsync(Player side)
    {
        EndTutorial();
        EndPuzzle();
        HumanSide = PlayerTurns.InPlay(PlayerCount).Contains(side) ? side : Player.X;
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

    /// <summary>Choose a game's rules variant, then start a new game.</summary>
    public async Task HandleVariantChangedAsync(int variant)
    {
        if (variant == Variant || variant < 0 || variant >= Variants.Count) return;
        EndTutorial();
        EndPuzzle();
        Variant = variant;
        BoardSize = GameCatalog.Get(SelectedGame).BoardSizeFor(variant);
        await StartNewGameAsync();
    }

    public async Task HandleGameTypeChangedAsync(GameType type)
    {
        EndTutorial();
        EndPuzzle();
        ShowLobby = false;
        var game = GameCatalog.Get(type);
        SelectedGame = type;
        Variant = 0;
        BoardSize = game.BoardSize;
        if (!game.Adjustable) Is3D = false;
        if (!game.SupportedPlayerCounts.Contains(PlayerCount))
        {
            PlayerCount = 2;
            if (HumanSide > Player.O) HumanSide = Player.X;
            AssignAiNamesIfNeeded();
        }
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

    /// <summary>Shown for a few seconds after automatic quality turned something off.</summary>
    public string? QualityNotice { get; private set; }

    /// <summary>
    /// The renderer measured a low frame rate and turned <paramref name="step"/> off
    /// (<c>highQuality</c>, <c>effects</c> or <c>shadows</c>): save it and say so.
    /// </summary>
    public async Task LowerGraphicsAsync(string step)
    {
        if (!Graphics.AutoQuality) return;
        var (next, what) = step switch
        {
            "highQuality" when Graphics.HighQuality => (Graphics with { HighQuality = false }, "high quality"),
            "effects" when Graphics.Effects => (Graphics with { Effects = false }, "particles and effects"),
            "shadows" when Graphics.Shadows => (Graphics with { Shadows = false }, "shadows"),
            _ => ((GraphicsSettings?)null, ""),
        };
        if (next is null) return;
        await SetGraphicsAsync(next);
        var notice = QualityNotice = $"The board was running slowly, so {what} turned off. You can change this under 3D graphics.";
        NotifyStateChanged();
        _ = HideQualityNoticeAsync(notice);
    }

    public void DismissQualityNotice()
    {
        QualityNotice = null;
        NotifyStateChanged();
    }

    private async Task HideQualityNoticeAsync(string notice)
    {
        await Task.Delay(7000);
        if (QualityNotice != notice) return;
        QualityNotice = null;
        NotifyStateChanged();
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
            var prefs = new Dictionary<string, string>
            {
                ["_playerXName"] = PvpName(Player.X), ["_playerOName"] = PvpName(Player.O),
                ["_playerXColor"] = PlayerXColor, ["_playerOColor"] = PlayerOColor,
            };
            foreach (var (side, name) in _customNames.Where(n => n.Key >= Player.P3)) prefs[$"_player{(int)side}Name"] = name;
            foreach (var (side, colour) in _extraColours) prefs[$"_player{(int)side}Color"] = colour;
            await _js.InvokeVoidAsync("localStorage.setItem", "ttt_player_prefs", JsonSerializer.Serialize(prefs));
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
                HumanSide,
                _engine.CurrentConfiguration.Players,
                _engine.CurrentConfiguration.Variant);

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
            Variant = game.Variants is { } variants && state.Variant >= 0 && state.Variant < variants.Count ? state.Variant : 0;
            Is3D = state.Depth > 1;
            IsPerspective = state.IsPerspective;
            PerspectiveRotationX = state.RotX;
            PerspectiveRotationZ = state.RotZ;
            PerspectiveSpacing = state.Spacing;
            PlayerCount = game.SupportedPlayerCounts.Contains(state.Players) ? state.Players : 2;
            HumanSide = PlayerTurns.InPlay(PlayerCount).Contains(state.HumanSide) ? state.HumanSide : Player.X;
            _engine.HumanSide = HumanSide;
            AssignAiNamesIfNeeded();

            var config = new BoardConfiguration(state.Size, state.WinLength, state.Depth) { Players = PlayerCount, Variant = Variant };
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
                    if (prefs.TryGetValue("_playerXName", out var xName)) PlayerXName = _customNames[Player.X] = xName;
                    if (prefs.TryGetValue("_playerOName", out var oName)) PlayerOName = _customNames[Player.O] = oName;
                    if (prefs.TryGetValue("_playerXColor", out var xColor)) PlayerXColor = xColor;
                    if (prefs.TryGetValue("_playerOColor", out var oColor)) PlayerOColor = oColor;
                    for (var side = Player.P3; side <= Player.P6; side++)
                    {
                        if (prefs.TryGetValue($"_player{(int)side}Name", out var name)) _customNames[side] = name;
                        if (prefs.TryGetValue($"_player{(int)side}Color", out var colour)) _extraColours[side] = colour;
                    }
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
        var referenceWins = reference.WinFor();
        switch (_engine.Result)
        {
            case GameResult.Draw: await _statsService.IncrementDrawAsync(Mode); break;
            case var r when r == referenceWins: await _statsService.IncrementWinAsync(Mode); break;
            case var r when r.IsWin(): await _statsService.IncrementLossAsync(Mode); break;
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
        _extraNames.Clear();
        if (Mode is GameMode.PvC or GameMode.CvC)
        {
            // Everyone is a computer except the human's seat in PvC.
            var taken = new List<string>();
            string NameFor(Player side)
            {
                if (Mode == GameMode.PvC && side == HumanSide) return "Player";
                var name = PickAiName(rng, taken);
                taken.Add(name);
                return name;
            }
            PlayerXName = NameFor(Player.X);
            PlayerOName = NameFor(Player.O);
            foreach (var side in PlayerTurns.InPlay(PlayerCount).Skip(2)) _extraNames[side] = NameFor(side);
        }
        else { PlayerXName = PvpName(Player.X); PlayerOName = PvpName(Player.O); } // players 3–6 use theirs via NameOf
    }

    /// <summary>The name a player chose for PvP, or the default.</summary>
    private string PvpName(Player side) =>
        _customNames.TryGetValue(side, out var name) ? name
        : side == Player.X ? "Player X" : side == Player.O ? "Player O" : PlayerTurns.DefaultName(side);

    private static string PickAiName(Random rng, IReadOnlyCollection<string> exclude)
    {
        var name = AiNames[rng.Next(AiNames.Length)];
        while (exclude.Contains(name)) name = AiNames[rng.Next(AiNames.Length)];
        return name;
    }

    private static string GetPlayerLabel(Player player) => player switch
    {
        Player.X => "X (AI)",
        Player.O => "O (AI)",
        _ => $"Player {(int)player} (AI)",
    };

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
