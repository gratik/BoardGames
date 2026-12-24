using System;
using System.Linq;
using A = BoardGames.App.Core.Services.ArimaaRules;

namespace BoardGames.Tests.Core;

/// <summary>Arimaa: setting up, steps, freezing, pushing and pulling, traps, the ends of the game, and the computer.</summary>
public class ArimaaTests
{
    private static int S(string name) => A.Cell(8 - (name[1] - '0'), name[0] - 'a');

    private static (A Rules, Board Board) NewGame()
    {
        var rules = new A(new Random(1));
        var board = new Board(new BoardConfiguration(A.Size, A.Size));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>Blue to play with these animals: "Ed4 re5", capitals Blue's, by first letter (m = camel).</summary>
    private static (A Rules, Board Board) With(string animals)
    {
        var (rules, board) = NewGame();
        for (int c = 0; c < 72; c++) if (A.IsSquare(c)) A.Put(board, c, Player.None, 0);
        foreach (var a in animals.Split(' ')) A.Put(board, S(a[1..]), char.IsUpper(a[0]) ? Player.X : Player.O, " rcdhme".IndexOf(char.ToLower(a[0])));
        board.SetCount(A.PhaseCell, 2);
        return (rules, board);
    }

    private static string[] To(A rules, Board board, string from, Player p = Player.X) =>
        [.. rules.GetValidDestinations(board, S(from), p).Select(A.SquareName).Order()];

    private static void Step(A rules, Board board, string from, string to, Player p = Player.X) => rules.ExecuteMove(board, S(from), S(to), p);

    [Fact]
    public void BothSidesSetUp_BySwapping_ThenBlueStarts()
    {
        var (rules, board) = NewGame();
        int elephant = Enumerable.Range(0, 72).Single(c => board[c] == Player.X && board.GetCount(c) == A.Elephant);
        rules.ExecuteMove(board, elephant, S("a1"), Player.X);
        Assert.Equal(A.Elephant, board.GetCount(S("a1")));
        Assert.Equal(A.Rabbit, board.GetCount(elephant));
        rules.ExecuteMove(board, A.ReadyFrom, 0, Player.X);
        Assert.Equal(Player.O, A.ToAct(board));
        rules.ExecuteMove(board, A.ReadyFrom, 2, Player.O);
        Assert.True(A.Playing(board));
        Assert.Equal(Player.X, A.ToAct(board));
        for (int p = 1; p <= 2; p++)
            Assert.Equal([8, 2, 2, 2, 1, 1], Enumerable.Range(1, 6).Select(k => Enumerable.Range(0, 72).Count(c => board[c] == (Player)p && board.GetCount(c) == k)));
    }

    [Fact]
    public void FourStepsATurn_AndRabbitsNeverStepBack()
    {
        var (rules, board) = With("Rd4 Ea1 rh8");
        Assert.Equal(["c4", "d5", "e4"], To(rules, board, "d4"));
        Step(rules, board, "a1", "a2"); Step(rules, board, "a2", "a3"); Step(rules, board, "a3", "a4");
        Assert.Equal(Player.X, A.ToAct(board));
        Step(rules, board, "a4", "a5");
        Assert.Equal(Player.O, A.ToAct(board));
    }

    [Fact]
    public void ATurnMustChangeSomething()
    {
        var (rules, board) = With("Rd4 Ea1 rh8");
        Step(rules, board, "d4", "d5");
        rules.ExecuteMove(board, A.EndFrom, 0, Player.X);
        Step(rules, board, "h8", "h7", Player.O);
        rules.ExecuteMove(board, A.EndFrom, 0, Player.O);
        Assert.Empty(rules.GetActions(board, Player.X));
        Step(rules, board, "a1", "a2");
        Assert.Single(rules.GetActions(board, Player.X));
        Step(rules, board, "a2", "a1");
        Assert.Empty(rules.GetActions(board, Player.X)); // back where it began
        Step(rules, board, "a1", "b1");
        Assert.DoesNotContain("a1", To(rules, board, "b1")); // and the last step may not undo it either
    }

    [Fact]
    public void AStrongerEnemyFreezes_UnlessAFriendIsNear()
    {
        var (rules, board) = With("Cd4 Ra1 hd5 rh8");
        Assert.True(A.IsFrozen(board, S("d4")));
        Assert.Empty(To(rules, board, "d4"));
        A.Put(board, S("e4"), Player.X, A.Rabbit);
        Assert.False(A.IsFrozen(board, S("d4")));
    }

    [Fact]
    public void Pushing_TakesTwoSteps_AndTheSecondIsForced()
    {
        var (rules, board) = With("Ed4 Ra1 dd5 rh8");
        Assert.Equal(["c5", "d6", "e5"], To(rules, board, "d5"));
        Step(rules, board, "d5", "d6");
        Assert.Equal([S("d4")], rules.GetAvailableMoves(board, Player.X));
        Assert.Equal(["d5"], To(rules, board, "d4"));
        Step(rules, board, "d4", "d5");
        Assert.Equal(2, A.StepsTaken(board));
        Assert.DoesNotContain("d4", To(rules, board, "d6")); // no pull with the step that finished the push
        Step(rules, board, "a1", "a2");
        Assert.Empty(To(rules, board, "d6")); // one step left isn't enough to push
    }

    [Fact]
    public void Pulling_DragsAWeakerAnimal_AndATrapTakesOneWithNoFriend()
    {
        var (rules, board) = With("Ed3 Ra1 dd4 rh8");
        Step(rules, board, "d3", "c3"); // the elephant steps into a pit alone
        Assert.Equal(Player.None, board[S("c3")]);
        Step(rules, board, "d4", "d3"); // the pull still happens
        Assert.Equal(A.Dog, board.GetCount(S("d3")));

        (rules, board) = With("Ec4 Ra1 dd3 rh8 Rb3");
        A.Put(board, S("d3"), Player.None, 0);
        A.Put(board, S("d4"), Player.O, A.Dog);
        Step(rules, board, "b3", "c3");
        Assert.Equal(Player.X, board[S("c3")]); // held by the elephant beside it
        Step(rules, board, "c4", "c5");
        Assert.Equal(Player.None, board[S("c3")]); // and lost when it leaves
    }

    [Fact]
    public void ARabbitHome_NoRabbits_OrNoSteps_EndsTheGame()
    {
        var (rules, board) = With("Rd7 rh7");
        Step(rules, board, "d7", "d8");
        Assert.Equal(GameResult.XWins, rules.CheckResult(board, Player.O));
        Assert.Equal([S("d8")], rules.GetWinningLine(board)!);

        (rules, board) = With("Ed5 Ra1 rd6 ch8");
        Step(rules, board, "d6", "c6"); // pushed into a pit
        Step(rules, board, "d5", "d6");
        rules.ExecuteMove(board, A.EndFrom, 0, Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board, Player.O));

        (rules, board) = With("Ea6 Rh1 ra8 Cb8 Dc7");
        Step(rules, board, "a6", "a7");
        rules.ExecuteMove(board, A.EndFrom, 0, Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board, Player.O)); // frozen fast
    }

    [Theory, InlineData(Difficulty.Medium), InlineData(Difficulty.Hard)]
    public void TheComputer_RunsARabbitHome_AndStopsTheOther(Difficulty level)
    {
        var (rules, board) = With("Rd5 Ea1 rh8 ea8");
        while (A.ToAct(board) == Player.X)
        {
            int move = rules.ChooseAiMove(board, Player.X, level)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.X);
        }
        Assert.Equal(GameResult.XWins, rules.CheckResult(board, Player.O));

        // Red's rabbit is three steps from home with a clear road; Blue's elephant can stand in the way.
        (rules, board) = With("Ra2 Ef3 Cg1 rd4 ch8");
        while (A.ToAct(board) == Player.X)
        {
            int move = rules.ChooseAiMove(board, Player.X, level)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.X);
        }
        while (A.ToAct(board) == Player.O && rules.CheckResult(board) == GameResult.InProgress)
        {
            int move = rules.ChooseAiMove(board, Player.O, Difficulty.Hard)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.O);
        }
        Assert.NotEqual(GameResult.OWins, rules.CheckResult(board));
    }
}
