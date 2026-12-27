using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

public class HnefataflTests
{
    private const int N = HnefataflRules.Size;
    private static int Cell(int r, int c) => r * N + c;
    private static Board Empty() => new(new BoardConfiguration(N, N));

    private static Board WithKing(int kingCell)
    {
        var b = Empty();
        b.MakeMove(kingCell, Player.O, PieceType.King);
        return b;
    }

    [Fact]
    public void Setup_Has24Attackers_12Defenders_AndTheKingOnTheThrone()
    {
        var board = Empty();
        new HnefataflRules().InitializeBoard(board);

        Assert.Equal(24, board.Cells.Count(p => p == Player.X));
        Assert.Equal(13, board.Cells.Count(p => p == Player.O));
        Assert.Equal(PieceType.King, board.GetPiece(HnefataflRules.Throne));
    }

    [Fact]
    public void Pieces_MoveLikeRooks_AndOnlyTheKingStopsOnRestrictedSquares()
    {
        var rules = new HnefataflRules();
        var board = WithKing(Cell(9, 9));
        board.MakeMove(Cell(5, 0), Player.X, PieceType.Pawn);

        var dests = rules.GetValidDestinations(board, Cell(5, 0), Player.X);
        Assert.DoesNotContain(HnefataflRules.Throne, dests);   // can't stop on the throne…
        Assert.Contains(Cell(5, 7), dests);                     // …but passes over it
        Assert.DoesNotContain(Cell(0, 0), dests);               // can't reach a corner

        var kingDests = rules.GetValidDestinations(board, Cell(9, 9), Player.O);
        Assert.Contains(Cell(9, 10), kingDests);
        Assert.DoesNotContain(Cell(10, 10), kingDests);         // corner is diagonal, not reachable in one move
    }

    [Fact]
    public void Sandwiching_CapturesAPiece()
    {
        var rules = new HnefataflRules();
        var board = WithKing(Cell(9, 9));
        board.MakeMove(Cell(3, 3), Player.O, PieceType.Pawn);   // victim
        board.MakeMove(Cell(3, 2), Player.X, PieceType.Pawn);   // anvil
        board.MakeMove(Cell(0, 4), Player.X, PieceType.Pawn);   // hammer moves to (3,4)

        rules.ExecuteMove(board, Cell(0, 4), Cell(3, 4), Player.X);
        Assert.Equal(Player.None, board[Cell(3, 3)]);
    }

    [Fact]
    public void Corners_AreHostile_SoAPieceBesideOneIsEasyToTake()
    {
        var rules = new HnefataflRules();
        var board = WithKing(Cell(5, 5));
        board.MakeMove(Cell(0, 1), Player.X, PieceType.Pawn);   // beside the corner
        board.MakeMove(Cell(4, 2), Player.O, PieceType.Pawn);

        rules.ExecuteMove(board, Cell(4, 2), Cell(0, 2), Player.O);
        Assert.Equal(Player.None, board[Cell(0, 1)]);
    }

    [Fact]
    public void King_IsCapturedBySurroundingOnFourSides_ButNotOnTheEdge()
    {
        var rules = new HnefataflRules();
        var board = WithKing(Cell(3, 3));
        foreach (var c in new[] { Cell(2, 3), Cell(4, 3), Cell(3, 2) }) board.MakeMove(c, Player.X, PieceType.Pawn);
        board.MakeMove(Cell(3, 8), Player.X, PieceType.Pawn);
        rules.ExecuteMove(board, Cell(3, 8), Cell(3, 4), Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));

        var edge = WithKing(Cell(0, 5));
        foreach (var c in new[] { Cell(0, 4), Cell(1, 5) }) edge.MakeMove(c, Player.X, PieceType.Pawn);
        edge.MakeMove(Cell(4, 6), Player.X, PieceType.Pawn);
        rules.ExecuteMove(edge, Cell(4, 6), Cell(0, 6), Player.X);
        Assert.Equal(PieceType.King, edge.GetPiece(Cell(0, 5)));
    }

    [Fact]
    public void King_ReachingACorner_WinsForTheDefenders()
    {
        var rules = new HnefataflRules();
        var board = WithKing(Cell(0, 5));
        board.MakeMove(Cell(8, 8), Player.X, PieceType.Pawn);
        Assert.Equal(1, HnefataflRules.KingEscapeDistance(board));
        rules.ExecuteMove(board, Cell(0, 5), Cell(0, 0), Player.O);
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));
    }

    [Theory]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void Computer_WinsWhenItCan_AndBlocksAnOpenCorner(Difficulty difficulty)
    {
        var rules = new HnefataflRules(new Random(2));
        var escape = WithKing(Cell(0, 5));
        escape.MakeMove(Cell(8, 8), Player.X, PieceType.Pawn);
        int move = rules.ChooseAiMove(escape, Player.O, difficulty)!.Value;
        Assert.Contains(move % 10000, new[] { 0, 10 });

        // The king threatens corner (0,0) along row 0 and corner (0,10) the other way; X can block
        // only one, so instead check that X does block when there is a single open path.
        var block = WithKing(Cell(0, 5));
        block.MakeMove(Cell(0, 7), Player.O, PieceType.Pawn);   // the defenders' own piece closes the right
        block.MakeMove(Cell(4, 3), Player.X, PieceType.Pawn);   // X can drop into (0,3) to block the left
        block.MakeMove(Cell(9, 9), Player.X, PieceType.Pawn);
        int reply = rules.ChooseAiMove(block, Player.X, difficulty)!.Value % 10000;
        Assert.InRange(reply, 1, 4);                             // somewhere on row 0 between the king and the corner
    }

    [Fact]
    public async Task Engine_ComputerVsComputer_PlaysLegallyToAResult()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new HnefataflRules(new Random(5))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.Hnefatafl, GameMode.CvC, Difficulty.Medium, new BoardConfiguration(N, N));

        for (int i = 0; i < 400 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();

        Assert.NotEqual(GameResult.InProgress, engine.Result);
    }

    // ── Tablut (9×9) ────────────────────────────────────────────────

    private const int T = HnefataflRules.TablutSize;
    private static int TCell(int r, int c) => r * T + c;
    private static Board TablutWithKing(int kingCell)
    {
        var b = new Board(new BoardConfiguration(T, T));
        b.MakeMove(kingCell, Player.O, PieceType.King);
        return b;
    }

    [Fact]
    public void Tablut_Setup_Has16Attackers_8Defenders_AndTheKingInTheCentre()
    {
        var board = new Board(new BoardConfiguration(T, T));
        new HnefataflRules().InitializeBoard(board);

        Assert.Equal(16, board.Cells.Count(p => p == Player.X));
        Assert.Equal(9, board.Cells.Count(p => p == Player.O));
        Assert.Equal(PieceType.King, board.GetPiece(TCell(4, 4)));
        Assert.Equal(GameResult.InProgress, new HnefataflRules().CheckResult(board, Player.X));
    }

    [Fact]
    public void Tablut_KingWinsOnAnyEdgeSquare_AndCornersAreOrdinary()
    {
        var rules = new HnefataflRules();
        var board = TablutWithKing(TCell(2, 5));
        board.MakeMove(TCell(6, 0), Player.X, PieceType.Pawn);
        Assert.Contains(TCell(8, 0), rules.GetValidDestinations(board, TCell(6, 0), Player.X)); // a corner is just a square

        Assert.Equal(1, HnefataflRules.KingEscapeDistance(board));
        rules.ExecuteMove(board, TCell(2, 5), TCell(0, 5), Player.O);
        Assert.Equal(GameResult.OWins, rules.CheckResult(board, Player.X));
    }

    [Fact]
    public void Tablut_KingAwayFromTheThrone_FallsToTwoAttackers()
    {
        var rules = new HnefataflRules();
        var board = TablutWithKing(TCell(2, 2));
        board.MakeMove(TCell(2, 1), Player.X, PieceType.Pawn);
        board.MakeMove(TCell(7, 3), Player.X, PieceType.Pawn);

        rules.ExecuteMove(board, TCell(7, 3), TCell(2, 3), Player.X);
        Assert.Equal(-1, HnefataflRules.KingCell(board));
        Assert.Equal(GameResult.XWins, rules.CheckResult(board, Player.O));
    }

    [Fact]
    public void Tablut_KingBesideTheThrone_NeedsThreeAttackersAndTheThrone()
    {
        var rules = new HnefataflRules();
        var board = TablutWithKing(TCell(3, 4));                 // just above the empty throne at (4, 4)
        board.MakeMove(TCell(3, 3), Player.X, PieceType.Pawn);
        board.MakeMove(TCell(7, 5), Player.X, PieceType.Pawn);
        rules.ExecuteMove(board, TCell(7, 5), TCell(3, 5), Player.X);
        Assert.Equal(TCell(3, 4), HnefataflRules.KingCell(board)); // two attackers are not enough here

        board.MakeMove(TCell(1, 0), Player.X, PieceType.Pawn);
        rules.ExecuteMove(board, TCell(1, 0), TCell(1, 4), Player.X);
        rules.ExecuteMove(board, TCell(1, 4), TCell(2, 4), Player.X);
        Assert.Equal(-1, HnefataflRules.KingCell(board));
    }

    [Fact]
    public void Tablut_KingOnTheThrone_NeedsFourAttackers()
    {
        var rules = new HnefataflRules();
        var board = TablutWithKing(TCell(4, 4));
        foreach (var c in new[] { TCell(3, 4), TCell(5, 4), TCell(4, 3) }) board.MakeMove(c, Player.X, PieceType.Pawn);
        board.MakeMove(TCell(4, 8), Player.X, PieceType.Pawn);
        board.MakeMove(TCell(0, 0), Player.X, PieceType.Pawn);

        rules.ExecuteMove(board, TCell(0, 0), TCell(0, 1), Player.X);         // a quiet move: three sides only
        Assert.Equal(TCell(4, 4), HnefataflRules.KingCell(board));
        rules.ExecuteMove(board, TCell(4, 8), TCell(4, 5), Player.X);
        Assert.Equal(-1, HnefataflRules.KingCell(board));
    }

    [Fact]
    public void Tablut_QuietMoveCount_SurvivesAPieceOnCellZero()
    {
        var rules = new HnefataflRules();
        var board = TablutWithKing(TCell(4, 4));
        board.MakeMove(TCell(0, 3), Player.X, PieceType.Pawn);
        rules.ExecuteMove(board, TCell(0, 3), TCell(0, 0), Player.X);
        rules.ExecuteMove(board, TCell(0, 0), TCell(2, 0), Player.X);
        Assert.Equal(2, board.GetCount(0));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void Tablut_Computer_TakesTheEscape_WhenItIsThere(Difficulty difficulty)
    {
        var rules = new HnefataflRules(new Random(1));
        var board = TablutWithKing(TCell(2, 2));
        board.MakeMove(TCell(2, 3), Player.X, PieceType.Pawn);
        board.MakeMove(TCell(3, 2), Player.X, PieceType.Pawn);
        int move = rules.ChooseAiMove(board, Player.O, difficulty)!.Value;
        if (difficulty == Difficulty.Easy) return; // Easy may wander; it only has to move
        rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.O);
        Assert.Equal(GameResult.OWins, rules.CheckResult(board, Player.X));
    }

    [Fact]
    public async Task Tablut_ComputerVsComputer_PlaysLegallyToAResult()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new HnefataflRules(new Random(6))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.Hnefatafl, GameMode.CvC, Difficulty.Medium, new BoardConfiguration(T, T));
        Assert.Equal(16, engine.Board.Cells.Count(p => p == Player.X));

        for (int i = 0; i < 400 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();

        Assert.NotEqual(GameResult.InProgress, engine.Result);
    }

    [Fact]
    public void Catalog_OffersHnefataflAndTablut()
    {
        var game = GameCatalog.Get(GameType.Hnefatafl);
        Assert.Equal(["Hnefatafl 11×11", "Tablut 9×9", "Brandubh 7×7"], game.Variants!.Select(v => v.Name));
        Assert.Equal(T, game.BoardSizeFor(1));
    }

    [Theory]
    [InlineData(N, 10402, 403, 10406)]
    [InlineData(T, 402, 404, 406)]
    public void HardAttackersCanCloseTheRing(int size, int first, int second, int third)
    {
        int wins = 0;
        foreach (int seed in new[] { first, second, third })
        {
            var attack = new HnefataflRules(new Random(seed));
            var defence = new HnefataflRules(new Random(seed < 10000 ? seed + 10000 : seed - 10000));
            var board = new Board(new BoardConfiguration(size, size));
            attack.InitializeBoard(board);
            var player = Player.X;
            for (int ply = 0; ply < 110 && attack.CheckResult(board, player) == GameResult.InProgress; ply++)
            {
                var rules = player == Player.X ? attack : defence;
                int move = rules.ChooseAiMove(board, player, Difficulty.Hard)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, player);
                player = player == Player.X ? Player.O : Player.X;
            }
            if (attack.CheckResult(board, player) == GameResult.XWins) wins++;
        }
        Assert.True(wins >= 2, $"Attackers won {wins} of 3.");
    }
}
