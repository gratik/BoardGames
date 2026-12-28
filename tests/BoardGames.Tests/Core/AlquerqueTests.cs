using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

public class AlquerqueTests
{
    private const int N = AlquerqueRules.BoardDimension;

    /// <summary>A point by name, e.g. "c3" (the centre).</summary>
    private static int At(string sq) => (N - (sq[1] - '0')) * N + (sq[0] - 'a');

    private static (AlquerqueRules Rules, Board Board) NewGame()
    {
        var rules = new AlquerqueRules(new Random(1));
        var board = new Board(new BoardConfiguration(N, N));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static (AlquerqueRules Rules, Board Board) Position(string[] x, string[] o, bool oToMove = false)
    {
        var rules = new AlquerqueRules(new Random(1));
        var board = new Board(new BoardConfiguration(N, N));
        foreach (var sq in x) board.MakeMove(At(sq), Player.X, PieceType.Pawn);
        foreach (var sq in o) board.MakeMove(At(sq), Player.O, PieceType.Pawn);
        if (oToMove) board.SetCount(AlquerqueRules.TurnCell, 1);
        return (rules, board);
    }

    [Fact]
    public void NewGame_TwelveEach_OnlyTheCentreEmpty()
    {
        var (rules, board) = NewGame();
        var points = AlquerqueRules.Grid.Points;
        Assert.Equal(12, points.Count(p => board[p] == Player.X));
        Assert.Equal(12, points.Count(p => board[p] == Player.O));
        Assert.Equal([At("c3")], points.Where(p => board[p] == Player.None));
        Assert.Equal(Player.X, board[At("d3")]);
        Assert.Equal(Player.O, board[At("b3")]);
        // X opens into the centre: from b2, c2 and d2 (diagonals through b2 and d2), or d3 sideways.
        Assert.Equal(new[] { At("b2"), At("c2"), At("d2"), At("d3") }.Order(), rules.GetAvailableMoves(board, Player.X).Order());
    }

    [Fact]
    public void Pieces_NeverStepBack_ButMayStepSideways()
    {
        var (rules, board) = Position(["c3"], ["a5"]);
        Assert.Equal(new[] { At("b3"), At("b4"), At("c4"), At("d4"), At("d3") }.Order(), rules.GetValidDestinations(board, At("c3"), Player.X).Order());
    }

    [Fact]
    public void Capturing_IsCompulsory_AndMayGoBackwards()
    {
        var (rules, board) = Position(["c3", "a1"], ["c2", "e5"]);
        Assert.Equal([At("c3")], rules.GetAvailableMoves(board, Player.X));
        Assert.Equal([At("c1")], rules.GetValidDestinations(board, At("c3"), Player.X));
        rules.ExecuteMove(board, At("c3"), At("c1"), Player.X);
        Assert.Equal(Player.None, board[At("c2")]);
        Assert.Equal(Player.O, AlquerqueRules.ToMove(board));
    }

    [Fact]
    public void AChainOfJumps_KeepsTheTurn_WithTheSamePiece()
    {
        var (rules, board) = Position(["a1", "e1"], ["b2", "c4", "e5"]);
        rules.ExecuteMove(board, At("a1"), At("c3"), Player.X);
        Assert.Equal(Player.X, AlquerqueRules.ToMove(board));
        Assert.Equal(At("c3"), AlquerqueRules.Chaining(board));
        Assert.Equal([At("c3")], rules.GetAvailableMoves(board, Player.X));
        Assert.Contains("Keep jumping", rules.DescribePhase(board, Player.X));
        rules.ExecuteMove(board, At("c3"), At("c5"), Player.X);
        Assert.Equal(-1, AlquerqueRules.Chaining(board));
        Assert.Equal(Player.O, AlquerqueRules.ToMove(board));
        Assert.Equal(new[] { At("c5"), At("e1") }, AlquerqueRules.Grid.Points.Where(p => board[p] == Player.X));
    }

    [Fact]
    public void LosingEveryPiece_OrEveryMove_Loses()
    {
        var (rules, board) = Position(["c3"], ["c4"]);
        rules.ExecuteMove(board, At("c3"), At("c5"), Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));

        // O on the bottom row can only move sideways, and both sideways points are held by X (which O can't jump).
        var (rules2, board2) = Position(["b1", "d1", "a1", "e1", "e5"], ["c1"], oToMove: false);
        rules2.ExecuteMove(board2, At("e5"), At("d5"), Player.X);
        Assert.Equal(GameResult.XWins, rules2.CheckResult(board2));
    }

    [Fact]
    public void FiftyQuietMoves_Draw()
    {
        var (rules, board) = Position(["a1"], ["e5"]);
        board.SetCount(AlquerqueRules.QuietCell, AlquerqueRules.DrawAfter - 1);
        rules.ExecuteMove(board, At("a1"), At("b1"), Player.X);
        Assert.Equal(GameResult.Draw, rules.CheckResult(board));
    }

    [Theory]
    [InlineData(Difficulty.Medium, false)]
    [InlineData(Difficulty.Hard, true)]
    public void PairForcesAWinBeforeTheQuietLimit(Difficulty level, bool rotate)
    {
        // Seed 5020016. The old pair shuffled until the draw. Try every reply.
        var (rules, board) = rotate
            ? Position(["d1"], ["a3", "c5"], true)
            : Position(["e3", "c1"], ["b5"]);
        var pair = rotate ? Player.O : Player.X;
        board.SetCount(AlquerqueRules.QuietCell, 31);
        var visited = new System.Collections.Generic.HashSet<(string, int)>();
        void Check(Board b, int left)
        {
            if (!visited.Add((string.Join("", b.Cells), left))) return;
            var result = rules.CheckResult(b);
            if (result != GameResult.InProgress || left == 0)
            {
                Assert.Equal(rotate ? GameResult.OWins : GameResult.XWins, result);
                return;
            }
            var p = AlquerqueRules.ToMove(b);
            if (p == pair)
            {
                int m = rules.ChooseAiMove(b, p, level)!.Value;
                rules.ExecuteMove(b, m / 10000 - 1, m % 10000, p);
                Check(b, left - 1);
                return;
            }
            foreach (int from in rules.GetAvailableMoves(b, p))
            foreach (int to in rules.GetValidDestinations(b, from, p))
            {
                var next = b.Clone();
                rules.ExecuteMove(next, from, to, p);
                Check(next, left - 1);
            }
        }
        Check(board, 19);
    }

    [Theory]
    [InlineData(Difficulty.Medium, false)]
    [InlineData(Difficulty.Hard, true)]
    public void ThreeAgainstTwo_OnlyOneMoveKeepsTheWin(Difficulty level, bool rotate)
    {
        // Both levels played a2-a3 on seed 5020010. Only a2-b2 works.
        var (rules, board) = rotate
            ? Position(["c1", "a5"], ["a1", "e4", "e5"], true)
            : Position(["e5", "a2", "a1"], ["c5", "e1"]);
        var side = AlquerqueRules.ToMove(board);
        board.SetCount(AlquerqueRules.QuietCell, 35);
        Assert.Equal(0, AlquerqueEndings.Score(board));
        board.SetCount(AlquerqueRules.QuietCell, 34);
        Assert.Equal(17, AlquerqueEndings.Score(board));
        int move = rules.ChooseAiMove(board, side, level)!.Value;
        Assert.Equal(rotate ? (At("e4"), At("d4")) : (At("a2"), At("b2")), (move / 10000 - 1, move % 10000));
    }

    [Fact]
    public void MidChain_ChoosesTheJumpThatLeavesAWinningPair()
    {
        // Medium seed 3010048. Jumping to c3 instead allows a draw.
        var (rules, board) = Position(["a3", "e3"], ["d3", "e2"]);
        board.SetCount(AlquerqueRules.ChainCell, At("e3") + 1);
        int move = rules.ChooseAiMove(board, Player.X, Difficulty.Medium)!.Value;
        Assert.Equal((At("e3"), At("e1")), (move / 10000 - 1, move % 10000));
    }

    [Fact]
    public void Ai_TakesTheLongerChain()
    {
        // Two captures on offer: a1 over b2 to c3 then over c4 to c5, or e1 over e2 to e3 alone.
        var (rules, board) = Position(["a1", "e1"], ["b2", "c4", "e2", "a5"]);
        var move = rules.ChooseAiMove(board, Player.X, Difficulty.Medium)!.Value;
        Assert.Equal((At("a1") + 1) * 10000 + At("c3"), move);
    }

    [Fact]
    public void HardBeatsEasy()
    {
        int hardWins = 0;
        for (int game = 0; game < 4; game++)
        {
            var rules = new AlquerqueRules(new Random(game));
            var board = new Board(new BoardConfiguration(N, N));
            rules.InitializeBoard(board);
            var hard = game % 2 == 0 ? Player.X : Player.O;
            for (int i = 0; i < 400 && rules.CheckResult(board) == GameResult.InProgress; i++)
            {
                var p = AlquerqueRules.ToMove(board);
                int m = rules.ChooseAiMove(board, p, p == hard ? Difficulty.Hard : Difficulty.Easy)!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
            }
            if (rules.CheckResult(board) == (hard == Player.X ? GameResult.XWins : GameResult.OWins)) hardWins++;
        }
        Assert.True(hardWins >= 3, $"Hard won {hardWins} of 4");
    }

    [Fact]
    public async Task Engine_Computers_PlayToAnEnd_AndReplayTheSame()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new AlquerqueRules(new Random(3))], Mock.Of<ILogger<GameEngine>>());
        var config = new BoardConfiguration(N, N);
        await engine.StartGame(GameType.Alquerque, GameMode.CvC, Difficulty.Easy, config);
        for (int i = 0; i < 600 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, engine.Result);

        var final = engine.Board.Clone();
        await engine.RestoreGame(GameType.Alquerque, GameMode.CvC, Difficulty.Easy, config, engine.MoveHistory.ToList());
        Assert.Equal(final.Cells, engine.Board.Cells);
    }

    [Fact]
    public void CellLabels()
    {
        Assert.Equal("b2, X man", CellDescription.Describe(GameType.Alquerque, At("b2"), N, Player.X, PieceType.Pawn));
        Assert.Equal("c3, empty", CellDescription.Describe(GameType.Alquerque, At("c3"), N, Player.None, PieceType.None));
        Assert.Equal("Not a point", CellDescription.Describe(GameType.Alquerque, 4, N, Player.None, PieceType.None));
        Assert.Equal("The piece on c3 must keep jumping", CellDescription.Describe(GameType.Alquerque, AlquerqueRules.ChainCell, N, Player.None, PieceType.None, At("c3") + 1));
    }
}
