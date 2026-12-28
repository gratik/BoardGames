using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BoardGames.App.Components.Game.Rendering;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Cards;
using BoardGames.App.Core.Services.Strategies;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit.Abstractions;
using static BoardGames.Tests.Core.Cards.CardTestKit;
using static BoardGames.App.Core.Services.Cards.TrucoRules;

namespace BoardGames.Tests.Core.Cards;

public class TrucoSignalTests(ITestOutputHelper output)
{
    private const int Told = 14, Seed = 15;
    private static readonly Difficulty[] Levels = [Difficulty.Easy, Difficulty.Medium, Difficulty.Hard];
    private readonly TrucoRules rules = new(new Random(812));

    /// <summary>A hand for four without a Flor, with seat 0 to lead.</summary>
    private CardTable Hand(params string[] hands)
    {
        var t = Read(Dealt(rules, 4, 4));
        SetHands(t, hands);
        t.Dealer = 3;
        t.Turn = t.Leader = 0;
        t.Stage = PlayCard;
        return t;
    }

    private CardTable Hand() => Hand("AS 6H 4D", "KC QH JD", "3S 2H JC", "4S 5H 7C");

    private static void Luck(CardTable t, bool caught)
    {
        while (new Random(t.Numbers[Seed]).Next(4) == 0 != caught) t.Numbers[Seed]++;
    }

    private void Play(CardTable t, params int[] codes)
    {
        foreach (int c in codes)
        {
            Assert.Contains(c, rules.Moves(t));
            rules.Play(t, c);
        }
    }

    [Theory]
    [InlineData("AS AC 4D", "Ace of swords")]
    [InlineData("AC 7S 4D", "Ace of clubs")]
    [InlineData("7S 3H 4D", "Good seven")]
    [InlineData("7D 3H 4S", "Good seven")]
    [InlineData("3S 2H 4D", "Three")]
    [InlineData("2S AH 4D", "Two")]
    [InlineData("AH KS 4D", "Ace of cups or coins")]
    [InlineData("AD KS 4H", "Ace of cups or coins")]
    [InlineData("7C QH JD", "Bad cards")]
    [InlineData("7H 6H AS", "Strong Envido")]
    [InlineData("7H 2H AS", "Ace of swords")] // Envido 29
    public void TheSignIsTheBestCard_AndEnvidoFrom30GoesFirst(string cards, string word)
    {
        var t = Hand(cards, "KC QH JC", "KD QS 5C", "4C 5H 6C");
        Luck(t, caught: true);
        Play(t, Signal);
        Assert.Equal($"Caught · {word}", Plates(t, Player.None)[0]);
    }

    [Fact]
    public void StrongEnvidoIsToldOnlyWhileItCanBeBet()
    {
        var t = Hand("AS 4C 5C", "7H 6H 2S", "3S 2C JC", "4S 5H KC");
        Play(t, C("4C"));
        Assert.Equal(Sign.StrongEnvido, ChooseSignal(t, 1));
        var truco = t.Clone();
        Play(truco, Raise, Accept);
        Assert.Equal(Sign.Two, ChooseSignal(truco, 1)); // Truco was accepted
        var answer = Hand("AS 4C 5C", "7H 6H 2S", "3S 2C JC", "4S 5H KC");
        Play(answer, Raise);
        Assert.Equal((Answer, Sign.StrongEnvido), (answer.Stage, ChooseSignal(answer, 1))); // Envido goes first
        Play(answer, Envido, Accept);
        Assert.Equal(Sign.Two, ChooseSignal(answer, 1)); // Envido is settled
        Play(t, C("7H"));
        t.Turn = 1;
        Assert.Equal(Sign.Two, ChooseSignal(t, 1)); // a card is gone
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public void OnceAHand_NotInFlorOrADuel_AndNeverInTheOtherRuleSets(int players)
    {
        int offered = 0, duels = 0, flores = 0;
        for (int variant = 0; variant < 5; variant++)
            for (int seed = 0; seed < 20 && Catalogued(variant, players); seed++)
            {
                var told = new HashSet<int>();
                WholeGame(players, variant, Difficulty.Easy, seed, (t, code) =>
                {
                    bool has = rules.Moves(t).Contains(Signal), duel = t.Players == 6 && t.TrickSize == 2;
                    if (t.HandNo != told.FirstOrDefault(-1)) { told.Clear(); told.Add(t.HandNo); }
                    bool open = variant == 4 && !duel && t.Hands[t.Turn].Count > 0 && t.Stage is (PlayCard or Answer or Compare);
                    Assert.Equal(open && !told.Contains(~t.Turn), has);
                    if (has) offered++;
                    if (duel && variant == 4) duels++;
                    if (t.Stage == FlorStage && variant == 4) flores++;
                    if (code == Signal) told.Add(~t.Turn);
                });
            }
        Assert.True(offered > 0 && flores > 0 && (duels > 0) == (players == 6));
    }

    private static bool Catalogued(int variant, int players) => GameCatalog.Get(GameType.Truco).PlayerCountsFor(variant)!.Contains(players);

    [Theory]
    [InlineData("Ace of cups or coins", "Kira signals the ace of cups or coins")]
    [InlineData("Good seven", "Kira signals a good seven")]
    [InlineData("Caught · Strong Envido", "Kira was caught signalling a strong Envido")]
    [InlineData("Bad cards", "Kira signals bad cards")]
    public void SignsReadAsSentences(string label, string note) => Assert.Equal(note, PartnerSignals.Note(label, "Kira", own: false));

    [Fact]
    public void FourOrSixPlay() => Assert.Equal([4, 6], GameCatalog.Get(GameType.Truco).PlayerCountsFor(4)!);

    [Fact]
    public void ASignChangesNothingElse()
    {
        var t = Hand();
        Play(t, C("4D"), Raise);
        var after = t.Clone();
        Play(after, Signal);
        Assert.Equal((t.Turn, t.Stage, t.Leader), (after.Turn, after.Stage, after.Leader));
        Assert.Equal(t.Hands, after.Hands);
        Assert.Equal(t.Stock, after.Stock);
        Assert.Equal(t.Trick(), after.Trick());
        Assert.All(Enumerable.Range(0, t.Numbers.Length).Where(i => i is not (Told or Seed)), i => Assert.Equal(t.Numbers[i], after.Numbers[i]));
        Assert.Equal(rules.Moves(t).Where(m => m != Signal), rules.Moves(after));
    }

    [Fact]
    public void OneInFourIsCaught()
    {
        int caught = 0;
        for (int seed = 0; seed < 4000; seed++)
        {
            var t = Read(Dealt(rules, 4, 4, seed));
            if (t.Stage != PlayCard) t.Stage = PlayCard; // a Flor to announce first
            Play(t, Signal);
            if (Plates(t, Player.None).Any(p => p.StartsWith("Caught", StringComparison.Ordinal))) caught++;
        }
        Assert.InRange(caught, 920, 1080);
    }

    private static string[] Plates(CardTable t, Player viewer)
    {
        var board = CardTestKit.Board(t.Players, 4);
        t.Save(board);
        return SignalPlates(board, GameMode.Online, Player.None, viewer)!;
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public async Task OnlyPartnersSeeASign_UnlessItIsCaught(int players)
    {
        var e = Engine();
        await e.StartGame(GameType.Truco, GameMode.Online, Difficulty.Medium, CardTestKit.Board(players, 4).Configuration);
        foreach (bool caught in new[] { false, true })
            for (int sender = 0; sender < players; sender++)
            {
                var t = Read(Dealt(rules, players, 4));
                t.Stage = PlayCard;
                t.Turn = sender;
                Luck(t, caught);
                CardTable Send(string cards)
                {
                    var copy = t.Clone();
                    copy.Hands[sender].Clear();
                    copy.Hands[sender].AddRange(Pack(cards));
                    Play(copy, Signal);
                    // The same cards for both, so that only the sign differs.
                    copy.Hands[sender].Clear();
                    copy.Hands[sender].AddRange(t.Hands[sender]);
                    return copy;
                }
                CardTable three = Send("3S KH 4D"), two = Send("2S KH 4D");
                for (int v = 0; v <= players; v++)
                {
                    BoardSceneState Scene(CardTable state)
                    {
                        state.Save(e.Board);
                        return BoardSceneState.Build(e, new(), [], null, viewer: (Player)v);
                    }
                    BoardSceneState a = Scene(three), b = Scene(two);
                    bool partner = v > 0 && v - 1 != sender && (v - 1) % 2 == sender % 2;
                    Assert.Equal(partner || caught, a.ToJson() != b.ToJson());
                    Assert.Equal(caught ? "Caught · Three" : partner ? "Three" : v - 1 == sender ? "Unseen" : "", a.Signals![sender]);
                    Assert.All(a.Signals.Where((_, s) => s != sender), Assert.Empty);
                    Assert.Equal(0, a.Counts[CardTable.NumberStart + Told]);
                    Assert.Equal(0, a.Counts[CardTable.NumberStart + Seed]);
                }
                three.Save(e.Board);
                string? phase = rules.DescribePhase(e.Board, (Player)(three.Turn + 1));
                two.Save(e.Board);
                Assert.Equal(phase, rules.DescribePhase(e.Board, (Player)(two.Turn + 1)));
            }
    }

    [Fact]
    public async Task UndoAndSavedGamesAgree_AndTheMoveListTellsOnlyWhatWasCaught()
    {
        var notes = new HashSet<string>();
        for (int seed = 0; seed < 40; seed++)
        {
            var e = Engine();
            var config = CardTestKit.Board(4, 4).Configuration;
            await e.StartGame(GameType.Truco, GameMode.PvP, Difficulty.Medium, config);
            await e.HumanMove(CardRules.DealFrom + seed, CardTable.StockCell);
            if (Read(e.Board).Stage != PlayCard) continue;
            await e.HumanMove(CardRules.CodeFrom + Signal, 0);
            var numbers = Read(e.Board).Numbers.ToArray();
            string note = e.MoveNotations.Last();
            var t = Read(e.Board);
            string sign = Plates(t, Player.None)[t.Turn];
            Assert.Equal(sign.Length == 0 ? "Signals to partner" : sign.Replace("Caught", "Signal caught"), note);
            notes.Add(note.Split(' ')[1]);
            var moves = e.MoveHistory.ToArray();
            await e.RestoreGame(GameType.Truco, GameMode.PvP, Difficulty.Medium, config, moves);
            Assert.Equal(numbers, Read(e.Board).Numbers);
            Assert.Equal(note, e.MoveNotations.Last());
        }
        Assert.Equal(["caught", "to"], notes.Order());
    }

    [Fact]
    public void AComputerReadsOnlyWhatItsSeatMaySee()
    {
        int decisions = 0;
        foreach (var level in Levels)
            for (int seed = 0; seed < 12; seed++)
                WholeGame(4, 4, level, seed, (t, code) =>
                {
                    if (t.Stage == FlorStage) return;
                    var blind = t.Clone();
                    int me = t.Turn;
                    for (int s = 0; s < 4; s++)
                    {
                        if (s == me) continue;
                        // As many cards, but other ones: nothing may depend on which.
                        for (int k = 0; k < blind.Hands[s].Count; k++) blind.Hands[s][k] = C(new[] { "4S", "5H", "6D" }[k]);
                        int message = PartnerSignals.Message(t.Numbers[Told], s);
                        if (message is > 0 and < 16 && s % 2 != me % 2) // an enemy's sign nobody caught
                            blind.Numbers[Told] ^= (message ^ (message == 1 ? 2 : 1)) << (5 * s);
                    }
                    blind.Stock.Reverse();
                    Assert.Equal(rules.Decide(t, level, new Random(5)), rules.Decide(blind, level, new Random(5)));
                    decisions++;
                });
        Assert.True(decisions > 1000);
    }

    [Fact]
    public void APartnersSignChangesTheAnswer()
    {
        // Seat 1 bets Truco. Seat 2 holds nothing, but its partner has the ace of swords.
        foreach (var level in Levels)
        {
            int silent = 0, told = 0;
            for (int seed = 0; seed < 40; seed++)
                foreach (bool signs in new[] { false, true })
                {
                    var t = Hand("AS 7D 4H", "KC QH 3D", "4S 5C 6D", "4C 5H JC");
                    Luck(t, caught: false);
                    if (signs) Play(t, Signal);
                    Play(t, C("4H"), Raise);
                    t.Numbers[Paid] = 1; // Envido is settled
                    if (rules.Decide(t, level, new Random(seed), signals: false) != Refuse) { if (signs) told++; else silent++; }
                }
            Assert.True(told > silent, $"{level}: {told} against {silent}");
        }
    }

    [Fact]
    public void APartnersStrongEnvidoIsBet()
    {
        var t = Hand("7H 6H AS", "KC QH JC", "4S 5C QD", "4C 5H JS");
        Luck(t, caught: false);
        Play(t, Signal, C("AS"), C("KC"));
        foreach (var level in Levels)
            Assert.Contains(rules.Decide(t, level, new Random(3), signals: false), new[] { Envido, Real });
        t.Numbers[Told] = 0;
        Assert.DoesNotContain(rules.Decide(t, Difficulty.Medium, new Random(3), signals: false), new[] { Envido, Real, Falta });
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public void WholeGames(int players)
    {
        foreach (var level in Levels)
            for (int seed = 0; seed < 10; seed++)
                WholeGame(players, 4, level, seed, (_, _) => { });
    }

    /// <summary>A game between computers of one level; every move is a legal one, and <paramref name="see"/> sees each before it is played.</summary>
    private void WholeGame(int players, int variant, Difficulty level, int seed, Action<CardTable, int> see)
    {
        var luck = new Random(seed);
        var board = Dealt(rules, players, variant, seed);
        for (int move = 0; rules.CheckResult(board) == GameResult.InProgress; move++)
        {
            Assert.True(move < 5000);
            var t = Read(board);
            if (t.Stage == CardRules.DealStage)
            {
                rules.ExecuteMove(board, CardRules.DealFrom + luck.Next(CardRules.Seeds), CardTable.StockCell, (Player)(t.Turn + 1));
                continue;
            }
            int code = rules.Decide(t, level, luck);
            Assert.Contains(code, rules.Moves(t));
            see(t, code);
            rules.Play(t, code);
            t.Save(board);
        }
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public void SignalTrials(int players)
    {
        foreach (var level in new[] { Difficulty.Medium, Difficulty.Hard })
        {
            int wins = 0, games = TrialGames;
            for (int game = 0; game < games; game++)
            {
                int side = game % 2, seed = game / 2;
                var deals = new Random(seed);
                Random[] choices = [new(seed), new(seed)];
                var board = Dealt(rules, players, 4, seed);
                while (rules.CheckResult(board) == GameResult.InProgress)
                {
                    var t = Read(board);
                    if (t.Stage == CardRules.DealStage)
                    {
                        rules.ExecuteMove(board, CardRules.DealFrom + deals.Next(CardRules.Seeds), CardTable.StockCell, (Player)(t.Turn + 1));
                        continue;
                    }
                    int code = rules.Decide(t, level, choices[t.Turn % 2], signals: t.Turn % 2 == side);
                    Assert.Contains(code, rules.Moves(t));
                    rules.Play(t, code);
                    t.Save(board);
                }
                if (((int)rules.CheckResult(board).Winner() - 1) % 2 == side) wins++;
            }
            output.WriteLine($"{players} players, {level}: the side that signals won {wins} of {games}");
        }
    }

    private static readonly int TrialGames = int.TryParse(Environment.GetEnvironmentVariable("TRUCO_TRIALS"), out int n) ? n : 20;

    private GameEngine Engine() => new(new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]),
        [new TicTacToeRules(), rules], Mock.Of<ILogger<GameEngine>>());
}
