using System.IO.Compression;
using System.Text;
using BoardGames.App.Components;
using BoardGames.App.Core.Handhelds;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Services.Strategies;
using BoardGames.App.Infrastructure;
using BoardGames.App.ViewModels;
using Microsoft.AspNetCore.ResponseCompression;

var builder = WebApplication.CreateBuilder(args);
if (builder.Environment.IsProduction())
{
    // Structured JSON logging for container deployments (B-504).
    builder.Logging.AddJsonConsole();
}
var startedAt = DateTimeOffset.UtcNow;

// Add services to the container.
builder.Services.AddResponseCompression(o =>
{
    o.EnableForHttps = true;
    o.Providers.Add<BrotliCompressionProvider>();
    o.Providers.Add<GzipCompressionProvider>();
    o.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat([
        "application/javascript",
        "application/json",
        "application/manifest+json",
        "application/wasm",
        "image/svg+xml",
        "text/css",
        "text/html",
    ]);
});
builder.Services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);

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

// Baseline browser hardening headers; microphone stays allowed on same-origin for voice moves.
app.Use(async (ctx, next) =>
{
    var headers = ctx.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "SAMEORIGIN";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Permissions-Policy"] = "camera=(), geolocation=(), payment=(), usb=(), microphone=(self)";
    headers["Content-Security-Policy-Report-Only"] = "default-src 'self'; script-src 'self' 'unsafe-inline' 'unsafe-eval'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; connect-src 'self' ws: wss:; frame-ancestors 'self'; base-uri 'self'";
    if (ctx.Request.Path.StartsWithSegments("/lib/babylonjs"))
        headers.CacheControl = "public, max-age=31536000, immutable"; // B-414 vendored Babylon.js immutable cache
    await next();
});

app.UseResponseCompression();
// Redirect bare shelf/hub directory URLs (e.g. /encyclopedia/, /micro8/, /textadv/, /handhelds/) to their static index.html (B-519).
app.Use(async (ctx, next) =>
{
    var p = ctx.Request.Path.Value;
    if (p is not null && p.Length > 1 && p.EndsWith('/') && !p.Contains('.') && !p.Contains(".."))
    {
        var rel = p.Trim('/').Replace('/', Path.DirectorySeparatorChar);
        if (app.Environment.WebRootPath is { } root && File.Exists(Path.Combine(root, rel, "index.html")))
        {
            ctx.Response.Redirect($"{p}index.html{ctx.Request.QueryString}", permanent: false);
            return;
        }
    }
    await next();
});
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
// The waking-up page (wwwroot/waking.html, shown by the service worker while the host starts) waits
// for this to answer before it reloads.
app.MapGet("/ping", (HttpContext ctx) =>
{
    ctx.Response.Headers.CacheControl = "no-store";
    return Results.Text("ok");
}).DisableAntiforgery();

app.MapGet("/health", (HttpContext ctx, OnlineRoomService rooms) =>
{
    ctx.Response.Headers.CacheControl = "no-store";
    return Results.Json(new
    {
        status = "ok",
        uptimeSeconds = Math.Max(0, (long)(DateTimeOffset.UtcNow - startedAt).TotalSeconds),
        boardGames = GameCatalog.All.Count,
        arcadeGames = HandheldCatalog.Every.Count,
        totalGames = GameCatalog.All.Count + HandheldCatalog.Every.Count,
        waitingRooms = rooms.WaitingGames(string.Empty).Count,
    });
}).DisableAntiforgery();

app.MapGet("/api/arcade-guides", (HttpContext ctx) =>
{
    var list = HandheldCatalog.Every.Select(h =>
    {
        var g = ArcadeGuideCatalog.Get(h.Id);
        return new { h.Id, h.Name, h.Folder, h.Wing, h.IsFull3D, h.HasShell3D, g.YearLabel, g.Maker };
    }).ToList();
    ctx.Response.Headers.CacheControl = "public, max-age=3600";
    return Results.Json(list);
}).DisableAntiforgery();

app.MapGet("/api/arcade-guides/{id}", (string id, HttpContext ctx) =>
{
    var guide = ArcadeGuideCatalog.Get(id);
    var payload = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(guide);
    var etag = $"\"{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(payload))[..16]}\"";
    ctx.Response.Headers.CacheControl = "public, max-age=3600";
    ctx.Response.Headers.ETag = etag;
    if (string.Equals(ctx.Request.Headers.IfNoneMatch, etag, StringComparison.Ordinal))
        return Results.StatusCode(StatusCodes.Status304NotModified);
    return Results.Bytes(payload, "application/json; charset=utf-8");
}).DisableAntiforgery();

app.MapGet("/sitemap.xml", (HttpContext ctx) =>
{
    var origin = $"{ctx.Request.Scheme}://{ctx.Request.Host}";
    var lastMod = DateTime.UtcNow.ToString("yyyy-MM-dd");
    var sb = new StringBuilder();
    sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
    sb.AppendLine("<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">");
    void Add(string path, string priority = "0.7") =>
        sb.Append("  <url><loc>").Append(System.Security.SecurityElement.Escape(origin + path))
          .Append("</loc><lastmod>").Append(lastMod).Append("</lastmod><priority>").Append(priority).AppendLine("</priority></url>");
    Add("/", "1.0");
    Add("/handhelds/", "0.9");
    Add("/tabletops/", "0.9");
    Add("/vectrex/", "0.9");
    Add("/electromech/", "0.9");
    Add("/logic/");
    Add("/parlour/");
    Add("/paper/");
    Add("/synth/");
    Add("/classics/");
    Add("/sports/");
    Add("/puzzles/");
    Add("/micro/");
    Add("/reflex/");
    Add("/cipher/");
    Add("/science/");
    Add("/carnival/");
    Add("/nav/");
    Add("/terminal/");
    Add("/studio/");
    Add("/atlas/");
    Add("/theory/");
    Add("/clocks/");
    Add("/craft/");
    Add("/scripts/");
    Add("/sky/");
    Add("/micro8/");
    Add("/textadv/");
    Add("/encyclopedia/");
    foreach (var g in GameCatalog.All) Add($"/print/{g.Type}");
    sb.AppendLine("</urlset>");
    return Results.Content(sb.ToString(), "application/xml; charset=utf-8");
}).DisableAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Lifetime.ApplicationStopping.Register(() => app.Services.GetRequiredService<OnlineRoomService>().FlushAsync().Wait(TimeSpan.FromSeconds(5)));

app.Run();
