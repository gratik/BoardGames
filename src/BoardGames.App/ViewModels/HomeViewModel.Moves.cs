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
    // ── Human moves: selection, hover, promotion, actions, undo ─────

    public int? SelectedSourceIndex { get; private set; }
    public IReadOnlyList<int>? ValidDestinations { get; private set; }
    public int? HoveredIndex { get; private set; }
    public IReadOnlyList<int>? HoveredValidDestinations { get; private set; }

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
                    var mover = _engine.CurrentPlayer;
                    await PlayMoveAsync(SelectedSourceIndex.Value, index);
                    SelectedSourceIndex = null;
                    ValidDestinations = null;
                    KeepSelectedIfItMustGoOn(index, mover);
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

    /// <summary>
    /// When the piece just moved is the only one that may move next, in the same turn (an Amazons queen
    /// firing its arrow, a chain of jumps), keep it selected so the next click is just the destination.
    /// </summary>
    private void KeepSelectedIfItMustGoOn(int movedTo, Player mover)
    {
        if (_engine.Result != GameResult.InProgress || _engine.CurrentPlayer != mover || IsAiTurn) return;
        if (_engine.GetAvailableMoves() is not [var only] || only != movedTo) return;
        SelectedSourceIndex = movedTo;
        ValidDestinations = OnBoard(_engine.GetValidDestinations(movedTo));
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
        if (!_engine.CanUndo || IsOnline || Tutorial is not null || Puzzle is not null || _gauntletPlaying) return; // a gauntlet game stands, like one with a clock
        IsAiThinking = false;
        _cvcScheduler.Cancel();
        await _engine.UndoMove();
        NotifyStateChanged();
    }

    /// <summary>What the human should do next in games with a setup phase (fleet placement, code setting).</summary>
    /// Once the game is over, how it was decided, where the rules say more than the winner (Gin Rummy's score).
    public string? PhaseHint =>
        _engine.Result != GameResult.InProgress
            ? (_engine.Rules as BoardGames.App.Core.Interfaces.IPhaseDescriber)?.DescribeResult(_engine.Board, NameOf)
        : Mode != GameMode.CvC && !IsAiTurn && !InputLocked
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
}
