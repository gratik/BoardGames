using Bunit;
using BoardGames.App.Components.Dialogs;
using BoardGames.App.ViewModels;

namespace BoardGames.Tests.Components;

public class StartDialogTests : BunitContext
{
    public StartDialogTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    private static string[] Choices(IRenderedComponent<StartDialog> cut) =>
        cut.FindAll(".start-choice").Select(c => c.GetAttribute("data-choice")!).ToArray();

    [Fact]
    public void OffersEveryWayToPlay_AndReportsTheChoice()
    {
        StartChoice? chosen = null;
        var cut = Render<StartDialog>(p => p.Add(d => d.Game, GameType.Chess).Add(d => d.HasLesson, true).Add(d => d.CanPlayOnline, true)
            .Add(d => d.OnChoose, (StartChoice c) => chosen = c));
        Assert.Equal(["Learn", "Computer", "Friend", "Online"], Choices(cut));
        cut.Find("[data-choice=Friend]").Click();
        Assert.Equal(StartChoice.Friend, chosen);
    }

    [Fact]
    public void Patience_OffersOnlyTheLessonAndPlay()
    {
        var cut = Render<StartDialog>(p => p.Add(d => d.Game, GameType.Klondike).Add(d => d.HasLesson, true).Add(d => d.CanPlayOnline, true));
        Assert.Equal(["Learn", "Computer"], Choices(cut));
        Assert.DoesNotContain("computer", cut.Find(".start-choices").TextContent);
    }

    [Fact]
    public void EscapeAndTheCross_Close_AndAnotherShowsOnlyForASurprise()
    {
        int closed = 0, another = 0;
        var cut = Render<StartDialog>(p => p.Add(d => d.Game, GameType.Chess).Add(d => d.OnCancel, () => closed++));
        Assert.Empty(cut.FindAll(".start-another"));
        cut.Find(".start-dialog").KeyDown("Escape");
        cut.Find(".start-close").Click();
        Assert.Equal(2, closed);
        cut.Render(p => p.Add(d => d.OnAnother, () => another++));
        cut.Find(".start-another").Click();
        Assert.Equal(1, another);
    }
}
