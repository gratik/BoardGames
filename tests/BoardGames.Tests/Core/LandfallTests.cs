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

    private static (R Rules, Board Board) NewGame(int players = 3, int seed = 7)
    {
        var rules = new R(new Random(1));
        var board = new Board(new BoardConfiguration(R.Size, R.Size) { Players = players });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, R.DealFrom + seed, board.CellCount - 1, Player.X);
        return (rules, board);
    }

    /// <summary>A game with the first camps down, empty hands, and the first player about to build.</summary>
    private static Island Started(int players = 2, int seed = 4)
    {
        var rng = new Random(seed);
        var g = Island.Deal(players, rng);
        while (g.Now != Phase.Roll) g.Do(g.Pick(rng, 0), rng);
        for (int p = 0; p < players; p++) for (int k = 0; k < Goods; k++) { g.Bank[k] += g.Hand[p][k]; g.Hand[p][k] = 0; }
        (g.Now, g.Rolled) = (Phase.Main, true);
        return g;
    }

    private static void Give(Island g, int p, params int[] goods) { for (int k = 0; k < goods.Length; k++) { g.Hand[p][k] += goods[k]; g.Bank[k] -= goods[k]; } }

    [Fact]
    public void TheIsland_HasItsShape()
    {
        Assert.Equal((Corners, Edges, Lands), (CornerAt.Length, Ends.Length, LandAt.Length));
        Assert.All(Next, n => Assert.InRange(n.Length, 2, 3));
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
        Assert.True(rules.IsSecret(R.Deck) && rules.IsSecret(R.FreshCells) && rules.IsSecret(R.SeedCell) && rules.IsPrivate(R.GoodCell(Player.O, 0), PieceType.Pawn) && !rules.IsSecret(R.GivingCell));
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
        Assert.All(Next[camp], c => Assert.False(g.Room(c)));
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
        g.Camp[Ends[HarbourEdge[0]].A] = 1;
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

    [Theory, InlineData(2, Difficulty.Medium), InlineData(3, Difficulty.Easy), InlineData(4, Difficulty.Medium)]
    public void TheComputersPlayAWholeGame(int players, Difficulty level)
    {
        for (int seed = 0; seed < 5; seed++)
        {
            var (rules, board) = NewGame(players, seed);
            for (int k = 0; k < 6000 && rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                var p = R.ToAct(board);
                int move = rules.ChooseAiMove(board, p, level)!.Value;
                var before = board.Clone();
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
                Assert.NotNull(rules.Describe(before, board, move / 10000 - 1, move % 10000, p));
                var g = rules.Read(board);
                for (int c = 0; c < Goods; c++) Assert.Equal(EachInBank, g.Bank[c] + g.Hand.Sum(h => h[c]));
            }
            Assert.Contains(rules.CheckResult(board), new[] { Player.X.WinFor(), Player.O.WinFor(), ((Player)3).WinFor(), ((Player)4).WinFor() });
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
}
