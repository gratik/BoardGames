using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── Rounds against the clock (Letter Maze's sand timer) ─────────

    private const string RoundKey = "ttt_timed_round";

    /// <summary>When a round began, kept in the browser so that reloading the page doesn't stop the clock.</summary>
    private sealed record RoundStart(string Key, long StartedAtMs);

    private RoundStart? _round;
    private DateTimeOffset _roundEnds;
    private CancellationTokenSource? _roundStop;

    /// <summary>The timed round this page is playing, or null.</summary>
    public TimedRound? RoundNow
    {
        get
        {
            if (_engine.Result != GameResult.InProgress || SharedView is not null || _engine.Rules is not ITimedRounds rules || rules.RoundNow(_engine.Board) is not { } round) return null;
            bool mine = Mode switch
            {
                GameMode.PvP => true,
                GameMode.PvC => round.Player == HumanSide,
                GameMode.Online => round.Player == Seat,
                _ => false,
            };
            return mine ? round : null;
        }
    }

    /// <summary>The time left in <see cref="RoundNow"/>, or null when no round is running here.</summary>
    public TimeSpan? RoundLeft =>
        RoundNow is null || _round is null ? null : _roundEnds - DateTimeOffset.UtcNow is var left && left > TimeSpan.Zero ? left : TimeSpan.Zero;

    /// <summary>Starts, carries on or stops the round's clock to match the board. Called after every change.</summary>
    private async Task FollowRoundAsync()
    {
        if (RoundNow is not { } round)
        {
            _round = null;
            _roundStop?.Cancel();
            _roundStop = null;
            return;
        }
        string key = $"{Room?.Code ?? "here"}|{round.Key}";
        if (_round?.Key == key) return; // its clock is already running
        var now = DateTimeOffset.UtcNow;
        var saved = await _storage.GetJsonAsync<RoundStart>(RoundKey);
        bool carriesOn = saved?.Key == key && saved.StartedAtMs <= now.ToUnixTimeMilliseconds();
        _round = carriesOn ? saved! : new RoundStart(key, now.ToUnixTimeMilliseconds());
        if (!carriesOn) await _storage.WriteJsonAsync(RoundKey, _round);
        _roundEnds = DateTimeOffset.FromUnixTimeMilliseconds(_round.StartedAtMs).AddSeconds(round.Seconds);
        _roundStop?.Cancel();
        _roundStop = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _ = EndRoundAsync(key, _roundStop.Token);
    }

    private async Task EndRoundAsync(string key, CancellationToken stop)
    {
        try
        {
            if (_roundEnds - DateTimeOffset.UtcNow is var left && left > TimeSpan.Zero) await Task.Delay(left, stop);
        }
        catch (OperationCanceledException) { return; }
        await DispatchAsync(async () =>
        {
            if (stop.IsCancellationRequested || _round?.Key != key || RoundNow is not { } round) return;
            await PlayMoveAsync(round.From, round.To);
            await PlaySoundAsync("move");
        });
    }
}
