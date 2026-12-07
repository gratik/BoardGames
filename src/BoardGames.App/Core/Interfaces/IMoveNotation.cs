using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Interfaces;

/// <summary>
/// Optional interface for rulesets with their own move notation (e.g. chess algebraic notation).
/// The engine records a description for every move as it is played; rulesets without this
/// interface, or returning null, get <see cref="Services.MoveNotation.Default"/>.
/// </summary>
public interface IMoveNotation
{
    /// <param name="before">The position just before the move.</param>
    /// <param name="after">The position just after it.</param>
    string? Describe(Board before, Board after, int from, int to, Player mover);
}
