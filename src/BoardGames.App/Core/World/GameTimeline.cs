using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.World;

/// <summary>A stretch of history on the timeline, holding the games first made or recorded in it.</summary>
/// <param name="Name">The era's name, such as "The ancient world".</param>
/// <param name="Span">Its years in words, such as "Before 500 CE".</param>
/// <param name="Games">Its games, oldest first. For the last era (no date recorded) they are in alphabetical order.</param>
public sealed record TimelineEra(string Name, string Span, IReadOnlyList<GameOrigin> Games);

/// <summary>The games in the order they were made or first recorded, grouped into eras, from <see cref="GameOrigins"/>.</summary>
public static class GameTimeline
{
    private static readonly (string Name, string Span, int Before)[] Eras =
    [
        ("The ancient world", "Before 500 CE", 500),
        ("The Middle Ages", "500 to 1499", 1500),
        ("Early modern times", "1500 to 1799", 1800),
        ("The 1800s", "1800 to 1899", 1900),
        ("The early 1900s", "1900 to 1949", 1950),
        ("The later 1900s", "1950 to 1999", 2000),
        ("This century", "2000 on", int.MaxValue),
    ];

    /// <summary>The eras that have games, oldest first, then the traditional games whose date nobody recorded.</summary>
    public static IReadOnlyList<TimelineEra> Build()
    {
        var dated = GameOrigins.All.Where(o => o.Year is not null).OrderBy(o => o.Year).ThenBy(o => o.Game.ToString()).ToList();
        var eras = new List<TimelineEra>();
        int from = int.MinValue;
        foreach (var (name, span, before) in Eras)
        {
            var games = dated.Where(o => o.Year >= from && o.Year < before).ToList();
            if (games.Count > 0) eras.Add(new TimelineEra(name, span, games));
            from = before;
        }
        var undated = GameOrigins.All.Where(o => o.Year is null).OrderBy(o => Title(o)).ToList();
        if (undated.Count > 0) eras.Add(new TimelineEra("Traditional, date not recorded", "Played for generations", undated));
        return eras;
    }

    /// <summary>The year as the timeline shows it: "c. 3000 BCE", "1904", "c. 1550".</summary>
    public static string YearLabel(GameOrigin o)
    {
        if (o.Year is not int y) return "";
        string year = y < 0 ? $"{-y} BCE" : y < 1000 ? $"{y} CE" : y.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return o.Exact ? year : $"c. {year}";
    }

    /// <summary>The name shown for an entry: the game's name, with the rules variant when it has its own home.</summary>
    public static string Title(GameOrigin o)
    {
        string name = BoardGames.App.Core.Models.GameCatalog.Get(o.Game).Name;
        return o.Variant is null ? name : $"{name}: {o.Variant}";
    }
}
