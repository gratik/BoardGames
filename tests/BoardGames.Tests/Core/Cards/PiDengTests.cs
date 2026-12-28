using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Cards;
using Xunit;
using static BoardGames.Tests.Core.Cards.CardTestKit;

namespace BoardGames.Tests.Core.Cards;

public class PiDengTests
{
    private readonly PiDengRules _rules = new(new Random(4));

    /// <summary>Player 1 to move, player 2 the dealer; the pile turns its last card first, and every other card is out of the game.</summary>
    private Board Position(string table, string hand, string other, string pile)
    {
        var board = Dealt(_rules, 2);
        return Arrange(board, t =>
        {
            t.ClearTable();
            Array.Clear(t.Where);
            t.Piles[0] = t.Piles[1] = 0;
            t.SetScore(0, 0);
            t.SetScore(1, 0);
            SetHands(t, hand, other);
            var lying = Pack(table);
            for (int k = 0; k < lying.Count; k++) { t.Table[k] = lying[k]; t.Where[lying[k]] = CardTable.Gone; }
            t.Stock.Clear();
            t.Stock.AddRange(Pack(pile));
            (t.Dealer, t.Turn, t.Stage) = (1, 0, PiDengRules.PlayStage);
        });
    }

    private CardTable Play(Board board, int code)
    {
        var t = Read(board);
        Assert.Contains(code, _rules.Moves(t));
        _rules.Play(t, code);
        t.Save(board);
        return Read(board);
    }

    private static List<int> Won(CardTable t, int seat) => [.. Enumerable.Range(0, Card.Count).Where(c => t.Where[c] == seat + 1)];
    private static List<int> Lying(CardTable t) => [.. t.Table.Where(c => c >= 0)];

    [Theory]
    [InlineData("AS", "9C")]
    [InlineData("2S", "8C")]
    [InlineData("3S", "7C")]
    [InlineData("4S", "6C")]
    [InlineData("5S", "5C")]
    [InlineData("TS", "TC")]
    [InlineData("JS", "JC")]
    [InlineData("QS", "QC")]
    [InlineData("KS", "KC")]
    public void ACardTakesOnlyWhatMakesTen_OrItsOwnKindFromTenUp(string card, string match)
    {
        var t = Read(Position("AC 2C 3C 4C 5C 6C 7C 8C 9C TC JC QC KC", card, "2D", "2H"));
        Assert.Equal([C(match)], _rules.Takes(t, C(card)).SelectMany(x => x));
    }

    [Fact]
    public void ACardThatCanTakeMust_AndTakesOneCardOfYourChoice()
    {
        var t = Read(Position("9C 9D KS", "AS 2S", "3D", "2H"));
        // The ace takes either nine; the two has no eight, and may only be laid down.
        Assert.Equal([100 + C("AS"), 200 + C("AS"), C("2S")], _rules.Moves(t).OrderBy(m => m == C("2S") ? 999 : m));
    }

    [Fact]
    public void AfterYourCardThePileTurnsOne_WhichTakesByItselfWhenItHasOneMatch()
    {
        var board = Position("9C 8D KS", "AS 3S", "3D 4D", "4C 2H");
        var t = Play(board, 100 + C("AS"));
        Assert.Equal(new[] { C("AS"), C("9C"), C("2H"), C("8D") }.Order(), Won(t, 0));
        Assert.Equal([C("KS")], Lying(t));
        Assert.Equal((PiDengRules.PlayStage, 1, 4, 10), (t.Stage, t.Turn, t.Piles[0], t.Score(0)));
    }

    [Fact]
    public void ACardWithoutAMatchStays_AndSoDoesTheTurnedOne_WhichMayTakeTheCardJustLaidDown()
    {
        var t = Play(Position("KS", "3S 4S", "3D 4D", "4C 2H"), C("3S"));
        Assert.Equal(new[] { C("KS"), C("3S"), C("2H") }.Order(), Lying(t).Order());
        t = Play(Position("KS", "3S 4S", "3D 4D", "4C 7H"), C("3S"));
        Assert.Equal(new[] { C("3S"), C("7H") }.Order(), Won(t, 0));
    }

    [Fact]
    public void ATurnedCardWithTwoMatchesIsYourChoice()
    {
        var board = Position("8C 8D KS", "4S 3S", "3D 4D", "4C 2H");
        var t = Play(board, C("4S"));
        Assert.Equal((PiDengRules.TurnStage, 0, C("2H")), (t.Stage, t.Turn, t.Turned));
        Assert.Equal([100 + C("2H"), 200 + C("2H")], _rules.Moves(t));
        var actions = _rules.GetActions(board, Player.X);
        Assert.Equal(new[] { C("8C"), C("8D") }, actions.Select(a => t.Table[Enumerable.Range(0, 25).Single(k => CardTable.TableCell(k) == a.Cell)]));
        Assert.Contains("Choose the card it takes", _rules.DescribePhase(board, Player.X));

        var red = actions[1];
        _rules.ExecuteMove(board, red.From, red.To, Player.X);
        t = Read(board);
        Assert.Equal(new[] { C("2H"), C("8D") }.Order(), Won(t, 0));
        Assert.Equal((PiDengRules.PlayStage, 1, -1), (t.Stage, t.Turn, t.Turned));
        Assert.Contains(C("8C"), Lying(t));
    }

    [Theory]
    [InlineData("TS TH TD 5C", 3, 20)]
    [InlineData("KS KH KC 5C", 3, 10)]
    [InlineData("JS JH JC JD 5C", 4, 20)]
    [InlineData("QS QH QC KS KH KD", 6, 30)]
    [InlineData("5S 5H 5D KS KH", 0, 0)]
    public void ThreeTensOrCourtCardsOfAKindGoToThePlayerWhoStarts_ThreeFivesStay(string table, int cards, int points)
    {
        var t = Read(Position(table, "2S", "2D", "2H"));
        PiDengRules.TakeSets(t);
        Assert.Equal((cards, 0, points), (t.Piles[0], t.Piles[1], t.Score(0)));
        Assert.Equal(Pack(table).Count - cards, Lying(t).Count);
    }

    [Fact]
    public void TheDealGivesTenEach_AndClearsSetsForTheStarter()
    {
        int sets = 0;
        for (int seed = 0; seed < 300; seed++)
        {
            var t = Read(Dealt(_rules, 2, 0, seed));
            Assert.Equal((10, 10, 20, 1), (t.Hands[0].Count, t.Hands[1].Count, t.Stock.Count, t.Turn));
            Assert.Equal((12, 0), (Lying(t).Count + t.Piles[1], t.Piles[0]));
            Assert.DoesNotContain(Lying(t).Where(c => Card.Rank(c) >= 10).GroupBy(Card.Rank), g => g.Count() >= 3);
            Assert.Equal(PiDengRules.Points(t, 1), t.Score(1));
            if (t.Piles[1] > 0) sets++;
        }
        Assert.True(sets > 5, $"{sets} deals in 300 had a set");
    }

    [Theory]
    [InlineData("AH", 20)]
    [InlineData("AH 9D", 39)]
    [InlineData("AH 9C", 20)] // a black nine lifts nothing
    [InlineData("AH AD 9D", 59)] // one nine lifts one ace
    [InlineData("AH 9H 9D", 48)]
    [InlineData("AH AD 9H 9D", 78)]
    [InlineData("AS KS TC 7C", 0)]
    [InlineData("2H 7D TH JD QH KD", 49)]
    public void OnlyRedCardsScore_AndARedNineLiftsARedAce(string cards, int points)
    {
        var t = new CardTable(2);
        foreach (int c in Pack(cards)) t.Where[c] = 1;
        Assert.Equal((points, 0), (PiDengRules.Points(t, 0), PiDengRules.Points(t, 1)));
    }

    [Fact]
    public void WhenThePileIsUsedUp_TheDealerGetsWhatIsLeft_AndTheHigherTotalWins()
    {
        // Player 2 deals and plays last.
        var board = Position("9C KH", "AH", "3S", "4S 2H");
        Play(board, 100 + C("AH"));
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board));
        var t = Play(board, C("3S"));
        Assert.Equal(new[] { C("KH"), C("2H"), C("3S"), C("4S") }.Order(), Won(t, 1));
        Assert.Equal((20, 12), (t.Score(0), t.Score(1)));
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board));
        Assert.Contains("P1 wins. P1 20, P2 12.", _rules.DescribeResult(board, p => p == Player.X ? "P1" : "P2"));
        Assert.Empty(_rules.GetAvailableMoves(board, Player.X));
    }

    [Fact]
    public void EqualTotalsAreADraw()
    {
        var board = Position("9C KH", "TC", "JS", "4S QD");
        Arrange(board, t => { t.Where[C("AH")] = 1; t.SetScore(0, 20); });
        Play(board, C("TC"));
        Play(board, C("JS"));
        Assert.Equal((20, 20), (Read(board).Score(0), Read(board).Score(1)));
        Assert.Equal(GameResult.Draw, _rules.CheckResult(board));
        Assert.Contains("Equal totals", _rules.DescribeResult(board, p => p.ToString()));
    }

    [Theory]
    [InlineData("9C 8D KS", "AS", "2H", 100, "takes 9♣ with the A♠, turns 2♥, takes 8♦")]
    [InlineData("9C 8D KS", "4S", "3H", 0, "lays down the 4♠, turns 3♥, stays")]
    [InlineData("8C 8D KS", "4S", "2H", 0, "lays down the 4♠, turns 2♥")]
    public void TheMoveListTellsBothHalvesOfATurn(string table, string card, string turned, int take, string told)
    {
        var board = Position(table, $"{card} 6S", "3D 4D", $"4C {turned}");
        var before = board.Clone();
        var (from, to) = Find(board, take + C(card));
        _rules.ExecuteMove(board, from, to, Player.X);
        Assert.Equal(told, _rules.Describe(before, board, from, to, Player.X));
    }

    private (int From, int To) Find(Board board, int code)
    {
        foreach (int from in _rules.GetAvailableMoves(board, Player.X))
            foreach (int to in _rules.GetValidDestinations(board, from, Player.X))
            {
                var copy = board.Clone();
                _rules.ExecuteMove(copy, from, to, Player.X);
                var want = Read(board);
                _rules.Play(want, code);
                if (Read(copy).Where.SequenceEqual(want.Where) && Read(copy).Hands[0].SequenceEqual(want.Hands[0])) return (from, to);
            }
        throw new InvalidOperationException("No such move.");
    }

    [Fact]
    public void WholeGamesEndAfterTwentyTurns_WithEveryCardInPlace()
    {
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
            for (int seed = 0; seed < (level == Difficulty.Hard ? 2 : 40); seed++)
            {
                var rules = new PiDengRules(new Random(seed));
                var board = Dealt(rules, 2, 0, seed);
                int turns = 0;
                for (int step = 0; step < 60 && rules.CheckResult(board) == GameResult.InProgress; step++)
                {
                    var t = Read(board);
                    if (t.Stage == PiDengRules.PlayStage) turns++;
                    var player = (Player)(t.Turn + 1);
                    int move = rules.ChooseAiMove(board, player, level)!.Value, from = move / 10000 - 1, to = move % 10000;
                    Assert.Contains(from, rules.GetAvailableMoves(board, player).Concat(rules.GetActions(board, player).Select(a => a.From)));
                    Assert.Contains(to, rules.GetValidDestinations(board, from, player));
                    rules.ExecuteMove(board, from, to, player);
                    t = Read(board);
                    var all = t.Hands.SelectMany(h => h).Concat(t.Stock).Concat(Lying(t)).Concat(Won(t, 0)).Concat(Won(t, 1)).ToList();
                    if (t.Turned >= 0) all.Add(t.Turned);
                    Assert.Equal(Enumerable.Range(0, Card.Count), all.Order());
                    Assert.Equal((Won(t, 0).Count, Won(t, 1).Count), (t.Piles[0], t.Piles[1]));
                    Assert.Equal((PiDengRules.Points(t, 0), PiDengRules.Points(t, 1)), (t.Score(0), t.Score(1)));
                }
                Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
                Assert.Equal(20, turns);
                var end = Read(board);
                Assert.InRange(end.Score(0) + end.Score(1), 208, 228);
            }
    }

    [Fact]
    public void TheComputerDoesNotLookAtTheOtherHandOrThePile()
    {
        for (int seed = 0; seed < 12; seed++)
        {
            var board = Dealt(_rules, 2, 0, seed);
            var other = Arrange(board.Clone(), t =>
            {
                // The other hand and the pile are dealt out again.
                var hidden = CardRules.Shuffle(t.Hands[0].Concat(t.Stock), new Random(seed + 50));
                t.Hands[0].Clear();
                t.Hands[0].AddRange(hidden.Take(10));
                t.Stock.Clear();
                t.Stock.AddRange(hidden.Skip(10));
            });
            Assert.Equal(new PiDengRules(new Random(1)).ChooseAiMove(board, Player.O, Difficulty.Medium), new PiDengRules(new Random(1)).ChooseAiMove(other, Player.O, Difficulty.Medium));
        }
    }

    /// <summary>Better players win more, over deals each side plays from both seats. PIDENG_TRIALS plays more and writes the figures down.</summary>
    [Fact]
    public void MediumBeatsEasy()
    {
        int trials = int.TryParse(Environment.GetEnvironmentVariable("PIDENG_TRIALS"), out int n) ? n : 0;
        double medium = Share(Difficulty.Medium, Difficulty.Easy, trials > 0 ? 400 : 100);
        Assert.True(medium > 0.6, $"{medium:P0}");
        if (trials == 0) return;
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "pideng-trials.txt"),
            $"Medium against Easy {medium:P1}, Hard against Medium {Share(Difficulty.Hard, Difficulty.Medium, trials):P1}, Hard against Easy {Share(Difficulty.Hard, Difficulty.Easy, trials):P1}, starter in Medium games {Starter(400):P1}");
    }

    private static double Share(Difficulty a, Difficulty b, int games)
    {
        double won = 0;
        for (int g = 0; g < games; g++)
        {
            bool first = g % 2 == 0;
            var result = Game(g / 2, first ? a : b, first ? b : a);
            won += result == GameResult.Draw ? 0.5 : result == GameResult.XWins == first ? 1 : 0;
        }
        return won / games;
    }

    private static double Starter(int games) => Enumerable.Range(0, games).Average(g => Game(g, Difficulty.Medium, Difficulty.Medium) switch { GameResult.OWins => 1.0, GameResult.Draw => 0.5, _ => 0 });

    private static GameResult Game(int seed, Difficulty x, Difficulty o)
    {
        var rules = new PiDengRules(new Random(seed));
        var board = Dealt(rules, 2, 0, seed);
        for (int step = 0; step < 60 && rules.CheckResult(board) == GameResult.InProgress; step++)
        {
            var player = (Player)(Read(board).Turn + 1);
            int move = rules.ChooseAiMove(board, player, player == Player.X ? x : o)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, player);
        }
        return rules.CheckResult(board);
    }
}
