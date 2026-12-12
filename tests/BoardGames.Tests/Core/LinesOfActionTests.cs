using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

public class LinesOfActionTests
{
    private const int S = LinesOfActionRules.Size;
    private const Player Black = LinesOfActionRules.Black, White = LinesOfActionRules.White;

    private static int At(string sq) => (S - (sq[1] - '0')) * S + (sq[0] - 'a');

    private static (LinesOfActionRules Rules, Board Board) NewGame()
    {
        var rules = new LinesOfActionRules(new Random(1));
        var board = new Board(new BoardConfiguration(S, S));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static (LinesOfActionRules Rules, Board Board) Position(string[] black, string[] white, bool whiteToMove = false)
    {
        var rules = new LinesOfActionRules(new Random(1));
        var board = new Board(new BoardConfiguration(S, S));
        foreach (var sq in black) board.MakeMove(At(sq), Black, PieceType.Pawn);
        foreach (var sq in white) board.MakeMove(At(sq), White, PieceType.Pawn);
        if (whiteToMove) board.SetCount(LinesOfActionRules.TurnCell, 1);
        return (rules, board);
    }

    [Fact]
    public void NewGame_BlackOnTheTopAndBottom_WhiteOnTheSides()
    {
        var (rules, board) = NewGame();
        foreach (var f in "bcdefg")
        {
            Assert.Equal(Black, board[At($"{f}1")]);
            Assert.Equal(Black, board[At($"{f}8")]);
        }
        foreach (var r in "234567")
        {
            Assert.Equal(White, board[At($"a{r}")]);
            Assert.Equal(White, board[At($"h{r}")]);
        }
        Assert.Equal(Player.None, board[At("a1")]);
        Assert.Equal(Black, LinesOfActionRules.ToMove(board));
        Assert.Empty(rules.GetAvailableMoves(board, White));
    }

    [Fact]
    public void APiece_MovesAsFarAsTheLineHasPieces()
    {
        var (rules, board) = NewGame();
        // b1: its column holds 2 pieces (b1, b8), its rising diagonal 2 (b1, h7), its row 6 (b1–g1, jumping its own to h1).
        Assert.Equal(new[] { At("b3"), At("d3"), At("h1") }.Order(), rules.GetValidDestinations(board, At("b1"), Black).Order());
    }

    [Fact]
    public void APiece_CantJumpAnEnemy_ButCanTakeOne()
    {
        // c1's column holds c1, c2 (White) and c5: 3 pieces, so c1 → c4 would jump c2: not allowed.
        var (rules, board) = Position(["c1", "c5", "h8"], ["c2", "a8"]);
        Assert.DoesNotContain(At("c4"), rules.GetValidDestinations(board, At("c1"), Black));
        // Along row 1: c1 alone, so one square: b1 or d1. Diagonally to d2/b2 (two pieces on c1–h6? only c1): one square.
        var (rules2, board2) = Position(["c1", "h8"], ["c3", "a8"]);
        Assert.Contains(At("c3"), rules2.GetValidDestinations(board2, At("c1"), Black)); // c1, c3 on the column: 2 squares, onto c3
        rules2.ExecuteMove(board2, At("c1"), At("c3"), Black);
        Assert.Equal(Black, board2[At("c3")]);
        Assert.Equal(new[] { At("a8") }, Enumerable.Range(0, S * S).Where(c => LinesOfActionRules.IsSquare(c) && board2[c] == White));
    }

    [Fact]
    public void JoiningAllYourPieces_Wins_AndTheMoverWinsIfBothJoin()
    {
        var (rules, board) = Position(["a1", "b2", "d3"], ["h8", "h6"]);
        // d3's row holds only d3: one square to c3, touching b2.
        rules.ExecuteMove(board, At("d3"), At("c3"), Black);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));

        // White's d6 runs down column d (2 pieces: d6, d4) onto d4, taking it: that joins White's pair (d4, e3)
        // and leaves Black's a1–b2 joined too. The mover wins.
        var (rules2, board2) = Position(["a1", "b2", "d4"], ["d6", "e3"], whiteToMove: true);
        Assert.Equal(GameResult.InProgress, rules2.CheckResult(board2));
        rules2.ExecuteMove(board2, At("d6"), At("d4"), White);
        Assert.Equal(GameResult.OWins, rules2.CheckResult(board2));
    }

    [Fact]
    public void ASideWithNoMove_Passes()
    {
        // White's a1 and a8 are hemmed in: every line either could move along would jump a black piece.
        var (rules, board) = Position(["a2", "b1", "b2", "a7", "b7", "b8", "h4"], ["a1", "a8"]);
        rules.ExecuteMove(board, At("h4"), At("h5"), Black);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        Assert.Equal(Black, LinesOfActionRules.ToMove(board));
    }

    [Fact]
    public void HardBeatsEasy()
    {
        int hardWins = 0;
        for (int game = 0; game < 4; game++)
        {
            var rules = new LinesOfActionRules(new Random(game));
            var board = new Board(new BoardConfiguration(S, S));
            rules.InitializeBoard(board);
            var hard = game % 2 == 0 ? Black : White;
            for (int i = 0; i < 300 && rules.CheckResult(board) == GameResult.InProgress; i++)
            {
                var p = LinesOfActionRules.ToMove(board);
                int m = rules.ChooseAiMove(board, p, p == hard ? Difficulty.Hard : Difficulty.Easy)!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
            }
            if (rules.CheckResult(board) == (hard == Black ? GameResult.XWins : GameResult.OWins)) hardWins++;
        }
        Assert.True(hardWins >= 3, $"Hard won {hardWins} of 4");
    }

    [Fact]
    public async Task Engine_Computers_PlayToAnEnd_AndReplayTheSame()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new LinesOfActionRules(new Random(3))], Mock.Of<ILogger<GameEngine>>());
        var config = new BoardConfiguration(S, S);
        await engine.StartGame(GameType.LinesOfAction, GameMode.CvC, Difficulty.Medium, config);
        for (int i = 0; i < 400 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, engine.Result);

        var final = engine.Board.Clone();
        await engine.RestoreGame(GameType.LinesOfAction, GameMode.CvC, Difficulty.Medium, config, engine.MoveHistory.ToList());
        Assert.Equal(final.Cells, engine.Board.Cells);
    }

    [Fact]
    public void CellLabels()
    {
        Assert.Equal("b1, Black piece", CellDescription.Describe(GameType.LinesOfAction, At("b1"), S, Black, PieceType.Pawn));
        Assert.Equal("Black to move", CellDescription.Describe(GameType.LinesOfAction, LinesOfActionRules.TurnCell, S, Player.None, PieceType.None));
        Assert.Equal("Not a square", CellDescription.Describe(GameType.LinesOfAction, 8, S, Player.None, PieceType.None));
    }
}
