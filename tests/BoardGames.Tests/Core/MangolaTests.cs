using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;

namespace BoardGames.Tests.Core;

/// <summary>Mangola, the rule set of Omweso from DR Congo and the Central African Republic.</summary>
public class MangolaTests
{
    private static readonly OmwesoRules.Game Mangola = OmwesoRules.Set.Mangola;

    private static Board Start()
    {
        var board = new Board(new BoardConfiguration(OmwesoRules.Size, OmwesoRules.Size) { Variant = Array.IndexOf(OmwesoRules.Games, Mangola) });
        new OmwesoRules().InitializeBoard(board);
        return board;
    }

    private static void Play(Board board, int p, int k) =>
        new OmwesoRules().ExecuteMove(board, OmwesoRules.CellOf(Mangola, p, k), OmwesoRules.CellOf(Mangola, p, (k + 1) % 16), p == 0 ? Player.X : Player.O);

    private static int Seeds(Board board, int p, int k) => board.GetCount(OmwesoRules.CellOf(Mangola, p, k));

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void TheFirstTurn_LeavesFoursAndEmptyPitsInTurn(int from)
    {
        var board = Start();
        Play(board, 0, from);
        for (int k = 0; k < 16; k++) Assert.Equal((k - from) % 2 == 0 ? 0 : 4, Seeds(board, 0, k));
        Assert.Equal(32, OmwesoRules.Seeds(board, 1));
        Assert.Equal(Player.O, OmwesoRules.ToMove(board));
    }

    [Fact]
    public void TheSecondTurn_StartsAtAnEndOfARow()
    {
        var board = Start();
        Play(board, 0, 0); // the odd pits hold four
        Play(board, 1, 1); // the even pits hold four
        Assert.Equal([7, 15], new OmwesoRules().GetAvailableMoves(board, Player.X).Select(c => OmwesoRules.PitOf(Mangola, c)!.Value.K).Order());
        Play(board, 0, 7);
        var ends = new OmwesoRules().GetAvailableMoves(board, Player.O).Select(c => OmwesoRules.PitOf(Mangola, c)!.Value.K).ToList();
        Assert.NotEmpty(ends);
        Assert.All(ends, k => Assert.True(k is 0 or 7 or 8 or 15));
    }

    [Fact]
    public void ALastSeedInAnEmptyPit_MovesOnePitOn()
    {
        var pits = new int[32];
        pits[1] = 2; pits[4] = 3;
        var turn = OmwesoRules.Turn(pits, 0, Mangola, 1, 1); // one in 2, the last in 3, which is empty, so on to 4
        Assert.Equal((1, 0, 4), (pits[2], pits[3], pits[4]));
        Assert.Equal((0, 1), (turn.Captured, turn.Laps));
    }

    [Fact]
    public void ACapture_LiftsTheCapturingPitToo_AndSowsOnFromTheNext()
    {
        var pits = new int[32];
        pits[1] = 2; pits[3] = 1;             // the last seed makes two in 3
        pits[16 + 4] = 1; pits[16 + 11] = 2;  // the two pits it faces
        var turn = OmwesoRules.Turn(pits, 0, Mangola, 1, 1);
        Assert.Equal(3, turn.Captured);       // 2 + 3 in hand: 4, 5, 6, 7 and 8, which is empty, so on to 9
        Assert.Equal((0, 1, 1, 1, 1, 0, 1), (pits[3], pits[4], pits[5], pits[6], pits[7], pits[8], pits[9]));
        Assert.Equal((0, 0), (pits[20], pits[27]));
    }

    [Fact]
    public void WithOneFacingPitEmpty_ItRelaysInstead()
    {
        var pits = new int[32];
        pits[1] = 2; pits[3] = 1; pits[16 + 4] = 1;
        var turn = OmwesoRules.Turn(pits, 0, Mangola, 1, 1);
        Assert.Equal((0, 2, 1), (turn.Captured, turn.Laps, pits[20]));
    }

    [Theory]
    [InlineData(Difficulty.Hard, Difficulty.Easy, 9)]
    [InlineData(Difficulty.Medium, Difficulty.Easy, 8)]
    public void StrongerLevels_BeatEasy_AndNoSeedIsEverLost(Difficulty strong, Difficulty weak, int atLeast)
    {
        double points = 0;
        for (int g = 0; g < 12; g++)
        {
            var rules = new OmwesoRules(new Random(g));
            var board = Start();
            var strongSide = g % 2 == 0 ? Player.X : Player.O;
            while (rules.CheckResult(board) == GameResult.InProgress)
            {
                var player = OmwesoRules.ToMove(board);
                int move = rules.ChooseAiMove(board, player, player == strongSide ? strong : weak)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, player);
                Assert.Equal(64, OmwesoRules.Seeds(board, 0) + OmwesoRules.Seeds(board, 1));
            }
            var result = rules.CheckResult(board);
            points += result == GameResult.Draw ? 0.5 : (result == GameResult.XWins) == (strongSide == Player.X) ? 1 : 0;
        }
        Assert.True(points >= atLeast, $"{strong} scored {points} of 12");
    }
}
