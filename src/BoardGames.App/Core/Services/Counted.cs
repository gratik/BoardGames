namespace BoardGames.App.Core.Services;

/// <summary>A number with its word, for the texts players read: "1 card", "2 cards".</summary>
public static class Counted
{
    /// <param name="many">The word for any number but one, when adding an s won't do.</param>
    public static string Of(int n, string one, string? many = null) => $"{n} {(n == 1 ? one : many ?? one + "s")}";
}
