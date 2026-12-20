using System;
using System.Linq;
using C = BoardGames.App.Core.Services.CarromRules;
using P = BoardGames.App.Core.Services.CarromPhysics;

namespace BoardGames.Tests.Core;

/// <summary>Carrom: the start, placing and aiming, the physics, pocketing, the queen, fouls and the computer.</summary>
public class CarromTests
{
    private static (C Rules, Board Board) NewGame(int seed = 1)
    {
        var rules = new C(new Random(seed));
        var board = new Board(new BoardConfiguration(C.Size, 3));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>Clears the board, then puts the given coins at the given places (everything else pocketed to its own tray).</summary>
    private static void Setup(Board board, params (int Coin, double X, double Y)[] coins)
    {
        for (int k = 0; k < C.Coins; k++) board.SetCount(C.CoinCell(k), C.Pocketed + (k == C.Queen ? 0 : (int)C.ColourOf(k)) * 1000 + k);
        foreach (var (k, x, y) in coins) board.SetCount(C.CoinCell(k), C.EncodePos(x, y));
    }

    private static void Shoot(C rules, Board board, Player p, double sx, double tx, double ty, int power)
    {
        rules.ExecuteMove(board, C.PlaceFrom + 300 + (int)sx, C.StrikerCell, p);
        int angle = C.AngleTo(C.StrikerAt(board), (tx, ty));
        rules.ExecuteMove(board, C.AimFrom + angle, C.AimCell, p);
        rules.ExecuteMove(board, C.ShootFrom + power, C.TurnCell, p);
    }

    [Fact]
    public void TheStart()
    {
        var (rules, board) = NewGame();
        Assert.Equal(9, C.Left(board, Player.X));
        Assert.Equal(9, C.Left(board, Player.O));
        Assert.Equal((0.0, 0.0), C.CoinAt(board, C.Queen));
        Assert.Equal(Player.X, C.ToAct(board));
        Assert.Equal(-C.BaselineY, C.StrikerAt(board).Y);
        Assert.True(C.StrikerClear(board));
        // No two coins overlap.
        var pos = Enumerable.Range(0, C.Coins).Select(k => C.CoinAt(board, k)).ToList();
        for (int i = 0; i < pos.Count; i++)
            for (int j = i + 1; j < pos.Count; j++)
                Assert.True(Math.Sqrt(Math.Pow(pos[i].X - pos[j].X, 2) + Math.Pow(pos[i].Y - pos[j].Y, 2)) >= 2 * P.CoinRadius);
        Assert.DoesNotContain(rules.GetActions(board, Player.X), a => C.IsShoot(a.From)); // aim first
    }

    [Fact]
    public void ClickingPlacesAndAims()
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, -1, C.BaselineCell(Player.X, 0), Player.X);
        Assert.Equal(-234, C.StrikerAt(board).X);
        rules.ExecuteMove(board, -1, C.CoinCell(C.Queen), Player.X);
        Assert.Equal((0, 0), C.Aim(board));
        Assert.Equal(5, rules.GetActions(board, Player.X).Count(a => C.IsShoot(a.From)));
        Assert.Contains("Pick a strength", rules.DescribePhase(board, Player.X));
    }

    [Fact]
    public void AStraightShot_PocketsTheCoin_AndShootsAgain()
    {
        var (rules, board) = NewGame();
        Setup(board, (0, 0, 280), (9, -200, 0));
        var before = board.Clone();
        Shoot(rules, board, Player.X, 0, 0, 280, 4); // straight up: the coin runs to the far cushion, not a pocket
        Assert.True(C.OnBoard(board, 0));

        (rules, board) = NewGame();
        Setup(board, (0, 300, 300), (1, -300, 300), (9, -200, 0)); // two white: the last can't go before the queen
        // Line up the striker behind the coin, on the line to the top-right pocket.
        var pocket = P.Pockets[3];
        double ux = pocket.X - 300, uy = pocket.Y - 300, ul = Math.Sqrt(ux * ux + uy * uy);
        double gx = 300 - ux / ul * (P.CoinRadius + P.StrikerRadius), gy = 300 - uy / ul * (P.CoinRadius + P.StrikerRadius);
        before = board.Clone();
        Shoot(rules, board, Player.X, 150, gx, gy, 3);
        Assert.False(C.OnBoard(board, 0));
        Assert.Equal(Player.X, C.ToAct(board)); // pocketed one of yours: again
        Assert.Contains("pocketed 1 white", rules.Describe(before, board, C.ShootFrom + 3, C.TurnCell, Player.X));
    }

    [Fact]
    public void PocketingTheStriker_IsAFoul_AndAPocketedCoinComesBack()
    {
        var (rules, board) = NewGame();
        Setup(board, (1, 0, 100), (9, -200, 0), (10, 200, 0));
        // Shoot straight at the bottom-left pocket from the baseline's left end.
        Shoot(rules, board, Player.X, -234, -347.75, -347.75, 3);
        Assert.Equal(C.Outcome.StrikerFoul, (C.Outcome)board.GetCount(C.ResultCell) & C.Outcome.StrikerFoul);
        Assert.Equal(2, C.Left(board, Player.X)); // coin 1, and coin 0 back as the penalty
        Assert.Equal(Player.O, C.ToAct(board));
        Assert.StartsWith("Foul", rules.DescribePhase(board, Player.O));
    }

    [Fact]
    public void TheQueen_MustBeCovered()
    {
        var (rules, board) = NewGame();
        Setup(board, (C.Queen, 300, 300), (0, -300, 300), (9, 0, 0));
        var pocket = P.Pockets[3];
        double ux = pocket.X - 300, uy = pocket.Y - 300, ul = Math.Sqrt(ux * ux + uy * uy);
        double gx = 300 - ux / ul * (P.CoinRadius + P.StrikerRadius), gy = 300 - uy / ul * (P.CoinRadius + P.StrikerRadius);
        Shoot(rules, board, Player.X, 150, gx, gy, 3);
        Assert.Equal(1, C.QueenState(board));
        Assert.Equal(Player.X, C.ToAct(board)); // shoot again to cover
        Assert.Contains("cover", rules.DescribePhase(board, Player.X));
        Shoot(rules, board, Player.X, 0, 0, 100, 1); // a tap that pockets nothing
        Assert.Equal(0, C.QueenState(board));
        Assert.True(C.OnBoard(board, C.Queen)); // back to the centre (or near it)
        Assert.Equal(Player.O, C.ToAct(board));
    }

    [Fact]
    public void ClearingYourCoins_WithTheQueenCovered_Wins()
    {
        var (rules, board) = NewGame();
        Setup(board, (0, 300, 300), (9, -200, 0));
        board.MakeMove(C.QueenCell, Player.O, PieceType.Mark);
        board.SetCount(C.QueenCell, 2);
        var pocket = P.Pockets[3];
        double ux = pocket.X - 300, uy = pocket.Y - 300, ul = Math.Sqrt(ux * ux + uy * uy);
        double gx = 300 - ux / ul * (P.CoinRadius + P.StrikerRadius), gy = 300 - uy / ul * (P.CoinRadius + P.StrikerRadius);
        Shoot(rules, board, Player.X, 150, gx, gy, 3);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Contains("cleared", rules.DescribeResult(board, p => p.ToString()));
    }

    [Fact]
    public void YourLastCoin_BeforeTheQueen_IsAFoul()
    {
        var (rules, board) = NewGame();
        Setup(board, (0, 300, 300), (9, -200, 0), (C.Queen, 0, 0));
        var pocket = P.Pockets[3];
        double ux = pocket.X - 300, uy = pocket.Y - 300, ul = Math.Sqrt(ux * ux + uy * uy);
        double gx = 300 - ux / ul * (P.CoinRadius + P.StrikerRadius), gy = 300 - uy / ul * (P.CoinRadius + P.StrikerRadius);
        Shoot(rules, board, Player.X, 150, gx, gy, 3);
        Assert.True(((C.Outcome)board.GetCount(C.ResultCell)).HasFlag(C.Outcome.LastCoinFoul));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        Assert.True(C.Left(board, Player.X) >= 1);
    }

    [Fact]
    public void ThePhysics_SlowsAndStops_AndBouncesOffCushions()
    {
        var s = new P.Disc { X = 0, Y = 0, R = P.StrikerRadius, M = P.StrikerMass };
        P.Launch(s, 1000, 0, 5);
        P.Run([s]);
        Assert.Equal(0, s.Vx);
        Assert.True(Math.Abs(s.X) <= P.Half - P.StrikerRadius);
        Assert.True(s.Live);
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_PlaysLegalShots(Difficulty level)
    {
        var (rules, board) = NewGame(3);
        int shots = 0;
        for (int m = 0; m < 600 && shots < 12 && rules.CheckResult(board) == GameResult.InProgress; m++)
        {
            var p = C.ToAct(board);
            int code = rules.ChooseAiMove(board, p, level)!.Value;
            int from = code / 10000 - 1, to = code % 10000;
            Assert.Contains(to, rules.GetValidDestinations(board, from, p));
            rules.ExecuteMove(board, from, to, p);
            if (C.IsShoot(from)) shots++;
        }
        Assert.True(shots >= 1);
    }
}
