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
}
