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
    .AddInteractiveServerComponents();


// Register rulesets
foreach (var game in GameCatalog.All)
    builder.Services.AddScoped(typeof(IGameRules), game.RulesType);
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
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
