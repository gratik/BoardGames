using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

public class DominoesTests
{
    private const int Seed = 1234;

    private static Board NewBoard(int players = 2) =>
        new(new BoardConfiguration(DominoesRules.Size, DominoesRules.Size) { Players = players });

    private static Board Dealt(int players = 2, int seed = Seed)
    {
        var board = NewBoard(players);
        var rules = new DominoesRules(new Random(1));
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, DominoesRules.DealFrom + seed, DominoesRules.BoneyardCell, Player.X);
        return board;
    }

    /// <summary>A dealt two-player board with chosen hands, line and boneyard (boneyard listed bottom first).</summary>
    private static Board Arranged(int[][] hands, (int L, int R)[] line, int[] boneyard, Player toMove)
    {
        var board = NewBoard(hands.Length);
        new DominoesRules().InitializeBoard(board);
        for (int i = 0; i < DominoesRules.Tiles; i++) board.SetCount(DominoesRules.BoneyardStart + i, i < boneyard.Length ? boneyard[i] : 0);
        board.UndoMove(DominoesRules.BoneyardCell);
        if (boneyard.Length > 0) { board.MakeMove(DominoesRules.BoneyardCell, Player.None, PieceType.Pawn); board.SetCount(DominoesRules.BoneyardCell, boneyard.Length); }
        for (int seat = 0; seat < hands.Length; seat++)
            for (int j = 0; j < hands[seat].Length; j++)
            {
                int cell = DominoesRules.HandCell(seat, j);
                board.MakeMove(cell, DominoesRules.PlayerAt(seat), PieceType.Pawn);
                board.SetCount(cell, hands[seat][j]);
            }
        for (int k = 0; k < line.Length; k++)
        {
            int cell = DominoesRules.Centre + k;
            board.MakeMove(cell, Player.X, PieceType.Pawn);
            board.SetCount(cell, DominoesRules.Code(line[k].L, line[k].R));
        }
        board.SetCount(DominoesRules.RightCountCell, Math.Max(0, line.Length - 1));
        board.SetCount(DominoesRules.DealtCell, 1);
        board.SetCount(DominoesRules.TurnCell, DominoesRules.SeatOf(toMove));
        return board;
    }

    private static int T(int a, int b) => DominoesRules.Code(a, b);

    [Fact]
    public void BeforeTheDeal_XCanOnlyShuffleAndDeal()
    {
        var board = NewBoard();
        var rules = new DominoesRules();
        rules.InitializeBoard(board);
        Assert.Equal(28, DominoesRules.BoneyardLeft(board));
        Assert.Equal([DominoesRules.DealFrom], rules.GetAvailableMoves(board, Player.X));
        var action = Assert.Single(rules.GetActions(board, Player.X));
        Assert.Equal(DominoesRules.BoneyardCell, action.Cell);
        Assert.Contains(DominoesRules.BoneyardCell, rules.GetValidDestinations(board, action.From, Player.X));
    }

    [Theory]
    [InlineData(2, 7, 14)]
    [InlineData(3, 5, 13)]
    [InlineData(4, 5, 8)]
    public void TheDeal_GivesEachPlayerTheirTiles_AndTheRestToTheBoneyard(int players, int each, int left)
    {
        var board = Dealt(players);
        for (int seat = 0; seat < players; seat++) Assert.Equal(each, DominoesRules.HandCount(board, seat));
        Assert.Equal(left, DominoesRules.BoneyardLeft(board));
        // Every tile of the set is somewhere, once.
        var all = Enumerable.Range(0, players).SelectMany(s => DominoesRules.Hand(board, s))
            .Concat(Enumerable.Range(0, left).Select(i => board.GetCount(DominoesRules.BoneyardStart + i))).ToList();
        Assert.Equal(28, all.Distinct().Count());
    }

    [Fact]
    public void TheSameSeed_DealsTheSameTiles()
    {
        var a = Dealt(seed: 77);
        var b = Dealt(seed: 77);
        Assert.Equal(DominoesRules.Hand(a, 0), DominoesRules.Hand(b, 0));
        Assert.NotEqual(DominoesRules.Hand(a, 0), DominoesRules.Hand(Dealt(seed: 78), 0));
    }

    [Fact]
    public void TheHighestDouble_Leads_AndMustBePlayedFirst()
    {
        var board = Dealt();
        var rules = new DominoesRules();
        var leader = DominoesRules.ToMove(board);
        int seat = DominoesRules.SeatOf(leader);
        var doubles = Enumerable.Range(0, 2).SelectMany(s => DominoesRules.Hand(board, s)).Where(t => DominoesRules.Pips(t).Left == DominoesRules.Pips(t).Right).ToList();
        var moves = rules.GetAvailableMoves(board, leader);
        var lead = board.GetCount(Assert.Single(moves));
        if (doubles.Count > 0)
        {
            Assert.Equal(doubles.Max(), lead);
            Assert.Contains(lead, DominoesRules.Hand(board, seat));
        }
        Assert.Empty(rules.GetAvailableMoves(board, DominoesRules.PlayerAt(1 - seat)));
    }

    [Fact]
    public void ATile_GoesOnAMatchingEnd_WithTheMatchingPipsTouching()
    {
        var rules = new DominoesRules();
        // Line 3|5 5|5; X holds 2|3 (left only) and 5|6 (right only) and 1|1 (neither).
        var board = Arranged([[T(1, 1), T(2, 3), T(5, 6)], [T(0, 0), T(4, 4)]], [(3, 5), (5, 5)], [T(0, 1)], Player.X);
        Assert.Equal(3, DominoesRules.LeftEnd(board));
        Assert.Equal(5, DominoesRules.RightEnd(board));
        int c23 = DominoesRules.HandCell(0, 1), c56 = DominoesRules.HandCell(0, 2), c11 = DominoesRules.HandCell(0, 0);
        Assert.Equal([DominoesRules.Centre - 1], rules.GetValidDestinations(board, c23, Player.X));
        Assert.Equal([DominoesRules.Centre + 2], rules.GetValidDestinations(board, c56, Player.X));
        Assert.Empty(rules.GetValidDestinations(board, c11, Player.X));

        rules.ExecuteMove(board, c23, DominoesRules.Centre - 1, Player.X);
        Assert.Equal(2, DominoesRules.LeftEnd(board)); // played as 2|3, the 3 against the 3
        Assert.Equal([T(1, 1), T(5, 6)], DominoesRules.Hand(board, 0)); // the hand closes up
        Assert.Equal(Player.O, DominoesRules.ToMove(board));
    }

    [Fact]
    public void AStuckPlayer_DrawsUntilTheyCanPlay_ThenPasses_WhenTheBoneyardIsEmpty()
    {
        var rules = new DominoesRules();
        // O holds nothing on 3 or 5; the boneyard's top tile is 0|1, then 5|2 underneath.
        var board = Arranged([[T(6, 6), T(1, 6)], [T(0, 0), T(2, 2)]], [(3, 5)], [T(2, 5), T(0, 1)], Player.O);
        Assert.Equal([DominoesRules.BoneyardCell], rules.GetAvailableMoves(board, Player.O));
        var draw = Assert.Single(rules.GetActions(board, Player.O));
        rules.ExecuteMove(board, draw.From, draw.To, Player.O);
        Assert.Contains(T(0, 1), DominoesRules.Hand(board, 1));
        Assert.Equal(Player.O, DominoesRules.ToMove(board)); // still stuck: draws again
        rules.ExecuteMove(board, DominoesRules.BoneyardCell, DominoesRules.HandCell(1, 3), Player.O); // 2|5 sorts in at the end of the hand
        Assert.Equal(0, DominoesRules.BoneyardLeft(board));
        Assert.Contains(DominoesRules.HandCell(1, 3), rules.GetAvailableMoves(board, Player.O)); // 2|5 fits

        // X can't play 3 or 5 with 6|6 and 1|6, and the boneyard is empty: X passes.
        rules.ExecuteMove(board, DominoesRules.HandCell(1, 3), DominoesRules.Centre + 1, Player.O);
        Assert.Equal([DominoesRules.PassFrom], rules.GetAvailableMoves(board, Player.X));
        rules.ExecuteMove(board, DominoesRules.PassFrom, DominoesRules.PassCell, Player.X);
        Assert.Equal(Player.O, DominoesRules.ToMove(board));
    }

    [Fact]
    public void EmptyingYourHand_Wins()
    {
        var rules = new DominoesRules();
        var board = Arranged([[T(5, 6)], [T(0, 0), T(4, 4)]], [(3, 5)], [], Player.X);
        rules.ExecuteMove(board, DominoesRules.HandCell(0, 0), DominoesRules.Centre + 1, Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public void ABlockedLine_IsWonByTheFewestPips()
    {
        var rules = new DominoesRules();
        // Ends 3 and 3; nobody holds a 3; boneyard empty. X has 1|1 (2 pips), O has 6|6 (12).
        var board = Arranged([[T(1, 1)], [T(6, 6)]], [(3, 5), (5, 3)], [], Player.X);
        Assert.True(DominoesRules.Blocked(board));
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        var tie = Arranged([[T(1, 2)], [T(0, 0), T(1, 2)]], [(3, 5), (5, 3)], [], Player.X);
        Assert.Equal(GameResult.Draw, rules.CheckResult(tie)); // 3 pips each
    }

    [Fact]
    public void OtherPlayersTiles_AreHidden_AndTheirPipsNeverReachTheScreen()
    {
        var board = Dealt();
        int mine = DominoesRules.HandCell(0, 0), theirs = DominoesRules.HandCell(1, 0);
        Assert.True(PieceVisibility.IsVisible(GameType.Dominoes, mine, Player.X, PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.O, Player.X));
        Assert.False(PieceVisibility.IsVisible(GameType.Dominoes, theirs, Player.O, PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X, Player.X));
        Assert.Equal("O's hand, a tile face down", CellDescription.Describe(GameType.Dominoes, theirs, DominoesRules.Size, Player.O, PieceType.Pawn, board.GetCount(theirs), visible: false));
        Assert.StartsWith("X's hand, ", CellDescription.Describe(GameType.Dominoes, mine, DominoesRules.Size, Player.X, PieceType.Pawn, board.GetCount(mine)));
    }

    [Fact]
    public async Task TheSceneState_SendsBacksForHiddenTiles_AndNoSecretCounts()
    {
        var engine = new GameEngine(Mock.Of<IAiPlayer>(), [new TicTacToeRules(), new DominoesRules(new Random(3))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.Dominoes, GameMode.PvC, Difficulty.Medium, NewBoard().Configuration);
        await engine.HumanMove(DominoesRules.DealFrom + Seed, DominoesRules.BoneyardCell);
        var state = BoardGames.App.Components.Game.Rendering.BoardSceneState.Build(engine, new(), [], null, viewer: Player.X);
        int theirs = DominoesRules.HandCell(1, 0), mine = DominoesRules.HandCell(0, 0);
        Assert.Equal((int)Player.O, state.Owners[theirs]);
        Assert.Equal("Pawn", state.Pieces[theirs]);
        Assert.Equal(0, state.Counts[theirs]);
        Assert.NotEqual(0, state.Counts[mine]);
        Assert.All(Enumerable.Range(DominoesRules.BoneyardStart, DominoesRules.Tiles), i => Assert.Equal(0, state.Counts[i]));
    }

    [Fact]
    public async Task ComputersPlayWholeGames_ToAResult()
    {
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        foreach (var players in new[] { 2, 3, 4 })
            for (int g = 0; g < 5; g++)
            {
                var engine = new GameEngine(ai, [new TicTacToeRules(), new DominoesRules(new Random(g * 10 + players))], Mock.Of<ILogger<GameEngine>>());
                await engine.StartGame(GameType.Dominoes, GameMode.CvC, g % 2 == 0 ? Difficulty.Hard : Difficulty.Medium, NewBoard(players).Configuration);
                while (engine.Result == GameResult.InProgress && engine.MoveHistory.Count < 200) await engine.TriggerAiMove();
                Assert.NotEqual(GameResult.InProgress, engine.Result);
            }
    }

    [Fact]
    public void MovesAreWritten_InWords()
    {
        var rules = new DominoesRules();
        var board = Arranged([[T(1, 1), T(2, 3)], [T(0, 0), T(4, 4)]], [(3, 5)], [T(0, 1)], Player.X);
        var before = board.Clone();
        rules.ExecuteMove(board, DominoesRules.HandCell(0, 1), DominoesRules.Centre - 1, Player.X);
        Assert.Equal("2|3 left", rules.Describe(before, board, DominoesRules.HandCell(0, 1), DominoesRules.Centre - 1, Player.X));
        Assert.Equal("draws", rules.Describe(board, board, DominoesRules.BoneyardCell, DominoesRules.HandCell(1, 2), Player.O));
        Assert.Equal("🀱", DominoesRules.Glyph(T(0, 0)));
    }
}
