using System;
using System.Diagnostics;
using System.Linq;
using C = BoardGames.App.Core.Services.CornerstonesRules;

namespace BoardGames.Tests.Core;

/// <summary>Cornerstones: the shapes, the starting squares, corners but never edges, turning, points, the end and the computer.</summary>
public class CornerstonesTests
{
    private static (C Rules, Board Board) NewGame(int players = 2, int variant = 0, int seed = 1)
    {
        var rules = new C(new Random(seed));
        var board = new Board(new BoardConfiguration(C.Size, C.Size) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static int At(int row, int col) => row * C.Size + col;
    private static int Shape(string drawn) => Array.IndexOf(C.Drawn, drawn);
    private static void Place(C rules, Board board, string shape, int turning, int at) =>
        rules.ExecuteMove(board, C.PlaceFrom + Shape(shape) * 8 + turning, at, C.ToAct(board));

    [Fact]
    public void ThereAreTwentyOneShapes_AllDifferent_EightyNineSquares()
    {
        Assert.Equal(21, C.Shapes);
        Assert.Equal(89, C.Squares.Sum(s => s[0].Length));
        var looks = C.Squares.Select(ts => ts.Select(t => string.Join(' ', t.Select(q => (q.R - t.Min(x => x.R)) * 8 + q.C - t.Min(x => x.C)).Order())).Order().First());
        Assert.Equal(21, looks.Distinct().Count());
        Assert.All(C.Squares, s => Assert.All(s, t => Assert.Contains((0, 0), t)));
    }

    [Fact]
    public void TheFirstShape_CoversTheStart_AndTheNextTouchesOnlyAtACorner()
    {
        var (rules, board) = NewGame();
        Assert.Equal([C.StartOf(board, 0)], C.Spots(board, Shape("#"), 0));
        Place(rules, board, "#", 0, At(9, 4));
        Place(rules, board, "#", 0, At(4, 9));
        Assert.Equal(Player.X, C.ToAct(board));
        var spots = C.Spots(board, Shape("##"), 0);
        Assert.DoesNotContain(At(9, 5), spots); // along an edge
        Assert.Contains(At(10, 5), spots);      // from the corner
        Assert.DoesNotContain(At(12, 5), spots); // touching nothing
    }

    [Fact]
    public void PickingUp_TurningAndPlacing_AreClicks()
    {
        var (rules, board) = NewGame();
        int tray = C.TrayRow * C.Size + Shape("####/#...");
        rules.ExecuteMove(board, -1, tray, Player.X);
        Assert.Equal(Shape("####/#..."), C.InHand(board));
        rules.ExecuteMove(board, C.FlipFrom, C.HandCell, Player.X);
        rules.ExecuteMove(board, C.RotateFrom, C.HandCell, Player.X);
        int turning = C.Turning(board);
        Assert.Equal(5, turning);
        int to = rules.GetValidDestinations(board, -1, Player.X)[0];
        rules.ExecuteMove(board, -1, to, Player.X);
        Assert.Equal(5, C.PointsOf(board, Player.X));
        Assert.Equal(Player.O, C.ToAct(board));
        Assert.Equal(0, C.Left(board, 0) >> Shape("####/#...") & 1);
        Assert.All(C.Squares[Shape("####/#...")][turning], q => Assert.Equal(Player.X, board[to + q.R * C.Size + q.C]));
    }

    [Fact]
    public void TwoColoursEach_OrASharedOne_OnTheBigBoard()
    {
        var (rules, board) = NewGame(2, 1);
        Assert.Equal([Player.X, Player.O, Player.X, Player.O], Enumerable.Range(0, 4).Select(c => C.OwnerOf(board, c)!.Value));
        (rules, board) = NewGame(3);
        Assert.Null(C.OwnerOf(board, 3));
        foreach (var expected in new[] { Player.X, Player.O, Player.P3, Player.X })
        {
            Assert.Equal(expected, C.ToAct(board));
            Place(rules, board, "#", 0, C.StartOf(board, C.ColourInTurn(board)));
        }
        for (int c = 0; c < 3; c++)
        {
            int move = rules.ChooseAiMove(board, C.ToAct(board), Difficulty.Easy)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, C.ToAct(board));
        }
        Assert.Equal(3, C.ColourInTurn(board));
        Assert.Equal(Player.O, C.ToAct(board)); // the shared colour goes round
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    [InlineData(4, 1)]
    public void AWholeGame_KeepsToTheCorners_AndPointsAreSquares(int players, int variant)
    {
        long slowest = 0;
        Board board = null!;
        Timing.Within(TimeSpan.FromMilliseconds(3000), () =>
        {
            var (rules, freshBoard) = NewGame(players, variant, 5);
            board = freshBoard;
            slowest = 0;
            int moves = 0;
            while (rules.CheckResult(board) == GameResult.InProgress && moves++ < 100)
            {
                var clock = Stopwatch.StartNew();
                int move = rules.ChooseAiMove(board, C.ToAct(board), moves % 2 == 0 ? Difficulty.Hard : Difficulty.Medium)!.Value;
                slowest = Math.Max(slowest, clock.ElapsedMilliseconds);
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, C.ToAct(board));
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
            return TimeSpan.FromMilliseconds(slowest);
        });
        Assert.True(slowest < 3000, $"slowest {slowest} ms");
        // No two shapes of a colour share an edge.
        for (int r = 0; r < 20; r++)
            for (int c = 0; c < 20; c++)
                foreach (int d in new[] { 1, C.Size })
                {
                    int a = At(r, c), b = a + d;
                    if (board.GetCount(a) == 0 || c == 19 && d == 1 || r == 19 && d == C.Size || board.GetCount(b) == 0) continue;
                    if (board[a] == board[b] && board.GetCount(a) % 10 == board.GetCount(b) % 10 || board.GetCount(a) % 10 == 3 && board.GetCount(b) % 10 == 3)
                        Assert.Equal(board.GetCount(a), board.GetCount(b));
                }
        foreach (var p in PlayerTurns.InPlay(players))
        {
            int squares = Enumerable.Range(0, C.TrayRow * C.Size).Count(i => i % C.Size < 20 && board[i] == p && board.GetCount(i) % 10 != 3);
            Assert.InRange(C.PointsOf(board, p) - squares, 0, 40);
        }
    }
}
