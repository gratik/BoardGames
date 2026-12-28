using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Tutorials;
using BoardGames.App.Core.Puzzles;
using BoardGames.App.Core.Progress;
using System.Text.Json;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── Tutorials ───────────────────────────────────────────────────

    private const int TutorialPauseMs = 550;
    private bool _startingTutorial;
    private (GameMode Mode, Player Side)? _beforeTutorial;

    /// <summary>The guided lesson in progress, if any (played against the computer, learner as X).</summary>
    public TutorialSession? Tutorial { get; private set; }

    /// <summary>True while the tutorial's opponent is moving or the next step is being set up.</summary>
    public bool TutorialBusy { get; private set; }

    /// <summary>Whether the selected game has a lesson (every game does today).</summary>
    public bool HasTutorial => !IsOnline && TutorialCatalog.For(SelectedGame) is not null;

    /// <summary>Cells the current step points at (the move to make, or every move allowed).</summary>
    public IReadOnlyList<int>? TutorialSpotlight =>
        Tutorial is { } t && !TutorialBusy && !IsReplaying ? t.Spotlight(_engine) : null;

    /// <summary>Starts the selected game's lesson from a fresh board.</summary>
    public async Task StartTutorialAsync()
    {
        if (TutorialCatalog.For(SelectedGame) is not { } lesson || IsOnline) return;
        EndPuzzle();
        _beforeTutorial ??= (Mode, HumanSide);
        ShowLobby = false;
        Mode = GameMode.PvC;
        HumanSide = TutorialSession.Learner;
        if (SelectedGame == GameType.OrchardEcho && Variant > 0) lesson = TutorialCatalog.OrchardPartners;
        if (SelectedGame == GameType.Mus && Variant >= 12) lesson = TutorialCatalog.Encaje;
        var session = new TutorialSession(lesson);
        Tutorial = session;
        _startingTutorial = true;
        try { await StartNewGameAsync(); }
        finally { _startingTutorial = false; }
        if (Tutorial != session) return;

        // Some games open with the other side (Code Breaker: the code maker sets the code).
        TutorialBusy = true;
        try { await session.RunOpponentAsync(_engine, TriggerAiMoveWithIndicatorAsync, () => Task.Delay(TutorialPauseMs)); }
        finally { TutorialBusy = false; }
        session.Begin(_engine);
        NotifyStateChanged();
    }

    /// <summary>Next on a reading step; Finish on the last one.</summary>
    public async Task TutorialNextAsync()
    {
        if (Tutorial is not { } t || TutorialBusy) return;
        if (t.IsLastStep)
        {
            if (_progress is not null) await AnnounceAsync(await _progress.CompleteTutorialAsync(t.Tutorial.Game));
            await ExitTutorialAsync();
            return;
        }
        if (!t.Step.IsInfo) return;
        t.Advance(_engine);
        NotifyStateChanged();
    }

    /// <summary>Leaves the lesson, puts the previous mode back and starts a normal game.</summary>
    public async Task ExitTutorialAsync()
    {
        if (Tutorial is null) return;
        EndTutorial();
        await StartNewGameAsync();
    }

    private void EndTutorial()
    {
        if (Tutorial is null) return;
        Tutorial = null;
        TutorialBusy = false;
        if (_beforeTutorial is { } before)
        {
            Mode = before.Mode;
            HumanSide = before.Side;
            _engine.HumanSide = HumanSide;
        }
        _beforeTutorial = null;
    }

    /// <summary>After the learner's move: when the step is done, the opponent answers and the next step opens.</summary>
    private async Task AdvanceTutorialAsync()
    {
        if (Tutorial is not { } t) return;
        if (t.IsFreePlay) { NotifyStateChanged(); return; } // the computer answers as in a normal game
        if (!t.IsStepComplete(_engine)) { NotifyStateChanged(); return; }

        TutorialBusy = true;
        NotifyStateChanged();
        try
        {
            await t.RunOpponentAsync(_engine, TriggerAiMoveWithIndicatorAsync, () => Task.Delay(TutorialPauseMs), t.Step.Reply);
            if (Tutorial != t) return;
            t.Advance(_engine);
            // A finished game skips straight to the closing explanation.
            while (_engine.Result != GameResult.InProgress && !t.IsLastStep) t.Advance(_engine);
        }
        finally
        {
            TutorialBusy = false;
            NotifyStateChanged();
        }
    }
}
