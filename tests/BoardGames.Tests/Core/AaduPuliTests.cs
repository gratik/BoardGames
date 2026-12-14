using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

/// <summary>Aadu Puli Aattam (shares its rules with Bagh Chal through TigersAndGoatsRules).</summary>
public class AaduPuliTests
{
    private const int N = AaduPuliRules.BoardDimension;
    private static int At(int row, int col) => row * N + col;
    private static BoardConfiguration Config(int variant = 0) => new(N, N) { Variant = variant };

    private static (AaduPuliRules Rules, Board Board) NewGame(int variant = 0)
    {
        var rules = new AaduPuliRules(new Random(1));
        var board = new Board(Config(variant));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>Every goat placed; the given tigers and goats on the board.</summary>
    private static (AaduPuliRules Rules, Board Board) Position(int[] tigers, int[] goats, bool tigersToMove, int variant = 0)
    {
        var rules = new AaduPuliRules(new Random(1));
        var board = new Board(Config(variant));
        foreach (var t in tigers) board.MakeMove(t, Player.O, PieceType.King);
        foreach (var g in goats) board.MakeMove(g, Player.X, PieceType.Pawn);
        board.MakeMove(TigersAndGoatsRules.PlacedCell, Player.X, PieceType.Mark);
        board.SetCount(TigersAndGoatsRules.PlacedCell, AaduPuliRules.GoatCount);
        if (tigersToMove) board.SetCount(TigersAndGoatsRules.TurnCell, 1);
        return (rules, board);
    }

    [Fact]
    public void Board_Has23Points()
    {
        var shape = AaduPuliRules.Layout;
        Assert.Equal(23, shape.Points.Count);
        Assert.Equal(4, shape.Neighbours(AaduPuliRules.Apex).Count);   // the four fan lines
        Assert.Equal(2, shape.Neighbours(At(2, 0)).Count);             // a rectangle corner: across and down
        Assert.Equal(4, shape.Neighbours(At(3, 2)).Count);
        Assert.Equal(2, shape.Neighbours(At(5, 1)).Count);             // a base corner
        Assert.False(shape.IsPoint(At(5, 0)));
    }

    [Fact]
    public void NewGame_ThreeTigersAtTheTop_GoatsPlaceFirst()
    {
        var (rules, board) = NewGame();
        Assert.Equal(new[] { AaduPuliRules.Apex, At(2, 2), At(2, 3) }, AaduPuliRules.Layout.Points.Where(p => board[p] == Player.O));
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X));
        Assert.Equal(20, rules.GetValidDestinations(board, -1, Player.X).Count);
    }

    [Fact]
    public void Tigers_JumpAlongTheFanLines_AndAcrossTheRows()
    {
        var (rules, board) = Position([AaduPuliRules.Apex], [At(2, 1), At(3, 3), At(3, 4), At(5, 4)], tigersToMove: true);
        Assert.Contains(At(3, 1), rules.GetValidDestinations(board, AaduPuliRules.Apex, Player.O)); // apex over (2,1) down the fan
        rules.ExecuteMove(board, AaduPuliRules.Apex, At(3, 1), Player.O);
        Assert.Equal(Player.None, board[At(2, 1)]);
        Assert.Equal(1, TigersAndGoatsRules.Taken(board));
        // Nothing jumps off the end of a line: (3,5) is the rectangle's side.
        var (rules2, board2) = Position([At(3, 4)], [At(3, 5), At(5, 1), At(5, 2), At(5, 3)], tigersToMove: true);
        Assert.Equal(new[] { At(2, 4), At(3, 3), At(4, 4) }.Order(), rules2.GetValidDestinations(board2, At(3, 4), Player.O).Order());
    }

    [Fact]
    public void TheWinningCount_IsARulesChoice()
    {
        var goats = new[] { At(2, 1), At(5, 1), At(5, 2), At(5, 3), At(4, 0) };
        var (rules, board) = Position([AaduPuliRules.Apex], goats, tigersToMove: true);
        board.MakeMove(TigersAndGoatsRules.TakenCell, Player.X, PieceType.Mark);
        board.SetCount(TigersAndGoatsRules.TakenCell, 4);
        rules.ExecuteMove(board, AaduPuliRules.Apex, At(3, 1), Player.O);
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));

        var (rules2, board2) = Position([AaduPuliRules.Apex], goats, tigersToMove: true, variant: AaduPuliRules.TakeAll);
        board2.MakeMove(TigersAndGoatsRules.TakenCell, Player.X, PieceType.Mark);
        board2.SetCount(TigersAndGoatsRules.TakenCell, 4);
        rules2.ExecuteMove(board2, AaduPuliRules.Apex, At(3, 1), Player.O);
        Assert.Equal(GameResult.InProgress, rules2.CheckResult(board2)); // 5 taken, but this choice needs all 15
    }

    [Fact]
    public void Goats_WinByPenningTheTigers()
    {
        // The tiger on the apex: the four fan points below it are goats, each backed by another, so it can't jump.
        int[] goats = [At(2, 1), At(2, 2), At(2, 3), At(3, 1), At(3, 2), At(3, 3), At(3, 4), At(2, 5), At(5, 1)];
        var (rules, board) = Position([AaduPuliRules.Apex], goats, tigersToMove: false);
        rules.ExecuteMove(board, At(2, 5), At(2, 4), Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public void MediumGoats_CloseTheTrap_AgainstMediumTigers()
    {
        // The goats used to keep every goat safe but never pen the tigers in: Medium against Medium
        // drew 29 games in 30. Rewarding them for shrinking the tigers' roam wins some.
        int goatWins = 0;
        for (int game = 0; game < 10; game++)
        {
            var (rules, board) = NewGameWith(new Random(1000 + game));
            for (int i = 0; i < 400 && rules.CheckResult(board) == GameResult.InProgress; i++)
            {
                var p = TigersAndGoatsRules.ToMove(board);
                int m = rules.ChooseAiMove(board, p, Difficulty.Medium)!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
            }
            if (rules.CheckResult(board) == GameResult.XWins) goatWins++;
        }
        Assert.True(goatWins >= 2, $"The goats won {goatWins} of 10");
    }

    private static (AaduPuliRules Rules, Board Board) NewGameWith(Random random)
    {
        var rules = new AaduPuliRules(random);
        var board = new Board(Config());
        rules.InitializeBoard(board);
        return (rules, board);
    }

    [Fact]
    public async Task Engine_Computers_PlayToAnEnd_AndReplayTheSame()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new AaduPuliRules(new Random(4))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.AaduPuli, GameMode.CvC, Difficulty.Medium, Config());
        for (int i = 0; i < 1000 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, engine.Result);

        var final = engine.Board.Clone();
        await engine.RestoreGame(GameType.AaduPuli, GameMode.CvC, Difficulty.Medium, Config(), engine.MoveHistory.ToList());
        Assert.Equal(final.Cells, engine.Board.Cells);
    }

    [Fact]
    public void CellLabels()
    {
        Assert.Equal("c5, a tiger", CellDescription.Describe(GameType.AaduPuli, AaduPuliRules.Apex, N, Player.O, PieceType.King));
        Assert.Equal("Not a point", CellDescription.Describe(GameType.AaduPuli, At(1, 0), N, Player.None, PieceType.None));
        Assert.Equal("Goats still to place: 15", CellDescription.Describe(GameType.AaduPuli, TigersAndGoatsRules.PlacedCell, N, Player.None, PieceType.None));
    }
}
