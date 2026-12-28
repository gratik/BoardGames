using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using R = BoardGames.App.Core.Services.PennyDropsRules;

namespace BoardGames.Tests.Core;

public class PennyDropsTests
{
    private static Board Start(R rules, int variant = 0, int seed = 7, int players = 2)
    {
        var board = new Board(new BoardConfiguration(R.Size, R.Size, 1) { Variant = variant, Players = players });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, TableGame.DealFrom + seed, TableGame.TurnCellOf(board), Player.X);
        return board;
    }

    private static int Pennies(Board board, int side) => ((R)new()).ScoreOf(board, side == 0 ? Player.X : Player.O)
        + Enumerable.Range(0, R.CountOf(board)).Count(k => board.GetPiece(R.WaitCell(side, k)) == PieceType.Pawn)
        + Enumerable.Range(0, R.W * PennyTable.Clock).Count(k => board.GetPiece(R.PlaceCell(side, k / PennyTable.Clock, k % PennyTable.Clock)) == PieceType.Pawn);

    private static List<(int From, int To)> Moves(R rules, Board board) =>
        [.. rules.GetAvailableMoves(board, TableGame.ToAct(board)).SelectMany(f => rules.GetValidDestinations(board, f, TableGame.ToAct(board)).Select(t => (f, t)))];

    /// <summary>Saved games are played again from their moves, so the first six rule sets must go on as they were before the seventh.</summary>
    [Fact]
    public void TheOlderRuleSets_PlayAsTheyAlwaysDid()
    {
        var expected = new Dictionary<(int Variant, int Seed), (int Turns, int X, int O, string Hash)>
        {
            [(0, 1)] = (18, 5, 2, "30E5BCB49C889850"), [(0, 2)] = (25, 5, 4, "BF2A629043F829B3"), [(0, 3)] = (26, 3, 5, "4CC2922F626EB7F4"),
            [(1, 1)] = (36, 1, 5, "A6F3BF0DAC563B8C"), [(1, 2)] = (100, 0, 3, "C4BEABE2DCC2C1A2"), [(1, 3)] = (100, 0, 2, "D85D4868A98E47DC"),
            [(2, 1)] = (18, 5, 2, "30E5BCB49C889850"), [(2, 2)] = (25, 5, 4, "BF2A629043F829B3"), [(2, 3)] = (26, 3, 5, "4CC2922F626EB7F4"),
            [(3, 1)] = (36, 1, 5, "A6F3BF0DAC563B8C"), [(3, 2)] = (100, 0, 3, "C4BEABE2DCC2C1A2"), [(3, 3)] = (100, 0, 2, "D85D4868A98E47DC"),
            [(4, 1)] = (56, 5, 4, "8A05C56562F2E1E9"), [(4, 2)] = (108, 0, 0, "9DF8330E8E4D511E"), [(4, 3)] = (108, 1, 2, "459FAD0D451F5FAD"),
            [(5, 1)] = (6, 0, 0, "BE84B42B83BCC89E"), [(5, 2)] = (6, 0, 0, "FAA7B869D3BB3928"), [(5, 3)] = (11, 0, 0, "65E3E086A4A10E68")
        };
        for (int variant = 0; variant <= 5; variant++)
        {
            for (int seed = 1; seed <= 3; seed++)
            {
                var rules = new R(new Random(seed));
                var board = Start(rules, variant, seed);
                ulong hash = 14695981039346656037UL;
                int turns = 0;
                while (rules.CheckResult(board) == GameResult.InProgress)
                {
                    var player = TableGame.ToAct(board);
                    int move = rules.ChooseAiMove(board, player, Difficulty.Medium)!.Value;
                    int from = move / 10000 - 1, to = move % 10000;
                    rules.ExecuteMove(board, from, to, player);
                    unchecked
                    {
                        hash = (hash ^ (ulong)(uint)from) * 1099511628211UL;
                        hash = (hash ^ (ulong)(uint)to) * 1099511628211UL;
                        hash = (hash ^ (ulong)(int)player) * 1099511628211UL;
                    }
                    turns++;
                }
                var want = expected[(variant, seed)];
                Assert.Equal((want.Turns, want.X, want.O, want.Hash), (turns, rules.ScoreOf(board, Player.X), rules.ScoreOf(board, Player.O), $"{hash:X16}"));
            }
        }
    }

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

    [Theory, InlineData(1, 2), InlineData(6, 2), InlineData(6, 4)]
    public void InOrder_TwoMediumComputers_SeldomRunIntoTheLimit(int variant, int players)
    {
        int unfinished = 0;
        const int Games = 40;
        Parallel.For(0, Games, seed =>
        {
            var rules = new R(new Random(seed));
            var board = Start(rules, variant, seed, players);
            while (rules.CheckResult(board) == GameResult.InProgress)
            {
                var player = TableGame.ToAct(board);
                int move = rules.ChooseAiMove(board, player, Difficulty.Medium)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, player);
            }
            if (board.GetCount(R.CountCell) >= R.Longest(board)) Interlocked.Increment(ref unfinished);
        });
        // Two turns deep all the way, nearly half of them did.
        Assert.True(unfinished <= Games / 5, $"{unfinished} of {Games} ran into the limit");
    }

    // ── Two colours each, for two or for two pairs ──────────────────

    /// <summary>Clears both sides and stands the wheels at nought, with these pennies home and the turn with this player.</summary>
    private static Board Bare(int players, Player turn, (int Copper, int Silver) first, (int Copper, int Silver) second)
    {
        var board = Start(new R(new Random(1)), 6, 1, players);
        for (int side = 0; side < 2; side++)
        {
            for (int k = 0; k < R.Ten; k++) board.UndoMove(R.WaitCell(side, k));
            var (copper, silver) = side == 0 ? first : second;
            board.SetCount(R.HomeCell(side), copper + silver);
            board.SetCount(R.CopperHomeCell(side), copper);
        }
        for (int w = 0; w < R.W; w++) { board.SetCount(R.StandCells + w, 0); board.SetCount(R.OpenCells + w, (1 << 2 * R.Clicks) - 1); } // every turn open
        board.MakeMove(TableGame.TurnCellOf(board), turn, board.GetPiece(TableGame.TurnCellOf(board)));
        return board;
    }

    private static void Put(Board board, int side, int wheel, int at, int penny)
    {
        board.MakeMove(R.PlaceCell(side, wheel, at), side == 0 ? Player.X : Player.O, PieceType.Pawn);
        board.SetCount(R.PlaceCell(side, wheel, at), penny);
    }

    [Theory, InlineData(2), InlineData(4)]
    public void TwoColours_TenPenniesWaitInTurnsOfColour(int players)
    {
        var board = Start(new R(new Random(8)), 6, 8, players);
        for (int side = 0; side < 2; side++)
        {
            Assert.Equal([1, 6, 2, 7, 3, 8, 4, 9, 5, 10], Enumerable.Range(0, R.Ten).Select(k => board.GetCount(R.WaitCell(side, k))));
            Assert.Equal((0, 0), (board.GetCount(R.HomeCell(side)), board.GetCount(R.CopperHomeCell(side))));
        }
        for (int at = 0; at < R.W * PennyTable.Clock; at++)
            Assert.Equal(board.GetPiece(R.PlaceCell(0, at / PennyTable.Clock, at % PennyTable.Clock)), board.GetPiece(R.PlaceCell(1, at / PennyTable.Clock, at % PennyTable.Clock)));
    }

    /// <summary>A penny one click from the foot of the bottom left wheel: is it home, and how many of each colour are then?</summary>
    [Theory]
    [InlineData(0, 0, 1, true, 1, 1), InlineData(0, 0, 6, true, 1, 0), InlineData(0, 0, 2, false, 0, 0), InlineData(0, 0, 7, false, 0, 0)]
    [InlineData(3, 1, 4, true, 5, 4), InlineData(3, 1, 7, true, 5, 3), InlineData(3, 1, 9, false, 4, 3), InlineData(5, 4, 10, true, 10, 5)]
    public void TwoColours_EachComesHomeInItsOwnOrder(int copper, int silver, int penny, bool home, int all, int coppers)
    {
        var rules = new R();
        var board = Bare(2, Player.X, (copper, silver), (0, 0));
        Put(board, 0, 3, 5, penny);
        rules.ExecuteMove(board, R.WheelCell(0, 3), R.TurnCell(true, 1), Player.X);
        Assert.Equal((all, coppers), (board.GetCount(R.HomeCell(0)), board.GetCount(R.CopperHomeCell(0))));
        // One too early goes back to the top, where it may fall in again at once.
        Assert.Equal(home ? 0 : 1, Pennies(board, 0) - all);
        Assert.Equal(all == R.Ten ? GameResult.XWins : GameResult.InProgress, rules.CheckResult(board));
    }

    /// <summary>Both sides' last penny comes home on the same click: the side that turned the wheel wins, whichever partner did it.</summary>
    [Theory]
    [InlineData(2, Player.X, GameResult.XWins), InlineData(2, Player.O, GameResult.OWins)]
    [InlineData(4, Player.X, GameResult.XWins), InlineData(4, Player.O, GameResult.OWins), InlineData(4, Player.P3, GameResult.XWins), InlineData(4, Player.P4, GameResult.OWins)]
    public void TwoColours_BothDoneAtOnce_TheSideThatTurnedWins(int players, Player turning, GameResult result)
    {
        var rules = new R();
        var board = Bare(players, turning, (4, 5), (4, 5));
        // The wheel at the first side's bottom left is the second's bottom right, and turns the other way there.
        Put(board, 0, 3, 5, 5);
        Put(board, 1, 4, 7, 5);
        int side = R.SideOf(turning);
        rules.ExecuteMove(board, R.WheelCell(side, side == 0 ? 3 : 4), R.TurnCell(side == 0, 1), turning);
        Assert.Equal((10, 10), (board.GetCount(R.HomeCell(0)), board.GetCount(R.HomeCell(1))));
        Assert.Equal(result, rules.CheckResult(board));
        Assert.Contains("whoever turned", rules.DescribeResult(board, p => $"{p}"));
    }

    [Fact]
    public void Pairs_TakeTurnsRoundTheTable_AndShareTheirSide()
    {
        var rules = new R(new Random(4));
        var starters = Enumerable.Range(0, 40).Select(seed => TableGame.ToAct(Start(rules, 6, seed, 4))).ToHashSet();
        Assert.Equal(4, starters.Count);
        var board = Start(rules, 6, 4, 4);
        for (int k = 0; k < 12; k++)
        {
            var player = TableGame.ToAct(board);
            int move = rules.ChooseAiMove(board, player, Difficulty.Medium)!.Value;
            Assert.Equal(R.SideOf(player), (move / 10000 - 1) / R.Size / R.W); // a wheel of their own side
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, player);
            Assert.Equal((Player)((int)player % 4 + 1), TableGame.ToAct(board));
        }
        Assert.True(rules.ArePartners(board, Player.X, Player.P3) && rules.ArePartners(board, Player.P4, Player.O));
        Assert.False(rules.ArePartners(board, Player.X, Player.O) || rules.ArePartners(board, Player.P3, Player.P4) || rules.ArePartners(board, Player.X, Player.X));
        Assert.Equal(rules.ScoreOf(board, Player.X), rules.ScoreOf(board, Player.P3));
        Assert.False(rules.ArePartners(Start(rules, 6), Player.X, Player.P3));
    }

    /// <summary>Whole games: no penny is lost, there is always something to say, the same moves give the same board, and Medium wins.</summary>
    [Theory, InlineData(2), InlineData(4)]
    public void TwoColours_WholeGames(int players)
    {
        int won = 0, finished = 0;
        const int Games = 24;
        Parallel.For(0, Games, seed =>
        {
            var rules = new R(new Random(seed));
            var board = Start(rules, 6, seed, players);
            var again = Start(new R(new Random(99)), 6, seed, players);
            while (rules.CheckResult(board) == GameResult.InProgress)
            {
                var player = TableGame.ToAct(board);
                Assert.Contains("must be ", rules.DescribePhase(board, player));
                var open = Moves(rules, board);
                int move = rules.ChooseAiMove(board, player, R.SideOf(player) == seed % 2 ? Difficulty.Medium : Difficulty.Easy)!.Value, from = move / 10000 - 1, to = move % 10000;
                Assert.Contains((from, to), open);
                var before = board.Clone();
                rules.ExecuteMove(board, from, to, player);
                new R().ExecuteMove(again, from, to, player);
                Assert.False(string.IsNullOrEmpty(rules.Describe(before, board, from, to, player)));
                Assert.Equal((R.Ten, R.Ten), (Pennies(board, 0), Pennies(board, 1)));
            }
            Assert.All(Enumerable.Range(0, board.CellCount), i => Assert.Equal((board[i], board.GetPiece(i), board.GetCount(i)), (again[i], again.GetPiece(i), again.GetCount(i))));
            Assert.InRange(board.GetCount(R.CountCell), 10, 200);
            if (rules.CheckResult(board) == (seed % 2 == 0 ? Player.X : Player.O).WinFor()) Interlocked.Increment(ref won);
            if (Math.Max(rules.ScoreOf(board, Player.X), rules.ScoreOf(board, Player.O)) == R.Ten) Interlocked.Increment(ref finished);
        });
        Assert.True(won >= Games * 3 / 4 && finished >= Games * 3 / 4, $"Medium won {won} and {finished} were finished, of {Games}");
    }

    [Fact]
    public void TwoColours_HardPlaysForItsSide()
    {
        var rules = new R();
        var board = Bare(4, Player.P4, (4, 5), (4, 5));
        Put(board, 0, 3, 2, 5);
        Put(board, 1, 4, 7, 5);
        int move = rules.ChooseAiMove(board, Player.P4, Difficulty.Hard)!.Value;
        rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.P4);
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));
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
