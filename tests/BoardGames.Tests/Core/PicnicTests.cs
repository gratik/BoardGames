using System;
using System.Collections.Generic;
using System.Linq;
using static BoardGames.App.Core.Services.PicnicRules;
using P = BoardGames.App.Core.Services.PicnicRules;

namespace BoardGames.Tests.Core;

/// <summary>Picnic: the deal, picking and passing, the basket, each card's points, secrecy and the computer.</summary>
public class PicnicTests
{
    private static (P Rules, Board Board) NewGame(int players = 3, int seed = 7)
    {
        var rules = new P(new Random(1));
        var board = new Board(new BoardConfiguration(P.Size, P.Size) { Players = players });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, P.DealFrom + seed, board.CellCount - 1, Player.X);
        return (rules, board);
    }

    private static List<int> Row(Board b, int first, int room) => [.. Enumerable.Range(first, room).Select(b.GetCount).Where(c => c > 0)];
    private static List<int> Hand(Board b, Player p) => Row(b, P.HandCell(p, 0), P.HandRoom);
    private static List<int> Table(Board b, Player p) => Row(b, P.TableCell(p, 0), P.Room(p));

    private static void Give(Board b, Player p, params int[] cards)
    {
        for (int k = 0; k < P.HandRoom; k++)
        {
            b.UndoMove(P.HandCell(p, k));
            if (k < cards.Length) { b.MakeMove(P.HandCell(p, k), p, PieceType.Pawn); b.SetCount(P.HandCell(p, k), cards[k]); }
        }
    }

    [Theory, InlineData(2, 10), InlineData(3, 9), InlineData(4, 8), InlineData(5, 7)]
    public void TheDeal(int players, int each)
    {
        var (rules, board) = NewGame(players);
        Assert.Equal(108, P.PackOf(P.Usual).Sum());
        foreach (var p in PlayerTurns.InPlay(players)) Assert.Equal(each, Hand(board, p).Count);
        Assert.True(rules.IsSecret(P.Deck) && rules.IsPrivate(P.HandCell(Player.X, 0), PieceType.Pawn) && rules.IsPrivate(P.PickCell(Player.X, 0), PieceType.Pawn) && !rules.IsPrivate(P.TableCell(Player.X, 0), PieceType.Queen));
    }

    private static Board Undealt(int variant, int players)
    {
        var board = new Board(new BoardConfiguration(P.Size, P.Size) { Players = players, Variant = variant });
        new P().InitializeBoard(board);
        return board;
    }

    /// <summary>Plays with the computer until the round, or the game, is over.</summary>
    private static void PlayRound(P rules, Board board, Difficulty level = Difficulty.Medium)
    {
        for (int k = 0; board.GetCount(P.PauseCell) == 0 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            Assert.True(k < 200);
            var p = P.ToAct(board);
            int move = rules.ChooseAiMove(board, p, level)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
        }
    }

    [Fact]
    public void NewDealsOfThePartyMenus_AreNumberedApart()
    {
        for (int variant = 0; variant < Variants.Length; variant++)
            foreach (int players in PlayerCounts)
            {
                var rules = new P(new Random(variant));
                var board = Undealt(variant, players);
                bool party = variant > 0 && players < 6;
                int button = Assert.Single(rules.GetActions(board, Player.X)).From, computer = rules.ChooseAiMove(board, Player.X, Difficulty.Easy)!.Value / 10000 - 1;
                foreach (int from in new[] { button, computer })
                {
                    if (party) Assert.InRange(from, 210_000, 214_499); else Assert.InRange(from, 100_000, 189_999);
                    Assert.Equal([575], rules.GetValidDestinations(board, from, Player.X));
                }
                Assert.Empty(rules.GetValidDestinations(board, 99_999, Player.X));
                Assert.Empty(rules.GetValidDestinations(board, 214_500, Player.X));
                rules.ExecuteMove(board, button, 575, Player.X);
                Assert.Equal(party ? 2 : 0, board.GetCount(P.FreshCell));
                Assert.Equal((party ? new[] { 10, 10, 9, 9 } : [10, 9, 8, 7, 8])[players - 2], Hand(board, Player.X).Count);
                Assert.All(PlayerTurns.InPlay(players), p => Assert.Equal(Hand(board, Player.X).Count, Hand(board, p).Count));
                Assert.InRange((214_499 + 1) * 10_000L + 575, 0, int.MaxValue);
            }
    }

    [Theory]
    [InlineData(1, 100_000, false), InlineData(1, 190_000, true), InlineData(1, 210_000, true)]
    [InlineData(5, 100_000, false), InlineData(5, 190_000, true), InlineData(5, 210_000, true)]
    [InlineData(8, 100_000, false), InlineData(8, 190_000, true), InlineData(8, 210_000, true)]
    [InlineData(0, 100_000, false), InlineData(0, 190_000, false), InlineData(0, 210_000, false)]
    public void OnlyNewPartyDeals_BringTheUsedCardsBack(int variant, int deals, bool back)
    {
        foreach (int players in new[] { 2, 3, 4, 5 })
        {
            var rules = new P(new Random(1));
            var board = Undealt(variant, players);
            rules.ExecuteMove(board, deals + 3, 575, Player.X);
            // Cards in the hands and the pack at the start of each round, and those kept for the end.
            List<int> InPlay() => [.. Row(board, Deck, 128), .. PlayerTurns.InPlay(players).SelectMany(p => Hand(board, p))];
            var first = InPlay();
            int plain = first.Count(c => !IsDessert(c)), kept = 0;
            Assert.Equal((deals == 210_000 && variant > 0 ? new[] { 10, 10, 9, 9 } : [10, 9, 8, 7])[players - 2], Hand(board, Player.X).Count);
            for (int round = 1; ; round++)
            {
                var now = InPlay();
                int used = Enumerable.Range(1, P.Kinds).Where(c => !IsDessert(c)).Sum(c => board.GetCount(P.UsedCell(c)));
                Assert.Equal(plain - used, now.Count(c => !IsDessert(c)));
                // A shopping list lays a card more than was dealt.
                if (back) Assert.Equal(0, used); else Assert.True(used >= (round - 1) * players * HandSize(players) - kept);
                if (back) Assert.Equal(new[] { 5, 8, 10 }[round - 1], now.Count(IsDessert) + kept);
                if (round == 3) break;
                PlayRound(rules, board);
                kept += PlayerTurns.InPlay(players).SelectMany(p => Table(board, p)).Count(c => IsDessert(c) && c < Copy);
                rules.ExecuteMove(board, P.NextFrom, 0, Player.X);
            }
        }
    }

    [Theory, InlineData(3, 3, 190_123), InlineData(7, 4, 210_123), InlineData(8, 2, 210_123), InlineData(8, 5, 190_123), InlineData(8, 5, 210_123)]
    public void ANewDealReplaysTheSame(int variant, int players, int deal)
    {
        var rules = new P(new Random(3));
        var board = Undealt(variant, players);
        var moves = new List<(int From, int To, Player By)> { (deal, 575, Player.X) };
        rules.ExecuteMove(board, deal, 575, Player.X);
        while (rules.CheckResult(board) == GameResult.InProgress)
        {
            Assert.True(moves.Count < 500);
            var p = P.ToAct(board);
            int move = rules.ChooseAiMove(board, p, Difficulty.Medium)!.Value;
            moves.Add((move / 10000 - 1, move % 10000, p));
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
        }
        var again = Undealt(variant, players);
        var others = new P(new Random(91));
        foreach (var (from, to, by) in moves) others.ExecuteMove(again, from, to, by);
        Assert.Equal(Enumerable.Range(0, 576).Select(i => (board[i], board.GetCount(i))), Enumerable.Range(0, 576).Select(i => (again[i], again.GetCount(i))));
        Assert.Equal(deal >= 210_000 ? 2 : 1, board.GetCount(P.FreshCell));
        Assert.True(rules.IsSecret(P.ShuffleCell));
    }

    [Theory, InlineData(Difficulty.Easy), InlineData(Difficulty.Medium), InlineData(Difficulty.Hard)]
    public void InALaterRound_TheComputerDoesNotKnowTheNewCards(Difficulty level)
    {
        foreach (int variant in new[] { 1, 2, 5, 6, 8 })
        {
            var rules = new P(new Random(1)) { SimulationCount = 12 };
            var board = Undealt(variant, 3);
            rules.ExecuteMove(board, P.PartyFrom + variant, 575, Player.X);
            PlayRound(rules, board);
            rules.ExecuteMove(board, P.NextFrom, 0, Player.X);
            var other = board.Clone();
            int[] hidden = [.. Enumerable.Range(0, HandSize(board)).SelectMany(k => new[] { P.HandCell(Player.O, k), P.HandCell(Player.P3, k) }), .. Enumerable.Range(Deck, board.GetCount(P.DeckCount))];
            for (int i = 0; i < hidden.Length; i++) other.SetCount(hidden[i], board.GetCount(hidden[^(i + 1)]));
            other.SetCount(P.ShuffleCell, 77);
            Assert.NotEqual(Hand(board, Player.O), Hand(other, Player.O));
            Assert.Equal(new P(new Random(5)) { SimulationCount = 12 }.ChooseAiMove(board, Player.X, level), new P(new Random(5)) { SimulationCount = 12 }.ChooseAiMove(other, Player.X, level));
        }
    }

    [Fact]
    public void PicksStayHidden_UntilAllHavePicked_ThenHandsGoRound()
    {
        var (rules, board) = NewGame(3);
        var hands = PlayerTurns.InPlay(3).Select(p => Hand(board, p)).ToList();
        rules.ExecuteMove(board, -1, P.HandCell(Player.X, 0), Player.X);
        Assert.Empty(Table(board, Player.X));
        Assert.Equal(PieceType.Pawn, board.GetPiece(P.PickCell(Player.X, 0)));
        rules.ExecuteMove(board, -1, P.HandCell(Player.O, 0), Player.O);
        rules.ExecuteMove(board, -1, P.HandCell(Player.P3, 0), Player.P3);
        Assert.Equal([hands[0][0]], Table(board, Player.X));
        Assert.Equal(hands[0].Skip(1), Hand(board, Player.O));
        Assert.Equal(hands[2].Skip(1), Hand(board, Player.X));
        Assert.Equal(Player.X, P.ToAct(board));
    }

    [Fact]
    public void TheBasket_TakesTwo_AndGoesBackInTheHand()
    {
        var (rules, board) = NewGame(2);
        Give(board, Player.X, Biscuit, Cream, Pie);
        Give(board, Player.O, Cupcake, Cupcake, Cupcake);
        board.MakeMove(P.TableCell(Player.X, 0), Player.X, PieceType.Queen); board.SetCount(P.TableCell(Player.X, 0), Basket);
        rules.ExecuteMove(board, P.UseFrom, 0, Player.X);
        rules.ExecuteMove(board, -1, P.HandCell(Player.X, 1), Player.X);
        Assert.Equal(Player.X, P.ToAct(board));
        rules.ExecuteMove(board, -1, P.HandCell(Player.X, 0), Player.X);
        rules.ExecuteMove(board, -1, P.HandCell(Player.O, 0), Player.O);
        Assert.Equal([Cream, Biscuit], Table(board, Player.X));
        Assert.Equal([Pie, Basket], Hand(board, Player.O));
    }

    [Theory]
    [InlineData(5, Sandwich, Sandwich, Sandwich)]
    [InlineData(10, Cheese, Cheese, Cheese, Cheese)]
    [InlineData(10, Berries, Berries, Berries, Berries)]
    [InlineData(15, Berries, Berries, Berries, Berries, Berries, Berries)]
    [InlineData(11, Cream, Gateau, Cupcake)]
    [InlineData(5, Cupcake, Cream, Biscuit)]
    [InlineData(12, Cream, Cream, Biscuit, Gateau)]
    [InlineData(0, Basket, Pie, Cream)]
    [InlineData(-3, Eggs)]
    [InlineData(7, Eggs, Eggs, Eggs)]
    [InlineData(6, Grapes, Grapes)]
    [InlineData(0, Grapes, Grapes, Grapes)]
    [InlineData(6, OneGlass, TwoGlasses, Soup, ThreeGlasses, Teapot)]
    [InlineData(1, RoundCracker)]
    [InlineData(4, RoundCracker, SquareCracker)]
    [InlineData(9, RoundCracker, SquareCracker, TriangleCracker)]
    [InlineData(16, RoundCracker, SquareCracker, TriangleCracker, StarCracker)]
    [InlineData(10, RoundCracker, TriangleCracker, SquareCracker, SquareCracker)]
    [InlineData(5, TriangleCracker, SquareCracker, SquareCracker)]
    [InlineData(32, RoundCracker, RoundCracker, SquareCracker, SquareCracker, TriangleCracker, TriangleCracker, StarCracker, StarCracker)]
    [InlineData(2, RoundCracker, RoundCracker)]
    [InlineData(12, RoundCracker, SquareCracker, TriangleCracker, Teapot)]
    public void WhatABlanketIsWorth(int points, params int[] cards) => Assert.Equal(points, Blankets.Worth([.. cards]));

    [Fact]
    public void LemonadeAndPies_AreShared()
    {
        static Blankets With(params int[][] tables) => new() { N = tables.Length, Table = [.. tables.Select(t => t.ToList())], Pies = new int[tables.Length], Points = new int[tables.Length], Hands = [] };
        Assert.Equal([6, 3, 0], With([ThreeGlasses, OneGlass], [ThreeGlasses], [TwoGlasses]).Score());
        Assert.Equal([3, 3, 0], With([ThreeGlasses], [OneGlass, TwoGlasses], [TwoGlasses]).Score());
        Assert.Equal([6, 1, 1], With([ThreeGlasses], [TwoGlasses], [TwoGlasses]).Score());
        Assert.Equal([6, 0], With([ThreeGlasses], []).Score());
        Assert.Equal([6, -3, -3], With([Pie], [], []).PieScore());
        Assert.Equal([3, 3, -6], With([Pie], [Pie], []).PieScore());
        Assert.Equal([6, 0], With([Pie], []).PieScore());
        Assert.Equal([0, 0], With([Pie], [Pie]).PieScore());
    }

    [Theory, InlineData(2, Difficulty.Medium), InlineData(3, Difficulty.Easy), InlineData(4, Difficulty.Medium), InlineData(4, Difficulty.Hard)]
    public void TheComputersPlayAWholeGame(int players, Difficulty level)
    {
        for (int seed = 0; seed < (level == Difficulty.Hard ? 1 : 10); seed++)
        {
            var (rules, board) = NewGame(players, seed);
            for (int k = 0; k < 400 && rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                var p = P.ToAct(board);
                int move = rules.ChooseAiMove(board, p, level)!.Value;
                var before = board.Clone();
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
                Assert.False(string.IsNullOrEmpty(rules.Describe(before, board, move / 10000 - 1, move % 10000, p)));
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
            Assert.Equal(P.Rounds, board.GetCount(P.RoundCell));
        }
    }

    [Fact]
    public void FivePlayers_HavePlacesOfTheirOwn_AndPlayToTheEnd()
    {
        var all = PlayerTurns.InPlay(5);
        var cells = all.SelectMany(p => Enumerable.Range(0, 12).Select(k => P.HandCell(p, k)).Concat(Enumerable.Range(0, P.Room(p)).Select(k => P.TableCell(p, k))).Concat([P.PiesCell(p), P.PointsCell(p), P.GainCell(p)])).ToList();
        Assert.Equal(cells.Count, cells.Distinct().Count());
        for (int seed = 0; seed < 20; seed++)
        {
            var (rules, board) = NewGame(5, seed);
            for (int k = 0; k < 400 && rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                var p = P.ToAct(board);
                int move = rules.ChooseAiMove(board, p, k % 2 == 0 ? Difficulty.Easy : Difficulty.Medium)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
            Assert.All(all, q => Assert.True(Row(board, P.TableCell(q, 0), P.Room(q)).Count < P.Room(q)));
        }
    }

    private static Blankets Laid(params int[][] tables) => new() { N = tables.Length, Table = [.. tables.Select(t => t.ToList())], Pies = new int[tables.Length], Points = new int[tables.Length], Hands = [] };

    [Fact]
    public void OlivesAndCloths_LookAtTheOthers()
    {
        Assert.Equal([2, 1, 0], Laid([Olives, Olives], [Olives], [Pie]).Score());
        Assert.Equal([4, 0], Laid([Cloth, Pie, Basket], [Cloth, Pie]).Score());
        Assert.Equal([4, 4], Laid([Cloth, Pie], [Cloth, Basket]).Score());
    }

    [Fact]
    public void TwoSoupsAtOnce_AreThrownAway_AndOneIsKept()
    {
        var b = Laid([Soup], [], []);
        b.Hands = [[Pie, Pie], [Pie, Pie], [Pie, Pie]];
        b.Show([[Soup], [Soup], [Pie]]);
        Assert.Equal(["16", "", "11"], b.Table.Select(t => string.Join(",", t)));
        Assert.Equal(2, b.Spilt);
    }

    [Fact]
    public void FourLollies_Are12_AtTheEnd()
    {
        var b = Laid([Lolly, Lolly], [Lolly, Lolly, Lolly]);
        (b.Dessert, b.Pies) = (Lolly, [2, 0]);
        Assert.Equal([12, 0], b.PieScore());
    }

    [Fact]
    public void Fruit_CountsAtTheEnd_EachOfTheThreeByItself()
    {
        var b = Laid([Orange, Pineapple, Pineapple, OrangePineapple], [], [Melon, Melon, Melon, Melon, Melon, Melon]);
        (b.Dessert, b.Fruit) = (Melon, [0, 0, 0]);
        Assert.Equal([-2 + 1 + 3, -6, 10 - 2 - 2], b.PieScore());
        b = Laid([Orange, Pineapple, MelonPineapple], [Melon]);
        (b.Dessert, b.Fruit) = (Melon, [2 * P.FruitOn(Pineapple), 2 * P.FruitOn(MelonOrange)]); // from earlier rounds
        Assert.Equal([0 + 0 + 6, 3 + 1 - 2], b.PieScore());
    }

    [Fact]
    public void TheFruitMenu_KeepsCountOfTheFruit_AndOfEveryCard()
    {
        const int players = 5;
        int[] pack = P.PackOf(P.MenuOf(5, players));
        var all = PlayerTurns.InPlay(players).ToList();
        var rules = new P(new Random(0));
        var board = new Board(new BoardConfiguration(P.Size, P.Size) { Players = players, Variant = 5 });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, P.DealFrom, board.CellCount - 1, Player.X);
        // The fruit cards and what is on them, from the blankets at the end of each round.
        var (cards, fruit) = (new int[players], new int[players]);
        int rounds = 0;
        for (int k = 0; k < 400 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            var p = P.ToAct(board);
            int move = rules.ChooseAiMove(board, p, Difficulty.Medium)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
            for (int kind = 1; kind <= P.Kinds; kind++)
                Assert.Equal(pack[kind], all.Sum(q => Hand(board, q).Count(c => c == kind) + Table(board, q).Count(c => c == kind) + Enumerable.Range(0, 2).Count(n => board.GetCount(P.PickCell(q, n)) == kind))
                    + board.GetCount(P.UsedCell(kind)) + Enumerable.Range(0, 108).Count(i => board.GetCount(P.Deck + i) == kind));
            // Until the next deal the round's fruit lies on the blankets only, or it would count twice.
            for (int q = 0; q < players; q++) Assert.Equal((cards[q], fruit[q]), (board.GetCount(P.PiesCell(all[q])), board.GetCount(P.FruitCell(all[q]))));
            if (board.GetCount(P.PauseCell) == 0 && rules.CheckResult(board) == GameResult.InProgress) continue;
            rounds++;
            for (int q = 0; q < players; q++) foreach (int c in Table(board, all[q]).Where(c => c >= Melon)) (cards[q], fruit[q]) = (cards[q] + 1, fruit[q] + P.FruitOn(c));
        }
        Assert.Equal(P.Rounds, rounds);
        Assert.Equal(12, cards.Sum() + Enumerable.Range(0, 108).Count(i => board.GetCount(P.Deck + i) >= Melon));
    }

    [Fact]
    public void SurpriseMenu_IsStillTheOldDeal()
    {
        int[] expected = [200694, 903152, 217076, 339956, 813042, 293874, 266238, 873460, 176120, 587760];
        for (int seed = 0; seed < 10; seed++)
        {
            var rules = new P(new Random(seed));
            var board = new Board(new BoardConfiguration(P.Size, P.Size) { Players = 3, Variant = 3 });
            rules.InitializeBoard(board);
            rules.ExecuteMove(board, P.DealFrom + seed, board.CellCount - 1, Player.X);
            Assert.Equal(expected[seed], board.GetCount(P.MenuCell));
        }
    }

    [Fact]
    public void OlderMenus_MediumGamesAreTheSame()
    {
        int[][][] expected =
        [
            [[64,50],[42,59],[50,61],[49,54],[59,32],[46,44],[51,41],[54,58],[63,50],[50,43]],
            [[52,45],[67,39],[63,59],[49,62],[63,56],[60,37],[57,57],[65,65],[50,53],[62,66]],
            [[50,51],[42,48],[49,67],[49,59],[50,57],[59,46],[76,60],[53,48],[47,36],[57,55]],
            [[52,58],[50,64],[64,65],[53,42],[46,41],[63,65],[65,65],[69,64],[62,76],[55,64]],
            [[56,64],[67,62],[67,74],[53,54],[64,64],[61,57],[67,60],[67,69],[57,54],[55,73]],
            [[60,54],[51,47],[54,57],[54,57],[63,59],[42,50],[52,53],[58,58],[50,55],[56,53]],
            [[60,56],[44,40],[53,64],[47,45],[57,48],[63,61],[68,47],[50,51],[52,49],[46,55]]
        ];
        for (int variant = 0; variant < 7; variant++)
        for (int seed = 0; seed < 10; seed++)
        {
            var rules = new P(new Random(seed));
            var board = new Board(new BoardConfiguration(P.Size, P.Size) { Players = 2, Variant = variant });
            rules.InitializeBoard(board);
            rules.ExecuteMove(board, P.DealFrom + seed, board.CellCount - 1, Player.X);
            for (int k = 0; k < 400 && rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                var p = P.ToAct(board);
                int move = rules.ChooseAiMove(board, p, Difficulty.Medium)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
            Assert.Equal(expected[variant][seed][0], rules.ScoreOf(board, Player.X));
            Assert.Equal(expected[variant][seed][1], rules.ScoreOf(board, Player.O));
        }
    }

    [Theory]
    [InlineData(1, 2), InlineData(2, 2), InlineData(2, 5), InlineData(3, 3), InlineData(3, 5)]
    [InlineData(4, 2), InlineData(4, 5)]
    [InlineData(5, 2), InlineData(5, 5)]
    [InlineData(6, 2), InlineData(6, 5)]
    [InlineData(7, 2), InlineData(7, 5)]
    public void EveryMenu_HasCardsEnough_AndIsPlayedToTheEnd(int variant, int players)
    {
        for (int seed = 0; seed < 6; seed++)
        {
            var rules = new P(new Random(seed));
            var board = new Board(new BoardConfiguration(P.Size, P.Size) { Players = players, Variant = variant });
            rules.InitializeBoard(board);
            rules.ExecuteMove(board, P.DealFrom + seed, board.CellCount - 1, Player.X);
            int menu = board.GetCount(P.MenuCell), all = P.PackOf(menu).Sum();
            Assert.InRange(all, players * P.HandSize(players) * P.Rounds, 108);
            Assert.False(players == 2 && (menu >> Olives & 1) == 1);
            for (int k = 0; k < 400 && rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                var p = P.ToAct(board);
                int move = rules.ChooseAiMove(board, p, Difficulty.Medium)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
                Assert.Equal(menu, board.GetCount(P.MenuCell));
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
        }
    }

    private const int Copy = P.CopyOf;

    /// <summary>A two-player table on the menu with second helpings, with these cards in X's hand and on X's blanket.</summary>
    private static (P Rules, Board Board) SecondsGame(int[] hand, int[] laid)
    {
        var rules = new P(new Random(1));
        var board = new Board(new BoardConfiguration(P.Size, P.Size) { Players = 2, Variant = 6 });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, P.DealFrom + 1, board.CellCount - 1, Player.X);
        Give(board, Player.X, hand);
        for (int k = 0; k < laid.Length; k++) { board.MakeMove(P.TableCell(Player.X, k), Player.X, PieceType.Queen); board.SetCount(P.TableCell(Player.X, k), laid[k]); }
        return (rules, board);
    }

    [Fact]
    public void ASecondHelping_CountsAsTheCardItCopies()
    {
        Assert.Equal(10, Blankets.Worth([Cheese, Cheese, Copy + Cheese]));
        Assert.Equal(5, Blankets.Worth([RoundCracker, SquareCracker, Copy + SquareCracker]));
        Assert.Equal(9 + 9 + 3, Blankets.Worth([Cream, Copy + Cream, Gateau, Gateau, Gateau]));
        Assert.Equal(3, Blankets.Glasses([TwoGlasses, Copy + OneGlass]));
        Assert.True(P.IsDessert(Copy + Pie));
        // A copied cloth is a second cloth and no new colour.
        var b = new Blankets { N = 2, Table = [[Cloth, Copy + Cloth, Cheese], [Berries, Copy + Berries]], Hands = [[], []], Pies = [0, 0], Points = [0, 0], Fruit = [0, 0] };
        Assert.Equal([8, 3], b.Score());
    }

    [Fact]
    public void ASecondHelping_GoesFromTheHandToTheCardItCopies()
    {
        var (rules, board) = SecondsGame([Berries, Seconds, Pie], [Cheese, Copy + Cream]);
        int card = P.HandCell(Player.X, 1);
        Assert.DoesNotContain(card, rules.GetValidDestinations(board, -1, Player.X));
        Assert.Equal([P.TableCell(Player.X, 0), P.TableCell(Player.X, 1)], rules.GetValidDestinations(board, card, Player.X));
        var before = board.Clone();
        rules.ExecuteMove(board, card, P.TableCell(Player.X, 1), Player.X); // a copy of a copy
        Assert.Equal(Copy + Cream, board.GetCount(P.PickCell(Player.X, 0)));
        Assert.Equal([Berries, Pie], Hand(board, Player.X).Where(c => c > 0));
        Assert.Equal(Player.O, P.ToAct(board));
        // The others hear and see what they would for any other card.
        Assert.Equal("Picks a card", rules.Describe(before, board, card, P.TableCell(Player.X, 1), Player.X));
        Assert.Equal("A hidden card", rules.Label(P.PickCell(Player.X, 0), P.Size, Player.X, PieceType.Pawn, Copy + Cream, false));
        Assert.Contains("Second helping of cream", rules.Label(P.PickCell(Player.X, 0), P.Size, Player.X, PieceType.Pawn, Copy + Cream, true));
        rules.ExecuteMove(board, -1, P.HandCell(Player.O, 0), Player.O);
        Assert.Equal(Copy + Cream, board.GetCount(P.TableCell(Player.X, 2)));
    }

    [Fact]
    public void WithNothingLaid_ASecondHelpingIsThrownAway()
    {
        var (rules, board) = SecondsGame([Berries, Seconds, Pie], []);
        Assert.Contains(P.HandCell(Player.X, 1), rules.GetValidDestinations(board, -1, Player.X));
        rules.ExecuteMove(board, -1, P.HandCell(Player.X, 1), Player.X);
        rules.ExecuteMove(board, -1, P.HandCell(Player.O, 0), Player.O);
        Assert.Equal(0, board.GetCount(P.TableCell(Player.X, 0)));
        Assert.Equal(1, board.GetCount(P.UsedCell(Seconds)));
    }

    [Fact]
    public void ALastSecondHelping_CopiesWhatGainsMost()
    {
        var b = new Blankets { N = 2, Table = [[Biscuit, Cheese, Cheese], []], Hands = [[Pie, Pie], [Seconds, Pie]], Pies = [0, 0], Points = [0, 0], Fruit = [0, 0] };
        b.Hands[0].RemoveAt(0); b.Hands[1].Remove(Pie);
        b.Show([[Biscuit], [Pie]]);
        Assert.Equal([Biscuit, Cheese, Cheese, Biscuit, Copy + Cheese], b.Table[0]);
    }

    [Fact]
    public void ACopiedPie_IsKeptWithThePies()
    {
        var (rules, board) = SecondsGame([Berries, Berries], [Pie, Copy + Pie]);
        Give(board, Player.O, Berries, Berries);
        rules.ExecuteMove(board, -1, P.HandCell(Player.X, 0), Player.X);
        rules.ExecuteMove(board, -1, P.HandCell(Player.O, 0), Player.O);
        rules.ExecuteMove(board, P.NextFrom, 0, P.ToAct(board));
        Assert.Equal((2, 0), (board.GetCount(P.PiesCell(Player.X)), board.GetCount(P.PiesCell(Player.O))));
        Assert.Equal((1, 1), (board.GetCount(P.UsedCell(Pie)), board.GetCount(P.UsedCell(Seconds))));
    }

    /// <summary>Hard plays on when somebody before it has laid a second helping, and isn't told what that copies.</summary>
    [Fact]
    public void Hard_PicksAfterASecondHelping()
    {
        var rules = new P(new Random(0));
        var board = new Board(new BoardConfiguration(P.Size, P.Size) { Players = 2, Variant = 6 });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, P.DealFrom, board.CellCount - 1, Player.X);
        int met = 0;
        for (int k = 0; k < 400 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            var p = P.ToAct(board);
            if (p == Player.O && board.GetCount(P.PickCell(Player.X, 0)) > Copy)
            {
                met++;
                int hard = rules.ChooseAiMove(board, p, Difficulty.Hard)!.Value;
                Assert.Contains(hard % 10000, rules.GetValidDestinations(board, hard / 10000 - 1, p));
            }
            int move = rules.ChooseAiMove(board, p, Difficulty.Medium)!.Value;
            // The first player copies whenever it can.
            if (p == Player.X)
                for (int c = 0; c < P.HandRoom; c++)
                    if (board.GetCount(P.HandCell(p, c)) == Seconds && rules.GetValidDestinations(board, P.HandCell(p, c), p) is [var copied, ..])
                        move = (P.HandCell(p, c) + 1) * 10000 + copied;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
        }
        Assert.True(met > 0);
    }

    /// <summary>The menus with cards that do something, with every number of players and every level.</summary>
    public static TheoryData<int, int, Difficulty> EveryTable()
    {
        var all = new TheoryData<int, int, Difficulty>();
        foreach (int variant in Enumerable.Range(0, Variants.Length)) foreach (int players in P.PlayerCounts) foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard }) all.Add(variant, players, level);
        return all;
    }

    /// <summary>Whole games: after every move each card of the pack is somewhere, a copy as the second helping it is.</summary>
    [Theory]
    [MemberData(nameof(EveryTable))]
    public void WholeGames_KeepCountOfEveryCard(int variant, int players, Difficulty level)
    {
        int copies = 0, given = 0, thrown = 0;
        foreach (int deals in variant > 0 && players < 6 ? new[] { P.DealFrom, P.LaterFrom, P.PartyFrom } : [P.DealFrom])
        for (int seed = 0; seed < (level == Difficulty.Hard || variant != 6 && variant != 7 ? 1 : 8); seed++)
        {
            var rules = new P(new Random(seed)) { SimulationCount = 16 };
            var board = new Board(new BoardConfiguration(P.Size, P.Size) { Players = players, Variant = variant });
            rules.InitializeBoard(board);
            rules.ExecuteMove(board, deals + seed, board.CellCount - 1, Player.X);
            int[] pack = P.PackOf(board.GetCount(P.MenuCell));
            int[] Seen()
            {
                var n = new int[P.Kinds + 1];
                for (int c = 1; c <= P.Kinds; c++) n[c] += board.GetCount(P.UsedCell(c));
                for (int p = 1; p <= players; p++)
                {
                    for (int k = 0; k < P.HandRoom; k++) n[board.GetCount(P.HandCell((Player)p, k))]++;
                    for (int k = 0; k < 2; k++) { int c = board.GetCount(P.PickCell((Player)p, k)); n[c > Copy ? Seconds : c]++; }
                    for (int k = 0; k < P.Room((Player)p); k++) { int c = board.GetCount(P.TableCell((Player)p, k)); n[c > Copy ? Seconds : c]++; if (c > Copy) copies++; }
                }
                for (int i = 0; i < 128; i++) n[board.GetCount(Deck + i)]++;
                n[0] = 0;
                return n;
            }
            for (int k = 0; k < 400 && rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                var p = P.ToAct(board);
                int move = rules.ChooseAiMove(board, p, level)!.Value;
                Assert.Contains(move % 10000, rules.GetValidDestinations(board, move / 10000 - 1, p));
                var before = board.Clone();
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
                string said = rules.Describe(before, board, move / 10000 - 1, move % 10000, p)!;
                if (said.Contains("player")) given++;
                if (said.Contains("put away")) thrown++;
                var now = Seen();
                if (players == 6 || deals >= P.LaterFrom) pack = PackForRound(board.GetCount(MenuCell), board.GetCount(RoundCell), players);
                Assert.Equal(pack, now);
                // What the computer takes to be out of sight is just that.
                var state = rules.Read(board);
                int[] unseen = Unseen(board, state, new bool[players]), hidden = new int[P.Kinds + 1];
                foreach (int c in PlayerTurns.InPlay(players).SelectMany(q => Hand(board, q).Concat(Row(board, P.PickCell(q, 0), 2))).Concat(Row(board, Deck, 128))) hidden[c > Copy ? Seconds : c]++;
                Assert.Equal(hidden, unseen);
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
        }
        if (level == Difficulty.Hard) return; // one game is too few to count on
        if (variant == 6) Assert.True(copies > 0);
        else if (variant == 7 && players > 2) Assert.True(given > 0 && (thrown > 0 || level != Difficulty.Easy), $"{given} given, {thrown} put away");
    }

    /// <summary>A table on the menu with the spoon: everyone's hand, and what lies on the blankets (players' numbers from 1).</summary>
    private static (P Rules, Board Board) SpoonGame(int[][] hands, params (int Player, int[] Cards)[] laid)
    {
        var rules = new P(new Random(1));
        var board = new Board(new BoardConfiguration(P.Size, P.Size) { Players = hands.Length, Variant = 7 });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, P.DealFrom + 1, board.CellCount - 1, Player.X);
        for (int p = 1; p <= hands.Length; p++) Give(board, (Player)p, hands[p - 1]);
        foreach (var (p, cards) in laid)
            for (int k = 0; k < cards.Length; k++) { board.MakeMove(P.TableCell((Player)p, k), (Player)p, PieceType.Queen); board.SetCount(P.TableCell((Player)p, k), cards[k]); }
        return (rules, board);
    }

    /// <summary>Everybody lays the first card of the hand.</summary>
    private static void AllPick(P rules, Board board)
    {
        for (int p = 1; p <= board.Players; p++) rules.ExecuteMove(board, -1, P.HandCell((Player)p, 0), (Player)p);
    }

    [Fact]
    public void TheSpoon_TakesACardFromTheFirstToTheLeft()
    {
        var (rules, board) = SpoonGame([[Eggs, Grapes, Grapes], [Eggs, TwoGlasses, Grapes], [Eggs, OneGlass, Grapes], [Eggs, OneGlass, Grapes]], (1, [Spoon, Pie]));
        AllPick(rules, board);
        Assert.Equal(Player.X, P.ToAct(board));
        Assert.DoesNotContain(P.AskFrom + Spoon, rules.GetAvailableMoves(board, Player.X));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
        var before = board.Clone();
        rules.ExecuteMove(board, P.AskFrom + OneGlass, 0, Player.X);
        Assert.Equal("Asks for a card with the spoon: Lemonade, one glass, from the second player to the left", rules.Describe(before, board, P.AskFrom + OneGlass, 0, Player.X));
        Assert.Equal([Pie, Eggs, OneGlass], Table(board, Player.X));
        // The hands have gone round since: the third player's, with the spoon, is now the fourth's.
        Assert.Equal([Grapes, Grapes], Hand(board, Player.O));
        Assert.Equal([TwoGlasses, Grapes], Hand(board, Player.P3));
        Assert.Equal([Grapes, Spoon], Hand(board, Player.P4).Order());
        Assert.Equal([OneGlass, Grapes], Hand(board, Player.X));
    }

    [Fact]
    public void ASpoonNobodyCanAnswer_IsPutAway()
    {
        var (rules, board) = SpoonGame([[Eggs, Pie, Grapes], [Eggs, Grapes, Grapes], [Eggs, Grapes, Grapes]], (1, [Spoon]));
        AllPick(rules, board);
        var before = board.Clone();
        rules.ExecuteMove(board, P.AskFrom + Pie, 0, Player.X); // only the asker has one
        Assert.Equal("Asks for a card with the spoon: Pie. Nobody has one, and the spoon is put away", rules.Describe(before, board, P.AskFrom + Pie, 0, Player.X));
        Assert.Equal(1, board.GetCount(P.UsedCell(Spoon)));
        Assert.Equal([Eggs], Table(board, Player.X));
        Assert.Equal([Pie, Grapes], Hand(board, Player.O));
    }

    [Fact]
    public void Spoons_AreAskedAboutInSeatOrder_OnceATurn_AndNotTheTurnTheyAreLaid()
    {
        var (rules, board) = SpoonGame([[Spoon, Grapes, Grapes], [Eggs, Grapes, Pie], [Eggs, Grapes, Grapes]], (2, [Spoon, Spoon]), (3, [Spoon]));
        AllPick(rules, board);
        Assert.Equal(Player.O, P.ToAct(board));
        rules.ExecuteMove(board, P.KeepFrom, 0, Player.O);
        Assert.Equal(Player.P3, P.ToAct(board));
        rules.ExecuteMove(board, P.AskFrom + Pie, 0, Player.P3); // from the second player, whose own spoons stay
        Assert.Equal((0, Player.X), (board.GetCount(P.AskCell), P.ToAct(board)));
        Assert.Equal(2, Table(board, Player.O).Count(c => c == Spoon));
        Assert.Equal([Eggs, Pie], Table(board, Player.P3));
    }

    /// <summary>Everything about it is on the board: another copy of the rules can carry on, as with a saved game or a second room.</summary>
    [Fact]
    public void TheQuestion_IsKeptOnTheBoard()
    {
        int[][] hands = [[Eggs, Grapes, Grapes], [Eggs, Grapes, Pie], [Eggs, Grapes, Grapes]];
        var (rules, board) = SpoonGame(hands, (1, [Spoon]), (3, [Spoon]));
        AllPick(rules, board);
        var (other, _) = SpoonGame(hands);
        other.ExecuteMove(board, P.KeepFrom, 0, Player.X);
        Assert.Equal(Player.P3, P.ToAct(board));
        new P(new Random(2)).ExecuteMove(board, P.KeepFrom, 0, Player.P3);
        Assert.Equal(Player.X, P.ToAct(board));
    }

    [Fact]
    public void KeepingTheSpoon_ChangesNothingElse()
    {
        int[][] hands = [[Eggs, Grapes, Sandwich], [Sandwich, Grapes, Pie], [Pie, Eggs, Cloth]];
        var (rules, asked) = SpoonGame(hands, (1, [Spoon]));
        var (_, plain) = SpoonGame(hands, (1, [Eggs]));
        AllPick(rules, asked); AllPick(rules, plain);
        rules.ExecuteMove(asked, P.KeepFrom, 0, Player.X);
        foreach (var p in PlayerTurns.InPlay(3)) Assert.Equal(Hand(plain, p), Hand(asked, p));
        Assert.Equal(Table(plain, Player.X).Skip(1), Table(asked, Player.X).Skip(1));
        Assert.Equal(P.ToAct(plain), P.ToAct(asked));
        Assert.Equal(plain.GetCount(P.PassedCell), asked.GetCount(P.PassedCell));
    }

    [Fact]
    public void WithTwoCardsLeft_TheSpoonComesBeforeTheLastCard()
    {
        var (rules, board) = SpoonGame([[Eggs, Grapes], [Eggs, Pie], [Eggs, Cloth]], (1, [Spoon]));
        AllPick(rules, board);
        Assert.Equal(0, board.GetCount(P.PauseCell));
        var before = board.Clone();
        rules.ExecuteMove(board, P.AskFrom + Pie, 0, Player.X);
        Assert.EndsWith("from the next player. The last cards: Checked cloth; Grapes; Spoon", rules.Describe(before, board, P.AskFrom + Pie, 0, Player.X));
        Assert.Equal([Eggs, Pie, Cloth], Table(board, Player.X));
        Assert.Equal([Eggs, Spoon], Table(board, Player.P3)); // what the giver got went round with the hand
        Assert.Equal(1, board.GetCount(P.PauseCell));
    }

    [Theory, InlineData(Difficulty.Easy), InlineData(Difficulty.Medium), InlineData(Difficulty.Hard)]
    public void TheComputer_DoesNotLookIntoHandsItHasNotHeld(Difficulty level)
    {
        int Answer(int[] second, int[] third)
        {
            var (rules, board) = SpoonGame([[Sandwich, Biscuit, Biscuit, Biscuit], [Eggs, .. second], [Eggs, .. third]], (1, [Spoon]));
            AllPick(rules, board);
            return rules.ChooseAiMove(board, Player.X, level)!.Value;
        }
        int[] a = [Sandwich, Pie, Cloth], b = [Grapes, Grapes, Eggs], c = [OneGlass, Cupcake, Pie];
        Assert.Equal(Answer(a, b), Answer(b, a));
        Assert.Equal(Answer(a, b), Answer(c, b));
    }

    [Fact]
    public void TheComputer_AsksForACardItKnowsIsThere()
    {
        // One sandwich needs a second. It has held the hand that has one: that came past and went on.
        var b = new Blankets { N = 3, Passed = 1, Table = [[Spoon, Sandwich], [], []], Hands = [[Biscuit, Biscuit, Biscuit], [Sandwich, Grapes, Grapes], [Grapes, Grapes, Grapes]], Pies = [0, 0, 0], Points = [0, 0, 0], Fruit = [0, 0, 0] };
        Assert.Equal(Sandwich, b.Wanted(0, new int[P.Kinds + 1], [true, true, false]));
        b.Hands[1][0] = Grapes;
        Assert.NotEqual(Sandwich, b.Wanted(0, new int[P.Kinds + 1], [true, true, false]));
    }

    [Fact]
    public void SixShareLemonadeAndSkipOccupiedPlaces()
    {
        Assert.Equal([6, 4, 2, 0, 0, 0], Laid([ThreeGlasses], [TwoGlasses], [OneGlass], [], [], []).Score());
        Assert.Equal([3, 3, 2, 0, 0, 0], Laid([ThreeGlasses], [ThreeGlasses], [OneGlass], [], [], []).Score());
        Assert.Equal([6, 2, 2, 0, 0, 0], Laid([ThreeGlasses], [TwoGlasses], [TwoGlasses], [OneGlass], [], []).Score());
    }

    [Fact]
    public void AllSixMenusReturnOrdinaryCardsAndAddOnlySevenFiveThreeDesserts()
    {
        Assert.Equal(8, HandSize(6));
        foreach (int variant in Enumerable.Range(0, Variants.Length))
        {
            var rules = new P();
            var board = new Board(new BoardConfiguration(24, 24) { Players = 6, Variant = variant });
            rules.InitializeBoard(board);
            rules.ExecuteMove(board, P.DealFrom + 15, 575, Player.X);
            int menu = board.GetCount(MenuCell);
            for (int round = 1; round <= 3; round++)
            {
                Assert.Equal(round, board.GetCount(RoundCell));
                Assert.All(PlayerTurns.InPlay(6), seat => Assert.Equal(8, Hand(board, seat).Count));
                int[] pack = PackForRound(menu, round, 6);
                Assert.InRange(pack.Sum(), 48, 128);
                Assert.Equal(new[] { 7, 12, 15 }[round - 1], pack.Where((_, c) => IsDessert(c)).Sum());
                for (int c = 1; c <= Kinds; c++)
                {
                    if (!IsDessert(c)) Assert.Equal(0, board.GetCount(UsedCell(c)));
                    Assert.Equal(pack[c], board.GetCount(UsedCell(c)) + Row(board, Deck, 128).Count(x => x == c)
                        + PlayerTurns.InPlay(6).Sum(seat => Hand(board, seat).Count(x => x == c)));
                }
                if (round == 3) break;
                for (int k = 0; board.GetCount(PauseCell) == 0 && k < 150; k++)
                {
                    var seat = P.ToAct(board);
                    int m = rules.ChooseAiMove(board, seat, Difficulty.Medium)!.Value;
                    rules.ExecuteMove(board, m / 10000 - 1, m % 10000, seat);
                }
                var again = board.Clone();
                rules.ExecuteMove(board, NextFrom, 0, Player.X);
                new P().ExecuteMove(again, NextFrom, 0, Player.X);
                Assert.Equal(Enumerable.Range(0, 576).Select(board.GetCount), Enumerable.Range(0, 576).Select(again.GetCount));
            }
        }
    }

    private static (P, Board) Shopping(int[] x, int[] o, int[] top, params int[] laid)
    {
        var rules = new P();
        var b = new Board(new BoardConfiguration(24, 24) { Players = 2, Variant = 8 });
        rules.InitializeBoard(b);
        rules.ExecuteMove(b, P.DealFrom, 575, Player.X);
        Give(b, Player.X, x);
        Give(b, Player.O, o);
        for (int i = 0; i < laid.Length; i++)
        {
            b.MakeMove(TableCell(Player.X, i), Player.X, PieceType.Queen);
            b.SetCount(TableCell(Player.X, i), laid[i]);
        }
        for (int i = 0; i < 128; i++) b.SetCount(Deck + i, i < top.Length ? top[^(i + 1)] : 0);
        b.SetCount(DeckCount, top.Length);
        return (rules, b);
    }

    private static void Reveal(P rules, Board board)
    {
        rules.ExecuteMove(board, -1, HandCell(Player.X, 0), Player.X);
        rules.ExecuteMove(board, -1, HandCell(Player.O, 0), Player.O);
    }

    [Fact]
    public void ListsResolveInOrderBeforePassingAndShuffleReplays()
    {
        var (r, b) = Shopping([ShoppingList, Pie, Pie], [ShoppingList, Cream, Cream],
            [Gateau, ShoppingList, Pie, Biscuit, Soup, Basket], Cream);
        Reveal(r, b);
        Assert.Equal(Player.X, P.ToAct(b));
        Assert.Equal([Gateau, ShoppingList, Pie, Biscuit], Row(b, Offer, 4));
        Assert.DoesNotContain(Offer + 1, r.GetValidDestinations(b, -1, Player.X));
        var before = b.Clone();
        r.ExecuteMove(b, -1, Offer, Player.X);
        Assert.Equal("Uses a shopping list", r.Describe(before, b, -1, Offer, Player.X));
        new P().ExecuteMove(before, -1, Offer, Player.X);
        Assert.Equal(Row(before, Deck, 128), Row(b, Deck, 128));
        Assert.Equal([Biscuit, Pie, Basket, Soup, ShoppingList], Row(b, Deck, 128).Order());
        Assert.Equal(9, Blankets.Worth(Table(b, Player.X)));
        Assert.Equal(Player.O, P.ToAct(b));
        Assert.Equal(0, b.GetCount(PassedCell));
        r.ExecuteMove(b, -1, r.GetValidDestinations(b, -1, Player.O).First(), Player.O);
        Assert.Equal(1, b.GetCount(PassedCell));
        Assert.Equal(2, b.GetCount(UsedCell(ShoppingList)));
    }

    [Fact]
    public void FinalListStillChoosesAndSpoilsTheLastSoup()
    {
        var (r, b) = Shopping([Pie, Soup], [Cream, ShoppingList], [Soup, Basket]);
        Reveal(r, b);
        Assert.Equal(0, b.GetCount(PauseCell));
        Assert.Equal([Offer, Offer + 1], r.GetValidDestinations(b, -1, Player.X));
        r.ExecuteMove(b, -1, Offer, Player.X);
        Assert.Equal(2, b.GetCount(UsedCell(Soup)));
        Assert.Equal(1, b.GetCount(PauseCell));
        Assert.Equal([Pie], Table(b, Player.X));
        Assert.Equal([Cream], Table(b, Player.O));
    }

    [Theory, InlineData(Basket), InlineData(Spoon), InlineData(Seconds)]
    public void ShoppingWithBasketLaysTheChoice(int card)
    {
        var (r, b) = Shopping([ShoppingList, Gateau, Pie], [Pie, Pie, Pie], [card], Basket);
        r.ExecuteMove(b, UseFrom, 0, Player.X);
        r.ExecuteMove(b, -1, HandCell(Player.X, 0), Player.X);
        r.ExecuteMove(b, -1, HandCell(Player.X, 1), Player.X);
        r.ExecuteMove(b, -1, HandCell(Player.O, 0), Player.O);
        r.ExecuteMove(b, -1, Offer, Player.X);
        Assert.Equal([Gateau, card == Seconds ? CopyOf + Gateau : card], Table(b, Player.X));
        Assert.Contains(Basket, Hand(b, Player.O));
        Assert.Equal(0, b.GetCount(AskCell));
    }

    [Fact]
    public void SpoonCanFetchAListAndItsSoupSpills()
    {
        var (r, b) = Shopping([Pie, Pie, Pie], [Soup, ShoppingList, Cream], [Soup], Spoon);
        Reveal(r, b);
        r.ExecuteMove(b, AskFrom + ShoppingList, 0, Player.X);
        Assert.Equal(0, b.GetCount(PassedCell));
        r.ExecuteMove(b, -1, Offer, Player.X);
        Assert.Equal(2, b.GetCount(UsedCell(Soup)));
        Assert.Contains(Spoon, Hand(b, Player.X));
    }

    [Fact]
    public void NoEligibleCardEndsTheList()
    {
        foreach (int[] top in new int[][] { [], [ShoppingList, ShoppingList] })
        {
            var (r, b) = Shopping([ShoppingList, Pie, Pie], [Cream, Pie, Pie], top);
            Reveal(r, b);
            Assert.Equal(1, b.GetCount(PassedCell));
            Assert.Equal(top, Row(b, Deck, 128));
            Assert.Equal(0, b.GetCount(Offer));
        }
    }

    [Theory, InlineData(Difficulty.Easy), InlineData(Difficulty.Medium), InlineData(Difficulty.Hard)]
    public void ComputersChooseCakeOverSpiltSoupWithoutSeeingOtherHands(Difficulty level)
    {
        var (r, b) = Shopping([ShoppingList, Pie, Pie], [Soup, Basket, Basket], [Soup, Gateau, ShoppingList, Biscuit], Cream);
        Reveal(r, b);
        int choice = r.ChooseAiMove(b, Player.X, level)!.Value;
        Assert.Equal(Offer + 1, choice);
        Give(b, Player.O, Berries, Berries);
        Assert.Equal(choice, new P().ChooseAiMove(b, Player.X, level));
    }

    [Fact]
    public void ASpiltCopyCountsAsOneDiscardedSecondHelping()
    {
        var (r, b) = Shopping([ShoppingList, Biscuit], [Soup, Pie], [Seconds], Soup);
        Reveal(r, b);
        r.ExecuteMove(b, -1, Offer, Player.X);
        Assert.Equal(1, b.GetCount(UsedCell(Seconds)));
        Assert.Equal(1, b.GetCount(UsedCell(Soup)));
        Assert.Equal([Soup, Pie], Table(b, Player.X));
    }

    [Fact]
    public void CopiedUtensilsReturnAsSecondHelpings()
    {
        var b = Laid([CopyOf + Basket], [CopyOf + Spoon]);
        b.Hands = [[Cream, Basket], [Pie, Pie]];
        Assert.True(b.HasBasket(0));
        Assert.True(b.HasSpoon(1));
        b.Hands[0].Clear();
        b.LayPicks([[Cream, Basket], [Pie]]);
        Assert.Equal([Seconds], b.Hands[0]);
        b.Ask(1, Seconds);
        Assert.Equal([Seconds], b.Hands[0]);
        Assert.Equal([Pie, CopyOf + Pie], b.Table[1]);
    }

    [Fact]
    public void FourListsLeaveEnoughForEveryDealAndChoice()
    {
        foreach (int n in PlayerCounts)
        {
            int[] pack = PackOf(MenuOf(8, n));
            Assert.Equal(120, pack.Sum());
            Assert.Equal(4, pack[ShoppingList]);
            Assert.True(pack.Sum() - HandSize(n) * n * (n == 6 ? 1 : 3) >= 7);
            Assert.True(PackForRound(MenuOf(8, n), 1, n).Sum() - 10 * n >= 7);
        }
        // Every party menu has cards enough for the biggest hands, the surprise one whatever it holds.
        for (int variant = 1; variant < Variants.Length; variant++) foreach (int n in PlayerCounts.Where(n => n < 6)) for (int seed = 0; seed < 40; seed++)
        {
            var board = Undealt(variant, n);
            new P().ExecuteMove(board, P.PartyFrom + seed, 575, Player.X);
            Assert.True(PackForRound(board.GetCount(MenuCell), 1, n).Sum() >= HandSize(board) * n);
            Assert.Equal(HandSize(board) * n, PlayerTurns.InPlay(n).Sum(p => Hand(board, p).Count));
        }
    }

    [Fact]
    public void PlayedOutListUsesTheBestOfFourAndReturnsTheRest()
    {
        var b = Laid([Cream], []);
        b.Hands = [[Pie, Pie], [Pie, Pie]];
        List<int> pack = [ShoppingList, Biscuit, Gateau, Cupcake];
        b.Show([[ShoppingList], [Soup]], pack: pack, rng: new Random(5));
        Assert.Equal([Cream, Gateau], b.Table[0]);
        Assert.Equal([Biscuit, Cupcake, ShoppingList], pack.Order());
        Assert.Equal(8, new P().Rows(24));
    }

    [Fact]
    public void HardForgetsASwappedHandUntilItHasHeldItAgain()
    {
        var (rules, board) = Shopping([Pie, Pie, Pie, Pie], [Soup, Cream, Pie, Pie], [Biscuit], Spoon);
        Reveal(rules, board);
        rules.ExecuteMove(board, AskFrom + Cream, 0, Player.X);
        var state = new Blankets { N = 2, Passed = 1 };
        Assert.Equal([false, true], Known(board, state, 1));
        Assert.Equal([true, true], Known(board, state, 0));
        state.Passed = 2;
        Assert.Equal([true, true], Known(board, state, 1));
    }
}
