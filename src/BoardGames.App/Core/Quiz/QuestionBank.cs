using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BoardGames.App.Core.Quiz;

/// <summary>The six subjects of the quiz games. The order is the order of the nests round Six Feathers' board.</summary>
public enum Subject { Places, Past, Nature, Books, Screen, Games }

/// <summary>What each subject is called, its symbol and its colour (the symbol means nothing depends on colour alone).</summary>
public static class Subjects
{
    public static IReadOnlyList<Subject> All { get; } = Enum.GetValues<Subject>();

    public static string Name(Subject s) => s switch
    {
        Subject.Places => "Places",
        Subject.Past => "The past",
        Subject.Nature => "Nature & science",
        Subject.Books => "Books & art",
        Subject.Screen => "Screen & music",
        _ => "Games & sport",
    };

    public static string Icon(Subject s) => s switch
    {
        Subject.Places => "🧭",
        Subject.Past => "🏺",
        Subject.Nature => "🔬",
        Subject.Books => "🎨",
        Subject.Screen => "🎬",
        _ => "🎲",
    };

    /// <summary>Dark enough for white text on it (the board's spaces use the same colours: FEATHERS in boards.js).</summary>
    public static string Colour(Subject s) => s switch
    {
        Subject.Places => "#1f6fae",
        Subject.Past => "#8a5a1c",
        Subject.Nature => "#2f7a3a",
        Subject.Books => "#7a45a8",
        Subject.Screen => "#b83268",
        _ => "#b84a14",
    };
}

/// <summary>A question with one right answer and three wrong ones.</summary>
/// <param name="Id">Its permanent number: moves record it, so a number is never given to another question.</param>
/// <param name="Difficulty">1 (easy) to 3 (hard).</param>
public sealed record Question(int Id, Subject Subject, int Difficulty, string Text, string Right, IReadOnlyList<string> Wrong)
{
    /// <summary>How many orders the four choices can be shown in.</summary>
    public const int Orders = 24;

    /// <summary>The four choices in the order numbered <paramref name="order"/> (0–23).</summary>
    public IReadOnlyList<string> Choices(int order)
    {
        string[] all = [Right, .. Wrong];
        return Order(order).Select(i => all[i]).ToArray();
    }

    /// <summary>Where the right answer stands (0–3) in the order numbered <paramref name="order"/>.</summary>
    public static int RightAt(int order) => Array.IndexOf(Order(order), 0);

    private static int[] Order(int order)
    {
        if (order is < 0 or >= Orders) throw new ArgumentOutOfRangeException(nameof(order));
        var left = new List<int> { 0, 1, 2, 3 };
        var result = new int[4];
        for (int i = 0, size = 6; i < 4; i++)
        {
            int k = order / size;
            order %= size;
            result[i] = left[k];
            left.RemoveAt(k);
            if (i < 3) size /= 3 - i;
        }
        return result;
    }
}

/// <summary>Plain text a player can copy to report a wrong or unclear trivia question.</summary>
public static class QuestionReport
{
    public static string Build(Question question, Subject subject, int order)
    {
        var choices = question.Choices(order);
        return string.Join('\n',
            $"Six Feathers, question {question.Id}",
            $"Subject: {Subjects.Name(subject)}",
            $"Question: {question.Text}",
            $"Choices: {string.Join(" / ", choices)}",
            $"Marked right: {question.Right}",
            "What's wrong with it:");
    }
}

/// <summary>
/// The trivia questions, read once from the embedded <c>questions.tsv</c>: mostly from the Open Trivia
/// Database (CC BY-SA 4.0), reviewed and corrected, with some of our own. See <c>CREDITS.md</c> beside it.
/// To change a question edit the file; to drop one delete its line. Don't reuse a number.
/// </summary>
public static class QuestionBank
{
    private static readonly Lazy<Dictionary<int, Question>> _byId = new(() => Load().ToDictionary(q => q.Id));
    private static readonly Lazy<Dictionary<Subject, Question[]>> _bySubject =
        new(() => _byId.Value.Values.GroupBy(q => q.Subject).ToDictionary(g => g.Key, g => g.OrderBy(q => q.Id).ToArray()));

    public static IReadOnlyCollection<Question> All => _byId.Value.Values;
    public static IReadOnlyList<Question> Of(Subject subject) => _bySubject.Value[subject];

    /// <summary>The question with this number, or null if it has been taken out.</summary>
    public static Question? Find(int id) => _byId.Value.GetValueOrDefault(id);

    /// <summary>
    /// A question on <paramref name="subject"/> that isn't in <paramref name="used"/> (any, once all have been),
    /// and that <paramref name="shown"/> hasn't come across in an earlier game while there are such. Only those
    /// that <paramref name="suits"/> allows, if it is given.
    /// </summary>
    public static Question Pick(Subject subject, IReadOnlySet<int> used, Random random, QuestionMemory? shown = null, Func<Question, bool>? suits = null)
    {
        var all = Of(subject).Where(q => suits is null || suits(q)).Select(q => q.Id).ToList();
        var unused = all.Where(id => !used.Contains(id)).ToList();
        return Find((shown ?? new QuestionMemory()).Choose(unused.Count > 0 ? unused : all, random))!;
    }

    private static IEnumerable<Question> Load()
    {
        using var stream = typeof(QuestionBank).Assembly.GetManifestResourceStream("BoardGames.Questions.tsv")
            ?? throw new InvalidOperationException("The questions are missing from the build.");
        using var reader = new StreamReader(stream);
        var questions = new List<Question>(1300);
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#') continue;
            var f = line.Split('\t');
            if (f.Length != 8) throw new InvalidOperationException($"Question {f[0]} has {f.Length} fields, not 8.");
            questions.Add(new Question(int.Parse(f[0]), Enum.Parse<Subject>(f[1]), int.Parse(f[2]), f[3], f[4], f[5..]));
        }
        return questions;
    }
}
