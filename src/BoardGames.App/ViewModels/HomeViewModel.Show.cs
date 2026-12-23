using System.Diagnostics;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── Hosted games (a quiz show): anyone may act, and the host keeps the time ──

    private readonly MoveClock _sinceLastMove = new();

    /// <summary>The time since the last move, which can start with time already gone (before a page reload).</summary>
    private sealed class MoveClock
    {
        private readonly Stopwatch _watch = Stopwatch.StartNew();
        private TimeSpan _before;

        public TimeSpan Before => _before;
        public TimeSpan Elapsed => _before + _watch.Elapsed;
        public void Restart() => Restart(TimeSpan.Zero);
        public void Restart(TimeSpan before) { _before = before; _watch.Restart(); }
    }

    private const string MoveClockKey = "bg_quiz_clock";

    /// <summary>When the position on the board came up, kept in the browser so that reloading the page doesn't start a question's clock again.</summary>
    private sealed record MoveStart(string Key, long StartedAtMs);

    private MoveStart? _moveStart;

    /// <summary>When the question on show was opened (Six Feathers' answering time runs from here).</summary>
    public DateTimeOffset? AskedAt => _moveStart is { } start && start.Key == MoveClockId ? DateTimeOffset.FromUnixTimeMilliseconds(start.StartedAtMs) : null;

    /// <summary>How long the position on show had been up when this page was loaded; nothing once play has moved on.</summary>
    public TimeSpan TimeBeforeReload => _sinceLastMove.Before;

    /// <summary>Names the position a quiz's clock is running in, or null where there is no such clock here (online shows are timed by the room).</summary>
    private string? MoveClockId =>
        SharedView is null && _engine.Result == GameResult.InProgress && _engine.MoveHistory.Count > 0 && (_engine.Rules is SixFeathersRules || _engine.Rules is IHostedPlay && !IsOnline)
            ? $"{Room?.Code ?? "here"}|{_engine.GameType}|{_engine.MoveHistory.Count}|{_engine.MoveHistory[^1]}" : null;

    /// <summary>Notes when this position came up, or, after a reload, picks up the time it had been up for.</summary>
    private async Task FollowMoveClockAsync()
    {
        if (MoveClockId is not { } key || _moveStart?.Key == key) return;
        var now = DateTimeOffset.UtcNow;
        // Only a page that has just opened can find its own position in the browser's note.
        var saved = _moveStart is null ? await _storage.GetJsonAsync<MoveStart>(MoveClockKey) : null;
        if (saved?.Key == key && saved.StartedAtMs <= now.ToUnixTimeMilliseconds())
        {
            _moveStart = saved;
            _sinceLastMove.Restart(now - DateTimeOffset.FromUnixTimeMilliseconds(saved.StartedAtMs));
            return;
        }
        _moveStart = new MoveStart(key, now.ToUnixTimeMilliseconds());
        await _storage.WriteJsonAsync(MoveClockKey, _moveStart);
    }

    /// <summary>The rules, where the game is run by a host against the clock; else null.</summary>
    private IHostedPlay? Show => _engine.Rules as IHostedPlay;

    /// <summary>How often a show that had to wait (the start screen, a replay) looks whether it can carry on.</summary>
    private const int ShowWaitMs = 700;

    /// <summary>The level of the computer in this seat, or null for a person's (or, online, the room's own affair).</summary>
    private Difficulty? ShowLevelOf(Player seat) =>
        Mode == GameMode.CvC || (Mode == GameMode.PvC && seat != HumanSide) ? Difficulty : null;

    /// <summary>
    /// Sets the show's next move going, unless someone acts first (each move sets the timer afresh).
    /// Online the room does this instead.
    /// </summary>
    private void ScheduleShow()
    {
        if (IsOnline || SharedView is not null || Show is not { } show || _engine.Result != GameResult.InProgress) return;
        if (show.NextHostMove(_engine.Board, ShowLevelOf) is not { } next)
        {
            _cvcScheduler.Cancel();
            return;
        }
        int moves = _engine.MoveHistory.Count;
        _cvcScheduler.Schedule(Math.Max(1, next.DelayMs - (int)Math.Min(int.MaxValue, _sinceLastMove.Elapsed.TotalMilliseconds)), () => DispatchAsync(async () =>
        {
            if (IsOnline || _engine.MoveHistory.Count != moves) return;
            if (ShowLobby && !IsWatchingTv || IsReplaying)
            {
                // Nobody is watching the live show: hold it there, and give the time back.
                _sinceLastMove.Restart();
                _cvcScheduler.Schedule(ShowWaitMs, () => DispatchAsync(ScheduleShow));
                return;
            }
            await _engine.HostMove(next.From, next.To);
        }));
    }

    /// <summary>The seats this page's person may act for: every one on a shared screen, else their own.</summary>
    public IReadOnlyList<Player> ShowSeats =>
        Show is null || _engine.Result != GameResult.InProgress || InputLocked ? [] : Mode switch
        {
            GameMode.PvP => PlayerTurns.InPlay(PlayerCount).ToList(),
            GameMode.PvC => [HumanSide],
            GameMode.Online => [Seat],
            _ => [],
        };

    /// <summary>Plays a person's move in the show: a buzz, an answer, starting it.</summary>
    public async Task ShowMoveAsync(int from, int to)
    {
        if (Show is not { } show || ShowSeats.Count == 0) return;
        if (Room is { } room)
        {
            await room.MoveAsync(Seat, from, to); // the room checks whose it is and stamps the time
            return;
        }
        var seat = show.SeatOf(_engine.Board, from);
        if (seat != Player.None && !ShowSeats.Contains(seat)) return;
        await _engine.HostMove(show.Stamp(_engine.Board, from, _sinceLastMove.Elapsed), to);
    }
}
