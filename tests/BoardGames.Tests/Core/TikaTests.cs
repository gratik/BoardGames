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

    private static (int Turns, Player Winner, double Slowest) Game(int seed, int n, int variant, Difficulty first, Difficulty second, bool replay = false, Action<Board, int, int>? observe = null, int omit = -1, Player restricted = Player.None)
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
            int code = p == restricted ? rules.ChooseThrow(b, p, Difficulty.Hard, omit) : rules.ChooseAiMove(b, p, (int)p % 2 == 1 ? first : second)!.Value;
            int from = code / 10000 - 1, to = code % 10000;
            var before = from >= Throw && observe != null ? b.Clone() : null;
            rules.ExecuteMove(b, from, to, p);
            if (before != null) observe?.Invoke(before, from, b.GetCount(TikaRules.Range));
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

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void StringAndFootOmission(int omit)
    {
        var pairs = new List<double>();
        for (int seed = 0; seed < 1000; seed++)
        {
            double ScoreAgainst(Player restricted)
            {
                var winner = Game(seed, 2, StringAndFoot, Difficulty.Hard, Difficulty.Hard,
                    omit: omit, restricted: restricted).Winner;
                return winner == Player.None ? 0.5 : winner == restricted ? 0 : 1;
            }
            pairs.Add((ScoreAgainst(Player.X) + ScoreAgainst(Player.O)) / 2);
        }
        double mean = pairs.Average();
        double se = Math.Sqrt(pairs.Sum(x => Math.Pow(x - mean, 2)) / (pairs.Count * (pairs.Count - 1)));
        output.WriteLine($"Omit {omit} {mean:F4} SE {se:F4}");
        Assert.True(mean >= 0.53);
    }

    [Fact]
    public void StringAndFootStrengthAndRoundWinners()
    {
        const int variant = StringAndFoot;
        int[] chosen = new int[3], won = new int[3], style = new int[8];
        int[,] winds = new int[3, 3], knots = new int[8, 3];
        int best = -1, longest = 1;
        void Track(Board b, int from, int d)
        {
            int i = b.GetCount(Reed) - 1, k = from / 100 - 5;
            chosen[k]++;
            knots[b.GetCount(i), k]++;
            winds[Math.Abs(b.GetCount(Wind) - 2), k]++;
            style[i] = k;
            if (d > longest) { best = i; longest = d; }
            if (b.GetCount(Shots) % 8 == 7)
            {
                if (best >= 0) won[style[best]]++;
                best = -1;
                longest = 1;
            }
        }
        foreach (var (strong, weak) in new[] { (Difficulty.Hard, Difficulty.Hard), (Difficulty.Medium, Difficulty.Easy), (Difficulty.Hard, Difficulty.Medium), (Difficulty.Hard, Difficulty.Easy) })
        {
            int games = strong == weak ? 2000 : 400;
            var scores = new List<double>();
            for (int seed = 0; seed < games; seed++)
            {
                int n = 2 + seed % 3 * 2;
                double Credit(Player p, Player seat) => p == Player.None ? 0.5 : p == seat ? 1 : 0;
                double first = Credit(Game(seed, n, variant, strong, weak, observe: strong == weak ? Track : null).Winner, Player.X);
                scores.Add(strong == weak ? first : (first + Credit(Game(seed, n, variant, weak, strong).Winner, Player.O)) / 2);
            }
            double mean = scores.Average();
            double se = Math.Sqrt(scores.Sum(x => Math.Pow(x - mean, 2)) / (games * (games - 1)));
            if (strong == weak) Assert.InRange(mean, 0.46, 0.54);
            else Assert.True(mean > 0.5 + 2 * se);
            output.WriteLine($"{strong} {weak} {mean:F4} SE {se:F4}");
        }
        for (int k = 3; k <= 7; k++) output.WriteLine($"Knots {k} {knots[k,0]} {knots[k,1]} {knots[k,2]}");
        for (int k = 0; k < 3; k++) output.WriteLine($"{k} {chosen[k]} {won[k]} wind {winds[0,k]} {winds[1,k]} {winds[2,k]}");
        Assert.All(chosen, count => Assert.InRange((double)count / chosen.Sum(), 0.1, 0.75));
        Assert.All(won, count => Assert.InRange((double)count / won.Sum(), 0.1, 0.75));
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 3)]
    [InlineData(2, 1)]
    public void SavedRoundFromFirstEdition(int variant, int pigs)
    {
        var rules = new TikaRules();
        var b = NewGame(rules, variant: variant, seed: 7);
        int[] moves = [100, 203, 510, 104, 204, 320, 101, 204, 320, 105, 204, 320,
                       102, 204, 320, 106, 204, 320, 103, 204, 320, 107, 204, 320];
        foreach (int move in moves)
        {
            Assert.False(rules.IsLegalAction(b, 610, 63, ToAct(b)));
            rules.ExecuteMove(b, move, 63, ToAct(b));
            if (b.GetCount(Shots) == 1) Assert.Equal((23191, 3034), (b.GetCount(8), b.GetCount(16)));
        }
        Assert.Equal((2, pigs, 0, Player.O), (b.GetCount(Round), b.GetCount(Score), b.GetCount(Score + 1), ToAct(b)));
    }

    [Fact]
    public void PartnersShareOneStringEvenOnAMiss()
    {
        var rules = new TikaRules();
        var b = NewGame(rules, 6, StringAndFoot, -7);
        for (int j = 0; j < 8; j++)
        {
            var p = ToAct(b);
            rules.ExecuteMove(b, rules.GetActions(b, p).First().From, 63, p);
            rules.ExecuteMove(b, 202, 63, p);
            Assert.False(rules.IsLegalAction(b, 410, 63, p));
            Assert.Equal(j < 2, rules.IsLegalAction(b, 610, 63, p));
            Assert.False(rules.IsLegalAction(b, 721, 63, p));
            rules.ExecuteMove(b, j < 2 ? 620 : 710, 63, p);
            if (j < 2) Assert.Equal(1, b.GetCount(TikaRules.Range));
        }
        Assert.Equal(2, b.GetCount(Round));
        Assert.Equal((0, 0), (b.GetCount(Strung), b.GetCount(Strung + 1)));
    }

    [Fact]
    public void StringCanOvershootAndFootStartsLow()
    {
        var heights = new List<double>();
        double farthest = 0;
        Assert.Equal(0, Run(3, 0, 3, 0, 0, frame: (_, z, _) => farthest = z).Z);
        Assert.True(farthest > 26);
        Assert.True(Run(7, 0, 3, 0, 0).Z > Run(7, 0, 2, 0, 0).Z);
        Assert.True(Math.Abs(Run(7, 0, 3, 2, 0).X) > 2);
        var foot = Run(3, 0, 4, 0, 1, frame: (_, _, h) => heights.Add(h));
        Assert.All(heights.Take(5), h => Assert.Equal(0, h));
        Assert.True(heights[5] > 0);
        var plain = Run(3, 0, 2, 0, 1);
        Assert.True(foot.X < plain.X && foot.Z < plain.Z);
        Assert.True(Run(3, 0, 4, 4, 0).Z > 0);
        Assert.True(Run(7, 0, 4, 0, 0).Z > Run(7, 0, 2, 0, 0).Z);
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
                for (int p = 0; p < 5; p++)
                    for (int k = 3; k <= 7; k++) Run(k, -w, p, e, w, (_, z) => p < 3 && z > 22, Frame);
        Assert.Equal(690407551u, hash);
    }

    [Fact]
    public void WholeGamesReplay()
    {
        var runs = (from n in new[] { 2, 4, 6 }
                    from variant in Enumerable.Range(0, 4)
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
