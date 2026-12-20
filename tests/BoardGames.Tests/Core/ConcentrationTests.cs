using System;
using System.Linq;
using C = BoardGames.App.Core.Services.ConcentrationRules;

namespace BoardGames.Tests.Core;

/// <summary>Concentration: the deal, turning cards, pairs, going again, what's hidden and the computer's memory.</summary>
public class ConcentrationTests
{
    private static (C Rules, Board Board) NewGame(int players = 2, int variant = 0, int seed = 1)
    {
        var rules = new C(new Random(seed));
        var board = new Board(new BoardConfiguration(C.Size, 3) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, C.DealFrom + 77, C.DealCell, Player.X);
        return (rules, board);
    }

    /// <summary>Turns a card and reads it off the board (as anyone watching could).</summary>
    private static int Turn(C rules, Board board, Player p, int cell)
    {
        rules.ExecuteMove(board, -1, cell, p);
        return board.GetCount(cell) - 1;
    }

    /// <summary>Where every card is, found by turning pairs of cards as a player would and reading them.</summary>
    private static int[] Peek(int variant)
    {
        var cards = new int[C.Size * C.Size];
        // Turn each card as the first card of a fresh game of the same deal, to see it.
        foreach (int cell in C.Grid(variant))
        {
            var (r, b) = NewGame(variant: variant);
            cards[cell] = Turn(r, b, Player.X, cell);
        }
        return cards;
    }

    [Theory]
    [InlineData(0, 24)]
    [InlineData(1, 36)]
    [InlineData(2, 52)]
    public void Deal_LaysOutPairsFaceDown(int variant, int count)
    {
        var (_, board) = NewGame(variant: variant);
        var grid = C.Grid(variant).ToList();
        Assert.Equal(count, grid.Count);
        Assert.All(grid, c => Assert.Equal(PieceType.Pawn, board.GetPiece(c)));
        Assert.All(grid, c => Assert.Equal(0, board.GetCount(c))); // nothing on the card itself says what it is
        var cards = Peek(variant);
        var faces = grid.Select(c => cards[c]).ToList();
        Assert.Equal(count, faces.Distinct().Count());
        Assert.All(faces, f => Assert.Single(faces, g => C.Pair(f, g)));
        Assert.True(C.IsSecret(C.SecretRow * C.Size));
    }

    [Fact]
    public void APair_IsKept_AndThePlayerGoesAgain()
    {
        var cards = Peek(0);
        var (rules, board) = NewGame();
        var grid = C.Grid(0).ToList();
        int a = grid[0], b = grid.First(c => C.Pair(cards[a], cards[c]));
        Turn(rules, board, Player.X, a);
        var before = board.Clone();
        Turn(rules, board, Player.X, b);
        Assert.Equal(1, C.PairsOf(board, Player.X));
        Assert.Equal(PieceType.None, board.GetPiece(a));
        Assert.Equal(Player.X, C.ToAct(board));
        Assert.EndsWith(": a pair!", rules.Describe(before, board, -1, b, Player.X));
    }

    [Fact]
    public void NoPair_StaysUpUntilTheNextTurn_ThenTurnsBack()
    {
        var cards = Peek(0);
        var (rules, board) = NewGame();
        var grid = C.Grid(0).ToList();
        int a = grid[0], b = grid.First(c => c != a && !C.Pair(cards[a], cards[c]));
        Turn(rules, board, Player.X, a);
        Turn(rules, board, Player.X, b);
        Assert.Equal(Player.O, C.ToAct(board));
        Assert.True(C.IsFaceUp(board, a) && C.IsFaceUp(board, b));
        int c = grid.First(x => x != a && x != b);
        Turn(rules, board, Player.O, c);
        Assert.True(C.WasSeen(board, a) && C.WasSeen(board, b));
        Assert.Equal(0, board.GetCount(a));
    }

    [Fact]
    public void Hard_TakesAPairItHasSeen()
    {
        var cards = Peek(0);
        var (rules, board) = NewGame();
        var grid = C.Grid(0).ToList();
        int a = grid[0], partner = grid.First(c => C.Pair(cards[a], cards[c]));
        int other = grid.First(c => c != a && c != partner && !C.Pair(cards[a], cards[c]));
        // X shows a, then O shows the partner but misses: Hard (X) remembers both.
        Turn(rules, board, Player.X, a);
        Turn(rules, board, Player.X, other);
        int o2 = grid.First(c => c != a && c != partner && c != other && !C.Pair(cards[partner], cards[c]));
        Turn(rules, board, Player.O, partner);
        Turn(rules, board, Player.O, o2);
        int first = rules.ChooseAiMove(board, Player.X, Difficulty.Hard)!.Value % 10000;
        Turn(rules, board, Player.X, first);
        int second = rules.ChooseAiMove(board, Player.X, Difficulty.Hard)!.Value % 10000;
        Turn(rules, board, Player.X, second);
        Assert.Equal(1, C.PairsOf(board, Player.X));
    }

    [Theory]
    [InlineData(2, Difficulty.Easy, 0)]
    [InlineData(3, Difficulty.Medium, 1)]
    [InlineData(4, Difficulty.Hard, 2)]
    public void ComputerPlaysAGameThrough(int players, Difficulty difficulty, int variant)
    {
        var (rules, board) = NewGame(players, variant, seed: players);
        int moves = 0;
        while (rules.CheckResult(board) == GameResult.InProgress && moves++ < 2000)
        {
            var p = C.ToAct(board);
            int code = rules.ChooseAiMove(board, p, difficulty)!.Value;
            rules.ExecuteMove(board, code / 10000 - 1, code % 10000, p);
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
        Assert.Equal(C.Pairs(variant), Enumerable.Range(1, players).Sum(p => C.PairsOf(board, (Player)p)));
    }
}
