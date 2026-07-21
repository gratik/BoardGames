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

    [Fact]
    public void GetValidDestinations_KingCannotMoveIntoCheck()
    {
        var board = CreateBoard();
        board.MakeMove(60, Player.X, PieceType.King);
        board.MakeMove(63, Player.None, PieceType.None);
        board.MakeMove(59, Player.None, PieceType.None);
        board.MakeMove(58, Player.None, PieceType.None);
        board.MakeMove(49, Player.O, PieceType.Rook);

        var dests = _rules.GetValidDestinations(board, 60, Player.X);

        Assert.DoesNotContain(59, dests);
        Assert.DoesNotContain(61, dests);
    }

    [Fact]
    public void GetValidDestinations_PinnedPieceCannotMove()
    {
        var board = CreateBoard();
        board.MakeMove(60, Player.X, PieceType.King);
        board.MakeMove(56, Player.X, PieceType.Rook);
        board.MakeMove(48, Player.None, PieceType.None);
        board.MakeMove(40, Player.None, PieceType.None);
        board.MakeMove(32, Player.None, PieceType.None);
        board.MakeMove(24, Player.None, PieceType.None);
        board.MakeMove(16, Player.None, PieceType.None);
        board.MakeMove(8, Player.None, PieceType.None);
        board.MakeMove(0, Player.O, PieceType.Rook);
        board.MakeMove(4, Player.O, PieceType.King);

        var dests = _rules.GetValidDestinations(board, 56, Player.X);

        Assert.Empty(dests);
    }

    [Fact]
    public void CheckResult_DetectsCheckmate()
    {
        var board = CreateBoard();
        board.MakeMove(60, Player.X, PieceType.King);
        board.MakeMove(63, Player.None, PieceType.None);
        board.MakeMove(62, Player.None, PieceType.None);
        board.MakeMove(61, Player.None, PieceType.None);
        board.MakeMove(59, Player.None, PieceType.None);
        board.MakeMove(58, Player.None, PieceType.None);
        board.MakeMove(57, Player.None, PieceType.None);
        board.MakeMove(56, Player.None, PieceType.None);
        board.MakeMove(55, Player.None, PieceType.None);
        board.MakeMove(54, Player.None, PieceType.None);
        board.MakeMove(53, Player.None, PieceType.None);
        board.MakeMove(52, Player.None, PieceType.None);
        board.MakeMove(51, Player.None, PieceType.None);
        board.MakeMove(50, Player.None, PieceType.None);
        board.MakeMove(49, Player.None, PieceType.None);
        board.MakeMove(48, Player.None, PieceType.None);
        board.MakeMove(4, Player.O, PieceType.King);
        board.MakeMove(12, Player.O, PieceType.Rook);

        Assert.Equal(GameResult.XWins, _rules.CheckResult(board, Player.O));
    }

    [Fact]
    public void CheckResult_DetectsStalemate()
    {
        var board = CreateBoard();
        board.MakeMove(0, Player.X, PieceType.King);
        board.MakeMove(9, Player.X, PieceType.Queen);
        board.MakeMove(63, Player.O, PieceType.King);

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
}
