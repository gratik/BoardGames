using System.Buffers.Text;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Sharing;

/// <summary>
/// A game as it travels in a share link (<c>/?game=…</c>) or a saved file: the game and its settings,
/// every move in the engine's encoding, and the players' names. Replaying the moves rebuilds it.
/// </summary>
/// <remarks>
/// The file is this record as JSON. The link is the same JSON, Brotli-compressed and base64url-encoded,
/// so even a long game of Go fits in an address. <see cref="TryRead"/> rejects anything malformed or
/// oversized; whether the moves are legal is up to the engine when it replays them.
/// </remarks>
public sealed record SharedGame
{
    public const string FormatName = "boardgames.game";
    public const int CurrentVersion = 1;
    private const int MaxMoves = 5000, MaxNameLength = 40, MaxJsonBytes = 256 * 1024;

    public string Format { get; init; } = FormatName;
    public int Version { get; init; } = CurrentVersion;
    public required GameType Game { get; init; }
    public required int Size { get; init; }
    public required int WinLength { get; init; }
    public int Depth { get; init; } = 1;
    public int Players { get; init; } = 2;
    public int Variant { get; init; }
    public double? Komi { get; init; }
    public required IReadOnlyList<int> Moves { get; init; }
    public IReadOnlyList<string> Names { get; init; } = [];
    public string? Date { get; init; }

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private static readonly JsonSerializerOptions IndentedJson = new(Json) { WriteIndented = true };

    [JsonIgnore] public BoardConfiguration Configuration => new(Size, WinLength, Depth) { Players = Players, Variant = Variant, Komi = Komi };

    /// <summary>The game as a readable JSON file.</summary>
    public string ToFile() => JsonSerializer.Serialize(this, IndentedJson);

    /// <summary>The game as the value of a link's <c>game</c> parameter.</summary>
    public string ToLinkCode()
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(this, Json);
        using var packed = new MemoryStream();
        using (var brotli = new BrotliStream(packed, CompressionLevel.SmallestSize, leaveOpen: true))
            brotli.Write(json);
        return Base64Url.EncodeToString(packed.ToArray());
    }

    /// <summary>Reads a link code or a file's text; null (with a reason) if it isn't a game this app can open.</summary>
    public static SharedGame? TryRead(string? text, out string? problem)
    {
        problem = "That isn't a saved game.";
        if (string.IsNullOrWhiteSpace(text)) return null;
        text = text.Trim();
        try
        {
            var json = text.StartsWith('{') ? Encoding.UTF8.GetBytes(text) : Unpack(text);
            if (json is null || json.Length > MaxJsonBytes) return null;
            var game = JsonSerializer.Deserialize<SharedGame>(json, Json);
            if (game is null || game.Format != FormatName) return null;
            if (game.Version > CurrentVersion)
            {
                problem = "That game was saved by a newer version of the app.";
                return null;
            }
            if (!Enum.IsDefined(game.Game) || game.Moves.Count > MaxMoves || game.Names.Count > 8
                || game.Size is < 1 or > 64 || game.Depth is < 1 or > 16 || game.Players is < 1 or > 8)
                return null;
            problem = null;
            return game with { Names = [.. game.Names.Select(n => n.Length > MaxNameLength ? n[..MaxNameLength] : n)] };
        }
        catch (Exception ex) when (ex is JsonException or FormatException or InvalidDataException or InvalidOperationException or NotSupportedException or ArgumentException)
        {
            return null;
        }
    }

    // Decompresses at most MaxJsonBytes, so a tiny link can't expand into something huge.
    private static byte[]? Unpack(string code)
    {
        var packed = Base64Url.DecodeFromChars(code);
        using var brotli = new BrotliStream(new MemoryStream(packed), CompressionMode.Decompress);
        using var json = new MemoryStream();
        var buffer = new byte[8192];
        int read;
        while ((read = brotli.Read(buffer)) > 0)
        {
            json.Write(buffer, 0, read);
            if (json.Length > MaxJsonBytes) return null;
        }
        return json.ToArray();
    }
}
