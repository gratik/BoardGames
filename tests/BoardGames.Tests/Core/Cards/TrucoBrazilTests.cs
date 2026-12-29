using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Cards;
using static BoardGames.Tests.Core.Cards.CardTestKit;
using static BoardGames.App.Core.Services.Cards.TrucoRules;

namespace BoardGames.Tests.Core.Cards;

/// <summary>Brazil's Truco Paulista: trumps from a card turned up, stakes to 12, and the hands played at 11. Seat 0 deals first.</summary>
public class TrucoBrazilTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private const int Brazil = 6, Mineiro = 7;
    private readonly TrucoRules rules = new(new Random(612));

    private CardTable Play(CardTable t, params int[] codes)
    {
        foreach (int code in codes)
        {
            Assert.Contains(code, rules.Moves(t));
            rules.Play(t, code);
        }
        return t;
    }

    /// <summary>A hand dealt at this score, with a seven turned up (so horses are trumps) and these cards.</summary>
    private CardTable Deal(int players = 2, int first = 0, int second = 0, params string[] hands)
    {
        var board = Board(players, Brazil);
        rules.InitializeBoard(board);
        Arrange(board, t => { t.SetScore(0, first); t.SetScore(1, second); });
        rules.ExecuteMove(board, CardRules.DealFrom + 7, CardTable.StockCell, Player.X);
        var t = Read(board);
        if (hands.Length == 0) return t;
        t.Turned = C("7S");
        SetHands(t, hands);
        return t;
    }

    [Theory]
    [InlineData("4", "5")]
    [InlineData("5", "6")]
    [InlineData("6", "7")]
    [InlineData("7", "Q")]
    [InlineData("Q", "J")]
    [InlineData("J", "K")]
    [InlineData("K", "A")]
    [InlineData("A", "2")]
    [InlineData("2", "3")]
    [InlineData("3", "4")]
    public void TheNextRankUpIsTrumps(string vira, string trump)
    {
        var t = Deal();
        t.Turned = C(vira + "D");
        var expected = "4 5 6 7 Q J K A 2 3".Split(' ').Where(r => r != trump).Select(r => $"{r}S {r}H {r}D {r}C")
            .Concat([trump + "D", trump + "S", trump + "H", trump + "C"]).ToList();
        var ranks = expected.Select(group => Assert.Single(Pack(group).Select(c => Rank(t, c)).Distinct())).ToList();
        Assert.Equal(ranks.OrderBy(r => r), ranks);
        Assert.Equal(13, ranks.Distinct().Count());
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void TheViraIsShown_HeldByNobody_AndStaysUntilTheNextDeal(int players)
    {
        for (int seed = 0; seed < 60; seed++)
        {
            var t = Read(Dealt(rules, players, Brazil, seed));
            int vira = t.Turned;
            Assert.Equal(40, t.Hands.SelectMany(h => h).Concat(t.Stock).Append(vira).Distinct().Count());
            Assert.All(t.Hands, h => Assert.Equal(3, h.Count));
            Assert.Equal((PlayCard, 1), (t.Stage, t.Turn));
            while (t.Stage != CardRules.DealStage)
            {
                Play(t, t.Hands[t.Turn][0]);
                Assert.Equal(vira, t.Turned);
            }
        }
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void EveryTrickSequence(int seats)
    {
        for (int pattern = 0; pattern < 27; pattern++)
        {
            int[] wins = [pattern % 3, pattern / 3 % 3, pattern / 9];
            string Card(int seat, int k) => $"{(wins[k] == 0 || wins[k] == seat % 2 + 1 ? "K" : "4")}{"SHDC"[seat]}";
            var t = Deal(seats, 0, 0, [.. Enumerable.Range(0, seats).Select(s => string.Join(' ', Enumerable.Range(0, 3).Select(k => Card(s, k))))]);
            int decided = wins[0] > 0 && wins[1] == wins[0] ? wins[0] : wins[0] == 0 ? wins[1] : wins[1] == 0 ? wins[0] : 0;
            int lead = 1;
            for (int k = 0; k < (decided > 0 ? 2 : 3); k++)
            {
                Assert.Equal((PlayCard, lead), (t.Stage, t.Turn));
                for (int j = 0; j < seats; j++) Play(t, t.Hands[t.Turn][0]);
                if (wins[k] != 0 && lead % 2 + 1 != wins[k]) lead = t.Next(lead);
            }
            int winner = decided > 0 ? decided : wins[2] > 0 ? wins[2] : wins[0];
            Assert.Equal(CardRules.DealStage, t.Stage);
            Assert.Equal((winner == 1 ? 1 : 0, winner == 2 ? 1 : 0), (t.Score(0), t.Score(1)));
        }
    }

    [Fact]
    public void TheHandIsWorth1_3_6_9_12_AndARefusalPaysTheStakeBefore()
    {
        int[] stakes = [1, 3, 6, 9, 12];
        for (int calls = 1; calls <= 4; calls++)
        {
            // Seat 1 leads and calls first; each call answers the one before.
            var refused = Play(Deal(), [.. Enumerable.Repeat(Raise, calls), Refuse]);
            Assert.Equal(stakes[calls - 1], refused.Score(calls % 2));
            Assert.Equal(0, refused.Score(1 - calls % 2));

            var accepted = Play(Deal(2, 0, 0, "4S 4H 5S", "3S 3H 2S"), [.. Enumerable.Repeat(Raise, calls), Accept]);
            Assert.Equal(1, accepted.Turn);
            while (accepted.Stage == PlayCard) Play(accepted, accepted.Hands[accepted.Turn][0]);
            Assert.Equal(stakes[calls], accepted.Score(1));
        }
        Assert.Equal([Accept, Refuse], rules.Moves(Play(Deal(), Raise, Raise, Raise, Raise)));
    }

    [Fact]
    public void WhoeverAcceptedMayRaiseLater_AndTheCallersMayNot()
    {
        var t = Play(Deal(2, 0, 0, "4S 4H 5S", "3S 3H 2S"), Raise, Accept);
        Assert.DoesNotContain(Raise, rules.Moves(t));
        Play(t, C("3S"), Raise, Accept);
        Assert.Equal(0, t.Turn); // back to the seat that raised
        Assert.DoesNotContain(Raise, rules.Moves(t));
        Play(t, C("4S"), Raise, Refuse);
        Assert.Equal(6, t.Score(1));
    }

    [Fact]
    public void WithPartnersBothMustRefuse()
    {
        var t = Play(Deal(4), Raise, Refuse);
        Assert.Equal((Answer, 0), (t.Stage, t.Turn));
        Assert.Equal((PlayCard, 1), (Play(t.Clone(), Accept).Stage, 1));
        Assert.Equal(1, Play(t, Refuse).Score(1));
    }

    [Theory]
    [InlineData(2, 0, 0)]
    [InlineData(2, 1, 1)]
    [InlineData(4, 0, 2)]
    [InlineData(4, 1, 1)]
    public void ASideWith11PlaysFor3OrGivesUp1(int players, int side, int asked)
    {
        int[] score = [4, 4];
        score[side] = 11;
        CardTable At() => Deal(players, score[0], score[1]);
        var t = At();
        Assert.Equal((ElevenStage, asked), (t.Stage, t.Turn));
        Assert.Equal([Accept, Refuse], rules.Moves(t));

        if (players == 4) Play(t, Refuse); // the partner may still accept
        var played = Play(t.Clone(), Accept);
        Assert.Equal((PlayCard, 1), (played.Stage, played.Turn));
        while (played.Stage == PlayCard)
        {
            Assert.DoesNotContain(Raise, rules.Moves(played));
            Play(played, played.Hands[played.Turn][0]);
        }
        Assert.Contains((played.Score(side), played.Score(1 - side)), new[] { (14, 4), (11, 7), (11, 4) });

        Assert.Equal((5, 11), (Play(t, Refuse).Score(1 - side), t.Score(side)));
        Assert.Equal(CardRules.DealStage, t.Stage);
    }

    [Fact]
    public void At11AllTheIronHandIsPlayedBlind()
    {
        var firsts = new HashSet<int>();
        int ties = 0;
        for (int seed = 0; seed < 200; seed++)
        {
            var board = Board(2, Brazil);
            rules.InitializeBoard(board);
            Arrange(board, x => { x.SetScore(0, 11); x.SetScore(1, 11); });
            rules.ExecuteMove(board, CardRules.DealFrom + seed, CardTable.StockCell, Player.X);
            var t = Read(board);
            Assert.Equal((PlayCard, 1), (t.Stage, t.Turn));
            firsts.Add(t.Hands[1].IndexOf(rules.Moves(t)[0]));
            while (t.Stage == PlayCard) Play(t, Assert.Single(rules.Moves(t)));
            if (t.Score(0) + t.Score(1) == 22) ties++;
            else Assert.Equal(23, t.Score(0) + t.Score(1));
        }
        Assert.Equal(3, firsts.Count); // not always the lowest card
        Assert.InRange(ties, 0, 5);

        var tied = Deal(2, 11, 11, "KS AS 2S", "KH AH 2H");
        tied.Numbers[IronOrder] = 1; // by suit and rank
        while (tied.Stage == PlayCard) Play(tied, rules.Moves(tied)[0]);
        Assert.Equal((11, 11, CardRules.DealStage), (tied.Score(0), tied.Score(1), tied.Stage));
    }

    [Fact]
    public void NoEnvidoFlorOrSignals()
    {
        var t = Deal(4, 0, 0, "4S 5S 6S", "4H 5H 6H", "4D 5D 6D", "4C 5C 6C");
        Assert.Equal([.. Pack("4H 5H 6H"), Raise], rules.Moves(t));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void TheComputerPlaysWholeGames_WithoutLookingAtHiddenCards(int players)
    {
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
            for (int game = 0; game < 6; game++)
            {
                var luck = new Random(100 * game + players);
                var board = Board(players, Brazil);
                rules.InitializeBoard(board);
                int steps = 0;
                while (rules.CheckResult(board) == GameResult.InProgress)
                {
                    Assert.True(++steps < 2000);
                    var t = Read(board);
                    if (t.Stage == CardRules.DealStage)
                    {
                        rules.ExecuteMove(board, CardRules.DealFrom + luck.Next(CardRules.Seeds), CardTable.StockCell, (Player)(t.Turn + 1));
                        continue;
                    }
                    int seed = luck.Next();
                    int code = rules.Decide(t, level, new Random(seed));
                    Assert.Contains(code, rules.Moves(t));

                    bool Known(int seat) => (seat + t.Turn) % 2 == 0 && KnowsPartner(t, t.Turn); // looked at
                    var other = t.Clone(); // the same to the player to move, but the other hands are different
                    var hidden = CardRules.Shuffle(Enumerable.Range(0, players).Where(s => s != t.Turn && !Known(s)).SelectMany(s => t.Hands[s]).Concat(t.Stock), luck);
                    for (int s = 0; s < players; s++)
                        if (s != t.Turn && !Known(s))
                            for (int k = 0; k < other.Hands[s].Count; k++) { other.Hands[s][k] = hidden[^1]; hidden.RemoveAt(hidden.Count - 1); }
                    for (int k = 0; k < other.Stock.Count; k++) other.Stock[k] = hidden[k];
                    Assert.Equal(code, rules.Decide(other, level, new Random(seed)));

                    rules.Play(t, code);
                    t.Save(board);
                }
                var end = Read(board);
                Assert.InRange(Math.Max(end.Score(0), end.Score(1)), 12, 23);
            }
    }

    [Theory]
    [InlineData(Brazil, Difficulty.Hard, Difficulty.Medium)]
    [InlineData(Brazil, Difficulty.Medium, Difficulty.Easy)]
    [InlineData(Mineiro, Difficulty.Hard, Difficulty.Medium)]
    [InlineData(Mineiro, Difficulty.Medium, Difficulty.Easy)]
    [InlineData(8, Difficulty.Hard, Difficulty.Medium)]
    [InlineData(8, Difficulty.Medium, Difficulty.Easy)]
    public void TheStrongerLevelWins(int variant, Difficulty strong, Difficulty weak)
    {
        const int Games = 4000;
        int won = 0;
        Parallel.For(0, Games, game =>
        {
            var own = new TrucoRules(new Random(game));
            var luck = new Random(game / 2);
            var t = Read(Dealt(own, 2, variant, luck.Next(CardRules.Seeds)));
            int side = game % 2;
            var board = Board(2, variant);
            t.Save(board);
            while (own.CheckResult(board) == GameResult.InProgress)
            {
                t = Read(board);
                if (t.Stage == CardRules.DealStage)
                {
                    own.ExecuteMove(board, CardRules.DealFrom + luck.Next(CardRules.Seeds), CardTable.StockCell, (Player)(t.Turn + 1));
                    continue;
                }
                own.Play(t, own.Decide(t, t.Turn == side ? strong : weak, new Random(luck.Next())));
                t.Save(board);
            }
            if (Read(board) is var end && end.Score(side) >= Target(end)) Interlocked.Increment(ref won);
        });
        output.WriteLine($"{variant}: {strong} beat {weak} in {won} of {Games}");
        Assert.True(won > Games * (variant == Mineiro ? 0.51 : 0.52), $"{won} of {Games}"); // Mineiro takes fewer hands, so luck counts for more
    }

    [Fact]
    public void ItSaysWhatIsGoingOn()
    {
        var t = Deal(2, 0, 0, "4S 4H 5S", "3S 3H 2S");
        string Text(CardTable x) { var b = Board(2, Brazil); x.Save(b); return rules.DescribePhase(b, (Player)(x.Turn + 1), p => p.ToString())!; }
        Assert.Contains("Trumps: horses", Text(t));
        Assert.Contains("Truco for 3", Text(Play(t.Clone(), Raise)));
        Assert.Contains("Seis for 6", Text(Play(t.Clone(), Raise, Raise)));
        Assert.Contains("Doze for 12", Text(Play(t.Clone(), Raise, Raise, Raise, Raise)));
        Assert.Contains("give up 1", Text(Deal(2, 11, 3)));
        Assert.Contains("blind", Text(Deal(2, 11, 11)));
        var tied = Play(Deal(2, 0, 0, "KS AS 2S", "KH AH 2H"), C("KH"), C("KS"), C("AH"), C("AS"), C("2H"), C("2S"));
        Assert.Contains("nobody scores", Text(tied));
    }
}
