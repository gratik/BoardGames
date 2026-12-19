using System;
using System.Linq;
using M = BoardGames.App.Core.Services.MorabarabaRules;

namespace BoardGames.Tests.Core;

/// <summary>Morabaraba and Chamgonu: twelve each, diagonal mills, the remade-mill rule, the marked points, and the computer.</summary>
public class MorabarabaTests
{
    private static Board NewBoard() => new(new BoardConfiguration(NineMensMorrisRules.BoardDimension, NineMensMorrisRules.BoardDimension));

    private static void Play(NineMensMorrisRules rules, Board board, params (Player P, int From, int To)[] moves)
    {
        foreach (var (p, from, to) in moves) rules.ExecuteMove(board, from, to, p);
    }

    [Fact]
    public void TheDiagonals_AreMills_AndLines()
    {
        Assert.Equal(20, M.AllMills.Length);
        var rules = new M(new Random(1));
        var board = NewBoard();
        Play(rules, board, (Player.X, -1, 0), (Player.O, -1, 3), (Player.X, -1, 8), (Player.O, -1, 6), (Player.X, -1, 16));
        // Corner to corner on the diagonal: a mill, so X must shoot.
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X));
        Assert.Contains(3, rules.GetValidDestinations(board, -1, Player.X));
        Assert.Contains("Shoot", rules.DescribePhase(board, Player.X));
    }

    [Fact]
    public void TwelveCowsEach_AreInHand()
    {
        var rules = new M(new Random(1));
        Assert.Equal(12, rules.Men);
        var board = NewBoard();
        Assert.Contains("12 left", rules.DescribePhase(board, Player.X));
    }

    [Fact]
    public void AMillBrokenAndRemadeAtOnce_DoesNotShoot()
    {
        var rules = new M(new Random(1));
        var board = NewBoard();
        // Skip placing: both sides have placed all twelve, X has a mill on the top row and a free cow.
        board.SetCount(NineMensMorrisRules.XPlacedCell, 12); board.SetCount(NineMensMorrisRules.OPlacedCell, 12);
        foreach (int p in new[] { 0, 3, 6, 17 }) board.MakeMove(p, Player.X, PieceType.Pawn);
        foreach (int p in new[] { 42, 45, 48, 40 }) board.MakeMove(p, Player.O, PieceType.Pawn);
        // X slides the middle cow down (breaking the mill), O moves, X slides it back: no shot.
        Play(rules, board, (Player.X, 3, 10), (Player.O, 40, 32), (Player.X, 10, 3));
        Assert.NotEqual(Player.X, board[NineMensMorrisRules.RemoveMarkerCell]);
    }

    [Fact]
    public void Chamgonu_MarksThePointOfATakenPiece_WhilePlacing()
    {
        var rules = new ChamgonuRules(new Random(1));
        var board = NewBoard();
        Play(rules, board, (Player.X, -1, 0), (Player.O, -1, 21), (Player.X, -1, 3), (Player.O, -1, 22), (Player.X, -1, 6));
        Play(rules, board, (Player.X, -1, 21)); // takes O's piece on 21
        Assert.True(ChamgonuRules.IsMarked(board, 21));
        Assert.DoesNotContain(21, rules.GetValidDestinations(board, -1, Player.O));
        Assert.Contains(23, rules.GetValidDestinations(board, -1, Player.O));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HardBeatsEasy(bool korean)
    {
        int hardWins = 0;
        for (int seed = 0; seed < 4; seed++)
        {
            NineMensMorrisRules rules = korean ? new ChamgonuRules(new Random(seed)) : new M(new Random(seed));
            var board = NewBoard();
            var hard = seed % 2 == 0 ? Player.X : Player.O;
            var toMove = Player.X;
            for (int ply = 0; ply < 300 && rules.CheckResult(board, toMove) == GameResult.InProgress; ply++)
            {
                var move = rules.ChooseAiMove(board, toMove, toMove == hard ? Difficulty.Hard : Difficulty.Easy);
                if (move is null) break;
                rules.ExecuteMove(board, move.Value / 10000 - 1, move.Value % 10000, toMove);
                if (board[NineMensMorrisRules.RemoveMarkerCell] != toMove) toMove = toMove == Player.X ? Player.O : Player.X;
            }
            if (rules.CheckResult(board, toMove) == hard.WinFor()) hardWins++;
        }
        Assert.True(hardWins >= 3, $"Hard won {hardWins} of 4");
    }
}
