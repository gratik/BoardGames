using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>One set of draughts rules: board size and how men, kings and captures behave.</summary>
/// <param name="Name">What the rules choice calls it.</param>
/// <param name="Size">8×8 or 10×10.</param>
/// <param name="Rows">Rows of men each side starts with.</param>
/// <param name="MenCaptureBackwards">Men may jump backwards (they still only step forwards).</param>
/// <param name="FlyingKings">Kings move and capture any distance along a diagonal.</param>
/// <param name="MostCaptures">You must take the sequence that captures the most pieces.</param>
/// <param name="CrownMidCapture">A man reaching the far row mid-capture is crowned at once and carries on as a king.</param>
/// <param name="CrowningEndsMove">A man reaching the far row stops there, even if it could capture again.</param>
public sealed record DraughtsVariant(string Name, int Size, int Rows, bool MenCaptureBackwards, bool FlyingKings,
    bool MostCaptures, bool CrownMidCapture, bool CrowningEndsMove)
{
    public const int English = 0, International = 1, Brazilian = 2, Russian = 3, Pool = 4;

    public static readonly IReadOnlyList<DraughtsVariant> All =
    [
        new("English / American", 8, 3, MenCaptureBackwards: false, FlyingKings: false, MostCaptures: false, CrownMidCapture: false, CrowningEndsMove: true),
        new("International (10×10)", 10, 4, MenCaptureBackwards: true, FlyingKings: true, MostCaptures: true, CrownMidCapture: false, CrowningEndsMove: false),
        new("Brazilian", 8, 3, MenCaptureBackwards: true, FlyingKings: true, MostCaptures: true, CrownMidCapture: false, CrowningEndsMove: false),
        new("Russian", 8, 3, MenCaptureBackwards: true, FlyingKings: true, MostCaptures: false, CrownMidCapture: true, CrowningEndsMove: false),
        new("Pool checkers", 8, 3, MenCaptureBackwards: true, FlyingKings: true, MostCaptures: false, CrownMidCapture: false, CrowningEndsMove: false),
    ];

    public static DraughtsVariant Of(Board board) =>
        board.Variant >= 0 && board.Variant < All.Count && All[board.Variant].Size == board.Size ? All[board.Variant]
        : board.Size == 10 ? All[International] : All[English];
}

/// <summary>
/// Draughts (checkers) in five rule sets (<see cref="DraughtsVariant"/>): English draughts / American
/// checkers, International (10×10), Brazilian, Russian and Pool checkers. X plays up from the bottom,
/// O down from the top, on the dark squares. Capturing is compulsory, and a capture is played one
/// jump at a time: after each jump the same piece must jump again if it can, and the turn only
/// passes when the sequence is over. Jumped pieces stay on the board until then (they can't be
/// jumped twice, and they block the way), as in the international rules.
///
/// Bookkeeping on light squares (never played on): cell 0 holds the piece in the middle of a capture
/// (count = its cell + 1); cell 2 counts the moves in a row made by kings without a capture
/// (50, 25 each, is a draw). A jumped piece waiting to be removed has count 1.
/// </summary>
public sealed class DraughtsRules : IGameRules, IAiMoveProvider, IMoveNotation
{
    public GameType Type => GameType.Draughts;

    public const int ChainCell = 0, QuietCell = 2, DrawAfter = 50;

    private readonly Random _random;

    public DraughtsRules() : this(new Random()) { }

    public DraughtsRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Depth == 1 && board.Size == DraughtsVariant.Of(board).Size;

    private static readonly (int Dr, int Dc)[] Diagonals = [(-1, -1), (-1, 1), (1, -1), (1, 1)];

    private static int Forward(Player p) => p == Player.X ? -1 : 1;
    private static int CrownRow(Board board, Player p) => p == Player.X ? 0 : board.Size - 1;
    private static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;

    /// <summary>The piece in the middle of a capture sequence, or -1.</summary>
    public static int Capturing(Board board) => board.GetCount(ChainCell) - 1;

    /// <summary>Whether the piece on <paramref name="cell"/> has been jumped and comes off when the capture ends.</summary>
    public static bool IsTaken(Board board, int cell) => board[cell] != Player.None && board.GetCount(cell) == 1;

    // ── Steps ───────────────────────────────────────────────────────

    /// <summary>One jump or one quiet move: from, to, and the piece jumped (-1 for a quiet move).</summary>
    public readonly record struct Step(int From, int To, int Jumped);

    /// <summary>The jumps a piece on <paramref name="from"/> can make now.</summary>
    private static List<Step> Jumps(Board board, int from, DraughtsVariant v)
    {
        var p = board[from];
        bool king = board.GetPiece(from) == PieceType.King;
        int n = board.Size, r0 = from / n, c0 = from % n;
        var jumps = new List<Step>();
        foreach (var (dr, dc) in Diagonals)
        {
            if (!king && !v.MenCaptureBackwards && dr != Forward(p)) continue;
            int r = r0 + dr, c = c0 + dc;
            if (king && v.FlyingKings)
                while (Inside(n, r, c) && board[r * n + c] == Player.None) { r += dr; c += dc; }
            if (!Inside(n, r, c) || board[r * n + c] != Opponent(p) || IsTaken(board, r * n + c)) continue;
            int jumped = r * n + c;
            for (int lr = r + dr, lc = c + dc; Inside(n, lr, lc) && board[lr * n + lc] == Player.None; lr += dr, lc += dc)
            {
                jumps.Add(new Step(from, lr * n + lc, jumped));
                if (!(king && v.FlyingKings)) break;
            }
        }
        return jumps;
    }

    private static List<Step> QuietMoves(Board board, int from, DraughtsVariant v)
    {
        var p = board[from];
        bool king = board.GetPiece(from) == PieceType.King;
        int n = board.Size, r0 = from / n, c0 = from % n;
        var moves = new List<Step>();
        foreach (var (dr, dc) in Diagonals)
        {
            if (!king && dr != Forward(p)) continue;
            for (int r = r0 + dr, c = c0 + dc; Inside(n, r, c) && board[r * n + c] == Player.None; r += dr, c += dc)
            {
                moves.Add(new Step(from, r * n + c, -1));
                if (!(king && v.FlyingKings)) break;
            }
        }
        return moves;
    }

    private static bool Inside(int n, int r, int c) => r >= 0 && r < n && c >= 0 && c < n;

    /// <summary>
    /// Makes one step. Returns true if the same piece must jump again (the capture goes on), false if
    /// the turn is over (jumped pieces are then lifted, and a man on the far row is crowned).
    /// </summary>
    private static bool Apply(Board board, Step s, DraughtsVariant v)
    {
        var p = board[s.From];
        var piece = board.GetPiece(s.From);
        board.UndoMove(s.From);
        board.MakeMove(s.To, p, piece);
        bool onCrownRow = s.To / board.Size == CrownRow(board, p);

        if (s.Jumped < 0)
        {
            board.SetCount(QuietCell, piece == PieceType.King ? board.GetCount(QuietCell) + 1 : 0);
            if (onCrownRow) board.MakeMove(s.To, p, PieceType.King);
            return false;
        }

        board.SetCount(s.Jumped, 1); // taken, lifted when the sequence ends
        board.SetCount(QuietCell, 0);
        if (onCrownRow && piece == PieceType.Pawn && v.CrownMidCapture) board.MakeMove(s.To, p, PieceType.King);
        bool more = !(onCrownRow && piece == PieceType.Pawn && v.CrowningEndsMove) && Jumps(board, s.To, v).Count > 0;
        if (more)
        {
            board.SetCount(ChainCell, s.To + 1);
            return true;
        }
        board.SetCount(ChainCell, 0);
        for (int i = 0; i < board.CellCount; i++)
            if (board[i] == Opponent(p) && board.GetCount(i) == 1) board.UndoMove(i);
        if (onCrownRow) board.MakeMove(s.To, p, PieceType.King);
        return false;
    }

    /// <summary>The most pieces the piece now on <paramref name="cell"/> can still take, jumping on from here.</summary>
    private static int MostFrom(Board board, int cell, DraughtsVariant v)
    {
        int best = 0;
        foreach (var jump in Jumps(board, cell, v))
        {
            var copy = board.Clone();
            int taken = 1 + (Apply(copy, jump, v) ? MostFrom(copy, jump.To, v) : 0);
            best = Math.Max(best, taken);
        }
        return best;
    }

    /// <summary>Every legal step for <paramref name="p"/> now: the capture in progress, any capture (the longest where the rules say so), or a quiet move.</summary>
    public static List<Step> LegalSteps(Board board, Player p)
    {
        if (!IsValidBoard(board) || p is not (Player.X or Player.O)) return [];
        var v = DraughtsVariant.Of(board);
        int chain = Capturing(board);
        if (chain >= 0) return board[chain] == p ? Longest(board, Jumps(board, chain, v), v) : [];

        var jumps = new List<Step>();
        for (int i = 0; i < board.CellCount; i++)
            if (board[i] == p) jumps.AddRange(Jumps(board, i, v));
        if (jumps.Count > 0) return Longest(board, jumps, v);

        var quiet = new List<Step>();
        for (int i = 0; i < board.CellCount; i++)
            if (board[i] == p) quiet.AddRange(QuietMoves(board, i, v));
        return quiet;
    }

    /// <summary>Under the most-captures rule, keeps only the jumps that start a longest sequence.</summary>
    private static List<Step> Longest(Board board, List<Step> jumps, DraughtsVariant v)
    {
        if (!v.MostCaptures || jumps.Count <= 1) return jumps;
        var scored = jumps.Select(j =>
        {
            var copy = board.Clone();
            return (Jump: j, Taken: 1 + (Apply(copy, j, v) ? MostFrom(copy, j.To, v) : 0));
        }).ToList();
        int most = scored.Max(s => s.Taken);
        return scored.Where(s => s.Taken == most).Select(s => s.Jump).ToList();
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        var v = DraughtsVariant.Of(board);
        int n = board.Size;
        for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
                if ((r + c) % 2 != 0)
                {
                    if (r < v.Rows) board.MakeMove(r * n + c, Player.O, PieceType.Pawn);
                    else if (r >= n - v.Rows) board.MakeMove(r * n + c, Player.X, PieceType.Pawn);
                }
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || Capturing(board) >= 0) return GameResult.InProgress;
        bool x = false, o = false;
        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == Player.X) x = true;
            else if (board[i] == Player.O) o = true;
        }
        if (!x) return GameResult.OWins;
        if (!o) return GameResult.XWins;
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
        return LegalSteps(board, player).Where(s => s.From == from).Select(s => s.To).Distinct().ToList();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (from == -1) throw new ArgumentException("Draughts requires a source cell.");
        var steps = LegalSteps(board, player).Where(s => s.From == from && s.To == to).ToList();
        if (steps.Count == 0) throw new ArgumentOutOfRangeException(nameof(to), "Not a legal draughts move.");
        Apply(board, steps[0], DraughtsVariant.Of(board));
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int n = board.Size, score = 0;
        for (int i = 0; i < board.CellCount; i++)
        {
            var owner = board[i];
            if (owner == Player.None || board.GetCount(i) == 1 && i != ChainCell && i != QuietCell) continue;
            bool king = board.GetPiece(i) == PieceType.King;
            int r = i / n, c = i % n;
            int advance = owner == Player.X ? n - 1 - r : r;
            int value = king ? 32 : 10 + advance; // men gain as they near the crown row
            if (!king && (c == 0 || c == n - 1)) value += 1;      // edges are safe
            if (!king && advance == 0) value += 2;                // keep the back row guarded
            score += owner == maximizer ? value : -value;
        }
        return score;
    }

    // ── Computer play ───────────────────────────────────────────────

    /// <summary>
    /// Searches whole turns (a capture sequence counts as one turn) with alpha-beta, and plays the
    /// first step of the best one. Mid-capture it searches on from the piece that is jumping.
    /// </summary>
    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var steps = LegalSteps(board, player);
        if (steps.Count == 0) return null;
        if (steps.Count == 1) return Encode(steps[0]);
        if (difficulty == Difficulty.Easy && _random.NextDouble() < 0.5) return Encode(steps[_random.Next(steps.Count)]);

        int depth = difficulty switch
        {
            Difficulty.Hard => board.Size > 8 ? 5 : 7,
            Difficulty.Medium => 3,
            _ => 1,
        };
        var v = DraughtsVariant.Of(board);
        Step best = steps[0];
        int bestScore = int.MinValue, alpha = int.MinValue + 1;
        foreach (var (first, after) in Turns(board, player, v).OrderBy(_ => _random.Next()))
        {
            int score = -Search(after, Opponent(player), depth - 1, int.MinValue + 1, -alpha, v);
            if (score > bestScore) { bestScore = score; best = first; }
            alpha = Math.Max(alpha, score);
        }
        return Encode(best);
    }

    private static int Encode(Step s) => (s.From + 1) * 10000 + s.To;

    private int Search(Board board, Player toMove, int depth, int alpha, int beta, DraughtsVariant v)
    {
        var turns = Turns(board, toMove, v);
        if (turns.Count == 0) return -100_000 - depth; // can't move: lost
        if (depth <= 0) return HeuristicEvaluate(board, toMove);
        int best = int.MinValue + 1;
        foreach (var (_, after) in turns)
        {
            int score = -Search(after, Opponent(toMove), depth - 1, -beta, -alpha, v);
            if (score > best) best = score;
            if (best > alpha) alpha = best;
            if (alpha >= beta) break;
        }
        return best;
    }

    /// <summary>Every way <paramref name="p"/> can finish the turn from here: the first step, and the board after the last.</summary>
    private static List<(Step First, Board After)> Turns(Board board, Player p, DraughtsVariant v)
    {
        var turns = new List<(Step, Board)>();
        foreach (var step in LegalSteps(board, p))
        {
            var copy = board.Clone();
            if (Apply(copy, step, v)) Continue(copy, p, step, v, turns);
            else turns.Add((step, copy));
        }
        return turns;
    }

    private static void Continue(Board board, Player p, Step first, DraughtsVariant v, List<(Step, Board)> turns)
    {
        foreach (var step in LegalSteps(board, p))
        {
            var copy = board.Clone();
            if (Apply(copy, step, v)) Continue(copy, p, first, v, turns);
            else turns.Add((first, copy));
        }
    }

    // ── Notation ────────────────────────────────────────────────────

    /// <summary>"c3–d4", "c3×e5" (a jump), "…, crowned".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        int n = before.Size;
        string Square(int i) => $"{(char)('a' + i % n)}{n - i / n}";
        bool jump = LegalSteps(before, mover).Any(s => s.From == from && s.To == to && s.Jumped >= 0);
        string text = $"{Square(from)}{(jump ? "×" : "–")}{Square(to)}";
        return before.GetPiece(from) == PieceType.Pawn && after.GetPiece(to) == PieceType.King ? text + ", crowned" : text;
    }
}
