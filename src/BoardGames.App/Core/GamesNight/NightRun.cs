using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.GamesNight;

/// <summary>
/// A games night: friends play a series of short games against each other for one running score. Players
/// are numbered from 0 and keep their number all night, while they move one seat round the table each game.
/// </summary>
/// <param name="Games">The games, in order.</param>
/// <param name="Players">The players' names.</param>
/// <param name="Winners">Who won each finished game: a player's number, or <see cref="Drawn"/>.</param>
public sealed record NightRun(IReadOnlyList<GameType> Games, IReadOnlyList<string> Players, IReadOnlyList<int> Winners)
{
    public const int Drawn = -1, WinPoints = 3, DrawPoints = 1;

    public bool IsOver => Winners.Count >= Games.Count;

    /// <summary>The game to play now; null once it's over.</summary>
    public GameType? Current => IsOver ? null : Games[Winners.Count];

    /// <summary>A player's points: 3 a win, 1 for everyone in a draw.</summary>
    public int Points(int player) => Winners.Sum(w => w == player ? WinPoints : w == Drawn ? DrawPoints : 0);

    /// <summary>The players in front (more than one when they are level).</summary>
    public IReadOnlyList<int> Leaders
    {
        get
        {
            int best = Enumerable.Range(0, Players.Count).Max(Points);
            return [.. Enumerable.Range(0, Players.Count).Where(p => Points(p) == best)];
        }
    }

    /// <summary>All games played, and nobody alone in front.</summary>
    public bool IsTied => IsOver && Leaders.Count > 1;

    /// <summary>The night with the current game's winner added.</summary>
    public NightRun With(int winner) => IsOver ? this : this with { Winners = [.. Winners, winner] };

    /// <summary>One more game, to settle a tie.</summary>
    public NightRun WithDecider(Random random) =>
        IsTied ? this with { Games = [.. Games, NightCatalog.Pick(Players.Count, 1, random, Games)[0]] } : this;

    /// <summary>The seat a player takes in game <paramref name="game"/>: one further round the table each time.</summary>
    public Player SeatOf(int player, int game) => (Player)((player + game) % Players.Count + 1);

    /// <summary>Who sits in <paramref name="seat"/> in game <paramref name="game"/>.</summary>
    public int PlayerAt(Player seat, int game) => (((int)seat - 1 - game) % Players.Count + Players.Count) % Players.Count;
}

/// <summary>The games a night draws from: short, quick to explain, and fine to play round one screen.</summary>
public static class NightCatalog
{
    public const int MinPlayers = 2, MaxPlayers = 6;

    /// <summary>How many games a night can have.</summary>
    public static readonly IReadOnlyList<int> Lengths = [3, 5, 7];

    private static readonly GameType[] Games =
    [
        // For two.
        GameType.TicTacToe, GameType.ConnectFour, GameType.Gomoku, GameType.Fourfold, GameType.Breakthrough, GameType.Konane,
        GameType.DotsAndBoxes, GameType.Nim, GameType.Outbreak, GameType.HareAndHounds, GameType.Mancala, GameType.Sprouts,
        // For a crowd too.
        GameType.SnakesAndLadders, GameType.Goose, GameType.RainbowTrail, GameType.ShutTheBox, GameType.Concentration, GameType.Timberstack,
        GameType.LastMarble, GameType.PennyDrops, GameType.Clatter, GameType.MindTheTeeth, GameType.GrumpyDonkey, GameType.Rattletrap,
    ];

    /// <summary>The games this many people can play.</summary>
    public static IReadOnlyList<GameType> For(int players) => [.. Games.Where(g => GameCatalog.Get(g).SupportedPlayerCounts.Contains(players))];

    /// <summary>Draws <paramref name="count"/> games, repeating only when there aren't enough different ones.</summary>
    public static IReadOnlyList<GameType> Pick(int players, int count, Random random, IReadOnlyList<GameType>? played = null)
    {
        var pool = For(players);
        if (played is not null && pool.Except(played).ToList() is { Count: > 0 } fresh) pool = fresh;
        var picked = new List<GameType>();
        while (picked.Count < count)
        {
            var round = pool.ToArray();
            random.Shuffle(round);
            if (picked.Count > 0 && round.Length > 1 && round[0] == picked[^1]) (round[0], round[^1]) = (round[^1], round[0]); // not the same one twice running
            picked.AddRange(round.Take(count - picked.Count));
        }
        return picked;
    }

    /// <summary>A night's game is played at its usual settings.</summary>
    public static BoardConfiguration Configuration(GameType type, int players)
    {
        var game = GameCatalog.Get(type);
        return new BoardConfiguration(game.BoardSize, game.WinLength ?? game.BoardSize, game.Depth) { Players = players };
    }
}
