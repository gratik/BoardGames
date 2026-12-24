using System;
using System.Linq;
using D = BoardGames.App.Core.Services.DameoRules;

namespace BoardGames.Tests.Core;

/// <summary>Dameo: lines of men, compulsory captures that take the most, kings, and the computer.</summary>
public class DameoTests
{
    private static (D Rules, Board Board) NewGame()
    {
        var rules = new D(new Random(1));
        var board = new Board(new BoardConfiguration(D.Size, D.Size));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>A square by its name, "a1" at the bottom left.</summary>
    private static int S(string name) => D.Cell(8 - (name[1] - '0'), name[0] - 'a');

    /// <summary>White then black pieces by name; a capital K before one makes a king.</summary>
    private static (D Rules, Board Board) With(string white, string black)
    {
        var board = new Board(new BoardConfiguration(D.Size, D.Size));
        foreach (var (names, p) in new[] { (white, Player.X), (black, Player.O) })
            foreach (var s in names.Split(' ')) board.MakeMove(S(s[^2..]), p, s[0] == 'K' ? PieceType.King : PieceType.Pawn);
        return (new D(new Random(1)), board);
    }

    private static string[] To(D rules, Board board, string from, Player p = Player.X) =>
        [.. rules.GetValidDestinations(board, S(from), p).Select(D.SquareName).Order()];

    [Fact]
    public void EighteenMenEach_AndALineStepsTogether()
    {
        var (rules, board) = NewGame();
        Assert.Equal(18, board.Cells.Count(p => p == Player.X));
        Assert.Equal(18, board.Cells.Count(p => p == Player.O));
        // d1 has d2 and d3 in front, e2 and f3 to its right, c2 to its left with b3 empty beyond.
        Assert.Equal(["b3", "d4", "g4"], To(rules, board, "d1"));
        rules.ExecuteMove(board, S("d1"), S("d4"), Player.X);
        Assert.Equal(Player.None, board[S("d1")]);
        Assert.Equal(Player.X, board[S("d4")]);
        Assert.Equal(18, board.Cells.Count(p => p == Player.X));
    }

    [Fact]
    public void CapturesAreCompulsory_NeverSlantwise_AndTakeTheMost()
    {
        var (rules, board) = With("d4 h1", "d5 d7 e5 a8");
        Assert.Equal([S("d4")], rules.GetAvailableMoves(board, Player.X));
        Assert.Equal(["d6"], To(rules, board, "d4"));
        // g4 could take one; d4 must take its two.
        (rules, board) = With("d4 g4", "d5 d7 g5 a8");
        Assert.Equal([S("d4")], rules.GetAvailableMoves(board, Player.X));
    }

    [Fact]
    public void JumpedPieces_StayUntilTheChainEnds_ThenTheManIsCrowned()
    {
        var (rules, board) = With("d4 h1", "d5 d7 a8");
        rules.ExecuteMove(board, S("d4"), S("d6"), Player.X);
        Assert.Equal(1, board.GetCount(S("d5")));
        Assert.Equal(Player.O, board[S("d5")]);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board, Player.X));
        Assert.Equal([S("d6")], rules.GetAvailableMoves(board, Player.X));
        rules.ExecuteMove(board, S("d6"), S("d8"), Player.X);
        Assert.Equal(Player.None, board[S("d5")]);
        Assert.Equal(PieceType.King, board.GetPiece(S("d8")));
        Assert.Equal(1, board.Cells.Count(p => p == Player.O));
    }

    [Fact]
    public void AKingMovesLikeAQueen_AndTakesFromAfar()
    {
        var (rules, board) = With("Ka1", "c8 h4");
        Assert.Equal(21, To(rules, board, "a1").Length);
        (rules, board) = With("Ka1", "a4 h5");
        Assert.Equal(["a5", "a6", "a7", "a8"], To(rules, board, "a1")); // h5 has nothing behind it, so any landing will do
        (rules, board) = With("Ka1", "a4 g5 h2");
        Assert.Equal(["a5"], To(rules, board, "a1"));
        rules.ExecuteMove(board, S("a1"), S("a5"), Player.X);
        Assert.Equal(["h5"], To(rules, board, "a5"));
    }

    [Fact]
    public void NoPieces_OrNoMoves_Loses()
    {
        var (rules, board) = With("d4", "d5");
        rules.ExecuteMove(board, S("d4"), S("d6"), Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board, Player.O));
        (rules, board) = With("a7 b7 a6 b6", "Kh8 Kc7 Kc6 Kc8 Kc5 Kb5 Ka5 Kd7 Kd6");
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board, Player.X)); // can still step to a8 or b8
    }

    [Theory, InlineData(Difficulty.Medium), InlineData(Difficulty.Hard)]
    public void TheComputer_DoesNotStepIntoACapture(Difficulty level)
    {
        // d4-d5 and the slants to c5 and e5 lose the man to d6 or nothing; the safe men elsewhere should move.
        var (rules, board) = With("d4 a1", "d7 h8");
        int move = rules.ChooseAiMove(board, Player.X, level)!.Value;
        rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.X);
        int reply = rules.ChooseAiMove(board, Player.O, Difficulty.Medium)!.Value;
        rules.ExecuteMove(board, reply / 10000 - 1, reply % 10000, Player.O);
        Assert.Equal(2, board.Cells.Count(p => p == Player.X));
    }
}
