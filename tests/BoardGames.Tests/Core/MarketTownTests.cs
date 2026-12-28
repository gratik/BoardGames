using System;
using System.Collections.Generic;
using System.Linq;
using static BoardGames.App.Core.Services.TownDeck;
using M = BoardGames.App.Core.Services.MarketTownRules;

namespace BoardGames.Tests.Core;

/// <summary>Market Town: the start, buying, every action card, the end, secrecy and the computer.</summary>
public class MarketTownTests
{
    private static readonly Random Rng = new(3);

    private static (M Rules, Board Board) NewGame(int players = 2, int seed = 7, int variant = 0)
    {
        var rules = new M(new Random(1));
        var board = new Board(new BoardConfiguration(M.Size, M.Size) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, M.DealFrom + seed, board.CellCount - 1, Player.X);
        return (rules, board);
    }

    /// <summary>Saved games are played again from their moves, so the first two markets must go on dealing what they always did.</summary>
    [Theory]
    [InlineData(0, 1, "9,10,11,12,13,15,16,17,18,19", 0, "11111|11144"), InlineData(0, 3, "9,10,11,12,13,15,16,17,18,19", 1, "11144|11144"), InlineData(0, 5, "9,10,11,12,13,15,16,17,18,19", 0, "11111|11444")]
    [InlineData(1, 1, "8,10,13,16,17,19,20,21,22,23", 0, "11144|11144"), InlineData(1, 2, "8,12,13,15,16,17,18,19,21,22", 1, "11144|11114"), InlineData(1, 3, "8,11,13,15,16,17,19,21,22,23", 0, "11144|11114")]
    [InlineData(1, 4, "9,10,11,12,14,16,17,18,20,23", 1, "11144|11114"), InlineData(1, 5, "8,9,10,14,15,17,19,20,21,22", 1, "11144|11144")]
    public void TheFirstTwoMarkets_DealAsTheyAlwaysDid(int variant, int seed, string market, int first, string hands)
    {
        var (rules, board) = NewGame(seed: seed, variant: variant);
        var d = rules.Read(board);
        Assert.Equal(market, string.Join(",", Enumerable.Range(Bonfire, Kinds - Bonfire + 1).Where(k => d.Sold[k])));
        Assert.Equal(first, d.Turn);
        Assert.Equal(hands, string.Join("|", Enumerable.Range(0, 2).Select(p => string.Concat(Enumerable.Range(1, Kinds).SelectMany(k => Enumerable.Repeat(k, d.Hand[p][k] + (p == d.Turn ? d.Played[k] : 0)))))));
    }

    /// <summary>A two-player game with the first to move, every action card on sale, this hand, and pennies in both packs.</summary>
    private static TownDeck Town(params int[] hand) => TownOf(2, hand);

    private static TownDeck TownOf(int players, params int[] hand)
    {
        var d = Deal(players, Enumerable.Range(Bonfire, Kinds - Bonfire + 1), new Random(4));
        for (int p = 0; p < players; p++) { Array.Clear(d.Hand[p]); Array.Clear(d.Used[p]); d.Pack[p] = [.. Enumerable.Repeat(Penny, 10)]; }
        foreach (int c in hand) d.Hand[0][c]++;
        d.Hand[1][Penny] = 5;
        (d.Turn, d.Now, d.Actions, d.Buys, d.Coins) = (0, Phase.Act, 1, 1, 0);
        Array.Clear(d.Played);
        return d;
    }

    private static void Card(TownDeck d, int k) => d.Do(new(Kind.Card, k), Rng);
    private static void Pile(TownDeck d, int k) => d.Do(new(Kind.Pile, k), Rng);
    private static void Done(TownDeck d) => d.Do(new(Kind.Done), Rng);

    [Fact]
    public void TheThirdMarket_HasTenKinds_AtLeastThreeOfThemNew()
    {
        var markets = Enumerable.Range(0, 200).Select(seed => { var (rules, board) = NewGame(seed: seed, variant: 2); var d = rules.Read(board); return Enumerable.Range(Bonfire, 22).Where(k => d.Sold[k]).ToArray(); }).ToList();
        Assert.All(markets, m => Assert.True(m.Length == 10 && m.Count(k => k >= BackStreet) >= 3));
        Assert.Equal(22, markets.SelectMany(m => m).Distinct().Count());
        Assert.True(markets.Select(m => string.Join(",", m)).Distinct().Count() > 190);
    }

    [Theory, InlineData(2, 8), InlineData(3, 12), InlineData(4, 12)]
    public void TheStart(int players, int estates)
    {
        var (rules, board) = NewGame(players, variant: 1);
        var d = rules.Read(board);
        Assert.Equal(17, d.Sold.Count(s => s));
        Assert.Equal((estates, 10 * (players - 1), 60 - 7 * players), (d.Supply[TownDeck.Castle], d.Supply[Rumour], d.Supply[Penny]));
        for (int p = 0; p < players; p++) Assert.Equal((7, 3, 3), (d.CardsOf(p, Penny), d.CardsOf(p, Cottage), d.Score(p)));
        // With no action cards yet, the coins are on the table at once.
        Assert.Equal((Phase.Market, 5), (d.Now, d.Played[Penny] + d.Hand[d.Turn].Sum()));
        Assert.True(rules.IsSecret(M.Packs) && rules.IsSecret(M.UsedCells) && rules.IsPrivate(M.HandCell(Player.O, 0), PieceType.Pawn));
    }

    [Fact]
    public void BackStreet_DrawsOnlyWithoutAnotherActionInHand()
    {
        var d = Town(BackStreet, Inn, Penny);
        Card(d, BackStreet);
        Assert.Equal((2, 2), (d.Actions, d.HandSize(0)));
        d = Town(BackStreet, BackStreet); // a second back street is an action card too
        Card(d, BackStreet);
        Assert.Equal((2, 1), (d.Actions, d.HandSize(0)));
        Card(d, BackStreet);
        Assert.Equal((Phase.Market, 2), (d.Now, d.Coins));
    }

    [Fact]
    public void Procession_GivesMoreAsTheThirdAction()
    {
        var d = Town(Procession, Inn);
        Card(d, Procession);
        Assert.Equal((Phase.Market, 2), (d.Now, d.Coins));
        d = Town(Inn, Procession, Procession, Watchdog);
        Card(d, Inn);
        Card(d, Procession); // the second
        Assert.Equal((1, 2, 3), (d.Actions, d.Coins, d.HandSize(0)));
        Card(d, Procession); // the third
        Assert.Equal((Phase.Act, 1, 4, 3), (d.Now, d.Actions, d.Coins, d.HandSize(0)));
    }

    [Fact]
    public void Landlady_TurnsACottageIntoCoins_OrBringsOne()
    {
        var d = Town(Landlady, Cottage);
        Card(d, Landlady);
        Assert.Equal((4, 2, 1, 8), (d.Coins, d.Buys, d.Used[0][Cottage], d.Supply[Cottage]));
        d = Town(Landlady);
        Card(d, Landlady);
        Assert.Equal((0, 2, 1, 7), (d.Coins, d.Buys, d.Used[0][Cottage], d.Supply[Cottage]));
        d = Town(Landlady);
        d.Supply[Cottage] = 0;
        Card(d, Landlady);
        Assert.Equal((0, 0, 0), (d.Coins, d.Used[0][Cottage], d.Supply[Cottage]));
    }

    [Fact]
    public void Storehouse_DrawsThree_AndThenThreeGo()
    {
        var d = Town(Storehouse, Cottage, Manor, Inn);
        Card(d, Storehouse);
        Assert.Equal((Phase.Drop, 3, 6, 1), (d.Now, d.Count, d.HandSize(0), d.Actions));
        Assert.DoesNotContain(d.Options(), m => m.Kind == Kind.Done);
        Card(d, Cottage);
        Card(d, Manor);
        Card(d, Penny);
        Assert.Equal((Phase.Act, 3, 3), (d.Now, d.HandSize(0), d.Used[0].Sum()));
        d = Town(Storehouse, Florin);
        d.Pack[0] = [Crown];
        Card(d, Storehouse);
        Assert.Equal((Phase.Drop, 2), (d.Now, d.Count));
        Card(d, Florin);
        Card(d, Crown);
        Assert.Equal((Phase.Market, 0), (d.Now, d.Coins));
    }

    [Fact]
    public void Pickpocket_TakesAPennyFromEachOther_ButNotPastAWatchdog()
    {
        var d = TownOf(4, Pickpocket);
        (d.Hand[1][Penny], d.Hand[2][Penny], d.Hand[2][Watchdog], d.Hand[3][Florin]) = (3, 2, 1, 2);
        d.Hand[3][Penny] = 0;
        Card(d, Pickpocket);
        Assert.Equal((2, 2, 2, 2), (d.Coins, d.Hand[1][Penny], d.Hand[2][Penny], d.Hand[3][Florin]));
        Assert.Equal((1, 0, 0), (d.Used[1][Penny], d.Used[2].Sum(), d.Used[3].Sum()));
    }

    [Fact]
    public void VillageGreen_IsAPointWhereverItLies()
    {
        var d = Town(VillageGreen, VillageGreen);
        Card(d, VillageGreen);
        Assert.Equal((2, 1, 2), (d.HandSize(0), d.Actions, d.Score(0)));
        d = Town(VillageGreen);
        Assert.Equal(1, d.Score(0));
        d.Hand[0][VillageGreen] = 0;
        d.Pack[0].Add(VillageGreen);
        Assert.Equal(1, d.Score(0));
        d.Pack[0].Clear();
        d.Used[0][VillageGreen] = 1;
        Assert.Equal(1, d.Score(0));
        d.Used[0][VillageGreen] = 0;
        d.Played[VillageGreen] = 1;
        Assert.Equal(1, d.Score(0));
    }

    [Fact]
    public void Buying_CostsCoinsAndABuy_AndTheHandIsReplaced()
    {
        var d = Town(Crown, Crown, Florin, Cottage);
        Done(d);
        Assert.Equal(8, d.Coins);
        Assert.Contains(new(Kind.Pile, TownDeck.Castle), d.Options());
        Pile(d, TownDeck.Castle);
        Assert.Equal((1, 5, 0, 7), (d.Turn, d.HandSize(0), d.Coins == 5 ? 0 : 1, d.Score(0)));
        Assert.Equal(7, d.Supply[TownDeck.Castle]);
    }

    [Fact]
    public void CardsThatSimplyGiveThings()
    {
        var d = Town(Inn, Fair, Academy, MarketHall, Council);
        Card(d, Inn);
        Assert.Equal((2, 5), (d.Actions, d.HandSize(0)));
        Card(d, Fair);
        Card(d, Academy);
        Card(d, MarketHall);
        Assert.Equal((3, 3, 3), (d.Actions, d.Buys, d.Coins));
        Card(d, Council);
        Assert.Equal((4, 6), (d.Buys, d.HandSize(1)));
        d = Town(Stall, Watchdog);
        Card(d, Stall);
        Assert.Equal((Phase.Market, 2, 2), (d.Now, d.Buys, d.Coins)); // no action left, so on to buying
        d = Town(Schoolhouse, Inn);
        Card(d, Schoolhouse);
        Assert.Equal(3, d.Coins);
    }

    [Fact]
    public void CardsThatAskForAChoice()
    {
        var d = Town(Cart, Cottage, Manor, Inn);
        Card(d, Cart);
        Card(d, Cottage);
        Card(d, Manor);
        Done(d);
        Assert.Equal((Phase.Act, 2, 1), (d.Now, d.Hand[0][Penny], d.Actions));

        d = Town(Bonfire, Cottage, Rumour, Penny);
        Card(d, Bonfire);
        Card(d, Cottage);
        Card(d, Rumour);
        Done(d);
        Assert.Equal((0, 0, 1), (d.CardsOf(0, Cottage), d.CardsOf(0, Rumour), d.Coins));

        d = Town(Carpenter, Manor);
        Card(d, Carpenter);
        Card(d, Manor);
        Assert.Equal((Phase.Gain, 7), (d.Now, d.Count));
        Assert.DoesNotContain(new(Kind.Pile, TownDeck.Castle), d.Options());
        Pile(d, Crown);
        Assert.Equal((0, 1), (d.CardsOf(0, Manor), d.CardsOf(0, Crown)));

        d = Town(Workshop);
        Card(d, Workshop);
        Assert.All(d.Options(), m => Assert.True(Cost[m.What] <= 4));
        Pile(d, Schoolhouse);
        Assert.Equal(1, d.Used[0][Schoolhouse]);

        d = Town(Mint, Florin);
        Card(d, Mint);
        Card(d, Florin);
        Assert.Equal((3, 0), (d.Coins, d.CardsOf(0, Florin)));

        d = Town(Goldsmith, Penny);
        Card(d, Goldsmith);
        Assert.Equal((3, 0), (d.Coins, d.Hand[0][Penny] + d.Played[Penny]));
    }

    [Fact]
    public void AttacksOnTheOthers_AndTheWatchdog()
    {
        var d = Town(Bailiff);
        Card(d, Bailiff);
        Assert.Equal((Phase.Hand, 1), (d.Now, d.ToAct));
        Card(d, Penny);
        Card(d, Penny);
        Assert.Equal((Phase.Market, 0, 3), (d.Now, d.ToAct, d.HandSize(1)));
        d = Town(Gossip);
        Card(d, Gossip);
        Assert.Equal((-1, 9), (d.Score(1), d.Supply[Rumour]));

        foreach (int attack in new[] { Bailiff, Gossip })
        {
            d = Town(attack);
            d.Hand[1][Watchdog] = 1;
            Card(d, attack);
            Assert.Equal((Phase.Market, 6, 0), (d.Now, d.HandSize(1), d.CardsOf(1, Rumour)));
        }
    }

    [Fact]
    public void TheEnd_WhenTheCastlesOrThreePilesAreGone_AndFewerTurnsWinTies()
    {
        var d = Town(Crown, Crown, Crown);
        d.Supply[TownDeck.Castle] = 1;
        Done(d);
        Pile(d, TownDeck.Castle);
        Assert.Equal(Phase.Over, d.Now);
        d = Town(Penny);
        d.Supply[Inn] = d.Supply[Stall] = 0;
        Done(d);
        Done(d);
        Assert.NotEqual(Phase.Over, d.Now);
        d.Supply[Cart] = 0;
        if (d.Now == Phase.Act) Done(d);
        Done(d);
        Assert.Equal(Phase.Over, d.Now);
    }

    [Fact]
    public void AnEmptyPack_IsTheDiscardsShuffled_AndAGuessKeepsEveryCard()
    {
        var d = Town();
        d.Pack[0] = [Crown];
        d.Used[0][Florin] = 4;
        d.Draw(0, 3, Rng);
        Assert.Equal((1, 2, 2, 0), (d.Hand[0][Crown], d.Hand[0][Florin], d.Pack[0].Count, d.Used[0].Sum()));
        var g = d.Guessed(0, Rng);
        Assert.Equal(d.Hand[0], g.Hand[0]);
        Assert.Equal(d.HandSize(1), g.HandSize(1));
        for (int p = 0; p < 2; p++) for (int k = 1; k <= Kinds; k++) Assert.Equal(d.CardsOf(p, k), g.CardsOf(p, k));
    }

    [Theory, InlineData(2, Difficulty.Medium, 0), InlineData(3, Difficulty.Easy, 1), InlineData(4, Difficulty.Medium, 1), InlineData(2, Difficulty.Hard, 0),
        InlineData(2, Difficulty.Easy, 2), InlineData(3, Difficulty.Medium, 2), InlineData(4, Difficulty.Easy, 2), InlineData(2, Difficulty.Hard, 2)]
    public void TheComputersPlayAWholeGame(int players, Difficulty level, int variant)
    {
        for (int seed = 0; seed < (level == Difficulty.Hard ? 1 : 6); seed++)
        {
            var (rules, board) = NewGame(players, seed, variant);
            for (int k = 0; k < 4000 && rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                var p = M.ToAct(board);
                int move = rules.ChooseAiMove(board, p, level)!.Value;
                var before = board.Clone();
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
                Assert.False(string.IsNullOrEmpty(rules.Describe(before, board, move / 10000 - 1, move % 10000, p)));
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
        }
    }

    /// <summary>In the third market: every state has its hint, only a bonfire, a carpenter, a goldsmith or a mint uses cards up, and the same moves give the same game.</summary>
    [Theory, InlineData(2, Difficulty.Medium), InlineData(3, Difficulty.Easy), InlineData(4, Difficulty.Medium)]
    public void TheThirdMarket_KeepsItsCards_AndReplays(int players, Difficulty level)
    {
        var phases = new HashSet<Phase>();
        for (int seed = 0; seed < 12; seed++)
        {
            var (rules, board) = NewGame(players, seed, 2);
            var (other, again) = NewGame(players, seed, 2);
            int All(TownDeck d) => d.Supply.Sum() + Enumerable.Range(0, players).Sum(p => Enumerable.Range(1, Kinds).Sum(k => d.CardsOf(p, k)));
            for (int k = 0; k < 4000 && rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                var (p, d) = (M.ToAct(board), rules.Read(board));
                phases.Add(d.Now);
                Assert.False(string.IsNullOrEmpty(rules.DescribePhase(board, p, q => $"{q}")));
                int move = rules.ChooseAiMove(board, p, level)!.Value, from = move / 10000 - 1, to = move % 10000;
                bool lost = d.Now is Phase.Burn or Phase.Recoin && from != M.DoneFrom || d.Now == Phase.Rebuild || d.Now == Phase.Act && from != M.DoneFrom && board.GetCount(to) == Goldsmith && d.Hand[(int)p - 1][Penny] > 0;
                rules.ExecuteMove(board, from, to, p);
                other.ExecuteMove(again, from, to, p);
                Assert.Equal(All(d) - (lost ? 1 : 0), All(rules.Read(board)));
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
            Assert.All(Enumerable.Range(0, board.CellCount), i => Assert.Equal((board[i], board.GetCount(i)), (again[i], again.GetCount(i))));
        }
        Assert.Contains(Phase.Drop, phases);
    }
}
