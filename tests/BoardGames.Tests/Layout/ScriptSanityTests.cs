using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace BoardGames.Tests.Layout;

/// <summary>
/// Cheap checks on the 3D scripts. A browser refuses a whole module over one repeated top-level name, and then every
/// game quietly falls back to the flat grid, so it is worth catching here.
/// </summary>
public class ScriptSanityTests
{
    private static string ScriptsFolder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BoardGames.slnx"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "src", "BoardGames.App", "wwwroot", "js");
    }

    [Fact]
    public void NoScript_DeclaresTheSameTopLevelNameTwice()
    {
        var declaration = new Regex(@"^(?:export\s+)?(?:async\s+)?(?:function\*?|const|let|class)\s+([A-Za-z_$][\w$]*)", RegexOptions.Multiline);
        var problems = Directory.EnumerateFiles(ScriptsFolder(), "*.js", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "lib" + Path.DirectorySeparatorChar))
            .SelectMany(f => declaration.Matches(File.ReadAllText(f))
                .GroupBy(m => m.Groups[1].Value)
                .Where(g => g.Count() > 1)
                .Select(g => $"{Path.GetFileName(f)}: {g.Key} ×{g.Count()}"))
            .ToList();
        Assert.True(problems.Count == 0, "Declared twice: " + string.Join(", ", problems));
    }

    [Fact]
    public void EveryGame_HasMusicInAStyleThatExists()
    {
        string script = File.ReadAllText(Path.Combine(ScriptsFolder(), "music.js"));
        string Table(string name)
        {
            int start = script.IndexOf($"const {name} = {{", StringComparison.Ordinal);
            Assert.True(start >= 0, name);
            return script[start..script.IndexOf("\n    };", start, StringComparison.Ordinal)];
        }

        var styles = Regex.Matches(Table("STYLES"), @"^        (\w+): \{", RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToHashSet();
        var chosen = Regex.Matches(Table("STYLE_FOR"), @"\b([A-Z]\w*): '(\w+)'").ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
        var problems = Enum.GetNames<BoardGames.App.Core.Models.GameType>()
            .Where(g => !chosen.TryGetValue(g, out var style) || !styles.Contains(style))
            .Select(g => $"{g}: {chosen.GetValueOrDefault(g, "none")}")
            .ToList();
        Assert.True(problems.Count == 0, "No such style: " + string.Join(", ", problems));
    }
}
