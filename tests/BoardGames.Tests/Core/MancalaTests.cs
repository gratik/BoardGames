using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

public class MancalaTests
{
    private static readonly BoardConfiguration Config = new(MancalaRules.BoardDimension, MancalaRules.BoardDimension);

    private static (MancalaRules Rules, Board Board) NewGame(int seed = 1)
    {
        var rules = new MancalaRules(new Random(seed));
        var board = new Board(Config);
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>Sets every pit and store explicitly: x[0..5], xStore, o[0..5], oStore.</summary>
    private static Board Position(int[] x, int xStore, int[] o, int oStore)
    {
        var board = new Board(Config);
        void Put(int cell, int n, Player p) { if (n > 0) { board.MakeMove(cell, p, PieceType.Mark); board.SetCount(cell, n); } }
        for (int i = 0; i < 6; i++) { Put(i, x[i], Player.X); Put(7 + i, o[i], Player.O); }
        Put(MancalaRules.XStore, xStore, Player.X);
        Put(MancalaRules.OStore, oStore, Player.O);
        return board;
    }

    private static int[] Counts(Board b) => Enumerable.Range(0, MancalaRules.Ring).Select(b.GetCount).ToArray();

    private static GameEngine CreateEngine(int seed = 3)
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        return new GameEngine(ai, [new TicTacToeRules(), new MancalaRules(new Random(seed))], Mock.Of<ILogger<GameEngine>>());
    }

    [Fact]
    public void Board_ClonesCounts_AndUndoClearsThem()
    {
        var board = new Board(Config);
        board.MakeMove(3, Player.X, PieceType.Mark);
        board.SetCount(3, 7);
        var clone = board.Clone();
        board.UndoMove(3);

        Assert.Equal(7, clone.GetCount(3));
        Assert.Equal(0, board.GetCount(3));
    }

    [Fact]
    public void Start_HasFourSeedsInEveryPit_AndEmptyStores()
    {
        var (rules, board) = NewGame();

        Assert.Equal([4, 4, 4, 4, 4, 4, 0, 4, 4, 4, 4, 4, 4, 0], Counts(board));
        Assert.Equal([0, 1, 2, 3, 4, 5], rules.GetValidDestinations(board, -1, Player.X));
        Assert.Equal([7, 8, 9, 10, 11, 12], rules.GetValidDestinations(board, -1, Player.O));
    }

    [Fact]
    public void Sowing_DropsOneSeedPerPit_Counterclockwise()
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, -1, 4, Player.X); // 4 seeds: pit 5, store, O's 7 and 8

        Assert.Equal([4, 4, 4, 4, 0, 5, 1, 5, 5, 4, 4, 4, 4, 0], Counts(board));
    }

    [Fact]
    public void Sowing_SkipsTheOpponentsStore()
    {
        var board = Position([0, 0, 0, 0, 0, 10], 0, [1, 1, 1, 1, 1, 1], 0);
        new MancalaRules().ExecuteMove(board, -1, 5, Player.X);

        Assert.Equal(0, board.GetCount(MancalaRules.OStore));
        Assert.Equal(1, board.GetCount(0));   // wrapped past O's store to X's first pit
        Assert.Equal(1, board.GetCount(1));
    }

    [Fact]
    public void LastSeedInOwnStore_GivesAnExtraTurn()
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, -1, 2, Player.X); // 4 seeds from pit 2 land exactly in the store

        Assert.Equal(1, board.GetCount(MancalaRules.XStore));
        Assert.Empty(rules.GetValidDestinations(board, -1, Player.O));
        Assert.NotEmpty(rules.GetValidDestinations(board, -1, Player.X));
        Assert.NotNull(rules.DescribePhase(board, Player.X));
    }

    [Fact]
    public void LastSeedInOwnEmptyPit_CapturesTheOppositePit()
    {
        // X sows 1 seed from pit 0 into empty pit 1; opposite pit 11 holds 5.
        var board = Position([1, 0, 0, 0, 0, 2], 0, [3, 3, 3, 3, 5, 3], 0);
        new MancalaRules().ExecuteMove(board, -1, 0, Player.X);

        Assert.Equal(6, board.GetCount(MancalaRules.XStore));
        Assert.Equal(0, board.GetCount(1));
        Assert.Equal(0, board.GetCount(11));
    }

    [Fact]
    public void EmptyRow_EndsTheGame_AndEachSideBanksItsOwnRow()
    {
        // X's last seed goes into the store, leaving X's row empty.
        var board = Position([0, 0, 0, 0, 0, 1], 20, [2, 2, 2, 2, 2, 2], 15);
        var rules = new MancalaRules();
        rules.ExecuteMove(board, -1, 5, Player.X);

        Assert.Equal(21, board.GetCount(MancalaRules.XStore));
        Assert.Equal(27, board.GetCount(MancalaRules.OStore));
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));
        Assert.Empty(rules.GetAvailableMoves(board, Player.X)); // no extra turn after the game ends
    }

    [Fact]
    public void SeedsAreConserved_ThroughAWholeRandomGame()
    {
        var (rules, board) = NewGame();
        var toMove = Player.X;
        var random = new Random(11);
        for (int turn = 0; turn < 500 && rules.CheckResult(board) == GameResult.InProgress; turn++)
        {
            var moves = rules.GetValidDestinations(board, -1, toMove);
            if (moves.Count == 0) { toMove = toMove == Player.X ? Player.O : Player.X; continue; }
            rules.ExecuteMove(board, -1, moves[random.Next(moves.Count)], toMove);
            Assert.Equal(48, Counts(board).Sum());
            if (rules.GetValidDestinations(board, -1, toMove == Player.X ? Player.O : Player.X).Count > 0)
                toMove = toMove == Player.X ? Player.O : Player.X;
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
    }

    [Fact]
    public async Task Engine_KeepsTheTurnAfterAnExtraTurn()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.Mancala, GameMode.PvP, Difficulty.Easy, Config);

        await engine.HumanMove(-1, 2);   // lands in the store
        Assert.Equal(Player.X, engine.CurrentPlayer);
        await engine.HumanMove(-1, 5);   // 5 seeds from pit 5: store, then O's side
        Assert.Equal(Player.O, engine.CurrentPlayer);
    }

    [Fact]
    public async Task Engine_HardComputerBeatsEasyComputer()
    {
        int hardWins = 0;
        for (int game = 0; game < 4; game++)
        {
            var engine = CreateEngine(seed: game);
            // PvP lets the test feed both sides' choices straight into HumanMove.
            await engine.StartGame(GameType.Mancala, GameMode.PvP, Difficulty.Easy, Config);
            var hardSide = game % 2 == 0 ? Player.X : Player.O;
            for (int i = 0; i < 300 && engine.Result == GameResult.InProgress; i++)
            {
                var difficulty = engine.CurrentPlayer == hardSide ? Difficulty.Hard : Difficulty.Easy;
                var rules = (IAiMoveProvider)engine.Rules;
                int pit = rules.ChooseAiMove(engine.Board, engine.CurrentPlayer, difficulty)!.Value % 10000;
                await engine.HumanMove(-1, pit);
            }
            if (engine.Result == (hardSide == Player.X ? GameResult.XWins : GameResult.OWins)) hardWins++;
        }
        Assert.True(hardWins >= 3, $"Hard won only {hardWins} of 4");
    }
}
