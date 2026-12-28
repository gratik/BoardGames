using static BoardGames.App.Core.Services.TableGame;
using System.Diagnostics;
using Xunit.Abstractions;
using static BoardGames.App.Core.Services.KalikRules;
using static BoardGames.App.Core.Services.KalikPhysics;

namespace BoardGames.Tests.Core;

public class KalikTests(ITestOutputHelper output)
{
    private static Board NewGame(KalikRules rules, int players = 2, int variant = 0, int deal = 100007)
    {
        var b = new Board(new BoardConfiguration(Size, Size) { Players = players, Variant = variant });
        rules.InitializeBoard(b);
        rules.ExecuteMove(b, deal, TurnCellOf(b), Player.X);
        return b;
    }

    private static (int Turns, int Shots, Player Winner, double Slowest) Game(int seed, int n, int variant, Difficulty first, Difficulty second, bool replay = false)
    {
        var rules = new KalikRules(new Random(seed));
        var b = NewGame(rules, n, variant, LaterFrom + seed);
        var copy = b.Clone();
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
            if (from != -1 && (b.GetCount(Start) == 0 || b.GetCount(Start) == b.GetCount(Shots) || ToAct(b) != p || StageOf(b) == Stage.Over)) turns++;
            if (replay) rules.ExecuteMove(copy, from, to, p);
            Assert.True(b.GetCount(Shots) <= 3 * n + 6 * n * Goal(b));
        }
        if (replay)
        {
            Assert.Equal(rules.CheckResult(b), rules.CheckResult(copy));
            for (int j = 0; j < b.CellCount; j++) Assert.Equal((b[j], b.GetCount(j)), (copy[j], copy.GetCount(j)));
        }
        return (turns, b.GetCount(Shots), rules.CheckResult(b).Winner(), slowest);
    }

    [Fact]
    public async Task EngineRestoresFiveSeatsAndHandMoves()
    {
        var config = new BoardConfiguration(Size, Size) { Players = 5 };
        var engine = new GameEngine(new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]),
            [new TicTacToeRules(), rules], Mock.Of<Microsoft.Extensions.Logging.ILogger<GameEngine>>());
        await engine.StartGame(GameType.Kalik, GameMode.PvP, Difficulty.Hard, config);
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
        await engine.RestoreGame(GameType.Kalik, GameMode.PvP, Difficulty.Hard, config, history);
        Assert.Equal(history, engine.MoveHistory);
        for (int j = 0; j < before.CellCount; j++)
            Assert.Equal((before[j], before.GetCount(j)), (engine.Board[j], engine.Board.GetCount(j)));
    }

    [Fact]
    public void PhysicsHash()
    {
        // node tests/BoardGames.Tests/Core/kalikHash.mjs
        uint hash = 2166136261;
        for (int error = -10; error <= 10; error++)
            foreach (int extra in new[] { 0, 850 })
                foreach (int offset in new[] { -60, 0, 60, 500 })
                {
                    Bean[] list = [new(1000, 300), new(1000 + offset, 1300), new(1000, 1600)];
                    Run(list, 0, 1000, 2300, extra, error, () =>
                    {
                        foreach (var b in list)
                            foreach (double value in new[] { b.X, b.Y, b.U, b.V, b.State, b.Hits })
                            {
                                ulong bits = BitConverter.DoubleToUInt64Bits(value);
                                for (int k = 0; k < 8; k++) hash = unchecked((hash ^ (byte)(bits >> (8 * k))) * 16777619);
                            }
                    });
                }
        Assert.Equal(1621085633u, hash);
    }

    [Fact]
    public void RangeSpeedAndGlance()
    {
        Bean a = new(1000, 300);
        Run([a], 0, 1200, 2100, 0, 0);
        Assert.Equal(1200, a.X, 6);
        Assert.Equal(2100, a.Y, 6);
        Bean fast = new(1000, 300);
        Run([fast], 0, 1000, 2300, 850, 0);
        Assert.Equal(2, fast.State);
        Bean slow = new(1000, 300);
        Run([slow], 0, 1000, 2300, 0, 0);
        Assert.Equal(1, slow.State);
        Bean shooter = new(1000, 300), other = new(1050, 1200);
        Run([shooter, other], 0, 1000, 2000, 0, 0);
        Assert.True(shooter.X < 1000 && other.X > 1050);
    }

    private readonly KalikRules rules = new();
    private void Shoot(Board b, int aim = Hole, int force = Soft + 10)
    {
        rules.ExecuteMove(b, -1, aim, ToAct(b));
        rules.ExecuteMove(b, force, TurnCellOf(b), ToAct(b));
    }

    private Board SetUp(int score = 0)
    {
        var b = NewGame(rules);
        b.SetCount(Pending, 0);
        b.SetCount(Cell(0), Pack(500, 900));
        b.SetCount(Cell(1), Pack(1100, 900));
        b.SetCount(Cell(0) + 1, score);
        b.SetCount(Cell(0) + 2, 2);
        b.SetCount(Cell(1) + 2, 1);
        return b;
    }

    [Fact]
    public void OrderAndRethrows()
    {
        var b = NewGame(rules);
        Shoot(b, Hole, Soft + 19);
        Shoot(b);
        Assert.Equal(Player.O, ToAct(b));
        Assert.Equal(0, rules.ScoreOf(b, Player.O));
        Assert.Equal(300, Read(b.GetCount(Cell(1))).Y);
        b = NewGame(rules);
        for (int j = 0; j < 6; j++) Shoot(b);
        Assert.Equal(6, b.GetCount(Start));
        Assert.Equal(Player.X, ToAct(b));
        b = NewGame(rules);
        b.SetCount(Pending, 1);
        b.SetCount(Cell(1), Pack(925, 1300)); // halfway from X to the hole
        Shoot(b);
        Assert.Equal(3, b.GetCount(Pending));
    }

    [Fact]
    public void FirstHoleRequiredAndCannotRepeat()
    {
        var b = SetUp();
        Assert.Equal([Hole], rules.GetValidDestinations(b, -1, Player.X));
        Assert.False(rules.IsLegalAction(b, Hard + 10, TurnCellOf(b), Player.X));
        Shoot(b);
        Assert.Equal(1, rules.ScoreOf(b, Player.X));
        Assert.Equal(Player.X, ToAct(b));
        Shoot(b);
        Assert.Equal(1, rules.ScoreOf(b, Player.X));
        Assert.Equal(Player.O, ToAct(b));
    }

    [Fact]
    public void FootPenaltyAndCleanHit()
    {
        var b = SetUp(1);
        Shoot(b, Cell(1));
        Assert.Equal(1, b.GetCount(Foul));
        Assert.Equal(1, rules.ScoreOf(b, Player.X));
        Assert.Equal(Player.O, ToAct(b));
        b = SetUp(1);
        Shoot(b, Cell(1), Hard + 10);
        Assert.Equal(2, rules.ScoreOf(b, Player.X));
        Assert.True(Read(b.GetCount(Cell(1))).X > 1400);
        Assert.Equal(Player.X, ToAct(b));
        Shoot(b, Cell(1), Hard + 10);
        Assert.Equal(2, rules.ScoreOf(b, Player.X));
        Assert.Equal(Player.O, ToAct(b));
        Assert.Equal(300, Read(b.GetCount(Cell(1))).Y);
    }

    [Fact]
    public void CanScoreForTwoDifferentBeansOnOneShot()
    {
        var b = NewGame(rules, 3);
        b.SetCount(Pending, 0);
        b.SetCount(Cell(0), Pack(1000, 300));
        b.SetCount(Cell(0) + 1, 1);
        b.SetCount(Cell(1), Pack(940, 1000));
        b.SetCount(Cell(2), Pack(1060, 1000));
        Shoot(b, 5 * Size + 10, Hard + 10);
        Assert.Equal(3, rules.ScoreOf(b, Player.X));
        Assert.Equal(Player.X, ToAct(b));
    }

    [Fact]
    public void AimChangesAreBoundedAndHandIsValidated()
    {
        var b = SetUp(1);
        for (int j = 0; j < 8; j++) rules.ExecuteMove(b, -1, Hole, Player.X);
        Assert.Empty(rules.GetValidDestinations(b, -1, Player.X));
        Assert.False(rules.IsLegalAction(b, Hard + 21, TurnCellOf(b), Player.X));
        Assert.True(rules.IsLegalAction(b, Hard + 20, TurnCellOf(b), Player.X));
    }

    [Fact]
    public void LastMustHitAndLimitSettlesByScore()
    {
        var b = SetUp(4);
        Shoot(b);
        Assert.Equal(4, rules.ScoreOf(b, Player.X));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(b));
        b = SetUp(4);
        Shoot(b, Cell(1), Hard + 10);
        Assert.Equal(GameResult.XWins, rules.CheckResult(b));
        foreach (int score in new[] { 0, 1 })
        {
            b = SetUp(score);
            b.SetCount(Shots, 59);
            Shoot(b, Hole, Soft + 20);
            Assert.Equal(score == 0 ? GameResult.Draw : GameResult.XWins, rules.CheckResult(b));
        }
    }

    [Fact]
    public void WholeGamesReplay()
    {
        var runs = (from n in Enumerable.Range(2, 4)
                    from variant in Enumerable.Range(0, 3)
                    from level in Enum.GetValues<Difficulty>()
                    from seed in Enumerable.Range(0, 5)
                    select Game(seed, n, variant, level, level, true)).OrderBy(r => r.Turns).ToArray();
        output.WriteLine($"Matrix {runs.Length} turns {runs[89].Turns}/{runs[90].Turns} max {runs.Last().Turns}, shots {runs.OrderBy(r => r.Shots).ElementAt(90).Shots} max {runs.Max(r => r.Shots)}, draws {runs.Count(r => r.Winner == Player.None)}, slowest {runs.Max(r => r.Slowest)}");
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
        var pairs = Enumerable.Range(0, 100).Select(seed =>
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
        double mean = pairs.Average(), se = Math.Sqrt(pairs.Sum(x => (x - mean) * (x - mean)) / 9900);
        output.WriteLine($"Strength {n} {strong} {mean:P1} SE {se:P2} draws {draws} slowest {slowest}");
        Assert.True(mean > 0.5);
    }
}
