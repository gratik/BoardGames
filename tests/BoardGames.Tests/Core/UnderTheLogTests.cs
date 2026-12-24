using System;
using System.Collections.Generic;
using System.Linq;
using L = BoardGames.App.Core.Services.UnderTheLogRules;

namespace BoardGames.Tests.Core;

/// <summary>Under the Log: placing, each creature's move, one group and room to slide, winning, and the computer.</summary>
public class UnderTheLogTests
{
    private const int M = L.Middle;

    private static (L Rules, Board Board) NewGame(int variant = 0)
    {
        var rules = new L(new Random(1));
        var board = new Board(new BoardConfiguration(L.Size, L.Size) { Variant = variant });
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>A field with these piles on it, each a list of tiles from the bottom, and both sides' hands as at the start.</summary>
    private static (L Rules, Board Board) With(params (int Cell, (Player P, int Kind)[] Pile)[] piles)
    {
        var (rules, board) = NewGame(1);
        foreach (var (cell, pile) in piles)
            L.SetPile(board, cell, pile.Select((t, i) => L.Tile(t.P, t.Kind) << (4 * i)).Sum());
        return (rules, board);
    }

    private static (Player, int)[] X(int kind) => [(Player.X, kind)];
    private static (Player, int)[] O(int kind) => [(Player.O, kind)];
    private static int N(int cell, int d) => L.Neighbours(cell)[d];
    /// <summary>The cell reached by going along these directions in turn.</summary>
    private static int Go(params int[] way) => way.Aggregate(M, N);

    [Fact]
    public void TheFirstTilesTouch_ThenNewOnesTouchOnlyTheirOwn()
    {
        var (rules, board) = NewGame();
        Assert.DoesNotContain(L.HandCell(Player.X, L.Snail), rules.GetAvailableMoves(board, Player.X));
        Assert.Equal([M], rules.GetValidDestinations(board, L.HandCell(Player.X, L.Ant), Player.X));
        rules.ExecuteMove(board, L.HandCell(Player.X, L.Ant), M, Player.X);
        Assert.Equal(6, rules.GetValidDestinations(board, L.HandCell(Player.O, L.Ant), Player.O).Count);
        rules.ExecuteMove(board, L.HandCell(Player.O, L.Ant), N(M, 0), Player.O);
        Assert.Equal(new[] { N(M, 2), N(M, 3), N(M, 4) }.Order(), rules.GetValidDestinations(board, L.HandCell(Player.X, L.Snail), Player.X).Order());
    }

    [Fact]
    public void TheSnailMustBeOutByTheFourthTurn_AndNothingMovesBefore()
    {
        var (rules, board) = NewGame();
        foreach (int kind in new[] { L.Ant, L.Spider, L.Cricket })
        {
            foreach (var p in new[] { Player.X, Player.O })
                rules.ExecuteMove(board, L.HandCell(p, kind), rules.GetValidDestinations(board, L.HandCell(p, kind), p)[p == Player.X ? 0 : ^1], p);
        }
        Assert.Equal([L.HandCell(Player.X, L.Snail)], rules.GetAvailableMoves(board, Player.X));
    }

    [Fact]
    public void EachCreatureMovesItsOwnWay()
    {
        // A straight row of three; the creature at the right-hand end.
        int end = Go(0), left = Go(3);
        List<int> From(int kind)
        {
            var (rules, board) = With((left, O(L.Spider)), (M, X(L.Snail)), (end, X(kind)));
            return [.. rules.GetValidDestinations(board, end, Player.X)];
        }
        Assert.Equal(new[] { Go(1), Go(5) }.Order(), rulesSnail().Order());
        Assert.Equal(new[] { Go(1), Go(5), M }.Order(), From(L.Beetle).Order());
        Assert.Equal([N(left, 3)], From(L.Cricket));
        Assert.Equal(new[] { N(left, 2), N(left, 4) }.Order(), From(L.Spider).Order());
        Assert.Equal(7, From(L.Ant).Count); // the 8 places round two tiles, less where it stands
        Assert.Equal(new[] { N(left, 2), N(left, 3), N(left, 4), Go(2), Go(4) }.Order(), From(L.Ladybird).Order());
        Assert.Equal(From(L.Snail).Count, From(L.Gnat).Count); // it touches a snail, so moves like one

        List<int> rulesSnail() => From(L.Snail);
    }

    [Fact]
    public void TheGroupMustHold_AndATileNeedsRoomToSlide()
    {
        var (rules, board) = With((Go(3), O(L.Snail)), (M, X(L.Ant)), (Go(0), X(L.Snail)));
        Assert.Empty(rules.GetValidDestinations(board, M, Player.X)); // it joins the other two

        // Five tiles round the middle and an ant in it: the one gap is too tight to creep out of.
        (rules, board) = With((M, X(L.Ant)), (Go(0), X(L.Snail)), (Go(1), O(L.Ant)), (Go(2), O(L.Ant)), (Go(3), O(L.Snail)), (Go(4), O(L.Ant)));
        Assert.Empty(rules.GetValidDestinations(board, M, Player.X));
        // A cricket jumps out.
        L.SetPile(board, M, L.Tile(Player.X, L.Cricket));
        Assert.Equal(5, rules.GetValidDestinations(board, M, Player.X).Count);
    }

    [Fact]
    public void ABeetleOnTop_HoldsTheTileBelow_AndThePileIsItsColour()
    {
        var (rules, board) = With((M, O(L.Snail)), (Go(0), X(L.Beetle)), (Go(0, 0), X(L.Snail)), (Go(3), O(L.Ant)));
        Assert.Empty(rules.GetValidDestinations(board, Go(0), Player.X)); // pinned
        (rules, board) = With((M, O(L.Snail)), (Go(1), X(L.Beetle)), (Go(0), X(L.Snail)), (Go(3), O(L.Ant)));
        rules.ExecuteMove(board, Go(1), M, Player.X);
        Assert.Equal(Player.X, board[M]);
        Assert.DoesNotContain(M, rules.GetAvailableMoves(board, Player.O));
        Assert.Contains(M, rules.GetAvailableMoves(board, Player.X));
        rules.ExecuteMove(board, M, Go(1), Player.X);
        Assert.Equal(L.Tile(Player.O, L.Snail), board.GetCount(M));
    }

    [Fact]
    public void HemmingInASnailWins_AndTheComputerDoesIt()
    {
        var (rules, board) = With((M, O(L.Snail)), (Go(0), X(L.Snail)), (Go(1), O(L.Ant)), (Go(2), O(L.Spider)), (Go(3), X(L.Spider)), (Go(4), O(L.Cricket)), (Go(3, 3), X(L.Ant)));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        int move = rules.ChooseAiMove(board, Player.X, Difficulty.Medium)!.Value;
        rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Equal(6, rules.GetWinningLine(board)!.Length);
    }

    [Fact]
    public void AGroupThatWandersToTheEdge_ComesBackToTheMiddle_Unchanged()
    {
        var (rules, board) = With((1 * L.Size + 1, X(L.Snail)), (1 * L.Size + 2, O(L.Snail)));
        rules.ExecuteMove(board, L.HandCell(Player.X, L.Ant), 1 * L.Size, Player.X);
        int ant = Enumerable.Range(0, board.CellCount).Single(c => L.IsHex(c) && board.GetCount(c) == L.Tile(Player.X, L.Ant));
        Assert.InRange(ant % L.Size, 4, 7);
        Assert.InRange(ant / L.Size, 4, 7);
        Assert.Equal(L.Tile(Player.X, L.Snail), board.GetCount(ant + 1));
        Assert.Equal(L.Tile(Player.O, L.Snail), board.GetCount(ant + 2));
    }

    // ── The pillbug ─────────────────────────────────────────────────

    /// <summary>X's pillbug in the middle with its snail to the left and O's ant to the right, whose own snail is beyond X's.</summary>
    private static (L Rules, Board Board) Rolling()
    {
        var (rules, board) = NewGame(2);
        L.SetPile(board, M, L.Pack([(Player.X, L.Pillbug)]));
        L.SetPile(board, M - 1, L.Pack(X(L.Snail)));
        L.SetPile(board, M - 2, L.Pack(O(L.Snail)));
        L.SetPile(board, M + 1, L.Pack(O(L.Ant)));
        return (rules, board);
    }

    [Fact]
    public void Piles_KeepBothPillbugs()
    {
        (Player, int)[] pile = [(Player.O, L.Pillbug), (Player.X, L.Beetle), (Player.O, L.Gnat)];
        Assert.Equal(pile, L.Layers(L.Pack(pile)));
        Assert.Equal((Player.X, L.Pillbug), Assert.Single(L.Layers(L.Pack([(Player.X, L.Pillbug)]))));
    }

    [Fact]
    public void ThePillbug_RollsAnEnemyTileOverItsBack_WhichThenRests()
    {
        var (rules, board) = Rolling();
        Assert.Contains(M + 1, rules.GetAvailableMoves(board, Player.X));
        Assert.DoesNotContain(M - 1, rules.GetAvailableMoves(board, Player.O)); // only a pillbug may touch the other side's tiles
        var to = rules.GetValidDestinations(board, M + 1, Player.X);
        Assert.Equal(L.Neighbours(M).Where(n => n != M + 1 && n != M - 1).Order(), to);
        var before = board.Clone();
        rules.ExecuteMove(board, M + 1, to[0], Player.X);
        Assert.Equal((Player.O, L.Ant), L.Layers(board.GetCount(to[0]))[^1]);
        Assert.Contains("rolls the red ant", rules.Describe(before, board, M + 1, to[0], Player.X));
        Assert.DoesNotContain(to[0], rules.GetAvailableMoves(board, Player.O)); // rolled, so it rests a turn
    }

    [Fact]
    public void ThePillbug_CantRollATileJustMoved_ButCanOneJustPlaced()
    {
        var (rules, board) = Rolling();
        int to = rules.GetValidDestinations(board, M + 1, Player.O).First(t => L.Neighbours(M).Contains(t));
        var moved = board.Clone();
        rules.ExecuteMove(moved, M + 1, to, Player.O);
        Assert.DoesNotContain(to, rules.GetAvailableMoves(moved, Player.X));

        int spot = rules.GetValidDestinations(board, L.HandCell(Player.O, L.Beetle), Player.O)[0];
        rules.ExecuteMove(board, L.HandCell(Player.O, L.Beetle), spot, Player.O);
        Assert.Equal(0, board.GetCount(L.LastCell));
    }

    [Fact]
    public void OnlyTheFourteenTileGame_HasPillbugs()
    {
        Assert.Equal(0, NewGame(1).Board.GetCount(L.HandCell(Player.X, L.Pillbug)));
        Assert.Equal(1, NewGame(2).Board.GetCount(L.HandCell(Player.O, L.Pillbug)));
    }
}
