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
/// named, the winner, each player's own last answer, the first fact of a question that joins two, the second one of
/// the last question, and whether a match is between rounds. Row 5: how many are still standing, and rounds won.
/// </para>
/// </summary>
public sealed class FaceFactsRules(Random random) : TableGame(random)
{
    public FaceFactsRules() : this(new Random()) { }

    public const int Size = 24, People = 24, Questions = 19;
    public const int HiddenCells = 2 * Size, QuestionCells = 3 * Size, AskedCell = 4 * Size, AnswerCell = AskedCell + 1, AskerCell = AskedCell + 2, PickedCell = AskedCell + 3, WinnerCell = AskedCell + 4, OwnCells = AskedCell + 5,
        FirstCell = AskedCell + 7, SecondCell = AskedCell + 8, BetweenCell = AskedCell + 9, LeftCells = 5 * Size, RoundCells = LeftCells + 2;
    public const int NameFrom = 5_000, AskFrom = 5_001, RoundsToWin = 3;
    /// <summary>The rule set where questions may be typed, and the encoded "from" of asking one: + the question's code.</summary>
    public const int Typed = 4, TypeFrom = 10_000;
    /// <summary>Encoded "from" of dealing the next round of a match: + a seed.</summary>
    private const int NextFrom = 200_000, NextSeeds = 10_000;

    public static readonly string[] Variants = ["One guess only", "A wrong guess costs a turn", "First to win three rounds", "A question may join two facts", "Type your own questions"];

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
    internal static string Asked(int question) => Facts[question].Asked;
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
    public static int RoundCell(Player p) => RoundCells + (int)p - 1;
    public static bool IsMatch(Board board) => board.Variant == 2;
    public static bool Joins(Board board) => board.Variant == 3;
    private static bool OneGuess(Board board) => board.Variant != 1;
    private static bool IsBetween(Board board) => board.GetCount(BetweenCell) > 0;
    private static Player Other(Player p) => p == Player.X ? Player.O : Player.X;
    private static List<int> Standing(Board board, Player p) => [.. Enumerable.Range(0, People).Select(k => FrameCell(p, k)).Where(c => board.GetPiece(c) == PieceType.Pawn)];

    protected override void LayOut(Board board)
    {
        for (int q = 0; q < Questions; q++) Set(board, QuestionCell(q), Player.None, PieceType.Rook, 1);
        foreach (var p in Everyone(board))
        {
            Set(board, LeftCell(p), p, PieceType.King, People);
            if (IsMatch(board)) Set(board, RoundCell(p), p, PieceType.King, 0);
        }
    }

    protected override void Deal(Board board, Random rng)
    {
        var cast = Cast(rng);
        foreach (var p in Everyone(board))
        {
            for (int k = 0; k < People; k++) Set(board, FrameCell(p, k), p, PieceType.Pawn, cast[k]);
            Set(board, HiddenCell(p), p, PieceType.Queen, cast[rng.Next(People)]);
            board.SetCount(LeftCell(p), People);
        }
        SetTurn(board, (Player)(rng.Next(2) + 1));
    }

    /// <summary>Whether either fact is true of someone: a question about one fact has the same one twice.</summary>
    private static bool Fits(int person, int q, int second) => Has(person, q) || Has(person, second);

    /// <summary>Whether a question would tell this player anything: it fits some of those still standing but not all.</summary>
    private static bool Tells(Board board, List<int> up, int q, int second)
    {
        int yes = up.Count(c => Fits(board.GetCount(c), q, second));
        return yes > 0 && yes < up.Count;
    }

    /// <summary>Whether a second fact adds anything to the first: someone it fits whom the first doesn't, and still not everyone.</summary>
    private static bool Adds(Board board, List<int> up, int first, int second) =>
        Tells(board, up, first, second) && up.Any(c => Has(board.GetCount(c), second) && !Has(board.GetCount(c), first));

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        if (IsBetween(board)) return;
        var up = Standing(board, player);
        int first = board.GetCount(FirstCell) - 1;
        // The first of two can be clicked again to put it back.
        for (int q = 0; q < Questions; q++) if (first < 0 ? Tells(board, up, q, q) : q == first || Adds(board, up, first, q)) into.Add((-1, QuestionCell(q)));
        foreach (int c in up) if (c != board.GetCount(PickedCell) - 1) into.Add((-1, c));
    }

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        if (IsBetween(board)) { yield return new GameAction("Next round", NextFrom + Random.Next(NextSeeds), TurnCellOf(board), Primary: true); yield break; }
        if (board.GetCount(PickedCell) is var picked and > 0) yield return new GameAction($"It's {NameOf(board.GetCount(picked - 1))}!", NameFrom, picked - 1, Primary: true, Cell: picked - 1);
        if (board.GetCount(FirstCell) is var first and > 0) yield return new GameAction("Ask only that", AskFrom, QuestionCell(first - 1), Primary: true);
    }

    protected override bool AllowsHidden(Board board, Player player, int from, int to) => to == TurnCellOf(board)
        && (IsBetween(board) ? from >= NextFrom && from < NextFrom + NextSeeds
            : FaceFactsQuestion.IsCode(from - TypeFrom) && WhyNot(board, player, FaceFactsQuestion.FromCode(from - TypeFrom)) is null);

    public static bool MayType(Board board) => board.Variant == Typed && StageOf(board) == Stage.Playing;

    /// <summary>Why a typed question can't be asked now, or null if it can.</summary>
    public static string? WhyNot(Board board, Player player, FaceFactsQuestion question)
    {
        if (!MayType(board)) return "Questions can't be typed now.";
        var up = Standing(board, player);
        int yes = up.Count(c => question.Fits(board.GetCount(c)));
        return yes > 0 && yes < up.Count ? null : $"That's {(yes > 0 ? "true" : "false")} of everyone still standing, so it would tell you nothing.";
    }

    protected override void Play(Board board, int from, int to, Player player)
    {
        if (from >= NextFrom)
        {
            for (int c = AskedCell; c <= BetweenCell; c++) board.SetCount(c, 0);
            Deal(board, new Random(from - NextFrom));
            SetTurn(board, player); // whoever lost the round asks first in the next
            return;
        }
        if (from == NameFrom) { NamePerson(board, to, player); return; }
        if (from >= TypeFrom)
        {
            var question = FaceFactsQuestion.FromCode(from - TypeFrom);
            bool so = Answer(board, player, question.Fits);
            board.SetCount(AskedCell, TypedAt + question.Code);
            board.SetCount(SecondCell, 0);
            board.SetCount(OwnCells + (int)player - 1, TypedAt + 2 * question.Code + (so ? 1 : 0));
            Pass(board, player);
            return;
        }
        if (to < 2 * Size) { board.SetCount(PickedCell, to + 1); board.SetCount(FirstCell, 0); return; }
        int q = to - QuestionCells, first = board.GetCount(FirstCell) - 1, second = q;
        if (Joins(board) && from == -1)
        {
            if (first < 0 || first == q)
            {
                board.SetCount(FirstCell, first < 0 ? q + 1 : 0);
                board.SetCount(PickedCell, 0);
                return;
            }
            q = first;
        }
        bool yes = Answer(board, player, person => Fits(person, q, second));
        board.SetCount(AskedCell, q + 1);
        board.SetCount(SecondCell, second == q ? 0 : second + 1);
        board.SetCount(OwnCells + (int)player - 1, 2 * (q + OwnSecond * (second == q ? 0 : second + 1)) + (yes ? 2 : 1));
        Pass(board, player);
    }

    /// <summary>Answers a question truly, and drops everyone it rules out.</summary>
    private static bool Answer(Board board, Player player, Func<int, bool> fits)
    {
        bool yes = fits(board.GetCount(HiddenCell(Other(player))));
        foreach (int c in Standing(board, player)) if (fits(board.GetCount(c)) != yes) board.MakeMove(c, player, PieceType.Miss);
        board.SetCount(AnswerCell, yes ? 1 : 2);
        return yes;
    }

    private void NamePerson(Board board, int cell, Player player)
    {
        bool right = board.GetCount(cell) == board.GetCount(HiddenCell(Other(player)));
        board.SetCount(AskedCell, Questions + 1);
        board.SetCount(AnswerCell, right ? 1 : 2);
        if (right || OneGuess(board))
        {
            var winner = right ? player : Other(player);
            board.SetCount(AskerCell, (int)player);
            board.SetCount(WinnerCell, (int)winner);
            if (IsMatch(board)) board.SetCount(RoundCell(winner), board.GetCount(RoundCell(winner)) + 1);
            if (!IsMatch(board) || board.GetCount(RoundCell(winner)) == RoundsToWin) { Finish(board); return; }
            board.SetCount(BetweenCell, 1);
            SetTurn(board, Other(winner));
            return;
        }
        board.MakeMove(cell, player, PieceType.Miss);
        Pass(board, player);
    }

    private static void Pass(Board board, Player player)
    {
        board.SetCount(AskerCell, (int)player);
        board.SetCount(PickedCell, 0);
        board.SetCount(FirstCell, 0);
        board.SetCount(LeftCell(player), Standing(board, player).Count);
        SetTurn(board, Other(player));
    }

    public override int ScoreOf(Board board, Player player) => !IsValidBoard(board) ? 0 : IsMatch(board) ? board.GetCount(RoundCell(player)) : board.GetCount(WinnerCell) == (int)player ? 1 : 0;

    public override string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (!IsValidBoard(board) || StageOf(board) != Stage.Over) return null;
        if (!IsMatch(board)) return LastGuess(board, name);
        var winner = (Player)board.GetCount(WinnerCell);
        return $"{LastGuess(board, name)} {name(winner)} wins the match by {RoundsToWin} rounds to {ScoreOf(board, Other(winner))}.";
    }

    private static string LastGuess(Board board, Func<Player, string> name)
    {
        var asker = (Player)board.GetCount(AskerCell);
        string named = NameOf(board.GetCount(board.GetCount(PickedCell) - 1)), hidden = NameOf(board.GetCount(HiddenCell(Other(asker))));
        return named == hidden ? $"{name(asker)} named {named}, and was right." : $"{name(asker)} named {named}, but it was {hidden}.";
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
        if (IsBetween(board)) return Encode(NextFrom + Random.Next(NextSeeds), TurnCellOf(board));
        bool oneGuess = OneGuess(board);
        // Every question worth asking: one fact, or two joined where that is allowed.
        var asks = (from q in Enumerable.Range(0, Questions)
                    from second in Joins(board) ? Enumerable.Range(q, Questions - q) : [q]
                    where second == q ? Tells(board, up, q, q) : Tells(board, up, q, q) && Adds(board, up, q, second)
                    select (First: q, Second: second, Yes: up.Count(c => Fits(board.GetCount(c), q, second)), Code: -1)).ToList();
        if (board.Variant == Typed && difficulty != Difficulty.Easy) asks.AddRange(ToType(board, up));
        int Name() { int c = up[Random.Next(n)]; return Plan(board, player, board.GetCount(PickedCell) - 1 == c ? [Encode(NameFrom, c)] : [Encode(-1, c), Encode(NameFrom, c)]); }
        int AskAbout((int First, int Second, int Yes, int Code) a)
        {
            if (a.Code >= 0) return Encode(TypeFrom + a.Code, TurnCellOf(board));
            if (!Joins(board)) return Encode(-1, QuestionCell(a.First));
            var clicks = new List<int>();
            int begun = board.GetCount(FirstCell) - 1;
            if (begun >= 0 && begun != a.First) clicks.Add(Encode(-1, QuestionCell(begun)));
            if (begun != a.First) clicks.Add(Encode(-1, QuestionCell(a.First)));
            clicks.Add(a.Second == a.First ? Encode(AskFrom, QuestionCell(a.First)) : Encode(-1, QuestionCell(a.Second)));
            return Plan(board, player, clicks);
        }
        if (n == 1) return Name();
        if (difficulty == Difficulty.Easy) return n == 2 && Random.Next(3) == 0 ? Name() : AskAbout(asks[Random.Next(asks.Count)]);
        if (difficulty == Difficulty.Medium) return AskAbout(asks.MinBy(a => Math.Abs(a.Yes - n / 2.0) + Random.NextDouble() * n * 0.3));
        var v = Chances[oneGuess ? 0 : 1].Value;
        var best = asks.MaxBy(a => Ask(v, n, m, a.Yes) + Random.NextDouble() * 1e-6);
        return Guess(v, n, m, oneGuess) > Ask(v, n, m, best.Yes) ? Name() : AskAbout(best);
    }

    /// <summary>Every question worth typing: a fact with "not" adds nothing alone, so two facts, each perhaps with one, joined either way.</summary>
    private static IEnumerable<(int First, int Second, int Yes, int Code)> ToType(Board board, List<int> up)
    {
        int[] people = [.. up.Select(board.GetCount)];
        for (int first = 0; first < Questions; first++)
            for (int second = first + 1; second < Questions; second++)
                for (int k = 0; k < 8; k++)
                {
                    var question = new FaceFactsQuestion(first, (k & 1) != 0, second, (k & 2) != 0, (k & 4) != 0);
                    int yes = people.Count(question.Fits);
                    if (yes > 0 && yes < people.Length) yield return (first, second, yes, question.Code);
                }
    }

    // ── Words ───────────────────────────────────────────────────────

    /// <summary>A second fact is kept with the first in a player's own last answer, this many times over.</summary>
    private const int OwnSecond = 32;

    /// <summary>From here on, a last question on the grid is a typed one: its code, and in a player's own last answer twice that and 1 for yes.</summary>
    private const int TypedAt = 10_000;
    private static string LastWords(Board board) => board.GetCount(AskedCell) is var asked && asked >= TypedAt ? FaceFactsQuestion.FromCode(asked - TypedAt).Words : Words(asked - 1, board.GetCount(SecondCell));
    private static string OwnWords(int own) => own >= TypedAt ? FaceFactsQuestion.FromCode((own - TypedAt) / 2).Words : Words((own - 1) / 2 % OwnSecond, (own - 1) / 2 / OwnSecond);

    /// <summary>A question as it is asked; the second fact is a number from 1, or 0 for none.</summary>
    private static string Words(int q, int second) => second == 0 ? Facts[q].Asked
        : $"{Facts[q].Asked[..^1]}, or {char.ToLowerInvariant(Facts[second - 1].Asked[0])}{Facts[second - 1].Asked[1..]}";

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        if (IsBetween(board)) return $"{LastGuess(board, name)} {name((Player)board.GetCount(WinnerCell))} wins the round. You ask first in the next, with a new cast.";
        string last = "";
        if (board.GetCount(AskedCell) is var asked and > 0)
        {
            var asker = (Player)board.GetCount(AskerCell);
            last = asked == Questions + 1 ? $"{name(asker)} named the wrong person. " : $"{name(asker)} asked: {LastWords(board)} {(board.GetCount(AnswerCell) == 1 ? "Yes" : "No")}. ";
        }
        if (board.GetCount(PickedCell) is var picked and > 0)
            return $"Is it {NameOf(board.GetCount(picked - 1))}? Press the button to say so{(!OneGuess(board) ? "" : IsMatch(board) ? ", but if you're wrong you lose the round" : ", but if you're wrong you lose")}, or ask a question instead.";
        if (board.GetCount(FirstCell) is var first and > 0)
            return $"{Facts[first - 1].Asked} Click another fact to ask if either is true, press the button to ask only that, or click it again to put it back.";
        // Their own last answer too: the other player's question has come since.
        if (board.GetCount(OwnCells + (int)player - 1) is var own and > 0) last = $"The answer to \"{OwnWords(own)}\" was {(own % 2 == (own >= TypedAt ? 1 : 0) ? "yes" : "no")}. " + last;
        int n = Standing(board, player).Count;
        return last + (n == 1 ? "Only one is left standing: click them to name them." : $"Click a question to ask it, {(MayType(board) ? "type one of your own, " : "")}or click a person in your frame to name them. {n} still standing.");
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom) return "Drew the cards";
        if (from >= NextFrom) return "Drew the cards for the next round";
        bool yes = after.GetCount(AnswerCell) == 1;
        if (from == NameFrom) return $"Named {NameOf(before.GetCount(to))}: {(yes ? "right" : "wrong")}";
        if (to < 2 * Size) return $"Thinking of {NameOf(before.GetCount(to))}";
        if (after.GetCount(FirstCell) != before.GetCount(FirstCell) && ToAct(after) == mover) return $"Thinking of asking: {Facts[to - QuestionCells].Card.ToLowerInvariant()}";
        int down = Standing(before, mover).Count - Standing(after, mover).Count;
        return $"{LastWords(after)} {(yes ? "Yes" : "No")}, {down} ruled out";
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
        if (cell >= RoundCells && owner != Player.None) return $"Player {(int)owner} has won {count} {(count == 1 ? "round" : "rounds")}";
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
