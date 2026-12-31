namespace BoardGames.App.Core.Models;

/// <summary>
/// 3D board quality and display switches, saved per browser. Turning things off helps low-end devices.
/// </summary>
/// <param name="Backgrounds">Themed background picture behind the board.</param>
/// <param name="Shadows">Real-time shadows from the pieces.</param>
/// <param name="Effects">Particles: fire, splashes, bursts, falling petals.</param>
/// <param name="Animations">Animated moves, drops and camera; off makes every change instant.</param>
/// <param name="TraditionalStones">Go, Gomoku and Y stones in black slate and white shell; off uses the player colours.</param>
/// <param name="Palette">Marker colours: <see cref="Palettes.Standard"/>, <see cref="Palettes.ColourBlind"/> (Okabe–Ito) or <see cref="Palettes.HighContrast"/>.</param>
/// <param name="ReduceMotion">No camera fly-ins, drifting particles, confetti or shaking, and quicker piece moves. On by default when the system asks for reduced motion.</param>
/// <param name="AutoQuality">Watch the frame rate and, on a slow device, turn off high quality, then effects, then shadows (and lower the render resolution) until the board runs smoothly.</param>
/// <param name="Commentary">A commentator's line on each move, under the board. Off by default.</param>
/// <param name="HighQuality">Lacquered boards that reflect the pieces, and softer contact shadows. Off by default: it costs a second render of the pieces.</param>
/// <param name="BoardLook">A wood for the boards, earned as a reward (<see cref="Progress.RewardCatalog"/>); empty for each game's own.</param>
/// <param name="PieceLook">What the pieces are made of, earned likewise.</param>
/// <param name="Place">The place behind the board, earned likewise.</param>
/// <param name="Quality">3D rendering tier: <see cref="GraphicsQuality.Auto"/>, <see cref="GraphicsQuality.Photo"/>, <see cref="GraphicsQuality.Standard"/> or <see cref="GraphicsQuality.Simple"/>.</param>
public sealed record GraphicsSettings(
    bool Backgrounds = true,
    bool Shadows = true,
    bool Effects = true,
    bool Animations = true,
    bool HighQuality = false,
    bool TraditionalStones = true,
    string Palette = Palettes.Standard,
    bool ReduceMotion = false,
    bool AutoQuality = true,
    bool Commentary = false,
    string BoardLook = "",
    string PieceLook = "",
    string Place = "",
    string Quality = GraphicsQuality.Auto);

/// <summary>3D rendering quality tiers, from photorealistic PBR down to a fast fallback.</summary>
public static class GraphicsQuality
{
    public const string Auto = "auto";
    public const string Photo = "photo";
    public const string Standard = "standard";
    public const string Simple = "simple";

    public static readonly IReadOnlyList<(string Id, string Label)> All =
    [
        (Auto, "Automatic (best for device)"),
        (Photo, "Photorealistic 3D"),
        (Standard, "Standard 3D"),
        (Simple, "Simple 3D (fast fallback)"),
    ];

    public static string Label(string id) => id switch
    {
        Photo => "Photorealistic 3D",
        Standard => "Standard 3D",
        Simple => "Simple 3D (fast)",
        _ => "Automatic",
    };
}

/// <summary>The colour sets for board markers and the matching default player colours.</summary>
public static class Palettes
{
    public const string Standard = "standard";
    public const string ColourBlind = "colourBlind";
    public const string HighContrast = "highContrast";

    public static readonly IReadOnlyList<(string Id, string Label)> All =
        [(Standard, "Standard"), (ColourBlind, "Colour-blind safe"), (HighContrast, "High contrast")];

    /// <summary>The player colours that go with a palette (X, O).</summary>
    public static (string X, string O) PlayerColours(string palette) => palette switch
    {
        ColourBlind => ("#0072b2", "#e69f00"),   // Okabe–Ito blue and orange
        HighContrast => ("#0050ff", "#ffb000"),
        _ => ("#1976d2", "#d32f2f"),
    };
}
