using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Words;

namespace BoardGames.App.Core.Services;

public sealed partial class OrchardEchoRules(Random random) : TableGame(random), IConcealing
{
    public OrchardEchoRules() : this(new Random()) { }
    public const int Size = 12, Unlimited = 10, Stop = 20000;
    private const int Key = 60, Number = 85, Guesses = 86, Winner = 87, Turns = 88, Log = 89;
    public static readonly int[] Tiles = [.. Enumerable.Range(0,25).Select(i => i / 5 * Size + i % 5)];
    public override GameType Type => GameType.OrchardEcho;
    protected override int GridSize => Size;
    public override int Columns(int size) => 5;
    public override int Rows(int size) => 5;
    public override bool HidesInformation => true;
    public override bool IsSecret(int cell) => cell >= Key && cell < Key + 25 || cell >= SecondKey && cell < SecondKey + 25;
    public static bool Guide(Player p) => p is Player.X or Player.O;
    private static Player Team(Player p) => p is Player.X or Player.P3 ? Player.X : Player.O;
    private static Player Other(Player p) => Team(p) == Player.X ? Player.O : Player.X;
    private static int Colour(Board b, int i) => b.GetCount(Key + i / Size * 5 + i % Size);
    public static string Word(Board b, int i) => Words[b.GetCount(i) % 1000 - 1];
    private static IEnumerable<int> Open(Board b) => Tiles.Where(i => Together(b) ? b.GetPiece(i) != PieceType.Queen : b.GetCount(i) < 1000);
    public static int TurnCount(Board b) => b.GetCount(Turns);
    private static int Current(Board b) => Log + 2 * (TurnCount(b) - 1);
    /// <summary>The clue in play, or null before the first. Everyone hears it.</summary>
    public static string? ClueInPlay(Board b) => TurnCount(b) == 0 || Together(b) && !Picking(b) ? null : ClueAt(b, Current(b));
    public const int ClueCell = Number;
    public static string Mark(int k) => k switch { 1 => "Apple", 2 => "Pear", 3 => "Leaf", 4 => "Frost", _ => "" };

    protected override void Deal(Board b, Random rng)
    {
        var words = Shuffled(Words.Length, rng);
        var key = Shuffled(25, rng);
        for (int j = 0; j < 25; j++)
        {
            Set(b, Tiles[j], Player.None, PieceType.Mark, words[j] + 1);
            if (Together(b))
            {
                int pair = Pairs[key[j]];
                b.SetCount(Key+j, pair / 10);
                b.SetCount(SecondKey+j, pair % 10);
                continue;
            }
            b.SetCount(Key + j, key[j] switch { < 9 => 1, < 17 => 2, < 24 => 3, _ => 4 });
        }
    }

    // Only the projected board ever carries an unrevealed colour alongside a word.
    public Board SeenBy(Board board, Player viewer)
    {
        var copy = board.Clone();
        copy.SetText(Number, ""); // unsubmitted clue fragments stay private
        if (Together(board)) return PartnerView(board, copy, viewer);
        if (Guide(viewer) && StageOf(board) == Stage.Playing)
            foreach (int i in Open(board)) copy.SetCount(i, board.GetCount(i) + Colour(board,i) * 1000);
        for (int j = 0; j < 25; j++) copy.SetCount(Key+j, 0);
        return copy;
    }

    private static string Root(string s)
    {
        if (s.EndsWith("ies", StringComparison.Ordinal)) return s[..^3] + "y";
        foreach (string end in new[] { "ing", "ed", "es", "s", "er", "e" })
            if (s.Length >= end.Length + 3 && s.EndsWith(end, StringComparison.Ordinal)) return s[..^end.Length];
        return s;
    }

    /// <summary>
    /// Forms and spellings of the table words that neither contain the word nor share its <see cref="Root"/>.
    /// Whole words only, so that "mice" is refused beside "mouse" but "pumice" isn't.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string[]> OtherForms = new Dictionary<string, string[]>
    {
        ["loaf"] = ["loaves"], ["knife"] = ["knives"], ["scarf"] = ["scarves"], ["leaf"] = ["leaves"],
        ["shelf"] = ["shelve", "shelves", "shelved", "shelving"],
        ["mouse"] = ["mice", "mousy"], ["goose"] = ["geese"], ["foot"] = ["feet"], ["tooth"] = ["teeth", "teethe", "teething"],
        ["fly"] = ["flew", "flown", "flier", "fliers"], ["wind"] = ["wound"], ["ring"] = ["rang", "rung"], ["light"] = ["lit"], ["spell"] = ["spelt"],
        ["saw"] = ["see", "sees", "seen", "seeing"], ["rose"] = ["rise", "rises", "risen", "rising", "rosy", "rosier", "rosiest"],
        ["ice"] = ["icy", "icier", "iciest", "icing"], ["fire"] = ["fiery"], ["wave"] = ["wavy"], ["nose"] = ["nosy"],
        ["actor"] = ["actress", "actresses"], ["tiger"] = ["tigress", "tigresses"],
        ["tyre"] = ["tire", "tires"], ["yogurt"] = ["yoghurt", "yoghurts"],
    };

    /// <summary>
    /// Whether a new clue may be given. <see cref="Legal"/> stays as it was, because games saved before
    /// 27 December 2026 may hold a clue that only this refuses, and they are replayed by it.
    /// </summary>
    public static bool Allowed(Board b, string clue) =>
        Legal(b, clue) && !Open(b).Any(i => OtherForms.TryGetValue(Word(b, i), out var forms) && forms.Contains(clue));

    public static bool Legal(Board b, string clue) => IsWord(clue) && !Open(b).Any(i =>
    {
        string w = Word(b,i);
        return w.Contains(clue, StringComparison.Ordinal) || clue.Contains(w, StringComparison.Ordinal) || Root(w) == Root(clue);
    });

    // Split the dictionary index across the two move fields. Destinations stay inside the grid.
    public static GameAction Clue(string word, int n)
    {
        int id = WordList.IndexOf(word);
        if (id < 0 || n is < 0 or > Unlimited) throw new ArgumentException("Invalid clue.");
        return new("Give", 1000 + id / 10, id % 10 * 11 + n);
    }
    private static int Id(int from, int to) => (from - 1000) * 10 + to / 11;
    protected override IEnumerable<int> SkillDestinations(Board b, Player p, int from)
    {
        if (!Giving(b,p)) yield break;
        if (from >= StartWord)
        {
            foreach (int destination in CustomDestinations(b, from)) yield return destination;
            yield break;
        }
        if (from < 1000 || from >= Stop) yield break;
        for (int d = 0; d < 110; d += 11)
            if (Id(from,d) < WordList.Count && (Together(b) ? Allowed(b, WordList.Words[Id(from,d)]) : Legal(b, WordList.Words[Id(from,d)])))
                for (int n = 0; n <= (Together(b) ? 9 : Unlimited); n++) yield return d+n;
    }
    protected override void AddMoves(Board b, Player p, List<(int From, int To)> into)
    {
        if (Giving(b,p))
        {
            // Representative legal move for turn discovery. The form accepts the entire dictionary.
            var a = Clue(WordList.Words.First(w => Allowed(b,w)),1);
            into.Add((a.From,a.To));
        }
        else foreach (int i in Choices(b,p)) into.Add((-1,i));
    }
    protected override IEnumerable<GameAction> Buttons(Board b, Player p) =>
        Together(b) ? PartnerButtons(b) : !Guide(p) && b.GetCount(Guesses) > 0 ? [new("Stop",Stop,0)] : [];

    protected override void Play(Board b, int from, int to, Player p)
    {
        if (from is >= StartWord and < SubmitWord)
        {
            b.SetText(Number, Draft(b, from, to));
            return;
        }
        if (Together(b)) { PartnerMove(b,from,to,p); return; }
        if (Giving(b,p))
        {
            b.SetCount(Turns, TurnCount(b)+1);
            RecordClue(b, from, to);
            b.SetCount(Current(b)+1, to%11);
            b.SetCount(Number,to%11);
            b.SetCount(Guesses,0);
            SetTurn(b,(Player)((int)p+2));
            return;
        }
        if (from != Stop)
        {
            int k = Colour(b,to);
            Set(b,to,Player.None,PieceType.Queen,b.GetCount(to)+1000*k);
            int guesses = b.GetCount(Guesses)+1;
            b.SetCount(Guesses,guesses);
            if (k == 4 || k <= 2 && !Open(b).Any(i => Colour(b,i)==k))
            {
                b.SetCount(Winner,k == 4 ? (int)Other(p) : k);
                Finish(b);
                return;
            }
            if (k == (int)Team(p))
            {
                int left = b.GetCount(Current(b)+1);
                if (left > 0) b.SetCount(Current(b)+1,left-1);
                int n = b.GetCount(Number);
                if (n is 0 or Unlimited || guesses <= n) return;
            }
        }
        SetTurn(b,Other(p));
    }

    public override int ScoreOf(Board b, Player p) => Together(b) ? Found(b) : Tiles.Count(i => b.GetCount(i)/1000 == (int)Team(p));
    public override GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || StageOf(board)!=Stage.Over) return GameResult.InProgress;
        if (Together(board)) return Found(board)==15 ? GameResult.SharedWin : GameResult.SharedLoss;
        return ((Player)board.GetCount(Winner)).WinFor();
    }
    public override string? DescribeResult(Board b, Func<Player,string> name) =>
        CheckResult(b) == GameResult.InProgress ? null : Together(b) ? PartnerResult(b) : $"{name((Player)b.GetCount(Winner))} and {name((Player)(b.GetCount(Winner)+2))} win";
    public static string Amount(int n) => n == Unlimited ? "∞" : n.ToString();
    protected override string Hint(Board b, Player p, Func<Player,string> name) =>
        Together(b) ? PartnerHint(b,p,name) : Guide(p) ? $"Give one clue for {Mark((int)p)}." :
        $"{Mark((int)Team(p))} · {ClueAt(b, Current(b))} {Amount(b.GetCount(Number))} · Tap a word" +
        (b.GetCount(Guesses)>0 ? " or stop." : ".");
    public override string Describe(Board before, Board after, int from, int to, Player mover) =>
        from >= DealFrom ? "Dealt the orchard" :
        from is >= StartWord and < SubmitWord ? "Writing a clue" :
        from is >= SubmitWord and <= SubmitWord + 16 ? $"{ClueInPlay(after)} {Amount(to)}" : Together(after) ? PartnerDescription(after,from,to,mover) : from == Stop ? "Stopped" : from == -1 ?
        $"{Word(after,to)} · {Mark(after.GetCount(to)/1000)}" : $"{WordList.Words[Id(from,to)]} {Amount(to%11)}";
    public override string Label(int cell,int size,Player owner,PieceType piece,int count,bool visible) =>
        !Tiles.Contains(cell) || count == 0 ? "" : $"{Words[count%1000-1]} {Mark(count/1000%10) + LeafLabel(count)} {(piece==PieceType.Queen ? "picked" : "")}".Trim();
    public override (string Text,string Class) Face(int cell,int size,Player owner,PieceType piece,int count,bool visible) =>
        !Tiles.Contains(cell) || count == 0 ? ("","") : (Words[count%1000-1], $"orchard fruit-{count/1000%10} {(piece==PieceType.Queen ? "picked" : "")}");
}
