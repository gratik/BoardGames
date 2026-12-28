using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace BoardGames.App.Core.Services;

/// <summary>
/// A question a player typed at <see cref="FaceFactsRules">Face Facts</see>: one fact or two joined, each perhaps with
/// a "not". A fact is one of the question cards, or from <see cref="LetterA"/> on the letter a name begins with.
/// </summary>
public readonly record struct FaceFactsQuestion(int First, bool NotFirst = false, int Second = -1, bool NotSecond = false, bool Both = false)
{
    public const int LetterA = FaceFactsRules.Questions, FactCount = LetterA + 26;
    private const int Singles = 2 * FactCount, Seconds = 4 * (FactCount - 1);
    public const int Codes = Singles + Singles * Seconds;

    public bool Fits(int person)
    {
        bool first = Is(person, First) != NotFirst;
        if (Second < 0) return first;
        bool second = Is(person, Second) != NotSecond;
        return Both ? first && second : first || second;
    }

    private static bool Is(int person, int fact) => fact < LetterA ? FaceFactsRules.Has(person, fact) : FaceFactsRules.NameOf(person)[0] == 'A' + fact - LetterA;

    /// <summary>The question as a number, so that it can travel in a move and lie on the grid.</summary>
    public int Code
    {
        get
        {
            int first = 2 * First + (NotFirst ? 1 : 0);
            // The second is never the first over again, so that one is left out of the count.
            return Second < 0 ? first : Singles + first * Seconds + 4 * (Second < First ? Second : Second - 1) + (NotSecond ? 2 : 0) + (Both ? 1 : 0);
        }
    }

    public static bool IsCode(int code) => code is >= 0 and < Codes;

    public static FaceFactsQuestion FromCode(int code)
    {
        if (code < Singles) return new(code / 2, code % 2 != 0);
        int first = (code - Singles) / Seconds, rest = (code - Singles) % Seconds, second = rest / 4;
        return new(first / 2, first % 2 != 0, second < first / 2 ? second : second + 1, (rest & 2) != 0, (rest & 1) != 0);
    }

    /// <summary>The question as it is asked.</summary>
    public string Words => Second < 0 ? Asked(First, NotFirst) : $"{Asked(First, NotFirst)[..^1]}, {(Both ? "and" : "or")} {char.ToLowerInvariant(Asked(Second, NotSecond)[0])}{Asked(Second, NotSecond)[1..]}";

    private static string Asked(int fact, bool not) => fact >= LetterA ? $"Does their name {(not ? "not " : "")}begin with {(char)('A' + fact - LetterA)}?"
        : not ? FaceFactsRules.Asked(fact).Replace(" they ", " they not ") : FaceFactsRules.Asked(fact);

    // ── Reading what was typed ──────────────────────────────────────

    private const int Bald = 5, Long = 6, Curly = 7, BlueEyes = 8, BigNose = 16, MostLetters = 120;

    private static readonly Dictionary<string, int> Hair = new()
    {
        ["black"] = 0, ["brown"] = 1, ["fair"] = 2, ["blond"] = 2, ["blonde"] = 2, ["yellow"] = 2, ["red"] = 3, ["ginger"] = 3, ["white"] = 4, ["grey"] = 4, ["gray"] = 4, ["long"] = Long, ["curly"] = Curly
    };

    /// <summary>Things that are said in one way only. The longest come first.</summary>
    private static readonly (Regex Said, int Fact)[] Things =
    [
        .. new[]
        {
            ("glasses|spectacles|specs", 9), ("hats?|caps?", 10), ("beards?|bearded", 11), ("moustaches?|mustaches?", 12), ("earrings?", 13), ("bow ?ties?", 14), ("(?:rosy|red|pink) cheeks", 15),
            ("freckles|freckled", 17), ("(?:big )?smile|smiling", 18), ("bald", Bald), ("curls", Curly), ("redhead|ginger", 3), ("blonde?", 2)
        }.Select(t => (Start(t.Item1), t.Item2))
    ];

    private const string Tint = "(?:black|brown|fair|blonde?|yellow|red|ginger|white|gr[ea]y|long|curly)";
    private static readonly Regex HairBefore = Start($"({Tint})(?: (and|or))?(?: ({Tint}))? hair(?:ed)?"), HairAfter = Start($"hair(?: is)?( not)? ({Tint})(?: (and|or) ({Tint}))?(?! hair)"),
        Eyes = Start("(blue|brown) eye[sd]|eyes(?: are)?( not)? (blue|brown)"), Nose = Start("(big|large|small) nose|nose(?: is)?( not)? (big|large|small)"),
        Letter = Start("(?:(?:first letter|initial)(?: of (?:their|his|her|the) name)?(?: is)?( not)?|name( not)? (?:begins?|starts?) with)(?: the letter)? ([a-z])(?: or ([a-z])$)?"),
        AsksIfNot = new("^(?:dont|doesnt|isnt|arent|havent|hasnt) (?:they|he|she|it|the|their|his|her)\\b");
    /// <summary>A second question in full after the "or", which a "not" in the first can't reach.</summary>
    private static readonly Regex AsksAgain = new("\\bor (?:do|does|are|is) (?:they|he|she|it|the|their|his|her)\\b");
    private static int? Tinted(Group word) => word.Success ? Hair[word.Value] : null;
    private static Regex Start(string words) => new($@"\G(?:{words})(?![a-z0-9])", RegexOptions.CultureInvariant);

    private static readonly HashSet<string> Nots = ["not", "no", "without", "lack", "lacks", "lacking", "dont", "doesnt", "isnt", "arent", "havent", "hasnt"], Ands = ["and", "but"], Verbs = ["have", "has", "got", "any"],
        Filler = ["do", "does", "did", "they", "their", "your", "person", "is", "are", "he", "she", "it", "a", "an", "the", "someone", "who", "wear", "wears", "wearing", "hidden", "hiding", "you", "character", "face", "on", "of", "there", "his", "her", "them", "either", "also", "both", "please"];

    /// <summary>
    /// Reads a question typed in English. Every word has to be understood: anything else, or anything that could be
    /// meant in two ways, is refused with a reason, so that no other question is ever answered than the one asked.
    /// </summary>
    public static FaceFactsQuestion? TryRead(string? typed, out string problem)
    {
        const string Unknown = "I don't know that one. Ask about hair, eyes, glasses, hats, beards, noses or names.";
        string s = Regex.Replace(Regex.Replace((typed ?? "").ToLowerInvariant(), "['’‘`]", "").Replace("&", " and "), @"[^\p{L}\p{N}]+", " ").Trim();
        problem = typed?.Length > MostLetters ? $"Keep it under {MostLetters} letters." : s.Length == 0 ? Unknown : AsksIfNot.IsMatch(s) ? "Is that a yes or a no? Ask it with \"not\" or \"no\", such as \"Do they wear no hat?\"" : "";
        if (problem.Length > 0) return null;

        var facts = new List<(int Fact, bool Is, bool Said)>(); // whether it is to be true, and whether a "not" was said with it
        string join = "", lastJoin = "";
        bool not = false, verb = false, neither = false;
        string? wrong = null;

        void Joined(string with) { if (facts.Count == 0 || not || lastJoin.Length > 0) wrong ??= $"I can't follow the \"{with}\" there."; lastJoin = with; }
        void Not(string word) { if (not) wrong ??= $"I can't follow the \"{word}\" there."; not = true; }
        void Add(int fact, bool isSo = true)
        {
            if (facts.Count == 1) join = lastJoin;
            facts.Add((fact, isSo != not, not));
            (not, verb, lastJoin) = (false, false, "");
        }
        void AddTwo(int one, string with, int? two)
        {
            bool negated = not && two is not null;
            Add(one);
            if (two is not { } other) return;
            if (with.Length > 0) Joined(with);
            Add(other);
            if (negated) wrong ??= "Say \"no\" or \"not\" with each thing, so that I know which you mean.";
        }

        for (int i = 0; i < s.Length && wrong is null;)
        {
            Match m;
            if ((m = HairBefore.Match(s, i)).Success && (m.Groups[2].Length == 0 || m.Groups[3].Length > 0)) AddTwo(Hair[m.Groups[1].Value], m.Groups[2].Value, Tinted(m.Groups[3]));
            else if ((m = HairAfter.Match(s, i)).Success) { if (m.Groups[1].Success) Not("not"); AddTwo(Hair[m.Groups[2].Value], m.Groups[3].Value, Tinted(m.Groups[4])); }
            else if ((m = Eyes.Match(s, i)).Success) { if (m.Groups[2].Success) Not("not"); Add(BlueEyes, m.Groups[1].Value + m.Groups[3].Value == "blue"); }
            else if ((m = Nose.Match(s, i)).Success) { if (m.Groups[2].Success) Not("not"); Add(BigNose, m.Groups[1].Value + m.Groups[3].Value != "small"); }
            else if ((m = Letter.Match(s, i)).Success) { if (m.Groups[1].Success || m.Groups[2].Success) Not("not"); AddTwo(LetterA + m.Groups[3].Value[0] - 'a', "or", m.Groups[4].Success ? LetterA + m.Groups[4].Value[0] - 'a' : null); }
            else if (Things.FirstOrDefault(t => t.Said.Match(s, i).Success) is { Said: { } said } thing) { m = said.Match(s, i); Add(thing.Fact); }
            else
            {
                m = Regex.Match(s[i..], @"^\S+");
                string word = m.Value;
                if (word == "hair" && (not || verb)) Add(Bald, false); // "no hair", or "do they have any hair"
                else if (word == "neither") { neither = true; Not(word); }
                else if (word == "nor") { if (!neither) wrong ??= "Say \"neither\" before \"nor\"."; Joined(word); not = true; }
                else if (Nots.Contains(word)) Not(word);
                else if (Ands.Contains(word)) Joined("and");
                else if (word == "or") Joined(word);
                else if (word == "with") { if (facts.Count > 0 && lastJoin.Length == 0) Joined("and"); }
                else if (Verbs.Contains(word)) verb = true;
                else if (!Filler.Contains(word)) wrong ??= $"I don't know \"{word}\".";
            }
            i += m.Length;
            while (i < s.Length && s[i] == ' ') i++;
        }

        problem = wrong ?? (facts.Count == 0 ? Unknown
            : facts.Count > 2 ? "Ask about two things at most."
            : not || lastJoin.Length > 0 ? "Something is missing at the end."
            : neither != (join == "nor") ? "Say \"neither\" with \"nor\", such as \"neither a hat nor glasses\"."
            : facts.Count == 2 && facts[0].Fact == facts[1].Fact ? "That asks about the same thing twice."
            : join == "or" && facts[0].Said && !facts[1].Said && !AsksAgain.IsMatch(s) ? "Say \"no\" or \"not\" with each thing, so that I know which you mean."
            : "");
        if (problem.Length > 0) return null;
        return facts.Count == 1 ? new(facts[0].Fact, !facts[0].Is) : new(facts[0].Fact, !facts[0].Is, facts[1].Fact, !facts[1].Is, join != "or");
    }
}
