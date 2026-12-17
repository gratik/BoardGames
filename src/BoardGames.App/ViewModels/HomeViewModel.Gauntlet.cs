using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Gauntlet;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Progress;
using BoardGames.App.Infrastructure;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── The gauntlet: five different games against the computer, one score ──

    private const string GauntletKey = "bg_gauntlet_v1";

    /// <summary>What is saved of a gauntlet, so a reload doesn't lose it.</summary>
    private sealed record StoredGauntlet(List<GameType> Games, List<Outcome> Results, Difficulty Difficulty, bool Playing);

    private Random _gauntletRandom = new();
    private bool _gauntletPlaying;  // a gauntlet game is on the board and has no result yet
    private bool _gauntletStarting; // starting a gauntlet game: the new game mustn't end the gauntlet

    /// <summary>The gauntlet under way (or just finished, until closed); null when there is none.</summary>
    public GauntletRun? Gauntlet { get; private set; }

    /// <summary>A gauntlet game is being played: its moves stand (no undo).</summary>
    public bool GauntletPlaying => _gauntletPlaying;

    /// <summary>A gauntlet game has finished and the next is waiting for the player.</summary>
    public bool GauntletWaiting => Gauntlet is { IsOver: false } && !_gauntletPlaying;

    /// <summary>For tests: a seeded draw, so the games are known.</summary>
    internal void SeedGauntlet(int seed) => _gauntletRandom = new Random(seed);

    /// <summary>
    /// The start screen's gauntlet card: carries on with the gauntlet under way, or starts a new one.
    /// </summary>
    public async Task GauntletFromLobbyAsync()
    {
        if (Gauntlet is { IsOver: false } run)
        {
            if (_gauntletPlaying) await PlayFromLobbyAsync(run.Current!.Value);
            else await NextGauntletGameAsync();
            return;
        }
        await StartGauntletAsync();
    }

    /// <summary>Starts a gauntlet of five games against the computer, at the current difficulty.</summary>
    public async Task StartGauntletAsync()
    {
        if (IsOnline) return;
        if (IsWatchingTv) await StopTvAsync();
        Gauntlet = GauntletRun.Start(GauntletCatalog.Pick(_gauntletRandom), Difficulty);
        await PlayGauntletGameAsync();
    }

    /// <summary>After a gauntlet game's result: on to the next game.</summary>
    public async Task NextGauntletGameAsync()
    {
        if (!GauntletWaiting) return;
        await PlayGauntletGameAsync();
    }

    /// <summary>Gives up the gauntlet (or closes a finished one). The game on the board carries on as an ordinary game.</summary>
    public async Task EndGauntletAsync()
    {
        await DropGauntletAsync();
        NotifyStateChanged();
    }

    /// <summary>Forgets the gauntlet, here and in storage (the player chose another game, mode or a new game).</summary>
    private async Task DropGauntletAsync()
    {
        if (Gauntlet is null) return;
        Gauntlet = null;
        _gauntletPlaying = false;
        await _storage.RemoveAsync(GauntletKey);
    }

    private async Task PlayGauntletGameAsync()
    {
        if (Gauntlet?.Current is not { } type) return;
        _gauntletStarting = true;
        try
        {
            if (Mode != GameMode.PvC)
            {
                Mode = GameMode.PvC;
                AssignAiNamesIfNeeded();
            }
            Difficulty = Gauntlet.Difficulty;
            await HandleGameTypeChangedAsync(type); // a fresh game with the standard rules, even if it's the same game
        }
        finally { _gauntletStarting = false; }
        _gauntletPlaying = true;
        ShowLobby = false;
        await SaveGauntletAsync();
        NotifyStateChanged();
        await _js.TryInvokeVoidAsync("scrollTo", 0, 0);
    }

    /// <summary>A gauntlet game ended: add its result, and record the score once all five are played.</summary>
    private async Task RecordGauntletResultAsync()
    {
        if (Gauntlet is not { } run || !_gauntletPlaying || Mode != GameMode.PvC || _engine.Result == GameResult.InProgress) return;
        _gauntletPlaying = false;
        var mine = HumanSide.WinFor();
        var outcome = _engine.Result == GameResult.Draw ? Outcome.Draw : _engine.Result == mine ? Outcome.Win : Outcome.Loss;
        Gauntlet = run.With(outcome);
        if (Gauntlet.IsOver)
        {
            await _storage.RemoveAsync(GauntletKey);
            if (_progress is not null) await AnnounceAsync(await _progress.FinishGauntletAsync(Gauntlet.Score));
            Announcement = $"Gauntlet over: {Gauntlet.Score} points out of {GauntletCatalog.MaxScore}.";
        }
        else
        {
            await SaveGauntletAsync();
            Announcement = $"{(outcome == Outcome.Win ? "Won" : outcome == Outcome.Draw ? "Drawn" : "Lost")}. Next up: {GameCatalog.Get(Gauntlet.Current!.Value).Name}.";
        }
    }

    private Task SaveGauntletAsync() => Gauntlet is { } run
        ? _storage.WriteJsonAsync(GauntletKey, new StoredGauntlet([.. run.Games], [.. run.Results], run.Difficulty, _gauntletPlaying))
        : Task.CompletedTask;

    /// <summary>
    /// After the saved game is restored: picks the gauntlet back up if that game is its current one
    /// (or it was waiting for the next game). Anything else means the gauntlet was left behind.
    /// </summary>
    private async Task LoadGauntletAsync()
    {
        try
        {
            if (await _storage.GetJsonAsync<StoredGauntlet>(GauntletKey) is not { Games.Count: GauntletCatalog.Length } saved) return;
            var run = new GauntletRun(saved.Games, saved.Results, saved.Difficulty);
            bool resumes = !run.IsOver && Mode == GameMode.PvC
                && (!saved.Playing || (SelectedGame == run.Current && _engine.Result == GameResult.InProgress));
            if (!resumes)
            {
                await _storage.RemoveAsync(GauntletKey);
                return;
            }
            Gauntlet = run;
            _gauntletPlaying = saved.Playing;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Couldn't restore the gauntlet.");
        }
    }
}
