using BoardGames.App.Core.Progress;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── Rewards: boards, pieces and places to unlock ──

    private HashSet<string>? _rewardsSeen;

    /// <summary>Whether the rewards are open.</summary>
    public bool ShowRewards { get; private set; }

    public void ToggleRewards()
    {
        ShowRewards = !ShowRewards;
        NotifyStateChanged();
    }

    /// <summary>Uses an earned look, or with an empty id goes back to each game's own.</summary>
    public async Task ChooseRewardAsync(RewardKind kind, string id)
    {
        if (id.Length > 0 && !RewardCatalog.All.Any(r => r.Id == id && r.Kind == kind && RewardCatalog.IsEarned(Progress, r))) return;
        // A place is only seen with the backgrounds on.
        var next = RewardCatalog.Choose(Graphics, kind, id);
        await SetGraphicsAsync(kind == RewardKind.Place && id.Length > 0 ? next with { Backgrounds = true } : next);
    }

    /// <summary>Rewards earned since the last look, as something to announce.</summary>
    private IEnumerable<Achievement> NewRewards()
    {
        var earned = RewardCatalog.Earned(Progress);
        var seen = _rewardsSeen;
        _rewardsSeen = [.. earned.Select(r => r.Id)];
        if (seen is null) return [];
        return earned.Where(r => !seen.Contains(r.Id)).Select(r => new Achievement($"reward-{r.Id}", "🎁", r.Name,
            r.Kind switch { RewardKind.Board => "A new wood for your boards.", RewardKind.Pieces => "A new look for your pieces.", _ => "A new place to play." }, _ => true)
            { Heading = "New reward" });
    }
}
