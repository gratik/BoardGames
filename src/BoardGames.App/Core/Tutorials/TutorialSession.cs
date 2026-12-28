using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.App.Core.Tutorials;

/// <summary>
/// Progress through a <see cref="Tutorial"/>. The game runs against the computer with the player as X;
/// the session decides whether a move is allowed, when a step is complete and how the opponent answers.
/// </summary>
public sealed class TutorialSession(Tutorial tutorial)
{
    public const Player Learner = Player.X;

    private int _movesAtStepStart;

    public Tutorial Tutorial { get; } = tutorial;
    public int StepIndex { get; private set; }
    public TutorialStep Step => Tutorial.Steps[StepIndex];
    public int StepCount => Tutorial.Steps.Count;
    public bool IsLastStep => StepIndex == StepCount - 1;

    /// <summary>The closing step: the lesson is over and the learner may finish the game freely.</summary>
    public bool IsFreePlay => IsLastStep;

    /// <summary>A gentle correction after a refused move; cleared when the step changes.</summary>
    public string? Nudge { get; private set; }

    /// <summary>Whether the learner may play this move now (sets <see cref="Nudge"/> when not).</summary>
    public bool Allows(int from, int to)
    {
        if (IsFreePlay)
        {
            Nudge = null;
            return true;
        }
        if (Step.IsInfo)
        {
            Nudge = "Read this step, then press Next.";
            return false;
        }
        if (Step.Expect is { } expected && (expected.From != from || expected.To != to))
        {
            Nudge = "Not quite: try the highlighted move.";
            return false;
        }
        Nudge = null;
        return true;
    }

    /// <summary>Whether the learner has finished the current step's move(s).</summary>
    public bool IsStepComplete(IGameEngine engine)
    {
        if (Step.IsInfo) return false;
        int made = (engine.MoveHistory?.Count ?? 0) - _movesAtStepStart;
        if (made <= 0) return false;
        if (engine.Result != GameResult.InProgress) return true;
        if (Step.Expect is not null) return true;
        if (Step.Done is { } done) return done(engine, _movesAtStepStart);
        // Patience never hands the turn over, so there any move finishes the step.
        if (GameCatalog.IsSolo(engine.GameType)) return true;
        return engine.CurrentPlayer != Learner;
    }

    /// <summary>
    /// Plays the opponent until it is the learner's turn again: the step's scripted reply first if
    /// it has one, then the computer.
    /// </summary>
    public async Task RunOpponentAsync(IGameEngine engine, Func<Task> computerMove, Func<Task>? pause = null, TutorialMove? scripted = null)
    {
        for (int guard = 0; guard < 200 && engine.Result == GameResult.InProgress && engine.CurrentPlayer != Learner && !engine.ComputerStuck; guard++)
        {
            if (pause is not null) await pause();
            if (scripted is { } move)
            {
                scripted = null;
                await engine.HumanMove(move.From, move.To);
            }
            else
            {
                await computerMove();
            }
        }
    }

    /// <summary>Moves to the next step (the caller handles the end of the tutorial).</summary>
    public void Advance(IGameEngine engine)
    {
        if (IsLastStep) return;
        StepIndex++;
        Nudge = null;
        _movesAtStepStart = engine.MoveHistory?.Count ?? 0;
    }

    /// <summary>Starts counting the learner's moves from now (after the opponent's opening moves).</summary>
    public void Begin(IGameEngine engine) => _movesAtStepStart = engine.MoveHistory?.Count ?? 0;

    /// <summary>Cells to spotlight: the expected move's squares, or every move the learner may make.</summary>
    public IReadOnlyList<int> Spotlight(IGameEngine engine)
    {
        if (Step.Expect is { } m) return m.From >= 0 ? [m.From, m.To] : [m.To];
        if (!Step.ShowMoves || engine.Result != GameResult.InProgress || engine.CurrentPlayer != Learner) return [];
        var moves = engine.GetAvailableMoves() ?? [];
        return moves.Contains(-1) ? engine.GetValidDestinations(-1) ?? [] : moves;
    }
}
