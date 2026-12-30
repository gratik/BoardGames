using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Strategies;

namespace BoardGames.Tests.Core.Strategies;

public class WeightedStrategyTests
{
    private readonly WeightedStrategy _strategy = new();
    private readonly TicTacToeRules _rules = new();

    [Fact]
    public void Difficulty_IsMedium()
    {
        Assert.Equal(Difficulty.Medium, _strategy.Difficulty);
    }

    [Fact]
    public void ChooseMove_WinsImmediately_WhenWinAvailable()
    {
        var board = new Board();
        board.MakeMove(0, Player.X, PieceType.Mark);
        board.MakeMove(1, Player.X, PieceType.Mark);
        // Index 2 completes top row for X

        int move = _strategy.ChooseMove(board, Player.X, _rules);
        Assert.Equal(2, move % 10000);
    }

    [Fact]
    public void ChooseMove_BlocksOpponent_WhenOpponentAboutToWin()
    {
        var board = new Board();
        board.MakeMove(0, Player.O, PieceType.Mark);
        board.MakeMove(1, Player.O, PieceType.Mark);
        // Index 2 would complete top row for O — X should block

        int move = _strategy.ChooseMove(board, Player.X, _rules);
        Assert.Equal(2, move % 10000);
    }

    [Fact]
    public void ChooseMove_PrefersWinOverBlock_WhenBothAvailable()
    {
        var board = new Board();
        board.MakeMove(0, Player.X, PieceType.Mark);
        board.MakeMove(1, Player.X, PieceType.Mark);
        // X can win at 2
        board.MakeMove(6, Player.O, PieceType.Mark);
        board.MakeMove(7, Player.O, PieceType.Mark);
        // O can win at 8

        int move = _strategy.ChooseMove(board, Player.X, _rules);
        Assert.Equal(2, move % 10000); // should win, not block
    }

    [Fact]
    public void ChooseMove_PrefersHigherHeuristic_WhenNoImmediateWinOrBlock()
    {
        var board = new Board();
        // Empty 3×3 Tic-Tac-Toe board: center (4) has the best heuristic value (4 winning lines),
        // corners (0,2,6,8) are second (3 lines), edges (1,3,5,7) are worst (2 lines).
        int centerPicks = 0;
        for (int seed = 0; seed < 40; seed++)
        {
            var strategy = new WeightedStrategy(new Random(seed));
            int to = strategy.ChooseMove(board, Player.X, _rules) % 10000;
            Assert.NotEqual(1, to);
            Assert.NotEqual(3, to);
            Assert.NotEqual(5, to);
            Assert.NotEqual(7, to);
            if (to == 4) centerPicks++;
        }
        Assert.True(centerPicks >= 20, $"Expected center to be picked most of the time, got {centerPicks}/40.");
    }

    [Fact]
    public void ChooseMove_AvoidsImmediateBlunder_WhenSafeMoveExists()
    {
        var board = new Board();
        // X is on 0, O is on 2. Medium picks a legal, high-scoring safe move.
        board.MakeMove(0, Player.X, PieceType.Mark);
        board.MakeMove(2, Player.O, PieceType.Mark);

        var strategy = new WeightedStrategy(new Random(42));
        int move = strategy.ChooseMove(board, Player.X, _rules);
        int to = move % 10000;
        Assert.Contains(to, _rules.GetValidDestinations(board, -1, Player.X));
        // Best heuristic move takes center (4) or a strong corner.
        Assert.Equal(4, to);
    }

    [Theory]
    [InlineData(GameType.Othello)]
    [InlineData(GameType.Chess)]
    [InlineData(GameType.Draughts)]
    public void ChooseMove_OnlyEverPlaysLegalMoves(GameType type)
    {
        // Blocking used to play the opponent's winning move as Medium's own: in Reversi a disc that
        // flips nothing, in Chess or Draughts a move of the opponent's piece. Found by the
        // computer-vs-computer checker (tools/BoardGames.CvcCheck).
        for (int seed = 0; seed < 5; seed++)
        {
            var strategy = new WeightedStrategy(new Random(seed));
            var rules = (BoardGames.App.Core.Interfaces.IGameRules)Activator.CreateInstance(GameCatalog.Get(type).RulesType)!;
            int size = GameCatalog.Get(type).BoardSize;
            var board = new Board(new BoardConfiguration(size, size, 1));
            rules.InitializeBoard(board);
            var mover = Player.X;
            for (int ply = 0; ply < 60 && rules.CheckResult(board, mover) == GameResult.InProgress; ply++)
            {
                if (!rules.GetAvailableMoves(board, mover).Any(f => rules.GetValidDestinations(board, f, mover).Count > 0))
                {
                    mover = mover == Player.X ? Player.O : Player.X; // a pass, as in Reversi
                    continue;
                }
                int move = strategy.ChooseMove(board, mover, rules), from = move / 10000 - 1, to = move % 10000;
                Assert.True(rules.GetValidDestinations(board, from, mover).Contains(to), $"{type}, seed {seed}, ply {ply}: {mover} played {from}→{to}, which isn't legal");
                rules.ExecuteMove(board, from, to, mover);
                mover = mover == Player.X ? Player.O : Player.X;
            }
        }
    }
}
