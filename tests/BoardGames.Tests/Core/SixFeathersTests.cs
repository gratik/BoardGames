using BoardGames.App.Core.Models;
using BoardGames.App.Core.Quiz;
using BoardGames.App.Core.Services;
using Xunit;
using static BoardGames.App.Core.Services.SixFeathersRules;

namespace BoardGames.Tests.Core;

public class SixFeathersTests
{
    private readonly SixFeathersRules _rules = new(new Random(5));

    private Board Start(int players = 2, int variant = 0)
    {
        var board = new Board(new BoardConfiguration(SixFeathersRules.Size, 3, 1) { Players = players, Variant = variant });
        _rules.InitializeBoard(board);
        return board;
    }

    private void Roll(Board board, int die) => _rules.ExecuteMove(board, RollFrom + die, DieCell, ToAct(board));
    private void Fly(Board board, int space) => _rules.ExecuteMove(board, -1, space, ToAct(board));

    private void Read(Board board)
    {
        var action = Assert.Single(_rules.GetActions(board, ToAct(board)));
        _rules.ExecuteMove(board, action.From, action.To, ToAct(board));
    }

    private void Answer(Board board, bool right)
    {
        int at = Question.RightAt(OrderNow(board));
        _rules.ExecuteMove(board, -1, FirstChoiceCell + (right ? at : (at + 1) % 4), ToAct(board));
    }

    /// <summary>Puts an owl on a space ready to read its question, however it got there.</summary>
    private void PutOn(Board board, int space)
    {
        var p = ToAct(board);
        int neighbour = Neighbours[space].First(n => n != Roost);
        board.UndoMove(SpaceOf(board, p));
        board.SetCount(OwlCell(p), neighbour);
        Roll(board, 1);
        Fly(board, space);
    }

    private void Win(Board board, Player p, params Subject[] feathers)
    {
        foreach (var s in feathers) board.MakeMove(FeatherCell(p, s), p, PieceType.King);
    }

    [Fact]
    public void The_map_has_every_kind_of_space_and_joins_up()
    {
        var kinds = Enumerable.Range(0, Spaces).GroupBy(KindOf).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(6, kinds[SpaceKind.Nest]);
        Assert.Equal(6, kinds[SpaceKind.SecondWind]);
        Assert.Equal(6, kinds[SpaceKind.YourChoice]);
        Assert.Equal(36, kinds[SpaceKind.Subject]);
        foreach (var s in Subjects.All)
        {
            Assert.Equal(s, SubjectOf(NestOf(s)));
            Assert.Equal(4, Enumerable.Range(0, 36).Count(i => KindOf(i) == SpaceKind.Subject && SubjectOf(i) == s));
            Assert.Equal(2, Enumerable.Range(42, 12).Count(i => SubjectOf(i) == s));
        }
        for (int a = 0; a < Spaces; a++)
        {
            Assert.All(Neighbours[a], b => Assert.Contains(a, Neighbours[b]));
            for (int die = 1; die <= 6; die++) Assert.NotEmpty(Reach(a, die, home: false));
        }
    }

    [Fact]
    public void Flying_goes_exactly_as_far_as_the_die_and_never_straight_back()
    {
        Assert.Equal([2, 34, 42], Reach(0, 2, false)); // either way round the ring, or down the branch
        Assert.DoesNotContain(0, Reach(0, 2, false));
        Assert.DoesNotContain(Roost, Reach(43, 1, home: false));
        Assert.Contains(Roost, Reach(43, 1, home: true));
        Assert.Contains(Roost, Reach(42, 6, home: true)); // no exact roll needed
        Assert.Equal([43, 47, 51], Reach(Roost, 1, false));
    }

    [Fact]
    public void A_right_answer_rolls_again_up_to_three_questions()
    {
        var board = Start();
        for (int k = 1; k <= 3; k++)
        {
            Assert.Equal(Player.X, ToAct(board));
            PutOn(board, 1);
            Read(board);
            Answer(board, right: true);
        }
        Assert.Equal(Player.O, ToAct(board));
        Assert.Equal((3, 3), Record(board, Player.X, SubjectOf(1)!.Value));
        Assert.Equal(0, Feathers(board, Player.X)); // not a nest
    }

    [Fact]
    public void A_nest_wins_its_feather_and_a_wrong_answer_passes_the_turn()
    {
        var board = Start();
        PutOn(board, NestOf(Subject.Nature));
        Read(board);
        Answer(board, right: true);
        Assert.True(HasFeather(board, Player.X, Subject.Nature));
        PutOn(board, NestOf(Subject.Books));
        Read(board);
        Answer(board, right: false);
        Assert.False(HasFeather(board, Player.X, Subject.Books));
        Assert.Equal(Player.O, ToAct(board));
        Assert.True(JustAnswered(board));
        Roll(board, 1);
        Assert.False(JustAnswered(board));
    }

    [Fact]
    public void Running_out_of_time_is_a_wrong_answer_and_only_with_a_timer()
    {
        var timed = Start();
        PutOn(timed, 1);
        Read(timed);
        _rules.ExecuteMove(timed, TimeUpFrom, TurnCell, Player.X);
        Assert.Equal((Player.X, (int?)null, false), LastAnswer(timed));
        Assert.Equal(Player.O, ToAct(timed));

        var untimed = Start(variant: 2);
        PutOn(untimed, 1);
        Read(untimed);
        Assert.Empty(_rules.GetValidDestinations(untimed, TimeUpFrom, Player.X));
    }

    [Fact]
    public void Second_wind_rolls_again_and_your_choice_picks_the_subject()
    {
        var board = Start();
        PutOn(board, 3);
        Assert.Equal((Player.X, Phase.Roll), (ToAct(board), PhaseOf(board)));
        PutOn(board, 36);
        Assert.Equal((Player.X, Phase.ChooseSubject), (ToAct(board), PhaseOf(board)));
        Assert.Equal(6, _rules.GetActions(board, Player.X).Count);
        _rules.ExecuteMove(board, -1, NestOf(Subject.Screen), Player.X);
        Assert.Equal(Subject.Screen, SubjectNow(board));
        Read(board);
        Assert.Equal(Subject.Screen, QuestionNow(board)!.Subject);
    }

    [Fact]
    public void The_last_question_is_picked_by_a_rival_and_can_be_tried_again()
    {
        var board = Start();
        Win(board, Player.X, Subject.Places, Subject.Past, Subject.Nature);
        PutOn(board, Roost);
        Assert.Equal((Player.O, Phase.ChooseSubject), (ToAct(board), PhaseOf(board)));
        _rules.ExecuteMove(board, -1, NestOf(Subject.Games), Player.O);
        Assert.Equal((Player.X, Phase.Read), (ToAct(board), PhaseOf(board)));
        Read(board);
        Answer(board, right: false);
        Assert.Equal((Player.O, Phase.Roll), (ToAct(board), PhaseOf(board)));
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board));

        PutOn(board, 1);
        Read(board);
        Answer(board, right: false);
        Assert.Equal((Player.O, Phase.ChooseSubject), (ToAct(board), PhaseOf(board))); // X waits at the roost
        _rules.ExecuteMove(board, -1, NestOf(Subject.Books), Player.O);
        Read(board);
        Answer(board, right: true);
        Assert.Equal(Player.X.WinFor(), _rules.CheckResult(board));
        Assert.Empty(_rules.GetAvailableMoves(board, Player.X));
    }

    [Fact]
    public void The_full_game_needs_all_six_feathers()
    {
        var board = Start(variant: 1);
        Win(board, Player.X, Subject.Places, Subject.Past, Subject.Nature, Subject.Books, Subject.Screen);
        Assert.False(CanGoHome(board, Player.X));
        Win(board, Player.X, Subject.Games);
        Assert.True(CanGoHome(board, Player.X));
    }

    [Fact]
    public void Questions_do_not_repeat_and_must_fit_the_subject()
    {
        var board = Start();
        var seen = new HashSet<int>();
        for (int k = 0; k < 150; k++)
        {
            PutOn(board, 1);
            Read(board);
            Assert.True(seen.Add(QuestionNow(board)!.Id));
            Answer(board, right: false);
        }
        PutOn(board, 1);
        var other = QuestionBank.All.First(q => q.Subject != SubjectNow(board));
        Assert.Empty(_rules.GetValidDestinations(board, AskFrom + other.Id, ToAct(board)));
    }

    [Fact]
    public void The_question_and_its_answer_are_never_in_a_cell_the_browser_is_sent()
    {
        Assert.True(IsSecret(QuestionCell) && IsSecret(OrderCell) && IsSecret(UsedCells) && IsSecret(FirstQuestionCell));
        Assert.True(PieceVisibility.HidesInformation(GameType.SixFeathers));
        var board = Start();
        PutOn(board, 1);
        var before = board.Clone();
        var ask = _rules.GetActions(board, Player.X)[0];
        Read(board);
        for (int i = 0; i < board.CellCount; i++)
            if (!IsSecret(i) && i is not (TurnCell or AskedCell or AnswerCell)) Assert.Equal(before.GetCount(i), board.GetCount(i));
        Assert.Equal($"Read a question on {Subjects.Name(SubjectOf(1)!.Value)}", _rules.Describe(before, board, ask.From, ask.To, Player.X));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void A_computer_knows_more_easy_questions_and_its_strong_subject(Difficulty level)
    {
        var board = Start();
        var (strong, weak) = Traits(board, Player.X);
        Assert.NotEqual(strong, weak);
        var plain = Subjects.All.First(s => s != strong && s != weak);
        Assert.True(Knows(board, Player.X, plain, 1, level) > Knows(board, Player.X, plain, 3, level));
        Assert.True(Knows(board, Player.X, strong, 2, level) > Knows(board, Player.X, plain, 2, level));
        Assert.True(Knows(board, Player.X, weak, 2, level) < Knows(board, Player.X, plain, 2, level));
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(6, 1)]
    public void Computers_play_a_whole_game(int players, int variant)
    {
        var board = Start(players, variant);
        int moves = 0;
        while (_rules.CheckResult(board) == GameResult.InProgress && moves++ < 5000)
        {
            var p = ToAct(board);
            int move = _rules.ChooseAiMove(board, p, Difficulty.Medium)!.Value;
            _rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
            for (int k = 1; k <= players; k++) Assert.Equal(1, board.GetCount(SpaceOf(board, (Player)k)) >> k - 1 & 1);
        }
        Assert.NotEqual(GameResult.InProgress, _rules.CheckResult(board));
    }

    // ── The other rule sets ─────────────────────────────────────────

    [Theory]
    [InlineData("shaquille oneal", 0)]
    [InlineData("O'Neal", 0)]
    [InlineData("Shaquile O'Neal", 0)]
    [InlineData("bryant", 2)]
    [InlineData("Jordan", null)]
    [InlineData("  ", null)]
    public void A_typed_answer_is_read_kindly(string given, int? choice) =>
        Assert.Equal(choice, TypedAnswer.Match(given, ["Shaquille O'Neal", "Allen Iverson", "Kobe Bryant", "Paul Pierce"]));

    [Fact]
    public void A_typed_answer_must_tell_the_choices_apart_and_get_numbers_right()
    {
        string[] oceans = ["Pacific Ocean", "Atlantic Ocean", "Indian Ocean", "Arctic Ocean"];
        Assert.Equal(0, TypedAnswer.Match("the pacific", oceans));
        Assert.Null(TypedAnswer.Match("ocean", oceans));
        Assert.Equal(1, TypedAnswer.Match("1925", ["1905", "1925", "1814", "1834"]));
        Assert.Null(TypedAnswer.Match("1906", ["1905", "1925", "1814", "1834"]));
        Assert.Equal(0, TypedAnswer.Match("Beyonce", ["Beyoncé", "Rihanna", "Adele", "Shakira"]));
    }

    [Fact]
    public void Every_right_answer_can_be_typed_and_every_subject_has_plenty_to_type()
    {
        foreach (var s in Subjects.All) Assert.True(QuestionBank.Of(s).Count(TypedAnswer.Suits) >= 80, $"{s} has too few.");
        foreach (var q in QuestionBank.All.Where(TypedAnswer.Suits)) Assert.Equal(0, TypedAnswer.Match(q.Right.ToUpperInvariant(), [q.Right, .. q.Wrong]));
    }

    [Fact]
    public void Typing_the_answer_counts_and_a_wrong_one_passes_the_turn()
    {
        var board = Start(variant: 4);
        PutOn(board, 1);
        Read(board);
        Assert.True(TypedAnswer.Suits(QuestionNow(board)!));
        var other = board.Clone();
        var (from, to) = TypedMove(board, QuestionNow(board)!.Right);
        _rules.ExecuteMove(board, from, to, Player.X);
        Assert.True(LastAnswer(board).Right);
        Assert.Equal(Player.X, ToAct(board));
        (from, to) = TypedMove(other, "no idea at all");
        Assert.Equal(TypedWrongFrom, from);
        var before = other.Clone();
        _rules.ExecuteMove(other, from, to, Player.X);
        Assert.Equal((Player.X, (int?)null, false), LastAnswer(other));
        Assert.False(RanOut(other));
        Assert.Equal("Answered wrong", _rules.Describe(before, other, from, to, Player.X));
        Assert.Equal(Player.O, ToAct(other));
        Assert.Empty(_rules.GetValidDestinations(Start(), TypedWrongFrom, Player.X));
    }

    [Fact]
    public void Rolling_on_has_no_limit_and_the_roost_must_be_reached_exactly()
    {
        var board = Start(variant: 6);
        for (int k = 0; k < 6; k++)
        {
            PutOn(board, 1);
            Read(board);
            Answer(board, right: true);
            Assert.Equal(Player.X, ToAct(board));
        }
        Assert.Contains(Roost, Reach(43, 1, home: true, exact: true));
        Assert.DoesNotContain(Roost, Reach(43, 2, home: true, exact: true));
        for (int s = 0; s < Spaces; s++) for (int die = 1; die <= 6; die++) Assert.NotEmpty(Reach(s, die, home: true, exact: true));
    }

    [Fact]
    public void Question_packs_keep_to_their_difficulty()
    {
        foreach (var (variant, allowed) in new[] { (8, new[] { 1, 2 }), (9, new[] { 2, 3 }) })
            for (int k = 0; k < 30; k++)
            {
                var board = Start(variant: variant);
                PutOn(board, k % 2 == 0 ? 1 : 2);
                Read(board);
                Assert.Contains(QuestionNow(board)!.Difficulty, allowed);
            }
    }

    [Fact]
    public void Pairs_pool_their_feathers()
    {
        var board = Start(players: 4, variant: 10);
        Assert.Equal(Player.P3, PartnerOf(board, Player.X));
        Assert.Equal(Player.O, PartnerOf(board, Player.P4));
        Win(board, Player.X, Subject.Places, Subject.Past);
        Win(board, Player.P3, Subject.Past, Subject.Nature);
        Assert.Equal(3, Feathers(board, Player.X));
        Assert.Equal(3, Feathers(board, Player.P3));
        Assert.Equal(0, Feathers(board, Player.O));
        Assert.Equal(Player.P5, PartnerOf(Start(players: 6, variant: 10), Player.O));
        Assert.Equal(Player.None, PartnerOf(Start(players: 3, variant: 10), Player.O));
    }

    [Theory]
    [InlineData(5, 2)]
    [InlineData(7, 3)]
    [InlineData(9, 2)]
    [InlineData(10, 4)]
    public void The_other_rule_sets_play_to_the_end(int variant, int players)
    {
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
        {
            var board = Start(players, variant);
            for (int moves = 0; _rules.CheckResult(board) == GameResult.InProgress; moves++)
            {
                Assert.True(moves < 6000, "The game should end.");
                var p = ToAct(board);
                int m = _rules.ChooseAiMove(board, p, level)!.Value;
                var before = board.Clone();
                _rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
                Assert.NotNull(_rules.Describe(before, board, m / 10000 - 1, m % 10000, p));
            }
        }
    }
}
