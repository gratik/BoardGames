using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.World;

namespace BoardGames.Tests.Core;

public class GameSourcesTests
{
    [Fact]
    public void EveryGameIsInExactlyOneOfAllOrNone()
    {
        foreach (var game in Enum.GetValues<GameType>())
        {
            Assert.True(GameSources.All.ContainsKey(game) ^ GameSources.None.Contains(game),
                $"{game} must be in exactly one source set");
        }

        Assert.All(GameSources.All.Keys, game => Assert.True(Enum.IsDefined(game)));
        Assert.All(GameSources.None, game => Assert.True(Enum.IsDefined(game)));
    }

    [Fact]
    public void EveryListedSourceMatchesAnAnchorInItsHistoryPage()
    {
        foreach (var (game, source) in GameSources.All.Select(e => (e.Key, e.Value)).Concat(GameSources.Dates.Select(e => (e.Key.Game, e.Value))))
        {
            Assert.False(string.IsNullOrWhiteSpace(source.Title));
            Assert.False(string.IsNullOrWhiteSpace(source.Url));
            Assert.True(source.Url.StartsWith("https://", StringComparison.Ordinal) ||
                        source.Url.StartsWith("http://", StringComparison.Ordinal),
                $"{game}: source URL must be absolute");

            var page = HistoryPage(game);
            var anchors = Regex.Matches(File.ReadAllText(page),
                @"<li>\s*<a\s+[^>]*href=""([^""]+)""[^>]*>(.*?)</a>\s*</li>",
                RegexOptions.Singleline);

            var matchingAnchor = anchors.Cast<System.Text.RegularExpressions.Match>().Any(match =>
            {
                var url = WebUtility.HtmlDecode(match.Groups[1].Value);
                var title = WebUtility.HtmlDecode(Regex.Replace(match.Groups[2].Value, @"<[^>]+>", "")).Trim();
                return url == source.Url && title == source.Title;
            });

            Assert.True(matchingAnchor, $"{game}: {source.Title} / {source.Url} is not in one <a> element");
        }
    }

    [Fact]
    public void AllHasNoNullSource()
    {
        Assert.DoesNotContain(GameSources.All.Values, source => source is null);
    }

    [Fact]
    public void EveryDatedSource_BelongsToAnEntryWithAYear() =>
        Assert.All(GameSources.Dates.Keys, k => Assert.NotNull(GameOrigins.All.Single(o => o.Game == k.Game && o.Variant == k.Variant).Year));

    private static string HistoryPage(GameType game)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BoardGames.slnx")))
            dir = dir.Parent;

        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "src", "BoardGames.App", "Components", "History",
            $"{game}History.razor");
    }
}
