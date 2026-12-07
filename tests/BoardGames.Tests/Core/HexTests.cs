using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

public class HexTests
{
    private static Board NewBoard(int size = 5) => new(new BoardConfiguration(size, size));

    private static void Put(Board b, Player p, params int[] cells)
    {
        foreach (var c in cells) b.MakeMove(c, p, PieceType.Mark);
    }

    [Fact]
    public void Neighbours_AreTheSixHexagonalOnes()
    {
        // centre of a 5×5 rhombus: (2,2) = 12
        Assert.Equal([7, 8, 11, 13, 16, 17], HexRules.Neighbours(5, 12).Order());
        Assert.Equal([1, 5], HexRules.Neighbours(5, 0).Order()); // obtuse corner
    }

    [Fact]
    public void X_WinsByJoiningTopAndBottom_EvenAlongADiagonal()
    {
        var board = NewBoard();
        var rules = new HexRules();
        Put(board, Player.X, 4, 8, 12, 16, 20); // (0,4) (1,3) (2,2) (3,1) (4,0): each step is a hex neighbour

        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Equal(5, rules.GetWinningLine(board)!.Length);
    }

    [Fact]
    public void O_WinsByJoiningLeftAndRight()
    {
        var board = NewBoard();
        var rules = new HexRules();
        Put(board, Player.O, 10, 11, 12, 13);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        Put(board, Player.O, 14);
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));
    }

    [Fact]
    public void AChainThatOnlyTouchesDiagonally_IsNotConnected()
    {
        var board = NewBoard();
        // (0,0) and (1,1) are not neighbours in Hex (only (1,0) and (0,1) are)
        Put(board, Player.X, 0, 6, 12, 18, 24);
        Assert.Equal(GameResult.InProgress, new HexRules().CheckResult(board));
    }

    [Fact]
    public void Distance_CountsStonesStillNeeded()
    {
        var board = NewBoard();
        Assert.Equal(5, HexRules.Distance(board, Player.X));
        Put(board, Player.X, 2, 7, 12);
        Assert.Equal(2, HexRules.Distance(board, Player.X));
        Put(board, Player.O, 15, 16, 17, 18, 19); // a wall across row 3
        Assert.Equal(int.MaxValue, HexRules.Distance(board, Player.X));
    }

    [Theory]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void Computer_TakesAnImmediateWin_AndBlocksOne(Difficulty difficulty)
    {
        var rules = new HexRules(new Random(1));
        var win = NewBoard();
        Put(win, Player.X, 2, 7, 12, 17);
        Assert.Contains(rules.ChooseAiMove(win, Player.X, difficulty)!.Value % 10000, new[] { 21, 22 }); // both win

        // X at (3,2) reaches the bottom through 21 or 22 (an unstoppable "edge template").
        // With 21 already taken by O, 22 is the only cell that stops X.
        var block = NewBoard();
        Put(block, Player.X, 2, 7, 12, 17);
        Put(block, Player.O, 21, 5, 0);
        Assert.Equal(22, rules.ChooseAiMove(block, Player.O, difficulty)!.Value % 10000);
    }

    [Fact]
    public async Task Engine_HardBeatsEasy_OnASmallBoard()
    {
        int hardWins = 0;
        for (int game = 0; game < 4; game++)
        {
            var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
            var engine = new GameEngine(ai, [new TicTacToeRules(), new HexRules(new Random(game))], Mock.Of<ILogger<GameEngine>>());
            await engine.StartGame(GameType.Hex, GameMode.PvP, Difficulty.Easy, new BoardConfiguration(7, 7));
            var hardSide = game % 2 == 0 ? Player.X : Player.O;
            var rules = (IAiMoveProvider)engine.Rules;
            while (engine.Result == GameResult.InProgress)
            {
                var d = engine.CurrentPlayer == hardSide ? Difficulty.Hard : Difficulty.Easy;
                await engine.HumanMove(-1, rules.ChooseAiMove(engine.Board, engine.CurrentPlayer, d)!.Value % 10000);
            }
            if (engine.Result == (hardSide == Player.X ? GameResult.XWins : GameResult.OWins)) hardWins++;
        }
        Assert.Equal(4, hardWins);
    }
}
