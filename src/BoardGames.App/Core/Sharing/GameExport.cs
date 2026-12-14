using System.Text;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;

namespace BoardGames.App.Core.Sharing;

/// <summary>
/// Standard formats other programs read: PGN for Chess, SGF for Go. Export only; the app opens its
/// own <see cref="SharedGame"/> files.
/// </summary>
public static class GameExport
{
    /// <summary>The standard format for this game, if it has one: (file extension, MIME type).</summary>
    public static (string Extension, string Mime)? StandardFormat(GameType game) => game switch
    {
        GameType.Chess => ("pgn", "application/x-chess-pgn"),
        GameType.Go => ("sgf", "application/x-go-sgf"),
        _ => null,
    };

    /// <summary>PGN, with X as White. <paramref name="notations"/> are the engine's SAN for each move.</summary>
    public static string ToPgn(SharedGame game, IReadOnlyList<string> notations, GameResult result, string site)
    {
        string white = Name(game, 0, "White"), black = Name(game, 1, "Black");
        string score = result switch { GameResult.XWins => "1-0", GameResult.OWins => "0-1", GameResult.Draw => "1/2-1/2", _ => "*" };
        var text = new StringBuilder();
        void Tag(string name, string value) => text.Append('[').Append(name).Append(" \"").Append(value.Replace("\\", "\\\\").Replace("\"", "\\\"")).Append("\"]\n");
        Tag("Event", "Board Games");
        Tag("Site", site);
        Tag("Date", game.Date?.Replace('-', '.') ?? "????.??.??");
        Tag("Round", "-");
        Tag("White", white);
        Tag("Black", black);
        Tag("Result", score);
        text.Append('\n');

        // Move text, wrapped under 80 columns as the standard asks.
        var line = new StringBuilder();
        void Word(string word)
        {
            if (line.Length > 0 && line.Length + 1 + word.Length > 79) { text.Append(line).Append('\n'); line.Clear(); }
            if (line.Length > 0) line.Append(' ');
            line.Append(word);
        }
        for (int i = 0; i < notations.Count; i++)
        {
            if (i % 2 == 0) Word($"{i / 2 + 1}.");
            Word(notations[i].Replace(" e.p.", ""));
        }
        Word(score);
        text.Append(line).Append('\n');
        return text.ToString();
    }

    /// <summary>SGF (FF[4]) with X as Black. Passes are empty moves; area scoring and the app's komi.</summary>
    public static string ToSgf(SharedGame game, IReadOnlyList<Player> movers, GameResult result)
    {
        static string Escape(string s) => s.Replace("\\", "\\\\").Replace("]", "\\]");
        const string Letters = "abcdefghijklmnopqrstuvwxyz";
        int size = game.Size;
        var text = new StringBuilder("(;GM[1]FF[4]CA[UTF-8]AP[BoardGames:1]RU[Chinese]");
        text.Append($"SZ[{size}]KM[{GoRules.KomiFor(size).ToString(System.Globalization.CultureInfo.InvariantCulture)}]");
        text.Append($"PB[{Escape(Name(game, 0, "Black"))}]PW[{Escape(Name(game, 1, "White"))}]");
        if (game.Date is { } date) text.Append($"DT[{date}]");
        if (result != GameResult.InProgress)
            text.Append("RE[").Append(result switch { GameResult.XWins => "B+", GameResult.OWins => "W+", _ => "0" }).Append(']');
        for (int i = 0; i < game.Moves.Count; i++)
        {
            int move = game.Moves[i], from = move / 10000 - 1, to = move % 10000;
            var colour = i < movers.Count && movers[i] == Player.O ? 'W' : 'B';
            // A stone is a placement (from -1); anything else (Pass) is SGF's empty move.
            string point = from == -1 && to >= 0 && to < size * size ? $"{Letters[to % size]}{Letters[to / size]}" : "";
            text.Append(i % 10 == 0 ? "\n;" : ";").Append(colour).Append('[').Append(point).Append(']');
        }
        return text.Append(")\n").ToString();
    }

    private static string Name(SharedGame game, int seat, string fallback) =>
        seat < game.Names.Count && !string.IsNullOrWhiteSpace(game.Names[seat]) ? game.Names[seat] : fallback;
}
