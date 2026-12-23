using BoardGames.App.Components.Game;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Quiz;
using BoardGames.App.Core.Services;
using Bunit;
using Xunit;
using static BoardGames.App.Core.Services.KnowYourOnionsRules;

namespace BoardGames.Tests.Components;

public class ShowPanelTests : BunitContext
{
    private readonly KnowYourOnionsRules _rules = new(new Random(3));
    private readonly List<(int From, int To)> _moves = [];

    private Board Show(int players = 2, int variant = 0, int hostMoves = 2)
    {
        var board = new Board(new BoardConfiguration(KnowYourOnionsRules.Size, 3, 1) { Players = players, Variant = variant });
        _rules.InitializeBoard(board);
        for (int k = 0; k < hostMoves; k++)
        {
            var next = k == 0 ? (From: StartFrom + 9, To: TurnCell) : (_rules.NextHostMove(board, _ => null)!.Value.From, _rules.NextHostMove(board, _ => null)!.Value.To);
            _rules.ExecuteMove(board, next.Item1, next.Item2, board[TurnCell]);
        }
        return board;
    }

    private IRenderedComponent<ShowPanel> Panel(Board board, params Player[] seats) => Render<ShowPanel>(p => p
        .Add(x => x.Board, board).Add(x => x.Seats, seats).Add(x => x.Turn, 2)
        .Add(x => x.NameOf, s => $"Player {(int)s}").Add(x => x.ColourOf, _ => "#123456")
        .Add(x => x.OnMove, m => _moves.Add(m)));

    [Fact]
    public void BeforeTheShow_ThereIsOnlyTheStartButton()
    {
        var panel = Panel(Show(hostMoves: 0), Player.X);
        panel.Find(".show-go").Click();
        Assert.InRange(Assert.Single(_moves).From, StartFrom, StartFrom + Seeds - 1);
        Assert.Empty(panel.FindAll(".show-buzzer"));
    }

    [Fact]
    public void OnASharedScreen_EachPlayerHasABuzzerAndAKey()
    {
        var panel = Panel(Show(3), Player.X, Player.O, Player.P3);
        var buzzers = panel.FindAll(".show-buzzer");
        Assert.Equal(["q", "p", "z"], buzzers.Select(b => b.GetAttribute("data-key")!));
        Assert.All(panel.FindAll(".show-choice"), c => Assert.True(c.HasAttribute("disabled"))); // buzz first
        buzzers[1].Click();
        Assert.Equal((BuzzFrom(Player.O, 0), PodiumCell(Player.O)), Assert.Single(_moves));
    }

    [Fact]
    public void OnlyThePageOfWhoeverBuzzedCanAnswer()
    {
        var board = Show();
        _rules.ExecuteMove(board, BuzzFrom(Player.O, 5), PodiumCell(Player.O), board[TurnCell]);
        Assert.All(Panel(board, Player.X).FindAll(".show-choice"), c => Assert.True(c.HasAttribute("disabled")));

        var mine = Panel(board, Player.O);
        Assert.Empty(mine.FindAll(".show-right")); // nothing gives the answer away
        mine.FindAll(".show-choice")[2].Click();
        Assert.Equal((-1, FirstChoiceCell + 2), Assert.Single(_moves));
    }

    [Fact]
    public void PassingTheOnion_AsksWhoTo()
    {
        var panel = Panel(Show(3), Player.X);
        panel.Find(".show-pass button").Click();
        panel.FindAll(".show-pass button")[1].Click();
        Assert.Equal((PassFrom + 1, PodiumCell(Player.P3)), Assert.Single(_moves));
    }

    [Fact]
    public void AfterTheQuestion_TheAnswerAndTheFactAreShown()
    {
        var board = Show(hostMoves: 3); // nobody buzzed
        var panel = Panel(board, Player.X);
        Assert.Contains(QuestionNow(board)!.Choices.Single(c => c.Right).Text, panel.Find(".show-right").TextContent);
        Assert.Contains(QuestionNow(board)!.Fact, panel.Find(".show-fact").TextContent);
        Assert.Contains(QuestionNow(board)!.Silence, panel.Find(".show-monty").TextContent);
    }

    [Fact]
    public void SomeoneWatching_HasNoButtonsToPress()
    {
        var panel = Panel(Show());
        Assert.Empty(panel.FindAll(".show-buzzer, .show-go, .show-pass"));
    }
}
