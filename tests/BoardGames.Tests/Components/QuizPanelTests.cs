using BoardGames.App.Components.Game;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Quiz;
using BoardGames.App.Core.Services;
using Bunit;
using Xunit;
using static BoardGames.App.Core.Services.SixFeathersRules;

namespace BoardGames.Tests.Components;

public class QuizPanelTests : BunitContext
{
    private readonly SixFeathersRules _rules = new(new Random(3));

    public QuizPanelTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    /// <summary>A game with a question open, for the win if <paramref name="final"/>.</summary>
    private Board Asked(bool final = false)
    {
        var board = new Board(new BoardConfiguration(SixFeathersRules.Size, 3, 1) { Players = 2, Variant = 2 });
        _rules.InitializeBoard(board);
        if (final) foreach (var s in Subjects.All) board.MakeMove(FeatherCell(Player.X, s), Player.X, PieceType.King);
        board.UndoMove(Roost);
        board.SetCount(OwlCell(Player.X), 43);
        _rules.ExecuteMove(board, RollFrom + 1, DieCell, Player.X);
        _rules.ExecuteMove(board, -1, final ? Roost : 44, Player.X);
        if (final) _rules.ExecuteMove(board, -1, NestOf(Subject.Nature), Player.O);
        var read = _rules.GetActions(board, Player.X)[0];
        _rules.ExecuteMove(board, read.From, read.To, Player.X);
        return board;
    }

    private IRenderedComponent<QuizPanel> Show(Board board, bool canAnswer, Action<int?>? answer = null) =>
        Render<QuizPanel>(p => p
            .Add(x => x.Board, board).Add(x => x.CanAnswer, canAnswer).Add(x => x.Turn, 4)
            .Add(x => x.Seats, ["#1976d2", "#d32f2f"]).Add(x => x.NameOf, player => player == Player.X ? "Ann" : "Bob")
            .Add(x => x.OnAnswer, (int? k) => answer?.Invoke(k)));

    [Fact]
    public void An_open_question_shows_its_choices_without_marking_the_right_one()
    {
        var board = Asked();
        int? picked = null;
        var panel = Show(board, canAnswer: true, k => picked = k);
        var choices = panel.FindAll(".quiz-choice");
        Assert.Equal(QuestionNow(board)!.Choices(OrderNow(board)), choices.Select(c => c.QuerySelector("span")!.TextContent));
        Assert.Empty(panel.FindAll(".quiz-right"));
        choices[2].Click();
        Assert.Equal(2, picked);
    }

    [Fact]
    public void Someone_elses_question_cannot_be_answered()
    {
        var panel = Show(Asked(), canAnswer: false);
        Assert.All(panel.FindAll(".quiz-choice"), c => Assert.True(c.HasAttribute("disabled")));
    }

    [Fact]
    public void A_wrong_answer_shows_the_right_one()
    {
        var board = Asked();
        int right = Question.RightAt(OrderNow(board));
        _rules.ExecuteMove(board, -1, FirstChoiceCell + (right + 1) % 4, Player.X);
        var panel = Show(board, canAnswer: false);
        Assert.Contains(QuestionNow(board)!.Right, panel.Find(".quiz-right").TextContent);
        Assert.Contains($"The answer is {QuestionNow(board)!.Right}", panel.Find(".quiz-result").TextContent);
        Assert.Single(panel.FindAll(".quiz-wrong"));
    }

    [Fact]
    public void A_finished_game_shows_the_winners_feathers()
    {
        var board = Asked(final: true);
        Assert.Contains("for the game", Show(board, canAnswer: true).Markup);
        _rules.ExecuteMove(board, -1, FirstChoiceCell + Question.RightAt(OrderNow(board)), Player.X);
        Assert.Equal(6, Show(board, canAnswer: false).FindAll(".quiz-won").Count);
    }

    [Fact]
    public void The_report_button_is_only_shown_after_an_answer()
    {
        Assert.Empty(Show(Asked(), canAnswer: false).FindAll(".quiz-report"));

        var board = Asked();
        _rules.ExecuteMove(board, -1, FirstChoiceCell + Question.RightAt(OrderNow(board)), Player.X);
        Assert.Single(Show(board, canAnswer: false).FindAll(".quiz-report"));
    }

    [Fact]
    public void Report_calls_the_clipboard_helper_once_with_the_question()
    {
        var board = Asked();
        int right = Question.RightAt(OrderNow(board));
        var question = QuestionNow(board)!;
        JSInterop.Setup<string>("bgShare.text", _ => true).SetResult("copied");
        _rules.ExecuteMove(board, -1, FirstChoiceCell + right, Player.X);

        var panel = Show(board, canAnswer: false);
        panel.Find(".quiz-report").Click();

        var call = Assert.Single(JSInterop.Invocations, i => i.Identifier == "bgShare.text");
        var text = Assert.IsType<string>(call.Arguments[0]);
        Assert.Contains(question.Text, text);
        Assert.Contains(question.Id.ToString(), text);
        Assert.Contains(question.Right, text);
        Assert.Contains("Copied", panel.Find(".quiz-report").TextContent);
    }

    [Fact]
    public void A_refused_report_shows_couldnt_copy()
    {
        var board = Asked();
        JSInterop.Setup<string>("bgShare.text", _ => true).SetResult("failed");
        _rules.ExecuteMove(board, -1, FirstChoiceCell + Question.RightAt(OrderNow(board)), Player.X);

        var panel = Show(board, canAnswer: false);
        panel.Find(".quiz-report").Click();

        Assert.Contains("Couldn't copy", panel.Find(".quiz-report").TextContent);
    }

    [Fact]
    public void A_report_handed_to_the_phones_share_sheet_is_not_called_a_failure()
    {
        var board = Asked();
        JSInterop.Setup<string>("bgShare.text", _ => true).SetResult("shared");
        _rules.ExecuteMove(board, -1, FirstChoiceCell + Question.RightAt(OrderNow(board)), Player.X);
        var panel = Show(board, canAnswer: false);
        panel.Find(".quiz-report").Click();
        Assert.DoesNotContain("Couldn't", panel.Markup);
    }

    [Fact]
    public void The_last_question_can_still_be_reported_once_the_next_turn_has_begun()
    {
        var board = Asked();
        var question = QuestionNow(board)!;
        JSInterop.Setup<string>("bgShare.text", _ => true).SetResult("copied");
        _rules.ExecuteMove(board, -1, FirstChoiceCell + (Question.RightAt(OrderNow(board)) + 1) % 4, Player.X);
        var panel = Show(board, canAnswer: false);
        var roll = _rules.GetActions(board, Player.O)[0];
        _rules.ExecuteMove(board, roll.From, roll.To, Player.O);
        panel.Render(p => p.Add(x => x.Turn, 5));
        Assert.Empty(panel.FindAll(".quiz-question"));
        panel.Find(".quiz-report").Click();
        Assert.Contains(question.Text, (string)JSInterop.Invocations.Last(i => i.Identifier == "bgShare.text").Arguments[0]!);
    }
}
