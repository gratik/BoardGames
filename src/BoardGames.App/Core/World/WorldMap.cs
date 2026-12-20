using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.Json;

namespace BoardGames.App.Core.World;

/// <summary>
/// The world map's shapes: an SVG path for each country (ISO alpha-2), drawn in the Equal Earth projection
/// from Natural Earth's 1:50m countries (via the world-atlas package), and a dot for each small country too
/// small to draw at that scale. Built once from an embedded file.
/// </summary>
public static class WorldMap
{
    private sealed record Data(int width, int height, Dictionary<string, string> paths, Dictionary<string, double[]> dots);

    private static readonly Lazy<Data> Map = new(Load);

    public static int Width => Map.Value.width;
    public static int Height => Map.Value.height;
    public static IReadOnlyDictionary<string, string> Paths => Map.Value.paths;
    /// <summary>Where to put a dot for a country with no shape on the map.</summary>
    public static IReadOnlyDictionary<string, double[]> Dots => Map.Value.dots;

    private static Data Load()
    {
        using var stream = typeof(WorldMap).Assembly.GetManifestResourceStream("BoardGames.WorldMap.gz")
            ?? throw new InvalidOperationException("The world map is missing from the build.");
        using var gzip = new GZipStream(stream, CompressionMode.Decompress);
        return JsonSerializer.Deserialize<Data>(gzip) ?? throw new InvalidOperationException("The world map couldn't be read.");
    }
}
