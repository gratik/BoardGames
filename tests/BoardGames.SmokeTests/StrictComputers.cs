using System.Runtime.CompilerServices;
using BoardGames.App.Core.Services;

namespace BoardGames.SmokeTests;

/// <summary>In tests a computer player's illegal move must fail, not be replaced by another.</summary>
internal static class StrictComputers
{
    [ModuleInitializer]
    internal static void TurnOn() => GameEngine.StandsInByDefault = false;
}
