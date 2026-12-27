using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using H = BoardGames.App.Core.Services.HeritageChess;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Sittuyin (Burmese chess). Only the pawns start on the board; the players take turns placing their
/// other pieces behind them, chariots on the back row. A pawn standing on a marked diagonal in the
/// enemy half may become the general, but only once the general has been lost.
/// <para>
/// Layout: a 10×10 grid with 8 columns in play. Rows 1–8 are the board; row 0 holds O's pieces still
/// to be placed and row 9 X's.
/// </para>
/// </summary>
public sealed class SittuyinRules : HeritageChessRules, IGameActions, IConcealing
{
    public SittuyinRules() : this(new Random()) { }
    public SittuyinRules(Random random) : base(random) { }

    public override GameType Type => GameType.Sittuyin;

    public const int Size = 10, Columns = 8;
    public override int GridSize => Size;
    public override int Cell(int square) => (square / 8 + 1) * Size + square % 8;
    public override int Square(int cell) => IsSquare(cell) ? (cell / Size - 1) * 8 + cell % Size : -1;
    public static bool IsSquare(int cell) => cell is >= Size and < 9 * Size && cell % Size < Columns;
    public static int HandCell(Player player, int slot) => (player == Player.X ? 9 * Size : 0) + slot;

    private static readonly H Chess = new() { Queens = H.QueenMove.Ferz, PromotionRank = 0, MarkedPromotion = true, MovesToMate = (s, side) => MovesToMate(s, side, Limit) };

    protected override H Game(Board board) => Chess;

    public static readonly string[] Variants = ["Placing in turn, in view", "Placing behind a curtain"];
    private static bool HasCurtain(Board board) => board.Variant == 1;

    /// <summary>With the curtain, the other side's army seems to be waiting beside the board until both are set up.</summary>
    public Board SeenBy(Board board, Player viewer)
    {
        if (!HasCurtain(board) || !IsValidBoard(board) || !Placing(board)) return board;
        var seen = board.Clone();
        foreach (var side in new[] { Player.X, Player.O })
        {
            if (side == viewer) continue;
            foreach (int cell in Enumerable.Range(0, 64).Select(Cell))
                if (seen[cell] == side && seen.GetPiece(cell) != PieceType.Pawn) seen.UndoMove(cell);
            for (int k = 0; k < Army.Length; k++)
                if (seen[HandCell(side, k)] == Player.None) seen.MakeMove(HandCell(side, k), side, Army[k]);
        }
        return seen;
    }

    private static readonly PieceType[] Army =
        [PieceType.King, PieceType.Queen, PieceType.Elephant, PieceType.Elephant, PieceType.Knight, PieceType.Knight, PieceType.Rook, PieceType.Rook];

    public override void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        for (int c = 0; c < 8; c++)
        {
            board.MakeMove(Cell((c < 4 ? 5 : 4) * 8 + c), Player.X, PieceType.Pawn);
            board.MakeMove(Cell((c < 4 ? 3 : 2) * 8 + c), Player.O, PieceType.Pawn);
            board.MakeMove(HandCell(Player.X, c), Player.X, Army[c]);
            board.MakeMove(HandCell(Player.O, c), Player.O, Army[c]);
        }
    }

    private static IEnumerable<int> Hand(Board board, Player player) =>
        Enumerable.Range(0, 8).Select(k => HandCell(player, k)).Where(c => board[c] == player);

    public static bool Placing(Board board) => Hand(board, Player.X).Any() || Hand(board, Player.O).Any();

    protected override (GameResult Result, string Reason) Judge(Board board, int[] s, Player toMove) =>
        Placing(board) ? (GameResult.InProgress, "") : base.Judge(board, s, toMove);

    public override IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        !IsValidBoard(board) || player is not (Player.X or Player.O) ? []
        : Placing(board) ? Hand(board, player).ToList() : base.GetAvailableMoves(board, player);

    public override IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board) || !Placing(board)) return base.GetValidDestinations(board, from, player);
        if (from < 0 || from >= board.CellCount || board[from] != player || IsSquare(from)) return [];
        bool rook = board.GetPiece(from) == PieceType.Rook;
        int side = H.SideOf(player);
        // Keep the back row free for the chariots that still need it.
        return Enumerable.Range(0, 64).Where(q => board[Cell(q)] == Player.None && Behind(q, side) && (!rook || H.Rank(q, side) == 0)
            && (rook || H.Rank(q, side) != 0 || RoomForRooks(board, player, q))).Select(Cell).ToList();
    }

    /// <summary>Whether a square lies behind its side's own pawns: the first two rows, and the third where the pawns stand on the fourth.</summary>
    private static bool Behind(int square, int side)
    {
        int rank = H.Rank(square, side), column = side > 0 ? square % 8 : 7 - square % 8;
        return rank < 2 || rank == 2 && column >= 4;
    }

    private bool RoomForRooks(Board board, Player player, int taking)
    {
        int rooks = Hand(board, player).Count(c => board.GetPiece(c) == PieceType.Rook);
        int free = Enumerable.Range(0, 64).Count(q => q != taking && H.Rank(q, H.SideOf(player)) == 0 && board[Cell(q)] == Player.None);
        return free >= rooks;
    }

    public override void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!Placing(board)) { base.ExecuteMove(board, from, to, player); return; }
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("Place a waiting piece behind your pawns; chariots go on the back row.");
        var piece = board.GetPiece(from);
        board.UndoMove(from);
        board.MakeMove(to, player, piece);
    }

    /// <summary>The Burmese count: how many moves the stronger side has to mate a bare king.</summary>
    public static int Limit(int[] s, int side) =>
        s.Contains(side * H.Rook) ? 16 : s.Contains(side * H.Elephant) ? 44 : 64;

    protected override void Remember(Board board, int[] s, Player mover, bool capture, ref int mine, ref int theirs) =>
        Count(s, mover, ref mine, ref theirs, wholeBoard: false, Limit);

    // ── Placing for the computer (and for anyone who asks) ──────────

    /// <summary>Sound set-ups, as X's squares for king, general, elephants, horses and chariots; O turns them round.</summary>
    private static readonly string[][] Formations =
    [
        ["g2", "f2", "e3", "f3", "d2", "g3", "d1", "e1"],
        ["f1", "f2", "d2", "f3", "c2", "g3", "e1", "d1"],
        ["b2", "c2", "e3", "d2", "f3", "e2", "e1", "h1"],
        ["g1", "g2", "e2", "f3", "e3", "c2", "d1", "c1"],
    ];

    private (int From, int To)? PlaceOne(Board board, Player player, bool sound)
    {
        var hand = Hand(board, player).ToList();
        if (hand.Count == 0) return null;
        int Parse(string name)
        {
            int q = (8 - (name[1] - '0')) * 8 + name[0] - 'a';
            return Cell(player == Player.X ? q : 63 - q);
        }
        if (sound)
        {
            // Carry on with the formation that most of the placed pieces already fit.
            var best = Formations.OrderByDescending(f => Enumerable.Range(0, 8).Count(k => board[Parse(f[k])] == player && board.GetPiece(Parse(f[k])) == Army[k]))
                .ThenBy(_ => Random.Next()).First();
            foreach (int cell in hand.OrderBy(_ => Random.Next()))
            {
                int to = Parse(best[cell % Size]);
                if (GetValidDestinations(board, cell, player).Contains(to)) return (cell, to);
            }
        }
        int from = hand[Random.Next(hand.Count)];
        var free = GetValidDestinations(board, from, player);
        return (from, free[Random.Next(free.Count)]);
    }

    public override int? ChooseAiMove(Board board, Player player, Difficulty difficulty, IReadOnlyList<Board> positions)
    {
        if (!IsValidBoard(board) || !Placing(board)) return base.ChooseAiMove(board, player, difficulty, positions);
        return PlaceOne(board, player, difficulty != Difficulty.Easy) is { } p ? (p.From + 1) * 10000 + p.To : null;
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!IsValidBoard(board) || GetAvailableMoves(board, player).Count == 0) return [];
        if (Placing(board)) return PlaceOne(board, player, true) is { } p ? [new GameAction("Place one for me", p.From, p.To)] : [];
        return GetAvailableMoves(board, player).Where(f => GetValidDestinations(board, f, player).Contains(f))
            .Select(f => new GameAction($"Promote on {SquareName(f)}", f, f)).ToList();
    }

    protected override string Letter(PieceType piece) => piece switch
    {
        PieceType.King => "K", PieceType.Queen => "G", PieceType.Elephant => "E", PieceType.Knight => "H", PieceType.Rook => "R", _ => "",
    };

    public override string? Describe(Board before, Board after, int from, int to, Player mover) =>
        IsValidBoard(before) && Placing(before) ? HasCurtain(before) ? "places a piece behind the curtain" : $"{Letter(before.GetPiece(from))}@{SquareName(to)}" : base.Describe(before, after, from, to, mover);

    public override string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || toMove is not (Player.X or Player.O)) return null;
        if (Placing(board)) return "Place a waiting piece: click it, then a square behind your pawns. Chariots go on the back row."
            + (HasCurtain(board) ? " The other army stays behind the curtain until both are ready." : "");
        if (base.DescribePhase(board, toMove) is { } text) return text;
        return GetActions(board, toMove).Count > 0 ? "A pawn on a marked diagonal can become your new general: promote it where it stands, or move it one step diagonally." : null;
    }
}
