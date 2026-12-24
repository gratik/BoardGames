using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using S = BoardGames.App.Core.Services.SwingsAndRoundaboutsRules;

namespace BoardGames.Tests.Core;

/// <summary>Swings and Roundabouts: the road and its forks, pay days, stops, choices, loans, cards, retirement and the computer.</summary>
public class SwingsAndRoundaboutsTests
{
    private static (S Rules, Board Board) NewGame(int players = 2)
    {
        var rules = new S(new Random(1));
        var board = new Board(new BoardConfiguration(S.Size, S.Size) { Players = players });
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static void Do(S rules, Board board, int from) => rules.ExecuteMove(board, from, S.TurnCell, S.ToAct(board));
    private static void Spin(S rules, Board board, int number, int seed = 0) => Do(rules, board, S.SpinFrom + (number - 1) * 1000 + seed);

    /// <summary>Puts a player on a space with the turn to spin (test set-up only).</summary>
    private static void Put(Board board, Player p, int space, int cash = 100, S.Phase phase = S.Phase.Spin)
    {
        int bit = 1 << ((int)p - 1), was = S.SpaceOf(board, p);
        board.SetCount(was, board.GetCount(was) & ~bit);
        board.MakeMove(space, Player.None, PieceType.Mark);
        board.SetCount(space, board.GetCount(space) | bit);
        board.SetCount(S.CellFor(p, S.Col.Car), space);
        board.SetCount(S.CellFor(p, S.Col.Cash), cash);
        board.MakeMove(S.TurnCell, p, PieceType.Mark);
        board.SetCount(S.TurnCell, (int)phase);
    }

    private static void Give(Board board, Player p, S.Col col, int value) => board.SetCount(S.CellFor(p, col), value);

    /// <summary>The seed that draws a card from a full pack.</summary>
    private static int Drawing(S.Effect effect) => S.Cards.ToList().FindIndex(c => c.Effect == effect);

    [Fact]
    public void EveryRoad_LeadsToRetirement_AndEverySpaceIsOnOne()
    {
        var seen = new System.Collections.Generic.HashSet<int>();
        foreach (int road in new[] { 0, 1 })
            for (int at = 0, k = 0; ; at = S.Next(at, road), k++)
            {
                seen.Add(at);
                Assert.True(k < S.Spaces);
                if (at == S.Finish) break;
            }
        Assert.Equal(S.Spaces, S.Track.Count);
        Assert.Equal(S.Spaces, seen.Count);
        Assert.Equal(S.Kind.Finish, S.Track[S.Finish].Kind);
        Assert.Equal(S.Kind.Graduation, S.Track[S.FirstJob - 1].Kind);
        Assert.Equal(S.Kind.Crossroads, S.Track[S.FamilyWay - 1].Kind);
        Assert.Equal(S.Kind.Midlife, S.Track[S.SensibleRoad - 1].Kind);
    }

    [Fact]
    public void TheBoardsPictures_MatchTheRules()
    {
        string js = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "../../../../../src/BoardGames.App/wwwroot/js/board3d/boards.js"));
        string road = js[js.IndexOf("export const ROAD", StringComparison.Ordinal)..js.IndexOf("const ROAD_FILLS", StringComparison.Ordinal)];
        var drawn = Regex.Matches(road, @"\['(\w+)', '([^']+)', (-?\d+)\]").Select(m => (m.Groups[1].Value, m.Groups[2].Value, int.Parse(m.Groups[3].Value)));
        Assert.Equal(S.Track.Select(s => (s.Kind.ToString().ToLowerInvariant(), s.Icon, s.Amount)), drawn);
    }

    [Fact]
    public void University_BorrowsAndTakesTheLongRoad_ThenAGraduateJob()
    {
        var (rules, board) = NewGame();
        Assert.Equal(S.Phase.Start, S.PhaseOf(board));
        Do(rules, board, S.UniFrom);
        Assert.Equal(S.StudentLoans, S.Loans(board, Player.X));
        Assert.Equal(Player.X, S.ToAct(board)); // and drives straight off
        Put(board, Player.X, 5);
        Spin(rules, board, 10);
        Assert.Equal(11, S.SpaceOf(board, Player.X)); // stopped by graduation
        Assert.Equal(S.Phase.Job, S.PhaseOf(board));
        var (first, second) = S.Offer(board);
        Assert.NotEqual(first, second);
        Assert.True(S.Jobs[first].Graduate && S.Jobs[second].Graduate);
        Do(rules, board, S.JobFrom + 1);
        Assert.Equal(S.Jobs[second], S.JobOf(board, Player.X));
        Assert.Equal((Player.X, S.Phase.Spin), (S.ToAct(board), S.PhaseOf(board))); // a stop: spin again
    }

    [Fact]
    public void Work_OffersTwoJobsNobodyHas()
    {
        var (rules, board) = NewGame(6);
        for (int seat = 1; seat < 6; seat++) Give(board, (Player)(seat + 1), S.Col.Job, seat); // the others hold jobs 0 to 4
        Do(rules, board, S.WorkFrom + 999);
        var (first, second) = S.Offer(board);
        Assert.All(new[] { first, second }, j => Assert.InRange(j, 5, 7));
        Do(rules, board, S.JobFrom);
        Spin(rules, board, 1);
        Assert.Equal(S.FirstJob, S.SpaceOf(board, Player.X));
    }

    [Fact]
    public void PassingAPayDay_PaysSalaryAndPartner_LessRentAndInterest()
    {
        var (rules, board) = NewGame();
        Put(board, Player.X, 40);
        Give(board, Player.X, S.Col.Job, 8); // plumber, 60
        Give(board, Player.X, S.Col.Raises, 1);
        Give(board, Player.X, S.Col.Heart, 1);
        Give(board, Player.X, S.Col.Home, 1);
        Give(board, Player.X, S.Col.Loans, 2);
        Assert.Equal(60 + 10 + 10 - 5 - 10, S.PayDay(board, Player.X));
        Spin(rules, board, 2); // past the pay day at 41 to the teapot
        Assert.Equal(100 + 65 + 20, S.Purse(board, Player.X));
        Assert.Equal((20, 65), (S.LastEvent(board, Player.X)!.Value.Change, S.LastEvent(board, Player.X)!.Value.Paid));
        Assert.Equal(Player.O, S.ToAct(board));
    }

    [Fact]
    public void ShortOfMoney_BorrowsInFifties_AndRepaysBeforeASpin()
    {
        var (rules, board) = NewGame();
        Put(board, Player.X, 36, cash: 10, S.Phase.Home);
        Do(rules, board, S.HomeFrom + 2); // the terraced house, 140
        Assert.Equal((20, 3), (S.Purse(board, Player.X), S.Loans(board, Player.X)));
        Assert.DoesNotContain(rules.GetActions(board, Player.X), a => a.From == S.RepayFrom);
        Put(board, Player.X, 37, cash: 60);
        int worth = S.Worth(board, Player.X);
        Do(rules, board, S.RepayFrom);
        Assert.Equal((10, 2, worth), (S.Purse(board, Player.X), S.Loans(board, Player.X), S.Worth(board, Player.X)));
        Assert.Equal(Player.X, S.ToAct(board));
    }

    [Fact]
    public void Love_SettlingDownCostsAndPays_FootlooseGoesFurther()
    {
        var (rules, board) = NewGame(3);
        Put(board, Player.O, 0, cash: 50);
        Put(board, Player.X, 28, cash: 200, S.Phase.Love);
        Do(rules, board, S.SettleFrom);
        Assert.Equal(200 - S.Wedding + 2 * S.Gift, S.Purse(board, Player.X));
        Assert.Equal(50 - S.Gift, S.Purse(board, Player.O));
        Assert.True(S.HasPartner(board, Player.X));

        Put(board, Player.O, 28, cash: 50, S.Phase.Love);
        Do(rules, board, S.FootlooseFrom);
        Spin(rules, board, 1);
        Assert.Equal(30, S.SpaceOf(board, Player.O)); // one further than spun
    }

    [Fact]
    public void Forks_FollowTheRoadChosen()
    {
        foreach (var (at, phase, choice, first) in new[] { (44, S.Phase.Crossroads, S.FamilyFrom, 45), (44, S.Phase.Crossroads, S.FastFrom, 56), (75, S.Phase.Midlife, S.SensibleFrom, 76), (75, S.Phase.Midlife, S.ScenicFrom, 84) })
        {
            var (rules, board) = NewGame();
            Put(board, Player.X, at, phase: phase);
            Do(rules, board, choice);
            Spin(rules, board, 1);
            Assert.Equal(first, S.SpaceOf(board, Player.X));
        }
    }

    [Fact]
    public void Insurance_PaysForRepairs_WhichGrowWithTheHome()
    {
        foreach (bool insured in new[] { true, false })
        {
            var (rules, board) = NewGame();
            Put(board, Player.X, 38);
            Give(board, Player.X, S.Col.Home, 4); // the country pile
            Give(board, Player.X, S.Col.Insured, insured ? 1 : 0);
            Spin(rules, board, 1, Drawing(S.Effect.Repairs));
            Assert.Equal(insured ? 100 : 100 - 4 * 15, S.Purse(board, Player.X));
            Assert.Equal(insured, S.LastEvent(board, Player.X)!.Value.Text.EndsWith("The insurance pays"));
        }
    }

    [Fact]
    public void Cards_ComeUpOnceEach_BeforeAnyAgain()
    {
        var (rules, board) = NewGame();
        var drawn = Enumerable.Range(0, S.Cards.Count).Select(k =>
        {
            Put(board, Player.X, 1);
            Give(board, Player.X, S.Col.Job, 0);
            Spin(rules, board, 1, k * 7);
            return board.GetCount(S.CellFor(Player.X, S.Col.Event));
        }).ToList();
        Assert.Equal(S.Cards.Count, drawn.Distinct().Count());
        Put(board, Player.X, 1);
        Spin(rules, board, 1); // and then the pack starts again
        Assert.Contains(board.GetCount(S.CellFor(Player.X, S.Col.Event)), drawn);
    }

    [Fact]
    public void Redundancy_MeansChoosingAnotherJob_AndTheTurnPasses()
    {
        var (rules, board) = NewGame();
        Put(board, Player.X, 25);
        Give(board, Player.X, S.Col.Job, 1);
        Give(board, Player.X, S.Col.Raises, 3);
        Spin(rules, board, 1, Drawing(S.Effect.Redundant));
        Assert.Equal(S.Phase.Job, S.PhaseOf(board));
        Assert.DoesNotContain(rules.GetActions(board, Player.X), a => a.From == S.KeepFrom);
        Do(rules, board, S.JobFrom);
        Assert.NotEqual(S.Jobs[0], S.JobOf(board, Player.X));
        Assert.Equal(S.JobOf(board, Player.X)!.Value.Salary, S.Salary(board, Player.X)); // the rises went with the job
        Assert.Equal(Player.O, S.ToAct(board));
    }

    [Fact]
    public void AShare_PaysWheneverAnyoneSpinsItsNumber()
    {
        var (rules, board) = NewGame();
        Put(board, Player.X, 23);
        Spin(rules, board, 1, seed: 6); // the man in the pub offers number 7
        Assert.Equal(S.Phase.Share, S.PhaseOf(board));
        Do(rules, board, S.ShareFrom);
        Assert.Equal((7, 60), (S.ShareOf(board, Player.X), S.Purse(board, Player.X)));
        Put(board, Player.O, 30);
        Spin(rules, board, 7);
        Assert.Equal(60 + S.ShareWin, S.Purse(board, Player.X));
    }

    [Fact]
    public void Retirement_PaysTheFirstHome_OffersAFlutter_AndTheBestOffWins()
    {
        var (rules, board) = NewGame();
        Put(board, Player.X, 96, cash: 90);
        Give(board, Player.X, S.Col.Children, 2);
        Spin(rules, board, 10);
        Assert.Equal((1, 90 + 60), (S.Place(board, Player.X), S.Purse(board, Player.X)));
        Assert.Equal(S.Phase.Retire, S.PhaseOf(board));
        Do(rules, board, S.FlutterFrom + 6);
        Assert.Equal(250, S.Purse(board, Player.X));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));

        Put(board, Player.O, 96, cash: 90);
        Spin(rules, board, 3); // last home: no bonus, and too poor for a flutter
        Assert.Equal(90, S.Worth(board, Player.O));
        Assert.Equal(250 + 80, S.Worth(board, Player.X));
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Empty(rules.GetAvailableMoves(board, Player.X));
        Assert.Equal("Ann £330,000, Bob £90,000", rules.DescribeResult(board, p => p == Player.X ? "Ann" : "Bob"));
    }

    [Fact]
    public void AFlutterLost_TakesTheMoney()
    {
        var (rules, board) = NewGame();
        Put(board, Player.X, 97, cash: 130, S.Phase.Retire);
        Give(board, Player.X, S.Col.Place, 1);
        Do(rules, board, S.FlutterFrom + 5);
        Assert.Equal(30, S.Purse(board, Player.X));
        Assert.Equal(Player.O, S.ToAct(board));
    }

    [Fact]
    public void MovesNotOpen_AreRefused()
    {
        var (rules, board) = NewGame();
        Assert.Empty(rules.GetValidDestinations(board, S.SpinFrom, Player.X)); // choose a road first
        Assert.Empty(rules.GetValidDestinations(board, S.UniFrom, Player.O));
        Assert.Equal([S.TurnCell], rules.GetValidDestinations(board, S.WorkFrom + 5, Player.X));
        Assert.Throws<ArgumentOutOfRangeException>(() => Do(rules, board, S.FlutterFrom + 6));
    }

    [Theory]
    [InlineData(2, Difficulty.Easy)]
    [InlineData(3, Difficulty.Medium)]
    [InlineData(6, Difficulty.Hard)]
    public void ComputerGames_Finish_WithEveryMoveOffered_AndDescribed(int players, Difficulty level)
    {
        for (int seed = 0; seed < 5; seed++)
        {
            var rules = new S(new Random(seed)) { Lives = 10 };
            var board = new Board(new BoardConfiguration(S.Size, S.Size) { Players = players });
            rules.InitializeBoard(board);
            int moves = 0;
            while (rules.CheckResult(board) == GameResult.InProgress)
            {
                var p = S.ToAct(board);
                Assert.NotEmpty(rules.GetActions(board, p));
                Assert.False(string.IsNullOrEmpty(rules.DescribePhase(board, p)));
                int move = rules.ChooseAiMove(board, p, level)!.Value, from = move / 10000 - 1, to = move % 10000;
                Assert.Contains(to, rules.GetValidDestinations(board, from, p));
                var before = board.Clone();
                rules.ExecuteMove(board, from, to, p);
                Assert.False(string.IsNullOrEmpty(rules.Describe(before, board, from, to, p)));
                foreach (var q in PlayerTurns.InPlay(players)) Assert.Contains(q, S.CarsOn(board, S.SpaceOf(board, q)));
                Assert.True(++moves < 1000);
            }
            Assert.Equal(PlayerTurns.InPlay(players).Max(p => S.Worth(board, p)), rules.CheckResult(board).Winner() is not Player.None and var w ? S.Worth(board, w) : PlayerTurns.InPlay(players).Max(p => S.Worth(board, p)));
        }
    }

    [Fact]
    public void Hard_BeatsMedium()
    {
        double score = 0;
        const int Games = 80;
        for (int g = 0; g < Games; g++)
        {
            var rules = new S(new Random(g)) { Lives = 40 };
            var board = new Board(new BoardConfiguration(S.Size, S.Size));
            rules.InitializeBoard(board);
            var hard = g % 2 == 0 ? Player.X : Player.O;
            while (rules.CheckResult(board) == GameResult.InProgress)
            {
                int move = rules.ChooseAiMove(board, S.ToAct(board), S.ToAct(board) == hard ? Difficulty.Hard : Difficulty.Medium)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, S.ToAct(board));
            }
            score += rules.CheckResult(board).Winner() == hard ? 1 : rules.CheckResult(board) == GameResult.Draw ? 0.5 : 0;
        }
        Assert.True(score / Games > 0.55, $"Hard scored {score} of {Games}");
    }
}
