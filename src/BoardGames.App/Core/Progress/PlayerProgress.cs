using BoardGames.App.Core.Challenges;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Personalities;

namespace BoardGames.App.Core.Progress;

/// <summary>Everything achievements are judged on: per-game records, finished tutorials and solved puzzles.</summary>
public sealed record PlayerProgress(
    IReadOnlyDictionary<GameType, GameRecord> Records,
    IReadOnlySet<GameType> TutorialsDone,
    IReadOnlySet<string> PuzzlesSolved,
    IReadOnlyDictionary<string, DateTime> Unlocked)
{
    public static readonly PlayerProgress Empty = new(
        new Dictionary<GameType, GameRecord>(), new HashSet<GameType>(), new HashSet<string>(), new Dictionary<string, DateTime>());

    public GameRecord RecordFor(GameType game) => Records.GetValueOrDefault(game, GameRecord.Empty);

    /// <summary>Your games against each computer personality, by its id.</summary>
    public IReadOnlyDictionary<string, RivalRecord> Rivals { get; init; } = new Dictionary<string, RivalRecord>();

    public RivalRecord RivalFor(string id) => Rivals.GetValueOrDefault(id, RivalRecord.Empty);

    /// <summary>Daily challenge scores, by day.</summary>
    public IReadOnlyDictionary<DateOnly, ChallengeScore> Challenges { get; init; } = new Dictionary<DateOnly, ChallengeScore>();

    /// <summary>Rewards earned, by id: kept even if the records that earned them are cleared.</summary>
    public IReadOnlySet<string> Rewards { get; init; } = new HashSet<string>();

    public int TotalPlayed => Records.Values.Sum(r => r.Played);
    public int TotalWins => Records.Values.Sum(r => r.Wins);
    public int GamesTried => Records.Values.Count(r => r.Played > 0);

    /// <summary>Gauntlets played to the end.</summary>
    public int GauntletsFinished { get; init; }

    /// <summary>The best gauntlet score (out of <see cref="Gauntlet.GauntletCatalog.MaxScore"/>), if one has been finished.</summary>
    public int? GauntletBest { get; init; }

    /// <summary>The days the daily puzzle was solved, by the player's own calendar.</summary>
    public IReadOnlySet<DateOnly> DailiesSolved { get; init; } = new HashSet<DateOnly>();

    /// <summary>
    /// Days in a row the daily puzzle has been solved, up to <paramref name="today"/>. Today not solved
    /// yet doesn't break it: the streak still counts from yesterday until the day is over.
    /// </summary>
    public int DailyStreak(DateOnly today)
    {
        var day = DailiesSolved.Contains(today) ? today : today.AddDays(-1);
        int streak = 0;
        while (DailiesSolved.Contains(day)) { streak++; day = day.AddDays(-1); }
        return streak;
    }

    /// <summary>The longest run of days in a row the daily puzzle was solved.</summary>
    public int BestDailyStreak
    {
        get
        {
            int best = 0;
            foreach (var day in DailiesSolved)
            {
                if (DailiesSolved.Contains(day.AddDays(-1))) continue; // not the start of a run
                int run = 1;
                while (DailiesSolved.Contains(day.AddDays(run))) run++;
                best = Math.Max(best, run);
            }
            return best;
        }
    }
}
