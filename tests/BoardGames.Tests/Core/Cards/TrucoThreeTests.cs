using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Cards;
using static BoardGames.App.Core.Services.Cards.TrucoRules;
using static BoardGames.Tests.Core.Cards.CardTestKit;

namespace BoardGames.Tests.Core.Cards;

/// <summary>Uruguay's Truco for three. Seat 0 deals first, so seat 1 is the mano and plays alone against 2 and 0.</summary>
public class TrucoThreeTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private const int Uruguay = 8;
    private readonly TrucoRules rules = new(new Random(333));

    private CardTable Play(CardTable t, params int[] codes)
    {
        foreach (int code in codes)
        {
            Assert.Contains(code, rules.Moves(t));
            rules.Play(t, code);
        }
        return t;
    }

    private static (int, int, int) Scores(CardTable t) => (t.Score(0), t.Score(1), t.Score(2));
    private static void Ended(CardTable t, int dealer, int mano, int last) => Assert.Equal((CardRules.DealStage, (dealer, mano, last)), (t.Stage, Scores(t)));

    /// <summary>The fourth card is gone, the king of clubs is turned up, and these are the hands of seats 0, 1 and 2.</summary>
    private CardTable Hands(params string[] hands)
    {
        var t = Read(Dealt(rules, 3, Uruguay));
        Array.Clear(t.Numbers, FlorHolders, FlorTold + 4 - FlorHolders);
        (t.Numbers[Paid], t.Stage, t.Turn) = (0, PlayCard, t.Leader);
        t.Where[t.Turned] = 0;
        t.Turned = C("KC");
        t.Where[t.Turned] = CardTable.Gone;
        SetHands(t, hands);
        OpenFlor(t);
        return t;
    }

    [Fact]
    public void OnlyUruguaysGameIsForThree()
    {
        var truco = GameCatalog.Get(GameType.Truco);
        for (int v = 0; v < Variants.Length; v++)
        {
            Assert.Equal(v == Uruguay, truco.PlayerCountsFor(v)!.Contains(3));
            Assert.Equal(v == Uruguay, rules.GetAvailableMoves(Board(3, v), Player.X).Count > 0);
        }
    }

    [Fact]
    public void TheManoGetsAFourthCard_AndPutsOneBackUnseen()
    {
        var board = Dealt(rules, 3, Uruguay);
        var t = Read(board);
        Assert.Equal((DiscardStage, 1), (t.Stage, t.Turn));
        Assert.Equal([3, 4, 3], t.Hands.Select(h => h.Count));
        Assert.Equal(40 - 11, t.Stock.Count);
        Assert.Equal(4, rules.GetAvailableMoves(board, Player.O).Count);
        Assert.Empty(rules.GetAvailableMoves(board, Player.X));
        Assert.Contains("Tap the one to put back", rules.DescribePhase(board, Player.O));
        foreach (int card in t.Hands[1].ToArray())
        {
            var before = board.Clone();
            var after = board.Clone();
            int from = CardTable.HandCell(1, t.Hands[1].IndexOf(card));
            int to = Assert.Single(rules.GetValidDestinations(before, from, Player.O));
            rules.ExecuteMove(after, from, to, Player.O);
            var u = Read(after);
            Assert.Equal((3, 0, card), (u.Hands[1].Count, u.Where[card], u.Stock[0]));
            Assert.DoesNotContain(card, u.Hands[1]);
            Assert.True(u.Stage is PlayCard or FlorStage);
            Assert.All(u.Table, c => Assert.Equal(-1, c));
            Assert.Equal("puts a card back unseen", rules.Describe(before, after, from, to, Player.O));
            Assert.Equal(40, u.Hands.SelectMany(h => h).Concat(u.Stock).Append(u.Turned).Distinct().Count());
        }
    }

    [Fact]
    public void AFlorCountsOnlyAfterTheDiscard()
    {
        var t = Read(Dealt(rules, 3, Uruguay));
        t.Turned = C("KC");
        SetHands(t, "4S 5H 6D", "7H 6H 5H 4S", "4D 5S 6C");
        Assert.Equal(DiscardStage, t.Stage);
        var flor = Play(t.Clone(), C("4S"));
        Assert.Equal((FlorStage, 1), (flor.Stage, flor.Turn));
        Assert.Equal((0, 3, 0), Scores(Play(flor, Flor)));
        Assert.Equal(PlayCard, Play(t.Clone(), C("7H")).Stage);
    }

    [Fact]
    public void TheSidesMoveOnWithTheDeal()
    {
        var board = Dealt(rules, 3, Uruguay);
        for (int hand = 0; hand < 6; hand++)
        {
            var t = Read(board);
            Assert.Equal((hand % 3, (hand + 1) % 3), (t.Dealer, Mano(t)));
            Assert.Equal([0, 1, 1], new[] { (hand + 1) % 3, (hand + 2) % 3, hand % 3 }.Select(s => SideOf(t, s)));
            Assert.Contains($"player {(hand + 1) % 3 + 1} plays alone", rules.DescribePhase(board, (Player)(t.Turn + 1), p => $"player {(int)p}"));
            while (t.Stage != CardRules.DealStage) rules.Play(t, t.Stage == DiscardStage ? t.Hands[t.Turn][0] : t.Stage == FlorStage ? rules.Moves(t)[0] : t.Hands[t.Turn][0]);
            t.Save(board);
            if (rules.CheckResult(board) != GameResult.InProgress) return;
            rules.ExecuteMove(board, CardRules.DealFrom + hand, CardTable.StockCell, (Player)(t.Turn + 1));
        }
    }

    [Fact]
    public void ThePairTakesTricksTogether_AndBothScore()
    {
        // The dealer wins one trick for the pair and seat 2 the other.
        var t = Play(Hands("3S 4H 5D", "2S 4D 6C", "4S 3H 5C"), C("2S"), C("4S"), C("3S"));
        Assert.Equal((2, 0), (t.Numbers[Results], t.Turn));
        Play(t, C("4H"), C("4D"), C("3H"));
        Ended(t, 1, 0, 1);
        var board = Board(3, Uruguay);
        t.Save(board);
        Assert.Contains("C and A win 1 each. A 1, B 0, C 1", rules.DescribePhase(board, (Player)(t.Turn + 1), p => "?ABC"[(int)p].ToString()));
        // Equal cards of the pair don't tie.
        t = Play(Hands("3S 4H 5D", "2S 4D 6C", "3D 7H 5C"), C("2S"), C("3D"), C("3S"));
        Assert.Equal((2, 2), (t.Numbers[Results], t.Turn));
    }

    [Fact]
    public void AloneTwoTricksWin_AndTiesAreTheManos()
    {
        var t = Play(Hands("4S 4H 5D", "3S 3D 6C", "4D 7H 5C"), C("3S"), C("4D"), C("4S"), C("3D"), C("7H"), C("4H"));
        Ended(t, 0, 1, 0);
        t = Play(Hands("3H 2H 6S", "3S 2D 6D", "4D 5H 4H"), C("3S"), C("4D"), C("3H"), C("2D"), C("5H"), C("2H"), C("6D"), C("4H"), C("6S"));
        Ended(t, 0, 1, 0);
    }

    [Theory]
    [InlineData(0)] // the mano calls, and the pair answers one after the other
    [InlineData(1)] // seat 2 calls, not to its partner
    [InlineData(2)] // the dealer calls
    public void ACallGoesToTheOtherSide(int caller)
    {
        foreach (int call in new[] { Raise, Envido })
        {
            var t = Hands("4S 5H 6D", "3S 3D 6C", "7D 7H 5C");
            int[] lead = [C("3S"), C("7D")];
            Play(t, lead[..caller]);
            Assert.Equal((1 + caller) % 3, t.Turn);
            Play(t, call);
            Assert.Equal(caller == 0 ? 2 : 1, t.Turn);
            // Raised again it goes back, and never to a partner.
            var again = Play(t.Clone(), call);
            Assert.NotEqual(SideOf(again, t.Turn), SideOf(again, again.Turn));
            Play(t, Refuse);
            if (caller == 0)
            {
                Assert.Equal((call == Raise ? Answer : Compare, 0), (t.Stage, t.Turn));
                Play(t, Refuse);
            }
            Assert.Equal(caller == 0 ? (0, 1, 0) : (1, 0, 1), Scores(t));
            Assert.Equal(call == Raise ? CardRules.DealStage : PlayCard, t.Stage);
            if (call == Envido) Assert.Equal((1 + caller) % 3, t.Turn);
        }
    }

    [Fact]
    public void TheSecondOfThePairMayAccept_AndTrucoPaysBoth()
    {
        var t = Play(Hands("3S 3H 6D", "4S 4D 6C", "7D 7H 5C"), Raise, Refuse, Accept);
        Assert.Equal((PlayCard, 1, 2), (t.Stage, t.Turn, t.Numbers[Worth]));
        Ended(Play(t, C("4S"), C("7D"), C("3S"), C("7H"), C("3H"), C("4D")), 2, 0, 2);
    }

    [Fact]
    public void TheBestEnvidoOfThePairCountsForBoth()
    {
        // 33 for the dealer, 27 for the mano and 5 for seat 2.
        var t = Play(Hands("7S 6S 4D", "5H 2H 6D", "AC 5D 4S"), Envido, Accept);
        Assert.Equal((2, 0, 2), Scores(t));
        Assert.Equal((1, 2), (t.Numbers[Best], t.Numbers[Payee]));
        // The mano wins an equal one.
        t = Play(Hands("7S 6S 4D", "7H 6H 6D", "AC 5D 4S"), Envido, Accept);
        Assert.Equal((0, 2, 0), Scores(t));
    }

    [Fact]
    public void ThePairsFloresCountTogether()
    {
        Assert.Equal((6, 0, 6), Scores(Play(Hands("4S 5S 6S", "4D 5H 6C", "4H 6H 7H"), Flor, Flor)));
        Assert.Equal((3, 0, 3), Scores(Play(Hands("4S 5S 6S", "4D 5H 6C", "4H 5D 7D"), Flor)));
        // Against the lone player's the best one takes 3 in all.
        Assert.Equal((0, 3, 0), Scores(Play(Hands("4S 5S 6S", "7D 5D 6D", "4H 5H 7S"), Flor, Flor, LetStand)));
        Assert.Equal((3, 0, 3), Scores(Play(Hands("7S 5S 6S", "4D 5D 6D", "4H 5H 7D"), Flor, Flor, LetStand)));
    }

    [Fact]
    public void TheHighestScoreFrom40Wins_AndLevelPlayersPlayOn()
    {
        CardTable At(int a, int b, int c, bool pairWins)
        {
            var t = pairWins ? Hands("3S 3H 5D", "4S 4D 6C", "4H 6S 7D") : Hands("4S 4H 5D", "3S 3D 6C", "4D 7H 5C");
            t.SetScore(0, a);
            t.SetScore(1, b);
            t.SetScore(2, c);
            return pairWins ? Play(t, C("4S"), C("4H"), C("3S"), C("3H"), C("4D"), C("6S")) : Play(t, C("3S"), C("4D"), C("4S"), C("3D"), C("7H"), C("4H"));
        }
        GameResult Result(CardTable t) { var b = Board(3, Uruguay); t.Save(b); return rules.CheckResult(b); }
        Assert.Equal(Player.O.WinFor(), Result(At(39, 39, 39, false)));
        Assert.Equal(Player.X.WinFor(), Result(At(40, 10, 39, true)));
        Assert.Equal(Player.P3.WinFor(), Result(At(38, 10, 39, true)));
        var level = At(39, 20, 39, true);
        Assert.Equal((40, 20, 40), Scores(level));
        Assert.Equal(GameResult.InProgress, Result(level));
        // The next deal goes ahead, and the pair, now opponents, can settle it.
        var board = Board(3, Uruguay);
        level.Save(board);
        rules.ExecuteMove(board, CardRules.DealFrom + 3, CardTable.StockCell, (Player)(level.Turn + 1));
        Assert.Equal(DiscardStage, Read(board).Stage);
        Assert.Null(rules.DescribeResult(board, p => p.ToString()));
    }

    [Fact]
    public void AFaltaEnvidoIsWorthWhatTheLeaderNeeds()
    {
        var t = Hands("4S 5H 6D", "3S 3D 6C", "7D 7H 5C");
        t.SetScore(2, 31);
        Play(t, Falta);
        Assert.Equal(9, t.Numbers[Offer]);
        t = Hands("4S 5H 6D", "3S 3D 6C", "7D 7H 5C");
        t.SetScore(0, 41);
        t.SetScore(2, 41);
        Assert.Equal(1, Play(t, Falta).Numbers[Offer]);
    }

    [Fact]
    public void RandomGamesEnd_AndTheScoresAddUp()
    {
        for (int game = 0; game < 200; game++)
        {
            var luck = new Random(game);
            var board = Board(3, Uruguay);
            rules.InitializeBoard(board);
            for (int steps = 0; rules.CheckResult(board) == GameResult.InProgress; steps++)
            {
                Assert.True(steps < 5000);
                var t = Read(board);
                var who = (Player)(t.Turn + 1);
                var moves = rules.GetAvailableMoves(board, who).SelectMany(from => rules.GetValidDestinations(board, from, who).Select(to => (from, to))).ToList();
                if (t.Stage != CardRules.DealStage) Assert.Equal(rules.Moves(t).Count, moves.Count);
                var (f, d) = t.Stage == CardRules.DealStage ? (CardRules.DealFrom + luck.Next(CardRules.Seeds), CardTable.StockCell) : moves[luck.Next(moves.Count)];
                rules.ExecuteMove(board, f, d, who);
                var after = Read(board);
                if (t.Stage == CardRules.DealStage) { Assert.Equal(Scores(t), Scores(after)); continue; }
                int[] won = [.. Enumerable.Range(0, 3).Select(s => after.Score(s) - t.Score(s))];
                int mano = Mano(t);
                Assert.Equal(won[(mano + 1) % 3], won[(mano + 2) % 3]); // partners score alike
                Assert.All(won, w => Assert.True(w >= 0));
            }
        }
    }

    [Fact]
    public void TheComputerPlaysWholeGames_WithoutLookingAtHiddenCards()
    {
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
            for (int game = 0; game < 10; game++)
            {
                var luck = new Random(100 * game);
                var board = Board(3, Uruguay);
                rules.InitializeBoard(board);
                for (int steps = 0; rules.CheckResult(board) == GameResult.InProgress; steps++)
                {
                    Assert.True(steps < 5000);
                    var t = Read(board);
                    if (t.Stage == CardRules.DealStage)
                    {
                        rules.ExecuteMove(board, CardRules.DealFrom + luck.Next(CardRules.Seeds), CardTable.StockCell, (Player)(t.Turn + 1));
                        continue;
                    }
                    int seed = luck.Next();
                    int code = rules.Decide(t, level, new Random(seed));
                    Assert.Contains(code, rules.Moves(t));
                    var other = t.Clone();
                    var hidden = CardRules.Shuffle(Enumerable.Range(0, 3).Where(s => s != t.Turn).SelectMany(s => t.Hands[s]).Concat(t.Stock), luck);
                    for (int s = 0; s < 3; s++)
                        if (s != t.Turn)
                            for (int k = 0; k < other.Hands[s].Count; k++) { other.Hands[s][k] = hidden[^1]; hidden.RemoveAt(hidden.Count - 1); }
                    for (int k = 0; k < other.Stock.Count; k++) other.Stock[k] = hidden[k];
                    Assert.Equal(code, rules.Decide(other, level, new Random(seed)));
                    rules.Play(t, code);
                    t.Save(board);
                }
            }
    }

    [Theory]
    [InlineData(Difficulty.Medium, Difficulty.Easy, 1900)]
    [InlineData(Difficulty.Hard, Difficulty.Easy, 1900)]
    public void AStrongerPlayerWinsMoreThanAThird(Difficulty strong, Difficulty weak, int least)
    {
        const int Games = 4500;
        int won = 0;
        Parallel.For(0, Games, new ParallelOptions { MaxDegreeOfParallelism = 4 }, game =>
        {
            var luck = new Random(9000 + game / 3);
            var play = new TrucoRules(new Random(1));
            var t = new CardTable(3, Uruguay);
            for (int steps = 0; steps < 20_000; steps++)
            {
                if (t.Stage != CardRules.DealStage) { play.Play(t, play.Decide(t, t.Turn == game % 3 ? strong : weak, luck)); continue; }
                int top = Enumerable.Range(0, 3).Max(t.Score);
                if (top >= 40 && Enumerable.Range(0, 3).Count(s => t.Score(s) == top) == 1) { if (t.Score(game % 3) == top) Interlocked.Increment(ref won); return; }
                play.DealFromSeed(t, luck.Next(CardRules.Seeds));
            }
            Assert.Fail("A game doesn't end.");
        });
        output.WriteLine($"{strong} against two {weak}: {won} of {Games}");
        Assert.True(won > least, $"{won} of {Games}");
    }
}
