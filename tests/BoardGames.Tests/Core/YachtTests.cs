using System;
using System.Collections.Generic;
using System.Linq;
using Y = BoardGames.App.Core.Services.YachtRules;

namespace BoardGames.Tests.Core;

/// <summary>Yacht: rolling and keeping, the two score cards, bonuses, turns and the computer's dice sense.</summary>
public class YachtTests
{
    private static (Y Rules, Board Board) NewGame(int players = 2, int variant = 0, int seed = 1)
    {
        var rules = new Y(new Random(seed));
        var board = new Board(new BoardConfiguration(Y.Sizes[variant], Y.Sizes[variant]) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static void Roll(Y rules, Board board, Player p, params int[] faces) =>
        rules.ExecuteMove(board, Y.RollCode(faces), Y.CupCell, p);

    private static void Fill(Y rules, Board board, Player p, Y.Box box) =>
        rules.ExecuteMove(board, -1, Y.CellOf(board.Size, box, p), p);

    [Theory]
    [InlineData(Y.Box.Threes, new[] { 3, 3, 3, 1, 2 }, 9)]
    [InlineData(Y.Box.FullHouse, new[] { 2, 2, 5, 5, 5 }, 19)]
    [InlineData(Y.Box.FullHouse, new[] { 5, 5, 5, 5, 5 }, 0)]
    [InlineData(Y.Box.FourOfAKind, new[] { 4, 4, 4, 4, 6 }, 16)]
    [InlineData(Y.Box.FourOfAKind, new[] { 6, 6, 6, 6, 6 }, 24)]
    [InlineData(Y.Box.LittleStraight, new[] { 5, 4, 3, 2, 1 }, 30)]
    [InlineData(Y.Box.LittleStraight, new[] { 2, 3, 4, 5, 6 }, 0)]
    [InlineData(Y.Box.BigStraight, new[] { 2, 3, 4, 5, 6 }, 30)]
    [InlineData(Y.Box.Choice, new[] { 1, 2, 3, 6, 6 }, 18)]
    [InlineData(Y.Box.Yacht, new[] { 2, 2, 2, 2, 2 }, 50)]
    [InlineData(Y.Box.Yacht, new[] { 2, 2, 2, 2, 3 }, 0)]
    public void ClassicCard_ScoresAsInThe1938Rules(Y.Box box, int[] dice, int expected) =>
        Assert.Equal(expected, Y.ScoreOn(Y.ClassicSize, box, dice));

    [Theory]
    [InlineData(Y.Box.ThreeOfAKind, new[] { 3, 3, 3, 1, 2 }, 12)]
    [InlineData(Y.Box.FourOfAKind, new[] { 4, 4, 4, 4, 6 }, 22)]
    [InlineData(Y.Box.FullHouse, new[] { 2, 2, 5, 5, 5 }, 25)]
    [InlineData(Y.Box.SmallStraight, new[] { 1, 3, 4, 2, 6 }, 30)]
    [InlineData(Y.Box.SmallStraight, new[] { 1, 2, 3, 5, 6 }, 0)]
    [InlineData(Y.Box.LargeStraight, new[] { 2, 3, 4, 5, 6 }, 40)]
    [InlineData(Y.Box.LargeStraight, new[] { 1, 3, 4, 2, 6 }, 0)]
    [InlineData(Y.Box.Chance, new[] { 6, 6, 6, 6, 5 }, 29)]
    public void ModernCard_Scores(Y.Box box, int[] dice, int expected) =>
        Assert.Equal(expected, Y.ScoreOn(Y.ModernSize, box, dice));

    [Fact]
    public void TheCards_HaveTwelveAndThirteenBoxes()
    {
        Assert.Equal(12, Y.Scorable(Y.ClassicSize).Count);
        Assert.Equal(13, Y.Scorable(Y.ModernSize).Count);
        Assert.Equal(Y.ClassicSize - 1, Y.Lines(Y.ClassicSize).Count);
        Assert.Equal(Y.ModernSize - 1, Y.Lines(Y.ModernSize).Count);
    }

    [Fact]
    public void ATurn_RollKeepRollAndScore_ThenTheNextPlayer()
    {
        var (rules, board) = NewGame();
        Assert.Equal(Player.X, Y.ToAct(board));
        Assert.Equal([Y.CupCell], rules.GetValidDestinations(board, -1, Player.X));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));

        Roll(rules, board, Player.X, 6, 6, 2, 3, 6);
        Assert.Equal([6, 6, 2, 3, 6], Y.Faces(board));
        Assert.Equal(1, Y.RollsUsed(board));
        // The open boxes are pencilled in with what they would score.
        int sixes = Y.CellOf(board.Size, Y.Box.Sixes, Player.X);
        Assert.Equal(PieceType.Miss, board.GetPiece(sixes));
        Assert.Equal(18, board.GetCount(sixes));

        // Keep the sixes by clicking them; the others roll again.
        foreach (var d in new[] { 0, 1, 4 }) rules.ExecuteMove(board, -1, d, Player.X);
        Assert.Equal(0b10011, Y.HeldMask(board));
        Roll(rules, board, Player.X, 1, 1, 6, 6, 1);
        Assert.Equal([6, 6, 6, 6, 6], Y.Faces(board));

        Fill(rules, board, Player.X, Y.Box.Yacht);
        Assert.Equal(50, Y.ScoreIn(board, Y.Box.Yacht, Player.X));
        Assert.Equal(50, Y.Total(board, Player.X));
        Assert.Equal(PieceType.None, board.GetPiece(sixes)); // the pencil is rubbed out
        Assert.Empty(Y.Faces(board));
        Assert.Equal(Player.O, Y.ToAct(board));
        Assert.Equal(0, Y.RollsUsed(board));
    }

    [Fact]
    public void AfterThreeRolls_OnlyScoringIsLeft()
    {
        var (rules, board) = NewGame();
        Roll(rules, board, Player.X, 1, 2, 3, 4, 6);
        Roll(rules, board, Player.X, 1, 2, 3, 4, 6);
        Roll(rules, board, Player.X, 1, 2, 3, 4, 6);
        var cells = rules.GetValidDestinations(board, -1, Player.X);
        Assert.DoesNotContain(Y.CupCell, cells);
        Assert.DoesNotContain(0, cells);
        Assert.Equal(12, cells.Count);
        Assert.Empty(rules.GetActions(board, Player.X));
        Assert.Throws<InvalidOperationException>(() => Roll(rules, board, Player.X, 1, 1, 1, 1, 1));
        // A box that doesn't fit scores nothing.
        Fill(rules, board, Player.X, Y.Box.Yacht);
        Assert.Equal(0, Y.ScoreIn(board, Y.Box.Yacht, Player.X));
    }

    [Fact]
    public void ModernCard_TopHalfBonus_AndYachtBonusWithJoker()
    {
        var (rules, board) = NewGame(variant: 1);
        void Turn(Player p, Y.Box box, params int[] dice) { Roll(rules, board, p, dice); Fill(rules, board, p, box); }

        Turn(Player.X, Y.Box.Yacht, 4, 4, 4, 4, 4);
        Turn(Player.O, Y.Box.Chance, 1, 2, 3, 4, 6);
        // A second Yacht: 100 bonus, and as a joker it fills the large straight at full value.
        Turn(Player.X, Y.Box.LargeStraight, 2, 2, 2, 2, 2);
        Assert.Equal(40, Y.ScoreIn(board, Y.Box.LargeStraight, Player.X));
        Assert.Equal(190, Y.Total(board, Player.X));
        Turn(Player.O, Y.Box.Ones, 1, 2, 3, 4, 6);

        // 63 in the top half earns 35.
        Turn(Player.X, Y.Box.Sixes, 6, 6, 6, 6, 1);
        Turn(Player.O, Y.Box.Twos, 1, 2, 3, 4, 6);
        Turn(Player.X, Y.Box.Fives, 5, 5, 5, 5, 1);
        Turn(Player.O, Y.Box.Threes, 1, 2, 3, 4, 6);
        Assert.Equal(0, board.GetCount(Y.CellOf(board.Size, Y.Box.UpperBonus, Player.X)));
        Turn(Player.X, Y.Box.Fours, 4, 4, 4, 1, 1);
        Assert.Equal(56, Y.UpperSum(board, Player.X));
        Turn(Player.O, Y.Box.Fours, 1, 2, 3, 4, 6);
        Turn(Player.X, Y.Box.Threes, 3, 3, 3, 1, 1);
        Assert.Equal(65, Y.UpperSum(board, Player.X));
        Assert.Equal(35, board.GetCount(Y.CellOf(board.Size, Y.Box.UpperBonus, Player.X)));
        Assert.Equal(190 + 65 + 35, Y.Total(board, Player.X));
    }

    [Fact]
    public void TheGame_EndsWhenEveryCardIsFull_HighestWins()
    {
        var (rules, board) = NewGame(players: 3);
        var boxes = Y.Scorable(board.Size);
        foreach (var box in boxes)
            foreach (var p in new[] { Player.X, Player.O, Player.P3 })
            {
                Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
                Assert.Equal(p, Y.ToAct(board));
                if (p == Player.O) Roll(rules, board, p, 6, 6, 6, 6, 6);
                else Roll(rules, board, p, 1, 1, 2, 3, 3);
                Fill(rules, board, p, box);
            }
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));
        Assert.Equal(Player.None, Y.ToAct(board));
        Assert.Contains("Scores:", rules.DescribeResult(board, p => p.ToString()));
    }

    [Fact]
    public void Notation_TellsRollsKeepsAndScores()
    {
        var (rules, board) = NewGame();
        var before = board.Clone();
        Roll(rules, board, Player.X, 3, 3, 5, 6, 1);
        Assert.Equal("Rolled 3 3 5 6 1", rules.Describe(before, board, Y.RollCode([3, 3, 5, 6, 1]), Y.CupCell, Player.X));
        before = board.Clone();
        rules.ExecuteMove(board, -1, 2, Player.X);
        Assert.Equal("Kept the 5", rules.Describe(before, board, -1, 2, Player.X));
        before = board.Clone();
        rules.ExecuteMove(board, Y.KeepFrom + 0b00011, Y.CupCell, Player.X);
        Assert.Equal("Kept 3 3", rules.Describe(before, board, Y.KeepFrom + 3, Y.CupCell, Player.X));
        before = board.Clone();
        Fill(rules, board, Player.X, Y.Box.Threes);
        Assert.Equal("Scored 6 in Threes", rules.Describe(before, board, -1, Y.CellOf(board.Size, Y.Box.Threes, Player.X), Player.X));
    }

    /// <summary>Plays a whole game of computers (seeded), returning each player's total.</summary>
    private static int[] PlayOut(int variant, int seed, params Difficulty[] levels)
    {
        var (rules, board) = NewGame(levels.Length, variant, seed);
        var players = PlayerTurns.InPlay(levels.Length);
        for (int moves = 0; rules.CheckResult(board) == GameResult.InProgress; moves++)
        {
            Assert.True(moves < 2000, "The game should end.");
            var p = Y.ToAct(board);
            int move = rules.ChooseAiMove(board, p, levels[(int)p - 1])!.Value;
            int from = move / 10000 - 1, to = move % 10000;
            Assert.Contains(to, rules.GetValidDestinations(board, from, p));
            rules.ExecuteMove(board, from, to, p);
        }
        return players.Select(p => Y.Total(board, p)).ToArray();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Computers_PlayWholeGames_AndHardScoresMore(int variant)
    {
        var totals = new Dictionary<Difficulty, List<int>> { [Difficulty.Easy] = [], [Difficulty.Medium] = [], [Difficulty.Hard] = [] };
        for (int seed = 0; seed < 40; seed++)
        {
            var scores = PlayOut(variant, seed, Difficulty.Easy, Difficulty.Medium, Difficulty.Hard);
            totals[Difficulty.Easy].Add(scores[0]);
            totals[Difficulty.Medium].Add(scores[1]);
            totals[Difficulty.Hard].Add(scores[2]);
        }
        double easy = totals[Difficulty.Easy].Average(), medium = totals[Difficulty.Medium].Average(), hard = totals[Difficulty.Hard].Average();
        Assert.True(easy < medium && medium < hard, $"Easy {easy:F1}, Medium {medium:F1}, Hard {hard:F1}");
    }
}
