using System;
using System.Linq;
using BoardGames.App.Core.Quiz;

namespace BoardGames.Tests.Core;

/// <summary>The trivia questions: every one well formed, enough of each subject, and choices shown in every order.</summary>
public class QuestionBankTests
{
    [Fact]
    public void EveryQuestionIsWellFormed()
    {
        Assert.All(QuestionBank.All, q =>
        {
            string[] choices = [q.Right, .. q.Wrong];
            Assert.Equal(4, choices.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.All(choices, c => Assert.InRange(c.Length, 1, 45));
            Assert.All(choices.Append(q.Text), t => Assert.Equal(t.Trim(), t));
            Assert.All(choices.Append(q.Text), t => Assert.DoesNotContain("&#", t));
            Assert.InRange(q.Text.Length, 10, 160);
            Assert.InRange(q.Difficulty, 1, 3);
            Assert.InRange(q.Id, 1, 19_999); // a question's number has to fit in a move
        });
    }

    [Fact]
    public void NoQuestionIsThereTwice() =>
        Assert.Equal(QuestionBank.All.Count, QuestionBank.All.Select(q => q.Text.ToLowerInvariant()).Distinct().Count());

    [Fact]
    public void EverySubjectHasPlenty() =>
        Assert.All(Subjects.All, s => Assert.True(QuestionBank.Of(s).Count >= 150, $"{s} has {QuestionBank.Of(s).Count}"));

    [Fact]
    public void ChoicesComeInEveryOrder()
    {
        var q = QuestionBank.All.First();
        var orders = Enumerable.Range(0, Question.Orders).Select(o => (Order: o, Choices: q.Choices(o))).ToList();
        Assert.Equal(Question.Orders, orders.Select(o => string.Join('|', o.Choices)).Distinct().Count());
        Assert.All(orders, o => Assert.Equal(q.Right, o.Choices[Question.RightAt(o.Order)]));
    }

    [Fact]
    public void PickLeavesOutTheUsedOnes_UntilAllAreUsed()
    {
        var all = QuestionBank.Of(Subject.Games);
        var used = all.Skip(1).Select(q => q.Id).ToHashSet();
        Assert.Equal(all[0], QuestionBank.Pick(Subject.Games, used, new Random(1)));
        used.Add(all[0].Id);
        Assert.Equal(Subject.Games, QuestionBank.Pick(Subject.Games, used, new Random(1)).Subject);
    }

    [Fact]
    public void ReportTextContainsTheQuestionAndOrderedChoices()
    {
        var question = new Question(42, Subject.Books, 2, "Test question?", "Right", ["Wrong 1", "Wrong 2", "Wrong 3"]);
        var text = QuestionReport.Build(question, Subject.Books, 0);

        Assert.Contains("Six Feathers, question 42", text);
        Assert.Contains("Subject: Books & art", text);
        Assert.Contains("Question: Test question?", text);
        Assert.Contains("Choices: Right / Wrong 1 / Wrong 2 / Wrong 3", text);
        Assert.Contains("Marked right: Right", text);
        Assert.EndsWith("What's wrong with it:", text);
    }
}
