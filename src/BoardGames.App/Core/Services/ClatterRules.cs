using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Clatter: a glass tube of marbles held up by a lattice of sticks, for 2 to 4, in the manner of KerPlunk. Pull a
/// stick, and if nothing falls you may pull one more. Every marble that comes out at the bottom lands in your tray,
/// and the fewest wins. (With one stick a turn, whoever got the last ones lost whatever anyone did.)
/// <para>
/// Nothing is left to chance once the tube is filled. The tube is five marbles across (a square without its
/// corners) and ten high. A marble rests on a stick or on another marble. With neither under it, it falls; on
/// another marble it rolls off to a side that is open below. Layers of sticks cross each other by turns, and a
/// stick holds up everything along its line, so what a pull lets go can be worked out by looking.
/// </para>
/// <para>
/// 25×25 grid. Rows 0 to 9: the tube, the top level first, a column for each upright line, the count being which
/// marble it is. Rows 10 and 11: the sticks, five to a layer from the bottom one up. Row 12: the players' trays,
/// the stick picked and how many the last pull let go.
/// </para>
/// </summary>
public sealed class ClatterRules(Random random) : TableGame(random)
{
    public ClatterRules() : this(new Random()) { }

    public const int Size = 25, Across = 5, Columns5 = Across * Across, High = 10, MostLayers = 6, SticksInRow = 15;
    public const int StickCells = 10 * Size, TrayCells = 12 * Size, PickedCell = TrayCells + 10, DroppedCell = TrayCells + 11, LastCell = TrayCells + 12, AgainCell = TrayCells + 13;
    public const int PullFrom = 5_000, StopFrom = 5_001;

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] Variants = ["Tall tube", "Short tube"];

    public override GameType Type => GameType.Clatter;
    protected override int GridSize => Size;
    protected override string DealLabel => "Fill the tube";

    // ── Where things lie ────────────────────────────────────────────

    public static int Layers(Board board) => board.Variant == 1 ? 4 : MostLayers;
    public static int Marbles(Board board) => board.Variant == 1 ? 18 : 24;
    /// <summary>Lines left empty in each layer of five.</summary>
    private const int Gaps = 2;
    /// <summary>The cell of a place in the tube: level 0 at the bottom, column z × 5 + x.</summary>
    public static int TubeCell(int level, int column) => (High - 1 - level) * Size + column;
    /// <summary>A stick's cell: its layer (0 the lowest) and which of the five it is.</summary>
    public static int StickCell(int stick) => StickCells + stick / SticksInRow * Size + stick % SticksInRow;
    public static int TrayCell(Player p) => TrayCells + (int)p - 1;
    private static bool IsStick(int cell) => cell >= StickCells && cell < TrayCells && cell % Size < SticksInRow;
    private static int StickAt(int cell) => (cell / Size - 10) * SticksInRow + cell % Size;
    /// <summary>Whether a column is inside the round tube: the corners aren't.</summary>
    public static bool InTube(int column) => column is not (0 or 4 or 20 or 24);

    // ── The tube ────────────────────────────────────────────────────

    /// <summary>The marbles and sticks, small enough to copy a great many times.</summary>
    public sealed class Tube
    {
        public readonly byte[] At = new byte[High * Columns5]; // which marble is at level × 25 + column, or 0
        public uint Sticks;

        public Tube Copy() { var t = new Tube { Sticks = Sticks }; At.CopyTo(t.At, 0); return t; }

        /// <summary>Whether a stick lies right under this place. Even layers run across (one z), odd ones away from you (one x).</summary>
        public bool Held(int level, int column) => level < MostLayers && (Sticks >> level * Across + (level % 2 == 0 ? column / Across : column % Across) & 1) != 0;

        /// <summary>Lets everything fall and roll until it is still; returns how many came out.</summary>
        public int Settle()
        {
            int lost = 0;
            for (bool moved = true; moved;)
            {
                moved = false;
                for (int level = 0; level < High; level++)
                    for (int column = 0; column < Columns5; column++)
                    {
                        int place = level * Columns5 + column;
                        if (At[place] == 0 || Held(level, column)) continue;
                        if (level == 0) { At[place] = 0; lost++; moved = true; continue; }
                        int to = At[place - Columns5] == 0 ? column : RollsTo(level, column);
                        if (to < 0) continue;
                        At[place - Columns5 - column + to] = At[place];
                        At[place] = 0;
                        moved = true;
                    }
            }
            return lost;
        }

        private int RollsTo(int level, int column)
        {
            for (int k = 0; k < 4; k++)
            {
                // The side tried first depends only on the place, so the same tube always falls the same way.
                int way = (k + level + column) % 4, x = column % Across + (way == 0 ? 1 : way == 2 ? -1 : 0), z = column / Across + (way == 1 ? 1 : way == 3 ? -1 : 0);
                if (x < 0 || x >= Across || z < 0 || z >= Across) continue;
                int side = z * Across + x;
                if (InTube(side) && At[level * Columns5 + side] == 0 && !Held(level, side) && At[(level - 1) * Columns5 + side] == 0) return side;
            }
            return -1;
        }

        public ulong Fingerprint()
        {
            ulong h = 14695981039346656037UL ^ Sticks;
            foreach (byte m in At) h = (h ^ (m == 0 ? 0u : 1u)) * 1099511628211;
            return h;
        }

        public int Pull(int stick) { Sticks &= ~(1u << stick); return Settle(); }
        public bool Empty => Array.TrueForAll(At, m => m == 0);

        /// <summary>How many marbles lie straight on a stick.</summary>
        public int Resting(int stick)
        {
            int level = stick / Across, line = stick % Across, n = 0;
            for (int k = 0; k < Across; k++) if (At[level * Columns5 + (level % 2 == 0 ? line * Across + k : k * Across + line)] != 0) n++;
            return n;
        }
    }

    public static Tube Read(Board board)
    {
        var t = new Tube();
        for (int level = 0; level < High; level++) for (int c = 0; c < Columns5; c++) t.At[level * Columns5 + c] = (byte)board.GetCount(TubeCell(level, c));
        for (int s = 0; s < MostLayers * Across; s++) if (board.GetPiece(StickCell(s)) == PieceType.Rook) t.Sticks |= 1u << s;
        return t;
    }

    private static void Write(Board board, Tube t)
    {
        for (int level = 0; level < High; level++)
            for (int c = 0; c < Columns5; c++)
            {
                int m = t.At[level * Columns5 + c], cell = TubeCell(level, c);
                if (m == board.GetCount(cell)) continue;
                board.UndoMove(cell);
                if (m > 0) Set(board, cell, Player.None, PieceType.Pawn, m);
            }
        for (int s = 0; s < MostLayers * Across; s++)
            if ((t.Sticks >> s & 1) == 0) board.UndoMove(StickCell(s));
            else Set(board, StickCell(s), Player.None, PieceType.Rook, s + 1);
    }

    // ── The deal and the moves ──────────────────────────────────────

    protected override void LayOut(Board board)
    {
        foreach (var p in Everyone(board)) Set(board, TrayCell(p), p, PieceType.King, 0);
        for (int s = 0; s < Layers(board) * Across; s++) Set(board, StickCell(s), Player.None, PieceType.Rook, s + 1);
    }

    protected override void Deal(Board board, Random rng)
    {
        while (true)
        {
            // Every layer has gaps, so no layer is a dam by itself. A marble that finds its way right through while the
            // tube is being filled goes back in at the top; a lattice too open to hold them all is thrown away.
            var t = new Tube();
            for (int layer = 0; layer < Layers(board); layer++)
                foreach (int k in Shuffled(Across, rng).Skip(Gaps)) t.Sticks |= 1u << layer * Across + k;
            int inside = 0;
            for (int go = 0; go < 400 && inside < Marbles(board); go++)
            {
                int c = rng.Next(Columns5);
                if (!InTube(c) || t.At[(High - 1) * Columns5 + c] != 0) continue;
                t.At[(High - 1) * Columns5 + c] = (byte)(inside + 1);
                // The one that comes out may be another: number them all again afterwards.
                inside += 1 - t.Settle();
                int n = 0;
                for (int place = 0; place < t.At.Length; place++) if (t.At[place] != 0) t.At[place] = (byte)++n;
            }
            if (inside < Marbles(board)) continue;
            Write(board, t);
            break;
        }
        SetTurn(board, (Player)(rng.Next(PlayersIn(board)) + 1));
    }

    private static IEnumerable<int> SticksIn(uint sticks) { for (int s = 0; s < MostLayers * Across; s++) if ((sticks >> s & 1) != 0) yield return s; }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        foreach (int s in SticksIn(Read(board).Sticks)) if (StickCell(s) != board.GetCount(PickedCell) - 1) into.Add((-1, StickCell(s)));
    }

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        if (board.GetCount(PickedCell) is var picked and > 0) yield return new GameAction("Pull it out", PullFrom, picked - 1, Primary: true, Cell: picked - 1);
        if (board.GetCount(AgainCell) > 0) yield return new GameAction("Stop there", StopFrom, AgainCell);
    }

    protected override void Play(Board board, int from, int to, Player player)
    {
        if (from == -1) { board.SetCount(PickedCell, to + 1); return; }
        if (from == StopFrom)
        {
            board.SetCount(AgainCell, 0);
            board.SetCount(PickedCell, 0);
            SetTurn(board, After(board, player));
            return;
        }
        var t = Read(board);
        int lost = t.Pull(StickAt(to));
        Write(board, t);
        board.SetCount(PickedCell, 0);
        board.SetCount(DroppedCell, lost);
        board.SetCount(LastCell, StickAt(to) + 1);
        board.SetCount(TrayCell(player), board.GetCount(TrayCell(player)) + lost);
        // Nothing fell on the first pull of the turn: they may pull once more.
        bool again = lost == 0 && board.GetCount(AgainCell) == 0;
        board.SetCount(AgainCell, again ? 1 : 0);
        if (t.Empty) Finish(board); else if (!again) SetTurn(board, After(board, player));
    }

    /// <summary>Marbles in the tray count against you.</summary>
    public override int ScoreOf(Board board, Player player) => IsValidBoard(board) ? -board.GetCount(TrayCell(player)) : 0;

    public override string? DescribeResult(Board board, Func<Player, string> name) => !IsValidBoard(board) || StageOf(board) != Stage.Over ? null
        : "Marbles caught: " + string.Join(", ", Everyone(board).Select(p => $"{name(p)} {board.GetCount(TrayCell(p))}")) + ". The fewest wins.";

    // ── The computer ────────────────────────────────────────────────

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        var t = Read(board);
        bool again = board.GetCount(AgainCell) > 0;
        var sticks = SticksIn(t.Sticks).ToList();
        int pick;
        if (difficulty == Difficulty.Hard) pick = Ahead(t, again, PlayersIn(board));
        else
        {
            // Easy goes by what lies on a stick; Medium sees roughly what a pull lets go. Neither thinks of the turns to come.
            pick = difficulty == Difficulty.Easy ? sticks.MinBy(s => t.Resting(s) + Random.NextDouble() * 4)
                : sticks.MinBy(s => t.Copy().Pull(s) * (0.6 + 0.8 * Random.NextDouble()) + Random.NextDouble());
            if (again && (Random.Next(2) == 0 || t.Resting(pick) > 0 && t.Copy().Pull(pick) > 0)) pick = -1;
        }
        if (pick < 0) return Encode(StopFrom, AgainCell);
        int cell = StickCell(pick);
        return Plan(board, player, board.GetCount(PickedCell) - 1 == cell ? [Encode(PullFrom, cell)] : [Encode(-1, cell), Encode(PullFrom, cell)]);
    }

    /// <summary>
    /// Hard: looks as many pulls ahead as the time allows, everyone else taken to be playing against it. Every tube has
    /// so many quiet pulls in it, and choosing between one and two a turn decides who is left with the noisy ones.
    /// Returns the stick, or -1 to stop.
    /// </summary>
    private int Ahead(Tube now, bool again, int players)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        const int allowed = 700;
        var order = SticksIn(now.Sticks).OrderBy(_ => Random.Next()).ToList();
        if (again) order.Insert(0, -1);
        int best = order[0];
        var seen = new Dictionary<(ulong, int, bool, int), double>();
        for (int depth = 1; depth <= order.Count + 1; depth++)
        {
            seen.Clear();
            var values = order.Select(s => (Stick: s, Value: After(now, 0, again, s, depth))).ToList();
            if (clock.ElapsedMilliseconds > allowed && depth > 1) return best;
            order = [.. values.OrderByDescending(v => v.Value).Select(v => v.Stick)];
            best = order[0];
        }
        return best;

        // What a pull (or stopping) is worth to us: marbles the others catch, less those we catch, from here on.
        double After(Tube t, int turn, bool second, int stick, int depth)
        {
            if (stick < 0) return Search(t, (turn + 1) % players, false, depth - 1);
            var next = t.Copy();
            int lost = next.Pull(stick);
            double gain = turn == 0 ? -lost : (double)lost / (players - 1);
            return gain + (lost == 0 && !second ? Search(next, turn, true, depth - 1) : Search(next, (turn + 1) % players, false, depth - 1));
        }

        double Search(Tube t, int turn, bool second, int depth)
        {
            if (depth <= 0 || t.Sticks == 0 || clock.ElapsedMilliseconds > allowed) return 0;
            // With the same sticks gone the marbles may lie differently, so the place of each goes into the key.
            var key = (t.Fingerprint(), turn, second, depth);
            if (seen.TryGetValue(key, out double known)) return known;
            double found = second ? After(t, turn, true, -1, depth) : turn == 0 ? double.NegativeInfinity : double.PositiveInfinity;
            // Quiet pulls that leave the same tube are the same move; of the noisy ones, only the few quietest are worth a look.
            var tries = SticksIn(t.Sticks).Select(s => { var c = t.Copy(); return (Stick: s, Lost: c.Pull(s)); }).OrderBy(x => x.Lost).ToList();
            foreach (var (stick, lost) in tries.Take(Math.Max(3, tries.Count(x => x.Lost == 0))).Take(6))
            {
                double v = After(t, turn, second, stick, depth);
                found = turn == 0 ? Math.Max(found, v) : Math.Min(found, v);
            }
            return seen[key] = found;
        }
    }

    // ── Words ───────────────────────────────────────────────────────

    /// <summary>A stick's name: its layer from the bottom, and its place from the left or from the front.</summary>
    public static string NameOf(int stick) => $"stick {(char)('A' + stick / Across)}{stick % Across + 1}";
    private static string Count(int n) => n == 1 ? "1 marble" : $"{n} marbles";

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        if (board.GetCount(PickedCell) is var picked and > 0)
            return $"{Count(Read(board).Resting(StickAt(picked - 1)))} on this stick. Press the button to pull it out, or pick another.";
        if (board.GetCount(AgainCell) > 0) return "Nothing fell, so you may pull one more, or stop there. How many quiet ones are left for the others?";
        return "Click a stick to see what rests on it. Every marble that falls out is yours, and you want as few as you can.";
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom) return "Filled the tube";
        if (from == -1) return $"Tried {NameOf(StickAt(to))}";
        if (from == StopFrom) return "Stopped there";
        int lost = after.GetCount(DroppedCell);
        return $"Pulled {NameOf(StickAt(to))}: {(lost == 0 ? "nothing fell" : $"{Count(lost)} fell")}";
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => Size;
    public override int Rows(int size) => 13;
    public override bool MarksEveryChoice => false;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("●", true);

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (piece == PieceType.None) return "";
        if (cell < StickCells) return $"A marble, level {High - cell / Size}, across {cell % Size % Across + 1}, back {cell % Size / Across + 1}";
        if (IsStick(cell)) return char.ToUpperInvariant(NameOf(StickAt(cell))[0]) + NameOf(StickAt(cell))[1..];
        return owner == Player.None ? "" : $"Player {(int)owner} has caught {Count(count)}";
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (piece == PieceType.None) return ("", "look-off");
        if (cell < StickCells) return ("●", "look-note");
        return IsStick(cell) ? ($"{(char)('A' + StickAt(cell) / Across)}{StickAt(cell) % Across + 1}", "look-tile") : ($"{count}", LookOf(owner));
    }
}
