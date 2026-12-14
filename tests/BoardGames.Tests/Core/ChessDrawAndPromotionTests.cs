using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

public class ChessDrawAndPromotionTests
{
    private static readonly BoardConfiguration Config = new(8, 8);

    /// <summary>Chess square name to cell index ("e2" → 52).</summary>
    private static int Sq(string s) => (8 - (s[1] - '0')) * 8 + (s[0] - 'a');

    /// <summary>An empty board with the given pieces, all marked as having moved.</summary>
    private static Board Position(params (string Square, Player Owner, PieceType Piece)[] pieces)
    {
        var board = new Board(Config);
        foreach (var (square, owner, piece) in pieces)
        {
            board.MakeMove(Sq(square), owner, piece);
            board.SetCount(Sq(square), 1);
        }
        return board;
    }

    private static GameEngine CreateEngine()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        return new GameEngine(ai, [new TicTacToeRules(), new ChessRules()], Mock.Of<ILogger<GameEngine>>());
    }

    // ── Medium computer ─────────────────────────────────────────────

    [Fact]
    public void Medium_TakesAFreeQueen_ButNotADefendedPawn()
    {
        // Medium looks one reply ahead on material. It used to be the generic Medium: mate in one,
        // otherwise any move at random (found by the computer-vs-computer checker).
        for (int seed = 0; seed < 10; seed++)
        {
            var rules = new ChessRules(new Random(seed));
            var free = Position(("d1", Player.X, PieceType.Queen), ("e1", Player.X, PieceType.King),
                                ("d5", Player.O, PieceType.Queen), ("h8", Player.O, PieceType.King));
            Assert.Equal((Sq("d1") + 1) * 10000 + Sq("d5"), rules.ChooseAiMove(free, Player.X, Difficulty.Medium));

            var defended = Position(("d1", Player.X, PieceType.Queen), ("e1", Player.X, PieceType.King),
                                    ("d5", Player.O, PieceType.Pawn), ("e6", Player.O, PieceType.Pawn), ("h8", Player.O, PieceType.King));
            Assert.NotEqual((Sq("d1") + 1) * 10000 + Sq("d5"), rules.ChooseAiMove(defended, Player.X, Difficulty.Medium));
        }
    }

    [Fact]
    public void EasyAndHard_KeepTheGenericComputers()
    {
        var board = new Board(Config);
        var rules = new ChessRules(new Random(1));
        rules.InitializeBoard(board);
        Assert.Null(rules.ChooseAiMove(board, Player.X, Difficulty.Easy));
        Assert.Null(rules.ChooseAiMove(board, Player.X, Difficulty.Hard));
    }

    // ── Promotion ───────────────────────────────────────────────────

    [Fact]
    public void PawnOnTheSeventhRank_OffersEveryPromotionPiece()
    {
        var board = Position(("a7", Player.X, PieceType.Pawn), ("e1", Player.X, PieceType.King), ("h8", Player.O, PieceType.King));

        var dests = new ChessRules().GetValidDestinations(board, Sq("a7"), Player.X);

        Assert.Equal(
            ChessRules.PromotionPieces.Select(p => ChessRules.PromotionMove(Sq("a8"), p)).Order(),
            dests.Order());
    }

    [Theory]
    [InlineData(PieceType.Queen, "a8=Q")]
    [InlineData(PieceType.Rook, "a8=R")]
    [InlineData(PieceType.Bishop, "a8=B")]
    [InlineData(PieceType.Knight, "a8=N")]
    public void Promotion_UsesTheChosenPiece(PieceType piece, string notation)
    {
        var rules = new ChessRules();
        var board = Position(("a7", Player.X, PieceType.Pawn), ("e1", Player.X, PieceType.King), ("e5", Player.O, PieceType.King));
        var before = board.Clone();
        int to = ChessRules.PromotionMove(Sq("a8"), piece);

        rules.ExecuteMove(board, Sq("a7"), to, Player.X);

        Assert.Equal(piece, board.GetPiece(Sq("a8")));
        Assert.Equal(Player.X, board[Sq("a8")]);
        Assert.Equal(notation, rules.Describe(before, board, Sq("a7"), to, Player.X));
    }

    [Fact]
    public async Task Engine_AcceptsAnUnderPromotion()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.Chess, GameMode.PvP, Difficulty.Easy, Config);
        // Race the h-pawn through: h4 g5 hxg5 Nf6 gxf6 Rg8 fxe7 Rg7 exf8=N.
        string[] moves = ["h2h4", "g7g5", "h4g5", "g8f6", "g5f6", "h8g8", "f6e7", "g8g7"];
        foreach (var m in moves) await engine.HumanMove(Sq(m[..2]), Sq(m[2..]));
        await engine.HumanMove(Sq("e7"), ChessRules.PromotionMove(Sq("f8"), PieceType.Knight));

        Assert.Equal(PieceType.Knight, engine.Board.GetPiece(Sq("f8")));
        Assert.Equal(9, engine.MoveHistory.Count);
        Assert.Equal("exf8=N", engine.MoveNotations[^1]);
    }

    // ── Draws ───────────────────────────────────────────────────────

    [Fact]
    public async Task KnightsShufflingBackAndForth_DrawsByThreefoldRepetition()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.Chess, GameMode.PvP, Difficulty.Easy, Config);
        string[] cycle = ["g1f3", "g8f6", "f3g1", "f6g8"];

        foreach (var m in cycle.Concat(cycle).Take(7)) await engine.HumanMove(Sq(m[..2]), Sq(m[2..]));
        Assert.Equal(GameResult.InProgress, engine.Result);

        await engine.HumanMove(Sq("f6"), Sq("g8")); // the starting position, for the third time
        Assert.Equal(GameResult.Draw, engine.Result);
        Assert.Equal("Threefold repetition", engine.ResultReason);
    }

    [Fact]
    public async Task Repetition_SurvivesUndoAndRestore()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.Chess, GameMode.PvP, Difficulty.Easy, Config);
        string[] cycle = ["g1f3", "g8f6", "f3g1", "f6g8"];
        foreach (var m in cycle.Concat(cycle)) await engine.HumanMove(Sq(m[..2]), Sq(m[2..]));

        await engine.RestoreGame(GameType.Chess, GameMode.PvP, Difficulty.Easy, Config, engine.MoveHistory.ToList());

        Assert.Equal(GameResult.Draw, engine.Result);
        Assert.Equal("Threefold repetition", engine.ResultReason);
    }

    [Fact]
    public void HundredQuietHalfMoves_DrawByTheFiftyMoveRule()
    {
        var rules = new ChessRules();
        var board = Position(("e1", Player.X, PieceType.King), ("a1", Player.X, PieceType.Rook), ("e8", Player.O, PieceType.King));
        // The same board stands in for 100 quiet moves; the 50-move rule is checked before repetition.
        var positions = Enumerable.Range(0, ChessRules.FiftyMoveLimit + 1).Select(_ => board.Clone()).ToList();

        Assert.Equal((GameResult.Draw, "50-move rule"), rules.CheckHistory(positions, Player.O));
    }

    [Fact]
    public void ACaptureResetsTheFiftyMoveCount()
    {
        var rules = new ChessRules();
        var withKnight = Position(("e1", Player.X, PieceType.King), ("a1", Player.X, PieceType.Rook), ("e8", Player.O, PieceType.King), ("h5", Player.O, PieceType.Knight));
        var quiet = Position(("e1", Player.X, PieceType.King), ("a1", Player.X, PieceType.Rook), ("e8", Player.O, PieceType.King));
        // 60 quiet moves, then the knight is captured, then 59 more: 119 in all, but only 59 since the capture.
        var positions = Enumerable.Repeat(withKnight, 61).Concat(Enumerable.Repeat(quiet, 59)).ToList();

        var verdict = rules.CheckHistory(positions, Player.O);

        Assert.NotEqual("50-move rule", verdict?.Reason);
        Assert.Equal("50-move rule", rules.CheckHistory(Enumerable.Repeat(withKnight, 1).Concat(Enumerable.Repeat(quiet, 101)).ToList(), Player.O)?.Reason);
    }

    [Theory]
    [InlineData(PieceType.Bishop, true)]
    [InlineData(PieceType.Knight, true)]
    [InlineData(PieceType.Rook, false)]
    [InlineData(PieceType.Queen, false)]
    [InlineData(PieceType.Pawn, false)]
    public void KingAndOnePiece_IsInsufficientOnlyForAMinorPiece(PieceType piece, bool insufficient)
    {
        var board = Position(("e1", Player.X, PieceType.King), ("d4", Player.X, piece), ("e8", Player.O, PieceType.King));
        Assert.Equal(insufficient, ChessRules.IsInsufficientMaterial(board));
    }

    [Fact]
    public void BishopsOnTheSameColour_CannotMate_ButOppositeColoursCan()
    {
        var same = Position(("e1", Player.X, PieceType.King), ("c1", Player.X, PieceType.Bishop), ("e8", Player.O, PieceType.King), ("f8", Player.O, PieceType.Bishop));
        var opposite = Position(("e1", Player.X, PieceType.King), ("c1", Player.X, PieceType.Bishop), ("e8", Player.O, PieceType.King), ("c8", Player.O, PieceType.Bishop));

        Assert.True(ChessRules.IsInsufficientMaterial(same));
        Assert.False(ChessRules.IsInsufficientMaterial(opposite));
        Assert.Equal((GameResult.Draw, "Insufficient material"), new ChessRules().CheckHistory([same], Player.O));
    }

    [Fact]
    public void CheckmateAndStalemate_ComeWithAReason()
    {
        var rules = new ChessRules();
        // Back-rank mate: rook on a8, black king h8 boxed in by its own pawns.
        var mate = Position(("a8", Player.X, PieceType.Rook), ("g1", Player.X, PieceType.King),
            ("h8", Player.O, PieceType.King), ("g7", Player.O, PieceType.Pawn), ("h7", Player.O, PieceType.Pawn));
        // Black king a8, white queen b6: no legal move but not in check.
        var stalemate = Position(("b6", Player.X, PieceType.Queen), ("g1", Player.X, PieceType.King), ("a8", Player.O, PieceType.King));

        Assert.Equal((GameResult.XWins, "Checkmate"), rules.CheckHistory([mate], Player.O));
        Assert.Equal((GameResult.Draw, "Stalemate"), rules.CheckHistory([stalemate], Player.O));
    }
}
