namespace BoardGames.App.Core.Models;

/// <summary>
/// 3D board quality switches, saved per browser. Turning things off helps low-end devices.
/// </summary>
/// <param name="Backgrounds">Themed background picture behind the board.</param>
/// <param name="Shadows">Real-time shadows from the pieces.</param>
/// <param name="Effects">Particles: fire, splashes, bursts, falling petals.</param>
/// <param name="Animations">Animated moves, drops and camera; off makes every change instant.</param>
/// <param name="TraditionalStones">Go and Gomoku stones in black slate and white shell; off uses the player colours.</param>
/// <param name="HighQuality">Lacquered boards that reflect the pieces, and softer contact shadows. Off by default: it costs a second render of the pieces.</param>
public sealed record GraphicsSettings(
    bool Backgrounds = true,
    bool Shadows = true,
    bool Effects = true,
    bool Animations = true,
    bool HighQuality = false,
    bool TraditionalStones = true);
