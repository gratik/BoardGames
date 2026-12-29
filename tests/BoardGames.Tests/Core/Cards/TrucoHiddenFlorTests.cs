using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Cards;
using static BoardGames.Tests.Core.Cards.CardTestKit;
using static BoardGames.App.Core.Services.Cards.TrucoRules;

namespace BoardGames.Tests.Core.Cards;

/// <summary>Truco's sixth rule set, in which a Flor may be kept quiet and asked for. The first seat deals, so the second is the mano.</summary>
public class TrucoHiddenFlorTests
{
    /// <summary>Every offer, choice, stage, turn and score of whole games, as one number.</summary>
    private static uint Trace(int variant, int players)
    {
        uint hash = 2166136261;
        void Add(int v) => hash = (hash ^ (uint)v) * 16777619;
        for (int seed = 0; seed < 20; seed++)
        {
            var rules = new TrucoRules(new Random(seed));
            var luck = new Random(seed);
            var board = Dealt(rules, players, variant, seed);
            for (int move = 0; rules.CheckResult(board) == GameResult.InProgress; move++)
            {
                Assert.True(move < 5000);
                var t = Read(board);
                if (t.Stage == CardRules.DealStage)
                {
                    rules.ExecuteMove(board, CardRules.DealFrom + luck.Next(CardRules.Seeds), CardTable.StockCell, (Player)(t.Turn + 1));
                    continue;
                }
                var moves = rules.Moves(t);
                foreach (int m in moves) Add(m);
                int code = move % 3 == 0 ? moves[luck.Next(moves.Count)] : rules.Decide(t, Difficulty.Medium, luck);
                rules.Play(t, code);
                t.Save(board);
                Add(code); Add(t.Stage); Add(t.Turn); Add(t.Score(0)); Add(t.Score(1));
            }
        }
        return hash;
    }

    /// <summary>The figures come from the code as it was before this rule set. The computer picks two moves in three, so a better computer changes them (28 December 2026).</summary>
    [Theory]
    [InlineData(0, 2, 1690848721u)]
    [InlineData(0, 4, 577815336u)]
    [InlineData(1, 2, 239178020u)]
    [InlineData(1, 4, 403925526u)]
    [InlineData(1, 6, 3445442180u)]
    [InlineData(2, 4, 607416440u)]
    [InlineData(3, 2, 2826204142u)]
    [InlineData(4, 4, 1443267485u)]
    public void TheOtherRuleSetsPlayAsBefore(int variant, int players, uint trace) => Assert.Equal(trace, Trace(variant, players));

    private const string None = "4S 5H 7D", Low = "KC QC 4C", High = "5S 6S 7S"; // worth 24 and 38
    private readonly TrucoRules rules = new(new Random(77));

    /// <summary>The hands by seat; the last seat deals, so seat 0 is the mano.</summary>
    private CardTable Table(params string[] hands)
    {
        var t = Read(Dealt(rules, hands.Length, 5));
        SetHands(t, hands);
        t.Stock.Clear();
        Array.Clear(t.Numbers, FlorHolders, FlorTold + 4 - FlorHolders);
        (t.Dealer, t.Leader, t.Numbers[Paid], t.Numbers[Asked], t.Numbers[Shown]) = (hands.Length - 1, 0, 0, 0, 0);
        OpenFlor(t);
        return t;
    }

    private CardTable Play(CardTable t, params int[] codes)
    {
        foreach (int code in codes)
        {
            Assert.Contains(code, rules.Moves(t));
            rules.Play(t, code);
        }
        return t;
    }

    private static (int, int) Scores(CardTable t) => (t.Score(0), t.Score(1));

    /// <summary>The first player bets Truco and the other side folds, so the hand is worth 1 to side 0.</summary>
    private CardTable Folded(params string[] hands)
    {
        var t = Table(hands);
        while (t.Stage == FlorStage) Play(t, Quiet);
        Play(t, Raise);
        while (t.Stage == Answer) Play(t, Refuse);
        return t;
    }

    private static Board BoardOf(CardTable t)
    {
        var board = CardTestKit.Board(t.Players, 5);
        t.Save(board);
        return board;
    }

    [Fact]
    public void EveryoneIsAsked_AndOnlyAFlorCanBeAnnounced()
    {
        var t = Table(High, None, None, Low);
        Assert.Equal((FlorStage, 0), (t.Stage, t.Turn));
        Assert.Equal([Flor, Quiet], rules.Moves(t));
        Play(t, Quiet);
        Assert.Equal((FlorStage, 1), (t.Stage, t.Turn));
        Assert.Equal([Quiet], rules.Moves(t));
        Play(t, Quiet, Quiet, Quiet);
        Assert.Equal((PlayCard, 0), (t.Stage, t.Turn));
        Assert.Contains(Envido, rules.Moves(t));
        Assert.Equal((0, 0), Scores(t));
    }

    [Fact]
    public void AnAnnouncedFlorIsSettledAsInTheOtherRuleSet_WhereverItsHolderSits()
    {
        var alone = Play(Table(High, None), Flor, Quiet);
        Assert.Equal((3, 0), Scores(alone));
        Assert.Equal((PlayCard, 0), (alone.Stage, alone.Turn));
        Assert.DoesNotContain(Envido, rules.Moves(alone));
        Assert.Equal((0, 3), Scores(Play(Table(None, High), Quiet, Flor)));
        Assert.Equal((6, 0), Scores(Play(Table(High, None, Low, None), Flor, Quiet, Flor, Quiet)));

        var both = Play(Table(High, Low), Flor);
        Assert.Equal([Flor, GiveIn, Contraflor, Resto, Quiet], rules.Moves(both));
        Assert.Equal((4, 0), Scores(Play(both.Clone(), GiveIn)));
        Assert.Equal((6, 0), Scores(Play(both.Clone(), Contraflor, Accept)));
        var last = Play(both.Clone(), Flor);
        Assert.Equal([LetStand, Contraflor, Resto], rules.Moves(last));
        Assert.Equal((6, 0), Scores(Play(last, LetStand)));

        // With four, a quiet last player leaves two announced Flores of opposite sides to settle.
        var four = Play(Table(High, Low, None, None), Flor, Flor, Quiet, Quiet);
        Assert.Equal((0, 6, 0), (four.Turn, Scores(Play(four, LetStand)).Item1, four.Score(1)));
    }

    [Fact]
    public void AQuietFlorDoesNotCountWhileOthersAreSettled()
    {
        // The better Flor stays quiet, so the other side's scores alone, and it can be asked for at the end.
        var t = Play(Table(High, Low), Quiet, Flor);
        Assert.Equal((0, 3), Scores(t));
        Play(t, Raise, Refuse);
        Assert.Equal((AskStage, 1, 1), (t.Stage, t.Turn, t.Score(0)));
        Assert.Equal((1, 6), Scores(Play(t, AskFor + 0)));
    }

    [Fact]
    public void AskingScoresThreeWhenRight_AndOneToTheOtherSideWhenWrong()
    {
        var right = Folded(None, High);
        Assert.Equal((AskStage, 0), (right.Stage, right.Turn));
        Assert.Equal([Pass, AskFor + 1], rules.Moves(right));
        Play(right, AskFor + 1);
        Assert.Equal((4, 0), Scores(right));
        Assert.Equal((AskStage, 1), (right.Stage, right.Turn)); // the other side may ask as well
        Assert.True(right.Sees(0, 1));
        Assert.False(right.Sees(1, 0));
        Play(right, AskFor + 0);
        Assert.Equal((5, 0), Scores(right));
        Assert.Equal(CardRules.DealStage, right.Stage);

        Assert.Equal((1, 1), Scores(Play(Folded(None, None), AskFor + 1, Pass)));
        Assert.Equal((1, 0), Scores(Play(Folded(High, High), Pass, Pass)));
    }

    [Fact]
    public void WithPartners_EachOpponentCanBeAskedOnce_AndNoPartner()
    {
        var t = Folded(None, High, None, Low);
        Assert.Equal([Pass, AskFor + 1, AskFor + 3], rules.Moves(t));
        Play(t, AskFor + 3);
        Assert.Equal((AskStage, 0, 4), (t.Stage, t.Turn, t.Score(0)));
        Assert.Equal([Pass, AskFor + 1], rules.Moves(t));
        Play(t, Pass);
        Assert.Equal(1, t.Turn);
        Assert.Equal([Pass, AskFor + 0, AskFor + 2], rules.Moves(t));
        Play(t, Pass);
        Assert.Equal([Pass, AskFor + 1], rules.Moves(t)); // seat 2, whose partner left seat 1 alone
        Play(t, AskFor + 1);
        Assert.Equal((7, 0), Scores(t));
        Assert.Equal(3, t.Turn);
        Assert.Equal(CardRules.DealStage, Play(t, Pass).Stage);
    }

    [Fact]
    public void WhoAnnounced_OrWasNotAsked_OrPlayedTwoSuits_CannotBeAsked()
    {
        var announced = Play(Table(High, None), Flor, Quiet, Raise, Refuse);
        Assert.Equal([Pass, AskFor + 1], rules.Moves(announced));
        Assert.Equal(CardRules.DealStage, Play(announced, Pass).Stage); // nobody left for the other side to ask

        // Seat 2 is never asked, as seat 1 gives in first.
        var cut = Play(Table(High, Low, "4H 6H 7H", None), Flor, GiveIn);
        Assert.Equal(PlayCard, cut.Stage);
        Play(cut, Raise, Refuse, Refuse);
        Assert.Equal(CardRules.DealStage, cut.Stage);

        // Seat 1 shows a spade and a heart, seat 0 two clubs.
        var played = Play(Table("AC 2C 4H", "4S 5H 7D"), Quiet, Quiet, C("AC"), C("4S"), C("2C"), C("5H"));
        Assert.Equal((AskStage, 1), (played.Stage, played.Turn));
        Assert.Equal([Pass, AskFor + 0], rules.Moves(played));
    }

    [Fact]
    public void AnAnswerThatWinsTheGameEndsIt_AndAWonGameHasNoAsking()
    {
        var t = Folded(None, High);
        t.SetScore(0, 27);
        Play(t, AskFor + 1);
        Assert.Equal((CardRules.DealStage, 30), (t.Stage, t.Score(0)));
        Assert.Equal(GameResult.XWins, rules.CheckResult(BoardOf(t)));

        var won = Play(Table(None, High), Quiet, Quiet, Raise);
        won.SetScore(0, 29);
        Assert.Equal(CardRules.DealStage, Play(won, Refuse).Stage);
    }

    [Fact]
    public void EnvidoCanBeBetWithAQuietFlor_AndItsProofStillShows()
    {
        var t = Play(Table(High, None), Quiet, Quiet, Envido, Accept);
        Assert.Equal((2, 0), Scores(t)); // 33 for the six and seven of swords
        Play(t, Raise, Refuse, Pass, Pass);
        Assert.Equal((CardRules.DealStage, 3), (t.Stage, t.Score(0)));
        Assert.Equal(new[] { C("6S"), C("7S") }, t.Table.Where(c => c >= 0).Order());
    }

    [Fact]
    public void NothingTellsWhoKeptQuiet()
    {
        foreach (var (with, without) in new[] { (High, "4S 6S 7H"), (Low, "KC QC 4H") })
        {
            var a = Table(None, with, None, None);
            var b = Table(None, without, None, None);
            void Same()
            {
                Assert.Equal((a.Stage, a.Turn), (b.Stage, b.Turn));
                Assert.Equal(a.Numbers, b.Numbers);
                var (x, y) = (BoardOf(a), BoardOf(b));
                Assert.Equal(rules.DescribePhase(x, (Player)(a.Turn + 1)), rules.DescribePhase(y, (Player)(b.Turn + 1)));
            }
            Same();
            foreach (int code in new[] { Quiet, Quiet, Quiet, Quiet, Raise, Refuse, Refuse, Pass })
            {
                var (before, after) = (BoardOf(a), BoardOf(b));
                Play(a, code);
                Play(b, code);
                Same();
                Assert.NotNull(Told(before, a, code));
                Assert.Equal(Told(before, a, code), Told(after, b, code));
            }
        }
    }

    private string? Told(Board before, CardTable after, int code)
    {
        var t = Read(before);
        // The move that does this, whether a button or a card.
        foreach (var a in rules.GetActions(before, (Player)(t.Turn + 1)))
        {
            var copy = before.Clone();
            rules.ExecuteMove(copy, a.From, a.To, (Player)(t.Turn + 1));
            if (rules.Moves(t).Contains(code) && Read(copy).Numbers.SequenceEqual(after.Numbers)) return rules.Describe(before, copy, a.From, a.To, (Player)(t.Turn + 1));
        }
        return null;
    }

    [Fact]
    public void TheMoveListShowsTheCardsAndTheScore()
    {
        var t = Folded(None, High);
        var board = BoardOf(t);
        var ask = rules.GetActions(board, Player.X).Single(a => a.Label == "Pido flor");
        var after = board.Clone();
        rules.ExecuteMove(after, ask.From, ask.To, Player.X);
        string told = rules.Describe(board, after, ask.From, ask.To, Player.X)!;
        Assert.Contains("O shows", told);
        Assert.EndsWith("X scores 3", told);
        Assert.Contains("Did the other side keep a Flor quiet?", rules.DescribePhase(board, Player.X));
        // The position before is untouched, so taking the move back asks again.
        Assert.Equal((AskStage, 0, 1), (Read(board).Stage, Read(board).Turn, Read(board).Score(0)));
        Assert.Equal([Pass, AskFor + 1], rules.Moves(Read(board)));
    }

    [Fact]
    public void InADuelOfSixAFlorMustBeAnnounced()
    {
        int duels = 0;
        for (int seed = 0; seed < 200; seed++)
        {
            var board = CardTestKit.Board(6, 5);
            rules.ExecuteMove(board, CardRules.DealFrom + seed, CardTable.StockCell, Player.X);
            var t = Read(board);
            Assert.Equal(FlorStage, t.Stage); // a redonda comes first, and asks
            t.Stage = CardRules.DealStage;
            t.Save(board);
            rules.ExecuteMove(board, CardRules.DealFrom + seed + 1000, CardTable.StockCell, (Player)(t.Turn + 1));
            t = Read(board);
            Assert.Equal(1, t.Score(4));
            bool flor = t.Hands.Any(h => IsFlor(t, [.. h]));
            Assert.Equal(flor ? FlorStage : PlayCard, t.Stage);
            if (!flor) continue;
            duels++;
            Assert.DoesNotContain(Quiet, rules.Moves(t));
        }
        Assert.True(duels > 5);
    }

    [Fact]
    public void ComputersAskOnlyFromTheCardsPlayed()
    {
        // All three played and of one suit: every level asks. The hand goes to the third trick through a tie.
        var sure = Play(Table("4S 5S 6S", "4H 5H 6D"), Quiet, Quiet, C("4S"), C("4H"), C("5S"), C("5H"), C("6S"), C("6D"));
        Assert.Equal((AskStage, 1), (sure.Stage, sure.Turn));
        foreach (var level in Enum.GetValues<Difficulty>()) Assert.Equal(AskFor + 0, rules.Decide(sure, level, new Random(1)));

        // Nothing shown: never. Two of a suit: Easy never, the others once in a while, whatever is held.
        var folded = Folded(None, High);
        var two = Play(Table("AS 2S 4S", "4H 5H 6D"), Quiet, Quiet, C("AS"), C("4H"), C("2S"), C("5H"));
        var twoNot = Play(Table("AS 2S 4C", "4H 5H 6D"), Quiet, Quiet, C("AS"), C("4H"), C("2S"), C("5H"));
        Assert.Equal((AskStage, 0), (two.Stage, two.Turn));
        Play(two, Pass);
        Play(twoNot, Pass);
        int asked = 0;
        for (int seed = 0; seed < 200; seed++)
        {
            Assert.Equal(Pass, rules.Decide(folded, Difficulty.Hard, new Random(seed)));
            Assert.Equal(Pass, rules.Decide(two, Difficulty.Easy, new Random(seed)));
            int choice = rules.Decide(two, Difficulty.Hard, new Random(seed));
            Assert.Equal(choice, rules.Decide(twoNot, Difficulty.Hard, new Random(seed)));
            if (choice != Pass) asked++;
        }
        Assert.InRange(asked, 5, 60);
    }

    [Fact]
    public void ComputersDoNotLookAtOtherHands()
    {
        int looked = 0;
        for (int seed = 0; seed < 25; seed++)
            foreach (var level in Enum.GetValues<Difficulty>())
            {
                var luck = new Random(seed);
                var board = Dealt(rules, 4, 5, seed);
                for (var t = Read(board); t.Stage != CardRules.DealStage; looked++)
                {
                    var other = t.Clone();
                    var hidden = CardRules.Shuffle(other.Stock.Concat(Enumerable.Range(0, 4).Where(s => !t.Sees(t.Turn, s)).SelectMany(s => other.Hands[s])), new Random(seed + 9));
                    for (int s = 0; s < 4; s++)
                        if (!t.Sees(t.Turn, s)) { int held = other.Hands[s].Count; other.Hands[s].Clear(); other.Hands[s].AddRange(CardRules.Take(hidden, held)); }
                    other.Stock.Clear();
                    other.Stock.AddRange(hidden);
                    int pick = luck.Next(), code = rules.Decide(t, level, new Random(pick));
                    Assert.Equal(code, rules.Decide(other, level, new Random(pick)));
                    rules.Play(t, code);
                }
            }
        Assert.True(looked > 500);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(6)]
    public void WholeGamesFinish_AndFloresAreKeptAndAskedFor(int players)
    {
        int kept = 0, right = 0, wrong = 0;
        foreach (var level in Enum.GetValues<Difficulty>())
            for (int seed = 0; seed < 10; seed++)
            {
                var luck = new Random(seed);
                var board = Dealt(rules, players, 5, seed);
                for (int move = 0; rules.CheckResult(board) == GameResult.InProgress; move++)
                {
                    Assert.True(move < 5000);
                    var t = Read(board);
                    var player = (Player)(t.Person(t.Turn) + 1);
                    if (t.Stage == CardRules.DealStage)
                    {
                        rules.ExecuteMove(board, CardRules.DealFrom + luck.Next(CardRules.Seeds), CardTable.StockCell, player);
                        continue;
                    }
                    int code = rules.Decide(t, level, luck);
                    Assert.Contains(code, rules.Moves(t));
                    if (code == Quiet && IsFlor(t, [.. t.Hands[t.Turn]])) kept++;
                    int mine = t.Score(t.Turn % 2), side = t.Turn % 2;
                    rules.Play(t, code);
                    if (code >= AskFor) { if (t.Score(side) == mine + 3) right++; else wrong++; }
                    t.Save(board);
                    Assert.Equal((t.Stage, t.Turn), (Read(board).Stage, Read(board).Turn));
                    Assert.Equal(t.Numbers, Read(board).Numbers);
                }
            }
        Assert.True(kept > 0 && right + wrong > 0, $"kept {kept}, asked rightly {right}, wrongly {wrong}");
    }
}
