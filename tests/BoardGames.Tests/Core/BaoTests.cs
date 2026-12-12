using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

public class BaoTests
{
    private const int N = BaoRules.Size;
    private const Player South = Player.X, North = Player.O;

    private static int Pit(int p, int k) => BaoRules.CellOf(p, k);
    private static int Count(Board b, int p, int k) => b.GetCount(Pit(p, k));

    private static (BaoRules Rules, Board Board) NewGame()
    {
        var rules = new BaoRules(new Random(1));
        var board = new Board(new BoardConfiguration(N, N));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>A position: pits[player][k], seeds in hand, nyumbas working or not.</summary>
    private static (BaoRules Rules, Board Board) Position(int[] south, int[] north, int handSouth = 0, int handNorth = 0, bool houses = false)
    {
        var (rules, board) = NewGame();
        for (int k = 0; k < 16; k++)
        {
            Set(board, Pit(0, k), South, k < south.Length ? south[k] : 0);
            Set(board, Pit(1, k), North, k < north.Length ? north[k] : 0);
        }
        Set(board, BaoRules.HandX, South, handSouth);
        Set(board, BaoRules.HandO, North, handNorth);
        board.SetCount(39, houses ? 3 : 0);
        return (rules, board);
    }

    private static void Set(Board board, int cell, Player owner, int n)
    {
        if (board[cell] != Player.None) board.UndoMove(cell);
        board.SetCount(cell, n);
        if (n > 0) board.MakeMove(cell, owner, PieceType.Mark);
    }

    private static int Total(Board b) =>
        Enumerable.Range(0, 16).Sum(k => Count(b, 0, k) + Count(b, 1, k)) + b.GetCount(BaoRules.HandX) + b.GetCount(BaoRules.HandO);

    [Fact]
    public void NewGame_NyumbaAndTwoPits_And22InHand()
    {
        var (rules, board) = NewGame();
        Assert.Equal(6, Count(board, 0, BaoRules.Nyumba));
        Assert.Equal(2, Count(board, 0, 2));
        Assert.Equal(2, Count(board, 0, 1));
        Assert.Equal(22, board.GetCount(BaoRules.HandX));
        Assert.Equal(64, Total(board));
        Assert.Equal("e2", BaoRules.PitName(Pit(0, BaoRules.Nyumba))); // South's nyumba: 4th from the right of the inner row
        Assert.Equal(new[] { BaoRules.HandX }, rules.GetAvailableMoves(board, South));
        Assert.Empty(rules.GetAvailableMoves(board, North));
    }

    [Fact]
    public void Namua_ACaptureIsCompulsory_AndSownFromTheNearestKichwaInAKimbi()
    {
        // South's pit 1 faces North's pit 6, which holds 3: placing there captures.
        var (rules, board) = Position(south: [0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2], north: [0, 0, 0, 0, 0, 0, 3, 0, 0, 0, 0, 0, 0, 0, 0, 1], handSouth: 5, handNorth: 5);
        var dests = rules.GetValidDestinations(board, BaoRules.HandX, South);
        Assert.Equal(new[] { Pit(0, 1) }, dests); // pit 15 is in the outer row; only the capturing inner pit is allowed
        rules.ExecuteMove(board, BaoRules.HandX, Pit(0, 1), South);
        Assert.Equal(0, Count(board, 1, 6));
        // Pit 1 is a kimbi: the 3 seeds go in from kichwa 0 counterclockwise: pits 0, 1, 2. Pit 2 was empty: the turn ends.
        Assert.Equal(1, Count(board, 0, 0));
        Assert.Equal(3, Count(board, 0, 1));
        Assert.Equal(1, Count(board, 0, 2));
        Assert.Equal(North, BaoRules.ToMove(board));
        Assert.Equal(64 - 64 + Total(board), Total(board));
    }

    [Fact]
    public void Namua_ACaptureInTheMiddle_LetsThePlayerPickTheKichwa()
    {
        var (rules, board) = Position(south: [0, 0, 0, 0, 1], north: [0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1], handSouth: 5, handNorth: 5);
        rules.ExecuteMove(board, BaoRules.HandX, Pit(0, 4), South); // faces North's pit 3
        Assert.Equal(South, BaoRules.ToMove(board));
        Assert.Equal(new[] { -1 }, rules.GetAvailableMoves(board, South));
        Assert.Equal(new[] { Pit(0, 0), Pit(0, 7) }, rules.GetValidDestinations(board, -1, South));
        rules.ExecuteMove(board, -1, Pit(0, 7), South); // from the left kichwa, clockwise: pits 7, 6
        Assert.Equal(1, Count(board, 0, 7));
        Assert.Equal(1, Count(board, 0, 6));
        Assert.Equal(North, BaoRules.ToMove(board));
    }

    [Fact]
    public void Namua_Takasa_AsksForADirection_AndTheNyumbaPaysATaxOfTwo()
    {
        var (rules, board) = Position(south: [0, 0, 0, 6], north: [1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1], handSouth: 5, handNorth: 5, houses: true);
        rules.ExecuteMove(board, BaoRules.HandX, Pit(0, 3), South); // no capture: takasa from the working nyumba
        Assert.Contains(Pit(0, 2), rules.GetValidDestinations(board, -1, South));
        rules.ExecuteMove(board, -1, Pit(0, 2), South); // towards pit 2: 2 seeds into pits 2 and 1
        Assert.Equal(5, Count(board, 0, 3));
        Assert.Equal(1, Count(board, 0, 2));
        Assert.Equal(1, Count(board, 0, 1));
        Assert.Equal(North, BaoRules.ToMove(board));
    }

    [Fact]
    public void Mtaji_CaptureFirst_ThenRelay()
    {
        // No seeds in hand. South's pit 10 (outer, 2 seeds) sown clockwise lands in inner pit 8? No: 10 → 9, 8 (outer). Use pit 5 (2 seeds) counterclockwise: 6, 7 — pit 7 holds 1 and faces North's pit 0 (2 seeds): capture.
        var (rules, board) = Position(south: [0, 0, 0, 0, 0, 2, 0, 1, 0, 0, 2], north: [2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 3]);
        var sowable = rules.GetAvailableMoves(board, South);
        Assert.Equal(new[] { Pit(0, 5) }, sowable); // the only capturing start
        Assert.Equal(new[] { Pit(0, 6) }, rules.GetValidDestinations(board, Pit(0, 5), South));
        rules.ExecuteMove(board, Pit(0, 5), Pit(0, 6), South);
        Assert.Equal(0, Count(board, 1, 0));
        // Pit 7 is a kimbi: the 2 seeds go in from kichwa 7 clockwise: pits 7, 6. Pit 6 now holds 2 (relay): lift and sow on clockwise: 5, 4.
        Assert.Equal(0, Count(board, 0, 6));
        Assert.Equal(1, Count(board, 0, 5));
        Assert.Equal(1, Count(board, 0, 4));
        Assert.Equal(3, Count(board, 0, 7));
        Assert.Equal(GameResult.XWins, rules.CheckResult(board)); // North's inner row is empty
    }

    [Fact]
    public void AnEmptyInnerRow_Loses()
    {
        var (rules, board) = Position(south: [0, 0, 0, 0, 0, 0, 0, 0, 3], north: [2, 2]);
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));
    }

    [Fact]
    public void Safari_IsOffered_WhenACapturingSowingReachesTheWorkingNyumba()
    {
        // North's pit 2 holds 1: South seeds pit 5 (1 → 2, faces North 2): capture of 1 seed, not a kimbi, first capture: pick a kichwa.
        // From kichwa 0, counterclockwise: the single seed lands in pit 0 (empty): ends. Instead use 4 seeds captured: 0,1,2,3 → ends in the nyumba (pit 3, working).
        var (rules, board) = Position(south: [0, 0, 0, 5, 0, 1], north: [1, 0, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1], handSouth: 3, handNorth: 3, houses: true);
        rules.ExecuteMove(board, BaoRules.HandX, Pit(0, 5), South);
        rules.ExecuteMove(board, -1, Pit(0, 0), South);
        Assert.Equal(new[] { "Sow on (safari)", "Stop in the nyumba" }, rules.GetActions(board, South).Select(a => a.Label));
        rules.ExecuteMove(board, BaoRules.StopFrom, 0, South);
        Assert.Equal(6, Count(board, 0, 3));
        Assert.Equal(North, BaoRules.ToMove(board));
    }

    [Fact]
    public async Task Engine_Computers_PlayToAnEnd_AndReplayTheSame()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new BaoRules(new Random(4))], Mock.Of<ILogger<GameEngine>>());
        var config = new BoardConfiguration(N, N);
        await engine.StartGame(GameType.Bao, GameMode.CvC, Difficulty.Medium, config);
        for (int i = 0; i < 900 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, engine.Result);
        Assert.Equal(64, Total(engine.Board));

        var final = engine.Board.Clone();
        await engine.RestoreGame(GameType.Bao, GameMode.CvC, Difficulty.Medium, config, engine.MoveHistory.ToList());
        Assert.Equal(final.Cells, engine.Board.Cells);
    }

    [Fact]
    public void CellLabels()
    {
        Assert.Equal("e2, South's inner row, nyumba, 6 seeds",
            CellDescription.Describe(GameType.Bao, Pit(0, BaoRules.Nyumba), N, South, PieceType.Mark, 6));
        Assert.Equal("South's seeds in hand, 22 seeds", CellDescription.Describe(GameType.Bao, BaoRules.HandX, N, South, PieceType.Mark, 22));
        Assert.Equal("Not a pit", CellDescription.Describe(GameType.Bao, 50, N, Player.None, PieceType.None));
    }
}
