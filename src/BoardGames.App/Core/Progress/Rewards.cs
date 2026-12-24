using BoardGames.App.Core.Models;
using BoardGames.App.Core.Personalities;
using BoardGames.App.Core.Tour;

namespace BoardGames.App.Core.Progress;

/// <summary>What a reward changes: the wood of the boards, what the pieces are made of, or the place you play in.</summary>
public enum RewardKind { Board, Pieces, Place }

/// <summary>A look you can use once you have earned it. Looks that were there before rewards stay free.</summary>
/// <param name="Id">Stable id: saved when earned, and in the graphics settings when chosen.</param>
/// <param name="HowTo">What earns it, as an instruction.</param>
/// <param name="Progress">How far along the player is, and how far there is to go.</param>
public sealed record Reward(string Id, RewardKind Kind, string Icon, string Name, string HowTo, Func<PlayerProgress, (int Done, int Of)> Progress);

/// <summary>The rewards, from the world tour, the rivals, the puzzles and the rest.</summary>
public static class RewardCatalog
{
    public static readonly IReadOnlyList<Reward> All =
    [
        new("cherry", RewardKind.Board, "🍒", "Cherry wood", "Clear 3 stops on the world tour.", p => (WorldTour.Cleared(p), 3)),
        new("ebony", RewardKind.Board, "🖤", "Ebony", "Clear 10 stops on the world tour.", p => (WorldTour.Cleared(p), 10)),
        new("frost", RewardKind.Board, "❄️", "Frosted birch", "Solve the daily puzzle 3 days in a row.", p => (p.BestDailyStreak, 3)),
        new("jade", RewardKind.Board, "🟢", "Jade lacquer", "Climb 3 rungs of the rivals' ladder.", p => (RivalLadder.Climbed(p), 3)),
        new("glass", RewardKind.Pieces, "🔮", "Glass", "Solve 5 puzzles.", p => (p.PuzzlesSolved.Count, 5)),
        new("metal", RewardKind.Pieces, "⚙️", "Polished metal", "Beat the computer on Hard.", p => (p.Records.Values.Sum(r => r.HardWins), 1)),
        new("marble", RewardKind.Pieces, "🏛️", "Marble", "Clear 20 stops on the world tour.", p => (WorldTour.Cleared(p), 20)),
        new("garden", RewardKind.Place, "🪨", "Zen garden", "Play 5 different games.", p => (p.GamesTried, 5)),
        new("longhall", RewardKind.Place, "🔥", "Viking longhall", "Finish a gauntlet.", p => (p.GauntletsFinished, 1)),
        new("neon", RewardKind.Place, "🌆", "Neon city", "Finish 3 daily challenges.", p => (p.Challenges.Count, 3)),
        new("mountain", RewardKind.Place, "🏔️", "Himalayan terrace", "Clear 6 stops on the world tour.", p => (WorldTour.Cleared(p), 6)),
    ];

    public static bool IsEarned(PlayerProgress progress, Reward reward) =>
        progress.Rewards.Contains(reward.Id) || reward.Progress(progress) is var (done, of) && done >= of;

    public static IReadOnlyList<Reward> Earned(PlayerProgress progress) => [.. All.Where(r => IsEarned(progress, r))];

    /// <summary>The look chosen for <paramref name="kind"/> in the graphics settings ("" for the game's own).</summary>
    public static string Chosen(GraphicsSettings graphics, RewardKind kind) => kind switch
    {
        RewardKind.Board => graphics.BoardLook,
        RewardKind.Pieces => graphics.PieceLook,
        _ => graphics.Place,
    };

    /// <summary>The settings with another look chosen.</summary>
    public static GraphicsSettings Choose(GraphicsSettings graphics, RewardKind kind, string id) => kind switch
    {
        RewardKind.Board => graphics with { BoardLook = id },
        RewardKind.Pieces => graphics with { PieceLook = id },
        _ => graphics with { Place = id },
    };
}
