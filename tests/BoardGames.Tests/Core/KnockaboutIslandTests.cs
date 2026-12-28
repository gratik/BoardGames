using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BoardGames.App.Components.Game.Rendering;
using Microsoft.Extensions.Logging;
using static BoardGames.App.Core.Services.KnockaboutRules;

namespace BoardGames.Tests.Core;

public class KnockaboutIslandTests
{
    private const Player P1 = Player.X, P2 = Player.O, P3 = Player.P3, P4 = Player.P4;
    private static readonly Player[] Everyone = [P1, P2, P3, P4];

    private static BoardConfiguration Config() => new(BoardDimension, BoardDimension) { Players = 4, Variant = IslandVariant };
    private static int Seat(Player p) => LudoBoard.SeatOf(p, 4);
    /// <summary>The square a player's own step is on.</summary>
    private static int At(Player p, int step) => CellAt(Seat(p), step);
    private static int HomeOf(Player p) => LudoBoard.HomeCell(Seat(p));

    private static void Put(Board board, int cell, Player p, int n = 1)
    {
        for (; n > 0; n--)
        {
            int code = board.GetCount(cell) + (int)Math.Pow(5, (int)p - 1);
            int first = Enumerable.Range(1, 4).First(i => code / (int)Math.Pow(5, i - 1) % 5 > 0);
            board.MakeMove(cell, (Player)first, PieceType.Pawn);
            board.SetCount(cell, code);
        }
    }

    /// <summary>A position with these tokens, everyone else's in base, player 1 to play with this card down.</summary>
    private static (KnockaboutRules Rules, Board Board) Position(int card, params (Player Who, int Cell)[] tokens) => Position(card, [2, 2, 2, 2], tokens);

    private static (KnockaboutRules Rules, Board Board) Position(int card, int[] rest, params (Player Who, int Cell)[] tokens)
    {
        var rules = new KnockaboutRules(new Random(1));
        var board = new Board(Config());
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, DealFrom + 7, PileCell, P1);
        foreach (var p in Everyone)
        {
            foreach (int c in LudoBoard.YardCells(Seat(p))) board.UndoMove(c);
            var mine = tokens.Where(t => t.Who == p).ToList();
            foreach (var (_, cell) in mine) Put(board, cell, p);
            foreach (int c in LudoBoard.YardCells(Seat(p)).Take(Tokens - mine.Count)) Put(board, c, p);
        }
        Hold(board, P1, [card, .. rest]);
        if (rules.GetValidDestinations(board, HandCells(P1).First(), P1).Contains(HandCell)) rules.ExecuteMove(board, HandCells(P1).First(), HandCell, P1);
        return (rules, board);
    }

    private static void Hold(Board board, Player p, int[] cards)
    {
        foreach (var (cell, card) in HandCells(p).Zip(cards)) { board.MakeMove(cell, p, PieceType.Hit); board.SetCount(cell, card + 1); }
    }

    private static List<int> To(KnockaboutRules rules, Board board, int from) => [.. rules.GetValidDestinations(board, from, P1)];

    private static int[] TokensLeft(Board board) => [.. Everyone.Select(p => TokensOf(board, p).Count)];

    // ── The table ───────────────────────────────────────────────────

    [Fact]
    public void ItsCellsAreOffTheCross()
    {
        var cross = LudoBoard.Track.Concat(Enumerable.Range(0, 4).SelectMany(s => LudoBoard.YardCells(s).Concat(Enumerable.Range(51, 6).Select(k => CellAt(s, k))))).ToHashSet();
        int[] own = [.. Everyone.SelectMany(HandCells), .. PlayedCells, SeedCell, LeftCell, PileCell, HandCell, SplitCell, DrawerCell, .. Deck.CountCells];
        Assert.Equal(own.Length, own.Distinct().Count());
        Assert.DoesNotContain(own, cross.Contains);
    }

    [Fact]
    public void PartnersSitOpposite()
    {
        var rules = new KnockaboutRules();
        var board = new Board(Config());
        foreach (var a in Everyone) foreach (var b in Everyone) Assert.Equal(a != b && ((int)a + (int)b) % 2 == 0, rules.ArePartners(board, a, b));
        Assert.False(rules.ArePartners(new Board(new BoardConfiguration(BoardDimension, BoardDimension) { Players = 4 }), P1, P3));
    }

    [Fact]
    public void TheDealGivesFiveCardsEach_AndTheSameNumberTheSameCards()
    {
        int[] Deal(int number)
        {
            var rules = new KnockaboutRules(new Random());
            var board = new Board(Config());
            rules.InitializeBoard(board);
            Assert.Equal([-1], rules.GetAvailableMoves(board, P1));
            Assert.Empty(rules.GetAvailableMoves(board, P2));
            rules.ExecuteMove(board, DealFrom + number, PileCell, P1);
            Assert.Equal(25, Deck.Left(board));
            return [.. Everyone.SelectMany(HandCells).Select(c => board.GetCount(c))];
        }
        Assert.All(Deal(5), c => Assert.InRange(c, 1, CardKinds));
        Assert.Equal(Deal(5), Deal(5));
        Assert.NotEqual(Deal(5), Deal(6));
    }

    [Fact]
    public void SlidesRunStraight_AndMissStartsAndTurnings()
    {
        var starts = LudoBoard.Track.Where(c => SlideEnd(c) >= 0).ToList();
        Assert.Equal(4, starts.Count);
        foreach (int first in starts)
        {
            int i = Array.IndexOf(LudoBoard.Track, first);
            int[] on = [first, LudoBoard.Track[i + 1], LudoBoard.Track[i + 2]];
            Assert.Equal(on[2], SlideEnd(first));
            Assert.Equal(on[1] - on[0], on[2] - on[1]);
            Assert.DoesNotContain(on, c => Everyone.Any(p => At(p, 0) == c || At(p, LudoBoard.LastTrackStep) == c));
        }
    }

    // ── Cards ───────────────────────────────────────────────────────

    [Fact]
    public void ACardThatCanBeUsedMustBe()
    {
        var (rules, board) = Position(Two, [Launch, Two, Five, Knock]);
        Assert.Equal([HandCells(P1).ElementAt(1)], rules.GetAvailableMoves(board, P1));
        Assert.Empty(rules.GetValidDestinations(board, HandCells(P1).First(), P1));
        Assert.Throws<ArgumentOutOfRangeException>(() => rules.ExecuteMove(board, HandCells(P1).First(), PileCell, P1));
        Assert.Throws<ArgumentOutOfRangeException>(() => rules.ExecuteMove(board, HandCells(P1).ElementAt(1), PileCell, P1));
    }

    [Fact]
    public void WithNothingToPlay_AnyCardGoesAway_AndANewOneComes()
    {
        var (rules, board) = Position(Two, [Two, Five, Five, Eight]);
        Assert.Equal(HandCells(P1), rules.GetAvailableMoves(board, P1));
        int from = HandCells(P1).ElementAt(4), left = Deck.Left(board);
        Assert.Equal([PileCell], rules.GetValidDestinations(board, from, P1));
        rules.ExecuteMove(board, from, PileCell, P1);
        Assert.Equal(1, board.GetCount(PlayedCells[Eight]));
        Assert.Equal(left - 1, Deck.Left(board));
        Assert.InRange(board.GetCount(from), 1, CardKinds);
        Assert.Equal(P2, Drawer(board));
    }

    [Fact]
    public void AnEmptyPileIsMadeOfThePlayedCards()
    {
        var (rules, board) = Position(Two, [Two, Five, Five, Eight]);
        foreach (int c in Deck.CountCells) board.SetCount(c, 0);
        board.SetCount(PileCell, 0);
        board.MakeMove(PlayedCells[Knock], P1, PieceType.Mark);
        board.SetCount(PlayedCells[Knock], 3);
        rules.ExecuteMove(board, HandCells(P1).Last(), PileCell, P1);
        Assert.Equal(3, Deck.Left(board)); // three Knock!s and the Eight just thrown away, less the one drawn
        Assert.All(PlayedCells, c => Assert.Equal(0, board.GetCount(c)));
        Assert.Equal(3, Deck.Remaining(board, Knock) + Deck.Remaining(board, Eight));
    }

    // ── Joining ─────────────────────────────────────────────────────

    [Theory]
    [InlineData(P1)]
    [InlineData(P3)]
    public void ATokenJoinsOneOfItsSide_AndTheTwoMoveAsOne(Player other)
    {
        var (rules, board) = Position(Five, (P1, At(P1, 12)), (other, At(P1, 17)));
        rules.ExecuteMove(board, At(P1, 12), At(P1, 17), P1);
        Assert.Equal(2, TokensOn(board, At(P1, 17), P1) + TokensOn(board, At(P1, 17), P3));
        Assert.Equal([4, 4, 4, 4], TokensLeft(board));

        (rules, board) = Position(Five, (P1, At(P1, 17)), (other, At(P1, 17)));
        Assert.Equal([At(P1, 22)], To(rules, board, At(P1, 17)));
        rules.ExecuteMove(board, At(P1, 17), At(P1, 22), P1);
        Assert.Equal(0, board.GetCount(At(P1, 17)));
        Assert.Equal(2, TokensOn(board, At(P1, 22), P1) + TokensOn(board, At(P1, 22), P3));
    }

    [Fact]
    public void ALaunchJoinsOnTheStart_ButAPairClosesIt()
    {
        var (rules, board) = Position(Launch, (P1, At(P1, 0)));
        int from = LudoBoard.YardCells(Seat(P1))[0];
        Assert.Equal([At(P1, 0)], To(rules, board, from));
        rules.ExecuteMove(board, from, At(P1, 0), P1);
        Assert.Equal(2, TokensOn(board, At(P1, 0), P1));

        (rules, board) = Position(Launch, (P1, At(P1, 0)), (P3, At(P1, 0)));
        Assert.Empty(To(rules, board, LudoBoard.YardCells(Seat(P1))[0]));
    }

    [Fact]
    public void APairIsClosedToItsOwnSide()
    {
        var (rules, board) = Position(Five, (P1, At(P1, 12)), (P3, At(P1, 17)), (P3, At(P1, 17)), (P1, At(P1, 30)));
        Assert.Equal([At(P1, 30)], rules.GetAvailableMoves(board, P1));
        // Nor may a pair join a single.
        (rules, board) = Position(Five, (P1, At(P1, 12)), (P3, At(P1, 12)), (P3, At(P1, 17)), (P1, At(P1, 30)));
        Assert.Equal([At(P1, 30)], rules.GetAvailableMoves(board, P1));
    }

    [Fact]
    public void YouMoveNoTokenOfYourPartners_UntilYoursAreHome()
    {
        var (rules, board) = Position(Five, (P1, At(P1, 12)), (P3, At(P3, 30)));
        Assert.Equal([At(P1, 12)], rules.GetAvailableMoves(board, P1));
        int home = HomeOf(P1);
        (rules, board) = Position(Five, (P1, home), (P1, home), (P1, home), (P1, home), (P3, At(P3, 48)));
        Assert.Equal([At(P3, 48)], rules.GetAvailableMoves(board, P1));
        // By the partner's own way: into the partner's home row, not round again.
        rules.ExecuteMove(board, At(P3, 48), At(P3, 53), P1);
        Assert.Equal(1, TokensOn(board, At(P3, 53), P3));
        // And out of the partner's base.
        (rules, board) = Position(Launch, (P1, home), (P1, home), (P1, home), (P1, home));
        Assert.Contains(At(P3, 0), To(rules, board, LudoBoard.YardCells(Seat(P3))[0]));
    }

    [Theory]
    [InlineData(P1, 48)] // both turn for home after 50
    [InlineData(P3, 48)] // so does the mover's half of a mixed pair
    [InlineData(P3, 22)] // and the partner's, which turns halfway round
    public void APairStaysOnTheTrack(Player other, int step)
    {
        var (rules, board) = Position(Five, (P1, At(P1, step)), (other, At(P1, step)));
        Assert.Empty(rules.GetValidDestinations(board, At(P1, step), P1));
        (rules, board) = Position(Two, (P1, At(P1, step)), (other, At(P1, step)));
        Assert.Equal([At(P1, step + 2)], To(rules, board, At(P1, step)));
    }

    [Fact]
    public void APairGoesBackAsOne()
    {
        var (rules, board) = Position(BackFour, (P1, At(P1, 2)), (P3, At(P1, 2)));
        rules.ExecuteMove(board, At(P1, 2), At(P1, 50), P1); // back past the start: nearly home
        Assert.Equal(1, TokensOn(board, At(P1, 50), P1));
        Assert.Equal(1, TokensOn(board, At(P1, 50), P3));
    }

    // ── Sevens ──────────────────────────────────────────────────────

    [Fact]
    public void OnlyASevenPartsAPair()
    {
        for (int card = 0; card < CardKinds; card++)
        {
            var (rules, board) = Position(card, (P1, At(P1, 20)), (P1, At(P1, 20)), (P2, At(P1, 40)));
            foreach (int to in rules.GetValidDestinations(board, At(P1, 20), P1))
            {
                var after = board.Clone();
                rules.ExecuteMove(after, At(P1, 20), to, P1);
                Assert.Equal(card == SplitSeven ? 1 : 0, TokensOn(after, At(P1, 20), P1));
            }
            Assert.Equal(card is not Knock, rules.GetValidDestinations(board, At(P1, 20), P1).Count > 0);
        }
    }

    [Fact]
    public void AWholeSevenTakesYourTokenOutOfAMixedPair_IntoTheHomeRow()
    {
        var (rules, board) = Position(SplitSeven, (P1, At(P1, 46)), (P3, At(P1, 46)));
        rules.ExecuteMove(board, At(P1, 46), At(P1, 53), P1);
        Assert.Equal(1, TokensOn(board, At(P1, 53), P1));
        Assert.Equal(1, TokensOn(board, At(P1, 46), P3));
        Assert.Equal(P2, Drawer(board));
    }

    [Fact]
    public void ASharedSevenTakesBothHalvesOnTheirOwnWays()
    {
        // Player 1 turns for home after step 50; the partner's token goes straight on.
        var (rules, board) = Position(SplitSeven, (P1, At(P1, 48)), (P3, At(P1, 48)));
        rules.ExecuteMove(board, At(P1, 48), At(P1, 52), P1);
        Assert.Equal(P1, Drawer(board));
        Assert.Equal((3, At(P1, 52)), Split(board));
        Assert.Equal([At(P1, 48)], rules.GetAvailableMoves(board, P1));
        int straight = LudoBoard.Track[(Array.IndexOf(LudoBoard.Track, At(P1, 48)) + 3) % LudoBoard.TrackLength];
        Assert.Equal([straight], To(rules, board, At(P1, 48)));
        rules.ExecuteMove(board, At(P1, 48), straight, P1);
        Assert.Equal(1, TokensOn(board, straight, P3));
        Assert.Equal(P2, Drawer(board));
        Assert.Equal(0, board.GetCount(LeftCell));
    }

    [Fact]
    public void ASevenIsSharedByTwoTokens_NotUsedTwiceByOne()
    {
        var (rules, board) = Position(SplitSeven, (P1, At(P1, 20)));
        Assert.Equal([At(P1, 27)], To(rules, board, At(P1, 20)));
        (rules, board) = Position(SplitSeven, (P1, At(P1, 20)), (P1, At(P1, 30)));
        Assert.Equal(7, To(rules, board, At(P1, 20)).Count);
        rules.ExecuteMove(board, At(P1, 20), At(P1, 23), P1);
        Assert.Equal([At(P1, 30)], rules.GetAvailableMoves(board, P1));
        Assert.Equal([At(P1, 34)], To(rules, board, At(P1, 30)));
    }

    // ── Bumping and slides ──────────────────────────────────────────

    [Fact]
    public void AnEnemyPairGoesBackWhole_ByAMoveAndByAKnock()
    {
        int target = At(P1, 24);
        var (rules, board) = Position(Two, (P1, At(P1, 22)), (P2, target), (P4, target));
        rules.ExecuteMove(board, At(P1, 22), target, P1);
        Assert.Equal((1, 0, 0), (TokensOn(board, target, P1), TokensOn(board, target, P2), TokensOn(board, target, P4)));
        Assert.All(new[] { P2, P4 }, p => Assert.Equal(4, TokensOf(board, p).Count(t => t.Step == Base)));

        (rules, board) = Position(Knock, (P2, target), (P2, target), (P3, At(P1, 30)));
        int from = LudoBoard.YardCells(Seat(P1))[0];
        Assert.Equal([target], To(rules, board, from)); // never the partner
        rules.ExecuteMove(board, from, target, P1);
        Assert.Equal(1, TokensOn(board, target, P1));
        Assert.Equal(4, TokensOf(board, P2).Count(t => t.Step == Base));
    }

    [Fact]
    public void LandingOnASlideCarriesYouOver_AndSendsBackEnemiesOnIt()
    {
        var (rules, board) = Position(Five, (P1, At(P1, 1)), (P2, At(P1, 7)), (P3, At(P1, 7)), (P4, At(P1, 8)));
        rules.ExecuteMove(board, At(P1, 1), At(P1, 6), P1);
        Assert.Equal(0, board.GetCount(At(P1, 6)));
        Assert.Equal(1, TokensOn(board, At(P1, 8), P1));
        Assert.Equal(1, TokensOn(board, At(P1, 7), P3));
        Assert.Equal(4, TokensOf(board, P2).Count(t => t.Step == Base));
        Assert.Equal(4, TokensOf(board, P4).Count(t => t.Step == Base));
        // Only landing on its first square: from the middle nobody slides.
        (rules, board) = Position(Five, (P1, At(P1, 2)));
        rules.ExecuteMove(board, At(P1, 2), At(P1, 7), P1);
        Assert.Equal(1, TokensOn(board, At(P1, 7), P1));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void ASlideJoinsASingleAtItsEnd_ButNotAPair(int waiting, bool slides)
    {
        var there = Enumerable.Repeat((P3, At(P1, 8)), waiting);
        var (rules, board) = Position(Five, [(P1, At(P1, 1)), .. there]);
        rules.ExecuteMove(board, At(P1, 1), At(P1, 6), P1);
        Assert.Equal(1, TokensOn(board, At(P1, slides ? 8 : 6), P1));
        Assert.Equal(waiting, TokensOn(board, At(P1, 8), P3));
    }

    [Fact]
    public void PairsSwapsBackwardMovesAndKnocksSlideToo()
    {
        int first = At(P1, 19), end = At(P1, 21);
        Assert.Equal(end, SlideEnd(first));
        var (rules, board) = Position(Two, (P1, At(P1, 17)), (P3, At(P1, 17)));
        rules.ExecuteMove(board, At(P1, 17), first, P1);
        Assert.Equal(2, TokensOn(board, end, P1) + TokensOn(board, end, P3));
        (rules, board) = Position(BackFour, (P1, At(P1, 23)));
        rules.ExecuteMove(board, At(P1, 23), first, P1);
        Assert.Equal(1, TokensOn(board, end, P1));
        (rules, board) = Position(Knock, (P2, first));
        rules.ExecuteMove(board, LudoBoard.YardCells(Seat(P1))[0], first, P1);
        Assert.Equal(1, TokensOn(board, end, P1));
        (rules, board) = Position(TradePlaces, (P1, At(P1, 40)), (P2, first));
        rules.ExecuteMove(board, At(P1, 40), first, P1);
        Assert.Equal(1, TokensOn(board, end, P1));
        Assert.Equal(1, TokensOn(board, At(P1, 40), P2));
    }

    [Fact]
    public void OnlySinglesTradePlaces_AndOnlyWithEnemies()
    {
        var (rules, board) = Position(TradePlaces, (P1, At(P1, 45)), (P1, At(P1, 30)), (P3, At(P1, 30)), (P2, At(P1, 14)), (P4, At(P1, 24)), (P4, At(P1, 24)), (P3, At(P1, 17)));
        Assert.Equal([At(P1, 14), At(P1, 56)], To(rules, board, At(P1, 45)).Order());
        Assert.Equal([At(P1, 41)], To(rules, board, At(P1, 30))); // the pair moves 11
    }

    [Fact]
    public void ElevenOntoAnEnemyIsAMoveNotASwap()
    {
        var (rules, board) = Position(TradePlaces, (P1, At(P1, 10)), (P2, At(P1, 21)));
        rules.ExecuteMove(board, At(P1, 10), At(P1, 21), P1);
        Assert.Equal(4, TokensOf(board, P2).Count(t => t.Step == Base));
    }

    // ── Home ────────────────────────────────────────────────────────

    [Fact]
    public void HomeTakesTheExactCount_AndBothPartnersToWin()
    {
        var (rules, board) = Position(Eight, (P1, At(P1, 50)));
        Assert.Empty(To(rules, board, At(P1, 50)));
        (rules, board) = Position(Five, (P1, At(P1, 51)), (P1, At(P1, 49)), (P1, At(P1, 54)));
        Assert.Equal([At(P1, 56)], To(rules, board, At(P1, 51)));
        Assert.Empty(To(rules, board, At(P1, 49))); // one token to a square of the home row
        int h1 = HomeOf(P1), h3 = HomeOf(P3);
        (rules, board) = Position(Five, (P1, h1), (P1, h1), (P1, h1), (P1, At(P1, 51)), (P3, h3), (P3, h3), (P3, h3));
        rules.ExecuteMove(board, At(P1, 51), h1, P1);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        (rules, board) = Position(Five, (P1, h1), (P1, h1), (P1, h1), (P1, At(P1, 51)), (P3, h3), (P3, h3), (P3, h3), (P3, h3));
        rules.ExecuteMove(board, At(P1, 51), h1, P1);
        Assert.Equal(P1, rules.CheckResult(board).Winner());
    }

    // ── What is told ────────────────────────────────────────────────

    [Fact]
    public void TheMoveListSaysWhatWasDone()
    {
        string? Told(int card, int from, int to, params (Player, int)[] tokens)
        {
            var (rules, board) = Position(card, tokens);
            var before = board.Clone();
            rules.ExecuteMove(board, from, to, P1);
            return rules.Describe(before, board, from, to, P1);
        }
        Assert.Equal("13 → 18, joined", Told(Five, At(P1, 12), At(P1, 17), (P1, At(P1, 12)), (P3, At(P1, 17))));
        Assert.Equal("Pair: 13 → 18", Told(Five, At(P1, 12), At(P1, 17), (P1, At(P1, 12)), (P3, At(P1, 12))));
        Assert.Equal("2 → 7, slides to 9 ×1", Told(Five, At(P1, 1), At(P1, 6), (P1, At(P1, 1)), (P2, At(P1, 7))));
        Assert.Equal("Traded places: 11 ↔ 31", Told(TradePlaces, At(P1, 10), At(P1, 30), (P1, At(P1, 10)), (P2, At(P1, 30))));
        Assert.Equal("Out onto the start", Told(Launch, LudoBoard.YardCells(Seat(P1))[0], At(P1, 0)));
        Assert.Equal("Split: 21 → 24", Told(SplitSeven, At(P1, 20), At(P1, 23), (P1, At(P1, 20)), (P1, At(P1, 30))));
        var (r, b) = Position(Two, [Two, Five, Five, Eight]);
        var old = b.Clone();
        r.ExecuteMove(b, HandCells(P1).Last(), PileCell, P1);
        Assert.Equal("Threw away Eight", r.Describe(old, b, HandCells(P1).Last(), PileCell, P1));
    }

    // ── Whole games ─────────────────────────────────────────────────

    private static AiPlayer Ai() => new([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);

    private static async Task<GameEngine> Start(int seed, GameMode mode, Difficulty difficulty)
    {
        var engine = new GameEngine(Ai(), [new TicTacToeRules(), new KnockaboutRules(new Random(seed))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.Knockabout, mode, difficulty, Config());
        return engine;
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void ComputersFinishTheirGames_AndLoseNoCardOrToken(Difficulty difficulty)
    {
        for (int seed = 1; seed <= 10; seed++)
        {
            var (winner, moves, _) = Play(seed, _ => difficulty, board =>
            {
                Assert.Equal([4, 4, 4, 4], TokensLeft(board));
                Assert.All(LudoBoard.Track, c => Assert.True(Math.Max(TokensOn(board, c, P1) + TokensOn(board, c, P3), TokensOn(board, c, P2) + TokensOn(board, c, P4)) <= 2));
                for (int k = 0; k < CardKinds; k++)
                    Assert.Equal(k == Launch ? 5 : 4, Deck.Remaining(board, k) + board.GetCount(PlayedCells[k]) + Everyone.SelectMany(HandCells).Append(HandCell).Count(c => board.GetCount(c) == k + 1));
                Assert.Equal(Deck.Left(board), Enumerable.Range(0, CardKinds).Sum(k => Deck.Remaining(board, k)));
            });
            Assert.True(winner != Player.None, $"{difficulty}, seed {seed}: no winner in {moves} moves");
        }
    }

    /// <summary>Plays a game out on the rules themselves; every move has to be one that is offered.</summary>
    private static (Player Winner, int Moves, int LongestMs) Play(int seed, Func<Player, Difficulty> level, Action<Board>? check = null, int cap = 4000)
    {
        var rules = new KnockaboutRules(new Random(seed));
        var board = new Board(Config());
        rules.InitializeBoard(board);
        int moves = 0, longest = 0;
        while (rules.CheckResult(board) == GameResult.InProgress && moves < cap)
        {
            var p = Drawer(board);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            int move = rules.ChooseAiMove(board, p, level(p))!.Value;
            longest = Math.Max(longest, (int)clock.ElapsedMilliseconds);
            int from = move / 10000 - 1, to = move % 10000;
            Assert.Contains(to, rules.GetValidDestinations(board, from, p));
            if (from < BoardDimension * BoardDimension) Assert.Contains(from, rules.GetAvailableMoves(board, p));
            rules.ExecuteMove(board, from, to, p);
            moves++;
            check?.Invoke(board);
        }
        return (rules.CheckResult(board).Winner(), moves, longest);
    }

    /// <summary>ISLAND_TRIALS plays more games and writes down the figures.</summary>
    [Theory]
    [InlineData(Difficulty.Hard, Difficulty.Easy, 26)]
    [InlineData(Difficulty.Medium, Difficulty.Easy, 26)]
    [InlineData(Difficulty.Hard, Difficulty.Medium, 14)]
    public void TheStrongerSideWinsMore(Difficulty strong, Difficulty weak, int atLeast)
    {
        int games = int.TryParse(Environment.GetEnvironmentVariable("ISLAND_TRIALS"), out int n) ? n : 40;
        var played = Enumerable.Range(0, games).AsParallel().Select(g =>
            (Strong: g % 2, Game: Play(1000 + g, p => ((int)p - 1) % 2 == g % 2 ? strong : weak))).ToList();
        int won = played.Count(x => x.Game.Winner != Player.None && ((int)x.Game.Winner - 1) % 2 == x.Strong);
        string figures = $"{strong} beat {weak} in {won} of {games}; {played.Average(x => x.Game.Moves):F0} moves a game, {played.Max(x => x.Game.LongestMs)} ms at most";
        if (games != 40) System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "island-trials.txt"), figures + "\n");
        Assert.True(won * 40 >= atLeast * games, figures);
    }

    // ── Secrets ─────────────────────────────────────────────────────

    /// <summary>The same position for player 1, with other hands and another pile behind it.</summary>
    private static Board Swapped(Board board)
    {
        var other = board.Clone();
        var cells = Everyone.Skip(1).SelectMany(HandCells).ToList();
        var pool = cells.Select(c => board.GetCount(c) - 1).Concat(Enumerable.Range(0, CardKinds).SelectMany(k => Enumerable.Repeat(k, Deck.Remaining(board, k)))).ToList();
        pool.Reverse();
        foreach (var (cell, card) in cells.Zip(pool)) other.SetCount(cell, card + 1);
        for (int k = 0; k < CardKinds; k++) other.SetCount(Deck.CountCells[k], pool.Skip(cells.Count).Count(c => c == k));
        other.SetCount(SeedCell, 987_654);
        return other;
    }

    [Fact]
    public async Task NobodySeesOrUsesAnotherHand()
    {
        int looked = 0;
        for (int seed = 1; seed <= 4; seed++)
        {
            var engine = await Start(seed, GameMode.PvC, Difficulty.Medium);
            var rules = new KnockaboutRules(new Random(seed));
            while (engine.Result == GameResult.InProgress && engine.MoveHistory.Count < 120)
            {
                if (engine.CurrentPlayer != P1) { await engine.TriggerAiMove(); continue; }
                if (engine.MoveHistory.Count == 0) { await engine.HumanMove(DealFrom + seed, PileCell); continue; }
                var real = engine.Board.Clone();
                var other = Swapped(real);
                Assert.NotEqual(Everyone.Skip(1).SelectMany(HandCells).Select(real.GetCount), Everyone.Skip(1).SelectMany(HandCells).Select(other.GetCount));
                Assert.Equal(rules.DescribePhase(real, P1), rules.DescribePhase(other, P1));
                foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
                    Assert.Equal(new KnockaboutRules(new Random(9)).ChooseAiMove(real, P1, level), new KnockaboutRules(new Random(9)).ChooseAiMove(other, P1, level));
                var scenes = new[] { real, other }.Select(b => BoardSceneState.Build(engine, new BoardSceneState.ViewOptions(), [], null, board: b, toMove: P1)).ToList();
                Assert.Equal(scenes[0].Counts, scenes[1].Counts);
                Assert.Equal(scenes[0].Pieces, scenes[1].Pieces);
                Assert.Equal(scenes[0].Owners, scenes[1].Owners);
                Assert.All(HandCells(P2), c => Assert.Equal(0, scenes[0].Counts[c]));
                Assert.Contains(HandCells(P1), c => scenes[0].Counts[c] > 0);
                for (int i = 0; i < real.CellCount; i++) Assert.Equal(Seen(real, i), Seen(other, i));
                looked++;
                int move = rules.ChooseAiMove(real, P1, Difficulty.Medium)!.Value;
                await engine.HumanMove(move / 10000 - 1, move % 10000);
            }
        }
        Assert.True(looked > 50);

        static string Seen(Board b, int i) => CellDescription.Describe(GameType.Knockabout, i, b.Size, b[i], b.GetPiece(i), b.GetCount(i),
            PieceVisibility.IsVisible(GameType.Knockabout, i, b[i], b.GetPiece(i), GameResult.InProgress, GameMode.PvC, P1, P1, IslandVariant));
    }

    [Fact]
    public async Task ItCannotBeSharedOrStudiedWhileTheOtherRuleSetCan()
    {
        Assert.True(PieceVisibility.HidesInformation(GameType.Knockabout, IslandVariant));
        Assert.False(PieceVisibility.HidesInformation(GameType.Knockabout, 0));
        var engine = await Start(1, GameMode.PvP, Difficulty.Easy);
        Assert.False(PieceVisibility.HasPrivateInformation(GameType.Knockabout, engine.Rules, engine.Board)); // nobody holds a card yet
        await engine.HumanMove(DealFrom + 3, PileCell);
        Assert.True(PieceVisibility.HasPrivateInformation(GameType.Knockabout, engine.Rules, engine.Board));
    }

    [Fact]
    public async Task AReplayDrawsTheSameCards()
    {
        var engine = await Start(3, GameMode.CvC, Difficulty.Medium);
        bool halfway = false;
        for (int i = 0; i < 400 && engine.Result == GameResult.InProgress; i++)
        {
            await engine.TriggerAiMove();
            bool split = Split(engine.Board).Left > 0;
            halfway |= split;
            if (i % 40 != 0 && !split) continue;
            var again = await Start(99, GameMode.CvC, Difficulty.Medium);
            await again.RestoreGame(GameType.Knockabout, GameMode.CvC, Difficulty.Medium, Config(), [.. engine.MoveHistory]);
            for (int c = 0; c < engine.Board.CellCount; c++)
                Assert.Equal((engine.Board[c], engine.Board.GetPiece(c), engine.Board.GetCount(c)), (again.Board[c], again.Board.GetPiece(c), again.Board.GetCount(c)));
            Assert.Equal(engine.CurrentPlayer, again.CurrentPlayer);
        }
        Assert.True(halfway, "no seven was shared");
    }
}
