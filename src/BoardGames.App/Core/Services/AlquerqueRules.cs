using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Alquerque (from the Arabic <em>al-qirkat</em>), the ancestor of draughts, as Alfonso X's <em>Libro de los
/// juegos</em> (1283) gives it and R. C. Bell's rules play it: 12 pieces each on the 5×5 alquerque board
/// (<see cref="AlquerqueGrid"/>).
/// <list type="bullet">
/// <item>Each side fills its two nearest rows and the two points on its right of the middle row,
/// leaving only the centre empty. X starts at the bottom and moves first.</item>
/// <item>A piece steps along a line to the next empty point: forward, diagonally forward or sideways,
/// never back.</item>
/// <item>A piece may instead jump an enemy piece next to it along a line (in any direction, back
/// included) to the empty point straight beyond, taking it, and must keep jumping with the same piece
/// while it can. Capturing is compulsory: a side that can capture must.</item>
/// <item>A side with no pieces, or no move on its turn, loses. 50 moves in a row without a capture
/// is a draw.</item>
/// </list>
///
/// Board cells: a 6×6 grid, the board in its bottom-left 5×5 (points a1–e5, like Bagh Chal). The
/// top row keeps the turn, the chain and the quiet count (<see cref="JumpChainRules"/>, the engine).
/// </summary>
public sealed class AlquerqueRules : JumpChainRules
{
    public override GameType Type => GameType.Alquerque;

    public const int BoardDimension = 6, Columns = 5, Points = 5;
    public const int PiecesEach = 12, DrawAfter = 50;

    public static readonly AlquerqueGrid Grid = new(Points, BoardDimension, firstRow: 1);

    public AlquerqueRules() : this(new Random()) { }

    public AlquerqueRules(Random random) : base(random) { }

    // The lines never change. Reuse them across the regular search and
    // the three-piece table instead of tracing each line at every node.
    private sealed class FixedGraph : IPointGraph
    {
        private readonly int[][] _steps = new int[BoardDimension * BoardDimension][];
        private readonly (int Over, int To)[][] _jumps = new (int, int)[BoardDimension * BoardDimension][];

        public FixedGraph()
        {
            foreach (int i in Grid.Points)
            {
                _steps[i] = Grid.Neighbours(i).ToArray();
                _jumps[i] = Grid.Jumps(i).ToArray();
            }
        }

        public IEnumerable<int> Points => Grid.Points;
        public bool IsPoint(int cell) => Grid.IsPoint(cell);
        public IEnumerable<int> Neighbours(int cell) => _steps[cell];
        public IEnumerable<(int Over, int To)> Jumps(int from) => _jumps[from];
        public IEnumerable<(int A, int B)> Lines() => Grid.Lines();
    }

    private static readonly FixedGraph Lines = new();
    protected override IPointGraph Graph => Lines;
    protected override int BoardSize => BoardDimension;
    protected override int DrawAfterMoves => DrawAfter;
    protected override int Depth(Difficulty difficulty) => difficulty == Difficulty.Medium ? 4 : base.Depth(difficulty);
    protected override string StepPrompt => "Move a piece one step along a line: forward, diagonally forward or sideways, never back.";

    protected override (int From, int To)? ForcedWin(Board board, Player player)
    {
        int a = -1, b = -1, lone = -1;
        foreach (int i in BoardPoints)
        {
            if (board[i] == Player.None) continue;
            if (board[i] != player)
            {
                if (lone >= 0) return null;
                lone = i;
            }
            else if (a < 0) a = i;
            else if (b < 0) b = i;
            else return null;
        }
        if (b < 0 || lone < 0) return null;
        // Rotate so the pair always advances towards the top.
        bool rotate = player == Player.O;
        int Turn(int i) => rotate ? BoardPoints[0] + BoardPoints[^1] - i : i;
        var result = Endgame.Find(Turn(a), Turn(b), Turn(lone), DrawAfter - Quiet(board));

        return result is { } move ? (Turn(move.From), Turn(move.To)) : null;
    }

    private static readonly int[] BoardPoints = Grid.Points.ToArray();

    // Only the side with two pieces consults this table. A missing proof
    // leaves the usual search in charge, including all one-on-one play.
    private static class Endgame
    {
        private const int Size = BoardDimension * BoardDimension;
        private static readonly int[][] Up = Enumerable.Range(0, Size).Select(i =>
            !Grid.IsPoint(i) ? [] : Lines.Neighbours(i).Where(j => Row(j) <= Row(i)).ToArray()).ToArray();
        private static readonly int[][] Down = Enumerable.Range(0, Size).Select(i =>
            !Grid.IsPoint(i) ? [] : Lines.Neighbours(i).Where(j => Row(j) >= Row(i)).ToArray()).ToArray();
        private static readonly int[,] Landing = Landings();
        private static int[,] Landings()
        {
            var land = new int[Size, Size];
            foreach (int i in BoardPoints)
                foreach (var jump in Lines.Jumps(i)) land[i, jump.Over] = jump.To;
            return land;
        }

        // Distance to a win, in moves including the final jump or blockade.
        // The pair moves first. After each step every legal reply must lead
        // to a shorter proof. Distances decrease by two, so we can fill in place.
        // Zero means we have no proof. Fill from short wins to long ones.
        private static readonly byte[,,] Wins = Solve();

        private static byte[,,] Solve()
        {
            var wins = new byte[Size, Size, Size];
            for (int depth = 1; depth <= DrawAfter; depth += 2)
            {
                bool changed = false;
                foreach (int a in BoardPoints)
                foreach (int b in BoardPoints)
                {
                    if (b <= a) continue;
                    foreach (int lone in BoardPoints)
                    {
                        if (lone == a || lone == b || wins[a, b, lone] != 0) continue;
                        if (CanTake(a, b, lone) || CanTake(b, a, lone) ||
                            Step(wins, a, b, lone, depth) >= 0 || Step(wins, b, a, lone, depth) >= 0)
                        {
                            wins[a, b, lone] = wins[b, a, lone] = (byte)depth;
                            changed = true;
                        }
                    }
                }
                if (!changed) break;
            }
            return wins;
        }

        internal static (int From, int To)? Find(int a, int b, int lone, int remaining)
        {
            int depth = Wins[a, b, lone];
            if (depth == 0 || depth > remaining || CanTake(a, b, lone) || CanTake(b, a, lone)) return null;
            int to = Step(Wins, a, b, lone, depth);
            return to >= 0 ? (a, to) : (b, Step(Wins, b, a, lone, depth));
        }

        private static bool CanTake(int from, int friend, int enemy) =>
            Landing[from, enemy] != 0 && Landing[from, enemy] != friend;

        private static int Step(byte[,,] wins, int a, int b, int lone, int depth)
        {
            foreach (int to in Up[a])
                if (to != b && to != lone && Trapped(wins, to, b, lone, depth)) return to;
            return -1;
        }

        private static bool Trapped(byte[,,] wins, int a, int b, int lone, int depth)
        {
            bool first = CanTake(lone, b, a), second = CanTake(lone, a, b);
            if (first || second)
                return depth >= 3 && (!first || Recapture(Landing[lone, a], b)) &&
                    (!second || Recapture(Landing[lone, b], a));
            foreach (int to in Down[lone])
                if (to != a && to != b && (wins[a, b, to] == 0 || wins[a, b, to] > depth - 2)) return false;
            return true;
        }

        // A sacrifice works only if the lone piece cannot jump again
        // and the survivor can take it immediately.
        private static bool Recapture(int landing, int survivor) =>
            Landing[landing, survivor] == 0 && Landing[survivor, landing] != 0;
    }

    private static int Row(int cell) => cell / BoardDimension;
    private static int At(int row, int col) => (row + 1) * BoardDimension + col;

    /// <summary>Which way is forward: X starts at the bottom and moves up the board (to lower rows), O down.</summary>
    private static int Forward(Player p) => p == Player.X ? -1 : 1;

    protected override void SetUp(Board board)
    {
        for (int col = 0; col < Points; col++)
        {
            board.MakeMove(At(0, col), Player.O, PieceType.Pawn);
            board.MakeMove(At(1, col), Player.O, PieceType.Pawn);
            board.MakeMove(At(3, col), Player.X, PieceType.Pawn);
            board.MakeMove(At(4, col), Player.X, PieceType.Pawn);
        }
        // The middle row: each side's two points on its right (X faces up the board, O down it).
        board.MakeMove(At(2, 3), Player.X, PieceType.Pawn);
        board.MakeMove(At(2, 4), Player.X, PieceType.Pawn);
        board.MakeMove(At(2, 0), Player.O, PieceType.Pawn);
        board.MakeMove(At(2, 1), Player.O, PieceType.Pawn);
    }

    /// <summary>Forward, diagonally forward or sideways, never back.</summary>
    protected override bool CanStep(int from, int to, Player player) => (Row(to) - Row(from)) * Forward(player) >= 0;

    /// <summary>
    /// Advancing counts for little, since a piece can't come back and one on the far row can only move
    /// sideways: keep some room to move.
    /// </summary>
    protected override int Placement(int point, Player owner)
    {
        int back = owner == Player.X ? Row(point) - 1 : Points - Row(point); // rows behind it: 0 on the far row
        return Math.Min(back, 2) * 3;
    }
}
