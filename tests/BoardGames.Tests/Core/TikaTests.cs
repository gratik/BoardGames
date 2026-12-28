using static BoardGames.App.Core.Services.TableGame;
using System.Diagnostics;
using Xunit.Abstractions;
using static BoardGames.App.Core.Services.TikaRules;
using static BoardGames.App.Core.Services.TikaPhysics;

namespace BoardGames.Tests.Core;

public class TikaTests(ITestOutputHelper output)
{
    private static Board NewGame(TikaRules rules, int players = 2, int variant = 0, int seed = 7)
    {
        var b = new Board(new BoardConfiguration(Size, Size) { Players = players, Variant = variant });
        rules.InitializeBoard(b);
        rules.ExecuteMove(b, (seed < 0 ? LaterFrom - 1 : DealFrom) + Math.Abs(seed), TurnCellOf(b), Player.X); // below 0: today's deals
        return b;
    }

    private static (int Turns, Player Winner, double Slowest) Game(int seed, int n, int variant, Difficulty first, Difficulty second, bool replay = false)
    {
        var rules = new TikaRules(new Random(seed));
        var b = NewGame(rules, n, variant, -1 - seed);
        var copy = NewGame(new TikaRules(), n, variant, -1 - seed);
        double slowest = 0;
        int turns = 0;
        while (rules.CheckResult(b) == GameResult.InProgress)
        {
            var p = ToAct(b);
            long start = Stopwatch.GetTimestamp();
            int code = rules.ChooseAiMove(b, p, (int)p % 2 == 1 ? first : second)!.Value;
            int from = code / 10000 - 1, to = code % 10000;
            rules.ExecuteMove(b, from, to, p);
            slowest = Math.Max(slowest, Stopwatch.GetElapsedTime(start).TotalSeconds);
            if (from >= Throw) turns++;
            Assert.True(turns <= Limit * 8);
            Assert.Equal(turns, b.GetCount(Shots));
            if (replay) rules.ExecuteMove(copy, from, to, p);
        }
        if (replay)
        {
            Assert.Equal(rules.CheckResult(b), rules.CheckResult(copy));
            for (int j = 0; j < b.CellCount; j++) Assert.Equal((b[j], b.GetCount(j)), (copy[j], copy.GetCount(j)));
        }
        return (turns, rules.CheckResult(b).Winner(), slowest);
    }

    [Fact]
    public void EqualRacksAndAlternatingSeats()
    {
        var rules = new TikaRules();
        var b = NewGame(rules, 6);
        var rack = Enumerable.Range(0, 4).Select(b.GetCount).ToArray();
        Assert.Equal(4, rack.Distinct().Count());
        Assert.All(rack, k => Assert.InRange(k, 3, 7));
        Assert.Equal(rack, Enumerable.Range(4, 4).Select(b.GetCount));
        Assert.True(rules.ArePartners(b, Player.X, (Player)5));
        Assert.False(rules.ArePartners(b, Player.X, (Player)6));
        int wind = b.GetCount(Wind);
        for (int j = 0; j < 8; j++)
        {
            var p = ToAct(b);
            Assert.Equal(j % 6 + 1, (int)p);
            Assert.Equal(4 - j / 2, rules.GetActions(b, p).Count);
            Assert.False(rules.IsLegalAction(b, Pick + (1 - j % 2) * 4, 63, p));
            rules.ExecuteMove(b, Pick + j / 2 + j % 2 * 4, 63, p);
            Assert.False(rules.IsLegalAction(b, Throw, 63, p));
            rules.ExecuteMove(b, Point + 4, 63, p);
            Assert.False(rules.IsLegalAction(b, Throw + 21, 63, p));
            rules.ExecuteMove(b, Throw + 20, 63, p);
            Assert.Equal(1, b.GetCount(TikaRules.Range));
        }
        Assert.NotEqual(wind, b.GetCount(Wind));
        Assert.Equal(2, b.GetCount(Round));
        Assert.Equal((Player)4, ToAct(b));
        Assert.Equal(0, rules.ScoreOf(b, Player.O));
    }

    [Theory]
    [InlineData(0, 25000, 0, 0)]
    [InlineData(1, 24000, 0, 0)]
    [InlineData(2, 25000, 0, 0)]
    [InlineData(2, 23000, 2, 0)]
    [InlineData(2, 1, 3, 0)]
    public void LastThrowSettlesRound(int variant, int rival, int points, int starter)
    {
        var rules = new TikaRules();
        var b = NewGame(rules, 4, variant);
        b.SetCount(Shots, 7);
        b.SetCount(Starter, 1);
        b.SetCount(Leader, 5);
        int[] ranges = [rival, 1, 1, 0, 25000, 24000, 22000, 1];
        for (int i = 0; i < 8; i++) b.SetCount(8 + i, ranges[i]);
        rules.ExecuteMove(b, Pick + 3, 63, Player.X);
        rules.ExecuteMove(b, Point + 4, 63, Player.X);
        rules.ExecuteMove(b, Throw + 20, 63, Player.X);
        Assert.Equal(variant == 2 ? points : NewGame(rules, 4, variant).GetCount(4), rules.ScoreOf(b, (Player)4));
        Assert.Equal(0, rules.ScoreOf(b, Player.X));
        Assert.Equal(starter, b.GetCount(Starter));
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 20)]
    [InlineData(2, 10)]
    public void TargetsAndLimit(int variant, int goal)
    {
        var rules = new TikaRules();
        foreach (int score in new[] { 0, 1, goal - 1 })
        {
            var b = NewGame(rules, 6, variant);
            Assert.Equal(goal, Goal(b));
            b.SetCount(Shots, 7);
            b.SetCount(Score, score);
            if (score < 2) b.SetCount(Round, Limit);
            rules.ExecuteMove(b, Pick, 63, Player.X);
            rules.ExecuteMove(b, Point + (score < 2 ? 4 : 2), 63, Player.X);
            b.SetCount(Wind, 2);
            rules.ExecuteMove(b, Throw + (score < 2 ? 20 : 110), 63, Player.X);
            Assert.Equal(score == 0 ? GameResult.Draw : GameResult.XWins, rules.CheckResult(b));
        }
    }

    [Fact]
    public void SkipFlightSlideAndWind()
    {
        var heights = new List<double>();
        var light = Run(3, 0, 1, 0, 0, null, (_, _, h) => heights.Add(h));
        Assert.True(heights[0] > heights[3] && heights[4] < 0.001 && heights[5] > 0);
        Assert.True(heights.Max() > 1 && heights[^2] == 0);
        Assert.True(light.Z > Run(7, 0, 1, 0, 0).Z);
        Assert.True(light.Z > Run(3, 0, 0, 0, 0).Z);
        Assert.True(light.Z < Run(3, 0, 2, 0, 0).Z);
        Assert.True(Run(3, 0, 0, 5, 0).Z > 0 && Run(3, 0, 2, 5, 0).Z == 0); // a low dash forgives more
        Assert.True(light.Z > Run(3, 0, 1, 0, 0, (_, z) => z > 21).Z);
        Assert.Equal(0, Run(3, 1, 1, 0, 2).Z);
        Assert.True(Run(3, -2, 1, 0, 2).Z > 0);
    }

    [Fact]
    public async Task EngineRestoresSixSeatsAndHandMoves()
    {
        var rules = new TikaRules(new Random(57));
        var config = new BoardConfiguration(Size, Size) { Players = 6 };
        var engine = new GameEngine(new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]),
            [new TicTacToeRules(), rules], Mock.Of<Microsoft.Extensions.Logging.ILogger<GameEngine>>());
        await engine.StartGame(GameType.Tika, GameMode.PvP, Difficulty.Hard, config);
        for (int j = 0; j < 41 && engine.Result == GameResult.InProgress; j++)
        {
            var p = engine.CurrentPlayer;
            Assert.Equal(ToAct(engine.Board), p);
            int code = rules.ChooseAiMove(engine.Board, p, Difficulty.Medium)!.Value;
            await engine.HumanMove(code / 10000 - 1, code % 10000);
            Assert.Equal(j + 1, engine.MoveHistory.Count);
        }
        var history = engine.MoveHistory.ToArray();
        var before = engine.Board.Clone();
        await engine.UndoMove();
        await engine.RestoreGame(GameType.Tika, GameMode.PvP, Difficulty.Hard, config, history);
        Assert.Equal(history, engine.MoveHistory);
        for (int j = 0; j < before.CellCount; j++)
            Assert.Equal((before[j], before.GetCount(j)), (engine.Board[j], engine.Board.GetCount(j)));
    }

    [Fact]
    public void PhysicsHash()
    {
        uint hash = 2166136261;
        void Frame(double x, double z, double h)
        {
            foreach (double v in new[] { x, z, h })
                foreach (byte value in BitConverter.GetBytes(v)) hash = unchecked((hash ^ value) * 16777619);
        }
        for (int e = -10; e <= 10; e++)
            for (int w = -2; w <= 2; w++)
                for (int p = 0; p < 3; p++)
                    for (int k = 3; k <= 7; k++) Run(k, -w, p, e, w, (_, z) => z > 22, Frame);
        Assert.Equal(3552424796u, hash);
    }

    [Fact]
    public void WholeGamesReplay()
    {
        var runs = (from n in new[] { 2, 4, 6 }
                    from variant in Enumerable.Range(0, 3)
                    from level in Enum.GetValues<Difficulty>()
                    from seed in Enumerable.Range(0, 5)
                    select Game(seed, n, variant, level, level, true)).OrderBy(r => r.Turns).ToArray();
        output.WriteLine($"Matrix {runs.Length} turns {runs[runs.Length / 2].Turns} max {runs.Last().Turns}, draws {runs.Count(r => r.Winner == Player.None)}, slowest {runs.Max(r => r.Slowest)}");
    }

    [Theory]
    [InlineData(2, Difficulty.Medium, Difficulty.Easy)]
    [InlineData(2, Difficulty.Hard, Difficulty.Medium)]
    [InlineData(4, Difficulty.Medium, Difficulty.Easy)]
    [InlineData(4, Difficulty.Hard, Difficulty.Medium)]
    public void Strength(int n, Difficulty strong, Difficulty weak)
    {
        double slowest = 0;
        int draws = 0;
        var pairs = Enumerable.Range(n * 1000, 400).Select(seed =>
        {
            var a = Game(seed, n, 0, strong, weak);
            var b = Game(seed, n, 0, weak, strong);
            slowest = Math.Max(slowest, Math.Max(a.Slowest, b.Slowest));
            double Credit(Player p, int parity)
            {
                if (p == Player.None) { draws++; return 0.5; }
                return (int)p % 2 == parity ? 1 : 0;
            }
            return (Credit(a.Winner, 1) + Credit(b.Winner, 0)) / 2;
        }).ToArray();
        double mean = pairs.Average(), se = Math.Sqrt(pairs.Sum(x => (x - mean) * (x - mean)) / (pairs.Length * (pairs.Length - 1)));
        output.WriteLine($"Strength {n} {strong} {mean:P1} SE {se:P2} draws {draws} slowest {slowest}");
        Assert.True(mean > 0.5);
        Assert.True(slowest < 1);
    }
}
