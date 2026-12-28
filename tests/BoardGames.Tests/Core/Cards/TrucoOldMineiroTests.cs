using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Cards;
using static BoardGames.App.Core.Services.Cards.TrucoRules;
using static BoardGames.Tests.Core.Cards.CardTestKit;

namespace BoardGames.Tests.Core.Cards;

/// <summary>Truco Mineiro the old way: cards sent back, cards face down, and Truco on one trick. Seat 0 deals first, seat 1 is the mano.</summary>
public class TrucoOldMineiroTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private const int Old = 9, None = CardTable.FaceDown;
    private readonly TrucoRules rules = new(new Random(912));

    private CardTable Play(CardTable t, params int[] codes)
    {
        foreach (int code in codes)
        {
            Assert.Contains(code, rules.Moves(t));
            rules.Play(t, code);
        }
        return t;
    }

    private CardTable Deal(int players = 2, int first = 0, int second = 0, int seed = 7)
    {
        var board = Board(players, Old);
        rules.InitializeBoard(board);
        Arrange(board, t => { t.SetScore(0, first); t.SetScore(1, second); });
        rules.ExecuteMove(board, CardRules.DealFrom + seed, CardTable.StockCell, Player.X);
        return Read(board);
    }

    /// <summary>The cards are kept, and these are in the hands.</summary>
    private CardTable Hands(params string[] hands)
    {
        var t = Play(Deal(hands.Length), Keep);
        SetHands(t, hands);
        var held = t.Hands.SelectMany(h => h).ToHashSet();
        t.Stock.Clear();
        t.Stock.AddRange(CardRules.Suited(1, 2, 3, 4, 5, 6, 7, 11, 12, 13).Where(c => !held.Contains(c)));
        return t;
    }

    private static int Down(string card) => FaceDownFrom + C(card);
    private static (int, int) Score(CardTable t) => (t.Score(0), t.Score(1));
    private static void Ended(CardTable t, int first, int second) => Assert.Equal((CardRules.DealStage, (first, second)), (t.Stage, Score(t)));

    private static void AllForty(CardTable t)
    {
        var seen = Enumerable.Range(0, CardTable.Cards).Where(c => t.Where[c] != 0).ToList();
        var all = t.Hands.SelectMany(h => h).Concat(t.Stock).Concat(seen).ToList();
        Assert.Equal(40, all.Count);
        Assert.Equal(40, all.Distinct().Count());
    }

    // ── Sending back ────────────────────────────────────────────────

    [Fact]
    public void OnlyTheManoHasCardsUntilTheyAreKept()
    {
        foreach (int players in new[] { 2, 4 })
        {
            var t = Deal(players);
            Assert.Equal((RejectStage, 1), (t.Stage, t.Turn));
            Assert.Equal(3, t.Hands.Sum(h => h.Count));
            Assert.Equal(players == 4 ? [Keep, Burn, PassOver] : new[] { Keep, Burn }, rules.Moves(t));
            var next = t.Stock.AsEnumerable().Reverse().ToList();
            Play(t, Keep);
            Assert.Equal((PlayCard, 1, 1), (t.Stage, t.Turn, t.Leader));
            // The partner, the player to the right, then the dealer.
            int[] order = players == 4 ? [3, 2, 0] : [0];
            for (int k = 0; k < order.Length; k++) Assert.Equal(next.Skip(3 * k).Take(3).Order(), t.Hands[order[k]].Order());
            AllForty(t);
        }
    }

    [Fact]
    public void BurntCardsAreShownAndGone()
    {
        var t = Deal();
        var burnt = t.Hands[1].ToList();
        Play(t, Burn);
        Assert.Equal(burnt, t.Table[4..7]);
        Assert.All(burnt, c => Assert.Equal(CardTable.Gone, t.Where[c]));
        Assert.Empty(burnt.Intersect(t.Hands[1]));
        Assert.Equal((RejectStage, 1, 3), (t.Stage, t.Turn, t.Hands[1].Count));
        AllForty(t);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void TheFourthSetIsKept(int players)
    {
        var t = Play(Deal(players), Burn, Burn);
        Assert.Equal(RejectStage, t.Stage);
        Play(t, Burn);
        Assert.Equal(PlayCard, t.Stage);
        Assert.All(t.Hands, h => Assert.Equal(3, h.Count));
        Assert.Equal(40 - 9 - 3 * players, t.Stock.Count);
        AllForty(t);
    }

    [Theory]
    [InlineData(new[] { PassOver, Keep })]
    [InlineData(new[] { PassOver, Burn, Keep })]
    [InlineData(new[] { Burn, PassOver, Keep })]
    [InlineData(new[] { PassOver, Burn, Burn })]
    [InlineData(new[] { Burn, Burn, PassOver })]
    public void ThePartnerPlaysThePassedSet_AndOnlyOneIsPassed(int[] codes)
    {
        var t = Deal(4);
        List<int> passed = [];
        foreach (int code in codes)
        {
            if (code == PassOver) passed = [.. t.Hands[1]];
            Play(t, code);
            if (t.Stage != RejectStage) continue;
            Assert.Empty(t.Hands[3]); // the partner may not look yet
            Assert.Equal(passed.Count == 0, rules.Moves(t).Contains(PassOver));
        }
        Assert.Equal(PlayCard, t.Stage);
        Assert.Equal(passed.Order(), t.Hands[3].Order());
        Assert.All(t.Hands, h => Assert.Equal(3, h.Count));
        Assert.All(passed, c => Assert.Equal(0, t.Where[c]));
        AllForty(t);
    }

    [Theory]
    [InlineData(11, 4, 0)]
    [InlineData(4, 11, 1)]
    public void At11NothingIsSentBack_AndNobodyCalls(int first, int second, int asked)
    {
        foreach (int players in new[] { 2, 4 })
        {
            var t = Deal(players, first, second);
            Assert.Equal((ElevenStage, asked), (t.Stage, t.Turn % 2));
            Assert.All(t.Hands, h => Assert.Equal(3, h.Count));
            if (players == 4) Assert.Equal(512 << asked, t.Open); // partners look
            var gaveUp = Play(t.Clone(), Refuse);
            if (players == 4) Play(gaveUp, Refuse);
            Assert.Equal(1, Score(gaveUp).Item1 + Score(gaveUp).Item2 - 15);
            Play(t, Accept);
            while (t.Stage == PlayCard)
            {
                Assert.DoesNotContain(Raise, rules.Moves(t));
                Play(t, t.Hands[t.Turn][0]);
            }
            Assert.Contains(Score(t).Item1 + Score(t).Item2 - 15, new[] { 0, 3 });
        }
    }

    [Fact]
    public void AnIronHandIsBlind()
    {
        var t = Deal(4, 11, 11);
        Assert.Equal(PlayCard, t.Stage);
        while (t.Stage == PlayCard) Play(t, Assert.Single(rules.Moves(t)));
        Assert.True(t.Score(0) + t.Score(1) is 22 or 23);
    }

    // ── Face down ───────────────────────────────────────────────────

    [Fact]
    public void ACardMayLieFaceDownFromTheSecondTrick_AndNobodyLearnsIt()
    {
        var t = Hands("4C 3S 5S", "4S 7H AS");
        Assert.DoesNotContain(rules.Moves(t), m => m >= FaceDownFrom);
        Play(t, C("4S"));
        Assert.DoesNotContain(rules.Moves(t), m => m >= FaceDownFrom);
        Play(t, C("5S")); // seat 0 wins
        Assert.Contains(Down("4C"), rules.Moves(t));
        var before = t.Clone();
        Play(t, Down("4C"));
        Assert.Equal((None, 0), (t.Table[0], t.Where[C("4C")]));
        Assert.Contains(C("4C"), t.Stock);
        AllForty(t);
        Play(t, C("AS")); // even the best card face down loses
        Assert.Equal(2, t.Numbers[Results + 1]);

        // Told and drawn without its name; the button is for its owner.
        var (a, b) = (Board(2, Old), Board(2, Old));
        before.Save(a);
        var button = Assert.Single(rules.GetActions(a, Player.X), x => x.Label.StartsWith("Face down: ") && x.Label.Contains(CardWords.Name(BoardGames.App.Core.Services.Cards.Pack.Latin, C("4C"))));
        before.Save(b);
        rules.ExecuteMove(b, button.From, button.To, Player.X);
        Assert.Equal("plays a card face down", rules.Describe(a, b, button.From, button.To, Player.X));
        Assert.StartsWith("A card face down", rules.Label(CardTable.TableCell(0), CardTable.Size, b[CardTable.TableCell(0)], b.GetPiece(CardTable.TableCell(0)), b.GetCount(CardTable.TableCell(0)), true));
        Assert.Equal(("", "playing-card card-back"), rules.Face(CardTable.TableCell(0), CardTable.Size, Player.X, PieceType.Pawn, None + 1, true));
        // The same card can still be played face up on the board.
        Assert.Contains(CardTable.TableCell(0), rules.GetValidDestinations(a, CardTable.HandCell(0, Read(a).Hands[0].IndexOf(C("4C"))), Player.X));
    }

    [Fact]
    public void ATrickOfFaceDownCardsTies_AndTheSamePlayerLeads()
    {
        var t = Play(Hands("3S 5S 6S", "4S 7H AS"), C("4S"), C("3S"));
        Play(t, Down("5S"), Down("7H"));
        Ended(t, 1, 0); // the first trick won decides
        t = Play(Hands("3S 5S 6S", "3H 7H AS"), C("3H"), C("3S"), Down("7H"), Down("5S"));
        Assert.Equal((0, 0, 1), (t.Numbers[Results], t.Numbers[Results + 1], t.Turn));
        Ended(Play(t, C("AS"), C("6S")), 0, 1);
    }

    // ── A hand without Truco ────────────────────────────────────────

    [Fact]
    public void TwoTricksWin_AndOneEachNeedsTheThird()
    {
        Ended(Play(Hands("3S 3H 6S", "4S 5S AS"), C("4S"), C("3S"), C("3H"), C("5S")), 1, 0);
        var t = Play(Hands("3S 5S 6S", "4S 2S AS"), C("4S"), C("3S"), C("5S"), C("2S"));
        Assert.Equal(PlayCard, t.Stage);
        Ended(Play(t, C("AS"), C("6S")), 0, 1);
    }

    [Fact]
    public void AfterATieTheFirstOfTheHighestCardsLeads()
    {
        var t = Play(Hands("4S 5S 6S", "4H 5H 6H", "3S KS QS", "3H KH QH"), C("4H"), C("3S"), C("3H"), C("4S"));
        Assert.Equal((0, 2), (t.Numbers[Results], t.Turn));
        // Partners with equal cards don't tie.
        t = Play(Hands("3S 5S 6S", "4H 5H 6H", "3H KS QS", "2H KH QH"), C("4H"), C("3H"), C("2H"), C("3S"));
        Assert.Equal((1, 2), (t.Numbers[Results], t.Turn));
        // In the other Mineiro whoever led leads again.
        var other = Read(Dealt(rules, 4, 7));
        SetHands(other, "4S 5S 6S", "4H 5H 6H", "3S KS QS", "3H KH QH");
        Assert.Equal(1, Play(other, C("4H"), C("3S"), C("3H"), C("4S")).Turn);
    }

    [Fact]
    public void ThreeTiesScoreNothing() => Ended(Play(Hands("3S 5S 6S", "3H 5H 6H"), C("3H"), C("3S"), C("5H"), C("5S"), C("6H"), C("6S")), 0, 0);

    // ── Truco ───────────────────────────────────────────────────────

    [Fact]
    public void ItsTrickDecidesTheHand()
    {
        // The first trick at once.
        Ended(Play(Hands("3S 5S 6S", "4S 2S AS"), Raise, Accept, C("4S"), C("3S")), 3, 0);
        // The second, though the caller had won the first.
        Ended(Play(Hands("3S 5S 6S", "4S 2S AS"), C("4S"), C("3S"), Raise, Accept, C("5S"), C("AS")), 0, 3);
        // The third, called between two cards.
        Ended(Play(Hands("3S 5S 6S", "4S 2S AS"), C("4S"), C("3S"), C("5S"), C("2S"), C("AS"), Raise, Accept, C("6S")), 0, 3);
        // With four, everyone plays to the trick first.
        var t = Play(Hands("4S 5S 6S", "4H 5H 6H", "3S KS QS", "2H KH QH"), Raise, Accept, C("4H"), C("3S"), C("2H"));
        Assert.Equal((0, 0), Score(t));
        Ended(Play(t, C("4S")), 3, 0);
    }

    [Fact]
    public void ARaiseIsOnlyAnAnswer()
    {
        var t = Play(Hands("3S 5S 6S", "3H 2S AS"), Raise, Raise, Accept); // worth 6
        while (t.Stage == PlayCard)
        {
            Assert.DoesNotContain(Raise, rules.Moves(t));
            Play(t, t.Hands[t.Turn].MaxBy(c => Rank(t, c)));
        }
        Assert.Equal(6, t.Score(0) + t.Score(1));
    }

    [Fact]
    public void RefusingPaysTheStakeBefore()
    {
        int[] stakes = [1, 3, 6, 9];
        for (int calls = 1; calls <= 4; calls++)
        {
            var t = Play(Play(Deal(), Keep), [.. Enumerable.Repeat(Raise, calls)]);
            if (calls == 4) Assert.DoesNotContain(Raise, rules.Moves(t));
            Play(t, Refuse);
            Ended(t, calls % 2 == 1 ? 0 : stakes[calls - 1], calls % 2 == 1 ? stakes[calls - 1] : 0);
        }
        Ended(Play(Play(Deal(4), Keep), Raise, Refuse, Refuse), 0, 1);
    }

    [Theory]
    [InlineData(8, true)]
    [InlineData(9, false)]
    [InlineData(10, false)]
    public void NobodyRaisesABetThatWinsThemTheGame(int score, bool may)
    {
        var t = Play(Play(Deal(2, score), Keep), Raise); // for 3, and seat 0 answers
        Assert.Equal(may, rules.Moves(t).Contains(Raise));
    }

    [Fact]
    public void ATieWithACardFromBeforeTheCallLosesForWhoeverCalledOrRaisedLast()
    {
        // Seat 1 leads a three, seat 0 calls and ties it.
        var t = Play(Hands("3S 5S 6S", "3H 2S AS"), C("3H"), Raise, Accept);
        Ended(Play(t.Clone(), C("3S")), 0, 3);
        // Seat 1 raised, so now seat 1 loses.
        Ended(Play(Hands("3S 5S 6S", "3H 2S AS"), C("3H"), Raise, Raise, Accept, C("3S")), 6, 0);
        // Even with the first trick won.
        Ended(Play(Hands("3S 2H 6S", "4H 2S AS"), C("4H"), C("3S"), C("2H"), Raise, Accept, C("2S")), 3, 0);
    }

    [Fact]
    public void ATieAfterTheCallLeavesItToTheNextTrick()
    {
        // Seat 0 won the first trick, the second ties, and seat 1 takes the third and the hand.
        var t = Play(Hands("3S 2H 6S", "4H 2S AS"), C("4H"), C("3S"), Raise, Accept, C("2H"), C("2S"));
        Assert.Equal((PlayCard, 0), (t.Stage, t.Turn));
        Assert.DoesNotContain(Raise, rules.Moves(t));
        Ended(Play(t, C("6S"), C("AS")), 0, 3);
        // A card from before that isn't among the highest doesn't count.
        t = Play(Hands("4S 5S 6S", "4H 5H 6H", "3S KS QS", "3H KH QH"), C("4H"), Raise, Accept, C("3S"), C("3H"), C("4S"));
        Assert.Equal((PlayCard, 2), (t.Stage, t.Turn));
        // Then the third ties too: nobody scores.
        t = Play(Hands("3S 2H 6S", "4H 2S 6H"), C("4H"), C("3S"), Raise, Accept, C("2H"), C("2S"), C("6S"), C("6H"));
        Ended(t, 0, 0);
        var board = Board(2, Old);
        t.Save(board);
        Assert.Contains("The last trick tied, so nobody scores.", rules.DescribePhase(board, (Player)(t.Turn + 1)));
    }

    [Fact]
    public void AFaceDownTieAlsoGoesOn()
    {
        var t = Play(Hands("3S 2H 6S", "4H 2S AS"), C("4H"), C("3S"), Down("2H"), Raise, Accept, Down("2S"));
        Assert.Equal((PlayCard, 0), (t.Stage, t.Turn));
        Ended(Play(t, C("6S"), C("AS")), 0, 3);
    }

    [Fact]
    public void ThePromptsSayWhatToDo()
    {
        string Text(CardTable t) { var b = Board(t.Players, Old); t.Save(b); return rules.DescribePhase(b, (Player)(t.Turn + 1), p => p.ToString())!; }
        Assert.Contains("Keep these cards, or burn them for new ones?", Text(Deal()));
        Assert.Contains("pass them to your partner unseen", Text(Deal(4)));
        Assert.Contains("Truco for 3", Text(Play(Deal(), Keep, Raise)));
        Assert.Contains("This trick decides the hand.", Text(Play(Deal(), Keep, Raise, Accept)));
        Assert.Contains("Tap a card or call.", Text(Play(Deal(), Keep)));
        Assert.DoesNotContain("Trumps:", Text(Deal()));
        Assert.Contains("give up 1", Text(Deal(2, 11, 3)));
    }

    // ── Whole games ─────────────────────────────────────────────────

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void RandomGamesKeepAllTheirCards_AndEnd(int players)
    {
        for (int game = 0; game < 300; game++)
        {
            var luck = new Random(game);
            var board = Board(players, Old);
            rules.InitializeBoard(board);
            for (int steps = 0; rules.CheckResult(board) == GameResult.InProgress; steps++)
            {
                Assert.True(steps < 3000);
                var t = Read(board);
                var who = (Player)(t.Turn + 1);
                // Through the buttons and the board, as a player does it.
                var moves = rules.GetAvailableMoves(board, who).SelectMany(from => rules.GetValidDestinations(board, from, who).Select(to => (from, to))).ToList();
                if (t.Stage != CardRules.DealStage) Assert.Equal(rules.Moves(t).Count, moves.Count);
                var (f, d) = t.Stage == CardRules.DealStage ? (CardRules.DealFrom + luck.Next(CardRules.Seeds), CardTable.StockCell) : moves[luck.Next(moves.Count)];
                rules.ExecuteMove(board, f, d, who);
                var after = Read(board);
                AllForty(after);
                if (t.Stage != CardRules.DealStage && after.Stage != CardRules.DealStage) Assert.Equal(Score(t), Score(after));
            }
            Assert.InRange(Math.Max(Read(board).Score(0), Read(board).Score(1)), 12, 22);
        }
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void TheComputerPlaysWholeGames_WithoutLookingAtHiddenCards(int players)
    {
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
            for (int game = 0; game < 8; game++)
            {
                var luck = new Random(100 * game + players);
                var board = Board(players, Old);
                rules.InitializeBoard(board);
                for (int steps = 0; rules.CheckResult(board) == GameResult.InProgress; steps++)
                {
                    Assert.True(steps < 2000);
                    var t = Read(board);
                    if (t.Stage == CardRules.DealStage)
                    {
                        rules.ExecuteMove(board, CardRules.DealFrom + luck.Next(CardRules.Seeds), CardTable.StockCell, (Player)(t.Turn + 1));
                        continue;
                    }
                    int seed = luck.Next();
                    int code = rules.Decide(t, level, new Random(seed));
                    Assert.Contains(code, rules.Moves(t));
                    bool Known(int seat) => seat == t.Turn || (seat + t.Turn) % 2 == 0 && KnowsPartner(t, t.Turn);
                    var other = t.Clone(); // other hands, and other cards face down or passed under the stock
                    var hidden = CardRules.Shuffle(Enumerable.Range(0, players).Where(s => !Known(s)).SelectMany(s => t.Hands[s]).Concat(t.Stock), luck);
                    for (int s = 0; s < players; s++)
                        if (!Known(s))
                            for (int k = 0; k < other.Hands[s].Count; k++) { other.Hands[s][k] = hidden[^1]; hidden.RemoveAt(hidden.Count - 1); }
                    for (int k = 0; k < other.Stock.Count; k++) other.Stock[k] = hidden[k];
                    Assert.Equal(code, rules.Decide(other, level, new Random(seed)));
                    rules.Play(t, code);
                    t.Save(board);
                }
            }
    }

    [Theory]
    [InlineData(2, Difficulty.Hard, Difficulty.Medium)]
    [InlineData(4, Difficulty.Hard, Difficulty.Medium)]
    [InlineData(2, Difficulty.Medium, Difficulty.Easy)]
    [InlineData(4, Difficulty.Medium, Difficulty.Easy)]
    public void TheStrongerLevelWins(int players, Difficulty strong, Difficulty weak)
    {
        const int Games = 800;
        int won = 0;
        for (int game = 0; game < Games; game++)
        {
            var luck = new Random(5000 + game / 2);
            var t = new CardTable(players, Old);
            while (true)
            {
                if (t.Stage == CardRules.DealStage)
                {
                    if (Math.Max(t.Score(0), t.Score(1)) >= 12) break;
                    rules.DealFromSeed(t, luck.Next(CardRules.Seeds));
                    continue;
                }
                rules.Play(t, rules.Decide(t, t.Turn % 2 == game % 2 ? strong : weak, luck));
            }
            if (t.Score(game % 2) >= 12) won++;
        }
        output.WriteLine($"{players}: {strong} beat {weak} in {won} of {Games}");
        Assert.True(won > Games / 2 + 20, $"{won} of {Games}");
    }
}
