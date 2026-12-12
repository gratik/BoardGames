using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

/// <summary>Senet (Kendall's rules).</summary>
public class SenetTests
{
    private const int N = SenetRules.BoardDimension;
    private static BoardConfiguration Config() => new(N, N);
    /// <summary>A throw scoring <paramref name="n"/> (1–4 white sides up; 5 = none).</summary>
    private static int Throw(int n) => SenetRules.ThrowFrom + (n == 5 ? 0 : (1 << n) - 1);
    private static int C(int square) => SenetRules.CellOf(square);

    private static (SenetRules Rules, Board Board) NewGame()
    {
        var rules = new SenetRules(new Random(1));
        var board = new Board(Config());
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>A board with only the given pieces (square 31 = borne off) and <paramref name="toThrow"/> to throw.</summary>
    private static Board Custom(Player toThrow, params (Player Who, int Square)[] pieces)
    {
        var board = new Board(Config());
        foreach (var (who, square) in pieces)
        {
            if (square == SenetRules.OffSquare)
            {
                board.MakeMove(SenetRules.OffCell(who), who, PieceType.Pawn);
                board.SetCount(SenetRules.OffCell(who), board.GetCount(SenetRules.OffCell(who)) + 1);
            }
            else board.MakeMove(C(square), who, PieceType.Pawn);
        }
        board.MakeMove(SenetRules.ThrowerCell, toThrow, PieceType.Mark);
        return board;
    }

    private static int[] Squares(Board b, Player p) => [.. SenetRules.SquaresOf(b, p)];

    private static void Play(SenetRules rules, Board board, Player p, int n, int from, int to)
    {
        rules.ExecuteMove(board, Throw(n), SenetRules.SticksCell, p);
        rules.ExecuteMove(board, C(from), to == SenetRules.OffSquare ? SenetRules.OffCell(p) : C(to), p);
    }

    [Fact]
    public void Squares_SnakeAcrossThreeRowsOfTen()
    {
        Assert.Equal(30, Enumerable.Range(0, N * N).Count(i => SenetRules.SquareAt(i) is >= 1 and <= 30));
        Assert.All(Enumerable.Range(1, 30), s => Assert.Equal(s, SenetRules.SquareAt(C(s))));
        // 10 and 11 sit side by side where the path turns; so do 20 and 21.
        Assert.Equal(C(10) / N, C(11) / N);
        Assert.Equal(C(20) / N, C(21) / N);
        Assert.Equal(4, BoardShape.Columns(GameType.Senet, N)); // the three rows, and the borne-off piles
    }

    [Fact]
    public void Sticks_ScoreWhiteSidesUp_OrFiveForNone()
    {
        Assert.Equal(5, SenetRules.Score(0));
        Assert.Equal(1, SenetRules.Score(0b0100));
        Assert.Equal(4, SenetRules.Score(0b1111));
        Assert.True(SenetRules.ThrowAgainFor(1) && SenetRules.ThrowAgainFor(4) && SenetRules.ThrowAgainFor(5));
        Assert.False(SenetRules.ThrowAgainFor(2) || SenetRules.ThrowAgainFor(3));
    }

    [Fact]
    public void NewGame_PiecesAlternateOnTheFirstTenSquares()
    {
        var (rules, board) = NewGame();
        Assert.Equal([1, 3, 5, 7, 9], Squares(board, Player.X));
        Assert.Equal([2, 4, 6, 8, 10], Squares(board, Player.O));
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X));
        Assert.Equal("Throw the four sticks: count the white sides up; none up scores 5.", rules.DescribePhase(board, Player.X));
    }

    [Fact]
    public void LandingOnALoneOpponent_SwapsThem()
    {
        var rules = new SenetRules(new Random(1));
        var board = Custom(Player.X, (Player.X, 9), (Player.O, 12), (Player.O, 20));
        Play(rules, board, Player.X, 3, 9, 12);
        Assert.Equal([12], Squares(board, Player.X));
        Assert.Equal([9, 20], Squares(board, Player.O));
        Assert.Equal(Player.O, SenetRules.Thrower(board)); // a 3 passes the sticks
    }

    [Fact]
    public void AGuardedPair_CantBeAttacked_NorYourOwnPieceLandedOn()
    {
        var rules = new SenetRules(new Random(1));
        var board = Custom(Player.X, (Player.X, 9), (Player.X, 10), (Player.O, 11), (Player.O, 12));
        rules.ExecuteMove(board, Throw(2), SenetRules.SticksCell, Player.X);
        // 9 → 11 lands on a guarded piece; 10 → 12 too. Nothing goes forward, so a piece moves back.
        var moves = SenetRules.LegalMoves(board, Player.X);
        Assert.All(moves, m => Assert.True(m.Back));
        Assert.Equal([7, 8], moves.Select(m => m.To).Order());
        Assert.Equal("Threw 2. No piece can move forward, so move one back 2 squares.", rules.DescribePhase(board, Player.X));
    }

    [Fact]
    public void ThreeInARow_CantBePassed()
    {
        var rules = new SenetRules(new Random(1));
        var board = Custom(Player.X, (Player.X, 4), (Player.O, 5), (Player.O, 6), (Player.O, 7), (Player.X, 20));
        rules.ExecuteMove(board, Throw(4), SenetRules.SticksCell, Player.X);
        Assert.DoesNotContain(SenetRules.LegalMoves(board, Player.X), m => m.From == 4);
    }

    [Fact]
    public void EveryPiece_StopsOnTheHouseOfBeauty()
    {
        var rules = new SenetRules(new Random(1));
        var board = Custom(Player.X, (Player.X, 24), (Player.O, 2));
        rules.ExecuteMove(board, Throw(3), SenetRules.SticksCell, Player.X);
        Assert.DoesNotContain(SenetRules.LegalMoves(board, Player.X), m => m.From == 24 && !m.Back);
        board = Custom(Player.X, (Player.X, 24), (Player.O, 2));
        Play(rules, board, Player.X, 2, 24, 26);
        Assert.Equal([26], Squares(board, Player.X));
    }

    [Fact]
    public void TheHouseOfWater_WashesAPieceBackToFifteen_OrTheFirstFreeSquareBefore()
    {
        var rules = new SenetRules(new Random(1));
        var board = Custom(Player.X, (Player.X, 26), (Player.O, 2));
        Play(rules, board, Player.X, 1, 26, 27);
        Assert.Equal([15], Squares(board, Player.X));
        Assert.Equal(Player.X, SenetRules.Thrower(board)); // a 1 throws again

        board = Custom(Player.X, (Player.X, 26), (Player.O, 15), (Player.X, 14), (Player.O, 2));
        var before = board.Clone();
        Play(rules, board, Player.X, 1, 26, 27);
        Assert.Equal([13, 14], Squares(board, Player.X));
        before.MakeMove(SenetRules.SticksCell, Player.X, PieceType.Hit);
        before.SetCount(SenetRules.SticksCell, 0b0001 + 1);
        before.UndoMove(SenetRules.ThrowerCell);
        Assert.Equal("26 → 27 → 13", rules.Describe(before, board, C(26), C(27), Player.X));
    }

    [Fact]
    public void BearingOff_NeedsTheExactThrow_AndFiveOffWins()
    {
        var rules = new SenetRules(new Random(1));
        var board = Custom(Player.X, (Player.X, 28), (Player.X, 31), (Player.X, 31), (Player.X, 31), (Player.X, 31), (Player.O, 2));
        rules.ExecuteMove(board, Throw(2), SenetRules.SticksCell, Player.X);
        Assert.DoesNotContain(SenetRules.LegalMoves(board, Player.X), m => m.To == SenetRules.OffSquare);

        board = Custom(Player.X, (Player.X, 28), (Player.X, 31), (Player.X, 31), (Player.X, 31), (Player.X, 31), (Player.O, 2));
        Play(rules, board, Player.X, 3, 28, SenetRules.OffSquare);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Equal(5, SenetRules.Off(board, Player.X));
    }

    [Fact]
    public void SafeHouses_CantBeAttacked()
    {
        var rules = new SenetRules(new Random(1));
        var board = Custom(Player.X, (Player.X, 26), (Player.O, 29));
        rules.ExecuteMove(board, Throw(3), SenetRules.SticksCell, Player.X);
        Assert.DoesNotContain(SenetRules.LegalMoves(board, Player.X), m => m.To == 29);
    }

    [Fact]
    public void Notation_NamesThrowsMovesSwapsAndBearingOff()
    {
        var rules = new SenetRules(new Random(1));
        var board = Custom(Player.X, (Player.X, 9), (Player.O, 12), (Player.X, 26));
        rules.ExecuteMove(board, Throw(3), SenetRules.SticksCell, Player.X);
        Assert.Equal("9 → 12 ⇄", rules.Describe(board, board, C(9), C(12), Player.X));
        Assert.Equal("26 → 29", rules.Describe(board, board, C(26), C(29), Player.X));
        Assert.Equal("Threw 5", rules.Describe(board, board, Throw(5), SenetRules.SticksCell, Player.X));
        board = Custom(Player.X, (Player.X, 26));
        rules.ExecuteMove(board, Throw(5), SenetRules.SticksCell, Player.X);
        Assert.Equal("26 → off", rules.Describe(board, board, C(26), SenetRules.OffCell(Player.X), Player.X));
    }

    [Fact]
    public async Task Engine_Computers_PlayToAWin_AndReplayTheSame()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new SenetRules(new Random(5))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.Senet, GameMode.CvC, Difficulty.Medium, Config());
        for (int i = 0; i < 6000 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, engine.Result);

        var final = engine.Board.Clone();
        await engine.RestoreGame(GameType.Senet, GameMode.CvC, Difficulty.Medium, Config(), engine.MoveHistory.ToList());
        Assert.Equal(Enumerable.Range(0, N * N).Select(i => final[i]), Enumerable.Range(0, N * N).Select(i => engine.Board[i]));
        Assert.Equal(Enumerable.Range(0, N * N).Select(final.GetCount), Enumerable.Range(0, N * N).Select(engine.Board.GetCount));
    }

    [Fact]
    public void HardComputer_BeatsRandomPlay()
    {
        int hardWins = 0;
        const int games = 40;
        for (int game = 0; game < games; game++)
        {
            var rules = new SenetRules(new Random(game));
            var board = new Board(Config());
            rules.InitializeBoard(board);
            var hard = game % 2 == 0 ? Player.X : Player.O;
            for (int i = 0; i < 6000 && rules.CheckResult(board) == GameResult.InProgress; i++)
            {
                var toMove = new[] { Player.X, Player.O }.First(p => rules.GetAvailableMoves(board, p).Count > 0);
                int m = rules.ChooseAiMove(board, toMove, toMove == hard ? Difficulty.Hard : Difficulty.Easy)!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, toMove);
            }
            if (rules.CheckResult(board) == hard.WinFor()) hardWins++;
        }
        Assert.True(hardWins >= games * 3 / 4, $"Hard won {hardWins} of {games}");
    }

    [Fact]
    public void CellLabels_NameSquaresHousesAndPiles()
    {
        Assert.Equal("Square 26, House of Beauty, X", CellDescription.Describe(GameType.Senet, C(26), N, Player.X, PieceType.Pawn));
        Assert.Equal("Square 3, empty", CellDescription.Describe(GameType.Senet, C(3), N, Player.None, PieceType.None));
        Assert.Equal("O's pieces borne off, 2 pieces", CellDescription.Describe(GameType.Senet, SenetRules.OffCell(Player.O), N, Player.O, PieceType.Pawn, 2));
        Assert.Equal("Not in play", CellDescription.Describe(GameType.Senet, 3, N, Player.None, PieceType.None));
        Assert.Equal("Throwing sticks, X threw 5", CellDescription.Describe(GameType.Senet, SenetRules.SticksCell, N, Player.X, PieceType.Hit, 1));
    }
}
