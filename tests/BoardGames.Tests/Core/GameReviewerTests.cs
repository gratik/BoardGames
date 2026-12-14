using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Puzzles;
using BoardGames.App.Core.Review;

namespace BoardGames.Tests.Core;

public class GameReviewerTests
{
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
        return (new GameReviewer(rules), engine.Board.Clone(), rules);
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

        var review = new GameReviewer(rules).ReviewMove(2, board, Player.X, (Sq("g2"), Sq("g4")));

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
    [InlineData(GameType.Shogi, false)]      // drops come through actions the search doesn't see
    public void Supports_OnlyGamesItCanJudge(GameType game, bool supported) => Assert.Equal(supported, GameReviewer.Supports(game));
}
