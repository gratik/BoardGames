using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Strategies;
using BoardGames.App.ViewModels;
using BoardGames.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Moq;

namespace BoardGames.Tests.ViewModels;

/// <summary>A move the rules offer but then refuse, in the middle of making it, must not end the page or leave half a move.</summary>
public class HomeViewModelFailedMoveTests
{
    /// <summary>Stands in for Yacht: a click on cell 1 or the button changes the board and fails; cell 2 is a good move.</summary>
    private sealed class FaultyRules(Exception fault) : IGameRules, IGameActions
    {
        public static readonly GameAction Button = new("Break", 100_000, 3);
        public GameType Type => GameType.Yacht;
        public void InitializeBoard(Board board) { }
        public GameResult CheckResult(Board board, Player playerToMove = Player.None) => GameResult.InProgress;
        public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => [-1];
        public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) => from == -1 ? [1, 2] : from == Button.From ? [Button.To] : [];
        public IReadOnlyList<GameAction> GetActions(Board board, Player player) => [Button];
        public void ExecuteMove(Board board, int from, int to, Player player)
        {
            board.MakeMove(0, player, PieceType.Pawn);
            if (to != 2) throw fault;
        }
        public int HeuristicEvaluate(Board board, Player maximizer) => 0;
        public int[]? GetWinningLine(Board board) => null;
        public int GetPointers(int index) => 0;
    }

    private readonly Mock<ILogger<HomeViewModel>> _logger = new();

    private static GameEngine Engine(Exception fault) =>
        new(new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]),
            [new TicTacToeRules(), new FaultyRules(fault)], Mock.Of<ILogger<GameEngine>>());

    private async Task<HomeViewModel> Start(GameEngine engine)
    {
        var vm = new HomeViewModel(engine, new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]), Mock.Of<IStatsService>(),
            new FakeBrowser().Storage, Mock.Of<IJSRuntime>(), _logger.Object, Mock.Of<ILogger<CvcScheduler>>(), Mock.Of<ILogger<CameraOverlayManager>>());
        await vm.InitializeAsync();
        await vm.HandleGameTypeChangedAsync(GameType.Yacht);
        await vm.HandleModeChangedAsync(GameMode.PvP);
        return vm;
    }

    public static TheoryData<Exception> Faults() => [new InvalidOperationException("x"), new ArgumentException("x"), new ArgumentOutOfRangeException("x")];

    [Theory, MemberData(nameof(Faults))]
    public async Task AClickThatFails_IsTakenBack_AndTheGameGoesOn(Exception fault)
    {
        var engine = Engine(fault);
        var vm = await Start(engine);
        await vm.HandleHumanMoveAsync(1);
        await FailsCleanlyThenPlaysOn(engine, vm);
    }

    [Theory, MemberData(nameof(Faults))]
    public async Task AButtonThatFails_IsTakenBack_AndTheGameGoesOn(Exception fault)
    {
        var engine = Engine(fault);
        var vm = await Start(engine);
        await vm.PerformActionAsync(FaultyRules.Button);
        await FailsCleanlyThenPlaysOn(engine, vm);
    }

    private async Task FailsCleanlyThenPlaysOn(GameEngine engine, HomeViewModel vm)
    {
        Assert.Equal(Player.None, engine.Board[0]);
        Assert.Empty(engine.MoveHistory);
        Assert.Equal(Player.X, engine.CurrentPlayer);
        Assert.Contains("isn't possible now", vm.MoveProblem);
        Assert.Equal(vm.MoveProblem, vm.Announcement);
        Assert.Null(vm.SelectedSourceIndex);
        _logger.Verify(l => l.Log(LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.IsAny<Exception>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once());

        await vm.HandleHumanMoveAsync(2);
        Assert.Equal(Player.X, engine.Board[0]);
        Assert.Single(engine.MoveHistory);
        Assert.Equal(Player.O, engine.CurrentPlayer);
        Assert.Null(vm.MoveProblem);
    }

    [Fact]
    public async Task ANewGame_ForgetsTheFailedMove()
    {
        var engine = Engine(new InvalidOperationException("x"));
        var vm = await Start(engine);
        await vm.HandleHumanMoveAsync(1);
        await vm.StartNewGameAsync();
        Assert.Null(vm.MoveProblem);
    }

    [Fact]
    public async Task OtherErrors_AreNotSwallowed_ButTheBoardGoesBackAllTheSame()
    {
        var engine = Engine(new NullReferenceException());
        var vm = await Start(engine);
        await Assert.ThrowsAsync<NullReferenceException>(() => vm.PerformActionAsync(FaultyRules.Button));
        Assert.Equal(Player.None, engine.Board[0]);
        Assert.Empty(engine.MoveHistory);
    }

    [Fact]
    public async Task InARoom_TheTableGoesOnToo()
    {
        var engine = Engine(new InvalidOperationException("x"));
        await engine.StartGame(GameType.Yacht, GameMode.Online, Difficulty.Easy, new BoardConfiguration(14, 14) { Players = 2 });
        using var room = new OnlineRoom("YAC", Mock.Of<IServiceScope>(), engine, 2);
        for (int i = 1; i <= 2; i++) room.SeatKey((Player)i, $"key{i}", $"name{i}", $"tab{i}");
        await Assert.ThrowsAsync<InvalidOperationException>(() => room.MoveAsync(Player.X, -1, 1));
        Assert.Equal(Player.None, engine.Board[0]);
        Assert.True(await room.MoveAsync(Player.X, -1, 2));
    }

    /// <summary>Yacht again: the computer always picks cell 1, which fails. Of its other moves, cell 2 works if <paramref name="other"/>.</summary>
    private sealed class FaultyComputer(bool other) : IGameRules, IGameActions, IAiMoveProvider
    {
        public GameType Type => GameType.Yacht;
        public void InitializeBoard(Board board) { }
        public GameResult CheckResult(Board board, Player playerToMove = Player.None) => GameResult.InProgress;
        public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => [-1];
        public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) => from == -1 ? [1, 2] : [3];
        public IReadOnlyList<GameAction> GetActions(Board board, Player player) => [new("Break", 100_000, 3)];
        public void ExecuteMove(Board board, int from, int to, Player player)
        {
            board.MakeMove(0, player, PieceType.Pawn);
            if (to != 2 || player == Player.O && !other) throw new IndexOutOfRangeException();
        }
        public int? ChooseAiMove(Board board, Player player, Difficulty difficulty) => 1;
        public int HeuristicEvaluate(Board board, Player maximizer) => 0;
        public int[]? GetWinningLine(Board board) => null;
        public int GetPointers(int index) => 0;
    }

    private readonly Mock<ILogger<GameEngine>> _engineLogger = new();

    private GameEngine ComputerEngine(bool other, bool standsIn = true) =>
        new(new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]),
            [new TicTacToeRules(), new FaultyComputer(other)], _engineLogger.Object) { StandsIn = standsIn };

    private List<string> Errors() => [.. _engineLogger.Invocations.Where(i => Equals(i.Arguments[0], LogLevel.Error)).Select(i => i.Arguments[2]?.ToString() ?? "")];

    private static readonly BoardConfiguration Two = new(14, 14) { Players = 2, Variant = 1 };

    [Fact]
    public async Task InTests_AComputersIllegalMoveStillFails()
    {
        Assert.False(GameEngine.StandsInByDefault);
        var engine = ComputerEngine(other: true, standsIn: GameEngine.StandsInByDefault);
        await engine.StartGame(GameType.Yacht, GameMode.CvC, Difficulty.Medium, Two);
        await Assert.ThrowsAsync<IndexOutOfRangeException>(engine.TakeComputerTurn);
        Assert.Empty(engine.MoveHistory);
        // The weekly check plays with this one, which never stands in.
        engine.StandsIn = true;
        await Assert.ThrowsAsync<IndexOutOfRangeException>(engine.TriggerAiMove);
        Assert.Empty(engine.MoveHistory);
    }

    [Fact]
    public async Task AComputersFailedMove_IsReplacedByAnother_AndLogged()
    {
        var engine = ComputerEngine(other: true);
        await engine.StartGame(GameType.Yacht, GameMode.PvC, Difficulty.Medium, Two);
        await engine.HumanMove(-1, 2);
        Assert.True(await engine.TakeComputerTurn());
        Assert.Equal([2, 2], engine.MoveHistory);
        Assert.False(engine.ComputerStuck);
        Assert.Equal("The computer's move failed. Yacht, rule set 1, 2 players, Medium, moves 2", Assert.Single(Errors()));
    }

    [Fact]
    public async Task AComputerWithNoMoveThatWorks_SaysSo_UntilAnUndoOrANewGame()
    {
        var engine = ComputerEngine(other: false);
        await engine.StartGame(GameType.Yacht, GameMode.PvC, Difficulty.Medium, Two);
        await engine.HumanMove(-1, 2);
        Assert.False(await engine.TakeComputerTurn());
        Assert.True(engine.ComputerStuck);
        Assert.Single(engine.MoveHistory);
        Assert.Equal(2, Errors().Count);
        await engine.UndoMove();
        Assert.False(engine.ComputerStuck);
        await engine.HumanMove(-1, 2);
        Assert.False(await engine.TakeComputerTurn());
        await engine.StartGame(GameType.Yacht, GameMode.PvC, Difficulty.Medium, Two);
        Assert.False(engine.ComputerStuck);
    }

    /// <summary>Yacht again: the computer's own move always fails, cell 1 only turns a die over and back, and cell 2 ends the turn.</summary>
    private sealed class Toggling : IGameRules, IAiMoveProvider
    {
        public GameType Type => GameType.Yacht;
        public void InitializeBoard(Board board) { }
        public GameResult CheckResult(Board board, Player playerToMove = Player.None) => board.GetCount(2) > 0 ? GameResult.Draw : GameResult.InProgress;
        public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => [-1];
        public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) => [1, 2];
        public void ExecuteMove(Board board, int from, int to, Player player)
        {
            if (to == 5) throw new InvalidOperationException();
            board.SetCount(to, 1 - board.GetCount(to));
        }
        public int? ChooseAiMove(Board board, Player player, Difficulty difficulty) => 5;
        public int HeuristicEvaluate(Board board, Player maximizer) => 0;
        public int[]? GetWinningLine(Board board) => null;
        public int GetPointers(int index) => 0;
    }

    [Fact]
    public async Task AStandIn_DoesntRepeatTheSameMoveForEver()
    {
        var engine = new GameEngine(new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]),
            [new TicTacToeRules(), new Toggling()], _engineLogger.Object) { StandsIn = true };
        await engine.StartGame(GameType.Yacht, GameMode.CvC, Difficulty.Medium, Two);
        for (int i = 0; i < 200 && engine.Result == GameResult.InProgress; i++) Assert.True(await engine.TakeComputerTurn());
        Assert.Equal(GameResult.Draw, engine.Result);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OnThePage_TheGameGoesOn_OrThePlayerIsTold(bool other)
    {
        var engine = ComputerEngine(other);
        var vm = await Start(engine);
        await vm.HandleModeChangedAsync(GameMode.PvC);
        await vm.HandleHumanMoveAsync(2);
        Assert.True(await Eventually(() => other ? engine.MoveHistory.Count == 2 : vm.MoveProblem is not null && !vm.IsAiThinking));
        if (other) Assert.Null(vm.MoveProblem);
        else
        {
            Assert.Equal("The computer can't move. Undo or start a new game.", vm.MoveProblem);
            Assert.Equal(vm.MoveProblem, vm.Announcement);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InARoom_TheComputersSeatGoesOn_OrStops(bool other)
    {
        var engine = ComputerEngine(other);
        await engine.StartGame(GameType.Yacht, GameMode.Online, Difficulty.Medium, Two);
        using var room = new OnlineRoom("YAC", Mock.Of<IServiceScope>(), engine, 2, Difficulty.Medium) { ComputerDelay = TimeSpan.Zero };
        room.SeatKey(Player.X, "key", "a name nobody may log", "tab");
        Assert.True(room.FillWithComputers(Player.X));
        int told = 0;
        room.SeatsChanged += () => told++;
        Assert.True(await room.MoveAsync(Player.X, -1, 2));
        Assert.True(await Eventually(() => other ? engine.MoveHistory.Count >= 2 : engine.ComputerStuck && told > 0));
        await Task.Delay(100); // a stuck computer mustn't keep trying
        Assert.Equal(other ? 1 : 2, Errors().Count);
        Assert.DoesNotContain(Errors(), e => e.Contains("nobody"));
    }

    private static async Task<bool> Eventually(Func<bool> done)
    {
        for (int i = 0; i < 500 && !done(); i++) await Task.Delay(20);
        return done();
    }
}
