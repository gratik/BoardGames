using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// The Royal Game of Ur, the race game of ancient Mesopotamia, in Irving Finkel's reconstruction of
/// the rules (from a Babylonian tablet of about 177 BC). Two players race seven pieces each along
/// the board: four squares up their own side, eight down the shared middle row, and two back on
/// their own side, then off with an exact throw. Four tetrahedral dice each show a marked tip or
/// not, so a throw scores 0 to 4. Landing on an opponent in the middle row sends it back to the
/// start; the five rosettes give another throw, and a piece on the middle rosette can't be taken.
///
/// The board's 20 squares run down a 3-column strip of an 8×8 grid (only columns 0–2 are in play,
/// see <see cref="BoardShape"/>): row = file f along the board (0–7), column 0 = X's side,
/// 1 = the middle row, 2 = O's side. Each side has no squares at files 4 and 5; those cells hold
/// that player's pieces waiting to start (file 4, beside the first square) and borne off (file 5,
/// beside the last), as counts. A piece's step: 0 waiting, 1–4 up its own side (files 3 → 0),
/// 5–12 down the middle (files 0 → 7), 13–14 back on its own side (files 7, 6), 15 off.
///
/// <see cref="DiceCell"/> (a hidden column) shows the last throw: owner = thrower, count = the
/// dice as a bit mask + 1 (bit k: die k shows a marked tip). <see cref="ThrowerCell"/> says who
/// throws next; while it's empty the throw on <see cref="DiceCell"/> is waiting to be used.
/// A throw is a move <c>from = <see cref="ThrowFrom"/> + mask</c>, <c>to = <see cref="DiceCell"/></c>,
/// so replays and online games repeat the dice.
/// </summary>
public sealed class UrRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.Ur;

    public const int BoardDimension = 8;
    public const int Columns = 3;
    public const int Pieces = 7;
    public const int Dice = 4;
    public const int OffStep = 15;
    public const int DiceCell = 3, ThrowerCell = 4;
    public const int ThrowFrom = 100_000;
    public const int MiddleRosetteStep = 8;
    /// <summary>The steps that land on a rosette: one near the start, the middle one and the last square.</summary>
    public static readonly int[] RosetteSteps = [4, 8, 14];

    /// <summary>The chance of each throw (0–4) with four two-sided dice, out of 16.</summary>
    private static readonly int[] Chances = [1, 4, 6, 4, 1];

    private readonly Random _random;

    public UrRules() : this(new Random()) { }

    public UrRules(Random random) => _random = random;

    // ── Geometry ────────────────────────────────────────────────────

    private static int Cell(int file, int lane) => file * BoardDimension + lane;
    private static int Lane(Player p) => p == Player.O ? 2 : 0;

    /// <summary>Where <paramref name="p"/>'s pieces wait to start.</summary>
    public static int StartCell(Player p) => Cell(4, Lane(p));
    /// <summary>Where <paramref name="p"/>'s finished pieces go.</summary>
    public static int OffCell(Player p) => Cell(5, Lane(p));

    /// <summary>The cell of <paramref name="p"/>'s step 0–15.</summary>
    public static int CellAt(Player p, int step) => step switch
    {
        0 => StartCell(p),
        <= 4 => Cell(4 - step, Lane(p)),
        <= 12 => Cell(step - 5, 1),
        <= 14 => Cell(20 - step, Lane(p)),
        _ => OffCell(p),
    };

    /// <summary><paramref name="p"/>'s step for <paramref name="cell"/>, or -1 if it isn't on their route.</summary>
    public static int StepOf(Player p, int cell)
    {
        for (int s = 0; s <= OffStep; s++) if (CellAt(p, s) == cell) return s;
        return -1;
    }

    /// <summary>Whether <paramref name="cell"/> is one of the board's 20 squares.</summary>
    public static bool IsSquare(int cell)
    {
        int f = cell / BoardDimension, lane = cell % BoardDimension;
        return cell >= 0 && cell < BoardDimension * BoardDimension && lane < Columns && (lane == 1 || f is not (4 or 5));
    }

    public static bool IsRosette(int cell) => cell == Cell(0, 0) || cell == Cell(0, 2) || cell == Cell(3, 1) || cell == Cell(6, 0) || cell == Cell(6, 2);

    /// <summary>Whether <paramref name="cell"/> is on the shared middle row.</summary>
    public static bool IsShared(int cell) => cell % BoardDimension == 1;

    // ── State ───────────────────────────────────────────────────────

    private static bool IsValidBoard(Board board) => board.Size == BoardDimension && board.Depth == 1;
    private static bool InGame(Player p) => p is Player.X or Player.O;

    public static Player Thrower(Board board) => board[ThrowerCell];
    /// <summary>Who throws next; <paramref name="again"/> (count 1) when it's a rosette's extra throw.</summary>
    private static void SetThrower(Board board, Player p, bool again = false)
    {
        board.MakeMove(ThrowerCell, p, PieceType.Mark);
        board.SetCount(ThrowerCell, again ? 1 : 0);
    }

    public static bool ThrowsAgain(Board board) => board[ThrowerCell] != Player.None && board.GetCount(ThrowerCell) == 1;

    /// <summary>The dice as last thrown (bit k: die k shows a marked tip), or -1 before the first throw.</summary>
    public static int Mask(Board board) => board.GetCount(DiceCell) - 1;
    public static int Score(int mask) => BitOperations.PopCount((uint)mask);

    /// <summary>The throw <paramref name="p"/> has to use, or -1.</summary>
    public static int ThrowInHand(Board board, Player p) =>
        board[ThrowerCell] == Player.None && board[DiceCell] == p && Mask(board) >= 0 ? Score(Mask(board)) : -1;

    public static bool IsThrow(int from) => from >= ThrowFrom && from < ThrowFrom + (1 << Dice);

    public static int Waiting(Board board, Player p) => board.GetCount(StartCell(p));
    public static int Off(Board board, Player p) => board.GetCount(OffCell(p));

    private static void SetPile(Board board, int cell, Player p, int n)
    {
        if (n <= 0) { board.UndoMove(cell); return; }
        board.MakeMove(cell, p, PieceType.Pawn);
        board.SetCount(cell, n);
    }

    private static void Place(Board board, int cell, Player p)
    {
        board.MakeMove(cell, p, PieceType.Pawn);
        board.SetCount(cell, 1);
    }

    /// <summary>The steps of <paramref name="p"/>'s pieces on the board (not waiting, not off).</summary>
    private static IEnumerable<int> OnBoard(Board board, Player p)
    {
        for (int s = 1; s < OffStep; s++) if (board[CellAt(p, s)] == p) yield return s;
    }

    private bool MustThrow(Board board, Player p) =>
        IsValidBoard(board) && InGame(p) && Thrower(board) == p && CheckResult(board) == GameResult.InProgress;

    private readonly record struct UrMove(int From, int To, int FromStep, int ToStep);

    private static List<UrMove> LegalMoves(Board board, Player p)
    {
        var moves = new List<UrMove>();
        int n = ThrowInHand(board, p);
        if (n <= 0) return moves;
        var steps = OnBoard(board, p).ToList();
        if (Waiting(board, p) > 0) steps.Insert(0, 0);
        foreach (int s in steps)
        {
            int t = s + n;
            if (t > OffStep) continue;
            int to = CellAt(p, t);
            if (t < OffStep)
            {
                var there = board[to];
                if (there == p) continue;
                if (there != Player.None && t == MiddleRosetteStep) continue; // the middle rosette is safe
            }
            moves.Add(new UrMove(CellAt(p, s), to, s, t));
        }
        return moves;
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        SetPile(board, StartCell(Player.X), Player.X, Pieces);
        SetPile(board, StartCell(Player.O), Player.O, Pieces);
        SetThrower(board, Player.X);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        if (Off(board, Player.X) >= Pieces) return GameResult.XWins;
        if (Off(board, Player.O) >= Pieces) return GameResult.OWins;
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
        if (MustThrow(board, player)) return from == -1 || IsThrow(from) ? [DiceCell] : [];
        return LegalMoves(board, player).Where(m => m.From == from).Select(m => m.To).ToList();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (IsThrow(from))
        {
            if (!MustThrow(board, player)) throw new InvalidOperationException("It isn't this player's throw.");
            board.MakeMove(DiceCell, player, PieceType.Hit);
            board.SetCount(DiceCell, from - ThrowFrom + 1);
            board.UndoMove(ThrowerCell);
            if (LegalMoves(board, player).Count == 0) SetThrower(board, player.Next()); // nothing to move: the turn passes
            return;
        }
        if (from == -1) throw new ArgumentException("Throw the dice with an encoded throw move.", nameof(from));
        var move = LegalMoves(board, player).FirstOrDefault(m => m.From == from && m.To == to);
        if (move == default) throw new ArgumentOutOfRangeException(nameof(to), "Not a legal Ur move with this throw.");

        if (move.FromStep == 0) SetPile(board, from, player, Waiting(board, player) - 1);
        else board.UndoMove(from);

        if (move.ToStep == OffStep) SetPile(board, to, player, Off(board, player) + 1);
        else
        {
            var victim = board[to];
            if (victim != Player.None && victim != player)
                SetPile(board, StartCell(victim), victim, Waiting(board, victim) + 1);
            Place(board, to, player);
        }

        if (CheckResult(board) != GameResult.InProgress) return;
        if (IsRosette(to)) SetThrower(board, player, again: true);
        else SetThrower(board, player.Next());
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        return (int)(Progress(board, maximizer) - Progress(board, maximizer.Next()));
    }

    private static double Progress(Board board, Player p) =>
        Off(board, p) * 18 + OnBoard(board, p).Sum(s => s + (s == MiddleRosetteStep ? 3 : 0));

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer play ───────────────────────────────────────────────

    /// <summary>Four dice, each showing a marked tip half the time.</summary>
    private int ThrowDice() => _random.Next(1 << Dice);

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board)) return null;
        if (MustThrow(board, player)) return (ThrowFrom + ThrowDice() + 1) * 10000 + DiceCell;
        var moves = LegalMoves(board, player);
        if (moves.Count == 0) return null;
        var pick = difficulty == Difficulty.Easy
            ? moves[_random.Next(moves.Count)]
            : moves.OrderByDescending(m => MoveScore(board, player, m, difficulty == Difficulty.Hard) + _random.NextDouble() * 0.5).First();
        return (pick.From + 1) * 10000 + pick.To;
    }

    /// <summary>
    /// The chance (out of 1) that the opponent can land on <paramref name="step"/> of the middle row
    /// next turn, from the pieces behind it or waiting to start.
    /// </summary>
    private static double Danger(Board board, Player me, int step)
    {
        if (step is < 5 or > 12 || step == MiddleRosetteStep) return 0;
        var them = me.Next();
        var behind = OnBoard(board, them).Where(s => s <= 12).ToList();
        if (Waiting(board, them) > 0) behind.Add(0);
        double safe = 1;
        foreach (int d in behind.Select(s => step - s).Where(d => d is >= 1 and <= 4).Distinct())
            safe -= Chances[d] / 16.0;
        return 1 - Math.Max(0, safe);
    }

    private static double MoveScore(Board board, Player me, UrMove m, bool hard)
    {
        double score = m.ToStep - m.FromStep;
        var them = me.Next();
        if (m.ToStep < OffStep && board[m.To] == them) score += 12 + StepOf(them, m.To) * (hard ? 1.0 : 0.5);
        if (IsRosette(m.To)) score += 9;
        if (m.ToStep == MiddleRosetteStep) score += hard ? 5 : 2;
        if (m.ToStep == OffStep) score += 4;
        if (m.FromStep == MiddleRosetteStep) score -= hard ? 6 : 3; // giving up the safe square in everyone's way
        if (m.FromStep == 0) score += 2;
        // Moving into reach of a piece behind is risky; moving out of reach is worth something.
        double risk = (hard ? 14 : 8) + (hard ? m.ToStep * 0.8 : 0);
        score -= risk * Danger(board, me, m.ToStep);
        if (hard) score += (10 + m.FromStep * 0.8) * Danger(board, me, m.FromStep);
        // A piece past the middle row is safe for good.
        if (hard && m.ToStep > 12 && m.FromStep <= 12) score += 3;
        return score;
    }

    // ── Prompts and notation ────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || CheckResult(board) != GameResult.InProgress) return null;
        if (MustThrow(board, toMove))
        {
            return ThrowsAgain(board) ? "Rosette: throw again." : "Throw the four dice: count the marked tips.";
        }
        int n = ThrowInHand(board, toMove);
        if (n <= 0) return null;
        var moves = LegalMoves(board, toMove);
        string squares = Counted.Of(n, "square");
        return !moves.Any(m => m.FromStep == 0) ? $"Threw {n}. Pick a piece to move {squares}."
            : moves.All(m => m.FromStep == 0) ? $"Threw {n}. Start a new piece."
            : $"Threw {n}. Pick a piece to move {squares}, or start a new one.";
    }

    /// <summary>"Threw 3", "Start → 3", "5 → 8, rosette", "6 → 9 ×", "13 → off".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (IsThrow(from)) return $"Threw {Score(from - ThrowFrom)}";
        if (from < 0 || !IsValidBoard(before)) return null;
        var move = LegalMoves(before, mover).FirstOrDefault(m => m.From == from && m.To == to);
        if (move == default) return null;
        string text = $"{(move.FromStep == 0 ? "Start" : move.FromStep.ToString())} → {(move.ToStep == OffStep ? "off" : move.ToStep.ToString())}";
        if (move.ToStep < OffStep && before[to] == mover.Next()) text += " ×";
        if (IsRosette(to)) text += ", rosette";
        return text;
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player) =>
        MustThrow(board, player) ? [new GameAction("🎲 Throw", ThrowFrom + ThrowDice(), DiceCell, Primary: true, Cell: DiceCell)] : [];
}
