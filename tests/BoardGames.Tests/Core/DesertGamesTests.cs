using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Strategies;
using Microsoft.Extensions.Logging;
using Moq;

namespace BoardGames.Tests.Core;

/// <summary>Shax, Dara and Zamma.</summary>
public class DesertGamesTests
{
    // ── Shax ────────────────────────────────────────────────────────

    /// <summary>Fills the board, X and O placing by turns in the order of <see cref="NineMensMorrisRules.Points"/> as split by <paramref name="xPoints"/>.</summary>
    private static Board FullShax(ShaxRules rules, int[] xPoints)
    {
        var board = new Board(new BoardConfiguration(7, 7));
        var o = NineMensMorrisRules.Points.Except(xPoints).ToArray();
        for (int i = 0; i < 12; i++)
        {
            rules.ExecuteMove(board, -1, xPoints[i], Player.X);
            rules.ExecuteMove(board, -1, o[i], Player.O);
        }
        return board;
    }

    [Fact]
    public void Shax_FirstLineOpensTheFullBoard_ThenTheOtherReplies()
    {
        var rules = new ShaxRules();
        // X completes 0-3-6 with its third man; nothing is taken until the board is full.
        var board = FullShax(rules, [0, 3, 6, 21, 8, 12, 17, 23, 31, 38, 48, 26]);
        Assert.Equal(12, NineMensMorrisRules.OnBoard(board, Player.O));
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));

        int taken = rules.GetValidDestinations(board, -1, Player.X)[0];
        rules.ExecuteMove(board, -1, taken, Player.X);
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.O));
        rules.ExecuteMove(board, -1, rules.GetValidDestinations(board, -1, Player.O)[0], Player.O);
        Assert.Equal(11, NineMensMorrisRules.OnBoard(board, Player.X));
        Assert.Equal(11, NineMensMorrisRules.OnBoard(board, Player.O));
        Assert.DoesNotContain(-1, rules.GetAvailableMoves(board, Player.X));
    }

    private static Board ShaxMoving(int[] x, int[] o)
    {
        var board = new Board(new BoardConfiguration(7, 7));
        foreach (int c in x) board.MakeMove(c, Player.X, PieceType.Pawn);
        foreach (int c in o) board.MakeMove(c, Player.O, PieceType.Pawn);
        board.SetCount(NineMensMorrisRules.XPlacedCell, 12);
        board.SetCount(NineMensMorrisRules.OPlacedCell, 12);
        return board;
    }

    [Fact]
    public void Shax_ABlockedSideIsLetOut_AndThatMoveTakesNothing()
    {
        var rules = new ShaxRules();
        // O's three in the corner 0-3-21 are shut in by X on 6, 10, 22 and 42.
        var board = ShaxMoving([6, 10, 22, 42, 26, 48], [0, 3, 21]);
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board, Player.O));
        Assert.Equal([6, 10, 22, 42], rules.GetAvailableMoves(board, Player.X).Order());

        rules.ExecuteMove(board, 6, 27, Player.X); // makes 27 with 26? no line: the way is open at 6
        Assert.NotEmpty(rules.GetAvailableMoves(board, Player.O));

        var line = ShaxMoving([10, 17, 12, 26, 6, 22, 42], [0, 3, 21]);
        rules.ExecuteMove(line, 10, 8, Player.X);
        Assert.Equal(Player.None, line[NineMensMorrisRules.RemoveMarkerCell]);
    }

    [Fact]
    public void Shax_HasNoFlying_AndTwoMenLose()
    {
        var rules = new ShaxRules();
        var board = ShaxMoving([0, 3, 48], [16, 17, 32, 38]);
        Assert.Equal([10, 6], rules.GetValidDestinations(board, 3, Player.X).OrderDescending());
        Assert.Equal(GameResult.OWins, rules.CheckResult(ShaxMoving([0, 3], [16, 17, 32]), Player.X));
    }

    // ── Dara ────────────────────────────────────────────────────────

    private static Board Dara(string picture, int hand = 0)
    {
        var board = new Board(new BoardConfiguration(6, 6));
        var rows = picture.Split('/');
        for (int r = 0; r < 5; r++)
            for (int c = 0; c < 6; c++)
                if (rows[r][c] != '.') board.MakeMove(DaraRules.Cell(r, c), rows[r][c] == 'x' ? Player.X : Player.O, PieceType.Pawn);
        if (hand > 0)
            foreach (var (cell, p) in new[] { (DaraRules.HandX, Player.X), (DaraRules.HandO, Player.O) })
            {
                board.MakeMove(cell, p, PieceType.Pawn);
                board.SetCount(cell, hand);
            }
        return board;
    }

    [Fact]
    public void Dara_ADropMayNotMakeThree()
    {
        var rules = new DaraRules();
        var board = Dara("xx..../....../....../....../......", 5);
        var drops = rules.GetValidDestinations(board, -1, Player.X);
        Assert.DoesNotContain(DaraRules.Cell(0, 2), drops);
        Assert.Contains(DaraRules.Cell(0, 3), drops);
        Assert.Contains(DaraRules.Cell(0, 2), rules.GetValidDestinations(board, -1, Player.O));
    }

    [Fact]
    public void Dara_ExactlyThreeTakesAPieceThatIsNotInAThree()
    {
        var rules = new DaraRules();
        var board = Dara("xx..../..x.../ooo..o/....../x.....");
        rules.ExecuteMove(board, DaraRules.Cell(1, 2), DaraRules.Cell(0, 2), Player.X);
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
        Assert.Equal([DaraRules.Cell(2, 5)], rules.GetValidDestinations(board, -1, Player.X));
        rules.ExecuteMove(board, -1, DaraRules.Cell(2, 5), Player.X);
        Assert.Equal(3, DaraRules.Total(board, Player.O));
        Assert.NotEmpty(rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void Dara_FourInARowIsNeverAllowed()
    {
        var rules = new DaraRules();
        var board = Dara("xx.x../..x.../....../ooo.../......");
        Assert.DoesNotContain(DaraRules.Cell(0, 2), rules.GetValidDestinations(board, DaraRules.Cell(1, 2), Player.X));
        // Sliding along its own line isn't four: the hole it leaves doesn't count.
        Assert.Contains(DaraRules.Cell(0, 2), rules.GetValidDestinations(board, DaraRules.Cell(0, 3), Player.X));
    }

    [Fact]
    public void Dara_TwoPiecesLose()
    {
        Assert.Equal(GameResult.XWins, new DaraRules().CheckResult(Dara("x.x.../....../x...../oo..../......"), Player.O));
    }

    // ── Zamma ───────────────────────────────────────────────────────

    private static Board Zamma(params (int Row, int Col, Player Owner, PieceType Piece)[] pieces)
    {
        var board = new Board(new BoardConfiguration(10, 10));
        foreach (var (r, c, p, t) in pieces) board.MakeMove(ZammaRules.Cell(r, c), p, t);
        return board;
    }

    [Fact]
    public void Zamma_StartsWithFortyEach_AndOnlyTheCentreEmpty()
    {
        var rules = new ZammaRules();
        var board = new Board(new BoardConfiguration(10, 10));
        rules.InitializeBoard(board);
        Assert.Equal(40, Enumerable.Range(0, 100).Count(c => board[c] == Player.X));
        Assert.Equal(40, Enumerable.Range(0, 100).Count(c => board[c] == Player.O));
        Assert.Equal(Player.None, board[ZammaRules.Cell(4, 4)]);
        Assert.Equal(Player.X, board[ZammaRules.Cell(4, 5)]);
        // Only the three men below the centre can step into it: forward, never sideways.
        Assert.Equal([ZammaRules.Cell(5, 3), ZammaRules.Cell(5, 4), ZammaRules.Cell(5, 5)], rules.GetAvailableMoves(board, Player.X).Order());
    }

    [Fact]
    public void Zamma_MustTakeTheMost_AndGoOnWithTheSamePiece()
    {
        var rules = new ZammaRules();
        var board = Zamma((6, 0, Player.X, PieceType.Pawn), (5, 0, Player.O, PieceType.Pawn),
            (6, 6, Player.X, PieceType.Pawn), (5, 6, Player.O, PieceType.Pawn), (4, 7, Player.O, PieceType.Pawn), (0, 0, Player.O, PieceType.Pawn));
        Assert.Equal([ZammaRules.Cell(6, 6)], rules.GetAvailableMoves(board, Player.X));
        rules.ExecuteMove(board, ZammaRules.Cell(6, 6), ZammaRules.Cell(4, 6), Player.X);
        Assert.Equal([ZammaRules.Cell(4, 6)], rules.GetAvailableMoves(board, Player.X));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
        rules.ExecuteMove(board, ZammaRules.Cell(4, 6), ZammaRules.Cell(4, 8), Player.X);
        Assert.NotEmpty(rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void Zamma_AManOnTheFarRowIsCrowned_AndAMullahTakesFromADistance()
    {
        var rules = new ZammaRules();
        var board = Zamma((1, 3, Player.X, PieceType.Pawn), (5, 3, Player.O, PieceType.Pawn));
        rules.ExecuteMove(board, ZammaRules.Cell(1, 3), ZammaRules.Cell(0, 3), Player.X);
        Assert.Equal(PieceType.King, board.GetPiece(ZammaRules.Cell(0, 3)));
        rules.ExecuteMove(board, ZammaRules.Cell(5, 3), ZammaRules.Cell(6, 3), Player.O);
        Assert.Equal([ZammaRules.Cell(7, 3), ZammaRules.Cell(8, 3)], rules.GetValidDestinations(board, ZammaRules.Cell(0, 3), Player.X).Order());
        rules.ExecuteMove(board, ZammaRules.Cell(0, 3), ZammaRules.Cell(7, 3), Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board, Player.O));
    }

    [Fact]
    public void Zamma_PassingThroughTheFarRowDoesNotCrown()
    {
        var rules = new ZammaRules();
        var board = Zamma((2, 2, Player.X, PieceType.Pawn), (1, 2, Player.O, PieceType.Pawn), (0, 3, Player.O, PieceType.Pawn), (1, 4, Player.O, PieceType.Pawn), (7, 7, Player.O, PieceType.Pawn));
        rules.ExecuteMove(board, ZammaRules.Cell(2, 2), ZammaRules.Cell(0, 2), Player.X);
        rules.ExecuteMove(board, ZammaRules.Cell(0, 2), ZammaRules.Cell(0, 4), Player.X);
        rules.ExecuteMove(board, ZammaRules.Cell(0, 4), ZammaRules.Cell(2, 4), Player.X);
        Assert.Equal(PieceType.Pawn, board.GetPiece(ZammaRules.Cell(2, 4)));
    }

    [Fact]
    public void Zamma_MediumTrapsALoneMullahWithThree()
    {
        var rules = new ZammaRules(new Random(1));
        var board = Zamma((8, 0, Player.X, PieceType.King), (8, 4, Player.X, PieceType.King), (7, 7, Player.X, PieceType.King), (2, 5, Player.O, PieceType.King));
        var side = Player.X;
        while (rules.CheckResult(board, side) == GameResult.InProgress)
        {
            int move = rules.ChooseAiMove(board, side, Difficulty.Medium)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, side);
            var other = side == Player.X ? Player.O : Player.X;
            if (rules.CheckResult(board, other) != GameResult.InProgress || rules.GetAvailableMoves(board, other).Count > 0) side = other;
        }
        Assert.Equal(GameResult.XWins, rules.CheckResult(board, side));
    }

    // ── Whole games ─────────────────────────────────────────────────

    [Theory]
    [InlineData(GameType.Shax)]
    [InlineData(GameType.Dara)]
    [InlineData(GameType.Kharbga)]
    [InlineData(GameType.Zamma)]
    public async Task ComputerVsComputer_PlaysToAResult_AndReplaysTheSame(GameType game)
    {
        var info = GameCatalog.Get(game);
        var rules = (IGameRules)Activator.CreateInstance(info.RulesType, new Random(3))!;
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), rules], Mock.Of<ILogger<GameEngine>>());
        var config = new BoardConfiguration(info.BoardSize, info.BoardSize);
        await engine.StartGame(game, GameMode.CvC, Difficulty.Easy, config);
        for (int i = 0; i < 2000 && engine.Result == GameResult.InProgress; i++) await engine.TriggerAiMove();
        var (result, moves) = (engine.Result, engine.MoveHistory.ToList());
        Assert.NotEqual(GameResult.InProgress, result);
        // The pieces beside the board and those on it make up the side's whole army, though it starts in hand.
        Assert.Equal(0, CapturedPieces.At(engine, engine.GetPositionAfter(0).Board).X.Sum(l => l.Count));
        if (game != GameType.Zamma)
        {
            int onBoard = game switch
            {
                GameType.Dara => DaraRules.Total(engine.Board, Player.X),
                GameType.Kharbga => KharbgaRules.Total(engine.Board, Player.X),
                _ => NineMensMorrisRules.OnBoard(engine.Board, Player.X),
            };
            int whole = game == GameType.Kharbga ? 24 : 12;
            Assert.Equal(whole, onBoard + CapturedPieces.Of(engine).X.Sum(l => l.Count));
        }
        await engine.RestoreGame(game, GameMode.CvC, Difficulty.Easy, config, moves);
        Assert.Equal(result, engine.Result);
    }

    // ── The other rule sets ─────────────────────────────────────────

    [Fact]
    public void Dara_AsInNigeria_AThreeMayBeDropped_ButNotAFour_AndTakesNothing()
    {
        var rules = new DaraRules();
        var board = new Board(new BoardConfiguration(6, 6) { Variant = 1 });
        rules.InitializeBoard(board);
        foreach (int c in new[] { 0, 1 }) board.MakeMove(DaraRules.Cell(0, c), Player.X, PieceType.Pawn);
        rules.ExecuteMove(board, -1, DaraRules.Cell(0, 2), Player.X);
        Assert.Equal(Player.None, board[DaraRules.TakeCell]);
        Assert.DoesNotContain(DaraRules.Cell(0, 3), rules.GetValidDestinations(board, -1, Player.X));
    }

    [Fact]
    public void Zamma_LiftedAtTheEnd_ATakenPieceStaysInTheWay()
    {
        var rules = new ZammaRules();
        Board Taking(int variant)
        {
            var board = new Board(new BoardConfiguration(10, 10) { Variant = variant });
            foreach (var (r, c, p) in new[] { (6, 6, Player.X), (5, 6, Player.O), (4, 7, Player.O), (0, 0, Player.O) }) board.MakeMove(ZammaRules.Cell(r, c), p, PieceType.Pawn);
            rules.ExecuteMove(board, ZammaRules.Cell(6, 6), ZammaRules.Cell(4, 6), Player.X);
            return board;
        }
        Assert.Equal(Player.None, Taking(0)[ZammaRules.Cell(5, 6)]);
        var later = Taking(1);
        Assert.Equal((Player.O, ZammaRules.TakenMark), (later[ZammaRules.Cell(5, 6)], later.GetCount(ZammaRules.Cell(5, 6))));
        Assert.Equal([ZammaRules.Cell(4, 8)], rules.GetValidDestinations(later, ZammaRules.Cell(4, 6), Player.X)); // not back over the taken one
        rules.ExecuteMove(later, ZammaRules.Cell(4, 6), ZammaRules.Cell(4, 8), Player.X);
        Assert.Equal((Player.None, Player.None), (later[ZammaRules.Cell(5, 6)], later[ZammaRules.Cell(4, 7)]));
        Assert.NotEmpty(rules.GetAvailableMoves(later, Player.O));
    }

    [Fact]
    public void Zamma_OnTheSmallBoard_HasTwelveEach()
    {
        var rules = new ZammaRules();
        var board = new Board(new BoardConfiguration(6, 6) { Variant = 2 });
        rules.InitializeBoard(board);
        Assert.Equal((12, 12), (Enumerable.Range(0, 36).Count(c => board[c] == Player.X), Enumerable.Range(0, 36).Count(c => board[c] == Player.O)));
        Assert.Equal(3, rules.GetAvailableMoves(board, Player.X).Count);
    }

    [Theory]
    [InlineData(GameType.Dara, 1)]
    [InlineData(GameType.Zamma, 1)]
    [InlineData(GameType.Zamma, 2)]
    public void OtherRuleSets_PlayToTheEnd(GameType game, int variant)
    {
        var info = GameCatalog.Get(game);
        for (int seed = 0; seed < 6; seed++)
        {
            var rules = (IGameRules)Activator.CreateInstance(info.RulesType, new Random(seed))!;
            int size = info.BoardSizeFor(variant);
            var board = new Board(new BoardConfiguration(size, size) { Variant = variant });
            rules.InitializeBoard(board);
            var p = Player.X;
            for (int k = 0; rules.CheckResult(board, p) == GameResult.InProgress; k++)
            {
                Assert.True(k < 2000);
                int m = ((IAiMoveProvider)rules).ChooseAiMove(board, p, Difficulty.Easy)!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
                var other = p == Player.X ? Player.O : Player.X;
                if (rules.GetAvailableMoves(board, other).Count > 0 || rules.GetAvailableMoves(board, p).Count == 0) p = other;
            }
        }
    }
}
