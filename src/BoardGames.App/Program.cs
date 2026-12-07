using BoardGames.App.Components;
using BoardGames.App.Core.Interfaces;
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
builder.Services.AddScoped<IGameRules, TicTacToeRules>();
builder.Services.AddScoped<IGameRules, DraughtsRules>();
builder.Services.AddScoped<IGameRules, TakeTheBrainRules>();
builder.Services.AddScoped<IGameRules, ConnectFourRules>();
builder.Services.AddScoped<IGameRules, OthelloRules>();
builder.Services.AddScoped<IGameRules, ChessRules>();
builder.Services.AddScoped<IGameRules, GomokuRules>();
builder.Services.AddScoped<IGameRules, BreakthroughRules>();
builder.Services.AddScoped<IGameRules, BattleshipRules>();
builder.Services.AddScoped<IGameRules, CodeBreakerRules>();
builder.Services.AddScoped<IGameRules, MancalaRules>();
builder.Services.AddScoped<IGameRules, NineMensMorrisRules>();
builder.Services.AddScoped<IGameRules, HexRules>();
builder.Services.AddScoped<IGameRules, DotsAndBoxesRules>();
builder.Services.AddScoped<IGameRules, HnefataflRules>();
builder.Services.AddScoped<IGameRules, GoRules>();
builder.Services.AddScoped<IGameRules, ChineseCheckersRules>();
builder.Services.AddScoped<IGameRules, BackgammonRules>();
builder.Services.AddSingleton<OnlineRoomService>();

// Game services
// Register each AI strategy as IAiStrategy so AiPlayer can receive all via IEnumerable<IAiStrategy>.
builder.Services.AddScoped<IAiStrategy, RandomStrategy>();
builder.Services.AddScoped<IAiStrategy, WeightedStrategy>();
builder.Services.AddScoped<IAiStrategy, MinimaxStrategy>();
builder.Services.AddScoped<IAiPlayer, AiPlayer>();
builder.Services.AddScoped<IGameEngine, GameEngine>();
builder.Services.AddScoped<IStatsService, LocalStorageStatsService>();
builder.Services.AddScoped<HomeViewModel>();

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
