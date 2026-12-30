namespace BoardGames.App.Core.Models;

/// <summary>Editorial play-time bands, in minutes. These are estimates for a casual table.</summary>
public static class PlayOptions
{
    public static bool Team(GameType game, int seats) => game is GameType.Whist or GameType.Spades or GameType.Baloot or GameType.Belot or GameType.OrchardEcho
        || game == GameType.Hanahuda && seats == 4;
    public static bool Fits(GameDescriptor g, int seats) => seats == 0 || (g.Solo ? seats == 1 : g.SupportedPlayerCounts.Contains(seats));
    public static bool Simple(GameType g) => g is GameType.TicTacToe or GameType.ConnectFour or GameType.Othello
        or GameType.Concentration or GameType.Nim or GameType.SnakesAndLadders or GameType.Goose or GameType.Ludo
        or GameType.RainbowTrail or GameType.CrazyEights or GameType.Dominoes or GameType.Golf or GameType.ShutTheBox
        or GameType.Yacht or GameType.SixFeathers or GameType.PegSolitaire or GameType.Goofspiel or GameType.Knockabout;

    public static int Minutes(GameType g, int variant = 0) => g switch
    {
        GameType.Nim or GameType.TicTacToe or GameType.ConnectFour or GameType.Golf or GameType.ShutTheBox
            or GameType.HareAndHounds or GameType.Goofspiel or GameType.PegSolitaire or GameType.EchoCave => 5,
        GameType.Minesweeper or GameType.Nonogram or GameType.Concentration => variant switch { 0 => 5, 1 => 15, _ => 30 },
        GameType.SixFeathers => variant % 2 == 0 ? 15 : 30,
        GameType.Shires or GameType.Spades or GameType.Baloot or GameType.Belot or GameType.Hearts
            or GameType.Farkle or GameType.Cribbage => variant == 1 ? 30 : 60,
        GameType.Go => variant == 0 ? 15 : variant == 1 ? 30 : 60,
        GameType.Firebreak or GameType.Mahjong or GameType.Chess or GameType.Shogi or GameType.Xiangqi or GameType.LandlordsGame => 60,
        GameType.Othello or GameType.CrazyEights or GameType.Dominoes or GameType.RainbowTrail or GameType.Goose
            or GameType.Knockabout or GameType.FreeCell or GameType.Klondike or GameType.Gomoku or GameType.Ur
            or GameType.LiarsDice or GameType.CodeBreaker or GameType.Mancala => 15,
        _ => 30
    };

    public static int VariantFor(GameDescriptor g, int minutes) => minutes == 0 ? 0 :
        Enumerable.Range(0, g.Variants?.Count ?? 1).FirstOrDefault(v => Minutes(g.Type, v) <= minutes, -1);

    public static bool NightGame(GameDescriptor g, int seats) =>
        !g.Solo && !GameCatalog.IsHosted(g.Type) && Fits(g, seats) && !Team(g.Type, seats) && g.Type != GameType.CodeBreaker && !GameCatalog.Cooperative(g.Type);
}

/// <summary>Points follow people as seats rotate. A drawn round is shared equally.</summary>
public sealed record GameNight(string[] Names, GameType[] Games, int Round, decimal[] Scores)
{
    public int Person(int seat) => (seat + Round) % Names.Length;
    public bool Last => Round + 1 == Games.Length;
    public decimal[] Standings(GameResult result, Player loser = Player.None)
    {
        var totals = Scores.ToArray();
        if (loser != Player.None)
        {
            for (int seat = 0; seat < totals.Length; seat++)
                if (seat != (int)loser - 1) totals[Person(seat)]++;
        }
        else if (result == GameResult.Draw)
            for (int i = 0; i < totals.Length; i++) totals[i] += 1m / totals.Length;
        else if (result.Winner() != Player.None) totals[Person((int)result.Winner() - 1)]++;
        return totals;
    }

    public GameNight Next(GameResult result, Player loser = Player.None) =>
        Last || result == GameResult.InProgress ? this : this with { Round = Round + 1, Scores = Standings(result, loser) };
}
