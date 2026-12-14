using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Infrastructure;

namespace BoardGames.Tests.Infrastructure;

public class BrowserStorageTests
{
    private sealed record Settings(string Name, int Level);

    [Fact]
    public async Task Json_RoundTrips_AndLocalAndSessionAreSeparate()
    {
        var browser = new FakeBrowser();

        Assert.True(await browser.Storage.WriteJsonAsync("prefs", new Settings("Ann", 3)));
        Assert.True(await browser.Storage.WriteAsync("prefs", "tab only", StorageArea.Session));

        Assert.Equal(new Settings("Ann", 3), await browser.Storage.GetJsonAsync<Settings>("prefs"));
        Assert.Equal("tab only", await browser.Storage.GetAsync("prefs", StorageArea.Session));
        Assert.True(browser.Local.ContainsKey("prefs"));
        Assert.Equal("tab only", browser.Session["prefs"]);
    }

    [Fact]
    public async Task Remove_DeletesTheKey()
    {
        var browser = new FakeBrowser();
        browser.Session["room"] = "ABCDE";

        Assert.True(await browser.Storage.RemoveAsync("room", StorageArea.Session));

        Assert.Empty(browser.Session);
    }

    [Fact]
    public async Task MissingKey_ReadsAsAvailableButEmpty()
    {
        var read = await new FakeBrowser().Storage.ReadJsonAsync<Settings>("nothing");

        Assert.True(read.Available);
        Assert.Null(read.Value);
    }

    [Fact]
    public async Task CorruptJson_ReadsAsEmpty_AndIsRemoved()
    {
        var browser = new FakeBrowser();
        browser.Local["prefs"] = "{not json";

        var read = await browser.Storage.ReadJsonAsync<Settings>("prefs");

        Assert.True(read.Available);
        Assert.Null(read.Value);
        Assert.False(browser.Local.ContainsKey("prefs"));
    }

    [Fact]
    public async Task UnreachableBrowser_NeverThrows_AndSaysSo()
    {
        var browser = new FakeBrowser { Unavailable = true };

        var read = await browser.Storage.ReadJsonAsync<Settings>("prefs");
        Assert.False(read.Available);
        Assert.Null(read.Value);
        Assert.False(await browser.Storage.WriteAsync("prefs", "x"));
        Assert.False(await browser.Storage.RemoveAsync("prefs"));
    }

    [Theory]
    [InlineData(typeof(JSException))]
    [InlineData(typeof(InvalidOperationException))] // prerendering
    [InlineData(typeof(TaskCanceledException))]
    [InlineData(typeof(ObjectDisposedException))]
    public async Task EveryKindOfInteropFailure_IsCaught(Type failure)
    {
        var js = new Mock<IJSRuntime>();
        var ex = failure == typeof(ObjectDisposedException) ? new ObjectDisposedException("circuit") : (Exception)Activator.CreateInstance(failure, "failed")!;
        js.Setup(j => j.InvokeAsync<string?>(It.IsAny<string>(), It.IsAny<object?[]?>())).ThrowsAsync(ex);
        js.Setup(j => j.InvokeAsync<Microsoft.JSInterop.Infrastructure.IJSVoidResult>(It.IsAny<string>(), It.IsAny<object?[]?>())).ThrowsAsync(ex);
        var storage = new BrowserStorage(js.Object, NullLogger<BrowserStorage>.Instance);

        Assert.False((await storage.ReadAsync("key")).Available);
        Assert.False(await storage.WriteAsync("key", "value"));
        Assert.False(await js.Object.TryInvokeVoidAsync("tttSound.play", "move"));
    }

    [Fact]
    public async Task SafeJs_ReportsSuccessAndFailure()
    {
        var browser = new FakeBrowser();
        Assert.True(await browser.TryInvokeVoidAsync("tttSound.play", "move"));
        Assert.Contains(browser.Calls, c => c.Identifier == "tttSound.play");

        browser.Unavailable = true;
        Assert.False(await browser.TryInvokeVoidAsync("tttSound.play", "move"));
        Assert.False((await browser.TryInvokeAsync<bool>("tttEffects.prefersReducedMotion")).Available);
    }
}
