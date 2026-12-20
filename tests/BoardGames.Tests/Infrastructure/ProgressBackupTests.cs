using BoardGames.App.Infrastructure;

namespace BoardGames.Tests.Infrastructure;

/// <summary>Progress files for moving to another device: only the app's own values are ever written back.</summary>
public class ProgressBackupTests
{
    [Fact]
    public void AGoodFile_GivesItsValuesAndDate_AndDropsAnythingThatIsNotTheApps()
    {
        var (backup, error) = ProgressBackup.Parse("""
            {"format":"boardgames.progress","version":1,"saved":"2026-12-20T10:00:00Z",
             "items":{"bg_progress_v1":"{\"a\":1}","ttt_theme":"dark","bg_preview_v3_Chess":"data:…","evil":"x"}}
            """);
        Assert.Null(error);
        Assert.Equal(["bg_progress_v1", "ttt_theme"], backup!.Items.Keys.Order());
        Assert.Equal("dark", backup.Items["ttt_theme"]);
        Assert.Equal(new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero), backup.Saved);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("""{"format":"boardgames.game","version":1,"items":{"bg_x":"1"}}""")] // a saved game, not progress
    [InlineData("""{"format":"boardgames.progress","version":1,"items":{"bg_x":5}}""")] // values are always text
    [InlineData("""{"format":"boardgames.progress","version":1,"items":{"other":"1"}}""")] // nothing of ours
    [InlineData("""{"format":"boardgames.progress","version":9,"items":{"bg_x":"1"}}""")] // from a newer app
    public void OtherFiles_AreTurnedDown(string text)
    {
        var (backup, error) = ProgressBackup.Parse(text);
        Assert.Null(backup);
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Theory]
    [InlineData("ttt_stats_PvC", true)]
    [InlineData("bg_favourites", true)]
    [InlineData("bg_preview_v2_Go", false)]
    [InlineData("theme", false)]
    public void OnlyTheAppsOwnKeys_AreBackedUp(string key, bool expected) => Assert.Equal(expected, ProgressBackup.IsBackedUp(key));
}
