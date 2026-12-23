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

public sealed partial class HomeViewModel
{
    // ── Hints and Tic-Tac-Toe highlights ────────────────────────────

    public int? HintIndex { get; private set; }

    public string? HintExplanation { get; private set; }
    public IReadOnlyList<AiMoveEvaluation>? AiMoveEvaluations { get; private set; }
    public IReadOnlyList<int>? ForkCells { get; private set; }
    public IReadOnlyList<int>? BlockCells { get; private set; }
    public IReadOnlyList<int>? DrawCells { get; private set; }

    public bool HintsOffered => _engine.Rules is not BoardGames.App.Core.Interfaces.INoTakeBacks && RoundNow is null;

    public void HandleHintRequested()
    {
        if (Mode != GameMode.PvC || _engine.Result != GameResult.InProgress || !HintsOffered)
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

    private void ComputeSpecialHighlights()
    {
        // Online they would be the computer helping one player, so no fork, block or draw highlights there.
        if (SelectedGame != GameType.TicTacToe || IsOnline)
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
}
