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
}
