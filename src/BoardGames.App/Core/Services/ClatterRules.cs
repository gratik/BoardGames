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
/// Nothing is left to chance once the tube is filled: the marbles roll and fall as <see cref="MarbleTube"/> works
/// out, the same way every time. One on a single stick rolls off it, so what holds a marble is two sticks, a stick
/// and the glass, or its neighbours. Layers of sticks cross each other by turns.
/// </para>
/// <para>
/// 25×25 grid. Rows 0 to 2: the marbles, a column each, the count being how far across, up and back it lies
/// (<see cref="MarbleTube.Scale"/> to a marble's width, with <see cref="Zero"/> added). Rows 3 and 4: the sticks, five
/// to a layer from the bottom one up. Row 5: the players' trays, the stick picked and how many the last pull let go.
/// </para>
/// </summary>
public sealed class ClatterRules(Random random) : TableGame(random)
{
    public ClatterRules() : this(new Random()) { }

    public const int Size = 25, Across = MarbleTube.Lines, MostLayers = MarbleTube.MostLayers, SticksInRow = 15, MostMarbles = 24, Zero = 5_000;
    public const int StickCells = 3 * Size, TrayCells = 5 * Size, PickedCell = TrayCells + 10, DroppedCell = TrayCells + 11, LastCell = TrayCells + 12, AgainCell = TrayCells + 13;
    public const int PullFrom = 5_000, StopFrom = 5_001;

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] Variants = ["Tall tube", "Short tube", "Tall tube, one stick a turn, and touch it you pull it", "Short tube, one stick a turn, and touch it you pull it"];

    public override GameType Type => GameType.Clatter;
    protected override int GridSize => Size;
    protected override string DealLabel => "Fill the tube";

    // ── Where things lie ────────────────────────────────────────────

    private static bool IsShort(Board board) => board.Variant is 1 or 3;
    /// <summary>One stick a turn, and the first one clicked is the one pulled.</summary>
    public static bool OneATurn(Board board) => board.Variant is 2 or 3;
    public static int Layers(Board board) => IsShort(board) ? 4 : MostLayers;
    public static int Marbles(Board board) => IsShort(board) ? 20 : 24;
    /// <summary>Lines left empty in each layer of five.</summary>
    private const int Gaps = 2;
    /// <summary>A stick's cell: its layer (0 the lowest) and which of the five it is.</summary>
    public static int StickCell(int stick) => StickCells + stick / SticksInRow * Size + stick % SticksInRow;
    public static int TrayCell(Player p) => TrayCells + (int)p - 1;
    private static bool IsStick(int cell) => cell >= StickCells && cell < TrayCells && cell % Size < SticksInRow;
    private static int StickAt(int cell) => (cell / Size - 3) * SticksInRow + cell % Size;

    // ── The tube ────────────────────────────────────────────────────

    public static MarbleTube Read(Board board)
    {
        var t = new MarbleTube(MostMarbles);
        double At(int cell) => (board.GetCount(cell) - Zero) / (double)MarbleTube.Scale;
        for (int m = 0; m < MostMarbles; m++)
        {
            if (board.GetPiece(m) != PieceType.Pawn) continue;
            (t.In[m], t.X[m], t.Y[m], t.Z[m]) = (true, At(m), At(Size + m), At(2 * Size + m));
        }
        for (int s = 0; s < MostLayers * Across; s++) if (board.GetPiece(StickCell(s)) == PieceType.Rook) t.Sticks |= 1u << s;
        return t;
    }

    private static void Write(Board board, MarbleTube t)
    {
        static int Place(double v) => (int)Math.Round(v * MarbleTube.Scale) + Zero;
        for (int m = 0; m < MostMarbles; m++)
        {
            if (t.In[m]) Set(board, m, Player.None, PieceType.Pawn, Place(t.X[m]));
            else board.UndoMove(m);
            board.SetCount(Size + m, t.In[m] ? Place(t.Y[m]) : 0);
            board.SetCount(2 * Size + m, t.In[m] ? Place(t.Z[m]) : 0);
        }
        for (int s = 0; s < MostLayers * Across; s++)
            if (!t.Has(s)) board.UndoMove(StickCell(s));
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
            var t = new MarbleTube(MostMarbles);
            for (int layer = 0; layer < Layers(board); layer++)
                foreach (int k in Shuffled(Across, rng).Skip(Gaps)) t.Sticks |= 1u << layer * Across + k;
            double top = Layers(board) * MarbleTube.LayerGap + 1;
            for (int go = 0; go < 12 && t.Count < Marbles(board); go++)
            {
                // A handful at a time, one above the other.
                int dropped = 0;
                for (int m = 0; m < Marbles(board); m++)
                {
                    if (t.In[m]) continue;
                    (t.In[m], t.X[m], t.Y[m], t.Z[m]) = (true, rng.NextDouble() * 3 - 1.5, top + 3 + 0.8 * dropped++, rng.NextDouble() * 3 - 1.5);
                }
                t.Settle();
            }
            if (t.Count < Marbles(board)) continue;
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
        if (from == -1 && !OneATurn(board)) { board.SetCount(PickedCell, to + 1); return; }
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
        bool again = lost == 0 && !OneATurn(board) && board.GetCount(AgainCell) == 0;
        board.SetCount(AgainCell, again ? 1 : 0);
        if (t.Count == 0) Finish(board); else if (!again) SetTurn(board, After(board, player));
    }

    /// <summary>Marbles in the tray count against you.</summary>
    public override int ScoreOf(Board board, Player player) => IsValidBoard(board) ? -board.GetCount(TrayCell(player)) : 0;

    public override string? DescribeResult(Board board, Func<Player, string> name) => !IsValidBoard(board) || StageOf(board) != Stage.Over ? null
        : "Marbles caught: " + string.Join(", ", Everyone(board).Select(p => $"{name(p)} {board.GetCount(TrayCell(p))}")) + ". The fewest wins.";

    // ── The computer ────────────────────────────────────────────────

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        var t = Read(board);
        bool again = board.GetCount(AgainCell) > 0, single = OneATurn(board);
        var sticks = SticksIn(t.Sticks).ToList();
        int pick;
        if (difficulty == Difficulty.Hard) pick = Ahead(t, again, single, PlayersIn(board));
        else if (difficulty == Difficulty.Medium) pick = Careful(t, sticks, again, single);
        else
        {
            // Easy goes by what lies on a stick, and stops or not as it feels.
            pick = sticks.MinBy(s => t.Resting(s) + Random.NextDouble() * 4);
            if (again && (Random.Next(2) == 0 || t.Resting(pick) > 0)) pick = -1;
        }
        if (pick < 0) return Encode(StopFrom, AgainCell);
        int cell = StickCell(pick);
        if (single) return Encode(-1, cell);
        return Plan(board, player, board.GetCount(PickedCell) - 1 == cell ? [Encode(PullFrom, cell)] : [Encode(-1, cell), Encode(PullFrom, cell)]);
    }

    /// <summary>
    /// Medium: sees roughly what each pull lets go, and tries to leave the next player with no good choice: whoever has
    /// three idle sticks (or six, or none) before them and pulls one or two will leave some for the other. With one
    /// stick a turn it is an even number that does it.
    /// </summary>
    private int Careful(MarbleTube t, List<int> sticks, bool again, bool single)
    {
        double Leaves(int idle) => idle % (single ? 2 : 3) == 0 ? 1 : 0;
        int idle = Idle(t), best = again ? -1 : sticks[0];
        double top = again ? Leaves(idle) : double.NegativeInfinity;
        foreach (int s in sticks)
        {
            var next = t.Copy();
            int lost = next.Pull(s), left = Idle(next);
            double value = -lost * (0.7 + 0.6 * Random.NextDouble()) + (lost == 0 && !again && !single ? Math.Max(Leaves(left), Leaves(left - 1)) : Leaves(left)) + Random.NextDouble() * 0.6;
            if (value > top) (best, top) = (s, value);
        }
        return best;
    }

    /// <summary>Sticks that hold nothing: pulling them is sure to be quiet.</summary>
    private static int Idle(MarbleTube t) => SticksIn(t.Sticks).Count(s => t.Resting(s) == 0);

    /// <summary>
    /// Hard: looks as many pulls ahead as the time allows, everyone else taken to be playing against it. Every tube has
    /// so many quiet pulls in it, and choosing between one and two a turn decides who is left with the noisy ones.
    /// Returns the stick, or -1 to stop.
    /// </summary>
    private int Ahead(MarbleTube now, bool again, bool single, int players)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        const int allowed = 600;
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
        double After(MarbleTube t, int turn, bool second, int stick, int depth)
        {
            if (stick < 0) return Search(t, (turn + 1) % players, false, depth - 1);
            var next = t.Copy();
            int lost = next.Pull(stick);
            double gain = turn == 0 ? -lost : (double)lost / (players - 1);
            return gain + (lost == 0 && !second && !single ? Search(next, turn, true, depth - 1) : Search(next, (turn + 1) % players, false, depth - 1));
        }

        double Search(MarbleTube t, int turn, bool second, int depth)
        {
            if (t.Sticks == 0 || clock.ElapsedMilliseconds > allowed) return 0;
            // No further: with three idle sticks (two, at one a turn), or none, whoever is to pull is likely to be left with a noisy one.
            if (depth <= 0) return second || Idle(t) % (single ? 2 : 3) != 0 ? 0 : turn == 0 ? -1 : 1.0 / (players - 1);
            // With the same sticks gone the marbles may lie differently, so the place of each goes into the key.
            var key = (t.Fingerprint(), turn, second, depth);
            if (seen.TryGetValue(key, out double known)) return known;
            double found = second ? After(t, turn, true, -1, depth) : turn == 0 ? double.NegativeInfinity : double.PositiveInfinity;
            // Quiet pulls that leave the same tube are the same move; of the noisy ones, only the few quietest are worth a look.
            var tries = SticksIn(t.Sticks).Select(s => (Stick: s, Lost: clock.ElapsedMilliseconds > allowed ? 0 : t.Copy().Pull(s))).OrderBy(x => x.Lost).ToList();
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
        if (OneATurn(board)) return "Click a stick to pull it out. There is no trying it first, and every marble that falls out is yours.";
        if (board.GetCount(PickedCell) is var picked and > 0)
            return $"{Count(Read(board).Resting(StickAt(picked - 1)))} resting on this stick. Press the button (or click it again) to pull it out, or pick another.";
        if (board.GetCount(AgainCell) > 0) return "Nothing fell, so you may pull one more, or stop there. How many quiet ones are left for the others?";
        return "Click a stick to see what rests on it. Every marble that falls out is yours, and you want as few as you can.";
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom) return "Filled the tube";
        if (from == -1 && !OneATurn(before)) return $"Tried {NameOf(StickAt(to))}";
        if (from == StopFrom) return "Stopped there";
        int lost = after.GetCount(DroppedCell);
        return $"Pulled {NameOf(StickAt(to))}: {(lost == 0 ? "nothing fell" : $"{Count(lost)} fell")}";
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => Size;
    public override int Rows(int size) => 6;
    public override bool MarksEveryChoice => false;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("●", true);

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (piece == PieceType.None) return "";
        if (cell < StickCells) return "A marble in the tube";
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
