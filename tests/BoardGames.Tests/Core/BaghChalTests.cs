using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

/// <summary>Bagh Chal.</summary>
public class BaghChalTests
{
    private const int N = BaghChalRules.BoardDimension;
    /// <summary>"a5" is the top-left point, "e1" the bottom-right.</summary>
    private static int At(string sq) => (6 - (sq[1] - '0')) * N + (sq[0] - 'a');
    private static BoardConfiguration Config() => new(N, N);

    private static (BaghChalRules Rules, Board Board) NewGame()
    {
        var rules = new BaghChalRules(new Random(1));
        var board = new Board(Config());
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>A position with every goat placed (some taken), and the tigers or the goats to move.</summary>
    private static (BaghChalRules Rules, Board Board) Position(string[] tigers, string[] goats, bool tigersToMove, int taken = 0)
    {
        var rules = new BaghChalRules(new Random(1));
        var board = new Board(Config());
        foreach (var t in tigers) board.MakeMove(At(t), Player.O, PieceType.King);
        foreach (var g in goats) board.MakeMove(At(g), Player.X, PieceType.Pawn);
        board.MakeMove(BaghChalRules.PlacedCell, Player.X, PieceType.Mark);
        board.SetCount(BaghChalRules.PlacedCell, BaghChalRules.GoatCount);
        if (taken > 0) { board.MakeMove(BaghChalRules.TakenCell, Player.X, PieceType.Mark); board.SetCount(BaghChalRules.TakenCell, taken); }
        if (tigersToMove) board.SetCount(BaghChalRules.TurnCell, 1);
        return (rules, board);
    }

    [Fact]
    public void Grid_Is5x5_WithAlquerqueDiagonals()
    {
        var grid = BaghChalRules.Grid;
        Assert.Equal(25, grid.Points.Count());
        Assert.Equal(56, grid.Lines().Count()); // 40 along rows and columns, 16 diagonal
        Assert.Equal(8, grid.Neighbours(At("c3")).Count());
        Assert.Equal(3, grid.Neighbours(At("a5")).Count());
        Assert.Equal(3, grid.Neighbours(At("b5")).Count()); // b5 has no diagonals
        Assert.Equal(5, BoardShape.Columns(GameType.BaghChal, N));
    }

    [Fact]
    public void NewGame_TigersInTheCorners_GoatsPlaceFirst()
    {
        var (rules, board) = NewGame();
        Assert.Equal(4, BaghChalRules.Grid.Points.Count(p => board[p] == Player.O));
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X));
        Assert.Equal(21, rules.GetValidDestinations(board, -1, Player.X).Count);
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
        Assert.StartsWith("Goats: place a goat", new BaghChalRules().DescribePhase(board, Player.X));
    }

    [Fact]
    public void Goats_CannotMove_UntilAllArePlaced()
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, -1, At("c3"), Player.X);
        rules.ExecuteMove(board, At("a5"), At("b5"), Player.O);
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X));
        Assert.Empty(rules.GetValidDestinations(board, At("c3"), Player.X));
        Assert.Equal(19, new BaghChalRules().InHand(board));
    }

    [Fact]
    public void Tiger_JumpsAGoat_OneCaptureATurn()
    {
        var (rules, board) = Position(["a5"], ["b5", "d5", "a4", "a2", "b1"], tigersToMove: true);
        var to = rules.GetValidDestinations(board, At("a5"), Player.O);
        Assert.Contains(At("c5"), to);
        rules.ExecuteMove(board, At("a5"), At("c5"), Player.O);
        Assert.Equal(Player.None, board[At("b5")]);
        Assert.Equal(1, BaghChalRules.Taken(board));
        Assert.Equal(Player.X, BaghChalRules.ToMove(board)); // no second jump over d5
    }

    [Fact]
    public void Jumps_FollowTheLines()
    {
        // b3 has no diagonals, so a tiger there can't jump c2 to d1.
        var (rules, board) = Position(["b3"], ["c2", "a1", "e1", "e5"], tigersToMove: true);
        Assert.DoesNotContain(At("d1"), rules.GetValidDestinations(board, At("b3"), Player.O));
        var (rules2, board2) = Position(["b5"], ["c4", "a1", "e1", "e5"], tigersToMove: true);
        Assert.DoesNotContain(At("d3"), rules2.GetValidDestinations(board2, At("b5"), Player.O));
        var (rules3, board3) = Position(["a5"], ["b4", "a1", "e1", "e5"], tigersToMove: true);
        Assert.Contains(At("c3"), rules3.GetValidDestinations(board3, At("a5"), Player.O));
    }

    [Fact]
    public void Tigers_WinWithFiveGoats()
    {
        var (rules, board) = Position(["a5"], ["b5", "e1", "e2"], tigersToMove: true, taken: 4);
        rules.ExecuteMove(board, At("a5"), At("c5"), Player.O);
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));
    }

    [Fact]
    public void Goats_WinByPenningEveryTiger()
    {
        // A tiger in the a5 corner: b5, a4 and b4 hem it in, backed by c5, a3 and c3 so it can't jump.
        var (rules, board) = Position(["a5"], ["b5", "a4", "c5", "a3", "c3", "c4", "e1"], tigersToMove: false);
        rules.ExecuteMove(board, At("c4"), At("b4"), Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public void QuietMoves_EndInADraw()
    {
        var (rules, board) = Position(["a5"], ["e1", "e2", "e3", "e4"], tigersToMove: true);
        board.MakeMove(BaghChalRules.QuietCell, Player.X, PieceType.Mark);
        board.SetCount(BaghChalRules.QuietCell, rules.QuietLimit - 1);
        rules.ExecuteMove(board, At("a5"), At("b5"), Player.O);
        Assert.Equal(GameResult.Draw, rules.CheckResult(board));
    }

    [Fact]
    public void Ai_TigerTakesAFreeGoat_AndGoatsAvoidIt()
    {
        var (rules, board) = Position(["a5"], ["b5", "e1", "e2", "e3"], tigersToMove: true);
        Assert.Equal(At("c5"), rules.ChooseAiMove(board, Player.O, Difficulty.Medium)!.Value % 10000);

        // Placing: a goat next to a tiger with an empty point behind it would be taken at once.
        var (rules2, board2) = NewGame();
        int place = rules2.ChooseAiMove(board2, Player.X, Difficulty.Medium)!.Value % 10000;
        var copy = board2.Clone();
        rules2.ExecuteMove(copy, -1, place, Player.X);
        Assert.All(BaghChalRules.Grid.Points.Where(p => copy[p] == Player.O), t => Assert.Empty(BaghChalRules.Captures(copy, t)));
    }

    [Fact]
    public async Task Engine_Computers_PlayToAnEnd_AndReplayTheSame()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new BaghChalRules(new Random(3))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.BaghChal, GameMode.CvC, Difficulty.Medium, Config());
        for (int i = 0; i < 1000 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, engine.Result);

        var final = engine.Board.Clone();
        await engine.RestoreGame(GameType.BaghChal, GameMode.CvC, Difficulty.Medium, Config(), engine.MoveHistory.ToList());
        Assert.Equal(final.Cells, engine.Board.Cells);
    }

    [Theory]
    [InlineData(Difficulty.Hard, Difficulty.Easy, Player.X)]
    [InlineData(Difficulty.Easy, Difficulty.Hard, Player.O)]
    public void Hard_BeatsEasy(Difficulty goats, Difficulty tigers, Player strong)
    {
        int wins = 0;
        for (int game = 0; game < 4; game++)
        {
            var rules = new BaghChalRules(new Random(game));
            var board = new Board(Config());
            rules.InitializeBoard(board);
            for (int ply = 0; ply < 400 && rules.CheckResult(board) == GameResult.InProgress; ply++)
            {
                var who = BaghChalRules.ToMove(board);
                int m = rules.ChooseAiMove(board, who, who == Player.X ? goats : tigers)!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, who);
            }
            if (rules.CheckResult(board) == strong.WinFor()) wins++;
        }
        Assert.True(wins >= 3, $"won {wins} of 4");
    }

    [Fact]
    public void CellLabels()
    {
        Assert.Equal("a5, a tiger", CellDescription.Describe(GameType.BaghChal, At("a5"), N, Player.O, PieceType.King));
        Assert.Equal("c3, a goat", CellDescription.Describe(GameType.BaghChal, At("c3"), N, Player.X, PieceType.Pawn));
        Assert.Equal("Goats still to place: 20", CellDescription.Describe(GameType.BaghChal, BaghChalRules.PlacedCell, N, Player.None, PieceType.None));
        Assert.Equal("2 goats taken", CellDescription.Describe(GameType.BaghChal, BaghChalRules.TakenCell, N, Player.X, PieceType.Mark, 2));
        Assert.Equal("Not a point", CellDescription.Describe(GameType.BaghChal, 5, N, Player.None, PieceType.None));
        Assert.Equal("Not a point", CellDescription.Describe(GameType.BaghChal, 11, N, Player.None, PieceType.None));
        Assert.Equal("a1–a2", MoveNotation.Default(new Board(Config()), new Board(Config()), At("a1"), At("a2"), Player.X));
    }

    [Fact]
    public void OnceTheGoatsArePlaced_NoMoveMayBringBackAPosition()
    {
        var (rules, board) = Position(["a5", "e5", "a1", "e1"], ["c3", "c1"], tigersToMove: true, taken: 2);
        void Play(string from, string to, Player p) => rules.ExecuteMove(board, At(from), At(to), p);
        Play("a5", "a4", Player.O);
        Play("c3", "c4", Player.X);
        Play("a4", "a5", Player.O);
        Play("c4", "c3", Player.X);                       // the points as they started, first seen now
        Assert.DoesNotContain(At("a4"), rules.GetValidDestinations(board, At("a5"), Player.O)); // that position has been
        Assert.Contains(At("b5"), rules.GetValidDestinations(board, At("a5"), Player.O));
    }

    [Fact]
    public void WhileGoatsAreInHand_ATigerMayGoBack()
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, -1, At("c3"), Player.X);
        rules.ExecuteMove(board, At("a5"), At("a4"), Player.O);
        rules.ExecuteMove(board, -1, At("c1"), Player.X);
        Assert.Contains(At("a5"), rules.GetValidDestinations(board, At("a4"), Player.O));
    }
}
