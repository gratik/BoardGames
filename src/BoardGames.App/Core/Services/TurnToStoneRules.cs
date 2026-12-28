using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Turn to Stone, a game invented for this collection. Two gangs of thieves (or three or four) rob the Gorgon sisters, who stand
/// back to back in the middle of a round temple. However far a thief moves, the sisters turn that far too.
/// <list type="bullet">
/// <item>The temple has 16 spokes. On each, from the outside in: a doorway (ring 0, out of the sisters' sight),
/// then three floor spaces, the last (ring <see cref="Feet"/>) at the sisters' feet.</item>
/// <item>A move is one thief going 1, 2 or 3 spaces in a straight line over empty spaces: in towards the
/// sisters, round a ring either way, or out. Only a thief with gold goes out, and he never goes further in.</item>
/// <item>A thief who stops at the sisters' feet picks up gold. Carried to any empty doorway, it is home.</item>
/// <item>Then the sisters turn as many notches (spokes) as the thief moved. Each looks along the spoke she
/// stops at and turns the first thief she sees to stone, whoever's it is. A statue blocks the way and her
/// view, so anyone further out behind a thief or a statue is safe.</item>
/// <item>Whenever somebody turns to stone, the sisters turn the other way from then on.</item>
/// <item>The same thief can't move twice running, unless no other of his gang can move.</item>
/// <item>The first gang to bring home <see cref="Target"/> hauls wins, or the last with a thief left. After
/// <see cref="QuietLimit"/> moves with no gold taken, gold brought home or thief caught, the richer gang wins.</item>
/// <item>With three or four gangs, each has <see cref="Inside"/> thieves in the doorways and <see cref="Outside"/>
/// waiting outside: when one turns to stone, a waiting one steps into the doorway of that spoke, or the next
/// empty one clockwise. Gold brought home is <see cref="HaulPoints"/> points and turning a rival's thief to stone
/// is 1. The game also ends when a gang has no thief left. The most points wins, then the most gold in hand,
/// then the most thieves, then whoever moved last: these rules were the fairest and liveliest of those simulated.</item>
/// </list>
///
/// Board cells: a 16×16 grid, row = ring, column = spoke (clockwise from above). Row 4 keeps the state, in
/// counts; the rest is unused. A thief is a <see cref="PieceType.Pawn"/>, with gold a <see cref="PieceType.King"/>;
/// a statue belongs to nobody, and its count is who it was (1 to 4; 0 for a fallen pillar). The first move of a
/// game wakes the sisters: where they look (and where the pillars lie) is in the move, so replays agree.
/// </summary>
public sealed class TurnToStoneRules : IGameRules, IAiMoveProvider, IGameActions, IPhaseDescriber, IMoveNotation, IPacedPlay
{
    public GameType Type => GameType.TurnToStone;

    /// <summary>Time to watch the creep, the turn and any petrifying before a computer replies.</summary>
    public int PauseBeforeComputer(Board board) => 1500;

    public const int Size = 16, Spokes = 16, Feet = 3, Rings = Feet + 1, Floor = Rings * Spokes, MaxStep = 3, Thieves = 6, MaxGangs = 4;
    public static readonly int[] PlayerCounts = [2, 3, 4];
    /// <summary>With three or four gangs: thieves inside at first and waiting outside, and the points for gold brought home (a rival turned to stone is 1).</summary>
    public const int Inside = 3, Outside = 2, HaulPoints = 2;
    public const int QuietLimit = 40;

    /// <summary>State cells: where the first sister looks (spoke + 1, 0 asleep), 1 when they turn anticlockwise, whose turn (0 = X, 1 = O…).</summary>
    public const int SistersCell = Floor, AnticlockwiseCell = Floor + 1, TurnCell = Floor + 2;
    /// <summary>Hauls brought home, and the cell + 1 of the thief each gang moved last: see <see cref="HomeCellOf"/> and <see cref="LastMovedCellOf"/>.</summary>
    public const int HomeCell = Floor + 3, LastMovedCell = Floor + 5, MoreHomeCell = Floor + 9, MoreLastMovedCell = Floor + 11;
    /// <summary>Moves since anything happened, and how many thieves the last move turned to stone.</summary>
    public const int QuietCell = Floor + 7, CaughtCell = Floor + 8;

    /// <summary>Waking the sisters: <c>from = WakeFrom + spoke (0–7) + 8 × pillar (0–15)</c>, <c>to = SistersCell</c>.</summary>
    public const int WakeFrom = 100_000, WakeCodes = 8 * 16;

    public static readonly string[] Variants = ["Full raid", "Quick raid", "Fallen pillars"];

    /// <summary>How many hauls win the game for two, or how many points for more.</summary>
    public static int Target(int variant, int players = 2) => players <= 2 ? (variant == 1 ? 2 : 3) : variant == 1 ? 3 : 5;

    /// <summary>How many thieves each gang starts with in the doorways.</summary>
    public static int ThievesEach(int players) => players <= 2 ? Thieves : Inside;

    private readonly Random _random;
    private readonly TimeSpan _thinkingTime;
    private readonly int? _positions;

    public TurnToStoneRules() : this(new Random()) { }

    /// <param name="positions">How many positions Hard may look into, in place of a time: the same on any PC, busy or not.</param>
    public TurnToStoneRules(Random random, TimeSpan? thinkingTime = null, int? positions = null)
    {
        _positions = positions;
        _random = random;
        _thinkingTime = thinkingTime ?? TimeSpan.FromMilliseconds(700);
    }

    // ── The temple ──────────────────────────────────────────────────

    public static int Cell(int ring, int spoke) => ring * Spokes + (spoke % Spokes + Spokes) % Spokes;
    public static int Ring(int cell) => cell / Spokes;
    public static int Spoke(int cell) => cell % Spokes;
    public static bool IsFloor(int cell) => cell is >= 0 and < Floor;

    /// <summary>"C0" for the doorway of spoke C, "C3" for its space at the sisters' feet.</summary>
    public static string Name(int cell) => $"{(char)('A' + Spoke(cell))}{Ring(cell)}";

    /// <summary>For screen readers: "Doorway C", "C, at the sisters' feet".</summary>
    public static string SpokenName(int cell) => Ring(cell) switch
    {
        0 => $"Doorway {(char)('A' + Spoke(cell))}",
        1 => $"{(char)('A' + Spoke(cell))}, outer ring",
        2 => $"{(char)('A' + Spoke(cell))}, middle ring",
        _ => $"{(char)('A' + Spoke(cell))}, at the sisters' feet",
    };

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    private static int Side(Player p) => Math.Max((int)p - 1, 0);
    private static Player Gang(int side) => (Player)(side + 1);
    public static int GangsIn(Board board) => Math.Clamp(board.Players, 2, MaxGangs);
    /// <summary>The first two gangs' cells came first; the third and fourth gangs' follow the rest of the state.</summary>
    public static int HomeCellOf(int side) => side < 2 ? HomeCell + side : MoreHomeCell + side - 2;
    public static int LastMovedCellOf(int side) => side < 2 ? LastMovedCell + side : MoreLastMovedCell + side - 2;

    public static bool Awake(Board board) => board.GetCount(SistersCell) > 0;
    /// <summary>The spokes the two sisters look along.</summary>
    public static (int First, int Second) Gaze(Board board)
    {
        int g = board.GetCount(SistersCell) - 1;
        return (g, (g + Spokes / 2) % Spokes);
    }
    public static int Home(Board board, Player player) => board.GetCount(HomeCellOf(Side(player)));
    public static int Standing(Board board, Player player) => Enumerable.Range(0, Floor).Count(i => board[i] == player);
    public static Player ToMove(Board board) => Gang(board.GetCount(TurnCell));

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        // In turn round each half of the temple.
        int gangs = GangsIn(board), all = gangs * ThievesEach(gangs);
        for (int k = 0; k < all; k++)
            board.MakeMove(Cell(0, k < all / 2 ? k : 8 + k - all / 2), Gang(k % gangs), PieceType.Pawn);
    }

    // ── A position the computer can search quickly ──────────────────

    [InlineArray(Floor)]
    private struct Cells { private byte _first; }

    [InlineArray(MaxGangs)]
    private struct PerGang { private int _first; }

    private const byte Empty = 0, Gold = 8, Stone = 16; // a thief is his gang's side + 1, plus Gold when carrying

    private struct Position
    {
        public Cells At;
        public PerGang Home, Left, Last, Waiting;
        public int Gangs, Gaze, Turn, ToMove, Quiet, Caught, Target;
    }

    private static int Owner(byte v) => v is Empty or Stone ? -1 : (v & 7) - 1;

    private static Position Read(Board board)
    {
        var p = new Position
        {
            Gangs = GangsIn(board),
            Gaze = board.GetCount(SistersCell) - 1, Turn = board.GetCount(AnticlockwiseCell) == 1 ? -1 : 1,
            ToMove = board.GetCount(TurnCell), Quiet = board.GetCount(QuietCell), Target = Target(board.Variant, board.Players),
        };
        for (int side = 0; side < p.Gangs; side++)
        {
            p.Home[side] = board.GetCount(HomeCellOf(side));
            p.Last[side] = board.GetCount(LastMovedCellOf(side)) - 1;
            p.Waiting[side] = p.Gangs > 2 ? Outside : 0; // less the statues, below
        }
        for (int i = 0; i < Floor; i++)
        {
            byte v = board.GetPiece(i) switch
            {
                PieceType.Statue => Stone,
                PieceType.Pawn => (byte)(Side(board[i]) + 1),
                PieceType.King => (byte)(Side(board[i]) + 1 + Gold),
                _ => Empty,
            };
            p.At[i] = v;
            int side = Owner(v);
            if (side >= 0) p.Left[side]++;
            else if (v == Stone && board.GetCount(i) is > 0 and int who && p.Waiting[who - 1] > 0) p.Waiting[who - 1]--;
        }
        return p;
    }

    /// <summary>Writes the moves of the side to move as <c>from × 256 + to</c>, or none when it can't move.</summary>
    private static int Moves(in Position p, Span<int> moves)
    {
        int n = Moves(p, moves, p.Last[p.ToMove]);
        return n > 0 ? n : Moves(p, moves, -1); // only the thief who moved last can: he goes again
    }

    private static int Moves(in Position p, Span<int> moves, int resting)
    {
        int n = 0;
        for (int from = 0; from < Floor; from++)
        {
            byte v = p.At[from];
            if (Owner(v) != p.ToMove || from == resting) continue;
            int ring = Ring(from), spoke = Spoke(from);
            bool gold = (v & Gold) != 0;
            for (int d = 1; d <= MaxStep; d++)
            {
                int r = gold ? ring - d : ring + d;
                if (r is < 0 or > Feet || p.At[Cell(r, spoke)] != Empty) break;
                moves[n++] = from * 256 + Cell(r, spoke);
            }
            if (ring == 0) continue; // the doorways don't join up
            for (int way = -1; way <= 1; way += 2)
                for (int d = 1; d <= MaxStep; d++)
                {
                    int to = Cell(ring, spoke + way * d);
                    if (p.At[to] != Empty) break;
                    moves[n++] = from * 256 + to;
                }
        }
        return n;
    }

    /// <summary>How many spaces (and so notches) the move is.</summary>
    public static int Steps(int from, int to)
    {
        if (Ring(from) != Ring(to)) return Math.Abs(Ring(from) - Ring(to));
        int d = Math.Abs(Spoke(from) - Spoke(to));
        return Math.Min(d, Spokes - d);
    }

    private static void Play(ref Position p, int from, int to)
    {
        int side = p.ToMove;
        byte v = p.At[from];
        p.At[from] = Empty;
        p.Quiet++;
        if (Ring(to) == Feet && (v & Gold) == 0) { v |= Gold; p.Quiet = 0; }
        else if (Ring(to) == 0) { v = (byte)(side + 1); p.Quiet = 0; p.Home[side] += p.Gangs > 2 ? HaulPoints : 1; }
        p.At[to] = v;
        p.Last[side] = to;

        p.Gaze = (p.Gaze + p.Turn * Steps(from, to) + Spokes) % Spokes;
        p.Caught = 0;
        for (int sister = 0; sister < 2; sister++)
        {
            int seen = Seen(p, (p.Gaze + sister * Spokes / 2) % Spokes);
            if (seen < 0) continue;
            int whose = Owner(p.At[seen]);
            p.Left[whose]--;
            if (p.Gangs > 2 && whose != side) p.Home[side]++;
            p.At[seen] = Stone;
            p.Caught++;
            if (p.Waiting[whose] == 0) continue;
            for (int d = 0; d < Spokes; d++)
            {
                int door = Cell(0, Spoke(seen) + d);
                if (p.At[door] != Empty) continue;
                p.At[door] = (byte)(whose + 1);
                p.Waiting[whose]--;
                p.Left[whose]++;
                break;
            }
        }
        if (p.Caught > 0) { p.Turn = -p.Turn; p.Quiet = 0; }
        p.ToMove = Next(p);
    }

    private static int Next(in Position p) => (p.ToMove + 1) % p.Gangs;

    /// <summary>The thief a sister looking along <paramref name="spoke"/> turns to stone, or -1.</summary>
    private static int Seen(in Position p, int spoke)
    {
        for (int r = Feet; r >= 1; r--)
        {
            byte v = p.At[Cell(r, spoke)];
            if (v != Empty) return v == Stone ? -1 : Cell(r, spoke);
        }
        return -1;
    }

    // ── Moves on the board ──────────────────────────────────────────

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || Result(board) != GameResult.InProgress || ToMove(board) != player) return [];
        if (!Awake(board)) return [-1];
        return Legal(board).Select(m => m.From).Distinct().ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board) || Result(board) != GameResult.InProgress || ToMove(board) != player) return [];
        if (!Awake(board)) return from == -1 || IsWake(from) ? [SistersCell] : [];
        return Legal(board).Where(m => m.From == from).Select(m => m.To).ToList();
    }

    private static List<(int From, int To)> Legal(Board board)
    {
        Span<int> moves = stackalloc int[MaxMoves];
        int n = Moves(Read(board), moves);
        var list = new List<(int, int)>(n);
        for (int i = 0; i < n; i++) list.Add((moves[i] / 256, moves[i] % 256));
        return list;
    }

    private const int MaxMoves = Thieves * 9;

    public static bool IsWake(int from) => from is >= WakeFrom and < WakeFrom + WakeCodes;

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        if (!Awake(board)) { Wake(board, from == -1 ? 0 : from - WakeFrom); return; }

        var p = Read(board);
        var before = p;
        Play(ref p, from, to);
        // A gang with no move passes (at the end, whoever is to move no longer matters).
        Span<int> moves = stackalloc int[MaxMoves];
        for (int k = 1; k < p.Gangs && Moves(p, moves) == 0; k++) p.ToMove = Next(p);
        Write(board, before, p);
    }

    private static void Wake(Board board, int code)
    {
        board.SetCount(SistersCell, code % 8 + 1);
        if (board.Variant != 2) return;
        // A pillar has fallen on the outer or the middle ring, and its twin across the temple.
        int pillar = code / 8;
        foreach (int half in (int[])[0, 8]) board.MakeMove(Cell(1 + pillar / 8, pillar % 8 + half), Player.None, PieceType.Statue);
    }

    private static void Write(Board board, in Position before, in Position p)
    {
        // Statues remember who they were. A thief caught as he stops was still in the old position elsewhere: he is the mover's.
        for (int i = 0; i < Floor; i++)
        {
            byte v = p.At[i];
            if (v == before.At[i]) continue;
            int was = Owner(before.At[i]);
            board.UndoMove(i);
            if (v == Empty) continue;
            if (v == Stone)
            {
                board.MakeMove(i, Player.None, PieceType.Statue);
                board.SetCount(i, (was >= 0 ? was : before.ToMove) + 1);
            }
            else board.MakeMove(i, Gang(Owner(v)), (v & Gold) != 0 ? PieceType.King : PieceType.Pawn);
        }
        for (int side = 0; side < p.Gangs; side++)
        {
            board.SetCount(HomeCellOf(side), p.Home[side]);
            board.SetCount(LastMovedCellOf(side), p.Last[side] + 1);
        }
        board.SetCount(SistersCell, p.Gaze + 1);
        board.SetCount(AnticlockwiseCell, p.Turn < 0 ? 1 : 0);
        board.SetCount(TurnCell, p.ToMove);
        board.SetCount(QuietCell, p.Quiet);
        board.SetCount(CaughtCell, p.Caught);
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player) =>
        IsValidBoard(board) && !Awake(board) && player == ToMove(board)
            ? [new GameAction("🐍 Wake the sisters", RandomWake(board), SistersCell, Primary: true, Cell: SistersCell)]
            : [];

    private int RandomWake(Board board) => WakeFrom + _random.Next(8) + (board.Variant == 2 ? 8 * _random.Next(16) : 0);

    // ── Result ──────────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) => IsValidBoard(board) ? Result(board) : GameResult.InProgress;

    private static GameResult Result(Board board)
    {
        if (!Awake(board)) return GameResult.InProgress;
        var p = Read(board);
        return Winner(p) switch { -1 => GameResult.InProgress, Nobody => GameResult.Draw, int side => Gang(side).WinFor() };
    }

    private const int Nobody = MaxGangs;

    /// <summary>The side of the gang that has won, <see cref="Nobody"/> for a draw, -1 while the game goes on.</summary>
    private static int Winner(in Position p)
    {
        int standing = 0, last = -1;
        for (int side = 0; side < p.Gangs; side++)
        {
            if (p.Home[side] >= p.Target) return side;
            if (p.Left[side] > 0) { standing++; last = side; }
        }
        if (standing == 1) return last;
        bool wiped = p.Gangs > 2 && standing < p.Gangs;
        if (standing > 0 && !wiped && p.Quiet < QuietLimit)
        {
            Span<int> moves = stackalloc int[MaxMoves];
            var q = p;
            for (int k = 0; k < p.Gangs; k++, q.ToMove = Next(q)) if (Moves(q, moves) > 0) return -1;
        }
        // The richest gang still standing (or of them all, if none is); then the one with most thieves.
        int best = -1, winner = Nobody;
        for (int k = 0; k < p.Gangs; k++)
        {
            int side = (p.ToMove + p.Gangs - 1 - k) % p.Gangs;
            if (standing > 0 && p.Left[side] == 0) continue;
            int worth = p.Home[side] * 1000 + p.Left[side] + p.Waiting[side];
            if (p.Gangs > 2) worth += 20 * Carrying(p, side);
            if (worth == best) { if (p.Gangs == 2) winner = Nobody; } // among more, the gang that moved most recently has it
            else if (worth > best) { best = worth; winner = side; }
        }
        return winner;
    }

    private static int Carrying(in Position p, int side)
    {
        int n = 0;
        for (int i = 0; i < Floor; i++) if (p.At[i] == side + 1 + Gold) n++;
        return n;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer player ─────────────────────────────────────────────

    private const int Won = 1_000_000;

    /// <summary>For one gang against the rest: gold home, thieves standing, how far along each is, and who stands in the sisters' next three notches.</summary>
    private static int Score(in Position p, int me) => Against(Scores(p), p.Gangs, me);

    private static PerGang Scores(in Position p)
    {
        var s = new PerGang();
        for (int side = 0; side < p.Gangs; side++) s[side] = p.Gangs > 2 ? p.Home[side] * 400 / HaulPoints + (p.Left[side] + p.Waiting[side]) * 100 : p.Home[side] * 400 + p.Left[side] * 200;
        int danger = 0;
        for (int d = 1; d <= MaxStep; d++)
        {
            int g = (p.Gaze + p.Turn * d + Spokes) % Spokes;
            danger |= 1 << g | 1 << (g + Spokes / 2) % Spokes;
        }
        for (int spoke = 0; spoke < Spokes; spoke++)
        {
            bool sheltered = false;
            for (int r = Feet; r >= 0; r--)
            {
                byte v = p.At[Cell(r, spoke)];
                if (v == Empty) continue;
                int side = Owner(v);
                if (side >= 0)
                {
                    bool gold = (v & Gold) != 0;
                    int worth = gold ? 200 + (Feet - r) * 22 : r * 20;
                    if (!sheltered && r > 0 && (danger >> spoke & 1) != 0) worth -= (side == p.ToMove ? 20 : 50) + (gold ? 20 : 0);
                    s[side] += worth;
                }
                sheltered = true;
            }
        }
        return s;
    }

    /// <summary>One gang's score against the best of the others and their average.</summary>
    private static int Against(in PerGang s, int gangs, int me)
    {
        if (gangs == 2) return s[me] - s[1 - me];
        int most = int.MinValue, sum = 0;
        for (int side = 0; side < gangs; side++) if (side != me) { most = Math.Max(most, s[side]); sum += s[side]; }
        return s[me] - (most + sum / (gangs - 1)) / 2;
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board) || !Awake(board)) return 0;
        var p = Read(board);
        int me = Side(maximizer), winner = Winner(p);
        return winner < 0 ? Score(p, me) : winner == Nobody ? 0 : winner == me ? Won : -Won;
    }

    /// <summary>
    /// Easy looks only at its own move, and one time in four plays whatever comes to mind; Medium also sees the
    /// reply; Hard searches deeper for as long as its thinking time lasts, up to eight moves ahead.
    /// </summary>
    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board) || ToMove(board) != player || Result(board) != GameResult.InProgress) return null;
        if (!Awake(board)) return Encode(RandomWake(board), SistersCell);

        var p = Read(board);
        var buffer = new int[MaxMoves];
        var moves = buffer[..Moves(p, buffer)];
        if (moves.Length == 0) return null;
        _random.Shuffle(moves);
        if (difficulty == Difficulty.Easy && _random.Next(4) == 0) return Encode(moves[0]);

        if (difficulty == Difficulty.Hard && p.Gangs > 2) return Encode(Best(p));
        int depth = difficulty switch { Difficulty.Easy => 1, Difficulty.Medium => 2, _ => 8 };
        var limit = difficulty == Difficulty.Hard ? new Limit(_thinkingTime, _positions) : null;
        int best = moves[0], me = p.ToMove;
        for (int d = Math.Min(depth, 2); d <= depth; d++)
        {
            int bestSoFar = moves[0], alpha = -2 * Won;
            foreach (int m in moves)
            {
                var next = p;
                Play(ref next, m / 256, m % 256);
                int? v = Search(next, d - 1, alpha, 2 * Won, me, limit);
                if (v is null) return Encode(best); // out of time: the last full search decides
                if (v.Value > alpha) { alpha = v.Value; bestSoFar = m; }
            }
            best = bestSoFar;
            if (Math.Abs(alpha) > Won / 2) break; // won or lost for certain
            // The best move first, so the next, deeper search cuts sooner.
            int at = Array.IndexOf(moves, best);
            Array.Copy(moves, 0, moves, 1, at);
            moves[0] = best;
        }
        return Encode(best);
    }

    /// <summary>When a search has to stop: after a time, or after so many positions.</summary>
    private sealed class Limit(TimeSpan time, int? positions)
    {
        private readonly long _deadline = Stopwatch.GetTimestamp() + (long)(time.TotalSeconds * Stopwatch.Frequency);
        private int _seen;

        public bool Spent() => positions is { } most ? ++_seen > most : Stopwatch.GetTimestamp() > _deadline;
    }

    private static int Encode(int move) => Encode(move / 256, move % 256);
    private static int Encode(int from, int to) => (from + 1) * 10000 + to;

    // ── Three or four gangs: each plays for itself ──────────────────

    /// <summary>How many of a gang's likeliest moves Hard follows up, of its own and then of the others'.</summary>
    private const int Own = 16, Theirs = 5;

    /// <summary>
    /// Hard against several gangs: every gang is taken to choose what is best for itself (max^n), looking only at
    /// its likeliest few moves, deeper until the thinking time is up.
    /// </summary>
    private int Best(in Position p)
    {
        var limit = new Limit(_thinkingTime, _positions);
        int best = 0;
        for (int depth = 1; depth <= 10; depth++)
        {
            if (Follow(p, depth, Own, out int move, limit) is not { } value) break;
            best = move;
            if (Math.Abs(value[p.ToMove]) > Won / 2) break;
        }
        return best;
    }

    private static PerGang Ended(in Position p, int winner, int depth)
    {
        var v = new PerGang();
        if (winner != Nobody) for (int side = 0; side < p.Gangs; side++) v[side] = side == winner ? Won + depth : -Won - depth;
        return v;
    }

    /// <summary>What the position is worth to each gang when all play their best, and the move to make.</summary>
    private static PerGang? Follow(in Position p, int depth, int width, out int best, Limit? limit)
    {
        best = 0;
        if (depth >= 2 && limit?.Spent() == true) return null;
        Span<int> moves = stackalloc int[MaxMoves];
        int n = Moves(p, moves), me = p.ToMove;
        if (n == 0)
        {
            var pass = p;
            pass.ToMove = Next(p);
            return Follow(pass, depth, width, out _, limit);
        }
        Span<int> worth = stackalloc int[n];
        var top = new PerGang();
        for (int i = 0; i < n; i++)
        {
            var next = p;
            Play(ref next, moves[i] / 256, moves[i] % 256);
            int winner = Winner(next);
            var value = winner >= 0 ? Ended(p, winner, depth) : Scores(next);
            if (winner < 0 && depth == 1) { var all = value; for (int side = 0; side < p.Gangs; side++) value[side] = Against(all, p.Gangs, side); }
            worth[i] = -(winner >= 0 || depth == 1 ? value[me] : Against(value, p.Gangs, me));
            if (winner >= 0 && winner == me || depth == 1 && (i == 0 || value[me] > top[me])) { top = value; best = moves[i]; if (winner == me) return top; }
        }
        if (depth == 1) return top;
        moves = moves[..n];
        worth.Sort(moves);
        for (int i = 0; i < Math.Min(n, width); i++)
        {
            var next = p;
            Play(ref next, moves[i] / 256, moves[i] % 256);
            int winner = Winner(next);
            PerGang value;
            if (winner >= 0) value = Ended(p, winner, depth);
            else if (Follow(next, depth - 1, Theirs, out _, limit) is { } followed) value = followed;
            else return null;
            if (i == 0 || value[me] > top[me]) { top = value; best = moves[i]; }
        }
        return top;
    }

    /// <summary>
    /// Alpha-beta, scored for <paramref name="me"/>, as if every other gang played against him; null when the time is up.
    /// </summary>
    private static int? Search(in Position p, int depth, int alpha, int beta, int me, Limit? limit)
    {
        int winner = Winner(p);
        if (winner >= 0) return winner == Nobody ? 0 : winner == me ? Won + depth : -Won - depth; // win sooner, lose later
        if (depth <= 0) return Score(p, me);
        if (depth >= 2 && limit?.Spent() == true) return null;
        Span<int> moves = stackalloc int[MaxMoves];
        int n = Moves(p, moves);
        if (n == 0)
        {
            var pass = p;
            pass.ToMove = Next(p);
            return Search(pass, depth - 1, alpha, beta, me, limit);
        }
        for (int i = 0; i < n; i++)
        {
            var next = p;
            Play(ref next, moves[i] / 256, moves[i] % 256);
            if (Search(next, depth - 1, alpha, beta, me, limit) is not { } v) return null;
            if (p.ToMove == me) alpha = Math.Max(alpha, v); else beta = Math.Min(beta, v);
            if (alpha >= beta) break;
        }
        return p.ToMove == me ? alpha : beta;
    }

    // ── Words ───────────────────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove) => DescribePhase(board, toMove, p => $"the {Ordinals[Side(p)]} gang");

    private static readonly string[] Ordinals = ["first", "second", "third", "fourth"];

    private static string GoldHome(Board board, Func<Player, string> name) =>
        (GangsIn(board) == 2 ? "Gold home: " : "Points: ") + string.Join(", ", PlayerTurns.InPlay(GangsIn(board)).Select(p => $"{name(p)} {Home(board, p)}"));

    /// <summary>How many of a gang's thieves are still outside, with three or four gangs.</summary>
    public static int Waiting(Board board, Player player) =>
        GangsIn(board) == 2 ? 0 : Math.Max(0, Outside - Enumerable.Range(0, Floor).Count(i => board.GetPiece(i) == PieceType.Statue && board.GetCount(i) == (int)player));

    public string? DescribePhase(Board board, Player toMove, Func<Player, string> name)
    {
        if (!IsValidBoard(board) || Result(board) != GameResult.InProgress || ToMove(board) != toMove) return null;
        if (!Awake(board)) return "The Gorgon sisters are asleep over their gold. Wake them to start: nobody knows which way they'll look.";
        int caught = board.GetCount(CaughtCell);
        string news = caught switch { 0 => "", 1 => "Turned to stone! The sisters now turn the other way. ", _ => "Two turned to stone! The sisters now turn the other way. " };
        string score = $"{GoldHome(board, name)} (first to {Target(board.Variant, board.Players)}). ";
        int left = QuietLimit - board.GetCount(QuietCell);
        string clock = left <= 10 ? $" {Counted.Of(left, "quiet move")} left before the richer gang wins." : "";
        return $"{news}{score}Move a thief 1, 2 or 3 spaces: the sisters turn as many notches, to the marks numbered 1, 2 and 3.{clock}";
    }

    public string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (!IsValidBoard(board)) return null;
        string gold = GoldHome(board, name) + ".";
        var gangs = PlayerTurns.InPlay(GangsIn(board));
        if (gangs.Any(p => Home(board, p) >= Target(board.Variant, board.Players))) return gold;
        var standing = gangs.Where(p => Standing(board, p) > 0).ToList();
        if (standing.Count is 0 || standing.Count == gangs.Count) return gold;
        return $"Every thief of {name(gangs.First(p => !standing.Contains(p)))}'s gang is stone. {gold}";
    }

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (IsWake(from) || from == -1)
            return $"The sisters wake, looking at {(char)('A' + Gaze(after).First)} and {(char)('A' + Gaze(after).Second)}";
        if (!IsFloor(from) || !IsFloor(to)) return null;
        string what = Ring(to) == 0 ? " gold home!" : Ring(to) == Feet && before.GetPiece(from) == PieceType.Pawn ? " takes gold" : "";
        var stone = Enumerable.Range(0, Floor).Where(i => after.GetPiece(i) == PieceType.Statue && before.GetPiece(i) != PieceType.Statue).Select(Name).ToList();
        return $"{Name(from)}–{Name(to)}{what}{(stone.Count > 0 ? $", stone: {string.Join(", ", stone)}" : "")}";
    }
}
