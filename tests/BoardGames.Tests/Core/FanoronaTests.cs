using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

public class FanoronaTests
{
    private const int N = FanoronaRules.Size;
    private const Player White = FanoronaRules.White, Black = FanoronaRules.Black;

    /// <summary>A point by name, e.g. "e3" (the centre).</summary>
    private static int At(string sq) => (N - (sq[1] - '0')) * N + (sq[0] - 'a');

    private static (FanoronaRules Rules, Board Board) NewGame()
    {
        var rules = new FanoronaRules(new Random(1));
        var board = new Board(new BoardConfiguration(N, N));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>A position past the first turn (so chains are allowed).</summary>
    private static (FanoronaRules Rules, Board Board) Position(string[] white, string[] black, bool blackToMove = false)
    {
        var rules = new FanoronaRules(new Random(1));
        var board = new Board(new BoardConfiguration(N, N));
        foreach (var sq in white) board.MakeMove(At(sq), White, PieceType.Pawn);
        foreach (var sq in black) board.MakeMove(At(sq), Black, PieceType.Pawn);
        board.SetCount(FanoronaRules.OpenedCell, 1);
        if (blackToMove) board.SetCount(FanoronaRules.TurnCell, 1);
        return (rules, board);
    }

    private static string[] Pieces(Board board, Player p) =>
        FanoronaRules.Grid.Points.Where(c => board[c] == p).Select(c => MoveNotation.Square(board, c)).Order().ToArray();

    [Fact]
    public void NewGame_22Each_OnlyTheCentreEmpty()
    {
        var (rules, board) = NewGame();
        Assert.Equal(45, FanoronaRules.Grid.Points.Count());
        Assert.Equal(22, Pieces(board, White).Length);
        Assert.Equal(22, Pieces(board, Black).Length);
        Assert.Equal(Player.None, board[At("e3")]);
        Assert.Equal(Black, board[At("a3")]);
        Assert.Equal(White, board[At("i3")]);
        // White must capture: only pieces next to the centre that line up with an enemy can.
        var movable = rules.GetAvailableMoves(board, White);
        Assert.NotEmpty(movable);
        Assert.All(movable, p => Assert.Contains(At("e3"), rules.GetValidDestinations(board, p, White)));
    }

    [Fact]
    public void Approach_TakesTheWholeLine_UpToAGap()
    {
        var (rules, board) = Position(["a1", "i1"], ["c1", "d1", "f1", "a5"]);
        // a1 → b1 approaches c1: c1 and d1 go; e1 is empty, so f1 stays.
        rules.ExecuteMove(board, At("a1"), At("b1"), White);
        Assert.Equal(["a5", "f1"], Pieces(board, Black));
    }

    [Fact]
    public void Withdrawal_TakesTheLineBehind()
    {
        var (rules, board) = Position(["c3", "i1"], ["d3", "e3", "a5"]);
        // c3 steps back to b3, away from d3: d3 and e3 go.
        rules.ExecuteMove(board, At("c3"), At("b3"), White);
        Assert.Equal(["a5"], Pieces(board, Black));
    }

    [Fact]
    public void Capturing_IsCompulsory()
    {
        var (rules, board) = Position(["a1", "i5"], ["c1", "a5"]);
        Assert.Equal([At("a1")], rules.GetAvailableMoves(board, White));
        Assert.Equal([At("b1")], rules.GetValidDestinations(board, At("a1"), White));
    }

    [Fact]
    public void ABothWaysStep_LetsThePlayerPickTheLine()
    {
        var (rules, board) = Position(["c3", "i1"], ["a3", "e3", "a5"]);
        rules.ExecuteMove(board, At("c3"), At("d3"), White); // approaches e3, withdraws from… b3 is empty: no
        Assert.False(FanoronaRules.Choosing(board));

        var (rules2, board2) = Position(["c3", "i1"], ["b3", "e3", "a5"]);
        rules2.ExecuteMove(board2, At("c3"), At("d3"), White); // approaches e3 and withdraws from b3
        Assert.True(FanoronaRules.Choosing(board2));
        Assert.Equal([-1], rules2.GetAvailableMoves(board2, White));
        Assert.Equal(new[] { At("b3"), At("e3") }.Order(), rules2.GetValidDestinations(board2, -1, White).Order());
        rules2.ExecuteMove(board2, -1, At("b3"), White);
        Assert.Equal(["a5", "e3"], Pieces(board2, Black));
    }

    [Fact]
    public void AChain_NeverRepeatsADirectionOrAPoint_AndMayStop()
    {
        // b2 → c2 approaches d2; then from c2, up to c3 approaches c4; the chain may carry on or stop.
        var (rules, board) = Position(["b2", "i1"], ["d2", "c4", "e4", "a5"]);
        rules.ExecuteMove(board, At("b2"), At("c2"), White);
        Assert.Equal(White, FanoronaRules.ToMove(board));
        Assert.Equal(At("c2"), FanoronaRules.Chaining(board));
        // Not the same direction again (c2 → d2 east), and never back to b2.
        var next = rules.GetValidDestinations(board, At("c2"), White);
        Assert.DoesNotContain(At("d2"), next);
        Assert.DoesNotContain(At("b2"), next);
        Assert.Contains(At("c3"), next);
        Assert.Single(new FanoronaRules().GetActions(board, White));

        rules.ExecuteMove(board, FanoronaRules.StopFrom, 0, White);
        Assert.Equal(Black, FanoronaRules.ToMove(board));
        Assert.Equal(-1, FanoronaRules.Chaining(board));
        Assert.Contains("c4", Pieces(board, Black));
    }

    [Fact]
    public void TheFirstTurn_TakesOnlyOnce()
    {
        var (rules, board) = NewGame();
        var from = rules.GetAvailableMoves(board, White).First();
        rules.ExecuteMove(board, from, At("e3"), White);
        if (FanoronaRules.Choosing(board)) rules.ExecuteMove(board, -1, rules.GetValidDestinations(board, -1, White)[0], White);
        Assert.Equal(Black, FanoronaRules.ToMove(board));
    }

    [Fact]
    public void TakingEveryPiece_Wins()
    {
        var (rules, board) = Position(["a1", "i5"], ["c1"]);
        rules.ExecuteMove(board, At("a1"), At("b1"), White);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public void Medium_ThreeAgainstOne_HuntsItDown()
    {
        // Medium used to shuffle a winning endgame to the 50-move draw: nothing pulled it towards the last piece.
        var (rules, board) = Position(["a1", "c1", "e1"], ["i5"]);
        for (int i = 0; i < 200 && rules.CheckResult(board) == GameResult.InProgress; i++)
        {
            var p = FanoronaRules.ToMove(board);
            int m = rules.ChooseAiMove(board, p, Difficulty.Medium)!.Value;
            rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
        }
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public void HardBeatsEasy()
    {
        int hardWins = 0;
        for (int game = 0; game < 2; game++)
        {
            var rules = new FanoronaRules(new Random(game));
            var board = new Board(new BoardConfiguration(N, N));
            rules.InitializeBoard(board);
            var hard = game % 2 == 0 ? White : Black;
            for (int i = 0; i < 600 && rules.CheckResult(board) == GameResult.InProgress; i++)
            {
                var p = FanoronaRules.ToMove(board);
                int m = rules.ChooseAiMove(board, p, p == hard ? Difficulty.Hard : Difficulty.Easy)!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
            }
            if (rules.CheckResult(board) == (hard == White ? GameResult.XWins : GameResult.OWins)) hardWins++;
        }
        Assert.True(hardWins == 2, $"Hard won {hardWins} of 2");
    }

    [Fact]
    public async Task Engine_Computers_PlayToAnEnd_AndReplayTheSame()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new FanoronaRules(new Random(3))], Mock.Of<ILogger<GameEngine>>());
        var config = new BoardConfiguration(N, N);
        await engine.StartGame(GameType.Fanorona, GameMode.CvC, Difficulty.Medium, config);
        for (int i = 0; i < 800 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, engine.Result);

        var final = engine.Board.Clone();
        await engine.RestoreGame(GameType.Fanorona, GameMode.CvC, Difficulty.Medium, config, engine.MoveHistory.ToList());
        Assert.Equal(final.Cells, engine.Board.Cells);
    }

    [Fact]
    public void LabelsAndNotation()
    {
        Assert.Equal("e3, empty", CellDescription.Describe(GameType.Fanorona, At("e3"), N, Player.None, PieceType.None));
        Assert.Equal("a1, White piece", CellDescription.Describe(GameType.Fanorona, At("a1"), N, White, PieceType.Pawn));
        Assert.Equal("Not a point", CellDescription.Describe(GameType.Fanorona, 2 * N, N, Player.None, PieceType.None));
        var (rules, board) = Position(["a1", "i5"], ["c1", "a5"]);
        Assert.Equal("Stops capturing", MoveNotation.Describe(rules, board, board, FanoronaRules.StopFrom, 0, White));
    }
}
