using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Cards;
using static BoardGames.Tests.Core.Cards.CardTestKit;

namespace BoardGames.Tests.Core.Cards;

public class DouDizhuFourTests
{
    [Fact]
    public void ThreeSeatAuctionReplaysBothDealFormats()
    {
        CardTable Auction(int deal, params int[] bids)
        {
            var board = Board(3);
            Rules.ExecuteMove(board, deal, CardTable.StockCell, Player.X);
            foreach (int bid in bids) Arrange(board, table => Rules.Play(table, 100 + bid));
            return Read(board);
        }
        int start = Assert.Single(Rules.GetActions(Board(3), Player.X)).From;
        Assert.Empty(Auction(CardRules.DealFrom + 7, 0, 1, 2).Stock);
        Assert.Equal(3, Auction(start, 0, 1, 2).Stock.Count);
        Assert.Equal(3, Auction(start, 0, 1, 2, 0).Stock.Count);
        Assert.Empty(Auction(start, 0, 1, 2, 0, 0).Stock);
        Assert.Equal(Auction(start).Turn, Auction(start, 0, 1, 2, 3).Turn);
        Assert.Equal(CardRules.DealStage, Auction(start, 0, 0, 0).Stage);
    }

    [Fact]
    public void PhysicalCopiesRoundTripIndependently()
    {
        var board = Board(4);
        var t = new CardTable(4);
        t.Hands[3].AddRange(Enumerable.Range(0, 32));
        t.Hands[3].Add(54);
        t.Picked.Add(54);
        t.Where[107] = CardTable.Gone;
        t.Stock.Add(106);
        t.Save(board);
        var saved = Read(board);
        Assert.Equal(t.Hands[3], saved.Hands[3]);
        Assert.Equal(54, Assert.Single(saved.Picked));
        Assert.Equal(106, Assert.Single(saved.Stock));
        Assert.Equal(CardTable.Gone, saved.Where[107]);
        Assert.Equal(32, CardTable.HandSlot(CardTable.HandCell(3, 32)));
    }

    private static readonly DouDizhuRules Rules = new();

    [Theory]
    [InlineData(4, 6)]
    [InlineData(5, 6)]
    [InlineData(6, 12)]
    [InlineData(7, 12)]
    [InlineData(8, 12)]
    public void BombAndSpring(int size, int payment)
    {
        var t = Read(Dealt(Rules, 4));
        Assert.All(t.Hands, h => Assert.Equal(25, h.Count));
        Assert.Equal(8, t.Stock.Count);
        Rules.Play(t, 103);
        int lord = t.Turn;
        var hand = t.Hands[lord];
        Assert.Equal(33, hand.Count);
        hand.Clear();
        hand.AddRange(Enumerable.Range(0, size).Select(i => 2 + i * 13));
        // The second pack starts after the jokers.
        for (int i = 4; i < size; i++) hand[i] += 2;
        var bomb = new ClimbingRules.Made(Combo.Four, size, 0);
        Assert.Contains(bomb.Code, Rules.Moves(t));
        Assert.DoesNotContain(bomb, Rules.Plays(hand, bomb, true));
        Assert.Contains(bomb, Rules.Plays(hand, bomb with { Length = size - 1, Top = 12 }, true));
        Rules.Play(t, bomb.Code);
        Assert.Equal(payment * 3, t.Score(lord));
        Assert.Equal(-payment, t.Score(t.Next(lord)));
    }

    [Theory]
    [InlineData("3", true)]
    [InlineData("33", true)]
    [InlineData("333", true)]
    [InlineData("334", false)]
    [InlineData("34567", true)]
    [InlineData("3456", false)]
    [InlineData("334455", true)]
    [InlineData("3344", false)]
    [InlineData("333444", true)]
    [InlineData("333555", false)]
    [InlineData("3334", false)]
    [InlineData("33344456", false)]
    [InlineData("333345", false)]
    [InlineData("33334455", false)]
    [InlineData("33344", true)]
    [InlineData("3334445566", true)]
    [InlineData("3334445555", false)]
    [InlineData("333444bbrr", true)]
    [InlineData("333rr", true)]
    [InlineData("333br", false)]
    [InlineData("bb", true)]
    [InlineData("rr", true)]
    [InlineData("br", false)]
    [InlineData("bbr", false)]
    [InlineData("bbrr", true)]
    public void WholePlay(string ranks, bool legal)
    {
        var hand = ranks.GroupBy(c => c).SelectMany(g => g.Select((c, i) =>
            c is 'b' or 'r' ? (c == 'b' ? 52 : 53) + i * 54 : c - '1' + i * 13)).ToList();
        Assert.Equal(legal, Rules.Plays(hand, null, true).Any(m => Rules.IsMade(hand, m)));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void FullDeal(Difficulty level) => Assert.NotNull(Finish(7, level, level));

    private static bool? Finish(int seed, Difficulty solo, Difficulty farmers)
    {
        var rules = new DouDizhuRules(new Random(seed));
        var board = Dealt(rules, 4, seed: seed);
        var played = new HashSet<int>();
        for (int step = 0; step < 500; step++)
        {
            var t = Read(board);
            int lord = DouDizhuRules.Landlord(t);
            if (t.Stage == 0)
            {
                Assert.Equal(108, t.Stock.Count + played.Count + t.Hands.Sum(h => h.Count));
                return lord < 0 ? null : t.Hands[lord].Count == 0;
            }
            var player = (Player)(t.Turn + 1);
            var level = t.Stage == 2 ? Difficulty.Hard : lord == t.Turn ? solo : farmers;
            int move = rules.ChooseAiMove(board, player, level)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, player);
            var after = Read(board);
            foreach (int c in t.Hands[t.Turn].Except(after.Hands[t.Turn])) Assert.True(played.Add(c));
            Assert.Equal(Enumerable.Range(0, 108), after.Hands.SelectMany(h => h).Concat(played).Concat(after.Stock).Order());
        }
        throw new InvalidOperationException();
    }

    [Fact]
    public void CopiesCanBePickedTogetherOrPlayedFromDifferentSeats()
    {
        var board = Dealt(Rules, 4);
        var t = Read(board);
        Rules.Play(t, 103);
        t.Turn = 0;
        SetHands(t, "3S 4S", "5S", "6S", "7S");
        t.Hands[0].Add(56);
        t.Save(board);
        foreach (int k in new[] { 0, 2 }) Rules.ExecuteMove(board, -1, CardTable.HandCell(0, k), Player.X);
        var action = Assert.Single(Rules.GetActions(board, Player.X));
        Rules.ExecuteMove(board, action.From, action.To, Player.X);
        Assert.Equal([2, 56], Read(board).Table.Where(c => c >= 0).Order());

        t.Hands[0].Remove(56);
        t.Hands[1].Add(56);
        int single = new ClimbingRules.Made(Combo.Single, 1, 0).Code;
        Rules.Play(t, single);
        Rules.Play(t, new ClimbingRules.Made(Combo.Single, 1, 2).Code);
        for (int i = 0; i < 3; i++) Rules.Play(t, ClimbingRules.PassCode);
        Assert.Equal(1, t.Turn);
        Assert.Null(ClimbingRules.Last(t));
        Rules.Play(t, single);
        Assert.Equal(CardTable.Gone, t.Where[2]);
        Assert.Equal(CardTable.Gone, t.Where[56]);
    }

    [Fact]
    public void RocketBeatsEightAndDoubles()
    {
        var t = Read(Dealt(Rules, 4));
        Rules.Play(t, 103);
        int lord = t.Turn;
        t.Hands[lord].Clear();
        t.Hands[lord].AddRange([52, 53, 106, 107]);
        var rocket = Assert.Single(Rules.Plays(t.Hands[lord], new(Combo.Four, 8, 12), true));
        Rules.Play(t, rocket.Code);
        Assert.Equal(36, t.Score(lord));
    }

    [Fact]
    public void RaiseRestartsThePassCount()
    {
        var t = Read(Dealt(Rules, 4));
        foreach (int bid in new[] { 101, 100, 100, 102, 100, 100 }) Rules.Play(t, bid);
        Assert.Equal(DouDizhuRules.BidStage, t.Stage);
        Rules.Play(t, 100);
        Assert.Equal(ClimbingRules.PlayStage, t.Stage);
        Assert.Equal(33, t.Hands[t.Turn].Count);
    }

    [Fact]
    public void LongRunUsesBothTableRowsAndAllHandSlotsUpToThirtyThree()
    {
        var board = Dealt(Rules, 4);
        var t = Read(board);
        Rules.Play(t, 103);
        int lord = t.Turn;
        var hand = t.Hands[lord];
        hand.Clear();
        for (int rank = 3; rank <= 13; rank++) hand.AddRange([rank - 1, rank + 12, rank + 25]);
        t.Save(board);
        var player = (Player)(lord + 1);
        for (int k = 0; k < 33; k++) Rules.ExecuteMove(board, -1, CardTable.HandCell(lord, k), player);
        var action = Assert.Single(Rules.GetActions(board, player));
        Rules.ExecuteMove(board, action.From, action.To, player);
        Assert.Equal(hand.Order(), Read(board).Table.Where(c => c >= 0).Order());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void HiddenSwapsCannotChangeHardChoice(int seat)
    {
        var t = Read(Dealt(Rules, 4, seed: 23));
        var reserve = t.Stock.ToArray();
        int first = t.Turn;
        int exposed = Assert.Single(t.Hands[first], c => t.Where[c] != 0);
        Rules.Play(t, DouDizhuRules.Bid);
        Rules.Play(t, DouDizhuRules.Bid + 3);
        int lord = t.Turn;
        t.Turn = seat;
        var other = t.Clone();
        var a = other.Hands[t.Next(seat)];
        var b = other.Hands[t.Next(t.Next(seat))];
        int i = a.FindIndex(c => c >= 54 && t.Where[c] == 0);
        int j = b.FindIndex(c => c < 54 && t.Where[c] == 0);
        (a[i], b[j]) = (b[j], a[i]);

        int Choice(CardTable position)
        {
            var board = Board(4);
            position.Save(board);
            return new DouDizhuRules(new Random(33)).ChooseAiMove(board, (Player)(seat + 1), Difficulty.Hard)!.Value;
        }

        Assert.Equal(Choice(t), Choice(other));
        for (int seed = 1; seed <= 5; seed++)
        {
            var sample = Rules.SampleDeal(t, new Random(seed));
            var swapped = Rules.SampleDeal(other, new Random(seed));
            Assert.Equal(t.Hands[seat], sample.Hands[seat]);
            Assert.Contains(exposed, sample.Hands[first]);
            Assert.All(reserve, card => Assert.Contains(card, sample.Hands[lord]));
            Assert.Equal(Enumerable.Range(0, 108), sample.Hands.SelectMany(h => h).Order());
            for (int s = 0; s < 4; s++) Assert.Equal(sample.Hands[s], swapped.Hands[s]);
        }
    }
}
