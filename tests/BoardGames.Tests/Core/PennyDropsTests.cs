using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using R = BoardGames.App.Core.Services.PennyDropsRules;

namespace BoardGames.Tests.Core;

public class PennyDropsTests
{
    private static Board Start(R rules, int variant = 0, int seed = 7)
    {
        var board = new Board(new BoardConfiguration(R.Size, R.Size, 1) { Variant = variant });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, TableGame.DealFrom + seed, TableGame.TurnCellOf(board), Player.X);
        return board;
    }

    private static int Pennies(Board board, int side) => ((R)new()).ScoreOf(board, side == 0 ? Player.X : Player.O)
        + Enumerable.Range(0, R.Each).Count(k => board.GetPiece(R.WaitCell(side, k)) == PieceType.Pawn)
        + Enumerable.Range(0, R.W * PennyTable.Clock).Count(k => board.GetPiece(R.PlaceCell(side, k / PennyTable.Clock, k % PennyTable.Clock)) == PieceType.Pawn);

    private static List<(int From, int To)> Moves(R rules, Board board) =>
        [.. rules.GetAvailableMoves(board, TableGame.ToAct(board)).SelectMany(f => rules.GetValidDestinations(board, f, TableGame.ToAct(board)).Select(t => (f, t)))];

    [Fact]
    public void BothFacesStartAlike()
    {
        var rules = new R();
        for (int seed = 0; seed < 30; seed++)
        {
            var board = Start(rules, seed: seed);
            for (int w = 0; w < R.W; w++)
                for (int at = 0; at < PennyTable.Clock; at++)
                    Assert.Equal(board.GetPiece(R.PlaceCell(0, w, at)), board.GetPiece(R.PlaceCell(1, w, at)));
            Assert.Equal([1, 2, 3, 4, 5], Enumerable.Range(0, 5).Select(k => board.GetCount(R.WaitCell(1, k))));
        }
    }

    [Fact]
    public void AWheelTurnsTheOtherWayOnTheFarSide()
    {
        var t = new PennyTable { Resting = -1 };
        t.SetWheel(0, 0);
        t.Click(0, true);
        foreach (int n in PennyTable.Notches[0]) Assert.True(t.IsNotch(0, 0, (n + 1) % 12));
        foreach (int n in PennyTable.Notches[1]) Assert.True(t.IsNotch(1, 1, (n + 11) % 12));
    }

    [Fact]
    public void APennyFallsWhenTheNotchesMeet_AndComesHomeAtTheFoot()
    {
        var t = new PennyTable { Resting = -1 };
        for (int w = 0; w < 5; w++) t.SetWheel(w, 0);
        t.SetWheel(0, 11); // its notch at nought stands at 11
        t.SetPenny(0, 0, 5, 1);
        t.Click(0, true); // to 6, over the bottom left wheel's notch at the top
        Assert.Equal(1, t.Penny(0, 3, 0));
        for (int k = 0; k < 6; k++) t.Click(3, true);
        Assert.Equal(1, t.Home(0));
    }

    [Fact]
    public void InOrder_APennyOutOfTurnGoesBackToTheTop()
    {
        foreach (bool inOrder in new[] { false, true })
        {
            var t = new PennyTable { Resting = -1, InOrder = inOrder };
            for (int w = 0; w < 5; w++) t.SetWheel(w, 1);
            t.SetPenny(0, 3, 5, 3);
            t.Click(3, true);
            Assert.Equal(inOrder ? 0 : 1, t.Home(0));
            Assert.Equal(inOrder ? 3 : 0, t.Waiting(0, 0));
        }
    }

    [Fact]
    public void SomethingHasToFall_AndTheWheelJustTurnedRests()
    {
        var rules = new R(new Random(3));
        var rng = new Random(3);
        for (int seed = 0; seed < 20; seed++)
        {
            var board = Start(rules, seed % 4, seed);
            for (int k = 0; k < 15 && rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                var player = TableGame.ToAct(board);
                int side = player == Player.X ? 0 : 1, rest = board.GetCount(R.RestCell) - 1;
                var moves = Moves(rules, board);
                Assert.NotEmpty(moves);
                if (rest >= 0) Assert.DoesNotContain(moves, m => m.From == R.WheelCell(side, PennyTable.Seen(side, rest)));
                var (from, to) = moves[rng.Next(moves.Count)];
                var before = board.Clone();
                rules.ExecuteMove(board, from, to, player);
                bool fell = board.GetCount(R.QuietCell) == 0;
                Assert.Equal(fell, rules.Describe(before, board, from, to, player)!.Contains("drop"));
                if (!fell) Assert.All(moves, m => { var b = before.Clone(); rules.ExecuteMove(b, m.From, m.To, player); Assert.NotEqual(0, b.GetCount(R.QuietCell)); });
                Assert.Equal(5, Pennies(board, 0));
                Assert.Equal(5, Pennies(board, 1));
            }
        }
    }

    [Fact]
    public void WheelsStandWhereTheTurnsLeftThem()
    {
        var rules = new R(new Random(5));
        var board = Start(rules);
        for (int k = 0; k < 10; k++)
        {
            var moves = Moves(rules, board);
            rules.ExecuteMove(board, moves[k % moves.Count].From, moves[k % moves.Count].To, TableGame.ToAct(board));
            var fresh = new PennyTable();
            for (int w = 0; w < R.W; w++) fresh.SetWheel(w, board.GetCount(R.StandCells + w));
            for (int side = 0; side < 2; side++)
                for (int w = 0; w < R.W; w++)
                    for (int at = 0; at < 12; at++)
                        Assert.Equal(fresh.IsNotch(side, w, at), board[R.PlaceCell(side, w, at)] != Player.None);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ComputersFinishEveryGame_AndMediumBeatsEasy(int variant)
    {
        int won = 0;
        const int Games = 40;
        Parallel.For(0, Games, seed =>
        {
            var rules = new R(new Random(seed));
            var board = Start(rules, variant, seed);
            var medium = seed % 2 == 0 ? Player.X : Player.O;
            for (int k = 0; rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                Assert.True(k <= R.LongestGame);
                var player = TableGame.ToAct(board);
                int move = rules.ChooseAiMove(board, player, player == medium ? Difficulty.Medium : Difficulty.Easy)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, player);
            }
            if (rules.CheckResult(board) == medium.WinFor()) Interlocked.Increment(ref won);
        });
        Assert.True(won >= Games * 3 / 4, $"Medium won {won} of {Games}");
    }

    [Fact]
    public void HiddenFarSide_IsLeftOutOfWhatAPlayerSees()
    {
        var rules = new R(new Random(1));
        var board = Start(rules, variant: 2);
        var seen = ((IConcealing)rules).SeenBy(board, Player.X);
        Assert.NotEqual(Player.None, seen[R.WheelCell(0, 0)]);
        for (int w = 0; w < R.W; w++) for (int at = 0; at <= 12; at++) Assert.Equal(Player.None, seen[R.PlaceCell(1, w, at)]);
        Assert.Equal(0, seen.GetCount(R.WaitCell(1, 0)));
        Assert.Same(((IConcealing)rules).SeenBy(Start(rules), Player.X).GetType(), typeof(Board));
        var open = Start(rules);
        Assert.Same(open, ((IConcealing)rules).SeenBy(open, Player.X));
    }

    [Fact]
    public void TheOtherSide_LinesUpYourPennies_BeforeTheFirstTurn()
    {
        var rules = new R();
        var board = Start(rules, 4);
        var first = TableGame.ToAct(board);
        foreach (int penny in new[] { 5, 3, 4, 1, /* the last goes where it must */ 2, 5, 4, 3 })
        {
            var button = rules.GetActions(board, TableGame.ToAct(board)).Single(a => a.Label == $"Penny {penny}");
            rules.ExecuteMove(board, button.From, button.To, TableGame.ToAct(board));
        }
        int mine = first == Player.X ? 0 : 1;
        int[] Line(int side) => [.. Enumerable.Range(0, 5).Select(k => board.GetCount(R.WaitCell(side, k)))];
        Assert.Equal([5, 3, 4, 1, 2], Line(1 - mine));
        Assert.Equal([2, 5, 4, 3, 1], Line(mine));
        Assert.Equal(first, TableGame.ToAct(board));
        Assert.Empty(rules.GetActions(board, first));
        Assert.NotEmpty(Moves(rules, board));
    }

    [Theory, InlineData(true, 1), InlineData(false, -1)]
    public void Strict_APennyHomeOutOfOrder_LosesAtOnce(bool strict, int winner)
    {
        var t = new PennyTable { InOrder = true, Strict = strict, Resting = -1 };
        for (int w = 0; w < 5; w++) t.SetWheel(w, 0);
        t.SetPenny(0, 3, 5, 2);
        t.SetWaiting(0, 0, 1);
        t.Click(3, true);
        Assert.Equal((0, winner), (t.Home(0), t.Winner));
    }

    [Fact]
    public void Strict_TheGameEndsWithTheWinnerNamed()
    {
        for (int seed = 0; seed < 12; seed++)
        {
            var rules = new R(new Random(seed));
            var board = Start(rules, 5, seed);
            while (rules.CheckResult(board) == GameResult.InProgress)
            {
                int move = rules.ChooseAiMove(board, TableGame.ToAct(board), Difficulty.Easy)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, TableGame.ToAct(board));
            }
            if (board.GetCount(R.LostCell) is not (var lost and > 0)) continue;
            Assert.Equal((lost == 1 ? Player.O : Player.X).WinFor(), rules.CheckResult(board));
            Assert.Contains($"A penny of {(Player)lost}'s", rules.DescribeResult(board, p => p.ToString()));
            return;
        }
        Assert.Fail("no game was lost that way");
    }
}
