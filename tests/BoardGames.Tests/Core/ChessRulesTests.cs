using System.Linq;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;

namespace BoardGames.Tests.Core;

public class ChessRulesTests
{
    private readonly ChessRules _rules = new();

    private static Board CreateBoard() => new(new BoardConfiguration(8, 8));

    [Fact]
    public void InitializeBoard_SetsCorrectPieces()
    {
        var board = CreateBoard();
        _rules.InitializeBoard(board);

        Assert.Equal(PieceType.Rook, board.GetPiece(0));
        Assert.Equal(Player.O, board[0]);
        Assert.Equal(PieceType.Knight, board.GetPiece(1));
        Assert.Equal(PieceType.Pawn, board.GetPiece(8));

        Assert.Equal(PieceType.Rook, board.GetPiece(56));
        Assert.Equal(Player.X, board[56]);
        Assert.Equal(PieceType.Pawn, board.GetPiece(48));
    }

    [Fact]
    public void GetValidDestinations_PawnMoves()
    {
        var board = CreateBoard();
        _rules.InitializeBoard(board);

        var dests = _rules.GetValidDestinations(board, 48, Player.X);
        Assert.Contains(40, dests);
        Assert.Contains(32, dests);
        Assert.Equal(2, dests.Count);

        board.MakeMove(40, Player.O, PieceType.Pawn);
        dests = _rules.GetValidDestinations(board, 48, Player.X);
        Assert.Empty(dests);
    }

    [Fact]
    public void GetValidDestinations_KnightMoves()
    {
        var board = CreateBoard();
        _rules.InitializeBoard(board);

        var dests = _rules.GetValidDestinations(board, 62, Player.X);
        Assert.Contains(45, dests);
        Assert.Contains(47, dests);
        Assert.Equal(2, dests.Count);
    }

    [Fact]
    public void ExecuteMove_CapturesPiece()
    {
        var board = CreateBoard();
        _rules.InitializeBoard(board);

        board.MakeMove(40, Player.O, PieceType.Pawn);
        _rules.ExecuteMove(board, 49, 40, Player.X);

        Assert.Equal(Player.X, board[40]);
        Assert.Equal(PieceType.Pawn, board.GetPiece(40));
        Assert.Equal(Player.None, board[49]);
    }

    [Fact]
    public void ExecuteMove_PromotesPawnToQueen()
    {
        var board = CreateBoard();
        board.MakeMove(8, Player.X, PieceType.Pawn);

        _rules.ExecuteMove(board, 8, 0, Player.X);

        Assert.Equal(Player.X, board[0]);
        Assert.Equal(PieceType.Queen, board.GetPiece(0));
    }

    // Index = row * 8 + col, row 0 is Black's back rank (rank 8), row 7 is White's (rank 1).

    [Fact]
    public void GetValidDestinations_KingCannotMoveIntoCheck()
    {
        // White king e1, black rook b1 sweeping the first rank, black king far away.
        var board = CreateBoard();
        board.MakeMove(60, Player.X, PieceType.King);
        board.MakeMove(57, Player.O, PieceType.Rook);
        board.MakeMove(7, Player.O, PieceType.King);

        var dests = _rules.GetValidDestinations(board, 60, Player.X);

        Assert.DoesNotContain(59, dests); // d1: on the rook's rank
        Assert.DoesNotContain(61, dests); // f1: still on the rank once the king leaves e1
        Assert.Contains(52, dests);       // e2 is safe
    }

    [Fact]
    public void GetValidDestinations_PinnedPieceCannotMove()
    {
        // White bishop e2 pinned to its king on e1 by a black rook on e7.
        var board = CreateBoard();
        board.MakeMove(60, Player.X, PieceType.King);
        board.MakeMove(52, Player.X, PieceType.Bishop);
        board.MakeMove(12, Player.O, PieceType.Rook);
        board.MakeMove(0, Player.O, PieceType.King);

        Assert.Empty(_rules.GetValidDestinations(board, 52, Player.X));
    }

    [Fact]
    public void GetValidDestinations_PinnedPieceCanMoveAlongThePin()
    {
        // A pinned rook may still slide along the pin line, including capturing the pinner.
        var board = CreateBoard();
        board.MakeMove(60, Player.X, PieceType.King);
        board.MakeMove(52, Player.X, PieceType.Rook);
        board.MakeMove(12, Player.O, PieceType.Rook);
        board.MakeMove(0, Player.O, PieceType.King);

        var dests = _rules.GetValidDestinations(board, 52, Player.X);

        Assert.Equal([44, 36, 28, 20, 12], dests.OrderByDescending(d => d));
    }

    [Fact]
    public void CheckResult_DetectsCheckmate()
    {
        // Back-rank mate: black king e8 boxed in by its own pawns, white rook a8 gives check.
        var board = CreateBoard();
        board.MakeMove(4, Player.O, PieceType.King);
        board.MakeMove(11, Player.O, PieceType.Pawn);
        board.MakeMove(12, Player.O, PieceType.Pawn);
        board.MakeMove(13, Player.O, PieceType.Pawn);
        board.MakeMove(0, Player.X, PieceType.Rook);
        board.MakeMove(60, Player.X, PieceType.King);

        Assert.Equal(GameResult.XWins, _rules.CheckResult(board, Player.O));
    }

    [Fact]
    public void CheckResult_CheckWithAnEscape_IsNotMate()
    {
        // Same position without the f7 pawn: the king can step to f7.
        var board = CreateBoard();
        board.MakeMove(4, Player.O, PieceType.King);
        board.MakeMove(11, Player.O, PieceType.Pawn);
        board.MakeMove(12, Player.O, PieceType.Pawn);
        board.MakeMove(0, Player.X, PieceType.Rook);
        board.MakeMove(60, Player.X, PieceType.King);

        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board, Player.O));
    }

    [Fact]
    public void CheckResult_DetectsStalemate()
    {
        // Black king h8, white queen g6: not in check, but every square is covered.
        var board = CreateBoard();
        board.MakeMove(7, Player.O, PieceType.King);
        board.MakeMove(22, Player.X, PieceType.Queen);
        board.MakeMove(56, Player.X, PieceType.King);

        Assert.Equal(GameResult.Draw, _rules.CheckResult(board, Player.O));
    }

    [Fact]
    public void CheckResult_DetectsMissingKing()
    {
        var board = CreateBoard();
        _rules.InitializeBoard(board);
        board.UndoMove(4);

        Assert.Equal(GameResult.XWins, _rules.CheckResult(board, Player.O));
    }

    // ── Castling ─────────────────────────────────────────────────────

    private static Board CastlingPosition()
    {
        // White king e1 with both rooks at home; black king far away.
        var board = new Board(new BoardConfiguration(8, 8));
        board.MakeMove(60, Player.X, PieceType.King);
        board.MakeMove(63, Player.X, PieceType.Rook);
        board.MakeMove(56, Player.X, PieceType.Rook);
        board.MakeMove(4, Player.O, PieceType.King);
        return board;
    }

    [Fact]
    public void Castling_BothSides_MovesKingTwoSquaresAndBringsTheRookAcross()
    {
        var board = CastlingPosition();
        var dests = _rules.GetValidDestinations(board, 60, Player.X);
        Assert.Contains(62, dests); // O-O
        Assert.Contains(58, dests); // O-O-O

        _rules.ExecuteMove(board, 60, 62, Player.X);
        Assert.Equal(PieceType.King, board.GetPiece(62));
        Assert.Equal(PieceType.Rook, board.GetPiece(61));
        Assert.Equal(Player.None, board[63]);

        var queenside = CastlingPosition();
        _rules.ExecuteMove(queenside, 60, 58, Player.X);
        Assert.Equal(PieceType.King, queenside.GetPiece(58));
        Assert.Equal(PieceType.Rook, queenside.GetPiece(59));
        Assert.Equal(Player.None, queenside[56]);
    }

    [Fact]
    public void Castling_NotAllowed_AfterTheKingHasMoved()
    {
        var board = CastlingPosition();
        _rules.ExecuteMove(board, 60, 61, Player.X);
        _rules.ExecuteMove(board, 61, 60, Player.X); // back home, but it has moved

        Assert.DoesNotContain(62, _rules.GetValidDestinations(board, 60, Player.X));
        Assert.DoesNotContain(58, _rules.GetValidDestinations(board, 60, Player.X));
    }

    [Fact]
    public void Castling_NotAllowed_WhenBlocked_InCheck_OrThroughAnAttackedSquare()
    {
        var blocked = CastlingPosition();
        blocked.MakeMove(57, Player.X, PieceType.Knight);
        Assert.DoesNotContain(58, _rules.GetValidDestinations(blocked, 60, Player.X));
        Assert.Contains(62, _rules.GetValidDestinations(blocked, 60, Player.X));

        var through = CastlingPosition();
        through.MakeMove(13, Player.O, PieceType.Rook); // covers f1
        Assert.DoesNotContain(62, _rules.GetValidDestinations(through, 60, Player.X));

        var check = CastlingPosition();
        check.MakeMove(12, Player.O, PieceType.Rook);   // e-file check
        Assert.DoesNotContain(62, _rules.GetValidDestinations(check, 60, Player.X));
        Assert.DoesNotContain(58, _rules.GetValidDestinations(check, 60, Player.X));
    }

    // ── En passant ───────────────────────────────────────────────────

    [Fact]
    public void EnPassant_CapturesThePawnThatJustSteppedTwo()
    {
        var board = CreateBoard();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, 52, 36, Player.X); // e4
        _rules.ExecuteMove(board, 8, 16, Player.O);  // a6
        _rules.ExecuteMove(board, 36, 28, Player.X); // e5
        _rules.ExecuteMove(board, 11, 27, Player.O); // d5 (two squares, lands beside e5)

        Assert.Contains(19, _rules.GetValidDestinations(board, 28, Player.X)); // exd6 e.p.
        _rules.ExecuteMove(board, 28, 19, Player.X);

        Assert.Equal(PieceType.Pawn, board.GetPiece(19));
        Assert.Equal(Player.None, board[27]); // the d5 pawn is gone
    }

    [Fact]
    public void EnPassant_OnlyOnTheVeryNextMove()
    {
        var board = CreateBoard();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, 52, 36, Player.X); // e4
        _rules.ExecuteMove(board, 8, 16, Player.O);  // a6
        _rules.ExecuteMove(board, 36, 28, Player.X); // e5
        _rules.ExecuteMove(board, 11, 27, Player.O); // d5
        _rules.ExecuteMove(board, 48, 40, Player.X); // a3 instead of capturing
        _rules.ExecuteMove(board, 16, 24, Player.O); // a5

        Assert.DoesNotContain(19, _rules.GetValidDestinations(board, 28, Player.X));
    }

    [Fact]
    public void IsInCheck_WhenTheKingIsAttacked()
    {
        var board = new Board(new BoardConfiguration(8, 8));
        board.MakeMove(60, Player.X, PieceType.King);
        board.MakeMove(0, Player.O, PieceType.King);
        Assert.False(ChessRules.IsInCheck(board, Player.X));
        board.MakeMove(4, Player.O, PieceType.Rook); // same file, nothing in between
        Assert.True(ChessRules.IsInCheck(board, Player.X));
        Assert.False(ChessRules.IsInCheck(board, Player.O));
    }
}
