using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Interfaces;

/// <summary>
/// Optional interface for rulesets where players may share a side. The result names one of them; the others win
/// or lose with that one (see <see cref="Victory"/>).
/// </summary>
public interface IPartnerships
{
    /// <summary>Whether two different players are on the same side in this game.</summary>
    bool ArePartners(Board board, Player a, Player b);
}
