using Microsoft.JSInterop;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Infrastructure;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Tutorials;

namespace BoardGames.App.ViewModels;

/// <summary>The ways to start a game that the start question offers.</summary>
public enum StartChoice { Learn, Computer, Friend, Online }

// "How do you want to play?", asked the first time a game is opened and for a surprise game.
public partial class HomeViewModel
{
    internal const string MetKey = "bg_met";

    private HashSet<GameType> _met = [];
    private List<GameType> _surprisePool = [];

    /// <summary>The game the start question is about, or null when it isn't showing.</summary>
    public GameType? Starting { get; private set; }

    /// <summary>Whether the start question can offer a different surprise game.</summary>
    public bool CanSurpriseAgain => Starting is not null && _surprisePool.Count > 1;

    /// <summary>Whether the game in question has a lesson.</summary>
    public bool StartingHasLesson => Starting is { } game && TutorialCatalog.For(game) is not null;

    private async Task LoadMetAsync() =>
        _met = Known(await _storage.GetJsonAsync<List<string>>(MetKey)).ToHashSet();

    /// <summary>Games played or opened before the question existed count as met too.</summary>
    private bool HasMet(GameType game) => _met.Contains(game) || _recent.Contains(game) || Progress.RecordFor(game).Played > 0;

    /// <summary>
    /// Opens a game from a card or the game menu. The first time, it asks how to play before anything starts;
    /// after that, or online or while watching the computers, it goes straight in.
    /// </summary>
    public async Task OpenGameAsync(GameType type)
    {
        if (IsWatchingTv) await StopTvAsync(); // back to your own settings first
        bool carriesOn = type == SelectedGame && _engine.MoveHistory.Count > 0;
        if (carriesOn || IsOnline || Mode == GameMode.CvC || HasMet(type))
        {
            await PlayFromLobbyAsync(type);
            return;
        }
        _surprisePool = [];
        Starting = type;
        NotifyStateChanged();
    }

    /// <summary>Offers a random game from <paramref name="pool"/> (the games the filters show).</summary>
    public void Surprise(IReadOnlyList<GameType> pool)
    {
        if (pool.Count == 0 || IsOnline) return;
        _surprisePool = [.. pool];
        PickSurprise();
    }

    public void SurpriseAgain()
    {
        if (CanSurpriseAgain) PickSurprise();
    }

    private void PickSurprise()
    {
        // Not the game just offered, and something you haven't just played where there is a choice.
        var others = _surprisePool.Where(g => g != Starting).ToList();
        if (others.Count == 0) others = _surprisePool;
        var fresh = others.Where(g => !_recent.Contains(g)).ToList();
        var from = fresh.Count > 0 ? fresh : others;
        Starting = from[Random.Shared.Next(from.Count)];
        NotifyStateChanged();
    }

    /// <summary>Closes the start question without starting anything.</summary>
    public void CancelStart()
    {
        Starting = null;
        NotifyStateChanged();
    }

    /// <summary>Starts the game in question the chosen way.</summary>
    public async Task StartAsync(StartChoice choice)
    {
        if (Starting is not { } type || _openingGame) return;
        _openingGame = true;
        Starting = null;
        try { await OpenGameAsync(type, choice); }
        finally
        {
            _openingGame = false;
            NotifyStateChanged();
        }
    }

    // The old board can become visible while settings are being saved and the new game is resetting.
    private bool _openingGame;

    private async Task OpenGameAsync(GameType type, StartChoice choice)
    {
        if (_met.Add(type)) await _storage.WriteJsonAsync(MetKey, _met.Select(g => g.ToString()).ToList());
        await NoteRecentAsync(type);
        SelectGame(type);
        switch (choice)
        {
            case StartChoice.Learn:
                Mode = GameMode.PvC; // where the lesson leaves you: ready to play the computer
                AssignAiNamesIfNeeded();
                await DropGauntletAsync();
                await StartTutorialAsync();
                break;
            case StartChoice.Friend:
                await HandleModeChangedAsync(GameMode.PvP);
                break;
            case StartChoice.Online when OnlineAvailable && IsOnlinePlayable:
                await HandleModeChangedAsync(GameMode.Online);
                break;
            default:
                await HandleModeChangedAsync(GameMode.PvC);
                break;
        }
        await _js.TryInvokeVoidAsync("scrollTo", 0, 0);
    }
}
