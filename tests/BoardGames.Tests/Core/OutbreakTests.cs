using System;
using System.Diagnostics;
using System.Linq;

namespace BoardGames.Tests.Core;

/// <summary>Outbreak (the Infection / Ataxx game): growing, jumping, infecting, passing and the end.</summary>
public class OutbreakTests
{
    private readonly OutbreakRules _rules = new(new Random(1));

    private static int Sq(string name) => OutbreakRules.Parse(name);

    private static Board Empty() => new(new BoardConfiguration(OutbreakRules.Size, OutbreakRules.Size));

    private Board NewGame()
    {
        var board = Empty();
        _rules.InitializeBoard(board);
        return board;
    }

    private static void Put(Board board, string square, Player p) => board.MakeMove(Sq(square), p, PieceType.Mark);
    private void Move(Board board, string from, string to, Player p) => _rules.ExecuteMove(board, Sq(from), Sq(to), p);

    [Fact]
    public void TheDish_Is7By7_WithTwoPiecesEachInTheCorners()
    {
        Assert.Equal(49, OutbreakRules.AllSquares.Count);
        var board = NewGame();
        Assert.Equal(Player.X, board[Sq("a7")]);
        Assert.Equal(Player.X, board[Sq("g1")]);
        Assert.Equal(Player.O, board[Sq("g7")]);
        Assert.Equal(Player.O, board[Sq("a1")]);
        Assert.Equal(2, OutbreakRules.Count(board, Player.X));
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board, Player.X));
    }

    [Fact]
    public void APiece_ReachesEverySquareOneOrTwoAway()
    {
        var board = NewGame();
        // From the corner a7: 3 squares one away, 5 two away.
        Assert.Equal(8, _rules.GetValidDestinations(board, Sq("a7"), Player.X).Count);
        Put(board, "d4", Player.X);
        Assert.Equal(24, _rules.GetValidDestinations(board, Sq("d4"), Player.X).Count);
    }

    [Fact]
    public void Growing_LeavesTheOldPiece_AndJumping_MovesIt()
    {
        var board = NewGame();
        Move(board, "a7", "b6", Player.X);
        Assert.Equal(Player.X, board[Sq("a7")]);
        Assert.Equal(Player.X, board[Sq("b6")]);
        Assert.Equal(3, OutbreakRules.Count(board, Player.X));

        Move(board, "g7", "e5", Player.O);
        Assert.Equal(Player.None, board[Sq("g7")]);
        Assert.Equal(Player.O, board[Sq("e5")]);
        Assert.Equal(2, OutbreakRules.Count(board, Player.O));
    }

    [Fact]
    public void Landing_InfectsEveryEnemyNextToIt()
    {
        var board = Empty();
        Put(board, "a1", Player.X);
        Put(board, "c3", Player.O);
        Put(board, "d4", Player.O);
        Put(board, "b4", Player.O);
        Put(board, "e5", Player.O); // not next to b2 or c5: stays Purple
        Move(board, "a1", "b2", Player.X);
        Assert.Equal(Player.X, board[Sq("c3")]);
        Assert.Equal(Player.O, board[Sq("d4")]);
        Assert.Equal(Player.O, board[Sq("b4")]);

        Move(board, "c3", "c5", Player.X); // a jump: next to d4 and b4
        Assert.Equal(Player.X, board[Sq("d4")]);
        Assert.Equal(Player.X, board[Sq("b4")]);
        Assert.Equal(Player.None, board[Sq("c3")]);
        Assert.Equal(Player.O, board[Sq("e5")]);
    }

    [Fact]
    public void YouCantMoveFarOrOntoAPiece()
    {
        var board = NewGame();
        Assert.DoesNotContain(Sq("d4"), _rules.GetValidDestinations(board, Sq("a7"), Player.X));
        Put(board, "b7", Player.O);
        Assert.DoesNotContain(Sq("b7"), _rules.GetValidDestinations(board, Sq("a7"), Player.X));
        Assert.Empty(_rules.GetValidDestinations(board, Sq("g7"), Player.X)); // not yours
    }

    [Fact]
    public void WipingOutTheEnemy_Wins()
    {
        var board = Empty();
        Put(board, "a1", Player.X);
        Put(board, "c3", Player.O);
        Move(board, "a1", "b2", Player.X);
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board, Player.O));
    }

    [Fact]
    public void AFullDish_IsDecidedOnPieces()
    {
        var board = Empty();
        foreach (var (s, k) in OutbreakRules.AllSquares.Select((s, k) => (s, k)))
            board.MakeMove(s, k < 25 ? Player.O : Player.X, PieceType.Mark);
        Assert.Equal(GameResult.OWins, _rules.CheckResult(board, Player.X));
    }

    [Fact]
    public void ASideThatCantMove_Passes_AndTheGameGoesOn()
    {
        // Purple's lone piece on a1 is boxed in by Green's wall two deep; Green can still move.
        var board = Empty();
        foreach (var s in new[] { "a2", "b2", "b1", "a3", "b3", "c3", "c2", "c1" }) Put(board, s, Player.X);
        Put(board, "a1", Player.O);
        Assert.False(OutbreakRules.CanMove(board, Player.O));
        Assert.True(OutbreakRules.CanMove(board, Player.X));
        Assert.Empty(_rules.GetAvailableMoves(board, Player.O));
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board, Player.O));
    }

    [Fact]
    public void FiftyMovesWithoutGrowing_EndsTheGame()
    {
        var board = NewGame();
        board.SetCount(OutbreakRules.QuietCell, OutbreakRules.QuietLimit - 1);
        Move(board, "a7", "c7", Player.X); // a jump
        Assert.Equal(GameResult.Draw, _rules.CheckResult(board, Player.O)); // 2 each
        var grown = NewGame();
        grown.SetCount(OutbreakRules.QuietCell, OutbreakRules.QuietLimit - 1);
        Move(grown, "a7", "b7", Player.X); // a grow resets the count
        Assert.Equal(0, grown.GetCount(OutbreakRules.QuietCell));
    }

    [Fact]
    public void Notation_GrowIsTheSquare_JumpIsBoth()
    {
        var board = NewGame();
        Assert.Equal("b6", _rules.Describe(board, board, Sq("a7"), Sq("b6"), Player.X));
        Assert.Equal("a7-c5", _rules.Describe(board, board, Sq("a7"), Sq("c5"), Player.X));
    }

    [Fact]
    public void AScreenReader_NamesSquaresAndColours()
    {
        var board = NewGame();
        string Read(int cell) => CellDescription.Describe(GameType.Outbreak, cell, OutbreakRules.Size, board[cell], board.GetPiece(cell), board.GetCount(cell));
        Assert.Equal("a7, Green", Read(Sq("a7")));
        Assert.Equal("a1, Purple", Read(Sq("a1")));
        Assert.Equal("d4, empty", Read(Sq("d4")));
        Assert.Equal("Not a square", Read(0));
    }

    [Fact]
    public void TheComputer_TakesTheBiggestInfection()
    {
        var board = Empty();
        Put(board, "b2", Player.X);
        Put(board, "g7", Player.X);
        foreach (var s in new[] { "d5", "e5", "d3", "e3" }) Put(board, s, Player.O);
        Put(board, "f7", Player.O);
        int move = _rules.ChooseAiMove(board, Player.X, Difficulty.Medium)!.Value;
        _rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.X);
        Assert.True(OutbreakRules.Count(board, Player.O) <= 1, "should land on d4 or e4, infecting four");
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_PlaysWholeGames_Legally_AndQuickly(Difficulty difficulty)
    {
        var slowest = TimeSpan.Zero;
        Timing.Within(TimeSpan.FromSeconds(5), () =>
        {
            var board = NewGame();
            var p = Player.X;
            slowest = TimeSpan.Zero;
            for (int ply = 0; ply < 300 && _rules.CheckResult(board, p) == GameResult.InProgress; ply++)
            {
                if (!OutbreakRules.CanMove(board, p)) { p = p == Player.X ? Player.O : Player.X; continue; }
                var watch = Stopwatch.StartNew();
                int move = _rules.ChooseAiMove(board, p, difficulty)!.Value;
                slowest = watch.Elapsed > slowest ? watch.Elapsed : slowest;
                int from = move / 10000 - 1, to = move % 10000;
                Assert.Contains(to, _rules.GetValidDestinations(board, from, p));
                _rules.ExecuteMove(board, from, to, p);
                p = p == Player.X ? Player.O : Player.X;
            }
            Assert.NotEqual(GameResult.InProgress, _rules.CheckResult(board, p));
            return slowest;
        });
        Assert.True(slowest < TimeSpan.FromSeconds(5), $"slowest move {slowest.TotalSeconds:0.0}s");
    }
}
