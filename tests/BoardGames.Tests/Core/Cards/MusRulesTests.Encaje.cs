using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Cards;
using static BoardGames.App.Core.Services.Cards.MusRules;
using static BoardGames.Tests.Core.Cards.CardTestKit;

namespace BoardGames.Tests.Core.Cards;

public partial class MusRulesTests
{
    [Fact]
    public async Task AllOlderDealsCloseOnSee()
    {
        var engine = Engine();
        for (int v = 0; v < 12; v++)
        foreach (int players in new[] { 4, 6 })
        foreach (int seed in players == 4 && v < 8 ? new[] { 7, 100007 } : new[] { 7 })
        {
            await engine.RestoreGame(GameType.Mus, GameMode.PvP, Difficulty.Medium,
                Config with { Players = players, Variant = v },
                [(CardRules.DealFrom + seed + 1) * 10000 + 12, 2001020000, 2001080000, 2001070000, 2001050000]);
            var t = Read(engine.Board);
            Assert.Equal((5, Lance.Chica, 2, 2), (engine.MoveHistory.Count, Round(t), t.Numbers[30], t.Turn));
            while (t.Stage != 0) Play(t, rules.Moves(t)[0]);
            rules.DealFromSeed(t, 7);
            Play(t, Cut, Two, See);
            Assert.Equal(Lance.Chica, Round(t));
        }
    }

    [Fact]
    public void NewDealsAllowOnlyStandOrRaise()
    {
        for (int v = 0; v < 12; v++)
        foreach (int players in new[] { 4, 6 })
        {
            var board = CardTestKit.Board(players, v);
            var deal = Assert.Single(rules.GetActions(board, Player.X));
            rules.ExecuteMove(board, deal.From, deal.To, Player.X);
            var t = Read(board);
            Play(t, Cut, Two, See);
            Assert.Equal(4 % players, t.Turn);
            Assert.Equal(new[] { See, Two, Five, Ordago }, rules.Moves(t));
            t.Save(board);
            Assert.Contains("partner has seen", rules.DescribePhase(board, (Player)(1 + t.Turn)));
            var other = Read(board);
            other.Hands[2].Clear();
            foreach (var level in Enum.GetValues<Difficulty>())
                Assert.Equal(Decide(t, level, new Random(4)), Decide(other, level, new Random(4)));
            Play(t, Five, See, See);
            if (players == 6) Play(t, See);
            Assert.Equal((Lance.Chica, 7), (Round(t), t.Numbers[30]));
            Play(t, Two, Fold, See);
            if (players == 6) Play(t, See);
            Assert.Equal(Lance.Pares, Round(t));
            other = Read(board);
            Play(other, Ordago, See);
            Assert.NotEqual(Betting, other.Stage);
        }
    }

    private CardTable Solo(params string[] hands)
    {
        var t = Read(Dealt(rules, 3, 12));
        SetHands(t, hands);
        Play(t, Cut);
        Assert.DoesNotContain(Ordago, rules.Moves(t));
        return t;
    }

    private void CheckDown(CardTable t)
    {
        for (int i = 0; t.Stage != 0; i++)
        {
            Assert.True(i < 50);
            Play(t, rules.Moves(t)[0]);
        }
    }

    [Fact]
    public void DealChoicesAndCounts()
    {
        var descriptor = GameCatalog.Get(GameType.Mus);
        for (int v = 0; v < 16; v++)
        {
            Assert.Equal(v < 12 ? new[] { 4, 6 } : new[] { 3, 5 }, descriptor.PlayerCountsFor(v));
            for (int p = 3; p <= 6; p++)
                Assert.Equal(descriptor.PlayerCountsFor(v).Contains(p), rules.GetActions(CardTestKit.Board(p, v), Player.X).Any());
        }
        var t = Read(Dealt(rules, 5, 13));
        Assert.Equal(15, t.Stock.Count);
        for (int i = 0; i < 5; i++)
        {
            int s = t.Turn;
            Assert.Equal(15, t.Score(s));
            Assert.Equal(5, rules.Moves(t).Count);
            int discarded = t.Hands[s][i];
            Play(t, Draw + (1 << i));
            Assert.DoesNotContain(discarded, t.Hands[s]);
        }
        Assert.Equal((Betting, 1, 15), (t.Stage, t.Turn, t.Stock.Count));
        t = Read(Dealt(rules, 3, 12));
        Play(t, Mus, Mus, Mus, Draw + 1, Draw + 2, Draw + 15);
        Assert.Equal((Ask, 1, 22), (t.Stage, t.Turn, t.Stock.Count));
    }

    [Fact]
    public void RaisesReopenForCallersButNeverForFolders()
    {
        var t = Read(Dealt(rules, 5, 12));
        Play(t, Cut, Two, See, Fold, Five, Fold, See);
        Assert.Equal((2, 8), (t.Turn, Maximum(t)));
        var b = CardTestKit.Board(5, 12);
        t.Save(b);
        Assert.Equal(Enumerable.Range(2, 7), rules.GetValidDestinations(b, Wager(2).From, Player.P3));
        Play(t, See);
        Assert.Equal(21, t.Numbers[65]);
        Assert.Equal(new[] { 15, 8, 8, 15, 8 }, Enumerable.Range(0, 5).Select(t.Score));
        Assert.Equal(Lance.Chica, Round(t));
    }

    [Fact]
    public void RefusalTransfersPreviousStakeAndFirstBetShedsOne()
    {
        var t = Solo("AS 4S 5S 6S", "KS QS JS AH", "7D 6D 5D 4D");
        Play(t, Two, Five, Fold, Fold);
        Assert.Equal((17, 13), (t.Score(1), t.Score(2)));
        Play(t, Two, Fold, Fold);
        Assert.Equal(16, t.Score(1));
        CheckDown(t);
        Assert.Equal(13, t.Score(1)); // Only juego, 31.
    }

    [Fact]
    public void ShortCallSkipsLaterContestsAndWorstTakesPot()
    {
        var t = Solo("KS QS JS AS", "KH QH JH AH", "KD QD JD AD");
        t.SetScore(0, 1);
        Play(t, Five, See, See);
        Assert.Equal((0, 11), (t.Score(0), t.Numbers[65]));
        Play(t, Pass, Pass, No, No, Yes, Yes);
        Assert.Equal((Lance.Juego, 1), (Round(t), t.Turn));
        Play(t, Two, See);
        // Ties favour mano for best and put the last seat last.
        Assert.Equal((11, 4, 15), (t.Score(0), t.Score(1), t.Score(2)));
        Assert.Equal(0, t.Numbers[65]);
    }

    [Fact]
    public void PuntoAndPairsPayAfterFold()
    {
        var t = Solo("AS 4S 5S 6S", "7H 7S 7D 4H", "6H 6D 4D 5D");
        Play(t, Pass, Pass, Pass, Pass, Pass, Pass, Yes, Yes, No, Two, Fold);
        Assert.Equal(14, t.Score(1));
        Play(t, No, No, No, Five, Fold, Fold);
        Assert.Equal(9, t.Score(1)); // Grande, two refusals, medias and Punto.
        Assert.Equal(14, t.Score(0));
    }

    [Fact]
    public void SoloDuplesAndOtherJuego()
    {
        var t = Solo("AS 4S 5S 6S", "KH KS QH QS", "6H 7D 4D 5D");
        CheckDown(t);
        Assert.Equal(9, t.Score(1)); // Grande, duples, 40.
        Assert.Equal(14, t.Score(0));
    }

    [Fact]
    public void PotRestoresOnePlayerAndDealSkipsEmptySeats()
    {
        var t = Solo("AS 4S 5S 6S", "KH KS QH QS", "6H 7D 4D 5D");
        t.SetScore(1, 2);
        Play(t, Two, See, Fold);
        CheckDown(t);
        Assert.Equal(0, t.Score(1));
        Assert.Equal(2, t.Turn);
        rules.DealFromSeed(t, 10);
        Assert.Equal((2, 0, 0), (t.Dealer, t.Turn, t.Hands[1].Count));
        t.SetScore(0, 2);
        t.SetScore(2, 2);
        Play(t, Cut, Two, See);
        var board = CardTestKit.Board(3, 12);
        t.Save(board);
        Assert.True(rules.CheckResult(board).IsWin());
        Assert.Contains("loses", rules.DescribeResult(board, p => p.ToString()));
    }

    [Fact]
    public void AllOutTogetherLeavesLastSeatWithOneStone()
    {
        var t = Solo("7S 7H 5S 6S", "KH QS JS 4S", "AD 4D 5D 6D");
        for (int i = 0; i < 3; i++) t.SetScore(i, 1);
        CheckDown(t);
        Assert.Equal(new[] { 1, 0, 0 }, Enumerable.Range(0, 3).Select(t.Score));
    }

    [Fact]
    public void EncajeComputerUsesOnlyItsCardsAndPublicBets()
    {
        foreach (int v in new[] { 12, 13, 14, 15 })
        {
            var t = Read(Dealt(rules, 5, v));
            for (int step = 0; t.Stage != 0 && step < 80; step++)
            {
                var other = t.Clone();
                other.Stock.Clear();
                for (int s = 0; s < t.Players; s++)
                    if (s != t.Turn) other.Hands[s].Clear();
                foreach (var level in Enum.GetValues<Difficulty>())
                    Assert.Equal(Decide(t, level, new Random(step)), Decide(other, level, new Random(step)));
                rules.Play(t, Decide(t, Difficulty.Hard, new Random(step)));
            }
        }
    }

    [Fact]
    public async Task EncajeOnlineCreditsEveryoneExceptTheLoser()
    {
        var e = Engine();
        await e.StartGame(GameType.Mus, GameMode.Online, Difficulty.Hard, Config with { Players = 3, Variant = 13 });
        for (int i = 0; e.Result == GameResult.InProgress; i++)
        {
            Assert.True(i < 2000);
            int move = rules.ChooseAiMove(e.Board, e.CurrentPlayer, Difficulty.Hard)!.Value;
            await e.HumanMove(move / 10000 - 1, move % 10000);
        }
        Assert.NotEqual(Player.None, e.EncajeLoser());
        var run = new GameNight(["A", "B", "C"], [GameType.Mus, GameType.Mus, GameType.Mus], 1, [0, 0, 0]);
        var next = run.Next(e.Result, e.EncajeLoser());
        Assert.Equal(2m, next.Scores.Sum());
        Assert.Equal(0m, next.Scores[run.Person((int)e.EncajeLoser() - 1)]);
        foreach (var p in PlayerTurns.InPlay(3)) Assert.Equal(p != e.EncajeLoser(), e.WonBy(p));
    }

    /// <summary>Plays the hand so that only this seat has stones left: one other seat has a single stone, and sheds it.</summary>
    private void LoseGame(CardTable t, int last)
    {
        int other = last == 0 ? 1 : 0;
        for (int s = 0; s < t.Players; s++) t.SetScore(s, s == last ? 15 : s == other ? 1 : 0);
        SetHands(t, Enumerable.Range(0, t.Players).Select(s => s == other ? "KS QH JD AC" : "4S 5S 6S 7S").ToArray());
        if (t.Stage == Ask) Play(t, Cut);
        while (t.Stage != 0) Play(t, rules.Moves(t)[0]);
        Assert.Equal(1, Enumerable.Range(0, t.Players).Count(s => t.Score(s) > 0));
    }

    [Theory]
    [InlineData(3, 14)]
    [InlineData(5, 14)]
    public void ASessionGoesOnUntilSomebodyHasLostFive(int players, int variant)
    {
        var t = Read(Dealt(rules, players, variant));
        var board = CardTestKit.Board(players, variant);
        int[] lost = new int[players];
        foreach (int loser in new[] { 1, 0, 1, 1, 0, 2, 1, 0, 1 })
        {
            Assert.Equal(Enumerable.Repeat(15, players), Enumerable.Range(0, players).Select(t.Score));
            Assert.Equal(0, t.Score(5) % 10); // nobody is out yet
            Assert.All(t.Hands, h => Assert.Equal(4, h.Count));
            LoseGame(t, loser);
            lost[loser]++;
            Assert.Equal(lost, Enumerable.Range(0, players).Select(s => Losses(t, s)));
            t.Save(board);
            t = Read(board);
            Assert.Equal(lost, Enumerable.Range(0, players).Select(s => Losses(t, s)));
            Assert.Contains($"Games lost: X {lost[0]}, O {lost[1]}", rules.DescribePhase(board, (Player)(t.Turn + 1)) ?? rules.DescribeResult(board, p => p == Player.X ? "X" : p == Player.O ? "O" : "P"));
            if (lost[loser] == 5) break;
            Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
            Assert.Equal(Player.None, EncajeLoser(board));
            Assert.Equal((t.Dealer + 1) % players, t.Turn); // everyone is back, so nobody is passed over
            rules.DealFromSeed(t, 11);
        }
        Assert.True(rules.CheckResult(board).IsWin());
        Assert.Equal(Player.O, EncajeLoser(board));
        Assert.NotEqual(Player.O, rules.CheckResult(board).Winner());
        Assert.StartsWith("PlayerO has lost 5 games and loses the session.", rules.DescribeResult(board, p => "Player" + p));
        Assert.Empty(rules.GetActions(board, (Player)(t.Turn + 1)));
    }

    [Fact]
    public void ASingleGameKeepsNoLosses_AndTheSessionsHaveEightKings()
    {
        var t = Read(Dealt(rules, 3, 12));
        LoseGame(t, 2);
        Assert.InRange(t.Score(5), 1, 2);
        foreach (int v in new[] { 14, 15 })
        {
            t = Read(Dealt(rules, 3, v));
            SetHands(t, "3S QH JD AC", "4S 5S 6S 7S", "4H 5H 6H 7H");
            var twin = Read(Dealt(rules, 3, 12));
            SetHands(twin, "3S QH JD AC", "4S 5S 6S 7S", "4H 5H 6H 7H");
            Assert.Equal(Holding(twin, 0), Holding(t, 0)); // a three is a king
        }
    }

    [Theory]
    [InlineData(3, 14)]
    [InlineData(5, 14)]
    [InlineData(3, 15)]
    [InlineData(5, 15)]
    public void ComputersFinishWholeSessions(int players, int variant)
    {
        foreach (var level in Enum.GetValues<Difficulty>())
            for (int game = 0; game < 4; game++)
            {
                var luck = new Random(game * 31 + players);
                var t = Read(Dealt(rules, players, variant, game));
                var board = CardTestKit.Board(players, variant);
                int games = 0;
                for (int steps = 0; ; steps++)
                {
                    Assert.True(steps < 60_000, $"{level} doesn't end");
                    if (t.Stage != 0) { rules.Play(t, Decide(t, level, luck)); continue; }
                    int total = Enumerable.Range(0, players).Sum(s => Losses(t, s));
                    Assert.InRange(total - games, 0, 1);
                    games = total;
                    t.Save(board);
                    if (rules.CheckResult(board) != GameResult.InProgress) break;
                    rules.DealFromSeed(t, luck.Next(CardRules.Seeds));
                }
                Assert.InRange(games, 5, 4 * players + 1);
                Assert.Equal(5, Losses(t, (int)EncajeLoser(board) - 1));
            }
    }
}
