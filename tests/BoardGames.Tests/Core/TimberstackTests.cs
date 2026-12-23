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

    private static (TimberstackRules Rules, Board Board) StartWith(int variant, int players = 2, int seed = 1)
    {
        var rules = new TimberstackRules(new Random(seed));
        var board = new Board(new BoardConfiguration(Size, Size) { Variant = variant, Players = players });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, StackFrom + 1234, StackCell, Player.X);
        return (rules, board);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(6)]
    public void WithMorePlayers_TurnsGoRound_AndTheLastToLayABlockSafelyWins(int players)
    {
        var (rules, board) = StartWith(0, players);
        for (int i = 0; i < players; i++)
        {
            Assert.Equal((Player)(i + 1), ToAct(board));
            Turn(rules, board, Cell(2 * i, 1));
        }
        Assert.Equal(Player.X, ToAct(board));
        Turn(rules, board, Cell(4, 0)); // the last edge block of a level is left alone
        Assert.True(Fallen(board));
        Assert.Equal(Player.X, Toppler(board));
        Assert.Equal(((Player)players).WinFor(), rules.CheckResult(board)); // the player before X
    }

    [Fact]
    public void InTheClassicRules_BlocksNeverMove_AndThereIsOneWayOut()
    {
        var (rules, board) = StartWith(0);
        rules.ExecuteMove(board, -1, Cell(5, 0), Player.X);
        Assert.Empty(rules.GetValidDestinations(board, PullFrom + OtherWay, Player.X));
        rules.ExecuteMove(board, PullFrom + 555, Cell(5, 0), Player.X);
        Assert.All(Enumerable.Range(0, TowerCells), c => Assert.Equal(default, LieAt(board, c)));
    }

    [Fact]
    public void ALie_SurvivesBeingPacked()
    {
        var (_, board) = StartWith(1);
        foreach (var lie in new Lie[] { new(0.12, -0.34, 0.05), new(-0.6, 0.6, -0.3), new(0, 0, 0), new(0.01, 0, 0) })
        {
            board.SetCount(7, 8 + 1000 * PackLie(lie));
            var back = LieAt(board, 7);
            Assert.Equal(lie.X, back.X, 6);
            Assert.Equal(lie.Z, back.Z, 6);
            Assert.Equal(lie.Turn, back.Turn, 6);
            Assert.Equal(7, BlockAt(board, 7));
        }
    }

    [Fact]
    public void TheDraggingRules_BalanceAStraightTower_JustLikeTheClassicOnes()
    {
        var random = new Random(5);
        for (int g = 0; g < 40; g++)
        {
            var (_, plain) = StartWith(0);
            var (_, drags) = StartWith(1);
            for (int k = 0; k < 6; k++)
            {
                int c = random.Next((StartLevels - 1) * 3);
                plain.UndoMove(c); drags.UndoMove(c);
            }
            if (Enumerable.Range(0, StartLevels).Any(l => InLevel(plain, l) == 0)) continue;
            double shake = random.NextDouble() / 4;
            double a = Balance(plain, shake).Margin, b = Balance(drags, shake).Margin;
            if (a > 0 || b > 0) Assert.Equal(a, b, 6);
            Assert.InRange(Tolerance(drags, shake) - Tolerance(plain, shake), -0.001, 0.001);
        }
    }

    [Fact]
    public void PullingAMiddleBlock_DragsWhatRestsOnIt_AndSlidesItsNeighbours()
    {
        var (rules, board) = StartWith(1);
        rules.ExecuteMove(board, -1, Cell(6, 1), Player.X);
        rules.ExecuteMove(board, PullFrom + 444, Cell(6, 1), Player.X);
        var above = LieAt(board, Cell(7, 0));
        Assert.True(above.X > 0.02); // level 7's blocks run along x, and come out that way
        Assert.Equal(0, above.Z);
        Assert.Equal(0, above.Turn);
        Assert.Equal(above, LieAt(board, Cell(17, 2)));  // the whole tower above moved together
        Assert.Equal(default, LieAt(board, Cell(5, 1))); // and nothing below
        Assert.InRange(LieAt(board, Cell(6, 0)).X, above.X / 2 - 0.011, above.X / 2 + 0.011);
        // The block laid on top lines up with the level under it.
        rules.ExecuteMove(board, -1, Cell(StartLevels, 1), Player.X);
        Assert.Equal(above.X, LieAt(board, Cell(StartLevels, 1)).X, 6);
    }

    [Fact]
    public void PullingAnEdgeBlock_TwistsTheTower_AndTheOtherWayTwistsItBack()
    {
        var (rules, board) = StartWith(1);
        rules.ExecuteMove(board, -1, Cell(6, 0), Player.X);
        rules.ExecuteMove(board, PullFrom + 666, Cell(6, 0), Player.X);
        double turn = LieAt(board, Cell(12, 1)).Turn;
        Assert.NotEqual(0, turn);

        var (rules2, board2) = StartWith(1);
        rules2.ExecuteMove(board2, -1, Cell(6, 0), Player.X);
        rules2.ExecuteMove(board2, PullFrom + OtherWay + 666, Cell(6, 0), Player.X);
        Assert.Equal(-turn, LieAt(board2, Cell(12, 1)).Turn, 6);
        Assert.True(LieAt(board2, Cell(12, 1)).X < 0);
        Assert.Contains("out the far side", rules2.Describe(board, board2, PullFrom + OtherWay + 666, Cell(6, 0), Player.X));
    }

    [Fact]
    public void ADraggedTower_HasLessRoom()
    {
        var (_, board) = StartWith(1);
        double before = Balance(board, 0).Margin;
        for (int c = Cell(8, 0); c < Cell(StartLevels, 0); c++) board.SetCount(c, c + 1 + 1000 * PackLie(new(0.3, 0, 0)));
        var (margin, level, dir) = Balance(board, 0);
        Assert.Equal(before - 0.3, margin, 1);
        Assert.InRange(level, -1, 7);
        Assert.Equal(0, dir); // leaning the way it was dragged
    }

    [Fact]
    public void TheDraggingRules_OfferBothWaysOut()
    {
        var (rules, board) = StartWith(1);
        rules.ExecuteMove(board, -1, Cell(5, 1), Player.X);
        var actions = rules.GetActions(board, Player.X);
        Assert.Equal([PullFrom, PullFrom + OtherWay], actions.Select(a => a.From));
        Assert.All(actions, a => Assert.Equal(Tightness(board), a.Steady));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(0, 6)]
    [InlineData(1, 4)]
    public void TheComputer_PlaysEveryRuleSet_WithAnyNumber(int variant, int players)
    {
        for (int g = 0; g < 3; g++)
        {
            var (rules, board) = StartWith(variant, players, g);
            int moves = 0;
            while (rules.CheckResult(board) == GameResult.InProgress && moves++ < 600)
            {
                var p = ToAct(board);
                int m = rules.ChooseAiMove(board, p, (Difficulty)(moves % 3))!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
            }
            Assert.True(Fallen(board));
            Assert.True(rules.CheckResult(board).IsWin());
        }
    }
}
