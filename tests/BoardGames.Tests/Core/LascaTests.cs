using System;
using System.Linq;

namespace BoardGames.Tests.Core;

/// <summary>Lasca: stepping, capturing into columns, freeing prisoners, promotion, and the end of the game.</summary>
public class LascaTests
{
    private readonly LascaRules _rules = new(new Random(1));

    /// <summary>The square named as Lasca.org names it, e.g. "c3".</summary>
    private static int Sq(string name) => (LascaRules.Size - (name[1] - '0')) * LascaRules.Size + (name[0] - 'a');

    private static Board Empty() => new(new BoardConfiguration(LascaRules.Size, LascaRules.Size));

    private Board NewGame()
    {
        var board = Empty();
        _rules.InitializeBoard(board);
        return board;
    }

    private static void Put(Board board, string square, Player top, int own = 1, int prisoners = 0, int ownOfficers = 0, int prisonerOfficers = 0) =>
        LascaRules.Set(board, Sq(square), new LascaColumn(top, own, prisoners, ownOfficers, prisonerOfficers));

    private static LascaColumn At(Board board, string square) => LascaRules.ColumnAt(board, Sq(square)) ?? throw new InvalidOperationException($"{square} is empty");

    private void Move(Board board, string from, string to, Player p) => _rules.ExecuteMove(board, Sq(from), Sq(to), p);

    [Fact]
    public void TheStart_ElevenSoldiersEach_OnTheLightSquaresOfTheirFirstThreeRows()
    {
        var board = NewGame();
        int x = 0, o = 0;
        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == Player.None) continue;
            Assert.True(LascaRules.IsSquare(i), $"cell {i} is a dark square");
            Assert.Equal(PieceType.Pawn, board.GetPiece(i));
            if (board[i] == Player.X) x++; else o++;
        }
        Assert.Equal((11, 11), (x, o));
        Assert.Equal(Player.X, board[Sq("a1")]);
        Assert.Equal(Player.X, board[Sq("g3")]);
        Assert.Equal(Player.O, board[Sq("a7")]);
        Assert.Equal(Player.O, board[Sq("g5")]);
        Assert.Equal(Player.None, board[Sq("a3") - LascaRules.Size + 1]); // b4: the middle row starts empty

        // White's opening moves: the four soldiers on the third row, each one diagonal step forwards.
        var moves = LascaRules.LegalSteps(board, Player.X);
        Assert.Equal(6, moves.Count);
        Assert.All(moves, m => Assert.Equal(3, LascaRules.Size - m.From / LascaRules.Size));
    }

    [Fact]
    public void ASoldierStepsForwardsOnly_AnOfficerBothWays()
    {
        var board = Empty();
        Put(board, "d4", Player.X);
        Put(board, "a7", Player.O);
        Assert.Equal([Sq("c5"), Sq("e5")], _rules.GetValidDestinations(board, Sq("d4"), Player.X).Order());

        Put(board, "d4", Player.X, ownOfficers: 1);
        Assert.Equal(PieceType.King, board.GetPiece(Sq("d4")));
        Assert.Equal(4, _rules.GetValidDestinations(board, Sq("d4"), Player.X).Count);
    }

    [Fact]
    public void ACapture_PutsTheTakenSoldierUnderTheJumper_AsAPrisoner()
    {
        var board = Empty();
        Put(board, "a1", Player.X);
        Put(board, "b2", Player.O);
        Put(board, "g7", Player.O);
        Move(board, "a1", "c3", Player.X);

        Assert.Equal(Player.None, board[Sq("b2")]);
        var column = At(board, "c3");
        Assert.Equal((Player.X, 1, 1), (column.Top, column.Own, column.Prisoners));
    }

    [Fact]
    public void JumpingAColumn_TakesOnlyItsCommander_AndFreesThePrisonersUnderIt()
    {
        // As Lasca.org's example: a white soldier commanding a black prisoner on c3, jumped by a black soldier on b4.
        var board = Empty();
        Put(board, "c3", Player.X, own: 1, prisoners: 1);
        Put(board, "b4", Player.O);
        Put(board, "g1", Player.X);
        Move(board, "b4", "d2", Player.O);

        var freed = At(board, "c3");
        Assert.Equal((Player.O, 1, 0), (freed.Top, freed.Own, freed.Prisoners)); // the black prisoner is free, and Black's again
        var jumper = At(board, "d2");
        Assert.Equal((Player.O, 1, 1), (jumper.Top, jumper.Own, jumper.Prisoners));
    }

    [Fact]
    public void CapturingIsCompulsory_ButYouChooseWhich()
    {
        var board = Empty();
        Put(board, "c3", Player.X);
        Put(board, "e3", Player.X);
        Put(board, "d4", Player.O);
        Put(board, "a7", Player.O);
        var moves = LascaRules.LegalSteps(board, Player.X);
        Assert.Equal(2, moves.Count);
        Assert.All(moves, m => Assert.Equal(Sq("d4"), m.Jumped));
    }

    [Fact]
    public void AMultipleCapture_GoesOnInTheSameTurn_AndKeepsTheTurn()
    {
        var board = Empty();
        Put(board, "a1", Player.X);
        Put(board, "b2", Player.O);
        Put(board, "d4", Player.O);
        Put(board, "g7", Player.O);

        Move(board, "a1", "c3", Player.X);
        Assert.Equal(Sq("c3"), LascaRules.Capturing(board));
        Assert.Empty(_rules.GetAvailableMoves(board, Player.O));
        Assert.Equal([Sq("c3")], _rules.GetAvailableMoves(board, Player.X));
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board, Player.O));

        Move(board, "c3", "e5", Player.X);
        Assert.Equal(-1, LascaRules.Capturing(board));
        Assert.Equal((1, 2), (At(board, "e5").Own, At(board, "e5").Prisoners));
    }

    [Fact]
    public void AColumnCantBeJumpedTwiceInOneMove()
    {
        // A white officer on b2 jumps a three-high black column on c3 to d4; jumping back over it to b2 isn't allowed.
        var board = Empty();
        Put(board, "b2", Player.X, ownOfficers: 1);
        Put(board, "c3", Player.O, own: 3);
        Put(board, "g7", Player.O);
        Move(board, "b2", "d4", Player.X);

        Assert.Equal(-1, LascaRules.Capturing(board)); // nothing else to jump, so the move is over
        Assert.Equal((Player.O, 2), (At(board, "c3").Top, At(board, "c3").Own));
    }

    [Fact]
    public void ASoldierThatReachesTheFarRow_IsPromoted_AndACapturedOfficerKeepsItsRank()
    {
        var board = Empty();
        Put(board, "d6", Player.X);
        Put(board, "a1", Player.O, ownOfficers: 1);
        Move(board, "d6", "c7", Player.X);
        Assert.Equal(PieceType.King, board.GetPiece(Sq("c7")));
        Assert.Contains("promoted", _rules.Describe(Before(board, "c7", "d6"), board, Sq("d6"), Sq("c7"), Player.X));

        // A black officer jumped by a white soldier keeps its rank under the column, and gets it back when freed.
        var b2 = Empty();
        Put(b2, "c3", Player.X);
        Put(b2, "d4", Player.O, ownOfficers: 1);
        Put(b2, "g7", Player.O);
        Move(b2, "c3", "e5", Player.X);
        var column = At(b2, "e5");
        Assert.Equal((1, 1, 1), (column.Own, column.Prisoners, column.PrisonerOfficers));
        var freed = column.WithoutTop()!.Value;
        Assert.True(freed.CommanderIsOfficer);
        Assert.Equal(Player.O, freed.Top);
    }

    /// <summary>The board as it was before a quiet step from <paramref name="from"/> to <paramref name="to"/> (for notation).</summary>
    private static Board Before(Board after, string to, string from)
    {
        var board = after.Clone();
        var c = LascaRules.ColumnAt(board, Sq(to))!.Value;
        LascaRules.Set(board, Sq(to), null);
        LascaRules.Set(board, Sq(from), c with { OwnOfficers = 0 });
        return board;
    }

    [Fact]
    public void ASoldierReachingTheFarRowMidCapture_StopsThere_ThenIsPromoted()
    {
        // c5 jumps d6 to e7, on the far row. f6 is next to it, but promotion only comes at the end of the
        // move, so the soldier can't go on to jump backwards over it.
        var board = Empty();
        Put(board, "c5", Player.X);
        Put(board, "d6", Player.O);
        Put(board, "f6", Player.O);
        Move(board, "c5", "e7", Player.X);
        Assert.Equal(-1, LascaRules.Capturing(board));
        Assert.Equal(PieceType.King, board.GetPiece(Sq("e7")));
        Assert.Equal(Player.O, board[Sq("f6")]);
    }

    [Fact]
    public void YouLose_WhenYouCantMove()
    {
        var board = Empty();
        Put(board, "a1", Player.X, own: 2, prisoners: 3);
        Put(board, "g7", Player.O);
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board, Player.O));

        // Black has no columns left at all: White commands every piece.
        var gone = Empty();
        Put(gone, "c3", Player.X, own: 11, prisoners: 11);
        Assert.Equal(GameResult.XWins, _rules.CheckResult(gone, Player.O));

        // Black's only soldier is blocked in on the bottom row.
        var blocked = Empty();
        Put(blocked, "a1", Player.O);
        Put(blocked, "e5", Player.X);
        Assert.Equal(GameResult.XWins, _rules.CheckResult(blocked, Player.O));
    }

    [Fact]
    public void FiftyMovesWithoutACapture_IsADraw()
    {
        var board = Empty();
        Put(board, "a1", Player.X, ownOfficers: 1);
        Put(board, "g7", Player.O, ownOfficers: 1);
        board.SetCount(LascaRules.QuietCell, LascaRules.DrawAfter - 1);
        Move(board, "a1", "b2", Player.X);
        Assert.Equal(GameResult.Draw, _rules.CheckResult(board, Player.O));
    }

    [Fact]
    public void AColumnIsAlwaysTwoBlocks_AndEncodesBothWays()
    {
        var c = new LascaColumn(Player.O, 11, 11, 0b10000000001, 0b01010101010);
        Assert.Equal(c, LascaColumn.Decode(Player.O, c.Encode()));
        Assert.True(c.Encode() > 0);
    }

    [Fact]
    public void IllegalMoves_AreRefused()
    {
        var board = NewGame();
        Assert.Throws<ArgumentOutOfRangeException>(() => Move(board, "c3", "c4", Player.X));
        Assert.Throws<ArgumentOutOfRangeException>(() => Move(board, "c5", "b4", Player.X)); // Black's piece
        Assert.Throws<ArgumentException>(() => _rules.ExecuteMove(board, -1, Sq("b4"), Player.X));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_PlaysAWholeGameOfLegalMoves(Difficulty difficulty)
    {
        var board = NewGame();
        var p = Player.X;
        for (int ply = 0; ply < 400 && _rules.CheckResult(board, p) == GameResult.InProgress; ply++)
        {
            var move = _rules.ChooseAiMove(board, p, difficulty);
            Assert.NotNull(move);
            int from = move!.Value / 10000 - 1, to = move.Value % 10000;
            Assert.Contains(to, _rules.GetValidDestinations(board, from, p));
            _rules.ExecuteMove(board, from, to, p);
            if (LascaRules.Capturing(board) < 0) p = p == Player.X ? Player.O : Player.X;
        }
        int pieces = 0;
        for (int i = 0; i < board.CellCount; i += 2)
            if (LascaRules.ColumnAt(board, i) is { } c) pieces += c.Height;
        Assert.Equal(22, pieces); // nothing is ever removed from the board
    }

    [Fact]
    public void TheComputer_PrefersTheCaptureThatFreesItsMen()
    {
        // a3 can take a lone soldier on b4; e3 can take the commander on f4, freeing four white prisoners.
        var board = Empty();
        Put(board, "a3", Player.X);
        Put(board, "e3", Player.X);
        Put(board, "b4", Player.O);
        Put(board, "f4", Player.O, own: 1, prisoners: 4);
        Put(board, "a7", Player.O);
        var move = _rules.ChooseAiMove(board, Player.X, Difficulty.Medium)!.Value;
        Assert.Equal((Sq("e3"), Sq("g5")), (move / 10000 - 1, move % 10000));
    }

    [Fact]
    public void AScreenReader_ReadsAColumnFromTheTop()
    {
        var board = Empty();
        Put(board, "c3", Player.X, own: 2, prisoners: 2, ownOfficers: 0b01, prisonerOfficers: 0b10);
        Put(board, "e5", Player.O);
        string Read(string sq) => CellDescription.Describe(GameType.Lasca, Sq(sq), LascaRules.Size, board[Sq(sq)], board.GetPiece(Sq(sq)), board.GetCount(Sq(sq)));

        Assert.Equal("c3, White column of 4: an officer on top, 1 more White, 2 Black prisoners (1 officer)", Read("c3"));
        Assert.Equal("e5, Black soldier", Read("e5"));
        Assert.Equal("a3, empty", Read("a3"));
        Assert.Equal("Not a square", CellDescription.Describe(GameType.Lasca, 9, LascaRules.Size, Player.None, PieceType.None));
    }
}
