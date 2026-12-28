using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Highstead, a climb-and-build game in the family of Santorini (Gordon Hamilton, 2004), under its own name.
/// Two sides have two builders each on a 5×5 hilltop. Each turn, one builder steps to a neighbouring square,
/// at most one storey up (any way down), and then adds a storey, or a roof on a third storey, to a square
/// next to where it stands. Stepping up onto a third storey wins. A side whose builders can't step loses.
/// <para>
/// Three play each for themselves, and one who can't step drops out; four play as two pairs, partners
/// taking turns to move the same two builders. In the second rule set each side has a <see cref="Power"/>:
/// the first player lays out as many as there are sides, and gets the one the others leave.
/// </para>
/// <para>
/// The grid is 6 × 6: the hilltop is the top-left 5 × 5, a cell's count its storeys (4 = roofed at full
/// height, 5 to 7 = roofed on 0 to 2 storeys), its owner the builder on it. The rest keeps the turn, as
/// <see cref="HighsteadPosition"/> reads and writes it.
/// </para>
/// </summary>
public sealed class HighsteadRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions, ICellLook, IPartnerships
{
    public GameType Type => GameType.Highstead;

    public const int Size = 6, Side = 5, Roof = 4, BuildersEach = 2;
    public const int TurnCell = 30, BuilderCell = 31, WinnerCell = 32, StepCell = 33;
    /// <summary>The side whose builder climbed last turn with <see cref="Power.HeavyBoots"/> (owner).</summary>
    public const int ClimbedCell = 23;
    /// <summary>Each side's power (count = the <see cref="Power"/> + 1), and the powers laid out to choose from.</summary>
    public static readonly IReadOnlyList<int> PowerCells = [5, 11, 17], OfferCells = [34, 35, 29];

    public static readonly IReadOnlyList<string> Variants = ["Usual game", "With a special power each"];
    public static readonly int[] PlayerCounts = [2, 3, 4];

    public enum Step
    {
        Place = 0, Move = 1, Build = 2,
        /// <summary>A nimble builder may step once more, or stay.</summary>
        StepAgain = 3,
        /// <summary>A mason or stacker may build once more, or leave it.</summary>
        BuildAgain = 4,
        /// <summary>An early bird builds before stepping…</summary>
        BuildFirst = 5,
        /// <summary>…and then may not climb.</summary>
        MoveAfter = 6,
        /// <summary>A roofer puts a roof on a building of any height.</summary>
        RoofAny = 7,
        Offer = 8, Pick = 9,
    }

    public enum Power { Nimble, Mason, Stacker, Shover, Trader, Roofer, Jumper, EarlyBird, HeavyBoots }

    private static readonly (string Name, string Does)[] PowerWords =
    [
        ("Nimble", "your builder may step twice, but not back to where it started"),
        ("Mason", "you may build twice, on two different squares"),
        ("Stacker", "you may add a second storey on top of the one you just built, but not a roof"),
        ("Shover", "you may step into a rival's square and push them straight on, if the square behind is free"),
        ("Trader", "you may step into a rival's square and swap places"),
        ("Roofer", "you may put a roof on a building of any height"),
        ("Jumper", "you also win by stepping down two storeys or more"),
        ("Early Bird", "you may build before you step as well as after, if you don't climb"),
        ("Heavy Boots", "after one of your builders climbs, nobody else can climb until your next turn"),
    ];
    public static string PowerName(Power p) => PowerWords[(int)p].Name;

    /// <summary>Encoded "from" of the buttons: laying out a power, picking one (each + the power), going on without the extra step or build, and switching to or from the special build.</summary>
    public const int OfferFrom = 200_000, PickFrom = 201_000, SkipFrom = 202_000, SwitchFrom = 203_000;

    private readonly Random _random;
    public HighsteadRules() : this(new Random()) { }
    public HighsteadRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    public static bool IsSquare(int cell) => cell >= 0 && cell / Size < Side && cell % Size < Side;
    public static int Cell(int row, int col) => row * Size + col;
    public static string SquareName(int cell) => $"{(char)('a' + cell % Size)}{Side - cell / Size}";
    internal static readonly int[] Squares = [.. Enumerable.Range(0, Size * Side).Where(IsSquare)];
    internal static readonly int[][] Next = [.. Enumerable.Range(0, Size * Size).Select(c => !IsSquare(c) ? [] :
        Squares.Where(s => s != c && Math.Abs(s / Size - c / Size) <= 1 && Math.Abs(s % Size - c % Size) <= 1).ToArray())];

    public static Step StepOf(Board board) => (Step)board.GetCount(StepCell);
    /// <summary>The builder has stepped (or built early) and the turn isn't finished.</summary>
    public static bool MidTurn(Board board) => StepOf(board) is not (Step.Move or Step.Place or Step.Offer or Step.Pick);
    /// <summary>Whether a look ahead can judge the moves: two sides, their builders on the hill.</summary>
    public static bool CanLookAhead(Board board) => board.Players == 2 && StepOf(board) is not (Step.Place or Step.Offer or Step.Pick);
    public static int Storeys(Board board, int cell) => board.GetCount(cell);
    /// <summary>The side a player plays for: with four, partners share the builders of the first of them.</summary>
    public static Player SideOf(Board board, Player p) => board.Players == 4 && p > Player.O ? p - 2 : p;
    public bool ArePartners(Board board, Player a, Player b) => IsValidBoard(board) && SideOf(board, a) == SideOf(board, b);
    /// <summary>A side's power, if the game has them and it has been given out.</summary>
    public static Power? PowerOf(Board board, Player side) =>
        side is >= Player.X and <= Player.P3 && board.GetCount(PowerCells[(int)side - 1]) is var n and > 0 ? (Power)(n - 1) : null;

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        board.MakeMove(TurnCell, Player.X, PieceType.None);
        if (board.Variant == 1) board.SetCount(StepCell, (int)Step.Offer);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        if (board[WinnerCell] != Player.None) return board[WinnerCell].WinFor();
        var p = HighsteadPosition.Read(board);
        return p.Stuck ? PlayerOf(1 - p.Side).WinFor() : GameResult.InProgress;
    }

    private static Player PlayerOf(int side) => (Player)(side + 1);

    private static bool CanAct(Board board, Player p) => IsValidBoard(board) && p != Player.None && board[TurnCell] == p && board[WinnerCell] == Player.None;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        CanAct(board, player) ? HighsteadPosition.Read(board).Moves().Select(m => m.From).Distinct().ToList() : [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        CanAct(board, player) ? HighsteadPosition.Read(board).Moves().Where(m => m.From == from).Select(m => m.To).ToList() : [];

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("A builder can't do that there.");
        HighsteadPosition.Read(board).Play(new(from, to)).Write(board);
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!CanAct(board, player)) return [];
        var step = StepOf(board);
        return HighsteadPosition.Read(board).Moves().Where(m => m.From >= OfferFrom).Select(m => new GameAction(
            m.From >= SwitchFrom ? step switch { Step.Build => "Build a roof here instead", Step.RoofAny => "Build a storey instead", Step.Move => "Build before stepping", _ => "Step first after all" }
            : m.From >= SkipFrom ? step == Step.StepAgain ? "Stay here and build" : "That's enough building"
            : PowerName((Power)(m.From % 1000)), m.From, m.To, Primary: m.From is >= SkipFrom and < SwitchFrom)).ToList();
    }

    public int[]? GetWinningLine(Board board)
    {
        if (!IsValidBoard(board) || board[WinnerCell] is not (var w and not Player.None)) return null;
        int at = board.GetCount(BuilderCell) - 1;
        return at >= 0 ? [at] : Squares.Where(s => board[s] == w && board.GetCount(s) == 3).Take(1).ToArray();
    }

    public int GetPointers(int index) => 0;

    // ── The computer ────────────────────────────────────────────────

    /// <summary>The position, compact: storeys a square, and the builders (0 and 1 are X's).</summary>
    private sealed class Pos
    {
        public readonly int[] H = new int[Size * Size];
        public readonly int[] Who = [-1, -1, -1, -1];
        public bool Taken(int s) => Who[0] == s || Who[1] == s || Who[2] == s || Who[3] == s;
    }

    private static Pos Read(Board board)
    {
        var p = new Pos();
        int x = 0, o = 2;
        foreach (int s in Squares)
        {
            p.H[s] = board.GetCount(s);
            if (board[s] == Player.X && x < 2) p.Who[x++] = s;
            else if (board[s] == Player.O && o < 4) p.Who[o++] = s;
        }
        return p;
    }

    /// <summary>Whether the game has just two sides and no powers, so that the quicker search below knows it all.</summary>
    private static bool IsPlain(Board board) => board.Variant == 0 && board.Players != 3;

    private const int Win = 100_000;
    private static readonly int[] HeightWorth = [0, 40, 100, 160];

    /// <summary>How well a side stands: high builders, steps open to them (more for going up), and the middle.</summary>
    private static int Standing(Pos p, int side)
    {
        int score = 0;
        for (int b = side * 2; b < side * 2 + 2; b++)
        {
            int at = p.Who[b];
            if (at < 0) continue;
            int h = p.H[at];
            score += HeightWorth[h] + 6 - 3 * Math.Max(Math.Abs(at / Size - 2), Math.Abs(at % Size - 2));
            foreach (int t in Next[at])
            {
                if (p.H[t] > h + 1 || p.H[t] >= Roof || p.Taken(t)) continue;
                score += p.H[t] == 3 && h == 2 ? 220 : 4 + 9 * p.H[t];
            }
        }
        return score;
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        maximizer = SideOf(board, maximizer);
        if (!IsPlain(board)) return HighsteadPosition.Read(board, (int)maximizer - 1).Score();
        var p = Read(board);
        int me = maximizer == Player.O ? 1 : 0;
        return Standing(p, me) - Standing(p, 1 - me);
    }

    private readonly record struct Turn(int Builder, int To, int Build);

    private static List<Turn> Turns(Pos p, int side)
    {
        var list = new List<Turn>(80);
        for (int b = side * 2; b < side * 2 + 2; b++)
        {
            int from = p.Who[b];
            foreach (int t in Next[from])
            {
                if (p.H[t] > p.H[from] + 1 || p.H[t] >= Roof || p.Taken(t)) continue;
                if (p.H[t] == 3 && p.H[from] < 3) { list.Insert(0, new Turn(b, t, -1)); continue; }
                foreach (int s in Next[t])
                    if (p.H[s] < Roof && (s == from || !p.Taken(s))) list.Add(new Turn(b, t, s));
            }
        }
        return list;
    }

    private sealed class Search(Pos p, long budgetMs)
    {
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        public bool Stopped;

        public int Value(int side, int depth, int alpha, int beta)
        {
            if (depth == 0) return Standing(p, side) - Standing(p, 1 - side);
            if (Stopped || (Stopped = _clock.ElapsedMilliseconds > budgetMs)) return 0;
            var turns = Turns(p, side);
            if (turns.Count == 0) return -Win - depth;
            if (turns[0].Build < 0) return Win + depth;
            // Climbing first, then raising what this side stands by: good order makes the pruning bite.
            if (depth > 1) turns.Sort((a, b) => Promise(b).CompareTo(Promise(a)));
            int best = int.MinValue + 1;
            foreach (var t in turns)
            {
                best = Math.Max(best, -After(t, side, depth, -beta, -Math.Max(alpha, best)));
                if (best >= beta) break;
            }
            return best;
        }

        private int Promise(Turn t) => 4 * p.H[t.To] + p.H[t.Build] + (p.H[t.Build] == 3 ? 3 : 0);

        /// <summary>The value to the other side of the position after a turn.</summary>
        public int After(Turn t, int side, int depth, int alpha, int beta)
        {
            int from = p.Who[t.Builder];
            p.Who[t.Builder] = t.To;
            if (t.Build >= 0) p.H[t.Build]++;
            int v = Value(1 - side, depth - 1, alpha, beta);
            if (t.Build >= 0) p.H[t.Build]--;
            p.Who[t.Builder] = from;
            return v;
        }
    }

    /// <summary>The best of <paramref name="turns"/>, looking further ahead until the time is up.</summary>
    private Turn Best(Pos p, int side, List<Turn> turns, int maxDepth, int budgetMs)
    {
        if (turns[0].Build < 0) return turns[0];
        var order = turns.OrderBy(_ => _random.Next()).ToList();
        var best = order[0];
        var search = new Search(p, budgetMs);
        for (int depth = 1; depth <= maxDepth; depth++)
        {
            int alpha = int.MinValue + 1;
            var (bestNow, scored) = (order[0], new List<(Turn Turn, int Score)>());
            foreach (var t in order)
            {
                int v = -search.After(t, side, depth, int.MinValue + 1, alpha == int.MinValue + 1 ? int.MaxValue : -alpha);
                if (search.Stopped) break;
                scored.Add((t, v));
                if (v > alpha) { alpha = v; bestNow = t; }
            }
            if (search.Stopped) break;
            best = bestNow;
            if (Math.Abs(alpha) >= Win) break;
            order = [best, .. scored.OrderByDescending(s => s.Score).Select(s => s.Turn).Where(t => t != best)];
        }
        return best;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!CanAct(board, player)) return null;
        if (StepOf(board) == Step.Place)
        {
            // Near the middle, and next to a square already taken by the other side when there is one.
            var free = GetValidDestinations(board, -1, player);
            if (difficulty == Difficulty.Easy) return free[_random.Next(free.Count)];
            return free.OrderBy(s => Math.Max(Math.Abs(s / Size - 2), Math.Abs(s % Size - 2))).ThenBy(_ => _random.Next()).First();
        }
        player = SideOf(board, player);
        if (!IsPlain(board))
        {
            var start = HighsteadPosition.Read(board, (int)player - 1);
            var moves = start.Sensible();
            bool guess = StepOf(board) is Step.Offer or Step.Pick || difficulty == Difficulty.Easy && _random.NextDouble() < 0.4;
            // Depth counts steps and builds: a win is found by looking to the other sides' next step.
            var m = guess ? moves[_random.Next(moves.Count)]
                : TurnSearch.Best<HighsteadPosition, HighsteadMove>(start, difficulty switch { Difficulty.Easy => 1, Difficulty.Medium => 4, _ => 14 }, difficulty == Difficulty.Hard ? 900 : 400, _random);
            return (m.From + 1) * 10000 + m.To;
        }
        var p = Read(board);
        int side = player == Player.O ? 1 : 0;
        var (depth, ms) = difficulty == Difficulty.Hard ? (6, 700) : (2, 400);
        Turn turn;
        if (StepOf(board) == Step.Build)
        {
            int at = board.GetCount(BuilderCell) - 1, b = Array.IndexOf(p.Who, at);
            var builds = GetValidDestinations(board, at, board[TurnCell]).Select(s => new Turn(b, at, s)).ToList();
            if (difficulty == Difficulty.Easy && _random.NextDouble() < 0.4) turn = builds[_random.Next(builds.Count)];
            else turn = Best(p, side, builds, depth, ms);
            return (at + 1) * 10000 + turn.Build;
        }
        var turns = Turns(p, side);
        if (turns.Count == 0) return null;
        turn = difficulty == Difficulty.Easy && turns[0].Build >= 0
            ? _random.NextDouble() < 0.4 ? turns[_random.Next(turns.Count)] : Best(p, side, turns, 1, ms)
            : Best(p, side, turns, depth, ms);
        return (p.Who[turn.Builder] + 1) * 10000 + turn.To;
    }

    // ── Words ───────────────────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!CanAct(board, toMove)) return null;
        var side = SideOf(board, toMove);
        string team = board.Players == 4 ? $"You move {Colour(side)}'s builders, in turn with your partner. " : "";
        string text = StepOf(board) switch
        {
            Step.Offer => $"Lay out {Sides(board)} powers. The others choose first, and you get the one that's left.",
            Step.Pick => "Choose your power. " + string.Join(" ", OfferCells.Select(c => board.GetCount(c)).Where(n => n > 0).Select(n => $"{PowerWords[n - 1].Name}: {PowerWords[n - 1].Does}.")),
            Step.Place => board.Players == 4 ? "Place a builder on any free square." : Squares.Any(s => board[s] == side) ? "Place your second builder on any free square." : "Place your first builder on any free square.",
            Step.Move => "Step one of your builders to a neighbouring square, up at most one storey. Stepping onto a third storey wins.",
            Step.StepAgain => "Step the same builder again, or stay and build.",
            Step.BuildAgain => PowerOf(board, side) == Power.Stacker ? "Add another storey on top, or leave it." : "Build on a second square, or leave it.",
            Step.BuildFirst => "Click a builder, then the square it builds on. After that it must step without climbing.",
            Step.MoveAfter => "Now step that builder. It can't climb this turn.",
            Step.RoofAny => "Click any square next to that builder to put a roof on it.",
            _ => "Now build next to that builder: add a storey, or a roof on a third storey.",
        };
        if (StepOf(board) is Step.Move && board[ClimbedCell] is var boots and not Player.None && boots != side) text += $" You can't climb this turn: {Colour(boots)} has just climbed in heavy boots.";
        return team + text + PowersText(board, side);
    }

    private static int Sides(Board board) => board.Players == 3 ? 3 : 2;

    private static string Colour(Player side) => side switch { Player.X => "Blue", Player.O => "Red", _ => "Green" };

    /// <summary>What everyone's power is, the reader's own first.</summary>
    private static string PowersText(Board board, Player side)
    {
        if (PowerOf(board, side) is not { } mine || StepOf(board) is Step.Offer or Step.Pick) return "";
        var others = Enumerable.Range(1, Sides(board)).Select(n => (Player)n).Where(p => p != side && PowerOf(board, p) is not null)
            .Select(p => $"{Colour(p)} is {PowerName(PowerOf(board, p)!.Value)}: {PowerWords[(int)PowerOf(board, p)!.Value].Does.Replace("your ", "their ").Replace("you ", "they ")}.");
        return $" You are {PowerName(mine)}: {PowerWords[(int)mine].Does}. {string.Join(" ", others)}";
    }

    public string? DescribeResult(Board board, Func<Player, string> name) =>
        IsValidBoard(board) && board.Players == 4 && CheckResult(board).Winner() is var w and not Player.None ? $"{name(w)} and {name(w + 2)} win." : null;

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= SwitchFrom) return StepOf(after) switch { Step.BuildFirst => "will build before stepping", Step.RoofAny => "will build a roof", _ => "thinks again" };
        if (from >= SkipFrom) return StepOf(before) == Step.StepAgain ? "stays there" : "stops building";
        if (from >= PickFrom) return $"takes {PowerName((Power)(from - PickFrom))}";
        if (from >= OfferFrom) return $"lays out {PowerName((Power)(from - OfferFrom))}";
        switch (StepOf(before))
        {
            case Step.Place: return $"Builder on {SquareName(to)}";
            case Step.Move or Step.StepAgain or Step.MoveAfter:
                int up = before.GetCount(to) - before.GetCount(from);
                string met = before[to] == Player.None ? "" : PowerOf(before, SideOf(before, mover)) == Power.Trader ? ", swapping places" : ", pushing the builder there";
                bool won = after[WinnerCell] == SideOf(before, mover) && (up > 0 && before.GetCount(to) == 3 || up <= -2);
                return $"{SquareName(from)}–{SquareName(to)}{met}{(won ? up > 0 ? ", up to the third storey" : ", jumping down to win" : up > 0 ? " (up)" : up < 0 ? " (down)" : "")}";
            default: return after.GetCount(to) >= Roof ? $"roofs {SquareName(to)}" : $"builds {SquareName(to)} to {after.GetCount(to)}";
        }
    }

    // ── How the cells look ──────────────────────────────────────────

    int ICellLook.Columns(int size) => Side;
    int ICellLook.Rows(int size) => Side;
    bool ICellLook.MarksEveryChoice => true;
    string? ICellLook.SideWord(Player side) => side switch { Player.X => "Blue", Player.O => "Red", _ => null };
    (string, bool) ICellLook.TurnIcon(Player side) => ("⛑", true);

    string ICellLook.Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (!IsSquare(cell)) return "Off the hilltop";
        string building = count switch { 0 => "open ground", 1 => "one storey", >= Roof => "roofed", _ => $"{(count == 2 ? "two" : "three")} storeys" };
        return $"{SquareName(cell)}, {building}{(owner == Player.None ? "" : $", {Colour(owner)} builder")}";
    }

    (string, string) ICellLook.Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        string building = count switch { 0 => "", >= Roof => "⌂", _ => $"{count}" };
        return owner == Player.None ? (building, count >= Roof ? "look-off" : "look-tile") : ($"⛑{building}", owner switch { Player.X => "look-x", Player.O => "look-o", _ => "look-p" });
    }
}
