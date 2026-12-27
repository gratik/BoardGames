using BoardGames.App.Components.Dialogs;
using BoardGames.App.Core.Changelogs;

namespace BoardGames.Tests.Core;

public class ChangelogTests : BunitContext
{
    /// <summary>Reads every file in changelog/, so a wrong name or line fails here and not on the site.</summary>
    [Fact]
    public void EveryFileReads_NewestFirst()
    {
        Assert.True(Changelog.Days.Count >= 17);
        Assert.Equal(Changelog.Days.OrderByDescending(d => d.Date), Changelog.Days);
        Assert.All(Changelog.Days, d => Assert.All(d.Changes, c => Assert.NotEmpty(c.Text)));
        Assert.Equal(Changelog.Days[0].Version, Changelog.Version);
    }

    /// <summary>A new game needs a line in changelog/ (see its README), by the name the start screen gives it.</summary>
    [Fact]
    public void EveryGame_IsInTheChangelog()
    {
        var text = string.Join('\n', Changelog.Days.SelectMany(d => d.Changes).Select(c => c.Text));
        var missing = GameCatalog.All.Select(g => g.Name).Where(n => !n.Split(" / ").Any(part => Mentions(text, part)));
        Assert.Empty(missing);
    }

    private static bool Mentions(string text, string name)
        => System.Globalization.CultureInfo.InvariantCulture.CompareInfo.IndexOf(text, name,
            System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0;

    [Fact]
    public void TheVersion_IsTheDayAndHowManyUpdatesItHad()
    {
        var days = Changelog.Read([
            ("2026-12-27-b", "- Fixed: Two\n- New: Three\n"), ("2026-12-26", "- New: One"), ("2026-12-27-a", "- Better: Four\r\n")]);

        Assert.Equal(["2026.12.27.2", "2026.12.26.1"], days.Select(d => d.Version));
        Assert.Equal(["Three", "Four", "Two"], days[0].Changes.Select(c => c.Text)); // new, better, then fixed
    }

    [Theory]
    [InlineData("mouse-trap", "- New: One")]
    [InlineData("2026-13-01-x", "- New: One")]
    [InlineData("2026-12-27mouse", "- New: One")]
    [InlineData("2026-12-27-x", "New: One")]
    [InlineData("2026-12-27-x", "- Changed: One")]
    [InlineData("2026-12-27-x", "")]
    public void AWrongFile_IsRefusedByName(string name, string text)
        => Assert.Contains(name, Assert.Throws<FormatException>(() => Changelog.Read([(name, text)])).Message);

    [Theory]
    [InlineData("1.0.0+5e77cc8aa11", "5e77cc8")]
    [InlineData("1.0.0", null)]
    [InlineData(null, null)]
    public void TheBuild_IsTheShortCommit(string? version, string? expected) => Assert.Equal(expected, Changelog.ShortCommit(version));

    [Fact]
    public void TheDialog_ShowsTheVersionAndEveryDay()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = Render<WhatsNewDialog>();

        Assert.Contains(Changelog.Version, cut.Find(".panel-intro").TextContent);
        Assert.Equal(Changelog.Days.Count, cut.FindAll(".news-day").Count);
        Assert.Contains("26 December 2026", cut.Markup);
    }
}
