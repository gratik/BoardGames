using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Arimaa (Omar Syed, 2002): six kinds of animal on a chess board, up to four steps a turn, and stronger animals
/// that push, pull and freeze weaker ones. A rabbit on the far row wins.
/// <para>
/// The grid is 9 × 9 with the board in the first eight rows and columns; a cell's count is its animal's strength
/// (<see cref="Rabbit"/> to <see cref="Elephant"/>). Every step is a move of its own. The last row keeps the turn:
/// <see cref="TurnCell"/> (owner = to act, count = steps taken), <see cref="PhaseCell"/> (0 Gold setting up, 1
/// Silver, 2 playing), <see cref="PushCell"/> (the square + 1 a pushed animal has left, to be filled at once) and
/// <see cref="PullCell"/> (the square + 1 the last step left), each followed by a cell with the strength that goes
/// with it, and <see cref="NumberCell"/> (turns played).
/// </para>
/// </summary>
public sealed class ArimaaRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions, ICellLook
{
    public GameType Type => GameType.Arimaa;

    public const int Size = 9, Side = 8, StepsATurn = 4;
    public const int TurnCell = 72, PhaseCell = 73, PushCell = 74, PullCell = 76, NumberCell = 78;
    public const int Rabbit = 1, Cat = 2, Dog = 3, Horse = 4, Camel = 5, Elephant = 6;
    /// <summary>Encoded "from" of ending a turn, of being ready, and of asking for another way to set up (the "to" says which).</summary>
    public const int EndFrom = 200_000, ReadyFrom = 200_001, ArrangeFrom = 200_002;

    private static readonly string[] Names = ["", "rabbit", "cat", "dog", "horse", "camel", "elephant"];
    private static readonly string[] Glyphs = ["", "🐇", "🐈", "🐕", "🐎", "🐫", "🐘"];

    /// <summary>Ways to set up: the back row, then the front row, from the a-file.</summary>
    private static readonly string[] Arrangements = ["11133111 14265241", "11122111 14356341", "11211211 14365341", "11133111 14256241"];

    private readonly Random _random;
    public ArimaaRules() : this(new Random()) { }
    public ArimaaRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    public static bool IsSquare(int cell) => cell >= 0 && cell / Size < Side && cell % Size < Side;
    public static int Cell(int row, int col) => row * Size + col;
    public static string SquareName(int cell) => $"{(char)('a' + cell % Size)}{Side - cell / Size}";
    public static bool IsTrap(int cell) => cell / Size is 2 or 5 && cell % Size is 2 or 5 && IsSquare(cell);
    private static Player Other(Player p) => p == Player.X ? Player.O : Player.X;
    private static readonly int[] Squares = [.. Enumerable.Range(0, Size * Side).Where(IsSquare)];
    private static readonly int[] Traps = [.. Squares.Where(IsTrap)];
    private static readonly int[][] Next = [.. Enumerable.Range(0, Size * Size).Select(c => !IsSquare(c) ? [] :
        new[] { c - Size, c + Size, c - 1, c + 1 }.Where(n => IsSquare(n) && Math.Abs(n % Size - c % Size) <= 1).ToArray())];

    public static Player ToAct(Board board) => board[TurnCell];
    public static int StepsTaken(Board board) => board.GetCount(TurnCell);
    public static bool Playing(Board board) => board.GetCount(PhaseCell) == 2;
    private static int GoalRow(Player p) => p == Player.X ? 0 : Side - 1;

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        Arrange(board, Player.X, 0);
        Arrange(board, Player.O, 0);
        board.MakeMove(TurnCell, Player.X, PieceType.None);
    }

    private static void Arrange(Board board, Player p, int which)
    {
        var rows = Arrangements[which].Split(' ');
        for (int c = 0; c < Side; c++)
        {
            Put(board, Cell(p == Player.X ? 7 : 0, c), p, rows[0][c] - '0');
            Put(board, Cell(p == Player.X ? 6 : 1, c), p, rows[1][c] - '0');
        }
    }

    /// <summary>Puts an animal on a square, or clears it (strength 0).</summary>
    public static void Put(Board board, int cell, Player p, int strength)
    {
        board.MakeMove(cell, strength == 0 ? Player.None : p, strength == 0 ? PieceType.None : strength == Rabbit ? PieceType.Pawn : PieceType.Rook);
        board.SetCount(cell, strength);
    }

    // ── Steps ───────────────────────────────────────────────────────

    private static bool HasFriend(Board board, int cell, Player p, int but = -1) => Next[cell].Any(n => n != but && board[n] == p);

    public static bool IsFrozen(Board board, int cell)
    {
        var p = board[cell];
        return p != Player.None && !HasFriend(board, cell, p) && Next[cell].Any(n => board[n] == Other(p) && board.GetCount(n) > board.GetCount(cell));
    }

    private static bool MayStep(Board board, int from, int to, Player p) => board[to] == Player.None
        && (board.GetCount(from) != Rabbit || (p == Player.X ? to / Size <= from / Size : to / Size >= from / Size));

    /// <summary>Whether an animal of <paramref name="p"/>'s beside a square could push something of this strength off it.</summary>
    private static bool HasPusher(Board board, int cell, int strength, Player p) => Next[cell].Any(n => board[n] == p && board.GetCount(n) > strength && !IsFrozen(board, n));

    private static IEnumerable<(int From, int To)> Steps(Board board, Player p)
    {
        int push = board.GetCount(PushCell) - 1, pull = board.GetCount(PullCell) - 1, left = StepsATurn - StepsTaken(board);
        if (push >= 0)
        {
            foreach (int n in Next[push]) if (board[n] == p && board.GetCount(n) > board.GetCount(PushCell + 1) && !IsFrozen(board, n)) yield return (n, push);
            yield break;
        }
        if (left <= 0) yield break;
        foreach (int s in Squares)
        {
            if (board[s] == p)
            {
                if (IsFrozen(board, s)) continue;
                foreach (int t in Next[s]) if (MayStep(board, s, t, p)) yield return (s, t);
            }
            else if (board[s] != Player.None)
            {
                bool pushable = left >= 2 && HasPusher(board, s, board.GetCount(s), p);
                foreach (int t in Next[s])
                    if (board[t] == Player.None && (pushable || (t == pull && board.GetCount(s) < board.GetCount(PullCell + 1)))) yield return (s, t);
            }
        }
    }

    /// <summary>The steps open now, without those whose turn would end in a position that isn't allowed.</summary>
    private static List<(int From, int To)> Options(Board board, Player p)
    {
        var steps = Steps(board, p).ToList();
        if (StepsTaken(board) < StepsATurn - 1) return steps;
        return [.. steps.Where(s => { var b = board.Clone(); Step(b, s.From, s.To, p); return MayEnd(b, p); })];
    }

    private static string Picture(Board board)
    {
        var sb = new StringBuilder(64);
        foreach (int s in Squares) sb.Append(board[s] == Player.X ? (char)('A' + board.GetCount(s)) : board[s] == Player.O ? (char)('a' + board.GetCount(s)) : '.');
        return sb.ToString();
    }

    /// <summary>Whether the turn may stop here: something has changed, no push is half done, and it isn't the third time.</summary>
    private static bool MayEnd(Board board, Player p)
    {
        if (StepsTaken(board) == 0 || board.GetCount(PushCell) > 0) return false;
        string now = Picture(board);
        return !board.HasBeenIn($"{board.GetCount(NumberCell)}:{now}") && !board.HasBeenIn($"{Other(p)} twice:{now}");
    }

    private static void ClearTraps(Board board)
    {
        foreach (int t in Traps) if (board[t] != Player.None && !HasFriend(board, t, board[t])) Put(board, t, Player.None, 0);
    }

    private static void Step(Board board, int from, int to, Player p)
    {
        int strength = board.GetCount(from), push = board.GetCount(PushCell) - 1;
        bool mine = board[from] == p;
        bool pulled = !mine && to == board.GetCount(PullCell) - 1 && strength < board.GetCount(PullCell + 1);
        Put(board, to, board[from], strength);
        Put(board, from, Player.None, 0);
        ClearTraps(board);
        void Keep(int at, int cell, int s) { board.SetCount(at, cell + 1); board.SetCount(at + 1, s); }
        Keep(PushCell, -1, 0);
        Keep(PullCell, -1, 0);
        if (!mine && !pulled) Keep(PushCell, from, strength);
        else if (mine && push < 0) Keep(PullCell, from, strength); // a step that finishes a push can't pull as well
        board.SetCount(TurnCell, StepsTaken(board) + 1);
    }

    private static void EndTurn(Board board, Player p)
    {
        var next = Other(p);
        for (int c = PushCell; c < NumberCell; c++) board.SetCount(c, 0);
        board.MakeMove(TurnCell, next, PieceType.None);
        board.SetCount(TurnCell, 0);
        board.SetCount(NumberCell, board.GetCount(NumberCell) + 1);
        string now = Picture(board);
        board.RememberPosition(board.HasBeenIn($"{next} once:{now}") ? $"{next} twice:{now}" : $"{next} once:{now}");
        board.RememberPosition($"{board.GetCount(NumberCell)}:{now}");
    }

    // ── The rules ───────────────────────────────────────────────────

    private static bool CanAct(Board board, Player p) => IsValidBoard(board) && p is Player.X or Player.O && ToAct(board) == p;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || !CanAct(board, player)) return [];
        if (!Playing(board)) return [.. Squares.Where(s => board[s] == player), ReadyFrom, ArrangeFrom];
        var from = Options(board, player).Select(s => s.From).Distinct().ToList();
        if (MayEnd(board, player) || from.Count == 0) from.Add(EndFrom);
        return from;
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board) || !CanAct(board, player)) return [];
        if (!Playing(board))
            return from == ReadyFrom || from == ArrangeFrom ? [.. Enumerable.Range(0, Arrangements.Length + 1)]
                : IsSquare(from) && board[from] == player ? [.. Squares.Where(s => board[s] == player && board.GetCount(s) != board.GetCount(from))] : [];
        if (from == EndFrom) return GetAvailableMoves(board, player).Contains(EndFrom) ? [0] : [];
        return [.. Options(board, player).Where(s => s.From == from).Select(s => s.To)];
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That step isn't allowed.");
        if (!Playing(board))
        {
            if (from is ReadyFrom or ArrangeFrom)
            {
                if (to > 0) Arrange(board, player, to - 1);
                if (from == ArrangeFrom) return;
                board.SetCount(PhaseCell, board.GetCount(PhaseCell) + 1);
                EndTurn(board, player);
                return;
            }
            int a = board.GetCount(from), b = board.GetCount(to);
            Put(board, from, player, b);
            Put(board, to, player, a);
            return;
        }
        if (from != EndFrom)
        {
            Step(board, from, to, player);
            bool home = Squares.Any(s => s / Size == GoalRow(player) && board[s] == player && board.GetCount(s) == Rabbit) && MayEnd(board, player);
            if (StepsTaken(board) < StepsATurn && !home) return;
        }
        EndTurn(board, player);
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!IsValidBoard(board) || !CanAct(board, player)) return [];
        if (!Playing(board))
        {
            int now = Enumerable.Range(0, Arrangements.Length).FirstOrDefault(k => { var b = board.Clone(); Arrange(b, player, k); return Picture(b) == Picture(board); });
            return [new GameAction("Ready", ReadyFrom, 0), new GameAction("Set up another way", ArrangeFrom, (now + 1) % Arrangements.Length + 1)];
        }
        return GetAvailableMoves(board, player).Contains(EndFrom) ? [new GameAction("End turn", EndFrom, 0)] : [];
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || !Playing(board) || StepsTaken(board) > 0) return GameResult.InProgress;
        var next = ToAct(board);
        var mover = Other(next);
        bool Home(Player p) => Enumerable.Range(0, Side).Any(c => Cell(GoalRow(p), c) is var s && board[s] == p && board.GetCount(s) == Rabbit);
        bool Rabbits(Player p) => Squares.Any(s => board[s] == p && board.GetCount(s) == Rabbit);
        if (Home(mover)) return mover.WinFor();
        if (Home(next)) return next.WinFor();
        if (!Rabbits(next)) return mover.WinFor();
        if (!Rabbits(mover)) return next.WinFor();
        return Steps(board, next).Any() ? GameResult.InProgress : mover.WinFor();
    }

    public int[]? GetWinningLine(Board board)
    {
        if (CheckResult(board) is not (GameResult.XWins or GameResult.OWins)) return null;
        var home = Squares.Where(s => board.GetCount(s) == Rabbit && s / Size == GoalRow(board[s])).ToArray();
        return home.Length > 0 ? home : null;
    }

    public int GetPointers(int index) => 0;

    // ── The computer ────────────────────────────────────────────────

    private const int Win = 1_000_000;
    private static readonly int[] Worth = [0, 100, 250, 300, 500, 850, 1200];
    private static readonly ulong[] Keys = MakeKeys();

    private static ulong[] MakeKeys()
    {
        var random = new Random(2002);
        return [.. Enumerable.Range(0, Size * Size * 16).Select(_ => (ulong)random.NextInt64() ^ (ulong)random.NextInt64() << 1)];
    }

    private static ulong Key(int cell, int animal) => Keys[cell * 16 + animal + 7];

    /// <summary>What Gold is worth less what Silver is; animals are +strength for Gold and -strength for Silver.</summary>
    private static int Standing(sbyte[] at)
    {
        int score = 0, rabbits = 0, theirs = 0;
        foreach (int s in Squares)
        {
            int a = at[s];
            if (a == 0) continue;
            int sign = a > 0 ? 1 : -1, k = a * sign, row = sign > 0 ? 7 - s / Size : s / Size, col = s % Size;
            int value = Worth[k];
            bool friend = false, stronger = false;
            int weaker = 0;
            foreach (int n in Next[s])
            {
                int b = at[n] * sign;
                if (b > 0) friend = true; else if (-b > k) stronger = true; else if (b < 0 && -b < k) weaker++;
            }
            if (k == Rabbit)
            {
                if (row == 7) return sign * Win;
                if (sign > 0) rabbits++; else theirs++;
                value += row * row * 3 / 2 + (row >= 5 ? 25 : 0) - (row is 2 or 3 or 4 ? 12 : 0);
                if (stronger && !friend) value -= 10 + row * 3;
            }
            else
            {
                int middle = Math.Min(col, 7 - col) * 4 + (row is >= 2 and <= 5 ? 10 : row >= 6 ? -12 : 0);
                value += k >= Horse ? middle * k / 4 : middle / 2;
                value += weaker * k;
                if (stronger) value -= friend ? Worth[k] / 40 : Worth[k] / 10;
            }
            score += sign * value;
        }
        if (rabbits == 0) return -Win;
        if (theirs == 0) return Win;
        score += (8 - theirs) * (8 - theirs) * 6 - (8 - rabbits) * (8 - rabbits) * 6;
        foreach (int t in Traps)
        {
            // Holding a trap: who has more animals beside it, and the strongest.
            int mine = 0, others = 0, best = 0, bestOther = 0;
            foreach (int n in Next[t]) if (at[n] > 0) { mine++; best = Math.Max(best, at[n]); } else if (at[n] < 0) { others++; bestOther = Math.Max(bestOther, -at[n]); }
            int hold = (mine - others) * 12 + (best - bestOther) * 6;
            score += hold;
            // An animal beside a trap the other side holds is likely to be pushed in.
            foreach (int n in Next[t])
                if (at[n] > 0 && mine == 1 && bestOther > at[n]) score -= Worth[at[n]] / 5;
                else if (at[n] < 0 && others == 1 && best > -at[n]) score += Worth[-at[n]] / 5;
            if (at[t] > 0 && mine == 1 && bestOther > 1) score -= Worth[at[t]] / 4;
            else if (at[t] < 0 && others == 1 && best > 1) score += Worth[-at[t]] / 4;
        }
        return score;
    }

    private static (sbyte[] At, ulong Key) Read(Board board)
    {
        var at = new sbyte[Size * Size];
        ulong key = 0;
        foreach (int s in Squares)
        {
            if (board[s] == Player.None) continue;
            at[s] = (sbyte)(board.GetCount(s) * (board[s] == Player.X ? 1 : -1));
            key ^= Key(s, at[s]);
        }
        return (at, key);
    }

    public int HeuristicEvaluate(Board board, Player maximizer) =>
        !IsValidBoard(board) ? 0 : (maximizer == Player.O ? -1 : 1) * Standing(Read(board).At);

    /// <summary>A whole turn: how it leaves things for the side that plays it, and its steps, 14 bits each from the first.</summary>
    private readonly record struct Turn(int Score, ulong Path);

    private static IEnumerable<(int From, int To)> StepsOf(ulong path)
    {
        for (; path != 0; path >>= 14) yield return ((int)(path & 127) - 1, (int)(path >> 7 & 127));
    }

    /// <summary>Walks every position a side can reach in one turn, once each.</summary>
    private sealed class Walker(int sign, Stopwatch clock, long until)
    {
        private readonly HashSet<ulong> _been = [];
        private readonly HashSet<ulong> _ends = [];
        private readonly sbyte[][] _boards = [.. Enumerable.Range(0, 6).Select(_ => new sbyte[Size * Size])];
        private ulong _start;
        private int _ticks;
        public readonly List<Turn> Turns = [];
        public int Best = -2 * Win;
        /// <summary>Stop as soon as a turn does better than this: the answer is already bad enough.</summary>
        public int Enough = 2 * Win;
        public bool Keep = true, Stopped;

        public void Walk(sbyte[] at, ulong key, int steps)
        {
            _start = key;
            at.CopyTo(_boards[0], 0);
            Go(0, key, steps, 0, 0);
        }

        private static ulong Shift(sbyte[] at, int from, int to, ulong key)
        {
            int a = at[from];
            at[from] = 0; at[to] = (sbyte)a;
            key ^= Key(from, a) ^ Key(to, a);
            foreach (int t in Traps)
            {
                int b = at[t];
                if (b == 0) continue;
                bool held = false;
                foreach (int n in Next[t]) if (at[n] * b > 0) { held = true; break; }
                if (!held) { at[t] = 0; key ^= Key(t, b); }
            }
            return key;
        }

        private void Go(int level, ulong key, int left, ulong path, int bits)
        {
            if (Best > Enough || Stopped) return;
            if ((++_ticks & 511) == 0 && clock.ElapsedMilliseconds > until) { Stopped = true; return; }
            if (!_been.Add(key * 31 + (ulong)left)) return;
            var at = _boards[level];
            if (level > 0 && key != _start && _ends.Add(key))
            {
                int score = sign * Standing(at);
                if (score > Best) Best = score;
                if (Keep) Turns.Add(new Turn(score, path));
                if (score >= Win) return;
            }
            if (left == 0) return;
            foreach (int s in Squares)
            {
                int a = at[s] * sign;
                if (a <= 0) continue;
                bool friend = false, stronger = false;
                foreach (int n in Next[s]) { int b = at[n] * sign; if (b > 0) friend = true; else if (-b > a) stronger = true; }
                if (stronger && !friend) continue;
                foreach (int t in Next[s])
                {
                    if (at[t] == 0)
                    {
                        if (a == Rabbit && (t - s) * sign == Size) continue; // rabbits don't step back
                        Try(level, key, left, path, bits, s, t, -1, 0);
                        if (left >= 2)
                            foreach (int e in Next[s]) if (at[e] * sign < 0 && -at[e] * sign < a) Try(level, key, left, path, bits, s, t, e, s);
                    }
                    else if (left >= 2 && at[t] * sign < 0 && -at[t] * sign < a)
                    {
                        foreach (int r in Next[t]) if (at[r] == 0) Try(level, key, left, path, bits, t, r, s, t);
                    }
                }
            }
        }

        private void Try(int level, ulong key, int left, ulong path, int bits, int from, int to, int from2, int to2)
        {
            var next = _boards[level + 1];
            _boards[level].CopyTo(next, 0);
            key = Shift(next, from, to, key);
            path |= (ulong)(from + 1 | to << 7) << bits;
            int used = 1;
            if (from2 >= 0)
            {
                if (next[from2] == 0) return; // the pusher went into a trap: nothing left to finish the push with
                key = Shift(next, from2, to2, key);
                path |= (ulong)(from2 + 1 | to2 << 7) << (bits + 14);
                used = 2;
            }
            Go(level + 1, key, left - used, path, bits + 14 * used);
        }
    }

    /// <summary>The rest of a turn already chosen, by the position each step starts from; looked up again if the game went another way.</summary>
    private readonly Dictionary<string, int> _plan = [];

    private static string PlanKey(Board board) => $"{board.GetCount(NumberCell)}/{StepsTaken(board)}/{Picture(board)}";
    private static int Encode(int from, int to) => (from + 1) * 10000 + to;

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board) || !CanAct(board, player)) return null;
        if (!Playing(board)) return Encode(ReadyFrom, difficulty == Difficulty.Easy ? 1 : _random.Next(Arrangements.Length) + 1);
        if (_plan.TryGetValue(PlanKey(board), out int planned) && GetValidDestinations(board, planned / 10000 - 1, player).Contains(planned % 10000)) return planned;
        _plan.Clear();
        var options = Options(board, player);
        if (options.Count == 0 || (board.GetCount(PushCell) > 0 && options.Count == 1))
            return options.Count == 0 ? Encode(EndFrom, 0) : Encode(options[0].From, options[0].To);
        if (board.GetCount(PushCell) > 0) return Encode(options[0].From, options[0].To);

        int sign = player == Player.X ? 1 : -1;
        var clock = Stopwatch.StartNew();
        var (at, key) = Read(board);
        var mine = new Walker(sign, clock, difficulty == Difficulty.Hard ? 700 : 400);
        mine.Walk(at, key, difficulty == Difficulty.Easy ? Math.Min(2, StepsATurn - StepsTaken(board)) : StepsATurn - StepsTaken(board));
        var turns = mine.Turns.Select(t => (Turn: t, Luck: t.Score + _random.Next(difficulty == Difficulty.Easy ? 120 : 6))).OrderByDescending(t => t.Luck).Select(t => t.Turn).ToList();
        if (turns.Count == 0) return Encode(options[0].From, options[0].To);

        // The best-looking turns, each judged by the other side's best answer to it.
        var (width, ms) = difficulty switch { Difficulty.Easy => (1, 0), Difficulty.Medium => (8, 700), _ => (400, 1600) };
        Turn? best = null;
        int bestScore = int.MinValue;
        foreach (var turn in turns.Take(width))
        {
            var after = Play(board, turn, player);
            if (after is null) continue; // the third time round, or no change
            if (turn.Score >= Win || width == 1) { best = turn; break; }
            var (then, thenKey) = Read(after);
            var answer = new Walker(-sign, clock, ms) { Keep = false, Enough = bestScore == int.MinValue ? 2 * Win : -bestScore };
            answer.Walk(then, thenKey, StepsATurn);
            if (answer.Stopped && best is not null) break;
            if (-answer.Best > bestScore) (best, bestScore) = (turn, -answer.Best);
            if (answer.Stopped) break;
        }
        if (best is not { } chosen) return Encode(options[0].From, options[0].To);

        var b = board.Clone();
        foreach (var (from, to) in StepsOf(chosen.Path))
        {
            if (ToAct(b) != player || !GetValidDestinations(b, from, player).Contains(to)) break;
            _plan[PlanKey(b)] = Encode(from, to);
            ExecuteMove(b, from, to, player);
        }
        if (ToAct(b) == player && MayEnd(b, player)) _plan[PlanKey(b)] = Encode(EndFrom, 0);
        return _plan.TryGetValue(PlanKey(board), out int first) ? first : Encode(options[0].From, options[0].To);
    }

    /// <summary>The board after a whole turn, or null when the turn may not end there.</summary>
    private static Board? Play(Board board, Turn turn, Player p)
    {
        var b = board.Clone();
        foreach (var (from, to) in StepsOf(turn.Path)) Step(b, from, to, p);
        return MayEnd(b, p) ? b : null;
    }

    // ── Words ───────────────────────────────────────────────────────

    private static string SideName(Player p) => p == Player.X ? "Blue" : "Red";

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || !CanAct(board, toMove)) return null;
        if (!Playing(board)) return "Swap any two of your animals to set up, then press Ready.";
        if (board.GetCount(PushCell) > 0) return $"Now step a stronger animal into {SquareName(board.GetCount(PushCell) - 1)} to finish the push.";
        int left = StepsATurn - StepsTaken(board);
        string steps = left == 1 ? "One step left" : $"{left} steps left";
        int pull = board.GetCount(PullCell) - 1;
        if (pull >= 0 && Next[pull].Any(n => board[n] == Other(toMove) && board.GetCount(n) < board.GetCount(PullCell + 1)) && board[pull] == Player.None)
            return $"{steps}. You can pull a weaker animal into {SquareName(pull)}.";
        return StepsTaken(board) == 0 ? "Up to four steps, with any of your animals. Click a weaker enemy beside a stronger animal of yours to push it." : $"{steps}, or end your turn.";
    }

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from == EndFrom) return "Turn over";
        if (from == ReadyFrom) return "Ready";
        if (from == ArrangeFrom) return "Another set-up";
        string animal = char.ToUpperInvariant(Names[before.GetCount(from)][0]) + Names[before.GetCount(from)][1..];
        if (!Playing(before)) return $"{animal} swapped with {Names[before.GetCount(to)]}";
        string how = before[from] == mover ? "" : after.GetCount(PushCell) > 0 && ToAct(after) == mover ? " pushed" : " pulled";
        var gone = Squares.Where(s => IsTrap(s) && after[s] == Player.None && (before[s] != Player.None ? s != from : s == to)).ToList();
        string trapped = string.Concat(gone.Select(s => $", {Names[before[s] != Player.None ? before.GetCount(s) : before.GetCount(from)]} trapped on {SquareName(s)}"));
        return $"{animal}{how} {SquareName(from)}–{SquareName(to)}{trapped}";
    }

    // ── How the cells look ──────────────────────────────────────────

    int ICellLook.Columns(int size) => Side;
    int ICellLook.Rows(int size) => Side;
    bool ICellLook.MarksEveryChoice => false;
    string? ICellLook.SideWord(Player side) => side is Player.X or Player.O ? SideName(side) : null;
    (string, bool) ICellLook.TurnIcon(Player side) => ("●", true);

    string ICellLook.Label(int cell, int size, Player owner, PieceType piece, int count, bool visible) => !IsSquare(cell) ? "Off the board"
        : $"{SquareName(cell)}{(IsTrap(cell) ? ", a trap" : "")}, {(owner == Player.None ? "empty" : $"{SideName(owner)} {Names[count]}")}";

    (string, string) ICellLook.Face(int cell, int size, Player owner, PieceType piece, int count, bool visible) =>
        owner == Player.None ? ("", IsTrap(cell) ? "look-off" : "") : (Glyphs[count], owner == Player.X ? "look-x" : "look-o");
}
