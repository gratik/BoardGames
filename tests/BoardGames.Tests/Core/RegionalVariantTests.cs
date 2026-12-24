using System;
using System.Linq;
using System.Threading.Tasks;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Strategies;
using Microsoft.Extensions.Logging;
using Moq;

namespace BoardGames.Tests.Core;

/// <summary>Rule sets added to existing games for more of the world: Brandubh, Plakoto, Fevga, Songo, Ohvalhu and Congkak's shared start.</summary>
public class RegionalVariantTests
{
    // ── Brandubh ────────────────────────────────────────────────────

    private static Board Tafl(params (int Row, int Col, Player Owner, PieceType Piece)[] pieces)
    {
        var board = new Board(new BoardConfiguration(7, 7));
        foreach (var (r, c, p, t) in pieces) board.MakeMove(r * 7 + c, p, t);
        return board;
    }

    [Fact]
    public void Brandubh_Has8Attackers_4Defenders_AndTheKingInTheCentre()
    {
        var board = Tafl();
        new HnefataflRules().InitializeBoard(board);
        Assert.Equal(8, Enumerable.Range(0, 49).Count(i => board[i] == Player.X));
        Assert.Equal(5, Enumerable.Range(0, 49).Count(i => board[i] == Player.O));
        Assert.Equal(24, HnefataflRules.KingCell(board));
    }

    [Fact]
    public void Brandubh_KingEscapesToACorner_NotTheEdge()
    {
        var rules = new HnefataflRules();
        Assert.Equal(GameResult.InProgress, rules.CheckResult(Tafl((0, 3, Player.O, PieceType.King), (5, 5, Player.X, PieceType.Pawn))));
        Assert.Equal(GameResult.OWins, rules.CheckResult(Tafl((0, 6, Player.O, PieceType.King), (5, 5, Player.X, PieceType.Pawn))));
    }

    [Fact]
    public void Brandubh_KingAwayFromTheThrone_FallsToTwoAttackers()
    {
        var rules = new HnefataflRules();
        var board = Tafl((1, 2, Player.O, PieceType.King), (1, 1, Player.X, PieceType.Pawn), (4, 3, Player.X, PieceType.Pawn));
        rules.ExecuteMove(board, 4 * 7 + 3, 1 * 7 + 3, Player.X); // passes over the empty throne
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    // ── Plakoto and Fevga ───────────────────────────────────────────

    private const int Dice = BackgammonRules.DiceCell;
    private static int Roll(int a, int b) => BackgammonRules.RollFrom + a * 10 + b;

    /// <summary>A board with only these checkers (positive counts are X's), X to roll.</summary>
    private static Board Tables(int variant, params (int Cell, int Count)[] points)
    {
        var board = new Board(new BoardConfiguration(6, 6) { Variant = variant });
        foreach (var (cell, n) in points)
        {
            board.MakeMove(cell, n > 0 ? Player.X : Player.O, PieceType.Pawn);
            board.SetCount(cell, Math.Abs(n));
        }
        board.MakeMove(BackgammonRules.RollerCell, Player.X, PieceType.Hit);
        return board;
    }

    [Fact]
    public void Plakoto_PinsASingleChecker_AndFreesItOnLeaving()
    {
        var rules = new BackgammonRules(new Random(1));
        var board = Tables(5, (23, 5), (12, 1), (10, -1), (0, -10));
        rules.ExecuteMove(board, Roll(2, 1), Dice, Player.X);
        rules.ExecuteMove(board, 12, 10, Player.X);
        Assert.Equal(Player.X, board[10]);
        Assert.Equal(Player.O, BackgammonRules.PinnedOn(board, 10));
        Assert.Equal(0, board.GetCount(BackgammonRules.OBar));

        rules.ExecuteMove(board, 10, 9, Player.X);
        Assert.Equal(Player.O, board[10]);
        Assert.Equal(1, board.GetCount(10));
        Assert.Equal(Player.None, BackgammonRules.PinnedOn(board, 10));
    }

    [Fact]
    public void Plakoto_APointHoldingAPinnedChecker_IsClosedToItsOwner()
    {
        var rules = new BackgammonRules(new Random(1));
        var board = Tables(5, (23, 5), (10, 1), (8, -1), (0, -10));
        rules.ExecuteMove(board, Roll(2, 6), Dice, Player.X);
        rules.ExecuteMove(board, 10, 8, Player.X); // pins the checker on 8 with one of X's own
        if (board[BackgammonRules.DiceCell] == Player.X) rules.ExecuteMove(board, 23, 17, Player.X);
        rules.ExecuteMove(board, Roll(6, 2), Dice, Player.O);
        rules.ExecuteMove(board, 0, 2, Player.O);
        Assert.DoesNotContain(8, rules.GetValidDestinations(board, 2, Player.O));
        Assert.Empty(rules.GetValidDestinations(board, 8, Player.O));
    }

    [Theory]
    [InlineData(0, 0, GameResult.XWins)]     // X's own mother has left
    [InlineData(1, 0, GameResult.InProgress)] // X's could still be caught
    [InlineData(0, 1, GameResult.Draw)]      // both are pinned
    public void Plakoto_PinningTheMother(int xOnStart, int oOnXStart, GameResult expected)
    {
        var board = Tables(5, (0, 1), (5, 5));
        if (xOnStart > 0) { board.MakeMove(23, Player.X, PieceType.Pawn); board.SetCount(23, 1); }
        if (oOnXStart > 0) { board.MakeMove(23, Player.O, PieceType.Pawn); board.SetCount(23, 1); }
        board.MakeMove(BackgammonRules.PinCell, Player.X, PieceType.Hit);
        board.SetCount(BackgammonRules.PinCell, 1 | (oOnXStart << 23));
        Assert.Equal(expected, new BackgammonRules().CheckResult(board));
    }

    [Fact]
    public void Fevga_OnlyTheFirstCheckerMoves_UntilItPassesTheOtherStart()
    {
        var rules = new BackgammonRules(new Random(1));
        var board = new Board(new BoardConfiguration(6, 6) { Variant = 6 });
        rules.InitializeBoard(board);
        int head = BackgammonRules.HeadOf(Player.X);
        rules.ExecuteMove(board, Roll(5, 2), Dice, Player.X);
        rules.ExecuteMove(board, head, head - 5, Player.X);
        Assert.Equal([head - 5], rules.GetAvailableMoves(board, Player.X));
        rules.ExecuteMove(board, head - 5, head - 7, Player.X);
        Assert.Equal(14, board.GetCount(head));

        var through = Tables(6, (head, 14), (BackgammonRules.Index(true, Player.X, 11), 1), (BackgammonRules.HeadOf(Player.O), -15));
        rules.ExecuteMove(through, Roll(3, 1), Dice, Player.X);
        Assert.Contains(head, rules.GetAvailableMoves(through, Player.X));
    }

    [Fact]
    public void Fevga_MayNotBlockItsWholeStartingQuarter()
    {
        var rules = new BackgammonRules(new Random(1));
        int X(int n) => BackgammonRules.Index(true, Player.X, n);
        var board = Tables(6, (X(24), 9), (X(23), 1), (X(22), 1), (X(21), 1), (X(20), 1), (X(5), 2), (BackgammonRules.HeadOf(Player.O), -15));
        rules.ExecuteMove(board, Roll(5, 1), Dice, Player.X);
        // 24/19 would make six in a row; the 1 first (20/19) leaves a gap, so only that way in is legal.
        Assert.DoesNotContain(X(19), rules.GetValidDestinations(board, X(24), Player.X));
    }

    // ── Songo, Ohvalhu and Congkak's start ──────────────────────────

    private static Board Pits(int variant, int size, params (int Cell, int Seeds)[] pits)
    {
        var board = new Board(new BoardConfiguration(size, size) { Variant = variant });
        foreach (var (cell, n) in pits)
        {
            board.MakeMove(cell, cell <= MancalaRules.PitsFor(size) ? Player.X : Player.O, PieceType.Mark);
            board.SetCount(cell, n);
        }
        return board;
    }

    [Fact]
    public void Songo_SowsClockwise_AndNeverIntoAStore()
    {
        var rules = new MancalaRules();
        var board = Pits(MancalaRules.Songo, 5);
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, -1, 2, Player.X); // 5 seeds: pits 1, 0, then O's 14, 13, 12
        Assert.Equal([6, 6, 0, 5], Enumerable.Range(0, 4).Select(board.GetCount));
        Assert.Equal([6, 6, 6, 5], new[] { 14, 13, 12, 11 }.Select(board.GetCount));
        Assert.Equal(0, board.GetCount(7) + board.GetCount(15));
    }

    [Fact]
    public void Songo_TakesTwosThreesAndFours_ButNotInTheFirstPit()
    {
        var rules = new MancalaRules();
        var board = Pits(MancalaRules.Songo, 5, (0, 4), (6, 5), (14, 5), (13, 3), (12, 2), (11, 1), (8, 9));
        rules.ExecuteMove(board, -1, 0, Player.X);            // 14 → 6, 13 → 4, 12 → 3, 11 → 2
        Assert.Equal(9, board.GetCount(7));
        Assert.Equal(6, board.GetCount(14));

        var first = Pits(MancalaRules.Songo, 5, (1, 2), (6, 5), (14, 1), (8, 9));
        rules.ExecuteMove(first, -1, 1, Player.X);            // ends in O's first pit
        Assert.Equal(0, first.GetCount(7));
        Assert.Equal(2, first.GetCount(14));
    }

    [Fact]
    public void Songo_FourteenSeeds_TakeOnlyTheLast()
    {
        var rules = new MancalaRules();
        var board = Pits(MancalaRules.Songo, 5, (3, 14), (14, 5));
        rules.ExecuteMove(board, -1, 3, Player.X);
        Assert.Equal(0, board.GetCount(3));
        Assert.Equal(1, board.GetCount(7));
        Assert.Equal(6, board.GetCount(14)); // the 7th and 14th seeds fell here, and one was taken
    }

    [Fact]
    public void Songo_TheLastPitNeedsThreeSeeds_AndAnEmptyRowMustBeFed()
    {
        var rules = new MancalaRules();
        Assert.Equal([4], rules.GetValidDestinations(Pits(MancalaRules.Songo, 5, (0, 2), (4, 1), (9, 8)), -1, Player.X));
        Assert.Equal([0], rules.GetValidDestinations(Pits(MancalaRules.Songo, 5, (0, 1), (9, 8)), -1, Player.X));
        Assert.Equal([1], rules.GetValidDestinations(Pits(MancalaRules.Songo, 5, (0, 4), (1, 9), (6, 3)), -1, Player.X));
    }

    [Fact]
    public void Ohvalhu_NextRound_ClosesPitsThatCannotBeFilled()
    {
        var rules = new MancalaRules();
        // X's last shell goes into the store and empties the row; O banks its own.
        var board = Pits(MancalaRules.Ohvalhu, 7, (7, 1), (8, 79), (9, 8), (17, 40));
        board.MakeMove(20, Player.X, PieceType.Hit); board.SetCount(20, 1);
        board.MakeMove(21, Player.X, PieceType.Hit); board.SetCount(21, 1);
        rules.ExecuteMove(board, -1, 7, Player.X);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        Assert.Equal(16, board.GetCount(8));                                                // 80 less 64
        Assert.Equal([8, 8, 8, 8, 8, 8, 0, 0], Enumerable.Range(9, 8).Select(board.GetCount)); // 48 shells fill six
        Assert.Equal((1 << 15) | (1 << 16), board.GetCount(19));
        Assert.NotEmpty(rules.GetAvailableMoves(board, Player.O));                          // O opens round 2
        Assert.Empty(rules.GetAvailableMoves(board, Player.X));
        rules.ExecuteMove(board, -1, 14, Player.O);
        Assert.Equal(0, board.GetCount(15) + board.GetCount(16));                           // leaves are skipped
    }

    [Fact]
    public void CongkakTogether_SowsNothingUntilBothHaveChosen()
    {
        var rules = new MancalaRules();
        var board = Pits(MancalaRules.CongkakTogether, 5);
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, -1, 3, Player.X);
        Assert.All(Enumerable.Range(0, 7), i => Assert.Equal(7, board.GetCount(i)));
        rules.ExecuteMove(board, -1, 10, Player.O);
        Assert.Equal(98, Enumerable.Range(0, 16).Sum(board.GetCount));
        Assert.True(board.GetCount(7) > 0 && board.GetCount(15) > 0);
        Assert.Single(new[] { Player.X, Player.O }, p => rules.GetAvailableMoves(board, p).Count > 0 && board[16] == p || board[16] == Player.None && p == Player.X);
    }

    [Fact]
    public void CongkakTogether_KeepsTheFirstPitSecret()
    {
        var rules = new MancalaRules();
        var board = Pits(MancalaRules.CongkakTogether, 5);
        rules.InitializeBoard(board);
        var before = board.Clone();
        rules.ExecuteMove(board, -1, 3, Player.X);
        Assert.Equal("chooses a first pit in secret", rules.Describe(before, board, -1, 3, Player.X));
        Assert.DoesNotContain("4", rules.DescribePhase(board, Player.O));
        Assert.Same(board, rules.SeenBy(board, Player.X));
        Assert.Equal(0, rules.SeenBy(board, Player.O).GetCount(17));
        Assert.Equal(4, board.GetCount(17));
    }

    [Fact]
    public void CongkakTogether_AHandThatEndsInItsStore_TakesAnotherPit()
    {
        var rules = new MancalaRules();
        // X's lone seed from the last pit drops in the store at once; O still has four in hand.
        var board = Pits(MancalaRules.CongkakTogether, 5, (6, 1), (0, 3), (8, 5), (13, 2));
        rules.ExecuteMove(board, -1, 6, Player.X);
        rules.ExecuteMove(board, -1, 8, Player.O);
        Assert.Equal(1, board.GetCount(7));
        Assert.Equal(1, board.GetCount(9)); // one of O's five is down
        Assert.Equal([0], rules.GetValidDestinations(board, -1, Player.X));
        Assert.Contains("4 in hand", rules.DescribePhase(board, Player.X));
        rules.ExecuteMove(board, -1, 0, Player.X);
        Assert.Equal(11, Enumerable.Range(0, 16).Sum(board.GetCount)); // nothing left in the hands
        Assert.NotEmpty(rules.GetAvailableMoves(board, Player.X));     // three seeds were down before O's four
    }

    [Theory]
    [InlineData(6, 7, 8)]
    [InlineData(7, 8, 6)]
    [InlineData(8, 9, 7)]
    [InlineData(9, 10, 10)]
    public void Ohvalhu_HasAsManyShellsToAPitAsPitsInARow(int variant, int size, int pits)
    {
        var board = Pits(variant, size);
        new MancalaRules().InitializeBoard(board);
        Assert.Equal(pits, MancalaRules.PitsFor(size));
        Assert.Equal(2 * pits * pits, Enumerable.Range(0, MancalaRules.RingFor(size)).Sum(board.GetCount));
    }

    // ── Whole games ─────────────────────────────────────────────────

    [Theory]
    [InlineData(GameType.Hnefatafl, 7, 2)]
    [InlineData(GameType.Backgammon, 6, 5)]
    [InlineData(GameType.Backgammon, 6, 6)]
    [InlineData(GameType.Mancala, 5, 3)]
    [InlineData(GameType.Mancala, 7, 4)]
    [InlineData(GameType.Mancala, 5, 5)]
    [InlineData(GameType.Mancala, 7, 6)]
    [InlineData(GameType.Mancala, 8, 7)]
    [InlineData(GameType.Mancala, 10, 9)]
    [InlineData(GameType.Backgammon, 6, 7)]
    public async Task ComputerVsComputer_PlaysToAResult(GameType game, int size, int variant)
    {
        Assert.Equal(size, GameCatalog.Get(game).Variants![variant].BoardSize);
        IGameRules rules = game switch
        {
            GameType.Hnefatafl => new HnefataflRules(new Random(4)),
            GameType.Backgammon => new BackgammonRules(new Random(4)),
            _ => new MancalaRules(new Random(4)),
        };
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), rules], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(game, GameMode.CvC, Difficulty.Medium, new BoardConfiguration(size, size) { Variant = variant });
        for (int i = 0; i < 3000 && engine.Result == GameResult.InProgress; i++) await engine.TriggerAiMove();
        var (result, moves) = (engine.Result, engine.MoveHistory.ToList());
        Assert.NotEqual(GameResult.InProgress, result);
        await engine.RestoreGame(game, GameMode.CvC, Difficulty.Medium, new BoardConfiguration(size, size) { Variant = variant }, moves);
        Assert.Equal(result, engine.Result);
    }
}
