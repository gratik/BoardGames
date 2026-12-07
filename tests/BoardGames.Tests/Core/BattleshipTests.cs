using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

public class BattleshipTests
{
    private static readonly BoardConfiguration Config = new(10, 10, 2);
    private static int RandomFleet(int seed) => BattleshipRules.RandomFleetBase + seed;

    /// <summary>A two-grid board with both fleets placed (deterministic seeds).</summary>
    public static Board FleetsPlaced(BattleshipRules rules)
    {
        var board = new Board(Config);
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, RandomFleet(1), BattleshipRules.LayerStart(Player.X), Player.X);
        rules.ExecuteMove(board, RandomFleet(2), BattleshipRules.LayerStart(Player.O), Player.O);
        return board;
    }

    private static int ShipCells(Board board, Player p) =>
        Enumerable.Range(0, board.CellCount).Count(i => board[i] == p && board.GetPiece(i) is not (PieceType.Hit or PieceType.Miss or PieceType.None));

    private static GameEngine CreateEngine(int seed = 7)
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        return new GameEngine(ai, [new TicTacToeRules(), new BattleshipRules(new Random(seed))], Mock.Of<ILogger<GameEngine>>());
    }

    [Fact]
    public void Placement_XPlacesFirst_ThenO_ThenBattle()
    {
        var rules = new BattleshipRules();
        var board = new Board(Config);

        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
        Assert.All(rules.GetValidDestinations(board, -1, Player.X), i => Assert.InRange(i, 0, 99));

        rules.ExecuteMove(board, RandomFleet(3), 0, Player.X);
        Assert.Equal(17, ShipCells(board, Player.X));
        Assert.Empty(rules.GetAvailableMoves(board, Player.X));
        Assert.All(rules.GetValidDestinations(board, -1, Player.O), i => Assert.InRange(i, 100, 199));

        rules.ExecuteMove(board, RandomFleet(4), 100, Player.O);
        // Battle: X fires at O's ocean only.
        Assert.All(rules.GetValidDestinations(board, -1, Player.X), i => Assert.InRange(i, 100, 199));
        Assert.Equal(100, rules.GetValidDestinations(board, -1, Player.X).Count);
    }

    [Fact]
    public void Placement_ClickPlacesNextShipAcross_AndClickingTheBowAgainRotatesIt()
    {
        var rules = new BattleshipRules();
        var board = new Board(Config);

        rules.ExecuteMove(board, -1, 0, Player.X);                 // Carrier across a1–e1
        Assert.All(new[] { 0, 1, 2, 3, 4 }, i => Assert.Equal(PieceType.Carrier, board.GetPiece(i)));

        rules.ExecuteMove(board, -1, 0, Player.X);                 // rotate: now down the first column
        Assert.All(new[] { 0, 10, 20, 30, 40 }, i => Assert.Equal(PieceType.Carrier, board.GetPiece(i)));
        Assert.Equal(PieceType.None, board.GetPiece(1));

        rules.ExecuteMove(board, -1, 8, Player.X);                 // Battleship (4) won't fit across from col 8: goes down
        Assert.All(new[] { 8, 18, 28, 38 }, i => Assert.Equal(PieceType.Battleship, board.GetPiece(i)));
    }

    [Fact]
    public void RandomFleet_IsDeterministicPerSeed_SoReplaysMatch()
    {
        var rules = new BattleshipRules();
        var a = new Board(Config);
        var b = new Board(Config);
        rules.ExecuteMove(a, RandomFleet(42), 0, Player.X);
        rules.ExecuteMove(b, RandomFleet(42), 0, Player.X);

        for (int i = 0; i < a.CellCount; i++) Assert.Equal(a.GetPiece(i), b.GetPiece(i));
    }

    [Fact]
    public void Shots_MarkHitsAndMissesOnTheTargetGrid_AndSinkingEverythingWins()
    {
        var rules = new BattleshipRules();
        var board = FleetsPlaced(rules);

        var oShips = Enumerable.Range(100, 100).Where(i => board[i] == Player.O).ToList();
        var water = Enumerable.Range(100, 100).First(i => board[i] == Player.None);

        rules.ExecuteMove(board, -1, water, Player.X);
        Assert.Equal(PieceType.Miss, board.GetPiece(water));

        foreach (var cell in oShips)
        {
            Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
            rules.ExecuteMove(board, -1, cell, Player.X);
            Assert.Equal(PieceType.Hit, board.GetPiece(cell));
            Assert.Equal(Player.X, board[cell]);
        }
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void Ai_OnlyFiresAtUnshotSquaresOnTheOpponentsGrid(Difficulty difficulty)
    {
        var rules = new BattleshipRules(new Random(1));
        var board = FleetsPlaced(rules);
        var fired = new System.Collections.Generic.HashSet<int>();

        for (int turn = 0; turn < 60 && rules.CheckResult(board) == GameResult.InProgress; turn++)
        {
            int shot = rules.ChooseAiMove(board, Player.O, difficulty)!.Value % 10000;
            Assert.InRange(shot, 0, 99);
            Assert.True(fired.Add(shot), $"fired twice at {shot}");
            rules.ExecuteMove(board, -1, shot, Player.O);
        }
    }

    [Fact]
    public void HardAi_SinksAFleetFasterThanRandomFire()
    {
        int ShotsToWin(Difficulty d)
        {
            var rules = new BattleshipRules(new Random(9));
            var board = FleetsPlaced(rules);
            int shots = 0;
            while (rules.CheckResult(board) == GameResult.InProgress)
            {
                rules.ExecuteMove(board, -1, rules.ChooseAiMove(board, Player.O, d)!.Value % 10000, Player.O);
                shots++;
            }
            return shots;
        }

        Assert.True(ShotsToWin(Difficulty.Hard) < ShotsToWin(Difficulty.Easy));
        Assert.True(ShotsToWin(Difficulty.Hard) <= 70);
    }

    [Fact]
    public async Task Engine_ComputerVsComputer_PlaysAFullGame()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.Battleship, GameMode.CvC, Difficulty.Hard, Config);

        for (int i = 0; i < 250 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();

        Assert.NotEqual(GameResult.InProgress, engine.Result);
    }

    [Fact]
    public async Task Engine_HumanPlayingO_PlacesAfterTheComputersFleet()
    {
        var engine = CreateEngine();
        engine.HumanSide = Player.O;
        await engine.StartGame(GameType.Battleship, GameMode.PvC, Difficulty.Medium, Config);

        Assert.Equal(Player.X, engine.CurrentPlayer);   // computer places first
        await engine.TriggerAiMove();
        Assert.Equal(Player.O, engine.CurrentPlayer);   // now the human's fleet

        await engine.HumanMove(RandomFleet(5), 100);
        Assert.Equal(Player.X, engine.CurrentPlayer);   // battle: X fires first
        Assert.Equal([-1], engine.GetAvailableMoves());
    }
}
