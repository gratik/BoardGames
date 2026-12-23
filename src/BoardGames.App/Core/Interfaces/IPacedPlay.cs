using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Interfaces;

/// <summary>Rules that give people time to follow a computer's turn, such as a question to read before it is answered.</summary>
public interface IPacedPlay
{
    /// <summary>The least time, in milliseconds, before a computer makes the next move from this position.</summary>
    int PauseBeforeComputer(Board board);
}
