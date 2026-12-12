using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

public class PalaceChessTests
{
    private const int N = PalaceChessRules.Size;
    /// <summary>Grid cell of row <paramref name="r"/> (0 = top, O's back rank), column <paramref name="c"/>.</summary>
    private static int P(int r, int c) => r * N + c;
    private static Board Empty(int variant = 0) => new(new BoardConfiguration(N, N) { Variant = variant });

    private static Board Start(PalaceChessRules rules, int variant = 0)
    {
        var b = Empty(variant);
        rules.InitializeBoard(b);
        return b;
    }

    /// <summary>Generals on their home points (Xiangqi) plus whatever the test adds.</summary>
    private static Board Kings(int xKing = -1, int oKing = -1)
    {
        var b = Empty();
        b.MakeMove(xKing < 0 ? P(9, 4) : xKing, Player.X, PieceType.King);
        b.MakeMove(oKing < 0 ? P(0, 3) : oKing, Player.O, PieceType.King);
        return b;
    }

    private static long Perft(PalaceChess game, int[] s, int side, int depth)
    {
        if (depth == 0) return 1;
        long n = 0;
        foreach (var (from, to) in game.LegalMoves(s, side))
        {
            int moving = s[from], captured = s[to];
            s[to] = moving; s[from] = 0;
            n += Perft(game, s, -side, depth - 1);
            s[from] = moving; s[to] = captured;
        }
        return n;
    }

    // ── Xiangqi ─────────────────────────────────────────────────────

    [Fact]
    public void Xiangqi_StartPosition_MatchesTheKnownMoveCounts()
    {
        var s = PalaceChess.Snapshot(Start(new XiangqiRules()));
        Assert.Equal(16, s.Count(c => c > 0));
        Assert.Equal(16, s.Count(c => c < 0));
        Assert.Equal(44, Perft(PalaceChess.XiangqiRules, s, 1, 1));
        Assert.Equal(1920, Perft(PalaceChess.XiangqiRules, s, 1, 2));
        Assert.Equal(79666, Perft(PalaceChess.XiangqiRules, s, 1, 3));
    }

    [Fact]
    public void Xiangqi_HorseIsHobbled_ByAPieceBesideIt()
    {
        var rules = new XiangqiRules();
        var b = Kings();
        b.MakeMove(P(5, 4), Player.X, PieceType.Knight);
        Assert.Equal(8, rules.GetValidDestinations(b, P(5, 4), Player.X).Count);
        b.MakeMove(P(4, 4), Player.O, PieceType.Pawn); // blocks both moves upwards
        var dests = rules.GetValidDestinations(b, P(5, 4), Player.X);
        Assert.Equal(6, dests.Count);
        Assert.DoesNotContain(P(3, 3), dests);
        Assert.DoesNotContain(P(3, 5), dests);
    }

    [Fact]
    public void Xiangqi_ElephantStaysHome_AndIsBlockedAtItsEye()
    {
        var rules = new XiangqiRules();
        var b = Kings();
        b.MakeMove(P(5, 2), Player.X, PieceType.Elephant);
        var dests = rules.GetValidDestinations(b, P(5, 2), Player.X);
        Assert.Equal([P(7, 0), P(7, 4)], dests.OrderBy(d => d));  // never across the river
        b.MakeMove(P(6, 3), Player.X, PieceType.Pawn);
        Assert.DoesNotContain(P(7, 4), rules.GetValidDestinations(b, P(5, 2), Player.X));
    }

    [Fact]
    public void Xiangqi_CannonSlidesQuietly_AndCapturesOverExactlyOneScreen()
    {
        var rules = new XiangqiRules();
        var b = Kings();
        b.MakeMove(P(7, 1), Player.X, PieceType.Cannon);
        b.MakeMove(P(4, 1), Player.X, PieceType.Pawn);   // screen
        b.MakeMove(P(2, 1), Player.O, PieceType.Rook);   // target
        b.MakeMove(P(0, 1), Player.O, PieceType.Knight); // behind the target: out of reach
        var dests = rules.GetValidDestinations(b, P(7, 1), Player.X);
        Assert.Contains(P(5, 1), dests);
        Assert.DoesNotContain(P(4, 1), dests);
        Assert.Contains(P(2, 1), dests);
        Assert.DoesNotContain(P(3, 1), dests);
        Assert.DoesNotContain(P(0, 1), dests);
    }

    [Fact]
    public void Xiangqi_GeneralsMayNeverFace_EachOther()
    {
        var rules = new XiangqiRules();
        var b = Kings(P(9, 4), P(0, 4));
        b.MakeMove(P(5, 4), Player.X, PieceType.Rook); // the only piece between them
        Assert.DoesNotContain(P(5, 0), rules.GetValidDestinations(b, P(5, 4), Player.X));
        Assert.Contains(P(2, 4), rules.GetValidDestinations(b, P(5, 4), Player.X));
        // The general can't step onto the open file either.
        var bare = Kings(P(9, 3), P(0, 4));
        Assert.DoesNotContain(P(9, 4), rules.GetValidDestinations(bare, P(9, 3), Player.X));
    }

    [Fact]
    public void Xiangqi_SoldierGoesSidewaysOnlyAfterCrossingTheRiver()
    {
        var rules = new XiangqiRules();
        var b = Kings();
        b.MakeMove(P(6, 6), Player.X, PieceType.Pawn);
        b.MakeMove(P(4, 2), Player.X, PieceType.Pawn);
        Assert.Equal([P(5, 6)], rules.GetValidDestinations(b, P(6, 6), Player.X));
        Assert.Equal([P(3, 2), P(4, 1), P(4, 3)], rules.GetValidDestinations(b, P(4, 2), Player.X).OrderBy(d => d));
    }

    [Fact]
    public void Xiangqi_Checkmate_EndsTheGame_WithAReason()
    {
        var rules = new XiangqiRules();
        var b = Kings(P(9, 4), P(0, 4));
        b.MakeMove(P(1, 0), Player.X, PieceType.Rook);
        b.MakeMove(P(2, 8), Player.X, PieceType.Rook);
        b.MakeMove(P(9, 3), Player.X, PieceType.Advisor); // keeps the X general off the open file
        b.UndoMove(P(9, 4));
        b.MakeMove(P(8, 4), Player.X, PieceType.King);
        b.MakeMove(P(7, 4), Player.X, PieceType.Pawn);    // blocks the file between the generals
        var before = b.Clone();
        rules.ExecuteMove(b, P(2, 8), P(0, 8), Player.X); // second chariot to the back rank: mate
        Assert.Equal(GameResult.XWins, rules.CheckResult(b, Player.O));
        Assert.Equal((GameResult.XWins, "Checkmate"), rules.CheckHistory([before, b], Player.O));
        Assert.Equal("Ri8–i10#", rules.Describe(before, b, P(2, 8), P(0, 8), Player.X));
    }

    [Fact]
    public void Xiangqi_PerpetualCheck_Loses()
    {
        var rules = new XiangqiRules();
        var b = Kings(P(9, 3), P(0, 4));
        b.MakeMove(P(3, 0), Player.X, PieceType.Rook);
        var positions = new List<Board> { b.Clone() };
        // X checks from the side, O steps aside and back, X repeats: three times the same position.
        var cycle = new (int From, int To, Player Who)[]
        {
            (P(3, 0), P(3, 4), Player.X), (P(0, 4), P(0, 5), Player.O),
            (P(3, 4), P(3, 5), Player.X), (P(0, 5), P(0, 4), Player.O),
            (P(3, 5), P(3, 4), Player.X), (P(0, 4), P(0, 5), Player.O),
            (P(3, 4), P(3, 5), Player.X), (P(0, 5), P(0, 4), Player.O),
            (P(3, 5), P(3, 4), Player.X),
        };
        (GameResult, string)? verdict = null;
        foreach (var (from, to, who) in cycle)
        {
            rules.ExecuteMove(b, from, to, who);
            positions.Add(b.Clone());
            verdict = rules.CheckHistory(positions, who == Player.X ? Player.O : Player.X);
            if (verdict is not null) break;
        }
        Assert.Equal((GameResult.OWins, "Perpetual check loses"), verdict);
    }

    [Theory]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void Xiangqi_Computer_TakesAHangingChariot(Difficulty difficulty)
    {
        var rules = new XiangqiRules(new Random(1));
        var b = Kings(P(9, 4), P(0, 3));
        b.MakeMove(P(5, 1), Player.X, PieceType.Rook);
        b.MakeMove(P(5, 7), Player.O, PieceType.Rook);
        int move = rules.ChooseAiMove(b, Player.X, difficulty)!.Value;
        Assert.Equal((P(5, 1), P(5, 7)), (move / 10000 - 1, move % 10000));
    }

    [Fact]
    public void Xiangqi_HardComputer_AnswersTheOpeningQuickly()
    {
        var rules = new XiangqiRules(new Random(2));
        var b = Start(rules);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int move = rules.ChooseAiMove(b, Player.X, Difficulty.Hard)!.Value;
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), $"Hard took {clock.Elapsed.TotalSeconds:0.0}s");
        Assert.Contains(move % 10000, rules.GetValidDestinations(b, move / 10000 - 1, Player.X));
    }

    [Fact]
    public async Task Xiangqi_ComputerVsComputer_PlaysLegallyToAResult()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new XiangqiRules(new Random(3))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.Xiangqi, GameMode.CvC, Difficulty.Easy, new BoardConfiguration(N, N));
        for (int i = 0; i < 600 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, engine.Result);
    }

    // ── Janggi ──────────────────────────────────────────────────────

    private static Board JanggiKings(int xKing = -1, int oKing = -1)
    {
        var b = Empty();
        b.MakeMove(xKing < 0 ? P(8, 4) : xKing, Player.X, PieceType.King);
        b.MakeMove(oKing < 0 ? P(1, 4) : oKing, Player.O, PieceType.King);
        return b;
    }

    [Fact]
    public void Janggi_Setups_PlaceHorsesAndElephants_FromEachPlayersOwnLeft()
    {
        var rules = new JanggiRules();
        var heeh = Start(rules, 0);
        Assert.Equal(PieceType.King, heeh.GetPiece(P(8, 4)));
        Assert.Equal(PieceType.King, heeh.GetPiece(P(1, 4)));
        Assert.Equal([PieceType.Knight, PieceType.Elephant, PieceType.Elephant, PieceType.Knight],
            new[] { 1, 2, 6, 7 }.Select(c => heeh.GetPiece(P(9, c))));

        var eheh = Start(rules, 2);
        Assert.Equal([PieceType.Elephant, PieceType.Knight, PieceType.Elephant, PieceType.Knight],
            new[] { 1, 2, 6, 7 }.Select(c => eheh.GetPiece(P(9, c))));
        // O faces X, so O's left-to-right runs from column 8 to column 0.
        Assert.Equal([PieceType.Elephant, PieceType.Knight, PieceType.Elephant, PieceType.Knight],
            new[] { 7, 6, 2, 1 }.Select(c => eheh.GetPiece(P(0, c))));
        Assert.Equal(16, eheh.Cells.Count(p => p == Player.X));
    }

    [Fact]
    public void Janggi_CannonMustJumpToMove_AndNeverOverOrOntoACannon()
    {
        var rules = new JanggiRules();
        var b = JanggiKings();
        b.MakeMove(P(7, 1), Player.X, PieceType.Cannon);
        Assert.Empty(rules.GetValidDestinations(b, P(7, 1), Player.X)); // nothing to jump

        b.MakeMove(P(5, 1), Player.X, PieceType.Pawn);
        b.MakeMove(P(2, 1), Player.O, PieceType.Cannon);
        var dests = rules.GetValidDestinations(b, P(7, 1), Player.X);
        Assert.Equal([P(3, 1), P(4, 1)], dests.Where(d => d % N == 1).OrderBy(d => d)); // lands beyond the screen…
        Assert.DoesNotContain(P(6, 1), dests);                                           // …not before it
        Assert.DoesNotContain(P(2, 1), dests);                                           // can't take a cannon

        var overCannon = JanggiKings();
        overCannon.MakeMove(P(7, 1), Player.X, PieceType.Cannon);
        overCannon.MakeMove(P(5, 1), Player.O, PieceType.Cannon);
        Assert.DoesNotContain(rules.GetValidDestinations(overCannon, P(7, 1), Player.X), d => d % N == 1); // no jumping a cannon
    }

    [Fact]
    public void Janggi_ElephantStepsOneStraightThenTwoDiagonally_AndCanBeBlocked()
    {
        var rules = new JanggiRules();
        var b = JanggiKings();
        b.MakeMove(P(5, 4), Player.X, PieceType.Elephant);
        var dests = rules.GetValidDestinations(b, P(5, 4), Player.X);
        Assert.Contains(P(2, 2), dests);  // up 1, then 2 up-left
        Assert.Contains(P(3, 7), dests);  // right 1, then 2 up-right
        Assert.Equal(8, dests.Count);
        b.MakeMove(P(3, 3), Player.O, PieceType.Pawn); // the second point on the way to (2, 2)
        Assert.DoesNotContain(P(2, 2), rules.GetValidDestinations(b, P(5, 4), Player.X));
    }

    [Fact]
    public void Janggi_PalaceDiagonals_CarryTheGeneralGuardsAndChariots()
    {
        var rules = new JanggiRules();
        var b = JanggiKings(P(9, 3));
        b.MakeMove(P(9, 5), Player.X, PieceType.Advisor);
        Assert.Contains(P(8, 4), rules.GetValidDestinations(b, P(9, 3), Player.X)); // corner → centre
        Assert.Contains(P(8, 4), rules.GetValidDestinations(b, P(9, 5), Player.X));

        // A chariot in the corner of Han's palace runs down the diagonal through the centre.
        var c = JanggiKings(P(8, 4), P(2, 4));
        c.MakeMove(P(0, 3), Player.X, PieceType.Rook);
        c.MakeMove(P(1, 4), Player.O, PieceType.Advisor);
        var dests = rules.GetValidDestinations(c, P(0, 3), Player.X);
        Assert.Contains(P(1, 4), dests);                // takes the guard on the centre…
        Assert.DoesNotContain(P(2, 5), dests);          // …but can't pass it
        c.UndoMove(P(1, 4));
        dests = rules.GetValidDestinations(c, P(0, 3), Player.X);
        Assert.Contains(P(1, 4), dests);
        Assert.Contains(P(2, 5), dests);
    }

    [Fact]
    public void Janggi_SoldierMovesSideways_FromTheStart_AndDiagonallyInThePalace()
    {
        var rules = new JanggiRules();
        var b = JanggiKings(oKing: P(0, 4));
        b.MakeMove(P(6, 2), Player.X, PieceType.Pawn);
        Assert.Equal([P(5, 2), P(6, 1), P(6, 3)], rules.GetValidDestinations(b, P(6, 2), Player.X).OrderBy(d => d));
        b.MakeMove(P(2, 3), Player.X, PieceType.Pawn); // bottom corner of Han's palace
        Assert.Contains(P(1, 4), rules.GetValidDestinations(b, P(2, 3), Player.X));
    }

    [Fact]
    public void Janggi_FacingGenerals_AreAllowed()
    {
        var rules = new JanggiRules();
        var b = JanggiKings(P(8, 3), P(1, 4));
        Assert.Contains(P(8, 4), rules.GetValidDestinations(b, P(8, 3), Player.X));
    }

    [Fact]
    public void Janggi_TwoPasses_EndTheGame_OnPoints_WithHansBonus()
    {
        var rules = new JanggiRules();
        var b = JanggiKings();
        b.MakeMove(P(6, 0), Player.X, PieceType.Pawn);
        b.MakeMove(P(3, 0), Player.O, PieceType.Pawn);
        var positions = new List<Board> { b.Clone() };
        Assert.Single(rules.GetActions(b, Player.X));
        rules.ExecuteMove(b, PalaceChessRules.PassFrom, 0, Player.X);
        positions.Add(b.Clone());
        Assert.Null(rules.CheckHistory(positions, Player.O));
        rules.ExecuteMove(b, PalaceChessRules.PassFrom, 0, Player.O);
        positions.Add(b.Clone());
        Assert.Equal((GameResult.OWins, "Both sides passed: Cho 2 points, Han 3.5"), rules.CheckHistory(positions, Player.X));
    }

    [Fact]
    public void Janggi_NoPassing_WhileInCheck()
    {
        var rules = new JanggiRules();
        var b = JanggiKings();
        b.MakeMove(P(5, 4), Player.O, PieceType.Rook);
        Assert.True(rules.IsInCheck(b, Player.X));
        Assert.Empty(rules.GetActions(b, Player.X));
        Assert.Empty(rules.GetValidDestinations(b, PalaceChessRules.PassFrom, Player.X));
    }

    [Fact]
    public void Janggi_StartPosition_HasLegalMovesForBothSides_AndHardAnswersQuickly()
    {
        var rules = new JanggiRules(new Random(4));
        for (int v = 0; v < JanggiRules.Setups.Count; v++)
        {
            var b = Start(rules, v);
            Assert.NotEmpty(rules.GetAvailableMoves(b, Player.X));
            Assert.NotEmpty(rules.GetAvailableMoves(b, Player.O));
        }
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Assert.NotNull(rules.ChooseAiMove(Start(rules), Player.X, Difficulty.Hard));
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), $"Hard took {clock.Elapsed.TotalSeconds:0.0}s");
    }

    [Fact]
    public async Task Janggi_ComputerVsComputer_PlaysLegallyToAResult()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new JanggiRules(new Random(5))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.Janggi, GameMode.CvC, Difficulty.Easy, new BoardConfiguration(N, N) { Variant = 1 });
        for (int i = 0; i < 600 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, engine.Result);
    }

    // ── Shared ──────────────────────────────────────────────────────

    [Fact]
    public void Labels_UseTheGamesOwnNames()
    {
        Assert.Equal("e1, Red general", CellDescription.Describe(GameType.Xiangqi, P(9, 4), N, Player.X, PieceType.King));
        Assert.Equal("b3, Han cannon", CellDescription.Describe(GameType.Janggi, P(7, 1), N, Player.O, PieceType.Cannon));
        Assert.Equal(9, BoardShape.Columns(GameType.Xiangqi, N));
        Assert.Equal("帥", PalaceChess.Glyph(GameType.Xiangqi, PieceType.King, Player.X));
        Assert.Equal("漢", PalaceChess.Glyph(GameType.Janggi, PieceType.King, Player.O));
    }
}
