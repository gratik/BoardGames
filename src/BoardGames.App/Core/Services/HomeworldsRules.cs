using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Homeworlds (John Cooper, 2001) for two to six: space empires made of 36 pyramids or more in four colours and three sizes.
/// Every colour is a power: yellow moves, green builds, blue trades, red takes ships over. Four of a colour in one
/// place can be blown up. A side with no ship at its homeworld when a turn ends has lost. With three or more the
/// aim is to knock out the empire that plays after yours, or to be the last one left.
/// <para>
/// The cells are counted in rows of 28, on a board of 41 × 41 (28 × 28 in games saved before five could play). Rows 0 to 14 are star systems (0 South's homeworld, 1 North's): columns 0 and 1 hold the
/// stars (count = kind + 1), then twelve cells of South's ships and twelve of North's, one a kind, whose count is how
/// many. West and East (homeworlds 2 and 3) keep their ships from row 17, 24 cells a system, so a game for three
/// or four has twelve systems at most. Five and six have fifteen: what has no place yet lies from row 28, two rows a system,
/// West and East (from system 12 on) in the first and Northwest and Southeast in the second. A kind is colour × 3 + size, sizes 0 to 2. Row 15 is the bank, and row 16 keeps the turn. All the rules
/// work on <see cref="Galaxy"/>, which reads the grid and writes it back.
/// </para>
/// </summary>
public sealed class HomeworldsRules : IGameRules, IHistoryAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions, IPositionHistoryRules, ICellLook, IPartnerships
{
    public GameType Type => GameType.Homeworlds;

    public const int Size = 28, BigSize = 41, Systems = 15, Kinds = 12, BankRow = 15, StateRow = 16, MoreShips = 17 * Size, FarShips = 28 * Size, CrowdedSystems = 12;
    public const int Red = 0, Yellow = 1, Green = 2, Blue = 3;
    /// <summary>Encoded "from" of choosing an action: + colour, or + 4 to sacrifice; of ending the turn; and of a catastrophe, + system × 4 + colour.</summary>
    public const int ActFrom = 200_000, EndFrom = 200_010, BoomFrom = 200_100;
    private const int Sacrifice = 5;

    public static readonly int[] PlayerCounts = [2, 3, 4, 5, 6];
    public static readonly string[] Variants = ["Knock out the empire that plays after you", "Last empire standing", "Good vs. Evil"];
    public const int Secret = 2;
    private const int DealCell = StateRow * Size + 8, RevealedCell = DealCell + 1;
    public static bool SecretGame(Board board) => IsValidBoard(board) && board.Players is >= 3 and <= 6 && board.Variant == Secret;
    public static bool Eliminated(Board board, Player seat) =>
        (board.GetCount(StateRow * Size + 6) & (1 << ((int)seat - 1))) != 0;

    public static Board PublicBoard(Board board)
    {
        var copy = board.Clone();
        copy.SetCount(DealCell, 0);
        return copy;
    }

    /// <summary>How long Hard may weigh the others' answers in a game with secret roles.</summary>
    public int RoleThinkMs { get; init; } = 700;

    private static bool Waiting(Board board) => SecretGame(board) && board.GetCount(DealCell) == 0;
    private int Deal() => TableGame.DealFrom + _random.Next(TableGame.Seeds);
    bool ICellLook.IsSecret(int cell) => cell == DealCell;

    // The seed selects one of the equally likely sets of Evil seats.
    public static int EvilMask(int players, int deal)
    {
        int[] sets = players switch
        {
            3 => [1, 2, 4],
            4 => [3, 5, 9, 6, 10, 12],
            _ => [.. Enumerable.Range(0, 1 << players).Where(m => int.PopCount(m) == players / 2)],
        };
        return sets[(deal - TableGame.DealFrom) % sets.Length];
    }

    public static string? Role(Board board, Player seat, Player viewer)
    {
        if (!SecretGame(board) || Waiting(board) || seat == Player.None || (int)seat > board.Players) return null;
        int bit = 1 << ((int)seat - 1);
        if (seat != viewer && (board.GetCount(RevealedCell) & bit) == 0) return null;
        return (EvilMask(board.Players, board.GetCount(DealCell)) & bit) == 0 ? "Good" : "Evil";
    }

    public bool ArePartners(Board board, Player a, Player b) =>
        SecretGame(board) && board.GetCount(StateRow * Size + 7) != 0 && Role(board, a, a) == "Good" && Role(board, b, b) == "Good";

    private static readonly string[] Empires = ["South", "North", "West", "East", "Northwest", "Southeast"];
    private const int Drawn = 9;

    /// <summary>A game for two ends in a draw after this many turns. Our own rule: the longest trial game that ended took far fewer.</summary>
    internal const int TurnLimit = 1000;

    private static readonly string[] Colours = ["red", "yellow", "green", "blue"];
    private static readonly string[] Sizes = ["small", "medium", "large"];
    private static readonly string[] Deeds = ["Attack", "Move", "Build", "Trade"];

    private readonly Random _random;
    public HomeworldsRules() : this(new Random()) { }
    public HomeworldsRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Depth == 1 && (board.Size == BigSize || board.Size == Size && board.Players <= 4);
    public static int Kind(int colour, int size) => colour * 3 + size;
    public static int StarCell(int system, int which = 0) => system * Size + which;
    public static int ShipCell(int system, int side, int kind) =>
        side < 2 ? system * Size + 2 + side * Kinds + kind
        : side < 4 && system < CrowdedSystems ? MoreShips + (system * 2 + side - 2) * Kinds + kind
        : FarShips + (system * 2 + (side - 2) / 2) * Size + 2 + side % 2 * Kinds + kind;
    public static int BankCell(int kind) => BankRow * Size + kind;
    private static bool IsMore(int cell) => cell >= MoreShips && cell < MoreShips + CrowdedSystems * 2 * Kinds;
    private static bool IsFar(int cell) => cell >= FarShips && cell < FarShips + Systems * 2 * Size;
    private static bool IsShip(int cell) => IsMore(cell) || (cell >= 0 && cell < Systems * Size || IsFar(cell)) && cell % Size is >= 2 and < 2 + 2 * Kinds;
    /// <summary>The system a ship or star cell belongs to.</summary>
    private static int SystemOf(int cell) => IsFar(cell) ? (cell - FarShips) / (2 * Size) : IsMore(cell) ? (cell - MoreShips) / (2 * Kinds) : cell / Size;
    private static bool IsStar(int cell) => cell >= 0 && cell < Systems * Size && cell % Size < 2;
    private static bool IsBank(int cell) => cell / Size == BankRow && cell % Size < Kinds;
    private static int KindOf(int shipCell) => IsMore(shipCell) ? (shipCell - MoreShips) % Kinds : (shipCell % Size - 2) % Kinds;
    private static int SideOf(int shipCell) => IsMore(shipCell) ? 2 + (shipCell - MoreShips) / Kinds % 2
        : (shipCell % Size - 2) / Kinds + (IsFar(shipCell) ? 2 + shipCell / Size % 2 * 2 : 0);
    private static Player PlayerOf(int side) => (Player)(side + 1);
    private static string KindName(int kind) => $"{Sizes[kind % 3]} {Colours[kind / 3]}";
    /// <summary>A system's name; <paramref name="homes"/> is how many of the first ones are homeworlds.</summary>
    public static string SystemName(int system, int homes = 2) => system < homes ? $"{Empires[system]}'s homeworld" : $"star {(char)('A' + system - 2)}";

    // ── The galaxy: everything there is, and all that can happen to it ──

    public sealed class Galaxy
    {
        /// <summary>Two stars a system, kind + 1.</summary>
        public readonly byte[] Stars = new byte[Systems * 2];
        public readonly byte[] Ships;
        public readonly byte[] Bank = new byte[Kinds];
        /// <summary>The side to act; what it is doing (colour + 1, 5 sacrificing, 0 undecided); sacrifice actions left; whether its action is done; pieces picked while setting up; whether the turn has only just begun.</summary>
        public int Side, Mode, Left, Done, Picks, Fresh;
        /// <summary>How many empires there are, how many systems fit, and whether only the last one standing wins.</summary>
        public readonly int Sides, Room;
        private readonly bool _last;
        /// <summary>With three or more: a bit for each empire knocked out, and who has won (1 to 6, 9 for no one).</summary>
        public int Out, Won, Revealed;
        private int _deal;
        public bool Roles => _deal != 0;
        public int Evil { get; private set; }
        // Search copies hold only the acting seat's information. Never resolve
        // a hypothetical knockout against the actual hidden assignment.
        public static Galaxy ForSearch(Board board)
        {
            if (!SecretGame(board)) return new Galaxy(board);
            var g = new Galaxy(board, publicOnly: true);
            foreach (var seat in PlayerTurns.InPlay(g.Sides))
                if (Role(board, seat, PlayerOf(g.Side)) == "Evil") g.Evil |= 1 << ((int)seat - 1);
            return g;
        }

        public void Assign(int deal)
        {
            _deal = deal;
            Evil = EvilMask(Sides, deal);
        }

        /// <summary>One piece of every kind for each player, and one more.</summary>
        public Galaxy(int sides = 2, bool last = false)
        {
            (Sides, Room, _last) = (sides, sides is 2 or 5 or 6 ? Systems : CrowdedSystems, last);
            Ships = new byte[Room * sides * Kinds];
            Array.Fill(Bank, (byte)(sides + 1));
        }

        public Galaxy(Galaxy g) : this(g.Sides, g._last)
        {
            g.Stars.CopyTo(Stars, 0); g.Ships.CopyTo(Ships, 0); g.Bank.CopyTo(Bank, 0);
            (Side, Mode, Left, Done, Picks, Fresh) = (g.Side, g.Mode, g.Left, g.Done, g.Picks, g.Fresh);
            (Out, Won) = (g.Out, g.Won);
            (_deal, Evil, Revealed) = (g._deal, g.Evil, g.Revealed);
        }

        public Galaxy(Board board, bool publicOnly = false) : this(Math.Clamp(board.Players, 2, 6), board.Variant == 1)
        {
            for (int s = 0; s < Room; s++)
            {
                for (int k = 0; k < 2; k++) Stars[s * 2 + k] = (byte)board.GetCount(StarCell(s, k));
                for (int side = 0; side < Sides; side++) for (int k = 0; k < Kinds; k++) Ship(s, side, k) = (byte)board.GetCount(ShipCell(s, side, k));
            }
            for (int k = 0; k < Kinds; k++) Bank[k] = (byte)board.GetCount(BankCell(k));
            int at = StateRow * Size;
            if (SecretGame(board) && !Waiting(board))
            {
                if (publicOnly) _deal = -1;
                else Assign(board.GetCount(DealCell));
                Revealed = board.GetCount(RevealedCell);
            }
            Side = Math.Clamp((int)board[at] - 1, 0, Sides - 1);
            (Mode, Left, Done, Picks, Fresh) = (board.GetCount(at + 1), board.GetCount(at + 2), board.GetCount(at + 3), board.GetCount(at + 4), board.GetCount(at + 5));
            (Out, Won) = (board.GetCount(at + 6), board.GetCount(at + 7));
        }

        public void Write(Board board)
        {
            void Set(int cell, Player p, PieceType piece, int n)
            {
                board.MakeMove(cell, n > 0 ? p : Player.None, n > 0 ? piece : PieceType.None);
                board.SetCount(cell, n);
            }
            for (int s = 0; s < Room; s++)
            {
                // The later homeworlds lie where a smaller game has stars A to D: a queen or a king tells them apart.
                PieceType? home = s < 2 || s >= Sides ? null : s < 4 ? PieceType.Queen : PieceType.King;
                for (int k = 0; k < 2; k++) Set(StarCell(s, k), Player.None, home ?? PieceType.Rook, Stars[s * 2 + k]);
                for (int side = 0; side < Sides; side++) for (int k = 0; k < Kinds; k++) Set(ShipCell(s, side, k), PlayerOf(side), home ?? PieceType.Pawn, Ship(s, side, k));
            }
            for (int k = 0; k < Kinds; k++) Set(BankCell(k), Player.None, PieceType.Mark, Bank[k]);
            int at = StateRow * Size;
            board.SetCount(DealCell, _deal);
            board.SetCount(RevealedCell, Revealed);
            board.MakeMove(at, PlayerOf(Side), PieceType.None);
            foreach (var (n, i) in new[] { Mode, Left, Done, Picks, Fresh, Out, Won }.Select((n, i) => (n, i))) board.SetCount(at + 1 + i, n);
        }

        public ref byte Ship(int system, int side, int kind) => ref Ships[(system * Sides + side) * Kinds + kind];

        public bool Settled => Picks == 3 * Sides;
        public bool IsOut(int side) => (Out >> side & 1) != 0;
        public bool Exists(int s) => Stars[s * 2] > 0;

        public bool Has(int s, int side)
        {
            for (int k = 0; k < Kinds; k++) if (Ship(s, side, k) > 0) return true;
            return false;
        }

        public bool HasColour(int s, int side, int colour) =>
            Ship(s, side, colour * 3) + Ship(s, side, colour * 3 + 1) + Ship(s, side, colour * 3 + 2) > 0;

        private bool Lends(int s, int colour) => (Stars[s * 2] + 2) / 3 - 1 == colour && Stars[s * 2] > 0 || Stars[s * 2 + 1] > 0 && (Stars[s * 2 + 1] + 2) / 3 - 1 == colour;

        public bool HasPower(int s, int side, int colour) => Lends(s, colour) || HasColour(s, side, colour);

        /// <summary>The largest ship a side has at a system (0 to 2), or -1.</summary>
        public int Largest(int s, int side)
        {
            for (int size = 2; size >= 0; size--) for (int c = 0; c < 4; c++) if (Ship(s, side, c * 3 + size) > 0) return size;
            return -1;
        }

        /// <summary>How many pieces of a colour are at a system, stars and both sides' ships.</summary>
        public int Crowd(int s, int colour)
        {
            int n = 0;
            for (int k = 0; k < 2; k++) if (Stars[s * 2 + k] > 0 && (Stars[s * 2 + k] - 1) / 3 == colour) n++;
            for (int k = colour * 3; k < colour * 3 + 3; k++) for (int side = 0; side < Sides; side++) n += Ship(s, side, k);
            return n;
        }

        private static bool Clash(byte a, byte b) => a > 0 && b > 0 && (a - 1) % 3 == (b - 1) % 3;
        public bool Linked(int a, int b) => !Clash(Stars[a * 2], Stars[b * 2]) && !Clash(Stars[a * 2], Stars[b * 2 + 1])
            && !Clash(Stars[a * 2 + 1], Stars[b * 2]) && !Clash(Stars[a * 2 + 1], Stars[b * 2 + 1]);
        internal bool LinkedTo(int a, int kind) => !Clash(Stars[a * 2], (byte)(kind + 1)) && !Clash(Stars[a * 2 + 1], (byte)(kind + 1));

        /// <summary>
        /// The moves a colour allows: anywhere with a ship once one has been sacrificed for it, else where the
        /// colour is at hand. <paramref name="once"/> leaves out clicks that come to the same thing.
        /// </summary>
        public void Deeds(int colour, bool anywhere, List<(int From, int To)> into, bool once = false)
        {
            int side = Side, spare = -1;
            for (int s = Sides; s < Room && spare < 0; s++) if (!Exists(s)) spare = s;
            for (int s = 0; s < Room; s++)
            {
                if (!Exists(s) || !Has(s, side) || !(anywhere || HasPower(s, side, colour))) continue;
                switch (colour)
                {
                    case Red:
                        int most = Largest(s, side);
                        for (int foe = 0; foe < Sides; foe++)
                            for (int k = 0; k < Kinds && foe != side; k++) if (Ship(s, foe, k) > 0 && k % 3 <= most) into.Add((-1, ShipCell(s, foe, k)));
                        break;
                    case Yellow:
                        for (int k = 0; k < Kinds; k++)
                        {
                            if (Ship(s, side, k) == 0) continue;
                            for (int t = 0; t < Room; t++) if (t != s && Exists(t) && Linked(s, t)) into.Add((ShipCell(s, side, k), StarCell(t)));
                            if (spare >= 0) for (int b = 0; b < Kinds; b++) if (Bank[b] > 0 && LinkedTo(s, b)) into.Add((ShipCell(s, side, k), BankCell(b)));
                        }
                        break;
                    case Green:
                        for (int c = 0; c < 4; c++)
                        {
                            if (Bank[c * 3] + Bank[c * 3 + 1] + Bank[c * 3 + 2] == 0) continue;
                            for (int k = c * 3; k < c * 3 + 3; k++) if (Ship(s, side, k) > 0) { into.Add((-1, ShipCell(s, side, k))); if (once) break; }
                        }
                        break;
                    default:
                        for (int k = 0; k < Kinds; k++)
                            if (Ship(s, side, k) > 0) for (int c = 0; c < 4; c++) if (c != k / 3 && Bank[c * 3 + k % 3] > 0) into.Add((ShipCell(s, side, k), BankCell(c * 3 + k % 3)));
                        break;
                }
            }
        }

        public void Do(int colour, int from, int to)
        {
            Fresh = 0;
            int s = SystemOf(from >= 0 ? from : to);
            switch (colour)
            {
                case Red:
                    Ship(s, SideOf(to), KindOf(to))--;
                    Ship(s, Side, KindOf(to))++;
                    break;
                case Yellow:
                    int kind = KindOf(from), t = to / Size;
                    if (IsBank(to))
                    {
                        for (t = Sides; Exists(t);) t++;
                        Stars[t * 2] = (byte)(to % Size + 1);
                        Bank[to % Size]--;
                    }
                    Ship(s, Side, kind)--;
                    Ship(t, Side, kind)++;
                    Tidy(s);
                    break;
                case Green:
                    int k = KindOf(to) / 3 * 3;
                    while (Bank[k] == 0) k++;
                    Bank[k]--;
                    Ship(s, Side, k)++;
                    break;
                default:
                    Ship(s, Side, KindOf(from))--; Bank[KindOf(from)]++;
                    Ship(s, Side, to % Size)++; Bank[to % Size]--;
                    break;
            }
            if (Left > 0) Left--;
            if (Left == 0) Done = 1;
        }

        public void GiveUp(int shipCell)
        {
            Fresh = 0;
            int kind = KindOf(shipCell);
            Ship(SystemOf(shipCell), Side, kind)--;
            Bank[kind]++;
            (Mode, Left) = (kind / 3 + 1, kind % 3 + 1);
            Tidy(SystemOf(shipCell));
        }

        /// <summary>Blows up everything of one colour at a system.</summary>
        public void Boom(int s, int colour)
        {
            Fresh = 0;
            for (int k = colour * 3; k < colour * 3 + 3; k++)
                Return(s, k);
            for (int i = 0; i < 2; i++)
                if (Stars[s * 2 + i] is var star and > 0 && (star - 1) / 3 == colour) { Bank[star - 1]++; Stars[s * 2 + i] = 0; }
            if (Stars[s * 2] == 0) (Stars[s * 2], Stars[s * 2 + 1]) = (Stars[s * 2 + 1], 0);
            Tidy(s);
        }

        private void Return(int s, int kind)
        {
            for (int side = 0; side < Sides; side++) { Bank[kind] += Ship(s, side, kind); Ship(s, side, kind) = 0; }
        }

        /// <summary>Ships with no star are lost, and a star with no ships goes back to the bank (a homeworld waits for the end of the turn).</summary>
        private void Tidy(int s)
        {
            if (!Exists(s))
                for (int k = 0; k < Kinds; k++) Return(s, k);
            else if ((s >= Sides || IsOut(s)) && !Enumerable.Range(0, Sides).Any(side => Has(s, side)))
                for (int i = 0; i < 2; i++) if (Stars[s * 2 + i] > 0) { Bank[Stars[s * 2 + i] - 1]++; Stars[s * 2 + i] = 0; }
        }

        public List<int> Booms()
        {
            var list = new List<int>();
            for (int s = 0; s < Room; s++) for (int c = 0; c < 4; c++) if (Crowd(s, c) >= 4) list.Add(s * 4 + c);
            return list;
        }

        public void EndTurn()
        {
            if (Sides > 2 && Settled) KnockOut();
            int next = After(Side);
            (Side, Mode, Left, Done, Fresh) = (next, 0, 0, 0, 1);
        }

        /// <summary>The next empire still in the game: also the one to knock out, in the game where that wins.</summary>
        public int After(int side)
        {
            int next = (side + 1) % Sides;
            while (next != side && IsOut(next)) next = (next + 1) % Sides;
            return next;
        }

        /// <summary>
        /// Whoever has no ship at home when a turn ends is out; their other ships stay where they are. Knocking out the
        /// empire after yours wins in the standard game. Secret roles instead resolve all losses together.
        /// </summary>
        private void KnockOut()
        {
            int target = After(Side), lost = 0;
            for (int side = 0; side < Sides; side++) if (!IsOut(side) && !Alive(side)) lost |= 1 << side;
            if (lost == 0) return;
            Out |= lost;
            for (int side = 0; side < Sides; side++) if ((lost >> side & 1) != 0 && Exists(side)) Tidy(side);
            var left = Enumerable.Range(0, Sides).Where(side => !IsOut(side)).ToList();
            if (_deal == -1) return;
            if (Roles)
            {
                int actor = 1 << Side;
                Revealed |= lost | actor;
                if ((Evil & actor) != 0 && (lost & ~actor) != 0) Won = Side + 1;
                else if ((Evil & ~Out) == 0) Won = Enumerable.Range(0, Sides).First(s => (Evil & (1 << s)) == 0) + 1;
                else if (left.Count == 1) Won = Drawn;
                return;
            }
            Won = left.Count == 0 ? Drawn : left.Count == 1 ? left[0] + 1 : !_last && !IsOut(Side) && IsOut(target) ? Side + 1 : 0;
        }

        public bool LastOneWins => _last;
        public bool Alive(int side) => !IsOut(side) && Exists(side) && Has(side, side);
    }

    // ── The rules ───────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (IsValidBoard(board)) new Galaxy(Math.Clamp(board.Players, 2, 6)).Write(board);
    }

    private static List<(int From, int To)> Options(Galaxy g)
    {
        var list = new List<(int From, int To)>();
        if (g.Won != 0) return list;
        if (!g.Settled)
        {
            // Two stars, then a large ship.
            for (int k = 0; k < Kinds; k++) if (g.Bank[k] > 0 && (g.Picks % 3 < 2 || k % 3 == 2)) list.Add((-1, BankCell(k)));
            return list;
        }
        if (g.Done == 0)
        {
            if (g.Left == 0)
            {
                for (int c = 0; c < 4; c++)
                {
                    var can = new List<(int, int)>();
                    g.Deeds(c, false, can, true);
                    if (can.Count > 0) list.Add((ActFrom + c, 0));
                }
                list.Add((ActFrom + 4, 0));
            }
            if (g.Mode is >= 1 and <= 4) g.Deeds(g.Mode - 1, g.Left > 0, list);
            else if (g.Mode == Sacrifice)
                for (int s = 0; s < g.Room; s++) for (int k = 0; k < Kinds; k++) if (g.Ship(s, g.Side, k) > 0) list.Add((-1, ShipCell(s, g.Side, k)));
        }
        foreach (int b in g.Booms()) list.Add((BoomFrom + b, 0));
        list.Add((EndFrom, 0));
        return list;
    }

    private static void Play(Galaxy g, int from, int to)
    {
        if (!g.Settled)
        {
            int k = to % Size, which = g.Picks % 3;
            g.Bank[k]--;
            if (which < 2) g.Stars[g.Side * 2 + which] = (byte)(k + 1);
            else g.Ship(g.Side, g.Side, k)++;
            if (++g.Picks % 3 == 0) g.EndTurn();
            return;
        }
        if (from == EndFrom) { g.EndTurn(); return; }
        if (from >= BoomFrom) g.Boom((from - BoomFrom) / 4, (from - BoomFrom) % 4);
        else if (from >= ActFrom) { g.Mode = from - ActFrom + 1; g.Fresh = 0; return; }
        else if (g.Mode == Sacrifice) { g.GiveUp(to); return; }
        else g.Do(g.Mode - 1, from, to);
        if (g.Done == 1 && g.Booms().Count == 0) g.EndTurn();
    }

    private static bool CanAct(Board board, Player p) => IsValidBoard(board) && p != Player.None && board[StateRow * Size] == p;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        !IsValidBoard(board) || !CanAct(board, player) ? [] : Waiting(board) ? [Deal()] : [.. Options(new Galaxy(board)).Select(m => m.From).Distinct()];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        !IsValidBoard(board) || !CanAct(board, player) ? [] :
        Waiting(board) ? from is >= TableGame.DealFrom and < TableGame.DealFrom + TableGame.Seeds ? [0] : [] :
        [.. Options(new Galaxy(board)).Where(m => m.From == from).Select(m => m.To)];

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That can't be done now.");
        var g = new Galaxy(board);
        if (Waiting(board)) g.Assign(from);
        else Play(g, from, to);
        g.Write(board);
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!IsValidBoard(board) || !CanAct(board, player)) return [];
        var g = new Galaxy(board);
        if (Waiting(board)) return [new GameAction("Deal roles", Deal(), 0, Primary: true)];
        if (!g.Settled) return [];
        var list = new List<GameAction>();
        foreach (var (from, _) in Options(g))
        {
            if (from >= BoomFrom) list.Add(new GameAction($"💥 Blow up {Colours[(from - BoomFrom) % 4]} at {SystemName((from - BoomFrom) / 4, g.Sides)}", from, 0));
            else if (from == EndFrom) list.Add(new GameAction(g.Done == 1 || g.Left > 0 ? "End turn" : "Pass", EndFrom, 0));
            else if (from == ActFrom + 4) list.Add(new GameAction("Sacrifice a ship", from, 0, g.Mode == Sacrifice));
            else if (from >= ActFrom) list.Add(new GameAction(Deeds[from - ActFrom], from, 0, g.Mode == from - ActFrom + 1));
        }
        return list;
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        var g = new Galaxy(board);
        if (g.Sides > 2) return g.Won == 0 ? GameResult.InProgress : g.Won == Drawn ? GameResult.Draw : PlayerOf(g.Won - 1).WinFor();
        if (!g.Settled || g.Fresh == 0) return GameResult.InProgress;
        bool x = g.Alive(0), o = g.Alive(1);
        return x && o ? GameResult.InProgress : x ? GameResult.XWins : o ? GameResult.OWins : GameResult.Draw;
    }

    public (GameResult Result, string Reason)? CheckHistory(IReadOnlyList<Board> positions, Player toMove)
    {
        if (positions.Count == 0 || !IsValidBoard(positions[^1])) return null;
        var result = CheckResult(positions[^1]);
        if (result != GameResult.InProgress && positions[^1].Players > 2)
        {
            var end = new Galaxy(positions[^1]);
            if (end.Roles) return (result, result == GameResult.Draw ? "Only one Evil empire remains without a victim"
                : (end.Evil & (1 << (end.Won - 1))) == 0 ? "All Evil empires are out" : "Evil eliminated another empire");
            return (result, result == GameResult.Draw ? "Every homeworld is lost"
                : $"{string.Join(" and ", Enumerable.Range(0, end.Sides).Where(end.IsOut).Select(s => Empires[s]))} {(int.PopCount(end.Out) == 1 ? "is" : "are")} knocked out");
        }
        if (result != GameResult.InProgress) return (result, result == GameResult.Draw ? "Both homeworlds are lost" : $"{(result == GameResult.XWins ? "North" : "South")} has no ship left at its homeworld");
        // Turns take a varying number of clicks, so only the starts of turns are compared.
        var now = positions[^1];
        if (now.GetCount(StateRow * Size + 5) == 0) return null;
        int seen = 0;
        foreach (var b in positions) if (b[StateRow * Size] == now[StateRow * Size] && Enumerable.Range(0, now.CellCount).All(i => b.GetCount(i) == now.GetCount(i) && b[i] == now[i])) seen++;
        if (seen >= 3) return (GameResult.Draw, "The same position three times");
        return now.Players == 2 && positions.Count(b => b.GetCount(StateRow * Size + 5) == 1) > TurnLimit
            ? (GameResult.Draw, $"No winner after {TurnLimit / 2} turns each") : null;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── The computer ────────────────────────────────────────────────

    private const int Win = 1_000_000;
    private static readonly int[] ShipWorth = [100, 170, 260];

    /// <summary>How well things stand for a side: its fleet, its spread of colours, and how safe each homeworld is.</summary>
    private static int Standing(Galaxy g, int side)
    {
        if (g.Roles) return RoleStanding(g, side);
        if (g.Sides > 2) return StandingOfMany(g, side);
        bool me = g.Alive(side), them = g.Alive(1 - side);
        if (!me || !them) return me ? Win : them ? -Win : 0;
        return HalfOf(g, side) - HalfOf(g, 1 - side);
    }

    /// <summary>
    /// The same with three or four. An empire just emptied counts as gone, which wins if it is the one to beat or the
    /// last. The one to beat matters most, and next the one who is after you.
    /// </summary>
    private static int StandingOfMany(Galaxy g, int side)
    {
        if (g.Won != 0) return g.Won == side + 1 ? Win : g.Won == Drawn ? 0 : -Win;
        var left = Enumerable.Range(0, g.Sides).Where(g.Alive).ToList();
        if (left.Count == 0) return 0;
        if (!left.Contains(side)) return -Win;
        int target = g.After(side);
        if (left.Count == 1 || !g.LastOneWins && g.Side == side && !left.Contains(target)) return Win;
        int score = HalfOf(g, side) * 2;
        foreach (int foe in left)
            if (foe != side) score -= HalfOf(g, foe) * (g.LastOneWins || foe == target ? 3 : g.After(foe) == side ? 2 : 1) / 3;
        return score + (g.Sides - left.Count) * (g.LastOneWins ? 900 : 0);
    }

    private static int Safety(Galaxy g, int side)
    {
        int score = 0;
        for (int colour = 0; colour < 4; colour++)
        {
            if (g.Crowd(side, colour) >= 4) score -= 2000;
            else if (g.Crowd(side, colour) == 3) score -= 140;
        }
        int guards = 0;
        for (int k = 0; k < Kinds; k++) guards += g.Ship(side, side, k);
        if (guards > 1) score += 200;
        if (g.HasPower(side, side, Red)) score += 100;
        return score;
    }

    private static int RoleStanding(Galaxy g, int side)
    {
        bool evil = (g.Evil & (1 << side)) != 0;
        int score = HalfOf(g, side) * 2;
        for (int other = 0; other < g.Sides; other++)
        {
            if (other == side || g.IsOut(other)) continue;
            int bit = 1 << other;
            bool ally = !evil && (g.Revealed & bit) != 0 && (g.Evil & bit) == 0;
            if (!g.Alive(other))
            {
                if (evil) return Win;
                score += ally ? -8000 : 4000;
                continue;
            }
            // Invaders are more suspicious than empires that stayed home.
            bool invading = false;
            for (int home = 0; home < g.Sides; home++)
                if (home != other && !g.IsOut(home) && g.Has(home, other)) invading = true;
            int strength = HalfOf(g, other);
            score += ally ? strength / 2 : evil || invading ? -strength : -strength / 2;
            if (!ally && g.Has(other, side)) score += evil || invading ? 220 : 100;
        }
        return g.Alive(side) ? score : -Win;
    }

    private static int HalfOf(Galaxy g, int side)
    {
        int score = 0, colours = 0, reach = 0;
        for (int s = 0; s < g.Room; s++)
        {
            if (!g.Exists(s) || !g.Has(s, side)) continue;
            int most = g.Largest(s, side), theirs = -1;
            for (int foe = 0; foe < g.Sides; foe++)
                if (foe != side && !g.IsOut(foe) && (theirs = Math.Max(theirs, g.HasPower(s, foe, Red) ? g.Largest(s, foe) : -1)) == 2) break;
            bool danger = theirs >= 0;
            reach++;
            for (int k = 0; k < Kinds; k++)
            {
                int n = g.Ship(s, side, k);
                if (n == 0) continue;
                colours |= 1 << k / 3;
                int worth = ShipWorth[k % 3] * n;
                if (danger && theirs >= k % 3) worth = worth * 2 / 3;
                if (g.Crowd(s, k / 3) >= 4) worth /= 3; else if (g.Crowd(s, k / 3) == 3) worth = worth * 9 / 10;
                score += worth;
            }
            for (int c = 0; c < 4; c++) if (g.HasPower(s, side, c)) score += 6;
            if (s != side) continue;
            score += most * 120 + (g.Stars[side * 2 + 1] > 0 ? 160 : 0);
            if (danger) score -= 150 + (theirs >= most ? 500 : 0);
            for (int c = 0; c < 4; c++) if (g.Crowd(s, c) >= 3) score -= g.Crowd(s, c) >= 4 ? 400 : 60;
            if (g.HasPower(s, side, Green)) score += 40;
        }
        for (int c = 0; c < 4; c++) if ((colours & 1 << c) != 0) score += c == Red ? 55 : c == Green ? 80 : 65;
        return score + Math.Min(reach, 4) * 25;
    }

    private sealed record Line(Galaxy G, int Score, int[] Clicks);

    /// <summary>Whole turns for the side to act, each with the clicks that make it. Long sacrifices only follow their most promising parts.</summary>
    private static List<Line> Turns(Galaxy start, int width, bool assault = false)
    {
        int side = start.Side;
        var lines = new List<Line>();
        var deeds = new List<(int From, int To)>();
        static int Click(int from, int to) => (from + 1) * 10000 + to;

        void Finish(Galaxy g, int[] clicks)
        {
            lines.Add(new Line(g, Standing(g, side), clicks));
            foreach (int b in g.Booms())
            {
                var after = new Galaxy(g);
                after.Boom(b / 4, b % 4);
                lines.Add(new Line(after, Standing(after, side), [.. clicks, Click(BoomFrom + b, 0)]));
            }
        }

        void From(Galaxy g, int[] before)
        {
            for (int c = 0; c < 4; c++)
            {
                deeds.Clear();
                g.Deeds(c, false, deeds, true);
                foreach (var (from, to) in deeds)
                {
                    var after = new Galaxy(g);
                    after.Do(c, from, to);
                    Finish(after, [.. before, Click(ActFrom + c, 0), Click(from, to)]);
                }
            }
            bool emptyBank = assault && g.Bank.All(n => n == 0);
            for (int s = 0; s < g.Room; s++) for (int k = 0; k < Kinds; k++)
            {
                if (g.Ship(s, side, k) == 0) continue;
                var gone = new Galaxy(g);
                gone.GiveUp(ShipCell(s, side, k));
                var ways = new List<Line> { new(gone, 0, [.. before, Click(ActFrom + 4, 0), Click(-1, ShipCell(s, side, k))]) };
                // A spare ship can be the missing star next turn, even when
                // there is no useful action to take with the sacrifice.
                if (emptyBank) Finish(gone, ways[0].Clicks);
                for (int left = k % 3 + 1; left > 0 && ways.Count > 0; left--)
                {
                    var next = new List<Line>();
                    foreach (var way in ways)
                    {
                        deeds.Clear();
                        way.G.Deeds(k / 3, true, deeds, true);
                        foreach (var (from, to) in deeds)
                        {
                            // Discovering stars three at a time is seldom worth looking at.
                            if (k / 3 == Yellow && IsBank(to) && k % 3 == 2 && left > 1) continue;
                            var after = new Galaxy(way.G);
                            after.Do(k / 3, from, to);
                            int foe = to / Size;
                            int extra = k / 3 == Yellow && IsStar(to) && foe < g.Sides && foe != side && !g.IsOut(foe) ? 150 : 0;
                            for (int c = 0; extra > 0 && c < 4; c++) if (after.Crowd(foe, c) >= 4) extra += 600;
                            next.Add(new Line(after, Standing(after, side) + extra, [.. way.Clicks, Click(from, to)]));
                        }
                    }
                    ways = next.Count <= width ? next : [.. next.OrderByDescending(w => w.Score).Take(width)];
                }
                foreach (var way in ways) Finish(way.G, way.Clicks);
            }
        }

        From(start, []);
        foreach (int b in start.Booms())
        {
            var g = new Galaxy(start);
            g.Boom(b / 4, b % 4);
            if (g.Roles) Finish(g, [Click(BoomFrom + b, 0)]);
            if (g.Has(side, side)) From(g, [Click(BoomFrom + b, 0)]);
        }
        return lines;
    }

    // Compare fleets at turn boundaries. Passing and sacrificing a small green
    // ship only to rebuild it in place both leave the opponent just as isolated.
    internal static bool Quiet(IReadOnlyList<Board> positions)
    {
        const int turns = 12;
        if (positions.Count <= turns) return false;
        Span<int> fleet = stackalloc int[2 * Kinds];
        int starts = 0;
        for (int i = positions.Count - 1; i >= 0; i--)
        {
            var b = positions[i];
            if (b.GetCount(StateRow * Size + 5) != 1) continue;
            if (b.GetCount(StateRow * Size + 4) != 6) return false; // still choosing homeworlds
            for (int k = 0; k < fleet.Length; k++)
            {
                int count = 0;
                for (int s = 0; s < Systems; s++) count += b.GetCount(ShipCell(s, 0, 0) + k);
                if (starts > 0 && fleet[k] != count) return false;
                fleet[k] = count;
            }
            if (++starts > turns) return true;
        }
        return false;
    }

    // In a full galaxy the only way to reach an isolated home may be to
    // sacrifice a small yellow ship and discover that very piece as a star.
    private static int Pressure(Galaxy g, int side, bool siege)
    {
        int home = 1 - side, best = 0;
        for (int s = 0; s < g.Room; s++)
        {
            if (!g.Exists(s) || s != home && !g.Linked(s, home)) continue;
            int size = g.Largest(s, side);
            if (size < 0) continue;
            int value = s == home ? 160 : g.HasPower(s, side, Yellow) ? 100 : 35;
            // Red can take an intercepting ship of equal or smaller size next turn.
            best = Math.Max(best, value + 20 * size + (g.HasPower(s, side, Red) ? 50 : 0));
        }
        return best + (siege ? Siege(g, side) : 0);
    }

    // A lone large red defender can take an invader each turn. If all defenders
    // share a colour, bring enough matching ships within one yellow sacrifice
    // of a catastrophe instead. The sacrifice itself cannot be one of them.
    internal static int Siege(Galaxy g, int side)
    {
        int home = 1 - side, colour = -1;
        for (int c = 0; c < 4; c++)
        {
            if (!g.HasColour(home, home, c)) continue;
            if (colour >= 0) return 0;
            colour = c;
        }
        if (colour < 0) return 0;
        return 45 * Ready(g, side, colour);
    }

    private static int Ready(Galaxy g, int side, int colour)
    {
        int home = 1 - side;
        int need = 4 - g.Crowd(home, colour);
        if (need <= 0) return 0;
        int ready = 0;
        bool canSacrifice = false, spareYellow = false;
        for (int s = 0; s < g.Room; s++)
        {
            if (!g.Exists(s)) continue;
            bool linked = g.Linked(s, home);
            for (int size = 0; size < 3; size++)
            {
                if (linked) ready += g.Ship(s, side, Kind(colour, size));
                if (size + 1 >= need && g.Ship(s, side, Kind(Yellow, size)) > 0)
                {
                    canSacrifice = true;
                    if (!linked || colour != Yellow) spareYellow = true;
                }
            }
        }
        if (!canSacrifice) return 0;
        if (!spareYellow) ready--;
        return Math.Clamp(ready, 0, need);
    }

    // Against a mixed defence one catastrophe cannot win. With a large
    // lead we can afford to exchange ships to strip one colour at a time.
    // Count every remaining guard, so a capture or rebuild in the reply
    // still matters. Staging a ship is worth less than removing a guard.
    private static int Assault(Galaxy g, int side)
    {
        int home = 1 - side, guards = 0, ready = 0;
        for (int c = 0; c < 4; c++)
        {
            if (g.Crowd(home, c) is 0 or >= 4) continue;
            for (int k = c * 3; k < c * 3 + 3; k++) guards += g.Ship(home, home, k);
            ready = Math.Max(ready, Ready(g, side, c));
        }
        // Buying a route may cost a large yellow ship. Even releasing a
        // piece of the missing size is progress if it survives the reply.
        int access = 0;
        for (int k = 0; k < Kinds; k++)
            if (g.Bank[k] > 0 && g.LinkedTo(home, k)) { access = 350; break; }
        for (int s = 0; s < g.Room; s++)
            if (g.Exists(s) && g.Linked(s, home) && g.Has(s, side)) { access = 600; break; }

        // Losing a star opens new routes and leaves just one star to destroy.
        // Three ships and the yellow sacrifice can cost over 1,000 points.
        return 120 * ready - 360 * guards + access - (g.Stars[home * 2 + 1] != 0 ? 1500 : 0);
    }

    // Tests can exhaust the usual line counts regardless of machine speed.
    internal bool CountOnly { get; init; }
    private readonly Dictionary<string, int> _plan = [];
    private static string PlanKey(Galaxy g) => $"{g.Side}{g.Mode}{g.Left}{g.Done}{g.Picks}{g.Fresh}{g.Out}{g.LastOneWins}/{g.Roles}/{g.Revealed}/{Convert.ToHexString(g.Stars)}/{Convert.ToHexString(g.Ships)}";

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty) => ChooseAiMove(board, player, difficulty, []);

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty, IReadOnlyList<Board> positions)
    {
        if (!IsValidBoard(board) || !CanAct(board, player)) return null;
        if (Waiting(board)) return (Deal() + 1) * 10000;
        var g = Galaxy.ForSearch(board);
        int Encode(int from, int to) => (from + 1) * 10000 + to;
        if (!g.Settled)
        {
            // Two stars of different sizes and colours, blue among them, then a large green ship: the usual opening.
            int which = g.Picks % 3;
            if (which == 2) return Pick(Kind(difficulty == Difficulty.Easy ? _random.Next(4) : Green, 2));
            int other = g.Side == 1 && g.Sides == 2 ? (g.Stars[0] - 1) % 3 + (g.Stars[1] - 1) % 3 : -1;
            int[] sizes = other == 1 ? [2, 1] : other == 3 ? [1, 0] : _random.Next(2) == 0 ? [2, 0] : [2, 1];
            int first = g.Stars[g.Side * 2] - 1;
            return Pick(which == 0 ? Kind(Blue, sizes[0]) : Kind(_random.Next(2) == 0 ? Red : Yellow, first % 3 == sizes[0] ? sizes[1] : sizes[0]));

            // There are only three of each piece, and the wanted one may be gone: then the nearest thing to it.
            int Pick(int kind) => Encode(-1, BankCell(Options(g).Select(m => m.To % Size).OrderBy(k => k == kind ? 0 : k % 3 == kind % 3 ? 1 : 2).First()));
        }
        string Key(Galaxy position) => $"{PlanKey(position)}/{g.Evil}/{difficulty}";
        if (_plan.TryGetValue(Key(g), out int planned)) return planned;
        _plan.Clear();
        if (g.Done == 1 || g.Left > 0 || g.Mode > 0)
        {
            // Part way through a turn it didn't plan (a game picked up again): the best single step.
            var steps = Options(g).Select(m => { var a = new Galaxy(g); Play(a, m.From, m.To); return (m, Score: Standing(a, g.Side)); }).Where(x => x.m.From < ActFrom || x.m.From >= EndFrom);
            var (step, _) = steps.OrderByDescending(x => x.Score).First();
            return Encode(step.From, step.To);
        }

        var clock = Stopwatch.StartNew();
        bool longGame = positions.Count > 400;
        bool press = g.Sides == 2 && difficulty != Difficulty.Easy && Quiet(positions);
        bool assault = press && longGame && difficulty == Difficulty.Hard && Standing(g, g.Side) > 3 * ShipWorth[2];
        var turns = Turns(g, g.Roles ? difficulty switch { Difficulty.Easy => 1, Difficulty.Medium => 3, _ => 8 }
            : difficulty == Difficulty.Hard ? 40 : 12, assault);
        // Going back to where the game has been leads to a draw, so whoever stands well, or plays more than one, avoids it.
        var blocked = g.Roles && longGame;
        var been = blocked ? [] : positions.Where(b => b.GetCount(StateRow * Size + 5) == 1).Select(b => PlanKey(new Galaxy(b, publicOnly: true))).ToHashSet();
        if (been.Count > 0 && (!g.Roles || been.Count < 120))
            turns = [.. turns.Select(t =>
            {
                if (t.Score >= Win || g.Sides == 2 && t.Score <= 0) return t;
                var then = new Galaxy(t.G);
                then.EndTurn();
                return been.Contains(PlanKey(then)) ? t with { Score = t.Score - 800 } : t;
            })];
        int Threat(Galaxy position) => assault ? Assault(position, g.Side) : Pressure(position, g.Side, longGame);
        int pressure = press ? Threat(g) : 0;
        int divisor = press && Standing(g, g.Side) < ShipWorth[2] ? 4 : 1;
        int Bonus(Galaxy after) => (Threat(after) - pressure) / divisor;
        int luck = g.Roles ? difficulty switch { Difficulty.Easy => 360, Difficulty.Medium => 125, _ => 8 }
            : difficulty switch { Difficulty.Easy => 260, Difficulty.Medium => 30, _ => 8 };
        // In long, blocked games stop varying equivalent moves and accept repetition.
        if (blocked) luck = 1;
        var order = turns.Select(t => (Line: t, Score: t.Score + _random.Next(luck))).OrderByDescending(t => t.Score).Select(t => t.Line).ToList();
        // Retain the best ordinary candidates too, so speculative attacks
        // cannot crowd safe alternatives out of Medium's ten replies.
        if (press) order = [.. order.Take(3).Concat(order.OrderByDescending(t => t.Score + Bonus(t.G))).Distinct()];
        if (order.Count == 0) return Encode(EndFrom, 0);
        var best = order[0];
        // With secret roles, Hard first keeps a reserve at home and avoids leaving a catastrophe for someone else.
        if (g.Roles && difficulty == Difficulty.Hard && best.Score < Win)
        {
            order = [.. order.Take(24).Select(t => t with { Score = t.Score + Safety(t.G, g.Side) }).OrderByDescending(t => t.Score)];
            best = order[0];
        }
        int bestScore = int.MinValue;
        if (!blocked && (g.Roles ? difficulty == Difficulty.Hard : difficulty != Difficulty.Easy) && best.Score < Win)
        {
            // Judged by the other side's best answer.
            var (width, ms) = g.Roles ? (24, RoleThinkMs) : difficulty == Difficulty.Hard ? (200, 1300) : (10, 500);
            foreach (var line in order.Take(width))
            {
                if (!CountOnly && clock.ElapsedMilliseconds > ms && bestScore > int.MinValue) break;
                if (line.Score <= -Win) continue;
                var then = new Galaxy(line.G);
                then.EndTurn();
                if (g.Sides > 2)
                {
                    // Any of the others may answer: the worst that one of them could do.
                    int worst = Standing(then, g.Side);
                    for (int foe = then.Side; foe != g.Side && worst > -Win && then.Won == 0; foe = then.After(foe))
                    {
                        var turn = new Galaxy(then) { Side = foe };
                        var replies = Turns(turn, difficulty == Difficulty.Hard ? 8 : 4);
                        if (replies.Count == 0) continue;
                        var reply = replies.MaxBy(t => t.Score)!;
                        worst = Math.Min(worst, replies.Any(t => !t.G.Alive(g.Side)) ? -Win / 2 : Standing(reply.G, g.Side));
                    }
                    int total = (3 * worst + line.Score) / 4;
                    if (total > bestScore) (best, bestScore) = (line, total);
                    continue;
                }
                var answers = Turns(then, difficulty == Difficulty.Hard ? 14 : 6);
                int answer = answers.Max(t => (int?)t.Score) ?? -line.Score;
                int score = (-3 * answer + line.Score) / 4;
                // Only pay for a threat that survives the reply. A capture or
                // catastrophe refuting the attack must still be considered.
                if (press)
                {
                    int gain = Bonus(line.G);
                    score += gain;
                    foreach (var reply in answers)
                    {
                        int value = (-3 * reply.Score + line.Score) / 4;
                        // Ordinary pressure is nonnegative. Assault can go below
                        // zero, so check every reply when stripping defenders.
                        if (assault || value - pressure < score)
                            score = Math.Min(score, value + Math.Min(gain, Bonus(reply.G)));
                    }
                }
                if (answer >= Win) score = -Win;
                if (score > bestScore) (best, bestScore) = (line, score);
            }
        }
        // When every turn it can see loses, a pass may still hold.
        if (best.Score <= -Win || g.Sides == 2 && bestScore == -Win)
        {
            var then = new Galaxy(g);
            then.EndTurn();
            if (then.Won == 0 && (best.Score <= -Win || !Turns(then, 14).Any(t => t.Score >= Win))) return Encode(EndFrom, 0);
        }
        // In a prolonged stalemate, pass instead of cycling through equal trades.
        if (blocked && best.Score <= Standing(g, g.Side)) return Encode(EndFrom, 0);
        var walk = new Galaxy(g);
        foreach (int click in best.Clicks)
        {
            if (walk.Side != g.Side) break;
            _plan[Key(walk)] = click;
            Play(walk, click / 10000 - 1, click % 10000);
        }
        if (walk.Side == g.Side) _plan[Key(walk)] = Encode(EndFrom, 0);
        return _plan[Key(g)];
    }

    public int HeuristicEvaluate(Board board, Player maximizer) =>
        !IsValidBoard(board) || SecretGame(board) || !new Galaxy(board).Settled ? 0 : Standing(new Galaxy(board), Math.Max(0, (int)maximizer - 1));

    // ── Words ───────────────────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || !CanAct(board, toMove)) return null;
        var g = new Galaxy(board);
        if (Waiting(board)) return "Deal the secret roles, then choose your first star.";
        if (!g.Settled) return (g.Picks % 3) switch { 0 => "Pick the first star of your homeworld from the bank.", 1 => "Pick its second star. Two different sizes and colours are best.", _ => "Pick your first ship, a large one. Green can build more." };
        if (g.Done == 1) return "Four of a colour are together. Blow them up, or end your turn.";
        string more = g.Left > 0 ? $"{g.Left} to go: " : "";
        return g.Mode switch
        {
            Red + 1 => $"{more}click an enemy ship to take it over. It can't be bigger than your biggest ship there.",
            Yellow + 1 => $"{more}click a ship, then a star of another size, or a piece in the bank to find a new star.",
            Green + 1 => $"{more}click a ship to build another of its colour beside it, the smallest there is.",
            Blue + 1 => $"{more}click a ship, then a piece of the same size in the bank to swap it for.",
            Sacrifice => "Click a ship to give up. You get one, two or three actions of its colour, by its size, wherever you have ships.",
            _ => $"{(g.Sides > 2 && !g.Roles && !g.LastOneWins ? $"Knock out {Empires[g.After(g.Side)]}. " : "")}Choose an action. Your ships and stars lend you their colours: red attacks, yellow moves, green builds, blue trades.",
        };
    }

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (Waiting(before)) return "Roles dealt";
        var g = new Galaxy(before);
        if (g.Roles && g.Out != after.GetCount(StateRow * Size + 6))
        {
            var end = new Galaxy(after);
            var shown = Enumerable.Range(0, g.Sides).Where(s => s == g.Side || !g.IsOut(s) && end.IsOut(s));
            return $"{DescribeMove(g, from, to)} · " + string.Join(", ", shown.Select(s =>
                $"{Empires[s]} {Role(after, PlayerOf(s), Player.None)}{(end.IsOut(s) ? " (out)" : "")}"));
        }
        return DescribeMove(g, from, to);
    }

    private static string DescribeMove(Galaxy g, int from, int to)
    {
        if (!g.Settled) return $"{(g.Picks % 3 < 2 ? "Star" : "Ship")}: {KindName(to % Size)}";
        if (from >= BoomFrom) return $"💥 {Colours[(from - BoomFrom) % 4]} at {SystemName((from - BoomFrom) / 4, g.Sides)}";
        if (from == EndFrom) return g.Done == 1 || g.Left > 0 ? "Turn over" : "Pass";
        if (from >= ActFrom) return from == ActFrom + 4 ? "Sacrificing" : $"{Deeds[from - ActFrom]}…";
        string at = SystemName(SystemOf(from >= 0 ? from : to), g.Sides);
        return g.Mode switch
        {
            Sacrifice => $"Gave up a {KindName(KindOf(to))} ship at {at}",
            Red + 1 => $"Took a {KindName(KindOf(to))} ship at {at}",
            Yellow + 1 => $"{KindName(KindOf(from))} ship from {at} to {(IsBank(to) ? $"a new {KindName(to % Size)} star" : SystemName(to / Size, g.Sides))}",
            Green + 1 => $"Built a {Colours[KindOf(to) / 3]} ship at {at}",
            _ => $"Traded a {KindName(KindOf(from))} ship for {Colours[to % Size / 3]} at {at}",
        };
    }

    // ── How the cells look ──────────────────────────────────────────

    int ICellLook.Columns(int size) => 2 + 2 * Kinds;
    int ICellLook.Rows(int size) => size;
    int ICellLook.CellAt(int row, int col, int size) => row * Size + col;
    int ICellLook.RowsOf(Board board) => board.Players <= 4 ? Size : FarShips / Size + 2 * Systems;
    bool ICellLook.MarksEveryChoice => true;
    string? ICellLook.SideWord(Player side) => side switch { Player.X => "South", Player.O => "North", Player.P3 => "West", Player.P4 => "East", Player.P5 => "Northwest", Player.P6 => "Southeast", _ => null };
    (string, bool) ICellLook.TurnIcon(Player side) => ("▲", true);

    string ICellLook.Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (IsBank(cell)) return $"Bank: {count} {KindName(cell % Size)}";
        int homes = piece == PieceType.King ? 6 : piece == PieceType.Queen ? 4 : 2;
        if (IsStar(cell)) return count == 0 ? "Empty space" : $"{SystemName(cell / Size, homes)}: a {KindName(count - 1)} star";
        if (!IsShip(cell) || count == 0) return "Empty space";
        return $"{Empires[SideOf(cell)]}'s {KindName(KindOf(cell))} ship{(count > 1 ? $"s, {count}" : "")} at {SystemName(SystemOf(cell), homes)}";
    }

    (string, string) ICellLook.Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (count == 0 || cell / Size == StateRow) return ("", "look-off");
        int kind = IsShip(cell) ? KindOf(cell) : IsBank(cell) ? cell % Size : count - 1;
        string name = $"{"RYGB"[kind / 3]}{kind % 3 + 1}";
        return IsShip(cell) ? (count > 1 ? $"{name}×{count}" : name, SideOf(cell) switch { 0 => "look-x", 1 => "look-o", _ => "look-p" }) : (IsBank(cell) ? $"{name}×{count}" : $"★{name}", "look-tile");
    }
}
