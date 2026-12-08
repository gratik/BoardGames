using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

public class LudoTests
{
    private static BoardConfiguration Config(int players = 2) => new(LudoRules.BoardDimension, LudoRules.BoardDimension) { Players = players };
    private static int Roll(int die) => LudoRules.RollFrom + die;

    private static (LudoRules Rules, Board Board) NewGame(int players = 2)
    {
        var rules = new LudoRules(new Random(1));
        var board = new Board(Config(players));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static int Seat(Player p, int players = 2) => LudoBoard.SeatOf(p, players);

    /// <summary>Rolls for <paramref name="who"/>, checking it's their roll.</summary>
    private static void RollFor(LudoRules rules, Board board, Player who, int die)
    {
        Assert.Equal([-1], rules.GetAvailableMoves(board, who));
        rules.ExecuteMove(board, Roll(die), LudoRules.DiceCell, who);
    }

    private static void Move(LudoRules rules, Board board, Player who, int from, int to)
    {
        Assert.Contains(to, rules.GetValidDestinations(board, from, who));
        rules.ExecuteMove(board, from, to, who);
    }

    /// <summary>A board with only the given tokens (seat steps; -1 = yard), and <paramref name="roller"/> to roll.</summary>
    private static Board Custom(Player roller, params (Player Who, int Step)[] tokens)
    {
        var board = new Board(Config());
        var rules = new LudoRules();
        rules.InitializeBoard(board);
        foreach (var p in new[] { Player.X, Player.O })
            foreach (var c in LudoBoard.YardCells(Seat(p))) board.UndoMove(c);
        foreach (var (who, step) in tokens)
        {
            int cell = step < 0 ? LudoBoard.YardCells(Seat(who)).First(c => LudoRules.TokensOn(board, c, who) == 0) : LudoBoard.CellAt(Seat(who), step);
            int code = board.GetCount(cell) + (who == Player.X ? 1 : 5);
            board.MakeMove(cell, who, PieceType.Pawn);
            board.SetCount(cell, code);
        }
        board.MakeMove(LudoRules.RollerCell, roller, PieceType.Mark);
        return board;
    }

    [Fact]
    public void Track_IsAClosedLoopOfNeighbouringSquares()
    {
        // Neighbours share a side, or a corner where the track turns round the inner corners.
        static int Gap(int a, int b) => Math.Max(Math.Abs(a / 15 - b / 15), Math.Abs(a % 15 - b % 15));
        Assert.Equal(52, LudoBoard.Track.Distinct().Count());
        for (int i = 0; i < 52; i++)
            Assert.Equal(1, Gap(LudoBoard.Track[i], LudoBoard.Track[(i + 1) % 52]));
        // Each seat's route: start, round the track, then up its home column to the centre.
        foreach (var seat in Enumerable.Range(0, 4))
        {
            var route = Enumerable.Range(0, 57).Select(s => LudoBoard.CellAt(seat, s)).ToList();
            Assert.Equal(57, route.Distinct().Count());
            for (int s = 0; s < 56; s++)
                Assert.Equal(1, Gap(route[s], route[s + 1]));
        }
    }

    [Fact]
    public void Start_FourTokensInEachYard_AndXRolls()
    {
        var (rules, board) = NewGame(4);
        foreach (var p in PlayerTurns.InPlay(4))
            Assert.Equal([-1, -1, -1, -1], LudoRules.Steps(board, p));
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
        // X's yard is the bottom-left corner, nearest the viewer.
        Assert.All(LudoBoard.YardCells(Seat(Player.X)), c => Assert.True(c / 15 > 7 && c % 15 < 7));
    }

    [Fact]
    public void WithoutASix_NoTokenComesOut_AndTheDiePasses()
    {
        var (rules, board) = NewGame();
        RollFor(rules, board, Player.X, 4);
        Assert.Empty(rules.GetAvailableMoves(board, Player.X));
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void ASix_BringsATokenOut_AndRollsAgain()
    {
        var (rules, board) = NewGame();
        RollFor(rules, board, Player.X, 6);
        var yard = LudoBoard.YardCells(Seat(Player.X));
        Assert.Equal(yard.Order(), rules.GetAvailableMoves(board, Player.X).Order());
        Move(rules, board, Player.X, yard[0], LudoBoard.CellAt(Seat(Player.X), 0));
        Assert.Equal([-1, -1, -1, 0], LudoRules.Steps(board, Player.X).Order());
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X)); // another roll
        RollFor(rules, board, Player.X, 3);
        Move(rules, board, Player.X, LudoBoard.CellAt(Seat(Player.X), 0), LudoBoard.CellAt(Seat(Player.X), 3));
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void LandingOnAToken_SendsItHome_ExceptOnSafeSquares()
    {
        // O's token sits on the track three squares ahead of X's; not a safe square.
        int x = 2, target = LudoBoard.CellAt(Seat(Player.X), x + 3);
        Assert.DoesNotContain(target, LudoBoard.SafeCells);
        int oStep = Enumerable.Range(0, 51).First(s => LudoBoard.CellAt(Seat(Player.O), s) == target);
        var board = Custom(Player.X, (Player.X, x), (Player.O, oStep));
        var rules = new LudoRules();
        RollFor(rules, board, Player.X, 3);
        Move(rules, board, Player.X, LudoBoard.CellAt(Seat(Player.X), x), target);
        Assert.Equal([-1], LudoRules.Steps(board, Player.O));

        // On a star square they share instead.
        int star = LudoBoard.CellAt(Seat(Player.X), 8);
        Assert.Contains(star, LudoBoard.SafeCells);
        int oStar = Enumerable.Range(0, 51).First(s => LudoBoard.CellAt(Seat(Player.O), s) == star);
        board = Custom(Player.X, (Player.X, 5), (Player.O, oStar));
        RollFor(rules, board, Player.X, 3);
        Move(rules, board, Player.X, LudoBoard.CellAt(Seat(Player.X), 5), star);
        Assert.Equal([oStar], LudoRules.Steps(board, Player.O));
        Assert.Equal(1, LudoRules.TokensOn(board, star, Player.X));
    }

    [Fact]
    public void Home_NeedsAnExactRoll_AndFourHomeWins()
    {
        var board = Custom(Player.X, (Player.X, 56), (Player.X, 56), (Player.X, 56), (Player.X, 53), (Player.O, -1));
        var rules = new LudoRules();
        RollFor(rules, board, Player.X, 5); // 53 + 5 overshoots
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.O));
        RollFor(rules, board, Player.O, 1);
        RollFor(rules, board, Player.X, 3);
        Move(rules, board, Player.X, LudoBoard.CellAt(Seat(Player.X), 53), LudoBoard.HomeCell(Seat(Player.X)));
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public void Notation_ReadsFromTheMoversStart()
    {
        var (rules, board) = NewGame();
        var before = board.Clone();
        RollFor(rules, board, Player.X, 6);
        Assert.Equal("Rolled 6", MoveNotation.Describe(rules, before, board, Roll(6), LudoRules.DiceCell, Player.X));
        before = board.Clone();
        int yard = LudoBoard.YardCells(Seat(Player.X))[0], start = LudoBoard.CellAt(Seat(Player.X), 0);
        Move(rules, board, Player.X, yard, start);
        Assert.Equal("Out onto the start", MoveNotation.Describe(rules, before, board, yard, start, Player.X));
        RollFor(rules, board, Player.X, 4);
        before = board.Clone();
        int to = LudoBoard.CellAt(Seat(Player.X), 4);
        Move(rules, board, Player.X, start, to);
        Assert.Equal("1 → 5", MoveNotation.Describe(rules, before, board, start, to, Player.X));
    }

    [Fact]
    public void Cells_AreDescribedWithEveryTokenOnThem()
    {
        var board = Custom(Player.X, (Player.X, 8), (Player.X, 8));
        int star = LudoBoard.CellAt(Seat(Player.X), 8);
        Assert.Equal($"Row {star / 15 + 1}, column {star % 15 + 1}, safe square, X tokens ×2",
            CellDescription.Describe(GameType.Ludo, star, 15, board[star], board.GetPiece(star), board.GetCount(star)));
    }

    [Fact]
    public async Task Engine_FourComputers_PlayToAWin_AndReplayTheSame()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new LudoRules(new Random(11))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.Ludo, GameMode.CvC, Difficulty.Medium, Config(4));

        for (int i = 0; i < 6000 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();

        Assert.True(engine.Result.IsWin());
        var winner = engine.Result.Winner();
        Assert.Equal([56, 56, 56, 56], LudoRules.Steps(engine.Board, winner));
        Assert.All(PlayerTurns.InPlay(4), p => Assert.Equal(4, LudoRules.Steps(engine.Board, p).Count)); // no token lost or doubled

        var history = engine.MoveHistory.ToList();
        await engine.RestoreGame(GameType.Ludo, GameMode.CvC, Difficulty.Medium, Config(4), history);
        Assert.Equal(winner, engine.Result.Winner());
    }

    [Fact]
    public void HardComputer_BeatsRandomPlay()
    {
        int hardWins = 0;
        const int games = 20;
        for (int game = 0; game < games; game++)
        {
            var rules = new LudoRules(new Random(game));
            var board = new Board(Config());
            rules.InitializeBoard(board);
            var hard = game % 2 == 0 ? Player.X : Player.O;
            for (int i = 0; i < 5000 && rules.CheckResult(board) == GameResult.InProgress; i++)
            {
                var toMove = new[] { Player.X, Player.O }.First(p => rules.GetAvailableMoves(board, p).Count > 0);
                int m = rules.ChooseAiMove(board, toMove, toMove == hard ? Difficulty.Hard : Difficulty.Easy)!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, toMove);
            }
            if (rules.CheckResult(board) == hard.WinFor()) hardWins++;
        }
        Assert.True(hardWins >= 13, $"Hard won {hardWins} of {games}");
    }
}
