using BoardGames.App.Core.Commentary;

namespace BoardGames.Tests.Core;

public class CommentatorTests
{
    private static string Say(MoveFacts facts) => Commentator.Describe(facts, new Random(3));

    private static MoveFacts Move(string notation = "e4", int number = 5) => new("Ann", "Bob", notation, number);

    [Fact]
    public void AWin_NamesTheWinner_AndWhy()
    {
        var line = Say(Move("Qh7") with { Result = GameResult.XWins, Winner = "Ann", Reason = "checkmate" });
        Assert.Contains("Ann", line);
        Assert.Contains("by checkmate", line);
    }

    [Fact]
    public void ABlunder_ComesBeforeEverythingElse()
    {
        var line = Say(Move() with { LeavesWin = true, Taken = 2, Threatens = true });
        Assert.Contains("Bob", line);
        Assert.Contains("win", line, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Captures_AreCounted()
    {
        for (int seed = 0; seed < 10; seed++)
            Assert.Contains("3 pieces", Commentator.Describe(Move() with { Taken = 3 }, new Random(seed)));
    }

    [Fact]
    public void EveryWording_HasTheMove()
    {
        var all = new[]
        {
            Move(), Move(number: 1), Move() with { Taken = 1 }, Move() with { Taken = 2 }, Move() with { Check = true },
            Move() with { Threatens = true }, Move() with { Threatens = true, Taken = 1 }, Move() with { LeavesWin = true },
            Move() with { Result = GameResult.Draw }, Move() with { Result = GameResult.OWins, Winner = "Bob" },
        };
        foreach (var facts in all)
            for (int seed = 0; seed < 20; seed++)
                Assert.Contains("e4", Commentator.Describe(facts, new Random(seed)));
    }
}
