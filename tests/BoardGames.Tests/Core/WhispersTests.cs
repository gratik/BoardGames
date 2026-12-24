using System;
using System.Linq;
using W = BoardGames.App.Core.Services.WhispersRules;

namespace BoardGames.Tests.Core;

/// <summary>Whispers at Court: what each character does, who is told what, the end of a round and the computer.</summary>
public class WhispersTests
{
    private static (W Rules, Board Board) NewGame(int players = 2, int variant = 0, int seed = 7)
    {
        var rules = new W(new Random(1));
        var board = new Board(new BoardConfiguration(W.Size, W.Size) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, W.DealFrom + seed, board.CellCount - 1, Player.X);
        return (rules, board);
    }

    private static void Put(Board board, int cell, int card, Player p) { board.MakeMove(cell, p, PieceType.Pawn); board.SetCount(cell, card); }

    /// <summary>X to play, holding the first two of these; the others hold one each. The pack is all Pages unless said.</summary>
    private static (W Rules, Board Board) With(int hand, int drawn, int[] others, params int[] pack)
    {
        var (rules, board) = NewGame(others.Length + 1);
        foreach (var p in Enumerable.Range(1, 4).Select(k => (Player)k)) { board.UndoMove(W.HandCell(p, 0)); board.UndoMove(W.HandCell(p, 1)); }
        board.MakeMove(board.CellCount - 1, Player.X, PieceType.None);
        Put(board, W.HandCell(Player.X, 0), hand, Player.X);
        Put(board, W.HandCell(Player.X, 1), drawn, Player.X);
        for (int k = 0; k < others.Length; k++) Put(board, W.HandCell((Player)(k + 2), 0), others[k], (Player)(k + 2));
        int[] cards = pack.Length > 0 ? pack : [1, 1, 1, 1];
        for (int k = 0; k < cards.Length; k++) board.SetCount(W.Deck + k, cards[k]);
        board.SetCount(W.PackCell, cards.Length);
        return (rules, board);
    }

    private static int Play(W rules, Board board, int card, int target, int named = 0)
    {
        int from = Enumerable.Range(0, 2).Select(k => W.HandCell(Player.X, k)).First(c => board.GetCount(c) == card);
        rules.ExecuteMove(board, from, target < 0 ? W.CourtCell(card) : W.WonCell((Player)target), Player.X);
        if (named > 0) rules.ExecuteMove(board, -1, W.CourtCell(named), Player.X);
        return target < 0 ? 0 : board.GetCount(W.StateCell((Player)target));
    }

    [Theory, InlineData(2), InlineData(3), InlineData(4)]
    public void SixteenCards_OneEach_AndTheRestHidden(int players)
    {
        var (rules, board) = NewGame(players);
        Assert.Equal(16, W.HowMany.Sum());
        Assert.Equal(16 - players - 2 - (players == 2 ? 3 : 0), board.GetCount(W.PackCell));
        Assert.True(rules.IsSecret(W.AsideCell) && rules.IsSecret(W.Deck + 2));
        Assert.True(rules.IsPrivate(W.HandCell(Player.O, 0), PieceType.Pawn) && rules.IsPrivate(W.SeenCell(Player.X, Player.O), PieceType.Pawn));
        Assert.False(rules.IsPrivate(W.HandCell(Player.O, 0), PieceType.Queen)); // laid open at the end of a round
    }

    [Fact]
    public void ThePage_KnocksOutByNaming()
    {
        var (rules, board) = With(W.Page, W.Friar, [W.Envoy, W.Lady]);
        Assert.Equal(2, Play(rules, board, W.Page, 2, W.Envoy));
        Assert.Equal(W.Envoy, board.GetCount(W.PlayedCell(Player.O, 0)));
        Assert.Equal((Player)3, W.ToAct(board)); // the one knocked out is passed over

        (rules, board) = With(W.Page, W.Friar, [W.Envoy, W.Lady]);
        Assert.Equal(0, Play(rules, board, W.Page, 2, W.Heir));
        Assert.Equal(Player.O, W.ToAct(board));
    }

    [Fact]
    public void TheLady_ShowsACard_UntilItIsPlayed()
    {
        var (rules, board) = With(W.Lady, W.Friar, [W.Steward, W.Lady]);
        Play(rules, board, W.Lady, 2);
        Assert.Equal(W.Steward, board.GetCount(W.SeenCell(Player.X, Player.O)));
        Assert.Equal(0, board.GetCount(W.SeenCell((Player)3, Player.O)));
        rules.ExecuteMove(board, W.HandCell(Player.O, 0), W.WonCell(Player.O), Player.O); // the steward, on themselves
        Assert.Equal(0, board.GetCount(W.SeenCell(Player.X, Player.O)));
    }

    [Theory, InlineData(W.Steward, W.Lady, 2), InlineData(W.Lady, W.Steward, 1), InlineData(W.Lady, W.Lady, 0)]
    public void TheFencer_PutsOutTheLower(int mine, int theirs, int loser)
    {
        var (rules, board) = With(W.Fencer, mine, [theirs, W.Friar]);
        Play(rules, board, W.Fencer, 2);
        for (int p = 1; p <= 3; p++) Assert.Equal(p == loser ? 2 : 0, board.GetCount(W.StateCell((Player)p)));
        if (loser == 0) Assert.Equal(W.Lady, board.GetCount(W.SeenCell(Player.O, Player.X)));
    }

    [Fact]
    public void TheFriar_KeepsYouSafe_AndTheDuchessMustGo()
    {
        var (rules, board) = With(W.Friar, W.Lady, [W.Lady, W.Lady]);
        Play(rules, board, W.Friar, -1);
        Assert.DoesNotContain(W.WonCell(Player.X), rules.GetValidDestinations(board, W.HandCell(Player.O, 0), Player.O));

        (rules, board) = With(W.Duchess, W.Envoy, [W.Lady]);
        Assert.Empty(rules.GetValidDestinations(board, W.HandCell(Player.X, 1), Player.X));
        Assert.Equal([W.CourtCell(W.Duchess)], rules.GetValidDestinations(board, W.HandCell(Player.X, 0), Player.X));
    }

    [Fact]
    public void TheSteward_ThrowsTheHeirOut_AndTheEnvoySwaps()
    {
        var (rules, board) = With(W.Steward, W.Friar, [W.Heir, W.Lady]);
        Assert.Equal(2, Play(rules, board, W.Steward, 2));

        (rules, board) = With(W.Envoy, W.Page, [W.Heir, W.Lady]);
        Play(rules, board, W.Envoy, 2);
        Assert.Equal((W.Heir, W.Page), (board.GetCount(W.HandCell(Player.X, 0)), board.GetCount(W.HandCell(Player.O, 0))));
        Assert.Equal(W.Heir, board.GetCount(W.SeenCell(Player.O, Player.X)));
    }

    [Fact]
    public void WhenThePackRunsOut_TheHighestCardWins_AndEveryoneSeesIt()
    {
        var (rules, board) = With(W.Friar, W.Envoy, [W.Steward], W.Lady);
        board.SetCount(W.PackCell, 0);
        Play(rules, board, W.Friar, -1);
        Assert.Equal(1, rules.ScoreOf(board, Player.X));
        Assert.Equal(PieceType.Queen, board.GetPiece(W.HandCell(Player.O, 0)));
        Assert.Equal(Player.X, W.ToAct(board));
        rules.ExecuteMove(board, W.NextFrom + 5, 0, Player.X);
        Assert.Equal(16 - 7, board.GetCount(W.PackCell));
        Assert.Equal(1, rules.ScoreOf(board, Player.X));
    }

    [Theory, InlineData(2, 1, Difficulty.Medium), InlineData(3, 0, Difficulty.Easy), InlineData(4, 1, Difficulty.Medium), InlineData(4, 0, Difficulty.Hard)]
    public void TheComputersPlayAWholeGame(int players, int variant, Difficulty level)
    {
        var (rules, board) = NewGame(players, variant);
        for (int k = 0; k < 3000 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            var p = W.ToAct(board);
            int move = rules.ChooseAiMove(board, p, level)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
        Assert.Equal(rules.Goal(board), Enumerable.Range(1, players).Max(p => rules.ScoreOf(board, (Player)p)), 1.0);
    }
}
