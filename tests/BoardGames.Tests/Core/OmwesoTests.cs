using System;
using System.Linq;
using static BoardGames.App.Core.Services.OmwesoRules;

namespace BoardGames.Tests.Core;

/// <summary>Omweso and its cousins: the setups, sowing and relays, each rule set's captures, reverse sowing, the end and the computer.</summary>
public class OmwesoTests
{
    private readonly OmwesoRules _rules = new(new Random(1));

    private Board NewBoard(Set set)
    {
        var board = new Board(new BoardConfiguration(Size, Size) { Variant = (int)set });
        _rules.InitializeBoard(board);
        return board;
    }

    /// <summary>Pits for a test: player p's loop k → seeds.</summary>
    private static int[] Pits(params (int P, int K, int N)[] seeds)
    {
        var pits = new int[32];
        foreach (var (p, k, n) in seeds) pits[p * 16 + k] = n;
        return pits;
    }

    [Theory]
    [InlineData(Set.Omweso, 32)]
    [InlineData(Set.Igisoro, 32)]
    [InlineData(Set.Owela, 24)]
    [InlineData(Set.Tsoro, 32)]
    [InlineData(Set.Tchouba, 32)]
    public void EachRuleSet_StartsWithItsOwnSeeds(Set set, int each)
    {
        var board = NewBoard(set);
        Assert.Equal(each, Seeds(board, 0));
        Assert.Equal(each, Seeds(board, 1));
        Assert.Equal(Player.X, ToMove(board));
        Assert.NotEmpty(_rules.GetAvailableMoves(board, Player.X));
        Assert.Empty(_rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void Sowing_RelaysFromAnOccupiedPit_AndStopsInAnEmptyOne()
    {
        // 2 seeds at k=10 → k=11, 12; k=12 had 1, so relay its 2 → 13, 14 (empty): stop.
        var pits = Pits((0, 10, 2), (0, 12, 1));
        var outcome = Turn(pits, 0, Set.Omweso, 10, 1);
        Assert.Equal(2, outcome.Laps);
        Assert.Equal(new[] { 0, 1, 0, 1, 1 }, Enumerable.Range(10, 5).Select(k => pits[k]).ToArray());
    }

    [Fact]
    public void Omweso_CapturesBothPitsInTheColumn_AndSowsThemFromTheLapsStart()
    {
        // Two seeds from k=0 land on k=1 and k=2; k=2 is occupied and faces North's inner 5 and outer 10.
        var pits = Pits((0, 0, 2), (0, 2, 1), (1, 5, 3), (1, 10, 4));
        var outcome = Turn(pits, 0, Set.Omweso, 0, 1);
        Assert.Equal(7, outcome.Captured);
        Assert.Equal(0, pits[16 + 5]);
        Assert.Equal(0, pits[16 + 10]);
        Assert.Equal(2 + 1 + 7, Enumerable.Range(0, 16).Sum(k => pits[k]));
        Assert.True(pits[0] >= 1); // the captured seeds start in the pit the lap began from
    }

    [Fact]
    public void Omweso_NoCapture_WhenOnlyOneOpposingPitHoldsSeeds()
    {
        var pits = Pits((0, 0, 2), (0, 2, 1), (1, 5, 3));
        Assert.Equal(0, Turn(pits, 0, Set.Omweso, 0, 1).Captured);
    }

    [Fact]
    public void Tchouba_CapturesFromAnEmptyPit_AndTheSeedsLeaveTheGame()
    {
        var pits = Pits((0, 0, 2), (1, 5, 3), (1, 10, 1), (1, 12, 6), (1, 13, 5), (1, 14, 2));
        var outcome = Turn(pits, 0, Set.Tchouba, 0, 1);
        Assert.Equal(3 + 1 + 6 + 5, outcome.Captured);
        Assert.Equal(2, pits.Sum() - 0 - pits.Skip(16).Sum()); // South still has its two
        Assert.Equal(2, pits.Skip(16).Sum());
    }

    [Fact]
    public void Tchouba_ASingleSeed_MovesOnlyWhenNoPitHoldsTwo_AndOnlyIntoAnEmptyPit()
    {
        var pits = Pits((0, 3, 1), (0, 5, 1), (0, 6, 1));
        var starts = Starts(pits, 0, Set.Tchouba);
        Assert.Equal(new[] { 3, 6 }, starts.Select(s => s.K).ToArray());
        Assert.Empty(Starts(pits, 0, Set.Omweso));
    }

    [Fact]
    public void ReverseSowing_IsOnlyOffered_FromTheLeftmostPits_WhenItCaptures()
    {
        // From k=8, two seeds clockwise land on 7 and 6; 6 is occupied and faces North's inner 1 and outer 14.
        var pits = Pits((0, 8, 2), (0, 6, 1), (1, 1, 2), (1, 14, 2));
        var starts = Starts(pits, 0, Set.Omweso);
        Assert.Contains((8, -1), starts);
        Assert.DoesNotContain((8, -1), Starts(pits, 0, Set.Owela));
        var none = Pits((0, 8, 2), (0, 6, 1));
        Assert.DoesNotContain((8, -1), Starts(none, 0, Set.Omweso));
    }

    [Fact]
    public void APlayerWhoCantMove_Loses()
    {
        var board = NewBoard(Set.Omweso);
        for (int p = 0; p < 2; p++) for (int k = 0; k < 16; k++) board.SetCount(CellOf(p, k), 0);
        board.SetCount(CellOf(0, 3), 1);
        board.SetCount(CellOf(1, 3), 2);
        Assert.Equal(GameResult.OWins, _rules.CheckResult(board));
    }

    [Theory]
    [InlineData(Set.Omweso, Difficulty.Hard)]
    [InlineData(Set.Igisoro, Difficulty.Medium)]
    [InlineData(Set.Owela, Difficulty.Medium)]
    [InlineData(Set.Tsoro, Difficulty.Medium)]
    [InlineData(Set.Tchouba, Difficulty.Easy)]
    public void TheComputer_PlaysAGameToTheEnd(Set set, Difficulty level)
    {
        var rules = new OmwesoRules(new Random(4));
        var board = NewBoard(set);
        int seeds = Seeds(board, 0) + Seeds(board, 1);
        for (int moves = 0; rules.CheckResult(board) == GameResult.InProgress; moves++)
        {
            Assert.True(moves <= DrawAfter, "The game should end.");
            var p = ToMove(board);
            var m = rules.ChooseAiMove(board, p, level);
            Assert.NotNull(m);
            rules.ExecuteMove(board, m.Value / 10000 - 1, m.Value % 10000, p);
            if (set != Set.Tchouba) Assert.Equal(seeds, Seeds(board, 0) + Seeds(board, 1));
        }
    }

    // ── The fuller rule sets and other boards ───────────────────────

    private const int OmwesoFull = 5, IgisoroFull = 6, TchoubaPick = 7;

    private Board NewVariant(int variant)
    {
        int n = Games[variant].GridSize;
        var board = new Board(new BoardConfiguration(n, n) { Variant = variant });
        _rules.InitializeBoard(board);
        return board;
    }

    private static void SetPits(Board board, params (int P, int K, int N)[] seeds)
    {
        var game = GameOf(board);
        for (int p = 0; p < 2; p++) for (int k = 0; k < game.Pits; k++) board.SetCount(CellOf(game, p, k), 0);
        foreach (var (p, k, n) in seeds) board.SetCount(CellOf(game, p, k), n);
    }

    private void Play(Board board, int from, int to = 0) => _rules.ExecuteMove(board, from, to, ToMove(board));

    /// <summary>Both players put out the usual four in each outer pit.</summary>
    private Board Arranged()
    {
        var board = NewVariant(OmwesoFull);
        for (int i = 0; i < 2; i++) { Play(board, LayoutFrom); Play(board, ReadyFrom); }
        return board;
    }

    [Fact]
    public void Omweso_EachPlayerPutsOutTheirOwnSeeds_ThenSouthStarts()
    {
        var board = NewVariant(OmwesoFull);
        Assert.Equal(0, Seeds(board, 0));
        Assert.Empty(_rules.GetValidDestinations(board, ReadyFrom, Player.X));
        Play(board, BatchFrom + 8);
        foreach (int k in new[] { 0, 3, 3, 12 }) Play(board, -1, CellOf(0, k));
        Assert.Equal(new[] { 8, 16, 8 }, new[] { 0, 3, 12 }.Select(k => board.GetCount(CellOf(0, k))));
        Assert.Equal(Player.X, ToMove(board)); // may still change it
        Play(board, ReadyFrom);
        Assert.Equal(Player.O, ToMove(board));
        Play(board, LayoutFrom + 1);
        Play(board, ReadyFrom);
        Assert.Equal((Player.X, Ask.None, 32, 32), (ToMove(board), AskNow(board), Seeds(board, 0), Seeds(board, 1)));
    }

    [Fact]
    public void Layouts_AllHold32Seeds() =>
        Assert.All(Enumerable.Range(0, Layouts), i => Assert.Equal(32, OmwesoRules.Layout(i).Sum()));

    [Fact]
    public void Omweso_ARelayFromALeftmostPit_MayTurnClockwise_WhenThatCaptures()
    {
        var board = Arranged();
        // From k=4, two seeds reach k=6, lifting 2: clockwise they'd end on k=4 (emptied, so no) … with 3 they end on k=3, which holds one and faces seeds.
        SetPits(board, (0, 4, 2), (0, 6, 2), (0, 3, 1), (1, 4, 2), (1, 11, 2), (1, 0, 5));
        Play(board, CellOf(0, 4), CellOf(0, 5));
        Assert.Equal((Ask.Clockwise, Player.X), (AskNow(board), ToMove(board)));
        var counter = board.Clone();
        Play(counter, OptionFrom);
        Assert.Equal(9, Seeds(counter, 1)); // no capture that way
        Play(board, OptionFrom + 1);
        Assert.Equal(5, Seeds(board, 1));
    }

    [Theory]
    [InlineData(new[] { 0, 7 }, Special.EmitweEbiri)]
    [InlineData(new[] { 2 }, Special.None)]
    public void Omweso_CapturingAtBothEndsInOneTurn_Wins(int[] columns, Special expected)
    {
        var board = Arranged();
        // One seed short of each column's pit in turn: a capture at column 0 sown on from k=14 reaches k=7.
        if (columns.Length == 2) SetPits(board, (0, 14, 2), (0, 0, 1), (0, 7, 1), (1, 7, 5), (1, 8, 5), (1, 0, 1), (1, 15, 1), (1, 3, 4));
        else SetPits(board, (0, 0, 2), (0, 2, 1), (1, 5, 1), (1, 10, 1), (1, 3, 4));
        Play(board, CellOf(0, columns.Length == 2 ? 14 : 0), CellOf(0, columns.Length == 2 ? 15 : 1));
        Assert.Equal(expected == Special.None ? GameResult.InProgress : GameResult.XWins, _rules.CheckResult(board));
        if (expected == Special.EmitweEbiri) Assert.Contains("Emitwe-ebiri", _rules.DescribeResult(board, p => $"{p}"));
    }

    [Fact]
    public void Igisoro_ACaptureMayBeDeclined_AndTheOtherSideMayRetreat()
    {
        var board = NewVariant(IgisoroFull);
        Play(board, LayoutFrom);
        Play(board, LayoutFrom + 2);
        Assert.Equal(4, board.GetCount(CellOf(1, 3))); // North chose the inner row
        SetPits(board, (0, 0, 2), (0, 2, 1), (1, 5, 3), (1, 10, 4), (1, 0, 2));
        Play(board, CellOf(0, 0), CellOf(0, 1));
        Assert.Equal((Ask.Capture, Player.X), (AskNow(board), ToMove(board)));
        Play(board, OptionFrom); // ndahise
        Assert.Equal((Ask.Retreat, Player.O), (AskNow(board), ToMove(board)));
        Play(board, OptionFrom + 1); // ndakubye
        Assert.Equal((0, 7), (board.GetCount(CellOf(1, 5)), board.GetCount(CellOf(1, 10))));
        Assert.Equal((Ask.None, Player.O), (AskNow(board), ToMove(board))); // South sowed on, and it's North's turn
        Assert.Equal(0, board.GetCount(CellOf(0, 2))); // lifted and sown on
    }

    [Fact]
    public void Tchouba_TheCapturerPicksTheTwoExtraPits()
    {
        var board = NewVariant(TchoubaPick);
        SetPits(board, (0, 0, 2), (1, 5, 3), (1, 10, 1), (1, 12, 6), (1, 13, 5), (1, 14, 2));
        Play(board, CellOf(0, 0), CellOf(0, 1));
        Assert.Equal((Ask.Pick, Player.X), (AskNow(board), ToMove(board)));
        Assert.DoesNotContain(CellOf(1, 5), _rules.GetValidDestinations(board, -1, Player.X)); // already taken
        Play(board, -1, CellOf(1, 14));
        Play(board, -1, CellOf(1, 12));
        Assert.Equal((Player.O, 5), (ToMove(board), Seeds(board, 1)));
    }

    [Theory]
    [InlineData(8, 64)]
    [InlineData(9, 16)]
    [InlineData(10, 28)]
    [InlineData(11, 36)]
    public void LongerAndShorterBoards_SetUpAndName(int variant, int each)
    {
        var board = NewVariant(variant);
        var game = GameOf(board);
        Assert.Equal((each, each), (Seeds(board, 0), Seeds(board, 1)));
        var cells = Enumerable.Range(0, 2).SelectMany(p => Enumerable.Range(0, game.Pits).Select(k => CellOf(game, p, k))).ToList();
        Assert.Equal(4 * game.Width, cells.Distinct().Count());
        for (int p = 0; p < 2; p++) for (int k = 0; k < game.Pits; k++) Assert.Equal((p, k), PitOf(game, CellOf(game, p, k)));
        // Facing pits share a column.
        for (int k = 0; k < game.Width; k++) Assert.Equal(CellOf(game, 0, k) % board.Size, CellOf(game, 1, game.Width - 1 - k) % board.Size);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]
    public void EveryNewRuleSet_IsPlayedToTheEnd_WithEveryMoveDescribed(int variant)
    {
        foreach (var level in Enum.GetValues<Difficulty>())
        {
            var rules = new OmwesoRules(new Random(3));
            var board = NewVariant(variant);
            int moves = 0;
            while (rules.CheckResult(board) == GameResult.InProgress && moves++ < 5000)
            {
                var p = ToMove(board);
                Assert.NotNull(rules.DescribePhase(board, p));
                int m = rules.ChooseAiMove(board, p, level)!.Value;
                var before = board.Clone();
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
                Assert.NotNull(rules.Describe(before, board, m / 10000 - 1, m % 10000, p));
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
        }
    }

    [Theory]
    [InlineData(13, 24)]
    [InlineData(14, 40)]
    public void Tchouba_OnTheLongestBoards_PlaysToAnEnd(int variant, int pits)
    {
        var board = new Board(new BoardConfiguration(pits, pits) { Variant = variant });
        _rules.InitializeBoard(board);
        Assert.Equal(4 * pits, Seeds(board, 0));
        Assert.Equal(pits > 26 ? "aa1" : "b1", PitName(3 * pits + (pits > 26 ? 26 : 1), pits));
        for (int i = 0; i < 2000 && _rules.CheckResult(board) == GameResult.InProgress; i++)
        {
            var side = ToMove(board);
            int move = _rules.ChooseAiMove(board, side, Difficulty.Medium)!.Value;
            _rules.ExecuteMove(board, move / 10000 - 1, move % 10000, side);
        }
        Assert.NotEqual(GameResult.InProgress, _rules.CheckResult(board));
    }

    [Theory]
    [InlineData(6, true)]
    [InlineData(12, false)]
    public void Igisoro_MayDeclineACapture_UnlessCapturesAreCompulsory(int variant, bool asks)
    {
        var board = new Board(new BoardConfiguration(Size, Size) { Variant = variant });
        _rules.InitializeBoard(board);
        Assert.Equal(Ask.Layout, AskNow(board));
        for (int i = 0; i < 40 && _rules.CheckResult(board) == GameResult.InProgress; i++)
        {
            var side = ToMove(board);
            int move = _rules.ChooseAiMove(board, side, Difficulty.Medium)!.Value;
            _rules.ExecuteMove(board, move / 10000 - 1, move % 10000, side);
            if (AskNow(board) == Ask.Capture) { Assert.True(asks); return; }
        }
        Assert.False(asks);
    }

    [Fact]
    public void Nsolo_TheCapturerPicksWhereTheExtraSeedsComeFrom()
    {
        var board = NewVariant(17);
        SetPits(board, (0, 0, 2), (1, 5, 3), (1, 10, 1), (1, 12, 6));
        Play(board, CellOf(0, 0), CellOf(0, 1)); // the last seed faces the 3
        Assert.Equal((Ask.Pick, Player.X), (AskNow(board), ToMove(board)));
        Assert.DoesNotContain(CellOf(1, 5), _rules.GetValidDestinations(board, -1, Player.X));
        Play(board, -1, CellOf(1, 10)); // gives its only seed, so two are still to come
        Assert.Equal(Ask.Pick, AskNow(board));
        Play(board, -1, CellOf(1, 12));
        Assert.Equal((Ask.None, Player.O, 4), (AskNow(board), ToMove(board), Seeds(board, 1)));
        Assert.Equal(4, board.GetCount(CellOf(1, 12)));
    }

    [Theory]
    [InlineData(17)]
    [InlineData(18)]
    public void Nsolo_ChoosingTheSeeds_PlaysToAnEnd(int variant)
    {
        var board = NewVariant(variant);
        for (int i = 0; i < 3000 && _rules.CheckResult(board) == GameResult.InProgress; i++)
        {
            var side = ToMove(board);
            int move = _rules.ChooseAiMove(board, side, Difficulty.Medium)!.Value;
            _rules.ExecuteMove(board, move / 10000 - 1, move % 10000, side);
        }
        Assert.NotEqual(GameResult.InProgress, _rules.CheckResult(board));
    }
}
