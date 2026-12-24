using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Face Facts: work out which of 24 people the other player is hiding by asking yes-or-no questions, in the manner
/// of Guess Who. The cast is made up afresh for every game. Each player has a frame of all 24, and the ones ruled
/// out by an answer drop by themselves. On your turn ask one question, or name someone.
/// <para>
/// 24×24 grid. Rows 0 and 1 are the players' frames: a person still standing is a pawn, one ruled out a miss, and
/// the count is what they look like (<see cref="Has"/>). Row 2: the two people being hidden, each for its owner's
/// eyes only. Row 3: the questions. Row 4: the last question, its answer and who asked, the person picked to be
/// named, the winner, and each player's own last answer.
/// </para>
/// </summary>
public sealed class FaceFactsRules(Random random) : TableGame(random)
{
    public FaceFactsRules() : this(new Random()) { }

    public const int Size = 24, People = 24, Questions = 19;
    public const int HiddenCells = 2 * Size, QuestionCells = 3 * Size, AskedCell = 4 * Size, AnswerCell = AskedCell + 1, AskerCell = AskedCell + 2, PickedCell = AskedCell + 3, WinnerCell = AskedCell + 4, OwnCells = AskedCell + 5,
        LeftCells = 5 * Size;
    public const int NameFrom = 5_000;

    public static readonly string[] Variants = ["One guess only", "A wrong guess costs a turn"];

    private static readonly string[] Names =
        ["Ada", "Bram", "Cleo", "Dev", "Elsa", "Finn", "Gita", "Hugo", "Iris", "Jonah", "Kofi", "Lena", "Milo", "Nora", "Otis", "Priya", "Quinn", "Rosa", "Sami", "Tess", "Umar", "Vera", "Wilf", "Xena", "Yuki", "Zack"];

    /// <summary>Each question: what is on its card, how it is asked, and what is said of someone it fits.</summary>
    private static readonly (string Card, string Asked, string Is)[] Facts =
    [
        ("Black hair", "Do they have black hair?", "black hair"), ("Brown hair", "Do they have brown hair?", "brown hair"), ("Fair hair", "Do they have fair hair?", "fair hair"),
        ("Red hair", "Do they have red hair?", "red hair"), ("White hair", "Do they have white hair?", "white hair"),
        ("Bald", "Are they bald?", "bald"), ("Long hair", "Do they have long hair?", "long"), ("Curly hair", "Do they have curly hair?", "curly"),
        ("Blue eyes", "Do they have blue eyes?", "blue eyes"), ("Glasses", "Do they wear glasses?", "glasses"), ("Hat", "Do they wear a hat?", "a hat"), ("Beard", "Do they have a beard?", "a beard"),
        ("Moustache", "Do they have a moustache?", "a moustache"), ("Earrings", "Do they wear earrings?", "earrings"), ("Bow tie", "Do they wear a bow tie?", "a bow tie"),
        ("Rosy cheeks", "Do they have rosy cheeks?", "rosy cheeks"), ("Big nose", "Do they have a big nose?", "a big nose"), ("Freckles", "Do they have freckles?", "freckles"), ("Big smile", "Do they have a big smile?", "a big smile"),
    ];

    /// <summary>How many of the 24 each question fits (short hair, which nobody can ask about, makes up the rest of the styles).</summary>
    private static readonly int[] HowMany = [5, 5, 4, 3, 3, 4, 7, 5, 9, 6, 6, 6, 6, 7, 6, 6, 6, 5, 10];

    public override GameType Type => GameType.FaceFacts;
    protected override int GridSize => Size;
    protected override int MostPlayers => 2;
    protected override string DealLabel => "Draw the cards";

    // ── People ──────────────────────────────────────────────────────

    /// <summary>A person is a number: a bit for each question it fits, then two bits of skin tone and five of name.</summary>
    public static bool Has(int person, int question) => (person >> question & 1) != 0;
    public static string NameOf(int person) => Names[person >> Questions + 2 & 31];
    private static string Look(int person) => string.Join(", ", Enumerable.Range(0, Questions).Where(q => Has(person, q)).Select(q => Facts[q].Is));

    public static int[] Cast(Random rng)
    {
        while (true)
        {
            var people = new int[People];
            // Hair: some bald, the rest with a colour and a style each.
            int[] order = Shuffled(People, rng);
            int at = 0;
            for (; at < HowMany[5]; at++) people[order[at]] |= 1 << 5;
            for (int colour = 0; colour < 5; colour++) for (int k = 0; k < HowMany[colour]; k++) people[order[at++]] |= 1 << colour;
            var hairy = Shuffled(People, rng).Where(p => !Has(people[p], 5)).ToList();
            for (int k = 0; k < HowMany[6] + HowMany[7]; k++) people[hairy[k]] |= k < HowMany[6] ? 1 << 6 : 1 << 7;
            for (int q = 8; q < Questions; q++) foreach (int p in Shuffled(People, rng).Take(HowMany[q])) people[p] |= 1 << q;
            // Any two differ in at least two ways, so nobody is easily taken for another.
            bool distinct = true;
            for (int a = 0; a < People && distinct; a++) for (int b = 0; b < a; b++) if (System.Numerics.BitOperations.PopCount((uint)(people[a] ^ people[b])) < 2) distinct = false;
            if (!distinct) continue;
            int[] names = [.. Shuffled(Names.Length, rng).Take(People).Order()], skins = Shuffled(People, rng);
            for (int p = 0; p < People; p++) people[p] |= skins[p] % 4 << Questions | names[p] << Questions + 2;
            return people;
        }
    }

    // ── Where things lie ────────────────────────────────────────────

    public static int FrameCell(Player p, int k) => ((int)p - 1) * Size + k;
    public static int HiddenCell(Player p) => HiddenCells + (int)p - 1;
    public static int QuestionCell(int q) => QuestionCells + q;
    public static int LeftCell(Player p) => LeftCells + (int)p - 1;
    private static Player Other(Player p) => p == Player.X ? Player.O : Player.X;
    private static List<int> Standing(Board board, Player p) => [.. Enumerable.Range(0, People).Select(k => FrameCell(p, k)).Where(c => board.GetPiece(c) == PieceType.Pawn)];

    protected override void LayOut(Board board)
    {
        for (int q = 0; q < Questions; q++) Set(board, QuestionCell(q), Player.None, PieceType.Rook, 1);
        foreach (var p in Everyone(board)) Set(board, LeftCell(p), p, PieceType.King, People);
    }

    protected override void Deal(Board board, Random rng)
    {
        var cast = Cast(rng);
        foreach (var p in Everyone(board))
        {
            for (int k = 0; k < People; k++) Set(board, FrameCell(p, k), p, PieceType.Pawn, cast[k]);
            Set(board, HiddenCell(p), p, PieceType.Queen, cast[rng.Next(People)]);
        }
        SetTurn(board, (Player)(rng.Next(2) + 1));
    }

    /// <summary>Whether a question would tell this player anything: it fits some of those still standing but not all.</summary>
    private static bool Tells(Board board, Player p, int q)
    {
        var up = Standing(board, p);
        int yes = up.Count(c => Has(board.GetCount(c), q));
        return yes > 0 && yes < up.Count;
    }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        for (int q = 0; q < Questions; q++) if (Tells(board, player, q)) into.Add((-1, QuestionCell(q)));
        foreach (int c in Standing(board, player)) if (c != board.GetCount(PickedCell) - 1) into.Add((-1, c));
    }

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        if (board.GetCount(PickedCell) is var picked and > 0) yield return new GameAction($"It's {NameOf(board.GetCount(picked - 1))}!", NameFrom, picked - 1, Primary: true, Cell: picked - 1);
    }

    protected override void Play(Board board, int from, int to, Player player)
    {
        if (from == NameFrom) { NamePerson(board, to, player); return; }
        if (to < 2 * Size) { board.SetCount(PickedCell, to + 1); return; }
        int q = to - QuestionCells;
        bool yes = Has(board.GetCount(HiddenCell(Other(player))), q);
        foreach (int c in Standing(board, player)) if (Has(board.GetCount(c), q) != yes) board.MakeMove(c, player, PieceType.Miss);
        board.SetCount(AskedCell, q + 1);
        board.SetCount(AnswerCell, yes ? 1 : 2);
        board.SetCount(OwnCells + (int)player - 1, 2 * q + (yes ? 2 : 1));
        Pass(board, player);
    }

    private void NamePerson(Board board, int cell, Player player)
    {
        bool right = board.GetCount(cell) == board.GetCount(HiddenCell(Other(player)));
        board.SetCount(AskedCell, Questions + 1);
        board.SetCount(AnswerCell, right ? 1 : 2);
        if (right || board.Variant == 0)
        {
            board.SetCount(AskerCell, (int)player);
            board.SetCount(WinnerCell, (int)(right ? player : Other(player)));
            Finish(board);
            return;
        }
        board.MakeMove(cell, player, PieceType.Miss);
        Pass(board, player);
    }

    private static void Pass(Board board, Player player)
    {
        board.SetCount(AskerCell, (int)player);
        board.SetCount(PickedCell, 0);
        board.SetCount(LeftCell(player), Standing(board, player).Count);
        SetTurn(board, Other(player));
    }

    public override int ScoreOf(Board board, Player player) => IsValidBoard(board) && board.GetCount(WinnerCell) == (int)player ? 1 : 0;

    public override string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (!IsValidBoard(board) || StageOf(board) != Stage.Over) return null;
        var asker = (Player)board.GetCount(AskerCell);
        string named = NameOf(board.GetCount(board.GetCount(PickedCell) - 1)), hidden = NameOf(board.GetCount(HiddenCell(Other(asker))));
        return named == hidden && ScoreOf(board, asker) == 1 ? $"{name(asker)} named {named}, and was right." : $"{name(asker)} named {named}, but it was {hidden}.";
    }

    // ── The computer ────────────────────────────────────────────────

    private static readonly Lazy<double[,]>[] Chances = [new(() => Solve(true)), new(() => Solve(false))];

    /// <summary>
    /// The chance of winning with n people standing in your own frame, m in the other's, and your turn, if every way of
    /// splitting a group could be asked for. Being behind makes bold questions and early guesses worth while.
    /// </summary>
    private static double[,] Solve(bool oneGuess)
    {
        var v = new double[People + 1, People + 1];
        for (int sum = 2; sum <= 2 * People; sum++)
            for (int n = Math.Max(1, sum - People); n <= People && n < sum; n++)
            {
                int m = sum - n;
                double best = Guess(v, n, m, oneGuess);
                for (int k = 1; k < n; k++) best = Math.Max(best, Ask(v, n, m, k));
                v[n, m] = best;
            }
        return v;
    }

    private static double Guess(double[,] v, int n, int m, bool oneGuess) => n == 1 ? 1 : 1.0 / n + (oneGuess ? 0 : (n - 1.0) / n * (1 - v[m, n - 1]));
    private static double Ask(double[,] v, int n, int m, int yes) => (double)yes / n * (1 - v[m, yes]) + (double)(n - yes) / n * (1 - v[m, n - yes]);

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        var up = Standing(board, player);
        int n = up.Count, m = Standing(board, Other(player)).Count;
        bool oneGuess = board.Variant == 0;
        var asks = Enumerable.Range(0, Questions).Where(q => Tells(board, player, q)).Select(q => (Question: q, Yes: up.Count(c => Has(board.GetCount(c), q)))).ToList();
        int Name() { int c = up[Random.Next(n)]; return Plan(board, player, board.GetCount(PickedCell) - 1 == c ? [Encode(NameFrom, c)] : [Encode(-1, c), Encode(NameFrom, c)]); }
        if (n == 1) return Name();
        if (difficulty == Difficulty.Easy) return n == 2 && Random.Next(3) == 0 ? Name() : Encode(-1, QuestionCell(asks[Random.Next(asks.Count)].Question));
        if (difficulty == Difficulty.Medium) return Encode(-1, QuestionCell(asks.MinBy(a => Math.Abs(a.Yes - n / 2.0) + Random.NextDouble() * n * 0.3).Question));
        var v = Chances[board.Variant == 0 ? 0 : 1].Value;
        var best = asks.MaxBy(a => Ask(v, n, m, a.Yes) + Random.NextDouble() * 1e-6);
        return Guess(v, n, m, oneGuess) > Ask(v, n, m, best.Yes) ? Name() : Encode(-1, QuestionCell(best.Question));
    }

    // ── Words ───────────────────────────────────────────────────────

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        string last = "";
        if (board.GetCount(AskedCell) is var asked and > 0)
        {
            var asker = (Player)board.GetCount(AskerCell);
            last = asked > Questions ? $"{name(asker)} named the wrong person. " : $"{name(asker)} asked: {Facts[asked - 1].Asked} {(board.GetCount(AnswerCell) == 1 ? "Yes" : "No")}. ";
        }
        if (board.GetCount(PickedCell) is var picked and > 0)
            return $"Is it {NameOf(board.GetCount(picked - 1))}? Press the button to say so{(board.Variant == 0 ? ", but if you're wrong you lose" : "")}, or ask a question instead.";
        // Their own last answer too: the other player's question has come since.
        if (board.GetCount(OwnCells + (int)player - 1) is var own and > 0) last = $"The answer to \"{Facts[(own - 1) / 2].Asked}\" was {(own % 2 == 0 ? "yes" : "no")}. " + last;
        int n = Standing(board, player).Count;
        return last + (n == 1 ? "Only one is left standing: click them to name them." : $"Click a question to ask it, or a person in your frame to name them. {n} still standing.");
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom) return "Drew the cards";
        bool yes = after.GetCount(AnswerCell) == 1;
        if (from == NameFrom) return $"Named {NameOf(before.GetCount(to))}: {(yes ? "right" : "wrong")}";
        if (to < 2 * Size) return $"Thinking of {NameOf(before.GetCount(to))}";
        int down = Standing(before, mover).Count - Standing(after, mover).Count;
        return $"{Facts[to - QuestionCells].Asked} {(yes ? "Yes" : "No")}, {down} ruled out";
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => People;
    public override int Rows(int size) => 6;
    public override bool HidesInformation => true;
    public override bool IsPrivate(int cell, PieceType piece) => cell is >= HiddenCells and < HiddenCells + 2;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("☻", true);

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (cell < 2 * Size) return owner == Player.None ? "" : piece == PieceType.Miss ? $"{NameOf(count)}, ruled out" : $"{NameOf(count)}: {Look(count)}";
        if (cell < QuestionCells) return owner == Player.None ? "" : visible ? $"The person player {(int)owner} is hiding: {NameOf(count)}, {Look(count)}" : $"The person player {(int)owner} is hiding";
        if (cell < QuestionCells + Questions) return Facts[cell - QuestionCells].Asked;
        return cell >= LeftCells && owner != Player.None ? $"Player {(int)owner} has {count} still standing" : "";
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (piece == PieceType.None) return ("", "look-off");
        if (cell < 2 * Size) return piece == PieceType.Miss ? ("▁", "look-off") : (NameOf(count), LookOf(owner));
        if (cell < QuestionCells) return (visible ? NameOf(count) : "?", LookOf(owner));
        return cell < AskedCell ? (Facts[cell - QuestionCells].Card, "look-tile") : ($"{count}", LookOf(owner));
    }
}
