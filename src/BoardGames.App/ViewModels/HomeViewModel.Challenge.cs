using System.Globalization;
using BoardGames.App.Core.Challenges;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Infrastructure;
using Microsoft.JSInterop;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── The daily challenge: the same deal for everyone, and a score to share ──

    private DateOnly? _challengeDay; // from a friend's link

    /// <summary>Today's challenge, or the one a friend's link named.</summary>
    public DailyChallenge Challenge => DailyChallenge.For(_challengeDay ?? Today);

    /// <summary>Your score in it: the first go counts. Null until then.</summary>
    public ChallengeScore? ChallengeResult => Progress.Challenges.GetValueOrDefault(Challenge.Day);

    /// <summary>Whether the game on the board is the challenge.</summary>
    public bool PlayingChallenge => Mode == GameMode.PvC && !ShowLobby && SharedView is null && Tutorial is null && Puzzle is null
        && SelectedGame == Challenge.Game && Variant == 0 && _engine.MoveHistory is { Count: > 0 } moves && Challenge.IsDealtBy(moves[0]);

    /// <summary>The score of the position on the board.</summary>
    public ChallengeScore ChallengeSoFar => Challenge.Score(_engine.Board, _engine.MoveHistory.Count);

    /// <summary>True for a moment after the score was copied.</summary>
    public bool ChallengeCopied { get; private set; }

    /// <summary>Deals the challenge, or goes back to it if it is on the board.</summary>
    public async Task StartChallengeAsync()
    {
        if (IsOnline) return;
        if (IsWatchingTv) await StopTvAsync();
        var challenge = Challenge;
        bool onBoard = SelectedGame == challenge.Game && Mode == GameMode.PvC && Variant == 0 && _engine.Result == GameResult.InProgress
            && _engine.MoveHistory is { Count: > 0 } moves && challenge.IsDealtBy(moves[0]);
        if (onBoard) ShowLobby = false;
        else
        {
            await NoteRecentAsync(challenge.Game);
            SelectGame(challenge.Game);
            await HandleModeChangedAsync(GameMode.PvC);
            await PlayDealAsync(challenge.Deal);
        }
        NotifyStateChanged();
        await _js.TryInvokeVoidAsync("scrollTo", 0, 0);
    }

    /// <summary>Stops here and takes the score so far.</summary>
    public async Task FinishChallengeAsync()
    {
        if (PlayingChallenge) await SaveChallengeAsync();
        NotifyStateChanged();
    }

    /// <summary>The game ended, solved or stuck: if it was the challenge, that is the score.</summary>
    private Task RecordChallengeAsync() => PlayingChallenge ? SaveChallengeAsync() : Task.CompletedTask;

    private async Task SaveChallengeAsync()
    {
        if (_progress is null || ChallengeResult is not null) return;
        await AnnounceAsync(await _progress.RecordChallengeAsync(Challenge.Day, ChallengeSoFar));
    }

    /// <summary>Sends the score to friends (the phone's share sheet where there is one, else the clipboard).</summary>
    public async Task ShareChallengeAsync(string baseUri)
    {
        if (ChallengeResult is not { } score) return;
        var how = await _js.TryInvokeAsync<string>("bgShare.text", Challenge.ShareText(score, baseUri));
        if (how.Value != "copied") return;
        ChallengeCopied = true;
        NotifyStateChanged();
        if (!await DelayAsync(2000)) return;
        ChallengeCopied = false;
        NotifyStateChanged();
    }

    /// <summary>
    /// Opens a friend's link (<c>/?challenge=2026-12-24</c>): the start screen, with that day's challenge on its
    /// tile. Nothing is dealt yet, so a game in progress isn't lost to a link.
    /// </summary>
    public async Task OpenChallengeLinkAsync(string? day)
    {
        await _js.TryInvokeVoidAsync("bgShare.clearParam", "challenge");
        if (IsOnline || !DateOnly.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return;
        // A friend east of here may be a day ahead: their day is fine, anything later isn't out yet.
        if (date < DailyChallenge.First || date > Today.AddDays(1)) return;
        _challengeDay = date == Today ? null : date;
        ShowLobby = true;
        NotifyStateChanged();
    }
}
