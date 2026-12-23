using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Timberstack, this app's own stacking-tower game (in the family of Leslie Scott's Jenga, 1983), for two.
/// The tower starts 18 levels high, three wooden blocks to a level, each level crossing the one below.
/// On your turn, pick a block below the top (and below the level under the top while the top is
/// unfinished), push it out with a steady hand, and lay it on top wherever you choose. Whoever topples
/// the tower loses.
///
/// It is a game of balance and a steady hand, with no dice:
/// <list type="bullet">
/// <item><b>Balance.</b> Everything above a level rests on where that level's blocks cross the level
/// above them. The weight of it all has to sit over that patch: a full level, or one with both edge
/// blocks, holds the whole width; an edge and the middle, or the middle alone, holds only part of it;
/// a lone edge block never holds. Where you lay your block on top moves the weight.</item>
/// <item><b>A steady hand.</b> A block comes out in three pushes, each timed against a swaying marker.
/// How far each push was from the centre, 0 (dead centre) to 9, goes in the move. Pushes outside the
/// steady zone shake the tower; a tight block (some are wedged, and every block is held harder by the
/// weight above it) has a smaller zone and a faster marker, and you feel how tight it is when you pick it.
/// The shake sways the weight above each level, more for taller stacks above, and half of it is still
/// there on the next turn. Picking another block instead jiggles the tower a little.</item>
/// </list>
///
/// The board is a 16-wide grid:
/// <list type="bullet">
/// <item>cells 0–143: the tower, level <c>L</c> (0 the bottom), place <c>p</c> (0, 1 the middle, 2) at
/// <c>3L + p</c>, holding a block whose count is its id + 1;</item>
/// <item>cells 144–155: the state (<see cref="TurnCell"/> and the rest), and <see cref="HandCell"/>, where the
/// pulled block lies on the table until it is laid on top;</item>
/// <item>cells 160–213: each block's grip, 1–100 (<see cref="IsSecret"/>, never sent to the browser).</item>
/// </list>
/// Stacking the tower (which deals the grips) is <c>from = <see cref="StackFrom"/> + a seed</c>; picking a block
/// or a place on top is a click (<c>from = -1</c>); a pull is <c>from = <see cref="PullFrom"/> + the three
/// pushes as digits</c>.
/// </summary>
public sealed class TimberstackRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.Timberstack;

    public const int Size = 16, Levels = 48, StartLevels = 18, Blocks = StartLevels * 3, TowerCells = Levels * 3;
    public const int TurnCell = 144, SelectedCell = 145, ShakeCell = 146, FallenCell = 147, LastCell = 148, MarginCell = 149,
        HandCell = 150, StackCell = 151, TightCell = 152, LastShakeCell = 153, LeanCell = 154, PicksCell = 155;
    public const int SecretStart = 160;
    public const int StackFrom = 100_000, Seeds = 20_000, PullFrom = 130_000;

    /// <summary>The shake from feeling a second (or later) block in one turn.</summary>
    public const double PickShake = 0.03;

    /// <summary>The pushes used when the steady-hand control can't run: middling.</summary>
    public const int PlainPull = 333;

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

    /// <summary>A block's grip, 0 (slides out) to 1 (wedged): for the rules, never for display.</summary>
    private static double Grip(Board board, int block) => (board.GetCount(SecretStart + block) - 1) / 99.0;

    public static bool Stacked(Board board) => board.GetCount(TurnCell) > 0;
    public static int Pulls(Board board) => Math.Max(0, board.GetCount(TurnCell) - 1);
    public static Player ToAct(Board board) => board[TurnCell];
    public static Player Toppler(Board board) => board[FallenCell];
    public static bool Fallen(Board board) => board.GetCount(FallenCell) > 0;
    public static int? Selected(Board board) => board.GetCount(SelectedCell) > 0 ? board.GetCount(SelectedCell) - 1 : null;
    public static bool Holding(Board board) => Has(board, HandCell);

    /// <summary>How much the tower is swaying, in block widths at a dozen levels up.</summary>
    public static double Shake(Board board) => board.GetCount(ShakeCell) / 1000.0;

    /// <summary>How tight the picked block is, 0 (slides out) to 1 (wedged): felt once it's picked.</summary>
    public static double Tightness(Board board) => board.GetCount(TightCell) / 1000.0;

    /// <summary>The narrowest balance margin after the last move, in block widths.</summary>
    public static double LastMargin(Board board) => board.GetCount(MarginCell) / 1000.0;

    /// <summary>The shake the last pull added (null before any pull this turn).</summary>
    public static double? LastShake(Board board) => board.GetCount(LastShakeCell) > 0 ? (board.GetCount(LastShakeCell) - 1) / 1000.0 : null;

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
        board.SetCount(MarginCell, (int)Math.Round(Balance(board, 0).Margin * 1000));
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

    // ── Balance ─────────────────────────────────────────────────────

    /// <summary>
    /// Where a block's middle sits, in block widths from the tower's centre line: even levels run along x,
    /// their three blocks side by side across z; odd levels run along z.
    /// </summary>
    public static (double X, double Z) Centre(int cell)
    {
        int off = PlaceOf(cell) - 1;
        return LevelOf(cell) % 2 == 0 ? (0, off) : (off, 0);
    }

    /// <summary>The rectangle a level's blocks cover from above (empty when x0 &gt; x1).</summary>
    private static (double X0, double X1, double Z0, double Z1) Footprint(Board board, int level)
    {
        int lo = 3, hi = -1;
        for (int p = 0; p < 3; p++) if (Has(board, Cell(level, p))) { lo = Math.Min(lo, p); hi = Math.Max(hi, p); }
        if (hi < 0) return (1, -1, 1, -1);
        double a = lo - 1.5, b = hi - 0.5;
        return level % 2 == 0 ? (-1.5, 1.5, a, b) : (a, b, -1.5, 1.5);
    }

    /// <summary>
    /// The tower's balance. For every level, the weight of everything above it must sit over the patch
    /// where it crosses the level above (the bottom level over its own blocks); the shake sways that
    /// weight by <paramref name="shake"/> × the height above, in twelves of levels (up to 1.6). Returns
    /// the narrowest margin, in block widths (below 0 the tower falls), the level it's at (−1 the table),
    /// and the side it's leaning to (0 +x, 1 −x, 2 +z, 3 −z).
    /// </summary>
    public static (double Margin, int Level, int Direction) Balance(Board board, double shake)
    {
        int top = Top(board);
        double best = 10;
        int level = -1, dir = 0;
        double sx = 0, sz = 0;
        int n = 0;
        for (int l = top; l >= -1; l--)
        {
            if (n > 0)
            {
                var (x0, x1, z0, z1) = Footprint(board, l + 1);
                if (x0 > x1) return (-1, l + 1, 0);
                if (l >= 0)
                {
                    var f = Footprint(board, l);
                    if (f.X0 > f.X1) return (-1, l, 0);
                    (x0, x1, z0, z1) = (Math.Max(x0, f.X0), Math.Min(x1, f.X1), Math.Max(z0, f.Z0), Math.Min(z1, f.Z1));
                }
                double cx = sx / n, cz = sz / n;
                double sway = shake * (top - l) / 6.0;
                Span(x1 - cx - sway, 0);
                Span(cx - x0 - sway, 1);
                Span(z1 - cz - sway, 2);
                Span(cz - z0 - sway, 3);

                void Span(double m, int d)
                {
                    if (m < best) { best = m; level = l; dir = d; }
                }
            }
            if (l < 0) break;
            for (int p = 0; p < 3; p++)
                if (Has(board, Cell(l, p))) { var c = Centre(Cell(l, p)); sx += c.X; sz += c.Z; n++; }
        }
        return (best, level, dir);
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        if (Fallen(board)) return Toppler(board) == Player.X ? GameResult.OWins : GameResult.XWins;
        if (Stacked(board) && (Holding(board) ? PlacesOnTop(board).Count == 0 : Pullable(board).Count == 0)) return GameResult.Draw;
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

    /// <summary>Where the block in hand may go: a free place on the top level, or on a new level once the top is full.</summary>
    public static List<int> PlacesOnTop(Board board)
    {
        int top = Top(board);
        int level = InLevel(board, top) == 3 ? top + 1 : top;
        if (level >= Levels) return [];
        return Enumerable.Range(0, 3).Select(p => Cell(level, p)).Where(c => !Has(board, c)).ToList();
    }

    public static bool IsStack(int from) => from >= StackFrom && from < StackFrom + Seeds;
    public static bool IsPull(int from) => from >= PullFrom && from < PullFrom + 1000;

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!CanAct(board, player)) return [];
        if (!Stacked(board)) return from == -1 || IsStack(from) ? [StackCell] : [];
        if (Holding(board)) return from == -1 ? PlacesOnTop(board) : [];
        if (IsPull(from)) return Selected(board) is int s ? [s] : [];
        return from == -1 ? Pullable(board) : [];
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That isn't a move open now.");
        if (IsStack(from)) { Stack(board, from - StackFrom); return; }
        if (IsPull(from)) { Pull(board, to, player, from - PullFrom); return; }
        if (Holding(board)) { Place(board, to, player); return; }
        Pick(board, to);
    }

    /// <summary>
    /// How hard the block in <paramref name="cell"/> is held: its own grip, and the weight above it. In a
    /// full level the middle block is pinched hardest; once a level has lost a block, the rest carry more.
    /// </summary>
    public static double TightnessOf(Board board, int cell) => Math.Clamp(0.55 * Grip(board, BlockAt(board, cell)) + Pinch(board, cell), 0, 1);

    /// <summary>The part of a block's tightness that anyone can see coming: the weight on it.</summary>
    public static double Pinch(Board board, int cell)
    {
        double load = Math.Clamp((Top(board) - LevelOf(cell)) / 24.0, 0, 1);
        bool full = InLevel(board, LevelOf(cell)) == 3;
        double share = full ? (PlaceOf(cell) == 1 ? 1.0 : 0.55) : 1.25;
        return 0.45 * load * share + (full && PlaceOf(cell) == 1 ? 0.1 : 0);
    }

    private static void Pick(Board board, int cell)
    {
        if (Selected(board) is int old && old == cell) return;
        int picks = board.GetCount(PicksCell);
        if (picks > 0) board.SetCount(ShakeCell, board.GetCount(ShakeCell) + (int)Math.Round(PickShake * 1000));
        board.SetCount(PicksCell, picks + 1);
        board.SetCount(SelectedCell, cell + 1);
        board.SetCount(TightCell, (int)Math.Round(TightnessOf(board, cell) * 1000));
    }

    /// <summary>The half-width of the steady zone, as a share of the marker's swing, for a block this tight.</summary>
    public static double Zone(double tightness) => 0.4 - 0.25 * tightness;

    /// <summary>How fast the marker swings, in radians a second, for a block this tight.</summary>
    public static double Swing(double tightness) => 2.0 + 2.0 * tightness;

    /// <summary>The three pushes of a pull code, each 0 (dead centre) to 9 (the end of the swing).</summary>
    public static int[] Pushes(int code) => [code / 100 % 10, code / 10 % 10, code % 10];

    /// <summary>Whether a push landed in the steady zone.</summary>
    public static bool InZone(int push, double tightness) => (push + 0.5) / 10 <= Zone(tightness);

    /// <summary>
    /// How much a pull shakes the tower: a little for every push off centre (more the further off), much
    /// more for each push outside the steady zone, and more for a tight block.
    /// </summary>
    public static double ShakeOf(int code, double tightness)
    {
        double zone = Zone(tightness), total = 0;
        foreach (int d in Pushes(code))
        {
            double a = (d + 0.5) / 10.0;
            total += 0.6 * a * a + 0.8 * Math.Max(0, a - zone);
        }
        double raw = 0.3 * total * (0.6 + 0.8 * tightness);
        // However wild the pushes, one pull only shakes the tower so far.
        return raw / (1 + raw / 1.2);
    }

    private static void Pull(Board board, int cell, Player player, int code)
    {
        double added = ShakeOf(code, Tightness(board));
        double shake = Shake(board) + added;
        int count = board.GetCount(cell);
        board.UndoMove(cell);
        board.MakeMove(HandCell, player, PieceType.Pawn);
        board.SetCount(HandCell, count);
        board.SetCount(SelectedCell, 0);
        board.SetCount(ShakeCell, (int)Math.Round(shake * 1000));
        board.SetCount(LastShakeCell, (int)Math.Round(added * 1000) + 1);
        board.SetCount(LastCell, (cell + 1) * 1000 + HandCell + 1);
        Settle(board, player, shake);
    }

    private static void Place(Board board, int cell, Player player)
    {
        int count = board.GetCount(HandCell);
        board.UndoMove(HandCell);
        board.MakeMove(cell, Player.None, PieceType.Pawn);
        board.SetCount(cell, count);
        board.SetCount(LastCell, (HandCell + 1) * 1000 + cell + 1);
        double shake = Shake(board);
        if (Settle(board, player, shake)) return;
        // The turn is over: the tower settles to half its sway.
        board.SetCount(ShakeCell, board.GetCount(ShakeCell) / 2);
        board.SetCount(TightCell, 0);
        board.SetCount(PicksCell, 0);
        board.SetCount(LastShakeCell, 0);
        board.SetCount(TurnCell, board.GetCount(TurnCell) + 1);
        board.MakeMove(TurnCell, player.Next(), PieceType.Mark);
    }

    /// <summary>Checks the balance; if the tower falls, the mover loses. Returns whether it fell.</summary>
    private static bool Settle(Board board, Player player, double shake)
    {
        var (margin, _, dir) = Balance(board, shake);
        board.SetCount(MarginCell, (int)Math.Round(Math.Max(0, margin) * 1000));
        board.SetCount(LeanCell, dir + 1);
        if (margin >= 0) return false;
        board.MakeMove(FallenCell, player, PieceType.Mark);
        board.SetCount(FallenCell, 1);
        return true;
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => 0;
    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Actions ─────────────────────────────────────────────────────

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!CanAct(board, player)) return [];
        if (!Stacked(board)) return [new GameAction("🪵 Stack the tower", StackFrom + _random.Next(Seeds), StackCell, Primary: true, Cell: StackCell)];
        // The pushes are added to From by the steady-hand control (PlainPull where it can't run).
        if (!Holding(board) && Selected(board) is int sel)
            return [new GameAction("✋ Push it out", PullFrom, sel, Primary: true, Cell: sel, Steady: Tightness(board))];
        return [];
    }

    // ── Computer play ───────────────────────────────────────────────

    public static int Encode(int from, int to) => (from + 1) * 10000 + to;

    /// <summary>How unsteady each level's hand is: the spread of its pushes about the centre.</summary>
    public static double HandSpread(Difficulty difficulty) => difficulty switch { Difficulty.Easy => 0.34, Difficulty.Medium => 0.25, _ => 0.16 };

    private int AiPush(Difficulty difficulty, double tightness)
    {
        // A tight block's faster marker is harder for anyone to catch.
        double gauss = Math.Sqrt(-2 * Math.Log(1 - _random.NextDouble())) * Math.Cos(2 * Math.PI * _random.NextDouble());
        double a = Math.Abs(gauss) * HandSpread(difficulty) * (1 + 0.6 * tightness);
        return Math.Clamp((int)(a * 10), 0, 9);
    }

    /// <summary>
    /// The computer pulls the block least likely to bring the tower down with its own hand: it knows how
    /// much shake the tower can take after each pull, and how steady its hand is on a block as tight as it
    /// guesses that one to be. If the block it picks feels tighter than it hoped, it may try another. It
    /// lays its block where the tower stays steadiest; Hard, once that's safe, leaves the next player as
    /// little room as it can. Easy reads the tower roughly and has the shakiest hand; Hard the steadiest.
    /// </summary>
    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!CanAct(board, player)) return null;
        if (!Stacked(board)) return Encode(StackFrom + _random.Next(Seeds), StackCell);
        double shake = Shake(board);

        if (Holding(board))
        {
            var places = PlacesOnTop(board);
            var scored = places.Select(c => (Cell: c, Margin: Balance(Placed(board, c), shake).Margin)).ToList();
            if (difficulty == Difficulty.Easy) return Encode(-1, scored[_random.Next(scored.Count)].Cell);
            if (difficulty == Difficulty.Medium) return Encode(-1, scored.MaxBy(s => s.Margin).Cell);
            // Hard: safe first; then the riskier the next player's best pull, the better.
            double next = shake / 2;
            return Encode(-1, scored.MaxBy(s => s.Margin < 0.1 ? s.Margin - 10 : BestRisk(Placed(board, s.Cell), next, Difficulty.Medium) + 0.05 * Math.Min(s.Margin, 1)).Cell);
        }

        var ranked = Ranked(board, shake, difficulty);
        if (Selected(board) is int s)
        {
            double t = Tightness(board);
            // Felt it: if another block now looks clearly safer, try that instead (which jiggles the tower a little).
            if (difficulty != Difficulty.Easy && board.GetCount(PicksCell) < 3)
            {
                double here = FallChance(board, s, t, difficulty, shake);
                var other = ranked.FirstOrDefault(o => o.Cell != s);
                if (ranked.Count > 1 && FallChance(board, other.Cell, Guess(board, other.Cell), difficulty, shake + PickShake) < here - 0.03)
                    return Encode(-1, other.Cell);
            }
            int code = AiPush(difficulty, t) * 100 + AiPush(difficulty, t) * 10 + AiPush(difficulty, t);
            return Encode(PullFrom + code, s);
        }
        int pick = difficulty switch
        {
            Difficulty.Easy => ranked[_random.Next(Math.Min(ranked.Count, 8))].Cell,
            Difficulty.Medium => ranked[_random.Next(Math.Min(ranked.Count, 3))].Cell,
            _ => ranked[0].Cell,
        };
        return Encode(-1, pick);
    }

    /// <summary>What a player can guess of a block's tightness before feeling it: an average grip, and the weight on it.</summary>
    private static double Guess(Board board, int cell) => Math.Clamp(0.55 * 0.5 + Pinch(board, cell), 0, 1);

    private static Board Placed(Board board, int cell)
    {
        var trial = board.Clone();
        int count = trial.GetCount(HandCell);
        trial.UndoMove(HandCell);
        trial.MakeMove(cell, Player.None, PieceType.Pawn);
        trial.SetCount(cell, count);
        return trial;
    }

    /// <summary>How much more shake the tower can take, on top of <paramref name="shake"/>, before it falls.</summary>
    public static double Tolerance(Board board, double shake)
    {
        if (Balance(board, shake).Margin < 0) return 0;
        double lo = 0, hi = 4;
        if (Balance(board, shake + hi).Margin >= 0) return hi;
        for (int i = 0; i < 14; i++)
        {
            double mid = (lo + hi) / 2;
            if (Balance(board, shake + mid).Margin >= 0) lo = mid; else hi = mid;
        }
        return lo;
    }

    /// <summary>The chance that this level's hand topples the tower pulling the block in <paramref name="cell"/>, as tight as given.</summary>
    private static double FallChance(Board board, int cell, double tightness, Difficulty difficulty, double shake)
    {
        var trial = board.Clone();
        trial.UndoMove(cell);
        double tol = Tolerance(trial, shake);
        if (tol <= 0) return 1;
        var samples = ShakeSamples(difficulty, tightness);
        int i = Array.BinarySearch(samples, tol);
        if (i < 0) i = ~i;
        return (samples.Length - i) / (double)samples.Length;
    }

    private static readonly double[][][] ShakeTables = new double[3][][];

    /// <summary>The shakes a hand of this level makes on a block this tight, sorted: 400 samples, the same every run.</summary>
    private static double[] ShakeSamples(Difficulty difficulty, double tightness)
    {
        int d = difficulty switch { Difficulty.Easy => 0, Difficulty.Medium => 1, _ => 2 };
        var table = ShakeTables[d];
        if (table is null)
        {
            table = new double[11][];
            var rng = new Random(1983 + d);
            var hand = new TimberstackRules(rng);
            for (int b = 0; b <= 10; b++)
            {
                double t = b / 10.0;
                var list = new double[400];
                for (int k = 0; k < list.Length; k++)
                    list[k] = ShakeOf(hand.AiPush(difficulty, t) * 100 + hand.AiPush(difficulty, t) * 10 + hand.AiPush(difficulty, t), t);
                Array.Sort(list);
                table[b] = list;
            }
            ShakeTables[d] = table;
        }
        return table[(int)Math.Round(Math.Clamp(tightness, 0, 1) * 10)];
    }

    /// <summary>The blocks to pull, safest first, by the chance of a fall as this level judges it (Easy misjudges).</summary>
    private List<(int Cell, double Risk)> Ranked(Board board, double shake, Difficulty difficulty) =>
        Pullable(board)
            .Select(c => (Cell: c, Risk: FallChance(board, c, Guess(board, c), difficulty, shake) + (difficulty == Difficulty.Easy ? _random.NextDouble() * 0.15 : _random.NextDouble() * 0.002)))
            .OrderBy(o => o.Risk)
            .ToList();

    /// <summary>The lowest chance of a fall the next player's pull could have, for a hand of the given level.</summary>
    private static double BestRisk(Board board, double shake, Difficulty difficulty)
    {
        double best = 1;
        foreach (int c in Pullable(board)) best = Math.Min(best, FallChance(board, c, Guess(board, c), difficulty, shake));
        return best;
    }

    // ── Words ───────────────────────────────────────────────────────

    public static string PlaceName(int cell) => PlaceOf(cell) switch { 1 => "middle", 0 => "left", _ => "right" };
    public static string Where(int cell) => $"the {PlaceName(cell)} block of level {LevelOf(cell) + 1}";

    /// <summary>How a block feels: 1 loose, 2 snug, 3 tight, 4 wedged.</summary>
    public static int FeelClass(double tightness) => tightness switch { < 0.3 => 1, < 0.5 => 2, < 0.7 => 3, _ => 4 };
    public static string Feel(double tightness) => FeelClass(tightness) switch { 1 => "loose", 2 => "snug", 3 => "tight", _ => "wedged" };

    public static string HandWord(double added) => added switch { < 0.06 => "a steady hand", < 0.2 => "a slight shake", < 0.45 => "a shaky hand", _ => "a very shaky hand" };

    /// <summary>How steady the tower looks: how much more shake it could take before it fell.</summary>
    public static string Steadiness(Board board) => Tolerance(board, Shake(board)) switch
    {
        > 0.4 => "steady",
        > 0.22 => "a little wobbly",
        > 0.1 => "wobbly",
        _ => "teetering",
    };

    public string? DescribePhase(Board board, Player toMove) => DescribePhase(board, toMove, p => p == Player.X ? "First player" : "Second player");

    public string? DescribePhase(Board board, Player toMove, Func<Player, string> name)
    {
        if (!IsValidBoard(board) || CheckResult(board) != GameResult.InProgress) return null;
        if (!Stacked(board)) return "Stack the tower to start: 18 levels of three blocks.";
        string tower = $"The tower is {Steadiness(board)}.";
        if (Holding(board)) return $"Lay the block on top: click where it goes. Where the weight sits matters. {tower}";
        if (Selected(board) is int s)
            return $"{Cap(Where(s))} feels {Feel(Tightness(board))}. Click it again to push it out, or pick another (that jiggles the tower a little). {tower}";
        return $"Pick a block to pull from below the top. {tower}";
    }

    public string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (Fallen(board)) return $"{name(Toppler(board))} toppled the tower on pull {Pulls(board) + 1}.";
        if (CheckResult(board) == GameResult.Draw) return "No block left that can be moved: a draw.";
        return null;
    }

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (IsStack(from)) return "Stacked the tower";
        if (IsPull(from))
        {
            string hand = HandWord(LastShake(after) ?? 0);
            return Fallen(after) ? $"Pulled {Where(to)} with {hand}: the tower fell" : $"Pulled {Where(to)} with {hand}";
        }
        if (from == -1 && Holding(before)) return Fallen(after) ? $"Laid it on top, {PlaceName(to)}: the tower fell" : $"Laid it on top, {PlaceName(to)}";
        if (from == -1) return $"Felt {Where(to)}: {Feel(Tightness(after))}";
        return null;
    }

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
