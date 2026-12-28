using BoardGames.App.Core.Models;
using BoardGames.App.Core.Progress;

namespace BoardGames.App.Core.Personalities;

/// <summary>Your games against one personality, from your side.</summary>
public sealed record RivalRecord(int Wins = 0, int Losses = 0, int Draws = 0)
{
    public static readonly RivalRecord Empty = new();

    /// <summary>The games you have beaten it at.</summary>
    public HashSet<GameType> BeatenAt { get; init; } = [];

    /// <summary>The last game you played against it, and how that went for you.</summary>
    public GameType? LastGame { get; init; }
    public Outcome? LastOutcome { get; init; }

    public int Played => Wins + Losses + Draws;

    public RivalRecord With(GameType game, Outcome outcome) => new(
        Wins + (outcome == Outcome.Win ? 1 : 0), Losses + (outcome == Outcome.Loss ? 1 : 0), Draws + (outcome == Outcome.Draw ? 1 : 0))
    {
        BeatenAt = outcome == Outcome.Win ? [.. BeatenAt, game] : BeatenAt,
        LastGame = game,
        LastOutcome = outcome,
    };
}

/// <summary>
/// The ladder of rivals: the personalities in order of strength. Beating one at two different games climbs
/// past it. Everyone can be played at any time; only the climbing goes in order.
/// </summary>
public static class RivalLadder
{
    /// <summary>How many different games a rival has to be beaten at.</summary>
    public const int GamesToBeat = 2;

    /// <summary>From the bottom rung to the top.</summary>
    public static IReadOnlyList<Personality> Rungs { get; } =
        [.. new[] { "dozy", "echo", "magpie", "blaze", "duchess" }.Select(id => PersonalityCatalog.Find(id)!)];

    public static bool IsBeaten(PlayerProgress progress, Personality rival) => progress.RivalFor(rival.Id).BeatenAt.Count >= GamesToBeat;

    /// <summary>Rungs climbed: the rivals beaten from the bottom up, with none skipped.</summary>
    public static int Climbed(PlayerProgress progress) => Rungs.TakeWhile(r => IsBeaten(progress, r)).Count();

    /// <summary>The rival to beat next; null at the top.</summary>
    public static Personality? Next(PlayerProgress progress) => Rungs.FirstOrDefault(r => !IsBeaten(progress, r));

    /// <summary>Games a rival can be played at: two-player games against a computer that plays its own hand.</summary>
    public static bool Plays(GameDescriptor game) => game.Type != GameType.OrchardEcho && !GameCatalog.Cooperative(game.Type) && !game.Solo && !GameCatalog.IsHosted(game.Type) && game.SupportedPlayerCounts.Contains(2);
}

/// <summary>What a rival has to say about the games you have already played against it.</summary>
public static class RivalMemory
{
    private static readonly string[] Numbers = ["no", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve"];

    /// <summary>For the start of a game: the last game, or the tally; null at a first meeting.</summary>
    public static string? Greeting(Personality rival, RivalRecord record, Random random)
    {
        if (record.Played == 0) return null;
        string[] about = record.LastOutcome switch { Outcome.Win => rival.LostLast, Outcome.Loss => rival.WonLast, _ => [] };
        return Say([.. about, .. Tally(rival, record)], record, random);
    }

    /// <summary>For the end of a game, <paramref name="record"/> counting it: the tally, once there is something to say about it.</summary>
    public static string? AfterGame(Personality rival, RivalRecord record, Random random) =>
        record.Played < 2 || record.LastOutcome == Outcome.Draw ? null : Say(Tally(rival, record), record, random);

    private static string[] Tally(Personality rival, RivalRecord r) =>
        r.Wins > r.Losses ? rival.Behind : r.Losses > r.Wins ? rival.Ahead : r.Wins > 0 ? rival.AllSquare : [];

    private static string? Say(string[] lines, RivalRecord r, Random random)
    {
        if (lines.Length == 0) return null;
        string line = lines[random.Next(lines.Length)]
            .Replace("{n}", Number(Math.Abs(r.Wins - r.Losses)))
            .Replace("{wins}", Number(r.Wins))
            .Replace("{game}", r.LastGame is { } g ? GameCatalog.Get(g).Name : "that");
        return char.ToUpperInvariant(line[0]) + line[1..];
    }

    private static string Number(int n) => n < Numbers.Length ? Numbers[n] : n.ToString();
}
