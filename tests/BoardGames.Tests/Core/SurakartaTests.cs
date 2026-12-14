using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

public class SurakartaTests
{
    private const int S = SurakartaRules.Size;
    private const Player White = SurakartaRules.White, Black = SurakartaRules.Black;

    private static int At(string sq) => (S - (sq[1] - '0')) * S + (sq[0] - 'a');

    private static (SurakartaRules Rules, Board Board) NewGame()
    {
        var rules = new SurakartaRules(new Random(1));
        var board = new Board(new BoardConfiguration(S, S));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static (SurakartaRules Rules, Board Board) Position(string[] white, string[] black, bool blackToMove = false)
    {
        var rules = new SurakartaRules(new Random(1));
        var board = new Board(new BoardConfiguration(S, S));
        foreach (var sq in white) board.MakeMove(At(sq), White, PieceType.Pawn);
        foreach (var sq in black) board.MakeMove(At(sq), Black, PieceType.Pawn);
        if (blackToMove) board.SetCount(SurakartaRules.TurnCell, 1);
        return (rules, board);
    }

    [Fact]
    public void NewGame_TwelveEach_WhiteNearest_WhiteToMove()
    {
        var (rules, board) = NewGame();
        foreach (var f in "abcdef")
        {
            Assert.Equal(White, board[At($"{f}1")]);
            Assert.Equal(White, board[At($"{f}2")]);
            Assert.Equal(Black, board[At($"{f}5")]);
            Assert.Equal(Black, board[At($"{f}6")]);
        }
        Assert.Equal(12, SurakartaRules.Pieces(board, White));
        Assert.Equal(12, SurakartaRules.Pieces(board, Black));
        Assert.Equal(White, SurakartaRules.ToMove(board));
        Assert.Empty(rules.GetAvailableMoves(board, Black));
        // Only the front row can step at the start, and there is nothing to capture yet.
        Assert.Equal(6, rules.GetAvailableMoves(board, White).Count);
        Assert.Equal([At("a3"), At("b3")], rules.GetValidDestinations(board, At("a2"), White).Order());
    }

    [Fact]
    public void TheCircuits_RunOneInFromTheEdges_AndThroughTheMiddle()
    {
        Assert.Equal(24, SurakartaRules.Circuits[0].Length);
        Assert.Equal(24, SurakartaRules.Circuits[1].Length);
        // Inner: b and e files, 2nd and 5th ranks. Outer: c and d, 3rd and 4th.
        Assert.Equal(["a2", "a5", "b1", "b2", "b3", "b4", "b5", "b6", "c2", "c5", "d2", "d5", "e1", "e2", "e3", "e4", "e5", "e6", "f2", "f5"],
            SurakartaRules.Circuits[0].Distinct().Select(Square).Order());
        Assert.DoesNotContain(At("a1"), SurakartaRules.Circuits.SelectMany(c => c));
        Assert.Contains(At("c3"), SurakartaRules.Circuits[1]);
    }

    private static string Square(int cell) => $"{(char)('a' + cell % S)}{S - cell / S}";

    [Fact]
    public void Capture_RidesRoundALoop()
    {
        // c5 runs right along the 5th rank, round the top-right loop and down the e-file onto e4.
        var (rules, board) = Position(["c5"], ["e4"]);
        Assert.Contains(At("e4"), rules.GetValidDestinations(board, At("c5"), White));

        rules.ExecuteMove(board, At("c5"), At("e4"), White);
        Assert.Equal(White, board[At("e4")]);
        Assert.Equal(Player.None, board[At("c5")]);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board)); // that was Black's last piece
    }

    [Fact]
    public void NoCapture_WithoutALoop_OrPastYourOwnPiece()
    {
        // a5 meets d5 straight along the rank, before any loop. The long way round is blocked by b6.
        var (rules, board) = Position(["a5", "b6"], ["d5"]);
        Assert.DoesNotContain(At("d5"), rules.GetValidDestinations(board, At("a5"), White));
    }

    [Fact]
    public void Capture_MayCrossItsOwnStartingPoint()
    {
        // b5 sits on two lines of the inner circuit. Its only way to b6 runs round three loops and back
        // through b5 itself, which it has left empty.
        var (rules, board) = Position(["b5", "a5"], ["b6"]);
        Assert.Contains(At("b6"), rules.GetValidDestinations(board, At("b5"), White));
        var route = SurakartaRules.CaptureRoutes(board, At("b5"), White).Single(r => r.Target == At("b6")).Route;
        Assert.Contains(At("b5"), route);
    }

    [Fact]
    public void Steps_NeverCapture()
    {
        // a1 is on neither circuit, so it can only step, and never onto a piece.
        var (rules, board) = Position(["a1"], ["b2", "f6"]);
        Assert.Equal([At("a2"), At("b1")], rules.GetValidDestinations(board, At("a1"), White).Order());
    }

    [Fact]
    public void FiftyQuietMoves_DecideOnPieces()
    {
        var (rules, board) = Position(["a1", "f1"], ["a6"]);
        board.SetCount(SurakartaRules.QuietCell, SurakartaRules.QuietLimit - 1);
        rules.ExecuteMove(board, At("a1"), At("b1"), White);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board)); // two pieces to one

        var (rules2, even) = Position(["a1"], ["a6"]);
        even.SetCount(SurakartaRules.QuietCell, SurakartaRules.QuietLimit - 1);
        rules2.ExecuteMove(even, At("a1"), At("a2"), White);
        Assert.Equal(GameResult.Draw, rules2.CheckResult(even));
    }

    [Fact]
    public void ACapture_ResetsTheQuietCount()
    {
        var (rules, board) = Position(["c5", "a1"], ["e4", "f6"]);
        board.SetCount(SurakartaRules.QuietCell, 30);
        rules.ExecuteMove(board, At("c5"), At("e4"), White);
        Assert.Equal(0, board.GetCount(SurakartaRules.QuietCell));
        Assert.Equal(Black, SurakartaRules.ToMove(board));
    }

    [Fact]
    public void Computer_TakesAFreePiece()
    {
        var (rules, board) = Position(["c5", "a1"], ["e4", "f6"]);
        foreach (var level in new[] { Difficulty.Medium, Difficulty.Hard })
            Assert.Equal((At("c5") + 1) * 10000 + At("e4"), rules.ChooseAiMove(board, White, level));
    }

    [Fact]
    public void MediumBeatsEasy()
    {
        int mediumWins = 0;
        for (int game = 0; game < 4; game++)
        {
            var (rules, board) = (new SurakartaRules(new Random(game)), new Board(new BoardConfiguration(S, S)));
            rules.InitializeBoard(board);
            var medium = game % 2 == 0 ? White : Black;
            for (int i = 0; i < 400 && rules.CheckResult(board) == GameResult.InProgress; i++)
            {
                var p = SurakartaRules.ToMove(board);
                int m = rules.ChooseAiMove(board, p, p == medium ? Difficulty.Medium : Difficulty.Easy)!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
            }
            if (rules.CheckResult(board) == (medium == White ? GameResult.XWins : GameResult.OWins)) mediumWins++;
        }
        Assert.True(mediumWins >= 3, $"Medium won {mediumWins} of 4");
    }

    [Fact]
    public async Task Engine_Computers_PlayToAnEnd_AndReplayTheSame()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new SurakartaRules(new Random(3))], Mock.Of<ILogger<GameEngine>>());
        var config = new BoardConfiguration(S, S);
        await engine.StartGame(GameType.Surakarta, GameMode.CvC, Difficulty.Medium, config);
        for (int i = 0; i < 600 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, engine.Result);

        var final = engine.Board.Clone();
        await engine.RestoreGame(GameType.Surakarta, GameMode.CvC, Difficulty.Medium, config, engine.MoveHistory.ToList());
        Assert.Equal(final.Cells, engine.Board.Cells);
        Assert.Contains(engine.MoveNotations, n => n.Contains('×'));
    }

    [Fact]
    public void CellLabels()
    {
        Assert.Equal("a1, White piece", CellDescription.Describe(GameType.Surakarta, At("a1"), S, White, PieceType.Pawn));
        Assert.Equal("White to move", CellDescription.Describe(GameType.Surakarta, SurakartaRules.TurnCell, S, Player.None, PieceType.None));
        Assert.Equal("Not a point", CellDescription.Describe(GameType.Surakarta, 6, S, Player.None, PieceType.None));
    }
}
