using BoardGames.App.Core.Models;
using BoardGames.App.Core.Progress;
using BoardGames.App.Core.Services;

namespace BoardGames.App.ViewModels;

/// <summary>
/// Rattletrap's rules know at once how a marble will run, but the board takes seconds to show it. Until it is down, the
/// move list, the result, its tune and the records beside the board don't tell.
/// </summary>
public partial class HomeViewModel
{
    /// <summary>The runs the board is still showing: which move let the marble go. They are shown one after the other.</summary>
    private readonly List<int> _running = [];
    private DateTime _runsEnd;

    /// <summary>Whether the game is over, but a marble still has to land before anyone may know.</summary>
    public bool ResultHeld => _running.Count > 0 && _engine.Result != GameResult.InProgress;

    /// <summary>The moves in words, without how a marble that is still running will land.</summary>
    public IReadOnlyList<string> ShownNotations => _running.Count == 0 ? _engine.MoveNotations
        : [.. _engine.MoveNotations.Select((text, i) => _running.Contains(i) ? "Let a marble go" : text)];

    /// <summary>The records as the page may show them: a win isn't counted before it is seen.</summary>
    public PlayerProgress ShownProgress => ResultHeld ? _progressBefore ?? Progress : Progress;
    private PlayerProgress? _progressBefore;

    /// <summary>Notes a marble let go by the last move, and tells the page when it is down.</summary>
    private void FollowMarble()
    {
        int last = _engine.MoveHistory.Count - 1;
        _running.RemoveAll(i => i > last); // taken back, or a new game
        if (_running.Count == 0) _runsEnd = DateTime.UtcNow;
        if (_engine.GameType != GameType.Rattletrap || _restoring || !Graphics.Animations || last < 0 || _running.Contains(last)
            || _engine.MoveHistory[last] / 10000 - 1 is not (>= RattletrapRules.LetGoFrom and < TableGame.DealFrom)) return;
        _running.Add(last);
        _progressBefore = Progress;
        _runsEnd = _runsEnd.AddSeconds(RattletrapRules.LastRunSeconds(_engine.Board));
        _ = LandAsync(last, _engine.MoveHistory[last], _runsEnd - DateTime.UtcNow);
    }

    private async Task LandAsync(int move, int played, TimeSpan wait)
    {
        if (!await DelayAsync((int)Math.Max(1, wait.TotalMilliseconds))) return;
        // The same move of the same game, or it is no longer news.
        if (!_running.Contains(move) || _engine.MoveHistory.Count <= move || _engine.MoveHistory[move] != played)
        {
            await AnnounceAsync([]); // an achievement that waited for the marble
            return;
        }
        bool held = ResultHeld;
        _running.Remove(move);
        if (_engine.MoveHistory.Count == move + 1 || held) AnnounceLastMove();
        if (held && !ResultHeld)
        {
            UpdateBanter();
            await ShowResultAsync();
            await AnnounceAsync([]);
        }
        if (_running.Count == 0) UpdateCommentary();
        NotifyStateChanged();
    }
}
