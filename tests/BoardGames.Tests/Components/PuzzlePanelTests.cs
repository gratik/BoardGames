using Bunit;
using Moq;
using BoardGames.App.Components.Game;
using BoardGames.App.Core.Puzzles;

namespace BoardGames.Tests.Components;

public class PuzzlePanelTests : BunitContext
{
    private static PuzzleSession Chess(int index = 0) => new(PuzzleCatalog.For(GameType.Chess), index);

    private static Mock<IGameEngine> Engine(GameResult result, Player mover, Player toMove)
    {
        var engine = new Mock<IGameEngine>();
        engine.Setup(e => e.Result).Returns(result);
        engine.Setup(e => e.CurrentPlayer).Returns(toMove);
        var setup = PuzzleCatalog.For(GameType.Chess)[0].Setup.Count;
        engine.Setup(e => e.MoveMovers).Returns([.. Enumerable.Repeat(Player.X, setup), mover]);
        return engine;
    }

    [Fact]
    public void Playing_ShowsGoalProgressAndHint()
    {
        var session = Chess();
        var hints = 0;
        var cut = Render<PuzzlePanel>(p => p.Add(h => h.Session, session).Add(h => h.OnHint, () => hints++));

        Assert.Contains(session.Puzzle.Goal, cut.Markup);
        Assert.Contains($"Puzzle 1 of {session.Set.Count}", cut.Find(".puzzle-progress").TextContent);
        cut.Find(".puzzle-hint").Click();
        Assert.Equal(1, hints);
    }

    [Fact]
    public void Solved_ShowsExplanationAndNext()
    {
        var session = Chess();
        session.Update(Engine(GameResult.XWins, Player.X, Player.O).Object);

        var cut = Render<PuzzlePanel>(p => p.Add(h => h.Session, session));

        Assert.Contains("Solved", cut.Find(".puzzle-verdict").TextContent);
        Assert.Contains(session.Puzzle.Explanation, cut.Markup);
        Assert.NotEmpty(cut.FindAll(".puzzle-next"));
        Assert.Empty(cut.FindAll(".puzzle-hint"));
    }

    [Fact]
    public void Failed_OffersRetryAndSolution()
    {
        var session = Chess();
        session.Update(Engine(GameResult.InProgress, Player.X, Player.O).Object); // used the only move, no mate

        var cut = Render<PuzzlePanel>(p => p.Add(h => h.Session, session));

        Assert.Equal(PuzzleStatus.Failed, session.Status);
        Assert.NotEmpty(cut.FindAll(".puzzle-retry"));
        Assert.NotEmpty(cut.FindAll(".puzzle-solution"));
    }

    [Fact]
    public void SolvedPuzzles_AreTicked()
    {
        var session = Chess(1);
        var cut = Render<PuzzlePanel>(p => p
            .Add(h => h.Session, session)
            .Add(h => h.Solved, new HashSet<string> { session.Set[0].Id }));

        var picks = cut.FindAll(".puzzle-pick");
        Assert.Contains("solved", picks[0].ClassName);
        Assert.Equal("✓", picks[0].TextContent);
        Assert.Contains("current", picks[1].ClassName);
    }
}
