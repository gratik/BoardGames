using System;
using System.Linq;
using static BoardGames.App.Core.Services.GinRummyRules;

namespace BoardGames.Tests.Core;

/// <summary>Gin Rummy: melds and deadwood, the upcard, drawing and discarding, knocking, gin, undercuts, lay-offs, a void hand, secrecy and the computer.</summary>
public class GinRummyTests
{
    private readonly GinRummyRules _rules = new(new Random(1));

    /// <summary>One hand (variant 1); most tests look at a single hand.</summary>
    private static Board NewBoard() => new(new BoardConfiguration(Size, Size) { Variant = 1 });

    /// <summary>A game to 100 (variant 0, the default).</summary>
    private static Board NewMatch() => new(new BoardConfiguration(Size, Size));

    private static int C(string name)
    {
        string rank = name[..^1], suit = name[^1..];
        int r = rank switch { "A" => 1, "J" => 11, "Q" => 12, "K" => 13, _ => int.Parse(rank) };
        return Card.Of(Array.IndexOf(Card.Suits, suit), r);
    }

    private static int[] Cs(string names) => names.Split(' ').Select(C).ToArray();

    private static Board Arranged(string x, string o, string top, string stock, int turn = 0, Phase phase = Phase.Draw, bool match = false)
    {
        var board = match ? NewMatch() : NewBoard();
        new GinRummyRules().InitializeBoard(board);
        Arrange(board, Cs(x), Cs(o), C(top), stock.Length == 0 ? [] : Cs(stock), turn, phase);
        return board;
    }

    private static int CellOf(Board board, int seat, string card) =>
        Enumerable.Range(0, HandSlots).Select(j => HandCell(seat, j)).First(c => board.GetCount(c) == C(card) + 1);

    [Fact]
    public void Deadwood_CountsTheCardsOutsideTheBestMelds()
    {
        Assert.Equal(0, Deadwood(Cs("7♠ 7♥ 7♣ 4♦ 5♦ 6♦ 7♦ J♠ Q♠ K♠")));
        // The 7♦ joins the run (4-5-6-7♦) beside the set of three 7s, leaving only the K♣.
        Assert.Equal(10, Deadwood(Cs("7♠ 7♥ 7♣ 4♦ 5♦ 6♦ 7♦ K♣")));
        Assert.Equal(1 + 10 + 10, Deadwood(Cs("A♠ Q♠ K♠ 2♥ 3♥ 4♥"))); // Q-K-A doesn't wrap
        Assert.Equal(11, Deadwood(Cs("A♣ K♦")));
    }

    [Fact]
    public void TheDeal_GivesTenEach_AndOffersTheUpcardToO()
    {
        var board = NewBoard();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 42, StockCell, Player.X);
        Assert.Equal(10, Hand(board, 0).Count);
        Assert.Equal(10, Hand(board, 1).Count);
        Assert.Equal(31, StockLeft(board));
        Assert.Equal(Player.O, ToMove(board));
        Assert.Equal(Phase.Upcard, PhaseOf(board));
        Assert.Empty(_rules.GetValidDestinations(board, StockCell, Player.O)); // the upcard or a pass, not the stock
        _rules.ExecuteMove(board, PassFrom, PassCell, Player.O);
        Assert.Equal(Player.X, ToMove(board));
        _rules.ExecuteMove(board, PassFrom, PassCell, Player.X);
        Assert.Equal(Player.O, ToMove(board));
        Assert.Equal(Phase.StockOnly, PhaseOf(board));
        Assert.Empty(_rules.GetValidDestinations(board, DiscardCell, Player.O));
    }

    [Fact]
    public void ACardTakenFromThePile_CantBeThrownStraightBack()
    {
        var board = Arranged("7♠ 7♥ 2♣ 4♦ 5♦ 9♦ J♠ Q♠ K♣ A♥", "2♠ 3♠ 4♠ 5♠ 6♠ 8♥ 9♥ 10♥ J♥ Q♥", "7♣", "3♣ 4♣ 5♣ 6♣");
        _rules.ExecuteMove(board, DiscardCell, HandCell(0, 10), Player.X);
        Assert.Equal(Phase.Discard, PhaseOf(board));
        Assert.Empty(_rules.GetValidDestinations(board, CellOf(board, 0, "7♣"), Player.X));
        Assert.Contains(DiscardCell, _rules.GetValidDestinations(board, CellOf(board, 0, "K♣"), Player.X));
        _rules.ExecuteMove(board, CellOf(board, 0, "K♣"), DiscardCell, Player.X);
        Assert.Equal(Player.O, ToMove(board));
        Assert.Equal(C("K♣"), TopCard(board));
    }

    [Fact]
    public void Knocking_NeedsTenOrLessDeadwood_AndTheLowerDeadwoodWins()
    {
        // X: a set of 7s and the run 4-5-6♦, with 2♣ A♥ 3♥ 4♠ K♣ over.
        var board = Arranged("7♠ 7♥ 7♣ 4♦ 5♦ 6♦ 2♣ A♥ 3♥ 4♠ K♣", "2♠ 3♠ 5♠ 8♥ 9♥ 10♥ J♣ Q♣ K♥ 9♣", "K♦", "3♣ 4♣ 5♣ 6♣ 10♠", phase: Phase.Discard);
        Assert.DoesNotContain(KnockCell, _rules.GetValidDestinations(board, CellOf(board, 0, "4♠"), Player.X)); // leaves 16
        Assert.Contains(KnockCell, _rules.GetValidDestinations(board, CellOf(board, 0, "K♣"), Player.X)); // leaves 2+1+3+4 = 10
        _rules.ExecuteMove(board, CellOf(board, 0, "K♣"), KnockCell, Player.X);
        // O melds 8-9-10♥ and lays nothing off: 2♠ 3♠ 5♠ J♣ Q♣ K♥ 9♣ = 49.
        Assert.Equal(Outcome.Knock, OutcomeOf(board));
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board));
        Assert.Equal(49 - 10, board.GetCount(PointsCell));
        Assert.Equal("Ann knocks with 10 against 49: 39 points.", _rules.DescribeResult(board, p => p == Player.X ? "Ann" : "Bob"));
    }

    [Fact]
    public void AnUndercut_GoesToTheDefender_AndGinScoresItsBonus()
    {
        var under = Arranged("7♠ 7♥ 7♣ 4♦ 5♦ 6♦ 2♣ A♥ 3♥ 4♠ K♠", "2♠ 2♥ 2♦ 8♥ 9♥ 10♥ J♣ Q♣ K♣ A♣", "K♥", "3♣ 4♣ 5♣ 6♣ 10♠", phase: Phase.Discard);
        _rules.ExecuteMove(under, CellOf(under, 0, "K♠"), KnockCell, Player.X);
        // O: the 2s, 8-9-10♥ and J-Q-K♣, with only the A♣ over: 1 against X's 10.
        Assert.Equal(Outcome.Undercut, OutcomeOf(under));
        Assert.Equal(GameResult.OWins, _rules.CheckResult(under));
        Assert.Equal(10 - 1 + UndercutBonus, under.GetCount(PointsCell));

        var gin = Arranged("7♠ 7♥ 7♣ 4♦ 5♦ 6♦ A♠ 2♠ 3♠ 4♠ K♠", "2♣ 2♥ 2♦ 8♥ 9♥ 10♥ J♣ Q♣ K♣ A♣", "K♥", "3♣ 4♣ 5♣ 6♣ 10♠", phase: Phase.Discard);
        _rules.ExecuteMove(gin, CellOf(gin, 0, "K♠"), KnockCell, Player.X);
        Assert.Equal(Outcome.Gin, OutcomeOf(gin));
        Assert.Equal(GameResult.XWins, _rules.CheckResult(gin));
        Assert.Equal(GinBonus + 1, gin.GetCount(PointsCell)); // O's A♣
    }

    [Fact]
    public void TheDefender_LaysOffOnTheKnockersMelds()
    {
        var left = LayOff([[C("4♦"), C("5♦"), C("6♦")], [C("7♠"), C("7♥"), C("7♣")]], [C("7♦"), C("8♦"), C("3♦"), C("K♠")]);
        Assert.Equal([C("K♠")], left); // 7♦ then 8♦ extend the run (or the 7♦ the set), 3♦ the low end
    }

    [Fact]
    public void WithTwoCardsLeftInTheStock_ADiscardWithoutKnocking_VoidsTheHand()
    {
        var board = Arranged("7♠ 7♥ 2♣ 4♦ 5♦ 9♦ J♠ Q♠ K♣ A♥", "2♠ 3♠ 4♠ 5♠ 6♠ 8♥ 9♥ 10♥ J♥ Q♥", "7♣", "3♣ 4♣ 5♣");
        _rules.ExecuteMove(board, StockCell, HandCell(0, 10), Player.X);
        Assert.Equal(2, StockLeft(board));
        _rules.ExecuteMove(board, CellOf(board, 0, "K♣"), DiscardCell, Player.X);
        Assert.Equal(Outcome.Void, OutcomeOf(board));
        Assert.Equal(GameResult.Draw, _rules.CheckResult(board));
    }

    [Fact]
    public void HandsAreSecret_UntilTheHandEnds()
    {
        Assert.True(PieceVisibility.HidesInformation(GameType.GinRummy));
        Assert.False(PieceVisibility.IsVisible(GameType.GinRummy, HandCell(1, 0), Player.O, PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X, Player.X));
        Assert.True(PieceVisibility.IsVisible(GameType.GinRummy, HandCell(0, 0), Player.X, PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X, Player.X));
        Assert.True(PieceVisibility.IsVisible(GameType.GinRummy, HandCell(1, 0), Player.O, PieceType.Pawn, GameResult.XWins, GameMode.PvC, Player.X, Player.X));
        Assert.True(IsSecret(StockStart));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_PlaysEachHandToItsEnd(Difficulty level)
    {
        foreach (int seed in new[] { 1, 2, 3, 4, 5, 6 })
        {
            var rules = new GinRummyRules(new Random(seed));
            var board = NewBoard();
            rules.InitializeBoard(board);
            rules.ExecuteMove(board, DealFrom + seed, StockCell, Player.X);
            for (int moves = 0; rules.CheckResult(board) == GameResult.InProgress; moves++)
            {
                Assert.True(moves < 200, $"The hand should end (seed {seed}).");
                var p = ToMove(board);
                var m = rules.ChooseAiMove(board, p, level);
                Assert.NotNull(m);
                rules.ExecuteMove(board, m.Value / 10000 - 1, m.Value % 10000, p);
                Assert.True(Hand(board, 0).Count + Hand(board, 1).Count is 20 or 21);
            }
        }
    }

    [Fact]
    public void TheShuffle_LeavesNoTraceTheBrowserCouldRead()
    {
        // The seed would give every hidden card away: no cell the browser is sent may hold it.
        var board = NewBoard();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 54321, StockCell, Player.X);
        for (int i = 0; i < Size * Size; i++)
            if (!IsSecret(i)) Assert.NotEqual(54321, board.GetCount(i));
    }

    // ── The game to 100 ─────────────────────────────────────────────

    [Fact]
    public void InAGameTo100_AWonHandScores_ShowsBothHands_AndItsWinnerDealsNext()
    {
        // The undercut from above: O wins the hand, so O deals the next.
        var board = Arranged("7♠ 7♥ 7♣ 4♦ 5♦ 6♦ 2♣ A♥ 3♥ 4♠ K♠", "2♠ 2♥ 2♦ 8♥ 9♥ 10♥ J♣ Q♣ K♣ A♣", "K♥", "3♣ 4♣ 5♣ 6♣ 10♠", phase: Phase.Discard, match: true);
        _rules.ExecuteMove(board, CellOf(board, 0, "K♠"), KnockCell, Player.X);

        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board));
        Assert.Equal(10 - 1 + UndercutBonus, Score(board, 1));
        Assert.Equal(0, Score(board, 0));
        Assert.Equal(1, HandsWon(board, 1));
        Assert.Equal(1, Dealer(board));
        Assert.False(Dealt(board));
        Assert.Equal(Player.O, ToMove(board));
        Assert.Equal(Player.None, board[HandCell(1, 0)]); // the show: nobody's, so everyone sees it
        Assert.Equal([DealFrom], _rules.GetAvailableMoves(board, Player.O));
        Assert.Empty(_rules.GetAvailableMoves(board, Player.X));
        Assert.StartsWith("🃏 Deal the next hand", _rules.GetActions(board, Player.O)[0].Label);
        Assert.Contains("Score: Ann 0 · Bob 34", _rules.DescribePhase(board, Player.O, p => p == Player.X ? "Ann" : "Bob"));

        // O deals: X, now the non-dealer, has the upcard first; the old table is cleared.
        _rules.ExecuteMove(board, DealFrom + 5, StockCell, Player.O);
        Assert.Equal(Player.X, ToMove(board));
        Assert.Equal(Phase.Upcard, PhaseOf(board));
        Assert.Equal(Outcome.None, OutcomeOf(board));
        Assert.Equal(10, Hand(board, 0).Count);
        Assert.Equal(10, Hand(board, 1).Count);
        Assert.Equal(31, StockLeft(board));
        Assert.Equal(Player.O, board[HandCell(1, 0)]);
        Assert.Equal(34, Score(board, 1)); // the score carries on
    }

    [Fact]
    public void InAGameTo100_AVoidHand_ScoresNothing_AndTheSameDealerDealsAgain()
    {
        var board = Arranged("7♠ 7♥ 2♣ 4♦ 5♦ 9♦ J♠ Q♠ K♣ A♥", "2♠ 3♠ 4♠ 5♠ 6♠ 8♥ 9♥ 10♥ J♥ Q♥", "7♣", "3♣ 4♣ 5♣", match: true);
        _rules.ExecuteMove(board, StockCell, HandCell(0, 10), Player.X);
        _rules.ExecuteMove(board, CellOf(board, 0, "K♣"), DiscardCell, Player.X);
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board));
        Assert.Equal(0, Score(board, 0) + Score(board, 1));
        Assert.Equal(1, HandsPlayed(board));
        Assert.Equal(0, Dealer(board));
        Assert.Equal(Player.X, ToMove(board));
    }

    [Fact]
    public void TheGame_EndsAt100_WithTheBonuses()
    {
        var rules = new GinRummyRules(new Random(4));
        var board = NewMatch();
        rules.InitializeBoard(board);
        int moves = 0;
        while (rules.CheckResult(board) == GameResult.InProgress)
        {
            Assert.True(++moves < 5000, "the game should end");
            var p = ToMove(board);
            var m = rules.ChooseAiMove(board, p, Difficulty.Medium)!.Value;
            rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
        }
        int winner = rules.CheckResult(board) == GameResult.XWins ? 0 : 1;
        Assert.True(Score(board, winner) >= Target);
        Assert.True(Score(board, 1 - winner) < Target);
        Assert.True(HandsPlayed(board) > 1);
        var (x, o) = FinalScores(board);
        int[] totals = [x, o];
        int bonus = Score(board, 1 - winner) == 0 ? 2 * GameBonus : GameBonus;
        Assert.Equal(Score(board, winner) + bonus + LineBonus * HandsWon(board, winner), totals[winner]);
        Assert.Equal(Score(board, 1 - winner) + LineBonus * HandsWon(board, 1 - winner), totals[1 - winner]);
        Assert.Contains("wins the game", rules.DescribeResult(board, p => p == Player.X ? "X" : "O"));
    }
}
