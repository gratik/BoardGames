using System;
using System.Linq;
using G = BoardGames.App.Core.Services.GoofspielRules;

namespace BoardGames.Tests.Core;

/// <summary>Goofspiel: the deal, face-down bids, taking prizes, ties, the end, what's hidden and the computer.</summary>
public class GoofspielTests
{
    private static (G Rules, Board Board) NewGame(int players = 2, int variant = 0, int seed = 1)
    {
        var rules = new G(new Random(seed));
        var board = new Board(new BoardConfiguration(G.Size, 3) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static void Deal(G rules, Board board, int seed = 5) => rules.ExecuteMove(board, G.DealFrom + seed, G.PrizeCell, Player.X);
    private static void Bid(G rules, Board board, Player p, int value) => rules.ExecuteMove(board, -1, G.HandCell(p, value), p);

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void FinalTieDiscardsThePot(int players)
    {
        var (rules, board) = NewGame(players, 1);
        Deal(rules, board);
        for (int i = 1; i <= 13; i++)
            foreach (var p in PlayerTurns.InPlay(players)) Bid(rules, board, p, i);
        Assert.Equal(0, G.Pot(board));
        Assert.Equal(GameResult.Draw, rules.CheckResult(board));
        Assert.Contains("Unawarded points: 91", rules.DescribeResult(board, p => p.ToString()));
    }

    [Fact]
    public void FinalTieKeepsPreviouslyAwardedPoints()
    {
        var (rules, board) = NewGame(2, 1);
        Deal(rules, board);
        int first = G.Prize(board);
        Bid(rules, board, Player.X, 2);
        Bid(rules, board, Player.O, 1);
        int second = G.Prize(board);
        Bid(rules, board, Player.X, 1);
        Bid(rules, board, Player.O, 2);
        for (int i = 3; i <= 13; i++)
        {
            Bid(rules, board, Player.X, i);
            Bid(rules, board, Player.O, i);
        }
        Assert.Equal(first, G.ScoreOf(board, Player.X));
        Assert.Equal(second, G.ScoreOf(board, Player.O));
        Assert.Contains($"Unawarded points: {91 - first - second}", rules.DescribeResult(board, p => p.ToString()));
    }

    [Fact]
    public void Deal_TurnsUpAPrize()
    {
        var (rules, board) = NewGame();
        Assert.False(G.Dealt(board));
        Assert.Single(rules.GetActions(board, Player.X));
        Deal(rules, board);
        Assert.True(G.Dealt(board));
        Assert.InRange(G.Prize(board), 1, 13);
        Assert.Equal(1, G.Round(board));
        Assert.Equal(13, G.Hand(board, Player.X).Count);
        Assert.Equal(12, G.PrizesLeft(board).Count);
    }

    [Fact]
    public void HighestBidTakesThePrize_CardsAreSpent()
    {
        var (rules, board) = NewGame();
        Deal(rules, board);
        int prize = G.Prize(board);
        Bid(rules, board, Player.X, 10);
        Assert.Equal(Player.O, G.ToAct(board));
        Assert.Equal(13, G.Hand(board, Player.X).Count); // still in hand while face down
        var before = board.Clone();
        Bid(rules, board, Player.O, 7);
        Assert.Equal(prize, G.ScoreOf(board, Player.X));
        Assert.DoesNotContain(10, G.Hand(board, Player.X));
        Assert.DoesNotContain(7, G.Hand(board, Player.O));
        Assert.Equal(2, G.Round(board));
        Assert.Equal(Player.X, G.ToAct(board));
        Assert.Equal($"Bid; cards up: X 10, O 7. X takes {prize}", rules.Describe(before, board, -1, G.HandCell(Player.O, 7), Player.O));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    public void Ties_ThrowAwayOrCarry(int variant, int carries)
    {
        var (rules, board) = NewGame(variant: variant);
        Deal(rules, board);
        int prize = G.Prize(board);
        Bid(rules, board, Player.X, 9);
        Bid(rules, board, Player.O, 9);
        Assert.Equal(0, G.ScoreOf(board, Player.X) + G.ScoreOf(board, Player.O));
        Assert.Equal(prize * carries, G.Pot(board));
        int next = G.Prize(board);
        Bid(rules, board, Player.X, 13);
        Bid(rules, board, Player.O, 1);
        Assert.Equal(next + prize * carries, G.ScoreOf(board, Player.X));
    }

    [Fact]
    public void ThreePlayers_TopTieTakesNothing()
    {
        var (rules, board) = NewGame(players: 3);
        Deal(rules, board);
        Bid(rules, board, Player.X, 12);
        Bid(rules, board, Player.O, 12);
        Assert.Equal(Player.P3, G.ToAct(board));
        Bid(rules, board, Player.P3, 3);
        Assert.Equal(0, G.ScoreOf(board, Player.P3));
        Assert.Equal(0, G.ScoreOf(board, Player.X));
    }

    [Fact]
    public void ABid_IsHiddenFromTheOthers()
    {
        var (rules, board) = NewGame();
        Deal(rules, board);
        Bid(rules, board, Player.X, 4);
        int cell = G.BidCell(Player.X);
        Assert.False(PieceVisibility.IsVisible(GameType.Goofspiel, cell, Player.X, board.GetPiece(cell), GameResult.InProgress, GameMode.PvC, Player.O, Player.O));
        Assert.True(PieceVisibility.IsVisible(GameType.Goofspiel, cell, Player.X, board.GetPiece(cell), GameResult.InProgress, GameMode.PvC, Player.O, Player.X));
        Assert.True(PieceVisibility.HidesInformation(GameType.Goofspiel));
        Assert.True(G.IsSecret(G.OrderRow * G.Size));
    }

    [Fact]
    public void ThirteenRounds_ThenTheHighestWins()
    {
        var (rules, board) = NewGame();
        Deal(rules, board);
        int expectX = 0, expectO = 0;
        for (int r = 0; r < 13; r++)
        {
            int prize = G.Prize(board), x = G.Hand(board, Player.X).Max(), o = G.Hand(board, Player.O).Min();
            if (x > o) expectX += prize; else if (o > x) expectO += prize; // they meet at 7: a tie, thrown away
            Bid(rules, board, Player.X, x);
            Bid(rules, board, Player.O, o);
        }
        Assert.Equal(Player.None, G.ToAct(board));
        Assert.Equal(expectX, G.ScoreOf(board, Player.X));
        Assert.Equal(expectO, G.ScoreOf(board, Player.O));
        Assert.Equal(expectX > expectO ? GameResult.XWins : expectO > expectX ? GameResult.OWins : GameResult.Draw, rules.CheckResult(board));

    }

    [Theory]
    [InlineData(2, Difficulty.Easy)]
    [InlineData(3, Difficulty.Medium)]
    [InlineData(2, Difficulty.Hard)]
    public void ComputerPlaysAGameThrough(int players, Difficulty difficulty)
    {
        var (rules, board) = NewGame(players, seed: players);
        int moves = 0;
        while (rules.CheckResult(board) == GameResult.InProgress && moves++ < 100)
        {
            var p = G.ToAct(board);
            int code = rules.ChooseAiMove(board, p, difficulty)!.Value;
            rules.ExecuteMove(board, code / 10000 - 1, code % 10000, p);
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
    }
}
