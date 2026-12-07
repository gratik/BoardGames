namespace BoardGames.App.Core.Models;

/// <summary>A player taking part in the current game, as the UI shows them.</summary>
public sealed record PlayerInfo(Player Side, string Name, string Colour);
