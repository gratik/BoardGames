using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Sharing;
using Microsoft.Extensions.Logging.Abstractions;

namespace BoardGames.Tests.Core;

public class BacklogRegressionTests
{
    [Fact]
    public void ClassicDrawAndSquareExtraRow()
    {
        var rules = new ConnectFourRules();
        var board = new Board(new BoardConfiguration(7, 4) { Variant = 1 });
        int[] moves = [43, 45, 38, 44, 48, 46, 36, 31, 39, 37, 29, 22, 41, 30, 23, 42, 16, 34, 27, 20, 24, 17, 13, 15, 10, 35, 8, 32, 47, 25, 18, 9, 11, 28, 21, 14, 7, 40, 33, 26, 19, 12];
        var player = Player.X;
        foreach (int i in moves)
        {
            Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
            Assert.Contains(i, rules.GetValidDestinations(board, -1, player));
            rules.ExecuteMove(board, -1, i, player);
            player = player.Next();
        }
        Assert.Equal(GameResult.Draw, rules.CheckResult(board));
        Assert.Empty(rules.GetValidDestinations(board, -1, player));
        var square = new Board(new BoardConfiguration(7, 4));
        for (int i = 42; i >= 7; i -= 7) rules.ExecuteMove(square, -1, i, i % 2 == 0 ? Player.X : Player.O);
        Assert.Contains(0, rules.GetValidDestinations(square, -1, Player.X));
        var top = new Board(board.Configuration);
        foreach (int i in Enumerable.Range(7, 4)) top.MakeMove(i, Player.X, PieceType.Mark);
        Assert.Equal(GameResult.XWins, rules.CheckResult(top));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RookFlagMattersOnlyWithAnUnmovedKing(bool moved)
    {
        var a = new Board(new BoardConfiguration(8, 8));
        a.MakeMove(60, Player.X, PieceType.King);
        a.MakeMove(4, Player.O, PieceType.King);
        a.MakeMove(63, Player.X, PieceType.Rook);
        a.SetCount(60, moved ? 1 : 0);
        var b = a.Clone();
        b.SetCount(63, 1);
        Assert.Equal(moved, new ChessRules().CheckHistory([a, a, b, b, b], Player.X) != null);
    }

    [Theory]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void BlockTablutEscapeFromAnotherSource(Difficulty level)
    {
        var rules = new HnefataflRules(new Random(24));
        var board = new Board(new BoardConfiguration(9, 9) { Variant = 1 });
        board.MakeMove(40, Player.O, PieceType.King);
        foreach (int cell in new[] { 39, 41, 49 }) board.MakeMove(cell, Player.O, PieceType.Pawn);
        board.MakeMove(20, Player.X, PieceType.Pawn);
        board.MakeMove(69, Player.X, PieceType.Pawn);
        Assert.Equal(1, HnefataflRules.KingEscapeDistance(board));
        Assert.Equal(210022, rules.ChooseAiMove(board, Player.X, level));
        Assert.Equal(210022, WeightedStrategy.WinOrBlock(board, Player.X, rules));
    }

    [Fact]
    public void BlockingOneOfTwoWinningLinesIsNotSafe()
    {
        var board = new Board();
        foreach (int cell in new[] { 0, 1, 3 }) board.MakeMove(cell, Player.O, PieceType.Mark);
        Assert.Null(WeightedStrategy.WinOrBlock(board, Player.X, new TicTacToeRules()));
    }

    private static GameEngine Engine(IGameRules rules) =>
        new(new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]),
            [new TicTacToeRules(), rules], NullLogger<GameEngine>.Instance);

    [Theory]
    [InlineData("0.5", GameResult.XWins)]
    [InlineData("1", GameResult.Draw)]
    [InlineData("7", GameResult.OWins)]
    public async Task ImportedKomiSurvivesReplayAndExport(string komi, GameResult result)
    {
        var game = GameImport.TryRead($"(;GM[1]SZ[9]KM[{komi}];B[dd];W[ff];B[de];W[];B[])", out _)!;
        var engine = Engine(new GoRules());
        await engine.RestoreGame(game.Game, GameMode.PvP, Difficulty.Easy, game.Configuration, game.Moves);
        Assert.Equal(result, engine.Result);
        var copy = GameImport.TryRead(GameExport.ToSgf(game, engine.MoveMovers, result), out _)!;
        Assert.Equal(game.Komi, copy.Komi);
        Assert.Null(GameImport.TryRead("(;GM[1]SZ[9:13];B[dd])", out _));
    }

    [Fact]
    public async Task WhiteCanStillPassWithoutPlacements()
    {
        var engine = Engine(new GoRules());
        var config = new BoardConfiguration(9, 9);
        await engine.StartGame(GameType.Go, GameMode.PvP, Difficulty.Easy, config);
        foreach (int i in Enumerable.Range(0, 80).Except([10, 70]))
        {
            await engine.HumanMove(-1, i);
            Assert.Equal(Player.O, engine.CurrentPlayer);
            await engine.HumanMove(GoRules.PassFrom, 0);
        }
        await engine.HumanMove(GoRules.PassFrom, 0);
        Assert.Equal(157, engine.MoveHistory.Count);
        Assert.Equal(GameResult.XWins, engine.Result);
        await engine.RestoreGame(GameType.Go, GameMode.PvP, Difficulty.Easy, config, engine.MoveHistory.ToArray());
        Assert.Equal(GameResult.XWins, engine.Result);
    }

    [Fact]
    public async Task UncapturableDoubleStepCountsForRepetition()
    {
        var engine = Engine(new ChessRules());
        await engine.StartGame(GameType.Chess, GameMode.PvP, Difficulty.Easy, new(8, 8));
        await engine.HumanMove(52, 36);
        for (int i = 0; i < 2; i++)
        {
            await engine.HumanMove(6, 21);
            await engine.HumanMove(62, 45);
            await engine.HumanMove(21, 6);
            await engine.HumanMove(45, 62);
        }
        Assert.Equal(GameResult.Draw, engine.Result);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyLegalEnPassantChangesRepetition(bool pinned)
    {
        var a = new Board(new BoardConfiguration(8, 8));
        a.MakeMove(60, Player.X, PieceType.King);
        a.MakeMove(0, Player.O, PieceType.King);
        a.MakeMove(28, Player.X, PieceType.Pawn);
        a.MakeMove(27, Player.O, PieceType.Pawn);
        a.SetCount(27, 2);
        if (pinned) a.MakeMove(4, Player.O, PieceType.Rook);
        var b = a.Clone();
        b.SetCount(27, 1);
        Assert.Equal(pinned, new ChessRules().CheckHistory([a,a,b,b,b], Player.X) != null);
    }

    [Theory]
    [InlineData(Player.X)]
    [InlineData(Player.O)]
    public void ReversiPassHasFiniteScore(Player mover)
    {
        const string cells = "XXXXXXXXXXXXXX..XOXXXXX.XOOXOXXXXOXOXXX.XXOXOOXOXOXXXXXXOOOOOOO.";
        var board = new Board(new BoardConfiguration(8,8));
        for (int i = 0; i < cells.Length; i++)
            if (cells[i] != '.') board.MakeMove(i, (cells[i] == 'O') == (mover == Player.O) ? Player.O : Player.X, PieceType.Mark);
        var move = new MinimaxStrategy().GetMoveEvaluations(board, mover, new OthelloRules()).Single(x => x.Index == 39);
        Assert.InRange(move.Score!.Value, -1000000, 1000000);
    }
}
