using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Interfaces;

/// <summary>
/// Optional help for patience games with foundations: where a double-clicked card goes home, and whether
/// a deal can no longer be lost, so a Finish button can play the rest home.
/// </summary>
public interface IPatienceAssist
{
    /// <summary>The foundation the card at <paramref name="from"/> can go to now, or null.</summary>
    int? HomeFor(Board board, int from);

    /// <summary>Whether every card left can be played home one after another (nothing hidden, nothing in the way).</summary>
    bool CanFinish(Board board);
}
