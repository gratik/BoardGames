using System.Diagnostics;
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
    [InlineData(GameType.Senterej, true)]    // once its opening rush is over
    [InlineData(GameType.Bao, true)]
    [InlineData(GameType.Omweso, true)]
    [InlineData(GameType.Yote, true)]
    [InlineData(GameType.Highstead, true)]
    [InlineData(GameType.ChineseCheckers, true)]
    [InlineData(GameType.Amazons, false)]    // too many turns to look through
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
        if (type is GameType.Highstead or GameType.Bao or GameType.Omweso) { Assert.Null(scale); return; } // only wins and blunders: height or seeds alone say little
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

    // ── Chinese Checkers: two players race to the far point ──────

    private static (ChineseCheckersRules Rules, Board Board) Chinese(int players = 2)
    {
        var rules = new ChineseCheckersRules();
        var board = new Board(new BoardConfiguration(ChineseCheckersRules.GridSize, 3) { Players = players });
        return (rules, board);
    }

    private static MoveReview? ReviewChinese(ChineseCheckersRules rules, Board board, Player mover, int from, int to) =>
        new GameReviewer(rules) { TimeLimit = Patient }.ReviewMove(0, board, mover, (from, to));

    [Fact]
    public void ChineseCheckers_MissedHopChain_CostsSeveralSteps()
    {
        var (rules, board) = Chinese();
        int from = ChineseCheckersRules.Index(0, 4);
        board.MakeMove(from, Player.X, PieceType.Pawn);
        board.MakeMove(ChineseCheckersRules.Index(0, 3), Player.O, PieceType.Pawn);
        board.MakeMove(ChineseCheckersRules.Index(0, 1), Player.O, PieceType.Pawn);
        board.MakeMove(ChineseCheckersRules.Index(4, -8), Player.O, PieceType.Pawn);

        // Hand count: (0,4) is 8 hex steps from a free far-point hole; (0,0) is 4.
        // The two-hop chain saves 4 steps over the one ordinary step from (0,4) to (0,5).
        var missed = ReviewChinese(rules, board, Player.X, from, ChineseCheckersRules.Index(1, 4));
        Assert.NotNull(missed);
        Assert.True(missed.Verdict is ReviewVerdict.WorsePosition or ReviewVerdict.MissedGain);
        Assert.Null(ReviewChinese(rules, board, Player.X, from, ChineseCheckersRules.Index(0, 0)));
    }

    [Fact]
    public void ChineseCheckers_SteppingBackwardsAndOneStepWorse_AreHandledByTheMargin()
    {
        var (rules, board) = Chinese();
        int from = ChineseCheckersRules.Index(0, 4);
        board.MakeMove(from, Player.X, PieceType.Pawn);
        board.MakeMove(ChineseCheckersRules.Index(0, 3), Player.O, PieceType.Pawn);
        board.MakeMove(ChineseCheckersRules.Index(0, 1), Player.O, PieceType.Pawn);
        board.MakeMove(ChineseCheckersRules.Index(4, -8), Player.O, PieceType.Pawn);

        // Backwards from (0,4) to (0,5) is one step away from the far goal.
        Assert.NotNull(ReviewChinese(rules, board, Player.X, from, ChineseCheckersRules.Index(1, 4)));

        // In a clear ordinary position, 0,3 and 0,2 differ by one step.
        var (oneRules, oneBoard) = Chinese();
        oneBoard.MakeMove(from, Player.X, PieceType.Pawn);
        Assert.Null(ReviewChinese(oneRules, oneBoard, Player.X, from,
            ChineseCheckersRules.Index(0, 3)));
    }

    [Fact]
    public void ChineseCheckers_LastMarbleOneStepFromHome_MissingTheWinIsWinInOne()
    {
        var (rules, board) = Chinese();
        var goal = ChineseCheckersRules.FarPoint;
        int free = -1, last = -1;
        foreach (var g in goal)
        {
            var (gq, gr) = ChineseCheckersRules.Axial(g);
            foreach (var hole in ChineseCheckersRules.Holes)
            {
                if (goal.Contains(hole)) continue;
                var (q, r) = ChineseCheckersRules.Axial(hole);
                int dq = q - gq, dr = r - gr;
                if ((Math.Abs(dq) + Math.Abs(dr) + Math.Abs(dq + dr)) / 2 == 1)
                {
                    free = g;
                    last = hole;
                    break;
                }
            }
            if (last >= 0) break;
        }
        Assert.True(free >= 0 && last >= 0);
        foreach (var hole in goal) if (hole != free) board.MakeMove(hole, Player.X, PieceType.Pawn);
        board.MakeMove(last, Player.X, PieceType.Pawn);
        board.MakeMove(ChineseCheckersRules.Index(0, 0), Player.O, PieceType.Pawn);

        var win = ReviewChinese(rules, board, Player.X, last, free);
        Assert.Null(win); // the winning step itself is fine
    }

    [Fact]
    public void ChineseCheckers_EndRace_MovingAHomeMarbleDoesNotCostAStep()
    {
        var (rules, board) = Chinese();
        var goal = ChineseCheckersRules.FarPoint;
        foreach (var hole in goal.Take(9)) board.MakeMove(hole, Player.X, PieceType.Pawn);
        board.MakeMove(ChineseCheckersRules.Index(0, 0), Player.O, PieceType.Pawn);
        int homeFrom = goal.Take(9).First(h => ChineseCheckersRules.Reachable(board, h).Contains(goal[9]));
        Assert.Null(ReviewChinese(rules, board, Player.X, homeFrom, goal[9]));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(6)]
    public void ChineseCheckers_MoreThanTwoPlayers_GetNoVerdict(int players)
    {
        var (rules, board) = Chinese(players);
        int from = ChineseCheckersRules.Index(0, 4);
        board.MakeMove(from, Player.X, PieceType.Pawn);
        board.MakeMove(ChineseCheckersRules.Index(0, 3), Player.O, PieceType.Pawn);
        board.MakeMove(ChineseCheckersRules.Index(0, 1), Player.O, PieceType.Pawn);
        Assert.Null(ReviewChinese(rules, board, Player.X, from, ChineseCheckersRules.Index(0, 0)));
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
            var reviewer = new GameReviewer(rules) { TimeLimit = TimeSpan.FromMilliseconds(200) };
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
    public void ChineseCheckers_WholeGames_EasyHasMoreVerdictsThanMedium()
    {
        var stopwatch = Stopwatch.StartNew();
        int medium = 0, easy = 0;
        for (int seed = 1; seed <= 4; seed++)
        {
            var rules = new ChineseCheckersRules(new Random(seed));
            var board = new Board(new BoardConfiguration(ChineseCheckersRules.GridSize, 3) { Players = 2 });
            rules.InitializeBoard(board);
            var reviewer = new GameReviewer(rules) { TimeLimit = TimeSpan.FromMilliseconds(20) };
            var mover = Player.X;
            for (int k = 0; k < 400 && rules.CheckResult(board, mover) == GameResult.InProgress; k++)
            {
                var difficulty = (mover == Player.X) == (seed % 2 == 1) ? Difficulty.Medium : Difficulty.Easy;
                int move = rules.ChooseAiMove(board, mover, difficulty)!.Value;
                var played = (From: move / 10000 - 1, To: move % 10000);
                var review = reviewer.ReviewMove(k, board, mover, played);
                rules.ExecuteMove(board, played.From, played.To, mover);
                if (review is not null)
                {
                    if (difficulty == Difficulty.Medium) medium++;
                    else easy++;
                }
                mover = mover == Player.X ? Player.O : Player.X;
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board, mover));
        }
        stopwatch.Stop();
        Assert.True(easy > medium, $"Easy {easy}, Medium {medium}");
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(20), $"four games took {stopwatch.Elapsed}");
    }

    [Fact]
    public void ChineseCheckers_VerdictDoesNotDependOnRulesRandomSeed()
    {
        var (rulesA, boardA) = Chinese();
        var (rulesB, boardB) = Chinese();
        foreach (var (rules, board) in new[] { (rulesA, boardA), (rulesB, boardB) })
        {
            int from = ChineseCheckersRules.Index(0, 4);
            board.MakeMove(from, Player.X, PieceType.Pawn);
            board.MakeMove(ChineseCheckersRules.Index(0, 3), Player.O, PieceType.Pawn);
            board.MakeMove(ChineseCheckersRules.Index(0, 1), Player.O, PieceType.Pawn);
            board.MakeMove(ChineseCheckersRules.Index(4, -8), Player.O, PieceType.Pawn);
        }
        rulesA = new ChineseCheckersRules(new Random(1));
        rulesB = new ChineseCheckersRules(new Random(999));
        var reviewA = new GameReviewer(rulesA) { TimeLimit = Patient }.ReviewMove(0, boardA, Player.X,
            (ChineseCheckersRules.Index(0, 4), ChineseCheckersRules.Index(1, 4)));
        var reviewB = new GameReviewer(rulesB) { TimeLimit = Patient }.ReviewMove(0, boardB, Player.X,
            (ChineseCheckersRules.Index(0, 4), ChineseCheckersRules.Index(1, 4)));
        Assert.Equal(reviewA?.Verdict, reviewB?.Verdict);
    }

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
