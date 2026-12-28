using BoardGames.App.Components.Game.Rendering;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Cards;
using BoardGames.App.Core.Services.Strategies;
using Microsoft.Extensions.Logging;
using Moq;
using static BoardGames.Tests.Core.Cards.CardTestKit;
using static BoardGames.App.Core.Services.Cards.MusRules;

namespace BoardGames.Tests.Core.Cards;

public partial class MusRulesTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private readonly MusRules rules = new(new Random(312));
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OrdagoDecidesOneGame(bool decider)
    {
        var board = Dealt(rules, 4, 1);
        int[] winners = decider ? [0, 1, 0] : [0, 0];
        for (int i = 0; i < winners.Length; i++)
        {
            var t = Read(board);
            Assert.Equal((i, 0, 0), (t.Dealer, t.Score(0), t.Score(1)));
            SetHands(t, "KS KD KC KH", "AS AD AC AH", "4S 5S 6S 7S", "4D 5D 6D 7D");
            Play(t, Cut);
            if (winners[i] == 1) Play(t, Pass, Pass, Pass, Pass);
            Play(t, Ordago, See);
            t.Save(board);
            if (i == winners.Length - 1) break;
            Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
            rules.ExecuteMove(board, 1001, CardTable.StockCell, (Player)(i + 2));
        }
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Equal((2, decider ? 1 : 0), (Read(board).Score(2), Read(board).Score(3)));
    }

    [Fact]
    public async Task LegacySingleGameReplay()
    {
        var e = Engine();
        await e.RestoreGame(GameType.Mus, GameMode.PvP, Difficulty.Medium, Config,
            [10080012, 2001020000, 2001080000, 2001090000, 2001070000]);
        Assert.Equal(7, Read(e.Board).Numbers[30]);
        Assert.Equal(0, e.Board.Variant);
    }

    [Fact]
    public void FourKingsKeepsTwosAndThreesDistinct()
    {
        var t = Read(Dealt(rules, 4, 2));
        SetHands(t, "AS AH AD 2C", "2S 2H AC AD", "KS 3H 2D AS", "3S 3C AH AC");
        Assert.Equal(5, Holding(t, 0).Total);
        Assert.Equal(6, Holding(t, 1).Total);
        Assert.Equal(16, Holding(t, 2).Key(Lance.Punto));
        Assert.Equal(0, Holding(t, 2).Pair);
        Assert.True(Holding(t, 0).Low > Holding(t, 1).Low);
        Assert.True(Holding(t, 3).Pair > Holding(t, 1).Pair);
        Assert.True(Holding(t, 2).High > Holding(t, 3).High);
    }

    [Theory]
    [InlineData(0, "KS", false)]
    [InlineData(4, "KS", true)]
    [InlineData(4, "QS", true)]
    [InlineData(4, "JS", true)]
    [InlineData(4, "3S", true)]
    [InlineData(6, "3S", false)]
    [InlineData(6, "JS", true)]
    public void RoyalAgainstMano(int variant, string court, bool wins)
    {
        var t = Read(Dealt(rules, 4, variant));
        SetHands(t, "4S 5S 6S AS", "KH QH JH AH", $"7S 7H 7C {court}", "4D 5D 6D AD");
        var hand = Holding(t, 2);
        Assert.Equal(wins, hand.Royal);
        Assert.Equal(wins, hand.Key(Lance.Juego) > Holding(t, 1).Key(Lance.Juego));
        if (hand.Total == 31) Assert.Equal(3, hand.Bonus(Lance.Juego));
        Play(t, Cut, Pass, Pass, Pass, Pass, Pass, Pass, Pass, Pass);
        while (t.Stage != 0) Play(t, rules.Moves(t)[0]);
        Assert.Equal(wins ? 1 : 2, t.Numbers[48]);
    }

    [Fact]
    public void EqualRoyalsKeepManoPriority()
    {
        // Synthetic tie, since a single pack has only four sevens.
        var t = Read(Dealt(rules, 4, 5));
        SetHands(t, "7S 7H 7C QS", "7S 7H 7D JS", "4S 5S 6S AS", "4D 5D 6D AD");
        Play(t, Cut, Pass, Pass, Pass, Pass, Pass, Pass, Pass, Pass);
        while (t.Stage != 0) Play(t, rules.Moves(t)[0]);
        Assert.Equal(2, t.Numbers[48]);
        Assert.Equal(3, t.Numbers[43]);
    }

    [Fact]
    public async Task CustomRaisesReplayAndUndoOnline()
    {
        var e = Engine();
        await e.StartGame(GameType.Mus, GameMode.Online, Difficulty.Medium, Config);
        using var room = new OnlineRoom("MUS", Mock.Of<IServiceScope>(), e, 4);
        for (int i = 1; i <= 4; i++) room.SeatKey((Player)i, $"key{i}", $"name{i}", $"tab{i}");
        Assert.True(await room.MoveAsync(Player.X, 1007, CardTable.StockCell));
        Assert.True(await room.MoveAsync(Player.O, CardRules.CodeFrom + Cut, 0));
        var bad = Wager(1);
        Assert.False(await room.MoveAsync(e.CurrentPlayer, bad.From, bad.To));
        foreach (int amount in new[] { 2, 137_999_999, 43 })
        {
            var action = Wager(amount);
            Assert.True(await room.MoveAsync(e.CurrentPlayer, action.From, action.To));
        }
        Assert.Equal(138_000_044, CurrentBet(Read(e.Board)));
        Assert.Contains("43", e.MoveNotations.Last());
        var moves = e.MoveHistory.ToArray();
        await e.RestoreGame(GameType.Mus, GameMode.PvP, Difficulty.Medium, Config, moves);
        Assert.Equal(138_000_044, CurrentBet(Read(e.Board)));
        await e.UndoMove();
        Assert.Equal(138_000_001, CurrentBet(Read(e.Board)));
    }

    [Fact]
    public void RefusalEndsGameWithoutShowingAndManoDealsNext()
    {
        var board = Dealt(rules, 4, 7);
        var t = Read(board);
        t.SetScore(1, 39);
        Play(t, Cut, Five, Fold, Fold);
        t.Save(board);
        Assert.Equal((0, 1, 1), (t.Open, t.Turn, t.Score(3)));
        Assert.Contains("deals next game", rules.DescribePhase(board, Player.O));
        rules.ExecuteMove(board, 1001, CardTable.StockCell, Player.O);
        Assert.Equal(1, Read(board).Score(3));
        Assert.Equal(0, Read(board).Score(1));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(3)]
    [InlineData(5)]
    public void AllGamesFinish(int players)
    {
        Assert.Equal(16, Variants.Length);
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
        for (int variant = 0; variant < Variants.Length; variant++)
        {
            if (!GameCatalog.Get(GameType.Mus).PlayerCountsFor(variant).Contains(players)) continue;
            var board = CardTestKit.Board(players, variant);
            for (int step = 0; rules.CheckResult(board) == GameResult.InProgress; step++)
            {
                Assert.True(step < (variant < 14 ? 4000 : 84_000), $"{players} seats, {variant}, {level}"); // a session can take 21 games
                Player who = (Player)(Read(board).Turn + 1);
                int move = rules.ChooseAiMove(board, who, level)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, who);
            }
        }
    }

    [Fact]
    public void SixSeatsDrawAndAnswerInOrder()
    {
        var t = Read(Dealt(rules, 6));
        Assert.Equal(16, t.Stock.Count);
        for (int cycle = 0; cycle < 3; cycle++)
        {
            Play(t, Mus, Mus, Mus, Mus, Mus, Mus);
            for (int i = 1; i <= 6; i++)
            {
                Assert.Equal(i % 6, t.Turn);
                var old = t.Hands[t.Turn].ToArray();
                Play(t, Draw + 15);
                Assert.NotEqual(old, t.Hands[i % 6].ToArray());
                var all = t.Hands.SelectMany(h => h).Concat(t.Stock).ToList();
                Assert.Equal(all.Count, all.Distinct().Count());
            }
        }
        Play(t, Cut, Five, Fold, Fold);
        Assert.Equal(0, t.Turn);
        Play(t, Two, Fold, Fold, Fold);
        Assert.Equal(5, t.Score(0));
        Play(t, Five, Fold, Fold, See);
        Assert.Equal(5, t.Numbers[31]);
    }

    [Fact]
    public void SixSeatBonusesAndMano()
    {
        var t = Read(Dealt(rules, 6));
        t.Dealer = 4;
        SetHands(t, "4S 5S 6S 7S", "KS 3S JS AS", "4H 5H 6H 7H", "KH 3H JH AH",
            "KD 3D JD AD", "KC 3C JC AC");
        Play(t, Cut);
        Assert.Equal(5, t.Turn);
        while (t.Stage != 0) Play(t, rules.Moves(t)[0]);
        Assert.Equal((63, 3, 9), (t.Open, t.Numbers[42], t.Numbers[43]));
        Assert.Equal(2, t.Numbers[48]);
    }

    [Fact]
    public void ThreeKingsCannotHaveDuplesAndThirtyOne()
    {
        var board = Dealt(rules, 4, 8);
        var t = Read(board);
        SetHands(t, "KD 3D 3H AD", "KS KH KC JH", "4S 5S 6S 7S", "4D 5D 6D 7D");
        Play(t, Cut, Pass, Pass, Pass, Pass, Pass, Pass, Pass, Pass,
            Yes, No, No, Yes, Five, See, Yes, No, No, Yes, Two, See);
        Assert.Equal((Choose, 1, 15), (t.Stage, t.Turn, t.Open));
        t.Save(board);
        Assert.Contains(rules.GetActions(board, Player.O), a => a.Label.Contains("duples, 40"));
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
            Assert.Equal(Reading, Decide(t, level, new Random(1)));
        var other = Read(board);
        Play(t, Reading);
        Play(other, Reading + 1);
        Assert.Equal((2, 31), (Holding(t, 1).Bonus(Lance.Pares), Holding(t, 1).Total));
        Assert.Equal((3, 40), (Holding(other, 1).Bonus(Lance.Pares), Holding(other, 1).Total));
        Assert.Equal((2, 1), (other.Numbers[47], other.Numbers[48]));
    }

    [Fact]
    public void TwoJokersGiveThreeChoicesBeforeOrdago()
    {
        var t = Read(Dealt(rules, 4, 9));
        SetHands(t, "KS QS JS AS", "JH JD 4S 5S", "4H 5H 6H 7H", "4D 5D 6D 7D");
        Play(t, Cut, Ordago, See);
        Assert.Equal(new[] { Reading, Reading + 1, Reading + 2 }, rules.Moves(t));
        Assert.Equal(0, t.Score(3));
        Play(t, Reading + 2);
        Assert.Equal((40, 1), (t.Score(1), t.Score(3)));
    }

    [Fact]
    public void MeaninglessChoiceIsSkipped()
    {
        var t = Read(Dealt(rules, 4, 8));
        SetHands(t, "KS KH KC KD", "JD 4S 5S 6S", "4H 5H 6H 7H", "4D 5D 6D 7D");
        Play(t, Cut, Ordago, See);
        Assert.Equal((0, 40), (t.Stage, t.Score(0)));
    }

    [Fact]
    public void BothCanDeclareThenLosePairs()
    {
        var t = Read(Dealt(rules, 4, 8));
        SetHands(t, "KD JD 4D 5D", "JH KH 4H 5H", "4S 5S 6S 7S", "4C 5C 6C 7C");
        Play(t, Cut, Pass, Pass, Pass, Pass, Pass, Pass, Pass, Pass, Yes, No, No, Yes, Two, See);
        while (t.Stage != Choose) Play(t, rules.Moves(t)[0]);
        Assert.Equal(1, t.Turn);
        Play(t, Reading);
        Assert.Equal(0, t.Turn);
        Play(t, Reading);
        Assert.Equal((0, 0), (t.Numbers[42], t.Numbers[47]));
    }

    [Fact]
    public void LegacyDealsKeepTheirOriginalDiscardTarget()
    {
        for (int variant = 0; variant < 8; variant++)
        foreach (bool legacy in new[] { false, true })
        {
            var board = Dealt(rules, 4, variant, legacy ? 7 : CardRules.Seeds + 7);
            var before = Read(board);
            Play(before, Mus, Mus, Mus, Mus);
            before.Save(board);
            rules.ExecuteMove(board, CardRules.CodeFrom + Draw + 15, 0, Player.O);
            var after = Read(board);
            int changed = legacy ? 2 : 1;
            Assert.Equal(before.Stock.TakeLast(4).Order(), after.Hands[changed].Order());
            Assert.Equal(before.Hands[3 - changed], after.Hands[3 - changed]);
        }
    }

    [Fact]
    public void JokerLossCanVoidAnOrdago()
    {
        var t = Read(Dealt(rules, 4, 8));
        SetHands(t, "KD JD QD 5D", "JH KH QH 5H", "4S 5S 6S 7S", "4C 5C 6C 7C");
        Play(t, Cut, Pass, Pass, Pass, Pass, Pass, Pass, Pass, Pass,
            Yes, No, No, Yes, Five, See, Yes, No, No, Yes, Ordago, See);
        Play(t, Reading, Reading);
        Assert.Equal((0, 0, 0), (t.Stage, t.Score(0), t.Score(1)));
    }

    [Fact]
    public void TenKingsOnlyChangesTheTwoPagesAndComputersKeepThem()
    {
        var t = Read(Dealt(rules, 6, 8));
        SetHands(t, "JS JC 4S 5S", "JH JD 4D 5D");
        Assert.Equal((23, 36), (C("JH"), C("JD")));
        Assert.Equal(29, Holding(t, 0).Total);
        Assert.Equal(H("KS KH 4D 5D").High, Holding(t, 1).High);
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
        {
            var copy = t.Clone();
            Assert.Equal(Cut, Decide(copy, level, new Random(1)));
            Play(copy, Mus, Mus, Mus, Mus, Mus, Mus);
            Assert.Equal(0, (Decide(copy, level, new Random(1)) - Draw) & 3);
        }
    }

    [Theory]
    [InlineData(4, 10)]
    [InlineData(6, 10)]
    [InlineData(4, 11)]
    [InlineData(6, 11)]
    public void SignalTrials(int players, int variant)
    {
        foreach (var (level, opponent, silent) in new[]
        {
            (Difficulty.Medium, Difficulty.Medium, true),
            (Difficulty.Hard, Difficulty.Hard, true),
            (Difficulty.Hard, Difficulty.Medium, false)
        })
        {
            int wins = 0, ties = 0, margin = 0;
            for (int seed = 0; seed < 50; seed++) // 2,500 for the figures in completed.md
            for (int side = 0; side < 2; side++)
            {
                var board = CardTestKit.Board(players, variant);
                var t = Read(board);
                t.HandNo = 1;
                t.SetScore(0, 1);
                t.SetScore(1, 1);
                t.Save(board);
                rules.ExecuteMove(board, CardRules.DealFrom + 70000 + variant * 1000 + seed, CardTable.StockCell, Player.X);
                t = Read(board);
                Random[] choices = [new(seed), new(seed)];
                for (int step = 0; t.Stage != 0; step++)
                {
                    Assert.True(step < 500);
                    int team = t.Turn % 2;
                    int code = Decide(t, team == side ? level : opponent, choices[team], !silent || team == side);
                    Assert.Contains(code, rules.Moves(t));
                    rules.Play(t, code);
                }
                int delta = t.Score(side) - t.Score(1 - side);
                margin += delta;
                if (delta > 0) wins++;
                if (delta == 0) ties++;
            }
            output.WriteLine($"{players}/{variant} {level} vs {opponent} silent={silent}: {wins} wins, {ties} ties, {margin} net stones");
        }
    }

    [Theory]
    [InlineData("Unseen", true, "Only your side saw your signal")]
    [InlineData("Caught · Bad", true, "Your signal was caught: bad cards")]
    [InlineData("Caught · 31", false, "Kira was caught signalling 31")]
    [InlineData("Duples", false, "Kira signals duples")]
    public void SignalsReadAsSentences(string label, bool own, string note) =>
        Assert.Equal(note, PartnerSignals.Note(label, "Kira", own));

    private Board LaterHand(int players, int variant = 10, int seed = 7)
    {
        var board = Arrange(CardTestKit.Board(players, variant), t =>
        {
            t.HandNo = 1;
            t.SetScore(0, 1);
        });
        rules.ExecuteMove(board, CardRules.DealFrom + seed, CardTable.StockCell, Player.X);
        return board;
    }

    [Theory]
    [InlineData("3D KS KH KC", "4 kings")]
    [InlineData("2D AS AH AC", "4 aces")]
    [InlineData("3D KS AH AC", "Duples")]
    [InlineData("3D KS KH AC", "Medias")]
    [InlineData("3D KS QH AC", "31")]
    [InlineData("3D KS 4H AC", "2 kings")]
    [InlineData("2D AS KH 4C", "2 aces")]
    [InlineData("5D 6S KH 4C", "Bad")]
    public void SignalPriorityAndCatch(string cards, string word)
    {
        var results = new HashSet<string>();
        for (int seed = 0; seed < 40; seed++)
        {
            var board = LaterHand(4, seed: seed);
            var t = Read(board);
            t.Turn = 0;
            SetHands(t, cards);
            t.Save(board);
            var before = board.Clone();
            var action = Assert.Single(rules.GetActions(board, Player.X), a => a.Label == "Signal partner");
            Assert.Equal((CardRules.CodeFrom + Signal, 0), (action.From, action.To));
            Assert.Empty(rules.GetValidDestinations(board, action.From, Player.O));
            rules.ExecuteMove(board, action.From, action.To, Player.X);
            Assert.Equal(0, Read(board).Turn);
            Assert.DoesNotContain(Signal, rules.Moves(Read(board)));
            string note = rules.Describe(before, board, action.From, action.To, Player.X)!;
            results.Add(note);
            bool caught = note != "Signals to partner";
            Assert.Equal(new Random(t.Numbers[59]).Next(4) == 0, caught);
            for (int i = 0; i <= 4; i++)
            {
                string label = SignalPlates(board, GameMode.Online, Player.X, (Player)i)![0];
                Assert.Equal(caught ? $"Caught · {word}" : i == 1 ? "Unseen" : i == 3 ? word : "", label);
            }
        }
        Assert.True(results.SetEquals(["Signals to partner", $"Signal caught · {word}"]));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public void SignalsExpireOnOwnDrawAndEachGameStartsQuietly(int players)
    {
        for (int v = 0; v < 12; v++)
        {
            Assert.DoesNotContain(Signal, rules.Moves(Read(Dealt(rules, players, v))));
            var t = Read(LaterHand(players, v));
            if (v < 10)
            {
                Assert.DoesNotContain(Signal, rules.Moves(t));
                Assert.All(t.Numbers[58..], n => Assert.Equal(0, n));
                continue;
            }
            int sender = t.Turn;
            Play(t, Signal, Mus, Signal, Mus);
            for (int i = 2; i < players; i++) Play(t, Mus);
            int next = t.Next(sender);
            int[] other = [.. t.Hands[next]];
            int card = t.Stock[^1];
            Play(t, Draw + 1);
            Assert.Equal(card, t.Hands[sender][0]);
            Assert.Equal(other, t.Hands[next]);
            var board = CardTestKit.Board(players, v);
            t.Save(board);
            var labels = SignalPlates(board, GameMode.Online, Player.None, (Player)(next + 1))!;
            Assert.Empty(labels[sender]);
            Assert.NotEmpty(labels[next]);
            for (int i = 1; i < players; i++) Play(t, Draw + 1);
            Play(t, Signal, Cut, Two, Signal, See);
            Assert.Equal(Lance.Chica, Round(t));
            Assert.DoesNotContain(Signal, rules.Moves(t));
            Play(t, Ordago, See);
            t.Save(board);
            Assert.Null(SignalPlates(board, GameMode.Online, Player.None, Player.X));
            if (v == 11)
            {
                rules.ExecuteMove(board, 1007, CardTable.StockCell, (Player)(t.Turn + 1));
                Assert.DoesNotContain(Signal, rules.Moves(Read(board)));
                Assert.Null(SignalPlates(board, GameMode.Online, Player.None, Player.X));
            }
        }
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public async Task OnlyTeammatesReceiveTheSignal(int players)
    {
        var e = Engine();
        await e.StartGame(GameType.Mus, GameMode.Online, Difficulty.Medium, Config with { Variant = 10, Players = players });
        for (int sender = 0; sender < players; sender++)
        {
            var t = Read(LaterHand(players));
            t.Turn = sender;
            while (new Random(t.Numbers[59]).Next(4) == 0) t.Numbers[59]++;
            CardTable SendHand(string cards)
            {
                var copy = t.Clone();
                copy.Hands[sender].Clear();
                copy.Hands[sender].AddRange(CardTestKit.Pack(cards));
                Play(copy, Signal);
                // Hold even the sender's cards constant to isolate the message.
                copy.Hands[sender].Clear();
                copy.Hands[sender].AddRange(t.Hands[sender]);
                Play(copy, Mus);
                return copy;
            }
            var kings = SendHand("KS KH 4D 6C");
            var aces = SendHand("AS AH 4D 6C");
            for (int i = -1; i < players; i++)
            {
                Player viewer = (Player)(i + 1);
                bool partner = i >= 0 && i != sender && i % 2 == sender % 2;
                BoardSceneState Scene(CardTable state)
                {
                    state.Save(e.Board);
                    var scene = BoardSceneState.Build(e, new(), [], null, viewer: viewer);
                    Assert.Equal(0, scene.Counts[CardTable.NumberStart + 58]);
                    Assert.Equal(0, scene.Counts[CardTable.NumberStart + 59]);
                    Assert.Equal(scene.Signals, SignalPlates(e.Board, GameMode.PvP, viewer, Player.X));
                    Assert.Equal(scene.Signals, SignalPlates(e.Board, GameMode.PvC, Player.X, viewer));
                    Assert.Empty(SignalPlates(e.Board, GameMode.PvP, Player.None, viewer)![sender]);
                    Assert.Empty(SignalPlates(e.Board, GameMode.CvC, viewer, viewer)![sender]);
                    return scene;
                }
                var a = Scene(kings);
                var b = Scene(aces);
                Assert.Equal(partner, a.ToJson() != b.ToJson());
                if (partner)
                {
                    Assert.Equal("2 kings", a.Signals![sender]);
                    Assert.Equal("2 aces", b.Signals![sender]);
                }
                if (i < 0 || partner || i == sender) continue;
                kings.Turn = aces.Turn = i;
                foreach (Difficulty level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
                {
                    kings.Stage = aces.Stage = Betting;
                    Assert.Equal(Decide(kings, level, new Random(3)), Decide(aces, level, new Random(3)));
                }
            }
        }
    }

    [Theory]
    [InlineData(4, 10)]
    [InlineData(6, 11)]
    public async Task OnlineSignalsReplayWithOneCode(int players, int variant)
    {
        var e = Engine();
        var config = Config with { Players = players, Variant = variant };
        await e.StartGame(GameType.Mus, GameMode.Online, Difficulty.Medium, config);
        using var room = new OnlineRoom("MUS", Mock.Of<IServiceScope>(), e, players);
        for (int i = 1; i <= players; i++) room.SeatKey((Player)i, $"key{i}", $"name{i}", $"tab{i}");
        Assert.True(await room.MoveAsync(Player.X, 1007, CardTable.StockCell));
        while (Read(e.Board).Stage != 0)
        {
            var t = Read(e.Board);
            int code = t.Stage == Ask ? Cut : rules.Moves(t)[0];
            Assert.True(await room.MoveAsync(e.CurrentPlayer, CardRules.CodeFrom + code, 0));
        }
        Assert.True(await room.MoveAsync(e.CurrentPlayer, 1019, CardTable.StockCell));
        var sender = e.CurrentPlayer;
        Assert.True(await room.MoveAsync(sender, CardRules.CodeFrom + Signal, 0));
        Assert.Equal(sender, e.CurrentPlayer);
        Assert.False(await room.MoveAsync(sender, CardRules.CodeFrom + Signal, 0));
        var moves = e.MoveHistory.ToArray();
        var numbers = Read(e.Board).Numbers;
        var notation = e.MoveNotations.Last();
        await e.RestoreGame(GameType.Mus, GameMode.Online, Difficulty.Medium, config, moves);
        Assert.Equal(numbers, Read(e.Board).Numbers);
        Assert.Equal(notation, e.MoveNotations.Last());
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void ComputersUseHumanSignalsAndCaughtSignals(Difficulty level)
    {
        var t = Read(LaterHand(4));
        t.Turn = 0;
        t.Dealer = 3;
        SetHands(t, "KS KH KC 3D", "4S 5H 6S QS", "4D 5C 6D QD", "AC 6H 7C JC");
        Assert.Equal(Signal, Decide(t, level, new Random(1)));
        while (new Random(t.Numbers[59]).Next(4) != 0) t.Numbers[59]++;
        Play(t, Signal, Mus);
        // Both the opponent who caught four kings and the partner
        // can reason about it even with the sender's hand removed.
        t.Hands[0].Clear();
        Assert.Equal(Mus, Decide(t, level, new Random(1)));
        Play(t, Mus);
        Assert.Equal(Cut, Decide(t, level, new Random(1)));
        var discard = t.Clone();
        discard.Stage = Discard;
        Assert.Equal(Draw + 7, Decide(discard, level, new Random(1)));
        Play(t, Cut, Pass);
        Assert.Equal(Pass, Decide(t, level, new Random(1)));
        Play(t, Two);
        Assert.Contains(Decide(t, level, new Random(1)), new[] { See, Two, Five, Ordago });
        Play(t, Ordago);
        Assert.Equal(Fold, Decide(t, level, new Random(1)));
    }

    [Fact]
    public async Task LegacyVariantsKeepDealCodesAndSavedPositions()
    {
        for (int variant = 0; variant < 10; variant++)
        {
            var config = Config with { Variant = variant };
            var e = Engine();
            await e.RestoreGame(GameType.Mus, GameMode.PvP, Difficulty.Medium, config,
                [10080012, 2001020000, 2001080000, 2001090000, 2001070000]);
            Assert.Equal(5, e.MoveHistory.Count);
            var t = Read(e.Board);
            Assert.Equal(7, t.Numbers[30]);
            Assert.Equal(variant, t.Variant);
            Assert.DoesNotContain(Signal, rules.Moves(t));
            var saved = CardTestKit.Board(4, variant);
            t.Save(saved);
            Assert.Equal(t.Numbers, Read(saved).Numbers);
            Assert.Equal(t.Stock, Read(saved).Stock);
            Assert.Equal(t.Hands, Read(saved).Hands);
        }
    }

    private CardTable Deal() => Read(Dealt(rules, 4));

    private void Play(CardTable t, params int[] codes)
    {
        foreach (int c in codes)
        {
            Assert.Contains(c, rules.Moves(t));
            rules.Play(t, c);
        }
    }

    private static MusRules.Hand H(string text)
    {
        var h = CardTestKit.Pack(text);
        return Evaluate(h[0], h[1], h[2], h[3]);
    }

    [Fact]
    public void Comparisons()
    {
        Assert.Equal(H("AS KS QH JH"), H("2C 3D QS JS"));
        Assert.True(H("3S 4D 4C 4H").High > H("QS QH QC QD").High);
        Assert.True(H("AS 7H 6H KD").Low > H("2C 7C 7D KC").Low);
        Assert.Equal(H("7S 7D 6D 5S").Pair, H("7S 7D KS AD").Pair);
        Assert.True(H("AS AC 2D 5S").Pair > H("3S KS QD JS").Pair);
        Assert.True(H("AS 2D 4C 4D").Pair > H("3S KS 3D JS").Pair);
        Assert.True(H("KS KD 3S 3H").Pair > H("3S KS QH QD").Pair);
        Assert.True(H("KS KD AS AD").Pair > H("QS QD QH QC").Pair);
        Assert.Equal(3, H("AS AC 2H 2D").Bonus(Lance.Pares));
        int[] totals = [31,32,40,37,36,35,34,33];
        Assert.Equal(totals, totals.OrderByDescending(n => new MusRules.Hand(0,0,0,n).Key(Lance.Juego)));
        Assert.Equal(0, H("KS QS 6S 4S").Key(Lance.Juego));
        Assert.Equal(30, H("KS QS 6S 4S").Key(Lance.Punto));
        Assert.Equal(3, H("KS QS JS AS").Bonus(Lance.Juego));
    }

    [Fact]
    public void ManoBreaksTiesAndBonusesCountBothPartners()
    {
        var t = Deal();
        SetHands(t, "KS 3S JS AS", "KH 3H JH AH", "KD 3D JD AD", "KC 3C JC AC");
        Play(t, Cut);
        for (int i = 0; i < 4; i++)
        {
            if (i >= 2) Play(t, Yes, Yes, Yes, Yes);
            Play(t, Pass, Pass, Pass, Pass);
        }
        Assert.Equal((0,10,15), (t.Score(0),t.Score(1),t.Open));
    }

    [Fact]
    public void DeclarationsSkipAndPunto()
    {
        var t = Deal();
        SetHands(t, "AS 2S 4S 5S", "AH 4H 5H 6H", "AD 2D 4D 5D", "AC 4C 5C 7C");
        Play(t, Cut, Pass, Pass, Pass, Pass, Pass, Pass, Pass, Pass);
        Assert.Equal([No], rules.Moves(t));
        Play(t, No, Yes, No, Yes);
        Assert.Equal(Lance.Juego, Round(t));
        Play(t, No, No, No, No);
        Assert.Equal(Lance.Punto, Round(t));
        Play(t, Two, See);
        Assert.Equal((3,4), (t.Score(0), t.Score(1)));
    }

    [Theory]
    [InlineData(Two, Five, 2)]
    [InlineData(Five, Two, 5)]
    [InlineData(Five, Ordago, 5)]
    public void RaiseAndPartnerOverrule(int first, int raise, int paid)
    {
        var t = Deal();
        Play(t, Cut, first, Fold);
        Assert.Equal(0, t.Turn);
        Play(t, raise, Fold, Fold);
        Assert.Equal(paid, t.Score(0));
        Assert.Equal(Lance.Chica, Round(t));
        Play(t, Five, Two, Fold, See);
        while (t.Stage != 0) Play(t, rules.Moves(t)[0]);
        Assert.Equal(7, t.Numbers[41]); // Chica paid at showdown
    }

    [Theory]
    [InlineData(Two)]
    [InlineData(Five)]
    [InlineData(Ordago)]
    public void FirstRefusalCanWinImmediately(int code)
    {
        var t = Deal();
        t.SetScore(1,39);
        Play(t, Cut, code, Fold, Fold);
        Assert.Equal((0,40,0), (t.Stage,t.Score(1),t.Open));
    }

    [Fact]
    public void SeenOrdagoAndScoringOrder()
    {
        foreach (bool sudden in new[] { true, false })
        {
            var t = Deal();
            SetHands(t, "KS KD 3S 3H", "AS AD 2H 2D", "4D 5D 6D 7D", "4H 5H 6H 7H");
            t.SetScore(0,39);
            Play(t, Cut, Two, See);
            if (sudden) Play(t, Ordago, See);
            else while (t.Stage != 0) Play(t, rules.Moves(t)[0]);
            Assert.Equal(sudden ? (39,40) : (41,0), (t.Score(0),t.Score(1)));
            Assert.Equal(15,t.Open);
        }
    }

    [Fact]
    public void RecycleAndResume()
    {
        var t = Deal();
        for (int i = 0; i < 5; i++)
        {
            Play(t, Mus, Mus, Mus, Mus);
            for (int j = 0; j < 4; j++)
            {
                var board = CardTestKit.Board(4);
                t.Save(board);
                var copy = Read(board);
                Play(t, Draw + 15);
                Play(copy, Draw + 15);
                Assert.Equal(copy.Stock, t.Stock);
                Assert.Equal(copy.Hands.SelectMany(h => h),t.Hands.SelectMany(h => h));
                var cards = t.Hands.SelectMany(h => h).Concat(t.Stock).ToArray();
                Assert.Equal(cards.Length,cards.Distinct().Count());
            }
        }
        Assert.Equal(16,t.Stock.Count);
    }

    [Fact]
    public void EarlierNonManoWinsATie()
    {
        var t = Deal();
        SetHands(t, "4S 5S 6S 7S", "4H 5H 6H 7H", "KD QD 6D AD", "KC QC 6C AC");
        Play(t, Cut, Ordago, See);
        Assert.Equal(40, t.Score(0)); // seat 2 speaks before 3
    }

    [Fact]
    public void PuntoFoldPaysOneNowAndOneAtShowdown()
    {
        var t = Deal();
        SetHands(t, "AS 4S 5S 6S", "AH 4H 5H 6H", "AD 4D 5D 6D", "AC 4C 5C 6C");
        Play(t, Cut, Pass, Pass, Pass, Pass, Pass, Pass, Pass, Pass);
        Play(t, No, No, No, No, No, No, No, No, Ordago, Fold, Fold);
        Assert.Equal(4,t.Score(1));
    }

    [Fact]
    public void ARefusedMatchPointDoesNotExposeTheHands()
    {
        var board = Dealt(rules,4);
        var t = Read(board);
        t.SetScore(1,39);
        Play(t, Cut, Ordago, Fold, Fold);
        t.Save(board);
        var result = rules.CheckResult(board);
        Assert.Equal(GameResult.OWins,result);
        int i = CardTable.HandCell(1,0);
        Assert.False(PieceVisibility.IsVisible(GameType.Mus,i,board[i],board.GetPiece(i),result,
            GameMode.Online,Player.X,Player.None));
    }

    private GameEngine Engine() => new(new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]),
        [new TicTacToeRules(), rules], Mock.Of<ILogger<GameEngine>>());
    private static readonly BoardConfiguration Config = new(CardRules.Size,CardRules.Size) { Players = 4 };

    [Fact]
    public async Task MasksCardsAndReplaysPrivateSelections()
    {
        var e = Engine();
        await e.StartGame(GameType.Mus, GameMode.PvP, Difficulty.Medium, Config);
        await e.HumanMove(1007,CardTable.StockCell);
        for (int k = 0; k < 4; k++) await e.HumanMove(CardRules.CodeFrom + Mus,0);
        int cell = CardTable.HandCell(1,0);
        await e.HumanMove(-1,cell);
        var action = Assert.Single(rules.GetActions(e.Board,Player.O));
        await e.HumanMove(action.From,action.To);
        Assert.Contains("Discard 1",e.MoveNotations.Last());
        var moves = e.MoveHistory.ToArray();
        await e.UndoMove();
        Assert.Single(Read(e.Board).Picked);
        await e.RestoreGame(GameType.Mus,GameMode.PvC,Difficulty.Medium,Config,moves);
        var scene = BoardSceneState.Build(e,new(),[],null);
        Assert.Empty(scene.LastMove);
        Assert.Equal(0,scene.Counts[CardTable.StockStart]);
        Assert.True(PieceVisibility.HasPrivateInformation(GameType.Mus));
        for (int s = 0; s < 4; s++)
        {
            int i = CardTable.HandCell(s,0);
            Assert.Equal(s == 0,scene.Counts[i] > 0);
            Assert.False(PieceVisibility.IsVisible(GameType.Mus,i,e.Board[i],e.Board.GetPiece(i),
                GameResult.InProgress,GameMode.Online,Player.O,Player.None));
            Assert.Empty(rules.Face(i,25,e.Board[i],PieceType.Pawn,12,false).Text);
            Assert.Contains("face down",rules.Label(i,25,e.Board[i],PieceType.Pawn,12,false));
        }
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public async Task SeededMatch(Difficulty level)
    {
        var e = Engine();
        await e.StartGame(GameType.Mus,GameMode.CvC,level,Config);
        for (int i = 0; i < 1500 && e.Result == GameResult.InProgress; i++) await e.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress,e.Result);
        output.WriteLine($"{level} finished after {Read(e.Board).HandNo} hands");
    }
    [Theory]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium, 2)]
    [InlineData(Difficulty.Medium, 8, 4, Difficulty.Hard)]
    [InlineData(Difficulty.Easy, 8, 4, Difficulty.Medium)]
    [InlineData(Difficulty.Medium, 0, 6, Difficulty.Hard)]
    [InlineData(Difficulty.Easy, 0, 6, Difficulty.Medium)]
    public void PairedGames(Difficulty opponent, int variant = 0, int players = 4, Difficulty challenger = Difficulty.Hard)
    {
        double longest = 0;
        int wins = 0, hands = 0;
        for (int seed = 0; seed < 100; seed++)
        for (int side = 0; side < 2; side++)
        {
            var board = CardTestKit.Board(players, variant);
            var deals = new Random(45000 + seed);
            var choices = new Random(seed);
            var t = Read(board);
            while (t.Score(0) < 40 && t.Score(1) < 40)
            {
                Assert.True(t.HandNo < 80);
                hands++;
                t.Save(board);
                rules.ExecuteMove(board, CardRules.DealFrom + deals.Next(CardRules.Seeds), CardTable.StockCell, (Player)(t.Turn + 1));
                t = Read(board);
                for (int i = 0; t.Stage != 0; i++)
                {
                    Assert.True(i < 500);
                    long start = System.Diagnostics.Stopwatch.GetTimestamp();
                    int code = Decide(t, t.Turn % 2 == side ? challenger : opponent, choices);
                    longest = Math.Max(longest, System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                    Assert.Contains(code, rules.Moves(t));
                    rules.Play(t, code);
                }
            }
            if (t.Score(side) >= 40) wins++;
        }
        output.WriteLine($"{challenger} vs {opponent} variant {variant} seats {players} won {wins}/200 in {hands} deals, {hands / 200.0} hands per game, slowest decision {longest:F2} ms");
    }

    [Theory]
    [InlineData(4, 0)]
    [InlineData(4, 8)]
    [InlineData(6, 8)]
    public void DecisionsIgnoreHiddenPermutations(int players, int variant)
    {
        var t = Read(Dealt(rules, players, variant));
        Play(t,Cut,Five);
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
        {
            var other = t.Clone();
            foreach (int s in Enumerable.Range(0, players).Where(s => s != t.Turn))
                for (int k = 0; k < 4; k++)
                    (other.Hands[s][k],other.Stock[(4*s+k) % other.Stock.Count]) = (other.Stock[(4*s+k) % other.Stock.Count],other.Hands[s][k]);
            for (int seed = 0; seed < 10; seed++)
                Assert.Equal(Decide(t,level,new Random(seed)),Decide(other,level,new Random(seed)));
        }
    }
    [Fact]
    public void FoldBonusesWaitUntilShowdown()
    {
        var t = Deal();
        SetHands(t, "KS 3S JS AS", "KH 3H JH AH", "KD 3D JD AD", "KC 3C JC AC");
        Play(t, Cut, Pass, Pass, Pass, Pass, Pass, Pass, Pass, Pass);
        Play(t, Yes, Yes, Yes, Yes, Two, Fold, Fold);
        Assert.Equal(1,t.Score(1));
        Play(t, Yes, Yes, Yes, Yes, Five, Two, Ordago, Fold, Fold);
        Assert.Equal(18,t.Score(1)); // 1+1, 1+2, 7+6
        Assert.Equal(0,t.Score(0));
    }

    [Fact]
    public void OnlyOneSideHasJuegoAndNobodyHasPairs()
    {
        var t = Deal();
        SetHands(t, "KS QS JS AS", "AH 4H 5H 6H", "KD QD JD 7D", "AC 4C 5C 7C");
        Play(t, Cut, Pass, Pass, Pass, Pass, Pass, Pass, Pass, Pass, No, No, No, No);
        Assert.Equal(Lance.Juego,Round(t));
        Play(t, No, Yes, No, Yes);
        Assert.Equal(0,t.Stage);
        Assert.Equal((6,1),(t.Score(0),t.Score(1)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8, 4)]
    [InlineData(9, 6)]
    [InlineData(10, 4)]
    [InlineData(11, 6)]
    [InlineData(12, 3)]
    [InlineData(12, 5)]
    [InlineData(13, 3)]
    [InlineData(13, 5)]
    public async Task OnlineRoomMasksHandsAndPickedSlotsEvenDuringReplay(int variant, int players = 4)
    {
        var e = Engine();
        await e.StartGame(GameType.Mus,GameMode.Online,Difficulty.Medium,Config with { Variant = variant, Players = players });
        using var room = new OnlineRoom("MUS",Mock.Of<IServiceScope>(),e,players);
        for (int i = 1; i <= players; i++) room.SeatKey((Player)i,$"key{i}",$"name{i}",$"tab{i}");
        Assert.False(await room.MoveAsync(Player.None,1007,CardTable.StockCell));
        Assert.True(await room.MoveAsync(Player.X,1007,CardTable.StockCell));
        if (variant != 13)
            for (int i = 0; i < players; i++)
                Assert.True(await room.MoveAsync(e.CurrentPlayer,CardRules.CodeFrom + Mus,0));
        int cell = CardTable.HandCell(1,0);
        Assert.False(await room.MoveAsync(Player.X,-1,cell));
        Assert.True(await room.MoveAsync(Player.O,-1,cell));
        for (int i = 0; i <= players; i++)
        {
            var scene = BoardSceneState.Build(e,new(),[],null,viewer:(Player)i);
            Assert.Empty(scene.LastMove);
            Assert.Equal(i == 2 ? "King" : "Pawn",scene.Pieces[cell]);
            for (int s = 0; s < players; s++)
                Assert.Equal(i == s + 1,scene.Counts[CardTable.HandCell(s,0)] != 0);
            Assert.All(scene.Counts.Skip(CardTable.StockStart),n => Assert.Equal(0,n));
        }
        Assert.DoesNotContain(e.MoveNotations, word => word.Contains("joker", StringComparison.OrdinalIgnoreCase));
        var (past,who) = e.GetPositionAfter(1);
        var replay = BoardSceneState.Build(e,new(),[],null,past,who,Player.None,1);
        Assert.Equal(0,replay.Counts[cell]);
    }

    [Fact]
    public void DealerPassesAfterShowdown()
    {
        var board = Dealt(rules,4);
        var t = Read(board);
        Play(t,Cut);
        while (t.Stage != 0) Play(t,rules.Moves(t)[0]);
        t.Save(board);
        Assert.True(Showing(board));
        rules.ExecuteMove(board,1001,CardTable.StockCell,Player.O);
        var next = Read(board);
        Assert.Equal((1,2,2,0),(next.Dealer,next.Turn,next.HandNo,next.Open));
    }
}
