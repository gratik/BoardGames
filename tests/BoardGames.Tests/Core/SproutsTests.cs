using System;
using System.Diagnostics;
using System.Linq;
using S = BoardGames.App.Core.Services.SproutsRules;

namespace BoardGames.Tests.Core;

/// <summary>Sprouts: drawing lines between spots, steering, sprouting, three lines a spot, and the end.</summary>
public class SproutsTests
{
    private static (S Rules, Board Board) NewGame(int variant = 1, int seed = 1)
    {
        var rules = new S(new Random(seed));
        var board = new Board(new BoardConfiguration(S.Size, S.Size) { Variant = variant });
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static int Cell(int r, int c) => r * S.Size + c;
    private static int[] SpotsOf(Board b) => Enumerable.Range(S.Size, S.Size * S.Size - S.Size).Where(i => S.IsSpot(b, i)).ToArray();

    [Fact]
    public void JoiningTwoSpots_SproutsAThird()
    {
        var (rules, board) = NewGame();
        int a = Cell(12, 7), b = Cell(12, 17);
        Assert.Equal(2, SpotsOf(board).Length);
        Assert.Contains(a, rules.GetAvailableMoves(board, Player.X));
        Assert.Contains(b, rules.GetValidDestinations(board, a, Player.X));
        var before = board.Clone();
        rules.ExecuteMove(board, a, b, Player.X);
        Assert.Equal(3, SpotsOf(board).Length);
        Assert.Equal(1, S.Lines(board, a));
        Assert.Equal(1, S.Lines(board, b));
        int sprout = SpotsOf(board).Single(s => s != a && s != b);
        Assert.Equal(2, S.Lines(board, sprout));
        Assert.Equal("Joined spots 1 and 2, sprouting spot 3", rules.Describe(before, board, a, b, Player.X));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
    }

    [Fact]
    public void ALineCanBeSteered_ThroughFreePaper()
    {
        var (rules, board) = NewGame();
        int a = Cell(12, 7), b = Cell(12, 17), via = Cell(4, 12);
        Assert.Contains(via, rules.GetValidDestinations(board, a, Player.X));
        rules.ExecuteMove(board, a, via, Player.X);
        Assert.Equal(a, S.Drawing(board));
        Assert.Equal([via], rules.GetAvailableMoves(board, Player.X));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
        rules.ExecuteMove(board, via, b, Player.X);
        Assert.Equal(-1, S.Drawing(board));
        Assert.Equal(3, SpotsOf(board).Length);
        Assert.Contains(SpotsOf(board), s => s / S.Size < 10); // the sprout is up where the line went
    }

    [Fact]
    public void ALoop_NeedsTwoLives()
    {
        var (rules, board) = NewGame();
        int a = Cell(12, 7);
        Assert.Contains(a, rules.GetValidDestinations(board, a, Player.X));
        rules.ExecuteMove(board, a, a, Player.X);
        Assert.Equal(2, S.Lines(board, a));
        Assert.DoesNotContain(a, rules.GetValidDestinations(board, a, Player.O));
    }

    [Fact]
    public void TheGameEnds_AndTheLastToDrawWins()
    {
        for (int seed = 0; seed < 3; seed++)
        {
            var (rules, board) = NewGame(1, seed);
            var toMove = Player.X;
            int lines = 0;
            Player last = Player.None;
            while (rules.CheckResult(board) == GameResult.InProgress && lines < 20)
            {
                var move = rules.ChooseAiMove(board, toMove, Difficulty.Easy);
                Assert.NotNull(move);
                rules.ExecuteMove(board, move.Value / 10000 - 1, move.Value % 10000, toMove);
                last = toMove; lines++;
                toMove = toMove == Player.X ? Player.O : Player.X;
            }
            // Two spots: a game lasts at most 3 × 2 − 1 = 5 lines, and at least 2 × 2 = 4.
            Assert.InRange(lines, 4, 5);
            Assert.Equal(last.WinFor(), rules.CheckResult(board));
        }
    }

    [Fact]
    public void TheComputer_IsQuick_OnThreeSpots()
    {
        long slowest = 0;
        int lines = 0;
        Timing.Within(TimeSpan.FromMilliseconds(4000), () =>
        {
            var (rules, board) = NewGame(0, 2);
            var toMove = Player.X;
            slowest = 0;
            lines = 0;
            while (rules.CheckResult(board) == GameResult.InProgress && lines < 20)
            {
                var sw = Stopwatch.StartNew();
                var move = rules.ChooseAiMove(board, toMove, Difficulty.Hard)!.Value;
                slowest = Math.Max(slowest, sw.ElapsedMilliseconds);
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, toMove);
                toMove = toMove == Player.X ? Player.O : Player.X;
                lines++;
            }
            return TimeSpan.FromMilliseconds(slowest);
        });
        Assert.InRange(lines, 6, 8);
        Assert.True(slowest < 4000, $"slowest {slowest} ms");
    }

    [Fact]
    public void EveryCellOffered_StillLeadsToASpot()
    {
        for (int seed = 0; seed < 4; seed++)
        {
            var rng = new Random(seed);
            var (rules, board) = NewGame(seed, seed);
            var toMove = Player.X;
            for (int move = 0; move < 8 && rules.CheckResult(board) == GameResult.InProgress; move++)
            {
                var from = rules.GetAvailableMoves(board, toMove);
                int start = from[rng.Next(from.Count)];
                var offered = rules.GetValidDestinations(board, start, toMove);
                Assert.NotEmpty(offered);
                foreach (int to in offered.Where((c, i) => S.IsSpot(board, c) || i % 40 == 0))
                {
                    var after = board.Clone();
                    rules.ExecuteMove(after, start, to, toMove);
                    if (S.Drawing(after) >= 0)
                        Assert.Contains(rules.GetValidDestinations(after, S.Head(after), toMove), c => S.IsSpot(after, c));
                }
                rules.ExecuteMove(board, start, offered[rng.Next(offered.Count)], toMove);
                if (S.Drawing(board) < 0) toMove = toMove == Player.X ? Player.O : Player.X;
            }
        }
    }

    [Fact]
    public void WhereALineCanGo_IsWorkedOutQuickly()
    {
        var (rules, board) = NewGame(0);
        int from = rules.GetAvailableMoves(board, Player.X)[0];
        rules.GetValidDestinations(board, from, Player.X);
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 5; i++) rules.GetValidDestinations(board, from, Player.X);
        Assert.True(sw.ElapsedMilliseconds < 1000, $"{sw.ElapsedMilliseconds / 5} ms each");
    }
}
