using BoardGames.App.Core.GamesNight;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Infrastructure;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── Games night: friends, a series of short games, one running score ──

    private const string NightKey = "bg_night_v1";

    /// <summary>What is saved of a night on one screen, so a reload doesn't lose it.</summary>
    private sealed record StoredNight(List<GameType> Games, List<string> Players, List<int> Winners, bool Playing);

    private Random _nightRandom = new();
    private NightRun? _night;    // on this screen; an online night lives in the room
    private bool _nightPlaying;  // its current game is on the board and has no result yet
    private bool _nightStarting; // starting one of its games: that mustn't end the night

    /// <summary>For tests: a seeded draw, so the games are known.</summary>
    internal void SeedNight(int seed) => _nightRandom = new Random(seed);

    /// <summary>The games night under way (or just finished, until closed), on this screen or in the room.</summary>
    public NightRun? Night => IsOnline ? Room?.Night : _night;

    public bool NightPlaying => IsOnline ? Room?.NightPlaying == true : _nightPlaying;

    /// <summary>A game has finished and the next is waiting for the players.</summary>
    public bool NightWaiting => Night is { IsOver: false } && !NightPlaying;

    /// <summary>This browser's player on an online night; null on one screen, or when only watching.</summary>
    public int? NightMe => IsOnline && Room is { } room && Seat != Player.None ? room.NightPlayerAt(Seat) : null;

    /// <summary>Whether the dialog that sets a night up is open.</summary>
    public bool ShowNight { get; private set; }

    /// <summary>The start screen's tile: carries on with the night under way, or sets up a new one.</summary>
    public async Task NightFromLobbyAsync()
    {
        if (IsOnline) return;
        if (_night is { IsOver: false } night)
        {
            if (_nightPlaying) await PlayFromLobbyAsync(night.Current!.Value);
            else await NextNightGameAsync();
            return;
        }
        ShowNight = true;
        NotifyStateChanged();
    }

    public void CloseNight()
    {
        ShowNight = false;
        NotifyStateChanged();
    }

    /// <summary>Names to offer in the dialog: the ones players have chosen before, else "Player 1"…</summary>
    public string NightNameFor(int player) => _customNames.GetValueOrDefault((Player)(player + 1), $"Player {player + 1}");

    /// <summary>Starts a night on this screen.</summary>
    public async Task StartNightAsync(IReadOnlyList<string> names, int games)
    {
        if (IsOnline || names.Count is < NightCatalog.MinPlayers or > NightCatalog.MaxPlayers) return;
        ShowNight = false;
        if (IsWatchingTv) await StopTvAsync();
        _night = new NightRun(NightCatalog.Pick(names.Count, games, _nightRandom),
            [.. names.Select((n, i) => string.IsNullOrWhiteSpace(n) ? $"Player {i + 1}" : n.Trim())], []);
        await PlayNightGameAsync();
    }

    /// <summary>Opens an online room for a night: it starts when the friends invited have arrived.</summary>
    public async Task StartNightOnlineAsync(int players, int games)
    {
        if (_rooms is null || IsOnline || players is < NightCatalog.MinPlayers or > NightCatalog.MaxPlayers) return;
        ShowNight = false;
        if (IsWatchingTv) await StopTvAsync();
        var picked = NightCatalog.Pick(players, games, _nightRandom);
        SelectGame(picked[0]);
        PlayerCount = players;
        await HandleModeChangedAsync(GameMode.Online);
        await CreateRoomAsync();
        Room?.BeginNight(picked);
        await _js.TryInvokeVoidAsync("scrollTo", 0, 0);
    }

    /// <summary>On to the next game. Online, it starts once everyone has said they are ready.</summary>
    public async Task NextNightGameAsync()
    {
        if (!NightWaiting) return;
        if (!IsOnline) await PlayNightGameAsync();
        else if (Room is { } room && Seat != Player.None) await room.RequestRematchAsync(Seat, SelectedGame, BoardConfig);
    }

    /// <summary>One more game to settle a tie.</summary>
    public async Task NightDeciderAsync()
    {
        if (IsOnline)
        {
            Room?.AddNightDecider(Seat);
            await NextNightGameAsync();
            return;
        }
        if (_night is not { IsTied: true } night) return;
        _night = night.WithDecider(_nightRandom);
        await PlayNightGameAsync();
    }

    /// <summary>Ends the night (or closes a finished one). The game on the board carries on as an ordinary game.</summary>
    public async Task EndNightAsync()
    {
        if (IsOnline) Room?.EndNight(Seat);
        else await DropNightAsync();
        NotifyStateChanged();
    }

    private async Task DropNightAsync()
    {
        if (_night is null) return;
        _night = null;
        _nightPlaying = false;
        RefreshPvpNames(); // their own names back
        await _storage.RemoveAsync(NightKey);
    }

    private async Task PlayNightGameAsync()
    {
        if (_night?.Current is not { } type) return;
        _nightStarting = true;
        try
        {
            SelectGame(type);
            PlayerCount = _night.Players.Count;
            await HandleModeChangedAsync(GameMode.PvP);
        }
        finally { _nightStarting = false; }
        _nightPlaying = true;
        SeatNightPlayers();
        ShowLobby = false;
        await SaveNightAsync();
        NotifyStateChanged();
        await _js.TryInvokeVoidAsync("scrollTo", 0, 0);
    }

    /// <summary>Puts the players' names on the seats they have in the game on the board.</summary>
    private void SeatNightPlayers()
    {
        if (_night is not { } night) return;
        int game = night.Winners.Count - (_nightPlaying ? 0 : 1);
        foreach (var seat in PlayerTurns.InPlay(night.Players.Count))
        {
            string name = night.Players[night.PlayerAt(seat, Math.Max(0, game))];
            if (seat == Player.X) PlayerXName = name;
            else if (seat == Player.O) PlayerOName = name;
            else _extraNames[seat] = name;
        }
    }

    /// <summary>A game of the night ended on this screen: add who won. (Online, the room does.)</summary>
    private async Task RecordNightResultAsync()
    {
        if (!IsOnline && _night is { } night && _nightPlaying && _engine.Result != GameResult.InProgress)
        {
            var winner = _engine.Result.Winner();
            _night = night.With(winner == Player.None ? NightRun.Drawn : night.PlayerAt(winner, night.Winners.Count));
            _nightPlaying = false;
            await SaveNightAsync();
        }
        if (Night is { } now && !NightPlaying)
            Announcement = now.IsOver ? $"Games night over. {NightVerdict(now)}" : $"{NightScore(now)}. Next up: {GameCatalog.Get(now.Current!.Value).Name}.";
    }

    /// <summary>How a finished night came out: "Dana wins the night with 9 points."</summary>
    public static string NightVerdict(NightRun night)
    {
        var leaders = night.Leaders.Select(p => night.Players[p]).ToList();
        int points = night.Points(night.Leaders[0]);
        return leaders.Count == 1 ? $"{leaders[0]} wins the night with {points} {(points == 1 ? "point" : "points")}!"
            : $"{string.Join(", ", leaders.SkipLast(1))} and {leaders[^1]} are level on {points}.";
    }

    private static string NightScore(NightRun night) =>
        string.Join(", ", night.Players.Select((name, p) => $"{name} {night.Points(p)}"));

    private Task SaveNightAsync() => _night is { } n
        ? _storage.WriteJsonAsync(NightKey, new StoredNight([.. n.Games], [.. n.Players], [.. n.Winners], _nightPlaying))
        : Task.CompletedTask;

    /// <summary>After the saved game is restored: picks the night back up, if that game belongs to it.</summary>
    private async Task LoadNightAsync()
    {
        try
        {
            if (await _storage.GetJsonAsync<StoredNight>(NightKey) is not { Games.Count: > 0, Players.Count: >= NightCatalog.MinPlayers } saved) return;
            var night = new NightRun(saved.Games, saved.Players, saved.Winners);
            bool resumes = Mode == GameMode.PvP && PlayerCount == night.Players.Count
                && (!saved.Playing || SelectedGame == night.Current && _engine.Result == GameResult.InProgress);
            if (!resumes)
            {
                await _storage.RemoveAsync(NightKey);
                return;
            }
            _night = night;
            _nightPlaying = saved.Playing;
            SeatNightPlayers();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Couldn't restore the games night.");
        }
    }
}
