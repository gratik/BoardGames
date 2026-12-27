using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Wordweave: a crossword game with letter tiles for 2 to 4, in the manner of Scrabble, with a board, letter
/// values and a mix of letters of its own.
/// <para>
/// 30×30 grid. Rows and columns 0 to 14: the board. Row 15: the racks, seven cells a player. Row 16: the points,
/// then whether tiles are being swapped, passes in a row, how many tiles are drawn and which of the letters that
/// fit the blanks stand for. Rows 18 to 21: the bag (secret). A letter is 1–26 and a blank 27; on the board a
/// blank is its letter + 50, and a tile laid this turn has + 100, as has one picked to be swapped.
/// </para>
/// <para>
/// With challenges any letters may be laid. The last lay then waits in row 22 (its squares, points and owner) and its
/// owner draws only once the next player has gone on without challenging it. Where anyone may challenge, the others are
/// asked before the next player; the same row then holds who that is, the turns each player still has to miss and who
/// has just missed one.
/// </para>
/// </summary>
public sealed class WordweaveRules(Random random) : TableGame(random)
{
    public WordweaveRules() : this(new Random()) { }

    public const int Size = 30, N = WordweaveSearch.N, HandSize = 7, Tiles = 100, Blank = 27, AsBlank = 50, Fresh = 100, AllTilesBonus = 40;
    public const int Hands = 15 * Size, Points = 16 * Size, SwapCell = Points + 5, PassCell = Points + 6, DrawnCell = Points + 7, PickCell = Points + 8, Bag = 18 * Size;
    public const int DoneFrom = 200_000, BackFrom = 200_001, SwapFrom = 200_002, PassFrom = 200_003, PickFrom = 200_004, ThrowFrom = 10_000, ThrowSeeds = 80_000;
    /// <summary>The next player's answer to a lay, and the letters a blank may be told to be.</summary>
    public const int ChallengeFrom = 200_010, StandFrom = 200_011, LetterFrom = 200_030;
    private const int Laid = 22 * Size, LaidScore = Laid + 7, LaidBy = Laid + 8, LaidPasses = Laid + 9, NextUp = Laid + 10, Missing = Laid + 11, JustMissed = Laid + 15;

    public static readonly string[] Variants = ["Only right words can be laid", "Any word can be laid, and challenged", "Any word can be laid, and anyone may challenge"];
    public static bool MayChallenge(Board board) => board.Variant >= 1;
    private static bool AnyoneMayChallenge(Board board) => board.Variant == 2;

    public static int Middle => Cell(N / 2, N / 2);

    public static readonly int[] PlayerCounts = [2, 3, 4];
    //                                              a  b  c  d  e   f  g  h  i  j  k  l  m  n  o  p  q   r  s  t  u  v  w  x  y  z  blank
    public static readonly int[] HowMany =         [8, 2, 3, 4, 10, 2, 3, 3, 8, 1, 1, 5, 3, 6, 7, 3, 1,  6, 5, 6, 4, 1, 2, 1, 2, 1, 2];
    public static readonly int[] Values =          [1, 4, 3, 2, 1,  4, 2, 3, 1, 9, 6, 1, 3, 1, 1, 3, 10, 1, 1, 1, 2, 6, 4, 8, 4, 9, 0];

    public override GameType Type => GameType.Wordweave;
    protected override int GridSize => Size;
    protected override string DealLabel => "Take the letters";

    // ── Reading the board ───────────────────────────────────────────

    public static int Cell(int row, int col) => row * Size + col;
    public static bool OnBoard(int cell) => cell >= 0 && cell / Size < N && cell % Size < N;
    public static int HandCell(Player p, int k) => Hands + ((int)p - 1) * HandSize + k;
    public static bool IsHand(int cell) => cell >= Hands && cell < Hands + 4 * HandSize;
    public static int InBag(Board board) => Tiles - board.GetCount(DrawnCell);
    private static bool Swapping(Board board) => board.GetCount(SwapCell) == 1;
    private static IEnumerable<int> HandCells(Board board, Player p) => Enumerable.Range(0, HandSize).Select(k => HandCell(p, k)).Where(c => board.GetCount(c) > 0);
    private static List<int> FreshCells(Board board) => [.. Enumerable.Range(0, N * N).Select(i => Cell(i / N, i % N)).Where(c => board.GetCount(c) > Fresh)];

    /// <summary>What a square multiplies: the letter on it, and the whole word. The same in all four quarters and across the diagonal.</summary>
    public static (int Letter, int Word) Premium(int cell)
    {
        int a = Math.Abs(cell / Size - N / 2), b = Math.Abs(cell % Size - N / 2);
        return (Math.Max(a, b), Math.Min(a, b)) switch
        {
            (7, 4) => (1, 3),
            (0, 0) or (4, 0) or (6, 6) or (3, 3) => (1, 2),
            (5, 1) or (4, 4) => (3, 1),
            (7, 0) or (2, 1) or (6, 3) or (7, 7) => (2, 1),
            _ => (1, 1)
        };
    }

    // ── What the tiles laid this turn make ──────────────────────────

    /// <summary>One way to read the tiles laid: the letters of the blanks, the words and the points.</summary>
    private sealed record Reading(int[] Blanks, List<string> Words, int Score);

    /// <summary>Every reading that makes only words, or the reason there is none.</summary>
    private static (List<Reading> Good, string? Trouble) Read(Board board)
    {
        var fresh = FreshCells(board);
        if (fresh.Count == 0) return ([], null);
        bool across = fresh.All(c => c / Size == fresh[0] / Size), down = fresh.All(c => c % Size == fresh[0] % Size);
        if (!across && !down) return ([], "All your tiles must be in one line.");
        int step = across && fresh.Count > 1 ? 1 : fresh.Count > 1 ? Size : 0;
        if (step > 0) for (int c = fresh[0]; c <= fresh[^1]; c += step) if (board.GetCount(c) == 0) return ([], "There mustn't be a gap in the word.");
        bool first = !Enumerable.Range(0, N * N).Select(i => Cell(i / N, i % N)).Any(c => board.GetCount(c) is > 0 and < Fresh);
        if (first && !fresh.Contains(Middle)) return ([], "The first word must cover the square in the middle.");
        if (first && fresh.Count == 1) return ([], "The first word needs at least two letters.");
        if (!first && !fresh.Any(c => new[] { 1, -1, Size, -Size }.Any(d => OnBoard(c + d) && board.GetCount(c + d) is > 0 and < Fresh)))
            return ([], "The word must join the ones on the board.");

        var lines = LinesThrough(board, fresh);
        var blanks = fresh.Where(c => board.GetCount(c) == Fresh + Blank).ToList();
        int score = fresh.Count == HandSize ? AllTilesBonus : 0;
        foreach (var line in lines)
        {
            int sum = 0, times = 1;
            foreach (int c in line)
            {
                int n = board.GetCount(c);
                var (lm, wm) = n > Fresh ? Premium(c) : (1, 1);
                times *= wm;
                sum += (n > Fresh ? Values[n - Fresh - 1] : n > AsBlank ? 0 : Values[n - 1]) * lm;
            }
            score += sum * times;
        }

        if (MayChallenge(board))
        {
            int[] said = SaidLetters(board, blanks.Count);
            if (said.Contains(-1)) return ([], "Say which letter the blank stands for.");
            return ([new Reading(said, [.. lines.Select(l => string.Concat(l.Select(c => board.GetCount(c) == Fresh + Blank ? (char)('a' + said[blanks.IndexOf(c)]) : LetterOn(board, c))))], score)], null);
        }

        var good = new List<Reading>();
        string? bad = null;
        for (int pick = 0; pick < (int)Math.Pow(26, blanks.Count); pick++)
        {
            int[] letters = [.. blanks.Select((_, k) => k == 0 ? pick % 26 : pick / 26)];
            char LetterAt(int c) => board.GetCount(c) is var n && n == Fresh + Blank ? (char)('a' + letters[blanks.IndexOf(c)]) : (char)('a' + n % 50 - 1);
            var words = lines.Select(l => string.Concat(l.Select(LetterAt))).ToList();
            var wrong = words.FirstOrDefault(w => !WordweaveSearch.IsWord(w));
            if (wrong is null) good.Add(new Reading(letters, words, score)); else if (blanks.Count == 0) bad = $"{wrong.ToUpperInvariant()} isn't in the word list.";
        }
        return (good, good.Count > 0 ? null : bad ?? "No letter for the blank makes a word here.");
    }

    /// <summary>The lines of two or more letters that go through these squares.</summary>
    private static List<List<int>> LinesThrough(Board board, IEnumerable<int> cells)
    {
        var lines = new List<List<int>>();
        foreach (int c in cells)
            foreach (int d in new[] { 1, Size })
            {
                int a = c, b = c;
                while (OnBoard(a - d) && board.GetCount(a - d) > 0) a -= d;
                while (OnBoard(b + d) && board.GetCount(b + d) > 0) b += d;
                if (a != b && !lines.Any(l => l[0] == a && l[1] == a + d)) lines.Add([.. Enumerable.Range(0, (b - a) / d + 1).Select(k => a + k * d)]);
            }
        return lines;
    }

    private static char LetterOn(Board board, int cell) => (char)('a' + board.GetCount(cell) % 50 - 1);

    // ── Challenges ──────────────────────────────────────────────────

    /// <summary>What the player has said each blank stands for: 0–25, or −1 when not yet said.</summary>
    private static int[] SaidLetters(Board board, int blanks) => [.. new[] { board.GetCount(PickCell) % 27 - 1, board.GetCount(PickCell) / 27 - 1 }.Take(blanks)];
    private static int BlanksLaid(Board board) => FreshCells(board).Count(c => board.GetCount(c) == Fresh + Blank);

    /// <summary>Whose word waits to be challenged or let stand; none without one.</summary>
    public static Player Waiting(Board board) => (Player)board.GetCount(LaidBy);
    private static List<int> LaidCells(Board board) => [.. Enumerable.Range(0, HandSize).Select(k => board.GetCount(Laid + k) - 1).Where(c => c >= 0)];
    private static List<string> LaidWords(Board board) => [.. LinesThrough(board, LaidCells(board)).Select(l => string.Concat(l.Select(c => LetterOn(board, c)))).OrderByDescending(w => w.Length)];
    /// <summary>Whether the word waiting would end the game: its owner has no letters left, and nor has the bag.</summary>
    private static bool WouldEnd(Board board) => Waiting(board) != Player.None && InBag(board) == 0 && !HandCells(board, Waiting(board)).Any();
    /// <summary>What the bag will hold once the owner of the waiting word has drawn.</summary>
    private static int LeftInBag(Board board) => Math.Max(0, InBag(board) - (Waiting(board) == Player.None ? 0 : HandSize - HandCells(board, Waiting(board)).Count()));

    private static void ClearLaid(Board board) { for (int k = 0; k <= NextUp - Laid; k++) board.SetCount(Laid + k, 0); }

    /// <summary>Whether this player is only asked about the word waiting, and doesn't have the turn after it.</summary>
    private static bool IsAsked(Board board, Player player) => AnyoneMayChallenge(board) && Waiting(board) != Player.None && (int)player != board.GetCount(NextUp);

    /// <summary>Who answers after this player: the others in turn order, then the one whose turn is next.</summary>
    private Player AskedAfter(Board board, Player player)
    {
        do player = After(board, player); while (player == Waiting(board) && (int)player != board.GetCount(NextUp));
        return player;
    }

    /// <summary>The turn goes on, past anyone who has to miss one.</summary>
    private void PassOn(Board board, Player from)
    {
        var next = After(board, from);
        int missed = 0;
        for (; board.GetCount(Missing + (int)next - 1) is var owed and > 0; next = After(board, next))
        {
            board.SetCount(Missing + (int)next - 1, owed - 1);
            missed |= 1 << (int)next;
        }
        board.SetCount(JustMissed, missed);
        SetTurn(board, next);
    }

    /// <summary>The word stands: its owner draws. True when that ends the game.</summary>
    private bool LetStand(Board board)
    {
        var owner = Waiting(board);
        ClearLaid(board);
        Draw(board, owner);
        if (HandCells(board, owner).Any()) return false;
        Settle(board, owner);
        return true;
    }

    private void Challenge(Board board, Player player)
    {
        bool asked = IsAsked(board, player);
        var next = (Player)board.GetCount(NextUp);
        if (LaidWords(board).All(WordweaveSearch.IsWord))
        {
            // A right word: the challenger loses the turn, or the next one if it isn't their turn.
            if (LetStand(board)) return;
            if (asked)
            {
                board.SetCount(Missing + (int)player - 1, board.GetCount(Missing + (int)player - 1) + 1);
                SetTurn(board, next);
                return;
            }
            board.SetCount(PassCell, 1);
            PassOn(board, player);
            return;
        }
        var owner = Waiting(board);
        board.SetCount(PointsOf(owner), ScoreOf(board, owner) - board.GetCount(LaidScore));
        foreach (int c in LaidCells(board))
        {
            int n = board.GetCount(c);
            Set(board, Enumerable.Range(0, HandSize).Select(k => HandCell(owner, k)).First(h => board.GetCount(h) == 0), owner, PieceType.Mark, n > AsBlank ? Blank : n);
            board.UndoMove(c);
        }
        board.SetCount(PassCell, board.GetCount(LaidPasses) + 1);
        ClearLaid(board);
        if (board.GetCount(PassCell) >= 2 * PlayersIn(board)) Settle(board, Player.None);
        else if (asked) SetTurn(board, next);
    }

    private static Reading Picked(Board board, List<Reading> good) => good[board.GetCount(PickCell) % good.Count];

    // ── The deal and the moves ──────────────────────────────────────

    protected override void LayOut(Board board)
    {
        foreach (var p in Everyone(board)) Set(board, Points + (int)p - 1, p, PieceType.King, 0);
    }

    protected override void Deal(Board board, Random rng)
    {
        int[] bag = [.. HowMany.SelectMany((n, k) => Enumerable.Repeat(k + 1, n))];
        int[] order = Shuffled(Tiles, rng);
        for (int k = 0; k < Tiles; k++) board.SetCount(Bag + k, bag[order[k]]);
        foreach (var p in Everyone(board)) Draw(board, p);
        SetTurn(board, (Player)(1 + rng.Next(PlayersIn(board))));
    }

    private static void Draw(Board board, Player p)
    {
        for (int k = 0; k < HandSize; k++)
        {
            int drawn = board.GetCount(DrawnCell);
            if (drawn >= Tiles) return;
            if (board.GetCount(HandCell(p, k)) > 0) continue;
            Set(board, HandCell(p, k), p, PieceType.Mark, board.GetCount(Bag + drawn));
            board.SetCount(DrawnCell, drawn + 1);
        }
    }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        if (WouldEnd(board) || IsAsked(board, player)) return;
        if (Swapping(board)) { foreach (int h in HandCells(board, player)) into.Add((-1, h)); return; }
        var free = Enumerable.Range(0, N * N).Select(i => Cell(i / N, i % N)).Where(c => board.GetCount(c) == 0).ToList();
        foreach (int h in HandCells(board, player)) foreach (int c in free) into.Add((h, c));
        int home = Enumerable.Range(0, HandSize).Select(k => HandCell(player, k)).FirstOrDefault(c => board.GetCount(c) == 0, -1);
        foreach (int f in FreshCells(board))
        {
            into.Add((f, home));
            foreach (int c in free) into.Add((f, c));
        }
    }

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        if (Swapping(board))
        {
            int picked = HandCells(board, player).Count(h => board.GetCount(h) > Fresh);
            if (picked > 0) yield return new GameAction($"Swap {(picked == 1 ? "this letter" : $"these {picked}")}", ThrowFrom + Random.Next(ThrowSeeds), 0, Primary: true);
            yield return new GameAction("Never mind", BackFrom, 0);
            yield break;
        }
        if (Waiting(board) != Player.None)
        {
            yield return new GameAction($"Challenge {string.Join(", ", LaidWords(board).Select(w => w.ToUpperInvariant()))}", ChallengeFrom, 0);
            if (WouldEnd(board) || IsAsked(board, player)) { yield return new GameAction("Let it stand", StandFrom, 0, Primary: true); yield break; }
        }
        var (good, _) = Read(board);
        if (MayChallenge(board) && BlanksLaid(board) is > 0 and var blanks)
        {
            var said = SaidLetters(board, blanks);
            int next = Array.IndexOf(said, -1);
            if (next >= 0) for (int l = 0; l < 26; l++) yield return new GameAction($"{(char)('A' + l)}", LetterFrom + l, 0);
            else yield return new GameAction($"Blank is {string.Join(" and ", said.Select(b => (char)('A' + b)))}: change", PickFrom, 0);
        }
        if (good.Count > 0)
        {
            var now = Picked(board, good);
            yield return new GameAction($"Play {string.Join(", ", now.Words.OrderByDescending(w => w.Length).Select(w => w.ToUpperInvariant()))}: {PointsWord(now.Score)}", DoneFrom, 0, Primary: true);
            if (good.Count > 1) yield return new GameAction($"Blank is {string.Join(" and ", now.Blanks.Select(b => (char)('A' + b)))}: change", PickFrom, 0);
        }
        if (FreshCells(board).Count > 0) yield return new GameAction("Take them back", BackFrom, 0);
        else
        {
            if (LeftInBag(board) >= HandSize) yield return new GameAction("Swap letters", SwapFrom, 0);
            yield return new GameAction("Pass", PassFrom, 0);
        }
    }

    protected override bool AllowsHidden(Board board, Player player, int from, int to) => to == 0 && Swapping(board)
        && from >= ThrowFrom && from < ThrowFrom + ThrowSeeds && HandCells(board, player).Any(h => board.GetCount(h) > Fresh);

    protected override void Play(Board board, int from, int to, Player player)
    {
        if (from == ChallengeFrom) { Challenge(board, player); return; }
        if (IsAsked(board, player))
        {
            var then = AskedAfter(board, player);
            // Everyone else missed a turn, so the word's owner is up again.
            if (then == Waiting(board) && LetStand(board)) return;
            SetTurn(board, then);
            return;
        }
        // Anything else lets the last word stand.
        if (Waiting(board) != Player.None && LetStand(board)) return;
        if (from == -1) { board.SetCount(to, (board.GetCount(to) + Fresh) % (2 * Fresh)); return; }
        if (IsHand(from) || OnBoard(from))
        {
            int tile = board.GetCount(from) % Fresh;
            board.UndoMove(from);
            Set(board, to, IsHand(to) ? player : Player.None, PieceType.Mark, tile + (IsHand(to) ? 0 : Fresh));
            board.SetCount(PickCell, 0);
            return;
        }
        switch (from)
        {
            case >= LetterFrom and < LetterFrom + 26:
                int told = board.GetCount(PickCell);
                board.SetCount(PickCell, told + (from - LetterFrom + 1) * (told == 0 ? 1 : 27));
                return;
            case PickFrom when MayChallenge(board): board.SetCount(PickCell, 0); return;
            case PickFrom: board.SetCount(PickCell, (board.GetCount(PickCell) + 1) % Read(board).Good.Count); return;
            case SwapFrom: board.SetCount(SwapCell, 1); return;
            case BackFrom:
                board.SetCount(SwapCell, 0);
                foreach (int h in HandCells(board, player)) board.SetCount(h, board.GetCount(h) % Fresh);
                foreach (int c in FreshCells(board))
                {
                    Set(board, Enumerable.Range(0, HandSize).Select(k => HandCell(player, k)).First(h => board.GetCount(h) == 0), player, PieceType.Mark, board.GetCount(c) % Fresh);
                    board.UndoMove(c);
                }
                return;
            case DoneFrom:
                var now = Picked(board, Read(board).Good);
                int blank = 0;
                var laid = FreshCells(board);
                foreach (int c in FreshCells(board)) board.SetCount(c, board.GetCount(c) == Fresh + Blank ? AsBlank + now.Blanks[blank++] + 1 : board.GetCount(c) - Fresh);
                board.SetCount(PointsOf(player), ScoreOf(board, player) + now.Score);
                int passes = board.GetCount(PassCell);
                board.SetCount(PassCell, 0);
                board.SetCount(PickCell, 0);
                if (MayChallenge(board))
                {
                    for (int k = 0; k < laid.Count; k++) board.SetCount(Laid + k, laid[k] + 1);
                    board.SetCount(LaidScore, now.Score);
                    board.SetCount(LaidBy, (int)player);
                    board.SetCount(LaidPasses, passes);
                    if (!AnyoneMayChallenge(board)) break;
                    PassOn(board, player);
                    board.SetCount(NextUp, (int)ToAct(board));
                    SetTurn(board, AskedAfter(board, ToAct(board)));
                    return;
                }
                Draw(board, player);
                if (!HandCells(board, player).Any()) { Settle(board, player); return; }
                break;
            case PassFrom:
                board.SetCount(PassCell, board.GetCount(PassCell) + 1);
                if (board.GetCount(PassCell) >= 2 * PlayersIn(board)) { Settle(board, Player.None); return; }
                break;
            default: Throw(board, player, new Random(from)); break;
        }
        PassOn(board, player);
    }

    private static int PointsOf(Player p) => Points + (int)p - 1;

    /// <summary>Letters left on the racks count against their owners, and for whoever went out.</summary>
    private void Settle(Board board, Player wentOut)
    {
        int all = 0;
        foreach (var p in Everyone(board))
        {
            int left = HandCells(board, p).Sum(h => Values[board.GetCount(h) - 1]);
            all += left;
            board.SetCount(PointsOf(p), Math.Max(0, ScoreOf(board, p) - left));
        }
        if (wentOut != Player.None) board.SetCount(PointsOf(wentOut), ScoreOf(board, wentOut) + all);
        Finish(board);
    }

    /// <summary>Draws in place of the letters picked, then shuffles those back into the bag.</summary>
    private static void Throw(Board board, Player player, Random rng)
    {
        board.SetCount(SwapCell, 0);
        board.SetCount(PassCell, 0);
        var picked = HandCells(board, player).Where(h => board.GetCount(h) > Fresh).ToList();
        int drawn = board.GetCount(DrawnCell);
        var back = picked.Select(h => board.GetCount(h) - Fresh).ToList();
        for (int k = 0; k < picked.Count; k++) board.SetCount(picked[k], board.GetCount(Bag + drawn + k));
        var bag = Enumerable.Range(drawn + picked.Count, Tiles - drawn - picked.Count).Select(k => board.GetCount(Bag + k)).Concat(back).ToList();
        int[] order = Shuffled(bag.Count, rng);
        for (int k = 0; k < bag.Count; k++) board.SetCount(Bag + drawn + k, bag[order[k]]);
    }

    public override int ScoreOf(Board board, Player player) => IsValidBoard(board) ? board.GetCount(PointsOf(player)) : 0;

    // ── The computer ────────────────────────────────────────────────

    /// <summary>How many of each letter a player holds, and then of blanks.</summary>
    private static int[] RackOf(Board board, Player player)
    {
        var rack = new int[27];
        foreach (int h in HandCells(board, player)) rack[board.GetCount(h) - 1]++;
        return rack;
    }

    /// <summary>Every word this player could lay.</summary>
    public static List<WordweaveSearch.Lay> Lays(Board board, Player player, bool bluffing = false)
    {
        var grid = new int[N * N];
        var worthless = new bool[N * N];
        for (int i = 0; i < N * N; i++)
        {
            int n = board.GetCount(Cell(i / N, i % N));
            (grid[i], worthless[i]) = (n == 0 ? -1 : n % AsBlank - 1, n > AsBlank);
        }
        return WordweaveSearch.All(grid, worthless, RackOf(board, player), l => Values[l], i => Premium(Cell(i / N, i % N)), AllTilesBonus, bluffing);
    }

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        if (Swapping(board)) return Encode(BackFrom, 0);
        if (FreshCells(board).Count > 0) return Encode(BackFrom, 0);
        if (Waiting(board) != Player.None && Doubts(LaidWords(board), difficulty)) return Encode(ChallengeFrom, 0);
        if (WouldEnd(board) || IsAsked(board, player)) return Encode(StandFrom, 0);
        var lays = Lays(board, player);
        var rack = RackOf(board, player);
        // The easier levels don't know the long words, nor always see the best place.
        if (difficulty == Difficulty.Easy) lays = [.. lays.Where(l => l.Length <= 4)];
        else if (difficulty == Difficulty.Medium) lays = [.. lays.Where(l => l.Length <= 6)];
        bool bluff = MayChallenge(board) && Random.NextDouble() < difficulty switch { Difficulty.Easy => 0.15, Difficulty.Medium => 0.1, _ => 0.05 };
        if (bluff)
        {
            static string KeyOf(WordweaveSearch.Lay l) => string.Join(',', l.Tiles);
            var known = Lays(board, player).Select(KeyOf).ToHashSet();
            var made = Lays(board, player, bluffing: true).Where(l => !known.Contains(KeyOf(l))).OrderByDescending(l => l.Score).Take(5).ToList();
            if (made.Count > 0) lays = [made[Random.Next(made.Count)]];
        }
        if (lays.Count == 0)
        {
            if (LeftInBag(board) < HandSize) return Encode(PassFrom, 0);
            var clicks = new List<int> { Encode(SwapFrom, 0) };
            clicks.AddRange(HandCells(board, player).Where(h => board.GetCount(h) != Blank).Select(h => Encode(-1, h)));
            if (clicks.Count == 1) return Encode(PassFrom, 0);
            clicks.Add(Encode(ThrowFrom + Random.Next(ThrowSeeds), 0));
            return Plan(board, player, clicks);
        }
        var ranked = lays.OrderByDescending(l => l.Score + Random.NextDouble() * 0.1 + (difficulty is Difficulty.Easy or Difficulty.Medium ? 0 : Keep(rack, l, LeftInBag(board)))).ToList();
        var pick = difficulty switch
        {
            Difficulty.Easy => ranked[Random.Next(ranked.Count / 4, Math.Max(ranked.Count / 4 + 1, ranked.Count * 3 / 4))],
            Difficulty.Medium => ranked[Random.Next(Math.Max(1, Math.Min(12, ranked.Count / 8)))],
            _ => ranked[0]
        };
        var hand = HandCells(board, player).ToList();
        var steps = new List<int>();
        foreach (var (cell, letter, blank) in pick.Tiles)
        {
            int h = hand.First(x => board.GetCount(x) == (blank ? Blank : letter + 1));
            hand.Remove(h);
            steps.Add(Encode(h, Cell(cell / N, cell % N)));
        }
        if (MayChallenge(board)) steps.AddRange(pick.Tiles.Where(t => t.Blank).OrderBy(t => t.Cell).Select(t => Encode(LetterFrom + t.Letter, 0)));
        steps.Add(Encode(DoneFrom, 0));
        return Plan(board, player, steps);
    }

    /// <summary>Whether the computer challenges: the easier levels miss wrong words, and now and then doubt a right one.</summary>
    private bool Doubts(List<string> words, Difficulty difficulty)
    {
        bool wrong = !words.All(WordweaveSearch.IsWord);
        double chance = (difficulty, wrong) switch
        {
            (Difficulty.Easy, true) => 0.35, (Difficulty.Medium, true) => 0.65, (_, true) => 0.95,
            (Difficulty.Easy, _) => words[0].Length > 4 ? 0.05 : 0, (Difficulty.Medium, _) => words[0].Length > 6 ? 0.05 : 0, _ => 0
        };
        return Random.NextDouble() < chance;
    }

    /// <summary>What the letters kept are worth: blanks and an S are saved, doubles and a lopsided rack are not.</summary>
    private static double Keep(int[] rack, WordweaveSearch.Lay lay, int bag)
    {
        var left = (int[])rack.Clone();
        foreach (var (_, letter, blank) in lay.Tiles) left[blank ? 26 : letter]--;
        int count = left.Sum();
        if (bag == 0) return count == 0 ? 12 : -left.Select((n, k) => n * Values[k]).Sum() * 1.0;
        double v = left[26] * 20 + Math.Min(1, left['s' - 'a']) * 6 - left['q' - 'a'] * 6 - left['v' - 'a'] * 3 - left['w' - 'a'] * 2;
        int vowels = left[0] + left[4] + left[8] + left[14] + left[20];
        for (int k = 0; k < 26; k++) if (left[k] > 1) v -= (left[k] - 1) * (k == 4 ? 1 : 3);
        return v - Math.Abs(vowels - (count - left[26]) * 0.45) * 1.8;
    }

    // ── Words ───────────────────────────────────────────────────────

    private static string PointsWord(int n) => n == 1 ? "1 point" : $"{n} points";

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        if (Swapping(board)) return "Click the letters you want to swap. It uses up your turn.";
        string missed = IsAsked(board, player) ? "" : string.Concat(Everyone(board).Where(p => (board.GetCount(JustMissed) >> (int)p & 1) == 1).Select(p => $"{name(p)} misses a turn for a wrong challenge. "));
        if (Waiting(board) != Player.None)
            return $"{missed}{name(Waiting(board))} laid {string.Join(", ", LaidWords(board).Select(w => w.ToUpperInvariant()))}. Challenge it if you think it's wrong, or {(WouldEnd(board) || IsAsked(board, player) ? "let it stand" : "take your turn")}.";
        if (FreshCells(board).Count == 0) return $"{missed}Lay a word: click a letter, then a square. {InBag(board)} left in the bag.";
        return Read(board).Trouble ?? (MayChallenge(board) ? "Play it if you trust it: nobody has checked it." : "That works. Play it, or go on.");
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom && from < DealFrom + Seeds) return "Letters taken";
        if (from == DoneFrom && Read(before).Good is { Count: > 0 } good)
        {
            var now = Picked(before, good);
            return $"{string.Join(", ", now.Words.OrderByDescending(w => w.Length).Select(w => w.ToUpperInvariant()))}: {PointsWord(now.Score)}";
        }
        if (from == ChallengeFrom)
        {
            var wrong = LaidWords(before).Where(w => !WordweaveSearch.IsWord(w)).Select(w => w.ToUpperInvariant()).ToList();
            return wrong.Count > 0 ? $"Challenged: {string.Join(", ", wrong)} isn't a word, and is taken back" : $"Challenged, but it is a word: {(IsAsked(before, mover) ? "a turn will be missed" : "the turn is lost")}";
        }
        // Which letter was moved is for its owner alone until the word is played.
        return from switch { -1 => "Picked a letter to swap", BackFrom => "Took them back", SwapFrom => "Swapping…", PassFrom => "Pass", PickFrom => "Changed the blank", StandFrom => "Let it stand", >= LetterFrom and < LetterFrom + 26 => "Named the blank", >= ThrowFrom => "Swapped letters", _ => OnBoard(to) ? "Laid a letter" : "Took one back" };
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => 28;
    public override int Rows(int size) => 17;
    public override bool HidesInformation => true;
    public override bool MarksEveryChoice => false;
    public override bool IsPrivate(int cell, PieceType piece) => IsHand(cell);
    public override bool IsSecret(int cell) => cell >= Bag && cell < Bag + Tiles;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("✎", true);

    private static string LetterOf(int count) => count % Fresh == Blank ? "blank" : $"{(char)('A' + count % 50 - 1)}";

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (OnBoard(cell))
        {
            string at = $"row {cell / Size + 1}, column {cell % Size + 1}";
            if (count > 0) return $"{LetterOf(count)}, {at}{(count > Fresh ? ", laid this turn" : "")}";
            return Premium(cell) switch { (2, _) => $"Double letter, {at}", (3, _) => $"Triple letter, {at}", (_, 2) => $"Double word, {at}", (_, 3) => $"Triple word, {at}", _ => $"Empty, {at}" };
        }
        if (IsHand(cell)) return !visible ? "A letter on another rack" : count > 0 ? $"On your rack: {LetterOf(count)}{(count % Fresh == Blank ? "" : $", worth {Values[count % 50 - 1]}")}{(count > Fresh ? ", to be swapped" : "")}" : "";
        return cell >= Points && cell < Points + 4 && owner != Player.None ? PointsWord(count) : "";
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (OnBoard(cell))
            return count > 0 ? (count % Fresh == Blank ? "?" : LetterOf(count), "look-tile")
                : (Premium(cell) switch { (2, _) => "2L", (3, _) => "3L", (_, 2) => "2W", (_, 3) => "3W", _ => "" }, "");
        if (IsHand(cell)) return count == 0 ? ("", owner == Player.None ? "look-off" : "") : !visible ? ("?", LookOf(owner)) : (count % Fresh == Blank ? "?" : LetterOf(count), LookOf(owner));
        return cell >= Points && cell < Points + 4 && owner != Player.None ? ($"{count}", LookOf(owner)) : ("", "look-off");
    }
}
