using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

/// <summary>Nard (Long Nardy): the Backgammon rules' variant 1.</summary>
public class NardTests
{
    private static readonly BoardConfiguration Config =
        new(BackgammonRules.BoardDimension, BackgammonRules.BoardDimension) { Variant = BackgammonRules.NardVariant };
    private static int Roll(int d1, int d2) => BackgammonRules.RollFrom + d1 * 10 + d2;
    private static readonly int XHead = BackgammonRules.HeadOf(Player.X), OHead = BackgammonRules.HeadOf(Player.O);

    /// <summary>X's cell for X's point number <paramref name="n"/>; O's for O's.</summary>
    private static int X(int n) => BackgammonRules.Index(true, Player.X, n);
    private static int O(int n) => BackgammonRules.Index(true, Player.O, n);

    private static (BackgammonRules Rules, Board Board) NewGame()
    {
        var rules = new BackgammonRules(new Random(1));
        var board = new Board(Config);
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>A Nard board with only the given checkers; X is about to roll.</summary>
    private static Board Custom(params (int Cell, Player Who, int N)[] stacks)
    {
        var board = new Board(Config);
        foreach (var (cell, who, n) in stacks) { board.MakeMove(cell, who, PieceType.Pawn); board.SetCount(cell, n); }
        board.MakeMove(BackgammonRules.RollerCell, Player.X, PieceType.Hit);
        return board;
    }

    [Fact]
    public void Start_EachSideHasOneStackOfFifteen_OnDiagonallyOppositePoints()
    {
        var (rules, board) = NewGame();
        Assert.Equal(23, XHead);  // X's point 24
        Assert.Equal(11, OHead);  // X's point 12: across the board
        Assert.Equal((Player.X, 15), (board[XHead], board.GetCount(XHead)));
        Assert.Equal((Player.O, 15), (board[OHead], board.GetCount(OHead)));
        Assert.Equal(2, Enumerable.Range(0, 24).Count(i => board[i] != Player.None));
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X));
    }

    [Fact]
    public void BothSides_TravelTheSameWayRound_WithHomesOppositeTheirHeads()
    {
        // O's points run on from X's: O's 24 is X's 12, and O's home (1–6) is X's 13–18.
        Assert.Equal(11, O(24));
        Assert.Equal(0, O(13));
        Assert.Equal(23, O(12));
        Assert.Equal([12, 13, 14, 15, 16, 17], Enumerable.Range(1, 6).Select(O));
        for (int n = 2; n <= 24; n++)
        {
            Assert.Equal((X(n) - 1 + 24) % 24, X(n - 1));
            Assert.Equal((O(n) - 1 + 24) % 24, O(n - 1)); // both step down the cells, wrapping from 0 to 23
        }
    }

    [Fact]
    public void OnlyOneChecker_LeavesTheHeadEachTurn()
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, Roll(5, 2), BackgammonRules.DiceCell, Player.X);
        rules.ExecuteMove(board, XHead, X(19), Player.X); // 24 → 19 with the 5
        // The 2 can't take a second checker off the head: only the one that left may go on.
        Assert.Equal([X(19)], rules.GetAvailableMoves(board, Player.X));
        rules.ExecuteMove(board, X(19), X(17), Player.X);
        Assert.Equal(14, board.GetCount(XHead));
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.O));
    }

    [Theory]
    [InlineData(6)]
    [InlineData(4)]
    [InlineData(3)]
    public void FirstRoll_OfSixesFoursOrThrees_TakesTwoFromTheHead(int die)
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, Roll(die, die), BackgammonRules.DiceCell, Player.X);
        rules.ExecuteMove(board, XHead, X(24 - die), Player.X);
        Assert.Contains(XHead, rules.GetAvailableMoves(board, Player.X));
        rules.ExecuteMove(board, XHead, X(24 - die), Player.X);
        Assert.Equal(13, board.GetCount(XHead));
        Assert.DoesNotContain(XHead, rules.GetAvailableMoves(board, Player.X));
    }

    [Fact]
    public void OtherDoubles_OnTheFirstRoll_StillTakeOnlyOne()
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, Roll(2, 2), BackgammonRules.DiceCell, Player.X);
        rules.ExecuteMove(board, XHead, X(22), Player.X);
        Assert.DoesNotContain(XHead, rules.GetAvailableMoves(board, Player.X));
    }

    [Fact]
    public void ASingleChecker_BlocksAPoint_AndCannotBeHit()
    {
        var board = Custom((X(10), Player.X, 1), (X(7), Player.O, 1), (X(1), Player.O, 14));
        var rules = new BackgammonRules(new Random(1));
        rules.ExecuteMove(board, Roll(3, 1), BackgammonRules.DiceCell, Player.X);
        var dests = rules.GetValidDestinations(board, X(10), Player.X);
        Assert.DoesNotContain(X(7), dests); // a lone O checker holds the point
        Assert.Contains(X(9), dests);
        Assert.Equal(0, board.GetCount(BackgammonRules.OBar));
    }

    [Fact]
    public void SixPointsInARow_AreNotAllowed_UnlessAnEnemyCheckerIsPastThem()
    {
        // X holds O's points 10–14 and has a checker that could make O's 15: a six-point wall.
        var rules = new BackgammonRules(new Random(1));
        Board Wall(int oPoint)
        {
            var b = Custom(
                (O(10), Player.X, 1), (O(11), Player.X, 1), (O(12), Player.X, 1), (O(13), Player.X, 1), (O(14), Player.X, 1),
                (O(16), Player.X, 1),
                (O(oPoint), Player.O, 15));
            rules.ExecuteMove(b, Roll(1, 1), BackgammonRules.DiceCell, Player.X);
            return b;
        }

        var behind = Wall(20); // every O checker still has the wall in front of it
        Assert.DoesNotContain(O(15), rules.GetValidDestinations(behind, O(16), Player.X));

        var past = Wall(5);    // O is already beyond the wall
        Assert.Contains(O(15), rules.GetValidDestinations(past, O(16), Player.X));
    }

    [Fact]
    public void BearingOff_FromTheOppositeHome_ForO()
    {
        var board = Custom((O(3), Player.O, 15), (X(1), Player.X, 15));
        board.UndoMove(BackgammonRules.RollerCell);
        board.MakeMove(BackgammonRules.RollerCell, Player.O, PieceType.Hit);
        var rules = new BackgammonRules(new Random(1));
        rules.ExecuteMove(board, Roll(3, 5), BackgammonRules.DiceCell, Player.O);
        Assert.Equal([BackgammonRules.OOff], rules.GetValidDestinations(board, O(3), Player.O));
        rules.ExecuteMove(board, O(3), BackgammonRules.OOff, Player.O);
        Assert.Equal(1, board.GetCount(BackgammonRules.OOff));
    }

    [Fact]
    public void Notation_CountsFromTheMoversOwnHead()
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, Roll(5, 2), BackgammonRules.DiceCell, Player.X);
        var before = board.Clone();
        rules.ExecuteMove(board, XHead, X(19), Player.X);
        Assert.Equal("24/19", rules.Describe(before, board, XHead, X(19), Player.X));

        rules.ExecuteMove(board, X(19), X(17), Player.X);
        rules.ExecuteMove(board, Roll(6, 1), BackgammonRules.DiceCell, Player.O);
        before = board.Clone();
        rules.ExecuteMove(board, OHead, O(18), Player.O);
        Assert.Equal("24/18", rules.Describe(before, board, OHead, O(18), Player.O));
    }

    [Fact]
    public async Task Engine_ComputerVsComputer_PlaysToAWin_AndReplaysTheSame()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new BackgammonRules(new Random(11))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.Backgammon, GameMode.CvC, Difficulty.Hard, Config);

        for (int i = 0; i < 3000 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();

        Assert.NotEqual(GameResult.InProgress, engine.Result);
        var winnerOff = engine.Result == GameResult.XWins ? BackgammonRules.XOff : BackgammonRules.OOff;
        Assert.Equal(15, engine.Board.GetCount(winnerOff));
        Assert.Equal(0, engine.Board.GetCount(BackgammonRules.XBar) + engine.Board.GetCount(BackgammonRules.OBar));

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
            for (int i = 0; i < 4000 && rules.CheckResult(board) == GameResult.InProgress; i++)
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

    [Fact]
    public void Catalog_OffersNard_AsABackgammonRulesChoice()
    {
        var variants = GameCatalog.Get(GameType.Backgammon).Variants!;
        Assert.Equal(["Backgammon", "Nard (Long Nardy)"], variants.Take(2).Select(v => v.Name)); // saved games keep their numbers
    }
}
