using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// What chess's older relatives share as <see cref="IGameRules"/>: moves and search through
/// <see cref="HeritageChess"/>, endings, notation and hints. X is at the bottom and moves first.
/// <para>
/// Anything a game must remember is a count on the two king cells (see <see cref="Note"/>), as the
/// 8×8 board has no spare cells: Senterej's opening moves, Shatar's run of checks, the Thai and Burmese
/// counting of moves.
/// </para>
/// </summary>
public abstract class HeritageChessRules : IGameRules, IHistoryAiMoveProvider, IMoveNotation, IPositionHistoryRules, IPhaseDescriber
{
    public abstract GameType Type { get; }

    protected Random Random { get; }

    protected HeritageChessRules(Random random) => Random = random;

    /// <summary>The way pieces move under this board's rules variant.</summary>
    protected abstract HeritageChess Game(Board board);

    public virtual int GridSize => 8;
    protected bool IsValidBoard(Board board) => board.Size == GridSize && board.Depth == 1;

    /// <summary>The board cell of square 0–63 (row × 8 + column from the top left).</summary>
    public virtual int Cell(int square) => square;
    /// <summary>The square on a board cell, or −1 for a cell that isn't on the 8×8 board.</summary>
    public virtual int Square(int cell) => cell is >= 0 and < 64 ? cell : -1;

    protected static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;
    protected static Player PlayerOf(int side) => side > 0 ? Player.X : Player.O;

    // ── The board as an array ───────────────────────────────────────

    /// <summary>The count that marks a king or queen whose leap is unused (Ouk Chatrang).</summary>
    private const int LeapNote = 1;
    /// <summary>The counts that mark Shatar's bers made from a pawn, before and after it has stepped back.</summary>
    private const int PawnBersNote = 2, FullBersNote = 3;

    protected static PieceType Piece(int code) => HeritageChess.Kind(code) switch
    {
        HeritageChess.King => PieceType.King, HeritageChess.Queen => PieceType.Queen, HeritageChess.Elephant => PieceType.Elephant,
        HeritageChess.Knight => PieceType.Knight, HeritageChess.Rook => PieceType.Rook, HeritageChess.Bishop => PieceType.Bishop, _ => PieceType.Pawn,
    };

    protected virtual bool HasLeaps(Board board) => false;

    public int[] Snapshot(Board board)
    {
        var s = new int[64];
        bool leaps = HasLeaps(board);
        for (int i = 0; i < 64; i++)
        {
            int cell = Cell(i);
            if (board[cell] == Player.None) continue;
            bool leap = leaps && board.GetCount(cell) == LeapNote;
            s[i] = HeritageChess.SideOf(board[cell]) * (board.GetPiece(cell) switch
            {
                PieceType.King => leap ? HeritageChess.LeapKing : HeritageChess.King,
                PieceType.Queen => leap ? HeritageChess.LeapQueen : board.GetCount(cell) switch { PawnBersNote => HeritageChess.PawnBers, FullBersNote => HeritageChess.FullBers, _ => HeritageChess.Queen },
                PieceType.Elephant => HeritageChess.Elephant, PieceType.Knight => HeritageChess.Knight,
                PieceType.Rook => HeritageChess.Rook, PieceType.Bishop => HeritageChess.Bishop, _ => HeritageChess.Pawn,
            });
        }
        return s;
    }

    private void Write(Board board, int square, int code)
    {
        int cell = Cell(square);
        if (board[cell] != Player.None) board.UndoMove(cell);
        if (code == 0) return;
        board.MakeMove(cell, PlayerOf(code), Piece(code));
        if (Math.Abs(code) is HeritageChess.LeapKing or HeritageChess.LeapQueen) board.SetCount(cell, LeapNote);
        if (Math.Abs(code) is HeritageChess.PawnBers or HeritageChess.FullBers) board.SetCount(cell, Math.Abs(code) == HeritageChess.PawnBers ? PawnBersNote : FullBersNote);
    }

    /// <summary>What the game remembers with a side's king: the count on its cell (0 for nothing).</summary>
    public int Note(Board board, Player side)
    {
        int king = HeritageChess.KingOf(Snapshot(board), HeritageChess.SideOf(side));
        return king < 0 ? 0 : board.GetCount(Cell(king));
    }

    protected void SetNote(Board board, Player side, int note)
    {
        int king = HeritageChess.KingOf(Snapshot(board), HeritageChess.SideOf(side));
        if (king >= 0) board.SetCount(Cell(king), note);
    }

    /// <summary>Sets out both back rows and the pawns; <paramref name="xBack"/> and <paramref name="oBack"/> read from column a to h.</summary>
    protected void SetUp(Board board, int[] xBack, int[] oBack, int pawnRank)
    {
        for (int c = 0; c < 8; c++)
        {
            Write(board, 56 + c, xBack[c]);
            Write(board, c, -oBack[c]);
            Write(board, (7 - pawnRank) * 8 + c, HeritageChess.Pawn);
            Write(board, pawnRank * 8 + c, -HeritageChess.Pawn);
        }
    }

    protected void Put(Board board, int square, int code) => Write(board, square, code);

    public abstract void InitializeBoard(Board board);

    // ── Endings ─────────────────────────────────────────────────────

    /// <summary>The result with <paramref name="toMove"/> to play, from the position alone, and why.</summary>
    protected virtual (GameResult Result, string Reason) Judge(Board board, int[] s, Player toMove)
    {
        var game = Game(board);
        int side = HeritageChess.SideOf(toMove);
        var loss = Opponent(toMove).WinFor();
        if (game.BareKingLoses)
        {
            bool mine = HeritageChess.Bare(s, side), theirs = HeritageChess.Bare(s, -side);
            if (mine && theirs) return (GameResult.Draw, "Both kings are bare");
            if (theirs) return (toMove.WinFor(), "Bare king");
            if (mine && !CanBare(game, s, side)) return (loss, "Bare king");
        }
        if (Drawn(game, s) is { } why) return (GameResult.Draw, why);
        if (game.LegalMoves(s, side).Count > 0)
            return Counting(board, toMove) is { } a && a.Count >= a.Limit || Counting(board, Opponent(toMove)) is { } b && b.Count >= b.Limit
                ? (GameResult.Draw, "The count ran out") : (GameResult.InProgress, "");
        if (!game.InCheck(s, side)) return game.StalemateLoses ? (loss, "Stalemate (no legal move loses)") : (GameResult.Draw, "Stalemate");
        return JudgeMate(board, game, s, toMove);
    }

    /// <summary>A bare king may still save itself by taking the other side's last piece at once.</summary>
    private static bool CanBare(HeritageChess game, int[] s, int side) =>
        game.LegalMoves(s, side).Any(m => { var next = (int[])s.Clone(); game.Apply(next, m.From, m.To); return HeritageChess.Bare(next, -side); });

    protected virtual string? Drawn(HeritageChess game, int[] s) =>
        HeritageChess.Bare(s, 1) && HeritageChess.Bare(s, -1) ? "Only the kings are left" : null;

    protected virtual (GameResult Result, string Reason) JudgeMate(Board board, HeritageChess game, int[] s, Player mated) =>
        (Opponent(mated).WinFor(), "Checkmate");

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || playerToMove is not (Player.X or Player.O)) return GameResult.InProgress;
        return Judge(board, Snapshot(board), playerToMove).Result;
    }

    /// <summary>Moves by both sides without a capture or pawn move that end the game in a draw (100 is 50 each).</summary>
    protected virtual int QuietLimit => 100;

    public virtual (GameResult Result, string Reason)? CheckHistory(IReadOnlyList<Board> positions, Player toMove)
    {
        if (positions.Count == 0 || !IsValidBoard(positions[^1])) return null;
        var board = positions[^1];
        var verdict = Judge(board, Snapshot(board), toMove);
        if (verdict.Result != GameResult.InProgress) return verdict;
        int quiet = 0;
        for (int i = positions.Count - 1; i > 0 && !Irreversible(positions[i - 1], positions[i]); i--) quiet++;
        if (quiet >= QuietLimit) return (GameResult.Draw, $"{QuietLimit / 2} moves without a capture or pawn move");
        int seen = 1;
        for (int i = positions.Count - 3; i >= positions.Count - 1 - quiet && i >= 0; i -= 2)
            if (Same(positions[i], board) && ++seen == 3) return (GameResult.Draw, "Threefold repetition");
        return null;
    }

    /// <summary>The same pieces on the same squares, with the same moves open to them: a lost right to leap makes a new position.</summary>
    private bool Same(Board a, Board b)
    {
        for (int i = 0; i < a.CellCount; i++) if (a[i] != b[i] || a.GetPiece(i) != b.GetPiece(i)) return false;
        return Snapshot(a).AsSpan().SequenceEqual(Snapshot(b));
    }

    /// <summary>A capture, a pawn move, a promotion or a piece put on the board: nothing before it can come round again.</summary>
    private bool Irreversible(Board before, Board after)
    {
        int had = 0, has = 0;
        for (int i = 0; i < 64; i++)
        {
            int cell = Cell(i);
            if (before[cell] != Player.None) had++;
            if (after[cell] != Player.None) has++;
            if ((before.GetPiece(cell) == PieceType.Pawn) != (after.GetPiece(cell) == PieceType.Pawn)) return true;
        }
        return had != has;
    }

    // ── Moves ───────────────────────────────────────────────────────

    public virtual IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || player is not (Player.X or Player.O)) return [];
        return Game(board).LegalMoves(Snapshot(board), HeritageChess.SideOf(player)).Select(m => Cell(m.From)).Distinct().ToList();
    }

    public virtual IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board) || Square(from) is not (>= 0 and var square) || board[from] != player) return [];
        return Game(board).Destinations(Snapshot(board), square).Select(Cell).ToList();
    }

    public virtual void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException($"Not a legal {Type} move.");
        var s = Snapshot(board);
        int mine = Note(board, player), theirs = Note(board, Opponent(player));
        var next = (int[])s.Clone();
        int taken = Game(board).Apply(next, Square(from), Square(to));
        for (int i = 0; i < 64; i++) if (next[i] != s[i]) Write(board, i, next[i]);
        if (HasLeaps(board))
        {
            // The leap mark lives in the same count: it goes with the piece's first move, not with these notes.
            if (mine == LeapNote) mine = Note(board, player);
            if (theirs == LeapNote) theirs = Note(board, Opponent(player));
        }
        Remember(board, next, player, taken != 0, ref mine, ref theirs);
        SetNote(board, player, mine);
        SetNote(board, Opponent(player), theirs);
    }

    /// <summary>Updates the two kings' notes after a move by <paramref name="mover"/>.</summary>
    protected virtual void Remember(Board board, int[] s, Player mover, bool capture, ref int mine, ref int theirs) { }

    public int HeuristicEvaluate(Board board, Player maximizer) =>
        IsValidBoard(board) ? Game(board).Evaluate(Snapshot(board), HeritageChess.SideOf(maximizer)) : 0;

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    /// <summary>Is this side's king attacked (for the check sound and the hint)?</summary>
    public bool IsInCheck(Board board, Player player) =>
        IsValidBoard(board) && Game(board).InCheck(Snapshot(board), HeritageChess.SideOf(player));

    // ── The computer ────────────────────────────────────────────────

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty) => ChooseAiMove(board, player, difficulty, []);

    public virtual int? ChooseAiMove(Board board, Player player, Difficulty difficulty, IReadOnlyList<Board> positions)
    {
        if (!IsValidBoard(board) || GetAvailableMoves(board, player).Count == 0) return null;
        return Search(board, player, difficulty, positions, _ => true);
    }

    protected int? Search(Board board, Player player, Difficulty difficulty, IReadOnlyList<Board> positions, Func<(int From, int To), bool> allowed)
    {
        var (depth, nodes, slack) = difficulty switch
        {
            Difficulty.Easy => (1, 20_000, 150),
            Difficulty.Medium => (2, 60_000, 25),
            _ => (6, 250_000, 4),
        };
        var game = Game(board);
        var s = Snapshot(board);
        int side = HeritageChess.SideOf(player);
        // A won game still has to be finished, and a mate is further off than these levels look.
        if (difficulty != Difficulty.Easy && game.Finishing(s) == side) (depth, nodes, slack) = (20, difficulty == Difficulty.Medium ? 100_000 : 250_000, 4);
        var rated = game.Rate(s, side, depth, nodes, slack, StorySoFar(board, player, positions)).Where(m => allowed((m.From, m.To))).ToList();
        if (rated.Count == 0) return null;
        var near = rated.Where(m => m.Score >= rated[0].Score - slack).ToList();
        var pick = near[Random.Next(near.Count)];
        return (Cell(pick.From) + 1) * 10000 + Cell(pick.To);
    }

    /// <summary>What the search should know of the game so far.</summary>
    protected virtual HeritageChess.Story StorySoFar(Board board, Player toMove, IReadOnlyList<Board> positions)
    {
        var seen = new HashSet<long>();
        for (int i = positions.Count - 1, side = HeritageChess.SideOf(toMove); i > 0 && !Irreversible(positions[i - 1], positions[i]); i--)
            seen.Add(HeritageChess.MarkOf(Snapshot(positions[i - 1]), side = -side));
        return new(DrawnAt(board, toMove), Seen: seen);
    }

    /// <summary>The plies from here to the end of the count that is running, or null when nobody counts.</summary>
    private int? DrawnAt(Board board, Player toMove) =>
        Counting(board, toMove) is { } mine ? 2 * (mine.Limit - mine.Count) - 1
        : Counting(board, Opponent(toMove)) is { } theirs ? 2 * (theirs.Limit - theirs.Count) : null;

    /// <summary>The moves a side would have if the count against a bare king began here, or null when it wouldn't.</summary>
    protected static int? MovesToMate(int[] s, int side, Func<int[], int, int> limit) =>
        HeritageChess.Bare(s, -side) && !s.Any(p => Math.Abs(p) == HeritageChess.Pawn) ? limit(s, side) - s.Count(p => p != 0) : null;

    // ── The Thai and Burmese count ──────────────────────────────────
    //
    // A weaker side with no pawns left on the board counts its own moves aloud, and is safe with a draw
    // once it reaches the limit. The note is limit × 1000 + count + 10 on the counting side's king.

    /// <summary>The count and its limit for a side, or null when it isn't counting.</summary>
    public virtual (int Count, int Limit)? Counting(Board board, Player side) =>
        Note(board, side) is >= 1000 and var note ? (note % 1000 - 10, note % BareMark / 1000) : null;

    /// <summary>Starts or carries on the count after a move. <paramref name="limit"/> gives the limit against a bare king from the stronger side's pieces.</summary>
    protected static void Count(int[] s, Player mover, ref int mine, ref int theirs, bool wholeBoard, Func<int[], int, int> limit)
    {
        if (s.Any(p => Math.Abs(p) == HeritageChess.Pawn)) return;
        int side = HeritageChess.SideOf(mover);
        int Weight(int who) => s.Where(p => Math.Sign(p) == who).Sum(p => HeritageChess.Kind(p) switch
        {
            HeritageChess.Rook => 5, HeritageChess.Knight => 3, HeritageChess.Elephant => 3, HeritageChess.Queen => 2, _ => 0,
        });
        int own = Weight(side), other = Weight(-side);
        if (own == 0 && other == 0) return;
        if (own == 0 || other == 0)
        {
            // A bare king counts from the number of pieces on the board, to a limit fixed at the start.
            bool mineBare = own == 0;
            int note = mineBare ? mine : theirs;
            if (note < BareMark) note = BareMark + limit(s, mineBare ? -side : side) * 1000 + 10 + s.Count(p => p != 0);
            else if (mineBare) note++;
            (mine, theirs) = mineBare ? (note, 0) : (0, note);
            return;
        }
        if (!wholeBoard) return;
        if (mine >= 1000) mine++;
        else if (theirs < 1000) { if (own < other) mine = WholeBoard * 1000 + 11; else theirs = WholeBoard * 1000 + 10; }
    }

    /// <summary>The limit when both sides still have pieces.</summary>
    private const int WholeBoard = 64;
    /// <summary>Added to a bare king's note, to tell it from the count with pieces on both sides.</summary>
    private const int BareMark = 1_000_000;

    // ── Notation and hints ──────────────────────────────────────────

    /// <summary>Piece letters for Move History; a pawn has none.</summary>
    protected abstract string Letter(PieceType piece);

    protected virtual string KingWord => "king";

    public string SquareName(int cell) => Square(cell) is >= 0 and var q ? $"{(char)('a' + q % 8)}{8 - q / 8}" : "?";

    public virtual string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before) || Square(from) < 0 || Square(to) < 0) return null;
        var piece = before.GetPiece(from);
        string text = from == to ? SquareName(from) : $"{Letter(piece)}{SquareName(from)}{(before[to] != Player.None ? "×" : "–")}{SquareName(to)}";
        if (piece == PieceType.Pawn && after.GetPiece(to) != PieceType.Pawn) text += "=" + Letter(after.GetPiece(to));
        var them = Opponent(mover);
        if (IsInCheck(after, them))
            text += Game(after).LegalMoves(Snapshot(after), HeritageChess.SideOf(them)).Count == 0 ? "#" : "+";
        return text;
    }

    public virtual string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || toMove is not (Player.X or Player.O)) return null;
        if (IsInCheck(board, toMove)) return $"Your {KingWord} is in check: move it, block, or take the attacker.";
        if (Counting(board, toMove) is { } mine) return $"You are counting: {mine.Count} of {mine.Limit}. Reach {mine.Limit} without being mated and it's a draw.";
        if (Counting(board, Opponent(toMove)) is { } theirs) return $"Your opponent is counting: {theirs.Count} of {theirs.Limit}. Give mate before the count runs out, or it's a draw.";
        return null;
    }
}
