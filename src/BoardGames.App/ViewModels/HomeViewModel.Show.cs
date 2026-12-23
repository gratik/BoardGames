using System.Diagnostics;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── Hosted games (a quiz show): anyone may act, and the host keeps the time ──

    private readonly Stopwatch _sinceLastMove = Stopwatch.StartNew();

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
        _cvcScheduler.Schedule(Math.Max(1, next.DelayMs - (int)_sinceLastMove.ElapsedMilliseconds), () => DispatchAsync(async () =>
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
