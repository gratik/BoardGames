using BoardGames.App.Components.Game.Rendering;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Cards;
using BoardGames.App.Core.Services.Strategies;
using Microsoft.Extensions.Logging;
using Moq;
using static BoardGames.Tests.Core.Cards.CardTestKit;
using static BoardGames.App.Core.Services.Cards.MusRules;

namespace BoardGames.Tests.Core.Cards;

public class MusRulesTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private readonly MusRules rules = new(new Random(312));
    private CardTable Deal() => Read(Dealt(rules, 4));

    private void Play(CardTable t, params int[] codes)
    {
        foreach (int c in codes)
        {
            Assert.Contains(c, rules.Moves(t));
            rules.Play(t, c);
        }
    }

    private static MusRules.Hand H(string text)
    {
        var h = CardTestKit.Pack(text);
        return Evaluate(h[0], h[1], h[2], h[3]);
    }

    [Fact]
    public void Comparisons()
    {
        Assert.Equal(H("AS KS QH JH"), H("2C 3D QS JS"));
        Assert.True(H("3S 4D 4C 4H").High > H("QS QH QC QD").High);
        Assert.True(H("AS 7H 6H KD").Low > H("2C 7C 7D KC").Low);
        Assert.Equal(H("7S 7D 6D 5S").Pair, H("7S 7D KS AD").Pair);
        Assert.True(H("AS AC 2D 5S").Pair > H("3S KS QD JS").Pair);
        Assert.True(H("AS 2D 4C 4D").Pair > H("3S KS 3D JS").Pair);
        Assert.True(H("KS KD 3S 3H").Pair > H("3S KS QH QD").Pair);
        Assert.True(H("KS KD AS AD").Pair > H("QS QD QH QC").Pair);
        Assert.Equal(3, H("AS AC 2H 2D").Bonus(Lance.Pares));
        int[] totals = [31,32,40,37,36,35,34,33];
        Assert.Equal(totals, totals.OrderByDescending(n => new MusRules.Hand(0,0,0,n).Key(Lance.Juego)));
        Assert.Equal(0, H("KS QS 6S 4S").Key(Lance.Juego));
        Assert.Equal(30, H("KS QS 6S 4S").Key(Lance.Punto));
        Assert.Equal(3, H("KS QS JS AS").Bonus(Lance.Juego));
    }

    [Fact]
    public void ManoBreaksTiesAndBonusesCountBothPartners()
    {
        var t = Deal();
        SetHands(t, "KS 3S JS AS", "KH 3H JH AH", "KD 3D JD AD", "KC 3C JC AC");
        Play(t, Cut);
        for (int i = 0; i < 4; i++)
        {
            if (i >= 2) Play(t, Yes, Yes, Yes, Yes);
            Play(t, Pass, Pass, Pass, Pass);
        }
        Assert.Equal((0,10,15), (t.Score(0),t.Score(1),t.Open));
    }

    [Fact]
    public void DeclarationsSkipAndPunto()
    {
        var t = Deal();
        SetHands(t, "AS 2S 4S 5S", "AH 4H 5H 6H", "AD 2D 4D 5D", "AC 4C 5C 7C");
        Play(t, Cut, Pass, Pass, Pass, Pass, Pass, Pass, Pass, Pass);
        Assert.Equal([No], rules.Moves(t));
        Play(t, No, Yes, No, Yes);
        Assert.Equal(Lance.Juego, Round(t));
        Play(t, No, No, No, No);
        Assert.Equal(Lance.Punto, Round(t));
        Play(t, Two, See);
        Assert.Equal((3,4), (t.Score(0), t.Score(1)));
    }

    [Theory]
    [InlineData(Two, Five, 2)]
    [InlineData(Five, Two, 5)]
    [InlineData(Five, Ordago, 5)]
    public void RaiseAndPartnerOverrule(int first, int raise, int paid)
    {
        var t = Deal();
        Play(t, Cut, first, Fold);
        Assert.Equal(0, t.Turn);
        Play(t, raise, Fold, Fold);
        Assert.Equal(paid, t.Score(0));
        Assert.Equal(Lance.Chica, Round(t));
        Play(t, Five, Two, Fold, See);
        while (t.Stage != 0) Play(t, rules.Moves(t)[0]);
        Assert.Equal(7, t.Numbers[41]); // Chica paid at showdown
    }

    [Theory]
    [InlineData(Two)]
    [InlineData(Five)]
    [InlineData(Ordago)]
    public void FirstRefusalCanWinImmediately(int code)
    {
        var t = Deal();
        t.SetScore(1,39);
        Play(t, Cut, code, Fold, Fold);
        Assert.Equal((0,40,0), (t.Stage,t.Score(1),t.Open));
    }

    [Fact]
    public void SeenOrdagoAndScoringOrder()
    {
        foreach (bool sudden in new[] { true, false })
        {
            var t = Deal();
            SetHands(t, "KS KD 3S 3H", "AS AD 2H 2D", "4D 5D 6D 7D", "4H 5H 6H 7H");
            t.SetScore(0,39);
            Play(t, Cut, Two, See);
            if (sudden) Play(t, Ordago, See);
            else while (t.Stage != 0) Play(t, rules.Moves(t)[0]);
            Assert.Equal(sudden ? (39,40) : (41,0), (t.Score(0),t.Score(1)));
            Assert.Equal(15,t.Open);
        }
    }

    [Fact]
    public void RecycleAndResume()
    {
        var t = Deal();
        for (int i = 0; i < 5; i++)
        {
            Play(t, Mus, Mus, Mus, Mus);
            for (int j = 0; j < 4; j++)
            {
                var board = CardTestKit.Board(4);
                t.Save(board);
                var copy = Read(board);
                Play(t, Draw + 15);
                Play(copy, Draw + 15);
                Assert.Equal(copy.Stock, t.Stock);
                Assert.Equal(copy.Hands.SelectMany(h => h),t.Hands.SelectMany(h => h));
                var cards = t.Hands.SelectMany(h => h).Concat(t.Stock).ToArray();
                Assert.Equal(cards.Length,cards.Distinct().Count());
            }
        }
        Assert.Equal(16,t.Stock.Count);
    }

    [Fact]
    public void EarlierNonManoWinsATie()
    {
        var t = Deal();
        SetHands(t, "4S 5S 6S 7S", "4H 5H 6H 7H", "KD QD 6D AD", "KC QC 6C AC");
        Play(t, Cut, Ordago, See);
        Assert.Equal(40, t.Score(0)); // seat 2 speaks before 3
    }

    [Fact]
    public void PuntoFoldPaysOneNowAndOneAtShowdown()
    {
        var t = Deal();
        SetHands(t, "AS 4S 5S 6S", "AH 4H 5H 6H", "AD 4D 5D 6D", "AC 4C 5C 6C");
        Play(t, Cut, Pass, Pass, Pass, Pass, Pass, Pass, Pass, Pass);
        Play(t, No, No, No, No, No, No, No, No, Ordago, Fold, Fold);
        Assert.Equal(4,t.Score(1));
    }

    [Fact]
    public void ARefusedMatchPointDoesNotExposeTheHands()
    {
        var board = Dealt(rules,4);
        var t = Read(board);
        t.SetScore(1,39);
        Play(t, Cut, Ordago, Fold, Fold);
        t.Save(board);
        var result = rules.CheckResult(board);
        Assert.Equal(GameResult.OWins,result);
        int i = CardTable.HandCell(1,0);
        Assert.False(PieceVisibility.IsVisible(GameType.Mus,i,board[i],board.GetPiece(i),result,
            GameMode.Online,Player.X,Player.None));
    }

    private GameEngine Engine() => new(new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]),
        [new TicTacToeRules(), rules], Mock.Of<ILogger<GameEngine>>());
    private static readonly BoardConfiguration Config = new(CardRules.Size,CardRules.Size) { Players = 4 };

    [Fact]
    public async Task MasksCardsAndReplaysPrivateSelections()
    {
        var e = Engine();
        await e.StartGame(GameType.Mus, GameMode.PvP, Difficulty.Medium, Config);
        await e.HumanMove(1007,CardTable.StockCell);
        for (int k = 0; k < 4; k++) await e.HumanMove(CardRules.CodeFrom + Mus,0);
        int cell = CardTable.HandCell(1,0);
        await e.HumanMove(-1,cell);
        var action = Assert.Single(rules.GetActions(e.Board,Player.O));
        await e.HumanMove(action.From,action.To);
        Assert.Contains("Discard 1",e.MoveNotations.Last());
        var moves = e.MoveHistory.ToArray();
        await e.UndoMove();
        Assert.Single(Read(e.Board).Picked);
        await e.RestoreGame(GameType.Mus,GameMode.PvC,Difficulty.Medium,Config,moves);
        var scene = BoardSceneState.Build(e,new(),[],null);
        Assert.Empty(scene.LastMove);
        Assert.Equal(0,scene.Counts[CardTable.StockStart]);
        Assert.True(PieceVisibility.HasPrivateInformation(GameType.Mus));
        for (int s = 0; s < 4; s++)
        {
            int i = CardTable.HandCell(s,0);
            Assert.Equal(s == 0,scene.Counts[i] > 0);
            Assert.False(PieceVisibility.IsVisible(GameType.Mus,i,e.Board[i],e.Board.GetPiece(i),
                GameResult.InProgress,GameMode.Online,Player.O,Player.None));
            Assert.Empty(rules.Face(i,25,e.Board[i],PieceType.Pawn,12,false).Text);
            Assert.Contains("face down",rules.Label(i,25,e.Board[i],PieceType.Pawn,12,false));
        }
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public async Task SeededMatch(Difficulty level)
    {
        var e = Engine();
        await e.StartGame(GameType.Mus,GameMode.CvC,level,Config);
        for (int i = 0; i < 1500 && e.Result == GameResult.InProgress; i++) await e.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress,e.Result);
        output.WriteLine($"{level} finished after {Read(e.Board).HandNo} hands");
    }
    [Theory]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Easy)]
    public void PairedGames(Difficulty opponent)
    {
        int wins = 0, hands = 0;
        for (int seed = 0; seed < 100; seed++)
        for (int side = 0; side < 2; side++)
        {
            var board = CardTestKit.Board(4);
            var deals = new Random(45000 + seed);
            var choices = new Random(seed);
            var t = Read(board);
            while (t.Score(0) < 40 && t.Score(1) < 40)
            {
                Assert.True(t.HandNo < 80);
                hands++;
                t.Save(board);
                rules.ExecuteMove(board, CardRules.DealFrom + deals.Next(CardRules.Seeds), CardTable.StockCell, (Player)(t.Turn + 1));
                t = Read(board);
                for (int i = 0; t.Stage != 0; i++)
                {
                    Assert.True(i < 500);
                    int code = Decide(t, t.Turn % 2 == side ? Difficulty.Hard : opponent, choices);
                    Assert.Contains(code, rules.Moves(t));
                    rules.Play(t, code);
                }
            }
            if (t.Score(side) >= 40) wins++;
        }
        output.WriteLine($"Hard vs {opponent} won {wins}/200, {hands / 200.0} hands per game");
    }

    [Fact]
    public void DecisionsIgnoreHiddenPermutations()
    {
        var t = Deal();
        Play(t,Cut,Five);
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
        {
            var other = t.Clone();
            foreach (int s in new[] { 0,1,3 })
                for (int k = 0; k < 4; k++)
                    (other.Hands[s][k],other.Stock[4*s+k]) = (other.Stock[4*s+k],other.Hands[s][k]);
            for (int seed = 0; seed < 10; seed++)
                Assert.Equal(Decide(t,level,new Random(seed)),Decide(other,level,new Random(seed)));
        }
    }
    [Fact]
    public void FoldBonusesWaitUntilShowdown()
    {
        var t = Deal();
        SetHands(t, "KS 3S JS AS", "KH 3H JH AH", "KD 3D JD AD", "KC 3C JC AC");
        Play(t, Cut, Pass, Pass, Pass, Pass, Pass, Pass, Pass, Pass);
        Play(t, Yes, Yes, Yes, Yes, Two, Fold, Fold);
        Assert.Equal(1,t.Score(1));
        Play(t, Yes, Yes, Yes, Yes, Five, Two, Ordago, Fold, Fold);
        Assert.Equal(18,t.Score(1)); // 1+1, 1+2, 7+6
        Assert.Equal(0,t.Score(0));
    }

    [Fact]
    public void OnlyOneSideHasJuegoAndNobodyHasPairs()
    {
        var t = Deal();
        SetHands(t, "KS QS JS AS", "AH 4H 5H 6H", "KD QD JD 7D", "AC 4C 5C 7C");
        Play(t, Cut, Pass, Pass, Pass, Pass, Pass, Pass, Pass, Pass, No, No, No, No);
        Assert.Equal(Lance.Juego,Round(t));
        Play(t, No, Yes, No, Yes);
        Assert.Equal(0,t.Stage);
        Assert.Equal((6,1),(t.Score(0),t.Score(1)));
    }

    [Fact]
    public async Task OnlineRoomMasksHandsAndPickedSlotsEvenDuringReplay()
    {
        var e = Engine();
        await e.StartGame(GameType.Mus,GameMode.Online,Difficulty.Medium,Config);
        using var room = new OnlineRoom("MUS",Mock.Of<IServiceScope>(),e,4);
        for (int i = 1; i <= 4; i++) room.SeatKey((Player)i,$"key{i}",$"name{i}",$"tab{i}");
        Assert.False(await room.MoveAsync(Player.None,1007,CardTable.StockCell));
        Assert.True(await room.MoveAsync(Player.X,1007,CardTable.StockCell));
        for (int i = 0; i < 4; i++)
            Assert.True(await room.MoveAsync(e.CurrentPlayer,CardRules.CodeFrom + Mus,0));
        int cell = CardTable.HandCell(1,0);
        Assert.False(await room.MoveAsync(Player.X,-1,cell));
        Assert.True(await room.MoveAsync(Player.O,-1,cell));
        for (int i = 0; i <= 4; i++)
        {
            var scene = BoardSceneState.Build(e,new(),[],null,viewer:(Player)i);
            Assert.Empty(scene.LastMove);
            Assert.Equal(i == 2 ? "King" : "Pawn",scene.Pieces[cell]);
            for (int s = 0; s < 4; s++)
                Assert.Equal(i == s + 1,scene.Counts[CardTable.HandCell(s,0)] != 0);
            Assert.All(scene.Counts.Skip(CardTable.StockStart),n => Assert.Equal(0,n));
        }
        var (past,who) = e.GetPositionAfter(1);
        var replay = BoardSceneState.Build(e,new(),[],null,past,who,Player.None,1);
        Assert.Equal(0,replay.Counts[cell]);
    }

    [Fact]
    public void DealerPassesAfterShowdown()
    {
        var board = Dealt(rules,4);
        var t = Read(board);
        Play(t,Cut);
        while (t.Stage != 0) Play(t,rules.Moves(t)[0]);
        t.Save(board);
        Assert.True(Showing(board));
        rules.ExecuteMove(board,1001,CardTable.StockCell,Player.O);
        var next = Read(board);
        Assert.Equal((1,2,2,0),(next.Dealer,next.Turn,next.HandNo,next.Open));
    }
}
