using BoardGames.App.Components.Game.Rendering;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Interfaces;
using Moq;
using M = BoardGames.App.Core.Services.MuddleRules;
using T = BoardGames.App.Core.Services.TableGame;

namespace BoardGames.Tests.Core;

/// <summary>Muddle: placing, sliding, runs that read the same both ways, two rounds, a secret bag and a computer that can't see it.</summary>
public class MuddleTests
{
    private const int Turn = M.Size * M.Size - 1;

    private static (M Rules, Board Board) Dealt(int variant = 0, int seed = 7)
    {
        var rules = new M(new Random(seed));
        var board = new Board(new BoardConfiguration(M.Size, M.Size) { Variant = variant });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, T.DealFrom + seed, Turn, Player.X);
        return (rules, board);
    }

    private static void Put(Board board, int row, int col, int colour)
    {
        board.MakeMove(M.CellAt(row, col), Player.X, PieceType.Pawn);
        board.SetCount(M.CellAt(row, col), colour);
    }

    private static int[] Bag(Board board) => [.. Enumerable.Range(M.BagCells, M.BagSize).Select(board.GetCount)];

    /// <summary>Plays on until <paramref name="stop"/>; each side by its own difficulty.</summary>
    private static void PlayOn(M rules, Board board, Func<Player, Difficulty> level, Func<bool> stop)
    {
        for (int k = 0; k < 400 && !stop(); k++)
        {
            var p = T.ToAct(board);
            int move = rules.ChooseAiMove(board, p, level(p))!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
        }
    }

    [Theory, InlineData(0, 7), InlineData(1, 5)]
    public void TheBagHoldsAsManyOfEachColourAsTheBoardIsWide(int variant, int n)
    {
        var (rules, board) = Dealt(variant);
        var bag = Bag(board).Where(c => c > 0).ToList();
        Assert.Equal(n * n, bag.Count);
        Assert.All(Enumerable.Range(1, n), colour => Assert.Equal(n, bag.Count(c => c == colour)));
        Assert.Equal(bag[0], board.GetCount(M.HandCell));
        Assert.Equal(n - 1, board.GetCount(M.LeftCells + bag[0] - 1));
        Assert.Equal(n * n, rules.GetValidDestinations(board, -1, Player.X).Count);
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void TheMuddlerPlacesTheCounterInHand_ThenTheTidierMayPass()
    {
        var (rules, board) = Dealt();
        int hand = board.GetCount(M.HandCell), second = Bag(board)[1], to = M.CellAt(3, 3);
        rules.ExecuteMove(board, -1, to, Player.X);
        Assert.Equal((Player.X, hand, 0), (board[to], board.GetCount(to), board.GetCount(M.HandCell)));
        Assert.Equal(Player.O, T.ToAct(board));
        Assert.Equal("Pass", Assert.Single(rules.GetActions(board, Player.O)).Label);
        rules.ExecuteMove(board, M.PassFrom, Turn, Player.O);
        Assert.Equal(Player.X, T.ToAct(board));
        Assert.Equal(second, board.GetCount(M.HandCell));
        Assert.False(rules.IsLegalAction(board, -1, to, Player.X));
    }

    [Fact]
    public void ACounterSlidesStraightAsFarAsTheWayIsClear()
    {
        var (rules, board) = Dealt(1);
        rules.ExecuteMove(board, -1, M.CellAt(2, 1), Player.X);
        Put(board, 2, 4, 3);
        Put(board, 0, 1, 3);
        Assert.Equal(new[] { M.CellAt(1, 1), M.CellAt(2, 0), M.CellAt(2, 2), M.CellAt(2, 3), M.CellAt(3, 1), M.CellAt(4, 1) },
            rules.GetValidDestinations(board, M.CellAt(2, 1), Player.O).Order());
        int colour = board.GetCount(M.CellAt(2, 1));
        rules.ExecuteMove(board, M.CellAt(2, 1), M.CellAt(4, 1), Player.O);
        Assert.Equal((Player.None, 0), (board[M.CellAt(2, 1)], board.GetCount(M.CellAt(2, 1))));
        Assert.Equal((Player.X, colour), (board[M.CellAt(4, 1)], board.GetCount(M.CellAt(4, 1))));
    }

    // Worked out by hand: seven alike hold six pairs, five threes, four fours, three fives, two sixes and a seven, 77 in all.
    [Theory]
    [InlineData(7, 1, 1, 1)]
    [InlineData(8, 1, 4, 5, 4, 1)]
    [InlineData(6, 6, 2, 2, 6)]
    [InlineData(77, 1, 1, 1, 1, 1, 1, 1)]
    [InlineData(0, 1, 2, 3, 4, 5, 6, 7)]
    [InlineData(0, 1, 0, 1)]
    [InlineData(4, 1, 1, 0, 2, 2)]
    public void ARunScoresItsLengthIfItReadsTheSameBothWays(int score, params int[] line)
    {
        Assert.Equal(score, M.ScoreLine(line));
        var (_, across) = Dealt();
        var (_, down) = Dealt();
        for (int k = 0; k < line.Length; k++)
            if (line[k] > 0) { Put(across, 2, k, line[k]); Put(down, k, 5, line[k]); }
        Assert.Equal(score, M.WorthOf(across));
        Assert.Equal(score, M.WorthOf(down));
    }

    [Theory, InlineData(0), InlineData(1)]
    public void ARoundEndsWithTheLastCounter_ThenTheRolesSwap(int variant)
    {
        var (rules, board) = Dealt(variant);
        int n = M.Across(board);
        PlayOn(rules, board, _ => Difficulty.Easy, () => board.GetCount(M.WaitCell) == 1);
        Assert.Equal(n * n, Enumerable.Range(0, n * n).Count(i => board[M.CellAt(i / n, i % n)] != Player.None));
        Assert.Equal((0, M.WorthOf(board)), (rules.ScoreOf(board, Player.X), rules.ScoreOf(board, Player.O)));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        var next = Assert.Single(rules.GetActions(board, Player.O));
        Assert.Equal("Start round two", next.Label);
        rules.ExecuteMove(board, M.SecondFrom + 41, Turn, Player.O);
        Assert.Equal((2, 0, Player.O), (board.GetCount(M.RoundCell), M.WorthOf(board), T.ToAct(board)));
        Assert.Equal(n * n, Bag(board).Count(c => c > 0));
        rules.ExecuteMove(board, -1, M.CellAt(0, 0), Player.O);
        Assert.Equal(Player.X, T.ToAct(board));
        PlayOn(rules, board, _ => Difficulty.Easy, () => rules.CheckResult(board) != GameResult.InProgress);
        Assert.Equal(M.WorthOf(board), rules.ScoreOf(board, Player.X));
    }

    [Theory]
    [InlineData(20, 31, GameResult.OWins)]
    [InlineData(31, 20, GameResult.XWins)]
    [InlineData(25, 25, GameResult.Draw)]
    public void TheBetterTidierWins(int x, int o, GameResult result)
    {
        var (rules, board) = Dealt();
        board.SetCount(M.XScoreCell, x);
        board.SetCount(M.OScoreCell, o);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        board.SetCount(Turn, (int)T.Stage.Over);
        Assert.Equal(result, rules.CheckResult(board));
    }

    [Fact]
    public void TheSameSeedFillsTheSameBag()
    {
        Assert.Equal(Bag(Dealt(0, 5).Board), Bag(Dealt(0, 5).Board));
        Assert.NotEqual(Bag(Dealt(0, 5).Board), Bag(Dealt(0, 6).Board));
    }

    [Theory, InlineData(1), InlineData(2)]
    public void TheBagNeverReachesTheBrowser(int round)
    {
        var (rules, board) = Dealt();
        if (round == 2)
        {
            PlayOn(rules, board, _ => Difficulty.Easy, () => board.GetCount(M.WaitCell) == 1);
            rules.ExecuteMove(board, M.SecondFrom + 3, Turn, Player.O);
        }
        var engine = new Mock<IGameEngine>();
        engine.SetupGet(e => e.Rules).Returns(rules);
        engine.SetupGet(e => e.Board).Returns(board);
        engine.SetupGet(e => e.GameType).Returns(GameType.Muddle);
        engine.SetupGet(e => e.Mode).Returns(GameMode.PvP);
        engine.SetupGet(e => e.Result).Returns(GameResult.InProgress);
        engine.SetupGet(e => e.CurrentPlayer).Returns(T.ToAct(board));
        var state = BoardSceneState.Build(engine.Object, new(), [], null);
        Assert.Contains(Bag(board), c => c > 0);
        Assert.All(Enumerable.Range(M.BagCells, M.BagSize), i => Assert.Equal(0, state.Counts[i]));
        Assert.Equal(board.GetCount(M.HandCell), state.Counts[M.HandCell]);
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputerCannotSeeIntoTheBag(Difficulty difficulty)
    {
        for (int moves = 6; moves <= 7; moves++) // the Muddler's turn, then the Tidier's
        {
            var (rules, board) = Dealt(1);
            int k = 0;
            PlayOn(rules, board, _ => Difficulty.Easy, () => k++ == moves);
            var other = board.Clone();
            var rest = Bag(board).Skip(board.GetCount(M.DrawnCell)).Where(c => c > 0).Reverse().ToArray();
            for (int i = 0; i < rest.Length; i++) other.SetCount(M.BagCells + board.GetCount(M.DrawnCell) + i, rest[i]);
            Assert.NotEqual(Bag(board), Bag(other));
            Assert.Equal(new M(new Random(3)).ChooseAiMove(board, T.ToAct(board), difficulty), new M(new Random(3)).ChooseAiMove(other, T.ToAct(other), difficulty));
        }
    }

    [Theory]
    [InlineData(Difficulty.Medium, Difficulty.Easy)]
    [InlineData(Difficulty.Hard, Difficulty.Medium)]
    public void AStrongerComputerTidiesAndMuddlesBetter(Difficulty strong, Difficulty weak)
    {
        int ahead = 0;
        for (int seed = 0; seed < 12; seed++)
        {
            var (rules, board) = Dealt(1, seed);
            PlayOn(rules, board, p => p == Player.X == (seed % 2 == 0) ? strong : weak, () => rules.CheckResult(board) != GameResult.InProgress);
            int lead = rules.ScoreOf(board, Player.X) - rules.ScoreOf(board, Player.O);
            ahead += seed % 2 == 0 ? lead : -lead;
        }
        Assert.True(ahead > 0, $"{strong} was {-ahead} behind {weak} over 12 games");
    }

    [Fact]
    public void HardThinksFast_OnTheFullBoard()
    {
        var (rules, board) = Dealt();
        int k = 0;
        PlayOn(rules, board, _ => Difficulty.Medium, () => k++ == 24); // half full, with the most to think about
        Timing.Within(TimeSpan.FromMilliseconds(6000), () =>
        {
            var retryBoard = board.Clone();
            int retryK = k;
            PlayOn(rules, retryBoard, _ => Difficulty.Hard, () => retryK++ == 27);
        });
    }

    [Fact]
    public void EveryColourHasItsOwnWordAndMark()
    {
        var rules = new M();
        var faces = Enumerable.Range(1, 7).Select(c => rules.Face(0, M.Size, Player.X, PieceType.Pawn, c, true).Text);
        var labels = Enumerable.Range(1, 7).Select(c => rules.Label(0, M.Size, Player.X, PieceType.Pawn, c, true));
        Assert.Equal(7, faces.Distinct().Count());
        Assert.Equal(7, labels.Distinct().Count());
    }
}
