using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Interfaces;

/// <summary>
/// Optional interface for rulesets whose moves don't suit the generic search strategies
/// (e.g. Code Breaker, where a "move" is a whole guess). <see cref="Services.AiPlayer"/>
/// asks the ruleset first and falls back to the difficulty strategy when it returns null.
/// </summary>
public interface IAiMoveProvider
{
    /// <summary>Returns an encoded move (<c>(from + 1) * 10000 + to</c>), or null to use the default strategy.</summary>
    int? ChooseAiMove(Board board, Player player, Difficulty difficulty);
}
