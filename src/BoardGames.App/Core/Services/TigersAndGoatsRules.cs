using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// The South Asian tiger hunt games (Bagh Chal, Aadu Puli Aattam): a few tigers against a herd of
/// goats on a board of points and lines (<see cref="HuntBoard"/>). The goats (X) move first.
/// <list type="bullet">
/// <item>While goats remain in hand, the goats' turn is to place one on any empty point. Only once
/// all are on the board (less any taken) may goats move.</item>
/// <item>A piece moves one step along a line to an empty point.</item>
/// <item>A tiger may instead jump a goat next to it along a line, to the empty point straight
/// beyond, taking it. One capture a turn, and capturing is never compulsory. Goats can't capture.</item>
/// <item>The tigers win by taking enough goats (<see cref="TigersWinAt"/>); the goats win by leaving
/// no tiger a move. A side that can't move on its turn loses.</item>
/// <item>Once every goat is placed, <see cref="QuietLimit"/> moves in a row without a capture is a draw.
/// Where the game forbids it (<see cref="ForbidsRepeats"/>), no move may bring back a position already seen.</item>
/// </list>
///
/// Board cells: the top row of the grid keeps count: <see cref="PlacedCell"/> (goats placed),
/// <see cref="TakenCell"/> (goats taken), <see cref="QuietCell"/> and <see cref="TurnCell"/> (1 while the
/// tigers are to move); the board's points lie below it. A placement is a move from -1.
/// </summary>
public abstract class TigersAndGoatsRules(Random random) : IGameRules, IAiMoveProvider, IPhaseDescriber
{
    public const int PlacedCell = 0, TakenCell = 1, QuietCell = 2, TurnCell = 3;
    public const int DrawAfter = 60;

    /// <summary>Once the goats are placed, moves in a row without a capture that make a draw.</summary>
    public virtual int QuietLimit => DrawAfter;

    /// <summary>Whether a move, once the goats are placed, may not bring back a position the game has been in.</summary>
    protected virtual bool ForbidsRepeats => false;
    public const Player Goats = Player.X, Tigers = Player.O;

    private readonly Random _random = random;

    public abstract GameType Type { get; }

    /// <summary>The grid's width and height.</summary>
    protected abstract int Dimension { get; }

    /// <summary>The board's points and lines.</summary>
    public abstract HuntBoard Shape { get; }

    protected abstract IReadOnlyList<int> TigerStarts { get; }

    /// <summary>How many goats the goats' player has.</summary>
    public abstract int GoatTotal { get; }

    /// <summary>How many goats the tigers must take to win.</summary>
    public virtual int TigersWinAt(Board board) => 5;

    private bool IsValidBoard(Board board) => board.Size == Dimension && board.Depth == 1;

    // ── State ───────────────────────────────────────────────────────

    public static int Placed(Board board) => board.GetCount(PlacedCell);
    public static int Taken(Board board) => board.GetCount(TakenCell);
    public static Player ToMove(Board board) => board.GetCount(TurnCell) == 1 ? Tigers : Goats;
    public int InHand(Board board) => GoatTotal - Placed(board);
    private bool Placing(Board board) => InHand(board) > 0;

    /// <summary>Counter cells are owned by the goats while they count something, so the grid reads them; empty, they are blank.</summary>
    private static void SetCounter(Board board, int cell, int value)
    {
        if (value == 0) { board.UndoMove(cell); return; }
        board.MakeMove(cell, Goats, PieceType.Mark);
        board.SetCount(cell, value);
    }

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (int p in TigerStarts) board.MakeMove(p, Tigers, PieceType.King);
    }

    // ── Moves ───────────────────────────────────────────────────────

    private IEnumerable<int> Empty(Board board) => Shape.Points.Where(p => board[p] == Player.None);

    private IEnumerable<int> Steps(Board board, int from) => Shape.Neighbours(from).Where(n => board[n] == Player.None);

    /// <summary>The goats a tiger on <paramref name="tiger"/> could take: the goat jumped and where the tiger lands.</summary>
    public IEnumerable<(int Over, int To)> CapturesFrom(Board board, int tiger) =>
        Shape.Jumps(tiger).Where(j => board[j.Over] == Goats && board[j.To] == Player.None);

    private IReadOnlyList<int> MovesOf(Board board, Player player)
    {
        if (player == Goats && Placing(board)) return Empty(board).Any() ? [-1] : [];
        return Shape.Points.Where(p => board[p] == player && DestinationsOf(board, p, player).Any()).ToList();
    }

    private IEnumerable<int> DestinationsOf(Board board, int from, Player player)
    {
        if (from == -1) return player == Goats && Placing(board) ? Empty(board) : [];
        if (!Shape.IsPoint(from) || board[from] != player || (player == Goats && Placing(board))) return [];
        var steps = Steps(board, from);
        if (ForbidsRepeats && !Placing(board)) steps = steps.Where(to => !board.HasBeenIn(PositionAfter(board, from, to)));
        return player == Tigers ? steps.Concat(CapturesFrom(board, from).Select(c => c.To)) : steps; // a capture always makes a new position
    }

    /// <summary>The points as text, once the piece on <paramref name="from"/> has stepped to <paramref name="to"/> (-1, -1 for the board as it is).</summary>
    private string PositionAfter(Board board, int from, int to)
    {
        var points = Shape.Points;
        return string.Create(points.Count, (board, points, from, to), static (text, s) =>
        {
            for (int i = 0; i < text.Length; i++)
            {
                int p = s.points[i];
                var owner = p == s.from ? Player.None : p == s.to ? s.board[s.from] : s.board[p];
                text[i] = (char)('0' + (int)owner);
            }
        });
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        !IsValidBoard(board) || ToMove(board) != player || Over(board) ? [] : MovesOf(board, player);

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        !IsValidBoard(board) || ToMove(board) != player || Over(board) ? [] : DestinationsOf(board, from, player).ToList();

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        Apply(board, from, to, player);
    }

    private void Apply(Board board, int from, int to, Player player)
    {
        bool capture = false;
        if (from == -1)
        {
            board.MakeMove(to, Goats, PieceType.Pawn);
            SetCounter(board, PlacedCell, Placed(board) + 1);
        }
        else
        {
            // A tiger's move to a point it can only reach by jumping takes the goat in between.
            int over = player == Tigers && !Shape.Neighbours(from).Contains(to)
                ? Shape.Jumps(from).First(j => j.To == to).Over : -1;
            var piece = board.GetPiece(from);
            board.UndoMove(from);
            board.MakeMove(to, player, piece);
            if (over >= 0)
            {
                board.UndoMove(over);
                SetCounter(board, TakenCell, Taken(board) + 1);
                capture = true;
            }
        }
        SetCounter(board, QuietCell, capture || Placing(board) ? 0 : board.GetCount(QuietCell) + 1);
        board.SetCount(TurnCell, player == Goats ? 1 : 0);
        if (!ForbidsRepeats || Placing(board)) return;
        if (capture) board.ForgetPositions(); // a goat fewer: no earlier position can come back
        board.RememberPosition(PositionAfter(board, -1, -1));
    }

    // ── Result ──────────────────────────────────────────────────────

    private bool Over(Board board) => Result(board) != GameResult.InProgress;

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) => IsValidBoard(board) ? Result(board) : GameResult.InProgress;

    private GameResult Result(Board board)
    {
        if (Taken(board) >= TigersWinAt(board)) return GameResult.OWins;
        var mover = ToMove(board);
        if (MovesOf(board, mover).Count == 0) return mover == Tigers ? GameResult.XWins : GameResult.OWins;
        if (board.GetCount(QuietCell) >= QuietLimit) return GameResult.Draw;
        return GameResult.InProgress;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer player ─────────────────────────────────────────────

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int s = Score(board);
        return maximizer == Goats ? s : -s;
    }

    /// <summary>From the goats' side: goats kept, tigers penned in, no goat left where a tiger can jump it.</summary>
    private int Score(Board board)
    {
        var result = Result(board);
        if (result == GameResult.Draw) return 0;
        if (result == GameResult.XWins) return 100_000;
        if (result == GameResult.OWins) return -100_000;
        int freedom = 0, threats = 0, trapped = 0;
        foreach (int p in Shape.Points)
        {
            if (board[p] != Tigers) continue;
            int steps = Steps(board, p).Count(), jumps = CapturesFrom(board, p).Count();
            freedom += steps + jumps;
            threats += jumps;
            if (steps + jumps == 0) trapped++;
        }
        int roam = RoamWeight > 0 ? Roam(board) : 0;
        return -Taken(board) * 300 - freedom * FreedomWeight - threats * 60 + trapped * 70 - roam * RoamWeight;
    }

    // Each game's computer is tuned by playing it against itself (see the notes in docs/completed.md).

    /// <summary>How many moves ahead Medium and Hard look. Even depths end on the other side's reply.</summary>
    protected virtual (int Medium, int Hard) SearchDepths => (2, 4);

    /// <summary>What each move a tiger has right now costs the goats.</summary>
    protected virtual int FreedomWeight => 8;

    /// <summary>What each point the tigers could walk to, given time, costs the goats: the pull to close the trap.</summary>
    protected virtual int RoamWeight => 0;

    /// <summary>
    /// How much worse than an even game each side counts a draw, so neither drifts into the quiet-move draw.
    /// Keep it below a goat's worth (300), or the goats give goats away to restart the count.
    /// </summary>
    protected virtual int DrawContempt => 0;

    /// <summary>How many empty points the tigers could walk to, given time: the goats close the trap by shrinking this.</summary>
    private int Roam(Board board)
    {
        int cells = board.Size * board.Size;
        Span<bool> seen = stackalloc bool[cells];
        Span<int> queue = stackalloc int[cells];
        int head = 0, tail = 0, count = 0;
        foreach (int p in Shape.Points)
            if (board[p] == Tigers) { queue[tail++] = p; seen[p] = true; }
        while (head < tail)
        {
            foreach (int next in Shape.Neighbours(queue[head++]))
            {
                if (seen[next] || board[next] != Player.None) continue;
                seen[next] = true; count++;
                queue[tail++] = next;
            }
        }
        return count;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var moves = AllMoves(board, player);
        if (moves.Count == 0) return null;
        if (difficulty == Difficulty.Easy && _random.Next(3) == 0) return Encode(moves[_random.Next(moves.Count)]);
        // Even depths end on the other side's reply, so a goat never walks into a jump it can't see.
        int depth = difficulty switch { Difficulty.Easy => 1, Difficulty.Medium => SearchDepths.Medium, _ => SearchDepths.Hard };
        int best = int.MinValue;
        var bestMoves = new List<(int, int)>();
        foreach (var m in moves)
        {
            var copy = board.Clone();
            Apply(copy, m.From, m.To, player);
            int v = Search(copy, depth - 1, int.MinValue + 1, int.MaxValue - 1, player);
            if (v > best) { best = v; bestMoves.Clear(); }
            if (v == best) bestMoves.Add(m);
        }
        return Encode(bestMoves[_random.Next(bestMoves.Count)]);
    }

    private static int Encode((int From, int To) m) => (m.From + 1) * 10000 + m.To;

    private List<(int From, int To)> AllMoves(Board board, Player p) =>
        Over(board) || ToMove(board) != p ? [] : MovesOf(board, p).SelectMany(f => DestinationsOf(board, f, p).Select(t => (f, t))).ToList();

    private int Search(Board board, int depth, int alpha, int beta, Player me)
    {
        if (depth <= 0 || Over(board))
        {
            if (DrawContempt > 0 && Result(board) == GameResult.Draw) return -DrawContempt;
            int s = Score(board);
            if (s is 100_000 or -100_000) s += Math.Sign(s) * depth; // win sooner, lose later
            return me == Goats ? s : -s;
        }
        var toMove = ToMove(board);
        bool maximise = toMove == me;
        int best = maximise ? int.MinValue + 1 : int.MaxValue - 1;
        // Captures first, so alpha-beta cuts sooner.
        foreach (var m in AllMoves(board, toMove).OrderByDescending(m => m.From >= 0 && !Shape.Neighbours(m.From).Contains(m.To)))
        {
            var copy = board.Clone();
            Apply(copy, m.From, m.To, toMove);
            int v = Search(copy, depth - 1, alpha, beta, me);
            if (maximise) { best = Math.Max(best, v); alpha = Math.Max(alpha, v); }
            else { best = Math.Min(best, v); beta = Math.Min(beta, v); }
            if (alpha >= beta) break;
        }
        return best;
    }

    // ── Prompts ─────────────────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || Over(board) || ToMove(board) != toMove) return null;
        string taken = Taken(board) switch { 0 => "no goats taken yet", 1 => "1 goat taken", var n => $"{n} goats taken" };
        if (toMove == Goats)
            return Placing(board)
                ? $"Goats: place a goat on any empty point ({InHand(board)} still to place, {taken})."
                : $"Goats: move a goat one step along a line. Leave the tigers no move to win ({taken}).";
        return $"Tigers: step along a line, or jump a goat to take it. Take {TigersWinAt(board)} to win ({taken}).";
    }
}
