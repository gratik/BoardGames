using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

public class MuTorereTests
{
    // Cells: the 3×3 grid in compass directions, the pūtahi in the middle.
    private const int NW = 0, N = 1, NE = 2, W = 3, C = 4, E = 5, SW = 6, S = 7, SE = 8;

    private static Board Start()
    {
        var board = new Board(new BoardConfiguration(3, 3));
        new MuTorereRules(new Random(1)).InitializeBoard(board);
        return board;
    }

    private static Board Position(string layout)
    {
        // Nine characters in cell order: X, O or '.'.
        var board = new Board(new BoardConfiguration(3, 3));
        for (int i = 0; i < 9; i++)
            if (layout[i] != '.') board.MakeMove(i, layout[i] == 'X' ? Player.X : Player.O, PieceType.Pawn);
        return board;
    }

    [Fact]
    public void TheStart_HasWhiteOnTheSouthAndWest_AndAnEmptyCentre()
    {
        var board = Start();
        Assert.Equal(Player.None, board[C]);
        Assert.All(new[] { SE, S, SW, W }, c => Assert.Equal(Player.X, board[c]));
        Assert.All(new[] { NW, N, NE, E }, c => Assert.Equal(Player.O, board[c]));
    }

    [Fact]
    public void OnlyPiecesBesideAnEnemy_MayStepIntoTheCentre()
    {
        var rules = new MuTorereRules();
        // SE has Black's E beside it, W has Black's NW; S and SW have only White beside them.
        Assert.Equal([W, SE], rules.GetAvailableMoves(Start(), Player.X).Order());
        Assert.Equal([C], rules.GetValidDestinations(Start(), SE, Player.X));
        Assert.Empty(rules.GetValidDestinations(Start(), S, Player.X));
    }

    [Fact]
    public void APiece_MovesRoundTheStar_OrOutOfTheCentreToAnyPoint()
    {
        var rules = new MuTorereRules();
        var board = Position("OOO.XO" + "XXX"); // the gap is W; White's SW is next to it
        Assert.Contains(SW, rules.GetAvailableMoves(board, Player.X));
        Assert.Equal([W], rules.GetValidDestinations(board, SW, Player.X));

        var fromCentre = Position("OOOXXO" + "XX."); // the gap is SE; White's piece in the centre can go there
        Assert.Contains(C, rules.GetAvailableMoves(fromCentre, Player.X));
        rules.ExecuteMove(fromCentre, C, SE, Player.X);
        Assert.Equal(Player.X, fromCentre[SE]);
        Assert.Equal(Player.None, fromCentre[C]);
    }

    [Fact]
    public void APlayerWhoCantMove_Loses()
    {
        var rules = new MuTorereRules();
        // The gap is S. Its neighbours SW and SE, and the centre, are White's: Black has no way in.
        var trap = Position("OOOXXOX.X");
        Assert.Empty(rules.GetAvailableMoves(trap, Player.O));
        Assert.Equal(GameResult.XWins, rules.CheckResult(trap, Player.O));
        Assert.NotEmpty(rules.GetAvailableMoves(trap, Player.X));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(trap, Player.X));

        // With the gap in the centre someone always borders the other, so both sides can move.
        Assert.Equal(GameResult.InProgress, rules.CheckResult(Start(), Player.O));
    }

    [Fact]
    public void PerfectPlay_IsADraw_FromTheStart()
    {
        Assert.Equal("Draw in 0", MuTorereRules.SolvedValue(Start(), Player.X));
    }

    [Fact]
    public void TheThirdRepetition_IsADraw()
    {
        var rules = new MuTorereRules();
        var a = Start();
        var b = Position("OOOX" + "XO" + "XX."); // any other position
        var positions = new List<Board> { a, b, a, b };
        Assert.Null(rules.CheckHistory(positions, Player.X));
        positions.Add(a);
        Assert.Equal(GameResult.Draw, rules.CheckHistory(positions, Player.X)?.Result);
    }

    [Fact]
    public async Task Hard_NeverLoses_AndBeatsEasySometimes()
    {
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        int hardLosses = 0, hardWins = 0;
        for (int seed = 0; seed < 20; seed++)
        {
            var rules = new MuTorereRules(new Random(seed));
            var engine = new GameEngine(new PerSide(ai, seed % 2 == 0 ? Difficulty.Hard : Difficulty.Easy, seed % 2 == 0 ? Difficulty.Easy : Difficulty.Hard),
                [new TicTacToeRules(), rules], Mock.Of<ILogger<GameEngine>>());
            await engine.StartGame(GameType.MuTorere, GameMode.CvC, Difficulty.Medium, new BoardConfiguration(3, 3));
            while (engine.Result == GameResult.InProgress && engine.MoveHistory.Count < 300) await engine.TriggerAiMove();
            var hard = seed % 2 == 0 ? Player.X : Player.O;
            if (engine.Result == hard.WinFor()) hardWins++;
            else if (engine.Result != GameResult.Draw) hardLosses++;
        }
        Assert.Equal(0, hardLosses);
        Assert.True(hardWins >= 5, $"Hard won only {hardWins} of 20 against Easy");
    }

    [Fact]
    public void MovesAreWrittenWithCompassPoints()
    {
        var rules = new MuTorereRules();
        var before = Start();
        var after = before.Clone();
        rules.ExecuteMove(after, SE, C, Player.X);
        Assert.Equal("SE–pūtahi", rules.Describe(before, after, SE, C, Player.X));
    }

    private sealed class PerSide(IAiPlayer inner, Difficulty x, Difficulty o) : IAiPlayer
    {
        public int ChooseMove(Board b, Player p, Difficulty d, IGameRules r) => inner.ChooseMove(b, p, p == Player.X ? x : o, r);
        public IReadOnlyList<AiMoveEvaluation> GetMoveEvaluations(Board b, Player p, Difficulty d, IGameRules r) => inner.GetMoveEvaluations(b, p, p == Player.X ? x : o, r);
    }
}
