using System.Linq;
using BoardGames.App.Core.World;
using Xunit;

namespace BoardGames.Tests.Core;

public class GameTimelineTests
{
    [Fact]
    public void Every_origin_appears_once()
    {
        var entries = GameTimeline.Build().SelectMany(e => e.Games).ToList();
        Assert.Equal(GameOrigins.All.Count, entries.Count);
        Assert.Equal(GameOrigins.All.Count, entries.Distinct().Count());
    }

    [Fact]
    public void Dated_eras_run_oldest_first_and_undated_come_last()
    {
        var eras = GameTimeline.Build();
        var dated = eras.Where(e => e.Games.All(g => g.Year is not null)).SelectMany(e => e.Games).Select(g => g.Year!.Value).ToList();
        Assert.Equal(dated.OrderBy(y => y), dated);
        Assert.Equal("Traditional, date not recorded", eras[^1].Name);
        Assert.All(eras[^1].Games, g => Assert.Null(g.Year));
        Assert.Equal("Senet", GameTimeline.Title(eras[0].Games[0]));
    }

    [Fact]
    public void Year_labels_read_naturally()
    {
        var senet = GameOrigins.All.First(o => o.Game == BoardGames.App.Core.Models.GameType.Senet);
        Assert.Equal("c. 3000 BCE", GameTimeline.YearLabel(senet));
        var ludo = GameOrigins.All.First(o => o.Game == BoardGames.App.Core.Models.GameType.Ludo);
        Assert.Equal("1896", GameTimeline.YearLabel(ludo));
        var hnef = GameOrigins.All.First(o => o.Game == BoardGames.App.Core.Models.GameType.Hnefatafl);
        Assert.Equal("c. 400 CE", GameTimeline.YearLabel(hnef));
    }
}
