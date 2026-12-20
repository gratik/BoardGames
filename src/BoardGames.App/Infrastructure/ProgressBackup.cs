using System.Text.Json;
using System.Text.Json.Nodes;

namespace BoardGames.App.Infrastructure;

/// <summary>
/// A file of everything this browser keeps for the player (records, achievements, streaks, favourites,
/// settings, the game in progress), to open in another browser or on another device. No accounts: the
/// file is the copy. <c>wwwroot/js/backup.js</c> gathers and writes the values; this checks a file
/// before anything is replaced.
/// </summary>
public static class ProgressBackup
{
    public const string FormatName = "boardgames.progress";
    public const int Version = 1;

    /// <summary>The most a backup file may hold (stats and progress are a few KB; a game in progress a little more).</summary>
    public const int MaxBytes = 2 * 1024 * 1024;

    /// <summary>
    /// Whether a localStorage key belongs in a backup: the app's own keys (<c>ttt_</c> from its
    /// Tic-Tac-Toe days, and <c>bg_</c>), but not the board pictures it caches, which it can draw again.
    /// The same rule is in backup.js.
    /// </summary>
    public static bool IsBackedUp(string key) =>
        (key.StartsWith("ttt_", StringComparison.Ordinal) || key.StartsWith("bg_", StringComparison.Ordinal))
        && !key.StartsWith("bg_preview_", StringComparison.Ordinal)
        && key.Length <= 100;

    /// <summary>What a backup file holds, once checked.</summary>
    public sealed record Contents(IReadOnlyDictionary<string, string> Items, DateTimeOffset? Saved);

    /// <summary>Reads a backup file: its values, or a message saying why it can't be used.</summary>
    public static (Contents? Backup, string? Error) Parse(string? text)
    {
        const string NotOne = "That isn't a Board Games progress file.";
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxBytes) return (null, NotOne);
        JsonNode? root;
        try { root = JsonNode.Parse(text); }
        catch (JsonException) { return (null, NotOne); }
        if (root is not JsonObject file || (string?)file["format"] != FormatName) return (null, NotOne);
        if (file["version"]?.GetValue<int>() is not int version || version > Version)
            return (null, "That progress file comes from a newer version of Board Games.");
        if (file["items"] is not JsonObject items) return (null, NotOne);

        var values = new Dictionary<string, string>();
        foreach (var (key, value) in items)
        {
            if (!IsBackedUp(key)) continue; // anything else in the file is ignored, never written
            if (value is not JsonValue v || !v.TryGetValue<string>(out var s)) return (null, NotOne);
            values[key] = s;
        }
        if (values.Count == 0) return (null, "That progress file is empty.");
        DateTimeOffset? saved = DateTimeOffset.TryParse((string?)file["saved"], out var when) ? when : null;
        return (new Contents(values, saved), null);
    }
}
