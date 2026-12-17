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
