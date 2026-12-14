using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Tutorials;
using BoardGames.App.Core.Puzzles;
using BoardGames.App.Core.Progress;
using System.Text.Json;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── Saving and loading (game, player prefs, results) ────────────

    private bool _resultPersisted;

    private record GameState(GameType GameType, GameMode Mode, Difficulty Difficulty, int Size, int WinLength, int Depth, List<int> History, bool IsPerspective = false, int RotX = 45, int RotZ = -35, int Spacing = -140, Player HumanSide = Player.X, int Players = 2, int Variant = 0);

    public async Task SavePlayerPrefsAsync()
    {
        try
        {
            var prefs = new Dictionary<string, string>
            {
                ["_playerXName"] = PvpName(Player.X), ["_playerOName"] = PvpName(Player.O),
                ["_playerXColor"] = PlayerXColor, ["_playerOColor"] = PlayerOColor,
            };
            foreach (var (side, name) in _customNames.Where(n => n.Key >= Player.P3)) prefs[$"_player{(int)side}Name"] = name;
            foreach (var (side, colour) in _extraColours) prefs[$"_player{(int)side}Color"] = colour;
            await _js.InvokeVoidAsync("localStorage.setItem", "ttt_player_prefs", JsonSerializer.Serialize(prefs));
        }
        catch { }
    }

    private async Task SaveGameStateAsync()
    {
        if (IsOnline) return; // online games live in the room, not in this browser
        try
        {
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
                _engine.CurrentConfiguration.Variant);

            var json = JsonSerializer.Serialize(state);
            await _js.InvokeVoidAsync("localStorage.setItem", "ttt_game_state", json);
        }
        catch { }
    }

    private async Task LoadGameStateAsync()
    {
        try
        {
            var json = await _js.InvokeAsync<string>("localStorage.getItem", "ttt_game_state");
            if (string.IsNullOrWhiteSpace(json)) return;

            var state = JsonSerializer.Deserialize<GameState>(json);
            if (state == null || state.History == null) return;
            // A save from before the game's board gained layers (e.g. Battleship's two oceans) can't be replayed.
            var game = GameCatalog.Get(state.GameType);
            if (game.Depth > 1 && state.Depth != game.Depth) return;

            SelectedGame = state.GameType;
            Mode = state.Mode;
            Difficulty = state.Difficulty;
            BoardSize = state.Size;
            Variant = game.Variants is { } variants && state.Variant >= 0 && state.Variant < variants.Count ? state.Variant : 0;
            Is3D = state.Depth > 1;
            IsPerspective = state.IsPerspective;
            PerspectiveRotationX = state.RotX;
            PerspectiveRotationZ = state.RotZ;
            PerspectiveSpacing = state.Spacing;
            PlayerCount = game.SupportedPlayerCounts.Contains(state.Players) ? state.Players : 2;
            HumanSide = PlayerTurns.InPlay(PlayerCount).Contains(state.HumanSide) ? state.HumanSide : Player.X;
            _engine.HumanSide = HumanSide;
            AssignAiNamesIfNeeded();

            var config = new BoardConfiguration(state.Size, state.WinLength, state.Depth) { Players = PlayerCount, Variant = Variant };
            await _engine.RestoreGame(SelectedGame, Mode, Difficulty, config, state.History);
        }
        catch { }
    }

    public async Task LoadPlayerPrefsAsync()
    {
        try
        {
            var prefsJson = await _js.InvokeAsync<string>("localStorage.getItem", "ttt_player_prefs");
            if (!string.IsNullOrWhiteSpace(prefsJson))
            {
                var prefs = JsonSerializer.Deserialize<Dictionary<string, string>>(prefsJson);
                if (prefs != null)
                {
                    if (prefs.TryGetValue("_playerXName", out var xName)) PlayerXName = _customNames[Player.X] = xName;
                    if (prefs.TryGetValue("_playerOName", out var oName)) PlayerOName = _customNames[Player.O] = oName;
                    if (prefs.TryGetValue("_playerXColor", out var xColor)) PlayerXColor = xColor;
                    if (prefs.TryGetValue("_playerOColor", out var oColor)) PlayerOColor = oColor;
                    for (var side = Player.P3; side <= Player.P6; side++)
                    {
                        if (prefs.TryGetValue($"_player{(int)side}Name", out var name)) _customNames[side] = name;
                        if (prefs.TryGetValue($"_player{(int)side}Color", out var colour)) _extraColours[side] = colour;
                    }
                }
            }
        }
        catch { }
        NotifyStateChanged();
    }

    private async Task PersistResultAsync()
    {
        if (_resultPersisted) return;
        _resultPersisted = true;
        if (Tutorial is not null || Puzzle is not null) return; // practice games don't count
        if (Mode == GameMode.Online && Seat == Player.None) return; // spectators only watch
        // PvC stats are from the human's point of view; PvP/CvC keep X as the reference side.
        var reference = Mode == GameMode.PvC ? HumanSide : Mode == GameMode.Online ? Seat : Player.X;
        var referenceWins = reference.WinFor();
        switch (_engine.Result)
        {
            case GameResult.Draw: await _statsService.IncrementDrawAsync(Mode); break;
            case var r when r == referenceWins: await _statsService.IncrementWinAsync(Mode); break;
            case var r when r.IsWin(): await _statsService.IncrementLossAsync(Mode); break;
        }

        // Per-game records only count games that are yours to win: against the computer or online.
        if (_progress is not null && Mode is GameMode.PvC or GameMode.Online)
        {
            var outcome = _engine.Result == GameResult.Draw ? Outcome.Draw : _engine.Result == referenceWins ? Outcome.Win : Outcome.Loss;
            await AnnounceAsync(await _progress.RecordGameAsync(SelectedGame, outcome, _engine.MoveHistory.Count, Difficulty, Mode));
        }
    }
}
