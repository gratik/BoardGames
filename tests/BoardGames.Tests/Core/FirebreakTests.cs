using BoardGames.App.Components.Game.Rendering;
using BoardGames.App.Core.Personalities;
using BoardGames.App.Core.GamesNight;
using BoardGames.App.Core.Review;
using Microsoft.Extensions.Logging.Abstractions;
using R = BoardGames.App.Core.Services.FirebreakRules;

namespace BoardGames.Tests.Core;

public class FirebreakTests
{
    private readonly R rules = new(new Random(42));

    private Board Start(int players = 2, int variant = 0, int seed = 7)
    {
        var b = new Board(new BoardConfiguration(R.Size, R.Size) { Players = players, Variant = variant });
        rules.InitializeBoard(b);
        rules.ExecuteMove(b, R.DealFrom + seed, 323, Player.X);
        return b;
    }

    [Fact]
    public void ComputerTeamsFinish()
    {
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
        for (int variant = 0; variant < 3; variant++)
        {
            int wins = 0;
            for (int players = 2; players <= 4; players++)
            for (int seed = 0; seed < 10; seed++)
            {
                var b = Start(players, variant, seed);
                for (int i = 0; i < 350 && R.StageOf(b) != R.Stage.Over; i++)
                {
                    var p = R.ToAct(b);
                    int m = rules.ChooseAiMove(b, p, level)!.Value;
                    rules.ExecuteMove(b, m / 10000 - 1, m % 10000, p);
                }
                Assert.True(rules.CheckResult(b) is GameResult.SharedWin or GameResult.SharedLoss);
                if (rules.CheckResult(b) == GameResult.SharedWin) wins++;
            }
            Console.WriteLine($"{level} {variant} won {wins}/30");
        }
    }

    private static int Town(int i) => i / 8 * R.Size + i % 8;
    private static int Heat(Board b, int i) => b.GetCount(Town(i)) & 3;
    private static void SetHeat(Board b, int i, int n) => b.SetCount(Town(i), b.GetCount(Town(i)) - Heat(b,i) + n);
    private static void Hold(Board b, Player p, params int[] cards)
    {
        foreach (int i in cards) b.MakeMove(108 + i, p, PieceType.None);
    }

    [Fact]
    public void RoadNetworkMatchesTheTable()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir.FullName,"BoardGames.slnx"))) dir = dir.Parent!;
        var js = File.ReadAllText(Path.Combine(dir.FullName,"src/BoardGames.App/wwwroot/js/board3d/modern/firebreak.js"));
        Assert.Contains($"export const roads = '{R.RoadList}';",js);
        for (int i = 0; i < 48; i++)
        {
            Assert.InRange(R.Distance(0,i),0,47);
            Assert.InRange(Enumerable.Range(0,48).Count(j => R.Distance(i,j) == 1),2,6);
        }
        // Sample each centre line against the town footprint plus half the road width.
        var coords = js.Split("const sites = [")[1].Split("];")[0];
        var sites = System.Text.RegularExpressions.Regex.Matches(coords, @"\[([^\]]+)\]")
            .Select(m => m.Groups[1].Value.Split(',').Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray())
            .ToArray();
        Assert.Equal(48,sites.Length);
        foreach (string road in R.RoadList.Split(' '))
        {
            var ends = road.Split('-').Select(int.Parse).ToArray();
            var a = sites[ends[0]];
            var b = sites[ends[1]];
            for (int k = 1; k < 100; k++)
            {
                double x = a[0] + (b[0]-a[0])*k/100;
                double z = a[1] + (b[1]-a[1])*k/100;
                for (int town = 0; town < sites.Length; town++)
                    if (!ends.Contains(town))
                        Assert.True(Math.Abs(sites[town][0]-x) >= .76 || Math.Abs(sites[town][1]-z) >= .51,
                            $"Road {road} crosses town {town}");
            }
        }
        Assert.True(R.Distance(3,4) > 1);
        Assert.Equal(1,R.Distance(10,19));
    }

    [Fact]
    public void CardTapFliesAndScoutFollowsRoads()
    {
        var b = Blank();
        Hold(b, Player.X, 3);
        Play(b, -1, 8);
        Assert.Equal(Player.None, b[111]);
        Assert.Equal(8, b.GetCount(Town(3)));
        Assert.DoesNotContain(Town(4), rules.GetValidDestinations(b,-1,Player.X));
        b.SetCount(163,4);
        Assert.Contains(Town(12), rules.GetValidDestinations(b,-1,Player.X));
        Assert.DoesNotContain(Town(4), rules.GetValidDestinations(b,-1,Player.X));
    }

    [Fact]
    public void HolderCanChooseACoolerTownAndBuildRemotely()
    {
        var b = Blank();
        SetHeat(b,0,3);
        SetHeat(b,12,1);
        Hold(b,Player.O,48,51);
        Play(b,409,1012);
        Assert.Equal(3,Heat(b,0));
        Assert.Equal(0,Heat(b,12));
        Play(b,409,1000 + 3 * 48 + 12);
        Assert.Equal(4,b.GetCount(Town(12)));
        Assert.Equal(4,b.GetCount(168));
    }

    private Board Blank()
    {
        var b = Start();
        for (int i = 0; i < 53; i++) b.UndoMove(108 + i);
        for (int i = 0; i < 48; i++) SetHeat(b, i, 0);
        b.SetCount(163, 3);
        b.SetCount(164, 4);
        return b;
    }

    private void Play(Board b, int from, int to = 0) => rules.ExecuteMove(b, from, to, R.ToAct(b));
    private void Threat(Board b, int i)
    {
        b.SetCount(168, 0);
        b.SetCount(169, 0);
        b.SetCount(170, 2);
        b.SetCount(260 + b.GetCount(175) - 1, i);
        Play(b, 407);
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    [InlineData(4, 2)]
    public void Deployment(int players, int variant)
    {
        var b = Start(players, variant);
        var towns = Enumerable.Range(0, 48).ToArray();
        foreach (int n in new[] { 1, 2, 3 }) Assert.Equal(3, towns.Count(i => Heat(b,i) == n));
        Assert.Single(towns, i => (b.GetCount(Town(i)) & 4) != 0);
        foreach (var p in PlayerTurns.InPlay(players))
        {
            Assert.Equal(6 - players, Enumerable.Range(108, 53).Count(i => b[i] == p));
            Assert.NotEqual(0, b.GetCount(Town(19)) & (4 << (int)p));
        }
        Assert.Equal(players, Enumerable.Range(163, players).Select(b.GetCount).Distinct().Count());
        Assert.Equal(4 + variant, Enumerable.Range(200, b.GetCount(174)).Count(i => b.GetCount(i) == 53));
        Assert.Equal(48, Enumerable.Range(260,48).Select(b.GetCount).Distinct().Count());
    }

    [Fact]
    public void RoadsFlightsAndStations()
    {
        var b = Blank();
        b.SetCount(163, 2);
        Hold(b, Player.X, 18, 7);
        Play(b, -1, Town(18));
        Play(b, 403, 18);
        Assert.Equal(Player.None, b[126]);
        Play(b, 402, 19);
        Play(b, 400, 7);
        Assert.Equal(Player.None, b[115]);
        Assert.Equal(8, b.GetCount(Town(7)));
        Assert.Empty(rules.GetValidDestinations(b, -1, Player.X));
        Play(b, 406);
        Play(b, 406);
        Play(b, 407);
        Play(b, 407);
        Assert.Equal(Player.O, R.ToAct(b));
        Assert.Equal(4, b.GetCount(168));

        b = Blank();
        Hold(b, Player.X, 19);
        Play(b, 401, 19);
        Assert.Equal(47, rules.GetValidDestinations(b, -1, Player.X).Count);
        Play(b, -1, Town(47));
        Assert.Equal(Player.None, b[127]);
        Play(b, 403, 47); // works lead needs no card
        Assert.Equal(12, b.GetCount(Town(47)));
    }

    [Fact]
    public void SharingAndDiscardInterrupt()
    {
        var b = Blank();
        Hold(b, Player.X, 19, 17);
        Hold(b, Player.O, 0, 1, 2, 3, 4, 5, 6);
        Assert.DoesNotContain(17, rules.GetValidDestinations(b, 422, Player.X));
        Play(b, 422, 19);
        Assert.Equal(Player.O, R.ToAct(b));
        Assert.Empty(rules.GetValidDestinations(b, -1, Player.O));
        Play(b, 408, 2);
        Assert.Equal(Player.X, R.ToAct(b));
        Play(b, 432, 19);
        b.SetCount(163, 0);
        Play(b, 432, 5);
        Assert.Equal(Player.X, b[113]);
        Assert.Equal(1, b.GetCount(168));
    }

    [Fact]
    public void RolesPlansAndLastEmber()
    {
        var b = Blank();
        Assert.DoesNotContain(Town(17), rules.GetValidDestinations(b, -1, Player.X));
        b.SetCount(163, 4);
        Assert.Contains(Town(17), rules.GetValidDestinations(b, -1, Player.X));
        SetHeat(b, 19, 3);
        Play(b, 404, 19);
        Assert.Equal(2, Heat(b, 19));
        b.SetCount(163, 2);
        Play(b, 404, 19);
        Assert.Equal(0, Heat(b, 19));
        b.SetCount(163, 1);
        Hold(b, Player.X, 0, 1, 2, 3);
        SetHeat(b, 19, 3);
        Play(b, 515);
        Play(b, 404, 19);
        Threat(b, 0);
        Assert.Equal(0, Heat(b, 0));
        Assert.Equal(0, Heat(b, 19));
        b = Blank();
        Hold(b, Player.X, 0, 1, 2, 3, 8, 9);
        b.SetCount(173, 14);
        Play(b, 531);
        Assert.Equal(Player.X, b[117]);
        Assert.Equal(GameResult.SharedWin, rules.CheckResult(b));
    }

    [Fact]
    public void EscalationRecyclesOnlyUsedThreats()
    {
        var b = Blank();
        int bottom = b.GetCount(260);
        int[] discards = [bottom, .. Enumerable.Range(299,9).Select(b.GetCount)];
        b.SetCount(199 + b.GetCount(174), 53);
        b.SetCount(171, 2);
        Play(b, 405);
        Play(b, 406);
        Assert.Equal(3, Heat(b, bottom));
        Assert.Equal(3, b.GetCount(171));
        Assert.Equal(48, b.GetCount(175));
        Assert.Equal(discards.Order(), Enumerable.Range(298,10).Select(b.GetCount).Order());
    }

    [Fact]
    public void ChainsAndThreeLosses()
    {
        var b = Blank();
        SetHeat(b, 0, 3);
        SetHeat(b, 1, 3);
        Threat(b, 0);
        Assert.Equal(2, b.GetCount(172));
        Assert.Equal(1, Heat(b, 8));
        Assert.Equal(1, Heat(b, 9));
        b.SetCount(172, 7);
        Threat(b, 0);
        Assert.Equal(GameResult.SharedLoss, rules.CheckResult(b));
        Assert.Equal(1, b.GetCount(176));
        b = Blank();
        foreach (int i in new[] { 0, 1, 2, 3, 8, 9, 10, 11 }) SetHeat(b, i, 3);
        Threat(b, 16);
        Assert.Equal(GameResult.SharedLoss, rules.CheckResult(b));
        Assert.Equal(2, b.GetCount(176));
        b = Blank();
        b.SetCount(174, 0);
        Play(b, 405);
        Play(b, 406);
        Assert.Equal(GameResult.SharedLoss, rules.CheckResult(b));
        Assert.Equal(3, b.GetCount(176));
    }

    [Theory]
    [InlineData(48, 0, 3)]
    [InlineData(49, 2, 2)]
    [InlineData(50, 3, 3)]
    [InlineData(51, 3, 3)]
    [InlineData(52, 2, 2)]
    public void EventsBetweenMoves(int card, int first, int second)
    {
        var b = Blank();
        SetHeat(b, 0, 3);
        SetHeat(b, 1, 3);
        Hold(b, Player.O, card);
        b.SetCount(Town(19), 24);
        Play(b, 409, card is 50 or 52 ? card : 1000 + (card - 48) * 48 + (card == 51 ? 19 : 0));
        Assert.Equal(first, Heat(b, 0));
        Assert.Equal(second, Heat(b, 1));
        Assert.Equal(card == 50 ? 6 : 4, b.GetCount(168));
        Assert.Equal(card == 51 ? 28 : 24, b.GetCount(Town(19)));
        Assert.Equal(Player.None, b[108 + card]);
    }

    [Fact]
    public async Task SecretCellsStayOffScreenAndOutOfDecisions()
    {
        var e = Engine();
        await e.StartGame(GameType.Firebreak, GameMode.PvP, Difficulty.Hard, new(R.Size, R.Size));
        await e.HumanMove(100007, 323);
        var b = e.Board;
        var other = b.Clone();
        var scene = BoardSceneState.Build(e, new() { Spotlight = [100007] }, [100007], null);
        Assert.Empty(scene.LastMove);
        Assert.Empty(scene.Clickable);
        Assert.Empty(scene.Spotlight);
        Assert.DoesNotContain("100007", scene.ToJson());
        Assert.Equal(b.GetCount(Town(19)), scene.Counts[Town(19)]);
        for (int i = 200; i <= 308; i++)
        {
            Assert.Equal(0, scene.Counts[i]);
            other.SetCount(i, 17);
            string Label(int count) => CellDescription.Describe(GameType.Firebreak, i, R.Size, Player.None, PieceType.None, count);
            Assert.Equal(Label(0), Label(17));
        }
        Assert.Equal(scene.ToJson(), BoardSceneState.Build(e, new(), [], null, other, Player.X, movesPlayed: 1).ToJson());
        Assert.Equal(rules.DescribePhase(b, Player.X), rules.DescribePhase(other, Player.X));
        foreach (var level in Enum.GetValues<Difficulty>())
            Assert.Equal(new R(new Random(3)).ChooseAiMove(b, Player.X, level), new R(new Random(3)).ChooseAiMove(other, Player.X, level));
    }

    private GameEngine Engine() => new(new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]),
        [new TicTacToeRules(), rules], NullLogger<GameEngine>.Instance);

    [Fact]
    public async Task UndoAndReplayRepeatBothPacks()
    {
        var e = Engine();
        var config = new BoardConfiguration(R.Size, R.Size) { Players = 4, Variant = 2 };
        await e.StartGame(GameType.Firebreak, GameMode.PvP, Difficulty.Hard, config);
        await e.HumanMove(100013, 323);
        for (int n = 0; n < 65 && e.Result == GameResult.InProgress; n++)
        {
            int m = rules.ChooseAiMove(e.Board, e.CurrentPlayer, Difficulty.Hard)!.Value;
            await e.HumanMove(m / 10000 - 1, m % 10000);
        }
        var history = e.MoveHistory.ToArray();
        Assert.True(history.Length > 20);
        var board = e.Board.Clone();
        var notation = e.MoveNotations.ToArray();
        await e.UndoMove();
        Assert.Equal(history.Length - 1, e.MoveHistory.Count);
        await e.HumanMove(history[^1] / 10000 - 1, history[^1] % 10000);
        Assert.Equal(notation, e.MoveNotations);
        await e.RestoreGame(GameType.Firebreak, GameMode.PvP, Difficulty.Hard, config, history);
        Assert.Equal(notation, e.MoveNotations);
        for (int i = 0; i < board.CellCount; i++)
        {
            Assert.Equal(board[i], e.Board[i]);
            Assert.Equal(board.GetCount(i), e.Board.GetCount(i));
        }
    }

    [Fact]
    public async Task OnlineEventsBelongToTheHolderAndVacanciesPauseTheGame()
    {
        var e = Engine();
        using var room = new OnlineRoom("CREW", Mock.Of<Microsoft.Extensions.DependencyInjection.IServiceScope>(), e, 3)
            { ComputerDelay = TimeSpan.Zero };
        await room.RestartAsync(GameType.Firebreak, new BoardConfiguration(R.Size, R.Size) { Players = 3 });
        room.SeatKey(Player.X, "a", "A", "a");
        room.SeatKey(Player.O, "b", "B", "b");
        Assert.True(room.FillWithComputers(Player.X));
        Assert.True(await room.MoveAsync(Player.X, 100007, 323));
        Hold(e.Board, Player.O, 48);
        Assert.False(await room.MoveAsync(Player.X, 409, 1000));
        Assert.True(await room.MoveAsync(Player.O, 409, 1000));
        Assert.Equal(Player.O, e.MoveMovers[^1]);
        Assert.Equal(Player.X, e.CurrentPlayer);
        room.UnseatKey("b");
        Assert.False(await room.MoveAsync(Player.X, 405, 0));
        Assert.Equal(GameResult.InProgress, e.Result);
        room.SeatKey(Player.O, "c", "C", "c");
        for (int i = 0; i < 2; i++)
        {
            var player = e.CurrentPlayer;
            Assert.True(await room.MoveAsync(player, 405, 0));
            while (e.CurrentPlayer == player && e.Result == GameResult.InProgress)
            {
                var action = rules.GetActions(e.Board, player).First(a => a.From is 406 or 407 or 408);
                Assert.True(await room.MoveAsync(player, action.From, action.To));
            }
        }
        await room.WaitForComputersAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(Player.X, e.CurrentPlayer);
    }

    [Fact]
    public async Task TimeoutIsASharedLossEvenAfterRestore()
    {
        var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();
        var e = new GameEngine(Mock.Of<IAiPlayer>(), [new TicTacToeRules(), rules], NullLogger<GameEngine>.Instance, time);
        var config = new BoardConfiguration(R.Size, R.Size) { Clock = new(1, 0) };
        await e.StartGame(GameType.Firebreak, GameMode.Online, Difficulty.Medium, config);
        await e.HumanMove(100007, 323);
        await e.HumanMove(405, 0);
        for (int i = 0; i < 2; i++) await e.HumanMove(406, 0);
        for (int i = 0; i < 2; i++) await e.HumanMove(407, 0);
        time.Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(GameResult.SharedLoss, e.Result);
        await e.RestoreGame(GameType.Firebreak, GameMode.Online, Difficulty.Medium, config, e.MoveHistory.ToArray());
        Assert.Equal(GameResult.SharedLoss, e.Result);
        Assert.Equal("Out of time", e.ResultReason);
    }

    [Fact]
    public async Task CrewRecordsCountResultsWithoutRivalRatingsOrHardOpponentCredit()
    {
        var browser = new BoardGames.Tests.Infrastructure.FakeBrowser();
        var progress = new BoardGames.App.Infrastructure.LocalStorageProgressService(browser.Storage);
        await progress.RecordGameAsync(GameType.Firebreak, BoardGames.App.Core.Progress.Outcome.Win, 84, Difficulty.Hard, GameMode.PvC);
        await progress.RecordGameAsync(GameType.Firebreak, BoardGames.App.Core.Progress.Outcome.Loss, 52, Difficulty.Hard, GameMode.Online);
        var record = (await progress.GetAsync()).RecordFor(GameType.Firebreak);
        Assert.Equal(1, record.Wins);
        Assert.Equal(1, record.Losses);
        Assert.Equal(0, record.Draws);
        Assert.Null(record.Rating);
        Assert.Equal(0, record.HardWins);
    }

    [Fact]
    public void SharedResultsHaveNoIndividualWinner()
    {
        Assert.True(GameResult.SharedWin.IsWin());
        foreach (var p in PlayerTurns.InPlay(4))
        {
            Assert.True(GameResult.SharedWin.WonBy(p));
            Assert.False(GameResult.SharedLoss.WonBy(p));
        }
        Assert.Equal(Player.None, GameResult.SharedWin.Winner());
        var game = GameCatalog.Get(GameType.Firebreak);
        Assert.False(RivalLadder.Plays(game));
        Assert.False(PlayOptions.NightGame(game, 2));
        Assert.DoesNotContain(GameType.Firebreak, NightCatalog.For(2));
        Assert.False(GameReviewer.Supports(game.Type));
    }
}
