using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Words;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Letter Maze, a word game for 2 to 4. Letter dice are shaken into a square grid. Taking turns, each
/// player traces a word through letters that touch (across, up and down, or corner to corner), using
/// each die at most once in the word, and plays it. Each word can be played only once in a game. A word
/// that isn't in the word list scores nothing and the turn is lost. Everyone has ten turns; passing uses
/// one. Longer words score far more: 3 or 4 letters 1 point, 5 letters 2, 6 letters 3, 7 letters 5,
/// 8 or more 11. The Q die reads "Qu", two letters.
///
/// Two grids (the variant): 4 × 4, words of 3 letters or more; 5 × 5, words of 4 letters or more.
///
/// The board is 16 × 16. The dice fill the top-left (count = letter 1–26, Q being "Qu"). A die in the word
/// being traced is a <see cref="PieceType.Hit"/> with count = letter + 100 × its place in the word.
/// Row 6 keeps the turn (<see cref="TurnCell"/>: owner = to act, count = 1 once shaken), the passes in a
/// row (<see cref="PassesCell"/>) and the last word played (<see cref="LastCell"/>: owner = who played it,
/// a <see cref="PieceType.Mark"/> with count = points + 1 when it scored, a <see cref="PieceType.Hit"/>
/// when it wasn't a word); its letters are centred in row 7, as <see cref="PieceType.Mark"/>s of the player who played it. Row 8: each player's points; row 9: each player's
/// turns taken. Rows 10–15 list the words played (count = place in <see cref="WordList"/> + 1).
/// The shake is <c>from = <see cref="DealFrom"/> + a seed</c>.
/// </summary>
public sealed class LetterMazeRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.LetterMaze;

    public const int Size = 16, StateRow = 6, WordRow = 7, PointsRow = 8, TurnsRow = 9, PlayedRow = 10;
    public const int TurnCell = StateRow * Size, DealCell = TurnCell + 1, PassesCell = TurnCell + 2, LastCell = TurnCell + 3;
    public const int DealFrom = 100_000, Seeds = 100_000, PlayFrom = 90_000, PassFrom = 90_001, ClearFrom = 90_002;
    public const int TurnsEach = 10, QuLetter = 17;
    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly IReadOnlyList<string> Variants = ["4 × 4, words of 3 letters or more", "5 × 5, words of 4 letters or more"];

    private readonly Random _random;

    public LetterMazeRules() : this(new Random()) { }
    public LetterMazeRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    private static int PlayersIn(Board board) => Math.Clamp(board.Players, 2, 4);
    public static int Side(int variant) => variant == 1 ? 5 : 4;
    public static int MinLetters(int variant) => variant == 1 ? 4 : 3;

    // ── Cells ───────────────────────────────────────────────────────

    public static IEnumerable<int> Grid(int variant)
    {
        int n = Side(variant);
        for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++) yield return r * Size + c;
    }

    public static bool IsGrid(int cell, int variant) => cell >= 0 && cell / Size < Side(variant) && cell % Size < Side(variant);
    public static int PointsCell(Player p) => PointsRow * Size + (int)p - 1;
    public static int TurnsCell(Player p) => TurnsRow * Size + (int)p - 1;

    public static bool Touch(int a, int b) => a != b && Math.Abs(a / Size - b / Size) <= 1 && Math.Abs(a % Size - b % Size) <= 1;

    /// <summary>What a die shows, in capitals: "A" to "Z", with "Qu".</summary>
    public static string Face(int letter) => letter == QuLetter ? "Qu" : ((char)('A' + letter - 1)).ToString();
    private static string Lower(int letter) => letter == QuLetter ? "qu" : ((char)('a' + letter - 1)).ToString();

    // ── State ───────────────────────────────────────────────────────

    public static Player ToAct(Board board) => board[TurnCell];
    public static bool Dealt(Board board) => board.GetCount(TurnCell) > 0;
    public static int PointsOf(Board board, Player p) => board.GetCount(PointsCell(p));
    public static int TurnsTaken(Board board, Player p) => board.GetCount(TurnsCell(p));
    public static int LetterAt(Board board, int cell) => board.GetCount(cell) % 100;

    /// <summary>The dice of the word being traced, in order.</summary>
    public static IReadOnlyList<int> Path(Board board) =>
        Grid(board.Variant).Where(c => board.GetPiece(c) == PieceType.Hit).OrderBy(c => board.GetCount(c) / 100).ToList();

    public static string WordOf(Board board, IEnumerable<int> path) => string.Concat(path.Select(c => Lower(LetterAt(board, c))));
    public static string Traced(Board board) => WordOf(board, Path(board));

    public static IEnumerable<string> Played(Board board)
    {
        for (int i = PlayedRow * Size; i < Size * Size; i++)
            if (board.GetCount(i) > 0) yield return WordList.Words[board.GetCount(i) - 1];
    }

    public static bool WasPlayed(Board board, string word)
    {
        int index = WordList.IndexOf(word);
        if (index < 0) return false;
        for (int i = PlayedRow * Size; i < Size * Size; i++)
            if (board.GetCount(i) == index + 1) return true;
        return false;
    }

    /// <summary>Points for a word: 3–4 letters 1, 5 letters 2, 6 letters 3, 7 letters 5, 8 or more 11.</summary>
    public static int Points(string word) => word.Length switch { <= 4 => 1, 5 => 2, 6 => 3, 7 => 5, _ => 11 };

    /// <summary>Whether <paramref name="word"/> could be played now: long enough, in the list and not yet played.</summary>
    public static bool CanPlay(Board board, string word) => word.Length >= MinLetters(board.Variant) && WordList.Contains(word) && !WasPlayed(board, word);

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (var p in PlayerTurns.InPlay(PlayersIn(board)))
        {
            board.MakeMove(PointsCell(p), p, PieceType.King); board.SetCount(PointsCell(p), 0);
            board.MakeMove(TurnsCell(p), p, PieceType.Pawn); board.SetCount(TurnsCell(p), 0);
        }
        board.MakeMove(TurnCell, Player.X, PieceType.Pawn);
    }

    private static bool Over(Board board) =>
        Dealt(board) && (board.GetCount(PassesCell) >= PlayersIn(board) || PlayerTurns.InPlay(PlayersIn(board)).All(p => TurnsTaken(board, p) >= TurnsEach));

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || !Over(board)) return GameResult.InProgress;
        var players = PlayerTurns.InPlay(PlayersIn(board));
        int best = players.Max(p => PointsOf(board, p));
        var top = players.Where(p => PointsOf(board, p) == best).ToList();
        return top.Count == 1 ? top[0].WinFor() : GameResult.Draw;
    }

    private static bool CanAct(Board board, Player p) => IsValidBoard(board) && p != Player.None && ToAct(board) == p && !Over(board);

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => CanAct(board, player) ? [-1] : [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!CanAct(board, player)) return [];
        if (!Dealt(board)) return from == -1 || IsDeal(from) ? [DealCell] : [];
        var path = Path(board);
        if (from == PassFrom) return [TurnCell];
        if (from == ClearFrom) return path.Count > 0 ? [TurnCell] : [];
        if (from == PlayFrom) return Traced(board) is var w && w.Length >= MinLetters(board.Variant) && !WasPlayed(board, w) ? [TurnCell] : [];
        if (from != -1) return [];
        // A die that touches the last one traced (any die to start), or one already traced to go back to it.
        return Grid(board.Variant).Where(c => board.GetPiece(c) == PieceType.Hit || path.Count == 0 || Touch(c, path[^1])).ToList();
    }

    public static bool IsDeal(int from) => from >= DealFrom && from < DealFrom + Seeds;

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to))
            throw new InvalidOperationException("That letter can't be used now.");
        if (IsDeal(from)) { Shake(board, from - DealFrom); return; }
        var path = Path(board);
        if (from == -1)
        {
            if (board.GetPiece(to) == PieceType.Hit)
            {
                // Back to an earlier letter: it and everything after it come off the word.
                int place = board.GetCount(to) / 100;
                foreach (int c in path.Where(c => board.GetCount(c) / 100 >= place)) Release(board, c);
            }
            else
            {
                board.MakeMove(to, Player.None, PieceType.Hit);
                board.SetCount(to, LetterAt(board, to) + 100 * (path.Count + 1));
            }
            return;
        }
        if (from == ClearFrom) { foreach (int c in path) Release(board, c); return; }

        // Play or pass: the turn is used either way.
        string word = WordOf(board, path);
        foreach (int c in path) Release(board, c);
        board.SetCount(TurnsCell(player), TurnsTaken(board, player) + 1);
        for (int i = WordRow * Size; i < (WordRow + 1) * Size; i++) board.UndoMove(i);
        if (from == PassFrom)
        {
            board.SetCount(PassesCell, board.GetCount(PassesCell) + 1);
            board.UndoMove(LastCell);
            board.SetCount(LastCell, 0);
        }
        else
        {
            board.SetCount(PassesCell, 0);
            int i = WordRow * Size + Math.Max(0, (Size - path.Count) / 2); // centred in the row
            foreach (int c in path.Take(Size)) { board.MakeMove(i, player, PieceType.Mark); board.SetCount(i++, LetterAt(board, c)); }
            int index = WordList.IndexOf(word);
            if (index >= 0)
            {
                int points = Points(word);
                board.SetCount(PointsCell(player), PointsOf(board, player) + points);
                int slot = Enumerable.Range(PlayedRow * Size, (Size - PlayedRow) * Size).First(s => board.GetCount(s) == 0);
                board.SetCount(slot, index + 1);
                board.MakeMove(LastCell, player, PieceType.Mark);
                board.SetCount(LastCell, points + 1);
            }
            else
            {
                board.MakeMove(LastCell, player, PieceType.Hit);
                board.SetCount(LastCell, 0);
            }
        }
        board.MakeMove(TurnCell, Over(board) ? Player.None : NextWithTurns(board, player), Over(board) ? PieceType.None : PieceType.Pawn);
    }

    private static Player NextWithTurns(Board board, Player player)
    {
        int n = PlayersIn(board);
        var p = player;
        for (int k = 0; k < n; k++)
        {
            p = p.Next(n);
            if (TurnsTaken(board, p) < TurnsEach) return p;
        }
        return player;
    }

    private static void Release(Board board, int cell)
    {
        int letter = LetterAt(board, cell);
        board.MakeMove(cell, Player.None, PieceType.Pawn);
        board.SetCount(cell, letter);
    }

    // ── The dice ────────────────────────────────────────────────────

    // How often each letter turns up, A to Z: common letters often, the hard ones rarely.
    private static readonly int[] Weights = [9, 2, 3, 4, 12, 2, 3, 4, 8, 1, 1, 5, 3, 7, 8, 3, 1, 7, 7, 8, 4, 1, 2, 1, 2, 1];
    private static bool IsVowel(int letter) => letter is 1 or 5 or 9 or 15 or 21;

    /// <summary>The letters for a seed: a mix with enough vowels and plenty of words to find.</summary>
    public static int[] LettersFor(int seed, int variant)
    {
        var rng = new Random(seed);
        int n = Side(variant), cells = n * n, total = Weights.Sum();
        int minVowels = variant == 1 ? 7 : 5, maxVowels = variant == 1 ? 10 : 7, wanted = variant == 1 ? 70 : 45;
        int[] best = [];
        int bestCount = -1;
        for (int attempt = 0; attempt < 60; attempt++)
        {
            var letters = new int[cells];
            for (int i = 0; i < cells; i++)
            {
                int roll = rng.Next(total), letter = 0;
                while (roll >= Weights[letter]) roll -= Weights[letter++];
                letters[i] = letter + 1;
            }
            int vowels = letters.Count(IsVowel);
            if (vowels < minVowels || vowels > maxVowels || letters.Count(l => l == QuLetter) > 1) continue;
            int count = FindWords(letters, n, MinLetters(variant)).Count;
            if (count > bestCount) { best = letters; bestCount = count; }
            if (count >= wanted) break;
        }
        return best;
    }

    private static void Shake(Board board, int seed)
    {
        var letters = LettersFor(seed, board.Variant);
        int i = 0;
        foreach (int cell in Grid(board.Variant))
        {
            board.MakeMove(cell, Player.None, PieceType.Pawn);
            board.SetCount(cell, letters[i++]);
        }
        board.SetCount(TurnCell, 1);
    }

    // ── Finding words ───────────────────────────────────────────────

    /// <summary>Every word in a grid of letters (row by row, <paramref name="n"/> wide), each with a path of grid places that spells it.</summary>
    public static Dictionary<string, int[]> FindWords(int[] letters, int n, int minLetters, int[]? start = null)
    {
        var found = new Dictionary<string, int[]>();
        var path = new List<int>();
        var used = new bool[letters.Length];
        string Spell(int place) => Lower(letters[place]);

        void Walk(int place, string prefix)
        {
            string word = prefix + Spell(place);
            if (!WordList.IsPrefix(word)) return;
            used[place] = true; path.Add(place);
            if (word.Length >= minLetters && !found.ContainsKey(word) && WordList.Contains(word)) found[word] = path.ToArray();
            int r = place / n, c = place % n;
            for (int dr = -1; dr <= 1; dr++)
                for (int dc = -1; dc <= 1; dc++)
                {
                    int rr = r + dr, cc = c + dc;
                    if ((dr | dc) == 0 || rr < 0 || cc < 0 || rr >= n || cc >= n || used[rr * n + cc]) continue;
                    Walk(rr * n + cc, word);
                }
            used[place] = false; path.RemoveAt(path.Count - 1);
        }

        if (start is { Length: > 0 })
        {
            // Words that carry on from a word already traced.
            foreach (int p in start[..^1]) { used[p] = true; path.Add(p); }
            string prefix = string.Concat(start[..^1].Select(Spell));
            Walk(start[^1], prefix);
        }
        else
            for (int place = 0; place < letters.Length; place++) Walk(place, "");
        return found;
    }

    private static int[] LettersOn(Board board) => Grid(board.Variant).Select(c => LetterAt(board, c)).ToArray();
    private static int Place(int cell, int variant) => cell / Size * Side(variant) + cell % Size;
    private static int CellAt(int place, int variant) => place / Side(variant) * Size + place % Side(variant);

    /// <summary>Every word still to be found on the board (not yet played), each with a path of cells.</summary>
    public static Dictionary<string, int[]> WordsLeft(Board board)
    {
        int n = Side(board.Variant);
        var played = Played(board).ToHashSet();
        return FindWords(LettersOn(board), n, MinLetters(board.Variant))
            .Where(kv => !played.Contains(kv.Key))
            .ToDictionary(kv => kv.Key, kv => kv.Value.Select(p => CellAt(p, board.Variant)).ToArray());
    }

    // ── Actions ─────────────────────────────────────────────────────

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!CanAct(board, player)) return [];
        if (!Dealt(board)) return [new GameAction("🎲 Shake the letters", DealFrom + _random.Next(Seeds), DealCell, Primary: true, Cell: DealCell)];
        var actions = new List<GameAction>();
        string word = Traced(board);
        if (GetValidDestinations(board, PlayFrom, player).Count > 0) actions.Add(new GameAction($"✔ Play {word.ToUpperInvariant()}", PlayFrom, TurnCell, Primary: true));
        if (word.Length > 0) actions.Add(new GameAction("✖ Clear", ClearFrom, TurnCell));
        actions.Add(new GameAction("Pass", PassFrom, TurnCell));
        return actions;
    }

    // ── Computer play ───────────────────────────────────────────────

    public static int Encode(int from, int to) => (from + 1) * 10000 + to;

    /// <summary>
    /// Whether the computer knows a word. Easy knows about one word in five of up to five letters, Medium
    /// about half the words of up to seven letters, Hard every word. Which words is fixed by the word
    /// itself, so a level knows the same words every game.
    /// </summary>
    public static bool Knows(string word, Difficulty difficulty) => difficulty switch
    {
        Difficulty.Easy => word.Length <= 5 && WordList.Hash(word) % 100 < 20,
        Difficulty.Medium => word.Length <= 7 && WordList.Hash(word) % 100 < 50,
        _ => true,
    };

    /// <summary>
    /// Picks a word it knows that carries on from the letters traced so far (any word to start) and traces
    /// it one letter at a time, then plays it; passes when it knows none. Hard takes the highest-scoring
    /// word, Medium one of the better ones, Easy any.
    /// </summary>
    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!CanAct(board, player)) return null;
        if (!Dealt(board)) return Encode(DealFrom + _random.Next(Seeds), DealCell);
        var path = Path(board);
        int n = Side(board.Variant), variant = board.Variant;
        var played = Played(board).ToHashSet();
        int[]? start = path.Count > 0 ? path.Select(c => Place(c, variant)).ToArray() : null;
        var options = FindWords(LettersOn(board), n, MinLetters(variant), start)
            .Where(kv => !played.Contains(kv.Key) && Knows(kv.Key, difficulty))
            .Select(kv => (Word: kv.Key, Path: kv.Value.Select(p => CellAt(p, variant)).ToArray()))
            .ToList();
        if (options.Count == 0) return Encode(path.Count > 0 ? ClearFrom : PassFrom, TurnCell);
        var ranked = options.OrderByDescending(o => Points(o.Word)).ThenByDescending(o => o.Word.Length).ToList();
        var pick = difficulty switch
        {
            Difficulty.Hard => ranked[0],
            Difficulty.Medium => ranked[_random.Next(Math.Max(1, (ranked.Count + 1) / 2))],
            _ => options[_random.Next(options.Count)],
        };
        return pick.Path.Length == path.Count ? Encode(PlayFrom, TurnCell) : Encode(-1, pick.Path[path.Count]);
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int mine = PointsOf(board, maximizer);
        int best = PlayerTurns.InPlay(PlayersIn(board)).Where(p => p != maximizer).Select(p => PointsOf(board, p)).DefaultIfEmpty(0).Max();
        return mine - best;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Prompts and notation ────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove) => DescribePhase(board, toMove, p => p.ToString());

    public string? DescribePhase(Board board, Player toMove, Func<Player, string> name)
    {
        if (!CanAct(board, toMove)) return null;
        if (!Dealt(board)) return "Shake the letters into the grid.";
        int left = TurnsEach - TurnsTaken(board, toMove);
        string turns = left == 1 ? "Your last turn." : $"{left} turns left.";
        string word = Traced(board).ToUpperInvariant();
        if (word.Length == 0)
            return $"Trace a word of {MinLetters(board.Variant)} letters or more through letters that touch, then play it. {turns}";
        if (WasPlayed(board, word.ToLowerInvariant())) return $"{word} has been played already. Keep going, go back a letter or clear. {turns}";
        if (word.Length < MinLetters(board.Variant)) return $"{word}: keep going. {turns}";
        return $"{word}: play it, or keep going. A word not in the list scores nothing and loses the turn. {turns}";
    }

    public string? DescribeResult(Board board, Func<Player, string> name) =>
        "Points: " + string.Join(", ", PlayerTurns.InPlay(PlayersIn(board)).OrderByDescending(p => PointsOf(board, p)).Select(p => $"{name(p)} {PointsOf(board, p)}"));

    /// <summary>"Shook the letters", "C", "CA", "Played CAT: 1 point", "Tried CTA: not a word", "Passed", "Cleared".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (IsDeal(from)) return "Shook the letters";
        if (from == PassFrom) return "Passed";
        if (from == ClearFrom) return "Cleared the word";
        if (from == PlayFrom)
        {
            string word = Traced(before).ToUpperInvariant();
            return after.GetPiece(LastCell) == PieceType.Mark
                ? $"Played {word}: {after.GetCount(LastCell) - 1} {(after.GetCount(LastCell) == 2 ? "point" : "points")}"
                : $"Tried {word}: not a word";
        }
        if (from == -1 && IsGrid(to, before.Variant)) return Traced(after) is { Length: > 0 } w ? w.ToUpperInvariant() : "Cleared the word";
        return null;
    }
}
