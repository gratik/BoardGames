using System.Collections.Generic;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Interfaces;

/// <summary>
/// Optional interface for rulesets whose result depends on the whole game so far, not just the
/// current board (e.g. chess draws by threefold repetition or the 50-move rule). The engine
/// calls it after every move, once <see cref="IGameRules.CheckResult"/> has had its say.
/// </summary>
public interface IPositionHistoryRules
{
    /// <param name="positions">The board at the start (index 0) and after every move since; the last is the current position.</param>
    /// <param name="toMove">Who is to move next.</param>
    /// <returns>
    /// The result with a short reason ("Threefold repetition", "Checkmate"…) — it replaces the
    /// board's own result — or null to leave the result as it is.
    /// </returns>
    (GameResult Result, string Reason)? CheckHistory(IReadOnlyList<Board> positions, Player toMove);
}
