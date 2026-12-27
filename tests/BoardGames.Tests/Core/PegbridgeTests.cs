using System;
using System.Diagnostics;
using System.Linq;
using static BoardGames.App.Core.Services.PegbridgeRules;

namespace BoardGames.Tests.Core;

/// <summary>Pegbridge: the pegboard, knight's-move links that can't cross, chains, the pie rule, and the computer.</summary>
public class PegbridgeTests
{
    private readonly PegbridgeRules _rules = new(new Random(1));

    private static int H(string name) => Parse(name);

    private static Board Empty() => new(new BoardConfiguration(Size, Size));

    private void Play(Board board, Player p, params string[] holes)
    {
        foreach (var name in holes) _rules.ExecuteMove(board, -1, H(name), p);
    }

    [Fact]
    public void TheBoard_Has572Holes_AndEachSideKeepsOffTheOthersEdges()
    {
        Assert.Equal(Size * Size - 4, Holes.Count);
        Assert.False(IsHole(H("a24")));
        Assert.False(IsHole(H("x1")));
        Assert.True(MayUse(H("e24"), Player.X));
        Assert.False(MayUse(H("e24"), Player.O));
        Assert.True(MayUse(H("a5"), Player.O));
        Assert.False(MayUse(H("a5"), Player.X));
        Assert.Equal("e20", HoleName(H("e20")));
    }

    [Fact]
    public void APeg_LinksToOwnPegsAKnightsMoveAway()
    {
        var board = Empty();
        Play(board, Player.X, "e20", "f18");
        Assert.Equal(1, System.Numerics.BitOperations.PopCount((uint)Links(board, H("e20"))));
        Assert.Equal(1, System.Numerics.BitOperations.PopCount((uint)Links(board, H("f18"))));
        Play(board, Player.X, "g20"); // a knight's move from f18, but two squares from e20
        Assert.Equal(2, System.Numerics.BitOperations.PopCount((uint)Links(board, H("f18"))));
        Assert.Equal(1, System.Numerics.BitOperations.PopCount((uint)Links(board, H("e20"))));
        Play(board, Player.O, "g19"); // nothing of Black's nearby: no links
        Assert.Equal(0, Links(board, H("g19")));
    }

    [Fact]
    public void ALink_CantCrossAnother()
    {
        var board = Empty();
        Play(board, Player.X, "e20", "f18");
        Play(board, Player.O, "d19", "f20"); // a knight's move apart, but the link would cross e20–f18
        Assert.Equal(0, Links(board, H("d19")));
        Assert.Equal(0, Links(board, H("f20")));
        Assert.True(Blocked(board, H("d19"), Enumerable.Range(0, 8).First(d => Step(H("d19"), d) == H("f20"))));
    }

    [Fact]
    public void AChainOfLinks_JoiningYourEdges_Wins()
    {
        var board = Empty();
        var chain = Enumerable.Range(0, 12).Select(k => k * 2 * Size + (k % 2 == 0 ? 10 : 11)).Append(23 * Size + 13).ToArray();
        foreach (int cell in chain.SkipLast(1)) _rules.ExecuteMove(board, -1, cell, Player.X);
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board));
        Assert.Equal(1, Distance(board, Player.X));
        _rules.ExecuteMove(board, -1, chain[^1], Player.X);
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board));
        Assert.Equal(0, Distance(board, Player.X));
        Assert.Equal(chain, _rules.GetWinningLine(board));
    }

    [Fact]
    public void PegsThatAreNotLinked_DontMakeAChain()
    {
        var board = Empty();
        // Every other row, but straight down: two holes apart, not a knight's move.
        foreach (int r in Enumerable.Range(0, Size).Where(r => r % 2 == 0 || r == Last)) _rules.ExecuteMove(board, -1, r * Size + 10, Player.X);
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board));
    }

    [Fact]
    public void BlackMayTakeRedsFirstPeg_MirroredAcrossTheDiagonal()
    {
        var board = Empty();
        Assert.Empty(_rules.GetActions(board, Player.X));
        Play(board, Player.X, "e24"); // on Red's edge, which Black may not use: mirrored it lands on Black's
        Assert.Single(_rules.GetActions(board, Player.O));
        _rules.ExecuteMove(board, -1, SwapMove, Player.O);
        Assert.Equal(Player.None, board[H("e24")]);
        Assert.Equal(Player.O, board[Mirror(H("e24"))]);
        Assert.True(MayUse(Mirror(H("e24")), Player.O));
        Assert.Equal("Swap (pie rule)", _rules.Describe(board, board, -1, SwapMove, Player.O));
        Assert.DoesNotContain(SwapMove, _rules.GetValidDestinations(board, -1, Player.X));
    }

    [Fact]
    public void TheComputer_FinishesAChain()
    {
        var board = Empty();
        var chain = Enumerable.Range(0, 12).Select(k => k * 2 * Size + (k % 2 == 0 ? 10 : 11)).ToArray();
        foreach (int cell in chain) _rules.ExecuteMove(board, -1, cell, Player.X);
        foreach (var name in new[] { "c10", "c12", "e3" }) _rules.ExecuteMove(board, -1, H(name), Player.O);
        int move = _rules.ChooseAiMove(board, Player.X, Difficulty.Medium)!.Value;
        var after = board.Clone();
        _rules.ExecuteMove(after, -1, move, Player.X);
        Assert.Equal(GameResult.XWins, _rules.CheckResult(after));
    }

    [Fact]
    public void Notation_CountsLinks_AndTheScreenReaderNamesEdges()
    {
        var board = Empty();
        Play(board, Player.X, "e20");
        var after = board.Clone();
        Play(after, Player.X, "f18");
        Assert.Equal("f18, 1 link", _rules.Describe(board, after, -1, H("f18"), Player.X));
        Assert.Equal("e20", _rules.Describe(Empty(), board, -1, H("e20"), Player.X));
        string Read(Board b, string name) => CellDescription.Describe(GameType.Pegbridge, H(name), Size, b[H(name)], b.GetPiece(H(name)), b.GetCount(H(name)));
        Assert.Equal("f18, Red peg, 1 link", Read(after, "f18"));
        Assert.Equal("e24, Red's edge, empty", Read(after, "e24"));
        Assert.Equal("a5, Black's edge, empty", Read(after, "a5"));
        Assert.Equal("Not a hole", Read(after, "a24"));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_PlaysLegalMoves_Quickly(Difficulty difficulty)
    {
        var slowest = TimeSpan.Zero;
        Timing.Within(TimeSpan.FromSeconds(5), () =>
        {
            var board = Empty();
            var p = Player.X;
            slowest = TimeSpan.Zero;
            for (int ply = 0; ply < 30 && _rules.CheckResult(board) == GameResult.InProgress; ply++)
            {
                var watch = Stopwatch.StartNew();
                int to = _rules.ChooseAiMove(board, p, difficulty)!.Value;
                slowest = watch.Elapsed > slowest ? watch.Elapsed : slowest;
                Assert.Contains(to, _rules.GetValidDestinations(board, -1, p));
                _rules.ExecuteMove(board, -1, to, p);
                p = p == Player.X ? Player.O : Player.X;
            }
            return slowest;
        });
        Assert.True(slowest < TimeSpan.FromSeconds(5), $"slowest move {slowest.TotalSeconds:0.0}s");
    }
}
