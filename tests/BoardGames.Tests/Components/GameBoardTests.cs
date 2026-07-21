using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using BoardGames.App.Components.Game;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.Tests.Components;

public class GameBoardTests : BunitContext
{
    private Mock<IGameEngine> CreateEngineMock(
        GameMode mode = GameMode.PvP,
        Player currentPlayer = Player.X,
        GameResult result = GameResult.InProgress)
    {
        var board = new Board();
        var mock = new Mock<IGameEngine>();
        mock.Setup(e => e.Board).Returns(board);
        mock.Setup(e => e.Mode).Returns(mode);
        mock.Setup(e => e.CurrentPlayer).Returns(currentPlayer);
        mock.Setup(e => e.Result).Returns(result);
        mock.Setup(e => e.Rules).Returns(new TicTacToeRules());
        mock.Setup(e => e.GetAvailableMoves()).Returns(new[] { -1 });
        mock.Setup(e => e.GetValidDestinations(-1)).Returns(board.GetAvailableMoves());
        return mock;
    }

    [Fact]
    public void Renders_NineCells()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var engineMock = CreateEngineMock();
        var cut = Render<GameBoard>(p => p
            .Add(b => b.Engine, engineMock.Object));

        Assert.Equal(9, cut.FindAll("button.cell").Count);
    }

    [Fact]
    public void Cells_AreClickable_InPvP_Mode()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var engineMock = CreateEngineMock(GameMode.PvP);
        var cut = Render<GameBoard>(p => p
            .Add(b => b.Engine, engineMock.Object));

        var buttons = cut.FindAll("button.cell");
        Assert.All(buttons, btn => Assert.Equal("false", btn.GetAttribute("aria-disabled")));
    }

    [Fact]
    public void Cells_AreNotClickable_InCvC_Mode()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var engineMock = CreateEngineMock(GameMode.CvC);
        var cut = Render<GameBoard>(p => p
            .Add(b => b.Engine, engineMock.Object));

        var buttons = cut.FindAll("button.cell");
        Assert.All(buttons, btn => Assert.Equal("true", btn.GetAttribute("aria-disabled")));
    }

    [Fact]
    public void Cells_AreClickable_InPvC_WhenXTurn()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var engineMock = CreateEngineMock(GameMode.PvC, Player.X);
        var cut = Render<GameBoard>(p => p
            .Add(b => b.Engine, engineMock.Object));

        var buttons = cut.FindAll("button.cell");
        Assert.All(buttons, btn => Assert.Equal("false", btn.GetAttribute("aria-disabled")));
    }

    [Fact]
    public void Cells_AreNotClickable_InPvC_WhenOTurn()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var engineMock = CreateEngineMock(GameMode.PvC, Player.O);
        var cut = Render<GameBoard>(p => p
            .Add(b => b.Engine, engineMock.Object));

        var buttons = cut.FindAll("button.cell");
        Assert.All(buttons, btn => Assert.Equal("true", btn.GetAttribute("aria-disabled")));
    }

    [Fact]
    public void Clicking_Cell_Fires_OnHumanMove_WithCorrectIndex()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var engineMock = CreateEngineMock(GameMode.PvP);
        int? receivedIndex = null;

        var cut = Render<GameBoard>(p => p
            .Add(b => b.Engine, engineMock.Object)
            .Add(b => b.OnHumanMove, EventCallback.Factory.Create<int>(this, (int idx) => receivedIndex = idx)));

        cut.FindAll("button.cell")[3].Click();

        Assert.Equal(3, receivedIndex);
    }

    [Fact]
    public void WinningCells_HaveCellWinClass_AfterGameEnds()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var board = new Board();
        board.MakeMove(0, Player.X, PieceType.Mark);
        board.MakeMove(1, Player.X, PieceType.Mark);
        board.MakeMove(2, Player.X, PieceType.Mark);

        var mock = new Mock<IGameEngine>();
        mock.Setup(e => e.Board).Returns(board);
        mock.Setup(e => e.Mode).Returns(GameMode.PvP);
        mock.Setup(e => e.CurrentPlayer).Returns(Player.O);
        mock.Setup(e => e.Result).Returns(GameResult.XWins);
        mock.Setup(e => e.Rules).Returns(new TicTacToeRules());
        mock.Setup(e => e.GetAvailableMoves()).Returns(new[] { -1 });
        mock.Setup(e => e.GetValidDestinations(-1)).Returns(board.GetAvailableMoves());

        var cut = Render<GameBoard>(p => p
            .Add(b => b.Engine, mock.Object));

        var cells = cut.FindAll("button.cell");
        Assert.Contains("cell-win", cells[0].ClassList);
        Assert.Contains("cell-win", cells[1].ClassList);
        Assert.Contains("cell-win", cells[2].ClassList);
        Assert.DoesNotContain("cell-win", cells[3].ClassList);
    }
}
