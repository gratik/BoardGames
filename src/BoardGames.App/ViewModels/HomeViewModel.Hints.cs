using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using BoardGames.App.Core.Hints;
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

    /// <summary>The piece (or card) the hint moves, marked beside its destination; null when nothing moves.</summary>
    public IReadOnlyList<int>? HintSpotlight => HintIndex is not null && _hintFrom is { } from ? [from] : null;

    private int? _hintFrom;

    /// <summary>The suggested move in words; null when there are none that give nothing hidden away.</summary>
    public string? HintMove { get; private set; }

    public string? HintExplanation { get; private set; }
    public IReadOnlyList<AiMoveEvaluation>? AiMoveEvaluations { get; private set; }
    public IReadOnlyList<int>? ForkCells { get; private set; }
    public IReadOnlyList<int>? BlockCells { get; private set; }
    public IReadOnlyList<int>? DrawCells { get; private set; }

    public bool HintsOffered => !SecretHomeworlds && _engine.GameType != GameType.OrchardEcho && _engine.Rules is not BoardGames.App.Core.Interfaces.INoTakeBacks && RoundNow is null;

    public void HandleHintRequested()
    {
        if (Mode != GameMode.PvC || (SelectedGame == GameType.Picnic || SelectedGame.KeepsHandsPrivate(Variant)) && _engine.CurrentPlayer != HumanSide || _engine.Result != GameResult.InProgress || !HintsOffered)
            return;

        // Against an Easy computer the advice still has to be good: Easy plays at random.
        var level = Difficulty == Difficulty.Easy ? Difficulty.Medium : Difficulty;
        var (board, player) = (_engine.Board.Clone(), _engine.CurrentPlayer);
        var move = _aiPlayer.ChooseMove(board.Clone(), player, level, _engine.Rules);
        var (from, to) = (move / 10000 - 1, move % 10000);
        HintIndex = SelectedGame == GameType.Firebreak && from != -1 ? FirebreakRules.TurnCellOf(board) : SelectedGame == GameType.Picnic && from >= 0 && from < board.CellCount ? from : to % board.CellCount;
        _hintFrom = from >= 0 && from < board.CellCount && from != HintIndex ? from : null;
        (HintMove, HintExplanation) = SelectedGame == GameType.Picnic && to is >= PicnicRules.Offer and < PicnicRules.Offer + 4
            ? new HintText("Choose the marked card.", "The others go back.")
            : new HintExplainer(_engine.Rules).Explain(board, player, from, to, InCheck);
        UsedHint = true;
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
