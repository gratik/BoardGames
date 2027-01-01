using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using BoardGames.App.Core.Handhelds;

namespace BoardGames.Tests.Core;

/// <summary>The start screen's list of handhelds and the browser's list of their scripts must agree.</summary>
public class HandheldCatalogTests
{
    private static string WebRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BoardGames.slnx"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "src", "BoardGames.App", "wwwroot");
    }

    [Fact]
    public void EveryHandheld_HasItsScriptAndPicture()
    {
        foreach (var game in HandheldCatalog.All.Concat(HandheldCatalog.Tabletops).Concat(HandheldCatalog.Vectrex).Concat(HandheldCatalog.Electromech).Concat(HandheldCatalog.Logic).Concat(HandheldCatalog.Parlour).Concat(HandheldCatalog.Paper).Concat(HandheldCatalog.Synth).Concat(HandheldCatalog.Classics).Concat(HandheldCatalog.Sports).Concat(HandheldCatalog.Puzzles).Concat(HandheldCatalog.Micro).Concat(HandheldCatalog.Reflex).Concat(HandheldCatalog.Cipher).Concat(HandheldCatalog.Science).Concat(HandheldCatalog.Carnival).Concat(HandheldCatalog.Nav).Concat(HandheldCatalog.Terminal).Concat(HandheldCatalog.Studio).Concat(HandheldCatalog.Atlas).Concat(HandheldCatalog.Theory).Concat(HandheldCatalog.Clocks).Concat(HandheldCatalog.Craft).Concat(HandheldCatalog.Scripts).Concat(HandheldCatalog.Sky).Concat(HandheldCatalog.Micro8).Concat(HandheldCatalog.TextAdv))
        {
            string script = File.ReadAllText(Path.Combine(WebRoot(), game.Folder, "games", $"{game.Id}.js"));
            Assert.Contains($"id: '{game.Id}'", script);
            Assert.Contains($"name: '{game.Name}'", script);
            Assert.Contains($"tagline: '{game.Tagline}'", script);
            Assert.True(File.Exists(Path.Combine(WebRoot(), game.Picture)), game.Picture);
        }
    }

    [Fact]
    public void EveryScript_IsListed_InTheSameOrder()
    {
        string[] Listed(string folder) => [.. Regex.Matches(File.ReadAllText(Path.Combine(WebRoot(), folder, "games.js")), @"from './games/([\w-]+)\.js'").Select(m => m.Groups[1].Value)];
        Assert.Equal(HandheldCatalog.All.Select(g => g.Id), Listed("handhelds"));
        Assert.Equal(HandheldCatalog.Tabletops.Select(g => g.Id), Listed("tabletops"));
        Assert.Equal(HandheldCatalog.Vectrex.Select(g => g.Id), Listed("vectrex"));
        Assert.Equal(HandheldCatalog.Electromech.Select(g => g.Id), Listed("electromech"));
        Assert.Equal(HandheldCatalog.Logic.Select(g => g.Id), Listed("logic"));
        Assert.Equal(HandheldCatalog.Parlour.Select(g => g.Id), Listed("parlour"));
        Assert.Equal(HandheldCatalog.Paper.Select(g => g.Id), Listed("paper"));
        Assert.Equal(HandheldCatalog.Synth.Select(g => g.Id), Listed("synth"));
        Assert.Equal(HandheldCatalog.Classics.Select(g => g.Id), Listed("classics"));
        Assert.Equal(HandheldCatalog.Sports.Select(g => g.Id), Listed("sports"));
        Assert.Equal(HandheldCatalog.Puzzles.Select(g => g.Id), Listed("puzzles"));
        Assert.Equal(HandheldCatalog.Micro.Select(g => g.Id), Listed("micro"));
        Assert.Equal(HandheldCatalog.Reflex.Select(g => g.Id), Listed("reflex"));
        Assert.Equal(HandheldCatalog.Cipher.Select(g => g.Id), Listed("cipher"));
        Assert.Equal(HandheldCatalog.Science.Select(g => g.Id), Listed("science"));
        Assert.Equal(HandheldCatalog.Carnival.Select(g => g.Id), Listed("carnival"));
        Assert.Equal(HandheldCatalog.Nav.Select(g => g.Id), Listed("nav"));
        Assert.Equal(HandheldCatalog.Terminal.Select(g => g.Id), Listed("terminal"));
        Assert.Equal(HandheldCatalog.Studio.Select(g => g.Id), Listed("studio"));
        Assert.Equal(HandheldCatalog.Atlas.Select(g => g.Id), Listed("atlas"));
        Assert.Equal(HandheldCatalog.Theory.Select(g => g.Id), Listed("theory"));
        Assert.Equal(HandheldCatalog.Clocks.Select(g => g.Id), Listed("clocks"));
        Assert.Equal(HandheldCatalog.Craft.Select(g => g.Id), Listed("craft"));
        Assert.Equal(HandheldCatalog.Scripts.Select(g => g.Id), Listed("scripts"));
        Assert.Equal(HandheldCatalog.Sky.Select(g => g.Id), Listed("sky"));
        Assert.Equal(HandheldCatalog.Micro8.Select(g => g.Id), Listed("micro8"));
        Assert.Equal(HandheldCatalog.TextAdv.Select(g => g.Id), Listed("textadv"));
    }

    [Fact]
    public void AllArcadePreviews_AreDistinctAcrossAllShelves()
    {
        static string Hash(string path)
        {
            using var sha = SHA256.Create();
            return Convert.ToHexString(sha.ComputeHash(File.ReadAllBytes(path)));
        }

        var previews = HandheldCatalog.All
            .Concat(HandheldCatalog.Tabletops)
            .Concat(HandheldCatalog.Vectrex)
            .Concat(HandheldCatalog.Electromech)
            .Concat(HandheldCatalog.Logic)
            .Concat(HandheldCatalog.Parlour)
            .Concat(HandheldCatalog.Paper)
            .Concat(HandheldCatalog.Synth)
            .Concat(HandheldCatalog.Classics)
            .Concat(HandheldCatalog.Sports)
            .Concat(HandheldCatalog.Puzzles)
            .Concat(HandheldCatalog.Micro)
            .Concat(HandheldCatalog.Reflex)
            .Concat(HandheldCatalog.Cipher)
            .Concat(HandheldCatalog.Science)
            .Concat(HandheldCatalog.Carnival)
            .Concat(HandheldCatalog.Nav)
            .Concat(HandheldCatalog.Terminal)
            .Concat(HandheldCatalog.Studio)
            .Concat(HandheldCatalog.Atlas)
            .Concat(HandheldCatalog.Theory)
            .Concat(HandheldCatalog.Clocks)
            .Concat(HandheldCatalog.Craft)
            .Concat(HandheldCatalog.Scripts)
            .Concat(HandheldCatalog.Sky)
            .Concat(HandheldCatalog.Micro8)
            .Concat(HandheldCatalog.TextAdv)
            .Select(g => ($"{g.Folder}/{g.Id}", Path: Path.Combine(WebRoot(), g.Picture)))
            .ToList();
        var byHash = previews.GroupBy(x => Hash(x.Path)).ToList();
        var duplicates = byHash.Where(g => g.Count() > 1).Select(g => string.Join(", ", g.Select(x => x.Item1))).ToList();
        Assert.True(duplicates.Count == 0, $"Duplicate arcade previews: {string.Join(" | ", duplicates)}");
    }

    [Fact]
    public void UnifiedCatalogSearch_AndDuelMetadata_AreAccurate()
    {
        Assert.Equal(HandheldCatalog.All.Count + HandheldCatalog.Tabletops.Count + HandheldCatalog.Vectrex.Count + HandheldCatalog.Electromech.Count + HandheldCatalog.Logic.Count + HandheldCatalog.Parlour.Count + HandheldCatalog.Paper.Count + HandheldCatalog.Synth.Count + HandheldCatalog.Classics.Count + HandheldCatalog.Sports.Count + HandheldCatalog.Puzzles.Count + HandheldCatalog.Micro.Count + HandheldCatalog.Reflex.Count + HandheldCatalog.Cipher.Count + HandheldCatalog.Science.Count + HandheldCatalog.Carnival.Count + HandheldCatalog.Nav.Count + HandheldCatalog.Terminal.Count + HandheldCatalog.Studio.Count + HandheldCatalog.Atlas.Count + HandheldCatalog.Theory.Count + HandheldCatalog.Clocks.Count + HandheldCatalog.Craft.Count + HandheldCatalog.Scripts.Count + HandheldCatalog.Sky.Count + HandheldCatalog.Micro8.Count + HandheldCatalog.TextAdv.Count, HandheldCatalog.Every.Count);
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "sudoku" && g.Matches("logic"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "crokinole" && g.Matches("parlour"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "slitherlink" && g.Matches("paper"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "pocket-drum" && g.Matches("synth"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "brandubh" && g.Matches("classics"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "pub-darts" && g.Matches("sports"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "lights-out" && g.Matches("brainteaser"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "block-drop" && g.Matches("micro"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "whirl-stop" && g.Matches("reflex"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "caesar-crack" && g.Matches("cipher"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "orbit-sling" && g.Matches("science"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "duck-pond" && g.Matches("carnival"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "compass-rose" && g.Matches("nautical"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "hex-stream" && g.Matches("terminal"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "spiro-gear" && g.Matches("studio"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "latitude-dial" && g.Matches("atlas"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "scale-builder" && g.Matches("theory"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "sundial-arc" && g.Matches("sundial"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "tangram-fit" && g.Matches("tangram"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "cuneiform-clay" && g.Matches("cuneiform"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "orrery-planets" && g.Matches("orrery"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "chalk-trail" && g.Matches("amstrad"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "sky-bastion" && g.Matches("c64"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "lantern-hollow" && g.Matches("interactive fiction"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "bumper-table" && g.Matches("pinball"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "skee-roll" && g.Matches("electromech"));
        var duels = HandheldCatalog.Every.Where(g => g.SupportsTwoPlayers).Select(g => g.Id).OrderBy(x => x).ToArray();
        Assert.Equal(["air-track", "boule-alley", "brandubh", "congkak", "corner-clash", "crokinole", "high-noon-lane", "mist-match", "paddle-pong", "paper-soccer", "pie-noon", "rink-rivals", "slide-ring", "table-shuffleboard", "whitewash-towers"], duels);
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "apex-vector" && g.Matches("vectrex race"));
        Assert.Contains(HandheldCatalog.Every, g => g.Id == "pie-noon" && g.Matches("duel"));
        Assert.DoesNotContain(HandheldCatalog.Every, g => g.Id == "star-sapper" && g.Matches("handheld"));
    }

    [Fact]
    public void EveryElectronicGame_HasCompleteManualHistoryAndTutorial()
    {
        foreach (var game in HandheldCatalog.Every)
        {
            Assert.True(ArcadeGuideCatalog.All.ContainsKey(game.Id), $"Missing ArcadeGuideCatalog entry for {game.Id}");
            var guide = ArcadeGuideCatalog.Get(game.Id);
            Assert.False(string.IsNullOrWhiteSpace(guide.OriginalName), game.Id);
            Assert.False(string.IsNullOrWhiteSpace(guide.YearLabel), game.Id);
            Assert.False(string.IsNullOrWhiteSpace(guide.Era), game.Id);
            Assert.False(string.IsNullOrWhiteSpace(guide.Maker), game.Id);
            Assert.True(guide.History.Length >= 40, $"{game.Id}: history too short");
            Assert.False(string.IsNullOrWhiteSpace(guide.Objective), game.Id);
            Assert.NotEmpty(guide.Controls);
            Assert.NotEmpty(guide.Tips);
            Assert.True(guide.TutorialSteps.Count >= 3, $"{game.Id}: needs at least 3 tutorial steps");
        }
    }

    [Fact]
    public void PlatformWings_AndFull3DSet_AreValidAndComplete()
    {
        string[] validWings = ["hardware", "cabinets", "puzzles", "arcade", "labs"];
        foreach (var h in HandheldCatalog.Every)
        {
            Assert.Contains(h.Wing, validWings);
        }
        var allIds = HandheldCatalog.Every.Select(h => h.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var id in HandheldCatalog.Full3DIds)
        {
            Assert.Contains(id, allIds);
        }
        Assert.Equal(70, HandheldCatalog.Full3DIds.Count);
        Assert.Equal(122, HandheldCatalog.Every.Count(h => h.HasShell3D));
        Assert.Equal(73, HandheldCatalog.Every.Count(h => h.Wing == "labs"));
    }

    [Fact]
    public void PreviewImages_StayUnderSizeBudget()
    {
        // Automated preview weight guard (B-485): keep every card thumbnail lean (<120 KB).
        foreach (var game in HandheldCatalog.Every)
        {
            var len = new FileInfo(Path.Combine(WebRoot(), game.Picture)).Length;
            Assert.True(len < 120 * 1024, $"{game.Picture} exceeds 120 KB ({len} bytes)");
        }
    }

    [Fact]
    public void EveryElectronicGame_HasUniqueId_SearchableByNameAndFamily_AndValidYear()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var game in HandheldCatalog.Every)
        {
            Assert.True(seen.Add(game.Id), $"Duplicate game id: {game.Id}");
            Assert.True(game.Matches(game.Name), $"{game.Id} should match its own Name");
            Assert.True(game.Matches(game.BadgeLabel), $"{game.Id} should match its BadgeLabel");
            Assert.True(game.Matches(game.KindLabel.Split(' ')[0]), $"{game.Id} should match its KindLabel");
            var guide = ArcadeGuideCatalog.Get(game.Id);
            Assert.False(string.IsNullOrWhiteSpace(guide.YearLabel), $"{game.Id}: missing YearLabel");
        }
    }

    [Fact]
    public void ShelfCatalog_CoversAll27ShelvesWithUniqueKeysAndConsistentItems()
    {
        Assert.Equal(27, ShelfCatalog.All.Count);
        Assert.Equal(27, ShelfCatalog.All.Select(s => s.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        string[] validWings = ["hardware", "cabinets", "puzzles", "arcade", "labs"];
        foreach (var s in ShelfCatalog.All)
        {
            Assert.Contains(s.Wing, validWings);
            Assert.False(string.IsNullOrWhiteSpace(s.ChipLabel), s.Key);
            Assert.False(string.IsNullOrWhiteSpace(s.SearchKeywords), s.Key);
            Assert.NotEmpty(s.Items);
            Assert.All(s.Items, item => Assert.Equal(s.Key, item.Folder));
        }
        Assert.Equal(HandheldCatalog.Every.Count, ShelfCatalog.All.Sum(s => s.Items.Count));
    }

    [Fact]
    public void ManifestAndDocs_StayInSyncWithLiveCatalogCount()
    {
        var webRoot = WebRoot();
        var repoRoot = Directory.GetParent(Directory.GetParent(Directory.GetParent(webRoot)!.FullName)!.FullName)!.FullName;
        int total = GameCatalog.All.Count + HandheldCatalog.Every.Count;
        string totalText = total.ToString();

        var manifestJson = File.ReadAllText(Path.Combine(webRoot, "manifest.webmanifest"));
        using var doc = System.Text.Json.JsonDocument.Parse(manifestJson);
        var desc = doc.RootElement.GetProperty("description").GetString() ?? "";
        Assert.Contains(totalText, desc);
        Assert.True(doc.RootElement.GetProperty("shortcuts").GetArrayLength() >= 27);

        var readme = File.ReadAllText(Path.Combine(repoRoot, "README.md"));
        Assert.Contains($"**{totalText} ", readme);

        var appRazor = File.ReadAllText(Path.Combine(repoRoot, "src", "BoardGames.App", "Components", "App.razor"));
        Assert.Contains($"Play {totalText} ", appRazor);
    }
}
