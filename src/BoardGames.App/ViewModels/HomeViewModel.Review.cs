using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Review;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── Game review ─────────────────────────────────────────────────

    private CancellationTokenSource? _reviewCts;
    private IReadOnlyList<MoveReview>? _review;
    private (GameType Game, int Moves) _reviewedGame;

    /// <summary>True while the finished game is being reviewed.</summary>
    public bool ReviewRunning => _reviewCts is not null;

    /// <summary>The review of the game as it stands; null if there is none, or the game has moved on since.</summary>
    public IReadOnlyList<MoveReview>? Review =>
        _review is not null && _reviewedGame == (SelectedGame, _engine.MoveHistory.Count) ? _review : null;

    /// <summary>A finished game of a kind the reviewer understands (see <see cref="GameReviewer.Supports"/>).</summary>
    public bool CanReview => _engine.Result != GameResult.InProgress && _engine.MoveHistory.Count > 0
        && Tutorial is null && Puzzle is null && !IsSpectator && GameReviewer.Supports(SelectedGame);

    /// <summary>Each flagged move's mark, by its index in the history.</summary>
    public IReadOnlyDictionary<int, ReviewMark>? ReviewMarks => Review?.ToDictionary(r => r.MoveIndex, MarkFor);

    /// <summary>One line for the move list: what the review found.</summary>
    public string? ReviewSummary => Review switch
    {
        null => null,
        { Count: 0 } => "No blunders or missed wins found.",
        var found => string.Join(" and ", new[]
        {
            Count(found.Count(r => r.Verdict == ReviewVerdict.Blunder), "blunder"),
            Count(found.Count(r => r.Verdict == ReviewVerdict.MissedWin), "missed win"),
        }.Where(s => s is not null)) + ". Pick a marked move to see why.",
    };

    private static string? Count(int n, string what) => n switch { 0 => null, 1 => $"1 {what}", _ => $"{n} {what}s" };

    private ReviewMark MarkFor(MoveReview r)
    {
        string who = NameOf(r.Mover);
        return r.Verdict switch
        {
            ReviewVerdict.Blunder => new("??", "Blunder",
                $"{r.Played} let {NameOf(r.Mover == Player.X ? Player.O : Player.X)} win with {r.Threat}. Playing {r.Better} would have stopped it."),
            _ => new("?!", "Missed win", r.WinIn == 1
                ? $"{who} could have won at once with {r.Better}."
                : $"{who} could have forced a win in two moves, starting with {r.Better}."),
        };
    }

    /// <summary>
    /// Reviews the finished game in the background: your moves against the computer or online, both
    /// sides otherwise. The search runs off the circuit on its own copy of the rules.
    /// </summary>
    public async Task StartReviewAsync()
    {
        if (!CanReview || ReviewRunning || Review is not null) return;
        var game = SelectedGame;
        var history = _engine.MoveHistory.ToArray();
        var movers = _engine.MoveMovers.ToArray();
        var start = _engine.GetPositionAfter(0).Board.Clone();
        IReadOnlySet<Player>? sides = Mode switch
        {
            GameMode.PvC => new HashSet<Player> { HumanSide },
            GameMode.Online => new HashSet<Player> { Seat },
            _ => null,
        };
        var cts = _reviewCts = NewLoopToken();
        NotifyStateChanged();
        try
        {
            var found = await Task.Run(() => ReviewGame(game, start, history, movers, sides, cts.Token), cts.Token);
            if (cts.IsCancellationRequested) return;
            _review = found;
            _reviewedGame = (game, history.Length);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Reviewing the game failed.");
        }
        finally
        {
            if (_reviewCts == cts) _reviewCts = null;
            cts.Dispose();
        }
        NotifyStateChanged();
    }

    // ── Trying again from a mistake ─────────────────────────────────

    /// <summary>
    /// While replaying from a reviewed mistake: what went wrong last time, without giving the answer
    /// away. Cleared by a new game.
    /// </summary>
    public string? RetryNote { get; private set; }

    /// <summary>
    /// Whether the game can go back to just before reviewed move <paramref name="moveIndex"/> to play
    /// it again: a finished game you played yourself (against the computer, or hot-seat), not online.
    /// </summary>
    public bool CanTryAgainFrom(int moveIndex) =>
        Review?.Any(r => r.MoveIndex == moveIndex) == true && Mode is GameMode.PvC or GameMode.PvP
        && Tutorial is null && Puzzle is null && _engine.Result != GameResult.InProgress;

    /// <summary>
    /// Takes the game back to the position before reviewed move <paramref name="moveIndex"/>, for
    /// another go. The game's result has already been recorded, so how the retry ends doesn't count.
    /// </summary>
    public async Task TryAgainFromAsync(int moveIndex)
    {
        if (!CanTryAgainFrom(moveIndex)) return;
        var review = Review!.First(r => r.MoveIndex == moveIndex);
        var keep = _engine.MoveHistory.Take(moveIndex).ToList();
        CancelReview();
        ExitReplay();
        _cvcScheduler.Cancel();
        IsAiThinking = false;
        HintIndex = null;
        SelectedSourceIndex = null;
        ValidDestinations = null;
        await StopConfettiAsync();
        _resultPersisted = true; // practice: the game already counted once
        RetryNote = RetryNoteFor(review); // before the restore, which saves the game with it
        await _engine.RestoreGame(SelectedGame, Mode, Difficulty, _engine.CurrentConfiguration, keep);
        Announcement = $"Back to move {moveIndex + 1}. {RetryNote}";
        NotifyStateChanged();
    }

    private string RetryNoteFor(MoveReview r) => r.Verdict switch
    {
        ReviewVerdict.Blunder =>
            $"Last time, {r.Played} let {NameOf(r.Mover == Player.X ? Player.O : Player.X)} win with {r.Threat}. Find a move that stops it.",
        _ => $"Last time, {NameOf(r.Mover)} missed a {(r.WinIn == 1 ? "win in one move" : "forced win in two moves")}. Can you find it?",
    };

    /// <summary>Stops a review that is still running (a new game, another game).</summary>
    private void CancelReview()
    {
        _reviewCts?.Cancel();
        _reviewCts = null;
    }

    private static IReadOnlyList<MoveReview> ReviewGame(GameType game, Board start, int[] history, Player[] movers,
        IReadOnlySet<Player>? sides, CancellationToken cancel)
    {
        var rules = (IGameRules)Activator.CreateInstance(GameCatalog.Get(game).RulesType)!;
        // Replay once, keeping the position before each move (reviewed games have no dice, so this is exact).
        var before = new List<Board>(history.Length);
        var board = start.Clone();
        for (int i = 0; i < history.Length; i++)
        {
            before.Add(board.Clone());
            rules.ExecuteMove(board, history[i] / 10000 - 1, history[i] % 10000, movers[i]);
        }
        return new GameReviewer(rules).Review(history, movers, i => (before[i], movers[i]), sides, cancel);
    }
}
