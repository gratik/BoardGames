using BoardGames.App.Core.Personalities;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Progress;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── Saving and loading (delegated to PersistenceCoordinator) ─────

    private bool _resultPersisted
    {
        get => _persistence.ResultPersisted;
        set => _persistence.ResultPersisted = value;
    }

    private record GameState(GameType GameType, GameMode Mode, Difficulty Difficulty, int Size, int WinLength, int Depth, List<int> History, bool IsPerspective = false, int RotX = 45, int RotZ = -35, int Spacing = -140, Player HumanSide = Player.X, int Players = 2, int Variant = 0, string? Clock = null, long ClockXMs = 0, long ClockOMs = 0, bool Counted = false, string? RetryNote = null, string? Personality = null, bool MatchLevel = false,
        Guid Id = default, DateTimeOffset Saved = default, GameNight? LocalSeries = null, string[]? Names = null, bool UsedHint = false, string? PreferredClock = null, double? Komi = null);

    private const string PlayerPrefsKey = PersistenceCoordinator.PlayerPrefsKey;
    private const string GameStateKey = PersistenceCoordinator.GameStateKey;

    public async Task SavePlayerPrefsAsync()
    {
        var prefs = new Dictionary<string, string>
        {
            ["_playerXColor"] = PlayerXColor, ["_playerOColor"] = PlayerOColor,
        };
        // Only names the players typed: the defaults depend on the game (White and Black in Chess).
        if (_customNames.TryGetValue(Player.X, out var xName)) prefs["_playerXName"] = xName;
        if (_customNames.TryGetValue(Player.O, out var oName)) prefs["_playerOName"] = oName;
        foreach (var (side, name) in _customNames.Where(n => n.Key >= Player.P3)) prefs[$"_player{(int)side}Name"] = name;
        foreach (var (side, colour) in _extraColours) prefs[$"_player{(int)side}Color"] = colour;
        await _persistence.SavePlayerPrefsAsync(prefs);
    }

    private async Task SaveGameStateAsync()
    {
        if (IsOnline || _restoring || Practice) return; // online games live in the room, not in this browser
        if (Tutorial is not null || Puzzle is not null) return; // practice positions aren't your game: keep the last real one
        if (SharedView is not null) return; // nor is someone else's shared game
        if (IsWatchingTv) return; // nor TV: your own game waits for when TV is switched off
        var state = new GameState(
            SelectedGame,
            Mode,
            Difficulty,
            _engine.CurrentConfiguration.Size,
            _engine.CurrentConfiguration.WinLength,
            _engine.CurrentConfiguration.Depth,
            _engine.MoveHistory.ToList(),
            IsPerspective,
            PerspectiveRotationX,
            PerspectiveRotationZ,
            PerspectiveSpacing,
            HumanSide,
            _engine.CurrentConfiguration.Players,
            _engine.CurrentConfiguration.Variant,
            _engine.Clock?.Control.Name,
            (long)(_engine.Clock?.Remaining(Player.X).TotalMilliseconds ?? 0),
            (long)(_engine.Clock?.Remaining(Player.O).TotalMilliseconds ?? 0),
            _resultPersisted, // already counted: taken back after the end (an undo, or trying again from a mistake)
            RetryNote,
            Personality?.Id,
            MatchLevel, _saveId, DateTimeOffset.UtcNow, LocalSeries, PlayersInPlay.Select(p => p.Name).ToArray(), UsedHint, Clock?.Name, _engine.Board.Komi);
        await _persistence.SaveGameStateAsync(state);
        await UpdateShelfAsync(state);
    }

    private async Task<bool> LoadGameStateAsync(GameState? selected = null)
    {
        var state = selected ?? await _persistence.LoadGameStateAsync<GameState>();
        if (state?.History is null) return false;
        try
        {
            // A save from before the game's board gained layers (e.g. Battleship's two oceans) can't be replayed.
            var game = GameCatalog.Get(state.GameType);
            if (game.Depth > 1 && state.Depth != game.Depth) return false;

            _restoring = true;
            _saveId = state.Id == Guid.Empty ? Guid.NewGuid() : state.Id;
            LocalSeries = state.LocalSeries;
            UsedHint = state.UsedHint;
            Practice = false;
            SelectedGame = state.GameType;
            Mode = state.Mode;
            RefreshPvpNames();
            Difficulty = state.Difficulty;
            BoardSize = state.Size;
            Variant = game.Variants is { } variants && state.Variant >= 0 && state.Variant < variants.Count ? state.Variant : 0;
            Is3D = state.Depth > 1;
            IsPerspective = state.IsPerspective;
            PerspectiveRotationX = state.RotX;
            PerspectiveRotationZ = state.RotZ;
            PerspectiveSpacing = state.Spacing;
            PlayerCount = game.PlayerCountsFor(Variant).Contains(state.Players) ? state.Players : game.DefaultPlayers;
            HumanSide = PlayerTurns.InPlay(PlayerCount).Contains(state.HumanSide) ? state.HumanSide : Player.X;
            _engine.HumanSide = HumanSide;
            Personality = PersonalityCatalog.Find(state.Personality);
            MatchLevel = state.MatchLevel && Personality is null;
            ApplyPersonality(); // its style, and its name on the player bar

            RestoreNames(state.Names);
            Clock = TimeControl.Parse(state.PreferredClock ?? state.Clock);
            var config = new BoardConfiguration(state.Size, state.WinLength, state.Depth) { Players = PlayerCount, Variant = Variant, Komi = state.Komi, Clock = state.Clock is null ? null : ClockFor(Mode, PlayerCount) };
            // A game that was already over was counted when it ended: restoring it mustn't count it again.
            _resultPersisted = true;
            await _engine.RestoreGame(SelectedGame, Mode, Difficulty, config, state.History);
            _resultPersisted = _engine.Result != GameResult.InProgress || state.Counted;
            if (state.Id == Guid.Empty)
            {
                var migrated = state with { Id = _saveId, Saved = DateTimeOffset.UtcNow };
                await _persistence.SaveGameStateAsync(migrated);
                await UpdateShelfAsync(migrated);
            }
            RetryNote = state.Counted ? state.RetryNote : null;
            // The clocks carry on where they were at the last move (time since then isn't saved).
            if (_engine.Clock is { } clock && state.History.Count > 0 && state.ClockXMs > 0 && state.ClockOMs > 0)
            {
                clock.Set(TimeSpan.FromMilliseconds(state.ClockXMs), TimeSpan.FromMilliseconds(state.ClockOMs));
                clock.Resume(_engine.CurrentPlayer);
            }
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A save from an older version whose moves no longer replay: start afresh instead.
            _logger.LogWarning(ex, "Couldn't restore the saved {Game} game.", state.GameType);
            return false;
        }
        finally { _restoring = false; }
    }

    public async Task LoadPlayerPrefsAsync()
    {
        if (await _persistence.LoadPlayerPrefsAsync() is { } prefs)
        {
            if (prefs.TryGetValue("_playerXName", out var xName) && !IsOldDefaultName(xName)) PlayerXName = _customNames[Player.X] = xName;
            if (prefs.TryGetValue("_playerOName", out var oName) && !IsOldDefaultName(oName)) PlayerOName = _customNames[Player.O] = oName;
            if (prefs.TryGetValue("_playerXColor", out var xColor)) PlayerXColor = xColor;
            if (prefs.TryGetValue("_playerOColor", out var oColor)) PlayerOColor = oColor;
            for (var side = Player.P3; side <= Player.P6; side++)
            {
                if (prefs.TryGetValue($"_player{(int)side}Name", out var name)) _customNames[side] = name;
                if (prefs.TryGetValue($"_player{(int)side}Color", out var colour)) _extraColours[side] = colour;
            }
        }
        NotifyStateChanged();
    }

    /// <summary>How a finished game against the computer moved your rating in it, for the result card.</summary>
    public sealed record RatingChange(GameType Game, int Moves, int Rating, int Change);

    /// <summary>The rating change from the last game counted, if it rated one.</summary>
    public RatingChange? LastRating => _persistence.LastRating;

    /// <summary>The rating change to show for the game on the board, if it was just rated.</summary>
    public RatingChange? RatingForResult => LastRating is { } r && r.Game == SelectedGame && r.Moves == _engine.MoveHistory.Count
        && _engine.Result != GameResult.InProgress && Mode == GameMode.PvC ? r : null;

    private Task PersistResultAsync() =>
        _persistence.PersistResultAsync(
            _engine,
            SelectedGame,
            Mode,
            Difficulty,
            HumanSide,
            Seat,
            IsSolo,
            Practice || Tutorial is not null || Puzzle is not null,
            Progress,
            PlayingRival?.Id,
            async () =>
            {
                await RefreshProgressAsync();
                return Progress;
            },
            AnnounceAsync);
}
