using BoardGames.App.Core.Services.Strategies;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Orchestrates turns, enforces rules, and raises state-change events
/// for various board games.
/// </summary>
public sealed class GameEngine : IGameEngine
{
    private readonly IAiPlayer _aiPlayer;
    private readonly IEnumerable<IGameRules> _rulesets;
    private readonly List<int> _moveHistory = new();
    private readonly ILogger<GameEngine> _logger;
    private IGameRules _currentRules;

    private readonly TimeProvider _time;

    public GameEngine(IAiPlayer aiPlayer, IEnumerable<IGameRules> rulesets, ILogger<GameEngine> logger, TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
        _aiPlayer = aiPlayer;
        _rulesets = rulesets;
        _logger = logger;
        _currentRules = _rulesets.First(r => r.Type == GameType.TicTacToe);
        Board = new Board();
        CurrentConfiguration = BoardConfiguration.Default;
    }

    public Board Board { get; private set; }
    public Player CurrentPlayer { get; private set; } = Player.X;
    public GameResult Result { get; private set; } = GameResult.InProgress;
    public string? ResultReason { get; private set; }
    public GameMode Mode { get; private set; } = GameMode.PvP;
    public GameType GameType => _currentRules.Type;

    private Player _humanSide = Player.X;
    public Player HumanSide
    {
        get => _humanSide;
        set => _humanSide = value is >= Player.X and <= Player.P6 ? value : Player.X;
    }
    public Difficulty Difficulty { get; private set; } = Difficulty.Medium;
    // A take-back must never turn into a redeal of private roles.
    private int UndoFloor => GameType == GameType.Homeworlds && HomeworldsRules.SecretGame(Board) ? 1 : 0;
    public bool CanUndo => _moveHistory.Count > UndoFloor && Clock is null && _currentRules is not INoTakeBacks;

    /// <summary>The game clock, when the game is played with one (<see cref="BoardConfiguration.Clock"/>).</summary>
    public GameClock? Clock { get; private set; }
    public BoardConfiguration CurrentConfiguration { get; private set; }
    public IReadOnlyList<int> MoveHistory => _moveHistory;
    public IReadOnlyList<Player> MoveMovers => _movers;
    public IReadOnlyList<string> MoveNotations => _notations;
    public IGameRules Rules => _currentRules;
    public event Func<Task>? GameStateChanged;

    /// <summary>The computer personality's style against a human (PvC only); None plays by difficulty.</summary>
    public AiStyle Style { get; set; }

    /// <summary>
    /// Against a human (PvC), the computer matches the player: it plays Easy while it's ahead, Hard while
    /// it's behind and Medium when level, so games stay close. "Ahead" is the sign of the game's own
    /// position score, the one thing that means the same in every game.
    /// </summary>
    public bool MatchLevel { get; set; }

    /// <summary>The level the computer will play its next move at.</summary>
    public Difficulty MoveDifficulty
    {
        get
        {
            if (!MatchLevel || Mode != GameMode.PvC || GameCatalog.Cooperative(GameType, Board.Variant)) return Difficulty;
            int score;
            try { score = _currentRules.HeuristicEvaluate(Board, CurrentPlayer); }
            catch (Exception ex) when (ex is not OutOfMemoryException) { return Difficulty.Medium; }
            return score > 0 ? Difficulty.Easy : score < 0 ? Difficulty.Hard : Difficulty.Medium;
        }
    }

    private readonly List<Player> _movers = new();
    private readonly List<string> _notations = new();
    private readonly List<Board> _positions = new();

    public (Board Board, Player ToMove) GetPositionAfter(int moveCount)
    {
        var replay = Replay(CurrentConfiguration, _moveHistory.Take(Math.Clamp(moveCount, 0, _moveHistory.Count)));
        return (replay.Board, replay.ToMove);
    }

    public async Task StartGame(GameType type, GameMode mode, Difficulty difficulty, BoardConfiguration configuration)
    {
        _currentRules = _rulesets.First(r => r.Type == type);
        Board = new Board(configuration);
        _currentRules.InitializeBoard(Board);
        _moveHistory.Clear();
        _movers.Clear();
        _notations.Clear();
        _positions.Clear();
        _positions.Add(Board.Clone());
        CurrentConfiguration = configuration;
        CurrentPlayer = FirstPlayer(Board);
        Result = GameResult.InProgress;
        ResultReason = null;
        Mode = mode;
        Difficulty = difficulty;
        ResetClock();
        await NotifyGameStateChangedAsync();
    }

    public async Task RestoreGame(GameType type, GameMode mode, Difficulty difficulty, BoardConfiguration configuration, IEnumerable<int> history)
    {
        _currentRules = _rulesets.First(r => r.Type == type);
        CurrentConfiguration = configuration;
        Mode = mode;
        Difficulty = difficulty;

        var replay = Replay(configuration, history);
        Board = replay.Board;
        CurrentPlayer = replay.ToMove;
        Result = replay.Result;
        ResultReason = replay.Reason;
        _moveHistory.Clear();
        _moveHistory.AddRange(replay.Applied);
        _movers.Clear();
        _movers.AddRange(replay.Movers);
        _notations.Clear();
        _notations.AddRange(replay.Notations);
        _positions.Clear();
        _positions.AddRange(replay.Positions);
        ResetClock(); // stopped: a restored game's clock restarts with its next move

        await NotifyGameStateChangedAsync();
    }

    /// <summary>
    /// Replays <paramref name="history"/> from a fresh board without touching engine state.
    /// Stops early only when the game ends, not when a side merely has to pass.
    /// </summary>
    private (Board Board, Player ToMove, GameResult Result, string? Reason, List<int> Applied, List<Player> Movers, List<string> Notations, List<Board> Positions) Replay(BoardConfiguration configuration, IEnumerable<int> history)
    {
        var board = new Board(configuration);
        _currentRules.InitializeBoard(board);
        var toMove = FirstPlayer(board);
        var result = GameResult.InProgress;
        var applied = new List<int>();
        var movers = new List<Player>();
        var notations = new List<string>();
        var positions = new List<Board> { board.Clone() };
        string? reason = null;

        foreach (var encodedMove in history)
        {
            int from = (encodedMove / 10000) - 1;
            int to = encodedMove % 10000;
            // Take the Brain moved to the printed board's layout; a game saved on the old board stops
            // replaying at its first move that is no longer legal rather than leaving pieces in odd places.
            if (_currentRules.Type == GameType.TakeTheBrain && !_currentRules.GetValidDestinations(board, from, toMove).Contains(to)) break;

            var before = board.Clone();
            if (_currentRules is FirebreakRules && encodedMove == FirebreakRules.TimeoutMove)
                FirebreakRules.Timeout(board);
            else if (_currentRules is OrchardEchoRules && OrchardEchoRules.Together(board) && encodedMove == FirebreakRules.TimeoutMove)
                OrchardEchoRules.Timeout(board);
            else _currentRules.ExecuteMove(board, from, to, toMove);
            applied.Add(encodedMove);
            movers.Add(MoverOf(before, from, to, toMove));
            notations.Add(MoveNotation.Describe(_currentRules, before, board, from, to, toMove));
            positions.Add(board.Clone());

            (result, reason) = NextTurn(board, positions, ref toMove);
            if (result != GameResult.InProgress) break;
        }

        return (board, toMove, result, reason, applied, movers, notations, positions);
    }

    /// <summary>X normally starts; if X has nothing to do yet (e.g. Code Breaker setup), O starts.</summary>
    private Player FirstPlayer(Board board) =>
        !PlayerHasLegalMoves(board, Player.X) && PlayerHasLegalMoves(board, Player.O) ? Player.O : Player.X;

    public async Task HumanMove(int from, int to)
    {
        if (Result != GameResult.InProgress) return;
        if (Mode == GameMode.CvC) return;
        
        var validDests = _currentRules.GetValidDestinations(Board, from, CurrentPlayer);
        if (!validDests.Contains(to)) return;

        await ApplyMoveAsync(from, to);
    }

    public async Task HostMove(int from, int to)
    {
        if (Result != GameResult.InProgress || _currentRules is not IHostedPlay) return;
        if (_currentRules.GetValidDestinations(Board, from, CurrentPlayer).Contains(to)) await ApplyMoveAsync(from, to);
    }

    /// <summary>Whose move this is: the player to move, but in a hosted game the seat written in the move (None for the host).</summary>
    private Player MoverOf(Board before, int from, int to, Player toMove) =>
        _currentRules is FirebreakRules && FirebreakRules.EventHolder(before, from, to) is var holder && holder != Player.None ? holder :
        _currentRules is IHostedPlay show ? show.SeatOf(before, from) : toMove;

    public async Task TriggerAiMove()
    {
        if (Result != GameResult.InProgress) return;
        if (Mode == GameMode.PvP) return;

        // Note: _aiPlayer needs to be updated to return (from, to)
        // For now, I'll assume it returns an encoded move or I'll update it soon.
        int encodedMove = Mode == GameMode.PvC && !GameCatalog.Cooperative(GameType, Board.Variant) && Style != AiStyle.None
            ? _aiPlayer.ChooseStyledMove(Board, CurrentPlayer, _currentRules, Style, _moveHistory.Count > 0 ? _moveHistory[^1] : null)
            : _currentRules is IHistoryAiMoveProvider
                ? _aiPlayer.ChooseMove(Board, CurrentPlayer, MoveDifficulty, _currentRules, _positions)
                : _aiPlayer.ChooseMove(Board, CurrentPlayer, MoveDifficulty, _currentRules);
        int from = (encodedMove / 10000) - 1;
        int to = encodedMove % 10000;

        await ApplyMoveAsync(from, to);
    }

    /// <summary>
    /// Whether the computer plays another move when its own fails. Tests turn it off, so that a fault in a computer
    /// player still fails them. The weekly check calls <see cref="TriggerAiMove"/>, which never stands in.
    /// </summary>
    public static bool StandsInByDefault { get; set; } = true;
    internal bool StandsIn { get; set; } = StandsInByDefault;

    private (Board Board, int Moves)? _stuckAt;
    public bool ComputerStuck => _stuckAt is { } at && ReferenceEquals(at.Board, Board) && at.Moves == _moveHistory.Count && Result == GameResult.InProgress;

    public async Task<bool> TakeComputerTurn()
    {
        try
        {
            await TriggerAiMove();
            return true;
        }
        catch (Exception ex) when (StandsIn && ex is not (OperationCanceledException or ObjectDisposedException))
        {
            // Nothing here says who is playing.
            _logger.LogError(ex, "The computer's move failed. {Game}, rule set {Variant}, {Players} players, {Level}, moves {Moves}",
                GameType, Board.Variant, Board.Players, MoveDifficulty, string.Join(",", _moveHistory));
        }

        // A move that fails is taken back, so the moves on offer can simply be tried. In any order: always the first
        // could hold and let go of the same die for ever.
        var offered = OfferedMoves();
        Random.Shared.Shuffle(offered);
        foreach (var (from, to) in offered)
        {
            try
            {
                await ApplyMoveAsync(from, to);
                return true;
            }
            catch (Exception ex) when (ex is not (OperationCanceledException or ObjectDisposedException))
            {
                _logger.LogDebug(ex, "Nor does {From} to {To}.", from, to);
            }
        }
        _logger.LogError("The computer has no move that works. {Game}, rule set {Variant}, {Players} players, {Level}, moves {Moves}",
            GameType, Board.Variant, Board.Players, MoveDifficulty, string.Join(",", _moveHistory));
        _stuckAt = (Board, _moveHistory.Count);
        return false;
    }

    /// <summary>Every move the player to move is offered, on the board and by button.</summary>
    private (int From, int To)[] OfferedMoves()
    {
        try
        {
            var buttons = (_currentRules as IGameActions)?.GetActions(Board, CurrentPlayer) ?? [];
            return [.. _currentRules.GetAvailableMoves(Board, CurrentPlayer).Distinct()
                    .SelectMany(from => _currentRules.GetValidDestinations(Board, from, CurrentPlayer).Select(to => (from, to)))
                    .Where(m => m.from >= 0 || buttons.All(b => b.Cell != m.to)), // a click on the dice is their button's move
                .. buttons.Select(b => (b.From, b.To))];
        }
        catch (Exception ex) when (ex is not (OperationCanceledException or ObjectDisposedException))
        {
            _logger.LogError(ex, "The moves of {Game} can't be listed.", GameType);
            return [];
        }
    }

    public async Task UndoMove()
    {
        if (!CanUndo) return;

        // Rebuild by replaying history minus the last move. Against the computer, keep
        // rewinding until it is the human's turn again so their own last move is undone
        // (turns don't always alternate: passes, Code Breaker guesses, and so on).
        int keep = _moveHistory.Count - 1;
        if (Mode == GameMode.PvC)
        {
            while (keep > 0 && Replay(CurrentConfiguration, _moveHistory.Take(keep)).ToMove != HumanSide)
                keep--;
        }

        if (keep < UndoFloor) return;
        await RestoreGame(GameType, Mode, Difficulty, CurrentConfiguration, _moveHistory.Take(keep).ToList());
    }

    public IReadOnlyList<int> GetValidDestinations(int from) => _currentRules.GetValidDestinations(Board, from, CurrentPlayer);
    public IReadOnlyList<int> GetAvailableMoves() => _currentRules.GetAvailableMoves(Board, CurrentPlayer);

    private async Task ApplyMoveAsync(int from, int to)
    {
        var before = Board.Clone();
        var mover = CurrentPlayer;
        var toMove = CurrentPlayer;
        int played = _moveHistory.Count, positions = _positions.Count;
        try
        {
            _currentRules.ExecuteMove(Board, from, to, CurrentPlayer);
            _moveHistory.Add((from + 1) * 10000 + to);
            _movers.Add(MoverOf(before, from, to, CurrentPlayer));
            _notations.Add(MoveNotation.Describe(_currentRules, before, Board, from, to, CurrentPlayer));
            _positions.Add(Board.Clone());
            (Result, ResultReason) = NextTurn(Board, _positions, ref toMove);
        }
        catch
        {
            // A move that fails leaves no trace, however far it got, so the game can go on.
            Board = before;
            _moveHistory.RemoveRange(played, _moveHistory.Count - played);
            _movers.RemoveRange(played, _movers.Count - played);
            _notations.RemoveRange(played, _notations.Count - played);
            _positions.RemoveRange(positions, _positions.Count - positions);
            throw;
        }
        CurrentPlayer = toMove;
        if (Result != GameResult.InProgress) Clock?.Stop();
        else Clock?.MoveMade(mover, toMove);
        await NotifyGameStateChangedAsync();
    }

    /// <summary>
    /// Hands the turn to the next player round the table who can move; players who can't are
    /// skipped (a pass), and if nobody else can, the same player keeps it. Returns the game result
    /// after the move, with a reason when the rules give one
    /// (<see cref="IPositionHistoryRules"/>: repetition, the 50-move rule…).
    /// </summary>
    private (GameResult Result, string? Reason) NextTurn(Board board, IReadOnlyList<Board> positions, ref Player toMove)
    {
        var nextPlayer = toMove.Next(board.Players);
        var result = _currentRules.CheckResult(board, nextPlayer);
        string? reason = result.IsShared() ? (_currentRules as TableGame)?.DescribeResult(board, p => p.ToString()) : null;
        if (_currentRules is IPositionHistoryRules history && history.CheckHistory(positions, nextPlayer) is { } verdict)
            (result, reason) = verdict;
        if (result != GameResult.InProgress) return (result, reason);
        for (int tried = 1; tried < board.Players; tried++, nextPlayer = nextPlayer.Next(board.Players))
        {
            if (PlayerHasLegalMoves(board, nextPlayer)) { toMove = nextPlayer; break; }
        }
        return (result, reason);
    }

    /// <summary>A fresh clock for the current game, if it is played with one; not running until the first move.</summary>
    private void ResetClock()
    {
        Clock?.Dispose();
        Clock = CurrentConfiguration.Clock is { } control && CurrentConfiguration.Players == 2 && Mode != GameMode.CvC && Result == GameResult.InProgress
            ? new GameClock(control, _time, OnFlagged)
            : null;
    }

    /// <summary>A player's clock reached zero on the timer thread.</summary>
    private void OnFlagged(Player player)
    {
        if (Result != GameResult.InProgress || CurrentPlayer != player) return;
        if (GameCatalog.Cooperative(GameType, Board.Variant))
        {
            // Record the expiry for saves and room replay. No player can submit this move.
            if (_currentRules is FirebreakRules) FirebreakRules.Timeout(Board);
            else OrchardEchoRules.Timeout(Board);
            _moveHistory.Add(FirebreakRules.TimeoutMove);
            _movers.Add(player);
            _notations.Add("Out of time");
            _positions.Add(Board.Clone());
            Result = GameResult.SharedLoss;
        }
        else Result = (player == Player.X ? Player.O : Player.X).WinFor();
        ResultReason = "Out of time";
        _ = NotifyFlaggedAsync();
    }

    private async Task NotifyFlaggedAsync()
    {
        try { await NotifyGameStateChangedAsync(); }
        catch (Exception ex) { _logger.LogError(ex, "Announcing a time-out failed."); }
    }

    private bool PlayerHasLegalMoves(Board board, Player player)
    {
        var availableMoves = _currentRules.GetAvailableMoves(board, player);
        if (availableMoves.Count == 0) return false;
        if (!availableMoves.Contains(-1)) return true;

        // Go requires an explicit pass even when every empty intersection is illegal.
        return _currentRules is GoRules && _currentRules.GetValidDestinations(board, GoRules.PassFrom, player).Count > 0
            || _currentRules.GetValidDestinations(board, -1, player).Count > 0;
    }

    private async Task NotifyGameStateChangedAsync()
    {
        var handlers = GameStateChanged?.GetInvocationList().OfType<Func<Task>>().ToArray();
        if (handlers is null || handlers.Length == 0)
            return;

        await Task.WhenAll(handlers.Select(InvokeHandlerAsync));
    }

    private async Task InvokeHandlerAsync(Func<Task> handler)
    {
        try
        {
            await handler().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Game state change handler threw an exception.");
        }
    }
}
