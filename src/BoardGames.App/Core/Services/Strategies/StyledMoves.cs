using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Strategies;

/// <summary>How a computer personality likes to play, on top of Medium's "win if you can, block if you must".</summary>
public enum AiStyle
{
    /// <summary>No style: the plain difficulty level.</summary>
    None,

    /// <summary>Takes as many pieces as it can, and likes to set up a win for next turn.</summary>
    Aggressive,

    /// <summary>Keeps its pieces: picks the move that leaves the fewest for the opponent to take.</summary>
    Hoarder,

    /// <summary>Copies the last move, mirrored through the middle of the board, whenever it can.</summary>
    Copycat,
}

/// <summary>
/// Move choice for a computer personality. These work for every game through the rules alone: pieces are
/// counted by the cells a side holds, so games with no captures (most placement games) just play the
/// plain Medium way, with the copycat still copying.
/// </summary>
public static class StyledMoves
{
    /// <summary>Above this many (move × reply) pairs, looking at every reply is too slow: Gomoku on 15×15.</summary>
    private const int ReplyBudget = 6000;

    /// <summary>Chooses the move: a win, else a block, else the style's favourite (ties broken at random).</summary>
    public static int Choose(Board board, Player player, IGameRules rules, AiStyle style, int? lastMove, Random random)
    {
        if ((rules is HomeworldsRules && HomeworldsRules.SecretGame(board) || GameCatalog.Cooperative(rules.Type, board.Variant)) && rules is IAiMoveProvider crew && crew.ChooseAiMove(board, player, Difficulty.Medium) is int teamMove) return teamMove;
        if (WeightedStrategy.WinOrBlock(board, player, rules) is int forced) return forced;

        var moves = AllMoves(board, player, rules);
        if (moves.Count == 0) throw new InvalidOperationException("No available moves.");

        switch (style)
        {
            case AiStyle.Copycat when Mirror(board, lastMove, moves) is int echo:
                return echo;
            case AiStyle.Aggressive or AiStyle.Hoarder:
                var scored = moves.Select(m => (Move: m, Score: Score(board, player, rules, style, m, moves.Count))).ToList();
                int best = scored.Max(s => s.Score);
                moves = scored.Where(s => s.Score == best).Select(s => s.Move).ToList();
                break;
        }
        return moves[random.Next(moves.Count)];
    }

    /// <summary>
    /// For a game with its own computer: starts from <paramref name="pick"/>, that computer's move, and swaps
    /// it for one the style likes better only if the game's own position score, after the opponent's best
    /// reply, rates it at least as well. So Blaze takes a piece only where taking it is safe by the game's
    /// own lights, and nothing changes where a turn isn't a plain move and a reply (dice, throws, chains):
    /// those keep the game's move.
    /// </summary>
    public static int Nudge(Board board, Player player, IGameRules rules, AiStyle style, int? lastMove, int pick, Random random)
    {
        if (rules is HomeworldsRules && HomeworldsRules.SecretGame(board) || GameCatalog.Cooperative(rules.Type, board.Variant) || rules.Type.KeepsHandsPrivate(board.Variant) || rules.Type == GameType.Hanahuda
            || rules is Cards.JassRules && Cards.JassRules.PrivateWeis(board)) return pick;
        if (style == AiStyle.None) return pick;
        List<int> moves;
        try { moves = AllMoves(board, player, rules); }
        catch (Exception) { return pick; }
        if (!moves.Contains(pick) || moves.Count < 2) return pick;

        var opponent = player.Next();
        int replies = 0;
        var looks = new Dictionary<int, Look>();
        foreach (int m in moves)
        {
            var look = LookAhead(board, player, opponent, rules, m, ref replies);
            if (look is null)
            {
                if (m == pick) return pick; // the game's own move can't be judged this way: keep it
                continue;
            }
            looks[m] = look.Value;
            if (replies > ReplyBudget) return pick;
        }
        var mine = looks[pick];
        if (mine.Wins) return pick;
        var safe = looks.Where(kv => kv.Value.Wins || kv.Value.Safety >= mine.Safety).ToList();

        switch (style)
        {
            case AiStyle.Copycat when Mirror(board, lastMove, safe.Select(kv => kv.Key).ToList()) is int echo:
                return echo;
            case AiStyle.Aggressive:
            {
                int most = safe.Max(kv => kv.Value.Taken);
                if (most <= mine.Taken) return pick;
                var best = safe.Where(kv => kv.Value.Taken == most).Select(kv => kv.Key).ToList();
                return best[random.Next(best.Count)];
            }
            case AiStyle.Hoarder:
            {
                int most = safe.Max(kv => kv.Value.Kept);
                if (most <= mine.Kept) return pick;
                var best = safe.Where(kv => kv.Value.Kept == most).Select(kv => kv.Key).ToList();
                return best[random.Next(best.Count)];
            }
        }
        return pick;
    }

    /// <summary>
    /// A move seen one reply ahead: what it takes, the fewest pieces it keeps after any reply, and the
    /// game's own score after the opponent's best reply by that score.
    /// </summary>
    private readonly record struct Look(bool Wins, int Taken, int Kept, int Safety);

    private static Look? LookAhead(Board board, Player me, Player them, IGameRules rules, int move, ref int replies)
    {
        try
        {
            var (from, to) = Decode(move);
            var after = board.Clone();
            rules.ExecuteMove(after, from, to, me);
            int taken = PiecesOf(board, them) - PiecesOf(after, them);
            var result = rules.CheckResult(after, them);
            if (result != GameResult.InProgress)
            {
                bool won = result == (me == Player.X ? GameResult.XWins : GameResult.OWins);
                return new Look(won, taken, PiecesOf(after, me), won ? int.MaxValue : int.MinValue);
            }
            var answers = AllMoves(after, them, rules);
            if (answers.Count == 0) return null; // not the opponent's turn yet (a chain, a throw): can't judge
            int kept = PiecesOf(after, me), safety = int.MaxValue;
            foreach (int r in answers)
            {
                replies++;
                var (rf, rt) = Decode(r);
                var next = after.Clone();
                rules.ExecuteMove(next, rf, rt, them);
                kept = Math.Min(kept, PiecesOf(next, me));
                safety = Math.Min(safety, rules.CheckResult(next, me) != GameResult.InProgress
                    ? (rules.CheckResult(next, me) == (me == Player.X ? GameResult.XWins : GameResult.OWins) ? int.MaxValue : int.MinValue)
                    : rules.HeuristicEvaluate(next, me));
            }
            return new Look(false, taken, kept, safety);
        }
        catch (Exception)
        {
            return null; // a special move (a throw, a drop) this simple look can't play
        }
    }

    /// <summary>The cell opposite <paramref name="index"/>, through the middle of the board.</summary>
    public static int MirrorCell(Board board, int index) => board.CellCount - 1 - index;

    /// <summary>Whether <paramref name="move"/> copies <paramref name="previous"/>, mirrored.</summary>
    public static bool IsMirrorOf(Board board, int move, int previous)
    {
        var (from, to) = Decode(move);
        var (pFrom, pTo) = Decode(previous);
        return to == MirrorCell(board, pTo) && (pFrom < 0 ? from < 0 : from == MirrorCell(board, pFrom));
    }

    /// <summary>How many cells <paramref name="side"/> holds.</summary>
    public static int PiecesOf(Board board, Player side)
    {
        int n = 0;
        for (int i = 0; i < board.CellCount; i++) if (board[i] == side) n++;
        return n;
    }

    private static int? Mirror(Board board, int? lastMove, IReadOnlyList<int> moves)
    {
        if (lastMove is not int last) return null;
        var exact = moves.Where(m => IsMirrorOf(board, m, last)).ToList();
        if (exact.Count > 0) return exact[0];
        int target = MirrorCell(board, Decode(last).To);
        var near = moves.Where(m => Decode(m).To == target).ToList(); // the same square, by another piece
        return near.Count > 0 ? near[0] : null;
    }

    private static int Score(Board board, Player player, IGameRules rules, AiStyle style, int move, int moveCount)
    {
        var opponent = player == Player.X ? Player.O : Player.X;
        var (from, to) = Decode(move);
        var after = board.Clone();
        rules.ExecuteMove(after, from, to, player);
        int taken = PiecesOf(board, opponent) - PiecesOf(after, opponent);

        if (style == AiStyle.Aggressive)
        {
            // Captures first; then a move that leaves a win waiting for next turn.
            bool threat = moveCount * moveCount <= ReplyBudget && WeightedStrategy.FindWinningMove(after, player, rules) is not null;
            return taken * 10 + (threat ? 5 : 0);
        }

        // Hoarder: what's left of its own pieces after the opponent's best capture, then any it took.
        int mine = PiecesOf(after, player);
        var replies = AllMoves(after, opponent, rules);
        int worst = mine;
        if (moveCount * Math.Max(1, replies.Count) <= ReplyBudget)
        {
            foreach (var reply in replies)
            {
                var (rf, rt) = Decode(reply);
                var next = after.Clone();
                rules.ExecuteMove(next, rf, rt, opponent);
                worst = Math.Min(worst, PiecesOf(next, player));
            }
        }
        return worst * 100 + taken;
    }

    private static List<int> AllMoves(Board board, Player player, IGameRules rules)
    {
        var moves = new List<int>();
        foreach (var from in rules.GetAvailableMoves(board, player))
            foreach (var to in rules.GetValidDestinations(board, from, player))
                moves.Add((from + 1) * 10000 + to);
        return moves;
    }

    private static (int From, int To) Decode(int move) => (move / 10000 - 1, move % 10000);
}
