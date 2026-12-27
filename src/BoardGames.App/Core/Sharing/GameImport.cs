using System.Text;
using System.Text.RegularExpressions;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;

namespace BoardGames.App.Core.Sharing;

/// <summary>
/// Reads games saved by other programs: PGN for Chess, SGF for Go. Each becomes a <see cref="SharedGame"/>
/// in the app's own move encoding, so it opens like any shared game, view only, to step through.
/// </summary>
/// <remarks>
/// Only the main line is read: comments, annotations and side variations are skipped. Games that don't
/// start from the usual position (a PGN with a FEN set-up, an SGF with handicap or set-up stones) can't
/// be replayed by the engine, so they are turned away with a reason rather than opened wrong.
/// </remarks>
public static partial class GameImport
{
    private const int MaxTextLength = 512 * 1024, MaxMoves = 2000, MaxNameLength = 40;

    /// <summary>
    /// Reads <paramref name="text"/> if it looks like PGN or SGF. Returns null with <paramref name="problem"/>
    /// set when it does but can't be opened, and null with no problem when it's neither format.
    /// </summary>
    public static SharedGame? TryRead(string? text, out string? problem)
    {
        problem = null;
        if (string.IsNullOrWhiteSpace(text)) return null;
        text = text.TrimStart('﻿').Trim();
        if (text.Length > MaxTextLength) { problem = "That file is too big to be a single game."; return null; }
        if (text.StartsWith("(;")) return FromSgf(text, out problem);
        if (text.StartsWith('[') || MoveNumber().IsMatch(text)) return FromPgn(text, out problem);
        return null;
    }

    // ── PGN ─────────────────────────────────────────────────────────

    /// <summary>The first game in a PGN file, with White as X.</summary>
    public static SharedGame? FromPgn(string text, out string? problem)
    {
        var tags = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int i = 0;
        // Tag pairs: [Name "value"], one per line, before the moves.
        while (true)
        {
            while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
            if (i >= text.Length || text[i] != '[') break;
            int end = text.IndexOf('\n', i);
            if (end < 0) end = text.Length;
            var match = TagPair().Match(text[i..end]);
            if (match.Success) tags[match.Groups[1].Value] = match.Groups[2].Value.Replace("\\\"", "\"").Replace("\\\\", "\\");
            i = end;
        }

        if (tags.TryGetValue("SetUp", out var setUp) && setUp == "1" || tags.ContainsKey("FEN"))
        {
            problem = "That game starts from a set-up position, which can't be replayed here.";
            return null;
        }
        if (tags.TryGetValue("Variant", out var variant) && !variant.Equals("Standard", StringComparison.OrdinalIgnoreCase))
        {
            problem = $"That's a game of {variant}, not standard chess.";
            return null;
        }

        var rules = new ChessRules();
        var board = new Board(new BoardConfiguration(8, 8));
        rules.InitializeBoard(board);
        var toMove = Player.X;
        var moves = new List<int>();

        foreach (var token in PgnTokens(text[i..]))
        {
            if (token is "1-0" or "0-1" or "1/2-1/2" or "*") break; // the end of this game
            if (moves.Count >= MaxMoves) break;
            var move = FindChessMove(rules, board, toMove, token);
            if (move is null)
            {
                problem = moves.Count == 0
                    ? "That doesn't look like a chess game: its first move couldn't be read."
                    : $"Move {moves.Count / 2 + 1}{(moves.Count % 2 == 0 ? "" : "…")} {token} isn't legal there, so the game can't be replayed.";
                return null;
            }
            int from = move.Value / 10000 - 1, to = move.Value % 10000;
            rules.ExecuteMove(board, from, to, toMove);
            moves.Add(move.Value);
            toMove = toMove == Player.X ? Player.O : Player.X;
            if (rules.CheckResult(board) != GameResult.InProgress) break;
        }

        if (moves.Count == 0) { problem = "That chess game has no moves to replay."; return null; }
        problem = null;
        return new SharedGame
        {
            Game = GameType.Chess,
            Size = 8,
            WinLength = 8,
            Moves = moves,
            Names = [Name(tags, "White", "White"), Name(tags, "Black", "Black")],
            Date = PgnDate(tags.GetValueOrDefault("Date")),
        };
    }

    /// <summary>The move tokens of the main line: no move numbers, comments, annotations or side lines.</summary>
    private static IEnumerable<string> PgnTokens(string movetext)
    {
        var word = new StringBuilder();
        int depth = 0; // inside ( … ) side variations
        for (int i = 0; i < movetext.Length; i++)
        {
            char c = movetext[i];
            if (c == '{') { int close = movetext.IndexOf('}', i); i = close < 0 ? movetext.Length : close; c = ' '; }
            else if (c == ';') { int eol = movetext.IndexOf('\n', i); i = eol < 0 ? movetext.Length : eol; c = ' '; }
            if (c == '(') { depth++; c = ' '; }
            else if (c == ')') { depth = Math.Max(0, depth - 1); c = ' '; }

            if (char.IsWhiteSpace(c))
            {
                if (word.Length > 0 && depth == 0 && Clean(word.ToString()) is { Length: > 0 } t) yield return t;
                word.Clear();
            }
            else if (depth == 0) word.Append(c);
        }
        if (word.Length > 0 && Clean(word.ToString()) is { Length: > 0 } last) yield return last;

        // "12." and "12..." are move numbers, "$3" an annotation glyph; "12.e4" is a number stuck to a move.
        static string Clean(string w)
        {
            if (w.StartsWith('$') || w is "e.p." or "ep") return "";
            w = LeadingMoveNumber().Replace(w, "");
            return w;
        }
    }

    /// <summary>The legal move whose notation matches <paramref name="san"/> (checks, !? and "e.p." aside).</summary>
    private static int? FindChessMove(ChessRules rules, Board board, Player player, string san)
    {
        var wanted = NormaliseSan(san);
        if (wanted.Length == 0) return null;
        foreach (var from in rules.GetAvailableMoves(board, player))
            foreach (var to in rules.GetValidDestinations(board, from, player))
            {
                var after = board.Clone();
                rules.ExecuteMove(after, from, to, player);
                if (rules.Describe(board, after, from, to, player) is { } text && NormaliseSan(text) == wanted)
                    return (from + 1) * 10000 + to;
            }
        return null;
    }

    private static string NormaliseSan(string san)
    {
        var s = san.Replace(" e.p.", "").Replace("e.p.", "").Replace("0-0-0", "O-O-O").Replace("0-0", "O-O").TrimEnd('+', '#', '!', '?');
        // "e8Q" and "e8=Q" are both seen for promotions.
        var promo = BarePromotion().Match(s);
        if (promo.Success) s = promo.Groups[1].Value + "=" + promo.Groups[2].Value;
        return s;
    }

    private static string? PgnDate(string? date)
    {
        // PGN writes 2026.12.14, with ?? for unknown parts.
        if (date is null || date.Contains('?')) return null;
        var parts = date.Split('.');
        return parts.Length == 3 && DateOnly.TryParse(string.Join('-', parts), System.Globalization.CultureInfo.InvariantCulture, out var d)
            ? d.ToString("yyyy-MM-dd") : null;
    }

    // ── SGF ─────────────────────────────────────────────────────────

    /// <summary>The main line of an SGF Go game, with Black as X.</summary>
    public static SharedGame? FromSgf(string text, out string? problem)
    {
        var nodes = SgfMainLine(text);
        if (nodes.Count == 0) { problem = "That SGF file couldn't be read."; return null; }
        var root = nodes[0];

        if (root.TryGetValue("GM", out var gm) && gm[0] != "1") { problem = "That SGF file isn't a game of Go."; return null; }
        int size = 19;
        if (root.TryGetValue("SZ", out var sz))
        {
            var dims = sz[0].Split(':');
            if (dims.Length > 2 || dims.Length == 2 && dims[0] != dims[1])
            {
                problem = "Only square Go boards can be replayed here.";
                return null;
            }
            if (!int.TryParse(dims[0], out size)) size = -1;
        }
        double? komi = null;
        if (root.TryGetValue("KM", out var km))
        {
            if (!double.TryParse(km[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value)
                || !double.IsFinite(value))
            {
                problem = "The Go game's komi is not a valid number.";
                return null;
            }
            komi = value;
        }
        if (!GoRules.Sizes.Contains(size))
        {
            problem = $"Go here is played on {string.Join(", ", GoRules.Sizes.Select(n => $"{n}×{n}"))}; that game is on {(size > 0 ? $"{size}×{size}" : "a board size this app doesn't know")}.";
            return null;
        }
        if (nodes.Any(n => n.ContainsKey("AB") || n.ContainsKey("AW") || n.ContainsKey("AE")) || root.TryGetValue("HA", out var ha) && ha[0] is not ("0" or "1"))
        {
            problem = "That game starts with handicap or set-up stones, which can't be replayed here yet.";
            return null;
        }

        var moves = new List<int>();
        var expected = 'B';
        foreach (var node in nodes)
        {
            bool black = node.TryGetValue("B", out var b), white = node.TryGetValue("W", out var w);
            if (!black && !white) continue;
            char colour = black ? 'B' : 'W';
            if (colour != expected)
            {
                problem = $"At move {moves.Count + 1} the same colour plays twice, which can't be replayed here.";
                return null;
            }
            var point = (black ? b! : w!)[0];
            // An empty value (or "tt" on boards up to 19×19) is a pass.
            if (point.Length == 0 || point == "tt" && size <= 19)
                moves.Add((GoRules.PassFrom + 1) * 10000);
            else if (point.Length == 2 && point[0] - 'a' is var col and >= 0 && col < size && point[1] - 'a' is var row and >= 0 && row < size)
                moves.Add(row * size + col);
            else
            {
                problem = $"Move {moves.Count + 1} ({point}) isn't a point on the board.";
                return null;
            }
            expected = expected == 'B' ? 'W' : 'B';
            if (moves.Count >= MaxMoves) break;
        }

        if (moves.Count == 0) { problem = "That Go game has no moves to replay."; return null; }
        problem = null;
        return new SharedGame
        {
            Game = GameType.Go,
            Size = size,
            WinLength = size,
            Variant = GoRules.Sizes.ToList().IndexOf(size),
            Komi = komi,
            Moves = moves,
            Names = [Name(root, "PB", "Black"), Name(root, "PW", "White")],
            Date = root.TryGetValue("DT", out var dt) && DateOnly.TryParse(dt[0].Split(',')[0], System.Globalization.CultureInfo.InvariantCulture, out var d)
                ? d.ToString("yyyy-MM-dd") : null,
        };
    }

    /// <summary>
    /// The nodes of the first game's main line. SGF is a tree: <c>( ;node ;node … (branch) (branch) )</c>.
    /// The main line is each tree's nodes, then its first branch, and so on; later branches are side lines.
    /// Each node maps a property to its values, escapes undone.
    /// </summary>
    private static List<Dictionary<string, List<string>>> SgfMainLine(string text)
    {
        var nodes = new List<Dictionary<string, List<string>>>();
        int i = text.IndexOf('(');
        if (i < 0) return nodes;
        ReadTree(text, ref i, nodes, follow: true, depth: 0);
        return nodes;
    }

    /// <summary>Reads the tree starting at the '(' at <paramref name="i"/>, leaving <paramref name="i"/> after its ')'.</summary>
    private static void ReadTree(string text, ref int i, List<Dictionary<string, List<string>>> nodes, bool follow, int depth)
    {
        // Some programs nest every move in its own branch, so real games go deep; a file of nothing but
        // brackets mustn't exhaust the stack, so past this depth the rest isn't read.
        if (depth > MaxMoves + 10) { i = text.Length; return; }
        i++; // past '('
        bool firstBranch = true;
        string? property = null;
        while (i < text.Length)
        {
            char c = text[i];
            if (c == ')') { i++; return; }
            if (c == '(')
            {
                ReadTree(text, ref i, nodes, follow && firstBranch, depth + 1);
                firstBranch = false;
                continue;
            }
            if (c == '[')
            {
                var value = new StringBuilder();
                while (++i < text.Length && text[i] != ']')
                {
                    if (text[i] == '\\' && i + 1 < text.Length) i++;
                    value.Append(text[i]);
                }
                i++; // past ']'
                if (follow && property is not null && nodes.Count > 0)
                {
                    if (!nodes[^1].TryGetValue(property, out var values)) nodes[^1][property] = values = [];
                    values.Add(value.ToString());
                }
                continue;
            }
            if (c == ';')
            {
                if (follow) nodes.Add(new Dictionary<string, List<string>>(StringComparer.Ordinal));
                property = null;
            }
            else if (char.IsAsciiLetter(c))
            {
                int start = i;
                while (i + 1 < text.Length && char.IsAsciiLetter(text[i + 1])) i++;
                property = new string(text[start..(i + 1)].Where(char.IsAsciiLetterUpper).ToArray()); // FF[3] allowed lower-case letters
            }
            i++;
        }
    }

    private static string Name(Dictionary<string, string> tags, string tag, string fallback) =>
        Trim(tags.GetValueOrDefault(tag), fallback);

    private static string Name(Dictionary<string, List<string>> node, string property, string fallback) =>
        Trim(node.TryGetValue(property, out var v) ? v[0] : null, fallback);

    private static string Trim(string? name, string fallback)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name) || name == "?") return fallback;
        return name.Length > MaxNameLength ? name[..MaxNameLength] : name;
    }

    [GeneratedRegex(@"^\[\s*(\w+)\s+""((?:[^""\\]|\\.)*)""\s*\]")]
    private static partial Regex TagPair();

    [GeneratedRegex(@"^\d+\s*\.")]
    private static partial Regex MoveNumber();

    [GeneratedRegex(@"^\d+\.+")]
    private static partial Regex LeadingMoveNumber();

    [GeneratedRegex(@"^([a-h]x?[a-h]?[18])([QRBN])$")]
    private static partial Regex BarePromotion();
}
