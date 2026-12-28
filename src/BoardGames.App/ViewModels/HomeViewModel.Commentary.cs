using BoardGames.App.Core.Commentary;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Strategies;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── The commentator: a line on each move, from templates ──

    /// <summary>Above this many moves for a side, looking for wins in one is too slow to do on every move (Go, Gomoku).</summary>
    private const int CommentaryMoveBudget = 150;

    private Random _commentaryRandom = new();
    private int _commentedMoves = -1;
    private readonly Dictionary<Player, int> _piecesSeen = [];

    /// <summary>The commentator's line on the last move; null when commentary is off.</summary>
    public string? Commentary { get; private set; }

    /// <summary>For tests: the facts behind the last line.</summary>
    internal MoveFacts? LastFacts { get; private set; }

    /// <summary>For tests: seeded wording.</summary>
    internal void SeedCommentary(int seed) => _commentaryRandom = new Random(seed);

    /// <summary>After each change to the game: a line on what just happened.</summary>
    private void UpdateCommentary()
    {
        if (!Graphics.Commentary || Show is not null /* it has a host already */ || Tutorial is not null || Puzzle is not null)
        {
            Commentary = null;
            RememberPosition();
            return;
        }

        var notations = _engine.MoveNotations;
        if (notations.Count == 0)
        {
            Commentary = $"{GameCatalog.DisplayName(SelectedGame)}: {string.Join(" v ", PlayerTurns.InPlay(PlayerCount).Select(NameOf))}. Here we go!";
            RememberPosition();
            return;
        }
        if (notations.Count == _commentedMoves) return; // the same position again (a save, a re-render)

        bool justPlayed = notations.Count == _commentedMoves + 1; // not an undo, a restore or a jump
        var mover = _engine.MoveMovers[^1];
        var board = _engine.Board;
        var rules = _engine.Rules;
        bool over = _engine.Result != GameResult.InProgress;
        var next = !over && _engine.CurrentPlayer != mover ? _engine.CurrentPlayer : PlayerTurns.InPlay(PlayerCount).FirstOrDefault(p => p != mover);

        int taken = 0;
        if (justPlayed)
            foreach (var (side, before) in _piecesSeen)
                if (side != mover) taken += Math.Max(0, before - StyledMoves.PiecesOf(board, side));

        bool threatens = false, leavesWin = false;
        // Online, the commentator doesn't look ahead: "can you see the win?" would be the computer helping one player.
        if (!SecretHomeworlds && !over && !GameCatalog.Cooperative(SelectedGame, Variant) && !SelectedGame.KeepsHandsPrivate(Variant) && next != mover && !IsOnline)
        {
            try
            {
                if (MoveCount(board, next, rules) <= CommentaryMoveBudget)
                    leavesWin = WeightedStrategy.FindWinningMove(board, next, rules) is not null;
                if (!leavesWin && MoveCount(board, mover, rules) <= CommentaryMoveBudget)
                    threatens = WeightedStrategy.FindWinningMove(board, mover, rules) is not null;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException) { } // a game whose rules don't look ahead out of turn
        }

        LastFacts = new MoveFacts(
            NameOf(mover), NameOf(next), notations[^1], notations.Count,
            Taken: taken,
            Check: !over && SideToMoveInCheck(),
            Threatens: threatens,
            LeavesWin: leavesWin,
            Result: _engine.Result,
            Winner: _engine.Result.Winner() != Player.None ? _engine.WinnerNames(NameOf) : null,
            Reason: _engine.ResultReason);
        Commentary = _engine.EncajeLoser() != Player.None ? ResultTitle + "."
            : rules is KalikRules or TikaRules && !over
            ? $"{NameOf(mover)} {char.ToLowerInvariant(notations[^1][0])}{notations[^1][1..].TrimEnd('.')}."
            : Commentator.Describe(LastFacts, _commentaryRandom);
        RememberPosition();
    }

    private void RememberPosition()
    {
        _commentedMoves = _engine.MoveNotations.Count;
        _piecesSeen.Clear();
        foreach (var side in PlayerTurns.InPlay(PlayerCount)) _piecesSeen[side] = StyledMoves.PiecesOf(_engine.Board, side);
    }

    private static int MoveCount(Board board, Player side, Core.Interfaces.IGameRules rules)
    {
        int n = 0;
        foreach (var from in rules.GetAvailableMoves(board, side))
        {
            n += rules.GetValidDestinations(board, from, side).Count;
            if (n > CommentaryMoveBudget) break;
        }
        return n;
    }
}
