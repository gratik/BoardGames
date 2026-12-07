using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

public class MoveNotationTests
{
    /// <summary>Plays the moves (mover alternates X, O, …) and returns the notation of each.</summary>
    private static List<string> Play(IGameRules rules, Board board, params (int From, int To)[] moves)
    {
        var notes = new List<string>();
        var mover = Player.X;
        foreach (var (from, to) in moves)
        {
            var before = board.Clone();
            rules.ExecuteMove(board, from, to, mover);
            notes.Add(MoveNotation.Describe(rules, before, board, from, to, mover));
            mover = mover == Player.X ? Player.O : Player.X;
        }
        return notes;
    }

    /// <summary>Chess square name to cell index ("e2" → 52).</summary>
    private static int Sq(string s) => (8 - (s[1] - '0')) * 8 + (s[0] - 'a');
    private static (int, int) M(string from, string to) => (Sq(from), Sq(to));

    private static Board NewChessBoard()
    {
        var board = new Board(new BoardConfiguration(8, 8));
        new ChessRules().InitializeBoard(board);
        return board;
    }

    [Fact]
    public void Chess_ScholarsMate_UsesAlgebraicNotation()
    {
        var notes = Play(new ChessRules(), NewChessBoard(),
            M("e2", "e4"), M("e7", "e5"), M("f1", "c4"), M("b8", "c6"), M("d1", "h5"), M("g8", "f6"), M("h5", "f7"));

        Assert.Equal(["e4", "e5", "Bc4", "Nc6", "Qh5", "Nf6", "Qxf7#"], notes);
    }

    [Fact]
    public void Chess_CastlingCheckAndPawnCaptures()
    {
        var notes = Play(new ChessRules(), NewChessBoard(),
            M("e2", "e4"), M("d7", "d5"), M("e4", "d5"), M("e7", "e5"), M("d5", "e6"), M("f8", "b4"),
            M("g1", "f3"), M("g8", "f6"), M("f1", "e2"), M("b8", "c6"), M("e1", "g1"));

        Assert.Equal(["e4", "d5", "exd5", "e5", "dxe6 e.p.", "Bb4", "Nf3", "Nf6", "Be2", "Nc6", "O-O"], notes);
    }

    [Fact]
    public void Chess_PawnCheckIsSeen_AndMustBeAnswered()
    {
        // Black's king walks to e6; gxf5 attacks it with a pawn.
        var rules = new ChessRules();
        var board = NewChessBoard();
        var notes = Play(rules, board,
            M("h2", "h3"), M("f7", "f5"), M("c2", "c4"), M("b7", "b6"), M("g1", "f3"), M("e8", "f7"),
            M("a2", "a3"), M("f7", "e6"), M("b2", "b4"), M("d8", "e8"), M("g2", "g4"), M("h7", "h6"), M("g4", "f5"));

        Assert.Equal("gxf5+", notes[^1]);
        // Only king moves (or taking the pawn) answer the check: the b8 knight may not wander off.
        Assert.Empty(rules.GetValidDestinations(board, Sq("b8"), Player.O));
    }

    [Fact]
    public void Chess_DisambiguatesWhenTwoKnightsCanReachTheSquare()
    {
        // Knights on b1 and f3 can both reach d2 once the d-pawn has moved.
        var notes = Play(new ChessRules(), NewChessBoard(),
            M("d2", "d4"), M("a7", "a6"), M("g1", "f3"), M("a6", "a5"), M("b1", "d2"));

        Assert.Equal("Nbd2", notes[^1]);
    }

    [Fact]
    public void Go_UsesLettersWithoutI_AndCountsCaptures()
    {
        var rules = new GoRules();
        var board = new Board(new BoardConfiguration(GoRules.Size, GoRules.Size));
        int P(int r, int c) => r * GoRules.Size + c;
        // X surrounds O's stone at the centre (E5); the last stone captures it.
        var notes = Play(rules, board,
            (-1, P(3, 4)), (-1, P(4, 4)), (-1, P(5, 4)), (-1, P(0, 8)), (-1, P(4, 3)), (GoRules.PassFrom, 0), (-1, P(4, 5)));

        Assert.Equal(["E6", "E5", "E4", "J9", "D5", "Pass", "F5 (×1)"], notes);
    }

    [Fact]
    public void Backgammon_RollsAndPointsFromTheMoversSide()
    {
        var rules = new BackgammonRules();
        var board = new Board(new BoardConfiguration(BackgammonRules.BoardDimension, BackgammonRules.BoardDimension));
        rules.InitializeBoard(board);

        var before = board.Clone();
        rules.ExecuteMove(board, BackgammonRules.RollFrom + 31, BackgammonRules.DiceCell, Player.X);
        Assert.Equal("Rolled 3-1", MoveNotation.Describe(rules, before, board, BackgammonRules.RollFrom + 31, BackgammonRules.DiceCell, Player.X));

        // X's 8-point is cell 7; moving 3 lands on its 5-point (cell 4).
        before = board.Clone();
        rules.ExecuteMove(board, 7, 4, Player.X);
        Assert.Equal("8/5", MoveNotation.Describe(rules, before, board, 7, 4, Player.X));
    }

    [Fact]
    public void Battleship_ShowsFleetAndShots()
    {
        var rules = new BattleshipRules();
        var board = new Board(new BoardConfiguration(BattleshipRules.Dimension, BattleshipRules.Dimension, 2));
        var notes = Play(rules, board, (BattleshipRules.RandomFleetBase + 1, 0), (BattleshipRules.RandomFleetBase + 2, 100));
        Assert.Equal(["Random fleet", "Random fleet"], notes);

        // X fires at O's grid (layer 1): B7 is row 1, column 6.
        int target = 100 + 1 * 10 + 6;
        var before = board.Clone();
        bool ship = board[target] == Player.O;
        rules.ExecuteMove(board, -1, target, Player.X);
        Assert.Equal($"Fired at B7 — {(ship ? "hit" : "miss")}", MoveNotation.Describe(rules, before, board, -1, target, Player.X));
    }

    [Fact]
    public void Mancala_ConnectFourAndDotsAndBoxes_HaveTheirOwnNotation()
    {
        var mancala = new Board(new BoardConfiguration(4, 4));
        new MancalaRules().InitializeBoard(mancala);
        Assert.Equal(["Pit 3 (4 seeds)"], Play(new MancalaRules(), mancala, (-1, 2)));

        var c4 = new Board(new BoardConfiguration(7, 4));
        Assert.Equal(["Column 4"], Play(new ConnectFourRules(), c4, (-1, 6 * 7 + 3)));

        var dots = new Board(new BoardConfiguration(DotsAndBoxesRules.BoardDimension, DotsAndBoxesRules.BoardDimension));
        // Cell (10, 1) is the bottom-left horizontal line, from dot a1 to b1.
        Assert.Equal(["a1–b1"], Play(new DotsAndBoxesRules(), dots, (-1, 10 * 11 + 1)));
    }

    [Fact]
    public void Default_ShowsSquaresMovesAndCaptures()
    {
        var board = new Board(new BoardConfiguration(3, 3));
        Assert.Equal(["a3", "b2"], Play(new TicTacToeRules(), board, (-1, 0), (-1, 4)));

        var before = new Board(new BoardConfiguration(8, 8));
        before.MakeMove(Sq("c3"), Player.X, PieceType.Pawn);
        before.MakeMove(Sq("d4"), Player.O, PieceType.Pawn);
        var after = before.Clone();
        after.UndoMove(Sq("d4"));
        after.UndoMove(Sq("c3"));
        after.MakeMove(Sq("e5"), Player.X, PieceType.Pawn);
        Assert.Equal("c3×e5", MoveNotation.Default(before, after, Sq("c3"), Sq("e5"), Player.X));
        Assert.Equal("c3–d4", MoveNotation.Default(after, after, Sq("c3"), Sq("d4"), Player.X));
    }
}
