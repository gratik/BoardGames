using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

public class TurnToStoneTests
{
    private const Player X = Player.X, O = Player.O;
    private static readonly TurnToStoneRules Rules = new(new Random(1), TimeSpan.FromMilliseconds(40));

    /// <summary>"C2": spoke C, ring 2.</summary>
    private static int At(string name) => TurnToStoneRules.Cell(name[1] - '0', name[0] - 'A');

    /// <summary>An awake temple with only these pieces: "X C2" a thief, "X* C3" with gold, "# F1" a statue.</summary>
    private static Board Temple(char gaze, string pieces, Player toMove = X, int variant = 0, int players = 2)
    {
        var board = new Board(new BoardConfiguration(TurnToStoneRules.Size, TurnToStoneRules.Size) { Variant = variant, Players = players });
        foreach (var piece in pieces.Split(',', StringSplitOptions.TrimEntries))
        {
            var part = piece.Split(' ');
            if (part[0] == "#") board.MakeMove(At(part[1]), Player.None, PieceType.Statue);
            else board.MakeMove(At(part[1]), part[0][0] switch { 'X' => X, 'O' => O, var c => (Player)(c - '0') }, part[0].EndsWith('*') ? PieceType.King : PieceType.Pawn);
        }
        board.SetCount(TurnToStoneRules.SistersCell, gaze - 'A' + 1);
        board.SetCount(TurnToStoneRules.TurnCell, (int)toMove - 1);
        return board;
    }

    private static List<string> From(Board board, string from, Player player = X) =>
        Rules.GetValidDestinations(board, At(from), player).Select(TurnToStoneRules.Name).Order().ToList();

    private static (char, char) Gaze(Board board) => ((char)('A' + TurnToStoneRules.Gaze(board).First), (char)('A' + TurnToStoneRules.Gaze(board).Second));

    [Fact]
    public void TheGame_StartsByWakingTheSisters_AndTheSamePlayerMoves()
    {
        var board = new Board(new BoardConfiguration(16, 16));
        Rules.InitializeBoard(board);
        Assert.Equal(6, TurnToStoneRules.Standing(board, X));
        Assert.Equal(6, TurnToStoneRules.Standing(board, O));

        var wake = Assert.Single(Rules.GetActions(board, X));
        Assert.Empty(Rules.GetActions(board, O));
        Rules.ExecuteMove(board, wake.From, wake.To, X);
        Assert.True(TurnToStoneRules.Awake(board));
        Assert.Empty(Rules.GetActions(board, X));
        Assert.Equal(6, Rules.GetAvailableMoves(board, X).Count);
        Assert.Empty(Rules.GetAvailableMoves(board, O));
    }

    [Fact]
    public void AThief_GoesInOrRound_OneToThreeSpaces_AndNotThroughAnyone()
    {
        var board = Temple('H', "X C1, O E1, O K0");
        Assert.Equal(["A1", "B1", "C2", "C3", "D1", "P1"], From(board, "C1")); // round past A to P; E is taken; never back out empty-handed
        Assert.Equal(["C1", "C2", "C3"], From(Temple('H', "X C0, O K0"), "C0"));
        Assert.Equal(["C1"], From(Temple('H', "X C0, # C2, O K0"), "C0"));
    }

    [Fact]
    public void AThiefWithGold_GoesOutOrRound()
    {
        Assert.Equal(["A2", "B2", "C0", "C1", "D2", "E2", "F2", "P2"], From(Temple('H', "X* C2, O K0"), "C2"));
        Assert.DoesNotContain("C0", From(Temple('H', "X* C2, O C0"), "C2")); // the doorway is taken
    }

    [Theory]
    [InlineData("C1", 'H', 'P')]
    [InlineData("C2", 'I', 'A')]
    [InlineData("C3", 'J', 'B')]
    public void TheSisters_TurnAsFarAsTheThiefMoved(string to, char first, char second)
    {
        var board = Temple('G', "X C0, O K0");
        Rules.ExecuteMove(board, At("C0"), At(to), X);
        Assert.Equal((first, second), Gaze(board));
        Assert.Equal(O, TurnToStoneRules.ToMove(board));
    }

    [Fact]
    public void SheTurnsOnlyTheFirstThiefToStone_WhereSheStops_AndThenTurnsTheOtherWay()
    {
        // From G two notches on: past H (safe) to I, where the thief in front shelters the one behind.
        var board = Temple('G', "X C0, X M0, O H2, O* I2, O I1, O K0");
        Rules.ExecuteMove(board, At("C0"), At("C2"), X);
        Assert.Equal(PieceType.Statue, board.GetPiece(At("I2")));
        Assert.Equal(Player.None, board[At("I2")]);
        Assert.Equal((int)O, board.GetCount(At("I2")));
        Assert.Equal(O, board[At("I1")]);
        Assert.Equal(O, board[At("H2")]);

        Rules.ExecuteMove(board, At("K0"), At("K1"), O);
        Assert.Equal('H', Gaze(board).Item1); // back the way she came
        Assert.Equal(PieceType.Statue, board.GetPiece(At("H2")));
    }

    [Fact]
    public void AStatue_SheltersEveryoneBehindIt_AndDoorwaysAreSafe()
    {
        var board = Temple('G', "X C0, X M0, # H3, O H1, O P0");
        Rules.ExecuteMove(board, At("C0"), At("C1"), X); // they look along H and P
        Assert.Equal(O, board[At("H1")]);
        Assert.Equal(O, board[At("P0")]);
        Assert.Equal(0, board.GetCount(TurnToStoneRules.AnticlockwiseCell));
    }

    [Fact]
    public void AThief_CanTurnHimselfToStone_AndLoseHisGold()
    {
        var board = Temple('A', "X C0, X M0, O K0");
        Rules.ExecuteMove(board, At("C0"), At("C2"), X); // two notches on from A is C
        Assert.Equal(PieceType.Statue, board.GetPiece(At("C2")));
        Assert.Equal((int)X, board.GetCount(At("C2")));
        Assert.Equal(PieceType.None, board.GetPiece(At("C0")));
    }

    [Fact]
    public void GoldIsPickedUpAtTheirFeet_AndCountsAtADoorway()
    {
        var board = Temple('A', "X C2, X M0, O K0, O F0");
        Rules.ExecuteMove(board, At("C2"), At("C3"), X);
        Assert.Equal(PieceType.King, board.GetPiece(At("C3")));
        Rules.ExecuteMove(board, At("K0"), At("K2"), O);
        Assert.DoesNotContain(At("C3"), Rules.GetAvailableMoves(board, X)); // he moved last, so he rests
        Rules.ExecuteMove(board, At("M0"), At("M1"), X);
        Rules.ExecuteMove(board, At("F0"), At("F1"), O);
        Rules.ExecuteMove(board, At("C3"), At("C0"), X);
        Assert.Equal(1, TurnToStoneRules.Home(board, X));
        Assert.Equal(PieceType.Pawn, board.GetPiece(At("C0")));
    }

    [Fact]
    public void TheOnlyThiefWhoCanMove_NeedNotRest()
    {
        var board = Temple('G', "X C1, O K0, O F0");
        Rules.ExecuteMove(board, At("C1"), At("C2"), X);
        Rules.ExecuteMove(board, At("K0"), At("K1"), O);
        Assert.Equal([At("C2")], Rules.GetAvailableMoves(board, X));
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 2)]
    public void TheLastHaul_Wins(int variant, int target)
    {
        var board = Temple('G', "X* C1, X M0, O K0", variant: variant);
        board.SetCount(TurnToStoneRules.HomeCell, target - 1);
        Assert.Equal(GameResult.InProgress, Rules.CheckResult(board));
        Rules.ExecuteMove(board, At("C1"), At("C0"), X);
        Assert.Equal(GameResult.XWins, Rules.CheckResult(board));
        Assert.Contains($"X {target}, O 0", Rules.DescribeResult(board, p => p.ToString()));
    }

    [Fact]
    public void AGangAllTurnedToStone_Loses_AndBothAtOnceGoesToTheRicher()
    {
        var one = Temple('G', "X C0, O H2");
        Rules.ExecuteMove(one, At("C0"), At("C1"), X);
        Assert.Equal(GameResult.XWins, Rules.CheckResult(one));

        // H and P at once: the mover on P and the last O on H.
        var both = Temple('G', "X O1, O H2");
        Rules.ExecuteMove(both, At("O1"), At("P1"), X);
        Assert.Equal(2, both.GetCount(TurnToStoneRules.CaughtCell));
        Assert.Equal(GameResult.Draw, Rules.CheckResult(both));
        both.SetCount(TurnToStoneRules.HomeCell + 1, 1);
        Assert.Equal(GameResult.OWins, Rules.CheckResult(both));
    }

    [Fact]
    public void AGangWithNoMove_Passes()
    {
        var board = Temple('G', "X C0, X M0, O K0, # K1");
        Rules.ExecuteMove(board, At("C0"), At("C1"), X);
        Assert.Equal(X, TurnToStoneRules.ToMove(board));
        Assert.NotEmpty(Rules.GetAvailableMoves(board, X));
        Assert.Empty(Rules.GetAvailableMoves(board, O));
    }

    [Fact]
    public void AQuietGame_GoesToTheRicherGang()
    {
        var board = Temple('G', "X C1, X M0, O K0");
        board.SetCount(TurnToStoneRules.QuietCell, TurnToStoneRules.QuietLimit - 1);
        board.SetCount(TurnToStoneRules.HomeCell + 1, 1);
        Rules.ExecuteMove(board, At("C1"), At("C2"), X);
        Assert.Equal(GameResult.OWins, Rules.CheckResult(board));
    }

    [Fact]
    public void FallenPillars_LieAcrossFromEachOther()
    {
        for (int code = 0; code < TurnToStoneRules.WakeCodes; code++)
        {
            var board = new Board(new BoardConfiguration(16, 16) { Variant = 2 });
            Rules.InitializeBoard(board);
            Rules.ExecuteMove(board, TurnToStoneRules.WakeFrom + code, TurnToStoneRules.SistersCell, X);
            var pillars = Enumerable.Range(0, TurnToStoneRules.Floor).Where(i => board.GetPiece(i) == PieceType.Statue).ToList();
            Assert.Equal(2, pillars.Count);
            Assert.Equal(8, pillars[1] - pillars[0]);
        }
    }

    [Fact]
    public void TheComputer_TurnsAThiefWithGoldToStone_AndTakesTheWinningHaul()
    {
        var catching = Temple('G', "X C0, X M0, O* I2, O K0, O A0");
        foreach (var level in new[] { Difficulty.Medium, Difficulty.Hard })
        {
            var after = catching.Clone();
            int move = Rules.ChooseAiMove(after, X, level)!.Value;
            Rules.ExecuteMove(after, move / 10000 - 1, move % 10000, X);
            Assert.Equal(PieceType.Statue, after.GetPiece(At("I2")));
        }

        var winning = Temple('G', "X* C2, X M0, O K0, O A0", variant: 1);
        winning.SetCount(TurnToStoneRules.HomeCell, 1);
        foreach (var level in new[] { Difficulty.Medium, Difficulty.Hard })
            Assert.Equal((At("C2") + 1) * 10000 + At("C0"), Rules.ChooseAiMove(winning, X, level));
    }

    // ── Three and four gangs ────────────────────────────────────────

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public void MoreGangs_StartWithThreeEach_AndTakeTurns(int players)
    {
        var board = new Board(new BoardConfiguration(16, 16) { Players = players });
        Rules.InitializeBoard(board);
        Rules.ExecuteMove(board, -1, TurnToStoneRules.SistersCell, X);
        Assert.All(PlayerTurns.InPlay(players), gang => Assert.Equal((3, 2), (TurnToStoneRules.Standing(board, gang), TurnToStoneRules.Waiting(board, gang))));
        foreach (var gang in PlayerTurns.InPlay(players))
        {
            Assert.Equal(gang, TurnToStoneRules.ToMove(board));
            int from = Rules.GetAvailableMoves(board, gang)[0];
            Rules.ExecuteMove(board, from, from + 16, gang);
        }
        Assert.Equal(X, TurnToStoneRules.ToMove(board));
    }

    [Fact]
    public void ARivalTurnedToStone_IsAPoint_AndAWaitingThiefTakesTheDoorway()
    {
        var board = Temple('G', "X C0, X M0, O H2, O K0, 3 H0, 3 F0", players: 3);
        Rules.ExecuteMove(board, At("C0"), At("C1"), X);
        Assert.Equal(1, TurnToStoneRules.Home(board, X));
        Assert.Equal(PieceType.Statue, board.GetPiece(At("H2")));
        Assert.Equal(O, board[At("I0")]); // H's doorway is taken, so the next one round
        Assert.Equal(1, TurnToStoneRules.Waiting(board, O));
        Assert.Equal(2, TurnToStoneRules.Standing(board, O));
    }

    [Fact]
    public void YourOwnThiefTurnedToStone_IsNoPoint_AndGoldHomeIsTwo()
    {
        var own = Temple('A', "X C0, X M0, O K0, 3 F0", players: 3);
        Rules.ExecuteMove(own, At("C0"), At("C2"), X);
        Assert.Equal(0, TurnToStoneRules.Home(own, X));
        Assert.Equal(X, own[At("C0")]); // a waiting thief, where he came in

        var home = Temple('G', "3* C1, 3 M0, X K0, O F0", Player.P3, players: 3);
        home.SetCount(TurnToStoneRules.HomeCellOf(2), 3);
        Rules.ExecuteMove(home, At("C1"), At("C0"), Player.P3);
        Assert.Equal(5, TurnToStoneRules.Home(home, Player.P3));
        Assert.Equal(GameResult.P3Wins, Rules.CheckResult(home));
    }

    [Fact]
    public void AGangWithNoThievesLeft_EndsTheGame_ForTheMostPoints()
    {
        // O has used up both waiting thieves.
        var board = Temple('G', "X C0, X M0, O H2, 3 F0, 4 E0", players: 4);
        foreach (var name in new[] { "A2", "B2" }) { board.MakeMove(At(name), Player.None, PieceType.Statue); board.SetCount(At(name), (int)O); }
        board.SetCount(TurnToStoneRules.HomeCellOf(3), 2);
        Rules.ExecuteMove(board, At("C0"), At("C1"), X);
        Assert.Equal(GameResult.P4Wins, Rules.CheckResult(board));
        Assert.StartsWith("Every thief of O's gang is stone. Points: X 1, O 0", Rules.DescribeResult(board, p => p.ToString()));

        board.SetCount(TurnToStoneRules.HomeCellOf(3), 1);
        Assert.Equal(GameResult.XWins, Rules.CheckResult(board)); // level with P4, who has a thief fewer
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public void WithMoreGangs_EveryGameHasAWinner_AndHardWinsMoreThanItsShare(int players)
    {
        const int games = 60; // 24 were too few: over 240, Hard wins 162 with three gangs and 97 with four
        int wins = 0;
        for (int g = 0; g < games; g++)
        {
            var rules = new TurnToStoneRules(new Random(g), positions: Positions);
            var board = new Board(new BoardConfiguration(16, 16) { Players = players, Variant = g % 3 });
            rules.InitializeBoard(board);
            var strong = (Player)(g % players + 1);
            for (int k = 0; k < 1000 && rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                var mover = TurnToStoneRules.ToMove(board);
                int move = rules.ChooseAiMove(board, mover, mover == strong ? Difficulty.Hard : Difficulty.Easy)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, mover);
            }
            Assert.True(rules.CheckResult(board).IsWin());
            if (rules.CheckResult(board).Winner() == strong) wins++;
        }
        Assert.InRange(wins, games / players + 1, games);
    }

    [Fact]
    public async Task EachLevel_BeatsTheOneBelow()
    {
        Assert.InRange(await Wins(Difficulty.Medium, Difficulty.Easy, 24), 16, 24);
        Assert.InRange(await Wins(Difficulty.Hard, Difficulty.Medium, 12), 8, 12);
    }

    [Fact]
    public void WithALimitOnPositions_TheSameSeedPlaysTheSameGame()
    {
        static List<int> Play()
        {
            var rules = new TurnToStoneRules(new Random(1234), positions: Positions);
            var board = new Board(new BoardConfiguration(16, 16));
            rules.InitializeBoard(board);
            var moves = new List<int>();
            while (moves.Count < 1000 && rules.CheckResult(board) == GameResult.InProgress)
            {
                var mover = TurnToStoneRules.ToMove(board);
                moves.Add(rules.ChooseAiMove(board, mover, mover == X ? Difficulty.Hard : Difficulty.Medium)!.Value);
                rules.ExecuteMove(board, moves[^1] / 10000 - 1, moves[^1] % 10000, mover);
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
            return moves;
        }
        Assert.Equal(Play(), Play());
    }

    /// <summary>What Hard gets through in about 25 ms. Counted, so that a busy PC doesn't make it weaker.</summary>
    private const int Positions = 300;

    private static async Task<int> Wins(Difficulty strong, Difficulty weak, int games)
    {
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        int wins = 0;
        for (int g = 0; g < games; g++)
        {
            var rules = new TurnToStoneRules(new Random(g), positions: Positions);
            var side = g % 2 == 0 ? X : O;
            var engine = new GameEngine(new PerSide(ai, side == X ? strong : weak, side == X ? weak : strong), [new TicTacToeRules(), rules], Mock.Of<ILogger<GameEngine>>());
            await engine.StartGame(GameType.TurnToStone, GameMode.CvC, Difficulty.Medium, new BoardConfiguration(16, 16) { Variant = g % 3 });
            while (engine.Result == GameResult.InProgress && engine.MoveHistory.Count < 1000) await engine.TriggerAiMove();
            Assert.NotEqual(GameResult.InProgress, engine.Result);
            if (engine.Result == side.WinFor()) wins++;

            // Replaying the moves gives the same game.
            var (replayed, _) = engine.GetPositionAfter(engine.MoveHistory.Count);
            for (int i = 0; i < replayed.CellCount; i++) Assert.Equal((engine.Board[i], engine.Board.GetPiece(i), engine.Board.GetCount(i)), (replayed[i], replayed.GetPiece(i), replayed.GetCount(i)));
        }
        return wins;
    }

    private sealed class PerSide(IAiPlayer inner, Difficulty x, Difficulty o) : IAiPlayer
    {
        public int ChooseMove(Board b, Player p, Difficulty d, IGameRules r) => inner.ChooseMove(b, p, p == X ? x : o, r);
        public IReadOnlyList<AiMoveEvaluation> GetMoveEvaluations(Board b, Player p, Difficulty d, IGameRules r) => inner.GetMoveEvaluations(b, p, p == X ? x : o, r);
    }
}
