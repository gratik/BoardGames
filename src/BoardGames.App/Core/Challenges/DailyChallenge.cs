using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;

namespace BoardGames.App.Core.Challenges;

/// <summary>How a challenge went: how much was cleared, of how much, in how many moves.</summary>
public sealed record ChallengeScore(GameType Game, int Done, int Total, int Moves)
{
    public bool Complete => Done >= Total;
}

/// <summary>A day's challenge: one deal of a game for one, the same for everyone that day.</summary>
public sealed record DailyChallenge(DateOnly Day, GameType Game, int Deal)
{
    private static readonly GameType[] Week =
        [GameType.Spider, GameType.Golf, GameType.Klondike, GameType.Minesweeper, GameType.Pyramid, GameType.FreeCell, GameType.MahjongSolitaire];

    /// <summary>The first day there is a challenge for.</summary>
    public static readonly DateOnly First = new(2025, 1, 1);

    /// <summary>The day's challenge: a different game each day of the week.</summary>
    public static DailyChallenge For(DateOnly day) => new(day, Week[(int)day.DayOfWeek], MinesweeperRules.DailyDeal(day));

    /// <summary>What is counted ("cards cleared").</summary>
    public string Unit => UnitOf(Game);

    public static string UnitOf(GameType game) => game switch
    {
        GameType.Klondike or GameType.FreeCell => "cards home",
        GameType.MahjongSolitaire => "tiles cleared",
        GameType.Minesweeper => "squares opened",
        GameType.Spider => "runs cleared",
        _ => "cards cleared",
    };

    /// <summary>Whether a game that began with <paramref name="firstMove"/> is this deal.</summary>
    public bool IsDealtBy(int firstMove) => firstMove / 10000 - 1 == KlondikeRules.DealFrom + Deal;

    /// <summary>The score of the position on the board after <paramref name="moves"/> moves (the deal isn't one).</summary>
    public ChallengeScore Score(Board board, int moves)
    {
        var (done, total) = Game switch
        {
            GameType.Golf => (35 - GolfRules.Left(board), 35),
            GameType.Pyramid => (28 - PyramidRules.Left(board), 28),
            GameType.Klondike => (Enumerable.Range(0, 4).Sum(s => KlondikeRules.FoundationRank(board, s)), 52),
            GameType.FreeCell => (Enumerable.Range(0, 4).Sum(s => FreeCellRules.FoundationRank(board, s)), 52),
            GameType.Spider => (SpiderRules.ClearedCount(board), 8),
            GameType.MahjongSolitaire => (MahjongSolitaireRules.Slots.Length - MahjongSolitaireRules.Left(board), MahjongSolitaireRules.Slots.Length),
            GameType.Minesweeper => (MinesweeperRules.Field(board.Size).Count(c => MinesweeperRules.IsOpen(board, c)),
                MinesweeperRules.Cols(board.Size) * MinesweeperRules.Rows(board.Size) - MinesweeperRules.Mines(board.Size)),
            _ => (0, 1),
        };
        return new ChallengeScore(Game, done, total, Math.Max(0, moves - 1));
    }

    /// <summary>The address that opens this day's challenge.</summary>
    public string Link(string baseUri) => $"{baseUri.TrimEnd('/')}/?challenge={Day:yyyy-MM-dd}";

    /// <summary>The message to send to friends.</summary>
    public string ShareText(ChallengeScore score, string baseUri)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        var game = GameCatalog.Get(Game);
        int filled = score.Complete ? 10 : Math.Clamp(score.Done * 10 / score.Total, 0, 9);
        return $"Board Games daily challenge, {Day.ToString("d MMMM", culture)}\n"
            + $"{game.Icon} {game.Name}: {score.Done} of {score.Total} {Unit} in {score.Moves} moves{(score.Complete ? " 🏆" : "")}\n"
            + string.Concat(Enumerable.Repeat("🟩", filled)) + string.Concat(Enumerable.Repeat("⬜", 10 - filled)) + "\n"
            + $"Can you beat it? {Link(baseUri)}";
    }
}
