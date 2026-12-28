using System;
using System.Collections.Generic;
using System.Linq;
using static BoardGames.App.Core.Services.Island;
using R = BoardGames.App.Core.Services.LandfallRules;
using IslandCard = BoardGames.App.Core.Services.Island.Card;
using IslandMove = BoardGames.App.Core.Services.Island.Move;

namespace BoardGames.Tests.Core;

/// <summary>Landfall: the island, the first camps, dice, building, trade, the smuggler, fortune cards, the end and the computer.</summary>
public class LandfallTests
{
    /// <summary>Always rolls the numbers given, one after another.</summary>
    private sealed class Dice(params int[] rolls) : Random
    {
        private int _k;
        public override int Next(int max) => max == 6 ? rolls[_k++ % rolls.Length] - 1 : 0;
    }

    private static readonly Random Rng = new(3);
    private static readonly IslandMap M = IslandMap.Small;
    private const int EachInBank = 19;
    private static int Corners => M.Corners;
    private static int Edges => M.Edges;
    private static int Lands => M.Lands;
    private static int[][] CornersOf => M.CornersOf;
    private static int[][] LandsAt => M.LandsAt;
    private static int[] HarbourAt => M.HarbourAt;
    private static (int A, int B)[] Ends => M.Ends;

    private static (R Rules, Board Board) NewGame(int players = 3, int seed = 7, int variant = 0)
    {
        var rules = new R(new Random(1));
        var board = new Board(new BoardConfiguration(R.SizeFor(variant), R.SizeFor(variant)) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, R.DealFrom + seed, board.CellCount - 1, Player.X);
        return (rules, board);
    }

    /// <summary>A game with the first camps down, empty hands, and the first player about to build.</summary>
    private static Island Started(int players = 2, int seed = 4, IslandMap? map = null, bool open = false)
    {
        var rng = new Random(seed);
        var g = Island.Deal(players, rng, map, open);
        while (g.Now != Phase.Roll) g.Do(g.Pick(rng, 0), rng);
        for (int p = 0; p < players; p++) for (int k = 0; k < Goods; k++) { g.Bank[k] += g.Hand[p][k]; g.Hand[p][k] = 0; }
        (g.Now, g.Rolled) = (Phase.Main, true);
        return g;
    }

    private static void Give(Island g, int p, params int[] goods) { for (int k = 0; k < goods.Length; k++) { g.Hand[p][k] += goods[k]; g.Bank[k] -= goods[k]; } }

    [Fact]
    public void TheIsland_HasItsShape()
    {
        Assert.Equal((54, 72, 19), (M.CornerAt.Length, Ends.Length, M.LandAt.Length));
        Assert.All(M.Next, n => Assert.InRange(n.Length, 2, 3));
        Assert.Equal(18, HarbourAt.Count(h => h >= 0)); // no corner has two harbours
        for (int seed = 0; seed < 20; seed++)
        {
            var g = Island.Deal(4, new Random(seed));
            Assert.Equal([4, 3, 4, 4, 3, 1], Enumerable.Range(0, 6).Select(t => g.Terrain.Count(x => x == t)));
            Assert.Equal(0, g.Number[g.Hexed]);
            for (int e = 0; e < Edges; e++) Assert.True(LandsAt[Ends[e].A].Intersect(LandsAt[Ends[e].B]).Count(l => g.Number[l] is 6 or 8) < 2);
        }
    }

    [Fact]
    public void TheFirstCamps_GoRoundAndBack_AndTheSecondGivesGoods()
    {
        var (rules, board) = NewGame();
        var order = new List<int>();
        while (rules.Read(board) is { Now: Phase.Camp or Phase.FirstRoad } g)
        {
            var p = R.ToAct(board);
            if (g.Now == Phase.Camp) order.Add((int)p);
            rules.ExecuteMove(board, -1, rules.GetValidDestinations(board, -1, p)[0], p);
        }
        Assert.Equal([1, 2, 3, 3, 2, 1], order);
        var end = rules.Read(board);
        Assert.Equal((Phase.Roll, 0), (end.Now, end.Turn));
        Assert.All(Enumerable.Range(0, 3), p => Assert.Equal((2, 2), (end.CampsOf(p), end.RoadsOf(p))));
        Assert.True(end.Hand.Sum(h => h.Sum()) > 0);
        Assert.True(rules.IsSecret(R.Deck) && rules.IsSecret(R.Small.FreshCells) && rules.IsSecret(R.Small.SeedCell) && rules.IsPrivate(R.Small.GoodCell(Player.O, 0), PieceType.Pawn) && !rules.IsSecret(R.Small.GivingCell));
    }

    [Fact]
    public void TheDice_GiveGoodsToCampsAndTwiceToTowns_ButNotWhereTheSmugglerIs()
    {
        var g = Started();
        int corner = Array.FindIndex(g.Camp, c => c == 1), land = LandsAt[corner].First(l => g.Number[l] > 0), n = g.Number[land];
        g.Camp[corner] = 11;
        int due = Enumerable.Range(0, Lands).Where(l => g.Number[l] == n).Sum(l => CornersOf[l].Sum(c => g.Camp[c] == 0 || OwnerOf(g.Camp[c]) != 0 ? 0 : IsTown(g.Camp[c]) ? 2 : 1));
        int a = Math.Max(1, n - 6);
        var blocked = g.Copy();
        (g.Now, blocked.Now, blocked.Hexed) = (Phase.Roll, Phase.Roll, land);
        g.Do(new(Kind.Roll), new Dice(a, n - a));
        blocked.Do(new(Kind.Roll), new Dice(a, n - a));
        Assert.Equal(due, g.Total(0));
        Assert.True(blocked.Total(0) <= due - 2);
    }

    [Fact]
    public void Building_CostsItsGoods_AndCampsKeepApart()
    {
        var g = Started();
        Assert.Equal([new IslandMove(Kind.End)], g.Options());
        Give(g, 0, 1, 1);
        int edge = g.Options().First(m => m.Kind == Kind.Road).A;
        g.Do(new(Kind.Road, edge), Rng);
        Assert.Equal((0, 3), (g.Total(0), g.RoadsOf(0)));
        int camp = Array.FindIndex(g.Camp, c => c == 1);
        Assert.All(M.Next[camp], c => Assert.False(g.Room(c)));
        Give(g, 0, 0, 0, 0, 2, 3);
        g.Do(new(Kind.Town, camp), Rng);
        Assert.Equal((3, 0), (g.Seen(0), g.Total(0)));
    }

    [Fact]
    public void Trade_WithTheBank_AtHarbours_AndWithTheOthers()
    {
        var g = Started(3);
        Give(g, 0, 4);
        g.Harbour = [5, 5, 5, 5, 5, 5, 5, 5, 5];
        Array.Clear(g.Camp);
        g.Camp[Enumerable.Range(0, Corners).First(c => HarbourAt[c] < 0)] = 1;
        Assert.Equal(4, g.Rate(0, 0));
        g.Camp[Ends[M.HarbourEdge[0]].A] = 1;
        Assert.Equal(3, g.Rate(0, 0));
        g.Harbour[0] = 0;
        Assert.Equal((2, 4), (g.Rate(0, 0), g.Rate(0, 1)));
        g.Do(new(Kind.Bank, 0, 3), Rng);
        Assert.Equal((2, 1), (g.Hand[0][0], g.Hand[0][3]));

        // Only those who have what is wanted are asked, in turn.
        Give(g, 2, 0, 1);
        g.Do(new(Kind.Offer, 0, 1, 2), Rng);
        Assert.Equal((Phase.Answer, 2, 0), (g.Now, g.Actor, g.Turn));
        g.Do(new(Kind.Accept), Rng);
        Assert.Equal((Phase.Main, 0, 1, 2), (g.Now, g.Actor, g.Hand[0][1], g.Hand[2][0]));
        g.Do(new(Kind.Offer, 1, 4, 1), Rng);
        Assert.Equal(Phase.Main, g.Now); // nobody has any
    }

    [Fact]
    public void Seven_FullHandsGiveUpHalf_AndTheSmugglerSteals()
    {
        var g = Started();
        Give(g, 1, 5, 4);
        g.Now = Phase.Roll;
        g.Do(new(Kind.Roll), new Dice(3, 4));
        Assert.Equal((Phase.Discard, 1, 4), (g.Now, g.Actor, g.Owed[1]));
        for (int k = 0; k < 4; k++) g.Do(new(Kind.Drop, 0), Rng);
        Assert.Equal((Phase.Smuggler, 0, 5), (g.Now, g.Actor, g.Total(1)));
        int land = Enumerable.Range(0, Lands).First(l => l != g.Hexed && CornersOf[l].Any(c => g.Camp[c] == 2));
        g.Do(new(Kind.Move, land), Rng);
        Assert.Equal((Phase.Main, land, 1, 4), (g.Now, g.Hexed, g.Total(0), g.Total(1)));
    }

    [Fact]
    public void FortuneCards_WaitATurn_AndOnlyOneATurn()
    {
        var g = Started();
        g.Pack = [(int)IslandCard.Levy, (int)IslandCard.Watchman];
        Give(g, 0, 0, 0, 1, 1, 1);
        g.Do(new(Kind.Buy), Rng);
        Assert.DoesNotContain(g.Options(), m => m.Kind == Kind.Play);
        g.Do(new(Kind.End), Rng);
        g.Turn = g.Actor = 0;
        Assert.Contains(new IslandMove(Kind.Play, (int)IslandCard.Watchman), g.Options()); // even before the dice
        g.Fortune[0][(int)IslandCard.Levy] = 1;
        Give(g, 1, 0, 0, 3);
        g.Do(new(Kind.Play, (int)IslandCard.Levy), Rng);
        g.Do(new(Kind.Take, 2), Rng);
        Assert.Equal((Phase.Roll, 3, 0), (g.Now, g.Hand[0][2], g.Hand[1][2]));
        Assert.DoesNotContain(g.Options(), m => m.Kind == Kind.Play);
    }

    [Fact]
    public void ThreeWatchmen_AndFiveRoadsInARow_AreWorthTwoEach()
    {
        var g = Started();
        g.Watch[0] = 2; g.Fortune[0][0] = 1;
        g.Do(new(Kind.Play, 0), Rng);
        Assert.Equal((0, 4), (g.WatchBy, g.Seen(0)));

        Array.Clear(g.Road); Array.Clear(g.Camp);
        g.Now = Phase.Main;
        // Round the first land: four of its edges, and then the fifth.
        var ring = Enumerable.Range(0, 6).Select(k => Array.FindIndex(Ends, e => e == (CornersOf[0][k], CornersOf[0][(k + 1) % 6]) || e == (CornersOf[0][(k + 1) % 6], CornersOf[0][k]))).ToArray();
        foreach (int e in ring.Take(4)) g.Road[e] = 1;
        Give(g, 0, 1, 1);
        g.Do(new(Kind.Road, ring[4]), Rng);
        Assert.Equal((5, 0), (g.Longest(0), g.LongestBy));
        g.Camp[CornersOf[0][2]] = 2; // someone else's camp breaks it
        Assert.Equal(3, g.Longest(0));
    }

    [Fact]
    public void TenPointsOnYourOwnTurn_Win_LandmarksAndAll()
    {
        var g = Started();
        foreach (int c in Enumerable.Range(0, Corners).Where(g.Room).Take(3)) g.Camp[c] = 11;
        g.Pack = [(int)IslandCard.Landmark, (int)IslandCard.Landmark];
        Give(g, 0, 0, 0, 2, 2, 2);
        g.Do(new(Kind.Buy), Rng);
        Assert.Equal((Phase.Main, 8), (g.Now, g.Seen(0)));
        g.Do(new(Kind.Buy), Rng);
        Assert.Equal((Phase.Over, 10), (g.Now, g.Points(0)));
    }

    [Theory, InlineData(2, Difficulty.Medium, 0), InlineData(3, Difficulty.Easy, 0), InlineData(4, Difficulty.Medium, 0), InlineData(3, Difficulty.Medium, 1), InlineData(4, Difficulty.Easy, 1), InlineData(5, Difficulty.Medium, 2), InlineData(6, Difficulty.Easy, 2), InlineData(5, Difficulty.Medium, 3), InlineData(6, Difficulty.Easy, 3)]
    public void TheComputersPlayAWholeGame(int players, Difficulty level, int variant)
    {
        for (int seed = 0; seed < 5; seed++)
        {
            var (rules, board) = NewGame(players, seed, variant);
            for (int k = 0; k < 9000 && rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                var p = R.ToAct(board);
                int move = rules.ChooseAiMove(board, p, level)!.Value;
                var before = board.Clone();
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
                Assert.NotNull(rules.Describe(before, board, move / 10000 - 1, move % 10000, p));
                var g = rules.Read(board);
                for (int c = 0; c < Goods; c++) { Assert.Equal(g.Map.EachInBank, g.Bank[c] + g.Hand.Sum(h => h[c])); Assert.All(g.Hand, h => Assert.True(h[c] >= 0)); }
            }
            Assert.True(rules.CheckResult(board).IsWin());
        }
    }

    [Fact]
    public void Hard_PlaysAFewTurns()
    {
        var (rules, board) = NewGame();
        for (int k = 0; k < 20; k++)
        {
            int move = rules.ChooseAiMove(board, R.ToAct(board), Difficulty.Hard)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, R.ToAct(board));
        }
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
    }

    [Fact]
    public void WhoeverIsAsked_MayWantOneMore()
    {
        var g = Started(3);
        Give(g, 0, 2); Give(g, 1, 0, 1); Give(g, 2, 0, 1);
        g.Do(new(Kind.Offer, 0, 1, 1), Rng);
        Assert.Equal((Phase.Answer, 1), (g.Now, g.Actor));
        g.Do(new(Kind.More), Rng);
        Assert.Equal((Phase.Counter, 0, 1, 2), (g.Now, g.Actor, g.Asked, g.OfferMany));
        // Turned down, the next player hears the first offer.
        g.Do(new(Kind.Refuse), Rng);
        Assert.Equal((Phase.Answer, 2, 1), (g.Now, g.Actor, g.OfferMany));
        g.Do(new(Kind.More), Rng);
        g.Do(new(Kind.Accept), Rng);
        Assert.Equal((Phase.Main, 0, 0, 1, 2, 0), (g.Now, g.Actor, g.Hand[0][0], g.Hand[0][1], g.Hand[2][0], g.Hand[2][1]));
        // What one hasn't got can't be promised.
        Give(g, 0, 0, 0, 1); Give(g, 1, 0, 0, 0, 1);
        g.Do(new(Kind.Offer, 2, 3, 1), Rng);
        g.Do(new(Kind.More), Rng);
        Assert.Equal([new IslandMove(Kind.Refuse)], g.Options());
    }

    [Fact]
    public void AnOffer_MayBeForOnePlayerOnly()
    {
        var g = Started(3);
        Give(g, 0, 1); Give(g, 1, 0, 1); Give(g, 2, 0, 1);
        g.Do(new(Kind.Offer, 0, 1, 1, 2), Rng);
        Assert.Equal((Phase.Answer, 2), (g.Now, g.Actor));
        g.Do(new(Kind.Refuse), Rng);
        Assert.Equal((Phase.Main, 0), (g.Now, g.Actor));
    }

    // ── Open trading ────────────────────────────────────────────────

    [Fact]
    public void SeveralKindsOfGoods_CanBeTradedAtOnce()
    {
        var g = Started(3, open: true);
        Give(g, 0, 2, 0, 1); Give(g, 1, 0, 1); Give(g, 2, 0, 1, 0, 0, 2);
        int[] give = [2, 0, 1, 0, 0], want = [0, 1, 0, 0, 2];
        Assert.True(g.CanSwap(give, want));
        Assert.False(g.CanSwap([2, 1, 0, 0, 0], [0, 1, 0, 0, 0])); // the same good on both sides, and one they haven't got
        Assert.False(g.CanSwap(give, new int[5]));                  // no presents
        g.Do(new(Kind.Swap, Code(give), Code(want)), Rng);
        Assert.Equal((Phase.Answer, 2), (g.Now, g.Actor)); // the second player lacks the ore, so isn't asked
        g.Do(new(Kind.Accept), Rng);
        Assert.Equal(want, g.Hand[0]);
        Assert.Equal(give, g.Hand[2]);
        Assert.Equal((Phase.Main, 0), (g.Now, g.Actor));
    }

    [Fact]
    public void WhoeverIsAsked_MayOfferSomethingElse()
    {
        var g = Started(3, open: true);
        Give(g, 0, 1); Give(g, 1, 0, 1, 0, 2); Give(g, 2, 0, 1);
        g.Do(new(Kind.Swap, Code([1, 0, 0, 0, 0]), Code([0, 1, 0, 0, 0])), Rng);
        g.Do(new(Kind.Compose), Rng);
        Assert.Equal((Phase.Compose, 1), (g.Now, g.Actor));
        Assert.False(g.CanPropose([0, 0, 1, 0, 0], [1, 0, 0, 0, 0])); // no wool to give
        g.Do(new(Kind.Propose, Code([0, 0, 0, 2, 0]), Code([1, 0, 0, 0, 0])), Rng);
        Assert.Equal((Phase.Counter, 0, 1), (g.Now, g.Actor, g.Asked));
        // Turned down, the next player hears the first offer.
        g.Do(new(Kind.Refuse), Rng);
        Assert.Equal((Phase.Answer, 2, 1, 1), (g.Now, g.Actor, g.OfferWant, g.OfferMany));
        g.Do(new(Kind.Accept), Rng);
        Assert.Equal((0, 1, 1), (g.Hand[0][0], g.Hand[0][1], g.Hand[2][0]));
    }

    [Fact]
    public void ThePlayerWhoseTurnItIs_MayAskForOffers()
    {
        var g = Started(3, open: true);
        Give(g, 0, 1); Give(g, 2, 0, 0, 0, 0, 2);
        g.Do(new(Kind.Invite), Rng);
        Assert.Equal((Phase.Compose, 2, 1), (g.Now, g.Actor, g.Offers)); // the second has no cards at all
        // What the other hasn't got can be asked for, but not agreed to.
        g.Do(new(Kind.Propose, Code([0, 0, 0, 0, 2]), Code([0, 1, 0, 0, 0])), Rng);
        Assert.Equal([new IslandMove(Kind.Refuse)], g.Options());
        g.Do(new(Kind.Refuse), Rng);
        g.Do(new(Kind.Invite), Rng);
        g.Do(new(Kind.Propose, Code([0, 0, 0, 0, 2]), Code([1, 0, 0, 0, 0])), Rng);
        g.Do(new(Kind.Accept), Rng);
        Assert.Equal((0, 2, 1), (g.Hand[0][0], g.Hand[0][4], g.Hand[2][0]));
        Assert.True(g.CanInvite);
        g.Do(new(Kind.Invite), Rng);
        g.Do(new(Kind.Refuse), Rng);
        Assert.False(g.CanInvite || g.CanSwap([0, 0, 0, 0, 1], [1, 0, 0, 0, 0])); // three a turn
    }

    [Fact]
    public void OpenTrading_IsClickedTogether()
    {
        var (rules, board) = NewGame(3, 7, 1);
        for (int k = 0; k < 400 && !(rules.Read(board) is { Now: Phase.Main } now && now.Hand[now.Turn].Count(n => n > 0) >= 2); k++)
        {
            int move = rules.ChooseAiMove(board, R.ToAct(board), Difficulty.Easy)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, R.ToAct(board));
        }
        var g = rules.Read(board);
        var p = R.ToAct(board);
        if (rules.GetActions(board, p).Any(a => a.From == R.BackFrom)) rules.ExecuteMove(board, R.BackFrom, 0, p);
        int[] mine = [.. Enumerable.Range(0, Goods).Where(k => g.Hand[g.Turn][k] > 0)];
        foreach (int k in mine.Take(2)) rules.ExecuteMove(board, -1, R.Small.GoodCell(p, k), p);
        int other = Enumerable.Range(0, Goods).First(k => !mine.Take(2).Contains(k));
        for (int n = 0; n < 2; n++) rules.ExecuteMove(board, -1, R.Small.BankCells + other, p);
        Assert.Contains(rules.GetActions(board, p), a => a.From == R.OfferFrom && a.To == 0 && a.Label.Contains(" and ") && a.Label.Contains($"for 2 {R.GoodNames[other]}"));
        // Asking for a good takes it out of what is given.
        rules.ExecuteMove(board, -1, R.Small.BankCells + mine[0], p);
        Assert.Contains(rules.GetActions(board, p), a => a.From == R.OfferFrom && !a.Label.Split(" for ")[0].Contains(R.GoodNames[mine[0]]));
    }

    // ── Open offers ─────────────────────────────────────────────────

    private static readonly int[] Timber = [1, 0, 0, 0, 0], Clay = [0, 1, 0, 0, 0], Ore = [0, 0, 0, 0, 1], None = new int[5];
    private static IslandMove Leave(int[] give, int[] want) => new(Kind.Leave, Code(give), Code(want));

    [Fact]
    public void AnOfferLeftOpen_CanBeReplacedAndTakenBack()
    {
        var g = Started(3, open: true);
        Give(g, 0, 1, 0, 0, 0, 1);
        Assert.False(g.CanLeave([2, 0, 0, 0, 0], Clay)); // more than they have
        Assert.False(g.CanLeave(Timber, None));
        g.Do(Leave(Timber, Clay), Rng);
        g.Do(Leave(Ore, Clay), Rng);
        Assert.Equal([Ore, Clay], new[] { g.StandGives[0], g.StandWants[0] });
        Assert.Equal((Phase.Main, 0, 0), (g.Now, g.Actor, g.Offers));
        Assert.False(g.CanTakeUp(0)); // one's own
        g.Do(new(Kind.Leave), Rng);
        Assert.Equal([None, None], new[] { g.StandGives[0], g.StandWants[0] });
    }

    [Fact]
    public void AnOpenOffer_IsTakenOnSomeoneElsesTurn_UntilItsOwnersNext()
    {
        var g = Started(3, open: true);
        Give(g, 0, 1); Give(g, 1, 0, 0, 1); Give(g, 2, 0, 2);
        g.Do(Leave(Timber, Clay), Rng);
        g.Do(new(Kind.End), Rng);
        Assert.False(g.CanTakeUp(0)); // before the dice
        g.Now = Phase.Main;
        Assert.False(g.CanTakeUp(0)); // no clay
        g.Do(new(Kind.End), Rng);
        g.Now = Phase.Main;
        Assert.Contains(new IslandMove(Kind.TakeUp, 0), g.Options());
        var later = g.Copy();

        g.Do(new(Kind.TakeUp, 0), Rng);
        Assert.Equal([Clay, [1, 1, 0, 0, 0]], new[] { g.Hand[0], g.Hand[2] });
        Assert.Equal((Phase.Main, 2, 0, 0), (g.Now, g.Actor, g.Offers, g.StandGives[0].Sum()));

        Assert.Equal(Timber, later.StandGives[0]); // the copy has its own
        later.Do(new(Kind.End), Rng);
        Assert.Equal((0, 0), (later.Turn, later.StandGives[0].Sum()));
    }

    [Fact]
    public void AnOpenOffer_NeedsTheGoodsStillToBeThere_AndOpenTrading()
    {
        var g = Started(2, open: true);
        Give(g, 0, 1); Give(g, 1, 0, 1);
        g.Do(Leave(Timber, Clay), Rng);
        g.Turn = g.Actor = 1;
        Assert.True(g.CanTakeUp(0));
        g.Hand[0][0]--; g.Bank[0]++;
        Assert.False(g.CanTakeUp(0));
        var plain = Started(2);
        Give(plain, 0, 1);
        Assert.False(plain.CanLeave(Timber, Clay));
    }

    [Fact]
    public void WhatAnOpenOfferShows_IsKnownToTheOthers()
    {
        var g = Started(3, open: true);
        Give(g, 0, 0, 0, 0, 0, 2); Give(g, 1, 3, 3, 3, 3); Give(g, 2, 1);
        g.Do(Leave([0, 0, 0, 0, 2], Timber), Rng);
        for (int seed = 0; seed < 20; seed++) Assert.Equal(2, g.Guessed(2, new Random(seed)).Hand[0][4]);
    }

    [Theory, InlineData(4, R.OpenTrading), InlineData(6, R.LargerIsland)]
    public void OpenOffers_AreKeptOnTheGrid_ApartFromEverythingElse(int players, int variant)
    {
        var (rules, board) = NewGame(players, 5, variant);
        var at = R.Of(board);
        int[] cells = [.. Enumerable.Range(0, players).SelectMany(q => new[] { at.StandGive(q), at.StandWant(q) })];
        Assert.Equal(2 * players, cells.Distinct().Count());
        int[] others = [.. Enumerable.Range(0, 4).Select(k => at.TradeCells + k), .. Enumerable.Range(0, 6).Select(k => at.OwedCells + k)];
        Assert.Empty(cells.Intersect(others));
        for (int k = 0; k < 40 || rules.Read(board).Now != Phase.Main; k++) Step(rules, board, Difficulty.Easy);
        int mine = rules.Read(board).Turn; // it goes only when their next turn begins
        board.SetCount(at.StandGive(mine), Code([0, 0, 0, 0, 1]));
        board.SetCount(at.StandWant(mine), Code([0, 2, 0, 0, 0]));
        Step(rules, board, Difficulty.Easy); // writes everything anew
        var g = rules.Read(board);
        Assert.Equal([Ore, [0, 2, 0, 0, 0]], new[] { g.StandGives[mine], g.StandWants[mine] });
        Assert.All(g.Owed, n => Assert.Equal(0, n));
    }

    private static void Step(R rules, Board board, Difficulty level)
    {
        int move = rules.ChooseAiMove(board, R.ToAct(board), level)!.Value;
        rules.ExecuteMove(board, move / 10000 - 1, move % 10000, R.ToAct(board));
    }

    [Theory, InlineData(3, R.OpenTrading), InlineData(6, R.LargerIsland)]
    public void TheComputersLeaveOffersOpen_AndTakeThem(int players, int variant)
    {
        int left = 0, taken = 0;
        for (int seed = 0; seed < 5; seed++)
        {
            var (rules, board) = NewGame(players, seed, variant);
            for (int k = 0; k < 9000 && rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                var p = R.ToAct(board);
                int move = rules.ChooseAiMove(board, p, Difficulty.Medium)!.Value, from = move / 10000 - 1, to = move % 10000;
                var before = board.Clone();
                if (from is R.LeaveFrom or R.TakeUpFrom) Assert.Contains(rules.GetActions(board, p), a => a.From == from && a.To == to);
                rules.ExecuteMove(board, from, to, p);
                if (from == R.LeaveFrom) { left++; Assert.StartsWith("Leaves an offer open: 1 ", rules.Describe(before, board, from, to, p)); }
                if (from == R.TakeUpFrom) { taken++; Assert.Contains("open offer: 1 ", rules.Describe(before, board, from, to, p)); }
            }
        }
        Assert.True(left > 20 && taken > 5, $"{left} left, {taken} taken");
    }

    [Fact]
    public void ThePlayerToActSeesOpenOffers_AndCanTakeTheirOwnBack()
    {
        var (rules, board) = NewGame(3, 7, R.OpenTrading);
        while (rules.Read(board) is not { Now: Phase.Main, Turn: 1 }) Step(rules, board, Difficulty.Easy);
        var at = R.Of(board);
        board.SetCount(at.GivingCell, 0); board.SetCount(at.WantingCell, 0);
        for (int q = 0; q < 3; q++) { board.SetCount(at.StandGive(q), 0); board.SetCount(at.StandWant(q), 0); }
        board.SetCount(at.GoodCell(Player.X, 4), 1); board.SetCount(at.GoodCell(Player.O, 1), 1);
        board.SetCount(at.StandGive(0), Code(Ore)); board.SetCount(at.StandWant(0), Code(Clay));
        board.SetCount(at.StandGive(1), Code(Clay)); board.SetCount(at.StandWant(1), Code(Timber));
        Assert.Contains(rules.GetActions(board, Player.O), a => (a.From, a.To, a.Label) == (R.TakeUpFrom, 0, "Take X’s open offer: give 1 clay, get 1 ore"));
        Assert.Contains("X’s open offer: 1 ore for 1 clay.", rules.DescribePhase(board, Player.O, p => p.ToString()));
        rules.ExecuteMove(board, R.WithdrawFrom, 0, Player.O);
        Assert.Equal((0, 1), (rules.Read(board).StandGives[1].Sum(), rules.Read(board).StandGives[0].Sum()));
        Assert.DoesNotContain(rules.GetActions(board, Player.O), a => a.From == R.WithdrawFrom);
    }

    [Fact]
    public void TheComputerCannotTellWhatTheOthersHold()
    {
        for (int seed = 0; seed < 60; seed++)
        {
            var g = Started(3, open: true);
            var luck = new Random(seed);
            for (int q = 0; q < 3; q++) Give(g, q, luck.Next(3), luck.Next(3), luck.Next(3), luck.Next(3), luck.Next(3));
            // The third player's cards become as many others, which only the bank's piles could tell; those stay as they were.
            var other = g.Copy();
            var cards = Enumerable.Range(0, 5).SelectMany(k => Enumerable.Repeat(k, g.Hand[1][k] + g.Hand[2][k])).OrderBy(_ => luck.Next()).ToList();
            int first = g.Total(1);
            for (int q = 1; q < 3; q++) other.Hand[q] = [.. Enumerable.Range(0, 5).Select(k => (q == 1 ? cards.Take(first) : cards.Skip(first)).Count(c => c == k))];
            Assert.Equal(g.Pick(new Random(seed), 0.3), other.Pick(new Random(seed), 0.3));
        }
    }

    // ── The larger island ───────────────────────────────────────────

    [Fact]
    public void TheLargerIsland_HasItsShape()
    {
        var m = IslandMap.Large;
        Assert.Equal((80, 109, 30, 11), (m.Corners, m.Edges, m.Lands, m.Harbours));
        Assert.Equal((28, 30, 34), (m.Numbers.Length, m.Terrains.Length, m.CardsOf.Sum()));
        Assert.Equal(22, m.HarbourAt.Count(h => h >= 0));
        for (int seed = 0; seed < 10; seed++)
        {
            var g = Island.Deal(6, new Random(seed), m, true);
            Assert.Equal(2, g.Number.Count(n => n == 0));
            Assert.Equal(Desert, g.Terrain[g.Hexed]);
            for (int e = 0; e < m.Edges; e++) Assert.True(m.LandsAt[m.Ends[e].A].Intersect(m.LandsAt[m.Ends[e].B]).Count(l => g.Number[l] is 6 or 8) < 2);
        }
        Assert.Equal([5, 6], GameCatalog.Get(GameType.Landfall).PlayerCountsFor(R.LargerIsland));
        Assert.Equal([5, 6], GameCatalog.Get(GameType.Landfall).PlayerCountsFor(R.LargerIslandPlain));
        Assert.Equal(R.LargeSize, R.SizeFor(R.LargerIslandPlain));
        Assert.False(R.IsTradingOpen(R.LargerIslandPlain));
        Assert.True(R.IsTradingOpen(R.LargerIsland));
        Assert.Equal([2, 3, 4], GameCatalog.Get(GameType.Landfall).PlayerCountsFor(0));
    }

    [Fact]
    public void BetweenTurns_TheOthersMayBuild()
    {
        var g = Started(5, map: IslandMap.Large, open: true);
        Give(g, 2, 1, 1); Give(g, 4, 0, 0, 1, 1, 1);
        g.Do(new(Kind.End), Rng);
        Assert.Equal((Phase.Build, 2, 0), (g.Now, g.Actor, g.Turn)); // the second can't build anything
        Assert.DoesNotContain(g.Options(), m => m.Kind is not (Kind.Road or Kind.End));
        int roads = g.RoadsOf(2);
        g.Do(g.Options().First(m => m.Kind == Kind.Road), Rng);
        Assert.Equal((roads + 1, 0, Phase.Build, 2), (g.RoadsOf(2), g.Total(2), g.Now, g.Actor));
        g.Do(new(Kind.End), Rng);
        Assert.Equal((Phase.Build, 4), (g.Now, g.Actor));
        g.Do(new(Kind.Buy), Rng);
        Assert.Equal((1, 0), (g.Fortune[4].Sum(), g.Fresh.Sum()));
        g.Do(new(Kind.End), Rng);
        Assert.Equal((Phase.Roll, 1, 1), (g.Now, g.Actor, g.Turn));
    }

    [Fact]
    public void TheGridHoldsTheLargerIsland()
    {
        var (rules, board) = NewGame(6, 3, R.LargerIsland);
        for (int k = 0; k < 300; k++)
        {
            int move = rules.ChooseAiMove(board, R.ToAct(board), Difficulty.Medium)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, R.ToAct(board));
        }
        var g = rules.Read(board);
        Assert.Equal((6, 30, 109), (g.N, g.Terrain.Length, g.Road.Length));
        for (int c = 0; c < board.CellCount; c++)
        {
            Assert.NotNull(rules.Label(c, board.Size, board[c], board.GetPiece(c), board.GetCount(c), true));
            // Nothing secret where anyone would see it, and nothing to see among the secrets.
            if (rules.IsSecret(c)) Assert.Equal(PieceType.None, board.GetPiece(c));
        }
        Assert.True(rules.IsSecret(R.Large.SeedCell) && !rules.IsSecret(R.Large.BankCells));
    }
}
