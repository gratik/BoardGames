using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;

namespace BoardGames.App.Core.Review;

public enum ReviewVerdict
{
    /// <summary>The mover could have forced a win and didn't.</summary>
    MissedWin,

    /// <summary>The move let the other side win straight away, when another move didn't.</summary>
    Blunder,
}

/// <summary>A move the review flags, by its index in the game's history.</summary>
/// <param name="Better">A move that would have been better (the win, or a safe move).</param>
/// <param name="Threat">For a blunder, the reply that wins for the other side.</param>
/// <param name="WinIn">For a missed win, how many of the mover's own moves the win took.</param>
public sealed record MoveReview(int MoveIndex, Player Mover, ReviewVerdict Verdict, string Played, string Better, string? Threat = null, int WinIn = 0);

/// <summary>
/// Looks back over a finished game for the moments that decided it: forced wins that were missed and
/// moves that handed the other side a win. Every verdict comes from an exact search, not the computer
/// players' scoring, so it is only ever claimed when it is certain; anything the search can't settle
/// within its budget is left alone. Only two-player games without dice, cards, hidden pieces or extra
/// actions (passes, drops) are reviewed: in those, a "forced win" could be wrong.
/// </summary>
public sealed class GameReviewer(IGameRules rules)
{
    /// <summary>How many positions one verdict may search before it is given up.</summary>
    public const int NodeBudget = 60_000;

    private static readonly HashSet<GameType> Unsupported =
    [
        // Chance: dice, cowries, sticks, cards.
        GameType.Backgammon, GameType.SnakesAndLadders, GameType.Ludo, GameType.Pachisi, GameType.RainbowTrail,
        GameType.Knockabout, GameType.Ur, GameType.Senet, GameType.Goose, GameType.Patolli, GameType.Puluc, GameType.LandlordsGame, GameType.SwingsAndRoundabouts, GameType.Yacht, GameType.ShutTheBox,
        // Hidden information.
        GameType.Battleship, GameType.CodeBreaker, GameType.Dominoes, GameType.CrazyEights, GameType.GinRummy, GameType.Cribbage, GameType.Hearts, GameType.Whist, GameType.Spades, GameType.Baloot, GameType.Belot, GameType.Mahjong,
        // Two moves to a turn (a queen, then its arrow; a jump, then the second piece taken):
        // "a win in two moves" would count half-turns.
        GameType.Amazons, GameType.Yote,
        // More than two players, or no win until the end (scored).
        GameType.ChineseCheckers, GameType.Go, GameType.DotsAndBoxes, GameType.Mancala, GameType.ToguzKorgool, GameType.Bao, GameType.Omweso, GameType.Othello,
    ];

    /// <summary>Whether <paramref name="game"/> can be reviewed (see the class summary).</summary>
    public static bool Supports(GameType game) => !Unsupported.Contains(game) && !typeof(IGameActions).IsAssignableFrom(GameCatalog.Get(game).RulesType);

    private int _nodes;

    /// <summary>
    /// Reviews the moves of <paramref name="sides"/> (both sides when null).
    /// <paramref name="positionBefore"/> gives the board and the side to move before each move.
    /// </summary>
    public IReadOnlyList<MoveReview> Review(IReadOnlyList<int> history, IReadOnlyList<Player> movers,
        Func<int, (Board Board, Player ToMove)> positionBefore, IReadOnlySet<Player>? sides = null, CancellationToken cancel = default)
    {
        var found = new List<MoveReview>();
        for (int i = 0; i < history.Count && i < movers.Count; i++)
        {
            cancel.ThrowIfCancellationRequested();
            var mover = movers[i];
            if (sides is not null && !sides.Contains(mover)) continue;
            var (board, toMove) = positionBefore(i);
            if (toMove != mover) continue; // a replay that doesn't match: say nothing
            if (ReviewMove(i, board, mover, (history[i] / 10000 - 1, history[i] % 10000)) is { } review) found.Add(review);
        }
        return found;
    }

    /// <summary>The verdict on one move, or null if it was fine (or the search couldn't tell in time).</summary>
    public MoveReview? ReviewMove(int index, Board board, Player mover, (int From, int To) played)
    {
        try
        {
            string playedText = Describe(board, played, mover);

            // A missed win: a forced win in 1 (or 2) was there, and the move played keeps none.
            for (int k = 1; k <= 2; k++)
            {
                _nodes = 0;
                var win = Moves(board, mover).FirstOrDefault(m => WinsWith(board, mover, m, k));
                if (win == default) continue;
                _nodes = 0;
                if (WinsWith(board, mover, played, 2)) return null; // took it, or still wins as good as at once
                return new MoveReview(index, mover, ReviewVerdict.MissedWin, playedText, Describe(board, win, mover), WinIn: k);
            }

            // A blunder: after the move the other side wins at once, though another move would have stopped that.
            _nodes = 0;
            if (ThreatAfter(board, mover, played) is not { } threat) return null;
            var safe = Moves(board, mover).Where(m => m != played && ThreatAfter(board, mover, m) is null)
                .OrderByDescending(m => Score(board, mover, m)).FirstOrDefault();
            if (safe == default) return null; // every move loses: not the move's fault
            return new MoveReview(index, mover, ReviewVerdict.Blunder, playedText, Describe(board, safe, mover), threat);
        }
        catch (SearchBudgetExceeded)
        {
            return null;
        }
    }

    // ── Search ──────────────────────────────────────────────────────

    private sealed class SearchBudgetExceeded : Exception;

    private List<(int From, int To)> Moves(Board b, Player p)
    {
        var list = new List<(int, int)>();
        foreach (var f in rules.GetAvailableMoves(b, p))
            foreach (var t in rules.GetValidDestinations(b, f, p)) list.Add((f, t));
        return list;
    }

    private static Player Other(Player p) => p == Player.X ? Player.O : Player.X;
    private static GameResult WinFor(Player p) => p == Player.X ? GameResult.XWins : GameResult.OWins;

    /// <summary>After <paramref name="mover"/>'s move: the result, and who moves next (as the engine decides it).</summary>
    private (GameResult Result, Player Next) After(Board b, Player mover)
    {
        var next = Other(mover);
        var result = rules.CheckResult(b, next);
        if (result != GameResult.InProgress) return (result, next);
        return (result, Moves(b, next).Count > 0 ? next : mover);
    }

    private Board Play(Board b, (int From, int To) m, Player p)
    {
        if (++_nodes > NodeBudget) throw new SearchBudgetExceeded();
        var copy = b.Clone();
        rules.ExecuteMove(copy, m.From, m.To, p);
        return copy;
    }

    /// <summary>Whether playing <paramref name="m"/> forces a win within <paramref name="left"/> of the learner's moves.</summary>
    private bool WinsWith(Board b, Player learner, (int From, int To) m, int left)
    {
        var after = Play(b, m, learner);
        var (result, next) = After(after, learner);
        return result == WinFor(learner) || result == GameResult.InProgress && Wins(after, next, learner, left - 1);
    }

    private bool Wins(Board b, Player mover, Player learner, int left)
    {
        if (mover == learner) return left > 0 && Moves(b, mover).Any(m => WinsWith(b, learner, m, left));
        var replies = Moves(b, mover);
        if (replies.Count == 0) return false;
        foreach (var m in replies)
        {
            var after = Play(b, m, mover);
            var (result, next) = After(after, mover);
            if (result == WinFor(learner)) continue;
            if (result != GameResult.InProgress || !Wins(after, next, learner, left)) return false;
        }
        return true;
    }

    /// <summary>The other side's immediate winning reply after <paramref name="m"/>, described; null if there is none.</summary>
    private string? ThreatAfter(Board b, Player mover, (int From, int To) m)
    {
        var after = Play(b, m, mover);
        var (result, next) = After(after, mover);
        if (result != GameResult.InProgress || next == mover) return null;
        foreach (var reply in Moves(after, next))
        {
            var end = Play(after, reply, next);
            if (rules.CheckResult(end, mover) == WinFor(next)) return Describe(after, reply, next);
        }
        return null;
    }

    private int Score(Board b, Player mover, (int From, int To) m) => rules.HeuristicEvaluate(Play(b, m, mover), mover);

    private string Describe(Board b, (int From, int To) m, Player p)
    {
        var after = b.Clone();
        rules.ExecuteMove(after, m.From, m.To, p);
        return MoveNotation.Describe(rules, b, after, m.From, m.To, p);
    }
}

/// <summary>How the move list marks a reviewed move.</summary>
/// <param name="Symbol">Short mark beside the move, chess-style: ?? for a blunder, ?! for a missed win.</param>
/// <param name="Label">The verdict in words, for the tooltip and screen readers.</param>
/// <param name="Note">What happened and what was better, shown when the move is replayed.</param>
public sealed record ReviewMark(string Symbol, string Label, string Note);
