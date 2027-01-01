using BoardGames.App.Core.Models;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Xunit.Abstractions;

namespace BoardGames.SmokeTests;

/// <summary>
/// Loads every game on the 3D board in a real (headless) browser and fails on any console error
/// or uncaught exception. Uses the Edge or Chrome already installed on the machine, so no browser
/// download is needed; the test is skipped (passes with a note) when neither can be started.
/// </summary>
public sealed class BoardSmokeTests(ITestOutputHelper output) : IAsyncLifetime
{
    /// <summary>
    /// How many browsers share out the games. On one machine they run side by side; CI gives each a machine of its
    /// own (SMOKE_SHARE = 0, 1 or 2), because three at once drew too slowly there. The matrix in ci.yml must list them all.
    /// </summary>
    private const int Browsers = 3;

    private WebApplicationFactory<Program>? _factory;
    private string _baseUrl = "";

    public Task InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>();
        _factory.UseKestrel(0);
        _factory.StartServer();
        var addresses = _factory.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!;
        _baseUrl = addresses.Addresses.First(a => a.StartsWith("http://"));
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null) await _factory.DisposeAsync();
    }

    [Fact]
    [Trait("Category", "Smoke")]
    public async Task LobbyFiltersAndGameNight_WorkOnAPhone()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await LaunchInstalledBrowserAsync(playwright);
        if (browser is null)
        {
            Assert.False(Environment.GetEnvironmentVariable("CI") == "true");
            output.WriteLine("Skipped: browser unavailable.");
            return;
        }
        var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 390, Height = 844 } });
        var errors = new List<string>();
        page.PageError += (_, e) => errors.Add(e);
        await page.GotoAsync(_baseUrl);
        await page.Locator(".lobby-traits").WaitForAsync();
        await page.Locator("[aria-label='How many players']").SelectOptionAsync("3");
        await page.Locator("[aria-label='How long a game takes']").SelectOptionAsync("15");
        await page.Locator(".lobby-surprise").ClickAsync();
        await page.Locator(".pick > strong").WaitForAsync();
        Assert.Contains("3 players", await page.Locator(".pick > strong").InnerTextAsync());
        Assert.Equal(0, await page.Locator(".lobby-card-wrap:visible .lobby-card-name").GetByText("Chess", new() { Exact=true }).CountAsync());
        await page.Locator(".night summary").ClickAsync();
        await page.Locator(".night input").First.FillAsync("Ada");
        await page.Locator(".night").ScrollIntoViewIfNeededAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= innerWidth"));
        if (Environment.GetEnvironmentVariable("BOARDGAMES_PREVIEW_DIR") is { } dir)
        {
            await page.Locator(".night").ScreenshotAsync(new() { Path = Path.Combine(dir, "night.png") });
            await page.Locator(".pick").ScreenshotAsync(new() { Path = Path.Combine(dir, "pick.png") });
        }
        await page.GetByText("Start local series", new() { Exact = true }).ClickAsync();
        await page.Locator("[aria-label=Scoreboard]").WaitForAsync();
        Assert.Contains("Ada", await page.Locator("[aria-label=Scoreboard]").InnerTextAsync());
        await page.WaitForFunctionAsync("() => Object.keys(localStorage).some(k => k.startsWith('bg_table_v1_'))");
        await page.ReloadAsync();
        await page.Locator(".lobby").WaitForAsync();
        await page.Locator(".saved-play").First.ClickAsync();
        await page.Locator("[aria-label=Scoreboard]").WaitForAsync();
        Assert.Contains("Ada", await page.Locator("[aria-label=Scoreboard]").InnerTextAsync());
        Assert.Empty(errors);
    }

    /// <summary>From the start screen to a finished handheld game, with taps and keys, and the best score kept.</summary>
    [Fact]
    [Trait("Category", "Smoke")]
    public async Task Handheld_OpensFromTheStartScreen_AndPlaysOnAPhone()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await LaunchInstalledBrowserAsync(playwright);
        if (browser is null)
        {
            Assert.False(Environment.GetEnvironmentVariable("CI") == "true");
            output.WriteLine("Skipped: browser unavailable.");
            return;
        }
        var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 390, Height = 844 }, HasTouch = true });
        var errors = new List<string>();
        page.PageError += (_, e) => errors.Add(e);
        page.Console += (_, m) => { if (m.Type == "error") errors.Add(m.Text); };
        await page.GotoAsync(_baseUrl);
        await page.Locator("#boot-screen").WaitForAsync(new() { State = WaitForSelectorState.Detached });
        await page.Locator("#lobby-tab-handhelds").ClickAsync();
        await page.Locator($".shelf-card[href='{BoardGames.App.Core.Handhelds.HandheldCatalog.All[0].Url}']").ClickAsync();
        await page.Locator("body[data-state=clock] .seg.is-on").First.WaitForAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= innerWidth"));

        // The blanket starts on the left. A finger on the screen's right half moves it one place, a button and a key back.
        await page.Locator("#game-a").TapAsync();
        await page.Locator("[data-seg=blanket-0].is-on").WaitForAsync(new() { State = WaitForSelectorState.Attached });
        var screen = (await page.Locator("#screen").BoundingBoxAsync())!;
        await page.Touchscreen.TapAsync(screen.X + screen.Width * 0.8f, screen.Y + screen.Height / 2);
        await page.Locator("[data-seg=blanket-1].is-on").WaitForAsync(new() { State = WaitForSelectorState.Attached });
        await page.Locator(".pad-right").TapAsync();
        await page.Locator("[data-seg=blanket-2].is-on").WaitForAsync(new() { State = WaitForSelectorState.Attached });
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.PressAsync("a");
        await page.Locator("[data-seg=blanket-0].is-on").WaitForAsync(new() { State = WaitForSelectorState.Attached });

        // Space pauses, even just after a button was pressed.
        await page.Keyboard.PressAsync(" ");
        await page.Locator("body[data-state=paused]").WaitForAsync();
        await page.Keyboard.PressAsync(" ");
        await page.Locator("body[data-state=playing]").WaitForAsync();

        // Left there, it catches first bounces until three owlets have missed their second.
        await page.Locator("body[data-state=over]").WaitForAsync(new() { Timeout = 60000 });
        Assert.NotEqual("0", await page.Locator("#best-a").InnerTextAsync());
        await page.ReloadAsync();
        await page.Locator("body[data-state=clock] .seg.is-on").First.WaitForAsync();
        Assert.NotEqual("0", await page.Locator("#best-a").InnerTextAsync());

        // Every handheld opens and starts, and the four-cornered ones answer to buttons, taps and keys.
        foreach (var game in BoardGames.App.Core.Handhelds.HandheldCatalog.All)
        {
            await page.GotoAsync($"{_baseUrl}/{game.Url}");
            await page.Locator("body[data-state=clock] .seg.is-on").First.WaitForAsync();
            Assert.Equal(game.Name, await page.Locator("#name").InnerTextAsync());
            await page.Locator("#game-b").TapAsync();
            await page.Locator("body[data-state=playing]").WaitForAsync();
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= innerWidth"), game.Name);
            if (game.Id != "windfall") continue;
            Task Basket(string corner) => page.Locator($"[data-seg=basket-{corner}].is-on").WaitForAsync(new() { State = WaitForSelectorState.Attached });
            await page.Locator(".pad-ur").TapAsync();
            await Basket("ur");
            await page.Keyboard.PressAsync("a");
            await Basket("ll");
            await page.Keyboard.PressAsync("ArrowUp");
            await Basket("ul");
            var glass = (await page.Locator("#screen").BoundingBoxAsync())!;
            await page.Touchscreen.TapAsync(glass.X + glass.Width * 0.8f, glass.Y + glass.Height * 0.8f);
            await Basket("lr");
        }
        Assert.Empty(errors);
    }

    [Fact]
    [Trait("Category", "Smoke")]
    public async Task Tabletop_PlaysOnAPhone()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await LaunchInstalledBrowserAsync(playwright);
        if (browser is null)
        {
            Assert.False(Environment.GetEnvironmentVariable("CI") == "true");
            output.WriteLine("Skipped: browser unavailable.");
            return;
        }

        var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 390, Height = 844 }, HasTouch = true });
        var errors = new List<string>();
        page.PageError += (_, e) => errors.Add(e);
        page.Console += (_, m) => { if (m.Type == "error") errors.Add(m.Text); };
        await page.Clock.InstallAsync();
        async Task ExpectSprite(string sprite)
        {
            // During the initial shield the sprite blinks off for 120 ms.
            var visible = page.Locator($"body[data-state=playing][data-lit~={sprite}]");
            for (int i = 0; i < 12 && !await visible.IsVisibleAsync(); i++)
                await page.Clock.RunForAsync(16);
            Assert.True(await visible.IsVisibleAsync(), $"Expected {sprite}, saw {await page.Locator("body").GetAttributeAsync("data-lit")}");
        }
        foreach (var game in BoardGames.App.Core.Handhelds.HandheldCatalog.Tabletops)
        {
            await page.GotoAsync($"{_baseUrl}/{game.Url}");
            await page.Locator("body[data-state=demo][data-lit]").WaitForAsync();
            Assert.Equal(game.Name, await page.Locator("#name").InnerTextAsync());
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= innerWidth"), game.Name);

            // Keep the 120 ms key repeat independent of the speed of the CI browser.
            var now = await page.EvaluateAsync<long>("Date.now()");
            await page.Clock.PauseAtAsync(DateTimeOffset.FromUnixTimeMilliseconds(now + 60_000).UtcDateTime);
            // The joystick, leant to the right, moves the player; a key brings it back.
            await page.Locator("#game-a").TapAsync();
            await page.Clock.RunForAsync(32);
            // Where the player starts, as far right as they go, one step back, and what the second button lights.
            var (start, right, back, second) = game.Id switch
            {
                "lantern-deep" => ("sub-1-2", "sub-3-2", "sub-2-2", "charge-"),
                "frost-watch" => ("fox-4", "fox-8", "fox-7", "glare-"),
                "firefox-f7" => ("ship-4-5", "ship-8-5", "ship-7-5", "boostflash-"),
                "sky-raid" => ("ship-2-4", "ship-8-4", "ship-7-4", "pulse-0"),
                "rivet-run" => ("climber-4-6", "climber-8-6", "climber-7-6", "alarmflash-"),
                "sentinel-drift" => ("ship-5-4", "ship-10-4", "ship-9-4", "shieldflash-"),
                "circuit-trace" => ("player-2-4", "player-4-4", "player-3-4", "zapflash-"),
                "high-noon-lane" => ("gunslinger-1-4", "gunslinger-8-4", "gunslinger-7-4", "rollflash-"),
                "munch-vault" => ("p-3-4-0", "p-6-4-c", "p-5-4-1", "scared-"),
                "redline-run" => ("car-me-2", "car-me-4", "car-me-3", "aura-"),
                "egg-guard" => ("keeper-2-3", "keeper-4-3", "keeper-3-3", "flare-"),
                "grid-trio" => ("hero-2-4", "hero-6-4", "hero-5-4", "emp-"),
                "treble-trouble" => ("hound-2-3", "hound-6-3", "hound-5-3", "chime-"),
                "quay-bout" => ("boxer-2", "boxer-4", "boxer-3", "flurry-"),
                "fuse-sprint" => ("runner-1-3", "runner-6-3", "runner-5-3", "douse-"),
                "juggle-ring" => ("juggler-3", "juggler-6", "juggler-5", "spin-"),
                "barrel-top" => ("ape-2", "ape-4", "ape-3", "roar-"),
                "corner-clash" => ("p1-2", "p1-4", "p1-3", "guard-"),
                "mist-match" => ("sprayer-2", "sprayer-6", "sprayer-5", "fan-"),
                "rink-rivals" => ("skater-2", "skater-6", "skater-5", "wall-"),
                "pipe-leap" => ("hero-1-3", "hero-6-3", "hero-5-3", "dash-"),
                _ => throw new InvalidOperationException($"Say how {game.Name} starts."),
            };
            await ExpectSprite(start);
            var stick = (await page.Locator("#stick").BoundingBoxAsync())!;
            await page.Mouse.MoveAsync(stick.X + stick.Width / 2, stick.Y + stick.Height / 2);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(stick.X + stick.Width * 0.9f, stick.Y + stick.Height / 2);
            await page.Clock.RunForAsync(1056);
            await ExpectSprite(right);
            await page.Mouse.UpAsync();
            await page.Keyboard.PressAsync("ArrowLeft");
            await page.Clock.RunForAsync(32);
            await ExpectSprite(back);
            await page.Locator("#drop").TapAsync();
            await page.Clock.RunForAsync(32);
            await page.Locator($"body[data-lit*={second}]").WaitForAsync();
            await page.Keyboard.PressAsync("p");
            await page.Locator("body[data-state=paused]").WaitForAsync();
            if (game.Id is "high-noon-lane" or "corner-clash" or "mist-match" or "rink-rivals")
            {
                await page.Locator("#game-duel").TapAsync();
                await page.Locator("body[data-duel]").WaitForAsync();
                if (game.Id == "high-noon-lane")
                {
                    await page.Keyboard.PressAsync("ArrowRight");
                    await page.Locator("[data-action=left2]").TapAsync();
                    await page.Clock.RunForAsync(32);
                    await page.Locator("body[data-lit~=gunslinger-2-4][data-lit~=bandit-6-0]").WaitForAsync();
                }
                else
                {
                    await page.Keyboard.PressAsync("ArrowRight");
                    await page.Locator("[data-action=left2]").TapAsync();
                    await page.Clock.RunForAsync(32);
                }
                Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= innerWidth"), $"{game.Name} duel");
            }
            await page.Clock.ResumeAsync();
        }
        Assert.Empty(errors);
    }

    [Fact]
    [Trait("Category", "Smoke")]
    public async Task Vectrex_PlaysOnAPhone()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await LaunchInstalledBrowserAsync(playwright);
        if (browser is null)
        {
            Assert.False(Environment.GetEnvironmentVariable("CI") == "true");
            output.WriteLine("Skipped: browser unavailable.");
            return;
        }
        var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 390, Height = 844 }, HasTouch = true });
        var errors = new List<string>();
        page.PageError += (_, e) => errors.Add(e);
        page.Console += (_, m) => { if (m.Type == "error") errors.Add(m.Text); };
        foreach (var game in BoardGames.App.Core.Handhelds.HandheldCatalog.Vectrex)
        {
            await page.GotoAsync($"{_baseUrl}/{game.Url}");
            await page.Locator("body[data-state=demo][data-vector]").WaitForAsync();
            Assert.Equal(game.Name, await page.Locator("#name").InnerTextAsync());
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= innerWidth"), game.Name);
            for (int b = 1; b <= 4; b++)
            {
                var label = (await page.Locator($"#button-{b} span").InnerTextAsync()).Trim();
                Assert.False(string.IsNullOrWhiteSpace(label), $"{game.Name}: button {b} label is empty");
            }
            await page.Locator("#game-a").TapAsync();
            await page.Locator("body[data-state=playing]").WaitForAsync();
            if (game.Id == "star-sapper")
            {
                const string position = "document.body.dataset.vector.split(':').slice(3, 5).join(':')";
                var before = await page.EvaluateAsync<string>("() => " + position);
                await page.Locator("#button-3").DispatchEventAsync("pointerdown", new { pointerId = 1, pointerType = "touch" });
                await page.Locator("#button-3.is-down").WaitForAsync();
                await page.WaitForFunctionAsync("before => " + position + " !== before", before);
                await page.Locator("#button-3").DispatchEventAsync("pointerup", new { pointerId = 1, pointerType = "touch" });
                await page.WaitForFunctionAsync("() => !document.querySelector('#button-3')?.classList.contains('is-down')");
            }
            else
            {
                await page.Locator("#button-4").DispatchEventAsync("pointerdown", new { pointerId = 1, pointerType = "touch" });
                await page.Locator("#button-4.is-down").WaitForAsync();
                await page.WaitForTimeoutAsync(80);
                await page.Locator("#button-4").DispatchEventAsync("pointerup", new { pointerId = 1, pointerType = "touch" });
            }
            await page.Locator("#pause").TapAsync();
            await page.Locator("body[data-state=paused]").WaitForAsync();
        }
        Assert.Empty(errors);
    }

    [Fact]
    [Trait("Category", "Smoke")]
    public async Task EmbeddedArcade_HasNoNestedVerticalScrollbar()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await LaunchInstalledBrowserAsync(playwright);
        if (browser is null)
        {
            Assert.False(Environment.GetEnvironmentVariable("CI") == "true");
            output.WriteLine("Skipped: browser unavailable.");
            return;
        }
        var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 1280, Height = 720 } });
        // One representative from every single standalone shelf (all 27 shelves, B-572..B-579).
        string[] reps = [
            "flying-lessons", "lantern-deep", "star-sapper", "claw-crane",
            "hangman", "crokinole", "paper-soccer", "chime-memory",
            "whitewash-towers", "table-golf", "lights-out", "brick-wall",
            "reaction-lab", "caesar-crack", "orbit-sling", "duck-pond",
            "compass-rose", "teletype-race", "pixel-mosaic", "flag-match",
            "interval-ear", "analog-read", "tangram-fit", "cuneiform-clay",
            "orrery-planets", "star-courier", "lantern-hollow",
        ];
        foreach (var id in reps)
        {
            await page.GotoAsync($"{_baseUrl}/?arcade={id}");
            await page.Locator("#arcade-cabinet-frame").WaitForAsync();
            try
            {
                await page.WaitForFunctionAsync(@"() => {
                    const f = document.getElementById('arcade-cabinet-frame');
                    if (!f || !f.contentDocument || f.contentDocument.readyState !== 'complete') return false;
                    const doc = f.contentDocument;
                    return !(doc.documentElement.scrollHeight > f.clientHeight + 8 && getComputedStyle(doc.documentElement).overflowY !== 'hidden');
                }", null, new() { Timeout = 5000 });
            }
            catch (TimeoutException) { }
            var hasNestedScroll = await page.EvaluateAsync<bool>(@"() => {
                const f = document.getElementById('arcade-cabinet-frame');
                if (!f || !f.contentDocument) return true;
                const doc = f.contentDocument;
                return doc.documentElement.scrollHeight > f.clientHeight + 8 && getComputedStyle(doc.documentElement).overflowY !== 'hidden';
            }");
            Assert.False(hasNestedScroll, $"Embedded arcade '{id}' has a nested vertical scrollbar.");
        }
    }

    [Fact]
    [Trait("Category", "Smoke")]
    public async Task KeyboardOnly_CanStartGame_AndPlayFirstMove()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await LaunchInstalledBrowserAsync(playwright);
        if (browser is null)
        {
            Assert.False(Environment.GetEnvironmentVariable("CI") == "true");
            output.WriteLine("Skipped: browser unavailable.");
            return;
        }
        var page = await browser.NewPageAsync();
        await OpenBoardForKeyboardAsync(page);

        var cell = page.Locator(".cell").First;
        await cell.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Assertions.Expect(cell).ToHaveAttributeAsync("aria-disabled", "true");
        await page.WaitForFunctionAsync("() => (document.querySelector('.sr-only[role=status]')?.textContent || '').trim().length > 0");
        var status = (await page.Locator(".sr-only[role=status]").First.InnerTextAsync()).Trim();
        Assert.False(string.IsNullOrWhiteSpace(status));
    }

    [Fact]
    [Trait("Category", "Smoke")]
    public async Task KeyboardOnly_AnnouncesStatusOnBoardMoves()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await LaunchInstalledBrowserAsync(playwright);
        if (browser is null)
        {
            Assert.False(Environment.GetEnvironmentVariable("CI") == "true");
            output.WriteLine("Skipped: browser unavailable.");
            return;
        }

        var page = await browser.NewPageAsync();
        await OpenBoardForKeyboardAsync(page);

        var status = page.Locator(".sr-only[role=status]").First;
        await status.WaitForAsync();
        var cell = page.Locator(".cell").First;
        await cell.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Assertions.Expect(cell).ToHaveAttributeAsync("aria-disabled", "true");
        await page.WaitForFunctionAsync("() => (document.querySelector('.sr-only[role=status]')?.textContent || '').trim().length > 0");
        var first = (await status.InnerTextAsync()).Trim();
        Assert.False(string.IsNullOrWhiteSpace(first));

        await page.Keyboard.PressAsync("ArrowRight");
        var next = page.Locator(".cell").Nth(1);
        await Assertions.Expect(next).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Assertions.Expect(next).ToHaveAttributeAsync("aria-disabled", "true");
        await page.WaitForFunctionAsync("() => (document.querySelector('.sr-only[role=status]')?.textContent || '').trim().length > 0");
        await Assertions.Expect(status).Not.ToHaveTextAsync(first);
        var second = (await status.InnerTextAsync()).Trim();
        Assert.False(string.IsNullOrWhiteSpace(second));
    }

    [Fact]
    [Trait("Category", "Smoke")]
    public async Task HomeworldsPrivateRoleFitsOnAPhone()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await LaunchInstalledBrowserAsync(playwright);
        if (browser is null)
        {
            Assert.False(Environment.GetEnvironmentVariable("CI") == "true");
            output.WriteLine("Skipped: browser unavailable.");
            return;
        }
        var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 375, Height = 812 } });
        await page.GotoAsync(_baseUrl);
        await LeaveStartScreenAsync(page);
        await OpenGamePickerAsync(page);
        var item = page.Locator(".game-picker-menu [role=menuitemradio]").Filter(new() { HasText = "Homeworlds" }).First;
        await PickNewGameAsync(page, item, "Homeworlds");
        for (var attempt = 0; attempt < 10 && await page.Locator(".start-backdrop").CountAsync() > 0; attempt++)
        {
            var friend = page.Locator(".start-choice[data-choice=Friend]");
            if (await friend.IsVisibleAsync()) await friend.ClickAsync();
            try { await page.Locator(".start-backdrop").WaitForAsync(new() { State = WaitForSelectorState.Detached, Timeout = 1500 }); }
            catch (TimeoutException) { }
        }
        await page.Locator(".start-backdrop").WaitForAsync(new() { State = WaitForSelectorState.Detached });
        await page.Locator(".header-settings-toggle").ClickAsync();
        await page.Locator(".variant-select").SelectOptionAsync("2");
        await page.GetByText("Deal roles", new() { Exact = true }).WaitForAsync(new() { State = WaitForSelectorState.Attached });
        await page.Locator(".player-count-select").SelectOptionAsync("4");
        await page.Locator(".status-roles .player-plate").Nth(3).WaitForAsync(new() { State = WaitForSelectorState.Attached });
        await page.Locator(".settings-drawer-head button").ClickAsync();
        await page.GetByText("Deal roles", new() { Exact = true }).ClickAsync();
        await page.GetByText("Show my role", new() { Exact = true }).ClickAsync();
        var peek = page.Locator(".status-roles button");
        await page.WaitForFunctionAsync("() => document.querySelector('.status-roles button')?.textContent.includes('Hide')");
        Assert.Contains("first star", await page.Locator(".phase-hint").InnerTextAsync());
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= innerWidth"));
        await peek.ClickAsync();
        await page.GetByText("Show my role", new() { Exact = true }).WaitForAsync();
    }

    [Fact]
    [Trait("Category", "Smoke")]
    public async Task EveryGame_RendersIn3D_WithoutConsoleErrors()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var first = await LaunchInstalledBrowserAsync(playwright);
        if (first is null)
        {
            // On a developer's machine without a browser, skip; in CI a missing browser is a broken setup.
            Assert.False(Environment.GetEnvironmentVariable("CI") == "true", "CI has no Edge or Chrome to run the smoke test with.");
            output.WriteLine("Skipped: no installed Edge or Chrome could be started.");
            return;
        }

        int? only = int.TryParse(Environment.GetEnvironmentVariable("SMOKE_SHARE"), out var mine) ? mine : null;
        Assert.True(only is null or (>= 0 and < Browsers), $"SMOKE_SHARE must be 0 to {Browsers - 1}.");
        int[] wanted = only is { } one ? [one] : [.. Enumerable.Range(0, Browsers)];
        var shares = await Task.WhenAll(wanted.Select(async share =>
        {
            if (share == wanted[0]) return await CheckGamesAsync(first, share);
            await using var browser = await LaunchInstalledBrowserAsync(playwright);
            Assert.NotNull(browser);
            return await CheckGamesAsync(browser, share);
        }));

        Assert.Equal(Enumerable.Range(0, GameCatalog.All.Count).Where(k => wanted.Contains(k % Browsers)), shares.SelectMany(s => s.Checked).Order());
        var errors = shares.SelectMany(s => s.Errors).ToList();
        Assert.True(errors.Count == 0, "Problems found:\n" + string.Join("\n", errors));
    }

    /// <summary>Opens every <see cref="Browsers"/>th game, starting from this share's own number.</summary>
    private async Task<(List<int> Checked, List<string> Errors)> CheckGamesAsync(IBrowser browser, int share)
    {
        var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 1280, Height = 860 } });
        var errors = new List<string>();
        page.Console += (_, msg) => { if (msg.Type == "error") errors.Add($"console: {msg.Text}"); };
        page.PageError += (_, err) => errors.Add($"page error: {err}");

        await page.GotoAsync(_baseUrl);
        await LeaveStartScreenAsync(page);
        Assert.True(await page.EvaluateAsync<bool>("() => !!document.createElement('canvas').getContext('webgl2')"),
            "The browser has no WebGL, so the 3D board can't be tested.");

        var checkedGames = new List<int>();
        for (var k = share; k < GameCatalog.All.Count; k += Browsers)
        {
            await OpenGamePickerAsync(page);
            var item = page.Locator(".game-picker-menu [role=menuitemradio]").Nth(k);
            var name = (await item.Locator(".game-picker-item-name").TextContentAsync()
                        ?? await item.TextContentAsync() ?? $"#{k}").Trim();
            var before = errors.Count;
            var step = "picking the game";
            try
            {
                if (k == 0) await item.ClickAsync(); // the game already open
                else // the others ask how to play the first time
                {
                    await PickNewGameAsync(page, item, name);
                    step = "choosing how to play";
                    var friend = page.Locator(".start-choice[data-choice=Friend]");
                    await (await friend.CountAsync() > 0 ? friend : page.Locator(".start-choice[data-choice=Computer]")).ClickAsync();
                }

                // The board card with its canvas, then a moment for the scene to build and animate in.
                // Switching games replaces the canvas, so wait for it again rather than holding on to the old one.
                step = "showing the board";
                var canvas = page.Locator(".game-card canvas");
                await canvas.WaitForAsync(new() { State = WaitForSelectorState.Attached, Timeout = 15000 });
                await page.WaitForTimeoutAsync(1500);
                await canvas.WaitForAsync(new() { State = WaitForSelectorState.Attached, Timeout = 15000 });
                // If the renderer fails to start, the board falls back to the flat grid and hides the canvas.
                if (!await canvas.IsVisibleAsync())
                    errors.Add($"{name}: the 3D board did not start (fell back to the flat grid)");

                if (name == "Connect Four")
                {
                    var cells = page.Locator("[role=grid] .cell");
                    Assert.Equal(49, await cells.CountAsync());
                    await page.Locator(".header-settings-toggle").ClickAsync();
                    await page.Locator(".variant-select").SelectOptionAsync("1");
                    await page.Locator(".settings-drawer-head button").ClickAsync();
                    await page.WaitForFunctionAsync("() => document.querySelectorAll('[role=grid] .cell').length === 42");
                    await cells.Last.FocusAsync();
                    await page.Keyboard.PressAsync("Control+Home");
                    Assert.Equal("7", await page.Locator(".cell:focus").GetAttributeAsync("data-index"));
                    await canvas.WaitForAsync();
                }

                step = "clicking a cell";
                // Hover a cell and click it, so markers, picking and (where legal) a move are exercised too.
                var box = await canvas.BoundingBoxAsync(new() { Timeout = 15000 });
                if (box is not null)
                {
                    await page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
                    await page.WaitForTimeoutAsync(300);
                }
                await page.Locator("[role=grid] .cell").First.ClickAsync(new() { Force = true });
                await page.WaitForTimeoutAsync(700);
            }
            catch (TimeoutException ex)
            {
                // Name the game instead of stopping at the first slow one with only a stack trace.
                errors.Add($"{name}: timed out {step} ({ex.Message.Split('\n')[0]})");
            }

            output.WriteLine($"{name}: {(errors.Count == before ? "ok" : "errors")}");
            checkedGames.Add(k);
        }

        return (checkedGames, errors);
    }

    /// <summary>
    /// A fresh browser opens on the start screen, whose header has no game menu: open the first game's card. As
    /// with the menu, a click before the page is connected does nothing, so keep clicking until the start screen
    /// has gone (the prerendered page can show the menu for a moment before the start screen replaces it).
    /// </summary>
    private static async Task LeaveStartScreenAsync(IPage page)
    {
        var lobby = page.Locator(".lobby");
        await page.WaitForSelectorAsync(".lobby-card");
        var picker = page.Locator(".game-picker-button");
        // The start screen is also gone for a moment while the connected page replaces the prerendered one, so it
        // has been left only when the game menu's button is there too.
        for (var attempt = 0; attempt < 20 && (await lobby.IsVisibleAsync() || !await picker.IsVisibleAsync()); attempt++)
        {
            // The card asks how to play; the first click may have gone before the page was connected.
            var friend = page.Locator(".start-choice[data-choice=Friend]");
            try
            {
                if (!await friend.IsVisibleAsync()) await page.Locator(".lobby-card").First.ClickAsync(new() { Timeout = 3000 });
                await friend.ClickAsync(new() { Timeout = 1500 });
                await lobby.WaitForAsync(new() { State = WaitForSelectorState.Detached, Timeout = 1500 });
                await picker.WaitForAsync(new() { Timeout = 1500 });
            }
            catch (TimeoutException) { }
        }
        await picker.WaitForAsync(new() { Timeout = 5000 });
    }

    /// <summary>
    /// Picks a game from the open menu and waits for the question how to play. On a slow machine the menu may have
    /// been clicked twice before it showed: the second click then closes it just as the game is picked, and the pick
    /// is lost (the likely cause of a stopped deploy on 2026-12-27). So open the menu and pick again when no question comes.
    /// </summary>
    private async Task PickNewGameAsync(IPage page, ILocator item, string name)
    {
        var dialog = page.Locator(".start-dialog");
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await item.ClickAsync(new() { Timeout = 5000 });
                await dialog.WaitForAsync(new() { Timeout = 5000 });
                return;
            }
            catch (TimeoutException) when (attempt < 3)
            {
                if (await dialog.IsVisibleAsync()) return;
                output.WriteLine($"{name}: no question how to play after pick {attempt}, picking again");
                await OpenGamePickerAsync(page);
            }
        }
    }

    /// <summary>
    /// Opens the game menu. The page is drawn before it is connected to the server, and a click in that gap does
    /// nothing, so keep clicking until the menu shows (found on CI, 2026-12-14).
    /// </summary>
    private static async Task OpenGamePickerAsync(IPage page)
    {
        var menu = page.Locator(".game-picker-menu");
        for (var attempt = 0; attempt < 20 && !await menu.IsVisibleAsync(); attempt++)
        {
            // On a slow machine the menu can open after the wait below, just as the next click starts;
            // its backdrop then blocks that click, so give up quickly and look again.
            try
            {
                await page.ClickAsync(".game-picker-button", new() { Timeout = 3000 });
                await menu.WaitForAsync(new() { Timeout = 1500 });
            }
            catch (TimeoutException) { }
        }
        await menu.WaitForAsync(new() { Timeout = 5000 });
    }

    private async Task OpenBoardForKeyboardAsync(IPage page)
    {
        await page.GotoAsync(_baseUrl);
        // The initial grid is prerendered and cannot accept input. A fresh browser
        // opens the lobby once connected, then the first card offers a local game.
        var card = page.Locator(".lobby-card").First;
        var friend = page.Locator(".start-choice[data-choice=Friend]");
        await card.WaitForAsync();
        for (int attempt = 0; attempt < 5 && !await friend.IsVisibleAsync(); attempt++)
        {
            await card.PressAsync("Enter");
            try { await friend.WaitForAsync(new() { Timeout = 1500 }); }
            catch (TimeoutException) when (attempt < 4) { }
        }
        await friend.PressAsync("Enter");
        await page.Locator(".lobby").WaitForAsync(new() { State = WaitForSelectorState.Detached });
        // The lobby detaches before the previous board finishes resetting.
        await page.Locator(".cell[tabindex='0'][aria-disabled='false']:not(.cell-reset)").WaitForAsync();
    }

    private async Task<IBrowser?> LaunchInstalledBrowserAsync(IPlaywright playwright)
    {
        foreach (var channel in new[] { "msedge", "chrome" })
        {
            try
            {
                return await playwright.Chromium.LaunchAsync(new()
                {
                    Channel = channel,
                    Headless = true,
                    // Software WebGL, so the test runs on machines without a GPU too.
                    Args = ["--enable-unsafe-swiftshader", "--use-angle=swiftshader", "--ignore-gpu-blocklist"],
                });
            }
            catch (PlaywrightException ex)
            {
                output.WriteLine($"Could not start {channel}: {ex.Message.Split('\n')[0]}");
            }
        }
        return null;
    }
}
