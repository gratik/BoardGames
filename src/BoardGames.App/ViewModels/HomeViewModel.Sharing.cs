using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Sharing;
using BoardGames.App.Infrastructure;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── Saving and sharing games ────────────────────────────────────

    /// <summary>The shared or opened game being viewed, or null. While set, nothing is saved over your own game.</summary>
    public SharedGame? SharedView { get; private set; }

    /// <summary>Why the last link or file couldn't be opened, or null.</summary>
    public string? ShareError { get; private set; }

    /// <summary>A moment of feedback after sharing ("Link copied"), or null.</summary>
    public string? ShareNotice { get; private set; }

    /// <summary>The share link, shown to copy by hand when the browser wouldn't copy or share it.</summary>
    public string? ShareLinkToCopy { get; private set; }

    /// <summary>True when there is a game here worth sharing or saving.
    /// Not while a game with hidden pieces is being played: its moves would show the other side's fleet,
    /// hand or code. Even a finished Mus replay reveals face-down discards through its seeds.</summary>
    public bool CanShareGame => (!SecretHomeworlds || _engine.Result != GameResult.InProgress) && !_engine.GameType.KeepsHandsPrivate(_engine.Board.Variant) && _engine.MoveHistory.Count > 0 && Tutorial is null && Puzzle is null
        && !((PieceVisibility.HidesInformation(_engine.GameType) || StillConcealing) && _engine.Result == GameResult.InProgress
             && _engine.Mode != GameMode.CvC && SharedView is null);

    /// <summary>Whether one side has still to see something the other has done.</summary>
    private bool StillConcealing => _engine.Rules is IConcealing hides && !ReferenceEquals(hides.SeenBy(_engine.Board, Player.None), _engine.Board);

    /// <summary>The standard format for this game (PGN, SGF), if it has one.</summary>
    public string? StandardFormatName => GameExport.StandardFormat(_engine.GameType)?.Extension.ToUpperInvariant();

    /// <summary>This game, ready to share or save.</summary>
    public SharedGame CurrentGameForSharing()
    {
        var config = _engine.CurrentConfiguration;
        return new SharedGame
        {
            Game = _engine.GameType,
            Size = config.Size,
            WinLength = config.WinLength,
            Depth = config.Depth,
            Players = config.Players,
            Variant = config.Variant,
            Komi = config.Komi,
            Moves = [.. _engine.MoveHistory],
            Names = [.. PlayerTurns.InPlay(config.Players).Select(NameOf)],
            Date = SharedView?.Date ?? DateTime.Now.ToString("yyyy-MM-dd"),
        };
    }

    /// <summary>The address that opens this game for anyone.</summary>
    public string GameLink(string baseUri) => $"{baseUri.TrimEnd('/')}/?game={CurrentGameForSharing().ToLinkCode()}";

    /// <summary>Shares a link to this game: the phone's share sheet, else the clipboard, else a box to copy from.</summary>
    public async Task ShareGameAsync(string baseUri)
    {
        if (!CanShareGame) return;
        var link = GameLink(baseUri);
        var title = $"{GameCatalog.DisplayName(_engine.GameType)}: {string.Join(" v ", CurrentGameForSharing().Names.Take(2))}";
        var how = await _js.TryInvokeAsync<string>("bgShare.invite", link, title);
        ShareLinkToCopy = how.Value is "shared" or "copied" ? null : link;
        await FlashShareNoticeAsync(how.Value == "copied" ? "Link copied" : null);
    }

    /// <summary>Downloads the game as a file this app can open again (and PGN or SGF for Chess and Go).</summary>
    public async Task SaveGameFileAsync(bool standardFormat = false)
    {
        if (!CanShareGame) return;
        var game = CurrentGameForSharing();
        var stem = $"{GameCatalog.DisplayName(game.Game).Replace(' ', '-').ToLowerInvariant()}-{game.Date}";
        (string name, string text, string mime) file = standardFormat && GameExport.StandardFormat(game.Game) is { } format
            ? ($"{stem}.{format.Extension}",
               format.Extension == "pgn" ? GameExport.ToPgn(game, _engine.MoveNotations, _engine.Result, "Board Games")
                                         : GameExport.ToSgf(game, _engine.MoveMovers, _engine.Result),
               format.Mime)
            : ($"{stem}.game.json", game.ToFile(), "application/json");
        var saved = await _js.TryInvokeVoidAsync("bgShare.download", file.name, file.text, file.mime);
        await FlashShareNoticeAsync(saved ? $"Saved {file.name}" : null);
    }

    private async Task FlashShareNoticeAsync(string? notice)
    {
        ShareNotice = notice;
        NotifyStateChanged();
        if (notice is null || !await DelayAsync(2500)) return;
        if (ShareNotice == notice) ShareNotice = null;
        NotifyStateChanged();
    }

    /// <summary>Opens a game from a share link's code (<c>/?game=…</c>).</summary>
    public Task OpenGameLinkAsync(string? code) => OpenSharedTextAsync(code, "That link doesn't hold a game this app can open: it may have been cut short.");

    /// <summary>Opens a saved game file's text: the app's own, or a chess game (PGN) or Go game (SGF) from another program.</summary>
    public async Task OpenGameFileAsync(string? text)
    {
        var imported = GameImport.TryRead(text, out var importProblem);
        if (imported is not null) await OpenSharedGameAsync(imported);
        else if (importProblem is not null) ShowShareError(importProblem);
        else await OpenSharedTextAsync(text, null);
    }

    private async Task OpenSharedTextAsync(string? text, string? brokenLink)
    {
        var game = SharedGame.TryRead(text, out var problem);
        if (game is null && brokenLink is null && problem == "That isn't a saved game.") problem = "That isn't a saved game, a chess game (PGN) or a Go game (SGF).";
        if (brokenLink is not null) await _js.TryInvokeVoidAsync("bgShare.clearParam", "game"); // opened or not, a refresh shouldn't repeat it
        if (game is null)
        {
            ShowShareError(brokenLink ?? problem);
            return;
        }
        await OpenSharedGameAsync(game);
    }

    private void ShowShareError(string? message)
    {
        ShareError = message;
        ShowLobby = false;
        NotifyStateChanged();
    }

    /// <summary>
    /// Shows a shared game, view only, at its last position; the replay controls step through it. Your
    /// own saved game isn't touched: <see cref="CloseSharedGameAsync"/> brings it back.
    /// </summary>
    public async Task OpenSharedGameAsync(SharedGame game)
    {
        var entry = GameCatalog.Get(game.Game);
        if (IsOnline) LeaveRoom();
        _cvcScheduler.Cancel();
        _cameraOverlay.Reset();
        await StopConfettiAsync(); // a game that just ended here shouldn't celebrate over the one being opened
        ExitReplay();
        EndTutorial();
        EndPuzzle();
        CancelReview();
        ResetSession();
        var previous = SharedView;
        if (previous is null) _beforeShared = (Mode, SelectedGame, BoardSize, Variant, Is3D, PlayerCount);
        SharedView = game; // before anything changes, so nothing is saved over your game
        ShareError = null;
        try
        {
            Mode = GameMode.PvP;
            SelectedGame = game.Game;
            BoardSize = game.Size;
            Variant = entry.Variants is { } variants && game.Variant >= 0 && game.Variant < variants.Count ? game.Variant : 0;
            Is3D = game.Depth > 1;
            PlayerCount = entry.PlayerCountsFor(Variant).Contains(game.Players) ? game.Players : entry.DefaultPlayers;
            _resultPersisted = true; // someone else's game: it never counts towards your record
            await _engine.RestoreGame(game.Game, GameMode.PvP, Difficulty, game.Configuration with { Players = PlayerCount, Variant = Variant }, game.Moves);
            _resultPersisted = true;
            var sides = PlayerTurns.InPlay(PlayerCount);
            for (int i = 0; i < sides.Count && i < game.Names.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(game.Names[i])) continue;
                if (sides[i] == Player.X) PlayerXName = game.Names[i];
                else if (sides[i] == Player.O) PlayerOName = game.Names[i];
                else _extraNames[sides[i]] = game.Names[i];
            }
            if (_engine.MoveHistory.Count < game.Moves.Count)
                ShareError = $"Only the first {_engine.MoveHistory.Count} of {game.Moves.Count} moves could be replayed.";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Couldn't open a shared {Game} game.", game.Game);
            SharedView = previous;
            await CloseSharedGameAsync();
            ShowShareError("That game couldn't be replayed: it may come from a different version of the app.");
            return;
        }
        ShowLobby = false;
        NotifyStateChanged();
    }

    /// <summary>Leaves the shared game and brings back your own saved game (or the start screen).</summary>
    public async Task CloseSharedGameAsync()
    {
        if (SharedView is null) return;
        ExitReplay();
        CancelReview();
        SharedView = null;
        ShareError = null;
        ShareLinkToCopy = null;
        _extraNames.Clear();
        // Back to your own settings, then your saved game (if there is one) on top.
        (Mode, SelectedGame, BoardSize, Variant, Is3D, PlayerCount) = _beforeShared;
        await LoadGameStateAsync();
        AssignAiNamesIfNeeded();
        if (_engine.MoveHistory.Count == 0) await _engine.StartGame(SelectedGame, Mode, Difficulty, BoardConfig);
        ShowLobby = _engine.MoveHistory.Count == 0;
        NotifyStateChanged();
    }

    private (GameMode, GameType, int, int, bool, int) _beforeShared = (GameMode.PvP, GameType.TicTacToe, 3, 0, false, 2);

    /// <summary>Clears the shared view when a new game of your own starts.</summary>
    private void EndSharedView()
    {
        if (SharedView is null && ShareError is null) return;
        SharedView = null;
        ShareError = null;
        ShareLinkToCopy = null;
    }
}
