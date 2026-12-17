using BoardGames.App.Core.Models;
using BoardGames.App.Core.Progress;

namespace BoardGames.App.Core.Gauntlet;

/// <summary>
/// The games a gauntlet draws from, by the kind of skill they test. All are two-player, reasonably
/// short against the computer, and have real choices (no Snakes and Ladders).
/// </summary>
public static class GauntletCatalog
{
    /// <summary>Games in a gauntlet.</summary>
    public const int Length = 5;

    /// <summary>Points for a win, a draw and a loss.</summary>
    public static int Points(Outcome outcome) => outcome switch { Outcome.Win => 3, Outcome.Draw => 1, _ => 0 };

    /// <summary>The most a gauntlet can score.</summary>
    public const int MaxScore = Length * 3;

    public static IReadOnlyList<(string Kind, IReadOnlyList<GameType> Games)> Pools { get; } =
    [
        ("Make a line or a connection", [GameType.TicTacToe, GameType.ConnectFour, GameType.Gomoku, GameType.Hex]),
        ("Capture", [GameType.Breakthrough, GameType.Konane, GameType.Alquerque, GameType.HasamiShogi, GameType.Surakarta, GameType.NineMensMorris]),
        ("Race with dice", [GameType.Ur, GameType.Senet, GameType.Puluc]),
        ("Sow, flip or block", [GameType.Mancala, GameType.ToguzKorgool, GameType.Othello, GameType.DotsAndBoxes, GameType.MuTorere]),
    ];

    /// <summary>
    /// Five different games: one of each kind, then one more of any kind, in a shuffled order.
    /// </summary>
    public static IReadOnlyList<GameType> Pick(Random random)
    {
        var picked = Pools.Select(p => p.Games[random.Next(p.Games.Count)]).ToList();
        var rest = Pools.SelectMany(p => p.Games).Except(picked).ToArray();
        while (picked.Count < Length) picked.Add(rest[random.Next(rest.Length)]);
        var order = picked.ToArray();
        random.Shuffle(order);
        return order;
    }
}

/// <summary>
/// One gauntlet in progress: its games, in order, and how each finished game went. The game being
/// played (or about to be) is <see cref="Current"/>.
/// </summary>
public sealed record GauntletRun(IReadOnlyList<GameType> Games, IReadOnlyList<Outcome> Results, Difficulty Difficulty)
{
    public static GauntletRun Start(IReadOnlyList<GameType> games, Difficulty difficulty) => new(games, [], difficulty);

    /// <summary>Whether every game has been played.</summary>
    public bool IsOver => Results.Count >= Games.Count;

    /// <summary>The game to play now: the first without a result; null once it's over.</summary>
    public GameType? Current => IsOver ? null : Games[Results.Count];

    /// <summary>Points so far: 3 a win, 1 a draw.</summary>
    public int Score => Results.Sum(GauntletCatalog.Points);

    /// <summary>The run with the current game's result added.</summary>
    public GauntletRun With(Outcome outcome) => IsOver ? this : this with { Results = [.. Results, outcome] };
}
