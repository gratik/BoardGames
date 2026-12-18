using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// One Lasca column: the commander's pieces on top (<see cref="Own"/>, at least one), then any
/// prisoners of the other colour below. A column never holds more than these two blocks: a captured
/// piece always goes to the bottom, and only the top piece of a column is ever taken.
/// </summary>
/// <param name="Top">Whose column it is: the colour of the commander and the pieces just under it.</param>
/// <param name="Own">How many of the commander's colour are on top (1–11).</param>
/// <param name="Prisoners">How many of the other colour are underneath (0–11).</param>
/// <param name="OwnOfficers">Which of the top block are officers, bit 0 for the commander.</param>
/// <param name="PrisonerOfficers">Which prisoners are officers, bit 0 for the highest.</param>
public readonly record struct LascaColumn(Player Top, int Own, int Prisoners, int OwnOfficers, int PrisonerOfficers)
{
    public bool CommanderIsOfficer => (OwnOfficers & 1) != 0;
    public int Height => Own + Prisoners;

    /// <summary>The column as one count: 4 bits each for the two blocks, then 11 officer flags for each.</summary>
    public int Encode() => Own | Prisoners << 4 | OwnOfficers << 8 | PrisonerOfficers << 19;

    public static LascaColumn Decode(Player top, int count) =>
        new(top, count & 0xF, count >> 4 & 0xF, count >> 8 & 0x7FF, count >> 19 & 0x7FF);

    /// <summary>The column without its top piece: null if that was all of it. The prisoners take over when their last guard goes.</summary>
    public LascaColumn? WithoutTop() =>
        Own > 1 ? this with { Own = Own - 1, OwnOfficers = OwnOfficers >> 1 }
        : Prisoners > 0 ? new LascaColumn(Top == Player.X ? Player.O : Player.X, Prisoners, 0, PrisonerOfficers, 0)
        : null;

    /// <summary>The column with one more prisoner at the bottom.</summary>
    public LascaColumn WithPrisoner(bool officer) =>
        this with { Prisoners = Prisoners + 1, PrisonerOfficers = PrisonerOfficers | (officer ? 1 << Prisoners : 0) };

    public LascaColumn Promoted() => this with { OwnOfficers = OwnOfficers | 1 };
}

/// <summary>
/// Lasca, Emanuel Lasker's 1911 draughts game on a 7×7 board, played on the 25 light squares (the
/// four corners among them). Each side starts with eleven soldiers on its first three rows; White (X)
/// plays up from the bottom and moves first.
/// <list type="bullet">
/// <item>A soldier steps one square diagonally forwards; an officer steps one square diagonally either way.</item>
/// <item>A capture jumps an enemy column into the empty square beyond. Only the jumped column's top piece is
/// taken, and it isn't removed: it goes under the bottom of the column that jumped, as a prisoner. A column
/// belongs to whoever's piece is on top, so taking a commander can free the prisoners under it.</item>
/// <item>Capturing is compulsory, and so is jumping on while the same column can. You may choose which
/// capture to make. A column can't be jumped twice in one move.</item>
/// <item>A soldier (or a column it commands) reaching the far row is promoted to officer, at the end of the
/// move only. Captured officers keep their rank.</item>
/// <item>You lose when you can't move: every column is your opponent's, or yours are all blocked. After
/// <see cref="DrawAfter"/> moves in a row without a capture the game is drawn (the app's rule).</item>
/// </list>
/// Each column lives in its square's count (<see cref="LascaColumn.Encode"/>); the square's piece is
/// the commander's rank (Pawn or King). Bookkeeping on unused dark squares: <see cref="ChainCell"/> holds the
/// column in the middle of a capture (count = its cell + 1), <see cref="JumpedCell"/> the squares already
/// jumped this move (bit = square / 2) and <see cref="QuietCell"/> the moves since the last capture.
/// </summary>
public sealed class LascaRules : IGameRules, IAiMoveProvider, IMoveNotation
{
    public GameType Type => GameType.Lasca;

    public const int Size = 7, ChainCell = 1, JumpedCell = 3, QuietCell = 5, DrawAfter = 50, PiecesEach = 11;

    private readonly Random _random;

    public LascaRules() : this(new Random()) { }

    public LascaRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    /// <summary>Whether <paramref name="cell"/> is one of the 25 squares played on.</summary>
    public static bool IsSquare(int cell) => cell >= 0 && cell < Size * Size && cell % 2 == 0;

    public static LascaColumn? ColumnAt(Board board, int cell) =>
        board[cell] == Player.None ? null : LascaColumn.Decode(board[cell], board.GetCount(cell));

    /// <summary>Puts <paramref name="column"/> on <paramref name="cell"/>, or clears it.</summary>
    public static void Set(Board board, int cell, LascaColumn? column)
    {
        board.UndoMove(cell);
        if (column is not { } c) return;
        board.MakeMove(cell, c.Top, c.CommanderIsOfficer ? PieceType.King : PieceType.Pawn);
        board.SetCount(cell, c.Encode());
    }

    /// <summary>The column in the middle of a capture, or -1.</summary>
    public static int Capturing(Board board) => board.GetCount(ChainCell) - 1;

    private static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;
    private static int Forward(Player p) => p == Player.X ? -1 : 1;
    private static int CrownRow(Player p) => p == Player.X ? 0 : Size - 1;
    private static bool Inside(int r, int c) => r >= 0 && r < Size && c >= 0 && c < Size;
    private static bool AlreadyJumped(Board board, int cell) => (board.GetCount(JumpedCell) >> (cell / 2) & 1) != 0;

    private static readonly (int Dr, int Dc)[] Diagonals = [(-1, -1), (-1, 1), (1, -1), (1, 1)];

    // ── Steps ───────────────────────────────────────────────────────

    /// <summary>One jump or one quiet step: from, to, and the square jumped (-1 for a quiet step).</summary>
    public readonly record struct Step(int From, int To, int Jumped);

    private static IEnumerable<(int Dr, int Dc)> Directions(Board board, int from)
    {
        bool officer = board.GetPiece(from) == PieceType.King;
        int forward = Forward(board[from]);
        return Diagonals.Where(d => officer || d.Dr == forward);
    }

    private static List<Step> Jumps(Board board, int from)
    {
        var p = board[from];
        int r0 = from / Size, c0 = from % Size;
        var jumps = new List<Step>();
        foreach (var (dr, dc) in Directions(board, from))
        {
            int mr = r0 + dr, mc = c0 + dc, lr = r0 + 2 * dr, lc = c0 + 2 * dc;
            if (!Inside(lr, lc)) continue;
            int mid = mr * Size + mc, land = lr * Size + lc;
            if (board[mid] == Opponent(p) && board[land] == Player.None && !AlreadyJumped(board, mid))
                jumps.Add(new Step(from, land, mid));
        }
        return jumps;
    }

    private static List<Step> QuietSteps(Board board, int from)
    {
        int r0 = from / Size, c0 = from % Size;
        var steps = new List<Step>();
        foreach (var (dr, dc) in Directions(board, from))
        {
            int r = r0 + dr, c = c0 + dc;
            if (Inside(r, c) && board[r * Size + c] == Player.None) steps.Add(new Step(from, r * Size + c, -1));
        }
        return steps;
    }

    /// <summary>Every legal step for <paramref name="p"/> now: the capture in progress, any capture, or a quiet step.</summary>
    public static List<Step> LegalSteps(Board board, Player p)
    {
        if (!IsValidBoard(board) || p is not (Player.X or Player.O)) return [];
        int chain = Capturing(board);
        if (chain >= 0) return board[chain] == p ? Jumps(board, chain) : [];

        var jumps = new List<Step>();
        for (int i = 0; i < board.CellCount; i += 2)
            if (board[i] == p) jumps.AddRange(Jumps(board, i));
        if (jumps.Count > 0) return jumps;

        var quiet = new List<Step>();
        for (int i = 0; i < board.CellCount; i += 2)
            if (board[i] == p) quiet.AddRange(QuietSteps(board, i));
        return quiet;
    }

    /// <summary>
    /// Makes one step. Returns true if the same column must jump again (the capture goes on), false if
    /// the turn is over (a soldier commander on the far row is then promoted).
    /// </summary>
    private static bool Apply(Board board, Step s)
    {
        var mover = ColumnAt(board, s.From)!.Value;
        Set(board, s.From, null);

        if (s.Jumped < 0)
        {
            board.SetCount(QuietCell, board.GetCount(QuietCell) + 1);
            Finish(board, s.To, mover);
            return false;
        }

        var victim = ColumnAt(board, s.Jumped)!.Value;
        Set(board, s.Jumped, victim.WithoutTop());
        mover = mover.WithPrisoner(victim.CommanderIsOfficer);
        Set(board, s.To, mover);
        board.SetCount(QuietCell, 0);
        board.SetCount(JumpedCell, board.GetCount(JumpedCell) | 1 << (s.Jumped / 2));

        if (Jumps(board, s.To).Count > 0)
        {
            board.SetCount(ChainCell, s.To + 1);
            return true;
        }
        Finish(board, s.To, mover);
        return false;
    }

    private static void Finish(Board board, int to, LascaColumn mover)
    {
        board.SetCount(ChainCell, 0);
        board.SetCount(JumpedCell, 0);
        Set(board, to, to / Size == CrownRow(mover.Top) ? mover.Promoted() : mover);
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        for (int i = 0; i < board.CellCount; i += 2)
        {
            int row = i / Size;
            var side = row < 3 ? Player.O : row >= Size - 3 ? Player.X : Player.None;
            if (side != Player.None) Set(board, i, new LascaColumn(side, 1, 0, 0, 0));
        }
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || Capturing(board) >= 0) return GameResult.InProgress;
        // A player who can't move on their turn loses; without a player to move, check both.
        foreach (var p in playerToMove is Player.X or Player.O ? [playerToMove] : new[] { Player.X, Player.O })
            if (LegalSteps(board, p).Count == 0) return Opponent(p).WinFor();
        if (board.GetCount(QuietCell) >= DrawAfter) return GameResult.Draw;
        return GameResult.InProgress;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        LegalSteps(board, player).Select(s => s.From).Distinct().ToList();

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (from < 0 || from >= board.CellCount || board[from] != player) return [];
        return LegalSteps(board, player).Where(s => s.From == from).Select(s => s.To).ToList();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (from == -1) throw new ArgumentException("Lasca requires a source square.");
        var step = LegalSteps(board, player).FirstOrDefault(s => s.From == from && s.To == to);
        if (step.From != from || step.To != to || board[from] != player) throw new ArgumentOutOfRangeException(nameof(to), "Not a legal Lasca move.");
        Apply(board, step);
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    /// <summary>
    /// Material under command: each column is worth its commander (an officer far more than a soldier,
    /// and a soldier more as it nears promotion), plus the reserves under it and the prisoners it holds.
    /// A tall column is a prize for whoever can take its top, so its prisoners count for a little less.
    /// </summary>
    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int score = 0;
        for (int i = 0; i < board.CellCount; i += 2)
        {
            if (ColumnAt(board, i) is not { } c) continue;
            int advance = c.Top == Player.X ? Size - 1 - i / Size : i / Size;
            int value = c.CommanderIsOfficer ? 30 : 10 + 2 * advance;
            value += 7 * (c.Own - 1) + 6 * c.Prisoners;
            score += c.Top == maximizer ? value : -value;
        }
        return score;
    }

    // ── Computer play ───────────────────────────────────────────────

    /// <summary>
    /// Searches whole turns (a capture sequence counts as one turn) with alpha-beta, and plays the
    /// first step of the best one. Mid-capture it searches on from the column that is jumping.
    /// </summary>
    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var steps = LegalSteps(board, player);
        if (steps.Count == 0) return null;
        if (steps.Count == 1) return Encode(steps[0]);
        if (difficulty == Difficulty.Easy && _random.NextDouble() < 0.5) return Encode(steps[_random.Next(steps.Count)]);

        int depth = difficulty switch
        {
            Difficulty.Hard => 6,
            Difficulty.Medium => 3,
            _ => 1,
        };
        Step best = steps[0];
        int bestScore = int.MinValue, alpha = int.MinValue + 1;
        foreach (var (first, after) in Turns(board, player).OrderBy(_ => _random.Next()))
        {
            int score = -Search(after, Opponent(player), depth - 1, int.MinValue + 1, -alpha);
            if (score > bestScore) { bestScore = score; best = first; }
            alpha = Math.Max(alpha, score);
        }
        return Encode(best);
    }

    private static int Encode(Step s) => (s.From + 1) * 10000 + s.To;

    private int Search(Board board, Player toMove, int depth, int alpha, int beta)
    {
        if (board.GetCount(QuietCell) >= DrawAfter) return 0;
        var turns = Turns(board, toMove);
        if (turns.Count == 0) return -100_000 - depth; // can't move: lost
        if (depth <= 0) return HeuristicEvaluate(board, toMove);
        int best = int.MinValue + 1;
        foreach (var (_, after) in turns)
        {
            int score = -Search(after, Opponent(toMove), depth - 1, -beta, -alpha);
            if (score > best) best = score;
            if (best > alpha) alpha = best;
            if (alpha >= beta) break;
        }
        return best;
    }

    /// <summary>Every way <paramref name="p"/> can finish the turn from here: the first step, and the board after the last.</summary>
    private static List<(Step First, Board After)> Turns(Board board, Player p)
    {
        var turns = new List<(Step, Board)>();
        foreach (var step in LegalSteps(board, p))
        {
            var copy = board.Clone();
            if (Apply(copy, step)) Continue(copy, p, step, turns);
            else turns.Add((step, copy));
        }
        return turns;
    }

    private static void Continue(Board board, Player p, Step first, List<(Step, Board)> turns)
    {
        foreach (var step in LegalSteps(board, p))
        {
            var copy = board.Clone();
            if (Apply(copy, step)) Continue(copy, p, first, turns);
            else turns.Add((first, copy));
        }
    }

    // ── Notation ────────────────────────────────────────────────────

    /// <summary>The square's name, as Lasca.org writes it: files a–g, ranks 1–7 from White's side.</summary>
    public static string SquareName(int cell) => $"{(char)('a' + cell % Size)}{Size - cell / Size}";

    /// <summary>"c3–d4", "b2×d4" (a jump), "…, promoted".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        bool jump = Math.Abs(from / Size - to / Size) == 2;
        string text = $"{SquareName(from)}{(jump ? "×" : "–")}{SquareName(to)}";
        return before.GetPiece(from) == PieceType.Pawn && after.GetPiece(to) == PieceType.King ? text + ", promoted" : text;
    }
}
