using BoardGames.App.Core.Challenges;
using BoardGames.App.Core.GamesNight;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Personalities;
using BoardGames.App.Core.Progress;

namespace BoardGames.Tests.Core;

/// <summary>The rules behind Games night, the rivals' ladder, the daily challenge, the rewards and the phrases.</summary>
public class MoreFunTests
{
    // ── Games night ──

    [Theory]
    [InlineData(2), InlineData(3), InlineData(4), InlineData(5), InlineData(6)]
    public void Night_HasGamesForEveryParty_NeverTheSameTwiceRunning(int players)
    {
        Assert.True(NightCatalog.For(players).Count >= 3);
        for (int seed = 0; seed < 50; seed++)
        {
            var games = NightCatalog.Pick(players, 7, new Random(seed));
            Assert.Equal(7, games.Count);
            Assert.DoesNotContain(games.Zip(games.Skip(1)), p => p.First == p.Second);
        }
        foreach (var game in NightCatalog.For(players))
        {
            var rules = (IGameRules)Activator.CreateInstance(GameCatalog.Get(game).RulesType)!;
            rules.InitializeBoard(new Board(NightCatalog.Configuration(game, players))); // a board that size exists
        }
    }

    [Fact]
    public void Night_AddsUp_AndATieGetsADecider()
    {
        var night = new NightRun([GameType.Nim, GameType.Hex, GameType.Mancala], ["A", "B"], []).With(0).With(NightRun.Drawn).With(1);
        Assert.Equal((4, 4), (night.Points(0), night.Points(1)));
        Assert.True(night.IsTied);

        var more = night.WithDecider(new Random(1));
        Assert.Equal(4, more.Games.Count);
        Assert.False(more.IsOver);
        Assert.Equal([1], more.With(1).Leaders);
    }

    [Fact]
    public void Night_MovesEveryoneRoundTheTable()
    {
        var night = new NightRun([], ["A", "B", "C"], []);
        for (int game = 0; game < 7; game++)
            for (int p = 0; p < 3; p++) Assert.Equal(p, night.PlayerAt(night.SeatOf(p, game), game));
        Assert.Equal(3, Enumerable.Range(0, 3).Select(g => night.PlayerAt(Player.X, g)).Distinct().Count());
    }

    // ── Rivals ──

    [Fact]
    public void Ladder_NeedsTwoDifferentGames_AndIsClimbedInOrder()
    {
        RivalRecord Beaten(params GameType[] at) => at.Aggregate(RivalRecord.Empty, (r, g) => r.With(g, Outcome.Win));
        PlayerProgress With(params (string, RivalRecord)[] rivals) => PlayerProgress.Empty with { Rivals = rivals.ToDictionary(r => r.Item1, r => r.Item2) };

        Assert.Equal(0, RivalLadder.Climbed(With(("dozy", Beaten(GameType.Nim, GameType.Nim)))));
        Assert.Equal(1, RivalLadder.Climbed(With(("dozy", Beaten(GameType.Nim, GameType.Hex)))));
        Assert.Equal(0, RivalLadder.Climbed(With(("blaze", Beaten(GameType.Nim, GameType.Hex))))); // counts once those below are beaten
        Assert.Equal(PersonalityCatalog.All.Count, RivalLadder.Rungs.Count);
    }

    [Fact]
    public void RivalLines_AreAllFilledIn()
    {
        foreach (var rival in PersonalityCatalog.All)
            foreach (var (wins, losses) in new[] { (1, 0), (0, 1), (2, 2), (1, 4), (30, 3) })
                for (int seed = 0; seed < 12; seed++)
                {
                    var record = new RivalRecord(wins, losses) { LastGame = GameType.Mancala, LastOutcome = wins > losses ? Outcome.Win : Outcome.Loss };
                    foreach (var line in new[] { RivalMemory.Greeting(rival, record, new Random(seed)), wins + losses > 1 ? RivalMemory.AfterGame(rival, record, new Random(seed)) : "-" })
                    {
                        Assert.False(string.IsNullOrEmpty(line));
                        Assert.DoesNotContain("{", line);
                    }
                }
        Assert.Null(RivalMemory.Greeting(PersonalityCatalog.All[0], RivalRecord.Empty, new Random(1)));
    }

    // ── The daily challenge ──

    [Fact]
    public void Challenge_IsTheSameForEveryone_AndCanBePlayedAndScored()
    {
        for (int i = 0; i < 7; i++)
        {
            var challenge = DailyChallenge.For(new DateOnly(2026, 12, 24).AddDays(i));
            var game = GameCatalog.Get(challenge.Game);
            Assert.True(game.Solo);
            var rules = (IGameRules)Activator.CreateInstance(game.RulesType)!;
            var board = new Board(new BoardConfiguration(game.Variants is null ? game.BoardSize : game.BoardSizeFor(0), game.WinLength ?? game.BoardSize, game.Depth) { Players = game.DefaultPlayers });
            rules.InitializeBoard(board);
            var deal = ((IGameActions)rules).GetActions(board, Player.X)[0];
            int first = (KlondikeRules.DealFrom + challenge.Deal + 1) * 10000 + deal.To;
            Assert.True(challenge.IsDealtBy(first));
            rules.ExecuteMove(board, KlondikeRules.DealFrom + challenge.Deal, deal.To, Player.X);

            var score = challenge.Score(board, 1);
            Assert.Equal(0, score.Moves);
            Assert.True(challenge.Game == GameType.Minesweeper ? score.Done < score.Total : score.Done == 0); // a field starts with a clearing
            Assert.True(score.Total >= 8);
        }
        Assert.Equal(7, Enumerable.Range(0, 7).Select(i => DailyChallenge.For(new DateOnly(2026, 12, 24).AddDays(i)).Game).Distinct().Count());
    }

    [Fact]
    public void Challenge_ShareText_SaysHowItWent()
    {
        var challenge = DailyChallenge.For(new DateOnly(2026, 12, 24)); // a Thursday
        var text = challenge.ShareText(new ChallengeScore(challenge.Game, 21, 28, 40), "https://example.org/");
        Assert.Contains("24 December", text);
        Assert.Contains("Pyramid: 21 of 28 cards cleared in 40 moves", text);
        Assert.Contains("🟩🟩🟩🟩🟩🟩🟩⬜⬜⬜", text);
        Assert.EndsWith("https://example.org/?challenge=2026-12-24", text);
    }

    // ── Rewards and phrases ──

    [Fact]
    public void Rewards_AreAllLockedAtFirst_AndEachCanBeEarnedAndChosen()
    {
        Assert.Empty(RewardCatalog.Earned(PlayerProgress.Empty));
        Assert.Equal(RewardCatalog.All.Count, RewardCatalog.All.Select(r => r.Id).Distinct().Count());
        foreach (var reward in RewardCatalog.All)
        {
            Assert.True(RewardCatalog.IsEarned(PlayerProgress.Empty with { Rewards = new HashSet<string> { reward.Id } }, reward));
            Assert.Equal(reward.Id, RewardCatalog.Chosen(RewardCatalog.Choose(new GraphicsSettings(), reward.Kind, reward.Id), reward.Kind));
        }
    }

    [Fact]
    public void Phrases_AreAFixedList_ApartFromTheEmoji() =>
        Assert.Empty(OnlineRoom.ReactionPhrases.Intersect(OnlineRoom.ReactionEmoji));
}
