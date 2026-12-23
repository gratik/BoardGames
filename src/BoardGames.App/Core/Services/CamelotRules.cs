using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Camelot, George S. Parker's game (as <em>Chivalry</em> in 1887, as Camelot in 1930), played to the World
/// Camelot Federation's rules on the 160-square board: twelve files (A–L) by sixteen ranks, corners cut away,
/// with a two-square castle at each end (F1–G1 is White's, F16–G16 Black's). Each side has four knights and
/// ten men. White (X) starts on ranks 6–7 and moves first; Black (O) on ranks 10–11.
/// <list type="bullet">
/// <item><b>Plain move:</b> one square in any of the eight directions.</item>
/// <item><b>Canter:</b> leap over an adjacent piece of your own to the empty square beyond, as many times as you
/// like, turning as you go. Never compulsory. Played here as one move to the square it ends on. It may cross
/// the same square twice, which opens no new squares to end on, but may not end where it began.</item>
/// <item><b>Jump:</b> leap over an adjacent enemy piece to the empty square beyond, taking it. Compulsory: if any
/// piece can jump, you must capture (you choose how), and a piece that has jumped must keep jumping while it can.</item>
/// <item><b>Knight's charge:</b> a knight may canter and then jump in the same move. A knight whose canter ends
/// next to an enemy it can jump must jump, and it may only canter on past one to take a piece elsewhere. When you must capture, a knight may do it by a charge.</item>
/// <item><b>Castles:</b> you may not plain-move or canter into your own castle, but you may jump into it; a piece
/// that does, and can't jump on out, must leave it on your next move (jumping out if it can). A piece in the
/// enemy castle can't leave it, though it may step to the other castle square: twice a game, at most.</item>
/// <item><b>Winning:</b> two of your pieces in the enemy castle; or every enemy piece taken while you keep two or
/// more; or your opponent can't move while you have two or more. If both sides are down to one piece or none,
/// it's a draw, and so (the app's rule) is <see cref="DrawAfter"/> moves in a row without a capture.</item>
/// </list>
/// Cells are a 16×16 grid, row 0 = rank 16; files A–L are columns 0–11. Columns 12–15 are never squares and
/// keep the move's state: <see cref="ChainCell"/> (the piece in the middle of a capture + 1),
/// <see cref="MustLeaveX"/> and <see cref="MustLeaveO"/> (a piece that must leave its own castle + 1), <see cref="CastleMovesX"/> and
/// <see cref="CastleMovesO"/>, and <see cref="QuietCell"/>.
/// </summary>
public sealed class CamelotRules : IGameRules, IAiMoveProvider, IMoveNotation, IPhaseDescriber
{
    public GameType Type => GameType.Camelot;

    public const int Size = 16, Columns = 12, Ranks = 16;
    public const int ChainCell = 12, MustLeaveX = 13, CastleMovesX = 14, CastleMovesO = 15, QuietCell = 28, MustLeaveO = 29;
    public const int DrawAfter = 80, CastleMovesAllowed = 2, KnightsEach = 4, MenEach = 10;

    private readonly Random _random;

    public CamelotRules() : this(new Random()) { }

    public CamelotRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    // ── The board ───────────────────────────────────────────────────

    /// <summary>The cell for a square: file 0–11 (A–L), rank 1–16.</summary>
    public static int Cell(int file, int rank) => (Ranks - rank) * Size + file;

    public static int FileOf(int cell) => cell % Size;
    public static int RankOf(int cell) => Ranks - cell / Size;

    /// <summary>The cell named, e.g. "F6".</summary>
    public static int Parse(string square) => Cell(char.ToUpperInvariant(square[0]) - 'A', int.Parse(square[1..]));

    public static string SquareName(int cell) => $"{(char)('A' + FileOf(cell))}{RankOf(cell)}";

    private static readonly bool[] Squares = BuildSquares();

    private static bool[] BuildSquares()
    {
        var squares = new bool[Size * Size];
        for (int rank = 1; rank <= Ranks; rank++)
        {
            int edge = Math.Min(rank, Ranks + 1 - rank);
            var (lo, hi) = edge switch { 1 => (5, 6), 2 => (2, 9), 3 => (1, 10), _ => (0, 11) };
            for (int file = lo; file <= hi; file++) squares[Cell(file, rank)] = true;
        }
        return squares;
    }

    /// <summary>Whether <paramref name="cell"/> is one of the 160 squares.</summary>
    public static bool IsSquare(int cell) => cell >= 0 && cell < Squares.Length && Squares[cell];

    public static readonly IReadOnlyList<int> AllSquares = Enumerable.Range(0, Size * Size).Where(IsSquare).ToArray();

    /// <summary>A side's own castle: White's F1–G1, Black's F16–G16.</summary>
    public static int[] CastleOf(Player side) => side == Player.X ? [Cell(5, 1), Cell(6, 1)] : [Cell(5, 16), Cell(6, 16)];

    public static bool InCastleOf(int cell, Player side) => Array.IndexOf(CastleOf(side), cell) >= 0;

    private static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;

    private static readonly (int Dr, int Dc)[] Directions = [(-1, -1), (-1, 0), (-1, 1), (0, -1), (0, 1), (1, -1), (1, 0), (1, 1)];

    /// <summary>The square one step from <paramref name="cell"/> in direction (dr, dc), or -1 off the board.</summary>
    private static int Next(int cell, int dr, int dc)
    {
        int r = cell / Size + dr, c = cell % Size + dc;
        if (r < 0 || r >= Ranks || c < 0 || c >= Columns) return -1;
        int to = r * Size + c;
        return IsSquare(to) ? to : -1;
    }

    public static int Capturing(Board board) => board.GetCount(ChainCell) - 1;
    private static int MustLeaveCell(Player p) => p == Player.X ? MustLeaveX : MustLeaveO;
    public static int MustLeave(Board board, Player p) => board.GetCount(MustLeaveCell(p)) - 1;
    public static int CastleMovesMade(Board board, Player p) => board.GetCount(p == Player.X ? CastleMovesX : CastleMovesO);

    // ── Steps ───────────────────────────────────────────────────────

    public enum StepKind { Plain, Canter, Jump }

    /// <summary>One step of a move: a plain move, a whole canter, or one jump (taking <paramref name="Jumped"/>).</summary>
    public readonly record struct Step(int From, int To, StepKind Kind, int Jumped = -1);

    private static List<Step> PlainSteps(Board board, int from, Player p)
    {
        var steps = new List<Step>();
        var enemyCastle = CastleOf(Opponent(p));
        if (InCastleOf(from, Opponent(p)))
        {
            // Locked in: only the castle move, to the other square.
            int other = enemyCastle[0] == from ? enemyCastle[1] : enemyCastle[0];
            if (board[other] == Player.None && CastleMovesMade(board, p) < CastleMovesAllowed) steps.Add(new Step(from, other, StepKind.Plain));
            return steps;
        }
        foreach (var (dr, dc) in Directions)
        {
            int to = Next(from, dr, dc);
            if (to >= 0 && board[to] == Player.None && !InCastleOf(to, p)) steps.Add(new Step(from, to, StepKind.Plain));
        }
        return steps;
    }

    /// <summary>Every square a canter (one leap or several) from <paramref name="from"/> can end on.</summary>
    private static List<Step> CanterSteps(Board board, int from, Player p)
    {
        if (InCastleOf(from, Opponent(p))) return [];
        // A knight that lands beside a piece it can jump may canter on only to capture elsewhere, so the squares
        // beyond are open to it for a quiet ending only by a way round that passes no such square.
        bool knight = IsKnight(board, from);
        var reached = Leaps(board, from, p, stopAtJumps: false);
        if (!knight) return reached.Select(to => new Step(from, to, StepKind.Canter)).ToList();
        var quiet = Leaps(board, from, p, stopAtJumps: true).ToHashSet();
        return reached.Where(to => quiet.Contains(to) || CanJumpAfterCanter(board, from, to, p))
            .Select(to => new Step(from, to, StepKind.Canter)).ToList();
    }

    /// <summary>The squares leaps over its own side's pieces can bring the piece on <paramref name="from"/> to, nearest first.</summary>
    private static List<int> Leaps(Board board, int from, Player p, bool stopAtJumps)
    {
        var squares = new List<int>();
        var visited = new HashSet<int> { from };
        var frontier = new Queue<int>();
        frontier.Enqueue(from);
        while (frontier.Count > 0)
        {
            int at = frontier.Dequeue();
            if (at != from && InCastleOf(at, Opponent(p))) continue; // it can't leave the enemy castle
            if (stopAtJumps && at != from && CanJumpAfterCanter(board, from, at, p)) continue;
            foreach (var (dr, dc) in Directions)
            {
                int over = Next(at, dr, dc);
                if (over < 0 || over == from || board[over] != p) continue;
                int to = Next(over, dr, dc);
                if (to < 0 || board[to] != Player.None || InCastleOf(to, p) || !visited.Add(to)) continue;
                squares.Add(to);
                frontier.Enqueue(to);
            }
        }
        return squares;
    }

    /// <summary>The jumps a piece standing on <paramref name="from"/> (or arriving there) can make now.</summary>
    private static List<Step> JumpSteps(Board board, int from, Player p)
    {
        var steps = new List<Step>();
        if (InCastleOf(from, Opponent(p))) return steps;
        foreach (var (dr, dc) in Directions)
        {
            int over = Next(from, dr, dc);
            if (over < 0 || board[over] != Opponent(p)) continue;
            int to = Next(over, dr, dc);
            if (to >= 0 && board[to] == Player.None) steps.Add(new Step(from, to, StepKind.Jump, over));
        }
        return steps;
    }

    /// <summary>Whether a knight from <paramref name="from"/> that lands on <paramref name="to"/> can jump from there.</summary>
    private static bool CanJumpAfterCanter(Board board, int from, int to, Player p)
    {
        if (InCastleOf(to, Opponent(p))) return false;
        foreach (var (dr, dc) in Directions)
        {
            int over = Next(to, dr, dc);
            if (over < 0 || board[over] != Opponent(p)) continue;
            int land = Next(over, dr, dc);
            if (land >= 0 && (board[land] == Player.None || land == from)) return true;
        }
        return false;
    }

    private static bool IsKnight(Board board, int cell) => board.GetPiece(cell) == PieceType.Knight;

    /// <summary>The steps a piece may start its move with, given whether its side must capture.</summary>
    private static IEnumerable<Step> StartsFrom(Board board, int from, Player p, bool mustCapture)
    {
        var jumps = JumpSteps(board, from, p);
        var landings = jumps.Select(j => j.To).ToHashSet();
        IEnumerable<Step> canters = CanterSteps(board, from, p).Where(c => !landings.Contains(c.To));
        if (mustCapture)
            return IsKnight(board, from) ? jumps.Concat(canters.Where(c => CanJumpAfterCanter(board, from, c.To, p))) : jumps;
        var plain = PlainSteps(board, from, p);
        var plainTo = plain.Select(s => s.To).ToHashSet();
        return plain.Concat(canters.Where(c => !plainTo.Contains(c.To)));
    }

    /// <summary>Whether any piece of <paramref name="p"/> can jump now.</summary>
    private static bool CanCapture(Board board, Player p) => AllSquares.Any(i => board[i] == p && JumpSteps(board, i, p).Count > 0);

    /// <summary>Every legal step for <paramref name="p"/> now.</summary>
    public static List<Step> LegalSteps(Board board, Player p)
    {
        if (!IsValidBoard(board) || p is not (Player.X or Player.O)) return [];
        int chain = Capturing(board);
        if (chain >= 0) return board[chain] == p ? JumpSteps(board, chain, p) : [];

        int leave = MustLeave(board, p);
        if (leave >= 0 && board[leave] == p)
        {
            // Out of its own castle, jumping out if it can; nothing else may move.
            bool canJump = JumpSteps(board, leave, p).Count > 0;
            return StartsFrom(board, leave, p, canJump).Where(s => !InCastleOf(s.To, p)).ToList();
        }

        bool mustCapture = CanCapture(board, p);
        var steps = new List<Step>();
        foreach (int i in AllSquares)
            if (board[i] == p) steps.AddRange(StartsFrom(board, i, p, mustCapture));
        return steps;
    }

    /// <summary>
    /// Makes one step. Returns true if the same piece must jump again (the move goes on), false if the move is over.
    /// </summary>
    private static bool Apply(Board board, Step s, Player p)
    {
        var piece = board.GetPiece(s.From);
        board.UndoMove(s.From);
        board.MakeMove(s.To, p, piece);
        board.SetCount(MustLeaveCell(p), 0); // any move of this side's settles it

        switch (s.Kind)
        {
            case StepKind.Plain:
                if (InCastleOf(s.From, Opponent(p)))
                {
                    int cell = p == Player.X ? CastleMovesX : CastleMovesO;
                    board.SetCount(cell, board.GetCount(cell) + 1);
                }
                return End(board, s, p, captured: false);
            case StepKind.Canter:
                // A knight's canter that ends beside an enemy it can jump becomes a charge: it must jump on.
                if (piece == PieceType.Knight && JumpSteps(board, s.To, p).Count > 0)
                {
                    board.SetCount(ChainCell, s.To + 1);
                    return true;
                }
                return End(board, s, p, captured: false);
            default:
                board.UndoMove(s.Jumped);
                board.SetCount(QuietCell, 0);
                if (JumpSteps(board, s.To, p).Count > 0)
                {
                    board.SetCount(ChainCell, s.To + 1);
                    return true;
                }
                return End(board, s, p, captured: true);
        }
    }

    private static bool End(Board board, Step s, Player p, bool captured)
    {
        board.SetCount(ChainCell, 0);
        if (!captured) board.SetCount(QuietCell, board.GetCount(QuietCell) + 1);
        if (captured && InCastleOf(s.To, p)) board.SetCount(MustLeaveCell(p), s.To + 1);
        return false;
    }

    // ── IGameRules ──────────────────────────────────────────────────

    private static readonly string[] WhiteKnights = ["C6", "D7", "I7", "J6"];
    private static readonly string[] WhiteMen = ["D6", "E6", "E7", "F6", "F7", "G6", "G7", "H6", "H7", "I6"];
    private static readonly string[] BlackKnights = ["C11", "D10", "I10", "J11"];
    private static readonly string[] BlackMen = ["D11", "E10", "E11", "F10", "F11", "G10", "G11", "H10", "H11", "I11"];

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (var s in WhiteKnights) board.MakeMove(Parse(s), Player.X, PieceType.Knight);
        foreach (var s in WhiteMen) board.MakeMove(Parse(s), Player.X, PieceType.Pawn);
        foreach (var s in BlackKnights) board.MakeMove(Parse(s), Player.O, PieceType.Knight);
        foreach (var s in BlackMen) board.MakeMove(Parse(s), Player.O, PieceType.Pawn);
    }

    private static int Count(Board board, Player p) => AllSquares.Count(i => board[i] == p);

    private static int InEnemyCastle(Board board, Player p) => CastleOf(Opponent(p)).Count(i => board[i] == p);

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || Capturing(board) >= 0) return GameResult.InProgress;
        if (InEnemyCastle(board, Player.X) >= 2) return GameResult.XWins;
        if (InEnemyCastle(board, Player.O) >= 2) return GameResult.OWins;
        int x = Count(board, Player.X), o = Count(board, Player.O);
        if (x <= 1 && o <= 1) return GameResult.Draw;
        if (o == 0) return GameResult.XWins;
        if (x == 0) return GameResult.OWins;
        foreach (var p in playerToMove is Player.X or Player.O ? [playerToMove] : new[] { Player.X, Player.O })
            if (LegalSteps(board, p).Count == 0) return Count(board, Opponent(p)) >= 2 ? Opponent(p).WinFor() : GameResult.Draw;
        if (board.GetCount(QuietCell) >= DrawAfter) return GameResult.Draw;
        return GameResult.InProgress;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        LegalSteps(board, player).Select(s => s.From).Distinct().ToList();

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (from < 0 || from >= board.CellCount || board[from] != player) return [];
        return LegalSteps(board, player).Where(s => s.From == from).Select(s => s.To).Distinct().ToList();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (from == -1) throw new ArgumentException("Camelot requires a source square.");
        var steps = LegalSteps(board, player).Where(s => s.From == from && s.To == to).ToList();
        if (steps.Count == 0) throw new ArgumentOutOfRangeException(nameof(to), "Not a legal Camelot move.");
        Apply(board, steps[0], player);
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    /// <summary>
    /// Material (a knight worth half as much again as a man), how near each piece is to the enemy castle,
    /// pieces already in it, and pieces left hanging to a jump.
    /// </summary>
    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int score = 0;
        foreach (int i in AllSquares)
        {
            var p = board[i];
            if (p == Player.None) continue;
            int value = board.GetPiece(i) == PieceType.Knight ? 45 : 30;
            int target = p == Player.X ? Ranks : 1;
            int distance = Math.Abs(target - RankOf(i)) + Math.Max(0, Math.Max(5 - FileOf(i), FileOf(i) - 6));
            value += Math.Max(0, 18 - distance);
            if (InCastleOf(i, Opponent(p))) value += 160;
            score += p == maximizer ? value : -value;
        }
        return score;
    }

    // ── Computer play ───────────────────────────────────────────────

    /// <summary>Searches whole moves (a chain of jumps counts as one move) with alpha-beta, and plays the first step of the best.</summary>
    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var steps = LegalSteps(board, player);
        if (steps.Count == 0) return null;
        if (steps.Count == 1) return Encode(steps[0]);
        if (difficulty == Difficulty.Easy && _random.NextDouble() < 0.5) return Encode(steps[_random.Next(steps.Count)]);

        int depth = difficulty switch { Difficulty.Hard => 3, Difficulty.Medium => 2, _ => 1 };
        Step best = steps[0];
        int bestScore = int.MinValue, alpha = int.MinValue + 1;
        foreach (var (first, after) in Turns(board, player).OrderBy(_ => _random.Next()).OrderByDescending(t => HeuristicEvaluate(t.After, player)))
        {
            int score = -Search(after, Opponent(player), depth - 1, int.MinValue + 1, -alpha);
            if (score > bestScore) { bestScore = score; best = first; }
            alpha = Math.Max(alpha, score);
        }
        return Encode(best);
    }

    private static int Encode(Step s) => (s.From + 1) * 10000 + s.To;

    private int Search(Board board, Player toMove, int depth, int alpha, int beta)
    {
        var verdict = CheckResult(board, toMove);
        if (verdict != GameResult.InProgress)
            return verdict == GameResult.Draw ? 0 : verdict == toMove.WinFor() ? 100_000 + depth : -100_000 - depth;
        if (depth <= 0) return HeuristicEvaluate(board, toMove);
        var turns = Turns(board, toMove);
        if (depth > 1) turns = turns.OrderByDescending(t => HeuristicEvaluate(t.After, toMove)).ToList();
        int best = int.MinValue + 1;
        foreach (var (_, after) in turns)
        {
            int score = -Search(after, Opponent(toMove), depth - 1, -beta, -alpha);
            if (score > best) best = score;
            if (best > alpha) alpha = best;
            if (alpha >= beta) break;
        }
        return best;
    }

    /// <summary>Every way <paramref name="p"/> can finish the move from here: the first step, and the board after the last.</summary>
    private static List<(Step First, Board After)> Turns(Board board, Player p)
    {
        var turns = new List<(Step, Board)>();
        foreach (var step in LegalSteps(board, p))
        {
            var copy = board.Clone();
            if (Apply(copy, step, p)) Continue(copy, p, step, turns);
            else turns.Add((step, copy));
        }
        return turns;
    }

    private static void Continue(Board board, Player p, Step first, List<(Step, Board)> turns)
    {
        foreach (var step in LegalSteps(board, p))
        {
            var copy = board.Clone();
            if (Apply(copy, step, p)) Continue(copy, p, first, turns);
            else turns.Add((first, copy));
        }
    }

    // ── Notation and prompts ────────────────────────────────────────

    /// <summary>The WCF's notation: "C8-D9" for a plain move or a canter, "H4xJ4" for each jump.</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        bool jump = LegalSteps(before, mover).Any(s => s.From == from && s.To == to && s.Kind == StepKind.Jump);
        return $"{SquareName(from)}{(jump ? "x" : "-")}{SquareName(to)}";
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || CheckResult(board, toMove) != GameResult.InProgress) return null;
        int chain = Capturing(board);
        if (chain >= 0) return board[chain] == toMove ? $"Keep jumping with the piece on {SquareName(chain)}." : null;
        int leave = MustLeave(board, toMove);
        if (leave >= 0 && board[leave] == toMove) return $"The piece on {SquareName(leave)} must leave your castle now.";
        if (CanCapture(board, toMove)) return "You must capture: jump an enemy piece, or charge with a knight.";
        return "Move one square, canter over your own pieces, or charge with a knight.";
    }
}
