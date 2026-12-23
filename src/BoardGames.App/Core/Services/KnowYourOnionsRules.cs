using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Quiz;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Know Your Onions, our own comedy quiz show for 2 to 4 (in the family of the 1995 one). Monty Shallot
/// asks; the first to buzz answers. Right wins the question's value, which falls while nobody buzzes;
/// wrong or silent loses it, and the others may buzz. Once a show each player may pass their onion to a
/// rival, who must answer. Odd rounds come between (<see cref="Round"/>), and The Chop ends it: matches go
/// past one at a time and you buzz on the right one. Most onions wins; scores can go below zero.
///
/// With no timer there is no racing: players answer in turn, nothing falls in value and there are no onions
/// to pass.
///
/// The show is an <see cref="IHostedPlay"/>: every event is a move, the host's included. Move codes: the
/// show starting carries a seed that sets the order of the rounds (<see cref="StartFrom"/>); a question
/// carries its number and the order of its choices (<see cref="AskFrom"/>); a buzz is the seat × 10,000 +
/// the tenths of a second on the question's clock; an answer is a click (from −1) on a choice's cell.
///
/// The board is a 16×16 grid used as storage. Row 0 is the studio, four cells each: the
/// podiums (the score shown), the onions still held, who is out of this question and whose light is on.
/// Row 1 is the state of the show and row 2 the choices. From <see cref="SecretFrom"/> on nothing is sent to the browser: the true scores (hidden
/// during The Chop), the question, the order of its choices, the seed and the questions used.
/// </summary>
public sealed class KnowYourOnionsRules : IHostedPlay, IAiMoveProvider, IPhaseDescriber, IMoveNotation, INoTakeBacks, IRemembersQuestions
{
    public GameType Type => GameType.KnowYourOnions;
    public string HostName => "Monty";

    public const int Size = 16;
    public const int TurnCell = 16, RoundCell = 17, NumberCell = 18, ClockCell = 19, StepCell = 20, PassingCell = 21, ResultCell = 22, ChosenCell = 23, StakeCell = 24, PasserCell = 25, StruckCell = 26, OverCell = 27;
    public const int FirstPodiumCell = 0, FirstOnionCell = 4, FirstOutCell = 8, FirstLightCell = 12, FirstChoiceCell = 32;
    public const int SecretFrom = 128, FirstScoreCell = 128, QuestionCell = 140, OrderCell = 141, SeedCell = 142, UsedCells = 144;

    public const int TimeUpFrom = 300, DriftFrom = 301, DontKnowFrom = 310, PassFrom = 400, SkipFrom = 500, AskFrom = 100_000, StartFrom = 150_000, Seeds = 50_000;
    private const int ScoreZero = 1_000_000;

    /// <summary>Tenths of a second: how long a value holds, when it reaches half, and when the buzzers close.</summary>
    public const int ValueHolds = 30, ValueHalf = 180, BuzzersClose = 200;
    public const int Prompts = 7, Names = 7, ChopWorth = 2000, DriftMs = 2300;

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly IReadOnlyList<string> Variants = ["Short show", "Full show", "Short, no timer", "Full, no timer"];

    /// <summary>Where the show has got to.</summary>
    public enum Phase
    {
        /// <summary>Waiting for someone to start the show.</summary>
        Opening = 0,
        /// <summary>The next question is on its way.</summary>
        Ready = 1,
        /// <summary>The question is up and the buzzers are open.</summary>
        Listen = 2,
        /// <summary>The player whose light is on must answer.</summary>
        Answer = 3,
        /// <summary>The right answer is on show.</summary>
        Reveal = 4,
        /// <summary>This, That or Both: the last-placed player has a name to sort.</summary>
        Sort = 5,
        /// <summary>The Chop: a match is going past, buzzers open.</summary>
        Chop = 6,
        /// <summary>The Chop: how the last buzz went.</summary>
        Chopped = 7,
        Over = 8,
    }

    /// <summary>How the last answer went.</summary>
    public enum Outcome { None = 0, Right = 1, Wrong = 2, TimedOut = 3, DidNotKnow = 4 }

    private readonly Random _random;

    public KnowYourOnionsRules() : this(new Random()) { }
    public KnowYourOnionsRules(Random random) => _random = random;

    /// <inheritdoc/>
    public QuestionMemory QuestionsShown { get; set; } = new();

    /// <inheritdoc/>
    public int? QuestionAsked(int from) => from >= AskFrom && from < StartFrom ? from - AskFrom : null;

    // ── State ───────────────────────────────────────────────────────

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    private static int PlayersIn(Board board) => Math.Clamp(board.Players, 2, 4);
    private static IEnumerable<Player> Seats(Board board) => PlayerTurns.InPlay(PlayersIn(board));

    public static bool IsTimed(Board board) => board.Variant is not (2 or 3);
    public static bool IsFull(Board board) => board.Variant is 1 or 3;
    /// <summary>How many questions come before The Chop.</summary>
    public static int Questions(Board board) => IsFull(board) ? 10 : 5;
    /// <summary>How many prompts The Chop has: with no timer players take turns, so everyone gets as many.</summary>
    public static int ChopPrompts(Board board) => IsTimed(board) ? Prompts : Prompts / PlayersIn(board) * PlayersIn(board);

    public static bool IsSecret(int cell) => cell >= SecretFrom;
    public static int PodiumCell(Player p) => FirstPodiumCell + (int)p - 1;
    public static int OnionCell(Player p) => FirstOnionCell + (int)p - 1;
    private static int OutCell(Player p) => FirstOutCell + (int)p - 1;
    private static int LightCell(Player p) => FirstLightCell + (int)p - 1;
    private static int ScoreCell(Player p) => FirstScoreCell + (int)p - 1;

    public static Phase PhaseOf(Board board) => (Phase)board.GetCount(TurnCell);
    /// <summary>Who must answer, or none while anyone may buzz or the host is talking.</summary>
    public static Player Answering(Board board) => PhaseOf(board) is Phase.Answer or Phase.Sort ? board[TurnCell] : Player.None;
    public static Round RoundOf(Board board) => (Round)board.GetCount(RoundCell);
    /// <summary>The number of the question, from 1 (The Chop is one more than the last).</summary>
    public static int Number(Board board) => board.GetCount(NumberCell);
    /// <summary>Tenths of a second on the question's clock when this position began.</summary>
    public static int Clock(Board board) => board.GetCount(ClockCell);
    /// <summary>Which name or prompt is up, from 0.</summary>
    public static int Step(Board board) => board.GetCount(StepCell);
    /// <summary>Which match is going past in The Chop, from 0; in This, That or Both, how many names have been right so far.</summary>
    public static int Passing(Board board) => board.GetCount(PassingCell);
    public static bool HasOnion(Board board, Player p) => board.GetPiece(OnionCell(p)) == PieceType.Pawn;
    public static bool IsOut(Board board, Player p) => board.GetPiece(OutCell(p)) != PieceType.None;
    /// <summary>Who passed their onion on this question, if anyone.</summary>
    public static Player Passer(Board board) => board[PasserCell];
    public static bool IsStruck(Board board, int choice) => (board.GetCount(StruckCell) >> choice & 1) == 1;
    public static Onion? QuestionNow(Board board) => OnionBank.Find(board.GetCount(QuestionCell));
    public static int OrderNow(Board board) => board.GetCount(OrderCell);
    public static int Seed(Board board) => board.GetCount(SeedCell);

    /// <summary>The true score, which the page keeps to itself during The Chop.</summary>
    public static int Score(Board board, Player p) => board.GetCount(ScoreCell(p)) - ScoreZero;
    /// <summary>The score on the podium.</summary>
    public static int ShownScore(Board board, Player p) => board.GetCount(PodiumCell(p)) - ScoreZero;

    /// <summary>The last answer: whose, how it went, the choice made (0–3) and the onions won or lost.</summary>
    public static (Player By, Outcome Outcome, int? Choice, int Stake) LastAnswer(Board board) =>
        (board[ResultCell], (Outcome)board.GetCount(ResultCell), board.GetCount(ChosenCell) is > 0 and var c ? c - 1 : null, board.GetCount(StakeCell));

    /// <summary>What a question is worth before its value falls.</summary>
    public static int Worth(Board board) => Number(board) > Questions(board) ? ChopWorth : Number(board) * 2 <= Questions(board) ? 1000 : 2000;

    /// <summary>What the question is worth <paramref name="tenths"/> after it was asked: whole for 3 seconds, then falling to half.</summary>
    public static int ValueAt(Board board, int tenths)
    {
        int worth = Worth(board);
        if (!IsTimed(board) || RoundOf(board) is Round.ThisThat or Round.Chop) return worth;
        double gone = Math.Clamp((tenths - ValueHolds) / (double)(ValueHalf - ValueHolds), 0, 1);
        return (int)Math.Round(worth * (1 - gone / 2) / 50) * 50;
    }

    /// <summary>When the buzzers close: after a wrong answer the others get at least five more seconds.</summary>
    public static int ClosesAt(Board board) => Math.Max(BuzzersClose, Clock(board) + 50);

    /// <summary>How long the player whose light is on has, in milliseconds.</summary>
    public static int AnswerMs(Board board) =>
        PhaseOf(board) == Phase.Sort ? 5000 : Passer(board) != Player.None || RoundOf(board) == Round.Mangled ? 8000 : 5000;

    /// <summary>The choices as shown: the question's four, in this game's order; or this, that and both.</summary>
    public static IReadOnlyList<string> Choices(Board board)
    {
        if (QuestionNow(board) is not { } q) return [];
        if (q.Round == Round.ThisThat) return [q.Labels.This, q.Labels.That, "Both"];
        if (q.Round == Round.Chop) return Matches(board);
        return Shown(board, q).Select(c => c.Text).ToList();
    }

    private static IEnumerable<OnionChoice> Shown(Board board, Onion q) => Orders(OrderNow(board)).Select(i => q.Choices[i]);

    /// <summary>Monty's line for a choice as shown.</summary>
    public static string LineFor(Board board, int choice) => QuestionNow(board) is { Choices.Count: 4 } q ? Shown(board, q).ElementAt(choice).Line : "";

    /// <summary>Where the right answer stands among <see cref="Choices"/>.</summary>
    public static int RightAt(Board board)
    {
        if (QuestionNow(board) is not { } q) return 0;
        if (q.Round == Round.ThisThat) return q.Names[Math.Min(Step(board), q.Names.Count - 1)].Answer;
        if (q.Round == Round.Chop) return Matches(board).ToList().IndexOf(q.Prompts[Math.Min(Step(board), q.Prompts.Count - 1)].Match);
        return Shown(board, q).ToList().FindIndex(c => c.Right);
    }

    private static int[] Orders(int order)
    {
        var left = new List<int> { 0, 1, 2, 3 };
        var result = new int[4];
        foreach (var (i, size) in new[] { (0, 6), (1, 2), (2, 1), (3, 1) })
        {
            int k = order / size;
            order %= size;
            result[i] = left[k];
            left.RemoveAt(k);
        }
        return result;
    }

    /// <summary>The matches of the prompt that is up, in the order they go past.</summary>
    private static IReadOnlyList<string> Matches(Board board)
    {
        if (QuestionNow(board) is not { Round: Round.Chop } q) return [];
        int step = Math.Min(Step(board), q.Prompts.Count - 1);
        string match = q.Prompts[step].Match;
        var random = new Random(Seed(board) * 31 + step);
        var others = q.Prompts.Select(p => p.Match).Where(m => m != match).ToArray();
        random.Shuffle(others);
        string[] all = [match, .. others.Take(3)];
        random.Shuffle(all);
        return all;
    }

    /// <summary>The round of each question before The Chop: never a special one first.</summary>
    public static IReadOnlyList<Round> Running(int seed, bool full)
    {
        Round[] rest = full
            ? [Round.Straight, Round.Straight, Round.Straight, Round.Straight, Round.Straight, Round.Mangled, Round.Mangled, Round.Fib, Round.ThisThat]
            : [Round.Straight, Round.Straight, Round.Mangled, Round.ThisThat];
        new Random(seed).Shuffle(rest);
        return [Round.Straight, .. rest];
    }

    private static void Set(Board board, int cell, Player p, PieceType piece, int count)
    {
        board.MakeMove(cell, p, piece);
        board.SetCount(cell, count);
    }

    private static void SetPhase(Board board, Phase phase, Player p = Player.X) => Set(board, TurnCell, p, PieceType.Pawn, (int)phase);

    private const int UsedBits = (Size * Size - UsedCells) * 30;
    private static readonly Lazy<Dictionary<int, int>> _bitOf =
        new(() => OnionBank.All.Select(q => q.Id).Order().Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i % UsedBits));

    private static bool IsUsed(Board board, int id) => _bitOf.Value.TryGetValue(id, out int bit) && (board.GetCount(UsedCells + bit / 30) >> bit % 30 & 1) == 1;

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (var p in Seats(board))
        {
            Set(board, ScoreCell(p), p, PieceType.Mark, ScoreZero);
            Set(board, PodiumCell(p), p, PieceType.King, ScoreZero);
            if (IsTimed(board)) Set(board, OnionCell(p), p, PieceType.Pawn, 1);
        }
        SetPhase(board, Phase.Opening);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || PhaseOf(board) != Phase.Over) return GameResult.InProgress;
        int best = Seats(board).Max(p => Score(board, p));
        var top = Seats(board).Where(p => Score(board, p) == best).ToList();
        return top.Count == 1 ? top[0].WinFor() : GameResult.Draw;
    }

    private static bool Acts(Board board, Player p) => IsValidBoard(board) && p != Player.None && board[TurnCell] == p && PhaseOf(board) != Phase.Over;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => !Acts(board, player) ? [] : PhaseOf(board) switch
    {
        Phase.Answer or Phase.Sort => [-1],
        Phase.Opening => [StartFrom],
        Phase.Ready => [AskFrom],
        Phase.Reveal => [SkipFrom],
        Phase.Listen => [TimeUpFrom],
        _ => [DriftFrom],
    };

    public Player SeatOf(Board board, int from) => from switch
    {
        -1 or DontKnowFrom => Answering(board),
        > PassFrom and <= PassFrom + 4 => (Player)(from - PassFrom),
        > SkipFrom and <= SkipFrom + 4 => (Player)(from - SkipFrom),
        >= 10_000 and < 50_000 => (Player)(from / 10_000),
        _ => Player.None,
    };

    public static int BuzzFrom(Player seat, int tenths) => (int)seat * 10_000 + tenths;
    private static bool IsBuzz(int from) => from is >= 10_000 and < 50_000;

    /// <summary>Whether this seat could buzz now.</summary>
    public static bool CanBuzz(Board board, Player p) =>
        IsTimed(board) && PhaseOf(board) is Phase.Listen or Phase.Chop && p != Player.None && (int)p <= PlayersIn(board) && !IsOut(board, p);

    /// <summary>Whether this seat could pass its onion now: before anyone has buzzed, once a show.</summary>
    public static bool CanPass(Board board, Player p) =>
        PhaseOf(board) == Phase.Listen && CanBuzz(board, p) && HasOnion(board, p) && !Seats(board).Any(q => IsOut(board, q));

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!Acts(board, player)) return [];
        var phase = PhaseOf(board);
        if (IsBuzz(from))
        {
            var seat = (Player)(from / 10_000);
            if (!CanBuzz(board, seat)) return [];
            int tenths = from % 10_000;
            return phase == Phase.Chop || tenths >= Clock(board) && tenths <= ClosesAt(board) + 5 ? [PodiumCell(seat)] : [];
        }
        if (from is > PassFrom and <= PassFrom + 4)
        {
            var seat = (Player)(from - PassFrom);
            return CanPass(board, seat) ? Seats(board).Where(p => p != seat).Select(PodiumCell).ToList() : [];
        }
        switch (phase)
        {
            case Phase.Opening:
                return from >= StartFrom && from < StartFrom + Seeds ? [TurnCell] : [];
            case Phase.Ready:
                return from >= AskFrom && from < StartFrom && (OnionBank.Find(from - AskFrom) is not { } q || q.Round == NextRound(board))
                    ? Enumerable.Range(0, 24).ToList() : [];
            case Phase.Listen:
                return from == TimeUpFrom ? [TurnCell] : [];
            case Phase.Answer or Phase.Sort:
                if (from == TimeUpFrom) return IsTimed(board) ? [TurnCell] : [];
                if (from == DontKnowFrom) return IsTimed(board) ? [] : [TurnCell];
                return from == -1 ? Enumerable.Range(0, phase == Phase.Sort ? 3 : 4).Where(k => !IsStruck(board, k)).Select(k => FirstChoiceCell + k).ToList() : [];
            case Phase.Reveal:
                return from >= SkipFrom && from <= SkipFrom + PlayersIn(board) ? [TurnCell] : [];
            case Phase.Chop or Phase.Chopped:
                return from == DriftFrom ? [TurnCell] : [];
            default:
                return [];
        }
    }

    private static Round NextRound(Board board) =>
        Number(board) >= Questions(board) ? Round.Chop : Running(Seed(board), IsFull(board))[Number(board)];

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That isn't a move open now.");
        var phase = PhaseOf(board);
        if (IsBuzz(from)) { Buzz(board, (Player)(from / 10_000), from % 10_000); return; }
        if (from is > PassFrom and <= PassFrom + 4)
        {
            var passer = (Player)(from - PassFrom);
            board.UndoMove(OnionCell(passer));
            Set(board, PasserCell, passer, PieceType.Mark, 1);
            LightUp(board, (Player)(to - FirstPodiumCell + 1), ValueAt(board, Clock(board)));
            return;
        }
        switch (phase)
        {
            case Phase.Opening:
                Set(board, SeedCell, Player.None, PieceType.Mark, from - StartFrom);
                SetPhase(board, Phase.Ready);
                break;
            case Phase.Ready:
                Ask(board, from - AskFrom, to);
                break;
            case Phase.Listen: // nobody buzzed
                ClearResult(board);
                EndQuestion(board);
                break;
            case Phase.Answer:
                Answered(board, player, from == -1 ? to - FirstChoiceCell : null, from == DontKnowFrom);
                break;
            case Phase.Sort:
                Sorted(board, player, from == -1 ? to - FirstChoiceCell : null);
                break;
            case Phase.Reveal:
                if (Number(board) > Questions(board)) Finish(board);
                else SetPhase(board, Phase.Ready);
                break;
            case Phase.Chop:
                Drift(board);
                break;
            case Phase.Chopped:
                AfterChop(board);
                break;
        }
    }

    private static void ClearResult(Board board)
    {
        foreach (int c in new[] { ResultCell, ChosenCell, StakeCell }) board.UndoMove(c);
    }

    private static void SetResult(Board board, Player by, Outcome outcome, int? choice, int stake)
    {
        Set(board, ResultCell, by, outcome == Outcome.Right ? PieceType.Hit : PieceType.Miss, (int)outcome);
        Set(board, ChosenCell, Player.None, PieceType.Mark, choice + 1 ?? 0);
        Set(board, StakeCell, Player.None, PieceType.Mark, stake);
    }

    private static void AddScore(Board board, Player p, int onions)
    {
        board.SetCount(ScoreCell(p), board.GetCount(ScoreCell(p)) + onions);
        if (RoundOf(board) != Round.Chop) board.SetCount(PodiumCell(p), board.GetCount(ScoreCell(p)));
    }

    private static void LightsOff(Board board)
    {
        foreach (var p in Seats(board)) board.UndoMove(LightCell(p));
    }

    private static void AllBackIn(Board board)
    {
        foreach (var p in Seats(board)) board.UndoMove(OutCell(p));
    }

    private void Ask(Board board, int id, int order)
    {
        var round = NextRound(board);
        Set(board, RoundCell, Player.None, PieceType.Mark, (int)round);
        Set(board, NumberCell, Player.None, PieceType.Mark, Number(board) + 1);
        Set(board, QuestionCell, Player.None, PieceType.Mark, id);
        Set(board, OrderCell, Player.None, PieceType.Mark, order);
        if (_bitOf.Value.TryGetValue(id, out int bit))
            Set(board, UsedCells + bit / 30, Player.None, PieceType.Mark, board.GetCount(UsedCells + bit / 30) | 1 << bit % 30);
        foreach (int c in new[] { ClockCell, StepCell, PassingCell, PasserCell, StruckCell }) board.UndoMove(c);
        ClearResult(board);
        AllBackIn(board);
        LightsOff(board);
        if (round == Round.ThisThat)
        {
            // Whoever is last plays; of those level, the one furthest from having opened a question.
            var last = Seats(board).Reverse().MinBy(p => Score(board, p));
            Light(board, last);
            SetPhase(board, Phase.Sort, last);
        }
        else if (round == Round.Chop && IsTimed(board)) SetPhase(board, Phase.Chop);
        else if (IsTimed(board)) SetPhase(board, Phase.Listen);
        else TakeTurn(board, (Player)((Number(board) - 1) % PlayersIn(board) + 1));
    }

    private static void Light(Board board, Player p) => Set(board, LightCell(p), p, PieceType.Hit, 1);

    /// <summary>With no timer: this player's go at the question.</summary>
    private static void TakeTurn(Board board, Player p)
    {
        LightsOff(board);
        Light(board, p);
        SetPhase(board, Phase.Answer, p);
    }

    private static void LightUp(Board board, Player p, int stake)
    {
        ClearResult(board);
        Set(board, StakeCell, Player.None, PieceType.Mark, stake);
        LightsOff(board);
        Light(board, p);
        SetPhase(board, Phase.Answer, p);
    }

    private static void Buzz(Board board, Player p, int tenths)
    {
        if (PhaseOf(board) == Phase.Listen)
        {
            Set(board, ClockCell, Player.None, PieceType.Mark, tenths);
            LightUp(board, p, ValueAt(board, tenths));
            return;
        }
        // The Chop: a buzz is the answer.
        bool right = Passing(board) == RightAt(board);
        AddScore(board, p, right ? ChopWorth : -ChopWorth);
        SetResult(board, p, right ? Outcome.Right : Outcome.Wrong, Passing(board), ChopWorth);
        if (!right) Set(board, OutCell(p), p, PieceType.Miss, 1);
        LightsOff(board);
        Light(board, p);
        SetPhase(board, Phase.Chopped);
    }

    private static void Answered(Board board, Player p, int? choice, bool didNotKnow)
    {
        bool chop = RoundOf(board) == Round.Chop, right = choice == RightAt(board);
        int stake = IsTimed(board) ? board.GetCount(StakeCell) : Worth(board);
        var passer = Passer(board);
        if (didNotKnow) stake = 0;
        AddScore(board, p, right ? stake : -stake);
        if (passer != Player.None) AddScore(board, passer, right ? -stake : stake);
        SetResult(board, p, right ? Outcome.Right : didNotKnow ? Outcome.DidNotKnow : choice is null ? Outcome.TimedOut : Outcome.Wrong, choice, stake);
        if (chop) { SetPhase(board, Phase.Chopped); return; } // no timer: one go each prompt
        if (!right && choice is { } c) Set(board, StruckCell, Player.None, PieceType.Mark, board.GetCount(StruckCell) | 1 << c);
        Set(board, OutCell(p), p, PieceType.Miss, 1);

        var left = Seats(board).Where(q => !IsOut(board, q)).ToList();
        if (right || passer != Player.None || left.Count == 0) { EndQuestion(board); return; }
        if (IsTimed(board))
        {
            LightsOff(board);
            SetPhase(board, Phase.Listen);
            return;
        }
        var next = p;
        do next = next.Next(PlayersIn(board)); while (IsOut(board, next));
        TakeTurn(board, next);
    }

    private static void Sorted(Board board, Player p, int? choice)
    {
        bool right = choice == RightAt(board);
        int stake = Worth(board) / 5;
        AddScore(board, p, right ? stake : -stake);
        if (right) Set(board, PassingCell, Player.None, PieceType.Mark, Passing(board) + 1);
        SetResult(board, p, right ? Outcome.Right : choice is null ? Outcome.TimedOut : Outcome.Wrong, choice, stake);
        if (Step(board) + 1 >= Names) { EndQuestion(board); return; }
        Set(board, StepCell, Player.None, PieceType.Mark, Step(board) + 1);
    }

    private static void EndQuestion(Board board)
    {
        LightsOff(board);
        SetPhase(board, Phase.Reveal);
    }

    /// <summary>The next match goes past, or, after the last, the next prompt comes up.</summary>
    private static void Drift(Board board)
    {
        ClearResult(board);
        LightsOff(board);
        if (Passing(board) + 1 < 4)
        {
            Set(board, PassingCell, Player.None, PieceType.Mark, Passing(board) + 1);
            SetPhase(board, Phase.Chop);
        }
        else NextPrompt(board);
    }

    private static void AfterChop(Board board)
    {
        bool taken = (Outcome)board.GetCount(ResultCell) == Outcome.Right;
        if (!IsTimed(board) || taken || Seats(board).All(p => IsOut(board, p))) { ClearResult(board); LightsOff(board); NextPrompt(board); }
        else Drift(board);
    }

    private static void NextPrompt(Board board)
    {
        AllBackIn(board);
        board.UndoMove(PassingCell);
        if (Step(board) + 1 >= ChopPrompts(board)) { Finish(board); return; }
        Set(board, StepCell, Player.None, PieceType.Mark, Step(board) + 1);
        if (IsTimed(board)) SetPhase(board, Phase.Chop);
        else TakeTurn(board, (Player)(Step(board) % PlayersIn(board) + 1));
    }

    private static void Finish(Board board)
    {
        LightsOff(board);
        foreach (var p in Seats(board)) board.SetCount(PodiumCell(p), board.GetCount(ScoreCell(p)));
        Set(board, OverCell, Player.None, PieceType.Mark, 1);
        SetPhase(board, Phase.Over);
    }

    public int HeuristicEvaluate(Board board, Player maximizer) =>
        Score(board, maximizer) - Seats(board).Where(p => p != maximizer).Select(p => Score(board, p)).DefaultIfEmpty(0).Max();

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── The host ────────────────────────────────────────────────────

    public int Stamp(Board board, int from, TimeSpan sinceLastMove)
    {
        if (!IsBuzz(from)) return from;
        int tenths = PhaseOf(board) == Phase.Listen ? Math.Min(ClosesAt(board), Clock(board) + (int)(sinceLastMove.TotalMilliseconds / 100)) : 0;
        return BuzzFrom((Player)(from / 10_000), tenths);
    }

    /// <summary>The move that starts the show, with its running order.</summary>
    public (int From, int To) Start() => (StartFrom + _random.Next(Seeds), TurnCell);

    public HostMove? NextHostMove(Board board, Func<Player, Difficulty?> computer)
    {
        if (!IsValidBoard(board)) return null;
        bool timed = IsTimed(board), people = Seats(board).Any(p => computer(p) is null);
        switch (PhaseOf(board))
        {
            case Phase.Opening:
                if (people) return null; // someone presses Start
                var (from, to) = Start();
                return new HostMove(2500, from, to);
            case Phase.Ready:
                return new HostMove(Number(board) == 0 ? 4500 : Number(board) == Questions(board) ? 6000 : 700, AskFrom + Pick(board), _random.Next(24));
            case Phase.Listen:
                var due = new HostMove((ClosesAt(board) - Clock(board)) * 100, TimeUpFrom, TurnCell);
                foreach (var p in Seats(board).Where(p => CanBuzz(board, p)))
                    if (computer(p) is { } level && ComputerMove(board, p, level) is { } move && move.DelayMs < due.DelayMs) due = move;
                return due;
            case Phase.Answer:
            case Phase.Sort:
                var who = Answering(board);
                if (computer(who) is { } l) return ComputerAnswer(board, who, l);
                return timed ? new HostMove(AnswerMs(board), TimeUpFrom, TurnCell) : null;
            case Phase.Reveal:
                return timed || !people ? new HostMove(RoundOf(board) == Round.ThisThat ? 5000 : 8000, SkipFrom, TurnCell) : null;
            case Phase.Chop:
                var drift = new HostMove(DriftMs + (Passing(board) == 0 ? 1200 : 0), DriftFrom, TurnCell);
                foreach (var p in Seats(board).Where(p => CanBuzz(board, p)))
                    if (computer(p) is { } lv && ComputerChop(board, p, lv) is { } ms && ms < drift.DelayMs) drift = new HostMove(ms, BuzzFrom(p, 0), PodiumCell(p));
                return drift;
            case Phase.Chopped:
                return new HostMove(1500, DriftFrom, TurnCell);
            default:
                return null;
        }
    }

    private int Pick(Board board)
    {
        var all = OnionBank.Of(NextRound(board));
        var unused = all.Where(q => !IsUsed(board, q.Id)).Select(q => q.Id).ToList();
        return QuestionsShown.Choose(unused.Count > 0 ? unused : all.Select(q => q.Id).ToList(), _random);
    }

    // ── Computer play ───────────────────────────────────────────────

    // What a computer knows and when it buzzes follow from the show, the question and its seat, so asking
    // again gives the same answer: it can't change its mind after a rival has been wrong.
    private static Random MindOf(Board board, Player p, int extra = 0) =>
        new(Seed(board) * 7 + board.GetCount(QuestionCell) * 1013 + (int)p * 50_021 + extra * 100_003);

    private static bool Knows(Random mind, Difficulty level, Round round) => mind.NextDouble() < (level switch
    {
        Difficulty.Easy => 0.38,
        Difficulty.Hard => 0.68,
        _ => 0.53,
    } + (round == Round.ThisThat ? 0.12 : round == Round.Mangled ? -0.06 : 0));

    private static HostMove? ComputerMove(Board board, Player p, Difficulty level)
    {
        var mind = MindOf(board, p);
        bool knows = Knows(mind, level, RoundOf(board));
        double mean = level switch { Difficulty.Easy => 95, Difficulty.Hard => 58, _ => 75 } + (RoundOf(board) == Round.Mangled ? 30 : 0);
        int at = (int)(mean * (0.55 + 0.9 * mind.NextDouble()));
        double mood = mind.NextDouble();
        int wait(int tenths) => Math.Max(900, (tenths - Clock(board)) * 100);
        if (knows || mood < 0.10) // sure of it, or just feeling brave
        {
            int ms = wait(at);
            return new HostMove(ms, BuzzFrom(p, Math.Min(ClosesAt(board), Clock(board) + ms / 100)), PodiumCell(p));
        }
        if (level != Difficulty.Easy && mood > 0.72 && Number(board) > 1 && CanPass(board, p))
        {
            // Stuck, with an onion in hand: someone else can have it. The leader, for choice.
            var rival = Seats(board).Where(q => q != p).MaxBy(q => Score(board, q));
            return new HostMove(wait(at), PassFrom + (int)p, PodiumCell(rival));
        }
        return null;
    }

    private HostMove ComputerAnswer(Board board, Player p, Difficulty level)
    {
        var round = RoundOf(board);
        var mind = MindOf(board, p, round is Round.ThisThat or Round.Chop ? Step(board) + 1 : 0);
        bool knows = Knows(mind, level, round);
        int delay = round == Round.ThisThat ? 1800 : IsTimed(board) ? 1700 : 3500;
        var open = GetValidDestinations(board, -1, p);
        int right = FirstChoiceCell + RightAt(board);
        if (knows && open.Contains(right)) return new HostMove(delay, -1, right);
        if (!IsTimed(board) && round != Round.ThisThat && level != Difficulty.Easy && open.Count > 2) return new HostMove(delay, DontKnowFrom, TurnCell);
        return new HostMove(delay, -1, open[mind.Next(open.Count)]);
    }

    /// <summary>The Chop: when a computer would buzz on the match going past, or null to let it go.</summary>
    private static int? ComputerChop(Board board, Player p, Difficulty level)
    {
        bool knows = Knows(MindOf(board, p, Step(board) + 1), level, Round.Chop);
        var mind = MindOf(board, p, 100 + Step(board) * 4 + Passing(board));
        int late = Passing(board) == 0 ? 1200 : 0;
        if (Passing(board) == RightAt(board))
            return knows ? late + (int)(level switch { Difficulty.Easy => 1550, Difficulty.Hard => 1150, _ => 1350 } * (0.55 + 0.9 * mind.NextDouble())) : null;
        return !knows && mind.NextDouble() < 0.12 ? late + 1500 : null;
    }

    public static int Encode(int from, int to) => (from + 1) * 10000 + to;

    /// <summary>The show's next move with a computer in every seat (for tools that play games out move by move).</summary>
    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty) =>
        Acts(board, player) && NextHostMove(board, _ => difficulty) is { } m ? Encode(m.From, m.To) : null;

    // ── Prompts and notation ────────────────────────────────────────

    public static string RoundName(Round round) => round switch
    {
        Round.Mangled => "Mangled",
        Round.Fib => "The Fib",
        Round.ThisThat => "This, That or Both",
        Round.Chop => "The Chop",
        _ => "Straight question",
    };

    public string? DescribePhase(Board board, Player toMove) => DescribePhase(board, toMove, p => p.ToString());

    public string? DescribePhase(Board board, Player toMove, Func<Player, string> name) => PhaseOf(board) switch
    {
        Phase.Opening => "Press Start when everyone is ready.",
        Phase.Listen => "Buzz if you know it.",
        Phase.Answer => $"{name(Answering(board))} to answer.",
        Phase.Sort => $"{name(Answering(board))}: which is it?",
        Phase.Chop => "Buzz when the right match goes past.",
        _ => null,
    };

    public string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (PhaseOf(board) != Phase.Over) return null;
        return string.Join(", ", Seats(board).OrderByDescending(p => Score(board, p)).Select(p => $"{name(p)} {Onions(Score(board, p))}")) + " onions.";
    }

    /// <summary>A podium read out: "Player 2's podium, 1,400 onions". Other cells are only storage.</summary>
    public static string DescribeCell(int index, Player player, PieceType piece, int count) =>
        index < FirstOnionCell && piece != PieceType.None ? $"Podium {(int)player}, {Onions(count - ScoreZero)} onions" : "";

    /// <summary>"2,400", "−600".</summary>
    public static string Onions(int n) => (n < 0 ? "−" : "") + Math.Abs(n).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>"Question 3: Mangled", "Player O buzzed", "Right, for 850". Nothing here gives an answer away.</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        var (_, outcome, _, stake) = LastAnswer(after);
        bool secret = RoundOf(before) == Round.Chop;
        if (IsBuzz(from)) return secret ? "Buzzed" : $"Buzzed, for {Onions(stake)}";
        if (from is > PassFrom and <= PassFrom + 4) return $"Passed the onion to player {to - FirstPodiumCell + 1}";
        switch (PhaseOf(before))
        {
            case Phase.Opening: return "The show starts";
            case Phase.Ready: return RoundOf(after) == Round.Chop ? "The Chop" : $"Question {Number(after)}: {RoundName(RoundOf(after))}";
            case Phase.Listen: return "Nobody buzzed";
            case Phase.Answer or Phase.Sort:
                return outcome switch
                {
                    Outcome.Right => secret ? "Answered" : $"Right, for {Onions(stake)}",
                    Outcome.TimedOut => "Said nothing in time",
                    Outcome.DidNotKnow => "Didn't know",
                    _ => secret ? "Answered" : $"Wrong, for {Onions(stake)}",
                };
            case Phase.Reveal: return "On with the show";
            default: return "Next match";
        }
    }
}
