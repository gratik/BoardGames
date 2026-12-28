using static BoardGames.App.Core.Services.TableGame;
using System.Diagnostics;
using BoardGames.App.Components.Game.Rendering;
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

    private static (int Turns, int Shots, Player Winner, double Slowest) Game(int seed, int n, int variant, Difficulty first, Difficulty second, bool replay = false, int[]? picks = null, int? handSeed = null, int[]? stats = null)
    {
        var rules = new KalikRules(new Random(handSeed ?? seed));
        var b = NewGame(rules, n, variant, RotatingFrom + seed);
        var copy = b.Clone();
        double slowest = 0;
        int turns = 0;
        while (rules.CheckResult(b) == GameResult.InProgress)
        {
            var p = ToAct(b);
            long start = Stopwatch.GetTimestamp();
            int code = rules.ChooseAiMove(b, p, (int)p % 2 == 1 ? first : second)!.Value;
            int from = code / 10000 - 1, to = code % 10000;
            if (picks != null && Targets(b) && ((int)p % 2 == 1 ? first : second) == Difficulty.Hard)
                picks[(from - RackShot) / 100]++;
            int stage = b.GetCount(StageDistance);
            rules.ExecuteMove(b, from, to, p);
            if (stats != null)
            {
                if (stage == 1 && b.GetCount(StageDistance) == 2) stats[0]++;
                stats[1] += b.GetCount(LastLot);
            }
            slowest = Math.Max(slowest, Stopwatch.GetElapsedTime(start).TotalSeconds);
            if (from != -1 && (b.GetCount(Start) == 0 || b.GetCount(Start) == b.GetCount(Shots) || ToAct(b) != p || StageOf(b) == Stage.Over)) turns++;
            if (replay) rules.ExecuteMove(copy, from, to, p);
            Assert.True(b.GetCount(Shots) <= (variant == 6 ? 20 * n * n :
                Targets(b) ? 3 * (n + 8) * variant : 3 * n + 6 * n * Goal(b)));
        }
        if (stats != null) stats[2] += rules.ScoreOf(b, Player.X) + rules.ScoreOf(b, Player.O);
        if (Targets(b))
        {
            var winner = rules.CheckResult(b).Winner();
            Assert.True(winner is Player.X or Player.O);
            Assert.Equal(2, rules.ScoreOf(b, winner));
        }
        if (replay)
        {
            Assert.Equal(rules.CheckResult(b), rules.CheckResult(copy));
            for (int j = 0; j < b.CellCount; j++) Assert.Equal((b[j], b.GetCount(j)), (copy[j], copy.GetCount(j)));
        }
        return (turns, b.GetCount(Shots), rules.CheckResult(b).Winner(), slowest);
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(3, 6)]
    [InlineData(4, 6)]
    [InlineData(5, 6)]
    public async Task EngineRestoresSeatsAndHandMoves(int variant, int seats)
    {
        var config = new BoardConfiguration(Size, Size) { Players = seats, Variant = variant };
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
            if (j == 0 && Targets(engine.Board))
            {
                var scene = BoardSceneState.Build(engine, new(), [], null);
                Assert.Equal(variant, scene.Variant);
                Assert.Equal(seats, scene.Players);
                foreach (int c in (variant == 3 ? Row : Box).Append(Shooter))
                {
                    Assert.Equal("Pawn", scene.Pieces[c]);
                    Assert.Equal(engine.Board.GetCount(c), scene.Counts[c]);
                    Assert.NotEmpty(rules.Face(c, Size, engine.Board[c], PieceType.Pawn, scene.Counts[c], true).Text);
                }
            }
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
    public void TargetPhysicsHash()
    {
        uint hash = 2166136261;
        foreach (int shift in new[] { 0, 2700 })
        foreach (bool standing in new[] { true, false })
        foreach (int start in new[] { 400, 1000, 1600 })
        foreach (int offset in standing ? new[] { -36, 0, 36 } : new[] { -45, 15, -15, 45 })
        for (int error = -10; error <= 10; error++)
        {
            Bean[] list = standing
                ? [new(1000,1600), new(1000,1820), new(1000,2040), new(start,300)]
                : [new(800,3300), new(1200,3300), new(800,3700), new(1200,3700), new(start,300)];
            foreach (var b in list[..^1]) { b.Upright = standing; b.Y += shift; }
            int x = standing ? 1000 : offset is -45 or 15 ? 800 : 1200;
            Run(list, list.Length - 1, x + offset, list[0].Y, 1150, error, () =>
            {
                foreach (var b in list)
                foreach (double value in new[] { b.X, b.Y, b.U, b.V, b.State, b.Hits, b.Upright ? 1 : 0 })
                {
                    ulong bits = BitConverter.DoubleToUInt64Bits(value);
                    for (int k = 0; k < 8; k++) hash = unchecked((hash ^ (byte)(bits >> (8 * k))) * 16777619);
                }
            }, 4200);
        }
        Assert.Equal(3311928650u, hash);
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

    [Theory]
    [InlineData(0, 5)]
    [InlineData(1, 10)]
    [InlineData(2, 20)]
    public void SavedHoleDraw(int variant, int goal)
    {
        // Original deal 100007 followed by the two recorded clicks (-1,94), (2010,783) throughout.
        var b = NewGame(rules, 2, variant);
        for (int j = 0; j < 6 + 12 * goal; j++)
        {
            rules.ExecuteMove(b, -1, 94, ToAct(b));
            rules.ExecuteMove(b, 2010, 783, ToAct(b));
        }
        Assert.Equal(6, b.GetCount(Start));
        Assert.Equal(Pack(300, 300), b.GetCount(Cell(0)));
        Assert.Equal(Pack(700, 300), b.GetCount(Cell(1)));
        Assert.Equal(goal - 1, rules.ScoreOf(b, Player.X));
        Assert.Equal(GameResult.Draw, rules.CheckResult(b));
    }

    private void Throw(Board b, int choice, int error = 0) =>
        rules.ExecuteMove(b, RackShot + choice * 100 + 10 + error, TurnCellOf(b), ToAct(b));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void SecondEditionStillThrowsFromTheLeft(int variant)
    {
        var b = NewGame(rules, 5, variant, LaterFrom + 54);
        Assert.Equal(Player.X, ToAct(b));
        Assert.Equal(0, b.GetCount(Rotation));
        Shoot(b, Hole, Soft + 20);
        Assert.Equal(Player.O, ToAct(b));
        Assert.Equal(55, b.GetCount(Lots));
    }

    [Theory]
    [InlineData(3, 2000, 500)]
    [InlineData(4, 3000, 800)]
    public void OnlyLastTieDrawsLots(int variant, int start, int step)
    {
        var b = NewGame(rules, 6, variant, RotatingFrom + 1);
        for (int stage = 1; stage <= 5; stage++)
        {
            Assert.Equal(stage, b.GetCount(StageDistance));
            Assert.Equal(start + step * (stage - 1) + 300, Read(b.GetCount(variant == 3 ? Row[0] : Box[0])).Y);
            Assert.Equal(stage > 1, rules.DescribePhase(b, ToAct(b))!.Contains("Tie-break from"));
            // Both sides already have the same unbeatable first-throw clearance.
            b.SetCount(Best, variant * 10 + variant - 1);
            b.SetCount(BestOther, b.GetCount(Best));
            int seats = stage == 1 ? 6 : 2;
            for (int turn = 0; turn < seats; turn++)
            {
                Assert.Equal(turn, b.GetCount(Played));
                b.SetCount(Attempt, variant - 1);
                Throw(b, 0);
            }
            Assert.Equal(stage == 5 ? 1 : 0, b.GetCount(LastLot));
        }
        Assert.Equal(1, rules.ScoreOf(b, Player.X) + rules.ScoreOf(b, Player.O));
        Assert.Equal(1, b.GetCount(StageDistance));
    }

    [Fact]
    public void EvenAllMissesEndWithTwoVictories()
    {
        var b = NewGame(rules, 6, 3, RotatingFrom + 10);
        for (int j = 0; j < 200 && StageOf(b) == Stage.Playing; j++)
        {
            if (Read(b.GetCount(Shooter)).X < 1000) Throw(b, 2, -10);
            else Throw(b, 0, 10);
            Assert.Equal(0, b.GetCount(Taken));
        }
        Assert.Equal(Stage.Over, StageOf(b));
        var winner = rules.CheckResult(b).Winner();
        Assert.Equal(2, rules.ScoreOf(b, winner));
        Assert.Equal(2, rules.ScoreOf(b, (Player)((int)winner + 4)));
    }

    [Fact]
    public void RowFallsInSequenceAndOpponentReplies()
    {
        var weak = new Bean(1000,1600) { Upright = true };
        Run([weak, new(1000,300)], 1, 1000, 1510, 0, 0, yard: 4200);
        Assert.NotEqual(0, weak.Hits);
        Assert.True(weak.Upright);
        var b = NewGame(rules, 2, 3, LaterFrom);
        var first = ToAct(b);
        Throw(b, 1);
        Assert.Equal(3, b.GetCount(Taken));
        Assert.NotEqual(first, ToAct(b));
        Assert.All(Row, cell => Assert.True(b.GetCount(cell) > 0));
        for (int j = 0; j < 3; j++) Throw(b, 0, -10);
        Assert.Equal(1, rules.ScoreOf(b, first));
        Assert.Equal(first, ToAct(b));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(b));
    }

    [Fact]
    public void SquareFoulRestoresTargetsAndUsesThrow()
    {
        var b = NewGame(rules, 2, 4, LaterFrom);
        Throw(b, 1, -1);
        Assert.Equal(1, b.GetCount(Foul));
        Assert.Equal(0, b.GetCount(Cleared));
        Assert.Equal(1, b.GetCount(Attempt));
        Throw(b, 0);
        Assert.Equal(0, b.GetCount(Foul));
        Assert.Equal(2, b.GetCount(Taken));
        Assert.Equal(2, Box.Count(i => b.GetCount(i) == 0));
        Assert.False(rules.IsLegalAction(b, RackShot + 21, TurnCellOf(b), ToAct(b)));
    }

    [Fact]
    public void HolePartnersSharePointsButCannotScoreOffEachOther()
    {
        var b = NewGame(rules, 4, 5);
        Assert.True(rules.ArePartners(b, Player.X, (Player)3));
        Assert.False(rules.ArePartners(NewGame(rules, 4), Player.X, (Player)3));
        b.SetCount(Pending, 0);
        b.SetCount(Cell(0), Pack(500, 900));
        b.SetCount(Cell(2), Pack(1100, 900));
        b.SetCount(Cell(0) + 2, 2);
        Shoot(b);
        Assert.Equal(1, rules.ScoreOf(b, (Player)3));
        b.SetCount(Cell(0), Pack(500, 900));
        Shoot(b, Cell(2), Hard + 10);
        Assert.Equal(1, rules.ScoreOf(b, Player.X));
        Assert.Equal(Player.O, ToAct(b));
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

    private Board Match(int players, params int[] points)
    {
        var b = NewGame(rules, players, 6);
        b.SetCount(Pending, 0);
        b.SetCount(Start, 6);
        b.SetCount(Shots, 12);
        for (int k = 0; k < players; k++)
        {
            b.SetCount(Cell(k), Pack(300 + 350 * k, 900));
            b.SetCount(Cell(k) + 1, points[k]);
            b.SetCount(Cell(k) + 2, (k + 1) % players + 1);
        }
        return b;
    }

    // A straight hard shot from a metre away, which clears the foot and wins the game.
    private void Win(Board b, int seat, int target)
    {
        b.MakeMove(TurnCellOf(b), (Player)(seat + 1), PieceType.None);
        b.SetCount(Cell(seat), Pack(600, 700));
        b.SetCount(Cell(target), Pack(600, 1200));
        Shoot(b, Cell(target), Hard + 10);
    }

    [Fact]
    public void MatchHasNoPartners()
    {
        Assert.Equal([2, 3, 4, 5], GameCatalog.Get(GameType.Kalik).PlayerCountsFor(6));
        var b = Match(4, 1, 0, 0, 0);
        Win(b, 0, 2);
        Assert.Equal(2, PointsOf(b, Player.X));
        Assert.Equal(0, PointsOf(b, (Player)3));
        Assert.Equal(0, rules.ScoreOf(b, Player.X));
    }

    [Fact]
    public void WonGameClearsTheTableAndTheNextSeatThrowsFirst()
    {
        var b = Match(3, 4, 3, 2);
        b.SetCount(Lots, 40);
        b.SetCount(Rotation, 1);
        var before = b.Clone();
        Win(b, 0, 1);
        Assert.Equal((1, 0, 0), (rules.ScoreOf(b, Player.X), rules.ScoreOf(b, Player.O), rules.ScoreOf(b, (Player)3)));
        Assert.Equal((13, 13, 41, 2, 2, 7), (b.GetCount(Shots), b.GetCount(Start), b.GetCount(Lots), b.GetCount(GameFrom), b.GetCount(Rotation), b.GetCount(Pending)));
        Assert.Equal((Player)3, ToAct(b));
        Assert.All(new[] { Used, Aim, Changes, Foul }, c => Assert.Equal(0, b.GetCount(c)));
        for (int k = 0; k < 3; k++) for (int j = 0; j < 3; j++) Assert.Equal(0, b.GetCount(Cell(k) + j));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(b));
        Assert.Equal("Won the game", rules.Describe(before, b, Hard + 10, TurnCellOf(b), Player.X));
        string hint = rules.DescribePhase(b, (Player)3, p => "P" + (int)p) ?? "";
        Assert.Contains("P1 won that game.", hint);
        Assert.Contains("Victories: P1 1, P2 0, P3 0.", hint);
    }

    [Theory]
    [InlineData(2, 0, GameResult.XWins)]
    [InlineData(3, 2, GameResult.P3Wins)]
    public void SecondVictoryWinsTheMatch(int players, int seat, GameResult result)
    {
        var b = Match(players, [.. Enumerable.Repeat(4, players)]);
        for (int k = 0; k < players; k++) b.SetCount(Victories + k, 1);
        var before = b.Clone();
        Win(b, seat, (seat + 1) % players);
        Assert.Equal(result, rules.CheckResult(b));
        Assert.Equal(2, rules.ScoreOf(b, (Player)(seat + 1)));
        Assert.Equal("Won the match", rules.Describe(before, b, Hard + 10, TurnCellOf(b), (Player)(seat + 1)));
    }

    [Fact]
    public void ShotLimitGivesTheGameToTheHighestOrDrawsLots()
    {
        // Player 1 misses with the last shot. Player 3 leads, or shares the lead with player 2.
        Board Limit(int lots, int second)
        {
            var b = Match(3, 1, second, 3);
            b.SetCount(Lots, lots);
            b.SetCount(Shots, 6 + 6 * 5 * 3 - 1);
            b.MakeMove(TurnCellOf(b), Player.X, PieceType.None);
            var before = b.Clone();
            Shoot(b, 0, Soft + 10);
            string said = rules.Describe(before, b, Soft + 10, TurnCellOf(b), Player.X);
            int winner = rules.ScoreOf(b, Player.O) == 1 ? 2 : 3;
            Assert.Equal($"Reached the shot limit, player {winner} won the game{(second == 3 ? " by lot" : "")}", said);
            return b;
        }
        int[] won = new int[3];
        for (int lots = 1; lots <= 200; lots++)
        {
            Assert.Equal(1, rules.ScoreOf(Limit(lots, 2), (Player)3));
            var b = Limit(lots, 3);
            for (int k = 0; k < 3; k++) won[k] += rules.ScoreOf(b, (Player)(k + 1));
        }
        Assert.Equal((0, 200), (won[0], won[1] + won[2]));
        Assert.InRange(won[1], 70, 130);
    }

    [Fact]
    public void SecondOpeningThrowsTiesAgain()
    {
        var b = Match(2, 4, 0);
        Win(b, 0, 1);
        // Two beans in the hole are equally near, well past the first game's limit of four throws.
        Assert.True(b.GetCount(Shots) > 4);
        for (int k = 0; k < 2; k++) Shoot(b);
        bool level = b.GetCount(Pending) == 3;
        Assert.True(level);
        Assert.Equal(b.GetCount(Start) + 2, b.GetCount(Shots));
    }

    [Fact]
    public void WholeVariantSixMatchesEndAndReplay()
    {
        var observed = new Dictionary<int, (int Count, int Total, int Max)>();
        foreach (int n in new[] { 2,3,4,5 })
        foreach (Difficulty level in Enum.GetValues<Difficulty>())
        for (int seed = 0; seed < 8; seed++)
        {
            var game = Game(seed, n, 6, level, level, true);
            Assert.True(game.Shots <= 20 * n * n);
            Assert.True(game.Winner == Player.None || (int)game.Winner <= n);
            var value = observed.GetValueOrDefault(n);
            observed[n] = (value.Count + 1, value.Total + game.Shots, Math.Max(value.Max, game.Shots));
        }
        foreach (var pair in observed)
            output.WriteLine($"VariantSixShots {pair.Key} matches {pair.Value.Count} total {pair.Value.Total} average {(double)pair.Value.Total / pair.Value.Count:F1} max {pair.Value.Max}");
    }

    // Opt in to longer trials with a file path in KALIK_SEATS or KALIK_TRIALS.
    [Fact]
    public void MatchTrials()
    {
        if (Environment.GetEnvironmentVariable("KALIK_MATCHES") is not { } path) return;
        foreach (int v in new[] { 3, 4 })
        foreach (int n in new[] { 2, 4, 6 })
        foreach (var high in Enum.GetValues<Difficulty>())
        foreach (var low in Enum.GetValues<Difficulty>().Where(d => d <= high))
        {
            int[] stats = new int[3], picks = new int[4];
            var rng = new Random(987 + n + v * 10);
            int shots = 0, wins = 0;
            var pairs = Enumerable.Range(0, 200).Select(_ =>
            {
                int deal = rng.Next(RotatingSeeds), hand = rng.Next();
                double PlayOne(bool swap)
                {
                    var g = Game(deal, n, v, swap ? low : high, swap ? high : low, picks: picks, handSeed: hand, stats: stats);
                    shots += g.Shots;
                    if (g.Winner == Player.X) wins++;
                    return g.Winner == (swap ? Player.O : Player.X) ? 1 : 0;
                }
                return high == low ? PlayOne(false) : (PlayOne(false) + PlayOne(true)) / 2;
            }).ToArray();
            double mean = pairs.Average(), se = Math.Sqrt(pairs.Sum(x => (x - mean) * (x - mean)) / 39800);
            System.IO.File.AppendAllText(path, $"{v} {n} {high} {low} {mean:F4} {se:F4} {wins} {shots} {string.Join(',', stats)} {string.Join(',', picks)}\n");
        }
    }

    [Fact]
    public void EqualSeats()
    {
        if (Environment.GetEnvironmentVariable("KALIK_SEATS") is not { } path) return;
        foreach (int v in new[] { 3, 4, 5, 0, 1, 2 })
        foreach (int n in GameCatalog.Get(GameType.Kalik).PlayerCountsFor(v))
        {
            var wins = new int[n + 1];
            var rng = new Random(993);
            for (int i = 0; i < 2000; i++)
            {
                var game = Game(rng.Next(RotatingSeeds), n, v, Difficulty.Hard, Difficulty.Hard, handSeed: rng.Next());
                wins[(int)game.Winner]++;
            }
            System.IO.File.AppendAllText(path, $"{v} {n} {string.Join(',', wins)}\n");
        }
    }

    [Fact]
    public void Trials()
    {
        if (Environment.GetEnvironmentVariable("KALIK_TRIALS") is not { } path) return;
        foreach (int v in new[] { 3, 4, 5, 0, 1, 2 })
        foreach (int n in GameCatalog.Get(GameType.Kalik).PlayerCountsFor(v))
        foreach (var (strong, weak) in new[] { (Difficulty.Medium, Difficulty.Easy), (Difficulty.Hard, Difficulty.Medium),
                     (Difficulty.Hard, Difficulty.Easy), (Difficulty.Hard, Difficulty.Hard) })
        {
            int[] picks = new int[4], wins = new int[n + 1];
            var pairs = Enumerable.Range(0, 200).Select(seed =>
            {
                double RunOne(int id, bool swap)
                {
                    var game = Game(id, n, v, swap ? weak : strong, swap ? strong : weak, picks: picks);
                    int w = (int)game.Winner;
                    wins[w]++;
                    return w == 0 ? 0.5 : w % 2 == (swap ? 0 : 1) ? 1 : 0;
                }
                return (RunOne(seed, false) + RunOne(strong == weak ? seed + 200 : seed, strong != weak)) / 2;
            }).ToArray();
            double mean = pairs.Average(), se = Math.Sqrt(pairs.Sum(x => (x - mean) * (x - mean)) / 39800);
            System.IO.File.AppendAllText(path, $"{v} {n} {strong} {weak} {mean:F4} {se:F4} {string.Join(',', wins)} {string.Join(',', picks)}\n");
        }
    }

    [Fact]
    public void VariantReplayHashesBeforeChange()
    {
        var baselines = new Dictionary<(int Variant, int Players, int Seed), uint>
        {
            [(0,2,11)] = 3864855865, [(0,2,29)] = 2765330747, [(0,2,47)] = 2372022754,
            [(0,3,11)] = 3773966608, [(0,3,29)] = 1395570574, [(0,3,47)] = 1720002062,
            [(0,4,11)] = 3540318659, [(0,4,29)] = 3762340007, [(0,4,47)] = 2275452293,
            [(0,5,11)] = 2158299615, [(0,5,29)] = 896609583, [(0,5,47)] = 3666953999,
            [(1,2,11)] = 1873855710, [(1,2,29)] = 28578027, [(1,2,47)] = 3994632491,
            [(1,3,11)] = 2433663840, [(1,3,29)] = 1794918382, [(1,3,47)] = 2192290107,
            [(1,4,11)] = 72424220, [(1,4,29)] = 955703509, [(1,4,47)] = 429447064,
            [(1,5,11)] = 310026451, [(1,5,29)] = 2357191628, [(1,5,47)] = 4111498023,
            [(2,2,11)] = 2869535026, [(2,2,29)] = 660438811, [(2,2,47)] = 1820967658,
            [(2,3,11)] = 757269076, [(2,3,29)] = 3148958964, [(2,3,47)] = 3560030606,
            [(2,4,11)] = 1190037694, [(2,4,29)] = 864977272, [(2,4,47)] = 2950889962,
            [(2,5,11)] = 2502373774, [(2,5,29)] = 932276195, [(2,5,47)] = 1141159927,
            [(3,2,11)] = 2330190531, [(3,2,29)] = 3303986557, [(3,2,47)] = 2615002689,
            [(3,4,11)] = 1535426414, [(3,4,29)] = 3847862852, [(3,4,47)] = 2316234257,
            [(3,6,11)] = 2874493630, [(3,6,29)] = 3449836587, [(3,6,47)] = 2058771519,
            [(4,2,11)] = 557193751, [(4,2,29)] = 616354259, [(4,2,47)] = 4195940346,
            [(4,4,11)] = 836486548, [(4,4,29)] = 90227880, [(4,4,47)] = 4084351574,
            [(4,6,11)] = 2873393296, [(4,6,29)] = 1725065524, [(4,6,47)] = 3269442059,
            [(5,4,11)] = 3945279749, [(5,4,29)] = 2384510306, [(5,4,47)] = 448354690,
            [(5,6,11)] = 3323412486, [(5,6,29)] = 466957574, [(5,6,47)] = 4143463871,
        };
        foreach (int variant in Enumerable.Range(0, 6))
        foreach (int n in GameCatalog.Get(GameType.Kalik).PlayerCountsFor(variant))
        foreach (int seed in new[] { 11, 29, 47 })
        {
            var rules = new KalikRules(new Random(900 + seed));
            var b = NewGame(rules, n, variant, RotatingFrom + seed);
            int loops = 0;
            while (rules.CheckResult(b) == GameResult.InProgress && loops++ < 1000)
            {
                var p = ToAct(b);
                int code = rules.ChooseAiMove(b, p, Difficulty.Medium)!.Value;
                rules.ExecuteMove(b, code / 10000 - 1, code % 10000, p);
            }
            uint hash = 2166136261;
            for (int j = 0; j < b.CellCount; j++)
            {
                foreach (byte value in new[] { (byte)b[j], (byte)(b.GetCount(j) >> 24), (byte)(b.GetCount(j) >> 16), (byte)(b.GetCount(j) >> 8), (byte)b.GetCount(j) })
                    hash = unchecked((hash ^ value) * 16777619);
            }
            output.WriteLine($"Baseline {variant} {n} {seed} {hash}");
            Assert.Equal(baselines[(variant,n,seed)], hash);
        }
    }

    [Fact]
    public void WholeGamesReplay()
    {
        var runs = (from variant in Enumerable.Range(0, 6)
                    from n in GameCatalog.Get(GameType.Kalik).PlayerCountsFor(variant)
                    from level in Enum.GetValues<Difficulty>()
                    from seed in Enumerable.Range(0, 5)
                    select Game(seed, n, variant, level, level, true)).OrderBy(r => r.Turns).ToArray();
        output.WriteLine($"Matrix {runs.Length} turns {runs[runs.Length / 2 - 1].Turns}/{runs[runs.Length / 2].Turns} max {runs.Last().Turns}, shots {runs.OrderBy(r => r.Shots).ElementAt(runs.Length / 2).Shots} max {runs.Max(r => r.Shots)}, draws {runs.Count(r => r.Winner == Player.None)}, slowest {runs.Max(r => r.Slowest)}");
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

    [Theory]
    [InlineData(Difficulty.Medium, Difficulty.Easy)]
    [InlineData(Difficulty.Hard, Difficulty.Medium)]
    public void MatchStrength(Difficulty strong, Difficulty weak)
    {
        double slowest = 0;
        int draws = 0;
        var pairs = Enumerable.Range(0, 100).Select(seed =>
        {
            var a = Game(seed, 2, 6, strong, weak);
            var b = Game(seed, 2, 6, weak, strong);
            slowest = Math.Max(slowest, Math.Max(a.Slowest, b.Slowest));
            double Credit(Player p, int parity)
            {
                if (p == Player.None) { draws++; return 0.5; }
                return (int)p % 2 == parity ? 1 : 0;
            }
            return (Credit(a.Winner, 1) + Credit(b.Winner, 0)) / 2;
        }).ToArray();
        double mean = pairs.Average(), se = Math.Sqrt(pairs.Sum(x => (x - mean) * (x - mean)) / 9900);
        output.WriteLine($"MatchStrength 2 {strong} {mean:P1} SE {se:P2} draws {draws} slowest {slowest}");
        Assert.True(mean > 0.5);
    }
}
