using BoardGames.App.Core.Services;

namespace BoardGames.Tests.Core;

public class CoreAssemblyTests
{
    [Fact]
    public void EngineAndCatalogLoadWithoutTheWebHost()
    {
        var core = typeof(GameEngine).Assembly;
        Assert.Equal("BoardGames.Core", core.GetName().Name);
        Assert.Same(core, typeof(GameCatalog).Assembly);
        Assert.DoesNotContain(core.GetReferencedAssemblies(), reference =>
            reference.Name == "BoardGames.App" || reference.Name!.StartsWith("Microsoft.AspNetCore", System.StringComparison.Ordinal));
        Assert.All(GameCatalog.All, game => Assert.Same(game, GameCatalog.Get(game.Type)));
    }
}
