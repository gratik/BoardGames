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
