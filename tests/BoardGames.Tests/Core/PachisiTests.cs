using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

public class PachisiTests
{
    private const int N = PachisiBoard.Size;
    private static BoardConfiguration Config(int players = 2) => new(N, N) { Players = players };
    private static int Throw(int up) => PachisiRules.ThrowFrom + up;
    private static int Seat(Player p, int players = 2) => PachisiBoard.SeatOf(p, players);
    private static int Gap(int a, int b) => Math.Max(Math.Abs(a / N - b / N), Math.Abs(a % N - b % N));

    private static (PachisiRules Rules, Board Board) NewGame(int players = 2)
    {
        var rules = new PachisiRules(new Random(1));
        var board = new Board(Config(players));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static void ThrowFor(PachisiRules rules, Board board, Player who, int up)
    {
        Assert.Equal([-1], rules.GetAvailableMoves(board, who));
        rules.ExecuteMove(board, Throw(up), PachisiRules.ThrowCell, who);
    }

    private static void Move(PachisiRules rules, Board board, Player who, int from, int to)
    {
        Assert.Contains(to, rules.GetValidDestinations(board, from, who));
        rules.ExecuteMove(board, from, to, who);
    }

    /// <summary>A board with only the given pieces (steps; -1 = Charkoni), and <paramref name="thrower"/> to throw.</summary>
    private static Board Custom(Player thrower, int players, params (Player Who, int Step)[] pieces)
    {
        var board = new Board(Config(players));
        foreach (var (who, step) in pieces)
        {
            int seat = Seat(who, players);
            int cell = step < 0 ? PachisiBoard.WaitingCell(seat) : PachisiBoard.CellAt(seat, step);
            int digit = ((int)who - 1) * 2 + (PachisiBoard.Returning(step) ? 1 : 0);
            board.MakeMove(cell, who, PieceType.Pawn);
            board.SetCount(cell, board.GetCount(cell) + (int)Math.Pow(5, digit));
        }
        board.MakeMove(PachisiRules.ThrowerCell, thrower, PieceType.Mark);
        return board;
    }

    [Fact]
    public void Loop_Has68Squares_AndEveryRouteIsUnbroken()
    {
        Assert.Equal(68, PachisiBoard.Loop.Distinct().Count());
        for (int i = 0; i < 68; i++) Assert.Equal(1, Gap(PachisiBoard.Loop[i], PachisiBoard.Loop[(i + 1) % 68]));
        Assert.Equal(12, PachisiBoard.Castles.Count);
        Assert.All(PachisiBoard.Castles, c => Assert.Contains(c, PachisiBoard.Loop));
        foreach (var seat in Enumerable.Range(0, 4))
        {
            var route = Enumerable.Range(0, PachisiBoard.HomeStep).Select(s => PachisiBoard.CellAt(seat, s)).ToList();
            for (int s = 0; s + 1 < route.Count; s++) Assert.Equal(1, Gap(route[s], route[s + 1]));
            // Out down the middle and back up it: the same seven squares, in reverse.
            Assert.Equal(route.Take(7), route.Skip(75).Reverse());
            Assert.Equal(68, route.Skip(7).Take(68).Distinct().Count());
        }
    }

    [Fact]
    public void Start_AllPiecesInTheCharkoni_AndXThrows()
    {
        var (rules, board) = NewGame(4);
        foreach (var p in PlayerTurns.InPlay(4)) Assert.Equal([-1, -1, -1, -1], PachisiRules.Steps(board, p));
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
        // X's arm is the bottom one, nearest the viewer.
        Assert.True(PachisiBoard.CellAt(Seat(Player.X, 4), 6) / N > 9);
    }

    [Theory]
    [InlineData(0, 25)]
    [InlineData(1, 10)]
    [InlineData(2, 2)]
    [InlineData(6, 6)]
    public void Cowries_ScoreByShellsMouthUp(int up, int score) => Assert.Equal(score, PachisiBoard.Score(up));

    [Fact]
    public void OnlyAGraceThrow_BringsAPieceOut_AndThrowsAgain()
    {
        var (rules, board) = NewGame();
        ThrowFor(rules, board, Player.X, 3);
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.O)); // no piece could move: the throw passes

        ThrowFor(rules, board, Player.O, 1); // 10, a grace throw
        int waiting = PachisiBoard.WaitingCell(Seat(Player.O));
        Move(rules, board, Player.O, waiting, PachisiBoard.CellAt(Seat(Player.O), 0));
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.O)); // and throws again
        ThrowFor(rules, board, Player.O, 4);
        Move(rules, board, Player.O, PachisiBoard.CellAt(Seat(Player.O), 0), PachisiBoard.CellAt(Seat(Player.O), 4));
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X));
    }

    [Fact]
    public void Landing_SendsOpponentsBack_ButNotFromCastles_NorPartners()
    {
        var rules = new PachisiRules();
        // X lands on O three squares ahead on the loop.
        int target = PachisiBoard.CellAt(Seat(Player.X), 18);
        Assert.DoesNotContain(target, PachisiBoard.Castles);
        int oStep = Enumerable.Range(7, 68).First(s => PachisiBoard.CellAt(Seat(Player.O), s) == target);
        var board = Custom(Player.X, 2, (Player.X, 15), (Player.O, oStep));
        ThrowFor(rules, board, Player.X, 3);
        Move(rules, board, Player.X, PachisiBoard.CellAt(Seat(Player.X), 15), target);
        Assert.Equal([-1], PachisiRules.Steps(board, Player.O));

        // On a castle they share.
        int castle = PachisiBoard.Castles.First(c => Enumerable.Range(10, 60).Any(s => PachisiBoard.CellAt(Seat(Player.X), s) == c));
        int xStep = Enumerable.Range(7, 68).First(s => PachisiBoard.CellAt(Seat(Player.X), s) == castle);
        oStep = Enumerable.Range(7, 68).First(s => PachisiBoard.CellAt(Seat(Player.O), s) == castle);
        board = Custom(Player.X, 2, (Player.X, xStep - 4), (Player.O, oStep));
        ThrowFor(rules, board, Player.X, 4);
        Move(rules, board, Player.X, PachisiBoard.CellAt(Seat(Player.X), xStep - 4), castle);
        Assert.Equal([oStep], PachisiRules.Steps(board, Player.O));

        // Partners (X and player 3 in a four-player game) share any square.
        int xFrom = Enumerable.Range(20, 40).First(s => !PachisiBoard.Castles.Contains(PachisiBoard.CellAt(Seat(Player.X, 4), s + 4)));
        target = PachisiBoard.CellAt(Seat(Player.X, 4), xFrom + 4);
        int p3Step = Enumerable.Range(7, 68).First(s => PachisiBoard.CellAt(Seat(Player.P3, 4), s) == target);
        board = Custom(Player.X, 4, (Player.X, xFrom), (Player.P3, p3Step));
        ThrowFor(rules, board, Player.X, 4);
        Move(rules, board, Player.X, PachisiBoard.CellAt(Seat(Player.X, 4), xFrom), target);
        Assert.Equal([p3Step], PachisiRules.Steps(board, Player.P3));
    }

    [Fact]
    public void AnyThrowThatReachesTheCharkoni_TakesAPieceHome()
    {
        var rules = new PachisiRules();
        var board = Custom(Player.X, 2, (Player.X, 81), (Player.O, -1));
        ThrowFor(rules, board, Player.X, 5);
        Move(rules, board, Player.X, PachisiBoard.CellAt(Seat(Player.X), 81), PachisiBoard.HomeCell(Seat(Player.X)));
        Assert.Equal([82], PachisiRules.Steps(board, Player.X));
    }

    [Fact]
    public void PiecesGoingOutAndComingBack_ShareTheMiddleColumn()
    {
        var rules = new PachisiRules();
        int seat = Seat(Player.X);
        // One piece two squares out, another two squares from home: both on the same middle square.
        var board = Custom(Player.X, 2, (Player.X, 1), (Player.X, 80));
        Assert.Equal(PachisiBoard.CellAt(seat, 1), PachisiBoard.CellAt(seat, 80));
        ThrowFor(rules, board, Player.X, 2);
        var cell = PachisiBoard.CellAt(seat, 1);
        Assert.Equal(new[] { PachisiBoard.CellAt(seat, 3), PachisiBoard.HomeCell(seat) }.Order(), rules.GetValidDestinations(board, cell, Player.X).Order());
        Move(rules, board, Player.X, cell, PachisiBoard.HomeCell(seat));
        Assert.Equal([1, 82], PachisiRules.Steps(board, Player.X).Order());
    }

    [Fact]
    public void Partners_WinTogether()
    {
        var rules = new PachisiRules();
        var home = Enumerable.Repeat((Player.X, 82), 4).Concat(Enumerable.Repeat((Player.P3, 82), 3)).Append((Player.P3, 80))
            .Append((Player.O, -1)).Append((Player.P4, -1)).ToArray();
        var board = Custom(Player.P3, 4, home);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        ThrowFor(rules, board, Player.P3, 2);
        Move(rules, board, Player.P3, PachisiBoard.CellAt(Seat(Player.P3, 4), 80), PachisiBoard.HomeCell(Seat(Player.P3, 4)));
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public void Notation_NamesTheThrow()
    {
        var (rules, board) = NewGame();
        var before = board.Clone();
        ThrowFor(rules, board, Player.X, 1);
        Assert.Equal("Threw 10 (1 shell up)", MoveNotation.Describe(rules, before, board, Throw(1), PachisiRules.ThrowCell, Player.X));
        before = board.Clone();
        int waiting = PachisiBoard.WaitingCell(Seat(Player.X)), first = PachisiBoard.CellAt(Seat(Player.X), 0);
        Move(rules, board, Player.X, waiting, first);
        Assert.Equal("Out of the Charkoni", MoveNotation.Describe(rules, before, board, waiting, first, Player.X));
        ThrowFor(rules, board, Player.X, 0);
        before = board.Clone();
        int to = PachisiBoard.CellAt(Seat(Player.X), 25);
        Move(rules, board, Player.X, first, to);
        Assert.Equal("1 → 26", MoveNotation.Describe(rules, before, board, first, to, Player.X));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public async Task Engine_Computers_PlayToAWin_AndReplayTheSame(int players)
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new PachisiRules(new Random(3))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.Pachisi, GameMode.CvC, Difficulty.Medium, Config(players));

        for (int i = 0; i < 20000 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();

        Assert.True(engine.Result.IsWin());
        var winner = engine.Result.Winner();
        Assert.Equal([82, 82, 82, 82], PachisiRules.Steps(engine.Board, winner));
        Assert.All(PlayerTurns.InPlay(players), p => Assert.Equal(4, PachisiRules.Steps(engine.Board, p).Count));

        var history = engine.MoveHistory.ToList();
        await engine.RestoreGame(GameType.Pachisi, GameMode.CvC, Difficulty.Medium, Config(players), history);
        Assert.Equal(winner, engine.Result.Winner());
    }

    [Fact]
    public void HardComputer_BeatsRandomPlay()
    {
        int hardWins = 0;
        const int games = 16;
        for (int game = 0; game < games; game++)
        {
            var rules = new PachisiRules(new Random(game));
            var board = new Board(Config());
            rules.InitializeBoard(board);
            var hard = game % 2 == 0 ? Player.X : Player.O;
            for (int i = 0; i < 20000 && rules.CheckResult(board) == GameResult.InProgress; i++)
            {
                var toMove = new[] { Player.X, Player.O }.First(p => rules.GetAvailableMoves(board, p).Count > 0);
                int m = rules.ChooseAiMove(board, toMove, toMove == hard ? Difficulty.Hard : Difficulty.Easy)!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, toMove);
            }
            if (rules.CheckResult(board) == hard.WinFor()) hardWins++;
        }
        Assert.True(hardWins >= 10, $"Hard won {hardWins} of {games}");
    }
}
