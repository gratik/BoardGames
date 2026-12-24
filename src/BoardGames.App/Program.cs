using BoardGames.App.Components;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Services.Strategies;
using BoardGames.App.Infrastructure;
using BoardGames.App.ViewModels;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    // On a poor network the page needs to notice a dead connection quickly, so the server speaks up often
    // (js/connection.js gives up after three silences); a slow page is given longer than the usual 30 seconds.
    .AddHubOptions(o =>
    {
        o.KeepAliveInterval = TimeSpan.FromSeconds(5);
        o.ClientTimeoutInterval = TimeSpan.FromSeconds(60);
    });


// Register rulesets
foreach (var game in GameCatalog.All)
    builder.Services.AddScoped(typeof(IGameRules), game.RulesType);
// Online rooms are saved so a restart (a deploy, or the host scaling to zero) doesn't end games.
// OnlineRooms:Folder points at the store (on Azure, a mounted file share); unset, rooms live in memory only.
builder.Services.AddSingleton<IRoomStore>(sp => builder.Configuration["OnlineRooms:Folder"] is { Length: > 0 } folder
    ? new FileRoomStore(Path.Combine(builder.Environment.ContentRootPath, folder)) : new NoRoomStore());
builder.Services.AddSingleton<OnlineRoomService>();

// Game services
// Register each AI strategy as IAiStrategy so AiPlayer can receive all via IEnumerable<IAiStrategy>.
builder.Services.AddScoped<IAiStrategy, RandomStrategy>();
builder.Services.AddScoped<IAiStrategy, WeightedStrategy>();
builder.Services.AddScoped<IAiStrategy, MinimaxStrategy>();
builder.Services.AddScoped<IAiPlayer, AiPlayer>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IGameEngine, GameEngine>();
builder.Services.AddScoped<IBrowserStorage, BrowserStorage>();
builder.Services.AddScoped<IStatsService, LocalStorageStatsService>();
builder.Services.AddScoped<IProgressService, LocalStorageProgressService>();
builder.Services.AddScoped<HomeViewModel>();
builder.Services.AddScoped<Microsoft.AspNetCore.Components.Server.Circuits.CircuitHandler, OnlineConnectionHandler>();

var app = builder.Build();

await app.Services.GetRequiredService<OnlineRoomService>().RestoreAllAsync();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
// The waking-up page (wwwroot/waking.html, shown by the service worker while the host starts) waits
// for this to answer before it reloads.
app.MapGet("/ping", () => Results.Text("ok")).DisableAntiforgery();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Lifetime.ApplicationStopping.Register(() => app.Services.GetRequiredService<OnlineRoomService>().FlushAsync().Wait(TimeSpan.FromSeconds(5)));

app.Run();
