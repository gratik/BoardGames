using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Backgammon, as a single game or as a match to a number of points with the doubling cube. X moves from point 24 down to 1 and bears off from
/// its home board (1–6); O moves from 1 up to 24 and bears off from 19–24. X rolls first.
///
/// Variant 1 is <b>Nard</b> (Long Nardy): both sides travel the same way round the board, each from
/// a single stack (its "head") on the point diagonally opposite the other's. There is no hitting:
/// one checker blocks a point. Only one checker may leave the head each turn (two on a first roll
/// of 6-6, 4-4 or 3-3), and nobody may build six blocked points in a row unless an enemy checker is
/// already past them. Everything is worked out in each player's own point numbers
/// (<see cref="Num"/>, <see cref="Index"/>): 24 is where they start and 1–6 is their home.
///
/// Variants 2–4 are <b>matches</b> to 3, 5 and 7 points. Each game is worth the cube, twice that for a gammon (the
/// loser has borne nothing off) and three times for a backgammon (and still has a checker on the bar or in the
/// winner's home). Before rolling, a player may offer to double if the cube is in the middle or on their side; the
/// other takes it, and then holds the cube, or drops and loses the game at its old value. The first game after
/// somebody comes within a point of the match is played without the cube (the Crawford rule). Each game opens with
/// one die each: the higher starts, with both dice.
///
/// Variants 5 and 6 are the other two games of Greek tavli. In <b>Plakoto</b> all 15 checkers start on the
/// opponent's 1-point and nothing is hit: landing on a single enemy checker <i>pins</i> it there until you leave.
/// Pinning the last checker on their starting point (the "mother") wins at once, if your own has set out; both
/// mothers pinned is a draw. In <b>Fevga</b> both sides go the same way round, as in Nard, one checker blocks a
/// point, and the first checker must pass the opponent's starting point before any other may move.
///
/// Variants 7–9 are <b>tavli</b>, the match the Greeks play: Portes (Backgammon), Plakoto and Fevga in turn, one
/// point for a game and two for a double one, never three, with no cube. The first game opens with one die each;
/// after that the winner of the last game rolls first.
///
/// Board cells (6×6 board, counts in <see cref="Board.GetCount"/>):
/// <code>
///   0–23  points 1–24 (owner = colour, count = checkers)
///   24/25 the bar for X / O        26/27 borne off for X / O
///   28    dice in hand: owner = player using them, count = remaining dice as base-7 digits
///   29    whose turn it is to roll (owner)
///   30    Nard only: checkers the mover may still take from the head this turn (count)
///   31    Plakoto only: the points where a checker lies pinned under the owner's (a bit each)
///   31/32 matches: points won by X / O
///   33    matches: the doubling cube (count = its value, owner = who holds it, none in the middle)
///   34    matches: the stage (0 play, 1 a double to answer, 2 between games) + 10 × the Crawford game (1 now, 2 played)
///   35    matches: how the last game was won: winner (1 X, 2 O) + 10 × (0 dropped, 1 to 3 its worth) + 100 × points
///         tavli: O's points are in 32, X's in thousands in 35, and 34 has 10 × the game being played (0 Portes to 2 Fevga)
/// </code>
/// Rolling is a move whose dice are chosen by the roller and recorded in the history
/// (<c>from = <see cref="RollFrom"/> + 10·d1 + d2</c>, <c>to = <see cref="DiceCell"/></c>), so replays,
/// undo and online games reproduce the same rolls. Each checker move then uses one die; while dice
/// remain, the opponent has no legal move, so the engine keeps the turn with the mover.
/// </summary>
public sealed class BackgammonRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.Backgammon;

    public const int BoardDimension = 6;
    public const int XBar = 24, OBar = 25, XOff = 26, OOff = 27, DiceCell = 28, RollerCell = 29, HeadCell = 30,
        XPoints = 31, OPoints = 32, CubeCell = 33, StageCell = 34, LastGameCell = 35, PinCell = 31;
    /// <summary>The rules variants, by <see cref="Board.Variant"/>: 0 Backgammon, 1 Nard, then matches, then Plakoto and Fevga.</summary>
    public static readonly IReadOnlyList<string> Variants = ["Backgammon", "Nard (Long Nardy)", "Match to 3 points", "Match to 5 points", "Match to 7 points", "Plakoto", "Fevga",
        "Tavli to 3 points (three games in turn)", "Tavli to 5 points (three games in turn)", "Tavli to 7 points (three games in turn)"];
    public const int NardVariant = 1, PlakotoVariant = 5, FevgaVariant = 6, TavliVariant = 7;
    public const int RollFrom = 210_000, DoubleFrom = 210_100, TakeFrom = 210_101, DropFrom = 210_102, NextGameFrom = 210_200;
    public const int MaxCube = 64;
    public const int Checkers = 15;

    private readonly Random _random;

    public BackgammonRules() : this(new Random()) { }

    public BackgammonRules(Random random) => _random = random;

    private static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;
    private static bool IsValidBoard(Board board) => board.Size == BoardDimension && board.Depth == 1;
    public static int BarOf(Player p) => p == Player.X ? XBar : OBar;
    public static int OffOf(Player p) => p == Player.X ? XOff : OOff;
    public static bool IsNard(Board board) => board.Variant == NardVariant;
    public static bool IsPlakoto(Board board) => board.Variant == PlakotoVariant || TavliGame(board) == 1;
    public static bool IsFevga(Board board) => board.Variant == FevgaVariant || TavliGame(board) == 2;
    public static bool IsTavli(Board board) => board.Variant >= TavliVariant;
    /// <summary>Tavli: the game being played (0 Portes, 1 Plakoto, 2 Fevga); -1 in the other variants.</summary>
    private static int TavliGame(Board board) => IsTavli(board) ? board.GetCount(StageCell) / 10 : -1;
    private static readonly string[] TavliGames = ["Portes", "Plakoto", "Fevga"];
    /// <summary>Nard and Fevga: both sides travel the same way round.</summary>
    public static bool SameWay(Board board) => IsNard(board) || IsFevga(board);
    /// <summary>Plakoto: whose checker lies pinned on point cell <paramref name="i"/>, if any.</summary>
    public static Player PinnedOn(Board board, int i) =>
        IsPlakoto(board) && (board.GetCount(PinCell) >> i & 1) != 0 ? Opponent(board[i]) : Player.None;

    // ── Matches ─────────────────────────────────────────────────────

    /// <summary>The points that win the match, or 0 for a single game.</summary>
    public static int MatchTo(Board board) => board.Variant switch { 2 or 7 => 3, 3 or 8 => 5, 4 or 9 => 7, _ => 0 };
    public static bool IsMatch(Board board) => MatchTo(board) > 0;
    public static int Points(Board board, Player p) => IsTavli(board) && p == Player.X ? board.GetCount(LastGameCell) / 1000 : board.GetCount(p == Player.X ? XPoints : OPoints);
    public static int Cube(Board board) => Math.Max(1, board.GetCount(CubeCell));
    public static Player CubeHolder(Board board) => board[CubeCell];

    public enum MatchStage { Play = 0, Doubled = 1, Between = 2 }
    public static MatchStage StageOf(Board board) => (MatchStage)(board.GetCount(StageCell) % 10);
    /// <summary>Whether this is the Crawford game, played without the cube.</summary>
    public static bool IsCrawford(Board board) => !IsTavli(board) && board.GetCount(StageCell) / 10 == 1;

    private static void SetStage(Board board, MatchStage stage) => board.SetCount(StageCell, board.GetCount(StageCell) / 10 * 10 + (int)stage);

    private static void SetCube(Board board, int value, Player holder)
    {
        board.MakeMove(CubeCell, holder, PieceType.Mark);
        board.SetCount(CubeCell, value);
    }

    private bool CanDouble(Board board, Player p) =>
        IsMatch(board) && !IsTavli(board) && MustRoll(board, p) && !IsCrawford(board) && (CubeHolder(board) == Player.None || CubeHolder(board) == p)
        && Cube(board) < MaxCube && Points(board, p) + Cube(board) < MatchTo(board); // doubling past the points you need gains nothing

    /// <summary>Whether <paramref name="p"/> has a double to answer.</summary>
    private static bool MustAnswer(Board board, Player p) => StageOf(board) == MatchStage.Doubled && Roller(board) == Opponent(p);

    /// <summary>Whether <paramref name="p"/> is to throw the opening dice of the next game.</summary>
    private bool MustOpen(Board board, Player p) =>
        IsMatch(board) && StageOf(board) == MatchStage.Between && Roller(board) == p && CheckResult(board) == GameResult.InProgress;

    /// <summary>1 for a plain win, 2 for a gammon, 3 for a backgammon, once <paramref name="winner"/> has borne off everything.</summary>
    public static int Worth(Board board, Player winner)
    {
        var loser = Opponent(winner);
        if (IsTavli(board)) return board.GetCount(OffOf(loser)) == 0 || board.GetCount(OffOf(winner)) < Checkers ? 2 : 1; // or the mother pinned
        if (board.GetCount(OffOf(loser)) > 0) return 1;
        return board.GetCount(BarOf(loser)) > 0 || Enumerable.Range(1, 6).Any(n => board[Index(false, winner, n)] == loser) ? 3 : 2;
    }

    /// <summary>Scores a finished game (<paramref name="worth"/> 0 for a dropped double) and waits for the next, unless the match is won.</summary>
    private static void EndGame(Board board, Player winner, int worth)
    {
        int points = Cube(board) * Math.Max(1, worth), cell = winner == Player.X ? XPoints : OPoints;
        board.SetCount(cell, board.GetCount(cell) + points);
        board.SetCount(LastGameCell, (winner == Player.X ? 1 : 2) + 10 * worth + 100 * points);
        SetDice(board, winner, []);
        board.MakeMove(RollerCell, Opponent(winner), PieceType.Hit); // the loser throws the next opening dice
        SetStage(board, MatchStage.Between);
    }

    /// <summary>Tavli: scores a finished game (<paramref name="winner"/> none when both mothers are pinned); the winner starts the next.</summary>
    private static void EndTavliGame(Board board, Player winner, Player mover)
    {
        int worth = winner == Player.None ? 0 : Worth(board, winner), x = Points(board, Player.X) + (winner == Player.X ? worth : 0);
        if (winner == Player.O) board.SetCount(OPoints, board.GetCount(OPoints) + worth);
        board.SetCount(LastGameCell, 1000 * x + (winner == Player.None ? 3 : (int)winner + 10 * worth + 100 * worth));
        SetDice(board, mover, []);
        board.MakeMove(RollerCell, winner == Player.None ? mover : winner, PieceType.Hit);
        SetStage(board, MatchStage.Between);
    }

    /// <summary>Tavli: sets out the next of the three games, for the last one's winner to roll first.</summary>
    private void NextTavliGame(Board board)
    {
        board.UndoMove(PinCell);
        board.SetCount(StageCell, (TavliGame(board) + 1) % 3 * 10);
        Write(board, StartOf(board));
    }

    /// <summary>A fresh board for the next game, opened by the higher of the two dice.</summary>
    private static void OpenGame(Board board, int xDie, int oDie)
    {
        if (IsTavli(board)) // the first game: Portes
        {
            SetStage(board, MatchStage.Play);
            SetDice(board, xDie > oDie ? Player.X : Player.O, [xDie, oDie]);
            board.UndoMove(RollerCell);
            return;
        }
        int crawford = board.GetCount(StageCell) / 10;
        bool nearlyWon = Math.Max(Points(board, Player.X), Points(board, Player.O)) == MatchTo(board) - 1;
        crawford = crawford == 1 ? 2 : crawford == 0 && nearlyWon ? 1 : crawford;
        Write(board, StartingPosition());
        board.SetCount(StageCell, crawford * 10);
        SetCube(board, 1, Player.None);
        SetDice(board, xDie > oDie ? Player.X : Player.O, [xDie, oDie]);
        board.UndoMove(RollerCell);
    }

    private static bool IsOpening(int from) =>
        from >= NextGameFrom && from < NextGameFrom + 100 && (from - NextGameFrom) / 10 is >= 1 and <= 6
        && (from - NextGameFrom) % 10 is >= 1 and <= 6 && (from - NextGameFrom) / 10 != (from - NextGameFrom) % 10;

    private int OpeningDice()
    {
        int x = _random.Next(1, 7), o = _random.Next(1, 6);
        return NextGameFrom + x * 10 + (o >= x ? o + 1 : o); // a tie is thrown again
    }

    /// <summary>"Blue won a gammon: 4 points."</summary>
    private static string LastGameText(Board board, Func<Player, string> name)
    {
        int last = board.GetCount(LastGameCell) % 1000;
        if (last == 0) return "";
        if (last == 3) return "Both mothers were pinned, so nobody scores. ";
        string who = name(last % 10 == 1 ? Player.X : Player.O);
        string how = (last / 10 % 10) switch { 0 => "won, as the double was dropped", 1 => "won the game", 2 => IsTavli(board) ? "won a double game" : "won a gammon", _ => "won a backgammon" };
        return $"{who} {how}: {last / 100} point{(last / 100 == 1 ? "" : "s")}. ";
    }

    private static string ScoreText(Board board, Player me)
    {
        if (IsTavli(board)) return $"Tavli to {MatchTo(board)}, now {TavliGames[TavliGame(board)]}: you {Points(board, me)}, them {Points(board, Opponent(me))}. ";
        int cube = Cube(board);
        string held = IsCrawford(board) ? "no doubling this game (Crawford rule)"
            : cube == 1 ? "cube in the middle"
            : $"cube at {cube}, {(CubeHolder(board) == me ? "yours" : "theirs")}";
        return $"Match to {MatchTo(board)}: you {Points(board, me)}, them {Points(board, Opponent(me))}; {held}. ";
    }

    /// <summary>
    /// <paramref name="p"/>'s own number (1–24) for point cell <paramref name="i"/>: they start at 24,
    /// move down, and their home board is 1–6.
    /// </summary>
    public static int Num(bool nard, Player p, int i) => p == Player.X ? i + 1 : nard ? (i + 12) % 24 + 1 : 24 - i;

    /// <summary>The point cell that is <paramref name="p"/>'s number <paramref name="n"/> (1–24).</summary>
    public static int Index(bool nard, Player p, int n) => p == Player.X ? n - 1 : nard ? (n + 11) % 24 : 24 - n;

    /// <summary>The cell where <paramref name="p"/>'s checkers start in Nard and Fevga.</summary>
    public static int HeadOf(Player p) => Index(true, p, 24);

    // ── Plain position used for move generation and search ───────────

    /// <summary>Points as signed counts (X positive, O negative), plus bar and borne-off counts.</summary>
    private sealed class Pos
    {
        public readonly int[] Pt = new int[24];
        public int BarX, BarO, OffX, OffO;
        /// <summary>Both sides go the same way round and one checker blocks a point (Nard and Fevga).</summary>
        public bool Nard;
        public bool Fevga, Plakoto;
        /// <summary>Plakoto: the points with a checker pinned under the owner's, a bit each.</summary>
        public int Pins;

        /// <summary><paramref name="p"/>'s checkers on point cell <paramref name="i"/>, a pinned one included.</summary>
        public int CountOf(Player p, int i)
        {
            int n = p == Player.X ? Pt[i] : -Pt[i];
            return n > 0 ? n : n < 0 && (Pins >> i & 1) != 0 ? 1 : 0;
        }

        public Pos Clone()
        {
            var c = new Pos { BarX = BarX, BarO = BarO, OffX = OffX, OffO = OffO, Nard = Nard, Fevga = Fevga, Plakoto = Plakoto, Pins = Pins };
            Array.Copy(Pt, c.Pt, 24);
            return c;
        }

        public string Key => string.Join(',', Pt) + $"|{BarX},{BarO},{OffX},{OffO},{Pins}";
    }

    private static Pos Read(Board board)
    {
        var p = new Pos { Nard = SameWay(board), Fevga = IsFevga(board), Plakoto = IsPlakoto(board) };
        for (int i = 0; i < 24; i++)
            p.Pt[i] = board[i] == Player.X ? board.GetCount(i) : board[i] == Player.O ? -board.GetCount(i) : 0;
        p.BarX = board.GetCount(XBar); p.BarO = board.GetCount(OBar);
        if (p.Plakoto) p.Pins = board.GetCount(PinCell);
        p.OffX = board.GetCount(XOff); p.OffO = board.GetCount(OOff);
        return p;
    }

    private static void SetCell(Board board, int cell, Player owner, int n)
    {
        if (n <= 0) { board.UndoMove(cell); return; }
        board.MakeMove(cell, owner, PieceType.Pawn);
        board.SetCount(cell, n);
    }

    private static void Write(Board board, Pos p)
    {
        for (int i = 0; i < 24; i++)
            SetCell(board, i, p.Pt[i] > 0 ? Player.X : Player.O, Math.Abs(p.Pt[i]));
        SetCell(board, XBar, Player.X, p.BarX); SetCell(board, OBar, Player.O, p.BarO);
        SetCell(board, XOff, Player.X, p.OffX); SetCell(board, OOff, Player.O, p.OffO);
        if (!p.Plakoto) return;
        if (p.Pins == 0) board.UndoMove(PinCell);
        else { board.MakeMove(PinCell, Player.X, PieceType.Hit); board.SetCount(PinCell, p.Pins); }
    }

    // ── Dice state ──────────────────────────────────────────────────

    public static (Player Owner, List<int> Dice) DiceInHand(Board board)
    {
        var dice = new List<int>();
        for (int n = board.GetCount(DiceCell); n > 0; n /= 7) dice.Add(n % 7);
        return (board[DiceCell], dice);
    }

    private static void SetDice(Board board, Player owner, IEnumerable<int> dice)
    {
        int code = 0;
        foreach (var d in dice.OrderBy(d => d)) code = code * 7 + d;
        if (code == 0) { board.UndoMove(DiceCell); return; }
        board.MakeMove(DiceCell, owner, PieceType.Hit);
        board.SetCount(DiceCell, code);
    }

    public static Player Roller(Board board) => board[RollerCell];

    // ── Single steps ────────────────────────────────────────────────

    /// <summary>A checker move: from a point (0–23) or the bar, to a point or off, using one die.</summary>
    private readonly record struct Step(int From, int To, int Die);

    private static bool AllHome(Pos s, Player p)
    {
        if ((p == Player.X ? s.BarX : s.BarO) > 0) return false;
        for (int i = 0; i < 24; i++)
            if (s.CountOf(p, i) > 0 && Num(s.Nard, p, i) > 6) return false;
        return true;
    }

    private static IEnumerable<Step> Steps(Pos s, Player p, int die)
    {
        int sign = p == Player.X ? 1 : -1;
        bool Mine(int i) => s.Pt[i] * sign > 0;
        // Empty or ours; in Backgammon also a single enemy checker (a blot) to hit, and in Plakoto one to
        // pin, unless it is holding one of ours down.
        bool Open(int i) => s.Pt[i] * sign >= (s.Nard || (s.Pins >> i & 1) != 0 ? 0 : -1);

        int bar = p == Player.X ? s.BarX : s.BarO;
        if (bar > 0)
        {
            int entry = Index(s.Nard, p, 25 - die);
            if (Open(entry)) yield return new Step(BarOf(p), entry, die);
            yield break; // nothing else may move while a checker is on the bar
        }

        bool home = AllHome(s, p);
        // Fevga: once one checker is out, the rest wait on the start until it has passed the opponent's.
        bool runnerOnly = s.Fevga && s.Pt[HeadOf(p)] * sign < Checkers && !RunnerThrough(s, p);
        for (int i = 0; i < 24; i++)
        {
            if (!Mine(i) || runnerOnly && i == HeadOf(p)) continue;
            int n = Num(s.Nard, p, i), target = n - die;
            if (target >= 1)
            {
                int to = Index(s.Nard, p, target);
                if (Open(to)) yield return new Step(i, to, die);
                continue;
            }
            if (!home) continue;
            // A larger die may bear off only the furthest checker from home.
            bool furthest = Enumerable.Range(0, 24).All(k => s.CountOf(p, k) == 0 || Num(s.Nard, p, k) <= n);
            if (target == 0 || furthest) yield return new Step(i, OffOf(p), die);
        }
    }

    /// <summary>
    /// Nard: six or more of <paramref name="p"/>'s points in a row along the opponent's path, with no
    /// opponent checker already past them.
    /// </summary>
    private static bool IllegalPrime(Pos s, Player p)
    {
        var them = Opponent(p);
        int sign = p == Player.X ? 1 : -1;
        int ahead = 25; // the opponent's most advanced checker still on the board, in their numbers
        for (int i = 0; i < 24; i++)
            if (s.Pt[i] * sign < 0) ahead = Math.Min(ahead, Num(true, them, i));
        int run = 0;
        for (int m = 1; m <= 24; m++)
        {
            run = s.Pt[Index(true, them, m)] * sign > 0 ? run + 1 : 0;
            if (run >= 6 && ahead > m - run + 1 && ahead <= 24) return true;
        }
        return false;
    }

    /// <summary>Fevga: has a checker of <paramref name="p"/>'s passed the opponent's starting point (their 12)?</summary>
    private static bool RunnerThrough(Pos s, Player p) =>
        (p == Player.X ? s.OffX : s.OffO) > 0 || Enumerable.Range(1, 11).Any(n => s.CountOf(p, Index(true, p, n)) > 0);

    /// <summary>Fevga: all six points of <paramref name="p"/>'s starting quarter (19–24) blocked at once.</summary>
    private static bool StartWalled(Pos s, Player p) =>
        Enumerable.Range(19, 6).All(n => s.CountOf(p, Index(true, p, n)) > 0);

    /// <summary>
    /// Fevga: six points in a row with all 15 enemy checkers gathered right behind them. Such a wall
    /// must be opened, if the dice allow it, so that the opponent can move.
    /// </summary>
    private static bool Smothers(Pos s, Player p)
    {
        var them = Opponent(p);
        for (int m = 7; m <= 24; m++)
            if (s.CountOf(them, Index(true, them, m)) == Checkers)
                return Enumerable.Range(m - 6, 6).All(n => s.CountOf(p, Index(true, them, n)) > 0);
        return false;
    }

    private static void Apply(Pos s, Player p, Step st)
    {
        int sign = p == Player.X ? 1 : -1;
        if (st.From == BarOf(p)) { if (p == Player.X) s.BarX--; else s.BarO--; }
        else
        {
            s.Pt[st.From] -= sign;
            if (s.Pt[st.From] == 0 && (s.Pins >> st.From & 1) != 0) // Plakoto: the pinned checker is free again
            {
                s.Pt[st.From] = -sign;
                s.Pins &= ~(1 << st.From);
            }
        }

        if (st.To == OffOf(p)) { if (p == Player.X) s.OffX++; else s.OffO++; return; }
        if (s.Plakoto && s.Pt[st.To] * sign == -1) // pin it
        {
            s.Pt[st.To] = sign;
            s.Pins |= 1 << st.To;
            return;
        }
        if (s.Pt[st.To] * sign == -1) // hit a blot
        {
            s.Pt[st.To] = 0;
            if (p == Player.X) s.BarO++; else s.BarX++;
        }
        s.Pt[st.To] += sign;
    }

    // ── Whole-turn sequences ────────────────────────────────────────

    private sealed record Sequence(List<Step> Steps, Pos Result);

    /// <summary>
    /// Every way to play the dice that uses as many as possible (and the larger die when only one
    /// can be used), de-duplicated by resulting position.
    /// </summary>
    private static List<Sequence> Sequences(Pos start, Player p, List<int> dice, int headLeft)
    {
        var results = new Dictionary<string, Sequence>();
        var seen = new HashSet<string>();
        int best = 0;
        int head = start.Nard && !start.Fevga ? HeadOf(p) : -1;

        void Walk(Pos s, List<int> left, List<Step> path, int fromHead)
        {
            // Different orders often reach the same position: explore each (position, dice left, first step) once.
            string first = path.Count > 0 ? $"{path[0].From}>{path[0].To}" : "";
            if (!seen.Add($"{s.Key}|{string.Join(',', left.Order())}|{first}|{fromHead}")) return;
            bool any = false;
            foreach (var die in left.Distinct())
            {
                foreach (var st in Steps(s, p, die))
                {
                    bool leavesHead = st.From == head;
                    if (leavesHead && fromHead == 0) continue;
                    var next = s.Clone();
                    Apply(next, p, st);
                    if (s.Fevga ? StartWalled(next, p) && !StartWalled(s, p)
                        : s.Nard && IllegalPrime(next, p) && !IllegalPrime(s, p)) continue;
                    any = true;
                    var rest = new List<int>(left);
                    rest.Remove(die);
                    Walk(next, rest, [.. path, st], leavesHead ? fromHead - 1 : fromHead);
                }
            }
            if (any) return;
            if (path.Count < best) return;
            if (path.Count > best) { best = path.Count; results.Clear(); }
            results.TryAdd($"{s.Key}#{first}", new Sequence(path, s));
        }

        Walk(start, dice, [], headLeft);

        var list = results.Values.ToList();
        if (start.Fevga && list.Any(q => !Smothers(q.Result, p))) list = list.Where(q => !Smothers(q.Result, p)).ToList();
        // Only one die playable from two different dice: the larger must be used if it can be.
        if (best == 1 && dice.Count == 2 && dice[0] != dice[1])
        {
            int larger = dice.Max();
            if (list.Any(q => q.Steps[0].Die == larger)) list = list.Where(q => q.Steps[0].Die == larger).ToList();
        }
        return list;
    }

    private string? _cacheKey;
    private List<Sequence> _cache = [];

    private List<Sequence> LegalSequences(Board board, Player p)
    {
        var (owner, dice) = DiceInHand(board);
        if (owner != p || dice.Count == 0) return [];
        var pos = Read(board);
        int headLeft = pos.Nard && !pos.Fevga ? board.GetCount(HeadCell) : 0;
        string key = $"{p}|{string.Join(',', dice)}|{pos.Key}|{pos.Nard}|{pos.Fevga}|{pos.Plakoto}|{headLeft}";
        if (key == _cacheKey) return _cache;
        _cache = Sequences(pos, p, dice, headLeft); // doubles are stored as four dice, so this is exactly what's left
        _cacheKey = key;
        return _cache;
    }

    private List<Step> LegalFirstSteps(Board board, Player p) =>
        LegalSequences(board, p).Where(q => q.Steps.Count > 0).Select(q => q.Steps[0]).Distinct().ToList();

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        Write(board, StartOf(board));
        board.MakeMove(RollerCell, Player.X, PieceType.Hit);
        if (!IsMatch(board)) return;
        if (!IsTavli(board)) SetCube(board, 1, Player.None);
        SetStage(board, MatchStage.Between); // the opening dice first
    }

    /// <summary>How the game now being played is set out.</summary>
    private static Pos StartOf(Board board)
    {
        var p = new Pos();
        if (IsPlakoto(board))
        {
            p.Pt[23] = Checkers;  // X on O's 1-point, O on X's
            p.Pt[0] = -Checkers;
        }
        else if (SameWay(board))
        {
            p.Pt[HeadOf(Player.X)] = Checkers;   // X's head: point 24
            p.Pt[HeadOf(Player.O)] = -Checkers;  // O's head: diagonally opposite (X's point 12)
        }
        else p = StartingPosition();
        return p;
    }

    private static Pos StartingPosition()
    {
        var p = new Pos();
        p.Pt[23] = 2; p.Pt[12] = 5; p.Pt[7] = 3; p.Pt[5] = 5;      // X: 24, 13, 8, 6
        p.Pt[0] = -2; p.Pt[11] = -5; p.Pt[16] = -3; p.Pt[18] = -5; // O: 1, 12, 17, 19
        return p;
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        if (IsMatch(board))
            return Points(board, Player.X) >= MatchTo(board) ? GameResult.XWins
                : Points(board, Player.O) >= MatchTo(board) ? GameResult.OWins : GameResult.InProgress;
        return GameOver(board);
    }

    /// <summary>The result of the one game on the board, whatever the match stands at.</summary>
    private static GameResult GameOver(Board board)
    {
        if (IsPlakoto(board))
        {
            // A side's mother is pinned: the game, unless the pinner's own mother may still be caught.
            bool xPinned = PinnedOn(board, 23) == Player.X, oPinned = PinnedOn(board, 0) == Player.O;
            if (xPinned && oPinned) return GameResult.Draw;
            if (oPinned && board[23] != Player.X) return GameResult.XWins;
            if (xPinned && board[0] != Player.O) return GameResult.OWins;
        }
        if (board.GetCount(XOff) >= Checkers) return GameResult.XWins;
        if (board.GetCount(OOff) >= Checkers) return GameResult.OWins;
        return GameResult.InProgress;
    }

    private bool MustRoll(Board board, Player p) =>
        StageOf(board) == MatchStage.Play && DiceInHand(board).Dice.Count == 0 && Roller(board) == p && CheckResult(board) == GameResult.InProgress;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || player == Player.None) return [];
        if (MustRoll(board, player)) return [-1];
        if (MustAnswer(board, player)) return [TakeFrom, DropFrom];
        if (MustOpen(board, player)) return [-1];
        return LegalFirstSteps(board, player).Select(s => s.From).Distinct().ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board) || player == Player.None) return [];
        if (MustRoll(board, player))
            return from == -1 ? CanDouble(board, player) ? [DiceCell, CubeCell] : [DiceCell] : IsRoll(from) ? [DiceCell] : from == DoubleFrom && CanDouble(board, player) ? [CubeCell] : [];
        if (MustAnswer(board, player)) return from is TakeFrom or DropFrom ? [CubeCell] : [];
        if (MustOpen(board, player)) return from == -1 || (StartsPlainly(board) ? from == NextGameFrom : IsOpening(from)) ? [DiceCell] : [];
        return LegalFirstSteps(board, player).Where(s => s.From == from).Select(s => s.To).Distinct().ToList();
    }

    /// <summary>Tavli after the first game: the next is set out without dice (encoded as opening dice 0-0), as the last winner starts.</summary>
    private static bool StartsPlainly(Board board) => IsTavli(board) && board.GetCount(LastGameCell) > 0;

    public static bool IsRoll(int from) => from >= RollFrom && from < RollFrom + 100;

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (IsRoll(from))
        {
            if (!MustRoll(board, player)) throw new InvalidOperationException("It isn't this player's roll.");
            int d1 = (from - RollFrom) / 10, d2 = (from - RollFrom) % 10;
            if (d1 is < 1 or > 6 || d2 is < 1 or > 6) throw new ArgumentOutOfRangeException(nameof(from), "Dice must be 1–6.");
            SetDice(board, player, d1 == d2 ? [d1, d1, d1, d1] : [d1, d2]);
            board.UndoMove(RollerCell);
            if (IsNard(board))
            {
                // One checker off the head a turn; a first roll of 6-6, 4-4 or 3-3 may take two.
                bool firstRoll = Math.Abs(Read(board).Pt[HeadOf(player)]) == Checkers;
                SetCell(board, HeadCell, player, firstRoll && d1 == d2 && d1 is 3 or 4 or 6 ? 2 : 1);
            }
            EndTurnIfStuck(board, player);
            return;
        }
        if (from is DoubleFrom or TakeFrom or DropFrom or NextGameFrom || IsOpening(from))
        {
            if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That can't be done now.");
            if (from == DoubleFrom) SetStage(board, MatchStage.Doubled);
            else if (from == TakeFrom) { SetCube(board, Cube(board) * 2, player); SetStage(board, MatchStage.Play); }
            else if (from == DropFrom) EndGame(board, Opponent(player), 0);
            else if (from == NextGameFrom) NextTavliGame(board);
            else OpenGame(board, (from - NextGameFrom) / 10, (from - NextGameFrom) % 10);
            return;
        }
        if (from == -1) throw new ArgumentException("Roll the dice with an encoded roll move.");

        // Use the smallest die that makes this a legal first step (keeps the best sequences available).
        var step = LegalFirstSteps(board, player).Where(s => s.From == from && s.To == to).OrderBy(s => s.Die).FirstOrDefault();
        if (step == default) throw new ArgumentOutOfRangeException(nameof(to), "Not a legal Backgammon move with these dice.");

        var pos = Read(board);
        Apply(pos, player, step);
        Write(board, pos);
        if (IsNard(board) && step.From == HeadOf(player)) SetCell(board, HeadCell, player, board.GetCount(HeadCell) - 1);
        var dice = DiceInHand(board).Dice;
        dice.Remove(step.Die);
        SetDice(board, player, dice);
        EndTurnIfStuck(board, player);
    }

    /// <summary>Dice used up, or none of them playable: the turn passes and the opponent rolls next.</summary>
    private void EndTurnIfStuck(Board board, Player player)
    {
        if (IsTavli(board) && GameOver(board) is var over and not GameResult.InProgress) { EndTavliGame(board, over.Winner(), player); return; }
        if (IsMatch(board) && board.GetCount(OffOf(player)) >= Checkers) { EndGame(board, player, Worth(board, player)); return; }
        if (CheckResult(board) != GameResult.InProgress) { SetDice(board, player, []); board.UndoMove(HeadCell); return; }
        if (DiceInHand(board).Dice.Count == 0 || LegalFirstSteps(board, player).Count == 0)
        {
            SetDice(board, player, []);
            board.UndoMove(HeadCell);
            board.MakeMove(RollerCell, Opponent(player), PieceType.Hit);
        }
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer play ───────────────────────────────────────────────

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board)) return null;
        if (MustOpen(board, player)) return ((StartsPlainly(board) ? NextGameFrom : OpeningDice()) + 1) * 10000 + DiceCell;
        if (MustAnswer(board, player)) return ((TakesDouble(board, player, difficulty) ? TakeFrom : DropFrom) + 1) * 10000 + CubeCell;
        if (CanDouble(board, player) && OffersDouble(board, player, difficulty)) return (DoubleFrom + 1) * 10000 + CubeCell;
        if (MustRoll(board, player))
            return (RollFrom + _random.Next(1, 7) * 10 + _random.Next(1, 7) + 1) * 10000 + DiceCell;

        var sequences = LegalSequences(board, player).Where(q => q.Steps.Count > 0).ToList();
        if (sequences.Count == 0) return null;

        Sequence pick = difficulty == Difficulty.Easy
            ? sequences[_random.Next(sequences.Count)]
            : sequences.OrderByDescending(q => Evaluate(q.Result, player, difficulty == Difficulty.Hard) + _random.NextDouble()).First();
        var first = pick.Steps[0];
        return (first.From + 1) * 10000 + first.To;
    }

    /// <summary>
    /// The chance that <paramref name="roller"/>, about to roll, wins the game from here: a logistic curve fitted to
    /// games of Medium against itself, on the race and the shape of the position.
    /// </summary>
    internal static double WinChance(Board board, Player roller) => WinChance(Read(board), roller);

    private static double WinChance(Pos s, Player roller)
    {
        var (race, lead, shape) = Features(s, roller);
        double z = race ? 0.84 + 0.99 * lead + 0.85 * shape : 0.16 + 0.49 * lead + 0.41 * shape;
        return 1 / (1 + Math.Exp(-z));
    }

    /// <summary>What the winning chance is read from: whether the sides are past each other, the lead in pips, and everything else.</summary>
    private static (bool Race, double Lead, double Shape) Features(Pos s, Player roller)
    {
        var them = Opponent(roller);
        double mine = Pips(s, roller), theirs = Pips(s, them), scale = Math.Sqrt(mine + theirs + 1);
        // Each side's last checker, in its own numbers: they are past each other once these can't meet.
        int Last(Player p) => (p == Player.X ? s.BarX : s.BarO) > 0 ? 25
            : Enumerable.Range(1, 24).LastOrDefault(n => s.Pt[Index(false, p, n)] * (p == Player.X ? 1 : -1) > 0);
        bool race = Last(roller) + Last(them) < 25;
        double shape = (Evaluate(s, roller, true) - Evaluate(s, them, true)) / 2 - (theirs - mine);
        return (race, (theirs - mine) / scale, shape / 10);
    }

    private bool OffersDouble(Board board, Player me, Difficulty difficulty)
    {
        var them = Opponent(me);
        int target = MatchTo(board), theirNeed = target - Points(board, them), myNeed = target - Points(board, me), cube = Cube(board);
        // One more loss loses the match anyway: nothing to fear from a bigger cube.
        if (difficulty != Difficulty.Easy && theirNeed <= cube) return true;
        double p = WinChance(board, me);
        if (difficulty == Difficulty.Easy) return p > 0.6 && _random.Next(4) == 0;
        // Far enough ahead with nothing of theirs borne off, play on for the gammon, unless a plain win is enough.
        var pos = Read(board);
        bool gammonish = !AllHome(pos, them) && board.GetCount(OffOf(them)) == 0;
        if (p > 0.93 && gammonish && myNeed > cube && difficulty == Difficulty.Hard) return false;
        double needed = theirNeed <= 2 * cube && myNeed > 2 * cube ? 0.76 : 0.70; // careful when losing a doubled game would lose the match
        return p >= needed;
    }

    private bool TakesDouble(Board board, Player me, Difficulty difficulty)
    {
        int target = MatchTo(board), cube = Cube(board);
        if (target - Points(board, Opponent(me)) <= cube) return true; // dropping would lose the match
        double p = 1 - WinChance(board, Opponent(me));
        return p >= difficulty switch { Difficulty.Easy => 0.12, _ => 0.25 };
    }

    private static int Pips(Pos s, Player p)
    {
        int pips = 0;
        for (int i = 0; i < 24; i++)
            pips += s.CountOf(p, i) * Num(s.Nard, p, i);
        return pips + 25 * (p == Player.X ? s.BarX : s.BarO);
    }

    /// <summary>
    /// Higher is better for <paramref name="me"/>: race lead, few exposed blots, made points
    /// (especially at home), opponents on the bar and, for Hard, primes (walls of points).
    /// </summary>
    private static double Evaluate(Pos s, Player me, bool hard)
    {
        var them = Opponent(me);
        int sign = me == Player.X ? 1 : -1;
        double score = Pips(s, them) - Pips(s, me);
        score += 6 * ((me == Player.X ? s.OffX : s.OffO) - (me == Player.X ? s.OffO : s.OffX));
        if (s.Plakoto) return score + PlakotoShape(s, me, hard) - PlakotoShape(s, them, hard);
        if (s.Fevga && !RunnerThrough(s, me)) score -= 12;
        if (s.Nard) return score + NardShape(s, me, hard);
        score += 8 * (me == Player.X ? s.BarO : s.BarX);

        bool contact = !(AllHome(s, me) && AllHome(s, them)) && Pips(s, me) + Pips(s, them) > 0;
        int run = 0;
        for (int i = 0; i < 24; i++)
        {
            int mine = s.Pt[i] * sign;
            bool homeBoard = me == Player.X ? i < 6 : i >= 18;
            if (mine >= 2)
            {
                score += homeBoard ? 4 : 2;
                run++;
                if (hard && run >= 3) score += run * 2; // primes trap the opponent's back checkers
            }
            else run = 0;

            if (mine == 1 && contact)
            {
                // A blot is exposed if an enemy checker (or one on the bar) could reach it.
                bool exposed = Enumerable.Range(1, 11).Any(dist =>
                {
                    int from = me == Player.X ? i - dist : i + dist; // O hits X from below, X hits O from above
                    return from >= 0 && from < 24 && s.Pt[from] * sign < 0;
                }) || (me == Player.X ? s.BarO : s.BarX) > 0;
                if (exposed) score -= homeBoard ? 9 : 6;
            }
        }
        return score;
    }

    /// <summary>
    /// Plakoto, from one side: enemy checkers pinned (the further from home the better, the mother most of
    /// all), points held, and single checkers left where they could be pinned.
    /// </summary>
    private static double PlakotoShape(Pos s, Player me, bool hard)
    {
        var them = Opponent(me);
        int sign = me == Player.X ? 1 : -1, myStart = Index(false, me, 24), theirStart = Index(false, them, 24);
        double score = 0;
        int run = 0;
        for (int i = 0; i < 24; i++)
        {
            int mine = s.Pt[i] * sign;
            bool pinning = mine > 0 && (s.Pins >> i & 1) != 0;
            if (pinning) score += i == theirStart ? s.CountOf(me, myStart) == 0 ? 1000 : 80 : 12 + 1.5 * Num(false, them, i);
            if (mine >= 2 || pinning)
            {
                score += 2.5;
                run++;
                if (hard && run >= 3) score += run * 1.5;
            }
            else run = 0;
            if (mine != 1 || pinning) continue;
            // A lone checker: how many of the 36 rolls bring an enemy onto it (one die, or both by way of an open point)?
            int hits = 0;
            for (int d = 1; d <= 6; d++)
                if (Reaches(d)) hits += 11;
            if (hard)
                for (int d = 2; d <= 12; d++)
                    if (d > 6 ? Reaches(d) : Reaches(d) && !Reaches(d - 1)) hits += Math.Max(0, 6 - Math.Abs(7 - d)) / 2;
            double risk = Math.Min(hits, 30) / 36.0;
            score -= risk * (i == myStart ? 90 : 8 + 1.5 * Num(false, me, i));

            bool Reaches(int distance)
            {
                int from = me == Player.X ? i - distance : i + distance;
                return from is >= 0 and < 24 && s.Pt[from] * sign < 0;
            }
        }
        return score;
    }

    /// <summary>
    /// Nard: points held block the opponent, more so in a row and in front of their checkers; a tall
    /// stack wastes checkers.
    /// </summary>
    private static double NardShape(Pos s, Player me, bool hard)
    {
        var them = Opponent(me);
        int sign = me == Player.X ? 1 : -1;
        int rearmost = 0; // the opponent's furthest-back checker, in their numbers
        for (int i = 0; i < 24; i++)
            if (s.Pt[i] * sign < 0) rearmost = Math.Max(rearmost, Num(true, them, i));
        double score = 0;
        int run = 0;
        for (int m = 24; m >= 1; m--) // along the opponent's path, from their head towards their home
        {
            int mine = s.Pt[Index(true, them, m)] * sign;
            if (mine > 0)
            {
                bool inTheirWay = m < rearmost;
                score += inTheirWay ? 3 : 1.5;
                run++;
                if (hard && inTheirWay && run >= 2) score += run * 1.5;
                if (mine > 4) score -= (mine - 4) * 0.8;
            }
            else run = 0;
        }
        return score;
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => (int)Evaluate(Read(board), maximizer, false);

    public string? DescribeResult(Board board, Func<Player, string> name)
    {
        var winner = CheckResult(board).Winner();
        if (winner == Player.None && IsPlakoto(board) && CheckResult(board) == GameResult.Draw)
            return "Both mothers are pinned: a draw.";
        if (winner == Player.None || IsNard(board)) return null;
        if (IsTavli(board)) return $"{LastGameText(board, name)}{name(winner)} wins the match, {Points(board, winner)} to {Points(board, Opponent(winner))}.";
        if (IsPlakoto(board) || IsFevga(board))
        {
            if (board.GetCount(OffOf(winner)) < Checkers) return $"{name(winner)} pins the mother: a double game.";
            return board.GetCount(OffOf(Opponent(winner))) == 0 ? $"{name(winner)} wins a double game: nothing was borne off in reply." : null;
        }
        if (IsMatch(board)) return $"{LastGameText(board, name)}{name(winner)} wins the match, {Points(board, winner)} to {Points(board, Opponent(winner))}.";
        return Worth(board, winner) switch
        {
            3 => $"{name(winner)} wins a backgammon: nothing borne off, and a checker still in the winner's home or on the bar.",
            2 => $"{name(winner)} wins a gammon: nothing was borne off in reply.",
            _ => null,
        };
    }

    public string? DescribePhase(Board board, Player toMove) => DescribePhase(board, toMove, p => p == Player.X ? "X" : "O");

    public string? DescribePhase(Board board, Player toMove, Func<Player, string> name)
    {
        if (!IsValidBoard(board) || toMove == Player.None || CheckResult(board) != GameResult.InProgress) return null;
        if (!IsMatch(board)) return DescribeTurn(board, toMove);
        if (MustOpen(board, toMove))
            return StartsPlainly(board) ? $"{LastGameText(board, name)}{ScoreText(board, toMove).Replace("now", "just played")}Next comes {TavliGames[(TavliGame(board) + 1) % 3]}, and you roll first."
                : IsTavli(board) ? $"Tavli to {MatchTo(board)} points, starting with Portes. Throw one die each: the higher starts, and plays both."
                : board.GetCount(LastGameCell) == 0
                ? $"A match to {MatchTo(board)} points. Throw one die each: the higher starts, and plays both."
                : $"{LastGameText(board, name)}{ScoreText(board, toMove)}Throw one die each for the next game: the higher starts.";
        if (MustAnswer(board, toMove))
            return $"{name(Opponent(toMove))} offers to double the game to {Cube(board) * 2}. Take it and you hold the cube, or drop and lose {Cube(board)}. {ScoreText(board, toMove)}";
        if (CanDouble(board, toMove)) return $"{ScoreText(board, toMove)}Roll the dice, or offer to double first.";
        return DescribeTurn(board, toMove) is { } turn ? ScoreText(board, toMove) + turn : null;
    }

    private string? DescribeTurn(Board board, Player toMove)
    {
        if (MustRoll(board, toMove)) return "Roll the dice to start your turn.";
        var (owner, dice) = DiceInHand(board);
        if (owner != toMove || dice.Count == 0) return null;
        string left = string.Join(" · ", dice);
        if (IsPlakoto(board) || IsFevga(board))
        {
            var pos2 = Read(board);
            if (AllHome(pos2, toMove)) return $"Dice left: {left}. All your checkers are home: bear off by moving to your tray.";
            if (IsFevga(board))
                return RunnerThrough(pos2, toMove) ? $"Dice left: {left}. Pick a checker, then where to move it. A single checker blocks a point."
                    : $"Dice left: {left}. Your first checker must pass the other side's starting point before any other may move.";
            var pinned = Enumerable.Range(0, 24).Where(i => PinnedOn(board, i) == toMove).Select(i => Num(false, toMove, i)).OrderDescending().ToList();
            return pinned.Count == 0 ? $"Dice left: {left}. Land on a single enemy checker to pin it."
                : $"Dice left: {left}. You have {(pinned.Count == 1 ? "a checker" : "checkers")} pinned on your point{(pinned.Count == 1 ? "" : "s")} {string.Join(", ", pinned)}.";
        }
        if (IsNard(board))
        {
            var nard = Read(board);
            if (AllHome(nard, toMove)) return $"Dice left: {left}. All your checkers are home: bear off by moving to your tray.";
            bool headWaiting = nard.Pt[HeadOf(toMove)] * (toMove == Player.X ? 1 : -1) > 0;
            return headWaiting && board.GetCount(HeadCell) == 0
                ? $"Dice left: {left}. Only one checker may leave your head each turn: move one that's already out."
                : $"Dice left: {left}. Pick a checker, then where to move it. One checker may leave your head each turn.";
        }
        if (Read(board) is var pos && (toMove == Player.X ? pos.BarX : pos.BarO) > 0)
            return $"Dice left: {left}. Enter your checker from the bar first.";
        if (AllHome(Read(board), toMove))
            return $"Dice left: {left}. All your checkers are home: bear off by moving to your tray.";
        return $"Dice left: {left}. Pick a checker, then where to move it.";
    }

    // ── Notation ────────────────────────────────────────────────────

    /// <summary>
    /// Points numbered 1–24 from the mover's side (their home board is 1–6): "13/8", "bar/22",
    /// "6/off", with "*" when a blot is hit (or, in Plakoto, pinned); rolls read "Rolled 3-1".
    /// </summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (IsRoll(from)) return $"Rolled {(from - RollFrom) / 10}-{(from - RollFrom) % 10}";
        if (IsOpening(from)) return $"Opening dice {(from - NextGameFrom) / 10}-{(from - NextGameFrom) % 10}: {(after[DiceCell] == Player.X ? "X" : "O")} starts";
        if (from == NextGameFrom) return $"Sets out {TavliGames[TavliGame(after)]}";
        if (from == DoubleFrom) return $"Doubles to {Cube(before) * 2}";
        if (from == TakeFrom) return "Takes";
        if (from == DropFrom) return $"Drops, and loses {Cube(before)}";
        if (from < 0) return null;
        string Point(int cell) =>
            cell == BarOf(mover) ? "bar" : cell == OffOf(mover) ? "off" : Num(SameWay(before), mover, cell).ToString();
        var enemyBar = BarOf(Opponent(mover));
        bool hit = after.GetCount(enemyBar) > before.GetCount(enemyBar);
        if (IsPlakoto(before) && to is >= 0 and < 24 && PinnedOn(after, to) == Opponent(mover) && PinnedOn(before, to) == Player.None) hit = true;
        string won = IsMatch(before) && StageOf(after) == MatchStage.Between ? ". " + LastGameText(after, p => p == Player.X ? "X" : "O").Trim() : "";
        return $"{Point(from)}/{Point(to)}{(hit ? "*" : "")}{won}";
    }

    // ── Actions ─────────────────────────────────────────────────────

    /// <summary>Rolling is a button (or a click on the dice); the numbers are rolled here and recorded with the move.</summary>
    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!IsValidBoard(board) || player == Player.None) return [];
        if (MustAnswer(board, player))
            return [new GameAction($"Take (game worth {Cube(board) * 2})", TakeFrom, CubeCell, Primary: true), new GameAction($"Drop (lose {Cube(board)})", DropFrom, CubeCell)];
        if (MustOpen(board, player) && StartsPlainly(board))
            return [new GameAction($"Set out {TavliGames[(TavliGame(board) + 1) % 3]}", NextGameFrom, DiceCell, Primary: true, Cell: DiceCell)];
        if (MustOpen(board, player))
            return [new GameAction(board.GetCount(LastGameCell) == 0 ? "🎲 Throw for the start" : "🎲 Next game", OpeningDice(), DiceCell, Primary: true, Cell: DiceCell)];
        if (!MustRoll(board, player)) return [];
        int d1 = _random.Next(1, 7), d2 = _random.Next(1, 7);
        var roll = new GameAction("🎲 Roll dice", RollFrom + d1 * 10 + d2, DiceCell, Primary: true, Cell: DiceCell);
        return CanDouble(board, player) ? [roll, new GameAction($"Double to {Cube(board) * 2}", DoubleFrom, CubeCell, Cell: CubeCell)] : [roll];
    }
}
