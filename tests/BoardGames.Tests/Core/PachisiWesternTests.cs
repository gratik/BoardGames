using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

/// <summary>Pachisi's Western dice rules (variant 1).</summary>
public class PachisiWesternTests
{
    private const int N = PachisiBoard.Size;
    private static BoardConfiguration Config(int players = 2) => new(N, N) { Players = players, Variant = PachisiRules.WesternVariant };
    private static int Roll(int d1, int d2) => PachisiRules.RollFrom + d1 * 10 + d2;
    private static int Seat(Player p, int players = 2) => PachisiBoard.SeatOf(p, players);
    private static int X(int step) => step < 0 ? PachisiBoard.WaitingCell(0) : PachisiBoard.CellAt(0, step);
    /// <summary>O's step that lands on the same loop square as X's <paramref name="xStep"/> (two players: O sits opposite).</summary>
    private static int OStepAt(int xStep) => (xStep - PachisiBoard.LoopStart + 68 - 34) % 68 + PachisiBoard.LoopStart;

    private static (PachisiRules Rules, Board Board) NewGame(int players = 2)
    {
        var rules = new PachisiRules(new Random(1));
        var board = new Board(Config(players));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>A Western board with only the given pieces (steps; -1 = waiting), and X to roll.</summary>
    private static Board Custom(params (Player Who, int Step)[] pieces)
    {
        var board = new Board(Config());
        foreach (var (who, step) in pieces)
        {
            int seat = Seat(who);
            int cell = step < 0 ? PachisiBoard.WaitingCell(seat) : PachisiBoard.CellAt(seat, step);
            int digit = ((int)who - 1) * 2 + (PachisiBoard.Returning(step) ? 1 : 0);
            board.MakeMove(cell, who, PieceType.Pawn);
            board.SetCount(cell, board.GetCount(cell) + (int)Math.Pow(5, digit));
        }
        board.MakeMove(PachisiRules.ThrowerCell, Player.X, PieceType.Mark);
        return board;
    }

    private static int[] Steps(Board b, Player p) => [.. PachisiRules.Steps(b, p).Order()];

    [Fact]
    public void OSteps_LineUpWithXs_OnTheSharedLoop()
    {
        Assert.Equal(X(13), PachisiBoard.CellAt(Seat(Player.O), OStepAt(13)));
        Assert.Equal(X(70), PachisiBoard.CellAt(Seat(Player.O), OStepAt(70)));
    }

    [Fact]
    public void AFive_BringsAPieceOut_OntoTheArmsEndSquare()
    {
        var (rules, board) = NewGame();
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X));
        rules.ExecuteMove(board, Roll(5, 3), PachisiRules.ThrowCell, Player.X);
        Assert.Equal([X(7)], rules.GetValidDestinations(board, X(-1), Player.X));
        rules.ExecuteMove(board, X(-1), X(7), Player.X);
        Assert.Equal([3], PachisiRules.Amounts(board));
        rules.ExecuteMove(board, X(7), X(10), Player.X);
        Assert.Equal([-1, -1, -1, 10], Steps(board, Player.X));
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void TwoDiceAddingUpToFive_AlsoEnter_UsingBoth()
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, Roll(1, 4), PachisiRules.ThrowCell, Player.X);
        rules.ExecuteMove(board, X(-1), X(7), Player.X);
        Assert.Empty(PachisiRules.Amounts(board));
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void WithoutAFive_NothingComesOut_AndTheTurnPasses()
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, Roll(6, 2), PachisiRules.ThrowCell, Player.X);
        Assert.Empty(rules.GetAvailableMoves(board, Player.X));
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void ABlockade_CannotBePassed()
    {
        var board = Custom((Player.X, 10), (Player.O, OStepAt(13)), (Player.O, OStepAt(13)));
        var rules = new PachisiRules(new Random(1));
        rules.ExecuteMove(board, Roll(6, 2), PachisiRules.ThrowCell, Player.X);
        Assert.Equal([X(12)], rules.GetValidDestinations(board, X(10), Player.X));
    }

    [Fact]
    public void TakingAPiece_SendsItBack_AndEarnsTwenty()
    {
        var board = Custom((Player.X, 10), (Player.X, 30), (Player.O, OStepAt(13)));
        var rules = new PachisiRules(new Random(1));
        rules.ExecuteMove(board, Roll(3, 1), PachisiRules.ThrowCell, Player.X);
        rules.ExecuteMove(board, X(10), X(13), Player.X);
        Assert.Equal([-1], Steps(board, Player.O));
        Assert.Equal([1, 20], PachisiRules.Amounts(board));
        rules.ExecuteMove(board, X(30), X(50), Player.X); // the bonus, all on one piece
        Assert.Equal([1], PachisiRules.Amounts(board));
    }

    [Fact]
    public void AnEnemyOnACastle_CannotBeLandedOn()
    {
        var board = Custom((Player.X, 10), (Player.O, OStepAt(11)));
        var rules = new PachisiRules(new Random(1));
        Assert.Contains(X(11), PachisiBoard.Castles);
        rules.ExecuteMove(board, Roll(1, 5), PachisiRules.ThrowCell, Player.X);
        var dests = rules.GetValidDestinations(board, X(10), Player.X);
        Assert.DoesNotContain(X(11), dests);
        Assert.Contains(X(15), dests); // passing a single piece is fine
    }

    [Fact]
    public void Entering_TakesALoneEnemyOnTheEntrySquare()
    {
        var board = Custom((Player.X, -1), (Player.O, OStepAt(7)));
        var rules = new PachisiRules(new Random(1));
        rules.ExecuteMove(board, Roll(5, 1), PachisiRules.ThrowCell, Player.X);
        rules.ExecuteMove(board, X(-1), X(7), Player.X);
        Assert.Equal([-1], Steps(board, Player.O));
        Assert.Contains(20, PachisiRules.Amounts(board));
    }

    [Fact]
    public void GettingHome_NeedsTheExactCount_AndEarnsTen()
    {
        var board = Custom((Player.X, 80), (Player.X, 20));
        var rules = new PachisiRules(new Random(1));
        rules.ExecuteMove(board, Roll(2, 5), PachisiRules.ThrowCell, Player.X);
        Assert.Equal([X(82)], rules.GetValidDestinations(board, X(80), Player.X)); // the 5 would overshoot
        rules.ExecuteMove(board, X(80), X(82), Player.X);
        Assert.Equal([5, 10], PachisiRules.Amounts(board));
    }

    [Fact]
    public void Doubles_RollAgain()
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, Roll(5, 5), PachisiRules.ThrowCell, Player.X);
        rules.ExecuteMove(board, X(-1), X(7), Player.X);
        rules.ExecuteMove(board, X(-1), X(7), Player.X); // two on the square: a blockade
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
        Assert.Equal("Doubles: roll again. Roll the dice.", rules.DescribePhase(board, Player.X));
    }

    [Fact]
    public void AThirdDouble_SendsTheFurthestPieceBack_AndEndsTheTurn()
    {
        var board = Custom((Player.X, 30), (Player.X, 50), (Player.X, 78));
        board.SetCount(PachisiRules.ThrowerCell, 2); // two doubles already this turn
        var rules = new PachisiRules(new Random(1));
        var before = board.Clone();
        rules.ExecuteMove(board, Roll(3, 3), PachisiRules.ThrowCell, Player.X);
        Assert.Equal([-1, 30, 78], Steps(board, Player.X)); // 78 is already on its way home: safe
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.O));
        Assert.Equal("Rolled 3-3: a third double, the furthest piece goes back", rules.Describe(before, board, Roll(3, 3), PachisiRules.ThrowCell, Player.X));
    }

    [Fact]
    public void Notation_NamesRollsEntriesAndMoves()
    {
        var (rules, board) = NewGame();
        Assert.Equal("Rolled 5-3", rules.Describe(board, board, Roll(5, 3), PachisiRules.ThrowCell, Player.X));
        rules.ExecuteMove(board, Roll(5, 3), PachisiRules.ThrowCell, Player.X);
        var before = board.Clone();
        rules.ExecuteMove(board, X(-1), X(7), Player.X);
        Assert.Equal("Entered", rules.Describe(before, board, X(-1), X(7), Player.X));
        before = board.Clone();
        rules.ExecuteMove(board, X(7), X(10), Player.X);
        Assert.Equal("8 → 11", rules.Describe(before, board, X(7), X(10), Player.X));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public async Task Engine_Computers_PlayToAWin_AndReplayTheSame(int players)
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new PachisiRules(new Random(players))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.Pachisi, GameMode.CvC, Difficulty.Medium, Config(players));
        for (int i = 0; i < 6000 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, engine.Result);

        var final = engine.Board.Clone();
        await engine.RestoreGame(GameType.Pachisi, GameMode.CvC, Difficulty.Medium, Config(players), engine.MoveHistory.ToList());
        Assert.Equal(Enumerable.Range(0, N * N).Select(final.GetCount), Enumerable.Range(0, N * N).Select(engine.Board.GetCount));
    }

    [Fact]
    public void HardComputer_BeatsRandomPlay()
    {
        int hardWins = 0;
        for (int game = 0; game < 8; game++)
        {
            var rules = new PachisiRules(new Random(game));
            var board = new Board(Config());
            rules.InitializeBoard(board);
            var hard = game % 2 == 0 ? Player.X : Player.O;
            for (int i = 0; i < 6000 && rules.CheckResult(board) == GameResult.InProgress; i++)
            {
                var toMove = new[] { Player.X, Player.O }.First(p => rules.GetAvailableMoves(board, p).Count > 0);
                int m = rules.ChooseAiMove(board, toMove, toMove == hard ? Difficulty.Hard : Difficulty.Easy)!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, toMove);
            }
            if (rules.CheckResult(board) == (hard == Player.X ? GameResult.XWins : GameResult.OWins)) hardWins++;
        }
        Assert.True(hardWins >= 6, $"Hard won {hardWins} of 8");
    }

    [Fact]
    public void Catalog_OffersBothRuleSets()
    {
        var variants = GameCatalog.Get(GameType.Pachisi).Variants!;
        Assert.Equal(["Cowries (traditional)", "Two dice (Western)"], variants.Select(v => v.Name));
    }
}
