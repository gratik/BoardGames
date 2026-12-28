using System;
using System.Linq;
using L = BoardGames.App.Core.Services.LiarsDiceRules;

namespace BoardGames.Tests.Core;

/// <summary>Liar's Dice: shaking, bidding higher, calling, losing dice, wild ones, what's hidden and the computer.</summary>
public class LiarsDiceTests
{
    private static (L Rules, Board Board) NewGame(int players = 2, int variant = 0, int seed = 1)
    {
        var rules = new L(new Random(seed));
        var board = new Board(new BoardConfiguration(L.Size, 3) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static void Shake(L rules, Board board, Player p, int seed = 7) =>
        rules.ExecuteMove(board, L.ShakeFrom + seed, L.CupCell(p), p);

    /// <summary>Sets a player's dice to these faces.</summary>
    private static void Dice(Board board, Player p, params int[] faces)
    {
        for (int k = 0; k < L.DicePerPlayer; k++)
            if (k < faces.Length) { board.MakeMove(L.DieCell(p, k), p, PieceType.Hit); board.SetCount(L.DieCell(p, k), faces[k]); }
            else board.UndoMove(L.DieCell(p, k));
    }

    private static int Pad(Board board, int quantity, int face) =>
        Enumerable.Range(0, L.PadRows).Select(r => L.PadCell(r, face)).Single(c => L.PadQuantity(board, c) == quantity);

    private static void BidOn(L rules, Board board, Player p, int q, int f) => rules.ExecuteMove(board, -1, Pad(board, q, f), p);

    [Fact]
    public void Start_FiveDiceEach_ShakeFirst()
    {
        var (rules, board) = NewGame(players: 3);
        Assert.Equal(15, L.TotalDice(board));
        Assert.Equal(L.Phase.Shake, L.PhaseOf(board));
        Assert.Equal([L.CupCell(Player.X)], rules.GetValidDestinations(board, -1, Player.X));
        Assert.Single(rules.GetActions(board, Player.X));
        Shake(rules, board, Player.X);
        Assert.Equal(L.Phase.Bidding, L.PhaseOf(board));
        Assert.All(new[] { Player.X, Player.O, Player.P3 }, p => Assert.Equal(5, L.DiceOf(board, p).Count));
    }

    [Fact]
    public void ShakingIsRepeatable()
    {
        var (r1, b1) = NewGame();
        var (r2, b2) = NewGame(seed: 99);
        Shake(r1, b1, Player.X, 1234);
        Shake(r2, b2, Player.X, 1234);
        Assert.Equal(L.DiceOf(b1, Player.O), L.DiceOf(b2, Player.O));
    }

    [Fact]
    public void BidsMustGoHigher()
    {
        var (rules, board) = NewGame();
        Shake(rules, board, Player.X);
        // Opening: any quantity from one, no 1s with wild ones.
        Assert.Equal(0, L.PadQuantity(board, L.PadCell(0, 1)));
        Assert.Equal(1, L.PadQuantity(board, L.PadCell(0, 4)));
        Assert.Empty(rules.GetActions(board, Player.X)); // nothing to call yet
        BidOn(rules, board, Player.X, 3, 4);
        Assert.Equal(Player.O, L.ToAct(board));
        Assert.Equal((3, 4), L.Bid(board));
        Assert.Equal(3, L.PadQuantity(board, L.PadCell(0, 5))); // same number of a higher face
        Assert.Equal(4, L.PadQuantity(board, L.PadCell(0, 4))); // or more of the same or a lower face
        Assert.Equal(4, L.PadQuantity(board, L.PadCell(0, 2)));
        Assert.Contains(rules.GetActions(board, Player.O), a => a.From == L.LiarFrom);
    }

    [Fact]
    public void NoWildOnes_OnesCanBeBid()
    {
        var (rules, board) = NewGame(variant: 1);
        Shake(rules, board, Player.X);
        Assert.Equal(1, L.PadQuantity(board, L.PadCell(0, 1)));
    }

    [Fact]
    public void CallingAnHonestBid_CallerLosesADie()
    {
        var (rules, board) = NewGame();
        Shake(rules, board, Player.X);
        Dice(board, Player.X, 4, 4, 2, 3, 6);
        Dice(board, Player.O, 1, 5, 5, 6, 2);
        BidOn(rules, board, Player.X, 3, 4); // two 4s and a wild 1
        var before = board.Clone();
        rules.ExecuteMove(board, L.LiarFrom, L.BidCell, Player.O);
        Assert.Equal(4, L.DiceLeft(board, Player.O));
        Assert.Equal(5, L.DiceLeft(board, Player.X));
        Assert.Equal(3, board.GetCount(L.CallCell));
        Assert.Equal(L.Phase.Revealed, L.PhaseOf(board));
        Assert.Equal(Player.O, L.ToAct(board)); // the loser starts the next round
        Assert.Equal("Called liar on three 4s: there were 3, lost a die", rules.Describe(before, board, L.LiarFrom, L.BidCell, Player.O));
        Shake(rules, board, Player.O);
        Assert.Equal(4, L.DiceOf(board, Player.O).Count);
        Assert.Equal(Player.None, L.Bidder(board));
    }

    [Fact]
    public void CallingABluff_BidderLosesADie()
    {
        var (rules, board) = NewGame(variant: 1);
        Shake(rules, board, Player.X);
        Dice(board, Player.X, 4, 4, 2, 3, 6);
        Dice(board, Player.O, 1, 5, 5, 6, 2);
        BidOn(rules, board, Player.X, 3, 4); // only two 4s: the 1 isn't wild
        rules.ExecuteMove(board, L.LiarFrom, L.BidCell, Player.O);
        Assert.Equal(4, L.DiceLeft(board, Player.X));
        Assert.Equal(Player.X, L.ToAct(board));
    }

    [Fact]
    public void LastDiceLost_PlayerIsOut_LastOneWins()
    {
        var (rules, board) = NewGame(players: 3);
        Shake(rules, board, Player.X);
        board.SetCount(L.CupCell(Player.O), 1);
        Dice(board, Player.O, 2);
        Dice(board, Player.X, 3, 3, 3, 3, 3);
        Dice(board, Player.P3, 3, 3, 3, 3, 3);
        BidOn(rules, board, Player.X, 2, 6);
        rules.ExecuteMove(board, L.LiarFrom, L.BidCell, Player.O); // there are none: X loses
        BidOnAfterShake(rules, board);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));

        // O, with one die, bids on it and is called wrongly: P3 loses. Then O bluffs and loses its last die.
        var (r2, b2) = NewGame(players: 2);
        Shake(r2, b2, Player.X);
        b2.SetCount(L.CupCell(Player.O), 1);
        Dice(b2, Player.O, 2);
        Dice(b2, Player.X, 3, 3, 3, 3, 3);
        BidOn(r2, b2, Player.X, 3, 3);
        r2.ExecuteMove(b2, L.LiarFrom, L.BidCell, Player.O); // three 3s are there: O loses its last die
        Assert.Equal(0, L.DiceLeft(b2, Player.O));
        Assert.Equal(Player.None, L.ToAct(b2));
        Assert.Equal(GameResult.XWins, r2.CheckResult(b2));
    }

    private static void BidOnAfterShake(L rules, Board board)
    {
        Assert.Equal(Player.X, L.ToAct(board));
        Shake(rules, board, Player.X);
        Assert.Equal(4, L.DiceOf(board, Player.X).Count);
        Assert.Single(L.DiceOf(board, Player.O));
    }

    [Fact]
    public void DiceAreHidden_UntilTheCupsComeUp()
    {
        var (rules, board) = NewGame();
        Shake(rules, board, Player.X);
        int theirs = L.DieCell(Player.O, 0), mine = L.DieCell(Player.X, 0);
        bool Visible(int cell) => PieceVisibility.IsVisible(GameType.LiarsDice, cell, board[cell], board.GetPiece(cell), GameResult.InProgress, GameMode.PvC, L.ToAct(board), Player.X);
        Assert.True(Visible(mine));
        Assert.False(Visible(theirs));
        Assert.True(PieceVisibility.HidesInformation(GameType.LiarsDice));
        BidOn(rules, board, Player.X, 1, 2);
        rules.ExecuteMove(board, L.LiarFrom, L.BidCell, Player.O);
        Assert.True(Visible(theirs));
    }

    [Fact]
    public void Chance_CountsOwnDiceAndOdds()
    {
        var (rules, board) = NewGame();
        Shake(rules, board, Player.X);
        Dice(board, Player.X, 4, 4, 1, 2, 3);
        Assert.Equal(1, L.Chance(board, Player.X, 3, 4, Difficulty.Medium)); // two 4s and a wild 1
        Assert.Equal(0, L.Chance(board, Player.X, 9, 4, Difficulty.Medium)); // only five hidden dice
        double p = L.Chance(board, Player.X, 4, 4, Difficulty.Medium); // one more among five, each 1 in 3
        Assert.Equal(1 - Math.Pow(2.0 / 3, 5), p, 6);
    }

    [Theory]
    [InlineData(2, Difficulty.Easy)]
    [InlineData(4, Difficulty.Medium)]
    [InlineData(6, Difficulty.Hard)]
    public void ComputerPlaysAGameThrough(int players, Difficulty difficulty)
    {
        var (rules, board) = NewGame(players, seed: players);
        int moves = 0;
        while (rules.CheckResult(board) == GameResult.InProgress && moves++ < 5000)
        {
            var p = L.ToAct(board);
            int code = rules.ChooseAiMove(board, p, difficulty)!.Value;
            rules.ExecuteMove(board, code / 10000 - 1, code % 10000, p);
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
        Assert.Single(L.Active(board));
    }

    [Fact]
    public async System.Threading.Tasks.Task TheHighestBidThereIs_CanStillBeCalled()
    {
        // The turn used to go back to the bidder, who could do nothing, and the game stopped.
        var engine = new GameEngine(Moq.Mock.Of<BoardGames.App.Core.Services.Interfaces.IAiPlayer>(), [new TicTacToeRules(), new L(new Random(1))], Microsoft.Extensions.Logging.Abstractions.NullLogger<GameEngine>.Instance);
        await engine.StartGame(GameType.LiarsDice, GameMode.PvP, Difficulty.Easy, new BoardConfiguration(L.Size, 3) { Players = 2 });
        await engine.HumanMove(L.ShakeFrom + 7, L.CupCell(Player.X));
        while (engine.GetValidDestinations(-1).OrderByDescending(c => L.PadQuantity(engine.Board, c)).ThenByDescending(L.PadFace).ToList() is [var top, ..])
        {
            var bidder = engine.CurrentPlayer;
            await engine.HumanMove(-1, top);
            Assert.NotEqual(bidder, engine.CurrentPlayer);
        }
        Assert.Equal((10, 6), L.Bid(engine.Board));
        Assert.Equal([L.LiarFrom], engine.GetAvailableMoves());
        await engine.HumanMove(L.LiarFrom, L.BidCell);
        Assert.Equal(L.Phase.Revealed, L.PhaseOf(engine.Board));
        Assert.Equal(9, L.TotalDice(engine.Board));
    }
}
