using System;
using System.Collections.Generic;
using System.Linq;
using static BoardGames.App.Core.Services.MahjongRules;

namespace BoardGames.Tests.Core;

/// <summary>Mahjong: the deal and the wall, reading hands, claims and their priority, kongs, scoring and payment, the end, secrecy and the computer.</summary>
public class MahjongTests
{
    private readonly MahjongRules _rules = new(new Random(1));

    private static Board NewBoard(int variant = 0) => new(new BoardConfiguration(Size, Size) { Players = 4, Variant = variant });

    /// <summary>A tile by name: "5d" dots, "5b" bamboo, "5c" characters, "E S W N" winds, "Rd Gd Wd" dragons.</summary>
    private static int T(string name) => name switch
    {
        "E" => MahjongTile.East, "S" => MahjongTile.South, "W" => MahjongTile.West, "N" => MahjongTile.North,
        "Rd" => MahjongTile.Red, "Gd" => MahjongTile.Green, "Wd" => MahjongTile.White,
        _ => "dbc".IndexOf(name[^1]) * 9 + int.Parse(name[..^1]) - 1,
    };

    private static int[] Ts(string names) => names.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(T).ToArray();

    private static int CellOf(Board board, int seat, string tile) =>
        Enumerable.Range(0, HandSlots).Select(j => HandCell(seat, j)).First(c => board.GetCount(c) == T(tile) + 1);

    private void Discard(Board board, int seat, string tile) => _rules.ExecuteMove(board, CellOf(board, seat, tile), DiscardSpot, PlayerAt(seat));

    private void Declare(Board board, int seat, Act act, int tile = 99) => _rules.ExecuteMove(board, ActFrom + (int)act * 100 + tile, DiscardSpot, PlayerAt(seat));

    private static List<Act> Options(Board board, int seat) => Declarations(board, seat).Select(c => Decode(c).Act).ToList();

    [Fact]
    public void TheDeal_GivesThirteenEach_AndTheDealerAFourteenth_WithFlowersSetAside()
    {
        var board = NewBoard();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 42, DiscardSpot, Player.X);
        Assert.Equal(Stage.Discard, StageOf(board));
        Assert.Equal(Player.X, ToMove(board));
        Assert.Equal(14, Hand(board, 0).Count);
        for (int s = 1; s < Seats; s++) Assert.Equal(13, Hand(board, s).Count);
        int flowers = Enumerable.Range(0, Seats).Sum(s => Flowers(board, s).Count);
        Assert.All(Enumerable.Range(0, Seats), s => Assert.DoesNotContain(Hand(board, s), MahjongTile.IsBonus));
        Assert.Equal(144 - 53 - flowers, WallLeft(board));
        Assert.Equal(WallLeft(board), board.GetCount(WallCell));
    }

    [Fact]
    public void Shanten_ReadsCompleteAndReadyHands_AndTheThirteenOrphans()
    {
        Assert.Equal(-1, MahjongTile.Shanten(MahjongTile.Counts(Ts("1d 2d 3d 4b 5b 6b 7c 7c 7c E E E Rd Rd")), 0));
        Assert.Equal(0, MahjongTile.Shanten(MahjongTile.Counts(Ts("1d 2d 3d 4b 5b 6b 7c 7c 7c E E E Rd")), 0));
        Assert.Equal(-1, MahjongTile.Shanten(MahjongTile.Counts(Ts("1d 9d 1b 9b 1c 9c E S W N Rd Gd Wd Wd")), 0));
        Assert.Equal(-1, MahjongTile.Shanten(MahjongTile.Counts(Ts("2d 3d 4d 5d 5d")), 3)); // three sets already down
        Assert.True(MahjongTile.Shanten(MahjongTile.Counts(Ts("1d 4d 7d 1b 4b 7b 1c 4c 7c E S Rd Gd")), 0) >= 4);
    }

    [Fact]
    public void ADiscardNoOneCanUse_PassesTheTurn_AndTheNextPlayerDraws()
    {
        var board = NewBoard();
        Arrange(board, [Ts("1d 2d 3d 4d 5d 6d 7d 8d 9d 1b 2b 3b N W"), Ts("1c 1c 4c 5c 7c 8c E E S S 9b 9b 9c"), Ts("2c 3c 6c 6c 7b 8b Gd Gd 4b 5b 6b 9c 9c"), Ts("2c 3c 6c 7c 8c 2b 3b 4b 5b 6b 7b 8b 9d")],
            turn: 0, drawn: T("W"), wall: Ts("5c 5c 5c"));
        Discard(board, 0, "W");
        Assert.Equal(Stage.Discard, StageOf(board));
        Assert.Equal(Player.O, ToMove(board));
        Assert.Equal(14, Hand(board, 1).Count);
        Assert.Equal(T("5c") + 1, board.GetCount(LastDrawCell));
        Assert.Equal([T("W")], Discards(board, 0));
    }

    [Fact]
    public void APung_CanBeClaimedOutOfTurn_AndTheClaimerThenDiscards()
    {
        var board = NewBoard();
        Arrange(board, [Ts("1d 2d 3d 4d 5d 6d 7d 8d 9d 1b 2b 3b N Rd"), Ts("1c 1c 4c 5c 7c 8c E E S S 9b 9b 9c"), Ts("2c 3c 6c 6c 7b 8b Gd Gd 4b 5b 6b Rd Rd"), Ts("2c 3c 6c 7c 8c 2b 3b 4b 5b 6b 7b 8b 9d")],
            turn: 0, drawn: T("Rd"), wall: Ts("5c 5c 5c"));
        Discard(board, 0, "Rd");
        Assert.Equal(Stage.Claim, StageOf(board));
        Assert.Equal(PlayerAt(2), ToMove(board)); // O has no use for it, so isn't asked
        Assert.Contains(Act.Pung, Options(board, 2));
        Assert.Equal("KIRA discarded the red dragon. Claim it, or pass.", _rules.DescribePhase(board, PlayerAt(2), p => p == Player.X ? "KIRA" : "?"));
        var before = board.Clone();
        Declare(board, 2, Act.Pung, T("Rd"));
        Assert.Equal("claims the red dragon for a pung", _rules.Describe(before, board, ActFrom + (int)Act.Pung * 100 + T("Rd"), DiscardSpot, PlayerAt(2)));
        Assert.Equal(Stage.Discard, StageOf(board));
        Assert.Equal(PlayerAt(2), ToMove(board)); // player 3 jumps the queue
        Assert.Equal([T("Rd"), T("Rd"), T("Rd")], Melds(board, 2)[0].Tiles);
        Assert.Equal(11, Hand(board, 2).Count);
        Assert.Empty(Discards(board, 0)); // the claimed tile left the discards
        Assert.Empty(Options(board, 2)); // after a claim, just discard
    }

    [Fact]
    public void OnlyTheNextPlayer_MayChow_AndAPungBeatsIt()
    {
        var board = NewBoard();
        Arrange(board, [Ts("1d 2d 3d 4d 5d 6d 7d 8d 9d 1b 2b 3b N 5c"), Ts("3c 4c 7c 8c E E S S 9b 9b 9c Wd Gd"), Ts("5c 5c 1c 1c 7b 8b Gd 4b 5b 6b 9c 2d 2d"), Ts("3c 4c 6c 7c 8c 2b 3b 4b 5b 6b 7b 8b 9d")],
            turn: 0, drawn: T("5c"), wall: Ts("1d 1d 1d"));
        Discard(board, 0, "5c");
        Assert.Contains(Act.Chow, Options(board, 1));
        Assert.DoesNotContain(Act.Chow, Options(board, 3)); // player 4 has 3c 4c too, but isn't next
        Declare(board, 1, Act.Chow, T("3c"));
        Assert.Equal(PlayerAt(2), ToMove(board)); // player 3's pung is still to decide
        Declare(board, 2, Act.Pung, T("5c"));
        Assert.Equal(PlayerAt(2), ToMove(board));
        Assert.Equal(0, MeldCount(board, 1));
        Assert.Equal(1, MeldCount(board, 2));
    }

    [Fact]
    public void AWinOnADiscard_BeatsAPung_AndTheDiscarderPaysDouble()
    {
        var board = NewBoard();
        // O is ready on 5c (1d2d3d 4b5b6b 7c8c9c 9b9b9b 5c); player 3 could pung it.
        Arrange(board, [Ts("1d 2d 3d 4d 5d 6d 7d 8d 9d 1b 2b 3b N 5c"), Ts("1d 2d 3d 4b 5b 6b 7c 8c 9c 9b 9b 9b 5c"), Ts("5c 5c 1c 1c 7b 8b Gd 4b 5b 6b 9c 2d 2d"), Ts("2c 3c 6c 7c 8c 2b 3b 4b 5b 6b 7b 8b 9d")],
            turn: 0, drawn: T("5c"), wall: Ts("1d 1d 1d"), dealer: 3);
        Discard(board, 0, "5c");
        Assert.Contains(Act.Win, Options(board, 1));
        Declare(board, 1, Act.Win);
        Assert.Equal(PlayerAt(2), ToMove(board));
        var before = board.Clone();
        Declare(board, 2, Act.Pung, T("5c"));
        Assert.Equal(Stage.Deal, StageOf(board));
        Assert.Equal(2, board.GetCount(WinnerCell)); // O
        // The move list names seats by the winds they had (player 4 dealt, so O was West); the prompt uses names.
        string move = _rules.Describe(before, board, ActFrom + (int)Act.Pung * 100 + T("5c"), DiscardSpot, PlayerAt(2))!;
        Assert.Contains("West claims the 5 characters: Mahjong!", move);
        Assert.Contains("West won with 2 faan", move);
        string prompt = _rules.DescribePhase(board, ToMove(board), p => p == Player.O ? "AXIOM" : p == Player.X ? "Player" : $"#{p}")!;
        Assert.Contains("AXIOM won with 2 faan", prompt);
        Assert.Contains("Player pays 8", prompt);
        Assert.Contains("Scores: Player -8 · AXIOM 16 · ", prompt);
        Assert.DoesNotContain("player 3", prompt);
        // Concealed hand 1 + no flowers 1 = 2 faan, 4 points: X pays 8, the others 4 each.
        Assert.Equal(2, board.GetCount(FaanCell));
        Assert.Equal(16, Score(board, 1));
        Assert.Equal(-8, Score(board, 0));
        Assert.Equal(-4, Score(board, 2));
        Assert.Equal(-4, Score(board, 3));
        Assert.Equal(0, Dealer(board)); // the deal passed from player 4 to X
        Assert.Contains("O won with 2 faan", HandText(board, SeatName));
    }

    [Fact]
    public void AWonHand_IsDescribedWithTheWindsItWasPlayedUnder_AfterTheDealPassesOn()
    {
        var board = NewBoard();
        // Player 4 deals, so O sits West and is ready on 5c with a pung of West.
        Arrange(board, [Ts("1d 2d 3d 4d 5d 6d 7d 8d 9d 1b 2b 3b N 5c"), Ts("W W W 4b 5b 6b 7c 8c 9c 9b 9b 9b 5c"), Ts("1c 1c 2c 2c 7b 8b Gd 4b 5b 6b 9c 2d 2d"), Ts("2c 3c 6c 7c 8c 2b 3b 4b 5b 6b 7b 8b 9d")],
            turn: 0, drawn: T("5c"), wall: Ts("1d 1d 1d"), dealer: 3);
        Discard(board, 0, "5c");
        Declare(board, 1, Act.Win);
        Assert.Equal(Stage.Deal, StageOf(board));
        Assert.Equal(0, Dealer(board)); // O now sits South, but the hand was won as West
        Assert.Equal(3, board.GetCount(FaanCell));
        string text = HandText(board, SeatName);
        Assert.Contains("O won with 3 faan", text);
        Assert.Equal(14, Hand(board, 1).Count); // the winning hand is laid open, every tile still on show
        Assert.Contains("pung of the seat's own wind (West) 1", text);
    }

    [Fact]
    public void ASelfDrawnWin_IsPaidDoubleByEveryone()
    {
        var board = NewBoard();
        Arrange(board, [Ts("1d 2d 3d 4b 5b 6b 7c 8c 9c 9b 9b 9b 5c 5c"), Ts("1c 1c 4c 5c 7c 8c E E S S 9b 9c 9c"), Ts("2c 3c 6c 6c 7b 8b Gd Gd 4b 5b 6b 9c Rd"), Ts("2c 3c 6c 7c 8c 2b 3b 4b 5b 6b 7b 8b 9d")],
            turn: 0, drawn: T("5c"), wall: Ts("1d 1d 1d"));
        Assert.Contains(Act.SelfWin, Options(board, 0));
        Declare(board, 0, Act.SelfWin);
        // Self-drawn 1 + concealed 1 + no flowers 1 = 3 faan, 8 points: 16 from each.
        Assert.Equal(3, board.GetCount(FaanCell));
        Assert.Equal(48, Score(board, 0));
        Assert.All(Enumerable.Range(1, 3), s => Assert.Equal(-16, Score(board, s)));
        Assert.Equal(0, Dealer(board)); // the dealer won, so deals again
        // The winning hand is laid open: its tiles belong to no one.
        Assert.Equal(Player.None, board[HandCell(0, 0)]);
    }

    [Fact]
    public void AConcealedKong_DrawsAReplacementFromTheBackOfTheWall()
    {
        var board = NewBoard();
        Arrange(board, [Ts("1d 1d 1d 1d 2b 3b 4b 7c 8c 9c E E S W"), Ts("1c 1c 4c 5c 7c 8c E S S N 9b 9b 9c"), Ts("2c 3c 6c 6c 7b 8b Gd Gd 4b 5b 6b 9c Rd"), Ts("2c 3c 6c 7c 8c 2b 3b 4b 5b 6b 7b 8b 9d")],
            turn: 0, drawn: T("1d"), wall: Ts("5c 6c 7c Gd"));
        Assert.Contains(Act.ConcealedKong, Options(board, 0));
        Declare(board, 0, Act.ConcealedKong, T("1d"));
        Assert.True(Melds(board, 0)[0].Concealed);
        Assert.Equal(4, Melds(board, 0)[0].Tiles.Count);
        Assert.Contains(T("Gd"), Hand(board, 0)); // from the back
        Assert.Equal(11, Hand(board, 0).Count);
        Assert.Equal(1, board.GetCount(KongDrawCell));
        Assert.Equal(3, WallLeft(board));
    }

    [Fact]
    public void Scoring_CountsFlushesDragonsWindsAndLimitHands()
    {
        var board = NewBoard();
        // A full flush in dots, self-drawn and concealed: 7 + 1 + 1 + 1 (no flowers) = 10.
        Arrange(board, [Ts("1d 1d 1d 2d 3d 4d 5d 6d 7d 8d 8d 8d 9d 9d"), Ts("1c"), Ts("2c"), Ts("3c")], turn: 0, drawn: T("9d"));
        Assert.Equal(10, Faan(board, 0, selfDrawn: true, T("9d")).Faan);

        // Small three dragons (5), with pungs on the table, won on a discard: 5 + 1 (no flowers).
        Arrange(board, [Ts("2b 3b 4b Wd Wd"), Ts("1c"), Ts("2c"), Ts("3c")], turn: 1,
            melds: [[Ts("Rd Rd Rd"), Ts("Gd Gd Gd"), Ts("5c 6c 7c")], [], [], []]);
        var (faan, items) = Faan(board, 0, selfDrawn: false, T("Wd"));
        Assert.Equal(6, faan);
        Assert.Contains(items, i => i.What == "small three dragons");

        // East's pung of East in the East round counts twice.
        Arrange(board, [Ts("2b 3b 4b 6c 6c"), Ts("1c"), Ts("2c"), Ts("3c")], turn: 1,
            melds: [[Ts("E E E"), Ts("1d 2d 3d"), Ts("5c 6c 7c")], [], [], []]);
        Assert.Equal(3, Faan(board, 0, selfDrawn: false, T("6c")).Faan);

        // The thirteen orphans is a limit hand.
        Arrange(board, [Ts("1d 9d 1b 9b 1c 9c E S W N Rd Gd Wd Wd"), Ts("1c"), Ts("2c"), Ts("3c")], turn: 0, drawn: T("Wd"));
        Assert.Equal(Limit, Faan(board, 0, selfDrawn: true, T("Wd")).Faan);
        Assert.Equal(256, PointsFor(Limit));
    }

    [Fact]
    public void WhenTheWallRunsOut_TheHandIsDrawn_AndTheDealerKeepsTheDeal()
    {
        var board = NewBoard();
        Arrange(board, [Ts("1d 2d 3d 4d 5d 6d 7d 8d 9d 1b 2b 3b N W"), Ts("1c 1c 4c 5c 7c 8c E E S S 9b 9b 9c"), Ts("2c 3c 6c 6c 7b 8b Gd Gd 4b 5b 6b 9c 9c"), Ts("2c 3c 6c 7c 8c 2b 3b 4b 5b 6b 7b 8b 9d")],
            turn: 0, drawn: T("W"), wall: [], dealer: 2);
        Discard(board, 0, "W");
        Assert.Equal(Stage.Deal, StageOf(board));
        Assert.Equal((int)Ending.WallEmpty, board.GetCount(EndCell));
        Assert.Equal(2, Dealer(board));
        Assert.All(Enumerable.Range(0, Seats), s => Assert.Equal(0, Score(board, s)));
    }

    [Fact]
    public void TheGameEnds_WhenTheDealHasGoneRoundOnce_AndTheHighestScoreWins()
    {
        var board = NewBoard();
        _rules.InitializeBoard(board);
        Arrange(board, [Ts("1d 2d 3d 4b 5b 6b 7c 8c 9c 9b 9b 9b 5c 5c"), Ts("1c"), Ts("2c"), Ts("3c")], turn: 0, drawn: T("5c"), dealer: 3);
        board.SetCount(DealsCell, 3);
        Declare(board, 0, Act.SelfWin);
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board));
        Assert.Empty(_rules.GetAvailableMoves(board, ToMove(board)));
        Assert.StartsWith("Final scores: X 48", _rules.DescribeResult(board, p => p.ToString()));
    }

    [Fact]
    public void TheWall_TheTileJustDrawn_AndOtherHands_AreSecret()
    {
        var board = NewBoard();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 5, DiscardSpot, Player.X);
        Assert.True(IsSecret(WallStart + 100));
        Assert.True(IsSecret(LastDrawCell));
        Assert.True(IsSecret(ClaimStart + 2));
        Assert.False(IsSecret(WallCell));
        Assert.True(PieceVisibility.IsVisible(GameType.Mahjong, HandCell(0, 0), Player.X, PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X, Player.X));
        Assert.False(PieceVisibility.IsVisible(GameType.Mahjong, HandCell(1, 0), Player.O, PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X, Player.X));
        Assert.True(PieceVisibility.IsVisible(GameType.Mahjong, DiscardCell(1, 0), Player.O, PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X, Player.X));
        Assert.True(PieceVisibility.HidesInformation(GameType.Mahjong));
    }

    [Fact]
    public void TheComputer_TakesAWinWhenItCan_AndDiscardsTowardsReady()
    {
        var board = NewBoard();
        Arrange(board, [Ts("1d 2d 3d 4b 5b 6b 7c 8c 9c 9b 9b 9b 5c 5c"), Ts("1c"), Ts("2c"), Ts("3c")], turn: 0, drawn: T("5c"));
        int move = _rules.ChooseAiMove(board, Player.X, Difficulty.Medium)!.Value;
        Assert.Equal(ActFrom + (int)Act.SelfWin * 100 + 99, move / 10000 - 1);

        // One tile from ready with a lone North: it throws the North.
        Arrange(board, [Ts("1d 2d 3d 4b 5b 6b 7c 8c 9c 9b 9b 5c 5c N"), Ts("1c"), Ts("2c"), Ts("3c")], turn: 0, drawn: T("N"));
        move = _rules.ChooseAiMove(board, Player.X, Difficulty.Medium)!.Value;
        Assert.Equal(T("N") + 1, board.GetCount(move / 10000 - 1));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void ComputerPlayers_FinishAWholeRound(Difficulty difficulty)
    {
        var rules = new MahjongRules(new Random(7));
        var board = NewBoard();
        rules.InitializeBoard(board);
        int moves = 0;
        while (rules.CheckResult(board) == GameResult.InProgress)
        {
            var player = ToMove(board);
            int move = rules.ChooseAiMove(board, player, difficulty)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, player);
            Assert.True(++moves < 20000);
        }
        Assert.Equal(0, Enumerable.Range(0, Seats).Sum(s => Score(board, s))); // every point paid went to someone
    }

    // ── Extra hands ─────────────────────────────────────────────────

    /// <summary>Seat 0 holds a pung of 5 dots on the table and draws the fourth; seat 2 waits on it.</summary>
    private static Board KongToRob(int variant)
    {
        var board = NewBoard(variant);
        Arrange(board, [Ts("5d 1b 2b 3b 7c 8c 9c E E S S"), Ts("1c 1c 4c 5c 7c 8c W W 9b 9b 9c 2c 2c"), Ts("4d 6d 1c 2c 3c 4b 5b 6b 7b 8b 9b N N"), Ts("2c 3c 6c 7c 8c 2b 3b 4b 7b 7b 9b 9b 9d")],
            turn: 0, drawn: T("5d"), wall: Ts("Gd Gd Gd Gd"), melds: [[Ts("5d 5d 5d")], [], [], []], dealer: 3);
        return board;
    }

    [Fact]
    public void AKongCanBeRobbed_OnlyWithTheExtraRules()
    {
        var plain = KongToRob(0);
        Declare(plain, 0, Act.AddedKong, T("5d"));
        Assert.Equal((Stage.Discard, Player.X), (StageOf(plain), ToMove(plain)));

        var board = KongToRob(2);
        Declare(board, 0, Act.AddedKong, T("5d"));
        Assert.Equal((Stage.Claim, PlayerAt(2)), (StageOf(board), ToMove(board)));
        Assert.Equal([Act.Win, Act.Pass], Options(board, 2));
        var before = board.Clone();
        Declare(board, 2, Act.Win);
        Assert.Equal(3, board.GetCount(WinnerCell));
        Assert.Equal(1, board.GetCount(PayerCell));
        Assert.Equal(3, Melds(board, 0).Single().Tiles.Count); // the tile is gone from the kong
        Assert.Contains(Faan(board, 2, false, T("5d")).Items, i => i.What == "robbing the kong");
        Assert.Contains("robs the kong", _rules.Describe(before, board, ActFrom + (int)Act.Win * 100 + 99, DiscardSpot, PlayerAt(2)));
        Assert.Equal(0, Enumerable.Range(0, Seats).Sum(s => Score(board, s)));
        Assert.Equal(-2 * PointsFor(board.GetCount(FaanCell)), Score(board, 0));
        Assert.Equal(-2 * PointsFor(board.GetCount(FaanCell)), Score(board, 3)); // single, doubled for the dealer
        Assert.Equal(-PointsFor(board.GetCount(FaanCell)), Score(board, 1));
    }

    [Fact]
    public void AKongNobodyRobs_GoesOn()
    {
        var board = KongToRob(2);
        Declare(board, 0, Act.AddedKong, T("5d"));
        Declare(board, 2, Act.Pass);
        Assert.Equal((Stage.Discard, Player.X), (StageOf(board), ToMove(board)));
        Assert.Equal(4, Melds(board, 0).Single().Tiles.Count);
        Assert.Equal(T("Gd") + 1, board.GetCount(LastDrawCell)); // the replacement tile
        Assert.Equal(0, board.GetCount(RobCell));
    }

    [Theory]
    [InlineData("1d 1d 4d 4d 7b 7b 9b 9b 2c 2c E E Rd Rd", "seven pairs", 4)]
    [InlineData("1d 1d 1d 2d 3d 4d 5d 6d 7d 8d 9d 9d 9d 5d", "nine gates", 13)]
    [InlineData("1d 1d 1d 9d 9d 9d 1b 1b 1b 9c 9c 9c 9b 9b", "all ones and nines", 13)]
    [InlineData("2d 2d 2d 5d 5d 5d 8b 8b 8b 3c 3c 3c 6c 6c", "four concealed pungs", 13)]
    public void ExtraHands_Score_AndWinOnlyWithTheExtraRules(string tiles, string what, int faan)
    {
        foreach (int variant in new[] { 0, 2 })
        {
            var board = NewBoard(variant);
            var none = Ts("1c 4c 7c 2b 5b 8b 3d 6d E S W N Gd");
            Arrange(board, [Ts(tiles), none, none, none], turn: 0, drawn: Ts(tiles)[^1], dealer: 1);
            var items = Faan(board, 0, true, Ts(tiles)[^1]).Items;
            if (variant == 2) Assert.Contains((what, faan), items);
            else Assert.DoesNotContain(items, i => i.What == what);
            if (what == "seven pairs") Assert.Equal(variant == 2, Options(board, 0).Contains(Act.SelfWin));
        }
    }

    [Fact]
    public void FourPungs_FinishedByADiscard_ArentConcealed()
    {
        var board = NewBoard(2);
        var none = Ts("1c 4c 7c 2b 5b 8b 3d 6d E S W N Gd");
        Arrange(board, [Ts("2d 2d 2d 5d 5d 5d 8b 8b 8b 3c 3c 3c 6c 6c"), none, none, none], turn: 0, drawn: T("6c"), dealer: 1);
        Assert.DoesNotContain(Faan(board, 0, false, T("3c")).Items, i => i.What == "four concealed pungs");
        Assert.Contains(Faan(board, 0, false, T("6c")).Items, i => i.What == "four concealed pungs");
    }

    [Fact]
    public void ExtraHands_ComputersPlayARoundThrough()
    {
        var board = NewBoard(2);
        var rules = new MahjongRules(new Random(4));
        rules.InitializeBoard(board);
        int moves = 0;
        while (rules.CheckResult(board) == GameResult.InProgress && moves++ < 6000)
        {
            var p = ToMove(board);
            int m = rules.ChooseAiMove(board, p, Difficulty.Medium)!.Value;
            var before = board.Clone();
            rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
            Assert.NotNull(rules.Describe(before, board, m / 10000 - 1, m % 10000, p));
            Assert.Equal(0, Enumerable.Range(0, Seats).Sum(s => Score(board, s)));
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
    }

    // ── Flower wins and the dealer's streak ─────────────────────────

    /// <summary>Seat 0 (not the dealer) has <paramref name="flowers"/> flowers and seasons, and will draw another when seat 3 discards.</summary>
    private Board FlowersFor(int variant, int flowers)
    {
        var board = NewBoard(variant);
        Arrange(board, [Ts("1d 4d 7d 1b 4b 7b 2c 5c 8c E S W N"), Ts("1d 4d 7d 1b 4b 7b 2c 5c 8c E S W N"), Ts("1d 4d 7d 1b 4b 7b 2c 5c 8c E S W N"), Ts("2d 5d 8d 2b 5b 8b 3c 6c 9c Rd Gd Rd Gd 9d")],
            turn: 3, drawn: T("9d"), wall: [MahjongTile.FirstFlower + flowers, .. Ts("9b 9b 9b 9b 9b 9b 3b")], dealer: 1);
        for (int k = 0; k < flowers; k++)
        {
            board.MakeMove(FlowerCell(0, k), Player.X, PieceType.Pawn);
            board.SetCount(FlowerCell(0, k), MahjongTile.FirstFlower + k + 1);
        }
        _rules.ExecuteMove(board, CellOf(board, 3, "9d"), DiscardSpot, PlayerAt(3));
        return board;
    }

    [Fact]
    public void SevenFlowers_MayWinOnTheSpot_OnlyInTheFlowerRules()
    {
        Assert.DoesNotContain(Act.FlowerWin, Options(FlowersFor(2, 6), 0));
        var board = FlowersFor(4, 6);
        Assert.Equal([Act.FlowerWin], Options(board, 0));
        var before = board.Clone();
        int code = ActFrom + (int)Act.FlowerWin * 100 + 99;
        _rules.ExecuteMove(board, code, DiscardSpot, Player.X);
        Assert.Equal((1, 3), (board.GetCount(WinnerCell), board.GetCount(FaanCell)));
        Assert.Equal(-2 * PointsFor(3), Score(board, 2));
        Assert.Equal(-4 * PointsFor(3), Score(board, 1)); // the dealer pays double
        Assert.Equal(0, Enumerable.Range(0, Seats).Sum(s => Score(board, s)));
        Assert.Contains("seven flowers and seasons 3", _rules.Describe(before, board, code, DiscardSpot, Player.X));
    }

    [Fact]
    public void PlayingOn_LosesTheSevenFlowerWin_ButTheEighthOffersTheLimit()
    {
        var board = FlowersFor(4, 6);
        _rules.ExecuteMove(board, CellOf(board, 0, "N"), DiscardSpot, Player.X);
        var again = board.Clone();
        again.SetCount(StageCell, (int)Stage.Discard);
        again.SetCount(LastDrawCell, 1);
        Assert.DoesNotContain(Act.FlowerWin, Options(again, 0));
        again.MakeMove(FlowerCell(0, 7), Player.X, PieceType.Pawn);
        again.SetCount(FlowerCell(0, 7), MahjongTile.FirstFlower + 8);
        Assert.Contains(Act.FlowerWin, Options(again, 0));

        var all = FlowersFor(4, 7);
        Assert.Equal(ActFrom + (int)Act.FlowerWin * 100 + 99, _rules.ChooseAiMove(all, Player.X, Difficulty.Medium)!.Value / 10000 - 1);
        Declare(all, 0, Act.FlowerWin);
        Assert.Equal(Limit, all.GetCount(FaanCell));
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(4, 0)]
    [InlineData(4, 2)]
    public void ADealerWhoKeepsTheDeal_WinsAShareMoreEachTime(int variant, int kept)
    {
        var board = NewBoard(variant);
        Arrange(board, [Ts("1d 2d 3d 4d 5d 6d 1b 2b 3b 7c 8c 9c E E"), Ts("1d 4d 7d 1b 4b 7b 2c 5c 8c E S W N"), Ts("1d 4d 7d 1b 4b 7b 2c 5c 8c E S W N"), Ts("1d 4d 7d 1b 4b 7b 2c 5c 8c S S W N")], turn: 0, drawn: T("E"), dealer: 0);
        board.SetCount(StreakCell, kept);
        Declare(board, 0, Act.SelfWin);
        int basic = 2 * PointsFor(board.GetCount(FaanCell));
        Assert.Equal(-basic * (variant == 4 ? 2 + kept : 2), Score(board, 1));
        Assert.Equal(kept + 1, board.GetCount(StreakCell));
        Assert.Equal(variant == 4 ? kept + 1 : 0, Streak(board));
    }

    [Fact]
    public void AllFourFlowers_AreWorthTwo_InsteadOfTheSeatsOwn()
    {
        var hand = Ts("1d 2d 3d 4d 5d 6d 1b 2b 3b 7c 8c 9c E E");
        int Flower(int variant)
        {
            var board = NewBoard(variant);
            Arrange(board, [hand, [], [], []], turn: 0, drawn: T("E"), dealer: 0);
            for (int k = 0; k < 4; k++) { board.MakeMove(FlowerCell(0, k), Player.X, PieceType.Pawn); board.SetCount(FlowerCell(0, k), MahjongTile.FirstFlower + k + 1); }
            return Faan(board, 0, true, T("E")).Faan;
        }
        Assert.Equal(Flower(2) + 1, Flower(4));
    }

    [Fact]
    public void TheFlowerGame_PlaysToTheEnd_AndEveryPointGoesToSomeone()
    {
        for (int seed = 0; seed < 6; seed++)
        {
            var rules = new MahjongRules(new Random(seed));
            var board = NewBoard(4);
            rules.InitializeBoard(board);
            for (int moves = 0; rules.CheckResult(board) == GameResult.InProgress; moves++)
            {
                Assert.True(moves < 20000);
                var p = ToMove(board);
                int m = rules.ChooseAiMove(board, p, Difficulty.Medium)!.Value;
                var before = board.Clone();
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
                Assert.NotNull(rules.Describe(before, board, m / 10000 - 1, m % 10000, p));
            }
            Assert.Equal(0, Enumerable.Range(0, Seats).Sum(s => Score(board, s)));
        }
    }
}
