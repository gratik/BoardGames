using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Timberstack, this app's own stacking-tower game (in the family of Leslie Scott's Jenga, 1983), for two.
/// The tower starts 18 levels high, three wooden blocks to a level, each level crossing the one below.
/// On your turn, pull one block out from any level below the top (and below the level under the top
/// while the top is unfinished) and lay it on top. Whoever topples the tower loses.
///
/// Every block has a hidden grip: some slide out, some are wedged tight. Nudge a block first to feel how
/// tight it is, but each nudge makes the tower sway a little more this turn. A pull's chance of toppling
/// the tower depends on that grip, the weight above, the level's other blocks and the holes already in
/// the tower. Taking the last support from one side of a level (leaving one edge block) always topples it.
///
/// The board is a 16-wide grid:
/// <list type="bullet">
/// <item>cells 0–143: the tower, level <c>L</c> (0 the bottom), place <c>p</c> (0, 1 the middle, 2) at
/// <c>3L + p</c>, holding a block whose count is its id + 1, plus 1000 × what a nudge found
/// (1 loose, 2 snug, 3 tight);</item>
/// <item>cells 144–151: the state (<see cref="TurnCell"/> and the rest);</item>
/// <item>cells 160–213: each block's grip, 1–100 (<see cref="IsSecret"/>, never sent to the browser).</item>
/// </list>
/// Stacking the tower (which deals the grips) is <c>from = <see cref="StackFrom"/> + a seed</c>; a nudge is
/// <see cref="NudgeFrom"/>; a pull is <c>from = <see cref="PullFrom"/> + a seed</c> for the wobble, chosen in
/// <see cref="GetActions"/> so replays and online games agree.
/// </summary>
public sealed class TimberstackRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.Timberstack;

    public const int Size = 16, Levels = 48, StartLevels = 18, Blocks = StartLevels * 3, TowerCells = Levels * 3;
    public const int TurnCell = 144, SelectedCell = 145, WobbleCell = 146, FallenCell = 147, LastCell = 148, RiskCell = 149, NudgesCell = 150, StackCell = 151;
    public const int SecretStart = 160;
    public const int StackFrom = 100_000, PullFrom = 120_000, Seeds = 80_000, NudgeFrom = 99_000;
    public const int MaxNudges = 4;
    public const double NudgeWobble = 0.002;

    private readonly Random _random;

    public TimberstackRules() : this(new Random()) { }
    public TimberstackRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    // ── Cells ───────────────────────────────────────────────────────

    public static int Cell(int level, int place) => level * 3 + place;
    public static int LevelOf(int cell) => cell / 3;
    public static int PlaceOf(int cell) => cell % 3;
    public static bool IsTower(int cell) => cell >= 0 && cell < TowerCells;
    public static bool IsSecret(int index) => index >= SecretStart && index < SecretStart + Blocks;
    public static bool Has(Board board, int cell) => board.GetPiece(cell) != PieceType.None;
    public static int BlockAt(Board board, int cell) => board.GetCount(cell) % 1000 - 1;

    /// <summary>What a nudge found about the block in a cell: 0 not nudged, 1 loose, 2 snug, 3 tight.</summary>
    public static int Known(Board board, int cell) => board.GetCount(cell) / 1000;

    /// <summary>A block's grip, 0 (slides out) to 1 (wedged): for the rules, never for display.</summary>
    private static double Grip(Board board, int block) => (board.GetCount(SecretStart + block) - 1) / 99.0;

    public static int GripClass(double grip) => grip < 0.34 ? 1 : grip < 0.67 ? 2 : 3;

    public static bool Stacked(Board board) => board.GetCount(TurnCell) > 0;
    public static int Pulls(Board board) => Math.Max(0, board.GetCount(TurnCell) - 1);
    public static Player ToAct(Board board) => board[TurnCell];
    public static Player Toppler(Board board) => board[FallenCell];
    public static bool Fallen(Board board) => board.GetCount(FallenCell) > 0;
    public static int? Selected(Board board) => board.GetCount(SelectedCell) > 0 ? board.GetCount(SelectedCell) - 1 : null;
    public static double Wobble(Board board) => board.GetCount(WobbleCell) / 1000.0;

    /// <summary>How many blocks a level holds.</summary>
    public static int InLevel(Board board, int level) =>
        (Has(board, Cell(level, 0)) ? 1 : 0) + (Has(board, Cell(level, 1)) ? 1 : 0) + (Has(board, Cell(level, 2)) ? 1 : 0);

    /// <summary>The highest level with a block in it.</summary>
    public static int Top(Board board)
    {
        for (int l = Levels - 1; l >= 0; l--) if (InLevel(board, l) > 0) return l;
        return -1;
    }

    // ── Setting up ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        for (int b = 0; b < Blocks; b++)
        {
            board.MakeMove(b, Player.None, PieceType.Pawn);
            board.SetCount(b, b + 1);
        }
        board.MakeMove(TurnCell, Player.X, PieceType.Mark);
    }

    private static void Stack(Board board, int seed)
    {
        var rng = new Random(seed);
        for (int b = 0; b < Blocks; b++)
        {
            // Most blocks are middling; a few slide right out and a few are wedged.
            double g = (rng.NextDouble() + rng.NextDouble() + rng.NextDouble()) / 3;
            g = Math.Clamp((g - 0.5) * 1.6 + 0.5, 0, 1);
            board.SetCount(SecretStart + b, 1 + (int)Math.Round(g * 99));
        }
        board.SetCount(TurnCell, 1);
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        if (Fallen(board)) return Toppler(board) == Player.X ? GameResult.OWins : GameResult.XWins;
        if (Stacked(board) && Pullable(board).Count == 0) return GameResult.Draw;
        return GameResult.InProgress;
    }

    private bool CanAct(Board board, Player p) =>
        IsValidBoard(board) && p is Player.X or Player.O && ToAct(board) == p && CheckResult(board) == GameResult.InProgress;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => CanAct(board, player) ? [-1] : [];

    /// <summary>The blocks that may be pulled now: below the top level, and below the level under it while the top is unfinished.</summary>
    public static List<int> Pullable(Board board)
    {
        int top = Top(board);
        int below = InLevel(board, top) == 3 ? top : top - 1;
        var list = new List<int>();
        for (int l = 0; l < below; l++)
            for (int p = 0; p < 3; p++)
                if (Has(board, Cell(l, p))) list.Add(Cell(l, p));
        return list;
    }

    public static bool IsStack(int from) => from >= StackFrom && from < StackFrom + Seeds / 4;
    public static bool IsPull(int from) => from >= PullFrom && from < PullFrom + Seeds;

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!CanAct(board, player)) return [];
        if (!Stacked(board)) return from == -1 || IsStack(from) ? [StackCell] : [];
        var sel = Selected(board);
        if (from == NudgeFrom) return sel is int s && Known(board, s) == 0 && board.GetCount(NudgesCell) < MaxNudges ? [s] : [];
        if (IsPull(from)) return sel is int t ? [t] : [];
        if (from != -1) return [];
        return Pullable(board);
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That isn't a move open now.");
        if (IsStack(from)) { Stack(board, from - StackFrom); return; }
        if (from == NudgeFrom) { Nudge(board, to); return; }
        if (IsPull(from)) { Pull(board, to, player, (from - PullFrom) / (double)Seeds); return; }
        board.SetCount(SelectedCell, to + 1);
    }

    private static void Nudge(Board board, int cell)
    {
        int block = BlockAt(board, cell);
        board.SetCount(cell, block + 1 + 1000 * GripClass(Grip(board, block)));
        board.SetCount(WobbleCell, board.GetCount(WobbleCell) + (int)Math.Round(NudgeWobble * 1000));
        board.SetCount(NudgesCell, board.GetCount(NudgesCell) + 1);
    }

    /// <summary>Where a pulled block goes: the next place on top, the middle first, then the sides.</summary>
    public static int PlaceOnTop(Board board, int pulled)
    {
        int top = Top(board);
        int level = InLevel(board, top) == 3 ? top + 1 : top;
        foreach (int p in new[] { 1, 0, 2 })
            if (Cell(level, p) != pulled && !Has(board, Cell(level, p))) return Cell(level, p);
        throw new InvalidOperationException("No room on top.");
    }

    private static void Pull(Board board, int cell, Player player, double roll)
    {
        double risk = Risk(board, cell, Grip(board, BlockAt(board, cell)), Wobble(board));
        int dest = PlaceOnTop(board, cell);
        int count = board.GetCount(cell);
        board.UndoMove(cell);
        board.MakeMove(dest, Player.None, PieceType.Pawn);
        board.SetCount(dest, count);
        board.SetCount(LastCell, (cell + 1) * 1000 + dest + 1);
        board.SetCount(RiskCell, (int)Math.Round(risk * 1000));
        board.SetCount(TurnCell, board.GetCount(TurnCell) + 1);
        board.SetCount(SelectedCell, 0);
        board.SetCount(WobbleCell, 0);
        board.SetCount(NudgesCell, 0);
        if (roll < risk)
        {
            board.MakeMove(FallenCell, player, PieceType.Mark);
            board.SetCount(FallenCell, 1);
            return;
        }
        board.MakeMove(TurnCell, player.Next(), PieceType.Mark);
    }

    // ── The chance of toppling ──────────────────────────────────────

    /// <summary>
    /// The chance that pulling the block in <paramref name="cell"/> (with the given grip, 0–1) and laying it
    /// on top brings the tower down. Leaving a level with nothing in it, or only one edge block, always does.
    /// </summary>
    public static double Risk(Board board, int cell, double grip, double wobble)
    {
        int level = LevelOf(cell), place = PlaceOf(cell), top = Top(board);
        int n = InLevel(board, level);
        bool middleLeft = place != 1 && Has(board, Cell(level, 1));
        if (n == 1) return 1;
        if (n == 2 && !middleLeft) return 1; // only one edge block would be left
        int above = top - level;
        double load = 0.4 + above / 15.0;
        double blockFactor = n == 3 ? (place == 1 ? 0.5 : 1.0) : 2.2;
        double pBlock = (0.001 + 0.16 * grip * grip * grip) * load * blockFactor;
        double weak = 0;
        for (int l = 0; l < top; l++)
        {
            int k = InLevel(board, l) - (l == level ? 1 : 0);
            bool mid = l == level && place == 1 ? false : Has(board, Cell(l, 1));
            weak += LevelWeakness(k, mid) * (0.4 + (top - l) / 20.0);
        }
        double height = 0.0006 * Math.Max(0, top - (StartLevels - 1));
        return Math.Min(0.97, 0.003 + pBlock + weak + wobble + height);
    }

    /// <summary>How much a level with <paramref name="blocks"/> left weakens the tower: two edges hold it well, an edge and the middle less so, the middle alone barely.</summary>
    private static double LevelWeakness(int blocks, bool middle) => blocks == 3 ? 0 : blocks == 2 ? (middle ? 0.005 : 0.0008) : 0.015;

    /// <summary>The chance as a player sees it: a nudged block's grip by its class, others as average.</summary>
    public static double EstimatedRisk(Board board, int cell, double wobble)
    {
        return Known(board, cell) switch
        {
            1 => Risk(board, cell, 0.2, wobble),
            2 => Risk(board, cell, 0.5, wobble),
            3 => Risk(board, cell, 0.82, wobble),
            // Not nudged: the average over the spread of grips.
            _ => (Risk(board, cell, 0.15, wobble) + Risk(board, cell, 0.4, wobble) + Risk(board, cell, 0.6, wobble) + Risk(board, cell, 0.85, wobble)) / 4,
        };
    }

    /// <summary>How shaky the tower looks: the holes in it and its height, as a share of the worst.</summary>
    public static double Shakiness(Board board)
    {
        int top = Top(board);
        double weak = 0;
        for (int l = 0; l < top; l++)
        {
            int k = InLevel(board, l);
            weak += LevelWeakness(k, Has(board, Cell(l, 1))) * (0.4 + (top - l) / 20.0);
        }
        return weak;
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => 0;
    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Actions ─────────────────────────────────────────────────────

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!CanAct(board, player)) return [];
        if (!Stacked(board)) return [new GameAction("🪵 Stack the tower", StackFrom + _random.Next(Seeds / 4), StackCell, Primary: true, Cell: StackCell)];
        if (Selected(board) is not int sel) return [];
        var list = new List<GameAction>();
        if (Known(board, sel) == 0 && board.GetCount(NudgesCell) < MaxNudges)
            list.Add(new GameAction("👆 Nudge it", NudgeFrom, sel, Cell: sel));
        list.Add(new GameAction("✋ Pull it out", PullFrom + _random.Next(Seeds), sel, Primary: true, Cell: sel));
        return list;
    }

    // ── Computer play ───────────────────────────────────────────────

    public static int Encode(int from, int to) => (from + 1) * 10000 + to;

    /// <summary>
    /// Easy pulls any block that doesn't bring the tower down outright. Medium picks the pull that looks
    /// safest from what it knows, nudging the most promising block now and then. Hard nudges its few best
    /// candidates before choosing, and among safe pulls prefers one that leaves the tower worse for the
    /// next player.
    /// </summary>
    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!CanAct(board, player)) return null;
        if (!Stacked(board)) return Encode(StackFrom + _random.Next(Seeds / 4), StackCell);
        double wobble = Wobble(board);
        var options = Pullable(board);
        var viable = options.Where(c => EstimatedRisk(board, c, wobble) < 0.97).ToList();
        if (viable.Count == 0) viable = options;

        int pick;
        int? sel = Selected(board);
        int nudges = board.GetCount(NudgesCell);
        if (difficulty == Difficulty.Easy)
        {
            pick = sel is int s0 && viable.Contains(s0) ? s0 : viable[_random.Next(viable.Count)];
            if (sel != pick) return Encode(-1, pick);
            return Encode(PullFrom + _random.Next(Seeds), pick);
        }

        // Rank by the risk as known now (an unknown block counts as the average over grips).
        var ranked = viable.OrderBy(c => EstimatedRisk(board, c, wobble)).ToList();
        if (difficulty == Difficulty.Hard && nudges < MaxNudges)
        {
            // Nudge a promising unknown block when what it could show is worth more than the sway it adds.
            double bestKnown = ranked.Where(c => Known(board, c) != 0).Select(c => EstimatedRisk(board, c, wobble)).DefaultIfEmpty(1).Min();
            foreach (int c in ranked.Take(6))
            {
                if (Known(board, c) != 0) continue;
                double loose = Risk(board, c, 0.2, wobble + NudgeWobble), tight = Risk(board, c, 0.82, wobble + NudgeWobble);
                if (tight - loose > 4 * NudgeWobble && loose < bestKnown - NudgeWobble)
                {
                    if (sel != c) return Encode(-1, c);
                    return Encode(NudgeFrom, c);
                }
            }
        }
        double best = EstimatedRisk(board, ranked[0], wobble);
        // Medium judges less finely: anything close to its best guess will do.
        double slack = difficulty == Difficulty.Hard ? 0.002 : 0.012;
        var safest = ranked.Where(c => EstimatedRisk(board, c, wobble) <= best + slack).ToList();
        if (difficulty == Difficulty.Hard)
        {
            // Look one pull ahead: the chance it falls now, against the chance the next pull brings it down.
            pick = ranked.Take(10).MinBy(c => { double r = EstimatedRisk(board, c, wobble); return r - (1 - r) * LoseChance(Pulled(board, c), 2); })!;
        }
        else
            pick = safest[_random.Next(safest.Count)];
        if (sel != pick) return Encode(-1, pick);
        return Encode(PullFrom + _random.Next(Seeds), pick);
    }

    /// <summary>The tower after the block in <paramref name="cell"/> is pulled and laid on top, if it stands.</summary>
    private static Board Pulled(Board board, int cell)
    {
        var trial = board.Clone();
        int dest = PlaceOnTop(trial, cell);
        int count = trial.GetCount(cell);
        trial.UndoMove(cell);
        trial.MakeMove(dest, Player.None, PieceType.Pawn);
        trial.SetCount(dest, count);
        return trial;
    }

    /// <summary>
    /// Roughly how much likelier the player to pull next is to topple the tower than the other player,
    /// over the next few pulls: each pull's risk now, less the trouble it leaves the other player in.
    /// Past the last pull looked at, the safest pull's risk stands in.
    /// </summary>
    private static double LoseChance(Board board, int depth)
    {
        var options = Pullable(board);
        if (options.Count == 0) return 0;
        var ranked = options.Select(c => (Cell: c, Risk: EstimatedRisk(board, c, 0))).OrderBy(o => o.Risk).Take(depth > 1 ? 6 : 4).ToList();
        if (depth == 0) return ranked[0].Risk;
        double best = 1;
        foreach (var (c, r) in ranked)
        {
            if (r >= 0.97) { best = Math.Min(best, r); continue; }
            double lose = r - (1 - r) * LoseChance(Pulled(board, c), depth - 1);
            best = Math.Min(best, lose);
        }
        return best;
    }

    // ── Words ───────────────────────────────────────────────────────

    public static string PlaceName(int cell) => PlaceOf(cell) switch { 1 => "middle", 0 => "left", _ => "right" };
    public static string Where(int cell) => $"the {PlaceName(cell)} block of level {LevelOf(cell) + 1}";
    public static string KnownName(int k) => k switch { 1 => "loose", 2 => "snug", 3 => "tight", _ => "not nudged" };

    public static string Steadiness(Board board) => Shakiness(board) switch
    {
        < 0.01 => "steady",
        < 0.04 => "a little shaky",
        < 0.09 => "shaky",
        _ => "teetering",
    };

    public string? DescribePhase(Board board, Player toMove) => DescribePhase(board, toMove, p => p == Player.X ? "First player" : "Second player");

    public string? DescribePhase(Board board, Player toMove, Func<Player, string> name)
    {
        if (!IsValidBoard(board) || CheckResult(board) != GameResult.InProgress) return null;
        if (!Stacked(board)) return "Stack the tower to start: 18 levels of three blocks.";
        string tower = $"The tower is {Steadiness(board)}.";
        if (Selected(board) is int s)
        {
            int k = Known(board, s);
            string feel = k == 0 ? "Nudge it to feel how tight it is, or pull it out." : $"It feels {KnownName(k)}. Pull it out, or pick another block.";
            return $"{Cap(Where(s))}. {feel} {tower}";
        }
        return $"Pick a block to pull from below the top. {tower}";
    }

    public string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (Fallen(board)) return $"{name(Toppler(board))} toppled the tower on pull {Pulls(board)}.";
        if (CheckResult(board) == GameResult.Draw) return "No block left that can be pulled: a draw.";
        return null;
    }

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (IsStack(from)) return "Stacked the tower";
        if (from == NudgeFrom) return $"Nudged {Where(to)}: {KnownName(Known(after, to))}";
        if (IsPull(from))
        {
            string chance = $"{after.GetCount(RiskCell) / 10.0:0.#}% chance";
            return Fallen(after) ? $"Pulled {Where(to)}: the tower fell ({chance})" : $"Pulled {Where(to)} ({chance})";
        }
        if (from == -1) return $"Picked {Where(to)}";
        return null;
    }

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
