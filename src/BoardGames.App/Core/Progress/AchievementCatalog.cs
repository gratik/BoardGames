using BoardGames.App.Core.Models;
using BoardGames.App.Core.Personalities;
using BoardGames.App.Core.Puzzles;
using BoardGames.App.Core.Tour;

namespace BoardGames.App.Core.Progress;

/// <summary>A badge earned once, when <see cref="IsEarned"/> first holds.</summary>
public sealed record Achievement(string Id, string Icon, string Name, string Description, Func<PlayerProgress, bool> IsEarned)
{
    /// <summary>What the announcement calls it.</summary>
    public string Heading { get; init; } = "Achievement unlocked";
}

/// <summary>The achievements, in the order they are listed.</summary>
public static class AchievementCatalog
{
    public static readonly IReadOnlyList<Achievement> All =
    [
        new("first-win", "🏅", "First victory", "Win a game against the computer or a friend online.", p => p.TotalWins >= 1),
        new("hat-trick", "🎩", "Hat-trick", "Win three games of the same kind in a row.", p => p.Records.Values.Any(r => r.BestStreak >= 3)),
        new("on-fire", "🔥", "On fire", "Win five games of the same kind in a row.", p => p.Records.Values.Any(r => r.BestStreak >= 5)),
        new("giant-slayer", "🗡️", "Giant slayer", "Beat the computer on Hard.", p => p.Records.Values.Any(r => r.HardWins >= 1)),
        new("grandmaster", "♚", "Grandmaster", "Beat the computer at Chess on Hard.", p => p.RecordFor(GameType.Chess).HardWins >= 1),
        new("explorer", "🧭", "Explorer", "Play five different games.", p => p.GamesTried >= 5),
        new("completionist", "🌍", "Completionist", "Play every game at least once.", p => p.GamesTried >= GameCatalog.All.Count),
        new("regular", "🎲", "Regular", "Play 25 games.", p => p.TotalPlayed >= 25),
        new("veteran", "🎖️", "Veteran", "Play 100 games.", p => p.TotalPlayed >= 100),
        new("student", "🎓", "Student", "Finish a tutorial.", p => p.TutorialsDone.Count >= 1),
        new("scholar", "📚", "Scholar", "Finish five tutorials.", p => p.TutorialsDone.Count >= 5),
        new("puzzler", "🧩", "Puzzler", "Solve a puzzle.", p => p.PuzzlesSolved.Count >= 1),
        new("daily-week", "📅", "Seven days running", "Solve the daily puzzle seven days in a row.", p => p.BestDailyStreak >= 7),
        new("challenger", "🎯", "Challenger", "Finish a daily challenge.", p => p.Challenges.Count >= 1),
        new("challenge-week", "🗓️", "A week of challenges", "Finish seven daily challenges.", p => p.Challenges.Count >= 7),
        new("gauntlet", "🏁", "Ran the gauntlet", "Play a gauntlet to the end.", p => p.GauntletsFinished >= 1),
        new("clean-sweep", "🧹", "Clean sweep", "Win all five games of a gauntlet.", p => p.GauntletBest >= Gauntlet.GauntletCatalog.MaxScore),
        new("first-rival", "🪜", "First rung", "Beat Dozy at two different games.", p => RivalLadder.Climbed(p) >= 1),
        new("ladder-top", "👑", "Top of the ladder", "Beat every rival at two different games.", p => RivalLadder.Climbed(p) == RivalLadder.Rungs.Count),
        new("globetrotter", "🧳", "Globetrotter", "Clear a world tour stop in every region.", WorldTour.EveryRegionVisited),
        new("world-champion", "🌐", "World champion", "Clear every stop on the world tour.",
            p => WorldTour.Cleared(p) == WorldTour.AllStops.Count()),
        new("puzzle-master", "🏆", "Puzzle master", "Solve every puzzle.",
            p => PuzzleCatalog.Everything.All(z => p.PuzzlesSolved.Contains(z.Id))),
    ];

    /// <summary>Achievements earned by <paramref name="progress"/> that aren't unlocked yet.</summary>
    public static IReadOnlyList<Achievement> NewlyEarned(PlayerProgress progress) =>
        [.. All.Where(a => !progress.Unlocked.ContainsKey(a.Id) && a.IsEarned(progress))];
}
