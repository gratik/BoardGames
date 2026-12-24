using System;
using System.Linq;
using H = BoardGames.App.Core.Services.HomeworldsRules;

namespace BoardGames.Tests.Core;

/// <summary>Homeworlds: setting up, the four powers, sacrifices, catastrophes, the end, and the computer.</summary>
public class HomeworldsTests
{
    private const int Small = 0, Medium = 1, Large = 2;

    /// <summary>South: large blue and small yellow stars, a large green ship. North: medium blue and large red, a large green ship.</summary>
    private static (H Rules, Board Board) NewGame()
    {
        var rules = new H(new Random(1));
        var board = new Board(new BoardConfiguration(H.Size, H.Size));
        rules.InitializeBoard(board);
        foreach (var (p, kinds) in new[] { (Player.X, new[] { H.Kind(H.Blue, Large), H.Kind(H.Yellow, Small), H.Kind(H.Green, Large) }), (Player.O, [H.Kind(H.Blue, Medium), H.Kind(H.Red, Large), H.Kind(H.Green, Large)]) })
            foreach (int k in kinds) rules.ExecuteMove(board, -1, H.BankCell(k), p);
        return (rules, board);
    }

    private static void Edit(Board board, Action<H.Galaxy> change)
    {
        var g = new H.Galaxy(board);
        change(g);
        g.Write(board);
    }

    private static int Pieces(Board board) => Enumerable.Range(0, 16 * H.Size)
        .Sum(c => c / H.Size == H.BankRow || c % H.Size >= 2 ? board.GetCount(c) : Math.Min(1, board.GetCount(c)));

    [Fact]
    public void SettingUp_TakesTwoStarsAndALargeShip()
    {
        var (rules, board) = NewGame();
        Assert.Equal(2, board.GetCount(H.BankCell(H.Kind(H.Blue, Large))));
        Assert.Equal(1, board.GetCount(H.ShipCell(0, 0, H.Kind(H.Green, Large))));
        Assert.Equal(36, Pieces(board));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        // South can move (yellow star), build (green ship) and trade (blue star), but not attack.
        Assert.Equal(["Move", "Build", "Trade", "Sacrifice a ship", "Pass"], rules.GetActions(board, Player.X).Select(a => a.Label));
    }

    [Fact]
    public void Building_GivesTheSmallestThereIs_AndEndsTheTurn()
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, H.ActFrom + H.Green, 0, Player.X);
        rules.ExecuteMove(board, -1, H.ShipCell(0, 0, H.Kind(H.Green, Large)), Player.X);
        Assert.Equal(1, board.GetCount(H.ShipCell(0, 0, H.Kind(H.Green, Small))));
        Assert.Empty(rules.GetAvailableMoves(board, Player.X));
        Assert.NotEmpty(rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void Moving_FindsStarsOfOtherSizes_AndEmptyOnesGoBack()
    {
        var (rules, board) = NewGame();
        Edit(board, g => { g.Ship(0, 0, H.Kind(H.Yellow, Small))++; g.Bank[H.Kind(H.Yellow, Small)]--; });
        rules.ExecuteMove(board, H.ActFrom + H.Yellow, 0, Player.X);
        int scout = H.ShipCell(0, 0, H.Kind(H.Yellow, Small));
        // The homeworld has a small and a large star, so only medium stars can be reached.
        Assert.All(rules.GetValidDestinations(board, scout, Player.X), c => Assert.Equal(Medium, c % H.Size % 3));
        rules.ExecuteMove(board, scout, H.BankCell(H.Kind(H.Red, Medium)), Player.X);
        Assert.Equal(H.Kind(H.Red, Medium) + 1, board.GetCount(H.StarCell(2)));
        rules.ExecuteMove(board, H.EndFrom, 0, Player.O);
        rules.ExecuteMove(board, H.ActFrom + H.Yellow, 0, Player.X);
        rules.ExecuteMove(board, H.ShipCell(2, 0, H.Kind(H.Yellow, Small)), H.StarCell(0), Player.X);
        Assert.Equal(0, board.GetCount(H.StarCell(2)));
        Assert.Equal(36, Pieces(board));
    }

    [Fact]
    public void Attacking_TakesShipsNoBiggerThanYourBiggest()
    {
        var (rules, board) = NewGame();
        Edit(board, g => { g.Ship(1, 0, H.Kind(H.Red, Medium))++; g.Ship(1, 1, H.Kind(H.Yellow, Small))++; g.Bank[H.Kind(H.Red, Medium)]--; g.Bank[H.Kind(H.Yellow, Small)]--; });
        rules.ExecuteMove(board, H.ActFrom + H.Red, 0, Player.X);
        Assert.Equal([H.ShipCell(1, 1, H.Kind(H.Yellow, Small))], rules.GetValidDestinations(board, -1, Player.X));
        rules.ExecuteMove(board, -1, H.ShipCell(1, 1, H.Kind(H.Yellow, Small)), Player.X);
        Assert.Equal(Player.X, board[H.ShipCell(1, 0, H.Kind(H.Yellow, Small))]);
    }

    [Fact]
    public void ASacrificedLargeShip_GivesThreeActions()
    {
        var (rules, board) = NewGame();
        Edit(board, g => { g.Ship(0, 0, H.Kind(H.Yellow, Medium))++; g.Bank[H.Kind(H.Yellow, Medium)]--; });
        rules.ExecuteMove(board, H.ActFrom + 4, 0, Player.X);
        rules.ExecuteMove(board, -1, H.ShipCell(0, 0, H.Kind(H.Green, Large)), Player.X);
        int yellow = H.ShipCell(0, 0, H.Kind(H.Yellow, Medium));
        rules.ExecuteMove(board, -1, yellow, Player.X); // no green left there, but the sacrifice carries it
        rules.ExecuteMove(board, -1, yellow, Player.X);
        Assert.Equal(2, board.GetCount(H.ShipCell(0, 0, H.Kind(H.Yellow, Small))));
        Assert.NotEmpty(rules.GetValidDestinations(board, -1, Player.X)); // one action still to go; four yellows with the star: a catastrophe is on offer too
        Assert.Contains(rules.GetActions(board, Player.X), a => a.From >= H.BoomFrom);
    }

    [Fact]
    public void ACatastrophe_ClearsAColour_AndAnEmptyHomeworldLoses()
    {
        var (rules, board) = NewGame();
        Edit(board, g => { g.Ship(1, 1, H.Kind(H.Green, Small)) += 2; g.Ship(1, 0, H.Kind(H.Green, Medium))++; g.Bank[H.Kind(H.Green, Small)] -= 2; g.Bank[H.Kind(H.Green, Medium)]--; });
        rules.ExecuteMove(board, H.BoomFrom + 1 * 4 + H.Green, 0, Player.X);
        Assert.Equal(0, board.GetCount(H.ShipCell(1, 1, H.Kind(H.Green, Large))));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board)); // the turn isn't over
        rules.ExecuteMove(board, H.EndFrom, 0, Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Equal(36, Pieces(board));
    }

    [Theory, InlineData(Difficulty.Medium), InlineData(Difficulty.Hard)]
    public void TheComputer_BlowsUpAnOpenHomeworld(Difficulty level)
    {
        var (rules, board) = NewGame();
        Edit(board, g => { g.Ship(1, 1, H.Kind(H.Green, Small)) += 2; g.Ship(1, 0, H.Kind(H.Green, Medium))++; g.Bank[H.Kind(H.Green, Small)] -= 2; g.Bank[H.Kind(H.Green, Medium)]--; });
        for (int k = 0; k < 8 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            int move = rules.ChooseAiMove(board, Player.X, level)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.X);
        }
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Theory, InlineData(H.Blue), InlineData(H.Yellow), InlineData(H.Red)]
    public void TheComputerSettles_EvenWhenAColourHasRunOut(int colour)
    {
        // South takes all it can of the large pieces of one colour, so North may want one that is gone.
        for (int seed = 0; seed < 40; seed++)
        {
            var rules = new H(new Random(seed));
            var board = new Board(new BoardConfiguration(H.Size, H.Size));
            rules.InitializeBoard(board);
            for (int k = 0; k < 3; k++) rules.ExecuteMove(board, -1, H.BankCell(H.Kind(colour, Large)), Player.X);
            for (int k = 0; k < 3; k++)
            {
                int move = rules.ChooseAiMove(board, Player.O, Difficulty.Easy)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.O);
            }
            Assert.Equal(36, Pieces(board));
        }
    }
}
