using System;
using System.Collections.Generic;
using System.Linq;
using R = BoardGames.App.Core.Services.TileRummyRules;
using V = BoardGames.App.Core.Services.TileRummySolver;

namespace BoardGames.Tests.Core;

/// <summary>Tile Rummy: sets, the first meld, rearranging, putting back, the solver and the computer.</summary>
public class TileRummyTests
{
    /// <summary>A tile from "k7", "r12"…; a second copy with a trailing '.'; "*" and "*." are the jokers.</summary>
    private static int T(string s) => s[0] == '*' ? (s.Length > 1 ? 106 : 105) : "krbo".IndexOf(s[0]) * 26 + int.Parse(s[1..].TrimEnd('.')) + (s.EndsWith('.') ? 13 : 0);
    private static List<int> Ts(string s) => [.. s.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(T)];

    private static (R Rules, Board Board) NewGame(int players = 2, int seed = 7, int variant = 0)
    {
        var rules = new R(new Random(1));
        var board = new Board(new BoardConfiguration(R.Size, R.Size) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, R.DealFrom + seed, board.CellCount - 1, Player.X);
        return (rules, board);
    }

    /// <summary>X to play with this rack and these sets on the table, one to a row.</summary>
    private static (R Rules, Board Board) With(string rack, bool melded, params string[] sets) => With(0, rack, melded, sets);

    private static (R Rules, Board Board) With(int variant, string rack, bool melded, params string[] sets)
    {
        var (rules, board) = NewGame(variant: variant);
        board.MakeMove(board.CellCount - 1, Player.X, PieceType.None);
        void Put(int cell, int tile, Player p) { board.MakeMove(cell, p, PieceType.Mark); board.SetCount(cell, tile); }
        for (int k = 0; k < R.RackSize; k++) board.UndoMove(R.RackCell(Player.X, k));
        var tiles = Ts(rack);
        for (int k = 0; k < tiles.Count; k++) Put(R.RackCell(Player.X, k), tiles[k], Player.X);
        for (int r = 0; r < sets.Length; r++)
        {
            var set = Ts(sets[r]);
            for (int k = 0; k < set.Count; k++) { Put(r * R.Size + k, set[k], Player.None); board.SetCount(R.Before + r * R.Size + k, set[k]); }
        }
        board.SetCount(R.MeldCells, melded ? 1 : 0);
        return (rules, board);
    }

    private static void Move(R rules, Board board, string tile, int to) =>
        rules.ExecuteMove(board, Enumerable.Range(0, R.Plates).First(c => board.GetCount(c) == T(tile)), to, Player.X);

    [Theory]
    [InlineData("k3 k4 k5", 12), InlineData("k5 k3 k4", 12), InlineData("r7 b7 o7 k7", 28), InlineData("k3 * k5", 12), InlineData("k12 k13 *", 36), InlineData("b9 * *.", 27)]
    [InlineData("k3 k4", 0), InlineData("k3 k4 r5", 0), InlineData("r7 r7. b7", 0), InlineData("k12 k13 k1", 0), InlineData("k3 * k6", 0), InlineData("r7 b7 o7 k7 *", 0)]
    public void SetsAreRunsAndGroups(string tiles, int value) => Assert.Equal(value, V.AsSet(Ts(tiles))?.Value ?? 0);

    [Fact]
    public void TheDeal_FourteenEach_AndASecretPool()
    {
        var (rules, board) = NewGame(4);
        Assert.All(Enumerable.Range(1, 4), p => Assert.Equal(14, R.RackOf(board, (Player)p).Count));
        Assert.Equal(106 - 56, R.InPool(board));
        Assert.True(rules.IsSecret(R.Pool + 3) && rules.IsPrivate(R.RackCell(Player.O, 0), PieceType.Mark));
        Assert.Equal(106, Enumerable.Range(R.Pool, 106).Select(board.GetCount).Distinct().Count());
    }

    [Fact]
    public void TheFirstSetsMustComeToThirty_OnTheirOwn()
    {
        var (rules, board) = With("k8 k9 k10 r11 b2 o2 r2", false, "r8 r9 r10");
        Assert.DoesNotContain(R.DoneFrom, rules.GetAvailableMoves(board, Player.X));
        Assert.Empty(rules.GetValidDestinations(board, 0, Player.X));       // the table isn't X's to move yet
        for (int k = 0; k < 3; k++) Move(rules, board, $"k{8 + k}", 3 * R.Size + k);
        Assert.DoesNotContain(R.DoneFrom, rules.GetAvailableMoves(board, Player.X)); // 27 points
        for (int k = 0; k < 3; k++) Move(rules, board, new[] { "b2", "o2", "r2" }[k], 5 * R.Size + k);
        Assert.Contains(R.DoneFrom, rules.GetAvailableMoves(board, Player.X));       // 33
        rules.ExecuteMove(board, R.DoneFrom, 0, Player.X);
        Assert.Equal(Player.O, R.ToAct(board));
        Assert.Equal([T("r11")], R.RackOf(board, Player.X));
    }

    [Fact]
    public void ATileCanComeBack_AndEverythingCanBePutBack()
    {
        var (rules, board) = With("k8 k9 r11", true, "r8 r9 r10");
        Move(rules, board, "r11", 3);
        Assert.Contains(R.DoneFrom, rules.GetAvailableMoves(board, Player.X));
        Move(rules, board, "r8", 100);
        Assert.DoesNotContain(R.DoneFrom, rules.GetAvailableMoves(board, Player.X));
        Assert.DoesNotContain(rules.GetValidDestinations(board, 100, Player.X), c => R.RackOwner(c) == Player.X); // not X's tile
        Assert.Contains(rules.GetValidDestinations(board, 3, Player.X), c => R.RackOwner(c) == Player.X);
        rules.ExecuteMove(board, R.BackFrom, 0, Player.X);
        Assert.Equal(T("r8"), board.GetCount(0));
        Assert.Equal(3, R.RackOf(board, Player.X).Count);
        Assert.Equal(0, board.GetCount(100));
    }

    [Fact]
    public void TheSolver_TakesATableApart()
    {
        // The 7s can only be used by taking one from the end of each run.
        var made = V.Solve(Ts("k4 k5 k6 k7 r7 r8 r9 r10"), Ts("b7 k1"))!;
        Assert.Contains(made, s => s.Count == 3 && s.All(t => V.NumberOf(t) == 7));
        Assert.Equal(9, made.Sum(s => s.Count));
        Assert.Null(V.Solve(Ts("k4 k5"), []));
        // Two jokers on the table must stay there.
        Assert.Equal(7, V.Solve(Ts("k4 * k6 r1 b1 *."), Ts("o1 k13"))!.Sum(s => s.Count));
    }

    [Fact]
    public void TheSolver_AgreesWithTryingEveryArrangement()
    {
        var rng = new Random(5);
        for (int round = 0; round < 60; round++)
        {
            var tiles = Enumerable.Range(1, 106).OrderBy(_ => rng.Next()).Where(t => t > 104 || V.NumberOf(t) is >= 4 and <= 8 && t % 3 != round % 3).Take(10).ToList();
            var made = V.Solve([], tiles)!;
            Assert.All(made, s => Assert.NotNull(V.AsSet(s)));
            Assert.True(made.SelectMany(s => s).All(tiles.Contains) && made.SelectMany(s => s).Distinct().Count() == made.Sum(s => s.Count));
            Assert.Equal(Best(tiles, 0), Used(made), 6);
        }

        static double Used(IEnumerable<IEnumerable<int>> sets) => sets.SelectMany(s => s).Sum(t => V.IsJoker(t) ? -0.8 : 1 + V.NumberOf(t) * 0.01);
        static double Best(List<int> tiles, int from)
        {
            double best = 0;
            for (int mask = 1; mask < 1 << tiles.Count; mask++)
            {
                if ((mask & 1) == 0 && from == 1) continue;
                var set = tiles.Where((_, k) => (mask >> k & 1) == 1).ToList();
                if (set.Count is < 3 or > 6 || V.AsSet(set) is null) continue;
                double v = Used([set]);
                best = Math.Max(best, v + Best(tiles.Where((_, k) => k > System.Numerics.BitOperations.TrailingZeroCount(mask) && (mask >> k & 1) == 0).ToList(), 0));
            }
            return best;
        }
    }

    [Theory, InlineData(2, Difficulty.Hard), InlineData(3, Difficulty.Medium), InlineData(4, Difficulty.Hard), InlineData(2, Difficulty.Easy), InlineData(3, Difficulty.Hard, 1), InlineData(3, Difficulty.Medium, 4)]
    public void TheComputersPlayAWholeGame_AndTheTableIsAlwaysInSets(int players, Difficulty level, int variant = 0)
    {
        var (rules, board) = NewGame(players, variant: variant);
        for (int k = 0; k < 2400 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            var p = R.ToAct(board);
            int move = rules.ChooseAiMove(board, p, level)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
            Assert.Equal(106 - R.InPool(board), Enumerable.Range(0, R.Plates).Count(c => board.GetCount(c) > 0));
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
    }

    [Theory]
    [InlineData("k3 * k5", "k3 * k5 k6", null)]                        // adding is always allowed
    [InlineData("k3 * k5 k6", "* k5 k6|k3 r3 b3", "black 4")]          // taking the 3 isn't, while the joker is a 4
    [InlineData("k3 * k5", "k3 k4 k5|r9 b9 *", null)]                  // replaced, and used elsewhere
    [InlineData("k3 * k5", "k4 k5 k6|r3 b3 k3 *", null)]               // replaced, then the set is free
    [InlineData("r7 b7 *", "r7 b7 o7|k1 k2 *", null)]                  // either missing colour will do
    [InlineData("r7 b7 *", "r6 r7 *|b7 b8 b9", "black 7 or orange 7")]
    public void ATiedJoker_HasToBeReplaced(string before, string after, string? needs)
    {
        var trouble = R.JokerTrouble([Ts(before)], [.. after.Split('|').Select(Ts)]);
        if (needs is null) Assert.Null(trouble); else Assert.Contains(needs, trouble);
    }

    [Fact]
    public void TheComputer_KeepsToTheJokerRule()
    {
        // With free jokers the 3 could be had by moving the joker; tied, the black 3 stays where it is.
        foreach (int variant in new[] { 0, 1 })
        {
            var (rules, board) = With(variant, "r3 b3 k13", true, "k3 * k5 k6");
            int move = rules.ChooseAiMove(board, Player.X, Difficulty.Hard)!.Value;
            Assert.Equal(variant == 0 ? R.SolveFrom + 2 : R.DrawFrom, move / 10000 - 1);
        }
    }

    [Theory, InlineData(false, 1), InlineData(true, 3)]
    public void WhenTimeRunsOut_AHalfDoneTurnCostsThreeTiles(bool tried, int drawn)
    {
        var (rules, board) = With(2, "k8 k9 r11", true, "r8 r9 r10");
        var round = rules.RoundNow(board)!.Value;
        Assert.Equal((Player.X, R.TurnSeconds), (round.Player, round.Seconds));
        if (tried) Move(rules, board, "k8", 100);
        Assert.Equal(round.Key, rules.RoundNow(board)!.Value.Key);   // the same clock runs on
        rules.ExecuteMove(board, round.From, round.To, Player.X);
        Assert.Equal((3 + drawn, Player.O, 0), (R.RackOf(board, Player.X).Count, R.ToAct(board), board.GetCount(100)));
        Assert.NotEqual(round.Key, rules.RoundNow(board)!.Value.Key);
    }

    [Fact]
    public void WhenTimeRunsOut_ATurnThatStandsIsKept()
    {
        var (rules, board) = With(2, "k8 k9 r11", true, "r8 r9 r10");
        Move(rules, board, "r11", 3);
        rules.ExecuteMove(board, R.TimeFrom, 0, Player.X);
        Assert.Equal((2, T("r11")), (R.RackOf(board, Player.X).Count, board.GetCount(3)));
        Assert.Null(NewGame().Rules.RoundNow(NewGame().Board));      // no clock in the usual game
    }

    [Fact]
    public void InAMatch_TheWinnerScoresWhatTheOthersHaveLeft_AndTheNextRoundIsDealt()
    {
        var (rules, board) = With(3, "r11", true, "r8 r9 r10");
        int left = R.RackOf(board, Player.O).Sum(t => V.IsJoker(t) ? 30 : V.NumberOf(t));
        Move(rules, board, "r11", 3);
        rules.ExecuteMove(board, R.DoneFrom, 0, Player.X);
        Assert.Equal((left, -left, GameResult.InProgress), (rules.ScoreOf(board, Player.X), rules.ScoreOf(board, Player.O), rules.CheckResult(board)));
        var next = Assert.Single(rules.GetActions(board, Player.X));
        rules.ExecuteMove(board, next.From, next.To, Player.X);
        Assert.Equal((14, 14, 78, 0), (R.RackOf(board, Player.X).Count, R.RackOf(board, Player.O).Count, R.InPool(board), board.GetCount(3)));
        Assert.Equal(left, rules.ScoreOf(board, Player.X));
    }
}
