using System;
using System.Linq;

namespace BoardGames.Tests.Core;

/// <summary>Yut Nori, Sho and Tâb: the throws, the ways round their boards, stacks, captures and extra throws.</summary>
public class ThrowRaceTests
{
    private static Board NewBoard(ThrowRace rules, int players = 2, int variant = 0)
    {
        var board = new Board(new BoardConfiguration(RaceState.Size, RaceState.Size) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        return board;
    }

    private static Board With(ThrowRace rules, Action<RaceState> change, int players = 2, int variant = 0)
    {
        var board = NewBoard(rules, players, variant);
        var s = RaceState.Load(board);
        change(s);
        s.Save(board);
        return board;
    }

    private static RaceState Throw(ThrowRace rules, Board board, int fall, Player p = Player.X)
    {
        rules.ExecuteMove(board, ThrowRace.ThrowFrom + fall, RaceState.ThrownCell, p);
        return RaceState.Load(board);
    }

    private static RaceState Move(ThrowRace rules, Board board, int from, int to, Player p = Player.X)
    {
        rules.ExecuteMove(board, from, to, p);
        return RaceState.Load(board);
    }

    private const int Hand = RaceState.HomeStart, Home = RaceState.DoneStart;

    [Fact]
    public void State_ComesBackAsItWasSaved()
    {
        var board = With(new TabRules(), s => { s.Pending = [1, 4, -1]; s.Thrown = 5; s.Throwing = false; s.Turn = 1; s.Own[3] = 0x8001; s.Put(40, 1, 3, true); });
        var s = RaceState.Load(board);
        Assert.Equal([1, 4, -1], s.Pending);
        Assert.Equal((5, false, 1, 0x8001), (s.Thrown, s.Throwing, s.Turn, s.Own[3]));
        Assert.Equal((1, 3, true), (s.Owner[40], s.Count[40], s.Marked[40]));
    }

    // ── Yut Nori ────────────────────────────────────────────────────

    [Theory]
    [InlineData(0b0000, 0, 5)]
    [InlineData(0b0100, 0, 1)]
    [InlineData(0b0110, 0, 2)]
    [InlineData(0b1111, 0, 4)]
    [InlineData(0b0001, 0, 1)]
    [InlineData(0b0001, 1, -1)] // the marked stick alone
    [InlineData(0b0010, 1, 1)]
    public void Yut_CountsTheFlatSides(int fall, int variant, int value) => Assert.Equal(value, YutNoriRules.Value(fall, variant));

    [Theory]
    [InlineData(4, 1, true, 20)]    // the first corner's diagonal
    [InlineData(4, 1, false, 5)]
    [InlineData(4, 3, true, 22)]    // into the middle
    [InlineData(4, 5, true, 24)]    // and on through it the way it was going
    [InlineData(9, 4, true, 27)]    // the second corner's leads home
    [InlineData(22, 3, true, 19)]
    [InlineData(22, 3, false, 14)]
    [InlineData(24, 1, false, 14)]
    [InlineData(3, 2, true, 5)]     // passing a corner doesn't turn
    [InlineData(18, 1, false, 19)]
    [InlineData(18, 2, false, YutNoriRules.Off)]
    [InlineData(20, -1, false, 4)]
    public void Yut_WaysRoundTheBoard(int from, int steps, bool diagonal, int to) => Assert.Equal(to, YutNoriRules.Reach(from, steps, diagonal));

    [Fact]
    public void Yut_FourThrowsAgainAndTheThrowsAreUsedInAnyOrder()
    {
        var rules = new YutNoriRules();
        var board = NewBoard(rules);
        Assert.True(Throw(rules, board, 0b1111).Throwing);
        var s = Throw(rules, board, 0b0011);
        Assert.Equal([4, 2], s.Pending);
        Assert.Equal([1, 3], rules.GetValidDestinations(board, Hand, Player.X).Order());
        s = Move(rules, board, Hand, 1);
        Assert.Equal((0, 4), (s.Turn, Assert.Single(s.Pending)));
    }

    [Fact]
    public void Yut_CapturingSendsTheStackBackAndThrowsAgain()
    {
        var rules = new YutNoriRules();
        var board = With(rules, s => { s.Put(2, 1, 3); s.Home[1] = 1; });
        Throw(rules, board, 0b0111);
        var s = Move(rules, board, Hand, 2);
        Assert.Equal((0, 1, 4, 0, true), (s.Owner[2], s.Count[2], s.Home[1], s.Turn, s.Throwing));
    }

    [Fact]
    public void Yut_StacksRunTogetherAndTheLastOnesHomeWin()
    {
        var rules = new YutNoriRules();
        var board = With(rules, s => { s.Home[0] = 0; s.Done[0] = 1; s.Put(16, 0, 1); s.Put(18, 0, 2); });
        Throw(rules, board, 0b0011);
        Assert.Equal(3, Move(rules, board, 16, 18).Count[18]);
        Throw(rules, board, 0b0001, Player.O);
        Move(rules, board, Hand + 1, 0, Player.O);
        Throw(rules, board, 0b0001);
        Assert.Equal([19], rules.GetValidDestinations(board, 18, Player.X)); // on the start, not yet past it
        Move(rules, board, 18, 19);
        Throw(rules, board, 0b0001, Player.O);
        Move(rules, board, Hand + 1, 0, Player.O);
        Throw(rules, board, 0b0001);
        Move(rules, board, 19, Home);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public void Yut_BackDoWithNothingOnTheBoardIsLost()
    {
        var rules = new YutNoriRules();
        var board = NewBoard(rules, 3, 1);
        Assert.Equal(1, Throw(rules, board, 0b0001).Turn);
    }

    // ── Sho ─────────────────────────────────────────────────────────

    private static int Dice(int a, int b) => (a - 1) * 6 + b - 1;

    [Fact]
    public void Sho_FirstEntryIsTwoCoinsAndThreeWithALowThrow()
    {
        var rules = new ShoRules();
        var board = NewBoard(rules);
        Throw(rules, board, Dice(2, 3));
        var s = Move(rules, board, Hand, 4);
        Assert.Equal((2, 7, 1), (s.Count[4], s.Home[0], s.Turn));
        Throw(rules, board, Dice(1, 2), Player.O);
        Assert.Equal(3, Move(rules, board, Hand + 1, 2, Player.O).Count[2]);
    }

    [Fact]
    public void Sho_LargerStacksBlockAndEqualOnesAreKilled()
    {
        var rules = new ShoRules();
        var board = With(rules, s => { s.Put(10, 0, 2); s.Put(15, 1, 3); s.Put(16, 1, 2); s.Home[0] = 7; s.Home[1] = 4; });
        Throw(rules, board, Dice(2, 3));
        Assert.Empty(rules.GetValidDestinations(board, 10, Player.X));
        board = With(rules, s => { s.Put(10, 0, 2); s.Put(16, 1, 2); s.Home[0] = 7; s.Home[1] = 7; });
        Throw(rules, board, Dice(3, 3));
        var s = Move(rules, board, 10, 16);
        Assert.Equal((0, 2, 9, 0, true), (s.Owner[16], s.Count[16], s.Home[1], s.Turn, s.Throwing));
    }

    [Fact]
    public void Sho_FirstCoinsKillAnyStackWithoutAnotherThrow()
    {
        var rules = new ShoRules();
        var board = With(rules, s => { s.Put(4, 1, 5); s.Home[1] = 4; });
        Throw(rules, board, Dice(1, 4));
        var s = Move(rules, board, Hand, 4);
        Assert.Equal((0, 3, 9, 1), (s.Owner[4], s.Count[4], s.Home[1], s.Turn));
    }

    [Fact]
    public void Sho_PaRaKeepsBothThrows_SeparatelyOrTogether()
    {
        var rules = new ShoRules();
        var board = With(rules, s => { s.Put(20, 0, 2); s.Home[0] = 7; });
        Assert.True(Throw(rules, board, Dice(1, 1)).Throwing);
        Throw(rules, board, Dice(2, 3));
        Assert.Equal([22, 25, 27], rules.GetValidDestinations(board, 20, Player.X).Order());
        Assert.Equal([5], Move(rules, board, 20, 22).Pending);
        Assert.Equal(1, Move(rules, board, 22, 27).Turn);
    }

    [Fact]
    public void Sho_ThreeAndSixBringsTheWholeHandBack()
    {
        var rules = new ShoRules();
        var board = With(rules, s => s.Own[0] = 1);
        Throw(rules, board, Dice(3, 6));
        Assert.Equal(9, Move(rules, board, Hand, 8).Count[8]);
        board = NewBoard(rules); // but not at the start of the game
        Throw(rules, board, Dice(6, 3));
        Assert.Equal(2, Move(rules, board, Hand, 8).Count[8]);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void Sho_LastStackKillOnlyEndsTheTurnInTheNewRules(int variant, bool extra)
    {
        var rules = new ShoRules();
        var board = With(rules, s => { s.Put(5, 0, 1); s.Put(10, 1, 1); s.Pending = [5]; s.Throwing = false; }, 2, variant);
        var s = Move(rules, board, 5, 10);
        Assert.Equal(extra ? (0, true) : (1, true), (s.Turn, s.Throwing));
    }

    [Fact]
    public void Sho_KillingOneOfTwoKeepsTheExtraThrowInBothRules()
    {
        foreach (int variant in new[] { 0, 1 })
        {
            var rules = new ShoRules();
            var board = With(rules, s => { s.Put(5, 0, 1); s.Put(10, 1, 1); s.Put(12, 1, 1); s.Pending = [5]; s.Throwing = false; }, 2, variant);
            var s = Move(rules, board, 5, 10);
            Assert.Equal((0, true), (s.Turn, s.Throwing));
        }
    }

    [Fact]
    public void Sho_PaRaWaitingThrowIsDroppedOnlyForTheLastStackInTheNewRules()
    {
        foreach (int variant in new[] { 0, 1 })
        {
            var rules = new ShoRules();
            var board = With(rules, s => { s.Put(5, 0, 1); s.Put(10, 1, 1); s.Pending = [2, 5]; s.Throwing = false; }, 2, variant);
            var s = Move(rules, board, 5, 10);
            Assert.Equal(variant == 1 ? (1, true) : (0, true), (s.Turn, s.Throwing));
            if (variant == 1) Assert.Empty(s.Pending);
        }
    }

    [Fact]
    public void Sho_KillingTheLastStackWhileEnteringEndsTheTurnInTheNewRules()
    {
        var rules = new ShoRules();
        var board = With(rules, s => { s.Put(4, 1, 1); s.Pending = [5]; s.Throwing = false; }, 2, 1);
        var s = Move(rules, board, Hand, 4);
        Assert.Equal((1, true), (s.Turn, s.Throwing));
    }

    [Fact]
    public void Sho_ThreeAndFourPlayerLastKillUsesTheKilledSide()
    {
        var rules = new ShoRules();
        var board = With(rules, s => { s.Turn = 1; s.Put(5, 1, 1); s.Put(10, 2, 1); s.Pending = [5]; s.Throwing = false; }, 3, 1);
        var s = Move(rules, board, 5, 10, Player.O);
        Assert.Equal((2, true), (s.Turn, s.Throwing));

        board = With(rules, s => { s.Turn = 2; s.Put(5, 0, 1); s.Put(10, 1, 1); s.Pending = [5]; s.Throwing = false; }, 4, 1);
        s = Move(rules, board, 5, 10, Player.P3);
        Assert.Equal((3, true), (s.Turn, s.Throwing));
    }

    [Fact]
    public void Sho_LeftOverOffersOnlyAnotherStackAndNoCoins()
    {
        var rules = new ShoRules();
        var board = With(rules, s => { s.Put(61, 0, 1); s.Put(10, 0, 1); s.Pending = [7]; s.Throwing = false; }, 2, 1);
        var s = Move(rules, board, 61, Home);
        Assert.Empty(rules.GetValidDestinations(board, Hand, Player.X));
        Assert.Equal([10], rules.GetAvailableMoves(board, Player.X));
        Assert.Contains("4 left over", rules.DescribePhase(board, Player.X));
    }

    [Fact]
    public void Sho_LeftOverExactlyHomeAndNoUsableStackPassTheTurn()
    {
        var rules = new ShoRules();
        var board = With(rules, s => { s.Put(60, 0, 1); s.Put(10, 0, 1); s.Pending = [4]; s.Throwing = false; }, 2, 1);
        var s = Move(rules, board, 60, Home);
        Assert.Equal((1, true), (s.Turn, s.Throwing));

        board = With(rules, s => { s.Put(61, 0, 1); s.Put(10, 0, 1); s.Put(14, 1, 2); s.Pending = [7]; s.Throwing = false; }, 2, 1);
        s = Move(rules, board, 61, Home);
        Assert.Equal((1, true), (s.Turn, s.Throwing));
    }

    [Fact]
    public void Sho_ASecondStackCanGoHomeAndAWaitingThrowOfTheSameValueRemains()
    {
        var rules = new ShoRules();
        var board = With(rules, s => { s.Put(61, 0, 1); s.Put(60, 0, 1); s.Pending = [7]; s.Throwing = false; }, 2, 1);
        var s = Move(rules, board, 61, Home);
        Assert.Equal(1, s.Done[0]);
        s = Move(rules, board, 60, Home);
        Assert.Equal(2, s.Done[0]);
        Assert.Equal((1, true), (s.Turn, s.Throwing));

        board = With(rules, s => { s.Put(63, 0, 1); s.Put(10, 0, 1); s.Pending = [5, 4]; s.Throwing = false; }, 2, 1);
        s = Move(rules, board, 63, Home);
        Assert.Equal([4, 4], s.Pending);
        s = Move(rules, board, 10, 14);
        Assert.Equal([4], s.Pending);
    }

    [Fact]
    public void Sho_LastCoinsHomeWinsEvenWithSomeLeftOver()
    {
        var rules = new ShoRules();
        var board = With(rules, s => { s.Done[0] = 8; s.Put(61, 0, 1); s.Pending = [5]; s.Throwing = false; }, 2, 1);
        Move(rules, board, 61, Home);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    // ── Tâb ─────────────────────────────────────────────────────────

    [Fact]
    public void Tab_OnlyATabWakesAMan()
    {
        var rules = new TabRules();
        var board = NewBoard(rules);
        Assert.Equal(1, Throw(rules, board, 0b0011).Turn); // two: nobody can move
        board = NewBoard(rules);
        Throw(rules, board, 0b0001);
        Throw(rules, board, 0b0011);
        Assert.Equal([27], rules.GetAvailableMoves(board, Player.X)); // the others' next square holds a sleeping man
        var s = Move(rules, board, 27, 20);
        Assert.Equal((0, false), (s.Owner[20], s.Marked[20]));
        Assert.Equal(18, rules.GetValidDestinations(board, 20, Player.X).Single());
    }

    [Theory]
    [InlineData(0, 27, false, 20)]  // X: the bottom row's end leads up
    [InlineData(0, 14, false, 7)]
    [InlineData(0, 13, true, 6)]    // into the enemy's row
    [InlineData(0, 13, false, 20)]  // or round again
    [InlineData(0, 0, false, 7)]    // and out of it at the far end
    [InlineData(1, 0, false, 7)]    // O: mirrored
    [InlineData(1, 13, false, 20)]
    [InlineData(1, 14, true, 21)]
    [InlineData(1, 14, false, 7)]
    [InlineData(1, 27, false, 20)]
    public void Tab_WayRound(int seat, int from, bool raid, int to) => Assert.Equal(to, TabRules.Step(seat, from, 7, raid));

    [Fact]
    public void Tab_RaidersWaitForTheirOwnRowToEmpty()
    {
        var rules = new TabRules();
        var board = With(rules, s => { for (int k = 0; k < 28; k++) s.Put(k, -1, 0); s.Put(4, 0, 1); s.Put(21, 0, 1, true); s.Put(10, 1, 1); s.Pending = [2]; s.Throwing = false; });
        Assert.Empty(rules.GetAvailableMoves(board, Player.X));
        board = With(rules, s => { for (int k = 0; k < 28; k++) s.Put(k, -1, 0); s.Put(4, 0, 1); s.Put(10, 1, 1); s.Pending = [2]; s.Throwing = false; });
        Assert.Equal([2], rules.GetValidDestinations(board, 4, Player.X));
    }

    [Fact]
    public void Tab_AStackWearsDownWhenItComesRoundAndATabTakesOneOff()
    {
        var rules = new TabRules();
        Board Stack(int at, int v) => With(rules, s => { for (int k = 0; k < 28; k++) s.Put(k, -1, 0); s.Put(at, 0, 3); s.Put(0, 1, 1, true); s.Pending = [v]; s.Throwing = false; });
        var board = Stack(13, 1);
        Assert.Equal(1, Move(rules, board, 13, 20).Count[20]);     // back into the first middle row
        board = Stack(16, 1);
        var s = Move(rules, board, ThrowRace.SingleFrom + 16, 15); // one steps off
        Assert.Equal((2, 1), (s.Count[16], s.Count[15]));
        board = Stack(14, 1);
        Assert.Equal(3, Move(rules, board, 14, 7).Count[7]);       // a row that is new to them
    }

    [Fact]
    public void Tab_TakingTheLastManWins()
    {
        var rules = new TabRules();
        var board = With(rules, s => { for (int k = 0; k < 28; k++) s.Put(k, -1, 0); s.Put(18, 0, 1); s.Put(16, 1, 2); s.Pending = [2]; s.Throwing = false; });
        Move(rules, board, 18, 16);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    // ── Pairs and further rule sets ─────────────────────────────────

    [Theory, InlineData(2, 0, true), InlineData(3, YutNoriRules.Waiting, false)]
    public void Yut_ABackDo_WithNoHorseOut(int variant, int to, bool asDo)
    {
        var rules = new YutNoriRules();
        var board = NewBoard(rules, 2, variant);
        Assert.Equal(asDo ? 1 : -1, Throw(rules, board, 0b0001).Pending.Single());
        var s = Move(rules, board, Hand, to);
        Assert.Equal((0, 3, 1), (s.Owner[to], s.Home[0], s.Turn));
        if (asDo) return;

        // Only another back-do moves it, and that brings it home.
        board = With(rules, x => { x.Home[0] = 3; x.Put(YutNoriRules.Waiting, 0, 1); }, 2, 3);
        Throw(rules, board, 0b0110);
        Assert.Equal([Hand], rules.GetAvailableMoves(board, Player.X));
        board = With(rules, x => { x.Home[0] = 3; x.Put(YutNoriRules.Waiting, 0, 1); }, 2, 3);
        Throw(rules, board, 0b0001);
        Assert.Equal(1, Move(rules, board, YutNoriRules.Waiting, Home).Done[0]);
    }

    [Fact]
    public void Pairs_ShareTheirPieces_AndWinTogether()
    {
        foreach (var (rules, variant, all) in new (ThrowRace, int, int)[] { (new YutNoriRules(), 4, 4), (new ShoRules(), 0, 9) })
        {
            var board = NewBoard(rules, 4, variant);
            Assert.Equal([all, all, 0, 0], RaceState.Load(board).Home);
            Assert.True(rules.ArePartners(board, Player.X, Player.P3));
            Assert.False(rules.ArePartners(board, Player.X, Player.P4));

            board = With(rules, s => { s.Turn = 2; s.Home[0] = 0; s.Done[0] = all - 1; s.Put(18, 0, 1); }, 4, variant);
            if (rules is ShoRules) board = With(rules, s => { s.Turn = 2; s.Home[0] = 0; s.Done[0] = all - 1; s.Put(62, 0, 1); }, 4);
            int fall = rules is ShoRules ? 2 : 0b0110, from = rules is ShoRules ? 62 : 18;
            Throw(rules, board, fall, Player.P3);
            Move(rules, board, from, Home, Player.P3);
            Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        }
    }

    [Theory, InlineData(3, 11), InlineData(4, 15)]
    public void Tab_HasLongerBoards(int variant, int width)
    {
        var s = RaceState.Load(NewBoard(new TabRules(), 2, variant));
        Assert.Equal((width, width), (s.OnTrack(0), s.OnTrack(1)));
    }

    [Fact]
    public void Sho_OldRuleSets_RecordTheMediumBaseline()
    {
        (GameResult Winner, int Moves)[] baseline =
        [
            (GameResult.OWins, 204), (GameResult.XWins, 196), (GameResult.OWins, 216), (GameResult.XWins, 134),
            (GameResult.OWins, 126), (GameResult.XWins, 230), (GameResult.OWins, 186), (GameResult.OWins, 162),
            (GameResult.XWins, 204), (GameResult.XWins, 164), (GameResult.OWins, 182), (GameResult.XWins, 240),
            (GameResult.OWins, 148), (GameResult.OWins, 188), (GameResult.OWins, 176), (GameResult.OWins, 176),
            (GameResult.XWins, 174), (GameResult.OWins, 194), (GameResult.OWins, 146), (GameResult.OWins, 256),
        ];
        for (int seed = 1; seed <= 20; seed++)
        {
            var rules = new ShoRules(new Random(seed));
            var board = NewBoard(rules, 2, 0);
            int moves = 0;
            for (; moves < 6000 && rules.CheckResult(board) == GameResult.InProgress; moves++)
            {
                var p = (Player)(RaceState.Load(board).Turn + 1);
                int move = rules.ChooseAiMove(board, p, Difficulty.Medium)!.Value;
                rules.ExecuteMove(board, move / 10_000 - 1, move % 10_000, p);
            }
            var winner = rules.CheckResult(board);
            Assert.NotEqual(GameResult.InProgress, winner);
            Assert.Equal(baseline[seed - 1], (winner, moves));
        }
    }

    [Fact]
    public void Sho_NewRuleSets_WholeGamesKeepAllCoinsAndSavedPositions()
    {
        foreach (int players in new[] { 2, 3, 4 })
        foreach (Difficulty difficulty in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
        {
            var rules = new ShoRules(new Random(100 + players * 10 + (int)difficulty));
            var board = NewBoard(rules, players, 1);
            for (int moves = 0; moves < 6000 && rules.CheckResult(board) == GameResult.InProgress; moves++)
            {
                var s = RaceState.Load(board);
                int sides = s.Players == 4 ? 2 : s.Players;
                for (int side = 0; side < sides; side++)
                    Assert.Equal(9, s.OnTrack(side) + s.Home[side] + s.Done[side]);

                var p = (Player)(s.Turn + 1);
                int move = rules.ChooseAiMove(board, p, difficulty)!.Value;
                rules.ExecuteMove(board, move / 10_000 - 1, move % 10_000, p);

                var clone = board.Clone();
                var loaded = RaceState.Load(clone);
                Assert.Equal(s.Players, loaded.Players);
                Assert.Equal(1, loaded.Variant);
                Assert.Equal(RaceState.Load(board).Turn, loaded.Turn);
                Assert.Equal(RaceState.Load(board).Pending, loaded.Pending);
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
        }
    }

    [Theory]
    [InlineData(typeof(YutNoriRules), 2, 3), InlineData(typeof(YutNoriRules), 4, 4), InlineData(typeof(YutNoriRules), 4, 5), InlineData(typeof(ShoRules), 4, 0), InlineData(typeof(TabRules), 2, 4)]
    public void TheNewRuleSets_PlayToAnEnd(Type type, int players, int variant)
    {
        var rules = (ThrowRace)Activator.CreateInstance(type, new Random(4))!;
        var board = NewBoard(rules, players, variant);
        for (int k = 0; k < 6000 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            var p = (Player)(RaceState.Load(board).Turn + 1);
            int move = rules.ChooseAiMove(board, p, Difficulty.Medium)!.Value;
            rules.ExecuteMove(board, move / 10_000 - 1, move % 10_000, p);
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
    }
}
