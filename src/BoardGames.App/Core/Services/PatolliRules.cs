using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Patolli, the race game of the Aztecs, played on a cross of 52 squares with five beans for dice. The
/// Spanish chroniclers (Durán, Sahagún) described the board, the beans and the betting but not a full
/// set of rules, so every modern version is a reconstruction. This one is played as a race only, with
/// no stakes:
/// <list type="bullet">
/// <item>Each side has three stones, or six in the full game. Blue throws first.</item>
/// <item>Throw five beans, each marked on one face: the score is the marked faces up, except that all
/// five counts 10. No marks: no move.</item>
/// <item>A stone enters, onto its side's starting square in the middle of the cross, on a throw of 1.
/// Otherwise move one stone forward exactly the throw, clockwise round the whole cross; a stone that
/// goes past its 52nd square is home.</item>
/// <item>A stone may not land on a stone of its own side, nor on an enemy stone, except on the four
/// centre squares, where it sends the enemy stone back off the board.</item>
/// <item>Landing on one of the eight arm-end squares earns another throw; landing on one of the eight
/// dark triangles (where the stakes were paid) costs the next throw.</item>
/// <item>The first to bring every stone home wins.</item>
/// </list>
///
/// Board cells: a 14×14 grid holding the cross, two squares wide. The four corner quadrants hold each
/// side's waiting and finished stones, the beans as thrown (<see cref="BeansCell"/>: owner the
/// thrower, count the beans' marks as a bit mask + 1), whose throw it is (<see cref="ThrowerCell"/>:
/// count 1 for an extra throw) and which sides have lost their next throw (<see cref="PenaltyCell"/>).
/// A throw is a move <c>from = <see cref="ThrowFrom"/> + mask</c>, <c>to = <see cref="BeansCell"/></c>.
/// </summary>
public sealed class PatolliRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.Patolli;

    public const int Size = 14;
    public const int TrackLength = 52;
    public const int Beans = 5;
    public const int ThrowFrom = 100_000;
    public const int BeansCell = 10 * Size + 10, ThrowerCell = 0, PenaltyCell = 1;
    public static readonly string[] Variants = ["Three stones", "Six stones (the full game)"];

    private readonly Random _random;

    public PatolliRules() : this(new Random()) { }
    public PatolliRules(Random random) => _random = random;

    // ── Geometry ────────────────────────────────────────────────────

    private static int Cell(int row, int col) => row * Size + col;

    /// <summary>The 52 squares in playing order (clockwise), from the north-west centre square.</summary>
    public static readonly int[] Track = BuildTrack();

    private static int[] BuildTrack()
    {
        var t = new List<int> { Cell(6, 6) };
        for (int r = 5; r >= 0; r--) t.Add(Cell(r, 6));   // up the north arm
        for (int r = 0; r <= 5; r++) t.Add(Cell(r, 7));   // and back down
        t.Add(Cell(6, 7));
        for (int c = 8; c <= 13; c++) t.Add(Cell(6, c));  // out along the east arm
        for (int c = 13; c >= 8; c--) t.Add(Cell(7, c));  // and back
        t.Add(Cell(7, 7));
        for (int r = 8; r <= 13; r++) t.Add(Cell(r, 7));  // down the south arm
        for (int r = 13; r >= 8; r--) t.Add(Cell(r, 6));  // and back up
        t.Add(Cell(7, 6));
        for (int c = 5; c >= 0; c--) t.Add(Cell(7, c));   // out along the west arm
        for (int c = 0; c <= 5; c++) t.Add(Cell(6, c));   // and back
        return t.ToArray();
    }

    private static readonly int[] TrackIndex = Enumerable.Range(0, Size * Size).Select(c => Array.IndexOf(Track, c)).ToArray();

    /// <summary>Where each side's stones join the track: Blue at the south-west centre square, Red opposite.</summary>
    private static int Entry(Player p) => p == Player.X ? 39 : 13;

    public static int WaitingCell(Player p) => p == Player.X ? Cell(10, 3) : Cell(3, 10);
    public static int HomeCell(Player p) => p == Player.X ? Cell(12, 3) : Cell(1, 10);

    /// <summary>The square of <paramref name="p"/>'s step 0–51.</summary>
    public static int CellAt(Player p, int step) => Track[(Entry(p) + step) % TrackLength];

    /// <summary><paramref name="p"/>'s step on <paramref name="cell"/>, or -1 if it isn't a track square.</summary>
    public static int StepOf(Player p, int cell)
    {
        if (cell < 0 || cell >= Size * Size || TrackIndex[cell] < 0) return -1;
        return (TrackIndex[cell] - Entry(p) + TrackLength) % TrackLength;
    }

    public static bool IsSquare(int cell) => cell >= 0 && cell < Size * Size && TrackIndex[cell] >= 0;
    public static bool IsCentre(int cell) => cell is 6 * Size + 6 or 6 * Size + 7 or 7 * Size + 6 or 7 * Size + 7;

    /// <summary>The two squares at the end of each arm: landing there earns another throw.</summary>
    public static bool IsArmEnd(int cell)
    {
        int r = cell / Size, c = cell % Size;
        return IsSquare(cell) && (r is 0 or 13 || c is 0 or 13);
    }

    /// <summary>The dark triangles, the fourth square out from the centre on each lane: landing there costs the next throw.</summary>
    public static bool IsTriangle(int cell)
    {
        int r = cell / Size, c = cell % Size;
        return IsSquare(cell) && (r is 2 or 11 || c is 2 or 11);
    }

    // ── State ───────────────────────────────────────────────────────

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    private static bool InGame(Player p) => p is Player.X or Player.O;

    public static int StonesFor(Board board) => board.Variant == 1 ? 6 : 3;
    public static Player Thrower(Board board) => board[ThrowerCell];
    public static bool ThrowsAgain(Board board) => board[ThrowerCell] != Player.None && board.GetCount(ThrowerCell) == 1;
    public static int Mask(Board board) => board.GetCount(BeansCell) - 1;

    /// <summary>The marks showing, with all five counting 10.</summary>
    public static int Score(int mask) => BitOperations.PopCount((uint)mask) is var n && n == Beans ? 10 : n;

    public static int ThrowInHand(Board board, Player p) =>
        board[ThrowerCell] == Player.None && board[BeansCell] == p && Mask(board) >= 0 ? Score(Mask(board)) : -1;

    public static bool IsThrow(int from) => from >= ThrowFrom && from < ThrowFrom + (1 << Beans);

    public static int Waiting(Board board, Player p) => board.GetCount(WaitingCell(p));
    public static int Home(Board board, Player p) => board.GetCount(HomeCell(p));

    private static int PenaltyBit(Player p) => p == Player.X ? 1 : 2;
    public static bool LosesNextThrow(Board board, Player p) => (board.GetCount(PenaltyCell) & PenaltyBit(p)) != 0;

    private static void SetPile(Board board, int cell, Player p, int n)
    {
        if (board[cell] != Player.None) board.UndoMove(cell);
        board.SetCount(cell, Math.Max(0, n));
        if (n > 0) board.MakeMove(cell, p, PieceType.Pawn);
    }

    private static void SetThrower(Board board, Player p, bool again = false)
    {
        if (board[ThrowerCell] != Player.None) board.UndoMove(ThrowerCell);
        board.MakeMove(ThrowerCell, p, PieceType.Mark);
        board.SetCount(ThrowerCell, again ? 1 : 0);
    }

    /// <summary>Hands the throw to <paramref name="p"/>'s opponent, unless they've lost it to a triangle.</summary>
    private static void PassTurn(Board board, Player p)
    {
        var next = p.Next();
        if (LosesNextThrow(board, next))
        {
            board.SetCount(PenaltyCell, board.GetCount(PenaltyCell) & ~PenaltyBit(next));
            if (LosesNextThrow(board, p)) board.SetCount(PenaltyCell, board.GetCount(PenaltyCell) & ~PenaltyBit(p)); // both skip: it cancels out
            else next = p;
        }
        SetThrower(board, next);
    }

    private static IEnumerable<int> OnTrack(Board board, Player p)
    {
        for (int s = 0; s < TrackLength; s++) if (board[CellAt(p, s)] == p) yield return s;
    }

    private bool MustThrow(Board board, Player p) =>
        IsValidBoard(board) && InGame(p) && Thrower(board) == p && CheckResult(board) == GameResult.InProgress;

    /// <summary>A move: from step -1 (entering) or a step on the track, to a step or <see cref="TrackLength"/> (home).</summary>
    private readonly record struct PatolliMove(int From, int To, int FromStep, int ToStep);

    private static List<PatolliMove> LegalMoves(Board board, Player p)
    {
        var moves = new List<PatolliMove>();
        int n = ThrowInHand(board, p);
        if (n <= 0) return moves;
        if (n == 1 && Waiting(board, p) > 0 && CanLand(board, p, CellAt(p, 0)))
            moves.Add(new PatolliMove(WaitingCell(p), CellAt(p, 0), -1, 0));
        foreach (int s in OnTrack(board, p))
        {
            int t = s + n;
            if (t >= TrackLength) { moves.Add(new PatolliMove(CellAt(p, s), HomeCell(p), s, TrackLength)); continue; }
            int to = CellAt(p, t);
            if (CanLand(board, p, to)) moves.Add(new PatolliMove(CellAt(p, s), to, s, t));
        }
        return moves;
    }

    private static bool CanLand(Board board, Player p, int cell) =>
        board[cell] == Player.None || (board[cell] != p && IsCentre(cell));

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        SetPile(board, WaitingCell(Player.X), Player.X, StonesFor(board));
        SetPile(board, WaitingCell(Player.O), Player.O, StonesFor(board));
        SetThrower(board, Player.X);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        int stones = StonesFor(board);
        if (Home(board, Player.X) >= stones) return GameResult.XWins;
        if (Home(board, Player.O) >= stones) return GameResult.OWins;
        return GameResult.InProgress;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || !InGame(player)) return [];
        if (MustThrow(board, player)) return [-1];
        return LegalMoves(board, player).Select(m => m.From).Distinct().ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board) || !InGame(player)) return [];
        if (MustThrow(board, player)) return from == -1 || IsThrow(from) ? [BeansCell] : [];
        return LegalMoves(board, player).Where(m => m.From == from).Select(m => m.To).ToList();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (IsThrow(from))
        {
            if (!MustThrow(board, player)) throw new InvalidOperationException("It isn't this player's throw.");
            if (board[BeansCell] != Player.None) board.UndoMove(BeansCell);
            board.MakeMove(BeansCell, player, PieceType.Hit);
            board.SetCount(BeansCell, from - ThrowFrom + 1);
            board.UndoMove(ThrowerCell);
            if (LegalMoves(board, player).Count == 0) PassTurn(board, player); // nothing to move: the turn passes
            return;
        }
        if (from == -1) throw new ArgumentException("Throw the beans with an encoded throw move.", nameof(from));
        var move = LegalMoves(board, player).FirstOrDefault(m => m.From == from && m.To == to);
        if (move == default) throw new ArgumentOutOfRangeException(nameof(to), "Not a legal Patolli move with this throw.");

        if (move.FromStep < 0) SetPile(board, from, player, Waiting(board, player) - 1);
        else board.UndoMove(from);

        if (move.ToStep == TrackLength)
        {
            SetPile(board, to, player, Home(board, player) + 1);
        }
        else
        {
            var victim = board[to];
            if (victim != Player.None)
            {
                board.UndoMove(to);
                SetPile(board, WaitingCell(victim), victim, Waiting(board, victim) + 1);
            }
            board.MakeMove(to, player, PieceType.Pawn);
            board.SetCount(to, 1);
        }

        if (CheckResult(board) != GameResult.InProgress) return;
        if (move.ToStep < TrackLength && IsArmEnd(to)) { SetThrower(board, player, again: true); return; }
        if (move.ToStep < TrackLength && IsTriangle(to))
            board.SetCount(PenaltyCell, board.GetCount(PenaltyCell) | PenaltyBit(player));
        PassTurn(board, player);
    }

    public int HeuristicEvaluate(Board board, Player maximizer) =>
        IsValidBoard(board) ? Progress(board, maximizer) - Progress(board, maximizer.Next()) : 0;

    private static int Progress(Board board, Player p) => Home(board, p) * 70 + OnTrack(board, p).Sum(s => 8 + s);

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer play ───────────────────────────────────────────────

    private int ThrowBeans() => _random.Next(1 << Beans);

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board)) return null;
        if (MustThrow(board, player)) return (ThrowFrom + ThrowBeans() + 1) * 10000 + BeansCell;
        var moves = LegalMoves(board, player);
        if (moves.Count == 0) return null;
        var pick = difficulty == Difficulty.Easy
            ? moves[_random.Next(moves.Count)]
            : moves.OrderByDescending(m => MoveScore(board, player, m, difficulty == Difficulty.Hard) + _random.NextDouble() * 0.5).First();
        return (pick.From + 1) * 10000 + pick.To;
    }

    /// <summary>The chance of each throw 0–10 with five beans, out of 32 (all five marks count 10).</summary>
    private static readonly int[] Chances = [1, 5, 10, 10, 5, 0, 0, 0, 0, 0, 1];

    /// <summary>The chance that the opponent can land on centre square <paramref name="cell"/> next throw.</summary>
    private static double Danger(Board board, Player me, int cell)
    {
        if (!IsCentre(cell)) return 0;
        var them = me.Next();
        int target = StepOf(them, cell);
        double odds = 0;
        var gaps = OnTrack(board, them).Where(s => s < target).Select(s => target - s).ToHashSet();
        if (target == 0 && Waiting(board, them) > 0) gaps.Add(1); // they enter on a 1
        foreach (int d in gaps) if (d <= 10) odds += Chances[d] / 32.0;
        return Math.Min(1, odds);
    }

    private static double MoveScore(Board board, Player me, PatolliMove m, bool hard)
    {
        double score = m.ToStep - Math.Max(0, m.FromStep);
        if (m.FromStep < 0) score += 6;
        if (m.ToStep == TrackLength) score += 10;
        else
        {
            if (board[m.To] == me.Next()) score += 15 + StepOf(me.Next(), m.To) * (hard ? 0.5 : 0.2);
            if (IsArmEnd(m.To)) score += 8;
            if (IsTriangle(m.To)) score -= hard ? 9 : 5;
            score -= (hard ? 12 + m.ToStep * 0.3 : 6) * Danger(board, me, m.To);
        }
        if (hard && m.FromStep >= 0) score += (8 + m.FromStep * 0.3) * Danger(board, me, m.From);
        return score;
    }

    // ── Prompts and notation ────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || CheckResult(board) != GameResult.InProgress) return null;
        if (MustThrow(board, toMove))
            return ThrowsAgain(board) ? "An arm's end: throw again." : "Throw the five beans: count the marks (all five count 10).";
        int n = ThrowInHand(board, toMove);
        if (n <= 0) return null;
        return $"Threw {n}. Pick a stone to move {n} {(n == 1 ? "square" : "squares")}"
            + (n == 1 && Waiting(board, toMove) > 0 ? ", or enter a new one." : ".");
    }

    /// <summary>"Threw 3", "Enters", "12 → 15", "40 → home", with "×" for a capture, "again" and "triangle".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (IsThrow(from)) return $"Threw {Score(from - ThrowFrom)}";
        if (from < 0 || !IsValidBoard(before)) return null;
        var move = LegalMoves(before, mover).FirstOrDefault(m => m.From == from && m.To == to);
        if (move == default) return null;
        string text = move.FromStep < 0 ? "Enters" : $"{move.FromStep + 1} → {(move.ToStep == TrackLength ? "home" : (move.ToStep + 1).ToString())}";
        if (move.ToStep < TrackLength && before[to] == mover.Next()) text += " ×";
        if (move.ToStep < TrackLength && IsArmEnd(to)) text += ", throws again";
        if (move.ToStep < TrackLength && IsTriangle(to)) text += ", triangle";
        return text;
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player) =>
        MustThrow(board, player) ? [new GameAction("🫘 Throw", ThrowFrom + ThrowBeans(), BeansCell, Primary: true, Cell: BeansCell)] : [];
}
