using Bunit;
using BoardGames.App.Components.Game;
using BoardGames.App.Core.Review;

namespace BoardGames.Tests.Components;

public class MoveHistoryReviewTests : BunitContext
{
    private static readonly int[] History = [10000 + 0, 10000 + 4, 10000 + 8];
    private static readonly Dictionary<int, ReviewMark> Marks = new() { [1] = new("??", "Blunder", "b2 let X win with c1. a2 was safe.") };

    [Fact]
    public void FinishedGame_OffersAReview()
    {
        var asked = 0;
        var cut = Render<MoveHistory>(p => p.Add(h => h.History, History).Add(h => h.CanReview, true).Add(h => h.OnReview, () => asked++));
        cut.Find(".review-start").Click();
        Assert.Equal(1, asked);
    }

    [Fact]
    public void Reviewed_MarksTheMove_AndExplainsItWhenReplayed()
    {
        var cut = Render<MoveHistory>(p => p.Add(h => h.History, History).Add(h => h.ReviewMarks, Marks)
            .Add(h => h.ReviewSummary, "1 blunder. Pick a marked move to see why.").Add(h => h.ReplayIndex, 2));

        Assert.Empty(cut.FindAll(".review-start"));
        Assert.Contains("1 blunder", cut.Find(".review-summary").TextContent);
        var mark = Assert.Single(cut.FindAll(".review-mark"));
        Assert.Equal("??", mark.TextContent);
        Assert.Contains("Move 2: Blunder.", cut.Find(".review-note").TextContent);
        Assert.Contains("a2 was safe", cut.Find(".review-note").TextContent);
    }

    [Fact]
    public void Reviewed_NoNote_OnAnUnmarkedMove()
    {
        var cut = Render<MoveHistory>(p => p.Add(h => h.History, History).Add(h => h.ReviewMarks, Marks).Add(h => h.ReplayIndex, 3));
        Assert.Empty(cut.FindAll(".review-note"));
    }
}
