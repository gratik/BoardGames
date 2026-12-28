using System;
using System.Collections.Generic;
using System.Linq;

namespace BoardGames.Tests.Core;

/// <summary>Shatranj, Makruk, Ouk Chatrang, Senterej, Shatar and Sittuyin: moves, promotion and each game's own endings.</summary>
public class HeritageChessTests
{
    private const Player X = Player.X, O = Player.O;

    private static Board NewGame(HeritageChessRules rules, int variant = 0)
    {
        var board = new Board(new BoardConfiguration(rules.GridSize, rules.GridSize) { Variant = variant });
        rules.InitializeBoard(board);
        return board;
    }

    private static int At(HeritageChessRules rules, string square) => rules.Cell((8 - (square[1] - '0')) * 8 + square[0] - 'a');

    /// <summary>An empty board with pieces such as "Ke1 Ra1" for X and the same for O (P for a pawn).</summary>
    private static Board Position(HeritageChessRules rules, string x, string o, int variant = 0)
    {
        var board = new Board(new BoardConfiguration(rules.GridSize, rules.GridSize) { Variant = variant });
        foreach (var (side, text) in new[] { (X, x), (O, o) })
            foreach (var p in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                board.MakeMove(At(rules, p[1..]), side, p[0] switch
                {
                    'K' => PieceType.King, 'Q' => PieceType.Queen, 'E' => PieceType.Elephant, 'N' => PieceType.Knight,
                    'R' => PieceType.Rook, 'B' => PieceType.Bishop, _ => PieceType.Pawn,
                });
        return board;
    }

    private static string[] To(HeritageChessRules rules, Board board, string from, Player player) =>
        rules.GetValidDestinations(board, At(rules, from), player).Select(rules.SquareName).Order().ToArray();

    private static void Play(HeritageChessRules rules, Board board, string from, string to, Player player) =>
        rules.ExecuteMove(board, At(rules, from), At(rules, to), player);

    // ── Shatranj ────────────────────────────────────────────────────

    [Fact]
    public void Shatranj_FerzStepsAndElephantLeaps()
    {
        var rules = new ShatranjRules();
        var board = Position(rules, "Ka1 Qd4 Ec1 Pd2", "Kh8 Rh7");
        Assert.Equal(["c3", "c5", "e3", "e5"], To(rules, board, "d4", X));
        Assert.Equal(["a3", "e3"], To(rules, board, "c1", X)); // over the pawn on d2
        Assert.Equal(["d3"], To(rules, board, "d2", X));
    }

    [Fact]
    public void Shatranj_StalemateLoses_AndSoDoesABareKing()
    {
        var rules = new ShatranjRules();
        Assert.Equal(GameResult.XWins, rules.CheckResult(Position(rules, "Kb6 Ed6 Pc2", "Ka8 Pc3"), O)); // no move for the shah or the pawn
        Assert.Equal(GameResult.XWins, rules.CheckResult(Position(rules, "Ke1 Pa2", "Ke8"), O));
        // The bared king takes the last pawn at once: a draw.
        var board = Position(rules, "Ka1 Pd4", "Ke5");
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board, O));
        Play(rules, board, "e5", "d4", O);
        Assert.Equal(GameResult.Draw, rules.CheckResult(board, X));
        // It doesn't, and loses.
        board = Position(rules, "Ka1 Pd4", "Ke5");
        Play(rules, board, "e5", "e6", O);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board, X));
    }

    // ── Makruk and Ouk Chatrang ─────────────────────────────────────

    [Fact]
    public void Makruk_PawnsTurnOverOnTheSixthRow_AndKhonStepAhead()
    {
        var rules = new MakrukRules();
        var board = NewGame(rules);
        Assert.Equal(PieceType.King, board.GetPiece(At(rules, "d1")));
        Assert.Equal(PieceType.King, board.GetPiece(At(rules, "e8")));
        Assert.Equal(["b2", "c2", "d2"], To(rules, board, "c1", X));
        board = Position(rules, "Ka1 Pd5", "Kh8 Pa6");
        Play(rules, board, "d5", "d6", X);
        Assert.Equal(PieceType.Queen, board.GetPiece(At(rules, "d6")));
    }

    [Fact]
    public void Ouk_APositionWithTheLeapLost_IsNotTheSameOne()
    {
        var rules = new MakrukRules();
        var board = Position(rules, "Kd1 Nb1 Pd3", "Kh8 Rc8 Pa6", 1);
        board.SetCount(At(rules, "d1"), 1); // the king may still leap
        List<Board> positions = [board.Clone()];
        void Round()
        {
            // The boat looks down the king's file, which ends its right, and both go back.
            foreach (var (from, to, side) in new[] { ("b1", "c3", X), ("c8", "d8", O), ("c3", "b1", X), ("d8", "c8", O) })
            {
                Play(rules, board, from, to, side);
                positions.Add(board.Clone());
            }
        }
        Round();
        Assert.Equal(0, board.GetCount(At(rules, "d1")));
        Round();
        Assert.Null(rules.CheckHistory(positions, X)); // the third time for the pieces, the second without the leap
        Round();
        Assert.Equal((GameResult.Draw, "Threefold repetition"), rules.CheckHistory(positions, X));
    }

    [Fact]
    public void Ouk_KingAndNeangLeapOnce_AndABoatEndsTheKingsRight()
    {
        var rules = new MakrukRules();
        var plain = NewGame(rules);
        Assert.DoesNotContain("b2", To(rules, plain, "d1", X));
        var board = NewGame(rules, 1);
        Assert.Contains("b2", To(rules, board, "d1", X));
        Assert.Contains("f2", To(rules, board, "d1", X));
        Assert.DoesNotContain("e3", To(rules, board, "e1", X)); // a pawn stands there
        Play(rules, board, "e3", "e4", X);
        Assert.Contains("e3", To(rules, board, "e1", X));
        Play(rules, board, "e1", "e3", X);
        Assert.DoesNotContain("e5", To(rules, board, "e3", X));
        Play(rules, board, "d1", "b2", X);
        Assert.DoesNotContain("d3", To(rules, board, "b2", X));

        board = NewGame(rules, 1);
        foreach (var square in new[] { "h8", "h3", "h1" }) board.UndoMove(At(rules, square));
        board.MakeMove(At(rules, "h4"), O, PieceType.Rook);
        Play(rules, board, "h4", "h1", O); // onto the king's row, though pieces stand between
        Assert.DoesNotContain("b2", To(rules, board, "d1", X));
    }

    [Fact]
    public void Makruk_ABareKingCounts_AndIsSafeWhenTheCountRunsOut()
    {
        Assert.Equal(8, MakrukRules.Limit([5, 5, 1, -1], 1));
        Assert.Equal(16, MakrukRules.Limit([5, 1, -1], 1));
        Assert.Equal(22, MakrukRules.Limit([3, 3, 1, -1], 1));
        Assert.Equal(44, MakrukRules.Limit([3, 4, 1, -1], 1));
        var rules = new MakrukRules();
        var board = Position(rules, "Kd1 Ra2 Rh2", "Kd8 Eh3");
        Play(rules, board, "h2", "h3", X);
        Assert.Equal((4, 8), rules.Counting(board, O));
        string[] king = ["e8", "d8", "e8", "d8"], other = ["c1", "d1", "c1", "d1"];
        string at = "d8", x = "d1";
        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(GameResult.InProgress, rules.CheckResult(board, O));
            Play(rules, board, at, king[i], O); at = king[i];
            if (i < 3) { Play(rules, board, x, other[i], X); x = other[i]; }
        }
        Assert.Equal((8, 8), rules.Counting(board, O));
        Assert.Equal(GameResult.Draw, rules.CheckResult(board, X));
    }

    // ── Senterej ────────────────────────────────────────────────────

    [Fact]
    public void Senterej_ThreeMovesATurn_UntilTheFirstCapture()
    {
        var rules = new SenterejRules();
        var board = NewGame(rules);
        Assert.Equal(PieceType.King, board.GetPiece(At(rules, "d8")));
        Play(rules, board, "e2", "e3", X);
        Assert.Empty(rules.GetAvailableMoves(board, O));
        Assert.Contains(rules.GetActions(board, X), a => a.From == SenterejRules.DoneFrom);
        Play(rules, board, "e3", "e4", X);
        Play(rules, board, "e4", "e5", X);
        Assert.Empty(rules.GetActions(board, X)); // three moves: the turn is over
        // Black's first move may take nothing yet, and stops early.
        Play(rules, board, "d7", "d6", O);
        Assert.DoesNotContain("e5", To(rules, board, "d6", O)); // a capture must be the turn's first move
        rules.ExecuteMove(board, SenterejRules.DoneFrom, 0, O);
        Assert.True(rules.InWerera(board));
        Play(rules, board, "e5", "d6", X);
        Assert.False(rules.InWerera(board));
        Assert.Empty(rules.GetActions(board, X));
        Assert.NotEmpty(rules.GetAvailableMoves(board, O));
    }

    [Fact]
    public void Senterej_ASideWithoutPiecesCantBeMated()
    {
        var rules = new SenterejRules();
        Assert.Equal(GameResult.Draw, rules.CheckResult(Position(rules, "Kb6 Rh1", "Ka8 Pc3"), O));
        Assert.Equal(GameResult.XWins, rules.CheckResult(Position(rules, "Kb6 Rh8", "Ka8 Nc3"), O));
    }

    // ── Shatar ──────────────────────────────────────────────────────

    [Fact]
    public void Shatar_OnlyAShakGivesMate()
    {
        var rules = new ShatarRules();
        var board = NewGame(rules);
        Assert.Equal(PieceType.Pawn, board.GetPiece(At(rules, "d4")));
        Assert.Equal(["e3"], To(rules, board, "e2", X)); // no double step
        // A cart's mate wins.
        Assert.Equal(GameResult.XWins, rules.CheckResult(Position(rules, "Kb6 Rh8", "Ka8 Pc3"), O));
        // A horse's smothered mate is niol.
        var horse = Position(rules, "Ka1 Nf7", "Kh8 Rg8 Pg7 Ph7");
        Assert.Equal(GameResult.Draw, rules.CheckResult(horse, O));
        // A pawn's check is a zod.
        var pawn = Position(rules, "Kh6 Pg6 Bd4 Rf1", "Kh8 Pa7 Rg8");
        Play(rules, pawn, "g6", "g7", X);
        Assert.Contains("zod", rules.Describe(Position(rules, "Kh6 Pg6 Bd4 Rf1", "Kh8 Pa7 Rg8"), pawn, At(rules, "g6"), At(rules, "g7"), X));
    }

    [Fact]
    public void Shatar_ARunOfChecksWithAShakMakesALaterMateCount()
    {
        var rules = new ShatarRules();
        // A camel mates on the long diagonal: first out of the blue, then after a shak.
        var quiet = Position(rules, "Kf7 Bc1", "Kh8 Ph7 Pa5");
        Play(rules, quiet, "c1", "b2", X);
        Assert.True(rules.IsInCheck(quiet, O));
        Assert.Equal(1, rules.Note(quiet, O));
        Assert.Equal(GameResult.Draw, rules.CheckResult(quiet, O));
        var run = Position(rules, "Kf7 Bc1", "Kh8 Ph7 Pa5");
        run.SetCount(At(rules, "h8"), 2); // in check from a cart a move ago
        Play(rules, run, "c1", "b2", X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(run, O));
    }

    [Fact]
    public void Shatar_ABareKingIsADraw()
    {
        var rules = new ShatarRules();
        Assert.Equal(GameResult.Draw, rules.CheckResult(Position(rules, "Ka1 Rb1", "Kh8"), O));
    }

    [Fact]
    public void OldestShatar_APawnsBersGainsTheQueensPower_OnceItHasSteppedBack()
    {
        var rules = new ShatarRules();
        var board = Position(rules, "Ka1 Ph7", "Kb6", 1);
        Play(rules, board, "h7", "h8", X);
        Assert.DoesNotContain("f6", To(rules, board, "h8", X)); // one step diagonally, as every bers
        Play(rules, board, "h8", "g8", X);
        Assert.DoesNotContain("e6", To(rules, board, "g8", X));
        Play(rules, board, "g8", "g6", X);
        Assert.Contains("e8", To(rules, board, "g6", X));
        Assert.Contains("d3", To(rules, board, "g6", X));
    }

    [Fact]
    public void OldestShatar_CountsATuuxeiForEachCheckOfTheRun()
    {
        var rules = new ShatarRules();
        var board = Position(rules, "Kf7 Bc1", "Kh8 Ph7 Pa5", 1);
        board.SetCount(At(rules, "h8"), 4 + 2); // one shak already
        Play(rules, board, "c1", "b2", X);
        var (result, reason) = rules.CheckHistory([board], O)!.Value;
        Assert.Equal(GameResult.XWins, result);
        Assert.EndsWith("worth 2 tuuxei", reason);
    }

    [Fact]
    public void Senterej_AMoveOfTheWereraCanBeTakenBack()
    {
        var rules = new SenterejRules();
        var board = NewGame(rules);
        var start = rules.Snapshot(board);
        Assert.Empty(rules.GetActions(board, X));
        Play(rules, board, "e2", "e3", X);
        Assert.Null(rules.Counting(board, X));
        rules.ExecuteMove(board, SenterejRules.BackFrom, 0, X);
        Assert.Equal(start, rules.Snapshot(board));
        Assert.Empty(rules.GetAvailableMoves(board, O)); // still White's turn, with all its moves
        Assert.Empty(rules.GetActions(board, X));
        foreach (var (from, to) in new[] { ("e2", "e3"), ("d2", "d3") }) Play(rules, board, from, to, X);
        rules.ExecuteMove(board, SenterejRules.BackFrom, 0, X);
        Assert.Equal(X, board[At(rules, "d2")]);
        Assert.Equal(X, board[At(rules, "e3")]);
        Assert.DoesNotContain(rules.GetActions(board, X), a => a.From == SenterejRules.BackFrom); // only the last move
        Play(rules, board, "d2", "d3", X);
        Play(rules, board, "c2", "c3", X);
        Assert.Empty(rules.GetActions(board, X)); // three moves made: the turn is over
        Assert.NotEmpty(rules.GetAvailableMoves(board, O));
    }

    // ── Sittuyin ────────────────────────────────────────────────────

    [Fact]
    public void Sittuyin_BehindTheCurtain_NeitherSideSeesTheOthersArmy()
    {
        var rules = new SittuyinRules(new Random(3));
        var board = NewGame(rules, 1);
        var untouched = NewGame(rules, 1);
        var side = X;
        for (int i = 0; i < 15; i++)
        {
            int move = rules.ChooseAiMove(board, side, Difficulty.Medium)!.Value;
            var before = board.Clone();
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, side);
            Assert.DoesNotContain("@", rules.Describe(before, board, move / 10000 - 1, move % 10000, side));
            side = side == X ? O : X;
        }
        var seen = rules.SeenBy(board, O);
        for (int cell = 0; cell < board.CellCount; cell++)
            if (board[cell] == O) Assert.Equal((O, board.GetPiece(cell)), (seen[cell], seen.GetPiece(cell)));
            else Assert.Equal((untouched[cell] == X, untouched[cell] == X ? untouched.GetPiece(cell) : PieceType.None), (seen[cell] == X, seen.GetPiece(cell)));
        int last = rules.ChooseAiMove(board, O, Difficulty.Medium)!.Value;
        rules.ExecuteMove(board, last / 10000 - 1, last % 10000, O);
        Assert.Same(board, rules.SeenBy(board, O)); // the curtain is up
    }

    [Fact]
    public void Sittuyin_PlacesPiecesInTurn_ChariotsOnTheBackRow()
    {
        var rules = new SittuyinRules(new Random(3));
        var board = NewGame(rules);
        Assert.Equal(8, rules.GetAvailableMoves(board, X).Count);
        int rook = SittuyinRules.HandCell(X, 6), king = SittuyinRules.HandCell(X, 0);
        Assert.Equal(8, rules.GetValidDestinations(board, rook, X).Count);
        Assert.Equal(20, rules.GetValidDestinations(board, king, X).Count); // two rows, and four squares behind the forward pawns
        var side = X;
        for (int i = 0; i < 16; i++)
        {
            Assert.True(SittuyinRules.Placing(board));
            int move = rules.ChooseAiMove(board, side, Difficulty.Medium)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, side);
            side = side == X ? O : X;
        }
        Assert.False(SittuyinRules.Placing(board));
        Assert.Equal(32, board.Cells.Count(c => c != Player.None));
        Assert.NotEmpty(rules.GetAvailableMoves(board, X));
    }

    [Fact]
    public void Sittuyin_PawnsPromoteOnTheMarkedDiagonals_OnceTheGeneralIsGone()
    {
        var rules = new SittuyinRules();
        Assert.DoesNotContain("e5", To(rules, Position(rules, "Ka1 Qh1 Pe5 Pa2", "Kh8 Ra8"), "e5", X));
        var board = Position(rules, "Ka1 Pe5 Pa2", "Kh8 Ra8");
        Assert.Contains("e5", To(rules, board, "e5", X));
        Assert.Contains("d4", To(rules, board, "e5", X));
        Assert.DoesNotContain("d5", To(rules, Position(rules, "Ka1 Pe6 Pa2", "Kh8 Ra8"), "e6", X)); // not a marked square
        Assert.DoesNotContain("e5", To(rules, Position(rules, "Ka1 Pe5 Pa2", "Kh8 Rd6"), "e5", X)); // it would attack the chariot
        Play(rules, board, "e5", "e5", X);
        Assert.Equal(PieceType.Queen, board.GetPiece(At(rules, "e5")));
    }

    // ── All of them ─────────────────────────────────────────────────

    public static TheoryData<HeritageChessRules, int> Games => new()
    {
        { new ShatranjRules(new Random(1)), 0 }, { new MakrukRules(new Random(2)), 0 }, { new MakrukRules(new Random(3)), 1 },
        { new SenterejRules(new Random(4)), 0 }, { new ShatarRules(new Random(5)), 0 }, { new SittuyinRules(new Random(6)), 0 },
    };

    [Theory]
    [MemberData(nameof(Games))]
    public async Task ComputersFinishAGame_AndItReplaysTheSame(HeritageChessRules rules, int variant)
    {
        var engine = new GameEngine(new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]), [new TicTacToeRules(), rules], Mock.Of<Microsoft.Extensions.Logging.ILogger<GameEngine>>());
        var config = new BoardConfiguration(rules.GridSize, rules.GridSize) { Variant = variant };
        await engine.StartGame(rules.Type, GameMode.CvC, Difficulty.Easy, config);
        for (int i = 0; i < 1500 && engine.Result == GameResult.InProgress; i++) await engine.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, engine.Result);
        var (result, moves) = (engine.Result, engine.MoveHistory.ToList());
        await engine.RestoreGame(rules.Type, GameMode.CvC, Difficulty.Easy, config, moves);
        Assert.Equal(result, engine.Result);
        Assert.Equal(moves, engine.MoveHistory);
    }

    // ── Finishing a won game ────────────────────────────────────────

    public static TheoryData<HeritageChessRules, string, string> WonGames => new()
    {
        { new MakrukRules(new Random(1)), "Kd4 Rh1 Qe4 Qc4", "Ke7" }, // sixteen moves, less one for each piece on the board
        { new MakrukRules(new Random(1)), "Kd3 Nf3 Ec3 Qe3 Qd2 Qe5 Qc5", "Ke7" },
        { new SittuyinRules(new Random(1)), "Kd4 Rh1 Ec4", "Ke7" },
        { new ShatarRules(new Random(1)), "Kd3 Rh1 Qa2 Pc4 Pe4", "Kd7 Be7" },
        { new SenterejRules(new Random(1)), "Kd3 Ra1 Rh1 Nf3 Pc4", "Kd7 Re8 Eh8 Pe6" },
    };

    [Theory]
    [MemberData(nameof(WonGames))]
    public void MediumComputer_MatesWhenItIsFarAhead(HeritageChessRules rules, string x, string o)
    {
        var board = Position(rules, x, o);
        var positions = new List<Board> { board.Clone() };
        var side = X;
        (GameResult Result, string Reason)? end = null;
        while (end is null)
        {
            int move = rules.ChooseAiMove(board, side, Difficulty.Medium, positions)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, side);
            positions.Add(board.Clone());
            side = side == X ? O : X;
            end = rules.CheckHistory(positions, side);
        }
        Assert.Equal(GameResult.XWins, end.Value.Result);
    }

    [Fact]
    public void Computer_DoesNotGoBackToAPositionTheGameHasBeenIn()
    {
        var rules = new SittuyinRules(new Random(1));
        var board = Position(rules, "Kd4 Rh1 Ec4 Pa2", "Ke7");
        int first = rules.ChooseAiMove(board, X, Difficulty.Medium, [board.Clone()])!.Value;
        // The same position again, with the place that move led to already in the game: another move, please.
        var been = board.Clone();
        rules.ExecuteMove(been, first / 10000 - 1, first % 10000, X);
        for (int i = 0; i < 5; i++) Assert.NotEqual(first, rules.ChooseAiMove(board, X, Difficulty.Medium, [been, board.Clone(), been, board.Clone()]));
    }

    [Fact]
    public void QuickLookForAttackers_AgreesWithTheList()
    {
        var random = new Random(5);
        int[] codes = [0, 0, 0, 0, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11];
        foreach (var queens in Enum.GetValues<HeritageChess.QueenMove>())
            foreach (var elephants in Enum.GetValues<HeritageChess.ElephantMove>())
            {
                var game = new HeritageChess { Queens = queens, Elephants = elephants };
                for (int n = 0; n < 200; n++)
                {
                    var s = Enumerable.Range(0, 64).Select(_ => codes[random.Next(codes.Length)] * (random.Next(2) * 2 - 1)).ToArray();
                    for (int square = 0; square < 64; square++)
                        foreach (int by in new[] { 1, -1 }) Assert.Equal(game.Attackers(s, square, by).Any(), game.Attacked(s, square, by));
                }
            }
    }
}
