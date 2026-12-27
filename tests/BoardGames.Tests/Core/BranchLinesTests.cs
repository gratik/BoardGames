using System;
using System.Collections.Generic;
using System.Linq;
using static BoardGames.App.Core.Services.Railway;
using R = BoardGames.App.Core.Services.BranchLinesRules;
using RailMove = BoardGames.App.Core.Services.Railway.Move;

namespace BoardGames.Tests.Core;

/// <summary>Branch Lines: the map, the deal, taking cards, building, tickets, the end, the count and the computer.</summary>
public class BranchLinesTests
{
    private static readonly Random Rng = new(3);

    private static (R Rules, Board Board) NewGame(int players = 2, int seed = 7)
    {
        var rules = new R(new Random(1));
        var board = new Board(new BoardConfiguration(R.Size, R.Size) { Players = players });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, R.DealFrom + seed, board.CellCount - 1, Player.X);
        return (rules, board);
    }

    /// <summary>A game after the first tickets, with the first player to move and empty hands.</summary>
    private static Railway Started(int players = 2)
    {
        var r = Railway.Deal(players, new Random(4));
        for (int k = 0; k < players; k++) r.Do(new(Kind.Keep, 7), Rng);
        r.Turn = 0;
        foreach (var h in r.Hand) Array.Clear(h);
        return r;
    }

    private static int Line(string a, string b, int colour = -1) => Array.FindIndex(Lines, l => (Cities[l.A], Cities[l.B]) is var c && (c == (a, b) || c == (b, a)) && (colour < 0 || l.Colour == colour));

    [Fact]
    public void TheMap_IsWhole_AndEveryTicketIsWorthItsShortestWay()
    {
        var r = Started();
        Array.Fill(r.Owner, 1);
        Assert.All(Enumerable.Range(1, Cities.Length - 1), c => Assert.True(r.Joined(0, 0, c)));
        Assert.All(Tickets, t => Assert.InRange(t.Points, 5, 22));
        Assert.Equal(30, Tickets.Distinct().Count());
        for (int l = 0; l < Lines.Length; l++) if (Beside[l] >= 0) Assert.Equal((l, Lines[l].A, Lines[l].B, Lines[l].Length), (Beside[Beside[l]], Lines[Beside[l]].A, Lines[Beside[l]].B, Lines[Beside[l]].Length));
    }

    [Fact]
    public void TheDeal_AndTheFirstTickets()
    {
        var (rules, board) = NewGame(3);
        var r = rules.Read(board);
        Assert.Equal((Phase.Choosing, 3, 110 - 12 - 5), (r.Now, r.Offer.Length, r.Pack.Count + r.Used.Sum()));
        Assert.All(r.Hand, h => Assert.Equal(4, h.Sum()));
        Assert.True(rules.IsSecret(R.Deck) && rules.IsSecret(R.TicketDeck) && rules.IsPrivate(R.CardCell(Player.O, 0), PieceType.Pawn));
        for (int k = 0; k < 3; k++)
        {
            var p = R.ToAct(board);
            rules.ExecuteMove(board, -1, R.OfferCells, p);
            Assert.DoesNotContain(R.KeepFrom, rules.GetAvailableMoves(board, p)); // at least two
            rules.ExecuteMove(board, -1, R.OfferCells + 2, p);
            rules.ExecuteMove(board, R.KeepFrom, 0, p);
        }
        r = rules.Read(board);
        Assert.All(r.Held, h => Assert.Equal(2, h.Count));
        Assert.Equal((Phase.Turn, 30 - 6), (r.Now, r.TicketPack.Count));
    }

    [Fact]
    public void TwoCardsATurn_ButAnOpenEngineIsTheWholeTurn()
    {
        var r = Started();
        r.Open = [Engine + 1, 2, 3, 4, 5];
        r.Do(new(Kind.Open, 1), Rng);
        Assert.Equal((Phase.Second, 0), (r.Now, r.Turn));
        Assert.DoesNotContain(new RailMove(Kind.Open, 0), r.Options());
        Assert.DoesNotContain(r.Options(), m => m.Kind is Kind.Ask or Kind.Build);
        r.Do(new(Kind.Blind), Rng);
        Assert.Equal((1, 2), (r.Turn, r.Hand[0].Sum()));
        r.Open[0] = Engine + 1;
        r.Do(new(Kind.Open, 0), Rng);
        Assert.Equal((0, 1), (r.Turn, r.Hand[1][Engine]));
    }

    [Fact]
    public void Building_TakesTheRightColour_EnginesForWhatIsMissing_AndGivesPoints()
    {
        var r = Started();
        int line = Line("Inverness", "Aberdeen");              // four red
        (r.Hand[0][1], r.Hand[0][2], r.Hand[0][Engine]) = (3, 5, 1);
        Assert.False(r.CanPay(0, line, 2));
        r.Do(new(Kind.Build, line, 1), Rng);
        Assert.Equal((7, TrainsEach - 4, 0, 5), (r.Points[0], r.Trains[0], r.Hand[0][Engine], r.Hand[0].Sum()));
        Assert.Equal(1, r.Owner[line]);
        int grey = Line("Inverness", "Fort William");
        r.Hand[1][2] = 2;
        Assert.True(r.CanPay(1, grey, 2) && !r.CanPay(1, grey, 3));
    }

    [Theory, InlineData(3, false), InlineData(4, true)]
    public void OnlyFourPlayersCanUseBothOfTwoLinesSideBySide(int players, bool both)
    {
        var r = Started(players);
        int a = Line("London", "Dover", 6), b = Line("London", "Dover", 4);
        r.Owner[a] = 1;
        Assert.False(r.Free(0, b));
        Assert.Equal(both, r.Free(1, b));
    }

    [Fact]
    public void TheCount_TicketsAndTheLongestRailway()
    {
        var r = Started();
        foreach (var (a, b) in new[] { ("London", "Oxford"), ("Oxford", "Birmingham"), ("Birmingham", "Liverpool"), ("London", "Dover") }) r.Owner[Line(a, b)] = 1;
        r.Held[0] = [Array.FindIndex(Tickets, t => (Cities[t.A], Cities[t.B]) == ("Liverpool", "London")), 0];
        r.Held[1] = [];
        int done = Tickets[r.Held[0][0]].Points;
        Assert.Equal(done - Tickets[0].Points, r.TicketScore(0));
        Assert.Equal(2 + 2 + 3 + 3, r.Longest(0));
        Assert.Equal([done - Tickets[0].Points + LongestBonus, 0], r.Totals());
    }

    [Fact]
    public void WithTwoCarriagesLeft_EveryoneHasOneMoreTurn()
    {
        var r = Started();
        r.Trains[0] = 4;
        r.Hand[0][2] = 2;
        r.Do(new(Kind.Build, Line("Inverness", "Fort William"), 2), Rng);
        Assert.Equal(2, r.Left);
        for (int k = 0; k < 4; k++) { Assert.NotEqual(Phase.Over, r.Now); r.Do(new(Kind.Blind), Rng); }
        Assert.Equal(Phase.Over, r.Now);
    }

    [Theory, InlineData(2, Difficulty.Medium), InlineData(3, Difficulty.Easy), InlineData(4, Difficulty.Medium)]
    public void TheComputersPlayAWholeGame(int players, Difficulty level)
    {
        for (int seed = 0; seed < 6; seed++)
        {
            var (rules, board) = NewGame(players, seed);
            for (int k = 0; k < 2500 && rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                var p = R.ToAct(board);
                int move = rules.ChooseAiMove(board, p, level)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
                var r = rules.Read(board);
                Assert.Equal(110, r.Pack.Count + r.Used.Sum() + r.Hand.Sum(h => h.Sum()) + r.Open.Count(c => c > 0));
                Assert.Equal(30, r.TicketPack.Count + r.Offer.Length + r.Held.Sum(h => h.Count));
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
            Assert.NotNull(rules.DescribeResult(board, p => p.ToString()));
        }
    }

    [Fact]
    public void Hard_PlaysAFewTurns()
    {
        var (rules, board) = NewGame();
        for (int k = 0; k < 12; k++)
        {
            int move = rules.ChooseAiMove(board, R.ToAct(board), Difficulty.Hard)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, R.ToAct(board));
        }
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
    }

    [Fact]
    public void Five_PlayAWholeGame_WithTheNewTicketsOutOfTheFifthRow()
    {
        var (rules, board) = NewGame(5);
        Assert.Equal(R.OfferCellsOfFive, R.Offered(board));
        for (int k = 0; k < 3000 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            var side = R.ToAct(board);
            int move = rules.ChooseAiMove(board, side, Difficulty.Medium)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, side);
            var r = rules.Read(board);
            Assert.Equal(PerColour * Colours + Engines, r.Pack.Count + r.Used.Sum() + r.Open.Count(c => c > 0) + r.Hand.Sum(h => h.Sum()));
            Assert.Equal(Tickets.Length, r.TicketPack.Count + r.Offer.Length + r.Held.Sum(h => h.Count));
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
    }

    [Fact]
    public void MoreEnginesThanNeeded_MayGoIntoAPayment()
    {
        var r = Started();
        int line = Line("Inverness", "Aberdeen"); // four red
        r.Hand[0][1] = 4;
        r.Hand[0][0] = 2;
        Assert.True(r.CanPay(0, line, 1, 2));
        Assert.False(r.CanPay(0, line, 1, 3)); // only two engines
        r.Do(new(Kind.Build, line, 1, 2), Rng);
        Assert.Equal((2, 0, 1), (r.Hand[0][1], r.Hand[0][0], r.Owner[line]));
        r = Started();
        r.Hand[0][1] = 3;
        r.Hand[0][0] = 3;
        Assert.Equal(3, r.Own(0, line, 1, 0));
        Assert.True(r.CanPay(0, line, 1, 2));
        Assert.False(r.CanPay(0, line, 1, 3)); // that would be engines alone, a payment of its own
    }

    // ── Ferries, tunnels and stations ───────────────────────────────

    private static Railway Fuller(int players = 2)
    {
        var r = Railway.Deal(players, new Random(4), fuller: true);
        for (int k = 0; k < players; k++) r.Do(new(Kind.Keep, 7), Rng);
        r.Turn = 0;
        foreach (var h in r.Hand) Array.Clear(h);
        return r;
    }

    private const int Red = 1, Green = 4;

    [Fact]
    public void AFerry_TakesItsEngines_AndAnyColour()
    {
        var r = Fuller();
        int line = Line("Swansea", "Penzance"); // five long, with two engines
        r.Hand[0][Green] = 6; r.Hand[0][Engine] = 1;
        Assert.False(r.CanPay(0, line, Green));
        r.Hand[0][Engine] = 2;
        Assert.True(r.CanPay(0, line, Green));
        r.Do(new(Kind.Build, line, Green), Rng);
        Assert.Equal((1, 3, 0, 10), (r.Owner[line], r.Hand[0][Green], r.Hand[0][Engine], r.Points[0]));
        var plain = Started();
        plain.Hand[0][Green] = 9;
        Assert.False(plain.CanPay(0, line, Green)); // red in the simple game
    }

    [Theory]
    [InlineData(new[] { 2, 3, 5 }, 0)]
    [InlineData(new[] { 4, 3, 5 }, 1)]
    [InlineData(new[] { 4, 0, 5 }, 2)]
    public void ATunnel_CostsMore_ForEachCardTurnedUpThatMatches(int[] turned, int more)
    {
        int line = Line("Manchester", "Sheffield"); // grey, two long
        var r = Fuller();
        r.Hand[0][Green] = 3; r.Hand[0][Engine] = 1;
        r.Pack.AddRange(turned);
        r.Do(new(Kind.Build, line, Green), Rng);
        if (more == 0) { Assert.Equal((1, 1, 1), (r.Owner[line], r.Hand[0][Green], r.Turn)); return; }
        Assert.Equal((Phase.Digging, more, 0, 3), (r.Now, r.More, r.Owner[line], r.Hand[0][Green]));
        var stopped = r.Copy();
        stopped.Do(new(Kind.Stop), Rng);
        Assert.Equal((0, 3, 1, 1), (stopped.Owner[line], stopped.Hand[0][Green], stopped.Hand[0][Engine], stopped.Turn));
        Assert.Equal(more == 1 ? [new(Kind.Dig, 0), new(Kind.Dig, 1), new(Kind.Stop)] : new RailMove[] { new(Kind.Dig, 1), new(Kind.Stop) }, r.Options());
        r.Do(r.Options()[0], Rng);
        Assert.Equal((1, 0, more == 1 ? 1 : 0), (r.Owner[line], r.Hand[0][Green], r.Hand[0][Engine]));
    }

    [Fact]
    public void ATunnelPaidInEngines_CountsOnlyEngines()
    {
        var r = Fuller();
        r.Hand[0][Engine] = 2;
        r.Pack.AddRange([4, 0, 5]);
        r.Do(new(Kind.Build, Line("Manchester", "Sheffield"), Engine), Rng);
        Assert.Equal((Phase.Digging, 1), (r.Now, r.More));
        Assert.Equal([new RailMove(Kind.Stop)], r.Options());
    }

    [Fact]
    public void AStation_BorrowsOneLine_ForTheTickets_AndCostsMoreEachTime()
    {
        var r = Fuller();
        r.Held[0] = [Array.FindIndex(Tickets, t => (Cities[t.A], Cities[t.B]) == ("Penzance", "Birmingham"))];
        r.Held[1] = [];
        foreach (var (a, b, owner) in new[] { ("Exeter", "Penzance", 1), ("Bristol", "Exeter", 2), ("Birmingham", "Bristol", 1) }) r.Owner[Line(a, b)] = owner;
        int worth = Tickets[r.Held[0][0]].Points;
        Assert.Equal(-worth, r.TicketScore(0));
        Assert.Equal(1, r.StationCost(0));
        r.Hand[0][Red] = 1;
        r.Do(new(Kind.Station, Array.IndexOf(Cities, "Exeter"), Red), Rng);
        Assert.Equal((worth, 2, 2, 0, 1), (r.TicketScore(0), r.StationsLeft(0), r.StationCost(0), r.Hand[0].Sum(), r.Turn));
        Assert.Equal([Line("Bristol", "Exeter")], r.Borrowed(0));
        Assert.Equal(worth + 8, r.Totals()[0] - r.Points[0] - (r.Longest(0) >= r.Longest(1) ? LongestBonus : 0));
        r.Turn = 0;
        r.Hand[0][Red] = 1;
        Assert.False(r.CanPayStation(0, Red));
        r.Hand[0][Engine] = 1;
        Assert.True(r.CanPayStation(0, Red));
        Assert.DoesNotContain(r.Options(), m => m.Kind == Kind.Station && Cities[m.What] == "Exeter"); // one to a town
    }

    [Fact]
    public void TheTownCells_AreFreeAndDifferent()
    {
        var cells = Enumerable.Range(0, Cities.Length).Select(R.TownCell).ToList();
        Assert.Equal(cells.Count, cells.Distinct().Count());
        Assert.All(cells, c => Assert.InRange(c, Lines.Length, 6 * R.Size - 1));
    }

    [Theory, InlineData(2, Difficulty.Medium), InlineData(3, Difficulty.Easy), InlineData(5, Difficulty.Medium), InlineData(2, Difficulty.Hard)]
    public void TheComputersFinishTheFullerGame_AndNoCardIsLost(int players, Difficulty level)
    {
        for (int seed = 0; seed < (level == Difficulty.Hard ? 1 : 6); seed++)
        {
            var rules = new R(new Random(seed));
            var board = new Board(new BoardConfiguration(R.Size, R.Size) { Players = players, Variant = 1 });
            rules.InitializeBoard(board);
            rules.ExecuteMove(board, R.DealFrom + seed, board.CellCount - 1, Player.X);
            for (int k = 0; k < (level == Difficulty.Hard ? 60 : 4000) && rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                var p = R.ToAct(board);
                Assert.All(rules.GetActions(board, p), a => Assert.Contains(a.To, rules.GetValidDestinations(board, a.From, p)));
                Assert.False(string.IsNullOrWhiteSpace(rules.DescribePhase(board, p)));
                int move = rules.ChooseAiMove(board, p, level)!.Value;
                Assert.Contains(move % 10000, rules.GetValidDestinations(board, move / 10000 - 1, p));
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
                var r = rules.Read(board);
                Assert.Equal(110, r.Hand.Sum(h => h.Sum()) + r.Pack.Count + r.Used.Sum() + r.Open.Count(c => c > 0));
            }
            if (level != Difficulty.Hard) Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
        }
    }
}
