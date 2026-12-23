using System;
using System.Linq;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using static BoardGames.App.Core.Services.TimberstackRules;

namespace BoardGames.Tests.Core;

/// <summary>Timberstack: the tower, the balance, the steady-hand pull, laying blocks on top and the computer players.</summary>
public class TimberstackTests
{
    private const int Steady = 0, Shaky = 999;

    private static (TimberstackRules Rules, Board Board) Start(int seed = 1)
    {
        var rules = new TimberstackRules(new Random(seed));
        var board = new Board(new BoardConfiguration(Size, Size));
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, StackFrom + 1234, StackCell, Player.X);
        return (rules, board);
    }

    /// <summary>Picks, pulls (with the given pushes) and, if the tower stands, lays the block on top at <paramref name="place"/>.</summary>
    private static void Turn(TimberstackRules rules, Board board, int cell, int pushes = Steady, int place = 1)
    {
        var p = ToAct(board);
        rules.ExecuteMove(board, -1, cell, p);
        rules.ExecuteMove(board, PullFrom + pushes, cell, p);
        if (Fallen(board)) return;
        var places = PlacesOnTop(board);
        rules.ExecuteMove(board, -1, places.FirstOrDefault(c => PlaceOf(c) == place, places[0]), p);
    }

    [Fact]
    public void TheTower_Starts18LevelsHigh_WithEveryBlockButTheTopLevelPullable()
    {
        var (_, board) = Start();
        Assert.Equal(StartLevels - 1, Top(board));
        Assert.All(Enumerable.Range(0, StartLevels), l => Assert.Equal(3, InLevel(board, l)));
        Assert.Equal((StartLevels - 1) * 3, Pullable(board).Count);
        Assert.Equal(1.5, Balance(board, 0).Margin, 3);
    }

    [Fact]
    public void TheGrips_AreNeverOnTheVisibleGrid()
    {
        var (_, board) = Start();
        Assert.All(Enumerable.Range(SecretStart, Blocks), i => Assert.True(IsSecret(i)));
        Assert.All(Enumerable.Range(0, TowerCells), i => Assert.False(IsSecret(i)));
        Assert.False(IsSecret(HandCell));
        Assert.Equal(10, BoardShape.Rows(GameType.Timberstack, Size));
    }

    [Fact]
    public void APull_PutsTheBlockInHand_ThenThePlayerChoosesWhereItGoesOnTop()
    {
        var (rules, board) = Start();
        rules.ExecuteMove(board, -1, Cell(4, 1), Player.X);
        Assert.Equal(Cell(4, 1), Selected(board));
        rules.ExecuteMove(board, PullFrom + Steady, Cell(4, 1), Player.X);
        Assert.False(Has(board, Cell(4, 1)));
        Assert.True(Holding(board));
        Assert.Equal(Player.X, ToAct(board)); // still X's turn: the block has to go on top
        Assert.Equal([Cell(StartLevels, 0), Cell(StartLevels, 1), Cell(StartLevels, 2)], rules.GetValidDestinations(board, -1, Player.X));
        rules.ExecuteMove(board, -1, Cell(StartLevels, 2), Player.X);
        Assert.True(Has(board, Cell(StartLevels, 2)));
        Assert.False(Holding(board));
        Assert.Equal(Player.O, ToAct(board));
        // While the top level is unfinished, the level under it is off limits too.
        Assert.DoesNotContain(Cell(StartLevels - 1, 0), Pullable(board));
    }

    [Fact]
    public void LeavingOneEdgeBlock_AlwaysTopplesTheTower_HoweverSteadyTheHand()
    {
        var (rules, board) = Start();
        Turn(rules, board, Cell(3, 1));
        Turn(rules, board, Cell(3, 0));
        Assert.True(Fallen(board));
        Assert.Equal(GameResult.XWins, rules.CheckResult(board)); // O pulled it, so X wins
    }

    [Fact]
    public void TwoEdges_OrTheMiddleAlone_StillStand_WithASteadyHand()
    {
        var (rules, board) = Start();
        Turn(rules, board, Cell(3, 1)); // two edges left
        Turn(rules, board, Cell(6, 0));
        Turn(rules, board, Cell(6, 2)); // the middle alone
        Assert.False(Fallen(board));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        Assert.InRange(Balance(board, 0).Margin, 0.45, 0.55);
    }

    [Fact]
    public void AShakyPull_TopplesAWeakenedTower_WhereASteadyOneDoesnt()
    {
        var (rules, board) = Start();
        Turn(rules, board, Cell(2, 0));
        Turn(rules, board, Cell(2, 2)); // level 3 is down to its middle block
        var steady = board.Clone();
        Turn(rules, board, Cell(10, 1), Shaky);
        Assert.True(Fallen(board));
        Turn(rules, steady, Cell(10, 1), Steady);
        Assert.False(Fallen(steady));
    }

    [Fact]
    public void ThePushes_ShakeTheTower_MoreOffCentre_AndMoreForATightBlock()
    {
        Assert.True(ShakeOf(0, 0.5) < ShakeOf(111, 0.5));
        Assert.True(ShakeOf(111, 0.5) < ShakeOf(555, 0.5));
        Assert.True(ShakeOf(555, 0.5) < ShakeOf(999, 0.5));
        Assert.True(ShakeOf(333, 0.2) < ShakeOf(333, 0.9));
        // A tight block's steady zone is narrower and its marker faster.
        Assert.True(Zone(0.9) < Zone(0.2));
        Assert.True(Swing(0.9) > Swing(0.2));
        Assert.True(InZone(1, 0.2));
        Assert.False(InZone(5, 0.9));
    }

    [Fact]
    public void HalfTheShake_LastsIntoTheNextTurn()
    {
        var (rules, board) = Start();
        rules.ExecuteMove(board, -1, Cell(12, 1), Player.X);
        double added = ShakeOf(444, Tightness(board));
        rules.ExecuteMove(board, PullFrom + 444, Cell(12, 1), Player.X);
        Assert.Equal(added, Shake(board), 3);
        Assert.Equal(added, LastShake(board)!.Value, 3);
        rules.ExecuteMove(board, -1, Cell(StartLevels, 1), Player.X);
        Assert.Equal(added / 2, Shake(board), 2);
    }

    [Fact]
    public void PickingASecondBlock_JigglesTheTower()
    {
        var (rules, board) = Start();
        rules.ExecuteMove(board, -1, Cell(5, 1), Player.X);
        Assert.Equal(0, Shake(board));
        rules.ExecuteMove(board, -1, Cell(5, 1), Player.X); // the same block again: nothing
        Assert.Equal(0, Shake(board));
        rules.ExecuteMove(board, -1, Cell(7, 1), Player.X);
        Assert.Equal(PickShake, Shake(board), 3);
    }

    [Fact]
    public void WhereTheBlockGoesOnTop_MovesTheWeight()
    {
        var (_, board) = Start();
        // Level 17, just under the top, is down to its middle block.
        board.UndoMove(Cell(16, 0));
        board.UndoMove(Cell(16, 2));
        var middle = board.Clone();
        var edge = board.Clone();
        middle.MakeMove(Cell(StartLevels, 1), Player.None, PieceType.Pawn);
        edge.MakeMove(Cell(StartLevels, 0), Player.None, PieceType.Pawn);
        Assert.Equal(0.5, Balance(middle, 0).Margin, 3);
        Assert.Equal(0.25, Balance(edge, 0).Margin, 3); // a quarter of the weight above sits one block off centre
    }

    [Fact]
    public void TheActions_OfferASteadyPush_ForThePickedBlock()
    {
        var (rules, board) = Start();
        Assert.Empty(rules.GetActions(board, Player.X));
        rules.ExecuteMove(board, -1, Cell(5, 1), Player.X);
        var push = Assert.Single(rules.GetActions(board, Player.X));
        Assert.Equal(PullFrom, push.From);
        Assert.Equal(Cell(5, 1), push.To);
        Assert.Equal(Cell(5, 1), push.Cell);
        Assert.Equal(Tightness(board), push.Steady);
        Assert.Empty(rules.GetActions(board, Player.O));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_PlaysWholeGames(Difficulty level)
    {
        for (int g = 0; g < 4; g++)
        {
            var rules = new TimberstackRules(new Random(g));
            var board = new Board(new BoardConfiguration(Size, Size));
            rules.InitializeBoard(board);
            int moves = 0;
            while (rules.CheckResult(board) == GameResult.InProgress && moves++ < 600)
            {
                var p = ToAct(board);
                int m = rules.ChooseAiMove(board, p, level)!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
            Assert.True(Fallen(board));
        }
    }

    [Fact]
    public void Hard_OutlastsMedium()
    {
        int hard = 0, games = 60;
        for (int g = 0; g < games; g++)
        {
            var rules = new TimberstackRules(new Random(g));
            var board = new Board(new BoardConfiguration(Size, Size));
            rules.InitializeBoard(board);
            var hardSide = g % 2 == 0 ? Player.X : Player.O;
            while (rules.CheckResult(board) == GameResult.InProgress)
            {
                var p = ToAct(board);
                int m = rules.ChooseAiMove(board, p, p == hardSide ? Difficulty.Hard : Difficulty.Medium)!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
            }
            if (Toppler(board) != hardSide) hard++;
        }
        Assert.True(hard > games * 0.65, $"Hard won {hard} of {games}");
    }

    [Fact]
    public void TheMoveList_SaysWhatHappened()
    {
        var (rules, board) = Start();
        var before = board.Clone();
        rules.ExecuteMove(board, -1, Cell(5, 1), Player.X);
        Assert.StartsWith("Felt the middle block of level 6: ", rules.Describe(before, board, -1, Cell(5, 1), Player.X));
        before = board.Clone();
        rules.ExecuteMove(board, PullFrom + Steady, Cell(5, 1), Player.X);
        Assert.Equal("Pulled the middle block of level 6 with a steady hand", rules.Describe(before, board, PullFrom + Steady, Cell(5, 1), Player.X));
        before = board.Clone();
        rules.ExecuteMove(board, -1, Cell(StartLevels, 0), Player.X);
        Assert.Equal("Laid it on top, left", rules.Describe(before, board, -1, Cell(StartLevels, 0), Player.X));
    }
}
