using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Interfaces;

/// <summary>
/// Optional interface for rulesets where, for a while, one side mustn't see what the other has done at all:
/// an army set up behind a curtain, a first move chosen in secret. (A piece that is seen to be there, but not
/// what it is, goes through <see cref="ICellLook.IsPrivate"/> instead.) The board on the screen is
/// <see cref="SeenBy"/>'s; the rules and the engine keep the real one.
/// </summary>
public interface IConcealing
{
    /// <summary>
    /// The board as <paramref name="viewer"/> may see it (<see cref="Player.None"/> for a spectator), or
    /// <paramref name="board"/> itself when there is nothing to hide from them.
    /// </summary>
    Board SeenBy(Board board, Player viewer);
}
