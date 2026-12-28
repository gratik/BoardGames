using System.Diagnostics;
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

    /// <summary>The move let the other side force a win a few moves on, when another move didn't.</summary>
    LetWinSlip,

    /// <summary>The move cost pieces (or boxes, geese…) that another move would have kept.</summary>
    Loss,

    /// <summary>Another move would have won pieces (or boxes, geese…).</summary>
    MissedGain,

    /// <summary>The move left the mover clearly worse off than another would have.</summary>
    WorsePosition,
}

/// <summary>A move the review flags, by its index in the game's history.</summary>
/// <param name="Better">A move that would have been better (the win, or a safe move).</param>
/// <param name="Threat">For a blunder, the reply that wins for the other side.</param>
/// <param name="WinIn">For a missed win, how many of the mover's own moves the win took; 0 when it took longer than two.</param>
/// <param name="Cost">What the move lost or missed, in words ("a rook", "2 seeds"); empty when the game has no words for it.</param>
/// <param name="Solved">The game is solved, so the verdict is what best play gives, not a search a few moves deep.</param>
public sealed record MoveReview(int MoveIndex, Player Mover, ReviewVerdict Verdict, string Played, string Better, string? Threat = null, int WinIn = 0,
    string Cost = "", bool Solved = false)
{
    /// <summary>A move that decided the game, rather than a smaller slip.</summary>
    public bool Decisive => Verdict is ReviewVerdict.Blunder or ReviewVerdict.MissedWin;
}

/// <summary>
/// Looks back over a finished game for its mistakes. Forced wins that were missed and moves that handed
/// the other side a win come from an exact search, so they are only claimed when certain. Smaller
/// mistakes (a dropped piece, a worse position) are weighed on the game's <see cref="ReviewScale"/> a few
/// moves deep, and only claimed when two depths of search agree. Anything a search can't settle within
/// its budget is left alone. Only games without dice, cards or hidden pieces are
/// reviewed, and only between two players, but for Chinese Checkers.
/// </summary>
public sealed class GameReviewer(IGameRules rules)
{
    private readonly ReviewScale? _scale = ReviewScale.For(rules.Type);

    /// <summary>How many positions one verdict may search before it is given up.</summary>
    public const int NodeBudget = 60_000;

    /// <summary>How many positions weighing one move may take, on top of that.</summary>
    public const int WeighBudget = 20_000;

    /// <summary>
    /// How long a move's search for wins may run; the searches for blunders and for smaller mistakes get half as long each. A
    /// position costs far more to work out in some games than others, so counting positions alone doesn't bound it.
    /// </summary>
    public TimeSpan TimeLimit { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>What a whole game's searches for wins may take together: past 120 moves each gets less than a second, or a game of 400 would take minutes.</summary>
    public static readonly TimeSpan GameLimit = TimeSpan.FromMinutes(2);

    /// <summary>The time limit for each move when <paramref name="moves"/> of them are to be reviewed.</summary>
    public TimeSpan LimitFor(int moves) => moves > 0 && GameLimit / moves < TimeLimit ? GameLimit / moves : TimeLimit;

    private TimeSpan? _share;
    private TimeSpan Limit => _share ?? TimeLimit;

    private static readonly HashSet<GameType> Unsupported =
    [
        GameType.Mus, GameType.Truco, GameType.Firebreak,
        // Chance: dice, cowries, sticks, cards.
        GameType.Backgammon, GameType.Muddle, GameType.SnakesAndLadders, GameType.Ludo, GameType.Pachisi, GameType.RainbowTrail,
        GameType.Knockabout, GameType.Ur, GameType.Senet, GameType.Goose, GameType.Patolli, GameType.Puluc, GameType.YutNori, GameType.Sho, GameType.Tab, GameType.LandlordsGame, GameType.SwingsAndRoundabouts, GameType.Yacht, GameType.ShutTheBox,
        // Hidden information.
        GameType.OrchardEcho, GameType.Battleship, GameType.CodeBreaker, GameType.Dominoes, GameType.CrazyEights, GameType.GinRummy, GameType.Cribbage, GameType.Hearts, GameType.Whist, GameType.Spades, GameType.Baloot, GameType.Belot, GameType.Mahjong,
        GameType.KoiKoi, GameType.Hanahuda,
        // Two thousand turns to choose from: all but the last few moves are more than the search can settle.
        GameType.Amazons,
        // No win until the end (scored).
        GameType.Go,
        // A quiz: the questions decide it.
        GameType.KnowYourOnions,
        // Hidden crystals: what was a good call depends on what nobody could see.
        GameType.EchoCave,
        // A game of skill: the hand decides as much as the choice.
        GameType.Lafo,
    ];

    /// <summary>
    /// Games with buttons beside the board (a pass, a pie-rule swap, promoting, stopping a chain) that the
    /// search plays like any other move. Other games with buttons aren't reviewed.
    /// </summary>
    private static readonly HashSet<GameType> ActionsUnderstood =
        [GameType.Janggi, GameType.Shogi, GameType.Fanorona, GameType.Y, GameType.Pegbridge, GameType.Threeways, GameType.Sittuyin, GameType.Senterej, GameType.Highstead, GameType.Bao, GameType.Omweso, GameType.Kharbga];

    /// <summary>Whether <paramref name="game"/> can be reviewed (see the class summary).</summary>
    public static bool Supports(GameType game) => !Unsupported.Contains(game)
        && (ActionsUnderstood.Contains(game) || !typeof(IGameActions).IsAssignableFrom(GameCatalog.Get(game).RulesType));

    /// <summary>Whether <paramref name="game"/> can be reviewed at this player count.</summary>
    public static bool Supports(GameType game, int players) =>
        Supports(game) && (players <= 2 || game == GameType.ChineseCheckers);

    private int _nodes, _limit = NodeBudget;
    private long _started;
    private TimeSpan _allowed;
    private CancellationToken _cancel;

    /// <summary>
    /// Reviews the moves of <paramref name="sides"/> (both sides when null).
    /// <paramref name="positionBefore"/> gives the board and the side to move before each move;
    /// <paramref name="progress"/> is told each move's index as it is looked at.
    /// </summary>
    public IReadOnlyList<MoveReview> Review(IReadOnlyList<int> history, IReadOnlyList<Player> movers,
        Func<int, (Board Board, Player ToMove)> positionBefore, IReadOnlySet<Player>? sides = null, CancellationToken cancel = default, Action<int>? progress = null)
    {
        _cancel = cancel;
        var found = new List<MoveReview>();
        _share = LimitFor(movers.Take(history.Count).Count(m => sides is null || sides.Contains(m)));
        for (int i = 0; i < history.Count && i < movers.Count; i++)
        {
            cancel.ThrowIfCancellationRequested();
            var mover = movers[i];
            if (sides is not null && !sides.Contains(mover)) continue;
            progress?.Invoke(i);
            var (board, toMove) = positionBefore(i);
            if (toMove != mover) continue; // a replay that doesn't match: say nothing
            if (ReviewMove(i, board, mover, (history[i] / 10000 - 1, history[i] % 10000)) is { } review) found.Add(review);
        }
        return found;
    }

    /// <summary>The verdict on one move, or null if it was fine (or the search couldn't tell in time).</summary>
    public MoveReview? ReviewMove(int index, Board board, Player mover, (int From, int To) played)
    {
        if (board.Players != 2) return Supports(rules.Type, board.Players) && board.Players > 2 ? ReviewRace(index, board, mover, played) : null;
        if (rules is SenterejRules senterej && !senterej.CanLookAhead(board)) return null;
        if (rules is HighsteadRules && !HighsteadRules.CanLookAhead(board)) return null;
        if (rules is OmwesoRules && !OmwesoRules.CanLookAhead(board)) return null;
        string playedText = Describe(board, played, mover);
        try
        {
            // A missed win: a forced win in 1 (or 2) was there, and the move played keeps none.
            Begin(NodeBudget, Limit);
            for (int k = 1; k <= 2 && _scale?.WonOnCount != true && MayWinSoon(board, mover); k++)
            {
                _nodes = 0;
                var win = Moves(board, mover).FirstOrDefault(m => WinsWith(board, mover, m, k), None);
                if (win == None) continue;
                _nodes = 0;
                if (WinsWith(board, mover, played, 2)) return null; // took it, or still wins as good as at once
                return new MoveReview(index, mover, ReviewVerdict.MissedWin, playedText, Describe(board, win, mover), WinIn: k);
            }
        }
        catch (SearchBudgetExceeded)
        {
            // Too wide open to be sure of a win: a mistake may still show.
        }

        try
        {
            // A blunder: after the move the other side wins at once, though another move would have stopped that.
            Begin(NodeBudget, Limit / 2);
            if (MayWinSoon(board, Other(mover)) && ThreatAfter(board, mover, played) is { } threat)
            {
                var safe = Moves(board, mover).Where(m => m != played && ThreatAfter(board, mover, m) is null)
                    .OrderByDescending(m => Score(board, mover, m)).FirstOrDefault(None);
                if (safe == None) return null; // every move loses: not the move's fault
                return new MoveReview(index, mover, ReviewVerdict.Blunder, playedText, Describe(board, safe, mover), threat);
            }
        }
        catch (SearchBudgetExceeded)
        {
        }

        if (_scale is null) return null;
        return _scale.Solved is { } solved ? CheckSolved(solved, index, board, mover, played, playedText)
            : _scale.When?.Invoke(rules, board, mover) == false ? null
            : Weigh(_scale, index, board, mover, played, playedText);
    }

    /// <summary>
    /// A race between three or more (Chinese Checkers): only the mover's own way home is looked at, over this move and
    /// their next, as if the others stood still. A move is a mistake when it is clearly behind both at once and a move
    /// later, so neither preparing a chain of hops nor leaving one for the next turn is, and only when it didn't hold a
    /// rival up by as much.
    /// </summary>
    private MoveReview? ReviewRace(int index, Board board, Player mover, (int From, int To) played)
    {
        const int Clear = 3;
        string playedText = Describe(board, played, mover);
        int Steps(Board b, Player p) => ChineseCheckersRules.StepsToGoal(b, p);
        int Soonest(Board b, Player p) => Moves(b, p).Select(m => Steps(Play(b, m, p), p)).Append(Steps(b, p)).Min();
        try
        {
            Begin(WeighBudget, Limit);
            var choices = Moves(board, mover).Select(m => (Move: m, After: Play(board, m, mover))).ToList();
            if (choices.All(c => c.Move != played)) return null;
            var wins = choices.Where(c => rules.CheckResult(c.After, mover.Next(board.Players)) == mover.WinFor()).Select(c => c.Move).ToList();
            if (wins.Count > 0)
                return wins.Contains(played) ? null : new MoveReview(index, mover, ReviewVerdict.MissedWin, playedText, Describe(board, wins[0], mover), WinIn: 1);

            var weighed = choices.Select(c => (c.Move, c.After, Now: Steps(c.After, mover), Next: Soonest(c.After, mover))).ToList();
            var mine = weighed.First(c => c.Move == played);
            var best = weighed.OrderBy(c => c.Next).ThenBy(c => c.Now).First();
            int cost = mine.Next - best.Next;
            if (cost < Clear || mine.Now - best.Now < Clear) return null;

            foreach (var rival in PlayerTurns.InPlay(board.Players).Where(p => p != mover))
                if (Soonest(mine.After, rival) - Soonest(best.After, rival) >= cost) return null;

            // The computer's own choice is better advice, when it does as well.
            if ((rules as IAiMoveProvider)?.ChooseAiMove(board.Clone(), mover, Difficulty.Medium) is int code
                && weighed.Any(c => c.Move == (code / 10000 - 1, code % 10000) && c.Next == best.Next)) best.Move = (code / 10000 - 1, code % 10000);
            return new MoveReview(index, mover, ReviewVerdict.WorsePosition, playedText, Describe(board, best.Move, mover), Cost: _scale!.Words(100 * cost));
        }
        catch (SearchBudgetExceeded)
        {
            return null;
        }
    }

    // ── Smaller mistakes ────────────────────────────────────────────

    private static readonly (int From, int To) None = (int.MinValue, 0);

    /// <summary>In a solved game, whether the move gave up a win or a draw that best play held.</summary>
    private MoveReview? CheckSolved(Func<Board, Player, Player, int> solved, int index, Board board, Player mover, (int From, int To) played, string playedText)
    {
        Begin(NodeBudget, Limit);
        int Outcome((int From, int To) m)
        {
            var after = Play(board, m, mover);
            var (result, next) = After(after, mover);
            return result == GameResult.InProgress ? solved(after, mover, next) : result == WinFor(mover) ? 1 : result == GameResult.Draw ? 0 : -1;
        }
        int got = Outcome(played);
        if (got == 1) return null;
        var best = Moves(board, mover).Select(m => (Move: m, Value: Outcome(m))).MaxBy(m => m.Value);
        return best.Value <= got ? null
            : new MoveReview(index, mover, best.Value == 1 ? ReviewVerdict.MissedWin : ReviewVerdict.LetWinSlip, playedText, Describe(board, best.Move, mover), Solved: true);
    }

    private const int Won = 10_000_000, Decided = Won - 1000, Everything = int.MaxValue;

    /// <summary>How many captures in a row are followed past the depth, and how long any line may get.</summary>
    private const int MaxCaptures = 8, MaxLine = 24;

    /// <summary>
    /// Weighs the move against the others, a move deeper each time. A verdict stands when the last two
    /// depths that finished both give it, so a loss that is only pushed past the end of the search isn't
    /// taken for one that is avoided. (A forced win for the other side is exact: one depth is enough.)
    /// </summary>
    private MoveReview? Weigh(ReviewScale scale, int index, Board board, Player mover, (int From, int To) played, string playedText)
    {
        Begin(WeighBudget, Limit / 2);
        MoveReview? verdict = null;
        _confirmed = null;
        try
        {
            int now = scale.Score(rules, board, mover);
            var others = Moves(board, mover).Where(m => m != played)
                .Select(m => (Move: m, After: Play(board, m, mover)))
                .OrderByDescending(m => scale.Score(rules, m.After, mover)).ToList();
            var after = Play(board, played, mover);
            for (int depth = 0; depth <= scale.MaxDepth; depth++)
            {
                var found = WeighAt(depth);
                bool sure = scale.MaxDepth == 0 || found is null || found.Verdict == ReviewVerdict.LetWinSlip
                    || verdict is not null && verdict.Verdict == found.Verdict;
                verdict = found;
                if (depth == scale.MaxDepth && !sure) return null;
                if (depth >= 1) (_confirmed, _confirmedDepth, _confirmedAim) = (sure ? found : null, _aimDepth, _aim);
                if (found is null && depth == scale.MaxDepth - 1) return null; // the last depth would have to agree
            }
            return verdict is null ? null : Advise(scale, board, verdict, _aimDepth, _aim);

            MoveReview? WeighAt(int depth)
            {
                _threat = null;
                int got = Value(scale, after, mover, mover, depth, -Everything, Everything, 1, 0);
                if (got >= Decided) return null;
                string? threat = _threat is { } t ? Describe(after, t, Other(mover)) : null;
                bool lost = got <= -Decided;
                int floor = lost ? -Decided : got + scale.Margin - 1, best = floor;
                var better = None;
                foreach (var (move, position) in others)
                {
                    int v = Value(scale, position, mover, mover, depth, best, Everything, 1, 0);
                    if (v <= best) continue;
                    (best, better) = (v, move);
                    if (v >= Decided) break;
                }
                if (better == None) return null;
                string betterText = Describe(board, better, mover);
                (_aimDepth, _aim) = (depth, best);
                if (best >= Decided) return scale.WonOnCount ? null : new MoveReview(index, mover, ReviewVerdict.MissedWin, playedText, betterText);
                if (lost) return new MoveReview(index, mover, ReviewVerdict.LetWinSlip, playedText, betterText, threat);
                if (!scale.Counts) return new MoveReview(index, mover, ReviewVerdict.WorsePosition, playedText, betterText, Cost: scale.Words(best - got));
                int dropped = Math.Min(best, now) - got, missed = best - Math.Max(got, now);
                if (dropped >= scale.Margin)
                    return new MoveReview(index, mover, ReviewVerdict.Loss, playedText, betterText, threat, Cost: scale.Words(now - got));
                if (missed >= scale.Margin)
                    return new MoveReview(index, mover, ReviewVerdict.MissedGain, playedText, betterText, Cost: scale.Words(best - now));
                return null;
            }
        }
        catch (SearchBudgetExceeded)
        {
            return _confirmed is null ? null : Advise(scale, board, _confirmed, _confirmedDepth, _confirmedAim);
        }
    }

    /// <summary>
    /// Many moves often do equally well on the scale: name the computer player's choice if it is one of
    /// them, which makes better advice than the first that was found.
    /// </summary>
    private MoveReview Advise(ReviewScale scale, Board board, MoveReview review, int depth, int value)
    {
        if ((rules as IAiMoveProvider)?.ChooseAiMove(board.Clone(), review.Mover, Difficulty.Medium) is not int code) return review;
        var move = (From: code / 10000 - 1, To: code % 10000);
        if (!Moves(board, review.Mover).Contains(move)) return review;
        Begin(WeighBudget, Limit / 2);
        try
        {
            bool asGood = Value(scale, Play(board, move, review.Mover), review.Mover, review.Mover, depth, value - 1, Everything, 1, 0) >= value;
            return asGood ? review with { Better = Describe(board, move, review.Mover) } : review;
        }
        catch (SearchBudgetExceeded)
        {
            return review;
        }
    }

    private MoveReview? _confirmed;
    private int _aimDepth, _aim, _confirmedDepth, _confirmedAim;
    private (int From, int To)? _threat;

    /// <summary>
    /// What the position is worth to <paramref name="me"/> (alpha-beta), <paramref name="last"/> having just
    /// moved: <paramref name="depth"/> more moves, then captures only. Forced wins and losses come out past
    /// <see cref="Decided"/>.
    /// </summary>
    private int Value(ReviewScale scale, Board b, Player last, Player me, int depth, int alpha, int beta, int ply, int captures)
    {
        var next = Other(last);
        int still = scale.Score(rules, b, me);
        if (depth <= 0 && scale.Plain && (next == me ? still >= beta : still <= alpha)) return still;
        var result = rules.CheckResult(b, next);
        if (result == GameResult.Draw) return still;
        if (result != GameResult.InProgress) return result == WinFor(me) ? Won - ply : ply - Won;
        if (depth <= 0 && (!scale.Counts || captures >= MaxCaptures) || ply >= MaxLine) return still;

        var moves = Moves(b, next);
        if (moves.Count == 0)
        {
            next = last; // the other side has no move, or the turn goes on (a chain, an extra turn)
            moves = Moves(b, next);
            if (moves.Count == 0) return still;
            if (depth > 0) depth++; // the same turn still: it doesn't use up a move of the look-ahead
        }
        bool mine = next == me;
        var children = moves.Select(m => (Move: m, After: Play(b, m, next))).Select(m => (m.Move, m.After, Score: scale.Score(rules, m.After, me)));
        List<((int From, int To) Move, Board After, int Score)> line;
        int best = mine ? -Everything : Everything;
        if (depth <= 0 && !MidTurn(b))
        {
            var all = children.ToList();
            line = all.Where(c => mine ? c.Score >= still + scale.Margin : c.Score <= still - scale.Margin).ToList();
            if (line.Count < all.Count)
            {
                // Something other than a capture is allowed, so the side to move can leave it there.
                best = still;
                if (mine) alpha = Math.Max(alpha, best); else beta = Math.Min(beta, best);
                if (alpha >= beta) return best;
            }
        }
        else line = children.ToList();
        line.Sort((x, y) => mine ? y.Score.CompareTo(x.Score) : x.Score.CompareTo(y.Score));

        foreach (var (move, after, _) in line)
        {
            int v = Value(scale, after, next, me, depth - 1, alpha, beta, ply + 1, depth <= 0 ? captures + 1 : 0);
            if (mine ? v > best : v < best)
            {
                best = v;
                if (ply == 1 && !mine) _threat = move;
            }
            if (mine) alpha = Math.Max(alpha, best); else beta = Math.Min(beta, best);
            if (alpha >= beta) break;
        }
        return best;
    }

    // ── Search ──────────────────────────────────────────────────────

    private sealed class SearchBudgetExceeded : Exception;

    /// <summary>Starts a search: how many positions it may play and how long it may take.</summary>
    private void Begin(int positions, TimeSpan time) => (_nodes, _limit, _allowed, _started) = (0, positions, time, Stopwatch.GetTimestamp());

    private List<(int From, int To)> Moves(Board b, Player p)
    {
        var list = new List<(int From, int To)>();
        foreach (var f in rules.GetAvailableMoves(b, p))
            foreach (var t in rules.GetValidDestinations(b, f, p)) list.Add((f, t));
        if (rules is IGameActions actions)
            foreach (var a in actions.GetActions(b, p))
                if (!list.Contains((a.From, a.To))) list.Add((a.From, a.To));
        // Highstead's button back from the special build: pressed to and fro, a turn would never end.
        if (rules is HighsteadRules && HighsteadRules.StepOf(b) is HighsteadRules.Step.RoofAny or HighsteadRules.Step.BuildFirst)
            list.RemoveAll(m => m.From == HighsteadRules.SwitchFrom);
        return list;
    }

    /// <summary>Part-way through a turn of several moves: Yoté's jump, with the second piece still to take; Highstead's step, with the building to come; a sowing that stops for a choice; Kharbga's exchange, with the step to come.</summary>
    private bool MidTurn(Board b) => rules switch
    {
        YoteRules => YoteRules.Remover(b) >= 0,
        HighsteadRules => HighsteadRules.MidTurn(b),
        BaoRules => BaoRules.MidTurn(b),
        OmwesoRules => OmwesoRules.MidTurn(b),
        KharbgaRules => KharbgaRules.Exchanging(b),
        _ => false,
    };

    /// <summary>False when a win for <paramref name="p"/> is too far off to look for, which saves the whole search.</summary>
    private bool MayWinSoon(Board b, Player p) => rules is not ChineseCheckersRules || ChineseCheckersRules.MayWinSoon(b, p);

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

    /// <summary>How many moves a line may look ahead: far more than any real one, and far fewer than the stack holds.</summary>
    private const int MaxDeep = 150;
    private int _deep;

    /// <summary>
    /// Looks one move further. A line needn't end by itself: in Under the Log a side whose opponent can't move may go
    /// to and fro for ever, and a stack overflow would take the whole site down.
    /// </summary>
    private T Deeper<T>(Func<T> look)
    {
        if (_deep >= MaxDeep) throw new SearchBudgetExceeded();
        _deep++;
        try { return look(); }
        finally { _deep--; }
    }

    private Board Play(Board b, (int From, int To) m, Player p)
    {
        _cancel.ThrowIfCancellationRequested();
        if (++_nodes > _limit || Stopwatch.GetElapsedTime(_started) > _allowed) throw new SearchBudgetExceeded();
        var copy = b.Clone();
        rules.ExecuteMove(copy, m.From, m.To, p);
        return copy;
    }

    /// <summary>Whether playing <paramref name="m"/> forces a win within <paramref name="left"/> of the learner's turns.</summary>
    private bool WinsWith(Board b, Player learner, (int From, int To) m, int left)
    {
        var after = Play(b, m, learner);
        var (result, next) = After(after, learner);
        return result == WinFor(learner) || result == GameResult.InProgress && Wins(after, next, learner, MidTurn(after) ? left : left - 1);
    }

    private bool Wins(Board b, Player mover, Player learner, int left) => Deeper(() => WinsFrom(b, mover, learner, left));

    private bool WinsFrom(Board b, Player mover, Player learner, int left)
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
        if (MidTurn(after))
        {
            // The turn isn't over: it's lost only if every way to finish it is.
            string? threat = null;
            foreach (var second in Moves(after, mover))
                if ((threat = Deeper(() => ThreatAfter(after, mover, second))) is null) break;
            return threat;
        }
        if (result != GameResult.InProgress || next == mover) return null;
        foreach (var reply in Moves(after, next))
            if (WinsThisTurn(after, next, reply)) return Describe(after, reply, next);
        return null;
    }

    private bool WinsThisTurn(Board b, Player p, (int From, int To) m)
    {
        var end = Play(b, m, p);
        return rules.CheckResult(end, Other(p)) == WinFor(p) || MidTurn(end) && Moves(end, p).Any(second => Deeper(() => WinsThisTurn(end, p, second)));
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
/// <param name="Symbol">Short mark beside the move, chess-style: ?? for a blunder, ? for a mistake, ?! for something missed.</param>
/// <param name="Label">The verdict in words, for the tooltip and screen readers.</param>
/// <param name="Note">What happened and what was better, shown when the move is replayed.</param>
public sealed record ReviewMark(string Symbol, string Label, string Note)
{
    /// <summary>The style the mark and its note are drawn in.</summary>
    public string Kind => Symbol switch { "??" => "blunder", "?" => "mistake", _ => "missed" };
}
