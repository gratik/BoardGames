using Bunit;
using Moq;
using BoardGames.App.Components.Game;
using BoardGames.App.Core.Tutorials;

namespace BoardGames.Tests.Components;

public class TutorialPanelTests : BunitContext
{
    [Fact]
    public void ReadingStep_ShowsProgressTextAndNext()
    {
        var session = new TutorialSession(TutorialCatalog.For(GameType.TicTacToe)!);
        var next = 0;
        var cut = Render<TutorialPanel>(p => p
            .Add(s => s.Session, session)
            .Add(s => s.OnNext, () => next++));

        Assert.Contains($"Step 1 of {session.StepCount}", cut.Find(".tutorial-progress").TextContent);
        Assert.Equal(session.Step.Text, cut.Find(".tutorial-text").TextContent);
        Assert.Single(cut.FindAll(".tutorial-dot.current"));
        cut.Find(".tutorial-next").Click();
        Assert.Equal(1, next);
    }

    [Fact]
    public void MoveStep_ShowsNudgeAndNoNext()
    {
        var session = new TutorialSession(TutorialCatalog.For(GameType.TicTacToe)!);
        session.Advance(new Mock<IGameEngine>().Object);
        session.Allows(-1, 8); // wrong square

        var cut = Render<TutorialPanel>(p => p.Add(s => s.Session, session));

        Assert.Empty(cut.FindAll(".tutorial-next"));
        Assert.NotEmpty(cut.Find(".tutorial-nudge").TextContent);
    }

    [Fact]
    public void Busy_SaysTheOpponentIsMoving()
    {
        var session = new TutorialSession(TutorialCatalog.For(GameType.TicTacToe)!);
        var cut = Render<TutorialPanel>(p => p.Add(s => s.Session, session).Add(s => s.Busy, true));

        Assert.Contains("opponent", cut.Find(".tutorial-wait").TextContent);
        Assert.Empty(cut.FindAll(".tutorial-next"));
    }
}
