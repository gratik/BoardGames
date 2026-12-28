using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

/// <summary>The Royal Game of Ur (Finkel's rules).</summary>
public class UrTests
{
    private const int N = UrRules.BoardDimension;
    private static BoardConfiguration Config() => new(N, N);
    /// <summary>A throw of <paramref name="n"/> marked tips (the first n dice).</summary>
    private static int Throw(int n) => UrRules.ThrowFrom + (1 << n) - 1;
    private static int X(int step) => UrRules.CellAt(Player.X, step);
    private static int O(int step) => UrRules.CellAt(Player.O, step);

    private static (UrRules Rules, Board Board) NewGame()
    {
        var rules = new UrRules(new Random(1));
        var board = new Board(Config());
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>A board with only the given pieces on it (the rest waiting) and <paramref name="toThrow"/> to throw.</summary>
    private static Board Custom(Player toThrow, params (Player Who, int Step)[] pieces)
    {
        var board = new Board(Config());
        foreach (var p in new[] { Player.X, Player.O })
        {
            int placed = pieces.Count(q => q.Who == p);
            board.MakeMove(UrRules.StartCell(p), p, PieceType.Pawn);
            board.SetCount(UrRules.StartCell(p), UrRules.Pieces - placed);
        }
        foreach (var (who, step) in pieces)
        {
            int cell = UrRules.CellAt(who, step);
            board.MakeMove(cell, who, PieceType.Pawn);
            board.SetCount(cell, step == UrRules.OffStep ? board.GetCount(cell) + 1 : 1);
        }
        board.MakeMove(UrRules.ThrowerCell, toThrow, PieceType.Mark);
        return board;
    }

    private static void Play(UrRules rules, Board board, Player p, int throwN, int from, int to)
    {
        rules.ExecuteMove(board, Throw(throwN), UrRules.DiceCell, p);
        rules.ExecuteMove(board, from, to, p);
    }

    [Fact]
    public void TheHint_OffersANewPiece_OnlyWhenOneCanStart()
    {
        var rules = new UrRules(new Random(1));
        string Hint(Board board, int n) { rules.ExecuteMove(board, Throw(n), UrRules.DiceCell, Player.X); return rules.DescribePhase(board, Player.X)!; }
        Assert.Equal("Threw 1. Pick a piece to move 1 square.", Hint(Custom(Player.X, (Player.X, 1)), 1)); // its own piece is in the way
        Assert.Equal("Threw 2. Pick a piece to move 2 squares, or start a new one.", Hint(Custom(Player.X, (Player.X, 1)), 2));
        Assert.Equal("Threw 2. Start a new piece.", Hint(Custom(Player.X), 2));
    }

    [Fact]
    public void Board_Has20Squares_FiveRosettes_AndRoutesThatShareTheMiddleRow()
    {
        var squares = Enumerable.Range(0, N * N).Where(UrRules.IsSquare).ToList();
        Assert.Equal(20, squares.Count);
        Assert.Equal(5, squares.Count(UrRules.IsRosette));
        for (int s = 5; s <= 12; s++) Assert.Equal(X(s), O(s));
        for (int s = 1; s <= 4; s++) Assert.NotEqual(X(s), O(s));
        Assert.All(new[] { 4, 8, 14 }, s => Assert.True(UrRules.IsRosette(X(s)) && UrRules.IsRosette(O(s))));
        Assert.All(Enumerable.Range(1, 14), s => Assert.True(UrRules.IsSquare(X(s))));
        Assert.False(UrRules.IsSquare(UrRules.StartCell(Player.X)));
        Assert.False(UrRules.IsSquare(UrRules.OffCell(Player.O)));
    }

    [Fact]
    public void NewGame_SevenPiecesEach_XThrowsFirst()
    {
        var (rules, board) = NewGame();
        Assert.Equal(7, UrRules.Waiting(board, Player.X));
        Assert.Equal(7, UrRules.Waiting(board, Player.O));
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
        Assert.Equal("Throw the four dice: count the marked tips.", rules.DescribePhase(board, Player.X));
    }

    [Fact]
    public void AThrow_ScoresItsMarkedTips_AndAPieceStartsOnThatSquare()
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, UrRules.ThrowFrom + 0b1010, UrRules.DiceCell, Player.X); // two marked tips
        Assert.Equal(2, UrRules.ThrowInHand(board, Player.X));
        Assert.Equal([UrRules.StartCell(Player.X)], rules.GetAvailableMoves(board, Player.X));
        Assert.Equal([X(2)], rules.GetValidDestinations(board, UrRules.StartCell(Player.X), Player.X));
        Assert.Equal("Threw 2. Start a new piece.", rules.DescribePhase(board, Player.X));
        rules.ExecuteMove(board, UrRules.StartCell(Player.X), X(2), Player.X);
        Assert.Equal(6, UrRules.Waiting(board, Player.X));
        Assert.Equal(Player.X, board[X(2)]);
        Assert.Equal(Player.O, UrRules.Thrower(board));
    }

    [Fact]
    public void ThrowingZero_PassesTheTurn()
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, UrRules.ThrowFrom, UrRules.DiceCell, Player.X);
        Assert.Equal(Player.O, UrRules.Thrower(board));
        Assert.Empty(rules.GetAvailableMoves(board, Player.X));
        Assert.Equal("Threw 0", rules.Describe(board, board, UrRules.ThrowFrom, UrRules.DiceCell, Player.X));
    }

    [Fact]
    public void YouCantLandOnYourOwnPiece_SoABlockedThrowPasses()
    {
        var rules = new UrRules(new Random(1));
        var board = Custom(Player.X, (Player.X, 1), (Player.X, 2));
        // Every waiting piece and the piece on 1 would land on a piece of X's; only 2 → 3 is open.
        rules.ExecuteMove(board, Throw(1), UrRules.DiceCell, Player.X);
        Assert.Equal([X(2)], rules.GetAvailableMoves(board, Player.X));

        board = Custom(Player.X, (Player.X, 4), (Player.X, 8), (Player.X, 12));
        rules.ExecuteMove(board, Throw(4), UrRules.DiceCell, Player.X); // each lands on another X piece, or 12 + 4 overshoots
        Assert.Equal(Player.O, UrRules.Thrower(board));
    }

    [Fact]
    public void LandingOnAnOpponent_InTheMiddleRow_SendsItBack()
    {
        var rules = new UrRules(new Random(1));
        var board = Custom(Player.X, (Player.X, 5), (Player.O, 7));
        Play(rules, board, Player.X, 2, X(5), X(7));
        Assert.Equal(Player.X, board[X(7)]);
        Assert.Equal(UrRules.Pieces, UrRules.Waiting(board, Player.O));
        Assert.Equal(Player.O, UrRules.Thrower(board));
    }

    [Fact]
    public void TheMiddleRosette_IsSafe()
    {
        var rules = new UrRules(new Random(1));
        var board = Custom(Player.X, (Player.X, 6), (Player.O, 8));
        rules.ExecuteMove(board, Throw(2), UrRules.DiceCell, Player.X);
        Assert.DoesNotContain(X(6), rules.GetAvailableMoves(board, Player.X));
    }

    [Fact]
    public void ARosette_GivesAnotherThrow()
    {
        var rules = new UrRules(new Random(1));
        var board = Custom(Player.X, (Player.X, 1));
        Play(rules, board, Player.X, 3, X(1), X(4));
        Assert.Equal(Player.X, UrRules.Thrower(board));
        Assert.Equal("Rosette: throw again.", rules.DescribePhase(board, Player.X));
        Play(rules, board, Player.X, 1, X(4), X(5));
        Assert.Equal(Player.O, UrRules.Thrower(board));
    }

    [Fact]
    public void BearingOff_NeedsTheExactThrow_AndSevenOffWins()
    {
        var rules = new UrRules(new Random(1));
        var board = Custom(Player.X, (Player.X, 12), (Player.X, 15), (Player.X, 15), (Player.X, 15), (Player.X, 15), (Player.X, 15), (Player.X, 15));
        Assert.Equal(0, UrRules.Waiting(board, Player.X));
        rules.ExecuteMove(board, Throw(4), UrRules.DiceCell, Player.X); // 12 + 4 overshoots
        Assert.Equal(Player.O, UrRules.Thrower(board));

        board = Custom(Player.X, (Player.X, 12), (Player.X, 15), (Player.X, 15), (Player.X, 15), (Player.X, 15), (Player.X, 15), (Player.X, 15));
        var before = board.Clone();
        Play(rules, board, Player.X, 3, X(12), UrRules.OffCell(Player.X));
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Equal(7, UrRules.Off(board, Player.X));
    }

    [Fact]
    public void Notation_NamesThrowsStartsCapturesRosettesAndBearingOff()
    {
        var rules = new UrRules(new Random(1));
        var board = Custom(Player.X, (Player.X, 5), (Player.O, 7), (Player.X, 12));
        rules.ExecuteMove(board, Throw(2), UrRules.DiceCell, Player.X);
        Assert.Equal("Start → 2", rules.Describe(board, board, UrRules.StartCell(Player.X), X(2), Player.X));
        Assert.Equal("5 → 7 ×", rules.Describe(board, board, X(5), X(7), Player.X));
        Assert.Equal("12 → 14, rosette", rules.Describe(board, board, X(12), X(14), Player.X));
        Assert.Equal("Threw 3", rules.Describe(board, board, Throw(3), UrRules.DiceCell, Player.X));

        board = Custom(Player.X, (Player.X, 13));
        rules.ExecuteMove(board, Throw(2), UrRules.DiceCell, Player.X);
        Assert.Equal("13 → off", rules.Describe(board, board, X(13), UrRules.OffCell(Player.X), Player.X));
    }

    [Fact]
    public async Task Engine_Computers_PlayToAWin_AndReplayTheSame()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new UrRules(new Random(3))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.Ur, GameMode.CvC, Difficulty.Medium, Config());
        for (int i = 0; i < 4000 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, engine.Result);

        var final = engine.Board.Clone();
        await engine.RestoreGame(GameType.Ur, GameMode.CvC, Difficulty.Medium, Config(), engine.MoveHistory.ToList());
        Assert.Equal(Enumerable.Range(0, N * N).Select(final.GetCount), Enumerable.Range(0, N * N).Select(engine.Board.GetCount));
        Assert.Equal(Enumerable.Range(0, N * N).Select(i => final[i]), Enumerable.Range(0, N * N).Select(i => engine.Board[i]));
    }

    [Fact]
    public void HardComputer_BeatsRandomPlay()
    {
        int hardWins = 0;
        const int games = 40;
        for (int game = 0; game < games; game++)
        {
            var rules = new UrRules(new Random(game));
            var board = new Board(Config());
            rules.InitializeBoard(board);
            var hard = game % 2 == 0 ? Player.X : Player.O;
            for (int i = 0; i < 4000 && rules.CheckResult(board) == GameResult.InProgress; i++)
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
    public void Catalog_ListsUr_OnThreeColumns()
    {
        var game = GameCatalog.Get(GameType.Ur);
        Assert.Equal("Royal Game of Ur", game.Name);
        Assert.Equal(3, BoardShape.Columns(GameType.Ur, N));
    }
}
