using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Turn to Stone, a game invented for this collection. Two gangs of thieves rob the Gorgon sisters, who stand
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
/// </list>
///
/// Board cells: a 16×16 grid, row = ring, column = spoke (clockwise from above). Row 4 keeps the state, in
/// counts; the rest is unused. A thief is a <see cref="PieceType.Pawn"/>, with gold a <see cref="PieceType.King"/>;
/// a statue belongs to nobody, and its count is who it was (1 or 2; 0 for a fallen pillar). The first move of a
/// game wakes the sisters: where they look (and where the pillars lie) is in the move, so replays agree.
/// </summary>
public sealed class TurnToStoneRules : IGameRules, IAiMoveProvider, IGameActions, IPhaseDescriber, IMoveNotation, IPacedPlay
{
    public GameType Type => GameType.TurnToStone;

    /// <summary>Time to watch the creep, the turn and any petrifying before a computer replies.</summary>
    public int PauseBeforeComputer(Board board) => 1500;

    public const int Size = 16, Spokes = 16, Feet = 3, Rings = Feet + 1, Floor = Rings * Spokes, MaxStep = 3, Thieves = 6;
    public const int QuietLimit = 40;

    /// <summary>State cells: where the first sister looks (spoke + 1, 0 asleep), 1 when they turn anticlockwise, whose turn (1 = O).</summary>
    public const int SistersCell = Floor, AnticlockwiseCell = Floor + 1, TurnCell = Floor + 2;
    /// <summary>Hauls brought home (X, then O), and the cell + 1 of the thief each gang moved last (X, then O).</summary>
    public const int HomeCell = Floor + 3, LastMovedCell = Floor + 5;
    /// <summary>Moves since anything happened, and how many thieves the last move turned to stone.</summary>
    public const int QuietCell = Floor + 7, CaughtCell = Floor + 8;

    /// <summary>Waking the sisters: <c>from = WakeFrom + spoke (0–7) + 8 × pillar (0–15)</c>, <c>to = SistersCell</c>.</summary>
    public const int WakeFrom = 100_000, WakeCodes = 8 * 16;

    public static readonly string[] Variants = ["Three hauls", "Quick raid (two hauls)", "Fallen pillars (three hauls)"];

    /// <summary>How many hauls win the game.</summary>
    public static int Target(int variant) => variant == 1 ? 2 : 3;

    private readonly Random _random;
    private readonly TimeSpan _thinkingTime;

    public TurnToStoneRules() : this(new Random()) { }

    public TurnToStoneRules(Random random, TimeSpan? thinkingTime = null)
    {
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
    private static Player Other(Player p) => p == Player.X ? Player.O : Player.X;
    private static int Side(Player p) => p == Player.O ? 1 : 0;

    public static bool Awake(Board board) => board.GetCount(SistersCell) > 0;
    /// <summary>The spokes the two sisters look along.</summary>
    public static (int First, int Second) Gaze(Board board)
    {
        int g = board.GetCount(SistersCell) - 1;
        return (g, (g + Spokes / 2) % Spokes);
    }
    public static int Home(Board board, Player player) => board.GetCount(HomeCell + Side(player));
    public static int Standing(Board board, Player player) => Enumerable.Range(0, Floor).Count(i => board[i] == player);
    public static Player ToMove(Board board) => board.GetCount(TurnCell) == 1 ? Player.O : Player.X;

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        for (int half = 0; half < 2; half++)
            for (int k = 0; k < Thieves; k++)
                board.MakeMove(Cell(0, half * 8 + k), k % 2 == 0 ? Player.X : Player.O, PieceType.Pawn);
    }

    // ── A position the computer can search quickly ──────────────────

    [InlineArray(Floor)]
    private struct Cells { private byte _first; }

    private const byte Empty = 0, Stone = 3, Gold = 4; // a thief is 1 (X) or 2 (O), plus Gold when carrying

    private struct Position
    {
        public Cells At;
        public int Home0, Home1, Left0, Left1, Last0, Last1, Gaze, Turn, ToMove, Quiet, Caught, Target;

        public readonly int Home(int side) => side == 0 ? Home0 : Home1;
        public readonly int Left(int side) => side == 0 ? Left0 : Left1;
    }

    private static int Owner(byte v) => v is Empty or Stone ? -1 : (v & 3) - 1;

    private static Position Read(Board board)
    {
        var p = new Position
        {
            Home0 = board.GetCount(HomeCell), Home1 = board.GetCount(HomeCell + 1),
            Last0 = board.GetCount(LastMovedCell) - 1, Last1 = board.GetCount(LastMovedCell + 1) - 1,
            Gaze = board.GetCount(SistersCell) - 1, Turn = board.GetCount(AnticlockwiseCell) == 1 ? -1 : 1,
            ToMove = board.GetCount(TurnCell), Quiet = board.GetCount(QuietCell), Target = Target(board.Variant),
        };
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
            if (side == 0) p.Left0++; else if (side == 1) p.Left1++;
        }
        return p;
    }

    /// <summary>Writes the moves of the side to move as <c>from × 256 + to</c>, or none when it can't move.</summary>
    private static int Moves(in Position p, Span<int> moves)
    {
        int n = Moves(p, moves, p.ToMove == 0 ? p.Last0 : p.Last1);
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
        else if (Ring(to) == 0) { v = (byte)(side + 1); p.Quiet = 0; if (side == 0) p.Home0++; else p.Home1++; }
        p.At[to] = v;
        if (side == 0) p.Last0 = to; else p.Last1 = to;

        p.Gaze = (p.Gaze + p.Turn * Steps(from, to) + Spokes) % Spokes;
        p.Caught = 0;
        for (int sister = 0; sister < 2; sister++)
        {
            int seen = Seen(p, (p.Gaze + sister * Spokes / 2) % Spokes);
            if (seen < 0) continue;
            if (Owner(p.At[seen]) == 0) p.Left0--; else p.Left1--;
            p.At[seen] = Stone;
            p.Caught++;
        }
        if (p.Caught > 0) { p.Turn = -p.Turn; p.Quiet = 0; }
        p.ToMove = 1 - side;
    }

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
        if (!IsValidBoard(board) || player is not (Player.X or Player.O) || Result(board) != GameResult.InProgress || ToMove(board) != player) return [];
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
        // A gang with no move passes: the other goes again (at the end, whoever is to move no longer matters).
        Span<int> moves = stackalloc int[MaxMoves];
        if (Moves(p, moves) == 0) p.ToMove = 1 - p.ToMove;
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
            else board.MakeMove(i, Owner(v) == 0 ? Player.X : Player.O, (v & Gold) != 0 ? PieceType.King : PieceType.Pawn);
        }
        board.SetCount(HomeCell, p.Home0);
        board.SetCount(HomeCell + 1, p.Home1);
        board.SetCount(LastMovedCell, p.Last0 + 1);
        board.SetCount(LastMovedCell + 1, p.Last1 + 1);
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
        return Winner(p) switch { 0 => GameResult.XWins, 1 => GameResult.OWins, 2 => GameResult.Draw, _ => GameResult.InProgress };
    }

    /// <summary>0 or 1 for the gang that has won, 2 for a draw, -1 while the game goes on.</summary>
    private static int Winner(in Position p)
    {
        if (p.Home0 >= p.Target) return 0;
        if (p.Home1 >= p.Target) return 1;
        if (p.Left0 == 0 && p.Left1 > 0) return 1;
        if (p.Left1 == 0 && p.Left0 > 0) return 0;
        bool over = p.Left0 == 0 || p.Quiet >= QuietLimit;
        if (!over)
        {
            Span<int> moves = stackalloc int[MaxMoves];
            if (Moves(p, moves) > 0) return -1;
            var other = p;
            other.ToMove = 1 - p.ToMove;
            if (Moves(other, moves) > 0) return -1;
        }
        int lead = p.Home0 != p.Home1 ? p.Home0 - p.Home1 : p.Left0 - p.Left1;
        return lead > 0 ? 0 : lead < 0 ? 1 : 2;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer player ─────────────────────────────────────────────

    private const int Won = 1_000_000;

    /// <summary>For the side to move: gold home, thieves standing, how far along each is, and who stands in the sisters' next three notches.</summary>
    private static int Score(in Position p)
    {
        int s0 = p.Home0 * 400 + p.Left0 * 200, s1 = p.Home1 * 400 + p.Left1 * 200;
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
                    int s = gold ? 200 + (Feet - r) * 22 : r * 20;
                    if (!sheltered && r > 0 && (danger >> spoke & 1) != 0) s -= (side == p.ToMove ? 20 : 50) + (gold ? 20 : 0);
                    if (side == 0) s0 += s; else s1 += s;
                }
                sheltered = true;
            }
        }
        return p.ToMove == 0 ? s0 - s1 : s1 - s0;
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board) || !Awake(board)) return 0;
        var p = Read(board);
        int s = Winner(p) switch { 2 => 0, -1 => Score(p), int w => w == p.ToMove ? Won : -Won };
        return ToMove(board) == maximizer ? s : -s;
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

        int depth = difficulty switch { Difficulty.Easy => 1, Difficulty.Medium => 2, _ => 8 };
        long deadline = difficulty == Difficulty.Hard ? Stopwatch.GetTimestamp() + (long)(_thinkingTime.TotalSeconds * Stopwatch.Frequency) : long.MaxValue;
        int best = moves[0];
        for (int d = Math.Min(depth, 2); d <= depth; d++)
        {
            int bestSoFar = moves[0], alpha = -2 * Won;
            foreach (int m in moves)
            {
                var next = p;
                Play(ref next, m / 256, m % 256);
                int? v = Search(next, d - 1, -2 * Won, -alpha, deadline);
                if (v is null) return Encode(best); // out of time: the last full search decides
                if (-v.Value > alpha) { alpha = -v.Value; bestSoFar = m; }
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

    private static int Encode(int move) => Encode(move / 256, move % 256);
    private static int Encode(int from, int to) => (from + 1) * 10000 + to;

    /// <summary>Alpha-beta, scored for the side to move; null when the time is up.</summary>
    private static int? Search(in Position p, int depth, int alpha, int beta, long deadline)
    {
        int winner = Winner(p);
        if (winner >= 0) return winner == 2 ? 0 : winner == p.ToMove ? Won + depth : -Won - depth; // win sooner, lose later
        if (depth <= 0) return Score(p);
        if (depth >= 2 && Stopwatch.GetTimestamp() > deadline) return null;
        Span<int> moves = stackalloc int[MaxMoves];
        int n = Moves(p, moves);
        if (n == 0)
        {
            var pass = p;
            pass.ToMove = 1 - p.ToMove;
            return -Search(pass, depth - 1, -beta, -alpha, deadline);
        }
        for (int i = 0; i < n; i++)
        {
            var next = p;
            Play(ref next, moves[i] / 256, moves[i] % 256);
            if (Search(next, depth - 1, -beta, -alpha, deadline) is not { } reply) return null;
            if (-reply > alpha) alpha = -reply;
            if (alpha >= beta) break;
        }
        return alpha;
    }

    // ── Words ───────────────────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove) => DescribePhase(board, toMove, p => p == Player.X ? "the first gang" : "the second gang");

    public string? DescribePhase(Board board, Player toMove, Func<Player, string> name)
    {
        if (!IsValidBoard(board) || Result(board) != GameResult.InProgress || ToMove(board) != toMove) return null;
        if (!Awake(board)) return "The Gorgon sisters are asleep over their gold. Wake them to start: nobody knows which way they'll look.";
        int caught = board.GetCount(CaughtCell);
        string news = caught switch { 0 => "", 1 => "Turned to stone! The sisters now turn the other way. ", _ => "Two turned to stone! The sisters now turn the other way. " };
        string score = $"Gold home: {name(Player.X)} {Home(board, Player.X)}, {name(Player.O)} {Home(board, Player.O)} (first to {Target(board.Variant)}). ";
        int left = QuietLimit - board.GetCount(QuietCell);
        string clock = left <= 10 ? $" {left} quiet moves left before the richer gang wins." : "";
        return $"{news}{score}Move a thief 1, 2 or 3 spaces: the sisters turn as many notches, to the marks numbered 1, 2 and 3.{clock}";
    }

    public string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (!IsValidBoard(board)) return null;
        int x = Home(board, Player.X), o = Home(board, Player.O);
        string gold = $"Gold home: {name(Player.X)} {x}, {name(Player.O)} {o}.";
        if (Math.Max(x, o) >= Target(board.Variant)) return gold;
        foreach (var p in (Player[])[Player.X, Player.O])
            if (Standing(board, p) == 0 && Standing(board, Other(p)) > 0) return $"Every thief of {name(p)}'s gang is stone. {gold}";
        return gold;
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
