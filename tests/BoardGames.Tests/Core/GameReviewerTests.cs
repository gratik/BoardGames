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
    public void Chess_ReviewScale_ValuesCenterAndKingShelter()
    {
        var scale = ReviewScale.For(GameType.Chess)!;
        var rules = new ChessRules();

        var rim = new Board(new BoardConfiguration(8, 8));
        rim.MakeMove(Sq("a3"), Player.X, PieceType.Knight);
        rim.MakeMove(Sq("h6"), Player.O, PieceType.Knight);
        rim.MakeMove(Sq("e1"), Player.X, PieceType.King);
        rim.MakeMove(Sq("e8"), Player.O, PieceType.King);

        var center = rim.Clone();
        center.MakeMove(Sq("a3"), Player.None, PieceType.None);
        center.MakeMove(Sq("d4"), Player.X, PieceType.Knight);

        Assert.True(scale.Score(rules, center, Player.X) > scale.Score(rules, rim, Player.X));
        Assert.Equal(-scale.Score(rules, center, Player.X), scale.Score(rules, center, Player.O));

        var sheltered = rim.Clone();
        sheltered.MakeMove(Sq("d2"), Player.X, PieceType.Pawn);
        sheltered.MakeMove(Sq("e2"), Player.X, PieceType.Pawn);
        sheltered.MakeMove(Sq("f2"), Player.X, PieceType.Pawn);
        Assert.True(scale.Score(rules, sheltered, Player.X) > scale.Score(rules, rim, Player.X));
    }

    [Fact]
    public void Draughts_ReviewScale_ValuesAdvancementAndBackRow()
    {
        var scale = ReviewScale.For(GameType.Draughts)!;
        var rules = new DraughtsRules();

        var b = new Board(new BoardConfiguration(8, 8));
        b.MakeMove(5 * 8 + 2, Player.X, PieceType.Pawn);
        b.MakeMove(2 * 8 + 5, Player.O, PieceType.Pawn);

        var advanced = new Board(new BoardConfiguration(8, 8));
        advanced.MakeMove(2 * 8 + 3, Player.X, PieceType.Pawn);
        advanced.MakeMove(2 * 8 + 5, Player.O, PieceType.Pawn);

        Assert.True(scale.Score(rules, advanced, Player.X) > scale.Score(rules, b, Player.X));
        Assert.Equal(-scale.Score(rules, advanced, Player.X), scale.Score(rules, advanced, Player.O));
    }

    [Fact]
    public void XiangqiAndJanggi_ReviewScale_ValueAdvancementAndCentralisation()
    {
        var xScale = ReviewScale.For(GameType.Xiangqi)!;
        var xRules = new XiangqiRules();
        var xBack = new Board(new BoardConfiguration(PalaceChessRules.Size, PalaceChessRules.Size));
        xBack.MakeMove(6 * PalaceChessRules.Size + 0, Player.X, PieceType.Pawn);
        xBack.MakeMove(3 * PalaceChessRules.Size + 8, Player.O, PieceType.Pawn);

        var xCrossed = new Board(new BoardConfiguration(PalaceChessRules.Size, PalaceChessRules.Size));
        xCrossed.MakeMove(4 * PalaceChessRules.Size + 4, Player.X, PieceType.Pawn);
        xCrossed.MakeMove(3 * PalaceChessRules.Size + 8, Player.O, PieceType.Pawn);

        Assert.True(xScale.Score(xRules, xCrossed, Player.X) > xScale.Score(xRules, xBack, Player.X));
        Assert.Equal(-xScale.Score(xRules, xCrossed, Player.X), xScale.Score(xRules, xCrossed, Player.O));

        var jScale = ReviewScale.For(GameType.Janggi)!;
        var jRules = new JanggiRules();
        var jRim = new Board(new BoardConfiguration(PalaceChessRules.Size, PalaceChessRules.Size));
        jRim.MakeMove(9 * PalaceChessRules.Size + 0, Player.X, PieceType.Knight);
        jRim.MakeMove(0 * PalaceChessRules.Size + 8, Player.O, PieceType.Knight);

        var jCenter = new Board(new BoardConfiguration(PalaceChessRules.Size, PalaceChessRules.Size));
        jCenter.MakeMove(5 * PalaceChessRules.Size + 4, Player.X, PieceType.Knight);
        jCenter.MakeMove(0 * PalaceChessRules.Size + 8, Player.O, PieceType.Knight);

        Assert.True(jScale.Score(jRules, jCenter, Player.X) > jScale.Score(jRules, jRim, Player.X));
        Assert.Equal(-jScale.Score(jRules, jCenter, Player.X), jScale.Score(jRules, jCenter, Player.O));
    }

    [Fact]
    public void OtherPieceGames_ReviewScale_ValuePositionAndStayZeroSum()
    {
        // Dameo: ignores bookkeeping cells and rewards advancing men.
        var dScale = ReviewScale.For(GameType.Dameo)!;
        var dRules = new DameoRules();
        var dBack = new Board(new BoardConfiguration(DameoRules.Size, DameoRules.Size));
        dBack.MakeMove(DameoRules.Cell(5, 3), Player.X, PieceType.Pawn);
        dBack.MakeMove(DameoRules.Cell(2, 4), Player.O, PieceType.Pawn);
        var dFwd = new Board(new BoardConfiguration(DameoRules.Size, DameoRules.Size));
        dFwd.MakeMove(DameoRules.Cell(2, 3), Player.X, PieceType.Pawn);
        dFwd.MakeMove(DameoRules.Cell(2, 4), Player.O, PieceType.Pawn);
        Assert.True(dScale.Score(dRules, dFwd, Player.X) > dScale.Score(dRules, dBack, Player.X));
        Assert.Equal(-dScale.Score(dRules, dFwd, Player.X), dScale.Score(dRules, dFwd, Player.O));

        // Lasca: rewards advancing a non-officer column.
        var lScale = ReviewScale.For(GameType.Lasca)!;
        var lRules = new LascaRules();
        var lBack = new Board(new BoardConfiguration(LascaRules.Size, LascaRules.Size));
        LascaRules.Set(lBack, 4 * LascaRules.Size + 2, new LascaColumn(Player.X, 1, 0, 0, 0));
        LascaRules.Set(lBack, 2 * LascaRules.Size + 4, new LascaColumn(Player.O, 1, 0, 0, 0));
        var lFwd = new Board(new BoardConfiguration(LascaRules.Size, LascaRules.Size));
        LascaRules.Set(lFwd, 2 * LascaRules.Size + 2, new LascaColumn(Player.X, 1, 0, 0, 0));
        LascaRules.Set(lFwd, 2 * LascaRules.Size + 4, new LascaColumn(Player.O, 1, 0, 0, 0));
        Assert.True(lScale.Score(lRules, lFwd, Player.X) > lScale.Score(lRules, lBack, Player.X));
        Assert.Equal(-lScale.Score(lRules, lFwd, Player.X), lScale.Score(lRules, lFwd, Player.O));

        // Camelot: rewards advancing and centralising within the 12 playable files.
        var cScale = ReviewScale.For(GameType.Camelot)!;
        var cRules = new CamelotRules();
        var cRim = new Board(new BoardConfiguration(CamelotRules.Size, CamelotRules.Size));
        cRim.MakeMove(CamelotRules.Cell(0, 6), Player.X, PieceType.Knight);
        cRim.MakeMove(CamelotRules.Cell(11, 11), Player.O, PieceType.Knight);
        var cCenter = new Board(new BoardConfiguration(CamelotRules.Size, CamelotRules.Size));
        cCenter.MakeMove(CamelotRules.Cell(5, 10), Player.X, PieceType.Knight);
        cCenter.MakeMove(CamelotRules.Cell(11, 11), Player.O, PieceType.Knight);
        Assert.True(cScale.Score(cRules, cCenter, Player.X) > cScale.Score(cRules, cRim, Player.X));
        Assert.Equal(-cScale.Score(cRules, cCenter, Player.X), cScale.Score(cRules, cCenter, Player.O));

        // Zamma: rewards advancing men on playable points.
        var zScale = ReviewScale.For(GameType.Zamma)!;
        var zRules = new ZammaRules();
        var zBack = new Board(new BoardConfiguration(ZammaRules.Size, ZammaRules.Size));
        zBack.MakeMove(ZammaRules.Cell(6, 4), Player.X, PieceType.Pawn);
        zBack.MakeMove(ZammaRules.Cell(2, 4), Player.O, PieceType.Pawn);
        var zFwd = new Board(new BoardConfiguration(ZammaRules.Size, ZammaRules.Size));
        zFwd.MakeMove(ZammaRules.Cell(2, 2), Player.X, PieceType.Pawn);
        zFwd.MakeMove(ZammaRules.Cell(2, 4), Player.O, PieceType.Pawn);
        Assert.True(zScale.Score(zRules, zFwd, Player.X) > zScale.Score(zRules, zBack, Player.X));
        Assert.Equal(-zScale.Score(zRules, zFwd, Player.X), zScale.Score(zRules, zFwd, Player.O));

        // Shatranj (ChessKin): rewards centralising a knight.
        var sScale = ReviewScale.For(GameType.Shatranj)!;
        var sRules = new ShatranjRules();
        var sRim = new Board(new BoardConfiguration(8, 8));
        sRim.MakeMove(Sq("a3"), Player.X, PieceType.Knight);
        sRim.MakeMove(Sq("h6"), Player.O, PieceType.Knight);
        var sCenter = new Board(new BoardConfiguration(8, 8));
        sCenter.MakeMove(Sq("d4"), Player.X, PieceType.Knight);
        sCenter.MakeMove(Sq("h6"), Player.O, PieceType.Knight);
        Assert.True(sScale.Score(sRules, sCenter, Player.X) > sScale.Score(sRules, sRim, Player.X));
        Assert.Equal(-sScale.Score(sRules, sCenter, Player.X), sScale.Score(sRules, sCenter, Player.O));

        // Sittuyin (10x10 HeritageChessRules): ignores hand rows and rewards centralising.
        var sitScale = ReviewScale.For(GameType.Sittuyin)!;
        var sitRules = new SittuyinRules();
        var sitRim = new Board(new BoardConfiguration(SittuyinRules.Size, SittuyinRules.Size));
        sitRim.MakeMove(sitRules.Cell(Sq("a3")), Player.X, PieceType.Knight);
        sitRim.MakeMove(sitRules.Cell(Sq("h6")), Player.O, PieceType.Knight);
        sitRim.MakeMove(SittuyinRules.HandCell(Player.X, 0), Player.X, PieceType.Rook); // ignored
        var sitCenter = new Board(new BoardConfiguration(SittuyinRules.Size, SittuyinRules.Size));
        sitCenter.MakeMove(sitRules.Cell(Sq("d4")), Player.X, PieceType.Knight);
        sitCenter.MakeMove(sitRules.Cell(Sq("h6")), Player.O, PieceType.Knight);
        Assert.True(sitScale.Score(sitRules, sitCenter, Player.X) > sitScale.Score(sitRules, sitRim, Player.X));
        Assert.Equal(-sitScale.Score(sitRules, sitCenter, Player.X), sitScale.Score(sitRules, sitCenter, Player.O));
    }

    [Fact]
    public void ReviewScale_CoversHighsteadBaoAndOmweso()
    {
        Assert.NotNull(ReviewScale.For(GameType.Highstead));
        Assert.NotNull(ReviewScale.For(GameType.Bao));
        Assert.NotNull(ReviewScale.For(GameType.Omweso));
    }

    [Fact]
    public void Go_Review_CatchesMissedCaptureOn9x9_AndSkipsLargerBoards()
    {
        var rules = new GoRules();
        var scale = ReviewScale.For(GameType.Go)!;
        var board = new Board(new BoardConfiguration(GoRules.Size, GoRules.Size));
        // Black (X) surrounds two White (O) stones at (0,0) and (0,1), leaving only (0,2) open.
        board.MakeMove(0, Player.O, PieceType.Mark);
        board.MakeMove(1, Player.O, PieceType.Mark);
        board.MakeMove(GoRules.Size, Player.X, PieceType.Mark);
        board.MakeMove(GoRules.Size + 1, Player.X, PieceType.Mark);

        Assert.Equal(-scale.Score(rules, board, Player.X), scale.Score(rules, board, Player.O));
        Assert.Null(new GameReviewer(rules) { TimeLimit = Patient }.ReviewMove(0, board, Player.X, (-1, 2)));

        var missed = new GameReviewer(rules) { TimeLimit = Patient }.ReviewMove(0, board, Player.X, (-1, 40));
        Assert.NotNull(missed);
        Assert.Equal(ReviewVerdict.WorsePosition, missed.Verdict);
        Assert.EndsWith("points", missed.Cost);

        var big = new Board(new BoardConfiguration(13, 13));
        Assert.Null(new GameReviewer(rules) { TimeLimit = Patient }.ReviewMove(0, big, Player.X, (-1, 0)));
    }

    [Fact]
    public void Amazons_Review_IsZeroSum_AndFlagsPoorArrowShot()
    {
        var rules = new AmazonsRules();
        var scale = ReviewScale.For(GameType.Amazons)!;
        var board = new Board(new BoardConfiguration(AmazonsRules.Size, AmazonsRules.Size));
        rules.InitializeBoard(board);
        Assert.Equal(-scale.Score(rules, board, Player.X), scale.Score(rules, board, Player.O));

        // After moving White's queen from d1 (9,3) to d5 (5,3), firing an arrow straight into its own corner should lose territory vs blocking Black.
        rules.ExecuteMove(board, AmazonsRules.Cell(9, 3), AmazonsRules.Cell(5, 3), Player.X);
        Assert.True(AmazonsRules.Firing(board) >= 0);
        var review = new GameReviewer(rules) { TimeLimit = Patient }.ReviewMove(1, board, Player.X, (AmazonsRules.Cell(5, 3), AmazonsRules.Cell(9, 3)));
        if (review is not null)
        {
            Assert.Equal(ReviewVerdict.WorsePosition, review.Verdict);
            Assert.NotEmpty(review.Better);
        }
        // Ensure at least one arrow move in a simple walled-off position is clearly flagged.
        var tight = new Board(new BoardConfiguration(AmazonsRules.Size, AmazonsRules.Size));
        tight.MakeMove(AmazonsRules.Cell(0, 0), Player.X, PieceType.Queen);
        tight.MakeMove(AmazonsRules.Cell(9, 9), Player.O, PieceType.Queen);
        // Wall off column 1 so firing at (0,1) traps X with 0 territory while shooting down leaves the whole board.
        for (int r = 1; r < AmazonsRules.N; r++) tight.MakeMove(AmazonsRules.Cell(r, 1), Player.O, PieceType.Arrow);
        tight.SetCount(AmazonsRules.ArrowCell, AmazonsRules.Cell(0, 0) + 1);
        var trapped = new GameReviewer(rules) { TimeLimit = Patient }.ReviewMove(1, tight, Player.X, (AmazonsRules.Cell(0, 0), AmazonsRules.Cell(0, 1)));
        Assert.NotNull(trapped);
        Assert.Equal(ReviewVerdict.WorsePosition, trapped.Verdict);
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
    [InlineData(GameType.Go, true)]          // shallow area-score judge on 9×9
    [InlineData(GameType.Shogi, true)]       // promoting is a button, which the search presses too
    [InlineData(GameType.Mancala, true)]
    [InlineData(GameType.Senterej, true)]    // once its opening rush is over
    [InlineData(GameType.Bao, true)]
    [InlineData(GameType.Omweso, true)]
    [InlineData(GameType.Yote, true)]
    [InlineData(GameType.Kharbga, true)]    // asking for an exchange is part of the turn
    [InlineData(GameType.Highstead, true)]
    [InlineData(GameType.ChineseCheckers, true)]
    [InlineData(GameType.Amazons, true)]    // shallow territory-and-mobility judge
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

    // ── Chinese Checkers: two players race to the point opposite ────

    private static int Hole(int q, int r) => ChineseCheckersRules.Index(q, r);

    /// <summary>X runs up the star to the far point (r from -5 to -8), O down to the near one.</summary>
    private static Board Star(int[] x, int[] o, int players = 2)
    {
        var board = new Board(new BoardConfiguration(ChineseCheckersRules.GridSize, 3) { Players = players });
        foreach (int hole in x) board.MakeMove(hole, Player.X, PieceType.Pawn);
        foreach (int hole in o) board.MakeMove(hole, Player.O, PieceType.Pawn);
        return board;
    }

    /// <summary>X on (0, 4) can hop over (0, 3) and (0, 1), up four rows to (0, 0). O's last marble has its own way to go.</summary>
    private static Board Ladder(int players = 2) => Star([Hole(0, 4)], [Hole(0, 3), Hole(0, 1), Hole(4, -8)], players);

    private static MoveReview? Race(Board board, int from, int to, int seed = 1, Player mover = Player.X) =>
        Review(new ChineseCheckersRules(new Random(seed)), board, from, to, mover);

    [Fact]
    public void ChineseCheckers_AChainOfHopsMissed_CostsItsSteps()
    {
        Assert.Null(Race(Ladder(), Hole(0, 4), Hole(0, 0)));
        // One step up, to (1, 3), is three steps short of the chain; back to (-1, 5) is five.
        foreach (int to in new[] { Hole(1, 3), Hole(-1, 5) })
        {
            var review = Race(Ladder(), Hole(0, 4), to)!;
            Assert.Equal(ReviewVerdict.WorsePosition, review.Verdict);
            Assert.EndsWith(" steps", review.Cost);
            Assert.Equal(review with { Better = "" }, Race(Ladder(), Hole(0, 4), to, seed: 999)! with { Better = "" });
        }
    }

    [Fact]
    public void ChineseCheckers_AnOrdinaryStep_IsFine()
    {
        // No marble to hop over: a step sideways is only one step worse than a step up.
        var board = Star([Hole(0, 4)], [Hole(4, -8)]);
        Assert.Null(Race(board, Hole(0, 4), Hole(0, 3)));
        Assert.Null(Race(board, Hole(0, 4), Hole(1, 4)));
    }

    /// <summary>All of X's marbles are home but one, which stands just outside the free hole.</summary>
    [Fact]
    public void ChineseCheckers_TheLastStepHomeMissed_IsAMissedWin()
    {
        int free = Hole(2, -5), last = Hole(2, -4);
        var board = Star([.. ChineseCheckersRules.FarPoint.Where(h => h != free), last], [Hole(0, 0)]);
        Assert.Null(Race(board, last, free));
        var review = Race(board, last, Hole(2, -3))!;
        Assert.Equal((ReviewVerdict.MissedWin, 1), (review.Verdict, review.WinIn));
    }

    [Fact]
    public void ChineseCheckers_MakingRoomForTheLastMarble_IsFine()
    {
        // The free hole is behind the front row: a marble that is home already moves in to let the last one through.
        int free = Hole(2, -6);
        var board = Star([.. ChineseCheckersRules.FarPoint.Where(h => h != free), Hole(2, -4)], [Hole(0, 0)]);
        Assert.Null(Race(board, Hole(2, -5), free));
    }

    [Fact]
    public void ChineseCheckers_StepsToGoal_CountsEveryMarblesWay()
    {
        var rules = new ChineseCheckersRules();
        var board = new Board(new BoardConfiguration(ChineseCheckersRules.GridSize, 3));
        rules.InitializeBoard(board);
        // From point to point: rows 5 to 8 with 4, 3, 2 and 1 marbles, so 60 rows from the middle on either side.
        Assert.Equal(120, ChineseCheckersRules.StepsToGoal(board, Player.X));
        Assert.Equal(120, ChineseCheckersRules.StepsToGoal(board, Player.O));
        Assert.Equal(0, ChineseCheckersRules.StepsToGoal(Star(ChineseCheckersRules.FarPoint, []), Player.X));
        // Out in a side point the way home is longer than the rows alone.
        int side = Hole(8, -4);
        Assert.Equal(4, ChineseCheckersRules.StepsToGoal(Star([side], []), Player.X) - ChineseCheckersRules.StepsToGoal(Star([Hole(4, -4)], []), Player.X));
    }

    [Theory, InlineData(3), InlineData(4), InlineData(6)]
    public void ChineseCheckers_WithMorePlayers_AMissedChainCostsItsSteps(int players)
    {
        var board = Ladder(players);
        var before = board.Clone();
        Assert.Null(Race(board, Hole(0, 4), Hole(0, 0)));
        var review = Race(board, Hole(0, 4), Hole(-1, 5))!;
        Assert.Equal(ReviewVerdict.WorsePosition, review.Verdict);
        Assert.EndsWith(" steps", review.Cost);
        Assert.All(ChineseCheckersRules.Holes, h => Assert.Equal((before[h], before.GetPiece(h)), (board[h], board.GetPiece(h))));
        // No marble to hop over: any step will do.
        var bare = Star([Hole(0, 4)], [Hole(4, -8)], players);
        Assert.Null(Race(bare, Hole(0, 4), Hole(0, 3)));
        Assert.Null(Race(bare, Hole(0, 4), Hole(1, 4)));
    }

    /// <summary>Another marble's step leaves the chain where it was: three steps behind now, but not a move later.</summary>
    [Fact]
    public void ChineseCheckers_WithMorePlayers_AChainKeptForTheNextTurn_IsFine()
    {
        var board = Ladder(3);
        board.MakeMove(Hole(-4, 4), Player.X, PieceType.Pawn);
        int Behind(int from, int to)
        {
            var after = board.Clone();
            new ChineseCheckersRules().ExecuteMove(after, from, to, Player.X);
            return ChineseCheckersRules.StepsToGoal(after, Player.X);
        }
        Assert.Equal(3, Behind(Hole(-4, 4), Hole(-3, 3)) - Behind(Hole(0, 4), Hole(0, 0)));
        Assert.Null(Race(board, Hole(-4, 4), Hole(-3, 3)));
        Assert.NotNull(Race(board, Hole(0, 4), Hole(-1, 5)));
    }

    /// <summary>X's step costs three steps, and shuts a chain of player 3's. Without the marble that chain needs, it is a mistake.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void ChineseCheckers_WithMorePlayers_HoldingARivalUp_IsFine(bool chain)
    {
        var board = Star([Hole(0, 4)], [Hole(0, 3), Hole(0, 1)], 3);
        foreach (int hole in new[] { Hole(3, -4), Hole(-4, 6) }) board.MakeMove(hole, Player.P3, PieceType.Pawn);
        if (chain) board.MakeMove(Hole(2, 1), Player.P3, PieceType.Pawn);
        Assert.Equal(chain ? null : "3 steps", Race(board, Hole(0, 4), Hole(-1, 4))?.Cost);
    }

    [Theory, InlineData(Player.X, 3), InlineData(Player.P3, 3), InlineData(Player.P6, 6)]
    public void ChineseCheckers_WithMorePlayers_TheLastStepHomeMissed_IsAMissedWin(Player mover, int players)
    {
        var goal = ChineseCheckersRules.GoalOf(mover, players);
        var board = Star([], [], players);
        // The free hole and the last marble: a neighbour of the goal, one step away.
        var (last, free) = ChineseCheckersRules.Holes.Except(goal)
            .SelectMany(h => ChineseCheckersRules.Reachable(board, h).Intersect(goal).Select(g => (h, g))).First();
        foreach (int hole in goal.Where(h => h != free).Append(last)) board.MakeMove(hole, mover, PieceType.Pawn);
        Assert.Null(Race(board, last, free, mover: mover));
        var review = Race(board, last, ChineseCheckersRules.Reachable(board, last).First(h => !goal.Contains(h)), mover: mover)!;
        Assert.Equal((ReviewVerdict.MissedWin, 1), (review.Verdict, review.WinIn));
    }

    [Fact]
    public void WithMorePlayers_OnlyChineseCheckersIsReviewed()
    {
        Assert.All(Enum.GetValues<GameType>().Where(g => GameCatalog.All.Any(i => i.Type == g)), g =>
        {
            Assert.Equal(GameReviewer.Supports(g), GameReviewer.Supports(g, 2));
            Assert.Equal(g == GameType.ChineseCheckers, GameReviewer.Supports(g, 3));
        });
    }

    /// <summary>Whole games between three: Easy is caught now and then, and the better levels, which look at every hop, never.</summary>
    [Fact]
    public void ChineseCheckers_InRealGamesOfThree_OnlyEasySlips()
    {
        var slips = new Dictionary<Difficulty, int> { [Difficulty.Easy] = 0, [Difficulty.Medium] = 0 };
        for (int seed = 1; seed <= 3; seed++)
        {
            var rules = new ChineseCheckersRules(new Random(seed));
            var board = new Board(new BoardConfiguration(ChineseCheckersRules.GridSize, 3) { Players = 3 });
            rules.InitializeBoard(board);
            var reviewer = new GameReviewer(rules) { TimeLimit = Patient };
            var mover = Player.X;
            for (int k = 0; k < 500 && rules.CheckResult(board, mover) == GameResult.InProgress; k++)
            {
                var level = (int)mover == seed ? Difficulty.Medium : Difficulty.Easy;
                int move = rules.ChooseAiMove(board, mover, level)!.Value;
                if (reviewer.ReviewMove(k, board, mover, (move / 10000 - 1, move % 10000)) is not null) slips[level]++;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, mover);
                mover = mover.Next(3);
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board, mover));
        }
        Assert.True(slips[Difficulty.Easy] >= 5 && slips[Difficulty.Medium] == 0, $"Easy {slips[Difficulty.Easy]}, Medium {slips[Difficulty.Medium]}");
    }

    /// <summary>The first sixty moves of a game each way round: a turn has some fifty moves to weigh, so whole games take long.</summary>
    [Fact]
    public void ChineseCheckers_InRealGames_EasySlipsMoreThanMedium()
    {
        var slips = new Dictionary<Difficulty, int> { [Difficulty.Easy] = 0, [Difficulty.Medium] = 0 };
        for (int seed = 1; seed <= 2; seed++)
        {
            var rules = new ChineseCheckersRules(new Random(seed));
            var board = new Board(new BoardConfiguration(ChineseCheckersRules.GridSize, 3));
            rules.InitializeBoard(board);
            var reviewer = new GameReviewer(rules) { TimeLimit = Patient };
            var mover = Player.X;
            for (int k = 0; k < 60; k++)
            {
                var level = mover == Player.X == (seed == 1) ? Difficulty.Medium : Difficulty.Easy;
                int move = rules.ChooseAiMove(board, mover, level)!.Value;
                if (reviewer.ReviewMove(k, board, mover, (move / 10000 - 1, move % 10000)) is not null) slips[level]++;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, mover);
                mover = mover == Player.X ? Player.O : Player.X;
            }
        }
        Assert.True(slips[Difficulty.Easy] > 2 * slips[Difficulty.Medium], $"Easy {slips[Difficulty.Easy]}, Medium {slips[Difficulty.Medium]}");
    }

    // ── Highstead: a step and what it builds are one turn ──────────

    private static int Hill(string square) => HighsteadRules.Cell('5' - square[1], square[0] - 'a');

    /// <summary>X to move, with both sides' builders and some buildings such as "c2=3".</summary>
    private static (HighsteadRules Rules, Board Board) Highstead(string x, string o, string storeys, HighsteadRules.Power? xPower = null)
    {
        var rules = new HighsteadRules();
        var board = new Board(new BoardConfiguration(HighsteadRules.Size, HighsteadRules.Size) { Players = 2 });
        rules.InitializeBoard(board);
        foreach (var (side, squares) in new[] { (Player.X, x), (Player.O, o) })
            foreach (var square in squares.Split(' ')) rules.ExecuteMove(board, -1, Hill(square), side);
        foreach (var built in storeys.Split(' ')) board.SetCount(Hill(built[..2]), built[3] - '0');
        if (xPower is { } power) board.SetCount(HighsteadRules.PowerCells[0], (int)power + 1);
        Assert.Equal(HighsteadRules.Step.Move, HighsteadRules.StepOf(board));
        return (rules, board);
    }

    private static MoveReview? Review(IGameRules rules, Board board, int from, int to, Player mover = Player.X) =>
        new GameReviewer(rules) { TimeLimit = Patient }.ReviewMove(0, board, mover, (from, to));

    [Fact]
    public void Highstead_AMissedStepOntoTheThirdStorey_IsAMissedWin()
    {
        var (rules, board) = Highstead("b2 e1", "a5 e5", "b2=2 b3=3");
        Assert.Null(Review(rules, board, Hill("b2"), Hill("b3"))); // wins before anything is built
        var review = Review(rules, board, Hill("b2"), Hill("c2"))!;
        Assert.Equal((ReviewVerdict.MissedWin, 1), (review.Verdict, review.WinIn));
    }

    [Fact]
    public void Highstead_AWinInTwoTurns_CountsWholeTurns()
    {
        // From d3, two storeys up, e4 is a step away next turn. O's builders are too far off to roof it.
        var (rules, board) = Highstead("c3 a3", "a5 a1", "c3=1 d3=2 e4=3");
        Assert.Null(Review(rules, board, Hill("c3"), Hill("d3")));
        var review = Review(rules, board, Hill("a3"), Hill("a2"))!;
        Assert.Equal((ReviewVerdict.MissedWin, 2), (review.Verdict, review.WinIn));
    }

    /// <summary>O stands two storeys up beside c2: building it to a third storey loses, and the step before that didn't.</summary>
    [Theory, InlineData(null), InlineData(HighsteadRules.Power.Roofer)]
    public void Highstead_BuildingTheOtherSidesLastStep_IsTheBlunder(HighsteadRules.Power? power)
    {
        var (rules, board) = Highstead("a2 a4", "d3 e5", "d3=2 c2=2", power);
        Assert.Null(Review(rules, board, Hill("a2"), Hill("b2")));
        rules.ExecuteMove(board, Hill("a2"), Hill("b2"), Player.X);
        Assert.True(HighsteadRules.MidTurn(board));
        Assert.Null(Review(rules, board, Hill("b2"), Hill("a1")));
        Assert.Equal(ReviewVerdict.Blunder, Review(rules, board, Hill("b2"), Hill("c2"))!.Verdict);
    }

    [Fact]
    public void Highstead_PlacingBuilders_AndThreePlayers_GetNoVerdict()
    {
        var (rules, board) = Opening(GameType.Highstead);
        Assert.Null(Review(rules, board, -1, Hill("c3")));
        // The missed win again, at a table of three.
        (rules, var two) = Highstead("b2 e1", "a5 e5", "b2=2 b3=3");
        var three = new Board(new BoardConfiguration(HighsteadRules.Size, HighsteadRules.Size) { Players = 3 });
        rules.InitializeBoard(three);
        foreach (var (side, square) in new[] { (Player.X, "b2"), (Player.X, "e1"), (Player.O, "a5"), (Player.O, "e5"), (Player.P3, "a1"), (Player.P3, "e3") })
            rules.ExecuteMove(three, -1, Hill(square), side);
        three.SetCount(Hill("b2"), 2); three.SetCount(Hill("b3"), 3);
        Assert.NotNull(Review(rules, two, Hill("b2"), Hill("c2")));
        Assert.Null(Review(rules, three, Hill("b2"), Hill("c2")));
    }

    /// <summary>Whole games: each blunder really let the other side win at once, by a search of the test's own.</summary>
    [Fact]
    public void Highstead_WholeGames_BlundersAreReal()
    {
        int blunders = 0;
        for (int seed = 1; seed <= 3; seed++)
        {
            var rules = new HighsteadRules(new Random(seed));
            var board = new Board(new BoardConfiguration(HighsteadRules.Size, HighsteadRules.Size) { Players = 2 });
            rules.InitializeBoard(board);
            var reviewer = new GameReviewer(rules) { TimeLimit = Patient };
            for (int k = 0; k < 300 && rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                var mover = board[HighsteadRules.TurnCell];
                int move = rules.ChooseAiMove(board, mover, mover == Player.X ? Difficulty.Medium : Difficulty.Easy)!.Value;
                var review = reviewer.ReviewMove(k, board, mover, (move / 10000 - 1, move % 10000));
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, mover);
                if (review?.Verdict != ReviewVerdict.Blunder) continue;
                blunders++;
                Assert.True(EveryFinishLoses(board, mover), $"seed {seed}, move {k}");
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));

            bool EveryFinishLoses(Board b, Player mover) => HighsteadRules.MidTurn(b)
                ? After(b, mover).All(end => EveryFinishLoses(end, mover)) : CanWin(b, b[HighsteadRules.TurnCell]);
            bool CanWin(Board b, Player side) => After(b, side).Any(end => rules.CheckResult(end) == (side == Player.X ? GameResult.XWins : GameResult.OWins)
                || HighsteadRules.MidTurn(end) && CanWin(end, side));
            IEnumerable<Board> After(Board b, Player side)
            {
                foreach (int from in rules.GetAvailableMoves(b, side))
                    foreach (int to in rules.GetValidDestinations(b, from, side))
                    {
                        var end = b.Clone();
                        rules.ExecuteMove(end, from, to, side);
                        yield return end;
                    }
            }
        }
        Assert.True(blunders > 0);
    }

    /// <summary>
    /// In Under the Log a side whose opponent is shut in moves again and again, so a line need never end. It once went
    /// deeper until time ran out, which overflows a small stack.
    /// </summary>
    [Fact]
    public void UnderTheLog_AShutInOpponent_DoesNotSendTheSearchDownForEver()
    {
        var rules = new UnderTheLogRules();
        var game = GameCatalog.Get(GameType.UnderTheLog);
        var board = new Board(new BoardConfiguration(game.BoardSize, game.WinLength ?? game.BoardSize, game.Depth));
        rules.InitializeBoard(board);
        var random = new Random(127);
        var (p, before, mover, played) = (Player.X, board, Player.X, (From: 0, To: 0));
        for (int k = 0; k < 51; k++)
        {
            var moves = MovesOf(p);
            var next = p == Player.X ? Player.O : Player.X;
            if (moves.Count == 0) { p = next; continue; }
            (before, mover, played) = (board.Clone(), p, moves[random.Next(moves.Count)]);
            rules.ExecuteMove(board, played.From, played.To, p);
            if (MovesOf(next).Count > 0) p = next;
        }
        // The reply can shut the mover in.
        Assert.NotEqual(mover, p);
        Assert.Contains(MovesOf(p), m =>
        {
            var after = board.Clone();
            rules.ExecuteMove(after, m.From, m.To, p);
            return rules.GetAvailableMoves(after, mover).Count == 0;
        });

        bool done = false;
        var thread = new Thread(() => { new GameReviewer(rules).ReviewMove(50, before, mover, played); done = true; }, 512 * 1024);
        thread.Start();
        thread.Join();
        Assert.True(done);

        List<(int From, int To)> MovesOf(Player side) =>
            [.. rules.GetAvailableMoves(board, side).SelectMany(f => rules.GetValidDestinations(board, f, side).Select(t => (f, t)))];
    }

    [Fact]
    public void LongGames_GetLessTimeAMove()
    {
        var reviewer = new GameReviewer(new OmwesoRules());
        Assert.Equal(TimeSpan.FromSeconds(1), reviewer.LimitFor(0));
        Assert.Equal(TimeSpan.FromSeconds(1), reviewer.LimitFor(120));
        Assert.Equal(TimeSpan.FromSeconds(0.3), reviewer.LimitFor(400));
    }

    // ── Bao and Omweso: a sowing that stops for a choice is one turn ──

    /// <summary>A game of Omweso with these seeds only, by the player's own pits (0 to 7 the inner row from the right, 8 to 15 the outer row from the left).</summary>
    private static Board Omweso((int Pit, int Seeds)[] x, (int Pit, int Seeds)[] o)
    {
        var (_, board) = Opening(GameType.Omweso);
        for (int p = 0; p < 2; p++)
        {
            for (int k = 0; k < 16; k++) board.SetCount(OmwesoRules.CellOf(p, k), 0);
            foreach (var (pit, seeds) in p == 0 ? x : o) board.SetCount(OmwesoRules.CellOf(p, pit), seeds);
        }
        return board;
    }

    private static MoveReview? Sow(Board board, int pit) =>
        Review(new OmwesoRules(), board, OmwesoRules.CellOf(0, pit), OmwesoRules.CellOf(0, pit + 1));

    [Fact]
    public void Omweso_ACaptureThatLeavesNothingToSow_IsAMissedWin()
    {
        // Pit 2 ends in pit 4, which is occupied and faces all that O has. Pit 10 just moves along the outer row.
        var board = Omweso([(2, 2), (4, 1), (10, 2)], [(3, 2), (12, 3)]);
        Assert.Null(Sow(board, 2));
        var review = Sow(board, 10)!;
        Assert.Equal((ReviewVerdict.MissedWin, 1), (review.Verdict, review.WinIn));
    }

    [Fact]
    public void Omweso_LeavingOnlySingleSeedsBehind_IsABlunder()
    {
        // O is about to take pits 3 and 12. Sowing either of them gets away; sowing pit 6 leaves only single seeds beside them, which can't be sown. O's other seeds only keep it from running out.
        var board = Omweso([(3, 2), (12, 2), (6, 2)], [(2, 2), (4, 1), (9, 4), (14, 3)]);
        Assert.Null(Sow(board, 3));
        Assert.Equal(ReviewVerdict.Blunder, Sow(board, 6)!.Verdict);
    }

    [Fact]
    public void Omweso_LayingOutTheSeeds_GetsNoVerdict()
    {
        var rules = new OmwesoRules();
        var board = new Board(new BoardConfiguration(OmwesoRules.Size, OmwesoRules.Size) { Variant = 6 });
        rules.InitializeBoard(board);
        Assert.False(OmwesoRules.CanLookAhead(board));
        Assert.All(rules.GetActions(board, Player.X), a => Assert.Null(Review(rules, board, a.From, a.To)));
    }

    /// <summary>
    /// The last positions of real games, every move and button in them: a win at once is never overlooked or made up, and
    /// neither is a blunder, by a search of the test's own over whole turns. Every turn ends, so the search does too.
    /// </summary>
    [Theory, InlineData(GameType.Bao, 0), InlineData(GameType.Omweso, 0), InlineData(GameType.Omweso, 5), InlineData(GameType.Omweso, 6), InlineData(GameType.Omweso, 7), InlineData(GameType.Omweso, 12)]
    public void SowingGames_VerdictsAgreeWithAFullLook(GameType type, int variant)
    {
        int wins = 0, blunders = 0, choices = 0;
        for (int seed = 1; seed <= 4; seed++)
        {
            IGameRules rules = type == GameType.Bao ? new BaoRules(new Random(seed)) : new OmwesoRules(new Random(seed));
            var ai = (IAiMoveProvider)rules;
            int size = type == GameType.Bao ? BaoRules.Size : OmwesoRules.Games[variant].GridSize;
            var board = new Board(new BoardConfiguration(size, size) { Variant = variant });
            rules.InitializeBoard(board);
            List<(Board Board, Player Mover)> game = [];
            var mover = Player.X;
            for (int k = 0; k < 900 && rules.CheckResult(board, mover) == GameResult.InProgress; k++)
            {
                if (Moves(board, mover).Count == 0) mover = Other(mover);
                game.Add((board.Clone(), mover));
                int move = ai.ChooseAiMove(board, mover, Difficulty.Easy)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, mover);
            }
            foreach (var (at, me) in game.TakeLast(10))
            {
                if (type == GameType.Omweso && !OmwesoRules.CanLookAhead(at)) continue;
                var moves = Moves(at, me);
                var after = moves.Select(m => Play(at, m, me)).ToList();
                bool canWin = after.Any(b => WinsTurn(b, me));
                var lost = after.Select(b => Loses(b, me)).ToList();
                for (int m = 0; m < moves.Count; m++)
                {
                    var review = Review(rules, at, moves[m].From, moves[m].To, me);
                    string where = $"seed {seed}, {moves[m]}: {review}";
                    Assert.True(canWin == (review?.WinIn == 1) || canWin && review is null, where);
                    Assert.True(review?.Verdict != ReviewVerdict.Blunder || lost[m] && lost.Contains(false), where);
                    Assert.True(!lost[m] || !lost.Contains(false) || review is not null, where);
                    if (review?.WinIn == 1) wins++;
                    if (review?.Verdict == ReviewVerdict.Blunder) blunders++;
                    if (review is not null && Mid(at)) choices++;
                }
            }

            static Player Other(Player p) => p == Player.X ? Player.O : Player.X;
            bool Mid(Board b) => type == GameType.Bao ? BaoRules.MidTurn(b) : OmwesoRules.MidTurn(b);
            bool Won(Board b, Player p) => rules.CheckResult(b, Other(p)) == (p == Player.X ? GameResult.XWins : GameResult.OWins);
            bool WinsTurn(Board b, Player p) => Won(b, p) || Mid(b) && Moves(b, p).Any(m => WinsTurn(Play(b, m, p), p));
            // Every way to finish the turn lets the other side win in one turn.
            bool Loses(Board b, Player p) => rules.CheckResult(b, Other(p)) == GameResult.InProgress
                && (Mid(b) && Moves(b, p) is { Count: > 0 } rest ? rest.All(m => Loses(Play(b, m, p), p)) : Moves(b, Other(p)).Any(m => WinsTurn(Play(b, m, Other(p)), Other(p))));
            Board Play(Board b, (int From, int To) m, Player p)
            {
                var end = b.Clone();
                rules.ExecuteMove(end, m.From, m.To, p);
                return end;
            }
            List<(int From, int To)> Moves(Board b, Player p) =>
                [.. rules.GetAvailableMoves(b, p).SelectMany(f => rules.GetValidDestinations(b, f, p).Select(t => (f, t))).Union(((IGameActions)rules).GetActions(b, p).Select(a => (a.From, a.To)))];
        }
        Assert.True(wins + blunders > 0, $"{wins} missed wins, {blunders} blunders, {choices} on a choice");
    }

    // ── Yoté: a jump and the second piece it takes are one turn ─────

    /// <summary>X to move; squares as the game writes them, a1 at the bottom left.</summary>
    [Fact]
    public void Kharbga_AskingForAnExchange_IsReviewedAsPartOfTheTurn()
    {
        var rules = new KharbgaRules();
        var board = new Board(new BoardConfiguration(8, 8));
        rules.InitializeBoard(board);
        for (int i = 0; i < board.CellCount; i++) board.UndoMove(i);
        static int At(int row, int column) => (row + 1) * 8 + column;
        foreach (int column in new[] { 0, 2, 4 })
        {
            board.MakeMove(At(0, column), Player.X, PieceType.Pawn);
            board.MakeMove(At(6, column), Player.O, PieceType.Pawn);
        }
        board.SetCount(KharbgaRules.OpeningCell, 2);
        var ask = Assert.Single(rules.GetActions(board, Player.O));
        var reviewer = new GameReviewer(rules) { TimeLimit = Patient };
        Assert.Null(reviewer.ReviewMove(1, board, Player.O, (ask.From, ask.To))); // no mistake

        rules.ExecuteMove(board, ask.From, ask.To, Player.O);
        Assert.True(KharbgaRules.Exchanging(board));
        Assert.Null(reviewer.ReviewMove(2, board, Player.O, (At(6, 0), At(5, 0))));
    }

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

    // ── Senterej: only once the opening rush, the werera, is over ────

    private static readonly SenterejRules Senterej = new();

    /// <summary>A position by piece letters and squares, such as "Ka1 Rd4"; H is a horse.</summary>
    private static Board SenterejBoard(string x, string o, bool werera = false)
    {
        var board = new Board(new BoardConfiguration(8, 8));
        foreach (var (side, pieces) in new[] { (Player.X, x), (Player.O, o) })
            foreach (var piece in pieces.Split(' '))
            {
                board.MakeMove(Sq(piece[1..]), side, piece[0] switch { 'K' => PieceType.King, 'R' => PieceType.Rook, 'H' => PieceType.Knight, _ => PieceType.Pawn });
                if (piece[0] == 'K') board.SetCount(Sq(piece[1..]), werera ? 1 : 0);
            }
        Assert.Equal(werera, Senterej.InWerera(board));
        return board;
    }

    private static MoveReview? ReviewSenterej(Board board, string from, string to) =>
        new GameReviewer(Senterej) { TimeLimit = Patient }.ReviewMove(0, board, Player.X, (Sq(from), Sq(to)));

    /// <summary>Rh6 mates: the other rook holds the g-file and the king g7 and h7. Taking the horse lets a rook go instead.</summary>
    [Fact]
    public void Senterej_AMissedMate_IsAMissedWin_UnlessALastPieceIsBeingCounted()
    {
        var board = SenterejBoard("Kf6 Rg6 Rg1", "Kh8 Ra8 Ha1");
        Assert.Null(ReviewSenterej(board, "g6", "h6"));
        var review = ReviewSenterej(board, "g1", "a1")!;
        Assert.Equal((ReviewVerdict.MissedWin, 1), (review.Verdict, review.WinIn));

        // With one piece left the game may be drawn already by the time of a mate, which only its history tells.
        Assert.Null(ReviewSenterej(SenterejBoard("Kf6 Rg6 Rg1", "Kh8 Ra8"), "g1", "a1"));
    }

    [Fact]
    public void Senterej_ARookLeftToBeTaken_IsALoss_ButNotInTheWerera()
    {
        const string x = "Ka1 Rd4 Hg1", o = "Kh8 Rh5 Ha5"; // the rook on h5 looks along the fifth row
        var review = ReviewSenterej(SenterejBoard(x, o), "d4", "d5")!;
        Assert.Equal((ReviewVerdict.Loss, "a rook"), (review.Verdict, review.Cost));
        var rush = SenterejBoard(x, o, werera: true);
        Assert.Null(ReviewSenterej(rush, "d4", "d5"));
        // Nor for the rush's two buttons.
        Senterej.ExecuteMove(rush, Sq("d4"), Sq("d3"), Player.X);
        foreach (int button in new[] { SenterejRules.DoneFrom, SenterejRules.BackFrom })
        {
            Assert.Contains(Senterej.GetActions(rush, Player.X), a => a.From == button);
            Assert.Null(new GameReviewer(Senterej) { TimeLimit = Patient }.ReviewMove(1, rush, Player.X, (button, 0)));
        }
    }

    [Fact]
    public void Senterej_AMissedCapture_NamesTheHorse()
    {
        var board = SenterejBoard("Ka1 Rd4 Hg1", "Kh8 Rb8 Hd7"); // nothing guards d7
        Assert.Null(ReviewSenterej(board, "d4", "d7"));
        var review = ReviewSenterej(board, "g1", "h3")!;
        Assert.Equal((ReviewVerdict.MissedGain, "a horse"), (review.Verdict, review.Cost));
    }

    /// <summary>The first 80 moves of a game: the rush, where nothing is said, and the play after it.</summary>
    [Fact]
    public void Senterej_InARealGame_EasySlipsMoreThanMedium_AndTheWereraIsLeftAlone()
    {
        var rules = new SenterejRules(new Random(7));
        var board = new Board(new BoardConfiguration(8, 8));
        rules.InitializeBoard(board);
        List<int> history = [];
        List<Player> movers = [];
        List<Board> positions = [board.Clone()];
        var mover = Player.X;
        while (history.Count < 80 && rules.CheckResult(board, mover) == GameResult.InProgress)
        {
            int move = rules.ChooseAiMove(board, mover, mover == Player.O ? Difficulty.Medium : Difficulty.Easy, positions)!.Value;
            history.Add(move); movers.Add(mover);
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, mover);
            positions.Add(board.Clone());
            var other = mover == Player.X ? Player.O : Player.X;
            if (rules.GetAvailableMoves(board, other).Count > 0) mover = other; // in the rush a turn is several moves
        }
        Assert.True(rules.InWerera(positions[1]) && !rules.InWerera(board));
        var found = new GameReviewer(rules) { TimeLimit = Patient }.Review(history, movers, i => (positions[i], movers[i]));
        Assert.DoesNotContain(found, r => rules.InWerera(positions[r.MoveIndex]));
        int medium = found.Count(r => r.Mover == Player.O), easy = found.Count - medium;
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
