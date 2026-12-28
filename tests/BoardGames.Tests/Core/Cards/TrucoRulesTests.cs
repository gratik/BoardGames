using BoardGames.App.Components.Game.Rendering;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Cards;
using BoardGames.App.Core.Services.Strategies;
using Microsoft.Extensions.Logging;
using Moq;
using static BoardGames.Tests.Core.Cards.CardTestKit;
using static BoardGames.App.Core.Services.Cards.TrucoRules;

namespace BoardGames.Tests.Core.Cards;

public class TrucoRulesTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private readonly TrucoRules rules = new(new Random(312));
    private CardTable Deal(int players = 2, int variant = 0) => Read(Dealt(rules, players, variant));

    private void Play(CardTable t, params int[] codes)
    {
        foreach (int c in codes)
        {
            Assert.Contains(c, rules.Moves(t));
            rules.Play(t, c);
        }
    }

    [Fact]
    public void WholePack()
    {
        string[] groups = ["4S 4H 4D 4C","5S 5H 5D 5C","6S 6H 6D 6C","7H 7C",
            "JS JH JD JC","QS QH QD QC","KS KH KD KC","AH AD","2S 2H 2D 2C","3S 3H 3D 3C","7D","7S","AC","AS"];
        for (int i = 0; i < groups.Length; i++)
            Assert.All(Pack(groups[i]), c => Assert.Equal(i + 1, Rank(c)));
        Assert.Equal(33, Points(C("4S"), C("7S"), C("6S")));
        Assert.Equal(20, Points(C("JS"), C("KS"), C("7D")));
        Assert.Equal(6, Points(C("JS"), C("6D"), C("AC")));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void EveryTrickSequence(int seats)
    {
        for (int pattern = 0; pattern < 27; pattern++)
        {
            var t = Deal(seats);
            int[] wins = [pattern % 3, pattern / 3 % 3, pattern / 9];
            for (int s = 0; s < seats; s++)
            {
                t.Hands[s].Clear();
                for (int k = 0; k < 3; k++)
                    t.Hands[s].Add(Card.Of(s, (wins[k] == 0 || wins[k] == s % 2 + 1 ? 11 : 4) + k));
            }
            int lead = 1;
            bool early = wins[0] + wins[1] > 0 && wins[0] * wins[1] != 2;
            for (int k = 0; k < (early ? 2 : 3); k++)
            {
                Assert.Equal(lead, t.Turn);
                for (int j = 0; j < seats; j++) Play(t, t.Hands[t.Turn][0]);
                if (wins[k] != 0 && lead % 2 + 1 != wins[k]) lead = t.Next(lead);
                Assert.Equal(lead, t.Leader);
            }
            int expected = wins.Count(x => x == 1) >= 2 ? 1 : wins.Count(x => x == 2) >= 2 ? 2 :
                wins.FirstOrDefault(x => x != 0, 2);
            Assert.Equal(0, t.Stage);
            Assert.Equal(1, t.Score(expected - 1));
        }
    }

    [Fact]
    public void TrucoLadder()
    {
        for (int i = 1; i <= 3; i++)
        {
            var t = Deal();
            Play(t, Enumerable.Repeat(Raise, i).ToArray());
            var refused = t.Clone();
            Play(refused, Refuse);
            Assert.Equal(i, refused.Score(i % 2));
            Assert.Equal(i < 3, rules.Moves(t).Contains(Raise));
            Play(t, Accept);
            Assert.Equal(i + 1, t.Numbers[Worth]);
            Assert.DoesNotContain(Envido, rules.Moves(t));
            Assert.Equal(i == 2, rules.Moves(t).Contains(Raise));
            while (t.Stage != 0) Play(t, t.Hands[t.Turn][0]);
            Assert.Equal(i + 1, t.Score(0) + t.Score(1));
        }
        var later = Deal();
        Play(later, Raise, Accept);
        Play(later, later.Hands[1][0]);
        Play(later, Raise, Accept);
        Assert.DoesNotContain(Raise, rules.Moves(later));
    }

    /// <summary>Every way the bidding can go: what can be answered, and what each bid is worth accepted and refused.</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(2, 0)]
    [InlineData(3, 0)]
    [InlineData(0, 25)]
    [InlineData(2, 18)]
    public void EnvidoLadder(int variant, int ahead)
    {
        int need = Target(Deal(2, variant)) - ahead;
        void Check(CardTable t, int accepted, params int[] calls)
        {
            Assert.Equal(calls, rules.Moves(t).Where(c => c >= Envido));
            foreach (int call in calls)
            {
                var a = t.Clone();
                Play(a, call);
                int stake = call == Falta ? need : accepted + (call == Real ? 3 : 2);
                var b = a.Clone();
                Play(b, Refuse);
                Assert.Equal(Math.Max(1, accepted), b.Score(t.Turn % 2) - t.Score(t.Turn % 2));
                Assert.Equal(0, b.Numbers[Best]);
                bool more = variant == 2 ? stake == 2 : stake < need; // Paraguay: a second Envido, and one Real envido
                Check(a, stake, call switch
                {
                    Envido when more => [Envido, Real, Falta],
                    Envido => [Real, Falta],
                    Real when more && variant != 2 => [Real, Falta],
                    Real => [Falta],
                    _ => []
                });
                Play(a, Accept);
                Assert.Equal(stake, a.Score(1));
                Assert.Equal(2, a.Numbers[Best]);
                Assert.Equal(-1, a.Numbers[Said]);
                Assert.DoesNotContain(Envido, rules.Moves(a));
            }
        }
        var t = Deal(2, variant);
        t.SetScore(0, ahead);
        SetHands(t, "6H 7H 4D", "6S 7S 4C");
        Check(t, 0, Envido, Real, Falta);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void EnvidoRealRealExample(int seats)
    {
        foreach (bool refused in new[] { false, true })
        {
            var t = Deal(seats);
            if (seats == 2) SetHands(t, "7H 6H KD", "4S 5S AS");
            else SetHands(t, "7H 6H KD", "4S 5S AS", "4D 5D 6D", "4C 5C 6C");
            Play(t, Envido, Real, Real);
            if (refused)
            {
                if (seats == 4) Play(t, Refuse, Refuse);
                else Play(t, Refuse);
                Assert.Equal((0, 5), (t.Score(0), t.Score(1))); // the mano, seat 1, made the last bid
            }
            else
            {
                Play(t, Accept);
                Assert.Equal((8, 0), (t.Score(0), t.Score(1))); // 33 against 29
            }
        }
    }

    [Fact]
    public void InterruptedSecondAnswerAndProof()
    {
        var t = Deal(4);
        SetHands(t, "4D 5D KD", "7S 6S AS", "7D 3S 4C", "4H 5H 2H");
        Play(t, Raise, Refuse, Envido, Refuse, Accept);
        Assert.Equal((Answer, 0, 2), (t.Stage, t.Turn, t.Score(1)));
        Assert.Equal(-1, t.Table[4]);
        Play(t, Refuse);
        Assert.Equal(3, t.Score(1));
        Assert.Equal(Pack("7S 6S"), t.Table[4..6]);
        Assert.Equal(C("AS"), Assert.Single(t.Hands[1]));
        Assert.Equal(0, t.Open);
    }

    [Fact]
    public void LongEnvidoChainInterruptsAndReturnsToTruco()
    {
        var t = Deal();
        SetHands(t, "7H 6H 4D", "7S 6S 4C");
        Play(t, Raise);
        Play(t, Envido, Envido, Envido, Envido, Real, Real, Real);
        Play(t, Accept);
        Assert.Equal((Answer, 0, 1), (t.Stage, t.Turn, t.Numbers[Worth]));
        Play(t, Accept);
        Assert.Equal(PlayCard, t.Stage);
        Assert.Equal(2, t.Numbers[Worth]);
    }

    [Theory]
    [InlineData(28, 29)]
    [InlineData(13, 18)]
    [InlineData(0, 0)]
    public void MatchPoint(int behind, int ahead)
    {
        var t = Deal();
        t.SetScore(1, ahead);
        t.SetScore(0, behind);
        SetHands(t, "4D 5D KD", "7S 6S AS");
        Play(t, C("7S"), Falta, Accept);
        Assert.Equal((0, 30, 30 - ahead), (t.Stage, t.Score(1), t.Numbers[Paid]));
        Assert.Equal(0, t.Numbers[Tricks]);
    }

    /// <summary>A match played out by Envido alone: each game ends in the middle of a hand, and the next starts at 0–0.</summary>
    [Theory]
    [InlineData("00", "2–0")]
    [InlineData("11", "0–2")]
    [InlineData("010", "2–1")]
    [InlineData("100", "2–1")]
    public void AMatchGoesToTheFirstSideWithTwoGames(string winners, string games)
    {
        var board = Dealt(rules, 2, 3);
        for (int game = 0; game < winners.Length; game++)
        {
            Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
            var t = Read(board);
            Assert.Equal((0, 0, game % 2), (t.Score(0), t.Score(1), t.Dealer));
            int side = winners[game] - '0';
            t.Stage = PlayCard; // whatever Flor the deal held
            t.Numbers[Paid] = 0;
            t.Turn = t.Leader;
            SetHands(t, side == 0 ? "7H 6H KD" : "4S 5H AD", side == 0 ? "4S 5H AD" : "7H 6H KD");
            Play(t, Falta, Accept);
            Assert.Equal((CardRules.DealStage, 30, 0), (t.Stage, t.Score(side), t.Score(1 - side)));
            t.Save(board);
            if (game < winners.Length - 1)
                rules.ExecuteMove(board, CardRules.DealFrom + 1, CardTable.StockCell, (Player)(t.Turn + 1));
        }
        Assert.Contains(games, $"{Read(board).Score(2)}–{Read(board).Score(3)}");
        Assert.Equal(winners[^1] == '0' ? GameResult.XWins : GameResult.OWins, rules.CheckResult(board));
        var (x, o) = (rules.HeuristicEvaluate(board, Player.X), rules.HeuristicEvaluate(board, Player.O));
        Assert.Equal(winners[^1] == '0', x > 0);
        Assert.Equal(-x, o);
    }

    [Fact]
    public void EnvidoWinsAMatchGameAndDealerPasses()
    {
        var t = Deal(2, 3);
        t.HandNo = 1;
        t.SetScore(0, 28);
        t.SetScore(1, 10);
        SetHands(t, "7H 6H 4D", "4S 5S AS");
        Play(t, Envido, Accept);
        Assert.Equal((0, 30), (t.Stage, t.Score(0)));
        Assert.Equal(1, t.Score(2));

        var board = CardTestKit.Board(2, 3);
        t.Save(board);
        rules.ExecuteMove(board, CardRules.DealFrom + 1, CardTable.StockCell, (Player)(t.Turn + 1));
        t = Read(board);
        Assert.Equal((1, 0, 0), (t.Dealer, t.Score(0), t.Score(1)));
        Assert.Equal(1, t.Score(2));
        Assert.Contains("1–0 in games", rules.DescribePhase(board, Player.X));
    }

    [Fact]
    public void DecisionsIgnoreOtherHandsAndStock()
    {
        var t = Deal(4);
        Play(t, Raise, Envido);
        var copy = t.Clone();
        copy.Stock.Clear();
        for (int s = 0; s < 4; s++) if (s != t.Turn) copy.Hands[s].Clear();
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
            for (int seed = 0; seed < 15; seed++)
                Assert.Equal(rules.Decide(t, level, new Random(seed)), rules.Decide(copy, level, new Random(seed)));
    }

    [Theory]
    [InlineData(2, Difficulty.Medium)]
    [InlineData(2, Difficulty.Easy)]
    [InlineData(4, Difficulty.Medium)]
    [InlineData(4, Difficulty.Easy)]
    public void Matches(int seats, Difficulty opponent)
    {
        int wins = 0, hands = 0;
        for (int game = 0; game < 200; game++)
        {
            var rng = new Random(734 + game / 2);
            var luck = new Random(game);
            int side = game % 2;
            var board = CardTestKit.Board(seats);
            var t = Read(board);
            while (Math.Max(t.Score(0), t.Score(1)) < 30)
            {
                rules.ExecuteMove(board, 1000 + rng.Next(100000), CardTable.StockCell, (Player)(t.Turn + 1));
                t = Read(board);
                hands++;
                while (t.Stage != 0)
                {
                    int code = rules.Decide(t, t.Turn % 2 == side ? Difficulty.Hard : opponent, luck);
                    Assert.Contains(code, rules.Moves(t));
                    rules.Play(t, code);
                }
                t.Save(board);
            }
            if (t.Score(side) >= 30) wins++;
        }
        output.WriteLine($"{seats} seats Hard vs {opponent} won {wins}/200, {hands / 200.0} hands per game");
    }

    [Theory]
    [InlineData(2, Difficulty.Easy)]
    [InlineData(2, Difficulty.Medium)]
    [InlineData(2, Difficulty.Hard)]
    [InlineData(4, Difficulty.Easy)]
    [InlineData(4, Difficulty.Medium)]
    [InlineData(4, Difficulty.Hard)]
    [InlineData(6, Difficulty.Easy)]
    [InlineData(6, Difficulty.Medium)]
    [InlineData(6, Difficulty.Hard)]
    public async Task SeededGames(int seats, Difficulty level)
    {
        var e = Engine();
        await e.StartGame(GameType.Truco, GameMode.CvC, level, new BoardConfiguration(CardRules.Size, CardRules.Size) { Players = seats });
        for (int i = 0; i < 1500 && e.Result == GameResult.InProgress; i++)
            await e.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, e.Result);
    }

    [Theory]
    [InlineData(2, 0, Difficulty.Easy)]
    [InlineData(2, 1, Difficulty.Easy)]
    [InlineData(2, 2, Difficulty.Easy)]
    [InlineData(2, 3, Difficulty.Easy)]
    [InlineData(2, 0, Difficulty.Medium)]
    [InlineData(2, 1, Difficulty.Medium)]
    [InlineData(2, 2, Difficulty.Medium)]
    [InlineData(2, 3, Difficulty.Medium)]
    [InlineData(2, 0, Difficulty.Hard)]
    [InlineData(2, 1, Difficulty.Hard)]
    [InlineData(2, 2, Difficulty.Hard)]
    [InlineData(2, 3, Difficulty.Hard)]
    [InlineData(4, 0, Difficulty.Easy)]
    [InlineData(4, 1, Difficulty.Easy)]
    [InlineData(4, 2, Difficulty.Easy)]
    [InlineData(4, 3, Difficulty.Easy)]
    [InlineData(4, 0, Difficulty.Medium)]
    [InlineData(4, 1, Difficulty.Medium)]
    [InlineData(4, 2, Difficulty.Medium)]
    [InlineData(4, 3, Difficulty.Medium)]
    [InlineData(4, 0, Difficulty.Hard)]
    [InlineData(4, 1, Difficulty.Hard)]
    [InlineData(4, 2, Difficulty.Hard)]
    [InlineData(4, 3, Difficulty.Hard)]
    [InlineData(6, 0, Difficulty.Easy)]
    [InlineData(6, 1, Difficulty.Easy)]
    [InlineData(6, 3, Difficulty.Easy)]
    [InlineData(6, 0, Difficulty.Medium)]
    [InlineData(6, 1, Difficulty.Medium)]
    [InlineData(6, 3, Difficulty.Medium)]
    [InlineData(6, 0, Difficulty.Hard)]
    [InlineData(6, 1, Difficulty.Hard)]
    [InlineData(6, 3, Difficulty.Hard)]
    public void WholeComputerMatches(int seats, int variant, Difficulty level)
    {
        for (int seed = 0; seed < 10; seed++)
        {
            var luck = new Random(seed);
            var board = Dealt(rules, seats, variant, seed);
            var t = Read(board);
            for (int move = 0; move < 5000 && rules.CheckResult(board) == GameResult.InProgress; move++)
            {
                if (t.Stage == CardRules.DealStage)
                {
                    rules.ExecuteMove(board, CardRules.DealFrom + luck.Next(CardRules.Seeds), CardTable.StockCell,
                        (Player)(t.Turn + 1));
                    t = Read(board);
                    continue;
                }
                int code = rules.Decide(t, level, luck);
                Assert.Contains(code, rules.Moves(t));
                rules.Play(t, code);
                t.Save(board);
                t = Read(board);
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
            if (variant == 3) Assert.Equal(2, Math.Max(t.Score(2), t.Score(3)));
        }
    }

    [Fact]
    public void HardUsesCheapestWinnerAndProtectsPartnersLead()
    {
        var t = Deal(4);
        SetHands(t, "5D 6D 7D", "6H 4H KH", "AS 7S 4D", "5S 7C 3S");
        Play(t, Raise, Raise, Raise, Accept, C("6H"));
        Assert.Equal(C("7S"), rules.Decide(t, Difficulty.Hard, new Random(1)));
        Play(t, C("4D"));
        Assert.Equal(C("5S"), rules.Decide(t, Difficulty.Hard, new Random(1)));
    }

    private GameEngine Engine() => new(new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]),
        [new TicTacToeRules(), rules], Mock.Of<ILogger<GameEngine>>());
    private static readonly BoardConfiguration Config = new(CardRules.Size, CardRules.Size) { Players = 4 };

    [Fact]
    public async Task ReplayUndoAndRestore()
    {
        var e = Engine();
        await e.StartGame(GameType.Truco, GameMode.PvP, Difficulty.Medium, Config);
        await e.HumanMove(1007, CardTable.StockCell);
        await e.HumanMove(CardRules.CodeFrom + Raise, 0);
        Assert.Equal(6, rules.GetActions(e.Board, e.CurrentPlayer).Count);
        await e.HumanMove(CardRules.CodeFrom + Envido, 0);
        await e.HumanMove(CardRules.CodeFrom + Refuse, 0);
        await e.HumanMove(CardRules.CodeFrom + Refuse, 0);
        Assert.Equal(Answer, Read(e.Board).Stage);
        Assert.DoesNotContain(e.MoveNotations, x => x.Contains("1007") || x.Contains("good"));
        var moves = e.MoveHistory.ToArray();
        var saved = Read(e.Board);
        await e.UndoMove();
        Assert.Equal(Compare, Read(e.Board).Stage);
        await e.RestoreGame(GameType.Truco, GameMode.PvC, Difficulty.Medium, Config, moves);
        Assert.Equal(saved.Numbers, Read(e.Board).Numbers);
        Assert.Equal(saved.Stock, Read(e.Board).Stock);
        var scene = BoardSceneState.Build(e, new(), [], null);
        Assert.Empty(scene.LastMove);
        Assert.All(scene.Counts.Skip(CardTable.StockStart), x => Assert.Equal(0, x));
        for (int s = 0; s < 4; s++)
        {
            int i = CardTable.HandCell(s, 0);
            Assert.Equal(s == 0, scene.Counts[i] != 0);
            Assert.Empty(rules.Face(i, 25, e.Board[i], PieceType.Pawn, 12, false).Text);
            Assert.Contains("face down", rules.Label(i, 25, e.Board[i], PieceType.Pawn, 12, false));
        }
    }

    [Fact]
    public async Task OnlineRefusalKeepsCardsPrivate()
    {
        var e = Engine();
        await e.StartGame(GameType.Truco, GameMode.Online, Difficulty.Medium, Config);
        using var room = new OnlineRoom("TRU", Mock.Of<IServiceScope>(), e, 4);
        for (int i = 1; i <= 4; i++) room.SeatKey((Player)i, $"key{i}", $"name{i}", $"tab{i}");
        Assert.True(await room.MoveAsync(Player.X, 1007, CardTable.StockCell));
        Assert.False(await room.MoveAsync(Player.X, CardRules.CodeFrom + Raise, 0));
        foreach (int code in new[] { Raise, Refuse, Refuse })
            Assert.True(await room.MoveAsync(e.CurrentPlayer, CardRules.CodeFrom + code, 0));
        Assert.True(GameType.Truco.WaitingForDeal(e.Board));
        for (int i = 0; i <= 4; i++)
        {
            var scene = BoardSceneState.Build(e, new(), [], null, viewer: (Player)i);
            Assert.Empty(scene.LastMove);
            for (int s = 0; s < 4; s++)
                Assert.Equal(i == s + 1, scene.Counts[CardTable.HandCell(s, 0)] != 0);
        }
        var (past, who) = e.GetPositionAfter(1);
        var replay = BoardSceneState.Build(e, new(), [], null, past, who, Player.None, 1);
        Assert.Equal(0, replay.Counts[CardTable.HandCell(1, 0)]);
    }

    [Fact]
    public void PartnerDoesNotOvercallAndOnlyProofIsPublic()
    {
        var t = Deal(4);
        SetHands(t, "7D 6D KD", "5H 4H AC", "4C 2C 3D", "7S 4S AS");
        Play(t, Envido, Accept);
        Assert.Equal(new[] { 34, 30, -1, -1 }, t.Numbers[Said..(Said + 4)]);
        Play(t, Raise, Refuse, Refuse);
        Assert.Equal(3, t.Hands[3].Count);
        Assert.Single(t.Hands[0]);
        Assert.Equal(Pack("7D 6D"), t.Table[4..6]);
        var board = CardTestKit.Board(4);
        t.Save(board);
        for (int s = 0; s < 4; s++)
        {
            int i = CardTable.HandCell(s, 0);
            Assert.False(PieceVisibility.IsVisible(GameType.Truco, i, board[i], board.GetPiece(i),
                GameResult.XWins, GameMode.Online, Player.X, Player.None));
        }
    }

    [Fact]
    public void FirstTrickClosesAndDealerRotates()
    {
        var t = Deal();
        Play(t, t.Hands[1][0]);
        Assert.Contains(Envido, rules.Moves(t));
        Play(t, Raise);
        Assert.DoesNotContain(Envido, rules.Moves(t));
        Play(t, Refuse);
        var board = CardTestKit.Board(2);
        t.Save(board);
        rules.ExecuteMove(board, 1008, CardTable.StockCell, Player.O);
        t = Read(board);
        Assert.Equal((1, 0, 2), (t.Dealer, t.Turn, t.HandNo));
        Play(t, t.Hands[0][0], t.Hands[1][0]);
        Assert.DoesNotContain(Envido, rules.Moves(t));
    }
}
