namespace BoardGames.App.Core.Models;

/// <summary>
/// A time control: each player starts with <see cref="Minutes"/> on their clock and gains
/// <see cref="IncrementSeconds"/> every time they hand the turn over ("5+3" is five minutes plus three
/// seconds a move). Two-player games only; see <see cref="Services.GameClock"/>.
/// </summary>
public sealed record TimeControl(int Minutes, int IncrementSeconds)
{
    /// <summary>The choices on offer, quickest first.</summary>
    public static IReadOnlyList<TimeControl> Presets { get; } =
        [new(1, 0), new(3, 2), new(5, 3), new(10, 5), new(15, 10), new(30, 0)];

    public TimeSpan Initial => TimeSpan.FromMinutes(Minutes);
    public TimeSpan Increment => TimeSpan.FromSeconds(IncrementSeconds);

    /// <summary>"5+3": how the time control is written, and how it is saved.</summary>
    public string Name => $"{Minutes}+{IncrementSeconds}";

    /// <summary>The preset written as <paramref name="name"/>, or null (no clock) for anything else.</summary>
    public static TimeControl? Parse(string? name) => Presets.FirstOrDefault(p => p.Name == name);
}
