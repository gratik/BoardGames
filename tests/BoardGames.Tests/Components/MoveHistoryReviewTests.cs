using Bunit;
using BoardGames.App.Components.Game;
using BoardGames.App.Core.Review;

namespace BoardGames.Tests.Components;

public class MoveHistoryReviewTests : BunitContext
{
    private static readonly int[] History = [10000 + 0, 10000 + 4, 10000 + 8];
    private static readonly Dictionary<int, ReviewMark> Marks = new() { [1] = new("??", "Blunder", "b2 let X win with c1. a2 was safe.") };

    [Theory]
    [InlineData(0, "0 moves")]
    [InlineData(1, "1 move")]
    [InlineData(2, "2 moves")]
    public void MoveCount_UsesSingularAndPlural(int count, string text)
    {
        var history = Enumerable.Repeat(10000, count).ToArray();
        var cut = Render<MoveHistory>(p => p.Add(h => h.History, history));

        Assert.Equal(text, cut.Find(".history-count").TextContent);
    }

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

    [Fact]
    public void ReplayedMistake_OffersToTryAgainFromThere()
    {
        int? from = null;
        var cut = Render<MoveHistory>(p => p.Add(h => h.History, History).Add(h => h.ReviewMarks, Marks).Add(h => h.ReplayIndex, 2)
            .Add(h => h.CanTryAgainFrom, i => i == 1).Add(h => h.OnTryAgain, (int i) => from = i));

        cut.Find(".review-retry").Click();

        Assert.Equal(1, from);
    }

    [Fact]
    public void NoTryAgain_WhenTheGameCannotGoBack()
    {
        var cut = Render<MoveHistory>(p => p.Add(h => h.History, History).Add(h => h.ReviewMarks, Marks).Add(h => h.ReplayIndex, 2)
            .Add(h => h.CanTryAgainFrom, _ => false));
        Assert.Empty(cut.FindAll(".review-retry"));
    }

    [Fact]
    public void Retrying_SaysWhatWentWrong_AndThatItDoesNotCount()
    {
        var cut = Render<MoveHistory>(p => p.Add(h => h.History, History).Add(h => h.RetryNote, "Last time, b2 let X win with c1. Find a move that stops it."));
        var note = cut.Find(".review-retrying").TextContent;
        Assert.Contains("Find a move that stops it", note);
        Assert.Contains("won't count", note);
    }
}
