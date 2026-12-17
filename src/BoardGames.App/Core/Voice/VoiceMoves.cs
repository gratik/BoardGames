using System.Text.RegularExpressions;

namespace BoardGames.App.Core.Voice;

/// <summary>One legal move, as it can be spoken: its squares and its notation.</summary>
/// <param name="From">The engine's from (-1 for a placement; 1000 and up for a special move).</param>
/// <param name="To">The engine's to.</param>
/// <param name="FromSquare">"e2", or null for a placement or special move.</param>
/// <param name="ToSquare">"e4".</param>
/// <param name="Notation">How the move list writes it ("Nf3", "O-O", "d1").</param>
public sealed record VoiceCandidate(int From, int To, string? FromSquare, string ToSquare, string Notation);

/// <summary>What was heard: one move to play, several to choose from, or nothing that fits.</summary>
public sealed record VoiceMatch(VoiceCandidate? Move, IReadOnlyList<VoiceCandidate> Choices);

/// <summary>
/// Turns what a player said ("knight to f3", "e two e four", "column four", "castle king side") into one
/// of the legal moves. Squares are found as a letter then a number, with spoken numbers and the
/// phonetic alphabet understood; a piece name, if said, narrows chess-style moves by their notation.
/// </summary>
public static partial class VoiceMoves
{
    private static readonly Dictionary<string, string> Words = new()
    {
        // Numbers
        // ("to", "for" and "won" are left alone: "e two to e four" would run the numbers together.)
        ["one"] = "1", ["two"] = "2", ["three"] = "3", ["four"] = "4",
        ["five"] = "5", ["six"] = "6", ["seven"] = "7", ["eight"] = "8", ["nine"] = "9", ["ten"] = "10",
        ["eleven"] = "11", ["twelve"] = "12", ["thirteen"] = "13", ["fourteen"] = "14", ["fifteen"] = "15",
        ["sixteen"] = "16", ["seventeen"] = "17", ["eighteen"] = "18", ["nineteen"] = "19",
        // Letters, by name and by the phonetic alphabet
        ["alpha"] = "a", ["bravo"] = "b", ["bee"] = "b", ["charlie"] = "c", ["see"] = "c", ["sea"] = "c", ["delta"] = "d", ["dee"] = "d",
        ["echo"] = "e", ["foxtrot"] = "f", ["eff"] = "f", ["golf"] = "g", ["gee"] = "g", ["hotel"] = "h", ["aitch"] = "h",
        ["india"] = "i", ["juliet"] = "j", ["jay"] = "j", ["kilo"] = "k", ["lima"] = "l", ["mike"] = "m", ["november"] = "n",
        ["oscar"] = "o", ["papa"] = "p", ["quebec"] = "q", ["romeo"] = "r", ["sierra"] = "s",
    };

    private static readonly Dictionary<string, char> PieceWords = new()
    {
        ["king"] = 'K', ["queen"] = 'Q', ["rook"] = 'R', ["castle"] = 'R', ["bishop"] = 'B', ["knight"] = 'N', ["night"] = 'N', ["horse"] = 'N',
    };

    /// <summary>Picks the move the words describe, from the legal ones.</summary>
    public static VoiceMatch Match(string heard, IReadOnlyList<VoiceCandidate> candidates)
    {
        var none = new VoiceMatch(null, []);
        if (string.IsNullOrWhiteSpace(heard) || candidates.Count == 0) return none;
        string text = heard.ToLowerInvariant().Replace('-', ' ');

        // Castling: "castle king side", "short castle", "castles long".
        if (Regex.IsMatch(text, @"\bcastl"))
        {
            bool queenSide = Regex.IsMatch(text, @"queen|long");
            var castles = candidates.Where(c => c.Notation.TrimEnd('+', '#') == (queenSide ? "O-O-O" : "O-O")).ToList();
            if (castles.Count > 0) return Pick(castles);
        }

        var tokens = Tokens().Matches(text).Select(m => m.Value).ToList();
        var normal = tokens.Select(t => Words.GetValueOrDefault(t, t)).ToList();
        char? piece = tokens.Select(t => PieceWords.TryGetValue(t, out var p) ? p : (char?)null).FirstOrDefault(p => p is not null);

        // "column four" / "column d": a column, for drop games like Connect Four.
        int col = normal.FindIndex(t => t is "column" or "col");
        if (col >= 0 && col + 1 < normal.Count && Column(normal[col + 1]) is char file)
            return Pick(candidates.Where(c => c.FromSquare is null && c.ToSquare[0] == file).ToList());

        var squares = Squares(string.Concat(normal.Select(t => t.Length == 1 && char.IsLetter(t[0]) || t.All(char.IsDigit) ? t : $" {t} ")));
        if (squares.Count == 0) return none;
        string to = squares[^1];
        string? from = squares.Count > 1 ? squares[^2] : null;

        var fits = candidates.Where(c => c.ToSquare == to && (from is null || c.FromSquare == from)).ToList();
        if (piece is char p && fits.Any(c => c.Notation.StartsWith(p)))
            fits = fits.Where(c => c.Notation.StartsWith(p)).ToList();
        else if (piece is null && from is null && fits.Count > 1 && fits.Any(c => c.Notation.Length > 0 && char.IsLower(c.Notation[0])))
            fits = fits.Where(c => char.IsLower(c.Notation[0])).ToList(); // "e4" in chess is the pawn
        return Pick(fits);
    }

    private static VoiceMatch Pick(List<VoiceCandidate> fits)
    {
        // The same move can come up twice (a placement and its 3D twin aren't, but duplicates are harmless).
        var distinct = fits.DistinctBy(c => (c.From, c.To)).ToList();
        return distinct.Count == 1 ? new(distinct[0], distinct) : new(null, distinct);
    }

    /// <summary>"d", "4" (a column number) or "four" become the column's letter.</summary>
    private static char? Column(string token) =>
        token.Length == 1 && token[0] is >= 'a' and <= 's' ? token[0]
        : int.TryParse(token, out int n) && n is >= 1 and <= 19 ? (char)('a' + n - 1)
        : null;

    /// <summary>Squares in order: a letter followed by a number ("e4", "e 4" once joined).</summary>
    private static List<string> Squares(string joined) =>
        SquarePattern().Matches(joined).Select(m => m.Groups[1].Value + m.Groups[2].Value).ToList();

    [GeneratedRegex(@"[a-z]+|\d+")]
    private static partial Regex Tokens();

    [GeneratedRegex(@"(?<![a-z])([a-s])\s*(\d{1,2})(?!\d)")]
    private static partial Regex SquarePattern();
}
