using System;
using System.Diagnostics;
using System.Linq;

namespace BoardGames.Tests.Core;

/// <summary>Camelot to the World Camelot Federation's rules: the board, plain moves, canters, jumps, knight's charges and the castles.</summary>
public class CamelotTests
{
    private readonly CamelotRules _rules = new(new Random(1));

    private static int Sq(string name) => CamelotRules.Parse(name);

    private static Board Empty() => new(new BoardConfiguration(CamelotRules.Size, CamelotRules.Size));

    private Board NewGame()
    {
        var board = Empty();
        _rules.InitializeBoard(board);
        return board;
    }

    private static void Man(Board board, string square, Player p) => board.MakeMove(Sq(square), p, PieceType.Pawn);
    private static void Knight(Board board, string square, Player p) => board.MakeMove(Sq(square), p, PieceType.Knight);

    private int[] To(Board board, string from, Player p) => _rules.GetValidDestinations(board, Sq(from), p).Order().ToArray();
    private static int[] Squares(params string[] names) => names.Select(Sq).Order().ToArray();
    private void Move(Board board, string from, string to, Player p) => _rules.ExecuteMove(board, Sq(from), Sq(to), p);

    [Fact]
    public void TheBoard_Has160Squares_WithACastleAtEachEnd()
    {
        Assert.Equal(160, CamelotRules.AllSquares.Count);
        Assert.True(CamelotRules.IsSquare(Sq("F1")) && CamelotRules.IsSquare(Sq("G16")));
        Assert.False(CamelotRules.IsSquare(Sq("E1")));
        Assert.False(CamelotRules.IsSquare(Sq("B2")));
        Assert.False(CamelotRules.IsSquare(Sq("A3")));
        Assert.True(CamelotRules.IsSquare(Sq("A4")) && CamelotRules.IsSquare(Sq("L13")));
        Assert.False(CamelotRules.IsSquare(Sq("L14")));
        Assert.Equal(Squares("F1", "G1"), CamelotRules.CastleOf(Player.X).Order().ToArray());
    }

    [Fact]
    public void TheStart_FourKnightsAndTenMenEach_WhiteMovesFirst()
    {
        var board = NewGame();
        int Count(Player p, PieceType t) => CamelotRules.AllSquares.Count(i => board[i] == p && board.GetPiece(i) == t);
        Assert.Equal((4, 10, 4, 10), (Count(Player.X, PieceType.Knight), Count(Player.X, PieceType.Pawn), Count(Player.O, PieceType.Knight), Count(Player.O, PieceType.Pawn)));
        Assert.Equal(PieceType.Knight, board.GetPiece(Sq("C6")));
        Assert.Equal(PieceType.Knight, board.GetPiece(Sq("I10")));
        Assert.Equal(Player.X, board[Sq("F7")]);
        Assert.NotEmpty(_rules.GetAvailableMoves(board, Player.X));
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board, Player.X));
    }

    [Fact]
    public void APlainMove_GoesOneSquareAnyWay()
    {
        var board = Empty();
        Man(board, "F8", Player.X);
        Man(board, "A13", Player.O);
        Assert.Equal(Squares("E7", "E8", "E9", "F7", "F9", "G7", "G8", "G9"), To(board, "F8", Player.X));
    }

    [Fact]
    public void ACanter_LeapsOverYourOwnPieces_AsFarAsYouLike_InOneMove()
    {
        // F6 can leap F7 to F8, then turn and leap G8 to H8.
        var board = Empty();
        Man(board, "F6", Player.X);
        Man(board, "F7", Player.X);
        Man(board, "G8", Player.X);
        Man(board, "A13", Player.O);
        var to = To(board, "F6", Player.X);
        Assert.Contains(Sq("F8"), to);
        Assert.Contains(Sq("H8"), to);
        Move(board, "F6", "H8", Player.X);
        Assert.Equal(Player.X, board[Sq("H8")]);
        Assert.Equal(Player.None, board[Sq("F6")]);
        Assert.Equal(-1, CamelotRules.Capturing(board)); // cantering ends the move
        Assert.Equal(Player.X, board[Sq("F7")]); // pieces cantered over stay
    }

    [Fact]
    public void YouCantPlainMoveOrCanterIntoYourOwnCastle()
    {
        var board = Empty();
        Man(board, "F2", Player.X);
        Man(board, "F3", Player.X);
        Man(board, "A13", Player.O);
        Assert.DoesNotContain(Sq("F1"), To(board, "F2", Player.X));
        Assert.DoesNotContain(Sq("G1"), To(board, "F2", Player.X));
        Assert.DoesNotContain(Sq("F1"), To(board, "F3", Player.X)); // cantering over F2 into F1
    }

    [Fact]
    public void Capturing_IsCompulsory_AndAJumperKeepsJumping()
    {
        var board = Empty();
        Man(board, "D6", Player.X);
        Man(board, "E7", Player.O);
        Man(board, "G9", Player.O);
        Man(board, "A4", Player.X);
        Man(board, "L13", Player.O);
        // Only the capture is allowed: A4 can't move, and D6 can only jump.
        Assert.Equal([Sq("D6")], _rules.GetAvailableMoves(board, Player.X));
        Assert.Equal(Squares("F8"), To(board, "D6", Player.X));

        Move(board, "D6", "F8", Player.X);
        Assert.Equal(Player.None, board[Sq("E7")]);
        Assert.Equal(Sq("F8"), CamelotRules.Capturing(board));
        Assert.Empty(_rules.GetAvailableMoves(board, Player.O)); // still White's move
        Move(board, "F8", "H10", Player.X);
        Assert.Equal(Player.None, board[Sq("G9")]);
        Assert.Equal(-1, CamelotRules.Capturing(board));
    }

    [Fact]
    public void AKnightsCharge_CantersThenJumps_ButAManCant()
    {
        // E6 cantering over E7 lands on E8, next to the enemy on E9 with E10 empty beyond.
        var board = Empty();
        Knight(board, "E6", Player.X);
        Man(board, "E7", Player.X);
        Man(board, "E9", Player.O);
        Man(board, "A13", Player.O);
        Assert.Contains(Sq("E8"), To(board, "E6", Player.X));
        Move(board, "E6", "E8", Player.X);
        Assert.Equal(Sq("E8"), CamelotRules.Capturing(board)); // the charge must go on to jump
        Assert.Equal(Squares("E10"), To(board, "E8", Player.X));
        Move(board, "E8", "E10", Player.X);
        Assert.Equal(Player.None, board[Sq("E9")]);

        // A man cantering to the same square just stops there.
        var men = Empty();
        Man(men, "E6", Player.X);
        Man(men, "E7", Player.X);
        Man(men, "E9", Player.O);
        Man(men, "A13", Player.O);
        Move(men, "E6", "E8", Player.X);
        Assert.Equal(-1, CamelotRules.Capturing(men));
    }

    [Fact]
    public void WhenYouMustCapture_AKnightMayChargeInstead()
    {
        // D6 must take E7; the knight on H6 may instead canter over H7 to H8 and jump I9.
        var board = Empty();
        Man(board, "D6", Player.X);
        Man(board, "E7", Player.O);
        Knight(board, "H6", Player.X);
        Man(board, "H7", Player.X);
        Man(board, "I9", Player.O);
        var froms = _rules.GetAvailableMoves(board, Player.X).Order().ToArray();
        Assert.Equal(Squares("D6", "H6"), froms);
        Assert.Equal(Squares("H8"), To(board, "H6", Player.X)); // only canters that lead to a jump
        Assert.Empty(To(board, "H7", Player.X)); // no plain moves while a capture is owed
    }

    [Fact]
    public void JumpingIntoYourOwnCastle_MeansLeavingItNextMove()
    {
        // White's man on F3 jumps Black's on F2 into its own castle at F1.
        var board = Empty();
        Man(board, "F3", Player.X);
        Man(board, "F2", Player.O);
        Man(board, "A8", Player.X);
        Man(board, "L8", Player.O);
        Man(board, "L12", Player.O);
        Move(board, "F3", "F1", Player.X);
        Assert.Equal(Sq("F1"), CamelotRules.MustLeave(board, Player.X));

        Move(board, "L8", "L9", Player.O);
        Assert.Equal([Sq("F1")], _rules.GetAvailableMoves(board, Player.X)); // only the castle piece may move
        Assert.All(To(board, "F1", Player.X), t => Assert.False(CamelotRules.InCastleOf(t, Player.X)));
        Move(board, "F1", "F2", Player.X);
        Assert.Equal(-1, CamelotRules.MustLeave(board, Player.X));
    }

    [Fact]
    public void APieceInTheEnemyCastle_StaysThere_WithTwoCastleMovesAGame()
    {
        var board = Empty();
        Man(board, "F16", Player.X);
        Man(board, "A8", Player.X);
        Man(board, "L8", Player.O);
        Man(board, "L12", Player.O);
        Assert.Equal(Squares("G16"), To(board, "F16", Player.X));
        Move(board, "F16", "G16", Player.X);
        Move(board, "L8", "L9", Player.O);
        Move(board, "G16", "F16", Player.X);
        Move(board, "L9", "L8", Player.O);
        Assert.Empty(To(board, "F16", Player.X)); // both castle moves used
    }

    [Fact]
    public void TwoPiecesInTheEnemyCastle_Win()
    {
        var board = Empty();
        Man(board, "F16", Player.X);
        Man(board, "G15", Player.X);
        Man(board, "A8", Player.X);
        Man(board, "L8", Player.O);
        Man(board, "L12", Player.O);
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board, Player.O));
        Move(board, "G15", "G16", Player.X);
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board, Player.O));
    }

    [Fact]
    public void TakingEverything_WinsWithTwoLeft_ButOnePieceEachIsADraw()
    {
        var board = Empty();
        Man(board, "D6", Player.X);
        Man(board, "A4", Player.X);
        Man(board, "E7", Player.O);
        Move(board, "D6", "F8", Player.X);
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board, Player.O));

        var thin = Empty();
        Man(thin, "D6", Player.X);
        Man(thin, "E7", Player.O);
        Man(thin, "L12", Player.O);
        Move(thin, "D6", "F8", Player.X);
        Assert.Equal(GameResult.Draw, _rules.CheckResult(thin, Player.O));
    }

    [Fact]
    public void Notation_IsTheFederations()
    {
        var board = NewGame();
        var before = board.Clone();
        Move(board, "E6", "G8", Player.X); // cantering over F7
        Assert.Equal("E6-G8", _rules.Describe(before, board, Sq("E6"), Sq("G8"), Player.X));
    }

    [Fact]
    public void AScreenReader_NamesSquaresAndPieces()
    {
        var board = NewGame();
        string Read(int cell) => CellDescription.Describe(GameType.Camelot, cell, CamelotRules.Size, board[cell], board.GetPiece(cell), board.GetCount(cell));
        Assert.Equal("C6, White knight", Read(Sq("C6")));
        Assert.Equal("F11, Black man", Read(Sq("F11")));
        Assert.Equal("F1, White's castle, empty", Read(Sq("F1")));
        Assert.Equal("Not a square", Read(Sq("A1")));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_PlaysLegalMoves_Quickly(Difficulty difficulty)
    {
        var slowest = TimeSpan.Zero;
        Timing.Within(TimeSpan.FromSeconds(8), () =>
        {
            var board = NewGame();
            var p = Player.X;
            slowest = TimeSpan.Zero;
            for (int ply = 0; ply < 60 && _rules.CheckResult(board, p) == GameResult.InProgress; ply++)
            {
                var watch = Stopwatch.StartNew();
                var move = _rules.ChooseAiMove(board, p, difficulty);
                slowest = watch.Elapsed > slowest ? watch.Elapsed : slowest;
                Assert.NotNull(move);
                int from = move!.Value / 10000 - 1, to = move.Value % 10000;
                Assert.Contains(to, _rules.GetValidDestinations(board, from, p));
                _rules.ExecuteMove(board, from, to, p);
                if (CamelotRules.Capturing(board) < 0) p = p == Player.X ? Player.O : Player.X;
            }
            return slowest;
        });
        Assert.True(slowest < TimeSpan.FromSeconds(8), $"slowest move {slowest.TotalSeconds:0.0}s");
    }

    [Fact]
    public void AKnight_MayCanterPastAPieceItCanJump_OnlyToCaptureElsewhere()
    {
        // From D5 it leaps E5 to F5, beside the enemy on F6 (F7 is empty behind it), and could leap G5 on to H5.
        Board Set(PieceType piece)
        {
            var b = new Board(new BoardConfiguration(CamelotRules.Size, CamelotRules.Size));
            b.MakeMove(Sq("D5"), Player.X, piece);
            foreach (var own in new[] { "E5", "G5", "E7", "G7" }) b.MakeMove(Sq(own), Player.X, PieceType.Pawn); // none of them can jump F6
            b.MakeMove(Sq("F6"), Player.O, PieceType.Pawn);
            return b;
        }
        var man = _rules.GetValidDestinations(Set(PieceType.Pawn), Sq("D5"), Player.X);
        Assert.Contains(Sq("F5"), man);
        Assert.Contains(Sq("H5"), man);

        var board = Set(PieceType.Knight);
        var knight = _rules.GetValidDestinations(board, Sq("D5"), Player.X);
        Assert.Contains(Sq("F5"), knight);          // and then it must jump
        Assert.DoesNotContain(Sq("H5"), knight);    // cantering past F6 to a quiet square

        // With a piece to take from H5 as well, it may go on there.
        board.MakeMove(Sq("H6"), Player.O, PieceType.Pawn);
        board.MakeMove(Sq("I7"), Player.X, PieceType.Pawn);
        board.MakeMove(Sq("I5"), Player.X, PieceType.Pawn);
        Assert.Contains(Sq("H5"), _rules.GetValidDestinations(board, Sq("D5"), Player.X));
    }
}
