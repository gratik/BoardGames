using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

public class ShogiTests
{
    private const int S = ShogiRules.Size;
    private const Player Black = Player.X, White = Player.O;

    /// <summary>A square by its shogi name: file 9–1 from Black's left, rank a–i from White's side ("7g").</summary>
    private static int At(string name) => (name[1] - 'a' + 1) * S + (9 - (name[0] - '0')) + 1;

    private static (ShogiRules Rules, Board Board) NewGame()
    {
        var rules = new ShogiRules(new Random(1));
        var board = new Board(new BoardConfiguration(S, S));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static (ShogiRules Rules, Board Board) Empty()
    {
        var rules = new ShogiRules(new Random(1));
        return (rules, new Board(new BoardConfiguration(S, S)));
    }

    private static void Put(Board board, string sq, Player p, PieceType piece, bool promoted = false)
    {
        board.MakeMove(At(sq), p, piece);
        if (promoted) board.SetCount(At(sq), 1);
    }

    private static void Hand(Board board, Player p, int kind, int n)
    {
        int cell = ShogiRules.HandCell(p, kind);
        board.MakeMove(cell, p, ShogiRules.PieceOf(kind));
        board.SetCount(cell, n);
    }

    [Fact]
    public void NewGame_SetsUpBothCamps()
    {
        var (rules, board) = NewGame();
        Assert.Equal(PieceType.King, board.GetPiece(At("5i")));
        Assert.Equal(Black, board[At("5i")]);
        Assert.Equal(PieceType.Rook, board.GetPiece(At("2h")));
        Assert.Equal(PieceType.Bishop, board.GetPiece(At("8h")));
        Assert.Equal(PieceType.Rook, board.GetPiece(At("8b")));
        Assert.Equal(White, board[At("8b")]);
        Assert.Equal(PieceType.Lance, board.GetPiece(At("1a")));
        Assert.Equal(20, Enumerable.Range(0, S * S).Count(i => board[i] == Black));
        Assert.Equal(30, rules.GetAvailableMoves(board, Black).Sum(f => rules.GetValidDestinations(board, f, Black).Count));
    }

    [Fact]
    public void ACapture_GoesToTheCaptorsHand_AndCanBeDropped()
    {
        var (rules, board) = Empty();
        Put(board, "5i", Black, PieceType.King);
        Put(board, "5a", White, PieceType.King);
        Put(board, "5e", Black, PieceType.Rook);
        Put(board, "5c", White, PieceType.Silver, promoted: true);
        rules.ExecuteMove(board, At("5e"), At("5c"), Black); // takes a promoted silver: it returns as a plain silver
        rules.ExecuteMove(board, ShogiRules.DeclineFrom, 0, Black); // the rook entered the zone: keep it unpromoted
        Assert.Equal(0, board.GetCount(At("5c")));
        int hand = ShogiRules.HandCell(Black, ShogiRules.S);
        Assert.Equal(Black, board[hand]);
        Assert.Equal(1, board.GetCount(hand));
        Assert.Contains(hand, rules.GetAvailableMoves(board, Black));

        // White moves, then Black drops the silver anywhere empty.
        rules.ExecuteMove(board, At("5a"), At("4a"), White);
        Assert.Contains(At("9e"), rules.GetValidDestinations(board, hand, Black));
        rules.ExecuteMove(board, hand, At("9e"), Black);
        Assert.Equal(PieceType.Silver, board.GetPiece(At("9e")));
        Assert.Equal(Player.None, board[hand]);
    }

    [Fact]
    public void Drops_NoSecondPawnOnAFile_NorPiecesThatCouldNeverMove()
    {
        var (rules, board) = Empty();
        Put(board, "5i", Black, PieceType.King);
        Put(board, "1a", White, PieceType.King);
        Put(board, "7g", Black, PieceType.Pawn);
        Hand(board, Black, ShogiRules.P, 1);
        Hand(board, Black, ShogiRules.N, 1);
        var pawnDrops = rules.GetValidDestinations(board, ShogiRules.HandCell(Black, ShogiRules.P), Black);
        Assert.DoesNotContain(At("7e"), pawnDrops);  // nifu
        Assert.DoesNotContain(At("3a"), pawnDrops);  // last rank
        Assert.Contains(At("3b"), pawnDrops);
        var knightDrops = rules.GetValidDestinations(board, ShogiRules.HandCell(Black, ShogiRules.N), Black);
        Assert.DoesNotContain(At("3b"), knightDrops); // second rank: no move left
        Assert.Contains(At("3c"), knightDrops);
    }

    [Fact]
    public void APawnDropThatMates_IsNotAllowed()
    {
        var (rules, board) = Empty();
        Put(board, "1a", White, PieceType.King);
        Put(board, "2a", White, PieceType.Lance);
        Put(board, "2b", White, PieceType.Lance);
        Put(board, "1c", Black, PieceType.Gold); // guards 1b
        Put(board, "5i", Black, PieceType.King);
        Hand(board, Black, ShogiRules.P, 1);
        var drops = rules.GetValidDestinations(board, ShogiRules.HandCell(Black, ShogiRules.P), Black);
        Assert.DoesNotContain(At("1b"), drops);
    }

    [Fact]
    public void Promotion_IsForcedOnTheLastRank_AndOtherwiseAsked()
    {
        var (rules, board) = Empty();
        Put(board, "5i", Black, PieceType.King);
        Put(board, "9a", White, PieceType.King);
        Put(board, "1b", Black, PieceType.Pawn);
        rules.ExecuteMove(board, At("1b"), At("1a"), Black);
        Assert.Equal(1, board.GetCount(At("1a"))); // a pawn on the last rank must promote
        Assert.Equal(0, board.GetCount(ShogiRules.PendingCell));

        rules.ExecuteMove(board, At("9a"), At("9b"), White);
        Put(board, "3e", Black, PieceType.Silver);
        rules.ExecuteMove(board, At("3e"), At("3d"), Black); // not into the zone: nothing to choose
        Assert.Empty(rules.GetActions(board, Black));
        rules.ExecuteMove(board, At("9b"), At("9a"), White);
        rules.ExecuteMove(board, At("3d"), At("3c"), Black); // into the zone: optional
        Assert.Equal(new[] { "Promote", "Don't promote" }, rules.GetActions(board, Black).Select(a => a.Label));
        Assert.Empty(rules.GetAvailableMoves(board, White)); // White waits for the choice
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board, White));
        rules.ExecuteMove(board, ShogiRules.PromoteFrom, 0, Black);
        Assert.Equal(1, board.GetCount(At("3c")));
        Assert.Empty(rules.GetActions(board, Black));
        Assert.NotEmpty(rules.GetAvailableMoves(board, White));
    }

    [Fact]
    public void Checkmate_Wins()
    {
        var (rules, board) = Empty();
        Put(board, "5a", White, PieceType.King);
        Put(board, "5c", Black, PieceType.Pawn);
        Put(board, "5i", Black, PieceType.King);
        Hand(board, Black, ShogiRules.G, 1);
        rules.ExecuteMove(board, ShogiRules.HandCell(Black, ShogiRules.G), At("5b"), Black); // head gold, guarded by the pawn
        Assert.True(rules.IsInCheck(board, White));
        Assert.Equal(GameResult.XWins, rules.CheckResult(board, White));
    }

    [Fact]
    public void Pins_AreRespected()
    {
        var (rules, board) = Empty();
        Put(board, "5i", Black, PieceType.King);
        Put(board, "5g", Black, PieceType.Silver);
        Put(board, "5a", White, PieceType.Rook);
        Put(board, "1a", White, PieceType.King);
        var moves = rules.GetValidDestinations(board, At("5g"), Black);
        Assert.Equal(new[] { At("5f") }, moves); // only along the rook's file
    }

    [Fact]
    public void TheComputer_FindsMateInOne()
    {
        var (rules, board) = Empty();
        Put(board, "5a", White, PieceType.King);
        Put(board, "5c", Black, PieceType.Pawn);
        Put(board, "5i", Black, PieceType.King);
        Put(board, "9i", White, PieceType.Lance);
        Hand(board, Black, ShogiRules.G, 1);
        foreach (var level in new[] { Difficulty.Medium, Difficulty.Hard })
        {
            int m = rules.ChooseAiMove(board, Black, level)!.Value;
            Assert.Equal(ShogiRules.HandCell(Black, ShogiRules.G), m / 10000 - 1);
            Assert.Equal(At("5b"), m % 10000);
        }
    }

    [Fact]
    public void Notation()
    {
        var (rules, board) = NewGame();
        var before = board.Clone();
        rules.ExecuteMove(board, At("7g"), At("7f"), Black);
        Assert.Equal("P7g-7f", rules.Describe(before, board, At("7g"), At("7f"), Black));
        int hand = ShogiRules.HandCell(Black, ShogiRules.P);
        Assert.Equal("P*5e", rules.Describe(board, board, hand, At("5e"), Black));
    }

    [Fact]
    public async Task Engine_Computers_PlayLegalGames_AndReplayTheSame()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new ShogiRules(new Random(5))], Mock.Of<ILogger<GameEngine>>());
        var config = new BoardConfiguration(S, S);
        await engine.StartGame(GameType.Shogi, GameMode.CvC, Difficulty.Easy, config);
        for (int i = 0; i < 120 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();
        Assert.True(engine.MoveHistory.Count >= 40);

        var final = engine.Board.Clone();
        await engine.RestoreGame(GameType.Shogi, GameMode.CvC, Difficulty.Easy, config, engine.MoveHistory.ToList());
        Assert.Equal(final.Cells, engine.Board.Cells);
    }

    [Fact]
    public void CellLabels()
    {
        var (_, board) = NewGame();
        Assert.Equal("5i, Black king", CellDescription.Describe(GameType.Shogi, At("5i"), S, Black, PieceType.King));
        Assert.Equal("3c, Black dragon", CellDescription.Describe(GameType.Shogi, At("3c"), S, Black, PieceType.Rook, 1));
        Assert.Equal("White's hand, 2 pawns", CellDescription.Describe(GameType.Shogi, ShogiRules.HandCell(White, ShogiRules.P), S, White, PieceType.Pawn, 2));
        Assert.Equal("Black's hand, no golds", CellDescription.Describe(GameType.Shogi, ShogiRules.HandCell(Black, ShogiRules.G), S, Player.None, PieceType.None));
        Assert.Equal("Off the board", CellDescription.Describe(GameType.Shogi, 10, S, Player.None, PieceType.None));
    }

    /// <summary>Black's king on 5a with nine golds and pawns round it, a rook and a bishop, and pawns in hand.</summary>
    private static (ShogiRules Rules, Board Board) Entered(int pawnsInHand)
    {
        var (rules, board) = Empty();
        Put(board, "5a", Black, PieceType.King);
        Put(board, "5i", White, PieceType.King);
        Put(board, "9b", Black, PieceType.Rook, promoted: true);
        Put(board, "8b", Black, PieceType.Bishop);
        foreach (var sq in new[] { "9c", "8c", "7c", "6c", "4c", "3c", "2c", "1c" }) Put(board, sq, Black, PieceType.Pawn, promoted: true);
        Hand(board, Black, ShogiRules.P, pawnsInHand);
        return (rules, board);
    }

    [Fact]
    public void AKingThatHasEntered_WinsByDeclaring_WithEnoughPoints()
    {
        var (rules, board) = Entered(10); // 5 + 5 + 8 + 10 = 28
        Assert.Equal((true, 10, 28), ShogiRules.EnteringKing(board, Black));
        Assert.Contains(rules.GetActions(board, Black), a => a.From == ShogiRules.DeclareFrom);
        Assert.Equal((ShogiRules.DeclareFrom + 1) * 10000, rules.ChooseAiMove(board, Black, Difficulty.Medium));

        rules.ExecuteMove(board, ShogiRules.DeclareFrom, 0, Black);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board, White));
        Assert.Equal(GameResult.XWins, rules.CheckHistory([board], White)!.Value.Result);
        Assert.Empty(rules.GetAvailableMoves(board, White));
    }

    [Fact]
    public void Declaring_NeedsThePoints_AndAKingNotInCheck()
    {
        var (rules, board) = Entered(9); // one short for Black
        Assert.Empty(rules.GetActions(board, Black));
        Assert.Throws<InvalidOperationException>(() => rules.ExecuteMove(board, ShogiRules.DeclareFrom, 0, Black));

        (rules, board) = Entered(10);
        Put(board, "5e", White, PieceType.Rook);
        Assert.True(rules.IsInCheck(board, Black));
        Assert.Empty(rules.GetActions(board, Black));
    }
}
