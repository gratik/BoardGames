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

    /// <summary>The move the running review is looking at, by its index in the history.</summary>
    public int? ReviewingMove { get; private set; }

    /// <summary>True while the finished game is being reviewed.</summary>
    public bool ReviewRunning => _reviewCts is not null;

    /// <summary>The review of the game as it stands; null if there is none, or the game has moved on since.</summary>
    public IReadOnlyList<MoveReview>? Review =>
        _review is not null && _reviewedGame == (SelectedGame, _engine.MoveHistory.Count) ? _review : null;

    /// <summary>A finished game of a kind the reviewer understands (see <see cref="GameReviewer.Supports"/>).</summary>
    public bool CanReview => _engine.Result != GameResult.InProgress && _engine.MoveHistory.Count > 0
        && Tutorial is null && Puzzle is null && !IsSpectator && PlayerCount <= 2 && GameReviewer.Supports(SelectedGame);

    /// <summary>Each flagged move's mark, by its index in the history.</summary>
    public IReadOnlyDictionary<int, ReviewMark>? ReviewMarks => Review?.ToDictionary(r => r.MoveIndex, MarkFor);

    /// <summary>One line for the move list: what the review found.</summary>
    public string? ReviewSummary => Review switch
    {
        null => null,
        { Count: 0 } => ReviewScale.For(SelectedGame) is null ? "No missed wins or blunders found." : "No mistakes found.",
        var found => Listed(
        [
            Count(found.Count(r => r.Verdict == ReviewVerdict.Blunder), "blunder"),
            Count(found.Count(r => r.Verdict == ReviewVerdict.MissedWin), "missed win"),
            Count(found.Count(r => r.Verdict is ReviewVerdict.LetWinSlip or ReviewVerdict.Loss or ReviewVerdict.WorsePosition), "mistake"),
            Count(found.Count(r => r.Verdict == ReviewVerdict.MissedGain), "missed chance"),
        ]) + ". Pick a marked move to see why.",
    };

    private static string? Count(int n, string what) => n switch { 0 => null, 1 => $"1 {what}", _ => $"{n} {what}s" };

    private static string Listed(IEnumerable<string?> parts)
    {
        var said = parts.OfType<string>().ToList();
        return said.Count == 1 ? said[0] : $"{string.Join(", ", said.SkipLast(1))} and {said[^1]}";
    }

    /// <summary>The move to show first once the game is reviewed: the first that decided it, else the first mistake.</summary>
    public int? FirstReviewedMove => (Review?.FirstOrDefault(r => r.Decisive) ?? Review?.FirstOrDefault())?.MoveIndex;

    private ReviewMark MarkFor(MoveReview r)
    {
        string who = NameOf(r.Mover), them = NameOf(r.Mover == Player.X ? Player.O : Player.X);
        string after = r.Threat is null ? "" : $" after {r.Threat}";
        return r.Verdict switch
        {
            ReviewVerdict.Blunder => new("??", "Blunder",
                $"{r.Played} let {them} win with {r.Threat}. Playing {r.Better} would have stopped it."),
            ReviewVerdict.LetWinSlip when r.Solved => new("?", "Mistake",
                $"With best play from here, {them} wins. {r.Better} would have held the draw."),
            ReviewVerdict.LetWinSlip => new("?", "Mistake",
                $"{r.Played} let {them} force a win{(r.Threat is null ? "" : $", starting with {r.Threat}")}. {r.Better} would have been safer."),
            ReviewVerdict.Loss => new("?", "Mistake",
                $"{r.Played} lost {r.Cost}{after}. {r.Better} was better."),
            ReviewVerdict.WorsePosition => new("?", "Mistake", r.Cost.Length > 0
                ? $"{r.Played} cost {who} about {r.Cost}, compared with {r.Better}."
                : $"{r.Played} left {who} in a clearly worse position than {r.Better} would have."),
            ReviewVerdict.MissedGain => new("?!", "Missed chance",
                $"{who} could have come out {r.Cost} ahead with {r.Better}."),
            _ => new("?!", "Missed win", r switch
            {
                { WinIn: 1 } => $"{who} could have won at once with {r.Better}.",
                { WinIn: 2 } => $"{who} could have forced a win in two moves, starting with {r.Better}.",
                { Solved: true } => $"{who} was winning with best play, starting with {r.Better}.",
                _ => $"{who} could have forced a win, starting with {r.Better}.",
            }),
        };
    }

    /// <summary>
    /// Reviews the finished game in the background: your moves against the computer or online, both
    /// sides otherwise. The search runs off the circuit on its own copy of the rules.
    /// </summary>
    public async Task StartReviewAsync()
    {
        if (!CanReview || ReviewRunning || Review is not null) return;
        if (CanPauseCvc && !CvcPaused) ToggleCvcPause(); // or the computers' next game would sweep this one away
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
            var progress = new Progress<int>(move =>
            {
                if (_reviewCts != cts) return;
                ReviewingMove = move;
                NotifyStateChanged();
            });
            var found = await Task.Run(() => ReviewGame(game, start, history, movers, sides, progress, cts.Token), cts.Token);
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
            if (_reviewCts == cts) (_reviewCts, ReviewingMove) = (null, null);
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
        ReviewVerdict.LetWinSlip =>
            $"Last time, {r.Played} let {NameOf(r.Mover == Player.X ? Player.O : Player.X)} force a win. Find a safer move.",
        ReviewVerdict.Loss => $"Last time, {r.Played} lost {r.Cost}. Find a better move.",
        ReviewVerdict.WorsePosition => $"Last time, {r.Played} left {NameOf(r.Mover)} worse off. Find a stronger move.",
        ReviewVerdict.MissedGain => $"Last time, {NameOf(r.Mover)} missed the chance to come out {r.Cost} ahead. Can you find it?",
        _ => $"Last time, {NameOf(r.Mover)} missed a {r.WinIn switch { 1 => "win in one move", 2 => "forced win in two moves", _ => "win" }}. Can you find it?",
    };

    /// <summary>Stops a review that is still running (a new game, another game).</summary>
    private void CancelReview()
    {
        _reviewCts?.Cancel();
        _reviewCts = null;
        _review = null; // the next game may come to have as many moves
        ReviewingMove = null;
    }

    private static IReadOnlyList<MoveReview> ReviewGame(GameType game, Board start, int[] history, Player[] movers,
        IReadOnlySet<Player>? sides, IProgress<int> progress, CancellationToken cancel)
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
        return new GameReviewer(rules).Review(history, movers, i => (before[i], movers[i]), sides, cancel, progress.Report);
    }
}
