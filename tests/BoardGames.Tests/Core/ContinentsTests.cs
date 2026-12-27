using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static BoardGames.App.Core.Services.Conquest;
using R = BoardGames.App.Core.Services.ContinentsRules;
using WarMove = BoardGames.App.Core.Services.Conquest.Move;

namespace BoardGames.Tests.Core;

/// <summary>Continents: the map, the deal, placing, fighting, cards, the end and the computer.</summary>
public class ContinentsTests
{
    /// <summary>Always throws the numbers given, one after another.</summary>
    private sealed class Dice(params int[] throws) : Random
    {
        private int _k;
        public override int Next(int max) => max == 6 ? throws[_k++ % throws.Length] - 1 : 0;
    }

    private static readonly Random Rng = new(3);

    private static (R Rules, Board Board) NewGame(int players = 3, int seed = 7, int variant = 0)
    {
        var rules = new R(new Random(1));
        var board = new Board(new BoardConfiguration(R.Size, R.Size) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, R.DealFrom + seed, board.CellCount - 1, Player.X);
        return (rules, board);
    }

    /// <summary>The first player about to attack, holding only Alaska with some armies; the second has the rest with one each.</summary>
    private static Conquest Attacking(int armies, bool whole = true)
    {
        var g = Conquest.Deal(2, whole, new Random(1));
        Array.Fill(g.Owner, 2); Array.Fill(g.Armies, 1);
        (g.Owner[0], g.Armies[0], g.Now) = (1, armies, Phase.Attack);
        return g;
    }

    [Fact]
    public void TheMap_IsOnePiece_AndMatchesTheDrawing()
    {
        Assert.Equal((Regions, Regions), (Names.Length, Continent.Length));
        var seen = new HashSet<int> { 0 };
        var queue = new Queue<int>(seen);
        while (queue.Count > 0) foreach (int r in Near[queue.Dequeue()]) if (seen.Add(r)) queue.Enqueue(r);
        Assert.Equal(Regions, seen.Count);
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root!.FullName, "BoardGames.slnx"))) root = root.Parent;
        var drawn = File.ReadLines(Path.Combine(root.FullName, "src/BoardGames.App/wwwroot/js/board3d/modern/continentsMap.js")).Where(l => l.StartsWith("    ['")).Select(l => l.Split('\'', ',')).Select(l => (l[1], int.Parse(l[3])));
        Assert.Equal(Names.Zip(Continent), drawn);
    }

    [Theory, InlineData(2), InlineData(4), InlineData(6)]
    public void TheDeal_AndTheMuster(int players)
    {
        var (rules, board) = NewGame(players);
        var g = rules.Read(board);
        Assert.Equal(Phase.Muster, g.Now);
        Assert.InRange(Enumerable.Range(0, players).Max(g.Count) - Enumerable.Range(0, players).Min(g.Count), 0, 1);
        Assert.Equal(players == 2 ? 13 : 0, g.Owner.Count(o => o == 0));
        rules.ExecuteMove(board, -1, Array.IndexOf(g.Owner, 1), Player.X);
        rules.ExecuteMove(board, R.RestFrom, 0, Player.X);
        Assert.Equal(Player.O, R.ToAct(board));
        while (rules.Read(board).Now == Phase.Muster) rules.ExecuteMove(board, R.ForMeFrom, 0, R.ToAct(board));
        g = rules.Read(board);
        Assert.Equal((Phase.Place, 0, g.Income(0)), (g.Now, g.Turn, g.Left));
        for (int p = 0; p < players; p++) Assert.Equal(StartWith[players] + Later(players, p), g.ArmiesOf(p));
        Assert.True(rules.IsSecret(R.Deck) && rules.IsSecret(R.UsedCells) && rules.IsSecret(R.SeedCell) && rules.IsPrivate(R.HandCell(Player.O, 0), PieceType.Pawn));
    }

    [Fact]
    public void Continents_BringMoreArmies()
    {
        var g = Attacking(5);
        Assert.Equal(3, g.Income(0));
        for (int r = 35; r < 40; r++) g.Owner[r] = 1;
        Assert.Equal(3 + 2, g.Income(0));
        Assert.Equal(34 / 3 + 2 + 5 + 3 + 7, g.Income(1));
    }

    [Fact]
    public void Dice_HighestAgainstHighest_TiesToTheDefender_ThenMarchIn()
    {
        var g = Attacking(5);
        g.Armies[1] = 3;
        g.Do(new(Kind.Attack, 0, 1), new Dice(6, 3, 2, 5, 3)); // 6-5 won, 3-3 lost
        Assert.Equal((4, 2, Phase.Attack), (g.Armies[0], g.Armies[1], g.Now));
        g.Do(new(Kind.Attack, 0, 1), new Dice(6, 6, 1, 5, 5));
        Assert.Equal((Phase.Attack, 1, 1, 3), (g.Now, g.Owner[1], g.Armies[0], g.Armies[1])); // three march in, which is all there are
    }

    [Fact]
    public void MarchingIn_AtLeastAsManyAsDice()
    {
        var g = Attacking(8);
        g.Do(new(Kind.Attack, 0, 1), new Dice(6, 6, 6, 1));
        Assert.Equal((Phase.March, 1), (g.Now, g.Owner[1]));
        Assert.Equal([3, 4, 5, 6, 7], g.Options().Select(m => m.Many));
        g.Do(new(Kind.March, 0, 0, 5), Rng);
        Assert.Equal((3, 5, Phase.Attack), (g.Armies[0], g.Armies[1], g.Now));
        g.Do(new(Kind.End), Rng);
        Assert.Single(g.Hand[0]); // a card for the region taken
        Assert.Equal(1, g.Turn);
    }

    [Fact]
    public void Sets_OfThree_BringMoreEachTime()
    {
        Assert.Equal([4, 6, 8, 10, 12, 15, 20, 25], Enumerable.Range(0, 8).Select(SetWorth));
        var g = Attacking(5);
        g.Now = Phase.Place; g.Left = 3;
        g.Hand[0] = [1, 4, 8, 10];                      // three riders and a cannon
        Assert.Equal([1, 4, 10], g.BestSet(0)!);
        g.Hand[0] = [1, 2, 5];
        Assert.Null(g.BestSet(0));
        g.Hand[0] = [0, 4, Wild, 5];                     // one of each before using the flag; Alaska is ours
        Assert.Equal([0, 4, 5], g.BestSet(0)!);
        g.Do(new(Kind.Trade), Rng);
        Assert.Equal((7, 7, 1), (g.Armies[0], g.Left, g.Hand[0].Count));
        g.Hand[0] = [0, 4, 5, 7, 8];
        Assert.Equal([new WarMove(Kind.Trade)], g.Options());
    }

    [Fact]
    public void KnockingSomeoneOut_TakesTheirCards_AndTheLastOneWins()
    {
        var g = Conquest.Deal(3, true, new Random(1));
        Array.Fill(g.Owner, 3); Array.Fill(g.Armies, 1);
        (g.Owner[0], g.Armies[0], g.Owner[1], g.Now) = (1, 9, 2, Phase.Attack);
        g.Hand[0] = [0, 1, 2]; g.Hand[1] = [3, 4, 5];
        g.Do(new(Kind.Attack, 0, 1), new Dice(6, 6, 6, 1));
        Assert.Equal((6, 0), (g.Hand[0].Count, g.Hand[1].Count));
        g.Do(new(Kind.March, 0, 0, 8), Rng);
        Assert.True(g.MustTrade);
        g.Do(new(Kind.Trade), Rng);
        g.Do(new(Kind.Place, 1, 0, g.Left), Rng);
        Assert.Equal(Phase.Attack, g.Now);
        g.Do(new(Kind.End), Rng);
        Assert.Equal(2, g.Turn);                          // the one who is out is passed over
        Array.Fill(g.Owner, 1); g.Owner[2] = 3; g.Armies[1] = 9; g.Turn = 0; g.Now = Phase.Attack;
        g.Do(new(Kind.Attack, 1, 2), new Dice(6, 6, 6, 1));
        Assert.Equal(Phase.Over, g.Now);
    }

    [Theory, InlineData(false, true), InlineData(true, false)]
    public void TheShortGame_EndsAtTwentySixRegions(bool whole, bool over)
    {
        var g = Attacking(5, whole);
        for (int r = 15; r < 39; r++) g.Owner[r] = 1;
        g.Do(new(Kind.Attack, 0, 1), new Dice(6, 6, 6, 1));
        Assert.Equal(over, g.Now == Phase.Over);
    }

    [Fact]
    public void WinChance_IsRight()
    {
        Assert.Equal(15 / 36.0, WinChance(1, 1), 6);
        Assert.Equal(0, WinChance(0, 1));
        Assert.InRange(WinChance(10, 10), 0.4, 0.6);
        Assert.InRange(WinChance(200, 20), 0.99, 1);
    }

    [Theory, InlineData(2, Difficulty.Medium, 1), InlineData(3, Difficulty.Easy, 0), InlineData(6, Difficulty.Medium, 0)]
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
                Assert.Equal(AllCards, g.Pack.Count + g.Used.Count + g.Hand.Sum(h => h.Count));
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
        }
    }

    [Fact]
    public void Hard_PlaysAFewTurns()
    {
        var (rules, board) = NewGame();
        for (int k = 0; k < 15; k++)
        {
            int move = rules.ChooseAiMove(board, R.ToAct(board), Difficulty.Hard)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, R.ToAct(board));
        }
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
    }

    // ── The long start, the dice and the missions ───────────────────

    [Theory, InlineData(2), InlineData(3), InlineData(6)]
    public void TheLongStart_ClaimsRegions_ThenPlacesOneArmyAtATime(int players)
    {
        var (rules, board) = NewGame(players, variant: 2);
        var g = rules.Read(board);
        int free = g.Armies.Count(a => a == 0);
        Assert.Equal((true, players == 2 ? 27 : 40), (g.Claiming, free));
        int first = Array.IndexOf(g.Armies, 0);
        rules.ExecuteMove(board, -1, first, Player.X);
        Assert.Equal((Player.X, 1, Player.O), (board[first], board.GetCount(first), R.ToAct(board)));
        Assert.DoesNotContain(first, rules.GetValidDestinations(board, -1, Player.O)); // taken
        for (int k = 1; k < free; k++) rules.ExecuteMove(board, -1, rules.GetValidDestinations(board, -1, R.ToAct(board))[0], R.ToAct(board));
        g = rules.Read(board);
        Assert.Equal((false, Phase.Muster, 1), (g.Claiming, g.Now, g.Left));
        while (rules.Read(board) is { Now: Phase.Muster } now)
        {
            Assert.Equal(0, now.Auto >> now.Turn & 1); // whoever asked isn't asked again
            rules.ExecuteMove(board, R.ForMeFrom, 0, R.ToAct(board));
        }
        g = rules.Read(board);
        Assert.Equal((Phase.Place, 0), (g.Now, g.Turn));
        for (int p = 0; p < players; p++) Assert.Equal(StartWith[players] + Later(players, p), g.ArmiesOf(p));
    }

    [Fact]
    public void TheAttacker_MayThrowFewerDice()
    {
        var g = Attacking(6);
        g.MostDice = 1;
        g.Armies[1] = 3;
        g.Do(new(Kind.Attack, 0, 1), new Dice(6, 1, 1));
        Assert.Equal((2, 6, 1), (g.Armies[1], g.Armies[0], g.LastA)); // one die, one army
        var (rules, board) = NewGame(2, variant: 2);
        Assert.DoesNotContain(rules.GetActions(board, Player.X), a => a.From > R.DiceFrom && a.From <= R.DiceFrom + 3);
    }

    [Fact]
    public void AnotherSetThanTheBest_MayBeHandedIn()
    {
        var g = Attacking(5);
        g.Now = Phase.Place;
        g.Hand[0] = [3, 6, 9, 12]; // four scouts
        var sets = g.SetsOf(0);
        Assert.Equal(4, sets.Count);
        g.Do(new(Kind.Trade, 3), Rng);
        Assert.Equal([3, 6, 9, 12], g.Hand[0].Concat(sets[3]).Order());
    }

    [Theory]
    [InlineData(1, 18, 2, true), InlineData(1, 18, 1, false), InlineData(1, 17, 2, false), InlineData(2, 24, 1, true), InlineData(2, 23, 1, false)]
    public void Missions_CountRegionsAndArmies(int mission, int regions, int armies, bool done)
    {
        var g = Conquest.Deal(3, true, new Random(1), missions: true);
        for (int r = 0; r < Regions; r++) (g.Owner[r], g.Armies[r]) = (r < regions ? 1 : 2, armies);
        g.Mission = [mission, 3, 4];
        Assert.Equal(done, g.Accomplished(0));
    }

    [Theory]
    [InlineData(3, "4 1", true), InlineData(3, "4 0", false), InlineData(7, "2 1", false), InlineData(7, "2 1 5", true), InlineData(8, "2 5 3", true), InlineData(8, "2 3 1", false)]
    public void Missions_AskForContinents(int mission, string held, bool done)
    {
        var g = Conquest.Deal(3, true, new Random(1), missions: true);
        var mine = held.Split(' ').Select(int.Parse).ToList();
        for (int r = 0; r < Regions; r++) g.Owner[r] = mine.Contains(Continent[r]) ? 1 : 2;
        g.Mission = [mission, 3, 4];
        Assert.Equal(done, g.Accomplished(0));
    }

    [Fact]
    public void AMissionIsLookedAtWhenATurnEnds_AndAnybodyMayHaveBeenHelped()
    {
        var (rules, board) = NewGame(3, variant: 3);
        var g = rules.Read(board);
        Assert.Equal(3, g.Mission.Distinct().Count());
        Assert.True(rules.IsPrivate(R.InfoCell(Player.O, 4), board.GetPiece(R.InfoCell(Player.O, 4))));
        // The third player is to be knocked out: that is the second player's mission, but the first player does it.
        Array.Fill(g.Owner, 1); Array.Fill(g.Armies, 1);
        for (int r = 20; r < 40; r++) g.Owner[r] = 2;
        g.Mission = [4, 8 + 3, 1];
        g.Now = Phase.Attack;
        g.Do(new(Kind.End), Rng);
        Assert.Equal((Phase.Over, 1), (g.Now, g.Turn));
        // One's own name means 24 regions instead.
        g.Mission = [8 + 1, 3, 4];
        Assert.False(g.Accomplished(0));
        g.Owner[20] = g.Owner[21] = g.Owner[22] = g.Owner[23] = 1;
        Assert.True(g.Accomplished(0));
    }

    [Theory, InlineData(3, 2), InlineData(2, 3), InlineData(4, 3), InlineData(6, 3)]
    public void TheComputersPlayTheNewSetsToTheEnd(int players, int variant)
    {
        var (rules, board) = NewGame(players, variant: variant);
        for (int k = 0; k < 60_000 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            var side = R.ToAct(board);
            int move = rules.ChooseAiMove(board, side, Difficulty.Medium)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, side);
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
        if (variant == 3) Assert.True(rules.Read(board) is var g && (g.Accomplished(g.Turn) || Enumerable.Range(0, players).Count(p => g.Count(p) > 0) == 1));
    }

    [Fact]
    public void TheScreenIsOnlyPassed_WhenSomebodyHoldsSomethingSecret()
    {
        var (rules, board) = NewGame(3, variant: 1);
        Assert.False(PieceVisibility.HasPrivateInformation(GameType.Continents, rules, board));
        (rules, board) = NewGame(3, variant: 3);
        Assert.True(PieceVisibility.HasPrivateInformation(GameType.Continents, rules, board));
    }

    [Fact]
    public void ADefender_MayChooseToThrowOneDie()
    {
        var g = Attacking(5);
        g.Armies[Near[0][0]] = 4;
        g.OneDie = 2; // the second player
        g.Do(new(Kind.Attack, 0, Near[0][0]), new Dice(6, 6, 6, 1));
        Assert.Equal((5, 3, 0), (g.Armies[0], g.Armies[Near[0][0]], g.Dice[4]));
        var (rules, board) = NewGame(2, variant: 2);
        Assert.DoesNotContain(rules.GetActions(board, TableGame.ToAct(board)), a => a.From == R.DefendFrom); // only once the attacks begin
    }
}
