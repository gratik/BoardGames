using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

public class NineMensMorrisTests
{
    private static readonly BoardConfiguration Config = new(NineMensMorrisRules.BoardDimension, NineMensMorrisRules.BoardDimension);

    private static (NineMensMorrisRules Rules, Board Board) NewGame()
    {
        var rules = new NineMensMorrisRules(new Random(1));
        var board = new Board(Config);
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>Plays a list of (player, from, to) actions.</summary>
    private static void Play(NineMensMorrisRules rules, Board board, params (Player P, int From, int To)[] moves)
    {
        foreach (var (p, from, to) in moves) rules.ExecuteMove(board, from, to, p);
    }

    private static GameEngine CreateEngine(int seed = 2)
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        return new GameEngine(ai, [new TicTacToeRules(), new NineMensMorrisRules(new Random(seed))], Mock.Of<ILogger<GameEngine>>());
    }

    [Fact]
    public void Board_HasTwentyFourPoints_AndSixteenMills()
    {
        Assert.Equal(24, NineMensMorrisRules.Points.Length);
        Assert.Equal(16, NineMensMorrisRules.Mills.Length);
        // every point is in exactly two mills
        Assert.All(NineMensMorrisRules.Points, p => Assert.Equal(2, NineMensMorrisRules.Mills.Count(m => m.Contains(p))));
    }

    [Fact]
    public void Placing_AnyEmptyPoint_UntilNineAreDown()
    {
        var (rules, board) = NewGame();
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X));
        Assert.Equal(24, rules.GetValidDestinations(board, -1, Player.X).Count);

        rules.ExecuteMove(board, -1, 0, Player.X);
        Assert.Equal(8, NineMensMorrisRules.InHand(board, Player.X));
        Assert.DoesNotContain(0, rules.GetValidDestinations(board, -1, Player.O));
    }

    [Fact]
    public void FormingAMill_KeepsTheTurn_ToRemoveAnOpponentMan()
    {
        var (rules, board) = NewGame();
        Play(rules, board, (Player.X, -1, 0), (Player.O, -1, 48), (Player.X, -1, 3), (Player.O, -1, 45), (Player.X, -1, 6));

        Assert.True(NineMensMorrisRules.InMill(board, 3));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));      // O must wait
        Assert.Equal([45, 48], rules.GetValidDestinations(board, -1, Player.X).Order());
        Assert.NotNull(rules.DescribePhase(board, Player.X));

        rules.ExecuteMove(board, -1, 48, Player.X);
        Assert.Equal(Player.None, board[48]);
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void MenInAMill_AreSafe_UnlessAllOfThemAre()
    {
        var (rules, board) = NewGame();
        // O builds a mill on the bottom row and has one loose man; X then makes a mill.
        Play(rules, board,
            (Player.X, -1, 0), (Player.O, -1, 42),
            (Player.X, -1, 3), (Player.O, -1, 45),
            (Player.X, -1, 8), (Player.O, -1, 48));     // O mill → O removes X's 8
        rules.ExecuteMove(board, -1, 8, Player.O);
        Play(rules, board, (Player.X, -1, 6));             // X mill on top row
        Assert.Equal([42, 45, 48], rules.GetValidDestinations(board, -1, Player.X).Order()); // all O men are in a mill
    }

    [Fact]
    public void Moving_SlidesToAdjacentPoints_AndThreeMenFly()
    {
        var board = new Board(Config);
        var rules = new NineMensMorrisRules();
        // Both sides have finished placing.
        board.SetCount(1, 9); board.SetCount(2, 9);
        foreach (var p in new[] { 0, 16, 30, 40 }) board.MakeMove(p, Player.X, PieceType.Pawn);
        foreach (var p in new[] { 6, 12, 27 }) board.MakeMove(p, Player.O, PieceType.Pawn);

        Assert.Equal([3, 21], rules.GetValidDestinations(board, 0, Player.X).Order());
        Assert.Equal(24 - 7, rules.GetValidDestinations(board, 6, Player.O).Count); // O has 3: flies
    }

    [Fact]
    public void ReducedToTwoMen_Loses()
    {
        var board = new Board(Config);
        var rules = new NineMensMorrisRules();
        board.SetCount(1, 9); board.SetCount(2, 9);
        foreach (var p in new[] { 0, 3, 16, 30 }) board.MakeMove(p, Player.X, PieceType.Pawn);
        foreach (var p in new[] { 48, 45 }) board.MakeMove(p, Player.O, PieceType.Pawn);

        Assert.Equal(GameResult.XWins, rules.CheckResult(board, Player.O));
    }

    [Fact]
    public void ABlockedPlayer_Loses()
    {
        var board = new Board(Config);
        var rules = new NineMensMorrisRules();
        board.SetCount(1, 9); board.SetCount(2, 9);
        // X's men in the corners 0 and 6 are boxed in by O on 3, 21, 27 (and O's own men have room).
        foreach (var p in new[] { 0, 6, 16, 18 }) board.MakeMove(p, Player.X, PieceType.Pawn);
        foreach (var p in new[] { 3, 21, 27, 23, 25, 17, 10 }) board.MakeMove(p, Player.O, PieceType.Pawn);

        Assert.Empty(rules.GetAvailableMoves(board, Player.X));
        Assert.Equal(GameResult.OWins, rules.CheckResult(board, Player.X));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public async Task Engine_ComputerVsComputer_FinishesWithLegalMoves(Difficulty difficulty)
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.NineMensMorris, GameMode.CvC, difficulty, Config);
        for (int i = 0; i < 400 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();

        Assert.NotEqual(GameResult.InProgress, engine.Result);
    }

    [Fact]
    public void HardComputer_CompletesAMillWhenItCan()
    {
        var (rules, board) = NewGame();
        Play(rules, board, (Player.X, -1, 0), (Player.O, -1, 48), (Player.X, -1, 3), (Player.O, -1, 45));

        int move = rules.ChooseAiMove(board, Player.X, Difficulty.Hard)!.Value;
        Assert.Equal(6, move % 10000); // 0-3-6 completes the top mill
    }
}
