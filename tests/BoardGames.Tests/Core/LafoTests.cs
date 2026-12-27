using System.Diagnostics;
using Xunit.Abstractions;
using BoardGames.App.Core.Services;
using L = BoardGames.App.Core.Services.LafoRules;

namespace BoardGames.Tests.Core;

public class LafoTests(ITestOutputHelper output)
{
    // ── Physics ─────────────────────────────────────────────────────

    private static LafoPhysics.Disc Slide(double x, double y, double extra)
    {
        var disc = new LafoPhysics.Disc(0, 0);
        LafoPhysics.Launch(disc, x, y, extra);
        LafoPhysics.Run([disc]);
        return disc;
    }

    [Theory]
    [InlineData(0, 1000, 0, 0, 1000)]
    [InlineData(200, 1500, 0, 200, 1500)]
    [InlineData(0, 1000, 500, 0, 1500)]
    public void ADisc_StopsWhereItWasSent(double x, double y, double extra, double endX, double endY)
    {
        var disc = Slide(x, y, extra);
        Assert.True(disc.Live);
        Assert.InRange(disc.X, endX - 5, endX + 5);
        Assert.InRange(disc.Y, endY - 5, endY + 5);
        Assert.Equal(BitConverter.DoubleToInt64Bits(disc.Y), BitConverter.DoubleToInt64Bits(Slide(x, y, extra).Y));
    }

    [Fact]
    public void AHeadOnHit_PassesOnNineTenthsOfTheSpeed()
    {
        LafoPhysics.Disc a = new(0, 1000) { Vy = 1001.8 }, b = new(0, 1080.5);
        LafoPhysics.Step([a, b]); // a loses 1.8 of speed and then hits
        Assert.Equal(100, a.Vy, 6);
        Assert.Equal(900, b.Vy, 6);
        Assert.Equal(80, b.Y - a.Y, 6);
    }

    [Theory]
    [InlineData(-299.9, 1000, -200, 0)]
    [InlineData(299.9, 1000, 200, 0)]
    [InlineData(0, 1799.9, 0, 200)]
    [InlineData(0, 0.1, 0, -200)]
    public void PastAnEdge_IsOut(double x, double y, double vx, double vy)
    {
        var disc = new LafoPhysics.Disc(x, y) { Vx = vx, Vy = vy };
        LafoPhysics.Step([disc]);
        Assert.False(disc.Live);
    }

    [Theory]
    [InlineData(-300, 0)]
    [InlineData(300, 1800)]
    [InlineData(-123.4, 17.6)]
    public void APlace_IsKeptToATenthOfAMillimetre(double x, double y)
    {
        Assert.True(L.EncodePos(x, y) > L.Out);
        var (backX, backY) = L.DecodePos(L.EncodePos(x, y));
        Assert.Equal((x, y), (Math.Round(backX, 4), Math.Round(backY, 4)));
    }

    // ── The table ───────────────────────────────────────────────────

    /// <summary>A mat with discs at these distances along (null: out), the rest in hand.</summary>
    private static (L Rules, Board Board) Table(double?[] x, double?[] o, Player turn = Player.X, int variant = 0, Random? random = null)
    {
        var rules = new L(random ?? new Random(1));
        var board = new Board(new BoardConfiguration(L.Size, L.Size) { Variant = variant });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, L.DealFrom, L.TurnCell, Player.X);
        for (int k = 0; k < x.Length; k++) board.SetCount(L.DiscCell(k), x[k] is { } y ? L.EncodePos(-250 + 100 * k, y) : L.Out);
        for (int k = 0; k < o.Length; k++) board.SetCount(L.DiscCell(L.PerSide + k), o[k] is { } y ? L.EncodePos(-200 + 100 * k, y) : L.Out);
        board.SetCount(L.ShotsCell, x.Length + o.Length);
        board.MakeMove(L.TurnCell, turn, PieceType.None);
        return (rules, board);
    }

    private static void Press(L rules, Board board, int from) => rules.ExecuteMove(board, from, L.TurnCell, TableGame.ToAct(board));
    private static void Pitch(L rules, Board board, int aim, int from = L.PitchFrom + 10)
    {
        rules.ExecuteMove(board, -1, aim, TableGame.ToAct(board));
        Press(rules, board, from);
    }

    [Theory]
    [InlineData(new[] { 2000.0 }, new[] { 1900.0 }, Player.X, 1)]
    [InlineData(new[] { 2000.0, 2100, 2200, 1000 }, new[] { 1900.0, 100 }, Player.X, 3)]
    [InlineData(new[] { 1900.0, 1500 }, new[] { 2000.0, 1950, 1000 }, Player.O, 2)]
    [InlineData(new[] { 5.0, 10, 20, 30, 40 }, new double[0], Player.X, 5)]
    [InlineData(new[] { 2000.0, 1000 }, new[] { 2000.0 }, Player.None, 0)]
    [InlineData(new double[0], new double[0], Player.None, 0)]
    public void OnlyTheFarthestSide_ScoresForItsDiscsBeyondTheOthersBest(double[] x, double[] o, Player side, int points)
    {
        var (_, board) = Table([.. x.Select(y => (double?)y)], [.. o.Select(y => (double?)y)]);
        Assert.Equal((side, points), L.ScoreLying(board));
    }

    [Fact]
    public void AnEnd_IsFiveDiscsEachInTurn_AndTheScorerGoesFirstNext()
    {
        var (rules, board) = Table([], []);
        for (int shot = 0; shot < 10; shot++)
        {
            Assert.Equal(shot % 2 == 0 ? Player.X : Player.O, TableGame.ToAct(board));
            Assert.Equal(shot, board.GetCount(L.ShotsCell));
            if (shot % 2 == 1) Pitch(rules, board, L.AimCellAt(3, shot)); // O's five side by side at 1.45 m
            else if (shot == 0) Pitch(rules, board, L.AimCellAt(12, 0));   // X's one at 0.55 m
            else Press(rules, board, L.KeepFrom);
        }
        Assert.Equal((Player.O, 5), ((Player)board.GetCount(L.ScorerCell), board.GetCount(L.ScoredCell)));
        Assert.Equal([0, 5], new[] { rules.ScoreOf(board, Player.X), rules.ScoreOf(board, Player.O) });
        Assert.Equal(Player.O, TableGame.ToAct(board));
        Assert.Equal([L.ClearFrom], rules.GetAvailableMoves(board, Player.O));
        Assert.Throws<InvalidOperationException>(() => rules.ExecuteMove(board, -1, L.AimCellAt(0, 0), Player.O));

        Press(rules, board, L.ClearFrom);
        Assert.Equal(2, board.GetCount(L.EndCell));
        Assert.Equal(Player.O, TableGame.ToAct(board));
        Assert.All(Enumerable.Range(0, L.Discs), d => Assert.Equal(0, board.GetCount(L.DiscCell(d))));
    }

    [Theory]
    [InlineData(Player.X, Player.O)]
    [InlineData(Player.O, Player.X)]
    public void WhenNobodyScores_TheOtherGoesFirst(Player first, Player next)
    {
        var (rules, board) = Table([null, null, null, null], [null, null, null, null, null], Player.X);
        board.SetCount(L.FirstCell, (int)first);
        Press(rules, board, L.KeepFrom);
        Assert.Equal((0, next), (board.GetCount(L.ScorerCell), TableGame.ToAct(board)));
        Press(rules, board, L.ClearFrom);
        Assert.Equal((int)next, board.GetCount(L.FirstCell));
    }

    [Fact]
    public void KeepingBack_UsesADisc_ButNotTheFirst()
    {
        var (rules, board) = Table([], []);
        Assert.False(rules.IsLegalAction(board, L.KeepFrom, L.TurnCell, Player.X));
        Pitch(rules, board, L.AimCellAt(5, 5));
        Assert.False(rules.IsLegalAction(board, L.KeepFrom, L.TurnCell, Player.O));
        Pitch(rules, board, L.AimCellAt(8, 2));
        Press(rules, board, L.KeepFrom);
        Assert.Equal(L.Out, board.GetCount(L.DiscCell(1)));
        Assert.False(L.OnMat(board, 1));
        Assert.Equal((3, Player.O), (board.GetCount(L.ShotsCell), TableGame.ToAct(board)));
    }

    [Fact]
    public void APitch_NeedsAnAim_AndAHandFrom0To20()
    {
        var (rules, board) = Table([], []);
        Assert.False(rules.IsLegalAction(board, L.PitchFrom + 10, L.TurnCell, Player.X));
        rules.ExecuteMove(board, -1, L.AimCellAt(3, 4), Player.X);
        Assert.Equal(Player.X, TableGame.ToAct(board));
        foreach (int from in new[] { L.PitchFrom, L.HardFrom })
        {
            Assert.All([0, 10, 20], hand => Assert.True(rules.IsLegalAction(board, from + hand, L.TurnCell, Player.X)));
            Assert.All([-1, 21], hand => Assert.False(rules.IsLegalAction(board, from + hand, L.TurnCell, Player.X)));
        }
        Assert.Equal([L.PitchFrom, L.HardFrom], rules.GetActions(board, Player.X).Select(a => a.From)); // the hand's result is added to these
    }

    [Theory]
    [InlineData(0, true, 100, 2000)]
    [InlineData(5, true, 170, 2140)]    // 5 x (6 + 8) across, 5 x (4 + 24) along
    [InlineData(5, false, 170, 1860)]
    [InlineData(-10, true, -40, 2280)]
    [InlineData(-10, false, -40, 1720)]
    public void AHandsError_TellsMoreTheFartherTheAim(int error, bool tooLong, double x, double y) =>
        Assert.Equal(L.EncodePos(x, y), L.Target((100, 2000), error, tooLong));

    [Fact]
    public void AimingAtADisc_AndPitchingHard_KnocksItOff()
    {
        var (rules, board) = Table([], [1500], Player.X);
        Pitch(rules, board, L.DiscCell(L.PerSide), L.HardFrom + 10);
        Assert.Equal(L.Out, board.GetCount(L.DiscCell(L.PerSide)));
        Assert.True(L.OnMat(board, 0));
        Assert.Equal((Player.X, 1), L.ScoreLying(board));
    }

    [Fact]
    public void WhatIsRecorded_ReplaysTheSamePitch()
    {
        var random = new Random(3);
        var (rules, board) = Table([], [], random: random);
        for (int shot = 0; shot < 10; shot++)
        {
            var before = board.Clone();
            Pitch(rules, board, L.AimCellAt(random.Next(8), random.Next(L.AimColumns)), (random.Next(2) == 0 ? L.PitchFrom : L.HardFrom) + random.Next(21));
            int pitched = board.GetCount(L.LastDiscCell) - 1;
            var lying = Enumerable.Range(0, L.Discs).Where(d => L.OnMat(before, d)).ToList();
            var discs = lying.Select(d => L.DecodePos(before.GetCount(L.DiscCell(d)))).Select(p => new LafoPhysics.Disc(p.X, p.Y)).Append(new(0, 0)).ToArray();
            var (x, y) = L.DecodePos(board.GetCount(L.LastTargetCell));
            LafoPhysics.Launch(discs[^1], x, y, board.GetCount(L.LastExtraCell));
            LafoPhysics.Run(discs);
            lying.Add(pitched);
            Assert.Equal(lying.Select(d => board.GetCount(L.DiscCell(d))), discs.Select(d => d.Live ? L.EncodePos(d.X, d.Y) : L.Out));
        }
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 5)]
    [InlineData(2, 15)]
    public void TheTarget_EndsTheGame_AndNotBefore(int variant, int target)
    {
        foreach (int had in new[] { target - 2, target - 1 })
        {
            var (rules, board) = Table([2000, null, null, null], [1000, null, null, null, null], Player.X, variant);
            board.SetCount(L.XPointsCell, had);
            Press(rules, board, L.KeepFrom);
            Assert.Equal(had + 1, rules.ScoreOf(board, Player.X));
            Assert.Equal(had + 1 == target ? GameResult.XWins : GameResult.InProgress, rules.CheckResult(board));
        }
    }

    [Fact]
    public void AMove_IsPutIntoWords()
    {
        var (rules, board) = Table([1000, null, null, null], [500, null, null, null, null], Player.X);
        rules.ExecuteMove(board, -1, L.AimCellAt(3, 5), Player.X);
        var before = board.Clone();
        Press(rules, board, L.PitchFrom + 10);
        Assert.Matches("^Pitched to 1\\.4[456] m; X scores 2$", rules.Describe(before, board, L.PitchFrom + 10, L.TurnCell, Player.X));
    }

    // ── The computer ────────────────────────────────────────────────

    private static (int Points, bool First, double Slowest) Play(int seed, Difficulty x, Difficulty o, int variant = 1)
    {
        var (rules, board) = Table([], [], variant: variant, random: new Random(seed));
        double slowest = 0;
        for (int move = 0; rules.CheckResult(board) == GameResult.InProgress; move++)
        {
            Assert.True(move < 1000, "the game never ends");
            var player = TableGame.ToAct(board);
            long start = Stopwatch.GetTimestamp();
            int code = rules.ChooseAiMove(board, player, player == Player.X ? x : o)!.Value;
            slowest = Math.Max(slowest, Stopwatch.GetElapsedTime(start).TotalSeconds);
            Assert.True(rules.IsLegalAction(board, code / 10000 - 1, code % 10000, player), $"move {code} isn't open");
            rules.ExecuteMove(board, code / 10000 - 1, code % 10000, player);
        }
        return (rules.ScoreOf(board, Player.X) - rules.ScoreOf(board, Player.O), rules.CheckResult(board) == GameResult.XWins, slowest);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void TheComputer_PlaysWholeGames(int variant) =>
        Parallel.ForEach(Enum.GetValues<Difficulty>(), level => Assert.NotEqual(0, Play(7, level, level, variant).Points));

    [Theory]
    [InlineData(Difficulty.Medium, Difficulty.Easy, 26)]
    [InlineData(Difficulty.Hard, Difficulty.Medium, 24)]
    public void AStrongerLevel_WinsMore(Difficulty strong, Difficulty weak, int atLeast)
    {
        var games = Enumerable.Range(0, 40).AsParallel().Select(g => g % 2 == 0 ? Play(g, strong, weak) : Play(g, weak, strong) is var r ? (-r.Points, !r.First, r.Slowest) : default).ToList();
        int won = games.Count(g => g.Item2);
        output.WriteLine($"{strong} won {won} of 40 against {weak}, by {games.Average(g => g.Item1):0.0} points; slowest move {games.Max(g => g.Item3):0.00} s");
        Assert.True(won >= atLeast, $"{strong} won only {won} of 40 against {weak}");
    }
}
