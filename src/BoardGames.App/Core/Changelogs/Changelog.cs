using System.Globalization;
using System.Reflection;

namespace BoardGames.App.Core.Changelogs;

/// <summary>What a change is to a player; the words the files use.</summary>
public enum ChangeKind { New, Better, Fixed }

public sealed record Change(ChangeKind Kind, string Text);

/// <summary>Everything that changed on one day, and the version the day ended on.</summary>
public sealed record ChangelogDay(DateOnly Date, string Version, IReadOnlyList<Change> Changes);

/// <summary>
/// The site's version and what changed when, from the files in <c>changelog/</c> (one for each update, so
/// that work done side by side never conflicts; see its README). The version is the newest day and how many
/// updates it had: 2026.12.27.3.
/// </summary>
public static class Changelog
{
    private const string Prefix = "BoardGames.Changelog/";

    private static readonly Lazy<IReadOnlyList<ChangelogDay>> _days = new(Load);

    /// <summary>Every day with a change, newest first.</summary>
    public static IReadOnlyList<ChangelogDay> Days => _days.Value;

    public static string Version => Days[0].Version;

    /// <summary>The commit this was built from, shortened; null when the build didn't know it.</summary>
    public static string? Build { get; } = ShortCommit(
        typeof(Changelog).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    internal static string? ShortCommit(string? informationalVersion)
        => informationalVersion?.Split('+') is [_, { Length: >= 7 } commit] ? commit[..7] : null;

    private static IReadOnlyList<ChangelogDay> Load()
    {
        var assembly = typeof(Changelog).Assembly;
        return Read(assembly.GetManifestResourceNames().Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)).Select(name =>
        {
            using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
            return (name[Prefix.Length..], reader.ReadToEnd());
        }));
    }

    /// <summary>Puts the files together by day. A badly named file or line throws, saying which.</summary>
    internal static IReadOnlyList<ChangelogDay> Read(IEnumerable<(string Name, string Text)> files)
        => files.OrderBy(f => f.Name, StringComparer.Ordinal)
            .GroupBy(f => DateOf(f.Name))
            .OrderByDescending(day => day.Key)
            .Select(day => new ChangelogDay(day.Key,
                string.Create(CultureInfo.InvariantCulture, $"{day.Key.Year}.{day.Key.Month}.{day.Key.Day}.{day.Count()}"),
                day.SelectMany(f => ChangesIn(f.Name, f.Text)).OrderBy(c => c.Kind).ToList()))
            .ToList();

    private static DateOnly DateOf(string name)
        => name.Length >= 10 && (name.Length == 10 || name[10] == '-')
            && DateOnly.TryParseExact(name[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw new FormatException($"changelog/{name}.md: the name must start with the date, like 2026-12-27-mouse-trap.md.");

    private static List<Change> ChangesIn(string name, string text)
    {
        var changes = new List<Change>();
        foreach (var line in text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0))
        {
            var kind = Enum.GetValues<ChangeKind>().Cast<ChangeKind?>()
                .FirstOrDefault(k => line.StartsWith($"- {k}: ", StringComparison.Ordinal));
            changes.Add(kind is { } k ? new Change(k, line[$"- {k}: ".Length..].Trim())
                : throw new FormatException($"changelog/{name}.md: a line must start with \"- New: \", \"- Better: \" or \"- Fixed: \", not \"{line}\"."));
        }
        return changes.Count > 0 ? changes : throw new FormatException($"changelog/{name}.md has no changes in it.");
    }
}
