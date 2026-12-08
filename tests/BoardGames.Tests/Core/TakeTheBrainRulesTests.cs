using System.Linq;

namespace BoardGames.Tests.Core;

/// <summary>
/// Take the Brain follows the printed board (REFERENCE/TakeTheBrain): 8 squares by 7 with a player down
/// each side, turned a quarter turn here so X starts at the bottom and O at the top.
/// </summary>
public class TakeTheBrainRulesTests
{
    private static int At(int row, int col) => row * 8 + col;

    private static (TakeTheBrainRules Rules, Board Board) NewGame()
    {
        var rules = new TakeTheBrainRules();
        var board = new Board(new BoardConfiguration(8, 3));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    [Fact]
    public void Setup_MatchesTheCirclesOnThePrintedBoard()
    {
        var (_, board) = NewGame();
        foreach (var (side, back, front) in new[] { (Player.X, 7, 6), (Player.O, 0, 1) })
        {
            Assert.Equal(PieceType.Brain, board.GetPiece(At(back, 3)));
            foreach (var c in new[] { 1, 2, 4, 5 }) Assert.Equal(PieceType.Numskull, board.GetPiece(At(back, c)));
            Assert.Equal(Player.None, board[At(back, 0)]);
            Assert.Equal(Player.None, board[At(back, 6)]);
            for (int c = 0; c < 7; c++) Assert.Equal((side, PieceType.Ninny), (board[At(front, c)], board.GetPiece(At(front, c))));
            // One Brain, four Numskulls and seven Ninnies each.
            Assert.Equal(12, board.Cells.Count(p => p == side));
        }
        // Column h of the grid isn't part of the board.
        for (int r = 0; r < 8; r++) Assert.Equal(Player.None, board[At(r, 7)]);
    }

    [Fact]
    public void Pointers_AreThePrintedOnes_TurnedAQuarterTurn()
    {
        var rules = new TakeTheBrainRules();
        Assert.Equal(1, rules.GetPointers(At(7, 0)));    // printed top-left hand points right → up here
        Assert.Equal(4, rules.GetPointers(At(3, 1)));    // printed hand pointing down → right here
        Assert.Equal(64, rules.GetPointers(At(4, 5)));   // printed hand pointing up → left here
        Assert.Equal(255, rules.GetPointers(At(4, 3)));  // the two all-way squares in the middle
        Assert.Equal(255, rules.GetPointers(At(3, 3)));
        Assert.Equal(64 | 1 | 4, rules.GetPointers(At(7, 3)));  // X's Brain: left, up and right (printed: up, right, down)
    }

    [Fact]
    public void Pointers_LookTheSameFromBothSides_AndEverySquareHasSome()
    {
        var rules = new TakeTheBrainRules();
        static int HalfTurn(int m) => ((m << 4) | (m >> 4)) & 0xFF;
        for (int r = 0; r < 8; r++)
            for (int c = 0; c < 7; c++)
            {
                Assert.NotEqual(0, rules.GetPointers(At(r, c)));
                Assert.Equal(HalfTurn(rules.GetPointers(At(r, c))), rules.GetPointers(At(7 - r, 6 - c)));
            }
        for (int r = 0; r < 8; r++) Assert.Equal(0, rules.GetPointers(At(r, 7)));
    }

    [Fact]
    public void Moves_FollowOnlyTheStartingSquaresPointers()
    {
        var (rules, board) = NewGame();
        // X's left-hand Ninny (printed: left and right pointers) can only go up or back down.
        Assert.Equal([At(5, 0), At(7, 0)], rules.GetValidDestinations(board, At(6, 0), Player.X).OrderBy(i => i).ToArray());
        // The Brain moves like a Ninny; at the start its own pieces block every pointer on its square.
        Assert.Empty(rules.GetValidDestinations(board, At(7, 3), Player.X));
    }

    [Fact]
    public void Numskulls_SlideInAStraightLine_UntilBlocked()
    {
        var rules = new TakeTheBrainRules();
        var board = new Board(new BoardConfiguration(8, 3));
        board.MakeMove(At(4, 3), Player.X, PieceType.Numskull); // all-way square
        board.MakeMove(At(1, 3), Player.O, PieceType.Ninny);
        var dests = rules.GetValidDestinations(board, At(4, 3), Player.X);
        Assert.Contains(At(1, 3), dests);          // capture at the end of the slide
        Assert.DoesNotContain(At(0, 3), dests);    // but not past it
        Assert.Contains(At(4, 6), dests);
        Assert.DoesNotContain(At(4, 7), dests);    // column h is off the board
        Assert.Contains(At(7, 0), dests);          // diagonal all the way to the corner
    }

    [Fact]
    public void Ninny_BecomesANumskull_OnAnEnemyNumskullStart_OnlyOnceOneWasCaptured()
    {
        var rules = new TakeTheBrainRules();
        Board Setup(int numskulls)
        {
            var b = new Board(new BoardConfiguration(8, 3));
            b.MakeMove(At(7, 3), Player.X, PieceType.Brain);
            b.MakeMove(At(0, 3), Player.O, PieceType.Brain);
            foreach (var c in new[] { 1, 2, 4, 5 }.Take(numskulls)) b.MakeMove(At(7, c), Player.X, PieceType.Numskull);
            b.MakeMove(At(1, 1), Player.X, PieceType.Ninny);
            return b;
        }

        var full = Setup(4);
        rules.ExecuteMove(full, At(1, 1), At(0, 1), Player.X);
        Assert.Equal(PieceType.Ninny, full.GetPiece(At(0, 1)));   // no captured Numskull to swap in

        var short1 = Setup(3);
        rules.ExecuteMove(short1, At(1, 1), At(0, 1), Player.X);
        Assert.Equal(PieceType.Numskull, short1.GetPiece(At(0, 1)));
    }
}
