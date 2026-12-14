using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

/// <summary>Turn order and results for more than two players, and Chinese Checkers for 3, 4 and 6.</summary>
public class MultiPlayerTests
{
    private static Board Star(int players) =>
        new(new BoardConfiguration(ChineseCheckersRules.GridSize, 3) { Players = players });

    [Fact]
    public void Turns_GoRoundTheTable()
    {
        Assert.Equal(Player.O, Player.X.Next());
        Assert.Equal(Player.X, Player.O.Next());
        Assert.Equal(Player.P3, Player.O.Next(3));
        Assert.Equal(Player.X, Player.P3.Next(3));
        Assert.Equal(Player.P6, Player.P5.Next(6));
        Assert.Equal(Player.X, Player.P6.Next(6));
        Assert.Equal([Player.X, Player.O, Player.P3, Player.P4], PlayerTurns.InPlay(4));
    }

    [Fact]
    public void Results_RoundTrip_ForEveryPlayer()
    {
        foreach (var p in PlayerTurns.InPlay(6))
        {
            Assert.Equal(p, p.WinFor().Winner());
            Assert.True(p.WinFor().IsWin());
        }
        Assert.Equal(Player.None, GameResult.Draw.Winner());
        Assert.False(GameResult.InProgress.IsWin());
    }

    [Fact]
    public void Board_KeepsItsPlayerCount_WhenCloned()
    {
        var board = Star(4);
        Assert.Equal(4, board.Clone().Players);
        Assert.Equal(4, board.Configuration.Players);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(6)]
    public void Star_SetsUpTenMarblesEach_InSeparatePoints_FacingTheirGoal(int players)
    {
        var board = Star(players);
        new ChineseCheckersRules().InitializeBoard(board);
        var inPlay = PlayerTurns.InPlay(players);
        foreach (var p in inPlay)
        {
            Assert.Equal(10, board.Cells.Count(c => c == p));
            Assert.All(ChineseCheckersRules.StartOf(p, players), i => Assert.Equal(p, board[i]));
            Assert.Empty(ChineseCheckersRules.StartOf(p, players).Intersect(ChineseCheckersRules.GoalOf(p, players)));
        }
        Assert.Equal(players * 10, board.Cells.Count(c => c != Player.None));
        Assert.Equal(players, inPlay.Select(p => ChineseCheckersRules.SeatOf(p, players)).Distinct().Count());
    }

    [Fact]
    public void ThreePlayers_GoalsAreTheEmptyPoints()
    {
        var board = Star(3);
        new ChineseCheckersRules().InitializeBoard(board);
        foreach (var p in PlayerTurns.InPlay(3))
            Assert.All(ChineseCheckersRules.GoalOf(p, 3), i => Assert.Equal(Player.None, board[i]));
    }

    [Fact]
    public void FillingTheirGoal_WinsForAThirdPlayer()
    {
        var board = Star(3);
        foreach (var i in ChineseCheckersRules.GoalOf(Player.P3, 3)) board.MakeMove(i, Player.P3, PieceType.Pawn);
        var rules = new ChineseCheckersRules();

        Assert.Equal(GameResult.P3Wins, rules.CheckResult(board, Player.X));
        Assert.Equal(ChineseCheckersRules.GoalOf(Player.P3, 3).Order(), rules.GetWinningLine(board)!.Order());
    }

    [Fact]
    public void WithMoreThanTwo_APlayerWithNoMove_DoesNotLose()
    {
        var board = Star(3);
        board.MakeMove(ChineseCheckersRules.Index(0, 0), Player.X, PieceType.Pawn);
        board.MakeMove(ChineseCheckersRules.Index(2, 0), Player.O, PieceType.Pawn);
        // P3 has no marbles at all, so no move.
        Assert.Equal(GameResult.InProgress, new ChineseCheckersRules().CheckResult(board, Player.P3));
    }

    private static GameEngine Engine(int seed = 3)
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        return new GameEngine(ai, [new TicTacToeRules(), new ChineseCheckersRules(new Random(seed))], Mock.Of<ILogger<GameEngine>>());
    }

    [Fact]
    public async Task Engine_PassesTheTurn_RoundAllFourPlayers()
    {
        var engine = Engine();
        await engine.StartGame(GameType.ChineseCheckers, GameMode.CvC, Difficulty.Easy,
            new BoardConfiguration(ChineseCheckersRules.GridSize, 3) { Players = 4 });

        for (int i = 0; i < 8; i++) await engine.TriggerAiMove();

        Assert.Equal([Player.X, Player.O, Player.P3, Player.P4, Player.X, Player.O, Player.P3, Player.P4], engine.MoveMovers);
        Assert.Equal(Player.X, engine.CurrentPlayer);
    }

    [Fact]
    public async Task Engine_RestoresAMultiPlayerGame_FromItsHistory()
    {
        var engine = Engine();
        var config = new BoardConfiguration(ChineseCheckersRules.GridSize, 3) { Players = 3 };
        await engine.StartGame(GameType.ChineseCheckers, GameMode.CvC, Difficulty.Easy, config);
        for (int i = 0; i < 5; i++) await engine.TriggerAiMove();
        var history = engine.MoveHistory.ToList();

        var copy = Engine();
        await copy.RestoreGame(GameType.ChineseCheckers, GameMode.CvC, Difficulty.Easy, config, history);

        Assert.Equal(engine.Board.Cells, copy.Board.Cells);
        Assert.Equal(Player.P3, copy.CurrentPlayer);
    }

    [Theory]
    [InlineData(2, 1)] [InlineData(2, 2)] [InlineData(2, 3)]
    [InlineData(3, 1)] [InlineData(3, 2)] [InlineData(3, 3)] [InlineData(3, 4)] [InlineData(3, 5)]
    [InlineData(4, 1)] [InlineData(4, 2)] [InlineData(4, 3)]
    [InlineData(6, 1)] [InlineData(6, 2)] [InlineData(6, 3)]
    public async Task ComputerGame_ForSeveralPlayers_Finishes(int players, int seed)
    {
        var engine = Engine(seed);
        await engine.StartGame(GameType.ChineseCheckers, GameMode.CvC, Difficulty.Medium,
            new BoardConfiguration(ChineseCheckersRules.GridSize, 3) { Players = players });

        for (int i = 0; i < 300 * players && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();

        Assert.True(engine.Result.IsWin(), $"Expected a winner, got {engine.Result} after {engine.MoveHistory.Count} moves.");
    }

    [Fact]
    public void PassingMarbles_DoNotCountTowardsSomeoneElsesWin()
    {
        // Six players: X's goal is player 4's home. One X marble plus passing marbles don't win…
        var board = Star(6);
        var goal = ChineseCheckersRules.GoalOf(Player.X, 6);
        board.MakeMove(goal[0], Player.X, PieceType.Pawn);
        foreach (var i in goal.Skip(1)) board.MakeMove(i, Player.P3, PieceType.Pawn);
        var rules = new ChineseCheckersRules();
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));

        // …but player 4's own marbles that never left home don't block X forever.
        Assert.Equal(goal.Order(), ChineseCheckersRules.StartOf(Player.P4, 6).Order());
        foreach (var i in goal.Skip(1)) board.MakeMove(i, Player.P4, PieceType.Pawn);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public void SeatLabels_AreOrdinals()
    {
        Assert.Equal(["Play 1st", "Play 2nd", "Play 3rd", "Play 4th", "Play 5th", "Play 6th"],
            PlayerTurns.InPlay(6).Select(PlayerTurns.SeatLabel));
    }

    [Fact]
    public void CameraOverlay_Reset_ClearsTheCueMessage()
    {
        var overlay = new CameraOverlayManager(Mock.Of<ILogger<CameraOverlayManager>>());
        overlay.SetCueMessage("X (AI) wins. Next game shortly", () => { });
        overlay.Cancel();
        Assert.NotNull(overlay.CueMessage);
        overlay.Reset();
        Assert.Null(overlay.CueMessage);
        overlay.SetCueMessage("O is setting up a fork", () => { });
        overlay.ClearCueMessage();
        Assert.Null(overlay.CueMessage);
    }
}
