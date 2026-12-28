using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Omweso and its relatives: the four-row sowing games of East and Southern Africa, each played here with
/// its own rule set (the variant) on four rows of eight pits. Each player owns the two rows on their side
/// and sows round them counter-clockwise, never into the other side. X (South) moves first.
/// <list type="bullet">
/// <item><b>Omweso</b> (Uganda): 4 seeds in each outer pit. Sow a pit of 2 or more. A last seed that lands in an
/// occupied pit of your inner row, with both of the opponent's pits in that column occupied, captures them;
/// the captured seeds are sown from the pit where that lap began. Otherwise a last seed in an occupied pit
/// is lifted with the rest and sown on (relay), until one lands in an empty pit. From the four leftmost pits
/// you may sow clockwise, if that first lap captures.</item>
/// <item><b>Igisoro</b> (Rwanda and Burundi): as Omweso, but captured seeds are sown again from the pit the
/// turn started from.</item>
/// <item><b>Owela</b> (Namibia): 2 seeds in every outer pit and in the four rightmost inner pits; captures as
/// Omweso, sown on from the next pit; no clockwise sowing.</item>
/// <item><b>Tsoro</b> (Zimbabwe): 2 seeds in every pit. A last seed in the outer row relays if the pit was
/// occupied. In the inner row it captures both of the opponent's pits in that column if their inner pit is
/// occupied (sown on from the next pit); otherwise the turn ends.</item>
/// <item><b>Tchouba</b> (Mozambique): 2 seeds in every pit. A last seed in an <i>empty</i> inner pit, facing
/// seeds, captures the opponent's two pits in that column and two more (here the two fullest); captured
/// seeds leave the game. A single seed may be moved only when no pit holds two, and only into an empty pit.</item>
/// <item><b>Nsolo</b> (the Angoni of Zambia and Malawi): 2 seeds in every pit but the rightmost inner one. As Tchouba,
/// but a capture takes the facing inner pit and as many seeds again from anywhere (the fullest pits, or in a later variant
/// the pits the player picks).</item>
/// <item><b>Mangola</b> (DR Congo, as far as Bangui): 2 seeds in every pit. Each player's first turn moves every other
/// pit's seeds into the next pit; the second must start at an end of a row. Captures as Omweso, but the pit that
/// captures is lifted too, and all are sown on from the next pit. A last seed in an empty pit moves one pit on.</item>
/// </list>
/// A player who can't move on their turn loses. 300 turns without a result is a draw, and a turn stops
/// after 2,000 seeds sown, so that no game runs on for ever.
/// <para>
/// The later variants (<see cref="Games"/>) add what the first five leave out, or change the board's length:
/// Omweso with each player arranging their 32 seeds, turning clockwise in the middle of a turn, and the special
/// wins; Igisoro with a choice of layout, captures that may be declined and the opponent's retreat (or, as in some places, none declined); Tchouba
/// with the two extra pits chosen, also on 16, 24 and 40 pits a row and on the 4×4 Shimunana; Tsoro on 7 and Owela on 12.
/// Where a turn stops for a choice (<see cref="Ask"/>), the lap in progress is kept on the board
/// (<see cref="Lap"/>) and the choice is a move of its own.
/// </para>
/// <para>
/// Board cells: an 8×8 grid (as wide as the board, if that is longer) laid out as <see cref="BaoRules"/> (rows 0–3: North's outer and inner rows,
/// then South's inner and outer rows), so the same board is drawn. Row 4 holds the turn and turn count.
/// A move is a pit and the pit next to it in the direction to sow.
/// </para>
/// </summary>
public sealed class OmwesoRules : IGameRules, IAiMoveProvider, IGameActions, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.Omweso;

    public const int Size = 8, TurnCell = 32, TurnsCell = 33, DrawAfter = 300, SowCap = 2000;
    public const int OptionFrom = 300, ReadyFrom = 320, TakeUpFrom = 321, BatchFrom = 330, LayoutFrom = 400, Layouts = 60;

    public enum Set { Omweso = 0, Igisoro = 1, Owela = 2, Tsoro = 3, Tchouba = 4, Nsolo = 5, Mangola = 6 }

    /// <summary>A variant: whose rules, how many pits a row, and whether the choices left out of the plain sets are in.</summary>
    public readonly record struct Game(Set Set, int Width = 8, bool Full = false, bool MustCapture = false)
    {
        public static implicit operator Game(Set set) => new(set);
        /// <summary>The pits on one player's side.</summary>
        public int Pits => 2 * Width;
        public int GridSize => Math.Max(OmwesoRules.Size, Width);
    }

    public static readonly Game[] Games =
    [
        Set.Omweso, Set.Igisoro, Set.Owela, Set.Tsoro, Set.Tchouba,
        new(Set.Omweso, Full: true), new(Set.Igisoro, Full: true), new(Set.Tchouba, Full: true),
        new(Set.Tchouba, 16, Full: true), new(Set.Tchouba, 4, Full: true), new(Set.Tsoro, 7), new(Set.Owela, 12),
        new(Set.Igisoro, Full: true, MustCapture: true), new(Set.Tchouba, 24, Full: true), new(Set.Tchouba, 40, Full: true), Set.Nsolo, new(Set.Nsolo, 12),
        new(Set.Nsolo, Full: true), new(Set.Nsolo, 36, Full: true),
        Set.Mangola,
    ];

    public static readonly string[] Variants =
    [
        "Omweso (Uganda)", "Igisoro (Rwanda and Burundi)", "Owela (Namibia)", "Tsoro (Zimbabwe)", "Tchouba (Mozambique)",
        "Omweso, arranging the seeds, with special wins", "Igisoro, with declining and retreat", "Tchouba, choosing the extra pits",
        "Tchouba, 16 pits a row", "Shimunana (4 × 4 Tchouba)", "Tsoro, 7 pits a row", "Owela, 12 pits a row",
        "Igisoro, choosing a layout, captures compulsory", "Tchouba, 24 pits a row", "Tchouba, 40 pits a row", "Nsolo (Zambia and Malawi)", "Nsolo, 12 pits a row",
        "Nsolo, choosing the extra seeds", "Nsolo, 36 pits a row, choosing the extra seeds",
        "Mangola (DR Congo and the Central African Republic)",
    ];

    private readonly Random _random;

    public OmwesoRules() : this(new Random()) { }
    public OmwesoRules(Random random) => _random = random;

    public static Game GameOf(Board board) => Games[Math.Clamp(board.Variant, 0, Games.Length - 1)];
    public static Set RuleSet(Board board) => GameOf(board).Set;
    private static bool IsValidBoard(Board board) => board.Size == GameOf(board).GridSize && board.Depth == 1;

    /// <summary>The sowing has stopped for a choice of the player who sows. The seeds sown so far count towards <see cref="SowCap"/>, so a turn always ends.</summary>
    public static bool MidTurn(Board board) => AskNow(board) is Ask.Clockwise or Ask.Capture or Ask.Pick;
    /// <summary>Whether a look ahead can judge the move: not while the seeds are laid out, nor for the opponent's word in the middle of a turn.</summary>
    public static bool CanLookAhead(Board board) => AskNow(board) == Ask.None || MidTurn(board);

    // Each player's pits as a loop, as in Bao: first the inner row from right to left (as the player sees
    // it), then the outer row from left to right; +1 is counter-clockwise.
    public static int CellOf(int p, int k) => BaoRules.CellOf(p, k);
    public static int CellOf(Game game, int p, int k)
    {
        int n = game.GridSize, w = game.Width;
        return p == 0 ? (k < w ? 2 * n + w - 1 - k : 3 * n + k - w) : (k < w ? n + k : 2 * w - 1 - k);
    }

    public static (int Player, int K)? PitOf(Game game, int cell)
    {
        int n = game.GridSize, w = game.Width, r = cell / n, c = cell % n;
        if (cell < 0 || r >= 4 || c >= w) return null;
        return r switch { 2 => (0, w - 1 - c), 3 => (0, c + w), 1 => (1, c), _ => (1, 2 * w - 1 - c) };
    }

    /// <summary>A pit by its column letter (aa, ab… past z) and row, counted from South's side.</summary>
    public static string PitName(int cell, int size) => $"{(cell % size >= 26 ? "a" : "")}{(char)('a' + cell % size % 26)}{4 - cell / size}";

    private static int Wrap(Game g, int k) => ((k % g.Pits) + g.Pits) % g.Pits;
    private static Player PlayerOf(int p) => p == 0 ? Player.X : Player.O;

    /// <summary>Bookkeeping cells, from the first row below the pits.</summary>
    private enum Keep
    {
        Turn, Turns, Ask, Sower, Start, Dir, LapStart, Next, Hand, Last, Captured, Laps, Sown, Columns, NextBack, CapturingX, CapturingO, Win, WonBy, InHandX, InHandO, Batch, Picks,
    }
    private static int At(Board board, Keep what) => board.GetCount(4 * board.Size + (int)what);
    private static void Put(Board board, Keep what, int n) => board.SetCount(4 * board.Size + (int)what, n);

    /// <summary>Who acts now: usually the player whose turn it is, but the other one when asked whether to retreat.</summary>
    public static Player ToMove(Board board) => At(board, Keep.Turn) == 1 ? Player.O : Player.X;

    /// <summary>The seeds on a player's side.</summary>
    public static int Seeds(Board board, int p)
    {
        var game = GameOf(board);
        return Enumerable.Range(0, game.Pits).Sum(k => board.GetCount(CellOf(game, p, k)));
    }

    // ── Setting up ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        var game = GameOf(board);
        for (int p = 0; p < 2; p++)
            for (int k = 0; k < game.Pits; k++)
            {
                bool outer = k >= game.Width;
                int n = game.Set switch
                {
                    Set.Omweso when game.Full => 0, // each player puts out their own
                    Set.Omweso or Set.Igisoro => outer ? 4 : 0,
                    Set.Nsolo => k == 0 ? 0 : 2,
                    Set.Owela => outer || k < game.Width / 2 ? 2 : 0,
                    _ => 2,
                };
                SetPit(board, CellOf(game, p, k), n);
            }
        foreach (var what in Enum.GetValues<Keep>()) Put(board, what, 0);
        if (!game.Full) return;
        if (game.Set == Set.Omweso)
        {
            Put(board, Keep.Ask, (int)Ask.Arrange);
            Put(board, Keep.InHandX, 32);
            Put(board, Keep.InHandO, 32);
            Put(board, Keep.Batch, 4);
        }
        else if (game.Set == Set.Igisoro) Put(board, Keep.Ask, (int)Ask.Layout);
    }

    private static void SetPit(Board board, int cell, int n)
    {
        board.UndoMove(cell);
        if (n > 0) board.MakeMove(cell, Player.None, PieceType.Pawn);
        board.SetCount(cell, n);
    }

    /// <summary>
    /// A way to put out 32 seeds on 16 pits. 0: four in each outer pit; 1: two in every pit; 2: four in each
    /// inner pit; the rest are scattered in fours and twos, for the computer to choose among.
    /// </summary>
    public static int[] Layout(int number)
    {
        var pits = new int[16];
        if (number < 3)
        {
            for (int k = 0; k < 16; k++) pits[k] = number switch { 0 => k >= 8 ? 4 : 0, 1 => 2, _ => k < 8 ? 4 : 0 };
            return pits;
        }
        var rng = new Random(number);
        for (int left = 32; left > 0;)
        {
            int n = left >= 4 && rng.Next(3) > 0 ? 4 : 2;
            pits[rng.Next(16)] += n;
            left -= n;
        }
        return pits;
    }

    // ── Sowing ──────────────────────────────────────────────────────

    /// <summary>What a turn did, for the move list.</summary>
    public readonly record struct Outcome(int Captured, int Laps, bool Capped, int Columns = 0);

    /// <summary>What a turn has stopped for: a choice in the middle of it, or putting out the seeds before the first.</summary>
    public enum Ask
    {
        None = 0,
        /// <summary>Whether to sow the next lap clockwise, where that captures (1) or go on counter-clockwise (0).</summary>
        Clockwise,
        /// <summary>Whether to take the facing seeds (1) or say "ndahise" and sow on (0).</summary>
        Capture,
        /// <summary>The opponent's: whether to move the seeds just spared from the inner pit back to the outer one (1).</summary>
        Retreat,
        /// <summary>Which of the opponent's pits to empty as well.</summary>
        Pick,
        Layout,
        Arrange,
    }

    /// <summary>A turn in progress: who is sowing, where the lap began, what is in hand and where it goes next.</summary>
    public struct Lap
    {
        public Ask Ask;
        public int Player, Start, Dir, LapStart, Next, NextBack, Hand, Last, Captured, Laps, Sown, Columns, Picks;
        public readonly bool Capped => Sown > SowCap;
        public readonly Outcome Outcome => new(Captured, Laps, Capped, Columns);
    }

    private static int[] Read(Board board)
    {
        var game = GameOf(board);
        var pits = new int[2 * game.Pits + (game.Set == Set.Mangola ? 1 : 0)];
        if (game.Set == Set.Mangola) pits[^1] = At(board, Keep.Turns);
        for (int p = 0; p < 2; p++) for (int k = 0; k < game.Pits; k++) pits[p * game.Pits + k] = board.GetCount(CellOf(game, p, k));
        return pits;
    }

    /// <summary>How many turns have been played, which Mangola's opening depends on: it keeps the count after the pits.</summary>
    private static int Played(int[] pits, Game game) => game.Set == Set.Mangola && pits.Length > 2 * game.Pits ? pits[^1] : int.MaxValue;

    /// <summary>The ends of the two rows, where Mangola's second turn starts.</summary>
    private static bool IsEnd(Game g, int k) => k == 0 || k == g.Width - 1 || k == g.Width || k == g.Pits - 1;

    /// <summary>The four leftmost pits, two in each row, from which Omweso and Igisoro may sow clockwise.</summary>
    private static bool CanReverse(Game g, int k) => g.Set is Set.Omweso or Set.Igisoro && k >= g.Width - 2 && k <= g.Width + 1;

    /// <summary>The turns open to player <paramref name="p"/>: a start pit and a direction (+1 or −1).</summary>
    public static List<(int K, int Dir)> Starts(int[] pits, int p, Game game)
    {
        var starts = new List<(int, int)>();
        int L = game.Pits, side = p * L;
        bool any2 = false;
        for (int k = 0; k < L; k++) any2 |= pits[side + k] >= 2;
        for (int k = 0; k < L; k++)
        {
            int n = pits[side + k];
            if (n >= 2)
            {
                starts.Add((k, 1));
                if (CanReverse(game, k))
                {
                    pits[side + k] = 0;
                    if (LapCaptures(pits, p, game, Wrap(game, k - 1), n, -1)) starts.Add((k, -1));
                    pits[side + k] = n;
                }
            }
            else if (n == 1 && game.Set is Set.Tchouba or Set.Nsolo && !any2 && pits[side + Wrap(game, k + 1)] == 0)
                starts.Add((k, 1));
        }
        // Mangola's second turn starts at an end of a row (anywhere, if captures have emptied them all).
        if (Played(pits, game) is 2 or 3 && starts.Any(st => IsEnd(game, st.Item1))) starts.RemoveAll(st => !IsEnd(game, st.Item1));
        return starts;
    }

    /// <summary>Whether sowing <paramref name="hand"/> seeds from <paramref name="next"/> would end that lap with a capture.</summary>
    private static bool LapCaptures(int[] pits, int p, Game game, int next, int hand, int dir)
    {
        int L = game.Pits, last = Wrap(game, next + dir * (hand - 1));
        // The seeds that fall in the last pit: one, and one more for each whole trip round.
        return last < game.Width && pits[p * L + last] + 1 + (hand - 1) / L > 1 && Capturable(pits, p, last, game);
    }

    private static bool Capturable(int[] pits, int p, int k, Game game)
    {
        int o = (1 - p) * game.Pits, inner = pits[o + game.Width - 1 - k], outer = pits[o + game.Width + k];
        return game.Set is Set.Tsoro or Set.Tchouba or Set.Nsolo ? inner > 0 : inner > 0 && outer > 0;
    }

    /// <summary>Plays a whole turn on <paramref name="pits"/>, taking every capture where there is a choice.</summary>
    public static Outcome Turn(int[] pits, int p, Game game, int start, int dir)
    {
        var lap = Begin(pits, p, game, start, dir);
        Run(pits, game, ref lap, pause: false);
        return lap.Outcome;
    }

    private static Lap Begin(int[] pits, int p, Game game, int start, int dir)
    {
        int i = p * game.Pits + start, hand = pits[i];
        if (game.Set == Set.Mangola)
        {
            bool first = Played(pits, game) < 2;
            if (pits.Length > 2 * game.Pits) pits[^1]++;
            if (first)
            {
                for (int k = 0; k < game.Pits; k += 2)
                {
                    int from = p * game.Pits + Wrap(game, start + k), to = p * game.Pits + Wrap(game, start + k + 1);
                    pits[to] += pits[from];
                    pits[from] = 0;
                }
                return new Lap { Player = p, Start = start, Dir = dir, LapStart = start, Next = Wrap(game, start + dir) };
            }
        }
        pits[i] = 0;
        return new Lap { Player = p, Start = start, Dir = dir, LapStart = start, Next = Wrap(game, start + dir), Hand = hand };
    }

    /// <summary>
    /// Sows until the turn is over or, with <paramref name="pause"/>, there is something to choose
    /// (<see cref="Lap.Ask"/>). Without it, captures are taken, seeds stay put and the fullest pits are picked.
    /// </summary>
    private static void Run(int[] pits, Game game, ref Lap lap, bool pause)
    {
        while (lap.Hand > 0 || lap.Ask != Ask.None)
        {
            if (lap.Ask != Ask.None)
            {
                if (pause) return;
                Choose(pits, game, ref lap, lap.Ask switch { Ask.Pick => Fullest(pits, 1 - lap.Player, game), Ask.Retreat => 0, _ => 1 });
                continue;
            }
            int side = lap.Player * game.Pits;
            lap.Laps++;
            lap.Sown += lap.Hand;
            for (; lap.Hand > 0; lap.Hand--)
            {
                lap.Last = lap.Next;
                pits[side + lap.Last]++;
                lap.Next = Wrap(game, lap.Next + lap.Dir);
            }
            if (lap.Capped) return;
            Land(pits, game, ref lap);
        }
    }

    /// <summary>The last seed of a lap is down: a capture, a relay, a choice, or the end of the turn.</summary>
    private static void Land(int[] pits, Game game, ref Lap lap)
    {
        int here = pits[lap.Player * game.Pits + lap.Last];
        bool inner = lap.Last < game.Width;
        bool capture = inner && Capturable(pits, lap.Player, lap.Last, game) && game.Set switch { Set.Tsoro => true, Set.Tchouba or Set.Nsolo => here == 1, _ => here > 1 };
        if (capture)
        {
            if (game is { Set: Set.Igisoro, Full: true, MustCapture: false }) lap.Ask = Ask.Capture;
            else TakeColumn(pits, game, ref lap);
        }
        else if (here > 1 && !(game.Set == Set.Tsoro && inner)) Relay(pits, game, ref lap);
        else if (game.Set == Set.Mangola)
        {
            pits[lap.Player * game.Pits + lap.Last] = 0;
            pits[lap.Player * game.Pits + lap.Next]++;
        }
    }

    /// <summary>Lifts the pit the last seed fell in, to sow on from it.</summary>
    private static void Relay(int[] pits, Game game, ref Lap lap)
    {
        int i = lap.Player * game.Pits + lap.Last;
        lap.Hand = pits[i];
        pits[i] = 0;
        lap.LapStart = lap.Last;
        lap.Next = Wrap(game, lap.Last + lap.Dir);
        lap.NextBack = Wrap(game, lap.Last - 1);
        if (game is { Set: Set.Omweso, Full: true } && CanReverse(game, lap.Last)) AskClockwise(pits, game, ref lap);
    }

    private static void AskClockwise(int[] pits, Game game, ref Lap lap)
    {
        if (LapCaptures(pits, lap.Player, game, lap.NextBack, lap.Hand, -1)) lap.Ask = Ask.Clockwise;
    }

    private static void TakeColumn(int[] pits, Game game, ref Lap lap)
    {
        int o = (1 - lap.Player) * game.Pits, take = 0;
        if (game.Set == Set.Nsolo)
        {
            // The seeds in the facing pit leave the game, and as many again from the opponent's fullest pits.
            int facing = o + game.Width - 1 - lap.Last, n = pits[facing];
            pits[facing] = 0;
            lap.Captured += n;
            if (game.Full)
            {
                // As many again, from the pits the player picks.
                lap.Picks = n;
                if (Fullest(pits, 1 - lap.Player, game) >= 0) lap.Ask = Ask.Pick;
                return;
            }
            while (n > 0 && Fullest(pits, 1 - lap.Player, game) is >= 0 and var full)
            {
                int taken = Math.Min(n, pits[o + full]);
                pits[o + full] -= taken;
                n -= taken;
                lap.Captured += taken;
            }
            return;
        }
        foreach (int j in new[] { game.Width - 1 - lap.Last, game.Width + lap.Last })
        {
            take += pits[o + j];
            pits[o + j] = 0;
        }
        lap.Captured += take;
        if (game.Set == Set.Mangola)
        {
            // The pit that captured is lifted with the seeds it took.
            take += pits[lap.Player * game.Pits + lap.Last];
            pits[lap.Player * game.Pits + lap.Last] = 0;
        }
        if (game.Set == Set.Omweso) lap.Columns |= 1 << lap.Last; // only its special wins ask
        if (game.Set == Set.Tchouba)
        {
            // Captured seeds leave the game, and two more pits go with them.
            lap.Picks = 2;
            if (Fullest(pits, 1 - lap.Player, game) >= 0) lap.Ask = Ask.Pick;
            return;
        }
        // Sow the captured seeds on: from where this lap began (Omweso), where the turn began (Igisoro),
        // or the next pit (the others). After a capture, sowing goes counter-clockwise.
        bool back = lap.Dir < 0;
        lap.Dir = 1;
        lap.Hand = take;
        lap.Next = game.Set switch { Set.Omweso => lap.LapStart, Set.Igisoro => lap.Start, _ => Wrap(game, lap.Last + 1) };
        lap.LapStart = lap.NextBack = lap.Next;
        if (back && game is { Set: Set.Omweso, Full: true }) AskClockwise(pits, game, ref lap);
    }

    private static int Fullest(int[] pits, int p, Game game)
    {
        int best = -1;
        for (int k = 0; k < game.Pits; k++) if (pits[p * game.Pits + k] > (best < 0 ? 0 : pits[p * game.Pits + best])) best = k;
        return best;
    }

    /// <summary>Settles what a lap stopped for; <paramref name="option"/> is 1 for yes and 0 for no, or the pit picked.</summary>
    private static void Choose(int[] pits, Game game, ref Lap lap, int option)
    {
        var ask = lap.Ask;
        lap.Ask = Ask.None;
        int o = (1 - lap.Player) * game.Pits;
        switch (ask)
        {
            case Ask.Clockwise when option == 1:
                lap.Dir = -1;
                lap.Next = lap.NextBack;
                break;
            case Ask.Clockwise:
                lap.Dir = 1;
                break;
            case Ask.Capture when option == 1:
                TakeColumn(pits, game, ref lap);
                break;
            case Ask.Capture:
                lap.Ask = Ask.Retreat;
                break;
            case Ask.Retreat:
                if (option == 1)
                {
                    pits[o + game.Width + lap.Last] += pits[o + game.Width - 1 - lap.Last];
                    pits[o + game.Width - 1 - lap.Last] = 0;
                }
                Relay(pits, game, ref lap);
                break;
            case Ask.Pick:
                // Nsolo counts the seeds still to take, Tchouba the pits still to empty.
                int taken = game.Set == Set.Nsolo ? Math.Min(lap.Picks, pits[o + option]) : pits[o + option];
                lap.Captured += taken;
                pits[o + option] -= taken;
                lap.Picks -= game.Set == Set.Nsolo ? taken : 1;
                if (lap.Picks > 0 && Fullest(pits, 1 - lap.Player, game) >= 0) lap.Ask = Ask.Pick;
                break;
        }
    }

    private static Lap ReadLap(Board board) => new()
    {
        Ask = AskNow(board), Player = At(board, Keep.Sower), Start = At(board, Keep.Start), Dir = At(board, Keep.Dir) == 2 ? -1 : 1, LapStart = At(board, Keep.LapStart),
        Next = At(board, Keep.Next), NextBack = At(board, Keep.NextBack), Hand = At(board, Keep.Hand), Last = At(board, Keep.Last), Captured = At(board, Keep.Captured),
        Laps = At(board, Keep.Laps), Sown = At(board, Keep.Sown), Columns = At(board, Keep.Columns), Picks = At(board, Keep.Picks),
    };

    /// <summary>Writes the pits and the lap back, and hands over the turn if it is finished.</summary>
    private static void Write(Board board, int[] pits, Lap lap)
    {
        var game = GameOf(board);
        for (int q = 0; q < 2; q++) for (int j = 0; j < game.Pits; j++) SetPit(board, CellOf(game, q, j), pits[q * game.Pits + j]);
        foreach (var (what, n) in new[]
        {
            (Keep.Ask, (int)lap.Ask), (Keep.Sower, lap.Player), (Keep.Start, lap.Start), (Keep.Dir, lap.Dir < 0 ? 2 : 1), (Keep.LapStart, lap.LapStart), (Keep.Next, lap.Next),
            (Keep.NextBack, lap.NextBack), (Keep.Hand, lap.Hand), (Keep.Last, lap.Last), (Keep.Captured, lap.Captured), (Keep.Laps, lap.Laps), (Keep.Sown, lap.Sown),
            (Keep.Columns, lap.Columns), (Keep.Picks, lap.Picks),
        }) Put(board, what, n);
        if (lap.Ask != Ask.None)
        {
            Put(board, Keep.Turn, lap.Ask == Ask.Retreat ? 1 - lap.Player : lap.Player);
            return;
        }
        Put(board, Keep.Turn, 1 - lap.Player);
        Put(board, Keep.Turns, At(board, Keep.Turns) + 1);
        if (lap.Captured > 0) Put(board, Keep.CapturingX + lap.Player, At(board, Keep.CapturingX + lap.Player) + 1);
        var win = SpecialWin(game, lap.Columns, At(board, Keep.CapturingX + lap.Player), At(board, Keep.CapturingO - lap.Player));
        if (win != Special.None) { Put(board, Keep.Win, (int)win); Put(board, Keep.WonBy, lap.Player + 1); }
    }

    /// <summary>Omweso's ways of winning at a stroke.</summary>
    public enum Special
    {
        None = 0,
        /// <summary>Captures at both ends of the board in one turn ("two heads").</summary>
        EmitweEbiri,
        /// <summary>Captures in two turns before the other player has captured at all.</summary>
        Akakyala,
        /// <summary>Captures in every column in one turn.</summary>
        Akawumbi,
    }

    private static Special SpecialWin(Game game, int columns, int mine, int theirs) =>
        game is not { Set: Set.Omweso, Full: true } || columns == 0 ? Special.None
        : columns == (1 << game.Width) - 1 ? Special.Akawumbi
        : (columns & 1) == 1 && (columns >> (game.Width - 1) & 1) == 1 ? Special.EmitweEbiri
        : mine >= 2 && theirs == 0 ? Special.Akakyala : Special.None;

    // ── Moves ───────────────────────────────────────────────────────

    public static Ask AskNow(Board board) => (Ask)At(board, Keep.Ask);
    private static int InHand(Board board, int p) => At(board, Keep.InHandX + p);

    private bool Turn(Board board, Player player) =>
        IsValidBoard(board) && player is Player.X or Player.O && ToMove(board) == player && CheckResult(board) == GameResult.InProgress;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!Turn(board, player)) return [];
        int p = player == Player.X ? 0 : 1;
        var game = GameOf(board);
        return AskNow(board) switch
        {
            Ask.None => Starts(Read(board), p, game).Select(st => CellOf(game, p, st.K)).Distinct().ToList(),
            Ask.Pick => [-1],
            Ask.Arrange => InHand(board, p) > 0 ? [-1] : [ReadyFrom],
            Ask.Layout => [LayoutFrom, LayoutFrom + 1, LayoutFrom + 2],
            _ => [OptionFrom, OptionFrom + 1],
        };
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!Turn(board, player)) return [];
        int p = player == Player.X ? 0 : 1;
        var game = GameOf(board);
        switch (AskNow(board))
        {
            case Ask.None:
                if (PitOf(game, from) is not { } pit || pit.Player != p) return [];
                return Starts(Read(board), p, game).Where(st => st.K == pit.K).Select(st => CellOf(game, p, Wrap(game, st.K + st.Dir))).ToList();
            case Ask.Pick:
                return from == -1 ? Enumerable.Range(0, game.Pits).Select(k => CellOf(game, 1 - p, k)).Where(c => board.GetCount(c) > 0).ToList() : [];
            case Ask.Arrange:
                if (from == -1) return InHand(board, p) > 0 ? Enumerable.Range(0, game.Pits).Select(k => CellOf(game, p, k)).ToList() : [];
                return from switch
                {
                    ReadyFrom => InHand(board, p) == 0,
                    TakeUpFrom => InHand(board, p) < 32,
                    BatchFrom + 1 or BatchFrom + 4 or BatchFrom + 8 => InHand(board, p) > 0,
                    _ => from >= LayoutFrom && from < LayoutFrom + Layouts,
                } ? [0] : [];
            case Ask.Layout:
                return from >= LayoutFrom && from < LayoutFrom + 3 ? [0] : [];
            default:
                return from is OptionFrom or OptionFrom + 1 ? [0] : [];
        }
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        int p = player == Player.X ? 0 : 1;
        var game = GameOf(board);
        var ask = AskNow(board);
        if (ask is Ask.Arrange or Ask.Layout) { PutOut(board, game, ask, from, to, p); return; }
        var pits = Read(board);
        Lap lap;
        if (ask == Ask.None)
        {
            int k = PitOf(game, from)!.Value.K;
            lap = Begin(pits, p, game, k, PitOf(game, to)!.Value.K == Wrap(game, k + 1) ? 1 : -1);
        }
        else
        {
            lap = ReadLap(board);
            Choose(pits, game, ref lap, ask == Ask.Pick ? PitOf(game, to)!.Value.K : from - OptionFrom);
        }
        Run(pits, game, ref lap, pause: game.Full);
        Write(board, pits, lap);
    }

    /// <summary>A move before the first turn: putting out seeds.</summary>
    private static void PutOut(Board board, Game game, Ask ask, int from, int to, int p)
    {
        var hand = Keep.InHandX + p;
        if (from == -1)
        {
            int n = Math.Min(At(board, hand), At(board, Keep.Batch));
            SetPit(board, to, board.GetCount(to) + n);
            Put(board, hand, At(board, hand) - n);
            return;
        }
        if (from is > BatchFrom and < LayoutFrom) { Put(board, Keep.Batch, from - BatchFrom); return; }
        if (from != ReadyFrom)
        {
            var pits = from == TakeUpFrom ? new int[16] : Layout(from - LayoutFrom);
            for (int k = 0; k < game.Pits; k++) SetPit(board, CellOf(game, p, k), pits[k]);
            Put(board, hand, from == TakeUpFrom ? 32 : 0);
            if (ask == Ask.Arrange) return; // it can still be changed
        }
        // Ready: the other player puts theirs out, or the first turn begins.
        Put(board, Keep.Turn, 1 - p);
        if (p == 1) Put(board, Keep.Ask, (int)Ask.None);
        else if (ask == Ask.Arrange) Put(board, Keep.Batch, 4);
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!Turn(board, player)) return [];
        int p = player == Player.X ? 0 : 1;
        var lap = ReadLap(board);
        switch (lap.Ask)
        {
            case Ask.Clockwise:
                return [new("Turn clockwise and capture", OptionFrom + 1, 0, Primary: true), new("Go on counter-clockwise", OptionFrom, 0)];
            case Ask.Capture:
                return [new($"Take the {Facing(board, lap)} seeds", OptionFrom + 1, 0, Primary: true), new("Ndahise: leave them and sow on", OptionFrom, 0)];
            case Ask.Retreat:
                return [new("Ndakubye: move them back", OptionFrom + 1, 0, Primary: true), new("Leave them", OptionFrom, 0)];
            case Ask.Layout:
                return [new("4 in each outer pit", LayoutFrom, 0, Primary: true), new("2 in every pit", LayoutFrom + 1, 0), new("4 in each inner pit", LayoutFrom + 2, 0)];
            case Ask.Arrange:
                var actions = new List<GameAction>();
                if (InHand(board, p) == 0) actions.Add(new("Ready", ReadyFrom, 0, Primary: true));
                else
                {
                    foreach (int n in new[] { 1, 4, 8 }) if (At(board, Keep.Batch) != n) actions.Add(new($"Drop {n} at a time", BatchFrom + n, 0));
                    actions.Add(new("4 in each outer pit", LayoutFrom, 0));
                    actions.Add(new("2 in every pit", LayoutFrom + 1, 0));
                }
                if (InHand(board, p) < 32) actions.Add(new("Take them all back up", TakeUpFrom, 0));
                return actions;
            default:
                return [];
        }
    }

    private static int Facing(Board board, Lap lap)
    {
        var game = GameOf(board);
        return board.GetCount(CellOf(game, 1 - lap.Player, game.Width - 1 - lap.Last)) + board.GetCount(CellOf(game, 1 - lap.Player, game.Width + lap.Last));
    }

    // ── Result ──────────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        if (At(board, Keep.WonBy) is var won and > 0) return won == 1 ? GameResult.XWins : GameResult.OWins;
        if (AskNow(board) != Ask.None) return GameResult.InProgress;
        int p = At(board, Keep.Turn);
        if (Starts(Read(board), p, GameOf(board)).Count == 0) return p == 0 ? GameResult.OWins : GameResult.XWins;
        if (At(board, Keep.Turns) >= DrawAfter) return GameResult.Draw;
        return GameResult.InProgress;
    }

    public string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (!IsValidBoard(board) || At(board, Keep.WonBy) is not (var won and > 0)) return null;
        string who = name(PlayerOf(won - 1));
        return (Special)At(board, Keep.Win) switch
        {
            Special.Akawumbi => $"Akawumbi: {who} captured in every column in one turn.",
            Special.EmitweEbiri => $"Emitwe-ebiri, two heads: {who} captured at both ends of the board in one turn.",
            _ => $"Akakyala: {who} captured in two turns before the other side had captured at all.",
        };
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Notation and prompts ────────────────────────────────────────

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        var game = GameOf(before);
        var lap = ReadLap(before);
        int n = before.Size;
        string text;
        int already = lap.Ask == Ask.None ? 0 : lap.Captured;
        switch (lap.Ask)
        {
            case Ask.Arrange or Ask.Layout:
                if (from == -1) return $"puts {after.GetCount(to) - before.GetCount(to)} in {PitName(to, n)}";
                if (from == ReadyFrom) return "is ready";
                if (from == TakeUpFrom) return "takes the seeds back up";
                if (from is > BatchFrom and < LayoutFrom) return $"will drop {from - BatchFrom} at a time";
                return "puts out " + (from - LayoutFrom) switch { 0 => "4 in each outer pit", 1 => "2 in every pit", 2 => "4 in each inner pit", _ => "all 32 seeds" };
            case Ask.Clockwise: text = from == OptionFrom + 1 ? "turns clockwise" : "goes on counter-clockwise"; break;
            case Ask.Capture: text = from == OptionFrom + 1 ? "takes the seeds" : "ndahise: leaves them"; break;
            case Ask.Retreat: text = from == OptionFrom + 1 ? "ndakubye: moves the seeds back" : "leaves the seeds where they are"; break;
            case Ask.Pick: text = $"{(game.Set == Set.Nsolo ? "takes from" : "empties")} {PitName(to, n)} as well"; break;
            default:
                if (PitOf(game, from) is not { } pit || PitOf(game, to) is not { } next) return null;
                if (game.Set == Set.Mangola && At(before, Keep.Turns) < 2) return $"moves every other pit's seeds one pit on, starting with {PitName(from, n)}";
                text = $"{PitName(from, n)}{(next.K == Wrap(game, pit.K + 1) ? "" : ", clockwise")}: sows {before.GetCount(from)}";
                break;
        }
        var end = ReadLap(after);
        if (lap.Ask == Ask.None && end.Laps > 1) text += $" in {end.Laps} laps";
        if (end.Captured > already) text += $", captures {end.Captured - already}";
        if (end.Capped) text += " (stopped at 2,000 seeds)";
        return text;
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || ToMove(board) != toMove || CheckResult(board) != GameResult.InProgress) return null;
        int p = toMove == Player.X ? 0 : 1;
        var game = GameOf(board);
        var lap = ReadLap(board);
        string seeds = $"Seeds: yours {Seeds(board, p)}, theirs {Seeds(board, 1 - p)}. ";
        switch (lap.Ask)
        {
            case Ask.Arrange:
                return InHand(board, p) == 0
                    ? "All 32 of your seeds are out. Press Ready, or take them back up."
                    : $"Put out your 32 seeds however you like: click your pits, {Counted.Of(At(board, Keep.Batch), "seed")} at a time. {InHand(board, p)} left in hand.";
            case Ask.Layout: return "Choose how to put out your 32 seeds.";
            case Ask.Clockwise: return seeds + $"You have {lap.Hand} seeds in hand. Sowing them clockwise would capture: turn, or go on?";
            case Ask.Capture: return seeds + "Your last seed can capture the two pits it faces. Take them, or pass and sow on?";
            case Ask.Retreat: return seeds + $"They left your seeds in {PitName(CellOf(game, p, game.Width - 1 - lap.Last), board.Size)}. You may move them to the pit behind before they sow on.";
            case Ask.Pick when game.Set == Set.Nsolo: return seeds + $"Take {lap.Picks} more {(lap.Picks == 1 ? "seed" : "seeds")}: pick the pit to take from. A pit with fewer gives all it has, and you pick again.";
            case Ask.Pick: return seeds + $"Pick {(lap.Picks == 2 ? "two more of their pits" : "one more of their pits")} to empty.";
        }
        if (game.Set == Set.Mangola && At(board, Keep.Turns) < 4)
            return seeds + (At(board, Keep.Turns) < 2
                ? "First turn: pick any pit, then the pit next to it counter-clockwise. Its seeds and those of every other pit move one pit on."
                : "Second turn: start from an end of either of your rows. Pick it, then the pit next to it counter-clockwise.");
        string how = game.Set is Set.Tchouba or Set.Nsolo && !Enumerable.Range(0, game.Pits).Any(k => board.GetCount(CellOf(game, p, k)) >= 2)
            ? "No pit has two seeds, so move a single seed into an empty pit: pick it, then the pit after it."
            : "Pick a pit with two or more seeds, then the pit next to it counter-clockwise to sow.";
        if (Starts(Read(board), p, game).Any(st => st.Dir < 0))
            how += " From your four leftmost pits you may sow clockwise, when that captures.";
        return seeds + how;
    }

    // ── Computer player ─────────────────────────────────────────────
    //
    // Every turn is fully decided by its start pit and direction (and the choices on the way), so the computer
    // can play turns out exactly. Easy picks at random. Medium takes the turn that leaves it most seeds ahead.
    // Hard looks three turns deep (its own, the reply, its own again) with alpha-beta, scoring seeds and how
    // many moves each side has. Looking ahead, it takes it that every capture is made; a choice it has to
    // make itself it tries both ways. Arranging its seeds, it tries out a few dozen layouts.

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        int p = maximizer == Player.X ? 0 : 1;
        return Seeds(board, p) - Seeds(board, 1 - p);
    }

    private static int Score(int[] pits, int p, Game game)
    {
        int mine = 0, theirs = 0, L = game.Pits;
        for (int k = 0; k < L; k++) { mine += pits[p * L + k]; theirs += pits[(1 - p) * L + k]; }
        int myMoves = Starts(pits, p, game).Count, theirMoves = Starts(pits, 1 - p, game).Count;
        if (theirMoves == 0) return 10_000;
        if (myMoves == 0) return -10_000;
        return 10 * (mine - theirs) + myMoves - theirMoves;
    }

    /// <summary>The value of a position to <paramref name="me"/>; <paramref name="turns"/> holds how many turns each has captured in.</summary>
    private static int Search(int[] pits, (int X, int O) turns, int mover, int me, Game game, int depth, int alpha, int beta)
    {
        var starts = Starts(pits, mover, game);
        if (starts.Count == 0) return mover == me ? -10_000 - depth : 10_000 + depth;
        if (depth == 0) return Score(pits, me, game);
        bool max = mover == me;
        int best = max ? int.MinValue : int.MaxValue;
        foreach (var (k, dir) in starts)
        {
            var copy = (int[])pits.Clone();
            var outcome = Turn(copy, mover, game, k, dir);
            int v = After(copy, turns, mover, outcome, me, game, depth, alpha, beta);
            if (max) { best = Math.Max(best, v); alpha = Math.Max(alpha, v); }
            else { best = Math.Min(best, v); beta = Math.Min(beta, v); }
            if (beta <= alpha) break;
        }
        return best;
    }

    /// <summary>The value of the position a finished turn leaves, special wins included.</summary>
    private static int After(int[] pits, (int X, int O) turns, int mover, Outcome outcome, int me, Game game, int depth, int alpha, int beta)
    {
        if (outcome.Captured > 0) turns = mover == 0 ? (turns.X + 1, turns.O) : (turns.X, turns.O + 1);
        if (SpecialWin(game, outcome.Columns, mover == 0 ? turns.X : turns.O, mover == 0 ? turns.O : turns.X) != Special.None)
            return mover == me ? 10_000 + depth : -10_000 - depth;
        return Search(pits, turns, 1 - mover, me, game, depth - 1, alpha, beta);
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!Turn(board, player)) return null;
        int p = player == Player.X ? 0 : 1;
        var game = GameOf(board);
        var pits = Read(board);
        var lap = ReadLap(board);
        var turns = (At(board, Keep.CapturingX), At(board, Keep.CapturingO));
        int depth = difficulty != Difficulty.Hard ? 1 : game.Width > 16 ? 2 : 3; // the longest boards have too many turns to look further
        static int Encode(int from, int to) => (from + 1) * 10000 + to;

        // Every option as a move, with what it is worth.
        var options = new List<(int Move, Func<int> Worth)>();
        switch (lap.Ask)
        {
            case Ask.Arrange when InHand(board, p) == 0:
                return Encode(ReadyFrom, 0);
            case Ask.Arrange or Ask.Layout:
                if (difficulty == Difficulty.Easy) return Encode(LayoutFrom + _random.Next(3), 0);
                foreach (int i in Enumerable.Range(0, lap.Ask == Ask.Layout ? 3 : difficulty == Difficulty.Hard ? Layouts : 12))
                    options.Add((Encode(LayoutFrom + i, 0), () =>
                    {
                        var copy = (int[])pits.Clone();
                        Layout(i).CopyTo(copy, p * 16);
                        if (p == 0) Layout(0).CopyTo(copy, 16); // the other side isn't out yet: suppose the usual way
                        return Search(copy, turns, 0, p, game, Math.Min(depth, 2), int.MinValue, int.MaxValue);
                    }));
                break;
            case Ask.None:
                foreach (var (k, dir) in Starts(pits, p, game))
                    options.Add((Encode(CellOf(game, p, k), CellOf(game, p, Wrap(game, k + dir))), () =>
                    {
                        var copy = (int[])pits.Clone();
                        var outcome = Turn(copy, p, game, k, dir);
                        return After(copy, turns, p, outcome, p, game, depth, int.MinValue, int.MaxValue);
                    }));
                break;
            default:
                var choices = lap.Ask == Ask.Pick ? Enumerable.Range(0, game.Pits).Where(k => pits[(1 - p) * game.Pits + k] > 0) : [0, 1];
                foreach (int option in choices)
                    options.Add((lap.Ask == Ask.Pick ? Encode(-1, CellOf(game, 1 - p, option)) : Encode(OptionFrom + option, 0), () =>
                    {
                        var copy = (int[])pits.Clone();
                        var rest = lap;
                        Choose(copy, game, ref rest, option);
                        Run(copy, game, ref rest, pause: false);
                        return After(copy, turns, lap.Player, rest.Outcome, p, game, Math.Min(depth, 2), int.MinValue, int.MaxValue);
                    }));
                break;
        }
        if (options.Count == 0) return null;
        if (difficulty == Difficulty.Easy) return options[_random.Next(options.Count)].Move;
        var scored = options.Select(o => (o.Move, V: o.Worth())).ToList();
        int best = scored.Max(x => x.V);
        var pool = scored.Where(x => x.V == best).ToList();
        return pool[_random.Next(pool.Count)].Move;
    }
}
