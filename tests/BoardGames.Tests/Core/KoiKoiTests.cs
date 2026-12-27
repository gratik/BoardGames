using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using Xunit.Abstractions;
using K = BoardGames.App.Core.Services.KoiKoiRules;

namespace BoardGames.Tests.Core;

/// <summary>Koi-Koi: the cards and their sets, taking, stopping or playing on, rounds and the computer.</summary>
public class KoiKoiTests(ITestOutputHelper output)
{
    private static (K Rules, Board Board) NewGame(int variant = 0, int seed = 7, int random = 1)
    {
        var rules = new K(new Random(random));
        var board = new Board(new BoardConfiguration(K.Size, K.Size) { Players = 2, Variant = variant });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, TableGame.DealFrom + seed, TableGame.TurnCellOf(board), Player.X);
        return (rules, board);
    }

    private static void Put(Board board, int cell, int card, Player owner = Player.None)
    {
        board.MakeMove(cell, owner, PieceType.Pawn);
        board.SetCount(cell, card);
    }

    /// <summary>A round in progress with just these cards, X to play.</summary>
    private static (K Rules, Board Board) Table(int[] x, int[] o, int[] field, int[] pack, int[]? xTaken = null, int[]? oTaken = null, int variant = 0)
    {
        var (rules, board) = NewGame(variant);
        for (int i = 0; i < K.StateStart; i++) board.UndoMove(i);
        for (int i = 0; i < K.Cards; i++) board.UndoMove(K.PackStart + i);
        for (int k = 0; k < x.Length; k++) Put(board, K.HandCell(Player.X, k), x[k], Player.X);
        for (int k = 0; k < o.Length; k++) Put(board, K.HandCell(Player.O, k), o[k], Player.O);
        for (int k = 0; k < field.Length; k++) Put(board, K.FieldCell(k), field[k]);
        for (int k = 0; k < pack.Length; k++) Put(board, K.PackStart + k, pack[k]);
        foreach (int c in xTaken ?? []) Put(board, K.TakenCell(Player.X, c), c, Player.X);
        foreach (int c in oTaken ?? []) Put(board, K.TakenCell(Player.O, c), c, Player.O);
        board.SetCount(K.PackCount, pack.Length);
        board.SetCount(K.Awaited, K.AwaitHand);
        board.MakeMove(TableGame.TurnCellOf(board), Player.X, PieceType.None);
        return (rules, board);
    }

    private static int[] Cards(Board board, int start, int many) => [.. Enumerable.Range(start, many).Select(board.GetCount).Where(c => c != 0)];
    private static int[] Hand(Board board, Player p) => Cards(board, K.HandCell(p, 0), 8);
    private static int[] Taken(Board board, Player p) => Cards(board, K.TakenCell(p, 1), K.Cards);
    private static int[] Field(Board board) => Cards(board, K.FieldStart, K.FieldSlots);
    private static int[] Pack(Board board) => Cards(board, K.PackStart, K.Cards);

    private static void PlayCard(K rules, Board board, Player p, int slot, int field) => rules.ExecuteMove(board, K.HandCell(p, slot), K.FieldCell(field), p);
    private static void Press(K rules, Board board, int from) => rules.ExecuteMove(board, from, TableGame.TurnCellOf(board), TableGame.ToAct(board));

    // ── The cards and the deal ──────────────────────────────────────

    [Fact]
    public void ThePack_HasFourCardsAMonth_OfTheRightKinds()
    {
        Assert.Equal(Enumerable.Range(1, 48), K.CardTable.Select(c => c.Card));
        Assert.All(K.CardTable.GroupBy(c => c.Month), m => Assert.Equal(4, m.Count()));
        Assert.All(K.CardTable, c => Assert.Equal(K.CardTable[(K.MonthOf(c.Card) - 1) * 4].Month, c.Month));
        int Of(string kind) => K.CardTable.Count(c => c.Kind == kind);
        Assert.Equal([5, 9, 3, 3, 4, 24], new[] { "bright", "animal", "poetry", "blue", "red", "plain" }.Select(Of));
        Assert.Equal(["Curtain", "Butterflies", "Boar", "Full moon", "Sake cup", "Deer", "Rain man"],
            new[] { K.Curtain, K.Butterflies, K.Boar, K.FullMoon, K.SakeCup, K.Deer, K.RainMan }.Select(c => K.CardTable[c - 1].Name));
    }

    [Fact]
    public void TheDeal_IsEightEachAndEightUp_DecidedByTheSeed()
    {
        var (_, a) = NewGame(seed: 123);
        Assert.Equal([8, 8, 8, 24], new[] { Hand(a, Player.X).Length, Hand(a, Player.O).Length, Field(a).Length, Pack(a).Length });
        Assert.Equal(Enumerable.Range(1, 48), Hand(a, Player.X).Concat(Hand(a, Player.O)).Concat(Field(a)).Concat(Pack(a)).Order());
        Assert.Equal(24, a.GetCount(K.PackCount));
        Assert.Equal(Player.X, TableGame.ToAct(a));
        Assert.Equal(Pack(a), Pack(NewGame(seed: 123, random: 9).Board));
        Assert.NotEqual(Pack(a), Pack(NewGame(seed: 124).Board));
    }

    [Fact]
    public void TheField_NeverStartsWithAWholeMonth() =>
        Assert.All(Enumerable.Range(0, 2000).AsParallel().Select(seed => Field(NewGame(seed: seed).Board)), f => Assert.All(f.GroupBy(K.MonthOf), m => Assert.True(m.Count() < 4)));

    // ── The sets ────────────────────────────────────────────────────

    [Theory]
    [InlineData(new[] { 1, 9, 29, 41, 45 }, "Five brights 10")]
    [InlineData(new[] { 1, 9, 29, 45 }, "Four brights 8")]
    [InlineData(new[] { 1, 9, 29, 41 }, "Four brights 7")]
    [InlineData(new[] { 1, 29, 45 }, "Three brights 5")]
    [InlineData(new[] { 1, 9, 41 }, "")] // the rain man spoils three
    [InlineData(new[] { 1, 9 }, "")]
    [InlineData(new[] { 21, 25, 37 }, "Boar, deer and butterflies 5")]
    [InlineData(new[] { 2, 6, 10 }, "Three poetry ribbons 5")]
    [InlineData(new[] { 22, 34, 38 }, "Three blue ribbons 5")]
    [InlineData(new[] { 14, 18, 26 }, "")] // plain red ribbons make no set of three
    [InlineData(new[] { 9, 33 }, "Cherry viewing 5")]
    [InlineData(new[] { 29, 33 }, "Moon viewing 5")]
    [InlineData(new[] { 5, 13, 17, 30 }, "")]
    [InlineData(new[] { 5, 13, 17, 30, 42 }, "Five animals 1")]
    [InlineData(new[] { 5, 13, 17, 30, 33, 42 }, "6 animals 2")]
    [InlineData(new[] { 2, 14, 18, 26, 43 }, "Five ribbons 1")]
    [InlineData(new[] { 2, 6, 10, 14, 18, 26 }, "Three poetry ribbons 5, 6 ribbons 2")]
    [InlineData(new[] { 3, 4, 7, 8, 11, 12, 15, 16, 44 }, "")]
    [InlineData(new[] { 3, 4, 7, 8, 11, 12, 15, 16, 44, 48 }, "Ten plains 1")]
    [InlineData(new[] { 3, 4, 7, 8, 11, 12, 15, 16, 44, 46, 47, 48 }, "12 plains 3")]
    [InlineData(new[] { 9, 29, 33, 45 }, "Three brights 5, Cherry viewing 5, Moon viewing 5")]
    public void TheSets_AndNothingElse_AreFound(int[] cards, string expected) =>
        Assert.Equal(expected, string.Join(", ", K.SetsIn(cards).Select(s => $"{s.Name} {s.Points}")));

    // ── Taking ──────────────────────────────────────────────────────

    [Fact]
    public void OneMatch_IsTaken_AndTheTurnPasses()
    {
        var (rules, board) = Table([4, 47], [40], [1, 5], [9]);
        Assert.Equal([K.FieldCell(0)], rules.GetValidDestinations(board, K.HandCell(Player.X, 0), Player.X));
        PlayCard(rules, board, Player.X, 0, 0);
        Assert.Equal([1, 4], Taken(board, Player.X));
        Assert.Equal([9, 5], Field(board)); // the card turned over fills the first gap
        Assert.Equal([47], Hand(board, Player.X));
        Assert.Equal(Player.O, TableGame.ToAct(board));
    }

    [Theory]
    [InlineData(0, new[] { 1, 4 }, new[] { 9, 2, 5 })]
    [InlineData(1, new[] { 2, 4 }, new[] { 1, 9, 5 })]
    public void OfTwoMatches_ThePlayerTakesTheOneChosen(int chosen, int[] taken, int[] left)
    {
        var (rules, board) = Table([4, 47], [40], [1, 2, 5], [9]);
        Assert.Equal([K.FieldCell(0), K.FieldCell(1)], rules.GetValidDestinations(board, K.HandCell(Player.X, 0), Player.X));
        PlayCard(rules, board, Player.X, 0, chosen);
        Assert.Equal(taken, Taken(board, Player.X));
        Assert.Equal(left, Field(board));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void ThreeMatches_AreAllTaken_WhicheverIsClicked(int clicked)
    {
        var (rules, board) = Table([4, 47], [40], [1, 2, 5, 3], [9]);
        PlayCard(rules, board, Player.X, 0, clicked);
        Assert.Equal([1, 2, 3, 4], Taken(board, Player.X));
        Assert.Equal([9, 5], Field(board));
    }

    [Fact]
    public void WithNoMatch_TheCardJoinsTheField_AndACardThatMatchesCanNot()
    {
        var (rules, board) = Table([4, 47], [40], [5, 9], [13]);
        Assert.Equal([K.FieldCell(2)], rules.GetValidDestinations(board, K.HandCell(Player.X, 0), Player.X));
        PlayCard(rules, board, Player.X, 0, 2);
        Assert.Equal([5, 9, 4, 13], Field(board));
        Assert.Empty(Taken(board, Player.X));
        (rules, board) = Table([4], [40], [1], [13]);
        Assert.Throws<InvalidOperationException>(() => PlayCard(rules, board, Player.X, 0, 1));
        Assert.Throws<InvalidOperationException>(() => rules.ExecuteMove(board, K.HandCell(Player.O, 0), K.FieldCell(1), Player.O));
    }

    [Theory]
    [InlineData(new[] { 9, 13 }, new[] { 9, 12 }, new[] { 47, 13 })]
    [InlineData(new[] { 9, 10, 11, 13 }, new[] { 9, 10, 11, 12 }, new[] { 47, 13 })]
    public void TheCardTurnedOver_TakesOneOrThree_OfItself(int[] field, int[] taken, int[] left)
    {
        var (rules, board) = Table([47, 1], [40], field, [12, 20]);
        PlayCard(rules, board, Player.X, 0, field.Length);
        Assert.Equal(taken, Taken(board, Player.X));
        Assert.Equal(left.Order(), Field(board).Order());
        Assert.Equal([20], Pack(board));
        Assert.Equal(Player.O, TableGame.ToAct(board));
    }

    [Fact]
    public void TheCardTurnedOver_LetsThePlayerChooseBetweenTwo()
    {
        var (rules, board) = Table([47, 1], [40], [9, 10], [12]);
        PlayCard(rules, board, Player.X, 0, 2);
        Assert.Equal(Player.X, TableGame.ToAct(board));
        Assert.Equal(12, board.GetCount(K.TurnCard));
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X));
        Assert.Equal([K.FieldCell(0), K.FieldCell(1)], rules.GetValidDestinations(board, -1, Player.X));
        rules.ExecuteMove(board, -1, K.FieldCell(1), Player.X);
        Assert.Equal([10, 12], Taken(board, Player.X));
        Assert.Equal([9, 47], Field(board));
        Assert.Equal(0, board.GetCount(K.TurnCard));
        Assert.Equal(Player.O, TableGame.ToAct(board));
    }

    // ── Stopping or playing on ──────────────────────────────────────

    [Fact]
    public void ASet_LetsYouStop_AndScoreIt()
    {
        var (rules, board) = Table([36, 47], [40], [33], [13], xTaken: [9]);
        PlayCard(rules, board, Player.X, 0, 0);
        Assert.Equal(["Stop and score 5", "Koi-koi!"], rules.GetActions(board, Player.X).Select(a => a.Label));
        Press(rules, board, K.StopFrom);
        Assert.Equal([5, 0], new[] { rules.ScoreOf(board, Player.X), rules.ScoreOf(board, Player.O) });
        Assert.Equal([1, 5], new[] { board.GetCount(K.LastScorer), board.GetCount(K.LastPoints) });
        // The cards left in the hands are laid open.
        Assert.Equal([PieceType.Queen, PieceType.Queen], new[] { board.GetPiece(K.HandCell(Player.X, 1)), board.GetPiece(K.HandCell(Player.O, 0)) });
        Assert.False(rules.IsPrivate(K.HandCell(Player.O, 0), board.GetPiece(K.HandCell(Player.O, 0))));
    }

    [Fact]
    public void AfterKoiKoi_OnlyABetterHaul_LetsYouStop()
    {
        var (rules, board) = Table([36, 47, 32], [40, 28], [33, 29], [13, 17, 14, 21], xTaken: [9]);
        PlayCard(rules, board, Player.X, 0, 0);          // cherry viewing, 5
        Press(rules, board, K.KoiFrom);
        Assert.Equal([5, 1], new[] { board.GetCount(K.XThreshold), board.GetCount(K.XKoi) });
        PlayCard(rules, board, Player.O, 0, 2);
        PlayCard(rules, board, Player.X, 1, 4);          // nothing new, though 14 takes 13
        Assert.Equal([13, 14], Taken(board, Player.X).Intersect([13, 14]));
        Assert.Equal(Player.O, TableGame.ToAct(board));
        PlayCard(rules, board, Player.O, 1, 0);
        PlayCard(rules, board, Player.X, 2, 1);          // moon viewing as well, 10, with the last card
        Assert.Equal(20, rules.ScoreOf(board, Player.X));
    }

    [Theory]
    [InlineData(new[] { 9, 33 }, false, 5)]
    [InlineData(new[] { 9, 33, 3, 4, 7, 8, 11, 12, 15, 16, 19, 20 }, false, 6)]
    [InlineData(new[] { 1, 9, 29, 41 }, false, 14)]
    [InlineData(new[] { 9, 33 }, true, 10)]
    [InlineData(new[] { 1, 9, 29, 41 }, true, 28)]
    public void SevenOrMore_IsDoubled_AndSoIsStoppingAnotherPlayersKoiKoi(int[] taken, bool called, int expected)
    {
        var (rules, board) = Table([36], [40], [], [], xTaken: taken);
        if (called) board.SetCount(K.OKoi, 1);
        board.SetCount(K.XKoi, 1); // one's own call doubles nothing
        Assert.Equal(expected, K.StoppingPoints(board, Player.X));
        board.SetCount(K.Awaited, K.AwaitStop);
        Press(rules, board, K.StopFrom);
        Assert.Equal(expected, rules.ScoreOf(board, Player.X));
    }

    [Fact]
    public void WhenTheHandsRunOut_NobodyScores_UnlessTheLastCardMadeASet()
    {
        // X called koi-koi on 5 and never bettered it.
        var (rules, board) = Table([47], [], [], [13], xTaken: [9, 33]);
        board.SetCount(K.XThreshold, 5);
        board.SetCount(K.RoundStarter, (int)Player.O);
        PlayCard(rules, board, Player.X, 0, 0);
        Assert.Equal([0, 0, 0], new[] { rules.ScoreOf(board, Player.X), board.GetCount(K.LastScorer), board.GetCount(K.LastPoints) });
        Assert.Equal(Player.O, TableGame.ToAct(board)); // who started starts again
        // The last card of the hand makes the set: scored without asking.
        (rules, board) = Table([36], [], [33], [13], xTaken: [9]);
        PlayCard(rules, board, Player.X, 0, 0);
        Assert.Equal(5, rules.ScoreOf(board, Player.X));
    }

    // ── Rounds ──────────────────────────────────────────────────────

    [Fact]
    public void TheScorer_DealsAndStartsTheNextRound()
    {
        var (rules, board) = Table([36, 47], [40], [33], [13], xTaken: [9]);
        board.SetCount(K.RoundStarter, (int)Player.O);
        PlayCard(rules, board, Player.X, 0, 0);
        Press(rules, board, K.StopFrom);
        var next = Assert.Single(rules.GetActions(board, Player.X));
        Assert.Equal("Deal the next round", next.Label);
        Assert.Equal([0], rules.GetValidDestinations(board, next.From, Player.X)); // the button shows a number drawn earlier
        Assert.True(rules.IsLegalAction(board, K.NextFrom + 5, 0, Player.X));
        Assert.False(rules.IsLegalAction(board, K.NextFrom + 80_000, 0, Player.X));
        rules.ExecuteMove(board, K.NextFrom + 5, 0, Player.X);
        Assert.Equal([8, 8, 8, 24, 2], new[] { Hand(board, Player.X).Length, Hand(board, Player.O).Length, Field(board).Length, Pack(board).Length, board.GetCount(K.RoundNumber) });
        Assert.Empty(Taken(board, Player.X));
        Assert.Equal(5, rules.ScoreOf(board, Player.X));
        Assert.Equal(Player.X, TableGame.ToAct(board));
    }

    [Theory]
    [InlineData(new[] { 1, 2, 3, 4, 5, 9, 13, 17 }, true)]
    [InlineData(new[] { 1, 2, 5, 6, 9, 10, 13, 14 }, true)]
    [InlineData(new[] { 1, 2, 3, 5, 6, 9, 10, 13 }, false)]
    [InlineData(new[] { 1, 2, 5, 6, 9, 10, 13, 17 }, false)]
    public void FourOfAMonth_OrFourPairs_AreSpecial(int[] hand, bool special) => Assert.Equal(special, K.SpecialHand(hand));

    [Fact]
    public void ASpecialHand_EndsTheRoundAtOnce_WithSixPoints_ButTwoCancelOut()
    {
        foreach (int seed in new[] { SeedForX, SeedForO, SeedForBoth })
        {
            var (rules, board) = NewGame(seed: seed);
            bool x = K.SpecialHand(Hand(board, Player.X)), o = K.SpecialHand(Hand(board, Player.O));
            Assert.Equal(seed != SeedForO, x);
            Assert.Equal(seed != SeedForX, o);
            Assert.Equal([x && !o ? 6 : 0, o && !x ? 6 : 0], new[] { rules.ScoreOf(board, Player.X), rules.ScoreOf(board, Player.O) });
            Assert.Equal(x && o ? 0 : 6, board.GetCount(K.LastPoints));
            Assert.Equal(K.AwaitNext, board.GetCount(K.Awaited));
            Assert.Equal(o && !x ? Player.O : Player.X, TableGame.ToAct(board));
        }
    }

    private const int SeedForX = 19, SeedForO = 815, SeedForBoth = 38440;

    [Theory]
    [InlineData(0, 6)]
    [InlineData(1, 3)]
    [InlineData(2, 12)]
    public void TheGame_EndsAfterItsLastRound_AndNotBefore(int variant, int rounds)
    {
        foreach (var (round, theirs, result) in new[] { (rounds - 1, 0, GameResult.InProgress), (rounds, 4, GameResult.XWins), (rounds, 5, GameResult.Draw), (rounds, 6, GameResult.OWins) })
        {
            var (rules, board) = Table([36], [40], [], [], xTaken: [9, 33], variant: variant);
            board.SetCount(K.RoundNumber, round);
            board.SetCount(K.OTotal, theirs);
            board.SetCount(K.Awaited, K.AwaitStop);
            Press(rules, board, K.StopFrom);
            Assert.Equal(result, rules.CheckResult(board));
        }
    }

    // ── What each player sees ───────────────────────────────────────

    [Fact]
    public void Hands_ArePrivate_AndThePackIsSecret()
    {
        var (rules, board) = NewGame();
        Assert.True(rules.HidesInformation);
        var hidden = Enumerable.Range(0, board.CellCount).Where(i => rules.IsPrivate(i, PieceType.Pawn));
        Assert.Equal(Enumerable.Range(0, 8).Concat(Enumerable.Range(K.XHandStart, 8)), hidden);
        Assert.Equal(Enumerable.Range(K.PackStart, 48), Enumerable.Range(0, board.CellCount).Where(rules.IsSecret));
        Assert.Equal("Crane, bright, January pine", rules.Label(0, K.Size, Player.O, PieceType.Pawn, 1, true));
        Assert.Equal("Hidden card", rules.Label(0, K.Size, Player.O, PieceType.Pawn, 0, false));
    }

    [Fact]
    public void AMove_IsDescribed_WithWhatItTook()
    {
        var (rules, board) = Table([36, 47], [40], [33, 9], [12], xTaken: [29]);
        var before = board.Clone();
        PlayCard(rules, board, Player.X, 0, 0);
        Assert.Equal("Played the chrysanthemum plain, taking the cherry curtain, cherry plain, chrysanthemum sake cup",
            rules.Describe(before, board, K.HandCell(Player.X, 0), K.FieldCell(0), Player.X));
        Assert.Equal("Cherry viewing (5), Moon viewing (5). Stopping would score 20", rules.DescribePhase(board, Player.X));
    }

    // ── The computer ────────────────────────────────────────────────

    private static void Step(K rules, Board board, Difficulty level)
    {
        var p = TableGame.ToAct(board);
        int move = rules.ChooseAiMove(board, p, level)!.Value;
        rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
    }

    /// <summary>X's points less O's after a whole game.</summary>
    private static int Lead(int seed, Difficulty x, Difficulty o, int variant = 0)
    {
        var (rules, board) = NewGame(variant, seed, seed);
        for (int k = 0; k < 2000 && rules.CheckResult(board) == GameResult.InProgress; k++) Step(rules, board, TableGame.ToAct(board) == Player.X ? x : o);
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
        return rules.ScoreOf(board, Player.X) - rules.ScoreOf(board, Player.O);
    }

    [Fact]
    public void EveryCard_IsAlwaysSomewhere() => Enumerable.Range(1, 50).AsParallel().ForAll(seed =>
    {
        var (rules, board) = NewGame(seed % 3, seed, seed);
        for (int k = 0; k < 2000 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            Step(rules, board, k % 2 == 0 ? Difficulty.Easy : Difficulty.Medium);
            var all = Hand(board, Player.X).Concat(Hand(board, Player.O)).Concat(Field(board)).Concat(Pack(board))
                .Concat(Taken(board, Player.X)).Concat(Taken(board, Player.O)).Concat(Cards(board, K.TurnCard, 1));
            Assert.Equal(Enumerable.Range(1, 48), all.Order());
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
    });

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_DoesNotPeek(Difficulty level) => Enumerable.Range(1, 12).AsParallel().ForAll(seed =>
    {
        var (rules, board) = NewGame(seed: seed);
        for (int k = 0; k < seed && board.GetCount(K.Awaited) != K.AwaitNext; k++) Step(rules, board, Difficulty.Medium);
        if (board.GetCount(K.Awaited) == K.AwaitNext) return;
        var p = TableGame.ToAct(board);
        // The same table to look at, with the other hand and the pack shuffled together.
        var other = board.Clone();
        var cells = Enumerable.Range(0, 8).Select(k => K.HandCell(p.Next(), k)).Concat(Enumerable.Range(K.PackStart, 48)).Where(c => board.GetCount(c) != 0).ToArray();
        var cards = cells.Select(board.GetCount).ToArray();
        new Random(seed).Shuffle(cards);
        for (int i = 0; i < cells.Length; i++) other.SetCount(cells[i], cards[i]);
        Assert.NotEqual(Pack(board), Pack(other));
        Assert.Equal(new K(new Random(5)).ChooseAiMove(board, p, level), new K(new Random(5)).ChooseAiMove(other, p, level));
    });

    [Fact]
    public void Medium_TakesTheBetterOfTwo_AndPlaysOnOnlyWithLittleToLose()
    {
        var (rules, board) = Table([4, 47], [40], [3, 1], [13]); // the plain or the crane
        Assert.Equal(K.FieldCell(1), rules.ChooseAiMove(board, Player.X, Difficulty.Medium)!.Value % 10000);

        (rules, board) = Table([4, 7, 13, 47], [40], [], [], xTaken: [2, 14, 18, 26, 43]);
        board.SetCount(K.Awaited, K.AwaitStop);
        int Choice() => rules.ChooseAiMove(board, Player.X, Difficulty.Medium)!.Value / 10000 - 1;
        Assert.Equal(K.KoiFrom, Choice());                                  // 1 point, four cards left
        Put(board, K.TakenCell(Player.O, 9), 9, Player.O);
        Assert.Equal(K.StopFrom, Choice());                                 // the other player lacks only the sake cup
        board.UndoMove(K.TakenCell(Player.O, 9));
        board.UndoMove(K.HandCell(Player.X, 3));
        Assert.Equal(K.StopFrom, Choice());                                 // three cards left
    }

    [Fact]
    public void EachLevel_BeatsTheOneBelow()
    {
        var easy = Enumerable.Range(1, 200).AsParallel().Select(s => s % 2 == 0 ? Lead(s, Difficulty.Medium, Difficulty.Easy) : -Lead(s, Difficulty.Easy, Difficulty.Medium)).ToList();
        var medium = Enumerable.Range(1, 40).AsParallel().Select(s => s % 2 == 0 ? Lead(s, Difficulty.Hard, Difficulty.Medium) : -Lead(s, Difficulty.Medium, Difficulty.Hard)).ToList();
        output.WriteLine($"Medium won {easy.Count(d => d > 0)} of 200 against Easy, by {easy.Average():0.0} points. Hard won {medium.Count(d => d > 0)} of 40 against Medium, by {medium.Average():0.0}.");
        Assert.True(easy.Count(d => d > 0) >= 120);
        Assert.True(medium.Count(d => d > 0) >= 21 && medium.Average() > 2);
    }

    [Fact]
    public void TheHardComputer_IsQuick()
    {
        double slowest = 0;
        Timing.Within(TimeSpan.FromSeconds(5), () =>
        {
            var (rules, board) = NewGame(seed: 3);
            slowest = 0;
            for (int k = 0; k < 12 && board.GetCount(K.Awaited) != K.AwaitNext; k++)
            {
                var clock = Stopwatch.StartNew();
                Step(rules, board, Difficulty.Hard);
                slowest = Math.Max(slowest, clock.Elapsed.TotalSeconds);
            }
            output.WriteLine($"Slowest move: {slowest:0.00} s");
            return TimeSpan.FromSeconds(slowest);
        });
        Assert.True(slowest < 5); // it takes well under a second alone; the tests run side by side
    }

    [Theory]
    [InlineData(new[] { 3, 4, 7, 8, 11, 12, 15, 16, 33, 44 }, 0, "")]
    [InlineData(new[] { 3, 4, 7, 8, 11, 12, 15, 16, 33, 44 }, K.SakeIsPlain, "Ten plains 1")]
    [InlineData(new[] { 9, 29, 33, 45 }, K.NoViewing, "Three brights 5")]
    public void HouseRules_ChangeTheSets(int[] cards, int variant, string expected) =>
        Assert.Equal(expected, string.Join(", ", K.SetsIn(cards, variant).Select(s => $"{s.Name} {s.Points}")));

    [Fact]
    public void AHouseRule_GivesTheStarterAPoint_WhenNobodyScores()
    {
        var (rules, board) = Table([47], [], [], [13], variant: K.StarterPoint);
        board.SetCount(K.RoundStarter, (int)Player.O);
        PlayCard(rules, board, Player.X, 0, 0);
        Assert.Equal((0, 1), (rules.ScoreOf(board, Player.X), rules.ScoreOf(board, Player.O)));
    }
}
