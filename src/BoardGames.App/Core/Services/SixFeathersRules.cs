using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Quiz;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Six Feathers, our own trivia board game for 2 to 6 (in the family of the 1979 one). You are an owl
/// flying round a wood. Roll, fly exactly that far, and answer a question on the space's subject. Right
/// rolls again, up to three questions a turn; wrong or out of time passes the turn. A right answer on one
/// of the six nests wins that subject's feather. With enough feathers fly home to the roost, where a rival
/// picks the subject of the last question: right wins, wrong tries again next turn. Other rule sets
/// (<see cref="Setup"/>) have you type the answers, roll on for as long as you are right and reach the roost
/// exactly, keep to easier or harder questions, or play in pairs who pool their feathers.
///
/// The board is a 16×16 grid used as storage. Cells 0–54 are the spaces: the outer ring (0–35, a nest
/// every sixth), a branch in from each nest (36–41), the inner ring (42–53) and the roost (54), each counting
/// the owls on it as a bitmask. Row 4 is
/// the state: whose turn (<see cref="TurnCell"/>: owner = to act, count = the <see cref="Phase"/>), the
/// die, the question's subject and the last answer. Row 5's first four cells are the answers to click.
/// Row 6 holds each owl's space (<see cref="OwlCell"/>), rows 7–12 each player's feathers
/// (<see cref="FeatherCell"/>: a King once won; count = asked × 100 + right). Rows 13–15 are secret, never
/// sent to the browser: the question's number and order, and which questions have been used.
///
/// Dice and questions are chosen in <see cref="GetActions"/> and carried in the move, so replays and
/// online rooms repeat them: a roll is <see cref="RollFrom"/> + the die, reading a question is
/// <see cref="AskFrom"/> + its number, to the order of its choices. The time running out is a move too
/// (<see cref="TimeUpFrom"/>), played by the page of the player who was answering.
/// </summary>
public sealed class SixFeathersRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions, INoTakeBacks, IPacedPlay, IRemembersQuestions
{
    public GameType Type => GameType.SixFeathers;

    public const int Size = 16, Spaces = 55, Roost = 54, QuestionsPerTurn = 3, SecondsToAnswer = 30;
    public const int TurnCell = 64, DieCell = 65, SubjectCell = 66, AskedCell = 67, AnswerCell = 68, FinalCell = 69, WinnerCell = 70;
    public const int FirstChoiceCell = 80, FirstOwlCell = 96, FirstFeatherCell = 112;
    public const int QuestionCell = 208, OrderCell = 209, FirstQuestionCell = 210, UsedCells = 211, SecretFrom = QuestionCell;
    public const int RollFrom = 100, AskFrom = 100_000, AskCodes = 30_000, TimeUpFrom = 300, TypedWrongFrom = 301;
    /// <summary>What <see cref="AnswerCell"/> counts when the time ran out (1–4 are the choices).</summary>
    public const int TimedOut = 5;
    /// <summary>What it counts when a typed answer was none of the choices.</summary>
    public const int TypedWrong = 6;

    public static readonly int[] PlayerCounts = [2, 3, 4, 5, 6];
    public static readonly IReadOnlyList<string> Variants =
        ["Short: three feathers", "Full: six feathers", "Short, no timer", "Full, no timer",
         "Short, type the answers", "Full, type the answers", "Short, roll on and exact roost", "Full, roll on and exact roost",
         "Short, gentle questions", "Short, tough questions", "Full, pairs (4 or 6 players)"];

    /// <summary>Which questions a game draws on: any, difficulty 1 and 2, or 2 and 3.</summary>
    public enum Pack { All, Gentle, Tough }

    /// <summary>How a rule set differs from the usual game.</summary>
    /// <param name="Typed">Answers are typed, with no choices to see.</param>
    /// <param name="RollOn">A right answer always rolls again, and the roost must be reached exactly.</param>
    /// <param name="Pairs">Players sitting opposite pool their feathers and win together.</param>
    public readonly record struct Setup(bool Full = false, bool Timed = true, bool Typed = false, bool RollOn = false, bool Pairs = false, Pack Pack = Pack.All);

    private static readonly Setup[] Setups =
        [new(Timed: true), new(Full: true), new(Timed: false), new(Full: true, Timed: false),
         new(Typed: true), new(Full: true, Typed: true), new(RollOn: true), new(Full: true, RollOn: true),
         new(Pack: Pack.Gentle), new(Pack: Pack.Tough), new(Full: true, Pairs: true)];

    public static Setup SetupOf(Board board) => Setups[Math.Clamp(board.Variant, 0, Setups.Length - 1)];

    /// <summary>What the player to act has to do.</summary>
    public enum Phase { Roll = 0, Fly = 1, ChooseSubject = 2, Read = 3, Answer = 4, Over = 5 }

    /// <summary>What a space does.</summary>
    public enum SpaceKind { Subject, Nest, SecondWind, YourChoice, Roost }

    private readonly Random _random;

    public SixFeathersRules() : this(new Random()) { }
    public SixFeathersRules(Random random) => _random = random;

    /// <inheritdoc/>
    public QuestionMemory QuestionsShown { get; set; } = new();

    /// <inheritdoc/>
    public int? QuestionAsked(int from) => IsAsk(from) ? from - AskFrom : null;

    // ── The map ─────────────────────────────────────────────────────

    public static SpaceKind KindOf(int space) => space switch
    {
        Roost => SpaceKind.Roost,
        >= 42 => SpaceKind.Subject,
        >= 36 => SpaceKind.YourChoice,
        _ => (space % 6) switch { 0 => SpaceKind.Nest, 3 => SpaceKind.SecondWind, _ => SpaceKind.Subject },
    };

    /// <summary>The subject asked on a space, or null where there is none of its own.</summary>
    public static Subject? SubjectOf(int space) => KindOf(space) switch
    {
        SpaceKind.Nest => (Subject)(space / 6),
        SpaceKind.Subject => space >= 42 ? (Subject)((space - 42 + 3) % 6) : (Subject)((space / 6 + space % 6) % 6),
        _ => null,
    };

    /// <summary>The nest where a subject's feather is won.</summary>
    public static int NestOf(Subject s) => (int)s * 6;

    /// <summary>The spaces next to each space.</summary>
    public static IReadOnlyList<IReadOnlyList<int>> Neighbours { get; } = BuildMap();

    private static IReadOnlyList<IReadOnlyList<int>> BuildMap()
    {
        var map = Enumerable.Range(0, Spaces).Select(_ => new List<int>()).ToArray();
        void Join(int a, int b) { map[a].Add(b); map[b].Add(a); }
        for (int i = 0; i < 36; i++) Join(i, (i + 1) % 36);
        for (int k = 0; k < 6; k++) { Join(k * 6, 36 + k); Join(36 + k, 42 + 2 * k); }
        for (int j = 0; j < 12; j++) Join(42 + j, 42 + (j + 1) % 12);
        foreach (int j in new[] { 43, 47, 51 }) Join(j, Roost);
        return map;
    }

    /// <summary>
    /// Where <paramref name="steps"/> steps from <paramref name="start"/> can end, never turning straight
    /// back. The roost is closed until <paramref name="home"/>, and then flying in ends the move early, unless
    /// the roll must be <paramref name="exact"/>.
    /// </summary>
    public static IReadOnlyList<int> Reach(int start, int steps, bool home, bool exact = false)
    {
        var ends = new SortedSet<int>();
        void Walk(int at, int from, int left)
        {
            if (left == 0 || at == Roost && at != start && !exact) { ends.Add(at); return; }
            foreach (int next in Neighbours[at])
                if (next != from && (next != Roost || home)) Walk(next, at, left - 1);
        }
        Walk(start, -1, steps);
        return ends.ToList();
    }

    // ── State ───────────────────────────────────────────────────────

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    private static int PlayersIn(Board board) => Math.Clamp(board.Players, 2, 6);

    public static bool IsTimed(Board board) => SetupOf(board).Timed;
    public static int FeathersNeeded(Board board) => SetupOf(board).Full ? 6 : 3;
    public static bool IsTyped(Board board) => SetupOf(board).Typed;

    /// <summary>The player's partner sitting opposite, in a game of pairs, or none.</summary>
    public static Player PartnerOf(Board board, Player p)
    {
        int n = PlayersIn(board);
        return SetupOf(board).Pairs && n is 4 or 6 && p != Player.None ? (Player)(((int)p - 1 + n / 2) % n + 1) : Player.None;
    }

    public static int OwlCell(Player p) => FirstOwlCell + (int)p - 1;
    public static int FeatherCell(Player p, Subject s) => FirstFeatherCell + ((int)p - 1) * Size + (int)s;
    public static bool IsSecret(int cell) => cell >= SecretFrom;

    public static Player ToAct(Board board) => board[TurnCell];
    public static Phase PhaseOf(Board board) => (Phase)board.GetCount(TurnCell);
    public static int Die(Board board) => board.GetCount(DieCell);
    public static int SpaceOf(Board board, Player p) => board.GetCount(OwlCell(p));
    public static bool HasFeather(Board board, Player p, Subject s) =>
        board.GetPiece(FeatherCell(p, s)) == PieceType.King || PartnerOf(board, p) is var mate and not Player.None && board.GetPiece(FeatherCell(mate, s)) == PieceType.King;
    public static int Feathers(Board board, Player p) => Subjects.All.Count(s => HasFeather(board, p, s));
    public static bool CanGoHome(Board board, Player p) => Feathers(board, p) >= FeathersNeeded(board);

    /// <summary>How many questions on <paramref name="s"/> the player has been asked, and got right.</summary>
    public static (int Asked, int Right) Record(Board board, Player p, Subject s) =>
        (board.GetCount(FeatherCell(p, s)) / 100, board.GetCount(FeatherCell(p, s)) % 100);

    /// <summary>The player who is flying, asked and scored now, even while a rival picks their subject.</summary>
    public static Player Flying(Board board) => IsFinal(board) ? board[FinalCell] : ToAct(board);
    public static bool IsFinal(Board board) => board[FinalCell] != Player.None;

    /// <summary>The subject of the question asked, or about to be.</summary>
    public static Subject? SubjectNow(Board board) => board.GetCount(SubjectCell) is > 0 and var n ? (Subject)(n - 1) : null;

    /// <summary>The question on show: being answered, or answered last. Null before the first, or if it has since been taken out of the bank.</summary>
    public static Question? QuestionNow(Board board) => QuestionBank.Find(board.GetCount(QuestionCell));
    public static int OrderNow(Board board) => board.GetCount(OrderCell);

    /// <summary>Who answered last and what they chose (0–3, or null when the time ran out). None while a question is open.</summary>
    public static (Player By, int? Choice, bool Right) LastAnswer(Board board)
    {
        int n = board.GetCount(AnswerCell);
        if (n == 0) return (Player.None, null, false);
        int? choice = n is TimedOut or TypedWrong ? null : n - 1;
        return (board[AnswerCell], choice, choice == Question.RightAt(OrderNow(board)));
    }

    /// <summary>Whether the last answer was no answer: the time ran out.</summary>
    public static bool RanOut(Board board) => board.GetCount(AnswerCell) == TimedOut;

    /// <summary>The move for an answer typed to the question on show.</summary>
    public static (int From, int To) TypedMove(Board board, string given) =>
        QuestionNow(board) is { } q && TypedAnswer.Match(given, q.Choices(OrderNow(board))) is { } k ? (-1, FirstChoiceCell + k) : (TypedWrongFrom, TurnCell);

    /// <summary>Whether the last move was an answer, so the question and the right answer are still on show.</summary>
    public static bool JustAnswered(Board board) => LastAnswer(board).By != Player.None && Die(board) == 0 && PhaseOf(board) != Phase.Read;

    /// <summary>Time to read a question before a computer answers it, and to take in the answer before play goes on.</summary>
    public int PauseBeforeComputer(Board board) => PhaseOf(board) == Phase.Answer ? 3500 : JustAnswered(board) ? 2800 : 900;

    private static void Set(Board board, int cell, Player p, PieceType piece, int count)
    {
        board.MakeMove(cell, p, piece);
        board.SetCount(cell, count);
    }

    // The questions used in this game, a bit each. A bank bigger than the bits shares them, which only
    // means a few unasked questions are passed over.
    private const int UsedBits = (Size * Size - UsedCells) * 30;
    private static readonly Lazy<Dictionary<int, int>> _bitOf =
        new(() => QuestionBank.All.Select(q => q.Id).Order().Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i % UsedBits));

    private static bool IsUsed(Board board, int id) =>
        _bitOf.Value.TryGetValue(id, out int bit) && (board.GetCount(UsedCells + bit / 30) >> bit % 30 & 1) == 1;

    private static void MarkUsed(Board board, int id)
    {
        if (!_bitOf.Value.TryGetValue(id, out int bit)) return;
        int cell = UsedCells + bit / 30;
        Set(board, cell, Player.None, PieceType.Mark, board.GetCount(cell) | 1 << bit % 30);
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (var p in PlayerTurns.InPlay(PlayersIn(board)))
        {
            Set(board, OwlCell(p), p, PieceType.Pawn, Roost);
            Set(board, Roost, Player.None, PieceType.Mark, board.GetCount(Roost) | 1 << (int)p - 1);
            foreach (var s in Subjects.All) Set(board, FeatherCell(p, s), p, PieceType.Mark, 0);
        }
        for (int k = 0; k < 4; k++) Set(board, FirstChoiceCell + k, Player.None, PieceType.Mark, k + 1);
        StartTurn(board, Player.X);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) =>
        IsValidBoard(board) && board[WinnerCell] is var w && w != Player.None ? w.WinFor() : GameResult.InProgress;

    private static bool CanAct(Board board, Player p) => IsValidBoard(board) && p != Player.None && ToAct(board) == p && PhaseOf(board) != Phase.Over;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => CanAct(board, player) ? [-1] : [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!CanAct(board, player)) return [];
        switch (PhaseOf(board))
        {
            case Phase.Roll:
                return from == -1 || from > RollFrom && from <= RollFrom + 6 ? [DieCell] : [];
            case Phase.Fly:
                return from == -1 ? Reach(SpaceOf(board, player), Die(board), CanGoHome(board, player), SetupOf(board).RollOn) : [];
            case Phase.ChooseSubject:
                return from == -1 ? Subjects.All.Select(NestOf).ToList() : []; // a subject is picked by its nest
            case Phase.Read:
                if (from == -1) return [SubjectCell];
                // A question since taken out of the bank still plays in old games; any other must fit the subject.
                return IsAsk(from) && (QuestionBank.Find(from - AskFrom) is not { } q || q.Subject == SubjectNow(board))
                    ? Enumerable.Range(0, Question.Orders).ToList() : [];
            case Phase.Answer:
                if (from == TimeUpFrom) return IsTimed(board) ? [TurnCell] : [];
                if (from == TypedWrongFrom) return IsTyped(board) ? [TurnCell] : [];
                return from == -1 ? [FirstChoiceCell, FirstChoiceCell + 1, FirstChoiceCell + 2, FirstChoiceCell + 3] : [];
            default:
                return [];
        }
    }

    public static bool IsAsk(int from) => from >= AskFrom && from < AskFrom + AskCodes;

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That isn't a move open now.");
        var phase = PhaseOf(board);
        if (from == -1 && phase is Phase.Roll or Phase.Read)
            throw new InvalidOperationException("Use the button for this.");
        switch (phase)
        {
            case Phase.Roll:
                Set(board, DieCell, player, PieceType.Hit, from - RollFrom);
                SetTurn(board, player, Phase.Fly);
                break;
            case Phase.Fly:
                MoveOwl(board, player, to);
                Land(board, player, to);
                break;
            case Phase.ChooseSubject:
                SetSubject(board, SubjectOf(to)!.Value);
                SetTurn(board, Flying(board), Phase.Read);
                break;
            case Phase.Read:
                int id = from - AskFrom;
                Set(board, QuestionCell, Player.None, PieceType.Mark, id);
                Set(board, OrderCell, Player.None, PieceType.Mark, to);
                if (board.GetCount(FirstQuestionCell) == 0) Set(board, FirstQuestionCell, Player.None, PieceType.Mark, id);
                MarkUsed(board, id);
                board.UndoMove(AnswerCell);
                Set(board, AskedCell, Player.None, PieceType.Mark, board.GetCount(AskedCell) + 1);
                SetTurn(board, player, Phase.Answer);
                break;
            case Phase.Answer:
                Answer(board, player, from == -1 ? to - FirstChoiceCell : null, from == TypedWrongFrom ? TypedWrong : TimedOut);
                break;
        }
    }

    private static void MoveOwl(Board board, Player p, int to)
    {
        int bit = 1 << (int)p - 1, from = SpaceOf(board, p);
        int left = board.GetCount(from) & ~bit;
        if (left == 0) board.UndoMove(from); else board.SetCount(from, left);
        Set(board, to, Player.None, PieceType.Mark, board.GetCount(to) | bit);
        board.SetCount(OwlCell(p), to);
    }

    private static void SetTurn(Board board, Player p, Phase phase) => Set(board, TurnCell, p, p == Player.None ? PieceType.None : PieceType.Pawn, (int)phase);
    private static void SetSubject(Board board, Subject s) => Set(board, SubjectCell, Player.None, PieceType.Mark, (int)s + 1);

    /// <summary>Starts a turn: a roll, or, for an owl waiting at the roost with its feathers, another last question.</summary>
    private static void StartTurn(Board board, Player p)
    {
        board.UndoMove(AskedCell);
        board.UndoMove(FinalCell);
        board.UndoMove(DieCell);
        if (SpaceOf(board, p) == Roost && CanGoHome(board, p)) StartFinal(board, p);
        else SetTurn(board, p, Phase.Roll);
    }

    /// <summary>The last question: the next player picks its subject.</summary>
    private static void StartFinal(Board board, Player p)
    {
        Set(board, FinalCell, p, PieceType.King, 1);
        SetTurn(board, p.Next(PlayersIn(board)), Phase.ChooseSubject);
    }

    private static void Land(Board board, Player p, int space)
    {
        switch (KindOf(space))
        {
            case SpaceKind.SecondWind: SetTurn(board, p, Phase.Roll); break;
            case SpaceKind.YourChoice: SetTurn(board, p, Phase.ChooseSubject); break;
            case SpaceKind.Roost: StartFinal(board, p); break;
            default:
                SetSubject(board, SubjectOf(space)!.Value);
                SetTurn(board, p, Phase.Read);
                break;
        }
    }

    private static void Answer(Board board, Player p, int? choice, int none)
    {
        bool right = choice == Question.RightAt(OrderNow(board));
        var subject = SubjectNow(board)!.Value;
        int cell = FeatherCell(p, subject);
        Set(board, AnswerCell, p, right ? PieceType.Hit : PieceType.Miss, choice is { } c ? c + 1 : none);
        board.SetCount(cell, board.GetCount(cell) + 100 + (right ? 1 : 0));

        if (right && IsFinal(board))
        {
            Set(board, WinnerCell, p, PieceType.King, 1);
            SetTurn(board, Player.None, Phase.Over);
            return;
        }
        if (right && KindOf(SpaceOf(board, p)) == SpaceKind.Nest)
            Set(board, cell, p, PieceType.King, board.GetCount(cell));
        if (right && (SetupOf(board).RollOn || board.GetCount(AskedCell) < QuestionsPerTurn))
        {
            board.UndoMove(DieCell);
            SetTurn(board, p, Phase.Roll);
        }
        else StartTurn(board, p.Next(PlayersIn(board)));
    }

    public int HeuristicEvaluate(Board board, Player maximizer) =>
        Feathers(board, maximizer) - PlayerTurns.InPlay(PlayersIn(board)).Where(p => p != maximizer).Select(p => Feathers(board, p)).DefaultIfEmpty(0).Max();

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Actions ─────────────────────────────────────────────────────

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!CanAct(board, player)) return [];
        switch (PhaseOf(board))
        {
            case Phase.Roll:
                return [new GameAction("🎲 Roll", RollFrom + _random.Next(1, 7), DieCell, Primary: true, Cell: DieCell)];
            case Phase.ChooseSubject:
                return Subjects.All.Select(s => new GameAction($"{Subjects.Icon(s)} {Subjects.Name(s)}", -1, NestOf(s))).ToList();
            case Phase.Read:
                var (from, to) = PickQuestion(board);
                var subject = SubjectNow(board)!.Value;
                return [new GameAction($"{Subjects.Icon(subject)} Read the question", from, to, Primary: true, Cell: SubjectCell)];
            default:
                return [];
        }
    }

    private static bool Suits(Board board, Question q) => (!IsTyped(board) || TypedAnswer.Suits(q)) && SetupOf(board).Pack switch
    {
        Pack.Gentle => q.Difficulty <= 2,
        Pack.Tough => q.Difficulty >= 2,
        _ => true,
    };

    private (int From, int To) PickQuestion(Board board)
    {
        var used = QuestionBank.All.Where(q => IsUsed(board, q.Id)).Select(q => q.Id).ToHashSet();
        return (AskFrom + QuestionBank.Pick(SubjectNow(board)!.Value, used, _random, QuestionsShown, q => Suits(board, q)).Id, _random.Next(Question.Orders));
    }

    // ── Computer play ───────────────────────────────────────────────

    public static int Encode(int from, int to) => (from + 1) * 10000 + to;

    /// <summary>
    /// The subject a computer player is best at and the one it is worst at. They follow from the game's
    /// first question, so they differ from game to game but not within one.
    /// </summary>
    public static (Subject Strong, Subject Weak) Traits(Board board, Player p)
    {
        int key = board.GetCount(FirstQuestionCell) * 31 + (int)p * 7;
        int strong = key % 6;
        return ((Subject)strong, (Subject)((strong + 1 + key / 6 % 5) % 6));
    }

    /// <summary>
    /// How likely a computer is to know a question of <paramref name="hardness"/> 1–3. When it doesn't, it
    /// guesses. This is the only use it makes of the answer.
    /// </summary>
    public static double Knows(Board board, Player p, Subject subject, int hardness, Difficulty level)
    {
        double[] odds = level switch
        {
            Difficulty.Easy => [0.55, 0.30, 0.10],
            Difficulty.Hard => [0.92, 0.75, 0.50],
            _ => [0.75, 0.50, 0.25],
        };
        var (strong, weak) = Traits(board, p);
        double shift = subject == strong ? 0.15 : subject == weak ? -0.15 : 0;
        return Math.Clamp(odds[Math.Clamp(hardness, 1, 3) - 1] + shift, 0.05, 0.97);
    }

    /// <summary>The chance of a right answer on a subject before the question is seen, lucky guesses included.</summary>
    private static double Expects(Board board, Player p, Subject s, Difficulty level) =>
        0.25 + 0.75 * Knows(board, p, s, 2, level);

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!CanAct(board, player)) return null;
        switch (PhaseOf(board))
        {
            case Phase.Roll: return Encode(RollFrom + _random.Next(1, 7), DieCell);
            case Phase.Fly: return Encode(-1, ChooseSpace(board, player, difficulty));
            case Phase.ChooseSubject: return Encode(-1, NestOf(ChooseSubject(board, player, difficulty)));
            case Phase.Read:
                var (from, to) = PickQuestion(board);
                return Encode(from, to);
            default:
                bool knows = _random.NextDouble() < Knows(board, player, SubjectNow(board)!.Value, QuestionNow(board)?.Difficulty ?? 2, difficulty);
                if (!knows && IsTyped(board)) return Encode(TypedWrongFrom, TurnCell); // nothing to guess from
                return Encode(-1, FirstChoiceCell + (knows ? Question.RightAt(OrderNow(board)) : _random.Next(4)));
        }
    }

    private Subject ChooseSubject(Board board, Player player, Difficulty difficulty)
    {
        if (difficulty == Difficulty.Easy) return (Subject)_random.Next(6);
        var asked = Flying(board);
        return asked == player
            ? Traits(board, player).Strong
            : Subjects.All.OrderBy(s => Form(board, asked, s)).ThenBy(_ => _random.Next()).First(); // a rival's worst
    }

    /// <summary>How well a player has done on a subject, from 0 to 1; a half when it hasn't come up.</summary>
    private static double Form(Board board, Player p, Subject s)
    {
        var (asked, right) = Record(board, p, s);
        return (right + 1.0) / (asked + 2);
    }

    private int ChooseSpace(Board board, Player p, Difficulty difficulty)
    {
        var options = GetValidDestinations(board, -1, p);
        if (difficulty == Difficulty.Easy && _random.Next(2) == 0) return options[_random.Next(options.Count)]; // half its flights wander
        bool home = CanGoHome(board, p);
        var distance = Distances(board, p, home);
        return difficulty != Difficulty.Hard
            ? options.OrderBy(o => distance[o]).ThenBy(_ => _random.Next()).First()
            : options.MaxBy(o => Worth(board, p, o, home, distance, 2));
    }

    /// <summary>Steps from every space to the nearest nest still needed, or to the roost once ready to go home.</summary>
    private static int[] Distances(Board board, Player p, bool home)
    {
        var goals = home ? [Roost] : Subjects.All.Where(s => !HasFeather(board, p, s)).Select(NestOf).ToArray();
        var distance = Enumerable.Repeat(99, Spaces).ToArray();
        var queue = new Queue<int>(goals);
        foreach (int g in goals) distance[g] = 0;
        while (queue.TryDequeue(out int at))
            foreach (int next in Neighbours[at])
                if (distance[next] == 99 && (next != Roost || home)) { distance[next] = distance[at] + 1; queue.Enqueue(next); }
        return distance;
    }

    /// <summary>
    /// Hard's view of landing on a space, looking up to two more rolls ahead: the chance of the feather (or
    /// the win) it is after, soon, given the subjects it is good at.
    /// </summary>
    private static double Worth(Board board, Player p, int space, bool home, int[] distance, int rolls)
    {
        double near = Math.Pow(0.85, distance[space]) * 0.5; // what being close is worth when the turn ends here
        if (space == Roost) return 1;
        var kind = KindOf(space);
        double right = kind switch
        {
            SpaceKind.SecondWind => 1,
            SpaceKind.YourChoice => Expects(board, p, Traits(board, p).Strong, Difficulty.Hard),
            _ => Expects(board, p, SubjectOf(space)!.Value, Difficulty.Hard),
        };
        if (!home && kind == SpaceKind.Nest && distance[space] == 0) return right + (1 - right) * near;
        double onward = near;
        if (rolls > 0)
        {
            double sum = 0;
            for (int die = 1; die <= 6; die++) sum += Reach(space, die, home, SetupOf(board).RollOn).Max(o => Worth(board, p, o, home, distance, rolls - 1));
            onward = sum / 6;
        }
        return right * onward + (1 - right) * near;
    }

    // ── Prompts and notation ────────────────────────────────────────

    /// <summary>"the nest of Nature &amp; science", "a Second wind".</summary>
    public static string SpaceName(int space) => KindOf(space) switch
    {
        SpaceKind.Nest => $"the nest of {Subjects.Name(SubjectOf(space)!.Value)}",
        SpaceKind.SecondWind => "a Second wind",
        SpaceKind.YourChoice => "Your choice",
        SpaceKind.Roost => "the roost",
        _ => $"a space on {Subjects.Name(SubjectOf(space)!.Value)}",
    };

    public string? DescribePhase(Board board, Player toMove) => DescribePhase(board, toMove, p => p.ToString());

    public string? DescribePhase(Board board, Player toMove, Func<Player, string> name)
    {
        if (!CanAct(board, toMove)) return null;
        var flying = Flying(board);
        int need = FeathersNeeded(board), have = Feathers(board, flying);
        switch (PhaseOf(board))
        {
            case Phase.Roll:
                return have >= need
                    ? $"{name(flying)} has {have} feathers. Roll, and fly home to the roost."
                    : $"Roll the die. {name(flying)} has {have} of the {need} feathers needed.";
            case Phase.Fly:
                return have >= need
                    ? $"You rolled {Die(board)}. Fly to a ringed space. The roost is open{(SetupOf(board).RollOn ? ", if you can reach it exactly" : ", and you needn't reach it exactly")}."
                    : $"You rolled {Die(board)}. Fly to a ringed space. A right answer on a nest you need wins its feather.";
            case Phase.ChooseSubject:
                return flying == toMove
                    ? "Your choice: pick the subject of your question."
                    : $"{name(flying)} is home for the last question. {name(toMove)}, pick its subject.";
            case Phase.Read:
                string subject = Subjects.Name(SubjectNow(board)!.Value);
                string stake = IsFinal(board) ? " Get this right to win the game." : "";
                return $"{name(toMove)}: a question on {subject}.{stake}{(IsTimed(board) ? $" You have {SecondsToAnswer} seconds from when you read it." : "")}";
            default:
                return $"{name(toMove)}, {(IsTyped(board) ? "type your" : "choose an")} answer.";
        }
    }

    public string? DescribeResult(Board board, Func<Player, string> name) =>
        board[WinnerCell] is var w && w != Player.None ? $"{name(w)}{(PartnerOf(board, w) is var mate and not Player.None ? $" and {name(mate)}" : "")} flew home with {Feathers(board, w)} feathers and answered the last question." : null;

    /// <summary>"Rolled 4", "Flew to the nest of Places", "Right: won the feather of Places".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        switch (PhaseOf(before))
        {
            case Phase.Roll: return $"Rolled {Die(after)}";
            case Phase.Fly: return $"Flew to {SpaceName(to)}";
            case Phase.ChooseSubject: return $"Chose {Subjects.Name(SubjectNow(after)!.Value)}";
            case Phase.Read: return $"Read a question on {Subjects.Name(SubjectNow(before)!.Value)}";
            case Phase.Answer:
                var (_, choice, right) = LastAnswer(after);
                if (RanOut(after)) return "Ran out of time";
                if (!right) return "Answered wrong";
                if (after[WinnerCell] == mover) return "Answered the last question right";
                var s = SubjectNow(before)!.Value;
                return HasFeather(after, mover, s) && !HasFeather(before, mover, s) ? $"Right: won the feather of {Subjects.Name(s)}" : "Answered right";
            default: return null;
        }
    }
}
