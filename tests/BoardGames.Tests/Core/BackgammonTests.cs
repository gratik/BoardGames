using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

public class BackgammonTests
{
    private static readonly BoardConfiguration Config = new(BackgammonRules.BoardDimension, BackgammonRules.BoardDimension);
    private static int Roll(int d1, int d2) => BackgammonRules.RollFrom + d1 * 10 + d2;

    private static (BackgammonRules Rules, Board Board) NewGame()
    {
        var rules = new BackgammonRules(new Random(1));
        var board = new Board(Config);
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>An empty board where each side has only the given checkers; X is about to roll.</summary>
    private static Board Custom(params (int Cell, Player Who, int N)[] stacks)
    {
        var board = new Board(Config);
        foreach (var (cell, who, n) in stacks) { board.MakeMove(cell, who, PieceType.Pawn); board.SetCount(cell, n); }
        board.MakeMove(BackgammonRules.RollerCell, Player.X, PieceType.Hit);
        return board;
    }

    private static int Count(Board b, int cell) => b.GetCount(cell);

    [Fact]
    public void Start_HasFifteenCheckersEach_AndXRollsFirst()
    {
        var (rules, board) = NewGame();
        int x = Enumerable.Range(0, 24).Where(i => board[i] == Player.X).Sum(i => board.GetCount(i));
        int o = Enumerable.Range(0, 24).Where(i => board[i] == Player.O).Sum(i => board.GetCount(i));
        Assert.Equal(15, x);
        Assert.Equal(15, o);
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void Rolling_GivesDice_AndEachCheckerMoveUsesOne()
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, Roll(3, 1), BackgammonRules.DiceCell, Player.X);
        Assert.Equal([1, 3], BackgammonRules.DiceInHand(board).Dice.Order());
        Assert.Empty(rules.GetAvailableMoves(board, Player.O)); // X keeps the turn

        rules.ExecuteMove(board, 7, 4, Player.X);   // 8 → 5 with the 3
        rules.ExecuteMove(board, 5, 4, Player.X);   // 6 → 5 with the 1: the classic "make the 5-point"
        Assert.Equal(2, Count(board, 4));
        Assert.Empty(BackgammonRules.DiceInHand(board).Dice);
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.O)); // now O rolls
    }

    [Fact]
    public void Doubles_GiveFourMoves()
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, Roll(6, 6), BackgammonRules.DiceCell, Player.X);
        Assert.Equal(4, BackgammonRules.DiceInHand(board).Dice.Count);
    }

    [Fact]
    public void HittingABlot_SendsItToTheBar_AndItMustEnterFirst()
    {
        var rules = new BackgammonRules();
        var board = Custom((10, Player.X, 2), (7, Player.O, 1), (20, Player.O, 2));
        rules.ExecuteMove(board, Roll(3, 5), BackgammonRules.DiceCell, Player.X);
        rules.ExecuteMove(board, 10, 7, Player.X);  // hit the blot on point 8
        Assert.Equal(Player.X, board[7]);
        Assert.Equal(1, Count(board, BackgammonRules.OBar));

        // Finish X's turn, then O must enter from the bar before anything else.
        rules.ExecuteMove(board, 10, 5, Player.X);
        rules.ExecuteMove(board, Roll(2, 4), BackgammonRules.DiceCell, Player.O);
        Assert.Equal([BackgammonRules.OBar], rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void BlockedPoints_CannotBeLandedOn()
    {
        var rules = new BackgammonRules();
        var board = Custom((10, Player.X, 1), (7, Player.O, 2), (9, Player.O, 2), (20, Player.O, 2));
        rules.ExecuteMove(board, Roll(3, 1), BackgammonRules.DiceCell, Player.X);
        var dests = rules.GetValidDestinations(board, 10, Player.X);
        Assert.DoesNotContain(7, dests);  // 3 lands on a made point
        Assert.DoesNotContain(9, dests);  // 1 lands on a made point
    }

    [Fact]
    public void BearingOff_NeedsEveryCheckerHome_AndAHighDieTakesTheFurthest()
    {
        var rules = new BackgammonRules();
        var board = Custom((2, Player.X, 1), (1, Player.X, 1), (20, Player.O, 2));
        rules.ExecuteMove(board, Roll(6, 5), BackgammonRules.DiceCell, Player.X);
        Assert.Contains(BackgammonRules.XOff, rules.GetValidDestinations(board, 2, Player.X)); // 6 bears off the 3-point checker
        Assert.DoesNotContain(BackgammonRules.XOff, rules.GetValidDestinations(board, 1, Player.X)); // not furthest

        var notHome = Custom((2, Player.X, 1), (12, Player.X, 1), (20, Player.O, 2));
        rules.ExecuteMove(notHome, Roll(6, 5), BackgammonRules.DiceCell, Player.X);
        Assert.DoesNotContain(BackgammonRules.XOff, rules.GetValidDestinations(notHome, 2, Player.X));
    }

    [Fact]
    public void IfOnlyOneDieCanBeUsed_ItMustBeTheLarger()
    {
        var rules = new BackgammonRules();
        // X's lone checker on point 10: the 2 lands on point 8 (blocked) and the 6 on point 4 (open).
        // After a 6 the 2 is still blocked (point 2 made), so only one die can be used: the larger.
        var board = Custom((9, Player.X, 1), (7, Player.O, 2), (1, Player.O, 2), (5, Player.O, 2));
        rules.ExecuteMove(board, Roll(2, 6), BackgammonRules.DiceCell, Player.X);
        Assert.Equal([3], rules.GetValidDestinations(board, 9, Player.X));
    }

    [Fact]
    public void NoLegalMove_PassesTheTurn()
    {
        var rules = new BackgammonRules();
        // X on the bar facing a closed O home board (points 19–24 all made).
        var board = Custom((BackgammonRules.XBar, Player.X, 1), (18, Player.O, 2), (19, Player.O, 2), (20, Player.O, 2),
            (21, Player.O, 2), (22, Player.O, 2), (23, Player.O, 2), (5, Player.X, 14));
        rules.ExecuteMove(board, Roll(4, 2), BackgammonRules.DiceCell, Player.X);
        Assert.Empty(BackgammonRules.DiceInHand(board).Dice);
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public async Task Engine_ComputerVsComputer_BearsOffToAWin()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new BackgammonRules(new Random(7))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.Backgammon, GameMode.CvC, Difficulty.Hard, Config);

        for (int i = 0; i < 2000 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();

        Assert.NotEqual(GameResult.InProgress, engine.Result);
        var winnerOff = engine.Result == GameResult.XWins ? BackgammonRules.XOff : BackgammonRules.OOff;
        Assert.Equal(15, engine.Board.GetCount(winnerOff));

        // Replaying the recorded history (rolls included) reproduces the same final position.
        var history = engine.MoveHistory.ToList();
        await engine.RestoreGame(GameType.Backgammon, GameMode.CvC, Difficulty.Hard, Config, history);
        Assert.Equal(15, engine.Board.GetCount(winnerOff));
    }

    [Fact]
    public void HardComputer_BeatsRandomPlay()
    {
        int hardWins = 0;
        for (int game = 0; game < 6; game++)
        {
            var rules = new BackgammonRules(new Random(game));
            var board = new Board(Config);
            rules.InitializeBoard(board);
            var hard = game % 2 == 0 ? Player.X : Player.O;
            for (int i = 0; i < 3000 && rules.CheckResult(board) == GameResult.InProgress; i++)
            {
                var toMove = new[] { Player.X, Player.O }.First(p => rules.GetAvailableMoves(board, p).Count > 0);
                var d = toMove == hard ? Difficulty.Hard : Difficulty.Easy;
                int m = rules.ChooseAiMove(board, toMove, d)!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, toMove);
            }
            if (rules.CheckResult(board) == (hard == Player.X ? GameResult.XWins : GameResult.OWins)) hardWins++;
        }
        Assert.True(hardWins >= 5, $"Hard won {hardWins} of 6");
    }

    // ── Matches and the doubling cube ───────────────────────────────

    private static Board MatchBoard(int variant, params (int Cell, Player Who, int N)[] stacks)
    {
        var board = new Board(Config with { Variant = variant });
        new BackgammonRules().InitializeBoard(board);
        if (stacks.Length == 0) return board;
        for (int i = 0; i < 28; i++) board.UndoMove(i);
        foreach (var (cell, who, n) in stacks) { board.MakeMove(cell, who, PieceType.Pawn); board.SetCount(cell, n); }
        board.SetCount(BackgammonRules.StageCell, 0);
        board.MakeMove(BackgammonRules.RollerCell, Player.X, PieceType.Hit);
        return board;
    }

    private static void BearOffLast(BackgammonRules rules, Board board)
    {
        rules.ExecuteMove(board, Roll(2, 1), BackgammonRules.DiceCell, Player.X);
        rules.ExecuteMove(board, 0, BackgammonRules.XOff, Player.X);
    }

    [Fact]
    public void AMatch_OpensWithADieEach_AndTheHigherPlaysBoth()
    {
        var rules = new BackgammonRules(new Random(1));
        var board = MatchBoard(2);
        var open = Assert.Single(rules.GetActions(board, Player.X));
        Assert.Empty(rules.GetActions(board, Player.O));
        Assert.NotEmpty(rules.GetValidDestinations(board, open.From, Player.X));
        Assert.Empty(rules.GetValidDestinations(board, BackgammonRules.NextGameFrom + 44, Player.X)); // a tie is thrown again
        rules.ExecuteMove(board, BackgammonRules.NextGameFrom + 25, BackgammonRules.DiceCell, Player.X);
        Assert.Equal(Player.O, BackgammonRules.DiceInHand(board).Owner);
        Assert.Equal([2, 5], BackgammonRules.DiceInHand(board).Dice.Order());
    }

    [Fact]
    public void ADoubleTaken_DoublesTheGame_AndOnlyTheHolderMayDoubleNext()
    {
        var rules = new BackgammonRules(new Random(1));
        var board = MatchBoard(3, (5, Player.X, 15), (18, Player.O, 15));
        Assert.Equal(2, rules.GetActions(board, Player.X).Count); // roll, or double
        rules.ExecuteMove(board, BackgammonRules.DoubleFrom, BackgammonRules.CubeCell, Player.X);
        Assert.Empty(rules.GetAvailableMoves(board, Player.X));
        Assert.Equal([BackgammonRules.TakeFrom, BackgammonRules.DropFrom], rules.GetAvailableMoves(board, Player.O));
        rules.ExecuteMove(board, BackgammonRules.TakeFrom, BackgammonRules.CubeCell, Player.O);
        Assert.Equal((2, Player.O), (BackgammonRules.Cube(board), BackgammonRules.CubeHolder(board)));
        Assert.DoesNotContain(rules.GetActions(board, Player.X), a => a.From == BackgammonRules.DoubleFrom);
        board.MakeMove(BackgammonRules.RollerCell, Player.O, PieceType.Hit);
        Assert.Contains(rules.GetActions(board, Player.O), a => a.From == BackgammonRules.DoubleFrom);
    }

    [Fact]
    public void ADoubleDropped_LosesTheGameAtItsOldValue()
    {
        var rules = new BackgammonRules(new Random(1));
        var board = MatchBoard(2, (5, Player.X, 15), (18, Player.O, 15));
        rules.ExecuteMove(board, BackgammonRules.DoubleFrom, BackgammonRules.CubeCell, Player.X);
        rules.ExecuteMove(board, BackgammonRules.DropFrom, BackgammonRules.CubeCell, Player.O);
        Assert.Equal((1, 0), (BackgammonRules.Points(board, Player.X), BackgammonRules.Points(board, Player.O)));
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.O)); // the loser throws for the next game
        rules.ExecuteMove(board, BackgammonRules.NextGameFrom + 61, BackgammonRules.DiceCell, Player.O);
        Assert.Equal(5, board.GetCount(5));
        Assert.Equal(Player.X, BackgammonRules.DiceInHand(board).Owner);
    }

    [Theory]
    [InlineData(BackgammonRules.OOff, 1)]  // a checker borne off: a plain game
    [InlineData(10, 2)]                    // none: a gammon
    [InlineData(3, 3)]                     // one still in X's home: a backgammon
    [InlineData(BackgammonRules.OBar, 3)]  // or on the bar
    public void Gammons_AndBackgammons_CountDoubleAndTriple(int lastChecker, int points)
    {
        var rules = new BackgammonRules(new Random(1));
        var board = MatchBoard(4, (0, Player.X, 1), (BackgammonRules.XOff, Player.X, 14), (18, Player.O, 14), (lastChecker, Player.O, 1));
        BearOffLast(rules, board);
        Assert.Equal(points, BackgammonRules.Points(board, Player.X));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
    }

    [Fact]
    public void TheFirstGameAPointFromTheMatch_HasNoCube_AndTheMatchEndsAtItsTarget()
    {
        var rules = new BackgammonRules(new Random(1));
        var board = MatchBoard(2, (0, Player.X, 1), (BackgammonRules.XOff, Player.X, 14), (18, Player.O, 15));
        BearOffLast(rules, board); // a gammon: 2 of 3 points
        void Next()
        {
            rules.ExecuteMove(board, BackgammonRules.NextGameFrom + 61, BackgammonRules.DiceCell, BackgammonRules.Roller(board));
            for (int i = 0; i < 29; i++) board.UndoMove(i);
            foreach (var (cell, who, n) in new[] { (0, Player.X, 1), (BackgammonRules.XOff, Player.X, 14), (18, Player.O, 13), (BackgammonRules.OOff, Player.O, 2) })
            { board.MakeMove(cell, who, PieceType.Pawn); board.SetCount(cell, n); }
            board.MakeMove(BackgammonRules.RollerCell, Player.O, PieceType.Hit);
        }
        Next();
        Assert.True(BackgammonRules.IsCrawford(board));
        Assert.Single(rules.GetActions(board, Player.O)); // roll only
        board.SetCount(BackgammonRules.StageCell, 10 + (int)BackgammonRules.MatchStage.Between);
        Next();
        Assert.False(BackgammonRules.IsCrawford(board));
        Assert.Contains(rules.GetActions(board, Player.O), a => a.From == BackgammonRules.DoubleFrom);
        board.MakeMove(BackgammonRules.RollerCell, Player.X, PieceType.Hit);
        Assert.DoesNotContain(rules.GetActions(board, Player.X), a => a.From == BackgammonRules.DoubleFrom); // one point is all X needs
        BearOffLast(rules, board);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Contains("wins the match, 3 to 0", rules.DescribeResult(board, p => p.ToString()));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public async Task TheComputer_PlaysAMatchThroughTheEngine(Difficulty level)
    {
        var rules = new BackgammonRules(new Random(5));
        var engine = new GameEngine(new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]), [rules, new TicTacToeRules()], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.Backgammon, GameMode.CvC, level, Config with { Variant = 2 });
        for (int i = 0; i < 6000 && engine.Result == GameResult.InProgress; i++) await engine.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, engine.Result);
        Assert.NotNull(rules.DescribeResult(engine.Board, p => p.ToString()));
    }

    // ── Tavli ───────────────────────────────────────────────────────

    [Fact]
    public void Tavli_PlaysPortesPlakotoAndFevgaInTurn_AndADoubleGameCountsTwo()
    {
        var rules = new BackgammonRules();
        // Portes won before O has borne off a checker: two points, and the winner starts Plakoto.
        var board = MatchBoard(BackgammonRules.TavliVariant, (0, Player.X, 1), (BackgammonRules.XOff, Player.X, 14), (18, Player.O, 15));
        BearOffLast(rules, board);
        Assert.Equal((2, 0), (BackgammonRules.Points(board, Player.X), BackgammonRules.Points(board, Player.O)));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        var next = Assert.Single(rules.GetActions(board, Player.X));
        Assert.Equal("Set out Plakoto", next.Label);
        rules.ExecuteMove(board, next.From, next.To, Player.X);
        Assert.True(BackgammonRules.IsPlakoto(board));
        Assert.NotEmpty(rules.GetAvailableMoves(board, Player.X));
        Assert.Equal((2, 0), (BackgammonRules.Points(board, Player.X), BackgammonRules.Points(board, Player.O)));
    }

    [Fact]
    public void Tavli_EndsWhenASideReachesTheTarget()
    {
        var rules = new BackgammonRules();
        var board = MatchBoard(BackgammonRules.TavliVariant, (0, Player.X, 1), (BackgammonRules.XOff, Player.X, 14), (18, Player.O, 15));
        board.SetCount(BackgammonRules.LastGameCell, 1000); // a point already
        BearOffLast(rules, board);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Contains("wins the match, 3 to 0", rules.DescribeResult(board, p => p.ToString()));
    }
}
