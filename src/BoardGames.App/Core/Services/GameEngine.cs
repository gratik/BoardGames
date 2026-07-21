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

    public GameEngine(IAiPlayer aiPlayer, IEnumerable<IGameRules> rulesets, ILogger<GameEngine> logger)
    {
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
    public GameMode Mode { get; private set; } = GameMode.PvP;
    public GameType GameType => _currentRules.Type;
    public Difficulty Difficulty { get; private set; } = Difficulty.Medium;
    public bool CanUndo => _moveHistory.Count > 0;
    public BoardConfiguration CurrentConfiguration { get; private set; }
    public IReadOnlyList<int> MoveHistory => _moveHistory;
    public IGameRules Rules => _currentRules;
    public event Func<Task>? GameStateChanged;

    public async Task StartGame(GameType type, GameMode mode, Difficulty difficulty, BoardConfiguration configuration)
    {
        _currentRules = _rulesets.First(r => r.Type == type);
        Board = new Board(configuration);
        _currentRules.InitializeBoard(Board);
        _moveHistory.Clear();
        CurrentConfiguration = configuration;
        CurrentPlayer = Player.X;
        Result = GameResult.InProgress;
        Mode = mode;
        Difficulty = difficulty;
        await NotifyGameStateChangedAsync();
    }

    public async Task RestoreGame(GameType type, GameMode mode, Difficulty difficulty, BoardConfiguration configuration, IEnumerable<int> history)
    {
        _currentRules = _rulesets.First(r => r.Type == type);
        Board = new Board(configuration);
        _currentRules.InitializeBoard(Board);
        _moveHistory.Clear();
        CurrentConfiguration = configuration;
        CurrentPlayer = Player.X;
        Result = GameResult.InProgress;
        Mode = mode;
        Difficulty = difficulty;

        foreach (var encodedMove in history)
        {
            int from = (encodedMove / 10000) - 1;
            int to = encodedMove % 10000;
            
            _currentRules.ExecuteMove(Board, from, to, CurrentPlayer);
            _moveHistory.Add(encodedMove);

            if (!TryAdvanceTurn(out var restoreResult))
            {
                Result = restoreResult;
                break;
            }
        }

        await NotifyGameStateChangedAsync();
    }

    public async Task HumanMove(int from, int to)
    {
        if (Result != GameResult.InProgress) return;
        if (Mode == GameMode.CvC) return;
        
        var validDests = _currentRules.GetValidDestinations(Board, from, CurrentPlayer);
        if (!validDests.Contains(to)) return;

        await ApplyMoveAsync(from, to);
    }

    public async Task TriggerAiMove()
    {
        if (Result != GameResult.InProgress) return;
        if (Mode == GameMode.PvP) return;

        // Note: _aiPlayer needs to be updated to return (from, to)
        // For now, I'll assume it returns an encoded move or I'll update it soon.
        int encodedMove = _aiPlayer.ChooseMove(Board, CurrentPlayer, Difficulty, _currentRules);
        int from = (encodedMove / 10000) - 1;
        int to = encodedMove % 10000;

        await ApplyMoveAsync(from, to);
    }

    public async Task UndoMove()
    {
        if (!CanUndo) return;

        // Undo is tricky for movement games if we don't store what was captured.
        // For now, I'll just re-initialize and replay history except the last move.
        var history = _moveHistory.Take(_moveHistory.Count - 1).ToList();
        if (Mode == GameMode.PvC && history.Count > 0 && CurrentPlayer == Player.X)
        {
            history = history.Take(history.Count - 1).ToList();
        }

        await RestoreGame(GameType, Mode, Difficulty, CurrentConfiguration, history);
    }

    public IReadOnlyList<int> GetValidDestinations(int from) => _currentRules.GetValidDestinations(Board, from, CurrentPlayer);
    public IReadOnlyList<int> GetAvailableMoves() => _currentRules.GetAvailableMoves(Board, CurrentPlayer);

    private async Task ApplyMoveAsync(int from, int to)
    {
        _currentRules.ExecuteMove(Board, from, to, CurrentPlayer);
        _moveHistory.Add((from + 1) * 10000 + to);
        TryAdvanceTurn(out var moveResult);
        Result = moveResult;
        await NotifyGameStateChangedAsync();
    }

    private bool TryAdvanceTurn(out GameResult result)
    {
        var nextPlayer = CurrentPlayer == Player.X ? Player.O : Player.X;
        result = _currentRules.CheckResult(Board, nextPlayer);

        if (result != GameResult.InProgress)
            return false;

        if (PlayerHasLegalMoves(nextPlayer))
        {
            CurrentPlayer = nextPlayer;
            return true;
        }

        result = _currentRules.CheckResult(Board, nextPlayer);
        return false;
    }

    private bool PlayerHasLegalMoves(Player player)
    {
        var availableMoves = _currentRules.GetAvailableMoves(Board, player);
        if (availableMoves.Count == 0) return false;
        if (!availableMoves.Contains(-1)) return true;

        return _currentRules.GetValidDestinations(Board, -1, player).Count > 0;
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
