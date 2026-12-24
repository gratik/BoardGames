using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Personalities;
using BoardGames.App.Core.Services.Strategies;

namespace BoardGames.Tests.Core;

/// <summary>The computer personalities' styles, checked on real positions from random play.</summary>
public class PersonalityTests
{
    private static GameEngine CreateEngine()
    {
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        var rules = GameCatalog.All.Select(g => (IGameRules)Activator.CreateInstance(g.RulesType)!).ToArray();
        return new GameEngine(ai, rules, Mock.Of<ILogger<GameEngine>>());
    }

    private static List<int> AllMoves(Board board, Player player, IGameRules rules) =>
        rules.GetAvailableMoves(board, player)
            .SelectMany(f => rules.GetValidDestinations(board, f, player).Select(t => (f + 1) * 10000 + t))
            .ToList();

    /// <summary>Positions from random two-player play, each with the side to move and moves to choose from.</summary>
    private static async Task<List<(Board Board, Player Player, IGameRules Rules)>> PositionsAsync(GameType game, int count)
    {
        var positions = new List<(Board, Player, IGameRules)>();
        var random = new Random(7);
        var engine = CreateEngine();
        while (positions.Count < count)
        {
            await engine.StartGame(game, GameMode.PvP, Difficulty.Medium, new BoardConfiguration(8, 8));
            for (int ply = 0; ply < 40 && engine.Result == GameResult.InProgress; ply++)
            {
                var moves = AllMoves(engine.Board, engine.CurrentPlayer, engine.Rules);
                if (moves.Count == 0) break;
                if (ply % 4 == 3) positions.Add((engine.Board.Clone(), engine.CurrentPlayer, engine.Rules));
                int m = moves[random.Next(moves.Count)];
                await engine.HumanMove(m / 10000 - 1, m % 10000);
            }
        }
        return positions.Take(count).ToList();
    }

    private static int Taken(Board board, Player player, IGameRules rules, int move)
    {
        var opponent = player == Player.X ? Player.O : Player.X;
        var after = board.Clone();
        rules.ExecuteMove(after, move / 10000 - 1, move % 10000, player);
        return StyledMoves.PiecesOf(board, opponent) - StyledMoves.PiecesOf(after, opponent);
    }

    [Theory]
    [InlineData(GameType.Breakthrough)]
    [InlineData(GameType.Othello)]
    public async Task Aggressive_TakesTheMostPiecesItCan(GameType game)
    {
        foreach (var (board, player, rules) in await PositionsAsync(game, 25))
        {
            if (WeightedStrategy.WinOrBlock(board, player, rules) is not null) continue; // a win or a block comes first
            int chosen = StyledMoves.Choose(board, player, rules, AiStyle.Aggressive, null, new Random(1));
            int most = AllMoves(board, player, rules).Max(m => Taken(board, player, rules, m));
            Assert.Equal(most, Taken(board, player, rules, chosen));
        }
    }

    [Theory]
    [InlineData(GameType.Breakthrough)]
    [InlineData(GameType.Othello)]
    public async Task Hoarder_LeavesTheLeastToTake(GameType game)
    {
        int KeptAfterBestReply(Board board, Player player, IGameRules rules, int move)
        {
            var opponent = player == Player.X ? Player.O : Player.X;
            var after = board.Clone();
            rules.ExecuteMove(after, move / 10000 - 1, move % 10000, player);
            int kept = StyledMoves.PiecesOf(after, player);
            foreach (var reply in AllMoves(after, opponent, rules))
            {
                var next = after.Clone();
                rules.ExecuteMove(next, reply / 10000 - 1, reply % 10000, opponent);
                kept = Math.Min(kept, StyledMoves.PiecesOf(next, player));
            }
            return kept;
        }

        foreach (var (board, player, rules) in await PositionsAsync(game, 25))
        {
            if (WeightedStrategy.WinOrBlock(board, player, rules) is not null) continue;
            int chosen = StyledMoves.Choose(board, player, rules, AiStyle.Hoarder, null, new Random(1));
            int best = AllMoves(board, player, rules).Max(m => KeptAfterBestReply(board, player, rules, m));
            Assert.Equal(best, KeptAfterBestReply(board, player, rules, chosen));
        }
    }

    [Fact]
    public async Task Copycat_MirrorsTheLastMove()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.TicTacToe, GameMode.PvP, Difficulty.Medium, BoardConfiguration.Default);
        await engine.HumanMove(-1, 1); // top middle

        int reply = StyledMoves.Choose(engine.Board, Player.O, engine.Rules, AiStyle.Copycat, engine.MoveHistory[^1], new Random(1));

        Assert.Equal(7, reply); // bottom middle: the same square, turned half way round
        Assert.True(StyledMoves.IsMirrorOf(engine.Board, reply, engine.MoveHistory[^1]));
    }

    [Fact]
    public async Task Copycat_StillBlocksAWin_BeforeCopying()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.TicTacToe, GameMode.PvP, Difficulty.Medium, BoardConfiguration.Default);
        foreach (int cell in new[] { 0, 4, 1 }) await engine.HumanMove(-1, cell); // X threatens the top row

        int reply = StyledMoves.Choose(engine.Board, Player.O, engine.Rules, AiStyle.Copycat, engine.MoveHistory[^1], new Random(1));

        Assert.Equal(2, reply);
    }

    [Fact]
    public void Personalities_HaveDistinctNamesStylesAndLines()
    {
        Assert.Equal(PersonalityCatalog.All.Count, PersonalityCatalog.All.Select(p => p.Id).Distinct().Count());
        var styles = PersonalityCatalog.All.Select(p => p.Style).Where(s => s != AiStyle.None).ToList(); // the others play a plain level
        Assert.Equal(styles.Count, styles.Distinct().Count());
        Assert.All(PersonalityCatalog.All, p =>
        {
            Assert.True(p.Style == AiStyle.None || p.Level == Difficulty.Medium); // a style plays on top of Medium
            Assert.All(new[] { p.Hello, p.Taunt, p.Gloat, p.Concede, p.Shrug, p.Ahead, p.Behind, p.AllSquare, p.WonLast, p.LostLast }, lines => Assert.NotEmpty(lines));
        });
    }

    // ── Games with their own computer: the style nudges that computer's move ──

    private static int Move(int from, int to) => (from + 1) * 10000 + to;

    /// <summary>White: king g1, rook a1. Black: king h8, a knight on a5, and (if asked) a pawn on b6 guarding it.</summary>
    private static Board KnightOnA5(bool guarded)
    {
        var board = new Board(new BoardConfiguration(8, 8));
        board.MakeMove(62, Player.X, PieceType.King);
        board.MakeMove(56, Player.X, PieceType.Rook);
        board.MakeMove(7, Player.O, PieceType.King);
        board.MakeMove(24, Player.O, PieceType.Knight);
        if (guarded) board.MakeMove(17, Player.O, PieceType.Pawn);
        return board;
    }

    [Fact]
    public void Blaze_InChess_TakesAFreePiece_OverTheGamesQuietMove()
    {
        var board = KnightOnA5(guarded: false);
        int quiet = Move(62, 61); // Kf1
        int chosen = StyledMoves.Nudge(board, Player.X, new ChessRules(), AiStyle.Aggressive, null, quiet, new Random(1));
        Assert.Equal(Move(56, 24), chosen); // Rxa5
    }

    [Fact]
    public void Blaze_InChess_LeavesAGuardedPiece_WhereTakingItLosesTheRook()
    {
        var board = KnightOnA5(guarded: true);
        int quiet = Move(62, 61);
        int chosen = StyledMoves.Nudge(board, Player.X, new ChessRules(), AiStyle.Aggressive, null, quiet, new Random(1));
        Assert.Equal(quiet, chosen);
    }

    [Fact]
    public void Magpie_InChess_MovesAnAttackedRookAway()
    {
        // The rook on a1 is attacked by the knight on b3; the game's own move here (a king step) would leave it.
        var board = new Board(new BoardConfiguration(8, 8));
        board.MakeMove(62, Player.X, PieceType.King);
        board.MakeMove(56, Player.X, PieceType.Rook);
        board.MakeMove(7, Player.O, PieceType.King);
        board.MakeMove(41, Player.O, PieceType.Knight); // b3
        var rules = new ChessRules();
        int chosen = StyledMoves.Nudge(board, Player.X, rules, AiStyle.Hoarder, null, Move(62, 61), new Random(1));
        Assert.NotEqual(Move(62, 61), chosen);
        var after = board.Clone();
        rules.ExecuteMove(after, chosen / 10000 - 1, chosen % 10000, Player.X);
        Assert.All(AllMoves(after, Player.O, rules), r =>
        {
            var next = after.Clone();
            rules.ExecuteMove(next, r / 10000 - 1, r % 10000, Player.O);
            Assert.Equal(2, StyledMoves.PiecesOf(next, Player.X)); // nothing left to take
        });
    }

    [Fact]
    public void AThrowOfTheDice_IsNeverNudged()
    {
        var board = new Board(new BoardConfiguration(PulucRules.Size, PulucRules.Size));
        var rules = new PulucRules();
        rules.InitializeBoard(board);
        int throwMove = Move(PulucRules.ThrowFrom + 3, PulucRules.KernelsCell);
        foreach (var style in new[] { AiStyle.Aggressive, AiStyle.Hoarder, AiStyle.Copycat })
            Assert.Equal(throwMove, StyledMoves.Nudge(board, Player.X, rules, style, null, throwMove, new Random(1)));
    }

    [Fact]
    public async Task Personalities_PlayChess_AgainstTheGamesOwnComputer_WithoutBreakingAnyRule()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.Chess, GameMode.PvC, Difficulty.Medium, new BoardConfiguration(8, 8));
        engine.Style = AiStyle.Aggressive;
        for (int i = 0; i < 40 && engine.Result == GameResult.InProgress; i++)
        {
            var moves = AllMoves(engine.Board, engine.CurrentPlayer, engine.Rules);
            int m = moves[i * 7 % moves.Count];
            await engine.HumanMove(m / 10000 - 1, m % 10000);
            if (engine.Result == GameResult.InProgress) await engine.TriggerAiMove();
        }
    }
}
