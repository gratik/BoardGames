using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;

namespace BoardGames.Tests.Core;

/// <summary>Kharbga, the sand game of Tunisia and Libya.</summary>
public class KharbgaTests
{
    private static Board New(int variant = 0)
    {
        int size = KharbgaRules.SizeFor(variant);
        return new Board(new BoardConfiguration(size, size) { Variant = variant });
    }

    /// <summary>A position in the battle, x the attacker's stones.</summary>
    private static Board Battle(string picture, int opening = 2, int variant = 0)
    {
        var board = New(variant);
        var rows = picture.Split('/');
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < rows[r].Length; c++)
                if (rows[r][c] != '.') board.MakeMove(KharbgaRules.Cell(r, c, board.Size), rows[r][c] == 'x' ? Player.X : Player.O, PieceType.Pawn);
        board.SetCount(KharbgaRules.OpeningCell, opening);
        return board;
    }

    private static int At(int row, int col) => KharbgaRules.Cell(row, col);

    [Fact]
    public async Task OldFiveRowHistoryStillEndsWithTheDefenderShutIn()
    {
        int[] history = [6, 7, 21, 22, 8, 9, 24, 25, 10, 12, 26, 27, 13, 14, 28, 30, 15, 16, 31, 32, 18, 19, 33, 34, 150020];
        var engine = new GameEngine(Mock.Of<IAiPlayer>(), [new TicTacToeRules(), new KharbgaRules()],
            Mock.Of<Microsoft.Extensions.Logging.ILogger<GameEngine>>());
        await engine.RestoreGame(GameType.Kharbga, GameMode.PvP, Difficulty.Medium, new BoardConfiguration(6, 6) { Variant = 1 }, history);
        Assert.Equal(history, engine.MoveHistory);
        Assert.Equal(GameResult.OWins, engine.Result);
    }

    private static void Raise(KharbgaRules rules, Board board, Player side)
    {
        var action = Assert.Single(rules.GetActions(board, side));
        rules.ExecuteMove(board, action.From, action.To, side);
        Assert.Empty(rules.GetActions(board, side));
        Assert.Equal(side, board[KharbgaRules.AgainCell]);
    }

    [Fact]
    public void ExchangeRemovesThreeOnTheLastConfirmationEvenAtTheQuietLimit()
    {
        var rules = new KharbgaRules();
        var board = Battle("x.x.x../......./......./......./......./......./o.o.o..");
        board.SetCount(0, 55);
        Assert.Empty(rules.GetActions(board, Player.X));
        Raise(rules, board, Player.O);
        rules.ExecuteMove(board, At(6, 0), At(5, 0), Player.O);
        Raise(rules, board, Player.X);
        rules.ExecuteMove(board, At(0, 0), At(1, 0), Player.X);
        rules.ExecuteMove(board, At(5, 0), At(6, 0), Player.O);
        Raise(rules, board, Player.X);
        rules.ExecuteMove(board, At(0, 2), At(1, 2), Player.X);
        Assert.Equal(3, board.GetCount(At(1, 2)));
        rules.ExecuteMove(board, At(6, 0), At(5, 0), Player.O);
        Assert.Equal(0, board.GetCount(0));
        Assert.Equal(1, KharbgaRules.Total(board, Player.X));
        Assert.Equal(2, KharbgaRules.Total(board, Player.O));
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));
    }

    [Fact]
    public void OfferingTheSamePebbleTwiceRefuses()
    {
        var rules = new KharbgaRules();
        var board = Battle("x.x.x../......./......./......./......./......./o.o.o..");
        Raise(rules, board, Player.O);
        rules.ExecuteMove(board, At(6, 0), At(5, 0), Player.O);
        Raise(rules, board, Player.X);
        rules.ExecuteMove(board, At(0, 0), At(1, 0), Player.X);
        rules.ExecuteMove(board, At(5, 0), At(6, 0), Player.O);
        Raise(rules, board, Player.X);
        rules.ExecuteMove(board, At(1, 0), At(0, 0), Player.X);
        Assert.Equal(0, board.GetCount(At(6, 0)));
        Assert.Equal(0, board.GetCount(At(0, 0)));
        Assert.Single(rules.GetActions(board, Player.O));
    }

    [Fact]
    public void ABlockedAttackerCannotLeaveAnOfferPending()
    {
        var rules = new KharbgaRules();
        var board = Battle("xx.o.../xo...../o......");
        Raise(rules, board, Player.O);
        rules.ExecuteMove(board, At(0, 3), At(0, 2), Player.O);
        Assert.Empty(rules.GetAvailableMoves(board, Player.X));
        Assert.Equal(0, board.GetCount(At(0, 2)));
        Assert.Single(rules.GetActions(board, Player.O));
    }

    [Fact]
    public void ChangingShellRestartsAndMovingWithoutAcceptanceRefuses()
    {
        var rules = new KharbgaRules(new Random(7));
        var board = Battle("x.x.x../......./......./......./......./......./o.o.o..");
        Raise(rules, board, Player.O);
        rules.ExecuteMove(board, At(6, 0), At(5, 0), Player.O);
        Assert.NotEqual(KharbgaRules.ExchangeFrom, rules.ChooseAiMove(board, Player.X, Difficulty.Medium)!.Value / 10000 - 1);
        Raise(rules, board, Player.X);
        rules.ExecuteMove(board, At(0, 0), At(1, 0), Player.X);
        rules.ExecuteMove(board, At(6, 2), At(5, 2), Player.O);
        Assert.Equal(0, board.GetCount(At(1, 0)));
        Assert.Equal(1, board.GetCount(At(5, 2)));
        rules.ExecuteMove(board, At(1, 0), At(0, 0), Player.X);
        Assert.Equal(0, board.GetCount(At(5, 2)));
    }

    [Fact]
    public void ComputersAskForAnAdvantageAndAcceptAWinningTrade()
    {
        var rules = new KharbgaRules(new Random(17));
        var board = Battle("x.x.x.x/......./......./......./......./......./o.o.o..");
        int Pick(Player p) => rules.ChooseAiMove(board, p, Difficulty.Medium)!.Value / 10000 - 1;
        Assert.NotEqual(KharbgaRules.ExchangeFrom, Pick(Player.O)); // it doesn't pester
        board.SetCount(0, 8);
        Assert.Equal(KharbgaRules.ExchangeFrom, Pick(Player.O));
        board.UndoMove(At(6, 4));
        Raise(rules, board, Player.O);
        rules.ExecuteMove(board, At(6, 0), At(5, 0), Player.O);
        Assert.Equal(KharbgaRules.ExchangeFrom, Pick(Player.X));
    }

    [Fact]
    public void CaptureCancelsAndTheChainTakesPriority()
    {
        var rules = new KharbgaRules();
        var board = Battle("..o..../x..x.../..ox.../......./......./......./x..o..o");
        Raise(rules, board, Player.O);
        rules.ExecuteMove(board, At(0, 2), At(1, 2), Player.O);
        Raise(rules, board, Player.X);
        rules.ExecuteMove(board, At(1, 0), At(1, 1), Player.X);
        Assert.Empty(rules.GetActions(board, Player.X));
        Assert.Equal(0, board.GetCount(At(1, 1)));
        Assert.Equal([At(1, 1)], rules.GetAvailableMoves(board, Player.X));
    }

    [Fact]
    public void TwoStonesEachAreFilledIn_AllButTheMiddle_ThenTheAttackerOpens()
    {
        var rules = new KharbgaRules();
        var board = New();
        rules.InitializeBoard(board);
        Assert.DoesNotContain(At(3, 3), rules.GetValidDestinations(board, -1, Player.X));
        Assert.Equal(48, rules.GetValidDestinations(board, -1, Player.X).Count);

        for (int n = 0; n < 48; n++)
        {
            var side = n / 2 % 2 == 0 ? Player.X : Player.O;
            if (n % 2 == 1) Assert.Empty(rules.GetAvailableMoves(board, side == Player.X ? Player.O : Player.X));
            // The attacker's stones go in from the middle's left, so it has one to open with.
            int cell = side == Player.X && board[At(3, 2)] == Player.None ? At(3, 2) : rules.GetValidDestinations(board, -1, side)[0];
            rules.ExecuteMove(board, -1, cell, side);
        }

        Assert.Equal(24, KharbgaRules.Total(board, Player.X));
        Assert.Equal(24, KharbgaRules.Total(board, Player.O));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
        Assert.All(rules.GetAvailableMoves(board, Player.X), from => Assert.Equal([At(3, 3)], rules.GetValidDestinations(board, from, Player.X)));
    }

    [Fact]
    public void AStoneTakesThreeAtOnce_ButNotDiagonally()
    {
        var rules = new KharbgaRules();
        var board = Battle("......./...x.../..oo.../.xo.ox./...x.../......./.....oo");
        // Into the middle: it takes above, left and right. The one at (2,2) stands diagonally.
        rules.ExecuteMove(board, At(4, 3), At(3, 3), Player.X);
        Assert.Equal(3, KharbgaRules.Total(board, Player.O));
        Assert.Equal(Player.O, board[At(2, 2)]);
    }

    [Fact]
    public void AStoneThatStepsInBetweenTwoEnemiesIsSafe()
    {
        var rules = new KharbgaRules();
        var board = Battle("......./...x.../..o.o../......./......./......./x.....o");
        rules.ExecuteMove(board, At(1, 3), At(2, 3), Player.X);
        rules.ExecuteMove(board, At(6, 6), At(5, 6), Player.O);
        Assert.Equal(Player.X, board[At(2, 3)]);
    }

    [Fact]
    public void TheStoneThatTookMustGoOn()
    {
        var rules = new KharbgaRules();
        // (1,0) steps to (1,1) taking (1,2), then on to (2,1) taking (2,2).
        var board = Battle("......./x.ox.../..ox.../......./......./......./x..o..o");
        rules.ExecuteMove(board, At(1, 0), At(1, 1), Player.X);
        Assert.Equal(Player.None, board[At(1, 2)]);
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
        Assert.Equal([At(1, 1)], rules.GetAvailableMoves(board, Player.X));
        Assert.Equal([At(2, 1)], rules.GetValidDestinations(board, At(1, 1), Player.X));
        rules.ExecuteMove(board, At(1, 1), At(2, 1), Player.X);
        Assert.Equal(2, KharbgaRules.Total(board, Player.O));
        Assert.NotEmpty(rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void AShutInSideWaits_ButWinsIfTheAttackersFirstTurnShutsItIn()
    {
        var rules = new KharbgaRules();
        const string shut = "oox..../ox...../x....../......./......./......./.......";
        Assert.Empty(rules.GetAvailableMoves(Battle(shut), Player.O));
        Assert.NotEmpty(rules.GetAvailableMoves(Battle(shut), Player.X));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(Battle(shut), Player.X));
        Assert.Equal(GameResult.OWins, rules.CheckResult(Battle(shut, opening: 1), Player.O));
    }

    [Fact]
    public void OneStoneLoses_AndAfterALongQuietTheMoreStonesWin()
    {
        var rules = new KharbgaRules();
        Assert.Equal(GameResult.XWins, rules.CheckResult(Battle("x.x..../......./......./......./......./......./......o"), Player.O));
        foreach (var (picture, result) in new[] { ("xxx....", GameResult.XWins), ("xx.....", GameResult.Draw) })
        {
            var board = Battle(picture + "/......./......./......./......./......./.....oo");
            board.SetCount(KharbgaRules.QuietCell, KharbgaRules.QuietLimit - 1);
            Assert.Equal(GameResult.InProgress, rules.CheckResult(board, Player.X));
            rules.ExecuteMove(board, At(0, 1), At(1, 1), Player.X);
            Assert.Equal(result, rules.CheckResult(board, Player.O));
        }
    }

    /// <summary>Plays a game out, and says who won and how long its slowest move took.</summary>
    private static (GameResult Result, TimeSpan Slowest) Play(int variant, Difficulty x, Difficulty o, int seed)
    {
        var rules = new KharbgaRules(new Random(seed));
        var board = New(variant);
        rules.InitializeBoard(board);
        var toMove = Player.X;
        var slowest = TimeSpan.Zero;
        for (int n = 0; n < 3000; n++)
        {
            var result = rules.CheckResult(board, toMove);
            if (result != GameResult.InProgress) return (result, slowest);
            if (rules.GetAvailableMoves(board, toMove).Count > 0)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                int move = rules.ChooseAiMove(board, toMove, toMove == Player.X ? x : o)!.Value;
                if (clock.Elapsed > slowest) slowest = clock.Elapsed;
                int from = move / 10000 - 1, to = move % 10000;
                rules.ExecuteMove(board, from, to, toMove);
                if (rules.GetAvailableMoves(board, toMove).Count > 0 && board[KharbgaRules.AgainCell] == toMove) continue;
            }
            toMove = toMove == Player.X ? Player.O : Player.X;
        }
        return (GameResult.InProgress, slowest);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void EveryLevelFinishes(int variant)
    {
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
            Assert.NotEqual(GameResult.InProgress, Play(variant, level, level, 81).Result);
    }

    private static double Share(int games, int variant, Difficulty strong, Difficulty weak)
    {
        double points = 0;
        for (int g = 0; g < games; g++)
        {
            bool attacks = g % 2 == 0;
            var result = Play(variant, attacks ? strong : weak, attacks ? weak : strong, 100 + g).Result;
            Assert.NotEqual(GameResult.InProgress, result);
            points += result == GameResult.Draw ? 0.5 : result == GameResult.XWins == attacks ? 1 : 0;
        }
        return points / games;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void MediumBeatsEasy(int variant)
    {
        double share = Share(20, variant, Difficulty.Medium, Difficulty.Easy);
        Assert.True(share >= 0.75, $"Medium took {share:P0}");
    }

    [Fact]
    public void HardBeatsMedium_AndAnswersInTime()
    {
        double share = Share(4, 1, Difficulty.Hard, Difficulty.Medium); // 22 of 24 over both boards when measured
        Assert.True(share >= 0.5, $"Hard took {share:P0}");
        Timing.Within(TimeSpan.FromSeconds(2), () => Play(1, Difficulty.Hard, Difficulty.Easy, 7).Slowest);
    }
}
