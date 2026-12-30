using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Infrastructure;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    private static string TableKey(Guid id) => $"bg_table_v1_{id:N}";
    private List<GameState> _shelf = [];
    private Guid _saveId = Guid.NewGuid();
    private bool _restoring, _startingSession;
    public GameNight? LocalSeries { get; private set; }
    public bool HandOff { get; private set; }
    public string? SaveNotice { get; private set; }
    public record Table(Guid Id, string Title, string Detail, DateTimeOffset Saved);

    public IEnumerable<Table> Tables => _shelf.OrderByDescending(s => s.Saved).Select(s =>
    {
        var game = GameCatalog.Get(s.GameType);
        var label = s.LocalSeries is { } run ? $"Round {run.Round + 1}/{run.Games.Length} · " : "";
        var variant = game.Variants?.ElementAtOrDefault(s.Variant)?.Name;
        var players = game.Solo ? "Solo" : s.Mode == GameMode.PvC ? $"Computer · {(GameCatalog.Cooperative(s.GameType) ? null : s.Personality) ?? s.Difficulty.ToString()}" :
            string.Join(" / ", s.Names ?? []) is { Length: > 0 } names ? names : "Pass and play";
        return new Table(s.Id, label + game.Name, string.Join(" · ", new[] { variant, players, $"{s.History.Count} moves" }.Where(x => x != null)), s.Saved);
    });

    // Read one game at a time. Sending all histories together can exceed the circuit message limit.
    private async Task LoadShelfAsync()
    {
        var keys = await _js.TryInvokeAsync<string[]>("tttStorage.tableKeys");
        if (keys.Value == null) return;
        var tables = new List<GameState>();
        foreach (var key in keys.Value)
        {
            if (!key.StartsWith("bg_table_v1_", StringComparison.Ordinal)) continue;
            var state = await _storage.GetJsonAsync<GameState>(key);
            if (state is { History: not null } && TableKey(state.Id) == key && Enum.IsDefined(state.GameType))
                tables.Add(state);
        }
        _shelf = tables;
    }

    private async Task UpdateShelfAsync(GameState state)
    {
        if (state.Clock != null || state.Mode is not (GameMode.PvP or GameMode.PvC) || GauntletPlaying) return;
        bool changed = _shelf.RemoveAll(s => s.Id == state.Id) > 0;
        if (state.LocalSeries is { } run ? !run.Last || _engine.Result == GameResult.InProgress :
            state.History.Count > 0 && _engine.Result == GameResult.InProgress)
        {
            _shelf.Add(state);
            SaveNotice = await _storage.WriteJsonAsync(TableKey(state.Id), state) ? null :
                "Couldn’t save this table. Check browser storage before leaving.";
        }
        else if (changed) await _storage.RemoveAsync(TableKey(state.Id));
    }

    public async Task DiscardTableAsync(Guid id)
    {
        if (_shelf.RemoveAll(s => s.Id == id) == 0) return;
        await _storage.RemoveAsync(TableKey(id));
        if (_saveId == id)
        {
            await StartNewGameAsync();
        }

        NotifyStateChanged();
    }

    public async Task ResumeTableAsync(Guid id)
    {
        if (IsOnline || _restoring || !_shelf.Any(s => s.Id == id)) return;
        if (await _storage.GetJsonAsync<GameState>(TableKey(id)) is not { } state)
        {
            SaveNotice = "This table is no longer available.";
            await LoadShelfAsync();
            NotifyStateChanged();
            return;
        }
        _cvcScheduler.Cancel();
        ExitReplay();
        EndTutorial();
        EndPuzzle();
        EndSharedView();
        CancelReview();
        await DropGauntletAsync();
        // The night's own game carries on with the night. Any other table ends it, as starting another game does.
        if (!_nightPlaying || id != _saveId) await DropNightAsync();
        ClearSelection();
        ClearHint();
        FriendChallenge = null;
        _originalMove = null;
        _returnToTv = false;
        if (!await LoadGameStateAsync(state))
        {
            SaveNotice = "This table couldn’t be restored. Your other tables are still available.";
            NotifyStateChanged();
            return;
        }
        ShowLobby = false;
        await _storage.WriteJsonAsync(GameStateKey, state);
        NotifyStateChanged();
    }

    private void RestoreNames(string[]? names)
    {
        if (names == null || names.Length != PlayerCount) return;
        PlayerXName = names[0];
        PlayerOName = names[1];
        for (int i = 2; i < names.Length; i++) _extraNames[(Player)(i + 1)] = names[i];
    }

    private void UpdateHandoff()
    {
        HandOff = Mode == GameMode.PvP && SharedView == null && _engine.Result == GameResult.InProgress
            && PieceVisibility.HasPrivateInformation(SelectedGame, _engine.Rules, _engine.Board)
            && !SelectedGame.WaitingForDeal(_engine.Board)
            && (_restoring || _engine.MoveMovers.Count > 0 && _engine.MoveMovers[^1] != _engine.CurrentPlayer);
        if (HandOff)
        {
            HintIndex = null;
            HintExplanation = null;
            HoveredValidDestinations = null;
            SelectedSourceIndex = null;
            ValidDestinations = null;
        }
    }

    public void RevealTurn()
    {
        HandOff = false;
        Announcement = $"{NameOf(_engine.CurrentPlayer)} to move.";
        NotifyStateChanged();
    }

    public string ResultTitle => _engine.Result switch
    {
        GameResult.SharedWin => "Everyone wins!",
        GameResult.SharedLoss => "Everyone loses.",
        GameResult.Draw => "It's a draw",
        GameResult.XWins when GameCatalog.IsSolo(_engine.GameType) => _engine.GameType switch
        {
            GameType.Nonogram => "Puzzle solved!",
            GameType.Minesweeper => "Minefield cleared!",
            GameType.EchoCave => "The cave is solved!",
            GameType.PegSolitaire => "One peg left!",
            _ => "Deal solved!"
        },
        GameResult.OWins when GameCatalog.IsSolo(_engine.GameType) => _engine.GameType switch
        {
            GameType.Minesweeper => "Mine hit",
            GameType.EchoCave => "Not quite",
            GameType.Golf => $"{GolfRules.Left(_engine.Board)} cards left",
            GameType.PegSolitaire => $"{PegSolitaireRules.Pegs(_engine.Board)} pegs left",
            _ => "No moves left"
        },
        _ when _engine.EncajeLoser() is var loser && loser != Player.None => $"{NameOf(loser)} loses",
        var r when r.IsWin() && PlayOptions.Team(_engine.GameType, _engine.Board.Players) =>
            PhaseHint ?? $"{NameOf(r.Winner())} and {NameOf((Player)((int)r.Winner() + 2))} win",
        var r when r.IsWin() => _engine.WinnerNames(NameOf) is var who && who == NameOf(r.Winner()) ? $"{who} wins" : $"{who} win",
        _ => ""
    };

    public async Task PickTableAsync(GameType type, int seats, int variant, bool teach = false, bool againstComputer = false)
    {
        if (IsOnline) return;
        var game = GameCatalog.Get(type);
        if (!PlayOptions.Fits(game, seats) || variant < 0 || variant >= (game.Variants?.Count ?? 1)) return;
        _cvcScheduler.Cancel();
        await NoteRecentAsync(type);
        EndTutorial();
        EndPuzzle();
        EndSharedView();
        ShowLobby = false;
        SelectedGame = type;
        if (type == GameType.Mus)
        {
            if (seats is 3 or 5 && variant < 12) variant = 12;
            if (!game.PlayerCountsFor(variant).Contains(seats)) seats = game.PlayerCountsFor(variant)[0];
        }
        if (type == GameType.OrchardEcho && seats is 2 or 4 && !game.PlayerCountsFor(variant).Contains(seats))
            variant = seats == 2 ? 1 : 0;
        Variant = variant;
        BoardSize = game.BoardSizeFor(variant);
        PlayerCount = type == GameType.OrchardEcho ? game.PlayerCountsFor(variant)[0] : seats < 2 ? game.DefaultPlayers : seats;
        Mode = game.Solo || againstComputer || (seats == 0 && Mode != GameMode.PvP)
            ? GameMode.PvC : GameMode.PvP;
        Is3D = false;
        HumanSide = Player.X;
        AssignAiNamesIfNeeded();
        if (teach) await StartTutorialAsync();
        else await StartNewGameAsync();
    }

    public async Task StartLocalSeriesAsync(string[] names, GameType[] games)
    {
        if (IsOnline || names.Length is < 2 or > 6 || games.Length != 3 ||
            games.Any(g => !PlayOptions.NightGame(GameCatalog.Get(g), names.Length))) return;
        var people = names.Select((name, i) => string.IsNullOrWhiteSpace(name) ? $"Player {i + 1}" : name.Trim()).ToArray();
        await StartRoundAsync(new(people, games.ToArray(), 0, new decimal[people.Length]), false);
    }

    public bool CanSwap => _engine.GameType == SelectedGame && Night == null && LocalSeries == null && !Practice && SharedView == null && !IsOnline && !IsSolo && PlayerCount == 2
        && Mode is GameMode.PvP or GameMode.PvC && _engine.Result != GameResult.InProgress && SelectedGame != GameType.CodeBreaker && !GameCatalog.Cooperative(SelectedGame, Variant);

    public Task SwapSidesAsync()
    {
        if (!CanSwap) return Task.CompletedTask;
        var first = new GameNight([PlayerXName, PlayerOName], [SelectedGame, SelectedGame], 0, [0, 0]);
        return StartRoundAsync(first.Next(_engine.Result), true);
    }

    public Task NextRoundAsync() => LocalSeries is { Last: false } run && _engine.Result != GameResult.InProgress
        ? StartRoundAsync(run.Next(_engine.Result, _engine.EncajeLoser()), false) : Task.CompletedTask;

    private async Task StartRoundAsync(GameNight run, bool swap)
    {
        if (_startingSession) return;
        EndSharedView();
        EndTutorial();
        EndPuzzle();
        ResetSession();
        LocalSeries = run;
        ShowLobby = false;
        if (!swap)
        {
            Mode = GameMode.PvP;
            SelectedGame = run.Games[run.Round];
            PlayerCount = run.Names.Length;
            Variant = SelectedGame == GameType.Mus && PlayerCount is 3 or 5 ? 12 : 0;
            Is3D = false;
            BoardSize = GameCatalog.Get(SelectedGame).BoardSizeFor(Variant);
            Clock = null;
        }
        else if (Mode == GameMode.PvC) HumanSide = HumanSide == Player.X ? Player.O : Player.X;
        RestoreNames(Enumerable.Range(0, PlayerCount).Select(i => run.Names[run.Person(i)]).ToArray());

        _startingSession = true;
        try { await StartNewGameAsync(); }
        finally { _startingSession = false; }
    }

    public record Suggestion(GameType Type, int Variant, string Name, string Reason);

    public Suggestion? SuggestedGame
    {
        get
        {
            if (SelectedGame == GameType.Draughts && Variant == 0)
                return new(GameType.Draughts, 3, "Russian draughts", "Crown mid-jump and keep capturing as a king.");
            if (SelectedGame == GameType.Hex)
                return new(GameType.Y, 0, "Y", "Connect three sides instead of two.");
            var game = GameCatalog.All
                .Where(g => g.Type != SelectedGame && PlayOptions.Fits(g, IsSolo ? 1 : PlayerCount)
                    && GameCategories.For(g.Type) == GameCategories.For(SelectedGame))
                .OrderBy(g => Progress.RecordFor(g.Type).Played > 0).ThenBy(g => RecentGames.Contains(g.Type)).FirstOrDefault();
            return game == null ? null : new(game.Type, 0, game.Name, game.Tagline);
        }
    }

    public Task PlaySuggestionAsync(Suggestion suggestion) =>
        PickTableAsync(suggestion.Type, IsSolo ? 1 : PlayerCount, suggestion.Variant, againstComputer: Mode == GameMode.PvC);
}
