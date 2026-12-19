using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

/// <summary>Kolowis Awithlaknannai: Alquerque's jumping engine on a strip of triangles.</summary>
public class KolowisTests
{
    private static readonly KolowisGrid G = KolowisRules.Grid;
    private static int Top(int j) => G.At(0, 2 * j);
    private static int Mid(int j) => G.At(1, 2 * j + 1);
    private static int Bot(int j) => G.At(2, 2 * j);

    private static Board Empty(Player toMove = Player.X)
    {
        var board = new Board(new BoardConfiguration(KolowisRules.BoardDimension, KolowisRules.BoardDimension));
        board.SetCount(JumpChainRules.TurnCell, toMove == Player.O ? 1 : 0);
        return board;
    }

    private static Board With(Board board, Player p, params int[] cells)
    {
        foreach (var c in cells) board.MakeMove(c, p, PieceType.Pawn);
        return board;
    }

    [Fact]
    public void FiftyQuietMoves_GoToWhoeverHasMorePieces_OrADrawIfLevel()
    {
        var rules = new KolowisRules(new Random(1));
        var ahead = With(Empty(Player.O), Player.X, Bot(0), Bot(7));
        With(ahead, Player.O, Top(7));
        ahead.SetCount(JumpChainRules.QuietCell, KolowisRules.DrawAfter);
        Assert.Equal(GameResult.XWins, rules.CheckResult(ahead));

        var level = With(Empty(Player.O), Player.X, Bot(0));
        With(level, Player.O, Top(7));
        level.SetCount(JumpChainRules.QuietCell, KolowisRules.DrawAfter);
        Assert.Equal(GameResult.Draw, rules.CheckResult(level));
    }

    [Fact]
    public void TheGrid_Has47Points_JoinedIntoTriangles()
    {
        Assert.Equal(47, G.Points.Count());
        Assert.DoesNotContain(G.Points, p => p is JumpChainRules.ChainCell or JumpChainRules.QuietCell or JumpChainRules.TurnCell);
        Assert.Equal(new[] { Top(0), Top(2), Mid(0), Mid(1) }.OrderBy(x => x), G.Neighbours(Top(1)).OrderBy(x => x));
        Assert.Equal(new[] { Mid(3), Mid(5), Top(4), Top(5), Bot(4), Bot(5) }.OrderBy(x => x), G.Neighbours(Mid(4)).OrderBy(x => x));
        // A diagonal jump crosses from one outer row, over the middle, to the other.
        Assert.Contains((Mid(2), Bot(3)), G.Jumps(Top(2)));
        Assert.Contains((Mid(1), Bot(1)), G.Jumps(Top(2)));
    }

    [Fact]
    public void TheStart_Has23Each_AndOnlyTheCentreEmpty()
    {
        var board = Empty();
        new KolowisRules().InitializeBoard(board);
        Assert.Equal(23, G.Points.Count(p => board[p] == Player.X));
        Assert.Equal(23, G.Points.Count(p => board[p] == Player.O));
        Assert.Equal(new[] { Mid(7) }, G.Points.Where(p => board[p] == Player.None));
        Assert.Equal(Player.X, board[Mid(14)]);
        Assert.Equal(Player.O, board[Mid(0)]);
    }

    [Fact]
    public void TheFirstMove_IsIntoTheCentre()
    {
        var board = Empty();
        var rules = new KolowisRules();
        rules.InitializeBoard(board);
        var movers = rules.GetAvailableMoves(board, Player.X);
        Assert.Equal(new[] { Mid(8), Bot(7), Bot(8) }.OrderBy(x => x), movers.OrderBy(x => x));
        Assert.All(movers, m => Assert.Equal(new[] { Mid(7) }, rules.GetValidDestinations(board, m, Player.X)));
    }

    [Fact]
    public void Jumps_Chain_AndAreCompulsory()
    {
        // X on the bottom row jumps a middle piece to the top row, then along the top row.
        var board = With(With(Empty(), Player.X, Bot(3), Bot(10)), Player.O, Mid(2), Top(3), Top(9));
        var rules = new KolowisRules();
        Assert.Equal(new[] { Bot(3) }, rules.GetAvailableMoves(board, Player.X)); // the capture must be made
        Assert.Equal(new[] { Top(2) }, rules.GetValidDestinations(board, Bot(3), Player.X));
        rules.ExecuteMove(board, Bot(3), Top(2), Player.X);
        Assert.Equal(Player.None, board[Mid(2)]);
        Assert.Equal(Top(2) + 1, board.GetCount(JumpChainRules.ChainCell));
        Assert.Equal(Player.X, JumpChainRules.ToMove(board)); // still X: keep jumping
        rules.ExecuteMove(board, Top(2), Top(4), Player.X);
        Assert.Equal(Player.None, board[Top(3)]);
        Assert.Equal(Player.O, JumpChainRules.ToMove(board));
    }

    [Fact]
    public void LosingEveryPiece_Loses()
    {
        var board = With(With(Empty(), Player.X, Bot(0), Bot(5)), Player.O, Bot(1));
        var rules = new KolowisRules();
        rules.ExecuteMove(board, Bot(0), Bot(2), Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public async Task Computers_PlayAGameToTheEnd()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new KolowisRules(new Random(2))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.Kolowis, GameMode.CvC, Difficulty.Easy, new BoardConfiguration(KolowisRules.BoardDimension, KolowisRules.BoardDimension));
        for (int i = 0; i < 3000 && engine.Result == GameResult.InProgress; i++) await engine.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, engine.Result);
    }
}
