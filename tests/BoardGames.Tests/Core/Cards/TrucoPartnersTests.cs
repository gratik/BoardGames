using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Cards;
using static BoardGames.App.Core.Services.Cards.TrucoRules;
using static BoardGames.Tests.Core.Cards.CardTestKit;

namespace BoardGames.Tests.Core.Cards;

/// <summary>Brazil's partners look at each other's cards while their side decides. Seat 0 deals first, seat 1 leads.</summary>
public class TrucoPartnersTests
{
    private const int Paulista = 6, Mineiro = 7;
    private readonly TrucoRules rules = new(new Random(5));

    private Board Deal(int players, int variant, int first = 0, int second = 0)
    {
        var board = Board(players, variant);
        rules.InitializeBoard(board);
        Arrange(board, t => { t.SetScore(0, first); t.SetScore(1, second); });
        rules.ExecuteMove(board, CardRules.DealFrom + 7, CardTable.StockCell, Player.X);
        return board;
    }

    private Board Do(Board board, params int[] codes) => Arrange(board, t =>
    {
        foreach (int code in codes)
        {
            Assert.Contains(code, rules.Moves(t));
            rules.Play(t, code);
        }
    });

    /// <summary>The seats whose cards someone sees: first in pass and play, for whoever is to move, and against the computer from every seat.</summary>
    private static string Seen(Board board, int seat, GameMode mode)
    {
        var (toMove, viewer) = ((Player)(Read(board).Turn + 1), (Player)(seat + 1));
        return string.Concat(Enumerable.Range(0, board.Players).Where(s => Read(board).Hands[s].Count > 0 && PieceVisibility.IsVisible(GameType.Truco, CardTable.HandCell(s, 0),
            board[CardTable.HandCell(s, 0)], board.GetPiece(CardTable.HandCell(s, 0)), GameResult.InProgress, mode, mode == GameMode.PvP ? viewer : toMove, viewer, board.Variant)));
    }

    private static void Sees(Board board, params string[] bySeat)
    {
        for (int s = 0; s < bySeat.Length; s++)
            foreach (var mode in new[] { GameMode.PvP, GameMode.PvC, GameMode.Online })
                Assert.Equal((s, mode, bySeat[s]), (s, mode, Seen(board, s, mode)));
        Assert.Equal("", Seen(board, -1, GameMode.Online)); // someone watching
        Assert.Equal("", Seen(board, 0, GameMode.CvC));
    }

    private static readonly string[] Own = ["0", "1", "2", "3"], Evens = ["02", "1", "02", "3"], Odds = ["0", "13", "2", "13"];

    [Fact]
    public void InPaulistaTheSideThatAnswersLooks_AndAfterARaiseTheOther()
    {
        var board = Deal(4, Paulista);
        Sees(board, Own);
        Sees(Do(board, Raise), Evens);  // seat 1 calls
        Sees(Do(board, Refuse), Evens); // the partner decides
        Sees(Do(board, Raise), Odds);
        Sees(Do(board, Accept), Own);
        Assert.True(KnowsPartner(Read(board), 0) && KnowsPartner(Read(board), 1));
    }

    [Fact]
    public void WhoeverIsNotAskedDoesNotLook()
    {
        var board = Do(Deal(4, Paulista), Raise, Accept);
        Assert.True(KnowsPartner(Read(board), 2));
        Assert.False(KnowsPartner(Read(board), 3));
        Do(board, Read(board).Hands[1][0]);
        Sees(board, Own);
    }

    [Theory]
    [InlineData(Paulista, 11)]
    [InlineData(Mineiro, 10)]
    public void OneStepFromWinningPartnersLookBeforeTheyDecide(int variant, int last)
    {
        Sees(Deal(4, variant, last, 3), Evens);
        var board = Deal(4, variant, 3, last);
        Sees(board, Odds);
        Sees(Do(board, Accept), Own);
        Sees(Deal(4, variant, last, last), Own); // the iron hand
    }

    [Fact]
    public void InMineiroACallIsAnsweredWithoutLooking()
    {
        var board = Do(Deal(4, Mineiro), Raise);
        Sees(board, Own);
        Assert.False(KnowsPartner(Read(board), 2));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(8)]
    public void ElsewhereNobodyLooks(int variant)
    {
        var board = Deal(4, variant);
        for (int k = 0; k < 60 && Read(board).Stage != CardRules.DealStage; k++)
        {
            var t = Read(board);
            Assert.Equal(0, t.Open);
            Assert.False(KnowsPartner(t, t.Turn));
            var moves = rules.Moves(t);
            Do(board, moves[k % moves.Count]);
        }
    }

    [Fact]
    public void WithTwoThereIsNobodyToLookAt()
    {
        Sees(Do(Deal(2, Paulista), Raise), "0", "1");
        Sees(Deal(2, Paulista, 11, 3), "0", "1");
    }

    [Fact]
    public void ANewHandForgetsWhatWasSeen()
    {
        var board = Do(Deal(4, Paulista), Raise, Refuse, Refuse);
        Assert.Equal(CardRules.DealStage, Read(board).Stage);
        Assert.Equal(0, Read(board).Open);
        rules.ExecuteMove(board, CardRules.DealFrom + 8, CardTable.StockCell, (Player)(Read(board).Turn + 1));
        Assert.False(KnowsPartner(Read(board), 0));
        Sees(board, Own);
    }

    /// <summary>Seat 0 calls, and seat 1 answers with weak cards of its own.</summary>
    [Theory]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputerCountsOnWhatItSawInThePartnersHand(Difficulty level)
    {
        int Plays(string partner, string others)
        {
            var board = Arrange(Deal(4, Paulista), t =>
            {
                (t.Where[t.Turned], t.Turned, t.Where[C("7S")]) = (0, C("7S"), CardTable.Gone); // horses are trumps
                SetHands(t, "KS KH AS", "4S 5S 6S", others, partner);
                t.Turn = 0;
                rules.Play(t, Raise);
            });
            Assert.Equal(1, Read(board).Turn);
            return Enumerable.Range(0, 40).Count(seed => rules.Decide(Read(board), level, new Random(seed)) != Refuse);
        }
        Assert.Equal(40, Plays("QC QH QS", "KD KC AH"));
        Assert.Equal(0, Plays("4H 5H 6H", "QC QH QS"));
    }

    [Theory]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheCardOnTheTableIsNotTakenForAnEarlierOne(Difficulty level)
    {
        // The other player took the first trick with the two of clubs and leads the ace of swords, which nothing beats.
        var board = Arrange(Deal(2, 0), t => { SetHands(t, "4H 3S 3H", "2C AS 5S"); t.Turn = t.Leader = 1; });
        Do(board, C("2C"), C("4H"), C("AS"));
        int raises = Enumerable.Range(0, 60).Count(seed => rules.Decide(Read(board), level, new Random(seed)) == Raise);
        Assert.InRange(raises, 0, 12); // Hard bluffs now and then
    }
}
