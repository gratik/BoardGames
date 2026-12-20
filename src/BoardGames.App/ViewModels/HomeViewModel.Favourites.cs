using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.App.ViewModels;

// Favourite games (starred on the start screen) and the games played most recently, kept in the browser.
public partial class HomeViewModel
{
    internal const string FavouritesKey = "bg_favourites";
    internal const string RecentKey = "bg_recent";

    /// <summary>How many recently played games the start screen remembers.</summary>
    public const int RecentLimit = 8;

    private List<GameType> _favourites = [];
    private List<GameType> _recent = [];

    /// <summary>The starred games, in the order they were starred.</summary>
    public IReadOnlyList<GameType> Favourites => _favourites;

    /// <summary>Games opened from the start screen or the game menu, most recent first.</summary>
    public IReadOnlyList<GameType> RecentGames => _recent;

    public bool IsFavourite(GameType game) => _favourites.Contains(game);

    private async Task LoadFavouritesAsync()
    {
        _favourites = Known(await _storage.GetJsonAsync<List<string>>(FavouritesKey)).Distinct().ToList();
        _recent = Known(await _storage.GetJsonAsync<List<string>>(RecentKey)).Distinct().Take(RecentLimit).ToList();
    }

    /// <summary>Names stored as text, so a game renamed or removed later is skipped rather than misread.</summary>
    private static IEnumerable<GameType> Known(List<string>? names) =>
        (names ?? []).Select(n => Enum.TryParse<GameType>(n, out var t) && GameCatalog.All.Any(g => g.Type == t) ? t : (GameType?)null)
            .OfType<GameType>();

    public async Task ToggleFavouriteAsync(GameType game)
    {
        if (!_favourites.Remove(game)) _favourites.Add(game);
        await _storage.WriteJsonAsync(FavouritesKey, _favourites.Select(g => g.ToString()).ToList());
        NotifyStateChanged();
    }

    private async Task NoteRecentAsync(GameType game)
    {
        _recent.Remove(game);
        _recent.Insert(0, game);
        if (_recent.Count > RecentLimit) _recent.RemoveRange(RecentLimit, _recent.Count - RecentLimit);
        await _storage.WriteJsonAsync(RecentKey, _recent.Select(g => g.ToString()).ToList());
    }
}
