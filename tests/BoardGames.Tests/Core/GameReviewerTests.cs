using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Puzzles;
using BoardGames.App.Core.Review;

namespace BoardGames.Tests.Core;

public class GameReviewerTests
{
    /// <summary>Tests judge the verdicts, not the machine's speed.</summary>
    private static readonly TimeSpan Patient = TimeSpan.FromMinutes(5);

    /// <summary>Puzzles found by search: their key is the only move that wins in time, so any other move misses the win.</summary>
    public static TheoryData<string> UniquePuzzles() =>
    [
        "chess-qh5-g6", "chess-qxf7-ne6", "c4-fill-the-gap", "draughts-shut-in", "draughts-last-man",
        "breakthrough-diagonal", "breakthrough-straight", "hex-bridge-to-the-edge", "hnefatafl-corner-run", "xiangqi-advisor",
    ];

    private static async Task<(GameReviewer Reviewer, Board Board, IGameRules Rules)> AtPuzzleAsync(Puzzle puzzle)
    {
        var game = GameCatalog.Get(puzzle.Game);
        var rules = (IGameRules)Activator.CreateInstance(game.RulesType)!;
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), rules], Mock.Of<ILogger<GameEngine>>());
        await engine.RestoreGame(puzzle.Game, GameMode.PvP, Difficulty.Hard,
            new BoardConfiguration(game.BoardSize, game.WinLength ?? game.BoardSize, game.Depth), puzzle.SetupHistory);
        return (new GameReviewer(rules) { TimeLimit = Patient }, engine.Board.Clone(), rules);
    }

    [Theory]
    [MemberData(nameof(UniquePuzzles))]
    public async Task AtAPuzzle_AnyOtherMoveMissesTheWin_AndTheKeyIsFine(string id)
    {
        var puzzle = PuzzleCatalog.Everything.Single(p => p.Id == id);
        Assert.True(GameReviewer.Supports(puzzle.Game));
        var (reviewer, board, rules) = await AtPuzzleAsync(puzzle);

        Assert.Null(reviewer.ReviewMove(0, board, puzzle.Learner, (puzzle.Key.From, puzzle.Key.To)));

        var other = rules.GetAvailableMoves(board, puzzle.Learner)
            .SelectMany(f => rules.GetValidDestinations(board, f, puzzle.Learner).Select(t => (From: f, To: t)))
            .FirstOrDefault(m => m != (puzzle.Key.From, puzzle.Key.To));
        if (other == default) return; // the key is the only legal move (a compulsory capture): nothing to miss
        var review = reviewer.ReviewMove(0, board, puzzle.Learner, other);
        Assert.NotNull(review);
        Assert.Equal(ReviewVerdict.MissedWin, review.Verdict);
        Assert.Equal(puzzle.Moves, review.WinIn);
        var after = board.Clone();
        rules.ExecuteMove(after, puzzle.Key.From, puzzle.Key.To, puzzle.Learner);
        Assert.Equal(MoveNotation.Describe(rules, board, after, puzzle.Key.From, puzzle.Key.To, puzzle.Learner), review.Better);
    }

    [Fact]
    public void FoolsMate_g4_IsABlunder()
    {
        static int Sq(string s) => (8 - (s[1] - '0')) * 8 + (s[0] - 'a');
        var rules = new ChessRules();
        var board = new Board(new BoardConfiguration(8, 8));
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, Sq("f2"), Sq("f3"), Player.X);
        rules.ExecuteMove(board, Sq("e7"), Sq("e5"), Player.O);

        var review = new GameReviewer(rules) { TimeLimit = Patient }.ReviewMove(2, board, Player.X, (Sq("g2"), Sq("g4")));

        Assert.NotNull(review);
        Assert.Equal(ReviewVerdict.Blunder, review.Verdict);
        Assert.Equal("Qh4#", review.Threat);
        Assert.Equal("g4", review.Played);
        Assert.NotEqual("g4", review.Better);
    }

    [Theory]
    [InlineData(GameType.Chess, true)]
    [InlineData(GameType.TicTacToe, true)]
    [InlineData(GameType.Backgammon, false)] // dice
    [InlineData(GameType.Battleship, false)] // hidden ships
    [InlineData(GameType.Go, false)]         // passes, and won on the count
    [InlineData(GameType.Shogi, true)]       // promoting is a button, which the search presses too
    [InlineData(GameType.Mancala, true)]
    [InlineData(GameType.Bao, false)]        // a turn of several choices
    [InlineData(GameType.KnowYourOnions, false)] // a quiz
    public void Supports_OnlyGamesItCanJudge(GameType game, bool supported) => Assert.Equal(supported, GameReviewer.Supports(game));

    // ── Smaller mistakes ────────────────────────────────────────────

    public static TheoryData<GameType> ReviewedGames() =>
        [.. GameCatalog.All.Where(g => GameReviewer.Supports(g.Type) && !g.Solo).Select(g => g.Type)];

    private static (IGameRules Rules, Board Board) Opening(GameType type)
    {
        var game = GameCatalog.Get(type);
        var rules = (IGameRules)Activator.CreateInstance(game.RulesType)!;
        var board = new Board(new BoardConfiguration(game.BoardSize, game.WinLength ?? game.BoardSize, game.Depth));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    [Theory]
    [MemberData(nameof(ReviewedGames))]
    public void EveryReviewedGame_HasAScale_ThatIsZeroSum(GameType type)
    {
        var scale = ReviewScale.For(type);
        Assert.NotNull(scale); // a new two-player game needs an entry in ReviewScale
        Assert.True(scale.Margin > 0);

        // A few moves in: what one side has gained, the other has lost.
        var (rules, board) = Opening(type);
        var random = new Random(5);
        var mover = Player.X;
        for (int i = 0; i < 12 && rules.CheckResult(board, mover) == GameResult.InProgress; i++)
        {
            var moves = rules.GetAvailableMoves(board, mover).SelectMany(f => rules.GetValidDestinations(board, f, mover).Select(t => (f, t))).ToList();
            if (moves.Count > 0)
            {
                var (from, to) = moves[random.Next(moves.Count)];
                rules.ExecuteMove(board, from, to, mover);
            }
            mover = mover == Player.X ? Player.O : Player.X;
        }
        if (type is GameType.Konane or GameType.UltimateTicTacToe) return; // these weigh the two sides' chances differently on purpose
        Assert.Equal(-scale.Score(rules, board, Player.X), scale.Score(rules, board, Player.O));
    }

    private static int Sq(string s) => (8 - (s[1] - '0')) * 8 + (s[0] - 'a');

    /// <summary>Chess after <paramref name="moves"/> ("e2e4 e7e5"), and the verdict on the last of them.</summary>
    private static MoveReview? LastChessMove(string moves)
    {
        var (rules, board) = Opening(GameType.Chess);
        var list = moves.Split(' ').Select(m => (From: Sq(m[..2]), To: Sq(m[2..]))).ToList();
        var mover = Player.X;
        foreach (var (from, to) in list.SkipLast(1))
        {
            rules.ExecuteMove(board, from, to, mover);
            mover = mover == Player.X ? Player.O : Player.X;
        }
        return new GameReviewer(rules) { TimeLimit = Patient }.ReviewMove(list.Count - 1, board, mover, list[^1]);
    }

    [Fact]
    public void Chess_ABishopPutWhereItCanBeTaken_IsALoss()
    {
        var review = LastChessMove("e2e4 e7e5 f1c4 f8a3");
        Assert.NotNull(review);
        Assert.Equal(ReviewVerdict.Loss, review.Verdict);
        Assert.Equal("a knight or bishop", review.Cost);
        Assert.Contains("a3", review.Threat);
        Assert.False(review.Decisive);
    }

    [Fact]
    public void Chess_NotTakingAFreeQueen_IsAMissedChance()
    {
        var review = LastChessMove("e2e4 e7e5 d1h5 b8c6 h5g6 a7a6");
        Assert.NotNull(review);
        Assert.Equal(ReviewVerdict.MissedGain, review.Verdict);
        Assert.Equal("a queen", review.Cost);
        Assert.Contains("xg6", review.Better);
    }

    [Theory]
    [InlineData("e2e4 e7e5 g1f3")]                     // a quiet developing move
    [InlineData("e2e4 e7e5 g1f3 b8c6 f1b5 a7a6 b5c6")] // a bishop for a knight: an even trade
    [InlineData("e2e4 d7d5 e4d5 d8d5")]                // taking back
    public void Chess_SoundMoves_AreLeftAlone(string moves) => Assert.Null(LastChessMove(moves));

    [Fact]
    public void DotsAndBoxes_DrawingTheThirdSide_GivesTheBoxAway()
    {
        var (rules, board) = Opening(GameType.DotsAndBoxes);
        int box = DotsAndBoxesRules.AllBoxes().First();
        var sides = rules.GetValidDestinations(board, -1, Player.X).Where(l => DotsAndBoxesRules.BoxesBeside(l).Contains(box)).ToList();
        rules.ExecuteMove(board, -1, sides[0], Player.X);
        rules.ExecuteMove(board, -1, sides[1], Player.O);

        var review = new GameReviewer(rules) { TimeLimit = Patient }.ReviewMove(2, board, Player.X, (-1, sides[2]));

        Assert.NotNull(review);
        Assert.Equal(ReviewVerdict.Loss, review.Verdict);
        Assert.Equal("a box", review.Cost);
        var elsewhere = rules.GetValidDestinations(board, -1, Player.X).Last();
        Assert.Null(new GameReviewer(rules) { TimeLimit = Patient }.ReviewMove(2, board, Player.X, (-1, elsewhere)));
    }

    [Fact]
    public void Nim_GivingUpAWonPosition_IsKnownExactly()
    {
        // 3-4-5: taking two from the three-heap wins; taking one doesn't.
        var rules = new NimRules();
        var board = new Board(new BoardConfiguration(NimRules.Size, NimRules.Size) { Variant = 2 });
        rules.InitializeBoard(board);
        var (heap, leave) = NimRules.WinningMove(NimRules.Heaps(board), misere: false)!.Value;

        var reviewer = new GameReviewer(rules) { TimeLimit = Patient };
        Assert.Null(reviewer.ReviewMove(0, board, Player.X, (-1, heap * NimRules.Size + leave)));
        var review = reviewer.ReviewMove(0, board, Player.X, (-1, heap * NimRules.Size + leave + 1));
        Assert.NotNull(review);
        Assert.True(review.Solved);
        Assert.Equal(ReviewVerdict.MissedWin, review.Verdict);
    }

    [Fact]
    public void ReviewingAGame_SaysWhichMoveItIsAt_AndCanBeStopped()
    {
        var (rules, board) = Opening(GameType.Chess);
        int[] history = [(Sq("e2") + 1) * 10000 + Sq("e4"), (Sq("e7") + 1) * 10000 + Sq("e5")];
        var seen = new List<int>();
        using var stop = new CancellationTokenSource();
        Assert.Throws<OperationCanceledException>(() => new GameReviewer(rules).Review(history, [Player.X, Player.O], _ => (board, Player.X), null, stop.Token,
            i => { seen.Add(i); stop.Cancel(); }));
        Assert.Equal([0], seen);
    }
}
