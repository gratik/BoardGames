using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Cards;
using BoardGames.App.Core.Services.Strategies;
using Microsoft.Extensions.Logging;
using Moq;

namespace BoardGames.Tests.Core.Cards;

/// <summary>What every game on <see cref="CardRules"/> must get right, for each number of players and rule set.</summary>
public class CardGamesTests
{
    public static TheoryData<GameType, int, int> Games()
    {
        var data = new TheoryData<GameType, int, int>();
        foreach (var g in GameCatalog.All.Where(g => typeof(CardRules).IsAssignableFrom(g.RulesType)))
            foreach (int players in g.PlayerCounts ?? [2])
                for (int v = 0; v < Math.Max(1, g.Variants?.Count ?? 1); v++) data.Add(g.Type, players, v);
        return data;
    }

    private static CardRules Rules(GameType game, int seed = 5) => (CardRules)Activator.CreateInstance(GameCatalog.Get(game).RulesType, new Random(seed))!;

    [Theory, MemberData(nameof(Games))]
    public async Task ComputersPlayToAResult_AndTheGameReplaysTheSame(GameType game, int players, int variant)
    {
        var rules = Rules(game);
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), rules], Mock.Of<ILogger<GameEngine>>());
        var config = new BoardConfiguration(CardRules.Size, CardRules.Size) { Players = players, Variant = variant };
        await engine.StartGame(game, GameMode.CvC, Difficulty.Medium, config);
        for (int i = 0; i < 6000 && engine.Result == GameResult.InProgress; i++) await engine.TriggerAiMove();
        var (result, moves) = (engine.Result, engine.MoveHistory.ToList());
        Assert.NotEqual(GameResult.InProgress, result);
        Assert.False(string.IsNullOrWhiteSpace(rules.DescribeResult(engine.Board, p => p.ToString())));
        await engine.RestoreGame(game, GameMode.CvC, Difficulty.Medium, config, moves);
        Assert.Equal(result, engine.Result);
    }

    [Theory, MemberData(nameof(Games))]
    public void NoCardIsEverLostOrDoubled_AndEverythingSaysWhatItIs(GameType game, int players, int variant)
    {
        var rules = Rules(game, 9);
        var board = CardTestKit.Dealt(rules, players, variant, 21);
        int all = Held(board).Count, copies = game is GameType.Okey or GameType.Remi ? 2 : 1; // the tile set has every tile twice
        for (int i = 0; i < 60 && rules.CheckResult(board) == GameResult.InProgress; i++)
        {
            var t = CardTable.Load(board);
            if (t.Stage == CardRules.DealStage) break;
            var held = Held(board);
            Assert.True(held.Count <= all);
            Assert.All(held.GroupBy(c => c), c => Assert.True(c.Count() <= copies));
            var player = (Player)(t.Person(t.Turn) + 1);
            for (int s = 0; s < players; s++) if (s != t.Person(t.Turn)) Assert.Empty(rules.GetAvailableMoves(board, (Player)(s + 1)));
            Assert.False(string.IsNullOrWhiteSpace(rules.DescribePhase(board, player)));
            Assert.All(rules.GetActions(board, player), a => Assert.Contains(a.To, rules.GetValidDestinations(board, a.From, player)));
            int move = rules.ChooseAiMove(board, player, i % 2 == 0 ? Difficulty.Easy : Difficulty.Medium)!.Value;
            var before = board.Clone();
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, player);
            Assert.False(string.IsNullOrWhiteSpace(rules.Describe(before, board, move / 10000 - 1, move % 10000, player)));
        }
    }

    [Theory, MemberData(nameof(Games))]
    public void TheHardComputer_MakesALegalMove_WithoutSeeingTheOtherHands(GameType game, int players, int variant)
    {
        var rules = Rules(game, 3);
        var board = CardTestKit.Dealt(rules, players, variant, 33);
        for (int i = 0; i < 3; i++)
        {
            var t = CardTable.Load(board);
            var player = (Player)(t.Person(t.Turn) + 1);
            int move = rules.ChooseAiMove(board, player, Difficulty.Hard)!.Value;
            Assert.Contains(move % 10000, rules.GetValidDestinations(board, move / 10000 - 1, player));
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, player);
            if (CardTable.Load(board).Stage == CardRules.DealStage) break;
        }
        // Only the holder sees a hand.
        for (int s = 0; s < players; s++)
            Assert.Equal(s == 0, PieceVisibility.IsVisible(game, CardTable.HandCell(s, 0), (Player)(s + 1), PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X));
        // Whichever seat a person takes against the computer, they see their own hand and nobody else's.
        for (int me = 0; me < 4; me++)
            for (int s = 0; s < 4; s++)
                Assert.Equal(s == me, PieceVisibility.IsVisible(GameType.Hearts, HeartsRules.HandStart + s * HeartsRules.HandSlots, (Player)(s + 1), PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X, (Player)(me + 1)));
        Assert.True(rules.IsSecret(CardTable.StockStart));
    }

    private static List<int> Held(Board board)
    {
        var t = CardTable.Load(board);
        List<int> held = [.. t.Hands.SelectMany(h => h), .. t.Stock];
        if (t.Turned >= 0 && !held.Contains(t.Turned)) held.Add(t.Turned); // still to be drawn, or only for show
        return held;
    }

    [Fact]
    public void ATableSurvivesTheBoard()
    {
        var t = new CardTable(3, 1) { Turned = 5, Turn = 2, Stage = 4, Dealer = 1 };
        t.Hands[1].AddRange([3, 80, 12]);
        t.Stock.AddRange([7, 0, 9]);
        t.Table[39] = 11;
        t.AddScore(2, -45);
        t.Picked.Add(80);
        t.Plates[0] = CardWords.Plate("bid", 7, 4);
        var board = CardTestKit.Board(3, 1);
        t.Save(board);
        var u = CardTable.Load(board);
        Assert.Equal([3, 80, 12], u.Hands[1]);
        Assert.Equal([7, 0, 9], u.Stock);
        Assert.Equal((11, -45, 5, 2, 4), (u.Table[39], u.Score(2), u.Turned, u.Turn, u.Stage));
        Assert.Contains(80, u.Picked);
        Assert.Equal("bid 7 no trumps", CardWords.PlateText(u.Plates[0]));
    }
}
