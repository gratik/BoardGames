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
    [InlineData(GameType.Senterej, true)]    // the werera's buttons are also moves
    [InlineData(GameType.Bao, false)]        // a turn of several choices
    [InlineData(GameType.Yote, true)]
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

    // ── Yoté: a jump and the second piece it takes are one turn ─────

    /// <summary>X to move; squares as the game writes them, a1 at the bottom left.</summary>
    private static Board Yote(int xHand, string x, int oHand, string o)
    {
        var board = new Board(new BoardConfiguration(YoteRules.Size, YoteRules.Size));
        foreach (var (p, hand, squares) in new[] { (Player.X, xHand, x), (Player.O, oHand, o) })
        {
            if (hand > 0) { board.MakeMove(YoteRules.HandOf(p), p, PieceType.Pawn); board.SetCount(YoteRules.HandOf(p), hand); }
            foreach (var square in squares.Split(' ')) board.MakeMove(YoteSq(square), p, PieceType.Pawn);
        }
        return board;
    }

    private static int YoteSq(string square) => YoteRules.Cell('5' - square[1], square[0] - 'a');

    private static MoveReview? ReviewYote(Board board, int from, int to) =>
        new GameReviewer(new YoteRules()) { TimeLimit = Patient }.ReviewMove(0, board, Player.X, (from, to));

    private static MoveReview? ReviewYote(Board board, string from, string to) => ReviewYote(board, YoteSq(from), YoteSq(to));

    [Fact]
    public void Yote_TheFirstPiecePlaced_IsNoMistake()
    {
        var board = new Board(new BoardConfiguration(YoteRules.Size, YoteRules.Size));
        new YoteRules().InitializeBoard(board);
        Assert.Null(ReviewYote(board, YoteRules.HandX, YoteSq("c3")));
    }

    [Fact]
    public void Yote_AJumpAndItsSecondPiece_WinInOneTurn()
    {
        // a3 jumps b3 and takes e5, the last two.
        var board = Yote(5, "a3 f1", 0, "b3 e5");
        Assert.Null(ReviewYote(board, "a3", "c3"));
        var review = ReviewYote(board, "a3", "a4")!;
        Assert.Equal((ReviewVerdict.MissedWin, 1, "a3×c3"), (review.Verdict, review.WinIn, review.Better));
    }

    [Fact]
    public void Yote_TwoWholeCaptures_WinInTwoTurns()
    {
        // Three edge pieces can each jump, and none can be jumped. Two of the four go now; one of the other two moves away, and the last jump takes both.
        var board = Yote(5, "a5 a3 f1", 0, "b5 b3 e1 f3");
        var review = ReviewYote(board, YoteRules.HandX, YoteSq("d4"))!;
        Assert.Equal((ReviewVerdict.MissedWin, 2), (review.Verdict, review.WinIn));
    }

    [Fact]
    public void Yote_AMissedCapture_IsTwoPieces()
    {
        // From the edge a3 can't be jumped back, and b3 can walk away. (A second piece of O's on the board could be attacked as well, which is as good.)
        var board = Yote(5, "a3 f1", 5, "b3");
        var review = ReviewYote(board, "f1", "f2")!;
        Assert.Equal((ReviewVerdict.MissedGain, "2 pieces", "a3×c3"), (review.Verdict, review.Cost, review.Better));
        Assert.Null(ReviewYote(board, "a3", "c3"));
    }

    [Fact]
    public void Yote_StandingWhereItCanBeJumped_LosesTwoPieces()
    {
        var review = ReviewYote(Yote(5, "c3", 5, "e3"), "c3", "d3")!;
        Assert.Equal((ReviewVerdict.Loss, "2 pieces"), (review.Verdict, review.Cost));
    }

    [Fact]
    public void Yote_AReplyThatWinsWithItsSecondPiece_IsABlunder()
    {
        // e3 jumps d3 and takes the last one from the hand.
        var review = ReviewYote(Yote(1, "c3", 5, "e3"), "c3", "d3")!;
        Assert.Equal((ReviewVerdict.Blunder, "e3×c3"), (review.Verdict, review.Threat));
    }

    [Fact]
    public void Yote_TheSecondPiece_IsJudgedToo()
    {
        // e1 is about to jump d1 (f1 stops d1 from jumping it), so it is the one to take.
        var board = Yote(5, "a3 d1", 5, "b3 e1 f1");
        Assert.Null(ReviewYote(board, "a3", "c3"));
        new YoteRules().ExecuteMove(board, YoteSq("a3"), YoteSq("c3"), Player.X);
        Assert.Null(ReviewYote(board, "c3", "e1"));
        var review = ReviewYote(board, YoteSq("c3"), YoteRules.HandO)!;
        Assert.Equal((ReviewVerdict.Loss, "2 pieces", "and e1"), (review.Verdict, review.Cost, review.Better));
    }

    [Fact]
    public void Yote_AnEvenExchange_IsNoMistake()
    {
        // d3 and c4 both guard c3: the jump takes one of them, and the other jumps back.
        var board = Yote(5, "a3", 5, "b3 d3 c4");
        Assert.Null(ReviewYote(board, "a3", "c3"));
    }

    [Theory, InlineData(1), InlineData(2), InlineData(3)]
    public void Yote_WholeGames_EasySlipsMoreThanMedium(int seed)
    {
        var rules = new YoteRules(new Random(seed));
        var board = new Board(new BoardConfiguration(YoteRules.Size, YoteRules.Size));
        rules.InitializeBoard(board);
        List<int> history = [];
        List<Player> movers = [];
        List<Board> positions = [];
        for (int k = 0; k < 300 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            var mover = YoteRules.ToMove(board);
            int move = rules.ChooseAiMove(board, mover, mover == Player.X ? Difficulty.Medium : Difficulty.Easy)!.Value;
            positions.Add(board.Clone()); history.Add(move); movers.Add(mover);
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, mover);
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
        var found = new GameReviewer(rules) { TimeLimit = Patient }.Review(history, movers, i => (positions[i], movers[i]));
        int medium = found.Count(r => r.Mover == Player.X), easy = found.Count - medium;
        Assert.True(easy > medium, $"Easy {easy}, Medium {medium}");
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

    // ── Senterej ─────────────────────────────────────────────────────

    private static (SenterejRules Rules, Board Board) Senterej()
    {
        var rules = new SenterejRules();
        var board = new Board(new BoardConfiguration(8, 8));
        rules.InitializeBoard(board);
        for (int i = 0; i < 64; i++) board.UndoMove(i);
        return (rules, board);
    }

    private static void SenterejPiece(Board board, string square, Player side, PieceType piece)
    {
        board.MakeMove(Sq(square), side, piece);
        if (piece == PieceType.King) board.SetCount(Sq(square), 0);
    }

    [Fact]
    public void Senterej_MateInOneMissedAfterWerera_IsAMissedWin()
    {
        // K+Q+R is not the lone-piece case: Qg7 is mate against the bare king.
        var (rules, board) = Senterej();
        SenterejPiece(board, "f6", Player.X, PieceType.King);
        SenterejPiece(board, "g6", Player.X, PieceType.Rook);
        SenterejPiece(board, "g1", Player.X, PieceType.Rook);
        SenterejPiece(board, "f6", Player.X, PieceType.King);
        SenterejPiece(board, "h8", Player.O, PieceType.King);
        SenterejPiece(board, "a8", Player.O, PieceType.Rook);
        SenterejPiece(board, "a7", Player.O, PieceType.Bishop);
        var reviewer = new GameReviewer(rules) { TimeLimit = Patient };

        var mate = board.Clone();
        rules.ExecuteMove(mate, Sq("g6"), Sq("h6"), Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(mate, Player.O));
        Assert.Null(reviewer.ReviewMove(0, board, Player.X, (Sq("g6"), Sq("h6"))));
        var missed = reviewer.ReviewMove(0, board, Player.X, (Sq("g6"), Sq("g7")))!;
        Assert.Equal((ReviewVerdict.MissedWin, 1), (missed.Verdict, missed.WinIn));
    }

    [Fact]
    public void Senterej_SoundMove_GivesNoVerdict()
    {
        var (rules, board) = Senterej();
        SenterejPiece(board, "f1", Player.X, PieceType.King);
        SenterejPiece(board, "e1", Player.X, PieceType.Rook);
        SenterejPiece(board, "a1", Player.X, PieceType.Bishop);
        SenterejPiece(board, "c3", Player.X, PieceType.Knight);
        SenterejPiece(board, "f8", Player.O, PieceType.King);

        Assert.Null(new GameReviewer(rules) { TimeLimit = Patient }.ReviewMove(0, board, Player.X, (Sq("c3"), Sq("d5"))));
    }

    [Fact]
    public void Senterej_DuringWerera_MoveDoneAndTakeBackHaveNoVerdict()
    {
        var rules = new SenterejRules();
        var board = new Board(new BoardConfiguration(8, 8));
        rules.InitializeBoard(board);

        // This ordinary-looking rook move would be a loss after the rush, but there is no whole-turn verdict here.
        rules.ExecuteMove(board, Sq("g1"), Sq("f3"), Player.X);
        var reviewer = new GameReviewer(rules) { TimeLimit = Patient };
        Assert.Null(reviewer.ReviewMove(0, board, Player.X, (Sq("g1"), Sq("f3"))));
        Assert.Null(reviewer.ReviewMove(0, board, Player.X, (SenterejRules.DoneFrom, 0)));
        Assert.Null(reviewer.ReviewMove(0, board, Player.X, (SenterejRules.BackFrom, 0)));
    }

    [Fact]
    public void Senterej_LonePieceHistoryCanPreventAFalseWinClaim()
    {
        // A lone piece can make the game draw after its seven moves, but the review search gets no history.
        var (rules, board) = Senterej();
        SenterejPiece(board, "f6", Player.X, PieceType.King);
        SenterejPiece(board, "g6", Player.X, PieceType.Queen);
        SenterejPiece(board, "h8", Player.O, PieceType.King);

        Assert.True(rules.InWerera(board) == false);
        Assert.Null(new GameReviewer(rules) { TimeLimit = Patient }.ReviewMove(0, board, Player.X, (Sq("g6"), Sq("h7"))));
    }

    [Fact]
    public void Senterej_WholeGame_NoWereraVerdicts_EasySlipsMoreThanMedium()
    {
        int easy = 0, medium = 0;
        // One whole fixed-seed game keeps this exhaustive review under 30 seconds.
        for (int seed = 1; seed <= 1; seed++)
        {
            var rules = new SenterejRules(new Random(seed));
            var board = new Board(new BoardConfiguration(8, 8));
            rules.InitializeBoard(board);
            var positions = new List<Board> { board.Clone() };
            var history = new List<int>();
            var movers = new List<Player>();
            var mover = Player.X;

            for (int k = 0; k < 300 && rules.CheckResult(board, mover) == GameResult.InProgress; k++)
            {
                int move = rules.ChooseAiMove(board, mover, mover == Player.X ? Difficulty.Medium : Difficulty.Easy, positions)!.Value;
                history.Add(move);
                movers.Add(mover);
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, mover);
                positions.Add(board.Clone());

                var other = mover == Player.X ? Player.O : Player.X;
                if (rules.GetAvailableMoves(board, other).Count == 0 && rules.GetAvailableMoves(board, mover).Count > 0)
                    continue;
                mover = other;
            }

            Assert.NotEmpty(history);
            var found = new GameReviewer(rules) { TimeLimit = TimeSpan.FromMilliseconds(200) }
                .Review(history, movers, i => (positions[i], movers[i]));
            foreach (var review in found)
            {
                Assert.False(rules.InWerera(positions[review.MoveIndex]));
                if (review.Mover == Player.X) medium++; else easy++;
            }
        }
        Assert.True(easy > medium, $"Easy {easy}, Medium {medium}");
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
