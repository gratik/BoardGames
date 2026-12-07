using BoardGames.App.Core.Progress;
using BoardGames.App.Core.Puzzles;

namespace BoardGames.Tests.Core;

public class ProgressTests
{
    private static PlayerProgress With(Dictionary<GameType, GameRecord>? records = null, HashSet<GameType>? tutorials = null,
        HashSet<string>? puzzles = null, Dictionary<string, DateTime>? unlocked = null) =>
        new(records ?? [], tutorials ?? [], puzzles ?? [], unlocked ?? []);

    [Fact]
    public void Record_TracksStreaksFastestWinAndHardWins()
    {
        var r = GameRecord.Empty
            .With(Outcome.Win, 30, Difficulty.Hard, GameMode.PvC)
            .With(Outcome.Draw, 40, Difficulty.Easy, GameMode.PvC)
            .With(Outcome.Win, 12, Difficulty.Easy, GameMode.PvC)
            .With(Outcome.Loss, 20, Difficulty.Easy, GameMode.PvC)
            .With(Outcome.Win, 50, Difficulty.Hard, GameMode.Online);

        Assert.Equal(5, r.Played);
        Assert.Equal(3, r.Wins);
        Assert.Equal(60, r.WinRate);
        Assert.Equal(1, r.Streak);
        Assert.Equal(2, r.BestStreak); // a draw doesn't break a streak
        Assert.Equal(12, r.FastestWin);
        Assert.Equal(1, r.HardWins); // online games don't count as beating the computer
    }

    [Fact]
    public void NothingEarned_ForANewPlayer() => Assert.Empty(AchievementCatalog.NewlyEarned(PlayerProgress.Empty));

    [Fact]
    public void FirstWinAndGiantSlayer_FromOneHardWin()
    {
        var progress = With(records: new() { [GameType.Chess] = GameRecord.Empty.With(Outcome.Win, 40, Difficulty.Hard, GameMode.PvC) });
        var ids = AchievementCatalog.NewlyEarned(progress).Select(a => a.Id).ToList();
        Assert.Equal(["first-win", "giant-slayer", "grandmaster"], ids);
    }

    [Fact]
    public void AlreadyUnlocked_IsNotEarnedAgain()
    {
        var progress = With(records: new() { [GameType.TicTacToe] = GameRecord.Empty.With(Outcome.Win, 5, Difficulty.Easy, GameMode.PvC) },
            unlocked: new() { ["first-win"] = DateTime.UtcNow });
        Assert.Empty(AchievementCatalog.NewlyEarned(progress));
    }

    [Fact]
    public void TutorialsAndPuzzles_EarnTheirBadges()
    {
        var all = PuzzleCatalog.Everything.Select(p => p.Id).ToHashSet();
        var ids = AchievementCatalog.NewlyEarned(With(tutorials: [GameType.Chess], puzzles: all)).Select(a => a.Id).ToList();
        Assert.Equal(["student", "puzzler", "puzzle-master"], ids);
    }

    [Fact]
    public void Explorer_NeedsFiveDifferentGames()
    {
        var one = GameRecord.Empty.With(Outcome.Loss, 9, Difficulty.Easy, GameMode.PvC);
        var four = GameCatalog.All.Take(4).ToDictionary(g => g.Type, _ => one);
        Assert.DoesNotContain(AchievementCatalog.NewlyEarned(With(records: four)), a => a.Id == "explorer");
        var five = GameCatalog.All.Take(5).ToDictionary(g => g.Type, _ => one);
        Assert.Contains(AchievementCatalog.NewlyEarned(With(records: five)), a => a.Id == "explorer");
    }

    [Fact]
    public void Ids_AreUnique() =>
        Assert.Equal(AchievementCatalog.All.Count, AchievementCatalog.All.Select(a => a.Id).Distinct().Count());
}
