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
/// Variants 2 and 3 are the classic round on the same two grids: everyone has three minutes with the same
/// letters and writes down as many words as they can; then the lists are compared, and a word two players
/// found scores for neither. On one screen the players take their three minutes one after another, each
/// with the others' lists (and, before they start, the letters) hidden, which comes to the same thing. The dice then belong to the
/// player whose round it is, face down (<see cref="PieceType.King"/>) until it starts; the time running out is a move
/// (<see cref="StopFrom"/>), as is a computer's whole list (<see cref="ListFrom"/> + 1,000 × level + a seed).
/// The words are kept in <see cref="WordSlots"/>, each count being (place in the list + 1) × 16 + who found it, a bit a player.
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
public sealed class LetterMazeRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions, ITimedRounds
{
    public GameType Type => GameType.LetterMaze;

    public const int Size = 16, StateRow = 6, WordRow = 7, PointsRow = 8, TurnsRow = 9, PlayedRow = 10;
    public const int TurnCell = StateRow * Size, DealCell = TurnCell + 1, PassesCell = TurnCell + 2, LastCell = TurnCell + 3;
    public const int DealFrom = 100_000, Seeds = 100_000, PlayFrom = 90_000, PassFrom = 90_001, ClearFrom = 90_002;
    public const int StartFrom = 90_003, StopFrom = 90_004, ListFrom = 60_000, ListSeeds = 1_000, RoundSeconds = 180;
    public const int TurnsEach = 10, QuLetter = 17;
    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly IReadOnlyList<string> Variants = ["4 × 4, words of 3 letters or more", "5 × 5, words of 4 letters or more",
        "Three-minute round, 4 × 4", "Three-minute round, 5 × 5"];

    private readonly Random _random;

    public LetterMazeRules() : this(new Random()) { }
    public LetterMazeRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    private static int PlayersIn(Board board) => Math.Clamp(board.Players, 2, 4);
    public static int Side(int variant) => variant % 2 == 1 ? 5 : 4;
    public static int MinLetters(int variant) => variant % 2 == 1 ? 4 : 3;
    public static bool IsTimed(Board board) => board.Variant >= 2;

    // ── Cells ───────────────────────────────────────────────────────

    public static IEnumerable<int> Grid(int variant)
    {
        int n = Side(variant);
        for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++) yield return r * Size + c;
    }

    public static bool IsGrid(int cell, int variant) => cell >= 0 && cell / Size < Side(variant) && cell % Size < Side(variant);
    public static bool IsDieCell(int cell) => cell < 5 * Size && cell % Size < 5;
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

    // ── The timed round ─────────────────────────────────────────────

    /// <summary>Where the timed round's words are kept: out of sight, 108 of them.</summary>
    private static readonly int[] WordSlots = [.. Enumerable.Range(TurnsRow * Size + 4, 12), .. Enumerable.Range(PlayedRow * Size, (Size - PlayedRow) * Size)];

    /// <summary>Whether the player to act is in the middle of their three minutes.</summary>
    public static bool RoundRunning(Board board) => IsTimed(board) && Dealt(board) && ToAct(board) != Player.None && board.GetPiece(0) != PieceType.King;

    /// <summary>Every word written down in a timed round, and who found it.</summary>
    public static IEnumerable<(string Word, IReadOnlyList<Player> By)> Lists(Board board) =>
        WordSlots.Select(board.GetCount).Where(n => n > 0)
            .Select(n => (WordList.At(n / 16 - 1), (IReadOnlyList<Player>)PlayerTurns.InPlay(PlayersIn(board)).Where(p => (n >> ((int)p - 1) & 1) == 1).ToList()));

    /// <summary>The words <paramref name="p"/> has written down, in a timed round.</summary>
    public static IEnumerable<string> ListOf(Board board, Player p) => Lists(board).Where(w => w.By.Contains(p)).Select(w => w.Word);

    /// <summary>Writes a word on a player's list. False when the sheet is full.</summary>
    private static bool WriteDown(Board board, string word, Player p)
    {
        int index = WordList.IndexOf(word, british: true) + 1, bit = 1 << ((int)p - 1);
        int slot = Array.Find(WordSlots, s => board.GetCount(s) / 16 == index && board.GetCount(s) > 0);
        if (slot == 0) slot = Array.Find(WordSlots, s => board.GetCount(s) == 0);
        if (slot == 0) return false;
        board.SetCount(slot, index * 16 + (board.GetCount(slot) & 15 | bit));
        return true;
    }

    public TimedRound? RoundNow(Board board) => RoundRunning(board) && !Over(board)
        ? new TimedRound($"{string.Join(',', Grid(board.Variant).Select(c => LetterAt(board, c)))}|{(int)ToAct(board)}", ToAct(board), RoundSeconds, StopFrom, TurnCell)
        : null;

    /// <summary>The words a computer finds in three minutes: about 7, 15 and 28 by level, Hard's best among them.</summary>
    public static List<string> ComputerList(Board board, Difficulty level, int seed)
    {
        var rng = new Random(seed);
        var known = FindWords(LettersOn(board), Side(board.Variant), MinLetters(board.Variant)).Keys.Where(w => Knows(w, level)).Order(StringComparer.Ordinal).ToList();
        int wanted = level switch { Difficulty.Easy => 6 + rng.Next(4), Difficulty.Medium => 12 + rng.Next(7), _ => 25 + rng.Next(8) };
        var best = level == Difficulty.Hard ? known.OrderByDescending(Points).ThenBy(w => w, StringComparer.Ordinal).Take(6).ToList() : [];
        return [.. best, .. known.Except(best).OrderBy(_ => rng.Next()).Take(wanted - best.Count)];
    }

    private static void TurnDice(Board board, Player owner, PieceType piece)
    {
        foreach (int c in Grid(board.Variant))
        {
            int letter = LetterAt(board, c);
            board.MakeMove(c, owner, piece);
            board.SetCount(c, letter);
        }
    }

    /// <summary>The player's three minutes are over: the dice go face down for the next, or the lists are compared.</summary>
    private static void EndRound(Board board, Player player)
    {
        board.SetCount(TurnsCell(player), 1);
        board.UndoMove(LastCell);
        board.SetCount(LastCell, 0);
        if (Over(board))
        {
            foreach (var (word, by) in Lists(board))
                if (by.Count == 1) board.SetCount(PointsCell(by[0]), PointsOf(board, by[0]) + Points(word));
            TurnDice(board, Player.None, PieceType.Pawn);
            board.MakeMove(TurnCell, Player.None, PieceType.None);
            return;
        }
        var next = player.Next(PlayersIn(board));
        TurnDice(board, next, PieceType.King);
        board.MakeMove(TurnCell, next, PieceType.Pawn);
    }

    public static IEnumerable<string> Played(Board board)
    {
        if (IsTimed(board))
        {
            foreach (var (word, _) in Lists(board)) yield return word;
            yield break;
        }
        for (int i = PlayedRow * Size; i < Size * Size; i++)
            if (board.GetCount(i) > 0) yield return WordList.At(board.GetCount(i) - 1);
    }

    public static bool WasPlayed(Board board, string word)
    {
        if (IsTimed(board)) return ListOf(board, ToAct(board)).Contains(word); // each list is its own
        int index = WordList.IndexOf(word, british: true);
        if (index < 0) return false;
        for (int i = PlayedRow * Size; i < Size * Size; i++)
            if (board.GetCount(i) == index + 1) return true;
        return false;
    }

    /// <summary>Points for a word: 3–4 letters 1, 5 letters 2, 6 letters 3, 7 letters 5, 8 or more 11.</summary>
    public static int Points(string word) => word.Length switch { <= 4 => 1, 5 => 2, 6 => 3, 7 => 5, _ => 11 };

    /// <summary>Whether <paramref name="word"/> could be played now: long enough, in the list and not yet played.</summary>
    public static bool CanPlay(Board board, string word) => word.Length >= MinLetters(board.Variant) && WordList.Contains(word, british: true) && !WasPlayed(board, word);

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
        IsTimed(board) ? PlayerTurns.InPlay(PlayersIn(board)).All(p => TurnsTaken(board, p) > 0)
        : Dealt(board) && (board.GetCount(PassesCell) >= PlayersIn(board) || PlayerTurns.InPlay(PlayersIn(board)).All(p => TurnsTaken(board, p) >= TurnsEach));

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
        if (IsTimed(board))
        {
            if (from >= ListFrom && from < ListFrom + 3 * ListSeeds) return [TurnCell];
            if (!RoundRunning(board)) return from == StartFrom || from == -1 ? [TurnCell] : []; // -1 too, so the engine sees there is a move to make
            if (from == StopFrom) return [TurnCell];
            if (from == PassFrom) return [];
        }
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
        if (IsDeal(from))
        {
            Shake(board, from - DealFrom);
            if (IsTimed(board)) TurnDice(board, player, PieceType.King);
            return;
        }
        if (from == StartFrom || (IsTimed(board) && !RoundRunning(board) && from == -1)) { TurnDice(board, player, PieceType.Pawn); return; }
        if (from == StopFrom) { EndRound(board, player); return; }
        if (from >= ListFrom && from < ListFrom + 3 * ListSeeds)
        {
            foreach (string found in ComputerList(board, (Difficulty)((from - ListFrom) / ListSeeds), (from - ListFrom) % ListSeeds)) WriteDown(board, found, player);
            EndRound(board, player);
            return;
        }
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
                int letter = LetterAt(board, to);
                board.MakeMove(to, IsTimed(board) ? player : Player.None, PieceType.Hit);
                board.SetCount(to, letter + 100 * (path.Count + 1));
            }
            return;
        }
        if (from == ClearFrom) { foreach (int c in path) Release(board, c); return; }

        // Play or pass: the turn is used either way.
        string word = WordOf(board, path);
        foreach (int c in path) Release(board, c);
        if (IsTimed(board))
        {
            // Written down if it's a word; if not, nothing is lost but the time.
            bool written = WordList.Contains(word, british: true) && WriteDown(board, word, player);
            board.MakeMove(LastCell, player, written ? PieceType.Mark : PieceType.Hit);
            board.SetCount(LastCell, written ? Points(word) + 1 : 0);
            return;
        }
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
            int index = WordList.IndexOf(word, british: true);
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
        board.MakeMove(cell, IsTimed(board) ? ToAct(board) : Player.None, PieceType.Pawn);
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
        bool big = n == 5;
        int minVowels = big ? 7 : 5, maxVowels = big ? 10 : 7, wanted = big ? 70 : 45;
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
            // Without the British spellings, which came later: a seed must go on giving the same letters.
            int count = FindWords(letters, n, MinLetters(variant), british: false).Count;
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
    public static Dictionary<string, int[]> FindWords(int[] letters, int n, int minLetters, int[]? start = null, bool british = true)
    {
        var found = new Dictionary<string, int[]>();
        var path = new List<int>();
        var used = new bool[letters.Length];
        string Spell(int place) => Lower(letters[place]);

        void Walk(int place, string prefix)
        {
            string word = prefix + Spell(place);
            if (!WordList.IsPrefix(word, british)) return;
            used[place] = true; path.Add(place);
            if (word.Length >= minLetters && !found.ContainsKey(word) && WordList.Contains(word, british)) found[word] = path.ToArray();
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
        if (IsTimed(board) && !RoundRunning(board)) return [new GameAction("⏳ Start your three minutes", StartFrom, TurnCell, Primary: true)];
        var actions = new List<GameAction>();
        string word = Traced(board);
        if (GetValidDestinations(board, PlayFrom, player).Count > 0) actions.Add(new GameAction($"✔ {(IsTimed(board) ? "Write down" : "Play")} {word.ToUpperInvariant()}", PlayFrom, TurnCell, Primary: true));
        if (word.Length > 0) actions.Add(new GameAction("✖ Clear", ClearFrom, TurnCell));
        actions.Add(IsTimed(board) ? new GameAction("Finish early", StopFrom, TurnCell) : new GameAction("Pass", PassFrom, TurnCell));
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
        if (IsTimed(board)) return Encode(ListFrom + (int)difficulty * ListSeeds + _random.Next(ListSeeds), TurnCell);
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
        if (IsTimed(board))
        {
            if (!RoundRunning(board)) return $"{name(toMove)}: three minutes to write down every word you can find. Nobody else should look.";
            string soFar = Traced(board).ToUpperInvariant();
            if (soFar.Length > 0) return WasPlayed(board, soFar.ToLowerInvariant()) ? $"{soFar} is on your list already." : $"{soFar}…";
            return board.GetPiece(LastCell) == PieceType.Hit ? "That isn't in the word list. Trace another." : $"Trace words of {MinLetters(board.Variant)} letters or more and write them down.";
        }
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
        if (from == StartFrom) return "Turned the timer";
        if (from == StopFrom) return "Put the pencil down";
        if (IsTimed(before) && !IsDeal(from))
        {
            // The move list is open to everyone, so it never names a word until the lists are compared.
            if (from >= ListFrom && from < ListFrom + 3 * ListSeeds) return $"Wrote down {Counted.Of(ListOf(after, mover).Count(), "word")}";
            return from == PlayFrom ? after.GetPiece(LastCell) == PieceType.Mark ? "Wrote down a word" : "Tried something that isn't a word" : from == ClearFrom ? "Cleared the word" : "Traced a letter";
        }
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
