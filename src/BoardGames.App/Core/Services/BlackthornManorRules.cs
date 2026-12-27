using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using static BoardGames.App.Core.Services.Mystery;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Blackthorn Manor: who took the emerald, what is it hidden in, and in which room? A game of questions for 2 to 6, in the
/// manner of Cluedo. The game itself is in <see cref="Mystery"/>; this keeps it on the grid and turns clicks into plays.
/// <para>
/// 30×30 grid. Rows 0 to 15: the squares of the house, empty, only to be clicked; right of them, from column 22, the marks each
/// player has made in their own notebook, 21 cells a player (a digit from 0 to 3 for each player there is a column for). Row 16: where the six people are (place + 1), the
/// dice (6 and 7) and, once it is over, the answer (from 9); then the cards left over, which lie open (from 12). Row 17: the 21 cards as a list to click. Rows 18 to 20: the
/// hands, ten cells a player. Rows 21 to 26, a player each: their notes on each card (0 to 20), how many cards (21), whether
/// they are out (22) and the card just shown to them (23). Rows 27 and 28: the questions. Row 29: the bookkeeping, the
/// answer and the seed being secret.
/// </para>
/// </summary>
public sealed class BlackthornManorRules(Random random) : TableGame(random)
{
    public BlackthornManorRules() : this(new Random()) { }

    public const int Size = 30, PeopleCells = 16 * Size, DiceCells = PeopleCells + 6, FoundCells = PeopleCells + 9, OpenCells = PeopleCells + 12, ListCells = 17 * Size, HandCells = 18 * Size, NoteCells = 21 * Size, AskedCells = 27 * Size, MostAsked = 60, State = 29 * Size;
    private const int PhaseCell = State, TurnOf = State + 1, PersonCell = State + 2, ThingCell = State + 3, RoundsCell = State + 4, MovedCell = State + 5, AnswerCells = State + 20, SeedCell = State + 23;
    /// <summary>What the player to act has clicked in the list, each + 1: a person, a thing and a room; and whether they are about to name the thief.</summary>
    public const int PickCells = State + 6, NamingCell = State + 9;
    /// <summary>1 while the player to act is marking the notebook, or 2 + the card they are marking.</summary>
    public const int MarkingCell = State + 10;
    /// <summary>Who showed a card to the last question, + 1, or 9 for nobody.</summary>
    public const int ShownByCell = State + 13;
    public const int RollFrom = 10_000, PassageFrom = 10_001, StayFrom = 10_002, AskFrom = 10_003, EndFrom = 10_004, NameFrom = 10_005, SureFrom = 10_006, BackFrom = 10_007, MarkFrom = 10_008, MarkedFrom = 10_020;

    public static readonly int[] PlayerCounts = [2, 3, 4, 5, 6];
    public static readonly string[] Variants = ["People can be walked past", "People block the way, and all cards are dealt"];

    public override GameType Type => GameType.BlackthornManor;
    protected override int GridSize => Size;
    protected override int MostPlayers => 6;

    public static int SquareCell(int place) => place / Wide * Size + place % Wide;
    private static int PlaceOf(int cell) => cell / Size * Wide + cell % Size;
    public static int HandCell(Player p, int k) => HandCells + ((int)p - 1) * 10 + k;
    public static int NoteCell(Player p, int k) => NoteCells + ((int)p - 1) * Size + k;

    /// <summary>A player's own marks on a card.</summary>
    public static int MarkCell(Player p, int card) => (((int)p - 1) * AllCards + card) is var k ? k / 8 * Size + Wide + k % 8 : 0;
    private static readonly string[] Marks = ["nothing", "?", "✔", "✕"];
    private static int MarkOf(Board board, Player p, int card, int about) => board.GetCount(MarkCell(p, card)) >> 2 * about & 3;

    // ── To and from the grid ────────────────────────────────────────

    public Mystery Read(Board board)
    {
        var all = Everyone(board);
        int C(int cell) => board.GetCount(cell);
        List<int> Row(int first, int n) => [.. Enumerable.Range(first, n).Select(C).Where(x => x > 0).Select(x => x - 1)];
        int turn = C(TurnOf), n = all.Count;
        var g = new Mystery
        {
            N = n, Strict = board.Variant == 1, Turn = turn, Actor = (int)ToAct(board) - 1, Now = (Phase)C(PhaseCell), DieA = C(DiceCells), DieB = C(DiceCells + 1), Person = C(PersonCell), Thing = C(ThingCell), Rounds = C(RoundsCell),
            Place = [.. Row(PeopleCells, People)], Moved = [.. all.Select((_, q) => (C(MovedCell) >> q & 1) == 1)], Out = [.. all.Select(p => C(NoteCell(p, 22)) == 1)], Hand = [.. all.Select(p => Row(HandCell(p, 0), 10))],
            Open = Row(OpenCells, 4), Answer = [.. Row(AnswerCells, 3)], LastShown = C(NoteCell((Player)(turn + 1), 23)) - 1, Seen = new int[n, AllCards],
            Asked = [.. Row(AskedCells, MostAsked).Select(x => new Question(x / 2268, x / 378 % 6, FirstThing + x / 63 % 6, FirstRoom + x / 7 % 9, x % 7 - 1))]
        };
        // Whoever else is marked as holding a card in the notes has shown it.
        foreach (var p in all)
            for (int c = 0; c < AllCards; c++)
                for (int q = 0, code = C(NoteCell(p, c)) - 1; q < n; q++, code /= 3) if (code % 3 == 2 && q != (int)p - 1) g.Seen[(int)p - 1, c] = q + 1;
        return g;
    }

    private void Write(Board board, Mystery g)
    {
        bool over = g.Now == Phase.Over;
        for (int k = 0; k < People; k++) Set(board, PeopleCells + k, k < g.N ? (Player)(k + 1) : Player.None, PieceType.Rook, g.Place[k] + 1);
        Set(board, DiceCells, Player.None, PieceType.Mark, g.DieA);
        Set(board, DiceCells + 1, Player.None, PieceType.Mark, g.DieB);
        for (int k = 0; k < 3; k++)
        {
            board.SetCount(AnswerCells + k, g.Answer[k] + 1);
            Set(board, FoundCells + k, Player.None, PieceType.Mark, over ? g.Answer[k] + 1 : 0);
            board.SetCount(PickCells + k, 0);
        }
        for (int k = 0; k < g.Open.Count; k++) Set(board, OpenCells + k, Player.None, PieceType.Queen, g.Open[k] + 1);
        for (int c = 0; c < AllCards; c++) Set(board, ListCells + c, Player.None, PieceType.Mark, c + 1);
        foreach (var p in Everyone(board))
        {
            int i = (int)p - 1;
            for (int k = 0; k < 10; k++)
            {
                board.UndoMove(HandCell(p, k));
                if (k < g.Hand[i].Count) Set(board, HandCell(p, k), p, over ? PieceType.Queen : PieceType.Pawn, g.Hand[i][k] + 1);
            }
            // A note is a digit for each player: 0 don't know, 1 hasn't got it, 2 has it.
            var has = g.Plain(i);
            for (int c = 0; c < AllCards; c++)
            {
                int code = 0;
                for (int q = g.N - 1; q >= 0; q--) code = code * 3 + (has[c, q] == 0 ? 0 : has[c, q] < 0 ? 1 : 2);
                Set(board, NoteCell(p, c), p, PieceType.Pawn, code + 1);
            }
            Set(board, NoteCell(p, 21), p, PieceType.Mark, g.Hand[i].Count);
            Set(board, NoteCell(p, 22), p, PieceType.Mark, g.Out[i] ? 1 : 0);
            Set(board, NoteCell(p, 23), p, PieceType.Pawn, i == g.Turn ? g.LastShown + 1 : 0);
        }
        var asked = g.Asked.Skip(g.Asked.Count - MostAsked).ToList();
        for (int k = 0; k < MostAsked; k++)
            board.SetCount(AskedCells + k, k < asked.Count && asked[k] is var a ? a.By * 2268 + a.Person * 378 + (a.Thing - FirstThing) * 63 + (a.Room - FirstRoom) * 7 + a.Shown + 1 + 1 : 0);
        int moved = 0;
        for (int q = 0; q < g.N; q++) if (g.Moved[q]) moved |= 1 << q;
        foreach (var (cell, value) in new[] { (PhaseCell, (int)g.Now), (TurnOf, g.Turn), (PersonCell, g.Person), (ThingCell, g.Thing), (RoundsCell, g.Rounds), (MovedCell, moved), (NamingCell, 0),
            (ShownByCell, g.Now == Phase.Done && g.RoomNow >= 0 && g.Asked.Count > 0 && g.Asked[^1].By == g.Turn ? g.Asked[^1].Shown < 0 ? 9 : g.Asked[^1].Shown + 1 : 0) }) board.SetCount(cell, value);
        SetTurn(board, (Player)(g.Actor + 1));
        if (over) Finish(board);
    }

    // ── The deal and the moves ──────────────────────────────────────

    protected override void Deal(Board board, Random rng)
    {
        board.SetCount(SeedCell, 1 + rng.Next(1_000_000_000));
        Write(board, Mystery.Deal(PlayersIn(board), rng, board.Variant == 1));
    }

    private static int[] Picks(Board board) => [.. Enumerable.Range(0, 3).Select(k => board.GetCount(PickCells + k) - 1)];

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        bool naming = board.GetCount(NamingCell) == 1;
        var g = Read(board);
        if (board.GetCount(MarkingCell) > 0) { for (int c = 0; c < AllCards; c++) into.Add((-1, ListCells + c)); return; }
        if (naming || g.Now == Phase.Ask) { for (int c = 0; c < (naming ? AllCards : FirstRoom); c++) into.Add((-1, ListCells + c)); return; }
        foreach (var m in g.Options())
        {
            if (m.Kind == Kind.Walk) into.Add((-1, SquareCell(m.A)));
            if (m.Kind == Kind.Show) into.Add((-1, HandCell(player, g.Hand[(int)player - 1].IndexOf(m.A))));
        }
    }

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        var pick = Picks(board);
        if (board.GetCount(NamingCell) == 1)
        {
            if (pick.All(c => c >= 0)) yield return new GameAction($"I'm sure: {CardNames[pick[0]]}, {In(pick[1])}, {Where(pick[2])}", SureFrom, 0, Primary: true);
            yield return new GameAction("Not yet", BackFrom, 0);
            yield break;
        }
        var g = Read(board);
        if (board.GetCount(MarkingCell) is var marking and > 0)
        {
            if (marking > 1)
                for (int q = 0; q < g.N; q++)
                    yield return new GameAction($"{(q == (int)player - 1 ? "You" : q == 0 ? "X" : q == 1 ? "O" : $"Player {q + 1}")}: {Marks[(MarkOf(board, player, marking - 2, q) + 1) % 4]}", MarkedFrom + q, 0);
            yield return new GameAction("Close the notebook", BackFrom, 0, Primary: true);
            yield break;
        }
        switch (g.Now)
        {
            case Phase.Start:
                if (g.Moved[g.Turn]) yield return new GameAction($"Ask here, {Where(FirstRoom + g.RoomNow)}", StayFrom, 0);
                if (g.RoomNow >= 0 && Mystery.PassageFrom(g.RoomNow) is var to and >= 0) yield return new GameAction($"Secret passage to the {CardNames[FirstRoom + to].ToLowerInvariant()}", PassageFrom, 0);
                yield return new GameAction("Roll the dice", RollFrom, 0, Primary: true);
                yield return new GameAction("Name the thief", NameFrom, 0);
                yield return new GameAction("Write in the notebook", MarkFrom, 0);
                break;
            case Phase.Ask:
                if (pick[0] >= 0 && pick[1] >= 0) yield return new GameAction($"Was it {CardNames[pick[0]]}, {In(pick[1])}?", AskFrom, 0, Primary: true);
                break;
            case Phase.Done:
                yield return new GameAction("End turn", EndFrom, 0, Primary: true);
                yield return new GameAction("Name the thief", NameFrom, 0);
                yield return new GameAction("Write in the notebook", MarkFrom, 0);
                break;
        }
    }

    protected override void Play(Board board, int from, int to, Player player)
    {
        if (from == NameFrom) { board.SetCount(NamingCell, 1); return; }
        if (from == MarkFrom) { board.SetCount(MarkingCell, 1); return; }
        if (from is >= MarkedFrom and < MarkedFrom + People)
        {
            // The mark for one player steps on: nothing, ?, a tick, a cross.
            int about = from - MarkedFrom, card = board.GetCount(MarkingCell) - 2, cell = MarkCell(player, card);
            int marks = board.GetCount(cell) & ~(3 << 2 * about) | (MarkOf(board, player, card, about) + 1) % 4 << 2 * about;
            Set(board, cell, player, PieceType.Pawn, marks);
            return;
        }
        if (from == BackFrom)
        {
            for (int k = 0; k < 5; k++) board.SetCount(PickCells + k, 0);
            return;
        }
        if (from == -1 && to >= ListCells && to < ListCells + AllCards)
        {
            int card = to - ListCells;
            if (board.GetCount(MarkingCell) > 0) { board.SetCount(MarkingCell, card + 2); return; }
            board.SetCount(PickCells + (card < FirstThing ? 0 : card < FirstRoom ? 1 : 2), card + 1);
            return;
        }
        // The dice go by a hidden number that moves on with every play, so that a game replays the same way.
        int seed = board.GetCount(SeedCell);
        board.SetCount(SeedCell, (int)(seed * 48271L % 2147483647));
        var g = Read(board);
        var pick = Picks(board);
        g.Do(from switch
        {
            RollFrom => new(Kind.Roll),
            PassageFrom => new(Kind.Passage),
            StayFrom => new(Kind.Stay),
            AskFrom => new(Kind.Ask, pick[0], pick[1]),
            SureFrom => new(Kind.Accuse, pick[0], pick[1], pick[2]),
            EndFrom => new(Kind.End),
            _ => to < PeopleCells ? new(Kind.Walk, PlaceOf(to)) : new Mystery.Move(Kind.Show, board.GetCount(to) - 1)
        }, new Random(seed));
        Write(board, g);
    }

    /// <summary>Whoever names the thief wins; so does the last one left when the others have guessed wrong.</summary>
    public override int ScoreOf(Board board, Player player) => IsValidBoard(board) && StageOf(board) == Stage.Over && board.GetCount(TurnOf) == (int)player - 1 ? 1 : 0;

    public override string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (!IsValidBoard(board) || StageOf(board) != Stage.Over) return null;
        var g = Read(board);
        string end = g.Out.Count(o => !o) == 1 ? $" {name((Player)(g.Turn + 1))} is the last one left." : $" {name((Player)(g.Turn + 1))} has solved it.";
        return $"It was {CardNames[g.Answer[0]]}: the emerald was {In(g.Answer[1])}, {Where(g.Answer[2])}.{end}";
    }

    // ── The computer ────────────────────────────────────────────────

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        if (board.GetCount(NamingCell) == 1 || board.GetCount(MarkingCell) > 0) return Encode(BackFrom, 0);
        var g = Read(board);
        var m = g.Pick(Random, difficulty switch { Difficulty.Easy => 0, Difficulty.Medium => 1, _ => 2 });
        int Click(int cell) => Encode(-1, cell);
        return m.Kind switch
        {
            Kind.Walk => Click(SquareCell(m.A)),
            Kind.Show => Click(HandCell(player, g.Hand[(int)player - 1].IndexOf(m.A))),
            Kind.Ask => Plan(board, player, [Click(ListCells + m.A), Click(ListCells + m.B), Encode(AskFrom, 0)]),
            Kind.Accuse => Plan(board, player, [Encode(NameFrom, 0), Click(ListCells + m.A), Click(ListCells + m.B), Click(ListCells + m.C), Encode(SureFrom, 0)]),
            Kind.Roll => Encode(RollFrom, 0),
            Kind.Passage => Encode(PassageFrom, 0),
            Kind.Stay => Encode(StayFrom, 0),
            _ => Encode(EndFrom, 0)
        };
    }

    // ── Words ───────────────────────────────────────────────────────

    private static string In(int thing) => $"in the {CardNames[thing].ToLowerInvariant()}";
    private static string Where(int room) => $"in the {CardNames[room].ToLowerInvariant()}";

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        var g = Read(board);
        string By(int q) => name((Player)(q + 1));
        if (board.GetCount(NamingCell) == 1) return "Click a person, a thing and a room in your notebook. If you are wrong you are out!";
        if (board.GetCount(MarkingCell) is var marking and > 0)
            return marking == 1 ? "Click a line in your notebook to write on it. Only you see your marks." : $"{CardNames[marking - 2]}: press a player to change your mark for them.";
        switch (g.Now)
        {
            case Phase.Start: return g.Moved[g.Turn] ? $"Someone's question has called you to the {CardNames[FirstRoom + g.RoomNow].ToLowerInvariant()}. Ask there, or move on." : "Roll the dice to walk through the house.";
            case Phase.Walk: return $"You rolled {g.DieA + g.DieB}. Click a room you can reach, or a square on the way.";
            case Phase.Ask: return $"You are {Where(FirstRoom + g.RoomNow)}. Click a person and a thing in your notebook to ask about them here.";
            case Phase.Show: return $"{By(g.Turn)} asks: {CardNames[g.Person]}, {In(g.Thing)}, {Where(FirstRoom + g.RoomNow)}? Click the card you will show them.";
            case Phase.Done:
                int shown = board.GetCount(ShownByCell);
                // The hint is only for the player to act, but in case others read it, the card itself is left to the table.
                return shown == 0 ? "You are on the way. End your turn." : shown == 9 ? "Nobody could show you a card!" : $"{By(shown - 1)} has shown you a card. It is in your notebook now.";
            default: return null;
        }
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom && from < DealFrom + Seeds) return "The emerald is gone!";
        var g = Read(before);
        var pick = Picks(before);
        switch (from)
        {
            case RollFrom: return $"Rolls {after.GetCount(DiceCells) + after.GetCount(DiceCells + 1)}";
            case PassageFrom: return $"Slips through to the {CardNames[FirstRoom + Mystery.PassageFrom(g.RoomNow)].ToLowerInvariant()}";
            case StayFrom: return "Stays to ask";
            case AskFrom: return $"Asks: {CardNames[pick[0]]}, {In(pick[1])}, {Where(FirstRoom + g.RoomNow)}?{(after.GetCount(PhaseCell) == (int)Phase.Done ? after.GetCount(ShownByCell) == 9 ? " Nobody can say no" : " A card is shown" : "")}";
            case EndFrom: return "Ends the turn";
            case NameFrom: return "Is about to name the thief";
            case BackFrom: return before.GetCount(MarkingCell) > 0 ? "Closes the notebook" : "Thinks again";
            case MarkFrom or >= MarkedFrom and < MarkedFrom + People: return "Writes in the notebook";
            case SureFrom: return $"Names {CardNames[pick[0]]}, {In(pick[1])}, {Where(pick[2])}: {(StageOf(after) == Stage.Over && after.GetCount(TurnOf) == g.Turn ? "right!" : "wrong, and out")}";
        }
        if (to >= ListCells && to < HandCells) return "Looks through the notebook";
        if (to >= HandCells) return "Shows a card";
        return RoomOf(PlaceOf(to)) is var room and >= 0 ? $"Goes into the {CardNames[FirstRoom + room].ToLowerInvariant()}" : "Walks along the corridor";
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => Size;
    public override int Rows(int size) => 27;
    public override bool HidesInformation => true;
    public override bool IsPrivate(int cell, PieceType piece) => piece == PieceType.Pawn;
    public override bool IsSecret(int cell) => cell >= AnswerCells && cell <= SeedCell;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("🔍", false);

    private static string SquareName(int place) => RoomOf(place) is var room and >= 0 ? CardNames[FirstRoom + room] : $"Corridor, row {place / Wide + 1}, square {place % Wide + 1}";

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (cell < PeopleCells && cell % Size >= Wide) return piece == PieceType.None || !visible ? "" : $"Your marks on {CardNames[(cell / Size * 8 + cell % Size - Wide) % AllCards]}: {OwnMarks(count)}";
        if (cell < PeopleCells) return cell % Size < Wide && (Corridor(PlaceOf(cell)) || RoomOf(PlaceOf(cell)) >= 0) ? SquareName(PlaceOf(cell)) : "";
        if (piece == PieceType.None) return "";
        if (cell < DiceCells) return $"{CardNames[cell - PeopleCells]}: {SquareName(count - 1)}";
        if (cell < FoundCells) return count > 0 ? $"Die: {count}" : "";
        if (cell >= OpenCells && cell < ListCells) return $"Open card: {CardNames[count - 1]}";
        if (cell < ListCells) return count > 0 ? $"The answer: {CardNames[count - 1]}" : "";
        if (cell < HandCells) return $"Notebook: {CardNames[count - 1]}";
        if (!visible) return "Hidden";
        if (cell < NoteCells) return CardNames[count - 1];
        int col = cell % Size;
        return col < AllCards ? $"Notes on {CardNames[col]}: {Notes(count - 1)}" : col == 21 ? $"{count} cards" : col == 22 ? count == 1 ? "Out" : "" : count > 0 ? $"Shown to you: {CardNames[count - 1]}" : "";
    }

    private static string OwnMarks(int marks) => marks == 0 ? "none" : string.Join(", ", Enumerable.Range(0, People).Where(q => (marks >> 2 * q & 3) > 0).Select(q => $"player {q + 1} {Marks[marks >> 2 * q & 3]}"));

    private static string Notes(int code)
    {
        var said = new List<string>();
        for (int q = 1; code > 0; q++, code /= 3) if (code % 3 > 0) said.Add($"player {q} {(code % 3 == 2 ? "has it" : "hasn't got it")}");
        return said.Count == 0 ? "nothing yet" : string.Join(", ", said);
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (cell < PeopleCells) return cell % Size >= Wide ? ("", "look-off") : Corridor(PlaceOf(cell)) ? ("·", "look-tile") : RoomOf(PlaceOf(cell)) is var room and >= 0 ? (CardNames[FirstRoom + room][..2], "look-tile") : ("", "look-off");
        if (piece == PieceType.None) return ("", "look-off");
        return !visible ? ("?", LookOf(owner)) : cell >= ListCells && cell < NoteCells ? (CardNames[count - 1][..2], LookOf(owner)) : ($"{count}", LookOf(owner));
    }
}
