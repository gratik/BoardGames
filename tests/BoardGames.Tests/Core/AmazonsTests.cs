using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.ViewModels;
using BoardGames.Tests.Infrastructure;

namespace BoardGames.Tests.Core;

public class AmazonsTests
{
    private const int S = AmazonsRules.Size;
    private const Player White = AmazonsRules.White, Black = AmazonsRules.Black;

    private static int At(string sq) => (S - int.Parse(sq[1..])) * S + (sq[0] - 'a');

    private static (AmazonsRules Rules, Board Board) NewGame()
    {
        var rules = new AmazonsRules(new Random(1));
        var board = new Board(new BoardConfiguration(S, S));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static (AmazonsRules Rules, Board Board) Position(string[] white, string[] black, string[] arrows)
    {
        var rules = new AmazonsRules(new Random(1));
        var board = new Board(new BoardConfiguration(S, S));
        foreach (var sq in white) board.MakeMove(At(sq), White, PieceType.Queen);
        foreach (var sq in black) board.MakeMove(At(sq), Black, PieceType.Queen);
        foreach (var sq in arrows) board.MakeMove(At(sq), White, PieceType.Arrow);
        return (rules, board);
    }

    [Fact]
    public void NewGame_FourQueensEach_WhiteToMove()
    {
        var (rules, board) = NewGame();
        Assert.Equal(["a4", "d1", "g1", "j4"], new[] { "a4", "d1", "g1", "j4" }.Where(sq => board[At(sq)] == White && board.GetPiece(At(sq)) == PieceType.Queen));
        Assert.Equal(["a7", "d10", "g10", "j7"], new[] { "a7", "d10", "g10", "j7" }.Where(sq => board[At(sq)] == Black && board.GetPiece(At(sq)) == PieceType.Queen));
        Assert.Equal(4, rules.GetAvailableMoves(board, White).Count);
        Assert.Empty(rules.GetAvailableMoves(board, Black));
        // d1 slides up the d-file to d9 (d10 is Black's queen) and along the first rank and diagonals.
        var d1 = rules.GetValidDestinations(board, At("d1"), White);
        Assert.Contains(At("d9"), d1);
        Assert.DoesNotContain(At("d10"), d1);
        Assert.DoesNotContain(At("g1"), d1);
    }

    [Fact]
    public void ATurn_IsAQueenMove_ThenAnArrowFromThatQueen()
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, At("d1"), At("d7"), White);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        Assert.Equal(White, AmazonsRules.ToMove(board));
        Assert.Equal(At("d7"), AmazonsRules.Firing(board));
        Assert.Equal([At("d7")], rules.GetAvailableMoves(board, White));
        Assert.Empty(rules.GetValidDestinations(board, At("g1"), White)); // only the queen that moved fires
        var arrows = rules.GetValidDestinations(board, At("d7"), White);
        Assert.Contains(At("d1"), arrows); // back over the square it came from

        rules.ExecuteMove(board, At("d7"), At("g7"), White);
        Assert.Equal(PieceType.Arrow, board.GetPiece(At("g7")));
        Assert.Equal(Black, AmazonsRules.ToMove(board));
        Assert.Equal(-1, AmazonsRules.Firing(board));
        Assert.DoesNotContain(At("g7"), rules.GetValidDestinations(board, At("j7"), Black)); // blocked
        Assert.DoesNotContain(At("f7"), rules.GetValidDestinations(board, At("j7"), Black)); // and blocks the way past it
        Assert.Equal(4, rules.GetAvailableMoves(board, Black).Count);
    }

    [Fact]
    public void ASideThatCantMove_Loses()
    {
        // Black's queen in the corner, walled in except for b9; White's arrow closes the last gap.
        var (rules, board) = Position(["e5"], ["a10"], ["a9", "b10"]);
        rules.ExecuteMove(board, At("e5"), At("e6"), White);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board)); // the arrow is still to come
        rules.ExecuteMove(board, At("e6"), At("b9"), White);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Empty(rules.GetAvailableMoves(board, Black));
    }

    [Fact]
    public void Computer_FiresTheArrowItPlanned()
    {
        var (rules, board) = NewGame();
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
        {
            var copy = board.Clone();
            int move = rules.ChooseAiMove(copy, White, level)!.Value;
            int from = move / 10000 - 1, to = move % 10000;
            rules.ExecuteMove(copy, from, to, White);
            int arrow = rules.ChooseAiMove(copy, White, level)!.Value;
            Assert.Equal(to, arrow / 10000 - 1);
            rules.ExecuteMove(copy, to, arrow % 10000, White);
            Assert.Equal(Black, AmazonsRules.ToMove(copy));
        }
    }

    [Fact]
    public void Computer_ShutsInTheLastQueen()
    {
        // As above: Medium sees that moving and firing into b9 wins at once.
        var (rules, board) = Position(["e5"], ["a10"], ["a9", "b10"]);
        int move = rules.ChooseAiMove(board, White, Difficulty.Medium)!.Value;
        rules.ExecuteMove(board, move / 10000 - 1, move % 10000, White);
        int arrow = rules.ChooseAiMove(board, White, Difficulty.Medium)!.Value;
        rules.ExecuteMove(board, arrow / 10000 - 1, arrow % 10000, White);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public void MediumBeatsEasy()
    {
        int mediumWins = 0;
        for (int game = 0; game < 4; game++)
        {
            var (rules, board) = (new AmazonsRules(new Random(game)), new Board(new BoardConfiguration(S, S)));
            rules.InitializeBoard(board);
            var medium = game % 2 == 0 ? White : Black;
            for (int i = 0; i < 300 && rules.CheckResult(board) == GameResult.InProgress; i++)
            {
                var p = AmazonsRules.ToMove(board);
                int m = rules.ChooseAiMove(board, p, p == medium ? Difficulty.Medium : Difficulty.Easy)!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
            }
            if (rules.CheckResult(board) == (medium == White ? GameResult.XWins : GameResult.OWins)) mediumWins++;
        }
        Assert.True(mediumWins >= 3, $"Medium won {mediumWins} of 4");
    }

    [Fact]
    public async Task Engine_KeepsTheTurnForTheArrow_AndNamesIt()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new AmazonsRules(new Random(3))], Mock.Of<ILogger<GameEngine>>());
        var config = new BoardConfiguration(S, S);
        await engine.StartGame(GameType.Amazons, GameMode.PvP, Difficulty.Medium, config);
        await engine.HumanMove(At("d1"), At("d7"));
        Assert.Equal(White, engine.CurrentPlayer);
        await engine.HumanMove(At("d7"), At("g7"));
        Assert.Equal(Black, engine.CurrentPlayer);
        Assert.Equal(["d1–d7", "arrow g7"], engine.MoveNotations);
    }

    [Fact]
    public async Task Engine_Computers_PlayToAnEnd_AndReplayTheSame()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new AmazonsRules(new Random(3))], Mock.Of<ILogger<GameEngine>>());
        var config = new BoardConfiguration(S, S);
        await engine.StartGame(GameType.Amazons, GameMode.CvC, Difficulty.Easy, config);
        for (int i = 0; i < 400 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, engine.Result);

        var final = engine.Board.Clone();
        await engine.RestoreGame(GameType.Amazons, GameMode.CvC, Difficulty.Easy, config, engine.MoveHistory.ToList());
        Assert.Equal(final.Cells, engine.Board.Cells);
    }

    [Fact]
    public async Task AfterTheQueenMoves_ItStaysSelected_ForTheArrow()
    {
        var browser = new FakeBrowser();
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new AmazonsRules(new Random(1))], Mock.Of<ILogger<GameEngine>>());
        var vm = new HomeViewModel(engine, ai, Mock.Of<IStatsService>(), browser.Storage, browser,
            Mock.Of<ILogger<HomeViewModel>>(), Mock.Of<ILogger<CvcScheduler>>(), Mock.Of<ILogger<CameraOverlayManager>>());
        await vm.InitializeAsync();
        await vm.HandleGameTypeChangedAsync(GameType.Amazons);
        await vm.HandleModeChangedAsync(GameMode.PvP);

        await vm.HandleHumanMoveAsync(At("d1"));
        await vm.HandleHumanMoveAsync(At("d7"));
        Assert.Equal(At("d7"), vm.SelectedSourceIndex);
        Assert.Contains(At("g7"), vm.ValidDestinations!);

        await vm.HandleHumanMoveAsync(At("g7")); // one click fires
        Assert.Equal(PieceType.Arrow, engine.Board.GetPiece(At("g7")));
        Assert.Null(vm.SelectedSourceIndex); // Black's turn: nothing kept
    }

    [Fact]
    public void CellLabels()
    {
        Assert.Equal("d1, White queen", CellDescription.Describe(GameType.Amazons, At("d1"), S, White, PieceType.Queen));
        Assert.Equal("g7, an arrow (blocked)", CellDescription.Describe(GameType.Amazons, At("g7"), S, White, PieceType.Arrow));
        Assert.Equal("Not a square", CellDescription.Describe(GameType.Amazons, 10, S, Player.None, PieceType.None));
    }
}
