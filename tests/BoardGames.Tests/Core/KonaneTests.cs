using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

public class KonaneTests
{
    private const Player Black = KonaneRules.Black, White = KonaneRules.White;

    /// <summary>A point by name on a grid of <paramref name="size"/>, e.g. "d4".</summary>
    private static int At(string sq, int size = 9) => (size - int.Parse(sq[1..])) * size + (sq[0] - 'a');

    private static (KonaneRules Rules, Board Board) NewGame(int points = 8)
    {
        var rules = new KonaneRules(new Random(1));
        var board = new Board(new BoardConfiguration(KonaneRules.GridSize(points), KonaneRules.GridSize(points)));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>An 8×8 board holding only the given stones, past the opening lifts.</summary>
    private static (KonaneRules Rules, Board Board) Position(string[] black, string[] white, bool whiteToMove = false)
    {
        var rules = new KonaneRules(new Random(1));
        var board = new Board(new BoardConfiguration(9, 9));
        foreach (var sq in black) board.MakeMove(At(sq), Black, PieceType.Pawn);
        foreach (var sq in white) board.MakeMove(At(sq), White, PieceType.Pawn);
        if (whiteToMove) board.SetCount(KonaneRules.TurnCell, 1);
        return (rules, board);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(8)]
    [InlineData(10)]
    public void NewGame_FillsTheBoard_InACheckerboard(int points)
    {
        var (_, board) = NewGame(points);
        int size = board.Size;
        var cells = Enumerable.Range(0, size * size).Where(c => KonaneRules.IsPoint(c, size)).ToList();
        Assert.Equal(points * points, cells.Count);
        Assert.Equal(points * points / 2, cells.Count(c => board[c] == Black));
        Assert.Equal(points * points / 2, cells.Count(c => board[c] == White));
        Assert.Equal(Black, board[At($"a{points}", size)]); // the top-left corner
        Assert.Equal(White, board[At("a1", size)]);
    }

    [Fact]
    public void Opening_BlackLiftsFromTheCentreOrACorner_ThenWhiteNextToTheHole()
    {
        var (rules, board) = NewGame();
        Assert.Equal([-1], rules.GetAvailableMoves(board, Black));
        var lifts = rules.GetValidDestinations(board, -1, Black);
        Assert.Equal(4, lifts.Count); // two corners, two of the centre four
        Assert.All(lifts, p => Assert.Equal(Black, board[p]));
        Assert.Contains(At("d5"), lifts);

        rules.ExecuteMove(board, -1, At("d5"), Black);
        Assert.Equal(Player.None, board[At("d5")]);
        Assert.Equal(new[] { At("c5"), At("d4"), At("d6"), At("e5") }.Order(), rules.GetValidDestinations(board, -1, White).Order());
        rules.ExecuteMove(board, -1, At("e5"), White);

        // Now Black must jump into d5, over a white stone next to it (e5 is empty, so not from f5).
        Assert.Equal(new[] { At("b5"), At("d3"), At("d7") }.Order(), rules.GetAvailableMoves(board, Black).Order());
        Assert.Equal([At("d5")], rules.GetValidDestinations(board, At("b5"), Black));
    }

    [Fact]
    public void AJump_MayCarryOnInTheSameDirection_AndStopAnywhere()
    {
        var (rules, board) = Position(["a1", "h8"], ["b1", "d1", "f1", "g8"]);
        Assert.Equal(new[] { At("c1"), At("e1"), At("g1") }, rules.GetValidDestinations(board, At("a1"), Black).Order());
        rules.ExecuteMove(board, At("a1"), At("e1"), Black);
        Assert.Equal(Player.None, board[At("b1")]);
        Assert.Equal(Player.None, board[At("d1")]);
        Assert.Equal(White, board[At("f1")]);
        Assert.Equal(Black, board[At("e1")]);
        Assert.Equal(White, KonaneRules.ToMove(board));
    }

    [Fact]
    public void JumpsGoAlongRowsAndColumns_NotDiagonally()
    {
        var (rules, board) = Position(["c3", "h8"], ["d4", "c4", "a8"]);
        Assert.Equal([At("c5")], rules.GetValidDestinations(board, At("c3"), Black));
    }

    [Fact]
    public void ThePlayerWhoCantMove_Loses()
    {
        var (rules, board) = Position(["a1", "h8"], ["b1"]);
        rules.ExecuteMove(board, At("a1"), At("c1"), Black);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public void Notation_ReadsLiftsAndJumps()
    {
        var (rules, board) = NewGame();
        var before = board.Clone();
        rules.ExecuteMove(board, -1, At("d5"), Black);
        Assert.Equal("d5 lifted", MoveNotation.Describe(rules, before, board, -1, At("d5"), Black));
        var (rules2, board2) = Position(["a1", "h8"], ["b1", "g8"]);
        var before2 = board2.Clone();
        rules2.ExecuteMove(board2, At("a1"), At("c1"), Black);
        Assert.Equal("a1×c1", MoveNotation.Describe(rules2, before2, board2, At("a1"), At("c1"), Black));
    }

    [Fact]
    public void HardBeatsEasy()
    {
        int hardWins = 0;
        for (int game = 0; game < 4; game++)
        {
            var rules = new KonaneRules(new Random(game));
            var board = new Board(new BoardConfiguration(9, 9));
            rules.InitializeBoard(board);
            var hard = game % 2 == 0 ? Black : White;
            for (int i = 0; i < 200 && rules.CheckResult(board) == GameResult.InProgress; i++)
            {
                var p = KonaneRules.ToMove(board);
                int m = rules.ChooseAiMove(board, p, p == hard ? Difficulty.Hard : Difficulty.Easy)!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
            }
            if (rules.CheckResult(board) == (hard == Black ? GameResult.XWins : GameResult.OWins)) hardWins++;
        }
        Assert.True(hardWins >= 3, $"Hard won {hardWins} of 4");
    }

    [Fact]
    public async Task Engine_Computers_PlayToAnEnd_AndReplayTheSame()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new KonaneRules(new Random(3))], Mock.Of<ILogger<GameEngine>>());
        var config = new BoardConfiguration(7, 7);
        await engine.StartGame(GameType.Konane, GameMode.CvC, Difficulty.Medium, config);
        for (int i = 0; i < 200 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, engine.Result);

        var final = engine.Board.Clone();
        await engine.RestoreGame(GameType.Konane, GameMode.CvC, Difficulty.Medium, config, engine.MoveHistory.ToList());
        Assert.Equal(final.Cells, engine.Board.Cells);
    }

    [Fact]
    public void CellLabels()
    {
        Assert.Equal("a1, Black stone", CellDescription.Describe(GameType.Konane, At("a1"), 9, Black, PieceType.Pawn));
        Assert.Equal("Black to move", CellDescription.Describe(GameType.Konane, KonaneRules.TurnCell, 9, Player.None, PieceType.None));
        Assert.Equal("Not a point", CellDescription.Describe(GameType.Konane, 8, 9, Player.None, PieceType.None));
    }
}
