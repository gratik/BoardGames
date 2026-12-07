using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.App.Core.Tutorials;

/// <summary>A move in a tutorial script (<c>From</c> is -1 for placements).</summary>
public readonly record struct TutorialMove(int From, int To);

/// <summary>
/// One step of a guided first game. With no <see cref="Expect"/> and no <see cref="AnyMove"/> it is
/// an explanation the player reads and then presses Next.
/// </summary>
/// <param name="Text">What the coach says.</param>
/// <param name="Expect">The move the player must make; anything else is refused with a nudge.</param>
/// <param name="AnyMove">The player makes any legal move(s); the step ends when their turn does.</param>
/// <param name="Reply">The coach's scripted answer; otherwise the computer answers.</param>
/// <param name="ShowMoves">Spotlight every piece or point the player may use.</param>
/// <param name="Done">For <see cref="AnyMove"/> steps whose turn never passes (Code Breaker): when the step is over,
/// given the engine and the number of moves made before the step began.</param>
public sealed record TutorialStep(
    string Text,
    TutorialMove? Expect = null,
    bool AnyMove = false,
    TutorialMove? Reply = null,
    bool ShowMoves = false,
    Func<IGameEngine, int, bool>? Done = null)
{
    /// <summary>True for steps the player only reads.</summary>
    public bool IsInfo => Expect is null && !AnyMove;
}

/// <summary>A short guided first game. The player is always the first side (X).</summary>
public sealed record Tutorial(GameType Game, IReadOnlyList<TutorialStep> Steps);
