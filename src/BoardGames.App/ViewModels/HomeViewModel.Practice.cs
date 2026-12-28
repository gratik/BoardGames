using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Review;
using BoardGames.App.Infrastructure;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    public bool Practice { get; private set; }
    private bool _returnToTv;
    public bool ReturnToTv => _returnToTv;
    private string? _originalMove;
    private int _branchAt;
    public bool UsedHint { get; private set; }
    public bool CanJumpIn => IsWatchingTv && CvcPaused && !ReplayPlaying && !IsAiThinking && _engine.Result == GameResult.InProgress
        && PlayerCount == 2 && !IsSolo && !PieceVisibility.HidesInformation(SelectedGame, Variant);
    public bool CanBranch => !IsOnline && !Practice && !IsWatchingTv && Night == null && LocalSeries == null && Gauntlet == null
        && Tutorial == null && Puzzle == null && IsReplaying && !ReplayPlaying && PlayerCount == 2 && !IsSolo
        && _engine.Result != GameResult.InProgress && !PieceVisibility.HidesInformation(SelectedGame, Variant)
        && GameReviewer.Supports(SelectedGame);
    public string? BranchFeedback { get; private set; }

    private void CheckAttempt()
    {
        if (!Practice || _originalMove == null) return;
        if (_engine.MoveHistory.Count <= _branchAt) BranchFeedback = null;
        if (_engine.MoveHistory.Count != _branchAt + 1) return;
        int encoded = _engine.MoveHistory[_branchAt];
        var (before, who) = _engine.GetPositionAfter(_branchAt);
        var review = new GameReviewer(_engine.Rules).ReviewMove(_branchAt, before, who, (encoded / 10000 - 1, encoded % 10000));
        BranchFeedback = $"Original move: {_originalMove}. " + (review != null ? MarkFor(review).Note :
            _engine.Result == who.WinFor() ? "You found a win!" : "No immediate mistake found.");
    }

    public async Task PlayPositionAsync(Player side)
    {
        if ((!CanJumpIn && !CanBranch) || side is not (Player.X or Player.O) || (CanBranch && side != ReplayToMove)) return;
        _returnToTv = IsWatchingTv;
        _branchAt = ReplayIndex ?? _engine.MoveHistory.Count;
        _originalMove = CanBranch ? _engine.MoveNotations[_branchAt] : null;
        BranchFeedback = null;
        var history = _engine.MoveHistory.Take(_branchAt).ToArray();
        var config = _engine.CurrentConfiguration with { Clock = null };
        ExitReplay();
        ClearSelection();
        ClearHint();
        CancelReview();
        EndSharedView();
        EndTv();
        _cvcScheduler.Cancel();
        _cvcScheduler.ClearPause();
        await StopConfettiAsync();
        LocalSeries = null;
        Mode = GameMode.PvC;
        Practice = true;
        HumanSide = side;
        _engine.HumanSide = side;
        _resultPersisted = true;
        AssignAiNamesIfNeeded();
        await _engine.RestoreGame(SelectedGame, Mode, Difficulty, config, history);
        NotifyStateChanged();
    }

    public async Task LeavePracticeAsync()
    {
        _cvcScheduler.Cancel();
        _originalMove = null;
        FriendChallenge = null;
        BranchFeedback = null;
        Practice = false;
        ShowLobby = true;
        bool tv = _returnToTv;
        _returnToTv = false;
        await LoadGameStateAsync();
        if (tv) await StartTvAsync();
        NotifyStateChanged();
    }

    public async Task PracticeLessonAsync()
    {
        if (Tutorial == null) return;
        if (Tutorial.IsLastStep && _progress != null) await AnnounceAsync(await _progress.CompleteTutorialAsync(Tutorial.Tutorial.Game));
        EndTutorial();
        Mode = GameMode.PvC;
        HumanSide = Player.X;
        AssignAiNamesIfNeeded();
        await StartPracticeAsync();
    }

    private async Task StartPracticeAsync()
    {
        LocalSeries = null;
        Practice = true;
        _startingSession = true;
        try { await StartNewGameAsync(); }
        finally { _startingSession = false; }
    }

    public int DealId
    {
        get
        {
            if (!CanChooseDeal || _engine.MoveHistory.Count == 0) return 0;
            int number = _engine.MoveHistory[0] / 10000 - 1 - KlondikeRules.DealFrom;
            return number is > 0 and <= KlondikeRules.MaxDeal ? number : 0;
        }
    }

    public sealed record DealChallenge(GameType Game, int Variant, int Deal, int Moves, bool Solved, bool Hint)
    {
        // The version pins the deal generator. No moves, board data or identity are included.
        public string Code => $"1-{(int)Game}-{Variant}-{Deal}-{Moves}-{(Solved ? 1 : 0)}-{(Hint ? 1 : 0)}";
        public static DealChallenge? Parse(string code)
        {
            var parts = code.Split('-');
            if (parts.Length != 7 || parts[0] != "1" || parts.Any(x => !int.TryParse(x, out _))) return null;
            var n = parts.Select(int.Parse).ToArray();
            var game = (GameType)n[1];
            if (game is not (GameType.Nonogram or GameType.FreeCell) || n[2] < 0 || n[2] >= (GameCatalog.Get(game).Variants?.Count ?? 1)
                || n[3] is < 1 or > KlondikeRules.MaxDeal || n[4] < 0 || n[5] > 1 || n[6] > 1) return null;
            return new(game, n[2], n[3], n[4], n[5] == 1, n[6] == 1);
        }
    }

    public DealChallenge? FriendChallenge { get; private set; }
    public bool CanChallenge => DealId > 0 && SelectedGame is (GameType.Nonogram or GameType.FreeCell)
        && _engine.Result != GameResult.InProgress && SharedView == null;
    public string Attempt => $"{(_engine.Result == GameResult.XWins ? "Solved" : "Unfinished")} in {_engine.MoveHistory.Count - 1} moves{(UsedHint ? " with hints" : "")}";

    public async Task SendChallengeAsync(string root)
    {
        if (!CanChallenge) return;
        var deal = new DealChallenge(SelectedGame, Variant, DealId, _engine.MoveHistory.Count - 1, _engine.Result == GameResult.XWins, UsedHint);
        var link = $"{root.TrimEnd('/')}/?dealChallenge={deal.Code}";
        var how = await _js.TryInvokeAsync<string>("bgShare.invite", link, $"Try my {GameCatalog.DisplayName(SelectedGame)} deal");
        ShareLinkToCopy = how.Value is "shared" or "copied" ? null : link;
        await FlashShareNoticeAsync(how.Value == "copied" ? "Challenge copied" : null);
    }

    public async Task AcceptChallengeAsync(string code)
    {
        if (IsOnline || DealChallenge.Parse(code) is not { } deal) return;
        _cvcScheduler.Cancel();
        EndTutorial();
        EndPuzzle();
        ShowLobby = false;
        SelectedGame = deal.Game;
        Variant = deal.Variant;
        BoardSize = GameCatalog.Get(SelectedGame).BoardSizeFor(Variant);
        PlayerCount = 2;
        Is3D = false;
        Mode = GameMode.PvC;
        HumanSide = Player.X;
        AssignAiNamesIfNeeded();
        FriendChallenge = deal;
        await StartPracticeAsync();
        await PlayDealAsync(deal.Deal);
    }
}
