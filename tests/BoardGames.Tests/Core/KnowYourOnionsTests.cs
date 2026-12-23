using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Quiz;
using BoardGames.App.Core.Services;
using Xunit;
using static BoardGames.App.Core.Services.KnowYourOnionsRules;

namespace BoardGames.Tests.Core;

public class KnowYourOnionsTests
{
    private readonly KnowYourOnionsRules _rules = new(new Random(5));

    private Board Start(int players = 2, int variant = 0)
    {
        var board = new Board(new BoardConfiguration(KnowYourOnionsRules.Size, 3, 1) { Players = players, Variant = variant });
        _rules.InitializeBoard(board);
        return board;
    }

    private void Play(Board board, int from, int to) => _rules.ExecuteMove(board, from, to, board[TurnCell]);

    private void Host(Board board, Func<Player, Difficulty?>? computer = null)
    {
        var next = Assert.NotNull(_rules.NextHostMove(board, computer ?? (_ => null)));
        Play(board, next.From, next.To);
    }

    /// <summary>A show with its first question up (always a straight one).</summary>
    private Board FirstQuestion(int players = 2, int variant = 0)
    {
        var board = Start(players, variant);
        Play(board, StartFrom + 77, TurnCell);
        Host(board);
        return board;
    }

    private void Buzz(Board board, Player p, int tenths = 0) => Play(board, BuzzFrom(p, tenths), PodiumCell(p));
    private void Answer(Board board, bool right)
    {
        int at = RightAt(board), count = PhaseOf(board) == Phase.Sort ? 3 : 4;
        Play(board, -1, FirstChoiceCell + (right ? at : Enumerable.Range(0, count).First(k => k != at && !IsStruck(board, k))));
    }

    /// <summary>Plays on, nobody buzzing, until a question of this round is up.</summary>
    private Board UntilRound(Round round, int players = 2, int variant = 0)
    {
        var board = FirstQuestion(players, variant);
        for (int k = 0; k < 400 && !(RoundOf(board) == round && PhaseOf(board) is Phase.Listen or Phase.Sort or Phase.Chop or Phase.Answer); k++)
        {
            if (!IsTimed(board) && PhaseOf(board) == Phase.Answer) Play(board, DontKnowFrom, TurnCell);
            else if (!IsTimed(board) && PhaseOf(board) == Phase.Reveal) Play(board, SkipFrom + 1, TurnCell);
            else Host(board, _ => null);
        }
        Assert.Equal(round, RoundOf(board));
        return board;
    }

    [Fact]
    public void EveryQuestionIsWhole()
    {
        Assert.All(OnionBank.All, q =>
        {
            var why = $"question {q.Id}";
            Assert.True(q.LeadIn.Length > 0 && q.Text.Length > 0, why);
            Assert.All(q.Sources, s => Assert.StartsWith("https://", s));
            switch (q.Round)
            {
                case Round.ThisThat:
                    Assert.Equal(Names, q.Names.Count);
                    Assert.Equal(3, q.Names.Select(n => n.Answer).Distinct().Count());
                    Assert.All(q.Names, n => Assert.True(n.Line.Length > 0, why));
                    Assert.Contains(" | ", q.Text);
                    break;
                case Round.Chop:
                    Assert.Equal(Prompts, q.Prompts.Count);
                    Assert.Equal(Prompts, q.Prompts.Select(p => p.Match).Distinct().Count());
                    break;
                default:
                    Assert.Equal(4, q.Choices.Select(c => c.Text).Distinct().Count());
                    Assert.Single(q.Choices, c => c.Right);
                    Assert.All(q.Choices, c => Assert.True(c.Line.Length > 0, why));
                    Assert.True(q.Silence.Length > 0, why);
                    Assert.Equal(q.Round == Round.Mangled ? 2 : 0, q.Hints.Count);
                    Assert.True(q.Round == Round.Mangled || q.Fact.Length > 0, why);
                    break;
            }
        });
        // Enough of each for a full show several times over.
        Assert.True(OnionBank.All.Count >= 200);
        Assert.True(OnionBank.Of(Round.Straight).Count >= 120);
        Assert.True(OnionBank.Of(Round.Mangled).Count >= 32);
        Assert.All([Round.Fib, Round.ThisThat, Round.Chop], r => Assert.True(OnionBank.Of(r).Count >= 16));
    }

    [Fact]
    public void AShowNeverOpensWithASpecialRound()
    {
        for (int seed = 0; seed < 200; seed++)
        {
            var full = Running(seed, true);
            Assert.Equal(Round.Straight, full[0]);
            Assert.Equal([6, 2, 1, 1], new[] { Round.Straight, Round.Mangled, Round.Fib, Round.ThisThat }.Select(r => full.Count(x => x == r)));
            Assert.Equal(5, Running(seed, false).Count);
        }
    }

    [Fact]
    public void TheShowWaitsForAPersonToStartIt_ButNotForComputers()
    {
        var board = Start();
        Assert.Null(_rules.NextHostMove(board, p => p == Player.X ? null : Difficulty.Medium));
        Assert.NotNull(_rules.NextHostMove(board, _ => Difficulty.Medium));
        Assert.Equal(Player.None, _rules.SeatOf(board, StartFrom + 3));
    }

    [Fact]
    public void TheValueHolds_ThenFallsToHalf()
    {
        var board = FirstQuestion();
        Assert.Equal(1000, ValueAt(board, 0));
        Assert.Equal(1000, ValueAt(board, ValueHolds));
        Assert.Equal(750, ValueAt(board, (ValueHolds + ValueHalf) / 2));
        Assert.Equal(500, ValueAt(board, ValueHalf));
        Assert.Equal(500, ValueAt(board, BuzzersClose));
    }

    [Fact]
    public void OnlyTheFirstToBuzzAnswers_AndWinsTheValue()
    {
        var board = FirstQuestion(3);
        Buzz(board, Player.P3, 105);

        Assert.Equal(Phase.Answer, PhaseOf(board));
        Assert.Equal(Player.P3, Answering(board));
        Assert.Empty(_rules.GetValidDestinations(board, BuzzFrom(Player.X, 106), Player.P3)); // too late
        Assert.Equal(Player.P3, _rules.SeatOf(board, -1));

        Answer(board, true);
        Assert.Equal(750, Score(board, Player.P3));
        Assert.Equal(750, ShownScore(board, Player.P3));
        Assert.Equal(Phase.Reveal, PhaseOf(board));
    }

    [Fact]
    public void AWrongAnswerCosts_AndTheOthersMayBuzz()
    {
        var board = FirstQuestion(2);
        Buzz(board, Player.X, 10);
        Answer(board, false);

        Assert.Equal(-1000, Score(board, Player.X)); // below zero
        Assert.Equal(Phase.Listen, PhaseOf(board));
        Assert.Empty(_rules.GetValidDestinations(board, BuzzFrom(Player.X, 20), Player.X));
        Assert.Empty(_rules.GetValidDestinations(board, BuzzFrom(Player.O, 9), Player.X)); // the clock never runs back

        Buzz(board, Player.O, 105);
        Answer(board, false); // a different wrong one: the first is struck out
        Assert.Equal(-750, Score(board, Player.O));
        Assert.Equal(Phase.Reveal, PhaseOf(board)); // nobody left
    }

    [Fact]
    public void SilenceAfterABuzzCostsToo_AndSilenceFromEveryoneIsFree()
    {
        var board = FirstQuestion();
        Buzz(board, Player.X);
        Assert.Equal(new HostMove(5000, TimeUpFrom, TurnCell), _rules.NextHostMove(board, _ => null));
        Host(board);
        Assert.Equal(-1000, Score(board, Player.X));
        Assert.Equal(Outcome.TimedOut, LastAnswer(board).Outcome);

        Host(board); // the other never buzzes
        Assert.Equal(Phase.Reveal, PhaseOf(board));
        Assert.Equal(0, Score(board, Player.O));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnOnionMakesTheRivalAnswer_OnceAShow(bool right)
    {
        var board = FirstQuestion(3);
        Play(board, PassFrom + 1, PodiumCell(Player.P3));

        Assert.Equal(Player.P3, Answering(board));
        Assert.False(HasOnion(board, Player.X));
        Assert.Equal(8000, AnswerMs(board));
        Answer(board, right);

        Assert.Equal(right ? 1000 : -1000, Score(board, Player.P3));
        Assert.Equal(right ? -1000 : 1000, Score(board, Player.X));
        Assert.Equal(Phase.Reveal, PhaseOf(board)); // nobody else gets a go
        Host(board);
        Host(board);
        Assert.False(CanPass(board, Player.X));
    }

    [Fact]
    public void TheOnionCanOnlyBePassedBeforeAnyoneHasAnswered()
    {
        var board = FirstQuestion(3);
        Buzz(board, Player.X);
        Answer(board, false);
        Assert.False(CanPass(board, Player.O));
    }

    [Fact]
    public void WhoeverIsLastSortsTheNames()
    {
        var board = FirstQuestion(3);
        Buzz(board, Player.O);
        Answer(board, false);
        for (int k = 0; k < 200 && RoundOf(board) != Round.ThisThat; k++) Host(board);

        Assert.Equal(Player.O, Answering(board));
        int before = Score(board, Player.O), each = Worth(board) / 5;
        for (int k = 0; k < Names; k++) Answer(board, k < 5);
        Assert.Equal(before + 3 * each, Score(board, Player.O));
        Assert.Equal(5, Passing(board));
        Assert.Equal(Phase.Reveal, PhaseOf(board));
    }

    [Fact]
    public void TheChop_PaysForTheRightMatch_AndHidesTheScores()
    {
        var board = UntilRound(Round.Chop);
        while (Passing(board) != RightAt(board)) Host(board);
        Buzz(board, Player.X);
        Assert.Equal(2000, Score(board, Player.X));
        Assert.Equal(0, ShownScore(board, Player.X));
        Assert.Equal(Phase.Chopped, PhaseOf(board));
        Host(board);
        Assert.Equal(1, Step(board));

        int wrong = RightAt(board) == 0 ? 1 : 0;
        while (Passing(board) != wrong) Host(board);
        Buzz(board, Player.X);
        Assert.Equal(0, Score(board, Player.X));
        Host(board);
        Assert.False(CanBuzz(board, Player.X)); // out until the next word
        Assert.True(CanBuzz(board, Player.O));

        for (int k = 0; k < 60 && PhaseOf(board) != Phase.Over; k++) Host(board);
        Assert.Equal(0, ShownScore(board, Player.X)); // the podiums show them again
        Assert.True(_rules.CheckResult(board).IsWin()); // the other sorted names in silence, which costs
    }

    [Fact]
    public void WithNoTimer_PlayersAnswerInTurn_AndMayDecline()
    {
        var board = FirstQuestion(2, variant: 2);
        Assert.Equal(Player.X, Answering(board));
        Assert.Null(_rules.NextHostMove(board, _ => null)); // all the time in the world
        Assert.Empty(_rules.GetValidDestinations(board, TimeUpFrom, Player.X));
        Play(board, DontKnowFrom, TurnCell);
        Assert.Equal(0, Score(board, Player.X));
        Assert.Equal(Player.O, Answering(board));
        Answer(board, true);
        Assert.Equal(1000, Score(board, Player.O));

        Play(board, SkipFrom + 1, TurnCell);
        Host(board);
        if (PhaseOf(board) == Phase.Answer) Assert.Equal(Player.O, Answering(board)); // the first go moves round
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    [InlineData(4, 1)]
    [InlineData(4, 2)]
    [InlineData(3, 3)]
    public void ComputersPlayAWholeShow_AndNoQuestionComesTwice(int players, int variant)
    {
        for (int seed = 0; seed < 15; seed++)
        {
            var rules = new KnowYourOnionsRules(new Random(seed));
            var board = new Board(new BoardConfiguration(KnowYourOnionsRules.Size, 3, 1) { Players = players, Variant = variant });
            rules.InitializeBoard(board);
            var asked = new List<int>();
            int moves = 0;
            while (rules.CheckResult(board) == GameResult.InProgress)
            {
                var next = Assert.NotNull(rules.NextHostMove(board, _ => (Difficulty)(seed % 3)));
                Assert.True(next.DelayMs >= 0);
                Assert.NotEmpty(rules.GetAvailableMoves(board, board[TurnCell]));
                if (PhaseOf(board) == Phase.Ready) asked.Add(next.From - AskFrom);
                Assert.InRange(next.From, -1, 213_999);
                rules.ExecuteMove(board, next.From, next.To, board[TurnCell]);
                Assert.NotNull(OnionScript.Say(board, p => p.ToString()));
                Assert.True(++moves < 400);
            }
            Assert.Equal(asked.Count, asked.Distinct().Count());
            Assert.Equal(Questions(board) + 1, asked.Count);
        }
    }

    [Fact]
    public void AComputerDoesNotChangeItsMindWhenAsked_Again()
    {
        var board = FirstQuestion(4, 1);
        var first = _rules.NextHostMove(board, _ => Difficulty.Hard);
        Assert.Equal(first, _rules.NextHostMove(board, _ => Difficulty.Hard));
    }

    [Fact]
    public void ABuzzIsTimedByWhoeverRunsTheShow()
    {
        var board = FirstQuestion();
        Assert.Equal(BuzzFrom(Player.O, 42), _rules.Stamp(board, BuzzFrom(Player.O, 0), TimeSpan.FromSeconds(4.25)));
        Assert.Equal(-1, _rules.Stamp(board, -1, TimeSpan.FromSeconds(4)));
    }

    [Fact]
    public void WhatIsStillSecretStaysOnTheServer()
    {
        Assert.All([FirstScoreCell, QuestionCell, OrderCell, SeedCell, UsedCells, 255], c => Assert.True(IsSecret(c)));
        Assert.All([TurnCell, PodiumCell(Player.P4), FirstChoiceCell], c => Assert.False(IsSecret(c)));
    }

    // ── Typed titles, everyone answering, and six players ───────────

    /// <summary>A show of this kind, moved on by the host and computers until <paramref name="round"/> is asked.</summary>
    private Board Until(int variant, Round round, int players = 2)
    {
        for (int seed = 0; ; seed++)
        {
            var board = new Board(new BoardConfiguration(KnowYourOnionsRules.Size, 3, 1) { Players = players, Variant = variant });
            _rules.InitializeBoard(board);
            Play(board, StartFrom + seed, TurnCell);
            while (PhaseOf(board) != Phase.Over)
            {
                if (RoundOf(board) == round && PhaseOf(board) is Phase.Listen or Phase.Everyone) return board;
                var m = _rules.NextHostMove(board, _ => Difficulty.Medium)!.Value;
                Play(board, m.From, m.To);
            }
        }
    }

    [Fact]
    public void A_mangled_title_can_be_typed()
    {
        var board = Until(4, Round.Mangled);
        Play(board, BuzzFrom(Player.X, Clock(board)), PodiumCell(Player.X));
        Assert.Equal(15_000, AnswerMs(board));
        var other = board.Clone();
        int score = Score(board, Player.X);
        var (from, to) = TypedMove(board, Choices(board)[RightAt(board)].ToLowerInvariant());
        Play(board, from, to);
        Assert.Equal(Outcome.Right, LastAnswer(board).Outcome);
        Assert.True(Score(board, Player.X) > score);
        (from, to) = TypedMove(other, "something else entirely");
        Assert.Equal((TypedWrongFrom, TurnCell), (from, to));
        Play(other, from, to);
        Assert.Equal(Outcome.Wrong, LastAnswer(other).Outcome);
        Assert.Equal(Phase.Listen, PhaseOf(other)); // the others may buzz
        Assert.NotEqual("", OnionScript.Say(other, p => p.ToString()));
    }

    [Fact]
    public void Everyone_answers_in_secret_and_all_are_settled_at_once()
    {
        var board = Until(6, Round.Straight, players: 3);
        int right = RightAt(board), wrong = (right + 1) % 4;
        var scores = new[] { Player.X, Player.O, Player.P3 }.ToDictionary(p => p, p => Score(board, p));
        int stake = ValueAt(board, 0), late = ValueAt(board, 180);
        Assert.False(CanBuzz(board, Player.X));
        Play(board, PickBy(Player.O, 0), FirstChoiceCell + right);
        Assert.False(CanPick(board, Player.O));
        Assert.Equal(Phase.Everyone, PhaseOf(board));
        Assert.Equal(scores[Player.O], ShownScore(board, Player.O)); // nothing given away yet
        Play(board, PickBy(Player.X, 20), FirstChoiceCell + wrong);
        Play(board, PickBy(Player.P3, 180), FirstChoiceCell + right);
        Assert.Equal(Phase.Reveal, PhaseOf(board));
        Assert.Equal(stake, Score(board, Player.O) - scores[Player.O]);
        Assert.Equal(-stake, Score(board, Player.X) - scores[Player.X]);
        Assert.Equal(late, Score(board, Player.P3) - scores[Player.P3]);
        Assert.Equal((Player.O, Outcome.Right), (LastAnswer(board).By, LastAnswer(board).Outcome));
        Assert.True(IsStruck(board, wrong));
    }

    [Fact]
    public void Everyones_time_runs_out_and_saying_nothing_costs_nothing()
    {
        var board = Until(6, Round.Straight);
        int before = Score(board, Player.O);
        int stamped = _rules.Stamp(board, PickBy(Player.X, 0), TimeSpan.FromSeconds(4));
        Assert.Equal(PickBy(Player.X, 40), stamped);
        Play(board, stamped, FirstChoiceCell);
        var next = _rules.NextHostMove(board, _ => null)!.Value;
        Assert.Equal((16_000, TimeUpFrom), (next.DelayMs, next.From));
        Play(board, next.From, next.To);
        Assert.Equal(Phase.Reveal, PhaseOf(board));
        Assert.Equal(before, Score(board, Player.O));
        Assert.Null(PickOf(board, Player.O));
    }

    [Theory]
    [InlineData(5, 2)]
    [InlineData(6, 6)]
    [InlineData(7, 3)]
    [InlineData(1, 6)]
    [InlineData(3, 5)]
    public void The_new_shows_run_to_the_end(int variant, int players)
    {
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Hard })
            for (int seed = 0; seed < 8; seed++)
            {
                var board = new Board(new BoardConfiguration(KnowYourOnionsRules.Size, 3, 1) { Players = players, Variant = variant });
                _rules.InitializeBoard(board);
                Play(board, StartFrom + seed, TurnCell);
                for (int moves = 0; PhaseOf(board) != Phase.Over; moves++)
                {
                    Assert.True(moves < 2000, "The show should end.");
                    var m = _rules.NextHostMove(board, _ => level)!.Value;
                    var before = board.Clone();
                    Play(board, m.From, m.To);
                    Assert.False(string.IsNullOrEmpty(_rules.Describe(before, board, m.From, m.To, Player.X)));
                    OnionScript.Say(board, p => p.ToString());
                }
                Assert.Equal(players, Enumerable.Range(1, players).Select(p => PodiumCell((Player)p)).Distinct().Count(c => PodiumAt(c) != Player.None && !IsSecret(c)));
            }
    }

    [Fact]
    public void EveryLineMontySays_IsRecorded()
    {
        string folder = System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../../src/BoardGames.App/wwwroot/audio/monty");
        var recorded = System.IO.Directory.GetFiles(folder, "*.mp3").Select(System.IO.Path.GetFileNameWithoutExtension).ToHashSet();
        var aloud = OnionScript.AllAloud();
        Assert.Equal(aloud.Count, aloud.Select(OnionScript.ClipOf).Distinct().Count());
        var missing = aloud.Where(l => !recorded.Contains(OnionScript.ClipOf(l))).ToList();
        Assert.True(missing.Count == 0, $"{missing.Count} of Monty's lines aren't recorded (see tools/monty-voice/README.md), such as: {missing.FirstOrDefault()}");
        Assert.DoesNotContain(aloud, l => l.Contains('{'));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(6)]
    public void WhateverMontySaysInAShow_HasARecording(int variant)
    {
        var aloud = OnionScript.AllAloud().ToHashSet();
        for (int seed = 0; seed < 6; seed++)
        {
            var rules = new KnowYourOnionsRules(new Random(seed));
            var board = new Board(new BoardConfiguration(KnowYourOnionsRules.Size, 3, 1) { Players = 3, Variant = variant });
            rules.InitializeBoard(board);
            for (int i = 0; i < 400 && rules.CheckResult(board) == GameResult.InProgress; i++)
            {
                var lines = OnionScript.Lines(board, p => $"Player {(int)p}");
                Assert.All(lines, l => Assert.Contains(l.Aloud, aloud));
                Assert.Equal(OnionScript.Say(board, p => $"Player {(int)p}"), string.Join(" ", lines.Select(l => l.Text)));
                var next = rules.NextHostMove(board, p => p == Player.X ? Difficulty.Easy : Difficulty.Hard)!.Value;
                rules.ExecuteMove(board, next.From, next.To, board[TurnCell]);
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
            Assert.All(OnionScript.Lines(board, p => p.ToString()), l => Assert.Contains(l.Aloud, aloud));
        }
    }
}
