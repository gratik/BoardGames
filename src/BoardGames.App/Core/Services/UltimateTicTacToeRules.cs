using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Ultimate Tic-Tac-Toe: nine small games of noughts and crosses in a big one. Win a small board
/// with three in a row and you take that square of the big board; three big squares in a row wins.
///
/// The catch: the square you play in a small board sends your opponent to the matching small board
/// (play the top-right square of any board, and they must play in the top-right board). If that board
/// is already won or full, they may play in any open board. A won board is closed to play.
///
/// The board is 9×9, cell = row * 9 + col; small board b = (row / 3) * 3 + col / 3 and its square
/// s = (row % 3) * 3 + col % 3. The last move's cell carries a count of 1, which is all the rules
/// need to know where the next move must go. If every board is won or full with no line of three big
/// squares, the player who won more small boards wins; equal is a draw.
///
/// Hard searches with alpha-beta to a time limit, Medium searches two moves ahead with some noise,
/// Easy mostly plays at random but takes a small board when it can.
/// </summary>
public sealed class UltimateTicTacToeRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.UltimateTicTacToe;

    public const int Size = 9;
    public const int Cells = Size * Size;

    private static readonly int[][] Lines =
    [
        [0, 1, 2], [3, 4, 5], [6, 7, 8],
        [0, 3, 6], [1, 4, 7], [2, 5, 8],
        [0, 4, 8], [2, 4, 6],
    ];

    private static readonly string[] SquareNames =
        ["top-left", "top", "top-right", "left", "centre", "right", "bottom-left", "bottom", "bottom-right"];

    private readonly Random _random;

    public UltimateTicTacToeRules() : this(new Random()) { }
    public UltimateTicTacToeRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    public static int CellOf(int smallBoard, int square) =>
        (smallBoard / 3 * 3 + square / 3) * Size + smallBoard % 3 * 3 + square % 3;

    public static int BoardOf(int cell) => cell / Size / 3 * 3 + cell % Size / 3;
    public static int SquareOf(int cell) => cell / Size % 3 * 3 + cell % Size % 3;

    public static string NameOfSquare(int square) => SquareNames[square];

    /// <summary>The cell played last, or -1 at the start.</summary>
    public static int LastMove(Board board)
    {
        for (int i = 0; i < Cells; i++)
            if (board.GetCount(i) == 1) return i;
        return -1;
    }

    /// <summary>Who has won small board <paramref name="b"/>: X, O, or None (still open, or full and drawn).</summary>
    public static Player SmallWinner(Board board, int b)
    {
        foreach (var line in Lines)
        {
            var first = board[CellOf(b, line[0])];
            if (first != Player.None && board[CellOf(b, line[1])] == first && board[CellOf(b, line[2])] == first) return first;
        }
        return Player.None;
    }

    private static bool SmallFull(Board board, int b)
    {
        for (int s = 0; s < 9; s++)
            if (board[CellOf(b, s)] == Player.None) return false;
        return true;
    }

    /// <summary>Whether small board <paramref name="b"/> can still be played in.</summary>
    public static bool IsOpen(Board board, int b) => SmallWinner(board, b) == Player.None && !SmallFull(board, b);

    /// <summary>The small board the next move must go in, or -1 when any open board will do.</summary>
    public static int ForcedBoard(Board board)
    {
        int last = LastMove(board);
        if (last < 0) return -1;
        int target = SquareOf(last);
        return IsOpen(board, target) ? target : -1;
    }

    public void InitializeBoard(Board board) { }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        var big = new Player[9];
        for (int b = 0; b < 9; b++) big[b] = SmallWinner(board, b);
        foreach (var line in Lines)
            if (big[line[0]] != Player.None && big[line[1]] == big[line[0]] && big[line[2]] == big[line[0]])
                return big[line[0]].WinFor();
        for (int b = 0; b < 9; b++)
            if (IsOpen(board, b)) return GameResult.InProgress;
        int x = big.Count(p => p == Player.X), o = big.Count(p => p == Player.O);
        return x > o ? GameResult.XWins : o > x ? GameResult.OWins : GameResult.Draw;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        IsValidBoard(board) && player is Player.X or Player.O && CheckResult(board) == GameResult.InProgress ? [-1] : [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (from != -1 || GetAvailableMoves(board, player).Count == 0) return [];
        int forced = ForcedBoard(board);
        var cells = new List<int>();
        for (int b = 0; b < 9; b++)
        {
            if (forced >= 0 ? b != forced : !IsOpen(board, b)) continue;
            for (int s = 0; s < 9; s++)
            {
                int c = CellOf(b, s);
                if (board[c] == Player.None) cells.Add(c);
            }
        }
        cells.Sort();
        return cells;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("Play in the board you were sent to.");
        int last = LastMove(board);
        if (last >= 0) board.SetCount(last, 0);
        board.MakeMove(to, player, PieceType.Mark);
        board.SetCount(to, 1);
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        var p = Position.From(board, maximizer);
        return p.Evaluate(maximizer == Player.X ? 1 : 2);
    }

    /// <summary>The three won small boards' centres in a row, when the big board has a line.</summary>
    public int[]? GetWinningLine(Board board)
    {
        if (!IsValidBoard(board)) return null;
        var big = new Player[9];
        for (int b = 0; b < 9; b++) big[b] = SmallWinner(board, b);
        foreach (var line in Lines)
            if (big[line[0]] != Player.None && big[line[1]] == big[line[0]] && big[line[2]] == big[line[0]])
                return line.Select(b => CellOf(b, 4)).ToArray();
        return null;
    }

    public int GetPointers(int index) => 0;

    // ── Prompts and notation ────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || GetAvailableMoves(board, toMove).Count == 0) return null;
        int forced = ForcedBoard(board);
        if (LastMove(board) < 0) return "Play anywhere. The square you pick sends your opponent to the matching board.";
        return forced >= 0
            ? $"Play in the {SquareNames[forced]} board."
            : "That board is closed, so play in any open board.";
    }

    public string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (!IsValidBoard(board) || GetWinningLine(board) is not null) return null;
        int x = 0, o = 0;
        for (int b = 0; b < 9; b++)
        {
            var w = SmallWinner(board, b);
            if (w == Player.X) x++; else if (w == Player.O) o++;
        }
        return $"No line of three: boards won {name(Player.X)} {x}, {name(Player.O)} {o}.";
    }

    /// <summary>"Top-right square of the centre board, taking it".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before) || to < 0 || to >= Cells) return null;
        int b = BoardOf(to), s = SquareOf(to);
        var text = $"{char.ToUpperInvariant(SquareNames[s][0])}{SquareNames[s][1..]} square of the {SquareNames[b]} board";
        if (SmallWinner(before, b) == Player.None && SmallWinner(after, b) == mover) text += ", taking it";
        return text;
    }

    // ── The computer ────────────────────────────────────────────────

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var moves = GetValidDestinations(board, -1, player);
        if (moves.Count == 0) return null;
        int me = player == Player.X ? 1 : 2;
        var pos = Position.From(board, player);

        if (difficulty == Difficulty.Easy)
        {
            foreach (int m in moves)
                if (pos.WinsSmall(m, me) && _random.Next(2) == 0) return m;
            return moves[_random.Next(moves.Count)];
        }

        if (difficulty == Difficulty.Medium)
        {
            int best = int.MinValue, choice = moves[0];
            foreach (int m in moves)
            {
                pos.Play(m, me);
                int score = -pos.Search(2, int.MinValue + 1, int.MaxValue, 3 - me, null) + _random.Next(-150, 151);
                pos.Undo();
                if (score > best) { best = score; choice = m; }
            }
            return choice;
        }

        return pos.BestMove(me, TimeSpan.FromMilliseconds(700), _random);
    }

    /// <summary>A compact copy of the board for the search: cells, small-board winners and the move stack.</summary>
    internal sealed class Position
    {
        private readonly byte[] _cells = new byte[Cells];
        private readonly byte[] _small = new byte[9]; // 0 open, 1 X, 2 O, 3 full with no winner
        private readonly byte[] _filled = new byte[9];
        private readonly Stack<(int Cell, int Last, byte SmallBefore)> _history = new();
        private int _last = -1;
        private Stopwatch? _clock;
        private TimeSpan _budget;
        private bool _outOfTime;

        public static Position From(Board board, Player _)
        {
            var p = new Position();
            for (int i = 0; i < Cells; i++)
            {
                p._cells[i] = board[i] switch { Player.X => 1, Player.O => 2, _ => 0 };
                if (p._cells[i] != 0) p._filled[BoardOf(i)]++;
            }
            for (int b = 0; b < 9; b++) p._small[b] = p.SmallState(b);
            p._last = LastMove(board);
            return p;
        }

        private byte SmallState(int b)
        {
            foreach (var line in Lines)
            {
                byte first = _cells[CellOf(b, line[0])];
                if (first != 0 && _cells[CellOf(b, line[1])] == first && _cells[CellOf(b, line[2])] == first) return first;
            }
            return _filled[b] == 9 ? (byte)3 : (byte)0;
        }

        public int BigWinner()
        {
            foreach (var line in Lines)
            {
                byte a = _small[line[0]];
                if (a is 1 or 2 && _small[line[1]] == a && _small[line[2]] == a) return a;
            }
            return 0;
        }

        /// <summary>0 still playing, 1 or 2 a winner, 3 a draw.</summary>
        public int Outcome()
        {
            int w = BigWinner();
            if (w != 0) return w;
            for (int b = 0; b < 9; b++) if (_small[b] == 0) return 0;
            int x = 0, o = 0;
            for (int b = 0; b < 9; b++) { if (_small[b] == 1) x++; else if (_small[b] == 2) o++; }
            return x > o ? 1 : o > x ? 2 : 3;
        }

        public void Moves(List<int> into)
        {
            into.Clear();
            int forced = _last >= 0 && _small[SquareOf(_last)] == 0 ? SquareOf(_last) : -1;
            for (int b = 0; b < 9; b++)
            {
                if (forced >= 0 ? b != forced : _small[b] != 0) continue;
                for (int s = 0; s < 9; s++)
                {
                    int c = CellOf(b, s);
                    if (_cells[c] == 0) into.Add(c);
                }
            }
        }

        public void Play(int cell, int who)
        {
            int b = BoardOf(cell);
            _history.Push((cell, _last, _small[b]));
            _cells[cell] = (byte)who;
            _filled[b]++;
            if (_small[b] == 0) _small[b] = SmallState(b);
            _last = cell;
        }

        public void Undo()
        {
            var (cell, last, smallBefore) = _history.Pop();
            int b = BoardOf(cell);
            _cells[cell] = 0;
            _filled[b]--;
            _small[b] = smallBefore;
            _last = last;
        }

        public bool WinsSmall(int cell, int who)
        {
            int b = BoardOf(cell);
            if (_small[b] != 0) return false;
            Play(cell, who);
            bool won = _small[b] == who;
            Undo();
            return won;
        }

        /// <summary>The position from <paramref name="who"/>'s side: big-board lines count most, then small-board lines.</summary>
        public int Evaluate(int who)
        {
            int outcome = Outcome();
            if (outcome == who) return 100000;
            if (outcome == 3 - who) return -100000;
            if (outcome == 3) return 0;

            int score = 0;
            foreach (var line in Lines)
            {
                int mine = 0, theirs = 0;
                foreach (int b in line)
                {
                    if (_small[b] == who) mine++;
                    else if (_small[b] == 3 - who) theirs++;
                    else if (_small[b] == 3) { mine = -9; break; } // a dead board blocks the line
                }
                if (mine < 0) continue;
                if (theirs == 0) score += mine switch { 1 => 120, 2 => 900, _ => 0 };
                if (mine == 0) score -= theirs switch { 1 => 120, 2 => 900, _ => 0 };
            }

            for (int b = 0; b < 9; b++)
            {
                int weight = b == 4 ? 3 : b % 2 == 0 ? 2 : 1; // the centre board, then the corners
                if (_small[b] == who) { score += 250 * weight; continue; }
                if (_small[b] == 3 - who) { score -= 250 * weight; continue; }
                if (_small[b] != 0) continue;
                foreach (var line in Lines)
                {
                    int mine = 0, theirs = 0;
                    foreach (int s in line)
                    {
                        byte v = _cells[CellOf(b, s)];
                        if (v == who) mine++; else if (v != 0) theirs++;
                    }
                    if (theirs == 0 && mine > 0) score += (mine == 2 ? 30 : 4) * weight;
                    if (mine == 0 && theirs > 0) score -= (theirs == 2 ? 30 : 4) * weight;
                }
                if (_cells[CellOf(b, 4)] == who) score += 6 * weight;
                else if (_cells[CellOf(b, 4)] == 3 - who) score -= 6 * weight;
            }

            // Being sent anywhere is a gift to the player to move; whoever's turn it is gets it.
            return score;
        }

        public int Search(int depth, int alpha, int beta, int who, List<int>? scratch)
        {
            if (_clock is not null && (_outOfTime || _clock.Elapsed > _budget)) { _outOfTime = true; return 0; }
            int outcome = Outcome();
            if (outcome != 0 || depth == 0)
            {
                int e = Evaluate(who);
                return e >= 100000 ? e + depth : e <= -100000 ? e - depth : e; // quicker wins, slower losses
            }
            var moves = new List<int>(81);
            Moves(moves);
            if (_last >= 0 && _small[SquareOf(_last)] != 0) depth = Math.Max(1, depth - 1); // a free choice: wide, so look less deep
            Order(moves, who);
            int best = int.MinValue + 1;
            foreach (int m in moves)
            {
                Play(m, who);
                int score = -Search(depth - 1, -beta, -alpha, 3 - who, null);
                Undo();
                if (_outOfTime) return 0;
                if (score > best) best = score;
                if (best > alpha) alpha = best;
                if (alpha >= beta) break;
            }
            return best;
        }

        private void Order(List<int> moves, int who)
        {
            if (moves.Count < 2) return;
            var keys = new int[moves.Count];
            for (int i = 0; i < moves.Count; i++)
            {
                int m = moves[i], k = 0;
                if (WinsSmall(m, who)) k += 1000;
                if (WinsSmall(m, 3 - who)) k += 500; // a block
                if (_small[SquareOf(m)] != 0) k -= 300; // would give a free choice
                if (SquareOf(m) == 4) k += 10;
                keys[i] = -k;
            }
            var arr = moves.ToArray();
            Array.Sort(keys, arr);
            moves.Clear();
            moves.AddRange(arr);
        }

        /// <summary>Iterative deepening alpha-beta until <paramref name="budget"/> runs out; the best move of the deepest finished search.</summary>
        public int BestMove(int who, TimeSpan budget, Random random)
        {
            var moves = new List<int>(81);
            Moves(moves);
            foreach (int m in moves)
            {
                Play(m, who);
                bool wins = Outcome() == who;
                Undo();
                if (wins) return m;
            }
            Order(moves, who);
            _clock = Stopwatch.StartNew();
            _budget = budget;
            _outOfTime = false;
            int choice = moves[random.Next(Math.Min(3, moves.Count))];
            for (int depth = 1; depth <= 20; depth++)
            {
                int best = int.MinValue + 1, bestMove = moves[0];
                var scored = new List<(int Move, int Score)>();
                foreach (int m in moves)
                {
                    Play(m, who);
                    int score = -Search(depth - 1, int.MinValue + 1, -best, 3 - who, null);
                    Undo();
                    if (_outOfTime) break;
                    scored.Add((m, score));
                    if (score > best) { best = score; bestMove = m; }
                }
                if (_outOfTime) break;
                choice = bestMove;
                // Search the best moves first next time.
                moves = scored.OrderByDescending(t => t.Score).Select(t => t.Move).ToList();
                if (Math.Abs(best) >= 100000) break; // a forced result found
            }
            _clock = null;
            return choice;
        }
    }
}
