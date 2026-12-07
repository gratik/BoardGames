using BoardGames.App.Core.Models;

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

    public int TotalPlayed => Records.Values.Sum(r => r.Played);
    public int TotalWins => Records.Values.Sum(r => r.Wins);
    public int GamesTried => Records.Values.Count(r => r.Played > 0);
}
