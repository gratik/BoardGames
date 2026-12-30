using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using Xunit.Abstractions;
using H = BoardGames.App.Core.Services.HanahudaRules;

namespace BoardGames.Tests.Core;

/// <summary>Hanahuda: the sets, taking, partners, ending a round early, the target and the computer.</summary>
public class HanahudaTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void OnlyFourPlayersShareVictory(int seats, bool partners)
    {
        var engine = new Mock<IGameEngine>();
        engine.SetupGet(e => e.Board).Returns(NewGame(seats).Board);
        engine.SetupGet(e => e.GameType).Returns(GameType.Hanahuda);
        engine.SetupGet(e => e.Result).Returns(GameResult.XWins);
        Assert.Equal(partners, engine.Object.WonBy(Player.P3));
        Assert.False(engine.Object.WonBy(Player.O));
        Assert.Equal(partners ? "1 and 3" : "1", engine.Object.WinnerNames(p => ((int)p).ToString()));
        Assert.Equal(partners, PlayOptions.Team(GameType.Hanahuda, seats));
        Assert.Equal(!partners, PlayOptions.NightGame(GameCatalog.Get(GameType.Hanahuda), seats));
    }

    private const Player P3 = (Player)3, P4 = (Player)4;

    private static (H Rules, Board Board) NewGame(int players = 2, int variant = 0, int seed = 7, int random = 1)
    {
        var rules = new H(new Random(random));
        var board = new Board(new BoardConfiguration(H.Size, H.Size) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, TableGame.DealFrom + seed, TableGame.TurnCellOf(board), Player.X);
        return (rules, board);
    }

    private static void Put(Board board, int cell, int card, Player owner = Player.None)
    {
        board.MakeMove(cell, owner, PieceType.Pawn);
        board.SetCount(cell, card);
    }

    /// <summary>A round in progress with just these cards, X to play. Hands and taken cards in the order of the seats.</summary>
    private static (H Rules, Board Board) Table(int[][] hands, int[] field, int[] pack, int[][]? taken = null, int variant = 0)
    {
        var (rules, board) = NewGame(hands.Length, variant);
        for (int i = 0; i < H.StateStart; i++) board.UndoMove(i);
        for (int i = 0; i < H.Cards; i++) board.UndoMove(H.PackStart + i);
        for (int s = 0; s < hands.Length; s++)
        {
            for (int k = 0; k < hands[s].Length; k++) Put(board, H.HandCell((Player)(s + 1), k), hands[s][k], (Player)(s + 1));
            foreach (int c in taken?.ElementAtOrDefault(s) ?? []) Put(board, H.TakenCell(c), c, (Player)(s + 1));
        }
        for (int k = 0; k < field.Length; k++) Put(board, H.FieldCell(k), field[k]);
        for (int k = 0; k < pack.Length; k++) Put(board, H.PackStart + k, pack[k]);
        board.SetCount(H.PackCount, pack.Length);
        return (rules, board);
    }

    private static int[] Cards(Board board, int start, int many) => [.. Enumerable.Range(start, many).Select(board.GetCount).Where(c => c != 0)];
    private static int[] Hand(Board board, Player p) => Cards(board, H.HandCell(p, 0), H.HandSlots);
    private static int[] Field(Board board) => Cards(board, H.FieldStart, H.FieldSlots);
    private static int[] Pack(Board board) => Cards(board, H.PackStart, H.Cards);
    private static int[] Taken(Board board, Player p) => [.. Enumerable.Range(1, H.Cards).Where(c => board[H.TakenCell(c)] == p)];
    private static int[] Totals(Board board) => [.. Enumerable.Range(0, board.Players).Select(s => board.GetCount(H.Totals + s))];
    private static int[] Last(Board board) => [.. Enumerable.Range(0, board.Players).Select(s => board.GetCount(H.LastPoints + s))];
    private static string Words(IEnumerable<int> cards) => string.Join(", ", H.SetsIn(cards).Select(s => $"{s.Name} {s.Points}"));

    private static void PlayCard(H rules, Board board, int slot, int field) =>
        rules.ExecuteMove(board, H.HandCell(TableGame.ToAct(board), slot), H.FieldCell(field), TableGame.ToAct(board));
    private static void Press(H rules, Board board, int from) => rules.ExecuteMove(board, from, TableGame.TurnCellOf(board), TableGame.ToAct(board));
    private static void Next(H rules, Board board, int seed = 5) => rules.ExecuteMove(board, H.NextFrom + seed, 0, TableGame.ToAct(board));
    private static void Step(H rules, Board board, Difficulty level)
    {
        var p = TableGame.ToAct(board);
        int move = rules.ChooseAiMove(board, p, level)!.Value;
        rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p); // refuses what isn't legal
    }

    // ── The cards and the deal ──────────────────────────────────────

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void CutOrdersKeepTheBottomThroughTradesAndPlay(int players)
    {
        var rules = new H(new Random(5));
        int n = H.DealtTo(players);
        bool traded = false;
        for (int seed = 0; seed < 15; seed++)
        {
            var start = new Board(new BoardConfiguration(H.Size, H.Size) { Players = players });
            rules.InitializeBoard(start);
            Press(rules, start, H.Cut + seed);
            var deck = Pack(start);
            Assert.Equal(48, deck.Length);
            Assert.Empty(rules.GetActions(start, Player.O));
            for (int order = 0; order < 3; order++)
            {
                var board = start.Clone();
                Press(rules, board, H.Order + order);
                Assert.Equal(deck[order == 0 ? n : order == 1 ? 0 : n / 2], Field(board)[0]);
                Assert.Equal(deck[order == 1 ? n : 0], Hand(board, Player.X)[0]);
                Assert.Equal(deck.Skip(n * (players + 1)), Pack(board));
                Assert.Throws<InvalidOperationException>(() => Press(rules, board, H.Trade + n));
                while (board.GetCount(H.Awaited) == H.AwaitTrade)
                {
                    var who = TableGame.ToAct(board);
                    var action = rules.GetActions(board, who).First(a => a.From >= H.Trade);
                    var before = board.Clone();
                    int month = KoiKoiRules.MonthOf(board.GetCount(H.HandCell(who, action.From - H.Trade)));
                    Assert.Equal(3, Hand(board, who).Count(c => KoiKoiRules.MonthOf(c) == month));
                    Press(rules, board, action.From);
                    Assert.Contains($"month {month}", rules.Describe(before, board, action.From, action.To, who));
                    Assert.Contains(Pack(before)[0], Hand(board, who));
                    traded = true;
                }
                Assert.Equal(Player.X, TableGame.ToAct(board));
                Assert.Equal(48 - n * (players + 1), Pack(board).Length);
                Assert.Equal(Enumerable.Range(1, 48), Cards(board, 0, H.StateStart).Concat(Pack(board)).Order());
                for (int i = 0; board.GetCount(H.PackCount) > 0; i++)
                {
                    Assert.True(i < 100);
                    Assert.Equal(deck[^1], Pack(board)[^1]);
                    if (board.GetCount(H.Awaited) == H.AwaitEnd) Press(rules, board, H.PlayOnFrom);
                    else Step(rules, board, Difficulty.Easy);
                }
                Assert.NotEmpty(Cards(board, 0, H.FieldStart));
            }
        }
        Assert.True(traded);
    }

    [Fact]
    public void HardPartnersCutAndTradeLikeMedium()
    {
        var rules = new H(new Random(17));
        var board = new Board(new BoardConfiguration(H.Size, H.Size) { Players = 4 });
        rules.InitializeBoard(board);
        Assert.InRange(rules.ChooseAiMove(board, Player.X, Difficulty.Hard)!.Value / 10000 - 1, H.Cut, H.Cut + 9999);
        var (_, table) = Table([[1, 2, 3], [12], [13], [14]], [5], [15, 16]);
        table.SetCount(H.Awaited, H.AwaitTrade);
        Assert.Equal(H.Trade + 2, rules.ChooseAiMove(table, Player.X, Difficulty.Hard)!.Value / 10000 - 1);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void AllTargetsFinishFromAnUndealtPack(int players)
    {
        const int seed = 81;
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
        for (int variant = 0; variant < H.Targets.Length; variant++)
        {
            // Exercise the full Hard move path with one sampled deal for this sweep.
            var rules = new H(new Random(seed)) { SimulationDeals = 1 };
            var board = new Board(new BoardConfiguration(H.Size, H.Size) { Players = players, Variant = variant });
            rules.InitializeBoard(board);
            for (int moves = 0; rules.CheckResult(board) == GameResult.InProgress; moves++)
            {
                Assert.True(moves < 20_000);
                Step(rules, board, level);
            }
            Assert.True(Totals(board).Max() >= H.Targets[variant]);
        }
    }

    [Theory]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TradeASparePlainButKeepThePairOnTheField(Difficulty level)
    {
        int Choice(int field)
        {
            var (rules, board) = Table([[1, 2, 3], [12]], [field], [15, 16]);
            board.SetCount(H.Awaited, H.AwaitTrade);
            return rules.ChooseAiMove(board, Player.X, level)!.Value / 10000 - 1;
        }
        Assert.Equal(H.Trade + 2, Choice(5));
        Assert.Equal(H.Keep, Choice(4));
    }

    [Theory]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void OnlyTheCutterKnowsTheLastCard(Difficulty level)
    {
        var rules = new H(new Random(17));
        var board = new Board(new BoardConfiguration(H.Size, H.Size) { Players = 2 });
        rules.InitializeBoard(board);
        Step(rules, board, level);
        Assert.Equal(H.AwaitOrder, board.GetCount(H.Awaited));
        int last = Pack(board)[^1];
        Step(rules, board, level);
        while (board.GetCount(H.Awaited) == H.AwaitTrade) Press(rules, board, H.Keep);

        foreach (var p in new[] { Player.X, Player.O })
        {
            Assert.Equal(p, TableGame.ToAct(board));
            Assert.Equal(p == Player.X ? last : 0, H.KnownLast(board, p));
            int unknown = board.GetCount(H.PackCount) - (p == Player.X ? 1 : 0);
            var hidden = Enumerable.Range(H.PackStart, unknown)
                .Concat(Enumerable.Range(0, H.FieldStart).Where(c => board[c] != p && board.GetCount(c) > 0)).ToArray();
            var other = board.Clone();
            for (int i = 0; i < hidden.Length; i++) other.SetCount(hidden[i], board.GetCount(hidden[^(i + 1)]));
            int? Pick(Board b) => new H(new Random(41)) { SimulationDeals = 3 }.ChooseAiMove(b, p, level);
            Assert.Equal(Pick(board), Pick(other));
            while (TableGame.ToAct(board) == p) Step(rules, board, Difficulty.Easy);
        }
    }

    [Fact]
    public void DecliningCutPreservesLegacyDistribution()
    {
        var (rules, old) = NewGame();
        var board = new Board(new BoardConfiguration(H.Size, H.Size) { Players = 2 });
        rules.InitializeBoard(board);
        Press(rules, board, H.NoCut + 7);
        Assert.Equal(Field(old), Field(board));
        Assert.Equal(Hand(old, Player.X), Hand(board, Player.X));
        Assert.Equal(Pack(old), Pack(board));
        Assert.Equal(H.AwaitHand, old.GetCount(H.Awaited));
        Assert.Equal(H.AwaitHand, board.GetCount(H.Awaited)); // lesson seed
        for (int i = 0; rules.CheckResult(board) == GameResult.InProgress; i++)
        {
            Assert.True(i < 20000);
            Step(rules, board, Difficulty.Medium);
        }
    }

    [Fact]
    public void ThePack_HasSixFifties_TenRibbons_NineTens_AndTheRestPlain()
    {
        var kinds = Enumerable.Range(1, 48).GroupBy(H.KindOf).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal((6, 10, 9, 23), (kinds["fifty"], kinds["ribbon"], kinds["ten"], kinds["plain"]));
        // As the source tells them: every month but two has a ribbon, and nine have a ten.
        Assert.Equal([8, 12], Enumerable.Range(1, 12).Except(H.Ribbons.Select(KoiKoiRules.MonthOf)));
        Assert.All(H.Ribbons, c => Assert.Contains("ribbon", KoiKoiRules.CardInfo(c).Name));
        Assert.Equal(9, H.Tens.Select(KoiKoiRules.MonthOf).Distinct().Count());
    }

    [Theory]
    [InlineData(2, 10, 18)]
    [InlineData(3, 9, 12)]
    [InlineData(4, 8, 8)]
    public void TheDeal_GivesEachPlayerAndTheFieldTheSame(int players, int each, int pack)
    {
        var (_, board) = NewGame(players);
        var hands = Enumerable.Range(1, players).Select(p => Hand(board, (Player)p)).ToArray();
        Assert.All(hands.Append(Field(board)), cards => Assert.Equal(each, cards.Length));
        Assert.Equal((pack, pack), (Pack(board).Length, board.GetCount(H.PackCount)));
        Assert.Equal(Enumerable.Range(1, 48), hands.SelectMany(h => h).Concat(Field(board)).Concat(Pack(board)).Order());
    }

    [Fact]
    public void TheField_NeverStartsWithAWholeMonth() => Enumerable.Range(0, 1000).AsParallel().ForAll(seed =>
        Assert.DoesNotContain(Field(NewGame(2 + seed % 3, seed: seed).Board).GroupBy(KoiKoiRules.MonthOf), m => m.Count() == 4));

    // ── The sets ────────────────────────────────────────────────────

    [Theory]
    [InlineData(new[] { 9, 33 }, "Ippai 150")]
    [InlineData(new[] { 29, 33 }, "Ippai 150")]
    [InlineData(new[] { 9, 29, 33 }, "Teppo 300")]
    [InlineData(new[] { 14, 18, 26 }, "Ksaiak 100")]
    [InlineData(new[] { 22, 34, 38 }, "Chauotang 150")]
    [InlineData(new[] { 2, 6, 10 }, "Kodangko 150")]
    [InlineData(new[] { 41, 42, 43 }, "Nisoro 200")]
    [InlineData(new[] { 21, 25, 37 }, "Inoskasio 300")]
    [InlineData(new[] { 1, 5, 9 }, "Chume mats sakura 300")]
    [InlineData(new[] { 1, 29, 45 }, "Mats kiri bo 300")]
    [InlineData(new[] { 1, 9, 29, 45 }, "Skok 500")]
    [InlineData(new[] { 1, 9, 29, 41, 45 }, "Kokok 700")]
    [InlineData(new[] { 1, 5, 9, 29, 41, 45 }, "Arasi 1000")]
    [InlineData(new[] { 1, 5, 9, 29, 45 }, "Chume mats sakura 300, Skok 500")]
    [InlineData(new[] { 2, 6, 14, 18, 22, 34, 43 }, "Nanatang 700")]
    [InlineData(new[] { 2, 6, 14, 18, 22, 34 }, "")]
    [InlineData(new[] { 2, 6, 10, 14, 18, 22, 34, 43 }, "Kodangko 150, Nanatang 700")]
    [InlineData(new[] { 13, 17, 21, 25, 30, 33, 37, 42, 46 }, "Inoskasio 300, Toiak 10000")]
    [InlineData(new[] { 13, 17, 21, 25, 30, 33, 42, 46 }, "")]
    [InlineData(new[] { 3, 4, 7, 8, 11, 12, 15, 16, 19, 20, 23, 24, 27, 28, 31, 32, 35, 36, 39, 40, 44, 47, 48 }, "")]
    [InlineData(new int[0], "")]
    public void TheSets_AndNothingElse_AreFound(int[] cards, string expected) => Assert.Equal(expected, Words(cards));

    // ── A turn ──────────────────────────────────────────────────────

    [Fact]
    public void OneMatch_IsTaken_AndTheCardTurnedOverJoinsTheField()
    {
        var (rules, board) = Table([[4, 47], [40]], [1, 5], [9]);
        Assert.Equal([H.FieldCell(0)], rules.GetValidDestinations(board, H.HandCell(Player.X, 0), Player.X));
        PlayCard(rules, board, 0, 0);
        Assert.Equal([1, 4], Taken(board, Player.X));
        Assert.Equal([9, 5], Field(board));
        Assert.Equal(Player.O, TableGame.ToAct(board));
    }

    [Theory]
    [InlineData(0, new[] { 1, 4 }, new[] { 2, 5 })]
    [InlineData(1, new[] { 2, 4 }, new[] { 1, 5 })]
    public void OfTwoMatches_ThePlayerTakesTheOneChosen(int chosen, int[] taken, int[] left)
    {
        var (rules, board) = Table([[4, 47], [40]], [1, 2, 5], []);
        Assert.Equal([H.FieldCell(0), H.FieldCell(1)], rules.GetValidDestinations(board, H.HandCell(Player.X, 0), Player.X));
        PlayCard(rules, board, 0, chosen);
        Assert.Equal((Words([]), string.Join(' ', taken), string.Join(' ', left)), ("", string.Join(' ', Taken(board, Player.X)), string.Join(' ', Field(board))));
    }

    [Fact]
    public void ThreeMatches_AreAllTaken()
    {
        var (rules, board) = Table([[1, 47], [40]], [2, 3, 4, 5], []);
        PlayCard(rules, board, 0, 1);
        Assert.Equal([1, 2, 3, 4], Taken(board, Player.X));
        Assert.Equal([5], Field(board));
    }

    [Fact]
    public void WithNoMatch_TheCardJoinsTheField()
    {
        var (rules, board) = Table([[4, 47], [40]], [5], []);
        Assert.Equal([H.FieldCell(1)], rules.GetValidDestinations(board, H.HandCell(Player.X, 0), Player.X));
        PlayCard(rules, board, 0, 1);
        Assert.Equal([5, 4], Field(board));
        Assert.Empty(Taken(board, Player.X));
    }

    [Fact]
    public void TheCardTurnedOver_TakesOneOrThree_ButAsksWhichOfTwo()
    {
        var (rules, board) = Table([[4, 47], [40]], [9, 10, 11, 5], [12]);
        PlayCard(rules, board, 0, 4);
        Assert.Equal([9, 10, 11, 12], Taken(board, Player.X));

        (rules, board) = Table([[4, 47], [40]], [9, 10, 5], [12, 13]);
        PlayCard(rules, board, 0, 3);
        Assert.Equal((Player.X, 12), (TableGame.ToAct(board), board.GetCount(H.TurnCard)));
        Assert.Equal([H.FieldCell(0), H.FieldCell(1)], rules.GetValidDestinations(board, -1, Player.X));
        rules.ExecuteMove(board, -1, H.FieldCell(1), Player.X);
        Assert.Equal([10, 12], Taken(board, Player.X));
        Assert.Equal((Player.O, 0), (TableGame.ToAct(board), board.GetCount(H.TurnCard)));
        Assert.Equal([13], Pack(board));
    }

    [Fact]
    public void WhatIsNotAMove_IsRefused()
    {
        var (rules, board) = Table([[4, 47], [40]], [1, 5], [9]);
        foreach (var (from, to, p) in new[] { (H.HandCell(Player.O, 0), H.FieldCell(2), Player.O), (H.HandCell(Player.O, 0), H.FieldCell(2), Player.X), (H.HandCell(Player.X, 0), H.FieldCell(1), Player.X),
            (H.EndFrom, 255, Player.X), (H.PlayOnFrom, 255, Player.X), (H.NextFrom + 3, 0, Player.X), (-1, H.FieldCell(0), Player.X) })
            Assert.Throws<InvalidOperationException>(() => rules.ExecuteMove(board, from, to, p));
    }

    // ── Sides and rounds ────────────────────────────────────────────

    [Fact]
    public void Partners_OnlyWhenFourPlay()
    {
        int[] Sides(int players) => [.. Enumerable.Range(1, players).Select(p => H.SideOf(NewGame(players).Board, (Player)p))];
        Assert.Equal([0, 1], Sides(2));
        Assert.Equal([0, 1, 2], Sides(3));
        Assert.Equal([0, 1, 0, 1], Sides(4));
    }

    [Fact]
    public void Partners_MakeSetsTogether_AndBothShowTheirPoints()
    {
        // X takes the last ribbon of a set whose other two the player opposite took; player 2 has a pair that player 4 completes nothing with.
        var (rules, board) = Table([[11], [], [], []], [10], [], [[2], [9], [6], [33]]);
        PlayCard(rules, board, 0, 0);
        Assert.Equal([150, 150, 150, 150], Last(board)); // Kodangko for one side, Ippai for the other
        Assert.Equal([2, 6, 10, 11], H.SideCards(board, P3));
    }

    [Fact]
    public void Three_PlayEachForThemselves()
    {
        var (rules, board) = Table([[11], [], []], [10], [], [[2], [9, 33], [6]]);
        PlayCard(rules, board, 0, 0);
        Assert.Equal([0, 150, 0], Last(board));
        Assert.Equal([0, 150, 0], Totals(board));
    }

    [Fact]
    public void ARound_PlayedByHand_IsCounted_AndTheTotalsLastIntoTheNext()
    {
        var (rules, board) = Table([[4, 12], [32, 47]], [1, 9, 29], [45, 33], [[5], [30]]);
        PlayCard(rules, board, 0, 0);  // the pine; the paulownia turned over stays
        PlayCard(rules, board, 0, 2);  // the full moon; the sake cup stays
        PlayCard(rules, board, 1, 1);  // the curtain: X has pine, plum and cherry
        Assert.Equal([33, 45], Field(board).Order());
        PlayCard(rules, board, 1, Array.IndexOf(Enumerable.Range(0, 24).Select(k => board.GetCount(H.FieldCell(k))).ToArray(), 45));
        Assert.Equal([1, 4, 5, 9, 12], Taken(board, Player.X));
        Assert.Equal([29, 30, 32, 45, 47], Taken(board, Player.O));
        Assert.Equal([300, 0], Totals(board));
        Assert.Equal("X scored 300. Deal the next round", rules.DescribePhase(board, TableGame.ToAct(board)));

        Next(rules, board);
        Assert.Equal([300, 0], Totals(board));
        Assert.Equal(2, board.GetCount(H.RoundNumber));
        Assert.Equal((10, 10, 0), (Hand(board, Player.X).Length, Hand(board, Player.O).Length, Taken(board, Player.X).Length));
    }

    /// <summary>The side with the fewest points deals, and the player after the dealer starts.</summary>
    [Theory]
    [InlineData(2, 1, new[] { 1 }, 1)]
    [InlineData(2, 1, new[] { 2 }, 2)]
    [InlineData(2, 1, new int[0], 2)]
    [InlineData(3, 1, new[] { 1 }, 3)]
    [InlineData(3, 1, new[] { 1, 2 }, 1)]
    [InlineData(3, 2, new[] { 2 }, 1)]
    [InlineData(4, 1, new[] { 1 }, 3)]
    [InlineData(4, 3, new[] { 1 }, 1)]
    [InlineData(4, 4, new[] { 2 }, 2)]
    public void TheLoser_Deals(int players, int lastStarter, int[] scorers, int starts)
    {
        int[][] ippai = [[9, 33], [2, 6, 10]];
        var taken = Enumerable.Range(1, players).Select(p => Array.IndexOf(scorers, p) is var k and >= 0 ? ippai[k] : []).ToArray();
        var (rules, board) = Table([[4], .. Enumerable.Repeat(Array.Empty<int>(), players - 1)], [17], [], taken);
        board.SetCount(H.Starter, lastStarter);
        PlayCard(rules, board, 0, 1);
        Assert.Equal((Player)starts, TableGame.ToAct(board));
        Next(rules, board);
        Assert.Equal((Player)starts, TableGame.ToAct(board));
    }

    [Fact]
    public void Arasi_MayEndTheRoundAtOnce_AndThenNobodyElseScores()
    {
        var (rules, board) = Table([[4, 47], [40, 12]], [1], [], [[5, 9, 29, 41, 45, 33], [2, 6, 10]]);
        PlayCard(rules, board, 0, 0);
        Assert.Equal(["End the round and score 1,000", "Play on"], rules.GetActions(board, Player.X).Select(a => a.Label));
        Assert.Empty(rules.GetValidDestinations(board, H.HandCell(Player.X, 1), Player.X));
        Press(rules, board, H.EndFrom);
        Assert.Equal([1000, 0], Totals(board));
        Assert.All(new[] { H.HandCell(Player.X, 1), H.HandCell(Player.O, 0) }, c => Assert.Equal(PieceType.Queen, board.GetPiece(c)));
    }

    [Fact]
    public void AfterPlayingOn_EverythingCounts_AndTheSameSetDoesNotAskAgain()
    {
        var (rules, board) = Table([[4, 47], [40]], [1], [], [[5, 9, 29, 41, 45, 33], [2, 6, 10]]);
        PlayCard(rules, board, 0, 0);
        Press(rules, board, H.PlayOnFrom);
        Assert.Equal(Player.O, TableGame.ToAct(board));
        PlayCard(rules, board, 0, 0);
        PlayCard(rules, board, 1, 1);
        Assert.Equal([1300, 150], Totals(board)); // Teppo and Arasi, and Kodangko
    }

    [Fact]
    public void AfterPlayingOnWithSevenRibbons_ArasiStillAsks_AndSoDoTheOtherSidesRibbons()
    {
        var (rules, board) = Table([[4, 47, 48], [40, 16], [35]], [2, 1, 45], [], [[5, 9, 29, 41, 6, 10, 14, 18, 22, 26], [], []]);
        rules.ExecuteMove(board, H.HandCell(Player.X, 0), H.FieldCell(0), Player.X);
        Assert.Equal("End the round and score 700", rules.GetActions(board, Player.X)[0].Label);
        Press(rules, board, H.PlayOnFrom);
        Put(board, H.TakenCell(1), 1, Player.X);
        board.UndoMove(H.FieldCell(1));
        PlayCard(rules, board, 0, 0);
        PlayCard(rules, board, 0, 1);
        PlayCard(rules, board, 1, 2);
        Assert.Equal("End the round and score 1,000", rules.GetActions(board, Player.X)[0].Label);

        // Another side is asked for itself, though one has already played on.
        (rules, board) = Table([[47, 48], [3, 4]], [2], [], [[], [6, 10, 14, 18, 22, 26]]);
        board.SetCount(H.Asked, 700);
        PlayCard(rules, board, 0, 1);
        PlayCard(rules, board, 0, 0);
        Assert.Equal(Player.O, TableGame.ToAct(board));
        Assert.Equal(2, rules.GetActions(board, Player.O).Count);
    }

    [Theory]
    [InlineData(0, 1850, true)]
    [InlineData(0, 1849, false)]
    [InlineData(1, 850, true)]
    [InlineData(1, 849, false)]
    [InlineData(2, 4850, true)]
    [InlineData(2, 4849, false)]
    public void TheGame_EndsOnceATargetIsReached(int variant, int before, bool over)
    {
        var (rules, board) = Table([[4], []], [17], [], [[9, 33], []], variant);
        board.SetCount(H.Totals, before);
        PlayCard(rules, board, 0, 1);
        Assert.Equal(over ? GameResult.XWins : GameResult.InProgress, rules.CheckResult(board));
        Assert.Equal(over ? 0 : 1, rules.GetActions(board, TableGame.ToAct(board)).Count);
    }

    [Fact]
    public void LevelAtTheTop_PlaysAnotherRound()
    {
        var (rules, board) = Table([[4], []], [17], [], [[9, 33], [2, 6, 10]]);
        board.SetCount(H.Totals, 1900); board.SetCount(H.Totals + 1, 1900);
        PlayCard(rules, board, 0, 1);
        Assert.Equal([2050, 2050], Totals(board));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
    }

    [Fact]
    public void Partners_WinTogether_AtTheirOwnTotal_NotTwiceIt()
    {
        var (rules, board) = Table([[4], [], [], []], [17], [], [[], [9], [], [33]]);
        board.SetCount(H.Totals + 1, 1200); board.SetCount(H.Totals + 3, 1200);
        PlayCard(rules, board, 0, 1);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));

        (rules, board) = Table([[4], [], [], []], [17], [], [[], [9], [], [33]]);
        board.SetCount(H.Totals + 1, 1850); board.SetCount(H.Totals + 3, 1850);
        PlayCard(rules, board, 0, 1);
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));
        Assert.Equal("O and P4 win. X and P3 0, O and P4 2000.", rules.DescribeResult(board, p => p.ToString()));
    }

    // ── What is seen and said ───────────────────────────────────────

    [Fact]
    public void Hands_ArePrivate_AndThePackIsSecret()
    {
        var (rules, board) = NewGame(4);
        Assert.True(rules.HidesInformation);
        Assert.All(Enumerable.Range(1, 4), p => Assert.True(rules.IsPrivate(H.HandCell((Player)p, 0), PieceType.Pawn)));
        Assert.False(rules.IsPrivate(H.HandCell(P4, 0), PieceType.Queen));
        Assert.False(rules.IsPrivate(H.FieldCell(0), PieceType.Pawn));
        Assert.Equal(Enumerable.Range(H.PackStart, 48), Enumerable.Range(0, board.CellCount).Where(rules.IsSecret));
        Assert.Equal("Hidden card", rules.Label(0, H.Size, Player.X, PieceType.Pawn, 9, false));
        Assert.Equal("Curtain, fifty, March cherry", rules.Label(0, H.Size, Player.X, PieceType.Pawn, 9, true));
    }

    [Fact]
    public void AMove_IsDescribed_WithWhatItTook()
    {
        var (rules, board) = Table([[4, 47], [12]], [1, 5, 9], [6]);
        var before = board.Clone();
        PlayCard(rules, board, 0, 0);
        Assert.Equal("Played the pine plain, taking the pine crane, plum warbler, plum poetry ribbon", rules.Describe(before, board, 0, H.FieldCell(0), Player.X));
        Assert.Equal("Play a card from your hand. You have no sets yet", rules.DescribePhase(board, Player.O));
    }

    // ── Whole games and the computer ────────────────────────────────

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void EveryCard_IsAlwaysSomewhere_AndEveryGameEnds(int players) => Enumerable.Range(1, 30).AsParallel().ForAll(seed =>
    {
        var (rules, board) = NewGame(players, seed: seed, random: seed);
        int moves = 0;
        for (; rules.CheckResult(board) == GameResult.InProgress; moves++)
        {
            Step(rules, board, seed % 2 == 0 ? Difficulty.Easy : Difficulty.Medium);
            var cards = Cards(board, 0, H.StateStart).Concat(Pack(board)).Concat(Cards(board, H.TurnCard, 1));
            Assert.Equal(Enumerable.Range(1, 48), cards.Order());
            Assert.True(moves < 20_000);
        }
        Assert.True(Totals(board).Max() >= 2000);
    });

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Hard_PlaysAWholeGame_AndQuickly(int players)
    {
        double slowest = 0;
        Timing.Within(TimeSpan.FromSeconds(5), () => // under a second alone; the tests run side by side
        {
            var (rules, board) = NewGame(players, variant: 1, seed: players);
            slowest = 0;
            while (rules.CheckResult(board) == GameResult.InProgress)
            {
                var clock = Stopwatch.StartNew();
                Step(rules, board, Difficulty.Hard);
                slowest = Math.Max(slowest, clock.Elapsed.TotalSeconds);
            }
            output.WriteLine($"{players} players: slowest move {slowest:0.00} s, {board.GetCount(H.RoundNumber)} rounds, {string.Join(' ', Totals(board))}");
            return TimeSpan.FromSeconds(slowest);
        });
        Assert.True(slowest < 5, $"took {slowest:0.00} s");
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_DoesNotPeek(Difficulty level) => Enumerable.Range(1, 12).AsParallel().ForAll(seed =>
    {
        var (rules, board) = NewGame(2 + seed % 3, seed: seed);
        for (int k = 0; k < seed; k++) Step(rules, board, Difficulty.Easy);
        var p = TableGame.ToAct(board);
        var hidden = Enumerable.Range(0, H.FieldStart).Where(c => board[c] != p).Concat(Enumerable.Range(H.PackStart, H.Cards)).Where(c => board.GetCount(c) != 0).ToArray();
        var other = board.Clone();
        for (int i = 0; i < hidden.Length; i++) other.SetCount(hidden[i], board.GetCount(hidden[^(i + 1)]));
        Assert.Equal(new H(new Random(5)).ChooseAiMove(board, p, level), new H(new Random(5)).ChooseAiMove(other, p, level));
    });

    [Fact]
    public void Medium_FinishesASet_KeepsOneFromTheOthers_AndLaysWhatNobodyWants()
    {
        int Slot((H Rules, Board Board) t) => t.Rules.ChooseAiMove(t.Board, Player.X, Difficulty.Medium)!.Value / 10000 - 1;
        Assert.Equal(1, Slot(Table([[20, 11, 4], [40]], [17, 10, 1], [], [[2, 6], []])));  // Kodangko, not the pine crane
        Assert.Equal(1, Slot(Table([[20, 11, 16], [40]], [17, 10, 13], [], [[], [2, 6]]))); // denied to player 2
        Assert.Equal(2, Slot(Table([[10, 25, 44], [40]], [17], [], [[], [2, 6, 21, 37]])));  // the plain willow, not what makes a set for them
    }

    [Fact]
    public void Medium_PlaysOn_OnlyWithMoreThanTheEndingBrings()
    {
        int From((H Rules, Board Board) t)
        {
            PlayCard(t.Rules, t.Board, 0, 0);
            return t.Rules.ChooseAiMove(t.Board, Player.X, Difficulty.Medium)!.Value / 10000 - 1;
        }
        int[] fifties = [5, 9, 29, 41, 45];
        Assert.Equal(H.EndFrom, From(Table([[4, 47], [40]], [1], [], [fifties, []])));
        Assert.Equal(H.PlayOnFrom, From(Table([[4, 47], [40]], [1], [], [[.. fifties, 33], []])));            // 300 more for Teppo
        Assert.Equal(H.EndFrom, From(Table([[4, 47], [40]], [1], [], [[.. fifties, 33], [21, 25, 37]])));     // which the others' 300 would undo
        var close = Table([[4, 47], [40]], [1], [], [[.. fifties, 33], []]);
        close.Board.SetCount(H.Totals, 1000);
        Assert.Equal(H.EndFrom, From(close)); // it wins the game
    }

    private static bool Wins(int seed, Difficulty a, Difficulty b)
    {
        // The better level starts every other game.
        var first = seed % 2 == 0 ? Player.X : Player.O;
        var (rules, board) = NewGame(2, seed: seed, random: seed);
        while (rules.CheckResult(board) == GameResult.InProgress) Step(rules, board, TableGame.ToAct(board) == first ? a : b);
        return rules.CheckResult(board) == first.WinFor();
    }

    [Theory]
    [InlineData(Difficulty.Medium, Difficulty.Easy, 200, 130)]
    [InlineData(Difficulty.Hard, Difficulty.Medium, 60, 36)]
    public void EachLevel_BeatsTheOneBelow(Difficulty better, Difficulty worse, int games, int least)
    {
        int won = Enumerable.Range(1, games).AsParallel().Count(seed => Wins(seed, better, worse));
        output.WriteLine($"{better} won {won} of {games} against {worse}");
        Assert.True(won >= least, $"{better} won only {won} of {games}");
    }
}
