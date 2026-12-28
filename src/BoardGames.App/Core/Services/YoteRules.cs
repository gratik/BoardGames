using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Yoté, a game of West Africa (Senegal and its neighbours), played in holes scooped in the sand with
/// pebbles and sticks. It is quick and brutal: every capture costs the loser two pieces.
/// <list type="bullet">
/// <item>The board is 5 rows of 6. Each player starts with <see cref="Pieces"/> pieces in hand and none on the board.</item>
/// <item>A turn is one of: place a piece from your hand on any empty square; move a piece one square across
/// or up and down to an empty square; or capture by jumping a neighbouring enemy piece, across or up and down,
/// onto the empty square beyond.</item>
/// <item>A capture takes the jumped piece and then <b>one more</b> enemy piece of the capturer's choice: any
/// on the board, or one from the opponent's hand.</item>
/// <item>A player with no pieces left loses. If both are down to <see cref="DrawPieces"/> or fewer, it's a draw.
/// After <see cref="QuietLimit"/> moves on the board without a capture (placing doesn't count), whoever has more pieces wins. A player who can't
/// move passes.</item>
/// </list>
///
/// Board cells: a 6×6 grid; the bottom five rows are the board, so squares read a1–f5. The top row keeps
/// <see cref="TurnCell"/> (1 while O is to move), <see cref="QuietCell"/>, <see cref="RemoveCell"/> (the
/// capturing piece's cell + 1 while it still has to take its second piece), and the two hands,
/// <see cref="HandX"/> and <see cref="HandO"/>, whose counts are the pieces still in hand.
/// </summary>
public sealed class YoteRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.Yote;

    public const int Size = 6, Rows = 5, Cols = 6;
    public const int TurnCell = 0, QuietCell = 1, RemoveCell = 2, HandX = 3, HandO = 4;
    public const int Pieces = 12, QuietLimit = 50, DrawPieces = 3;

    private static readonly (int dr, int dc)[] Directions = [(-1, 0), (1, 0), (0, -1), (0, 1)];
    private static readonly int[] AllSquares = Enumerable.Range(0, Rows * Cols).Select(k => Cell(k / Cols, k % Cols)).ToArray();

    private readonly Random _random;

    public YoteRules() : this(new Random()) { }

    public YoteRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    /// <summary>The cell for board row <paramref name="row"/> (0 = top) and column <paramref name="col"/>.</summary>
    public static int Cell(int row, int col) => (row + 1) * Size + col;
    private static int Row(int cell) => cell / Size - 1;
    private static int Col(int cell) => cell % Size;

    public static bool IsSquare(int cell) => cell >= Size && cell < Size * Size;

    public static int HandOf(Player p) => p == Player.X ? HandX : HandO;

    private static int Step(int cell, int dr, int dc)
    {
        int r = Row(cell) + dr, c = Col(cell) + dc;
        return r >= 0 && r < Rows && c >= 0 && c < Cols ? Cell(r, c) : -1;
    }

    // ── State ───────────────────────────────────────────────────────

    public static Player ToMove(Board board) => board.GetCount(TurnCell) == 1 ? Player.O : Player.X;

    private static Player Other(Player p) => p == Player.X ? Player.O : Player.X;

    public static int InHand(Board board, Player p) => board[HandOf(p)] == p ? board.GetCount(HandOf(p)) : 0;

    public static int OnBoard(Board board, Player p) => AllSquares.Count(c => board[c] == p);

    public static int Total(Board board, Player p) => InHand(board, p) + OnBoard(board, p);

    /// <summary>The square of the piece that has just captured and must take a second piece, or -1.</summary>
    public static int Remover(Board board) => board.GetCount(RemoveCell) - 1;

    private static void SetHand(Board board, Player p, int n)
    {
        int cell = HandOf(p);
        board.UndoMove(cell);
        if (n > 0)
        {
            board.MakeMove(cell, p, PieceType.Pawn);
            board.SetCount(cell, n);
        }
    }

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        SetHand(board, Player.X, Pieces);
        SetHand(board, Player.O, Pieces);
    }

    // ── Moves ───────────────────────────────────────────────────────

    private static IEnumerable<int> Destinations(Board board, int from, Player player)
    {
        if (Remover(board) is var remover and >= 0)
        {
            if (from != remover) yield break;
            var enemy = Other(player);
            foreach (var c in AllSquares) if (board[c] == enemy) yield return c;
            if (InHand(board, enemy) > 0) yield return HandOf(enemy);
            yield break;
        }
        if (from == HandOf(player))
        {
            if (InHand(board, player) == 0) yield break;
            foreach (var c in AllSquares) if (board[c] == Player.None) yield return c;
            yield break;
        }
        if (!IsSquare(from) || board[from] != player) yield break;
        foreach (var (dr, dc) in Directions)
        {
            int next = Step(from, dr, dc);
            if (next < 0) continue;
            if (board[next] == Player.None) yield return next;
            else if (board[next] == Other(player) && Step(next, dr, dc) is var beyond and >= 0 && board[beyond] == Player.None) yield return beyond;
        }
    }

    private static IEnumerable<int> Sources(Board board, Player player) =>
        Remover(board) >= 0 ? [Remover(board)] : AllSquares.Append(HandOf(player)).Where(c => Destinations(board, c, player).Any());

    private static bool CanMove(Board board, Player player) => Sources(board, player).Any();

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        !IsValidBoard(board) || ToMove(board) != player || Over(board) ? [] : Sources(board, player).ToList();

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        !IsValidBoard(board) || ToMove(board) != player || Over(board) ? [] : Destinations(board, from, player).ToList();

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        Apply(board, from, to, player);
    }

    /// <summary>True when the move was a jump (so the mover still has to take a second piece).</summary>
    private static bool IsJump(int from, int to) => IsSquare(from) && IsSquare(to) && Math.Abs(Row(from) - Row(to)) + Math.Abs(Col(from) - Col(to)) == 2;

    private static void Apply(Board board, int from, int to, Player player)
    {
        var enemy = Other(player);
        bool handOff = false; // whether the turn passes after this move
        if (Remover(board) >= 0)
        {
            // The second piece of a capture: from the board, or from the enemy's hand.
            if (to == HandOf(enemy)) SetHand(board, enemy, InHand(board, enemy) - 1);
            else board.UndoMove(to);
            board.SetCount(RemoveCell, 0);
            handOff = true;
        }
        else if (from == HandOf(player))
        {
            SetHand(board, player, InHand(board, player) - 1);
            board.MakeMove(to, player, PieceType.Pawn);
            handOff = true; // placing isn't stalling: only moves on the board count towards the quiet limit
        }
        else
        {
            board.UndoMove(from);
            board.MakeMove(to, player, PieceType.Pawn);
            if (IsJump(from, to))
            {
                board.UndoMove((from + to) / 2);
                board.SetCount(QuietCell, 0);
                if (Total(board, enemy) > 0) board.SetCount(RemoveCell, to + 1); // now take a second piece
                else handOff = true;
            }
            else
            {
                board.SetCount(QuietCell, board.GetCount(QuietCell) + 1);
                handOff = true;
            }
        }
        if (!handOff) return;
        // A side with no move passes: the mover goes again.
        var next = CanMoveAsNext(board, enemy) ? enemy : player;
        board.SetCount(TurnCell, next == Player.O ? 1 : 0);
    }

    private static bool CanMoveAsNext(Board board, Player p) => AllSquares.Append(HandOf(p)).Any(c => Destinations(board, c, p).Any());

    // ── Result ──────────────────────────────────────────────────────

    private static bool Over(Board board) => Result(board) != GameResult.InProgress;

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) => IsValidBoard(board) ? Result(board) : GameResult.InProgress;

    private static GameResult Result(Board board)
    {
        if (Remover(board) >= 0) return GameResult.InProgress; // mid-capture
        int x = Total(board, Player.X), o = Total(board, Player.O);
        if (o == 0) return GameResult.XWins;
        if (x == 0) return GameResult.OWins;
        if (x <= DrawPieces && o <= DrawPieces) return GameResult.Draw;
        bool stuck = !CanMoveAsNext(board, Player.X) && !CanMoveAsNext(board, Player.O);
        if (board.GetCount(QuietCell) >= QuietLimit || stuck)
            return x > o ? GameResult.XWins : o > x ? GameResult.OWins : GameResult.Draw;
        return GameResult.InProgress;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Notation and prompts ────────────────────────────────────────

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        string Sq(int c) => MoveNotation.Square(before, c);
        if (Remover(before) >= 0) return to == HandOf(Other(mover)) ? "and one from the hand" : $"and {Sq(to)}";
        if (from == HandOf(mover)) return $"@{Sq(to)}";
        return IsJump(from, to) ? $"{Sq(from)}×{Sq(to)}" : $"{Sq(from)}–{Sq(to)}";
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || Over(board) || ToMove(board) != toMove) return null;
        if (Remover(board) >= 0) return "Capture! Now take a second piece: pick any enemy piece on the board, or their hand to take one from it.";
        int quiet = board.GetCount(QuietCell);
        string clock = quiet >= QuietLimit - 10 ? $" {Counted.Of(QuietLimit - quiet, "move")} left without a capture before the game is decided on pieces." : "";
        string place = InHand(board, toMove) > 0 ? "Place a piece from your hand, or move" : "Move";
        return $"{place} a piece one square across or up and down. Jump an enemy next to you to capture it, and take a second piece too." + clock;
    }

    // ── Computer player ─────────────────────────────────────────────

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int s = Score(board);
        return maximizer == Player.X ? s : -s;
    }

    /// <summary>From X's side: pieces, then jumps ready (each worth two pieces), for the side to move most of all.</summary>
    private static int Score(Board board)
    {
        var result = Result(board);
        if (result == GameResult.Draw) return 0;
        if (result == GameResult.XWins) return 100_000;
        if (result == GameResult.OWins) return -100_000;
        int material = (Total(board, Player.X) - Total(board, Player.O)) * 100;
        int xJumps = Jumps(board, Player.X), oJumps = Jumps(board, Player.O);
        int threats = ToMove(board) == Player.X ? xJumps * 60 - oJumps * 25 : xJumps * 25 - oJumps * 60;
        return material + threats;
    }

    /// <summary>How many jumps <paramref name="player"/> has (capped, so one loose piece doesn't count for everything).</summary>
    private static int Jumps(Board board, Player player)
    {
        int n = 0;
        foreach (var from in AllSquares)
        {
            if (board[from] != player) continue;
            foreach (var (dr, dc) in Directions)
            {
                int next = Step(from, dr, dc);
                if (next >= 0 && board[next] == Other(player) && Step(next, dr, dc) is var beyond and >= 0 && board[beyond] == Player.None) n++;
            }
        }
        return Math.Min(n, 3);
    }

    private static List<(int From, int To)> AllMoves(Board board, Player p) =>
        Over(board) || ToMove(board) != p ? [] : Sources(board, p).SelectMany(f => Destinations(board, f, p).Select(t => (f, t))).ToList();

    /// <summary>Jumps first, then moves on the board, then drops, so alpha-beta cuts sooner.</summary>
    private static IEnumerable<(int From, int To)> Ordered(List<(int From, int To)> moves) =>
        moves.OrderByDescending(m => IsJump(m.From, m.To) ? 2 : IsSquare(m.From) ? 1 : 0);

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var moves = AllMoves(board, player);
        if (moves.Count == 0) return null;
        if (difficulty == Difficulty.Easy && Remover(board) < 0 && _random.Next(3) == 0) return Encode(moves[_random.Next(moves.Count)]);
        int depth = difficulty switch { Difficulty.Easy => 1, Difficulty.Medium => 3, _ => 4 };
        int best = int.MinValue;
        var bestMoves = new List<(int, int)>();
        foreach (var m in Ordered(moves))
        {
            var copy = board.Clone();
            Apply(copy, m.From, m.To, player);
            int v = Search(copy, depth - 1, best == int.MinValue ? int.MinValue + 1 : best - 1, int.MaxValue - 1, player);
            if (v > best) { best = v; bestMoves.Clear(); }
            if (v == best) bestMoves.Add(m);
        }
        return Encode(bestMoves[_random.Next(bestMoves.Count)]);
    }

    private static int Encode((int From, int To) m) => (m.From + 1) * 10000 + m.To;

    private static int Search(Board board, int depth, int alpha, int beta, Player me)
    {
        bool midCapture = Remover(board) >= 0;
        if ((depth <= 0 && !midCapture) || Over(board))
        {
            int s = Score(board);
            if (s is 100_000 or -100_000) s += Math.Sign(s) * Math.Max(depth, 0); // win sooner, lose later
            return me == Player.X ? s : -s;
        }
        var toMove = ToMove(board);
        bool maximise = toMove == me;
        int best = maximise ? int.MinValue + 1 : int.MaxValue - 1;
        foreach (var m in Ordered(AllMoves(board, toMove)))
        {
            var copy = board.Clone();
            Apply(copy, m.From, m.To, toMove);
            // Taking the second piece finishes the same turn: it doesn't use up search depth.
            int v = Search(copy, midCapture ? depth : depth - 1, alpha, beta, me);
            if (maximise) { best = Math.Max(best, v); alpha = Math.Max(alpha, v); }
            else { best = Math.Min(best, v); beta = Math.Min(beta, v); }
            if (alpha >= beta) break;
        }
        return best;
    }
}
