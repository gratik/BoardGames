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
            [[56,64],[67,62],[67,74],[53,54],[64,64],[61,57],[67,60],[67,69],[57,54],[55,73]]
        ];
        for (int variant = 0; variant < 5; variant++)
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
}
