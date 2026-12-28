using System;
using System.Collections.Generic;
using System.Linq;
using Q = BoardGames.App.Core.Services.FaceFactsQuestion;
using R = BoardGames.App.Core.Services.FaceFactsRules;

namespace BoardGames.Tests.Core;

/// <summary>Face Facts with typed questions: reading them, asking them, and the computer.</summary>
public class FaceFactsTypedTests
{
    private static (R Rules, Board Board) NewGame(int variant = R.Typed, int seed = 7)
    {
        var rules = new R(new Random(seed));
        var board = new Board(new BoardConfiguration(R.Size, R.Size) { Players = 2, Variant = variant });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, R.DealFrom + seed, R.TurnCellOf(board), Player.X);
        return (rules, board);
    }

    private static Player Other(Player p) => p == Player.X ? Player.O : Player.X;
    private static int[] Standing(Board board, Player p) => [.. Enumerable.Range(0, R.People).Where(k => board.GetPiece(R.FrameCell(p, k)) == PieceType.Pawn)];
    private static int Person(int k, params int[] facts) => facts.Aggregate(k << R.Questions + 2, (p, f) => p | 1 << f);

    [Fact]
    public void EveryQuestionHasItsOwnNumber()
    {
        var seen = new HashSet<Q>();
        for (int code = 0; code < Q.Codes; code++)
        {
            var q = Q.FromCode(code);
            Assert.True(seen.Add(q));
            Assert.Equal(code, q.Code);
            Assert.InRange(q.First, 0, Q.FactCount - 1);
            Assert.InRange(q.Second, -1, Q.FactCount - 1);
            Assert.NotEqual(q.First, q.Second);
        }
        Assert.False(Q.IsCode(-1));
        Assert.False(Q.IsCode(Q.Codes));
        Assert.True(R.TypeFrom + Q.Codes < R.DealFrom);
    }

    [Theory]
    // Each card, asked as the card asks it, and other words for the same.
    [InlineData("Do they have black hair?", 0)]
    [InlineData("Is their hair brown?", 1)]
    [InlineData("blond hair", 2)]
    [InlineData("Is she blonde?", 2)]
    [InlineData("Are they a redhead?", 3)]
    [InlineData("Is he ginger", 3)]
    [InlineData("are they red-haired?", 3)]
    [InlineData("white hair", 4)]
    [InlineData("GREY HAIR??", 4)]
    [InlineData("Is he bald?", 5)]
    [InlineData("Do they have no hair?", 5)]
    [InlineData("Is their hair long", 6)]
    [InlineData("curls", 7)]
    [InlineData("Do they have blue eyes?", 8)]
    [InlineData("Are their eyes blue?", 8)]
    [InlineData("Does your person wear spectacles?", 9)]
    [InlineData("Is there a cap on their face", 10)]
    [InlineData("bearded", 11)]
    [InlineData("a mustache", 12)]
    [InlineData("an earring", 13)]
    [InlineData("a bowtie", 14)]
    [InlineData("pink cheeks", 15)]
    [InlineData("Is his nose big?", 16)]
    [InlineData("freckled", 17)]
    [InlineData("Are they smiling?", 18)]
    [InlineData("Does their name begin with A?", 19)]
    [InlineData("name starts with the letter q", 35)]
    [InlineData("Is the first letter of their name Z?", 44)]
    [InlineData("initial b", 20)]
    // The opposite.
    [InlineData("Do they not wear a hat?", 10, true)]
    [InlineData("They don’t wear a hat", 10, true)]
    [InlineData("without glasses", 9, true)]
    [InlineData("Do they have any hair?", 5, true)]
    [InlineData("Do they have hair?", 5, true)]
    [InlineData("brown eyes", 8, true)]
    [InlineData("a small nose", 16, true)]
    [InlineData("no small nose", 16)]
    [InlineData("Is their hair not red?", 3, true)]
    [InlineData("Does their name not start with K?", 29, true)]
    // Two things.
    [InlineData("red hair and a hat", 3, false, 10, false, true)]
    [InlineData("Do they have red hair, or do they wear a hat?", 3, false, 10, false, false)]
    [InlineData("glasses & beard", 9, false, 11, false, true)]
    [InlineData("glasses, beard", 9, false, 11, false, true)]
    [InlineData("a beard with glasses", 11, false, 9, false, true)]
    [InlineData("a hat but no glasses", 10, false, 9, true, true)]
    [InlineData("a hat without glasses", 10, false, 9, true, true)]
    [InlineData("a hat or no glasses", 10, false, 9, true, false)]
    [InlineData("no hat and no beard", 10, true, 11, true, true)]
    [InlineData("no hat or no beard", 10, true, 11, true, false)]
    [InlineData("not a hat and glasses", 10, true, 9, false, true)]
    [InlineData("either a beard or a moustache", 11, false, 12, false, false)]
    [InlineData("neither a hat nor glasses", 10, true, 9, true, true)]
    [InlineData("long red hair", 6, false, 3, false, true)]
    [InlineData("long and curly hair", 6, false, 7, false, true)]
    [InlineData("Do they have red or brown hair?", 3, false, 1, false, false)]
    [InlineData("Is their hair black or white?", 0, false, 4, false, false)]
    [InlineData("name begins with A or name begins with B", 19, false, 20, false, false)]
    [InlineData("Does their name begin with A or B?", 19, false, 20, false, false)]
    [InlineData("name begins with b or a hat", 20, false, 10, false, false)]
    public void ATypedQuestionIsRead(string typed, int first, bool notFirst = false, int second = -1, bool notSecond = false, bool both = false)
    {
        var read = Q.TryRead(typed, out string problem);
        Assert.Equal("", problem);
        Assert.Equal(new Q(first, notFirst, second, notSecond, both), read);
        Assert.Equal(read, Q.TryRead(read!.Value.Words, out _)); // what is shown back means the same
    }

    [Theory]
    [InlineData("", "Ask about")]
    [InlineData("   ?!", "Ask about")]
    [InlineData("hair", "\"hair\"")]
    [InlineData("do they have", "Ask about")]
    // Never a question near to the one that was asked.
    [InlineData("Do they have green eyes?", "\"green\"")]
    [InlineData("Do they have blue hair?", "\"blue\"")]
    [InlineData("short hair", "\"short\"")]
    [InlineData("a big hat", "\"big\"")]
    [InlineData("a red hat", "\"red\"")]
    [InlineData("a red nose", "\"red\"")]
    [InlineData("a white beard", "\"white\"")]
    [InlineData("a long nose", "\"long\"")]
    [InlineData("beardless", "\"beardless\"")]
    [InlineData("that person", "\"that\"")]
    [InlineData("hatter", "\"hatter\"")]
    [InlineData("Is it Rosa?", "\"rosa\"")]
    [InlineData("очки", "\"очки\"")]
    [InlineData("name begins with 1", "\"name\"")]
    [InlineData("name begins with ab", "\"name\"")]
    // Anything that could be meant in two ways.
    [InlineData("no hat or beard", "each thing")]
    [InlineData("without glasses or a hat", "each thing")]
    [InlineData("no long red hair", "each thing")]
    [InlineData("name not beginning with a", "\"name\"")]
    [InlineData("their name does not begin with a", "\"name\"")]
    [InlineData("name not begins with a or b", "each thing")]
    [InlineData("not red or brown hair", "each thing")]
    [InlineData("is their hair not long or curly", "each thing")]
    [InlineData("Don't they wear a hat?", "yes or a no")]
    [InlineData("Doesn’t their name begin with A?", "yes or a no")]
    [InlineData("a hat, no?", "missing")]
    [InlineData("glasses not", "missing")]
    [InlineData("a hat and", "missing")]
    [InlineData("not without a hat", "\"without\"")]
    [InlineData("and a hat", "\"and\"")]
    [InlineData("a hat and or glasses", "\"or\"")]
    [InlineData("neither a hat or glasses", "nor")]
    [InlineData("neither a hat", "nor")]
    [InlineData("a hat nor glasses", "neither")]
    [InlineData("hat and glasses and beard", "two things")]
    [InlineData("hat and glasses or beard", "two things")]
    [InlineData("long curly red hair", "\"long\"")]
    [InlineData("glasses and spectacles", "twice")]
    [InlineData("blue eyes or brown eyes", "twice")]
    public void WhatIsNotUnderstoodIsRefused(string typed, string says)
    {
        Assert.Null(Q.TryRead(typed, out string problem));
        Assert.Contains(says, problem);
    }

    [Fact]
    public void ALongTextIsRefused() => Assert.Null(Q.TryRead("hat " + new string('a', 200), out _));

    [Fact]
    public void EveryQuestionIsReadBackFromItsOwnWords()
    {
        for (int code = 0; code < Q.Codes; code++)
        {
            var q = Q.FromCode(code);
            // "Not this, or that" is refused when typed, since it is mostly meant otherwise.
            if (q is { NotFirst: true, NotSecond: false, Both: false, Second: >= 0 }) continue;
            Assert.Equal(q, Q.TryRead(q.Words, out _));
        }
    }

    [Fact]
    public void AQuestionFitsWhoItShould()
    {
        int hat = Person(0, 10), redHat = Person(1, 3, 10), red = Person(1, 3), neither = Person(25);
        int[] all = [hat, redHat, red, neither];
        void Fits(Q q, params int[] who) => Assert.Equal(who, all.Where(q.Fits));
        Fits(new(10), hat, redHat);
        Fits(new(10, true), red, neither);
        Fits(new(3, false, 10, false, true), redHat);
        Fits(new(3, false, 10), hat, redHat, red);
        Fits(new(3, false, 10, true, true), red);
        Fits(new(3, true, 10, true, true), neither);
        Fits(new(Q.LetterA), hat);          // Ada
        Fits(new(Q.LetterA + 1), redHat, red); // Bram
        Fits(new(Q.LetterA + 25), neither); // Zack
    }

    [Fact]
    public void AskingDropsEveryoneTheAnswerRulesOut()
    {
        for (int seed = 0; seed < 40; seed++)
        {
            var (rules, board) = NewGame(seed: seed);
            var asker = R.ToAct(board);
            var q = Q.TryRead(seed % 2 == 0 ? "red hair or a hat" : "no hat and no beard", out _)!.Value;
            int hidden = board.GetCount(R.HiddenCell(Other(asker)));
            int[] left = [.. Standing(board, asker).Where(k => q.Fits(board.GetCount(R.FrameCell(asker, k))) == q.Fits(hidden))], theirs = Standing(board, Other(asker));
            var before = board.Clone();
            Assert.True(rules.IsLegalAction(board, R.TypeFrom + q.Code, R.TurnCellOf(board), asker));
            rules.ExecuteMove(board, R.TypeFrom + q.Code, R.TurnCellOf(board), asker);
            Assert.Equal(left, Standing(board, asker));
            Assert.Equal(theirs, Standing(board, Other(asker)));
            Assert.Equal((Other(asker), left.Length), (R.ToAct(board), board.GetCount(R.LeftCell(asker))));
            string answer = q.Fits(hidden) ? "Yes" : "No";
            Assert.Equal($"{q.Words} {answer}, {24 - left.Length} ruled out", rules.Describe(before, board, R.TypeFrom + q.Code, R.TurnCellOf(board), asker));
            Assert.StartsWith($"{asker} asked: {q.Words} {answer}. ", rules.DescribePhase(board, R.ToAct(board), p => $"{p}"));
            // And after the other has clicked a card, the asker is told their own answer again.
            int card = Enumerable.Range(0, R.Questions).First(k => rules.IsLegalAction(board, -1, R.QuestionCell(k), Other(asker)));
            rules.ExecuteMove(board, -1, R.QuestionCell(card), Other(asker));
            string hint = rules.DescribePhase(board, asker, p => $"{p}")!;
            Assert.StartsWith($"The answer to \"{q.Words}\" was {answer.ToLowerInvariant()}. {Other(asker)} asked: ", hint);
            if (left.Length > 1) Assert.Contains("type one of your own", hint);
        }
    }

    [Fact]
    public void AQuestionThatTellsNothing_OrInAnotherRuleSet_CannotBeAsked()
    {
        var (rules, board) = NewGame();
        var p = R.ToAct(board);
        bool Can(Board b, Q q) => rules.IsLegalAction(b, R.TypeFrom + q.Code, R.TurnCellOf(b), R.ToAct(b));
        Assert.False(Can(board, new(0, false, 1, false, true))); // black and brown hair at once
        Assert.Contains("false of everyone", R.WhyNot(board, p, new(0, false, 1, false, true)));
        Assert.Contains("true of everyone", R.WhyNot(board, p, new(0, true, 1, true)));
        Assert.True(Can(board, new(10, true)));
        Assert.False(rules.IsLegalAction(board, R.TypeFrom + Q.Codes, R.TurnCellOf(board), p));
        for (int variant = 0; variant < R.Typed; variant++) Assert.False(Can(NewGame(variant).Board, new(10, true)));
        Assert.False(R.MayType(new Board(new BoardConfiguration(R.Size, R.Size) { Players = 2, Variant = R.Typed }))); // before the deal
    }

    [Fact]
    public void AHintSaysWhatToType()
    {
        var (rules, board) = NewGame();
        var hints = new BoardGames.App.Core.Hints.HintExplainer(rules);
        Assert.Equal("type \"Do they wear a hat, or do they not wear glasses?\"", hints.Explain(board, R.ToAct(board), R.TypeFrom + new Q(10, false, 9, true).Code, R.TurnCellOf(board)).Move);
        Assert.Null(hints.Explain(board, R.ToAct(board), -1, R.QuestionCell(3)).Move); // a card is marked instead
    }

    [Fact]
    public void AJoinedQuestionFromTheCards_IsStillToldInItsOwnWords()
    {
        // The last two cards together make the highest number an answer had before typed ones came.
        var (rules, board) = NewGame(3);
        var p = R.ToAct(board);
        rules.ExecuteMove(board, -1, R.QuestionCell(17), p);
        rules.ExecuteMove(board, -1, R.QuestionCell(18), p);
        rules.ExecuteMove(board, -1, R.QuestionCell(9), Other(p));
        rules.ExecuteMove(board, R.AskFrom, R.QuestionCell(9), Other(p));
        Assert.StartsWith("The answer to \"Do they have freckles, or do they have a big smile?\" was ", rules.DescribePhase(board, p, x => $"{x}"));
    }

    private static (Player Winner, int Typed) PlayOut(int seed, Difficulty x, Difficulty o)
    {
        var (rules, board) = NewGame(seed: seed);
        int typed = 0;
        for (int k = 0; k < 200 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            var p = R.ToAct(board);
            int move = rules.ChooseAiMove(board, p, p == Player.X ? x : o)!.Value, from = move / 10000 - 1, to = move % 10000;
            Assert.True(rules.IsLegalAction(board, from, to, p));
            if (from >= R.TypeFrom) typed++;
            rules.ExecuteMove(board, from, to, p);
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
        return ((Player)board.GetCount(R.WinnerCell), typed);
    }

    [Theory, InlineData(Difficulty.Medium, Difficulty.Easy), InlineData(Difficulty.Hard, Difficulty.Medium)]
    public void TheStrongerComputerWinsMore(Difficulty stronger, Difficulty weaker)
    {
        int wins = 0, typed = 0;
        for (int seed = 0; seed < 400; seed++)
        {
            var strong = seed % 2 == 0 ? Player.X : Player.O;
            var (winner, asked) = PlayOut(seed, strong == Player.X ? stronger : weaker, strong == Player.X ? weaker : stronger);
            if (winner == strong) wins++;
            typed += asked;
        }
        Assert.True(wins > 215, $"{stronger} won {wins} of 400");
        Assert.True(typed > 400, $"{typed} typed");
    }

    [Theory, InlineData(Difficulty.Easy), InlineData(Difficulty.Medium), InlineData(Difficulty.Hard)]
    public void TheComputerDoesNotLookAtWhoIsHidden(Difficulty level)
    {
        for (int seed = 0; seed < 30; seed++)
        {
            var (rules, board) = NewGame(seed: seed);
            var (twin, other) = NewGame(seed: seed);
            var p = R.ToAct(board);
            int now = board.GetCount(R.HiddenCell(Other(p)));
            other.SetCount(R.HiddenCell(Other(p)), Enumerable.Range(0, R.People).Select(k => board.GetCount(R.FrameCell(p, k))).First(c => c != now));
            Assert.Equal(rules.ChooseAiMove(board, p, level), twin.ChooseAiMove(other, p, level));
        }
    }
}
