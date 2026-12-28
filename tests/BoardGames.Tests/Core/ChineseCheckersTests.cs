using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

public class ChineseCheckersTests
{
    private static int I(int q, int r) => ChineseCheckersRules.Index(q, r);
    private static Board Empty() => new(new BoardConfiguration(ChineseCheckersRules.GridSize, 3));

    [Fact]
    public void Star_Has121Holes_AndTenInEachPoint()
    {
        Assert.Equal(121, ChineseCheckersRules.Holes.Length);
        Assert.Equal(10, ChineseCheckersRules.NearPoint.Length);
        Assert.Equal(10, ChineseCheckersRules.FarPoint.Length);

        var board = Empty();
        new ChineseCheckersRules().InitializeBoard(board);
        Assert.Equal(10, board.Cells.Count(p => p == Player.X));
        Assert.Equal(10, board.Cells.Count(p => p == Player.O));
    }

    [Fact]
    public void Marbles_StepToAdjacentHoles()
    {
        var board = Empty();
        board.MakeMove(I(0, 0), Player.X, PieceType.Pawn);
        var dests = ChineseCheckersRules.Reachable(board, I(0, 0));
        Assert.Equal(new[] { I(1, 0), I(-1, 0), I(0, 1), I(0, -1), I(1, -1), I(-1, 1) }.Order(), dests.Order());
    }

    [Fact]
    public void Hops_ChainOverSingleMarbles_ButNotOverTwo()
    {
        var board = Empty();
        board.MakeMove(I(0, 0), Player.X, PieceType.Pawn);
        board.MakeMove(I(0, -1), Player.O, PieceType.Pawn);   // hop to (0,-2)
        board.MakeMove(I(0, -3), Player.X, PieceType.Pawn);   // …then on to (0,-4)
        board.MakeMove(I(1, 0), Player.O, PieceType.Pawn);
        board.MakeMove(I(2, 0), Player.O, PieceType.Pawn);    // two in a row: no hop that way

        var dests = ChineseCheckersRules.Reachable(board, I(0, 0));
        Assert.Contains(I(0, -2), dests);
        Assert.Contains(I(0, -4), dests);
        Assert.DoesNotContain(I(2, 0), dests);
        Assert.DoesNotContain(I(3, 0), dests);
    }

    [Fact]
    public void FillingTheFarPoint_Wins_EvenIfAnOpponentMarbleIsStillThere()
    {
        var rules = new ChineseCheckersRules();
        var board = Empty();
        var goal = ChineseCheckersRules.FarPoint;
        board.MakeMove(goal[0], Player.O, PieceType.Pawn);              // O never left home
        foreach (var g in goal.Skip(1)) board.MakeMove(g, Player.X, PieceType.Pawn);
        board.MakeMove(ChineseCheckersRules.NearPoint[0], Player.O, PieceType.Pawn);

        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Equal(goal.Order(), rules.GetWinningLine(board)!.Order());
    }

    [Theory]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void Computer_PrefersTheLongestHop(Difficulty difficulty)
    {
        var rules = new ChineseCheckersRules(new Random(1));
        var board = Empty();
        board.MakeMove(I(0, 4), Player.X, PieceType.Pawn);
        board.MakeMove(I(0, 3), Player.O, PieceType.Pawn);
        board.MakeMove(I(0, 1), Player.O, PieceType.Pawn);
        board.MakeMove(I(4, -8), Player.O, PieceType.Pawn);   // keep O away from its goal

        int move = rules.ChooseAiMove(board, Player.X, difficulty)!.Value;
        Assert.Equal(I(0, 4), move / 10000 - 1);
        Assert.Equal(I(0, 0), move % 10000);                   // two hops straight up the board
    }

    [Fact]
    public async Task Engine_HardComputerVsComputer_Finishes()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new ChineseCheckersRules(new Random(2))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.ChineseCheckers, GameMode.CvC, Difficulty.Medium, new BoardConfiguration(ChineseCheckersRules.GridSize, 3));

        for (int i = 0; i < 400 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();

        Assert.NotEqual(GameResult.InProgress, engine.Result);
        Assert.NotEqual(GameResult.Draw, engine.Result);
    }

    [Fact]
    public void MayWinSoon_IsTrueInTheWinnersLastTurns_AndFalseAtTheStart()
    {
        for (int seed = 0; seed < 4; seed++)
        {
            var rules = new ChineseCheckersRules(new Random(seed));
            var board = new Board(new BoardConfiguration(ChineseCheckersRules.GridSize, 3));
            rules.InitializeBoard(board);
            Assert.False(ChineseCheckersRules.MayWinSoon(board, Player.X));
            Assert.False(ChineseCheckersRules.MayWinSoon(board, Player.O));

            var soon = new List<bool[]>(); // before each move, for X and for O
            var mover = Player.X;
            var result = GameResult.InProgress;
            for (int k = 0; k < 400 && result == GameResult.InProgress; k++)
            {
                soon.Add([ChineseCheckersRules.MayWinSoon(board, Player.X), ChineseCheckersRules.MayWinSoon(board, Player.O)]);
                int move = rules.ChooseAiMove(board, mover, mover == Player.X ? Difficulty.Medium : Difficulty.Easy)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, mover);
                mover = mover == Player.X ? Player.O : Player.X;
                result = rules.CheckResult(board, mover);
            }
            Assert.NotEqual(GameResult.InProgress, result);
            // The last three moves hold the winner's last two turns.
            Assert.All(soon.TakeLast(3), s => Assert.True(s[result == GameResult.XWins ? 0 : 1]));
        }
    }
}
