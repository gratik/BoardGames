using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using static BoardGames.App.Core.Services.Conquest;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Continents: armies, dice and cards on a map of the world, for 2 to 6, in the manner of Risk. The game itself is in
/// <see cref="Conquest"/>; this keeps it on the grid and turns clicks into plays. Variant 0 is the short game, to 26
/// regions; variant 1 goes on until nobody else is left, variant 2 does too, with the regions claimed
/// and the first armies placed one at a time and a choice of how many dice to throw, and in variant 3 everyone has a secret mission.
/// <para>
/// 20×20 grid. Rows 0 and 1: the regions, the count being the armies. Row 2: the dice (0 to 4) and what the next set of
/// cards brings (5). Rows 4 to 9, a player each: cards (0 to 11, card + 1), how many cards (12), regions (13), armies (14)
/// new armies a turn (15) and the mission (16, private). Row 10: the bookkeeping. From row 11: the pack, and from row 14 the used cards (secret).
/// </para>
/// </summary>
public sealed class ContinentsRules(Random random) : TableGame(random)
{
    public ContinentsRules() : this(new Random()) { }

    public const int Size = 20, DiceCells = 2 * Size, WorthCell = DiceCells + 5, HandSpots = 12, State = 10 * Size, Deck = 11 * Size, UsedCells = 14 * Size, SeedCell = 17 * Size;
    private const int PhaseCell = State, LeftCell = State + 1, FromCell = State + 2, ToCell = State + 3, SetsCell = State + 4, RoundsCell = State + 5, WonCell = State + 6, SpareCells = State + 7, LastCell = State + 13;
    /// <summary>The region last placed on, and the last march being weighed, each + 1.</summary>
    private const int PlacedCell = State + 14, ShiftFrom = State + 15, ShiftTo = State + 16, AutoCell = State + 17, DiceCell = State + 18, DefenceCell = State + 19;
    public const int RestFrom = 10_000, ForMeFrom = 10_001, TradeFrom = 10_002, AgainFrom = 10_003, FightFrom = 10_004, EndFrom = 10_005, BackFrom = 10_006, DiceFrom = 10_010, DefendFrom = 10_020, MarchFrom = 20_000;

    public static readonly int[] PlayerCounts = [2, 3, 4, 5, 6];
    public static readonly string[] Variants = ["Short game (26 regions)", "The whole world", "The whole world, claiming regions and choosing your dice", "Secret missions"];
    private const int Classic = 2, Secret = 3;
    public static readonly string[] CardKinds = ["Scout", "Rider", "Cannon", "Flag"];

    public override GameType Type => GameType.Continents;
    protected override int GridSize => Size;
    protected override int MostPlayers => 6;

    public static int HandCell(Player p, int k) => ((int)p + 3) * Size + k;
    public static int InfoCell(Player p, int k) => HandCell(p, HandSpots + k);

    // ── To and from the grid ────────────────────────────────────────

    public Conquest Read(Board board)
    {
        var all = Everyone(board);
        int C(int cell) => board.GetCount(cell);
        List<int> Row(int first, int n) => [.. Enumerable.Range(first, n).Select(C).Where(x => x > 0).Select(x => x - 1)];
        return new Conquest
        {
            N = all.Count, Whole = board.Variant > 0, OneByOne = board.Variant == Classic, Auto = C(AutoCell), MostDice = C(DiceCell) is > 0 and var most ? most : 3, OneDie = C(DefenceCell), Turn = (int)ToAct(board) - 1, Now = (Phase)C(PhaseCell), Left = C(LeftCell), From = C(FromCell) - 1, To = C(ToCell) - 1, Sets = C(SetsCell), Rounds = C(RoundsCell), Won = C(WonCell) == 1,
            LastA = C(LastCell) / 10, LastB = C(LastCell) % 10, Spare = [.. all.Select(p => C(SpareCells + (int)p - 1))], Owner = [.. Enumerable.Range(0, Regions).Select(r => (int)board[r])], Armies = [.. Enumerable.Range(0, Regions).Select(C)],
            Hand = [.. all.Select(p => Row(HandCell(p, 0), HandSpots))], Pack = Row(Deck, AllCards), Used = Row(UsedCells, AllCards), Dice = [.. Enumerable.Range(DiceCells, 5).Select(C)],
            Mission = board.Variant == Secret ? [.. all.Select(p => C(InfoCell(p, 4)))] : []
        };
    }

    private void Write(Board board, Conquest g)
    {
        for (int r = 0; r < Regions; r++) Set(board, r, (Player)g.Owner[r], PieceType.Rook, g.Armies[r]);
        for (int k = 0; k < 5; k++) Set(board, DiceCells + k, Player.None, PieceType.Mark, g.Dice[k]);
        Set(board, WorthCell, Player.None, PieceType.Mark, SetWorth(g.Sets));
        foreach (var p in Everyone(board))
        {
            int i = (int)p - 1;
            g.Hand[i].Sort((a, b) => (KindOf(a), a).CompareTo((KindOf(b), b)));
            for (int k = 0; k < HandSpots; k++)
            {
                board.UndoMove(HandCell(p, k));
                if (k < g.Hand[i].Count) Set(board, HandCell(p, k), p, PieceType.Pawn, g.Hand[i][k] + 1);
            }
            int[] info = [g.Hand[i].Count, g.Count(i), g.ArmiesOf(i), g.Count(i) == 0 ? 0 : g.Income(i)];
            for (int k = 0; k < info.Length; k++) Set(board, InfoCell(p, k), p, k == 1 ? PieceType.King : PieceType.Mark, info[k]);
            if (g.Mission.Length > 0) Set(board, InfoCell(p, 4), p, PieceType.Pawn, g.Mission[i]);
            board.SetCount(SpareCells + i, g.Spare[i]);
        }
        for (int k = 0; k < AllCards; k++)
        {
            board.SetCount(Deck + k, k < g.Pack.Count ? g.Pack[k] + 1 : 0);
            board.SetCount(UsedCells + k, k < g.Used.Count ? g.Used[k] + 1 : 0);
        }
        foreach (var (cell, value) in new[] { (PhaseCell, (int)g.Now), (LeftCell, g.Left), (FromCell, g.From + 1), (ToCell, g.To + 1), (SetsCell, g.Sets), (RoundsCell, g.Rounds), (WonCell, g.Won ? 1 : 0), (LastCell, g.LastA * 10 + g.LastB), (AutoCell, g.Auto), (DiceCell, g.MostDice), (DefenceCell, g.OneDie) }) board.SetCount(cell, value);
        SetTurn(board, (Player)(g.Turn + 1));
        if (g.Now == Phase.Over) Finish(board);
    }

    // ── The deal and the moves ──────────────────────────────────────

    protected override void LayOut(Board board)
    {
        foreach (var p in Everyone(board)) Set(board, InfoCell(p, 1), p, PieceType.King, 0);
    }

    protected override void Deal(Board board, Random rng)
    {
        board.SetCount(SeedCell, 1 + rng.Next(1_000_000_000));
        Write(board, Conquest.Deal(PlayersIn(board), board.Variant > 0, rng, board.Variant == Classic, board.Variant == Secret));
    }

    private static bool Shifting(Board board) => board.GetCount(ShiftFrom) > 0;

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        if (Shifting(board)) return;
        foreach (var m in Read(board).Options())
        {
            if (m.Kind == Kind.Place) into.Add((-1, m.A));
            else if (m.Kind is Kind.Attack or Kind.Shift) into.Add((m.A, m.B));
        }
    }

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        var g = Read(board);
        if (Shifting(board))
        {
            int most = g.Armies[board.GetCount(ShiftFrom) - 1] - 1;
            foreach (int n in new[] { most, most / 2, 1 }.Where(n => n > 0).Distinct()) yield return new GameAction(n == most ? $"Move all {n} and end turn" : $"Move {n} and end turn", MarchFrom + n, 0, Primary: n == most);
            yield return new GameAction("Never mind", BackFrom, 0);
            yield break;
        }
        switch (g.Now)
        {
            case Phase.Muster or Phase.Place:
                if (g.Now == Phase.Place && g.SetsOf(g.Turn) is { Count: > 0 } sets)
                {
                    string worth = $"for {SetWorth(g.Sets)} armies";
                    if (sets.Count == 1) yield return new GameAction($"Hand in three cards {worth}", TradeFrom, 0, Primary: g.MustTrade);
                    else for (int k = 0; k < Math.Min(sets.Count, SetsOffered); k++)
                        yield return new GameAction($"{(k == 0 ? $"Hand in {worth}" : "Or")}: {string.Join(", ", sets[k].Select(c => c >= Wild ? "a flag" : Names[c]))}", TradeFrom, k, Primary: k == 0 && g.MustTrade);
                }
                if (g.MustTrade) break;
                if (g.Left > 1 && board.GetCount(PlacedCell) is var last and > 0) yield return new GameAction($"The other {g.Left} in {Names[last - 1]} too", RestFrom, 0, Primary: true);
                if (g.Now == Phase.Muster && !g.Claiming) yield return new GameAction(g.OneByOne ? "Place the rest for me" : "Place them for me", ForMeFrom, 0);
                break;
            case Phase.Attack:
                if (g.CanFightOn)
                {
                    yield return new GameAction("Attack again", AgainFrom, 0, Primary: true);
                    if (g.Armies[g.From] > 4) yield return new GameAction("Fight on until three are left", FightFrom, 0);
                }
                if (g.OneByOne) foreach (int n in new[] { 3, 2, 1 }.Where(n => n != g.MostDice)) yield return new GameAction(n == 1 ? "Throw 1 die at a time" : $"Throw up to {n} dice", DiceFrom + n, 0);
                if (g.OneByOne) yield return new GameAction((g.OneDie >> g.Turn & 1) == 1 ? "Defend with two dice again" : "Defend with one die from now on", DefendFrom, 0);
                yield return new GameAction("End turn", EndFrom, 0, Primary: !g.CanFightOn);
                break;
            case Phase.March:
                int all = g.Armies[g.From] - 1;
                foreach (int n in new[] { all, Math.Max(g.LastA, all / 2), g.LastA }.Distinct()) yield return new GameAction(n == all ? $"March all {n} in" : $"March {n} in", MarchFrom + n, 0, Primary: n == all);
                break;
        }
    }

    /// <summary>How many different sets of cards have a button.</summary>
    private const int SetsOffered = 4;

    protected override void Play(Board board, int from, int to, Player player)
    {
        if (from is > DiceFrom and <= DiceFrom + 3) { board.SetCount(DiceCell, from - DiceFrom); return; }
        if (from == DefendFrom) { board.SetCount(DefenceCell, board.GetCount(DefenceCell) ^ 1 << (int)player - 1); return; }
        int placed = board.GetCount(PlacedCell) - 1, shiftFrom = board.GetCount(ShiftFrom) - 1, shiftTo = board.GetCount(ShiftTo) - 1;
        foreach (int cell in new[] { PlacedCell, ShiftFrom, ShiftTo }) board.SetCount(cell, 0);
        if (from == BackFrom) return;
        if (from is >= 0 and < Regions && board[to] == player)
        {
            board.SetCount(ShiftFrom, from + 1);
            board.SetCount(ShiftTo, to + 1);
            return;
        }
        // Dice and pack go by a hidden number that moves on with every play, so that a game replays the same way.
        int seed = board.GetCount(SeedCell);
        board.SetCount(SeedCell, (int)(seed * 48271L % 2147483647));
        var rng = new Random(seed);
        var g = Read(board);
        int turn = g.Turn;
        switch (from)
        {
            case -1:
                g.Do(new(Kind.Place, to, 0, 1), rng);
                if (g.Left > 0 && g.Turn == turn) board.SetCount(PlacedCell, to + 1);
                break;
            case RestFrom: g.Do(new(Kind.Place, placed, 0, g.Left), rng); break;
            case ForMeFrom when g.OneByOne:
                g.Auto |= 1 << turn;
                g.Do(g.Pick(rng, 0.5), rng);
                break;
            case ForMeFrom: while (g.Now == Phase.Muster && g.Turn == turn) g.Do(g.Pick(rng, 0.5), rng); break;
            case TradeFrom: g.Do(new(Kind.Trade, to), rng); break;
            case AgainFrom: g.Do(new(Kind.Attack, g.From, g.To), rng); break;
            case FightFrom: g.Do(new(Kind.FightOn), rng); break;
            case EndFrom: g.Do(new(Kind.End), rng); break;
            case >= MarchFrom: g.Do(shiftFrom >= 0 ? new(Kind.Shift, shiftFrom, shiftTo, from - MarchFrom) : new(Kind.March, 0, 0, from - MarchFrom), rng); break;
            default: g.Do(new(Kind.Attack, from, to), rng); break;
        }
        Write(board, g);
    }

    public override int ScoreOf(Board board, Player player) => !IsValidBoard(board) ? 0 : board.GetCount(InfoCell(player, 1));

    /// <summary>The game ends on the winner's turn, or is given to whoever's mission is done; a mission can beat more regions.</summary>
    public override GameResult CheckResult(Board board, Player playerToMove = Player.None) =>
        !IsValidBoard(board) || StageOf(board) != Stage.Over ? GameResult.InProgress : ToAct(board).WinFor();

    /// <summary>A mission in words.</summary>
    public static string MissionText(Conquest.Task task, Func<Player, string> name) =>
        task.Target >= 0 ? $"Knock out {name((Player)(task.Target + 1))}"
        : task.Regions > 0 ? $"Hold {task.Regions} regions{(task.Armies > 1 ? $" with at least {task.Armies} armies in each" : "")}"
        : $"Hold {string.Join(task.Third ? ", " : " and ", task.Continents.Select(c => ContinentNames[c]))}{(task.Third ? " and any third continent" : "")}";

    private string Mission(Board board, Func<Player, string> name)
    {
        var g = Read(board);
        return g.TaskOf(g.Turn) is { } task && g.Accomplished(g.Turn) ? $"Mission done: {MissionText(task, name)}. " : "";
    }

    public override string? DescribeResult(Board board, Func<Player, string> name) => !IsValidBoard(board) || StageOf(board) != Stage.Over ? null
        : Mission(board, name) + string.Join(", ", Everyone(board).Select(p => $"{name(p)} {(ScoreOf(board, p) is var n && n == 0 ? "out" : $"{n} regions")}")) + ".";

    // ── The computer ────────────────────────────────────────────────

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        if (Shifting(board)) return Encode(BackFrom, 0);
        var g = Read(board);
        if (g.OneByOne && g.Now == Phase.Muster) return g.Claiming ? Encode(-1, g.Pick(Random, difficulty == Difficulty.Easy ? 7 : 0.5).A) : Encode(ForMeFrom, 0);
        var m = difficulty switch
        {
            Difficulty.Easy => g.Pick(Random, 7),
            Difficulty.Medium => g.Pick(Random, 0.5),
            _ => PlayedOut(g)
        };
        switch (m.Kind)
        {
            case Kind.Trade: return Encode(TradeFrom, 0);
            case Kind.Attack: return Encode(m.A, m.B);
            case Kind.FightOn: return Encode(g.Armies[g.From] > 4 ? FightFrom : AgainFrom, 0);
            case Kind.March: return Encode(MarchFrom + Offered(m.Many), 0);
            case Kind.Shift: return Plan(board, player, [Encode(m.A, m.B), Encode(MarchFrom + m.Many, 0)]);
            case Kind.End: return Encode(EndFrom, 0);
        }
        // The first army by a click; then the rest with the button, or a click at a time when they are to be shared out.
        return m.Many < g.Left || m.Many == 1 ? Plan(board, player, [.. Enumerable.Repeat(Encode(-1, m.A), m.Many)]) : Plan(board, player, [Encode(-1, m.A), Encode(m.Many == 2 ? -1 : RestFrom, m.Many == 2 ? m.A : 0)]);

        // The nearest number that has a button.
        int Offered(int n) => new[] { g.Armies[g.From] - 1, Math.Max(g.LastA, (g.Armies[g.From] - 1) / 2), g.LastA }.MinBy(x => Math.Abs(x - n));
    }

    /// <summary>Hard: plays its best options on for two rounds many times.</summary>
    private Conquest.Move PlayedOut(Conquest now)
    {
        int me = now.Turn;
        var options = now.Likely(Random);
        return options[Lookahead.Best(options.Count, () =>
        {
            var guess = now.Guessed(me, Random);
            int luck = Random.Next();
            return i =>
            {
                var g = guess.Copy();
                var rng = new Random(luck);
                g.Do(options[i], rng);
                for (int k = 0; k < 1500 && g.Now != Phase.Over && !(g.Rounds >= now.Rounds + 2 && g.Turn == me); k++) g.Do(g.Pick(rng, 0.5), rng);
                return g.Standing(me) - Enumerable.Range(0, g.N).Where(q => q != me).Average(g.Standing) * 0.6 - Enumerable.Range(0, g.N).Where(q => q != me).Max(g.Standing) * 0.4;
            };
        }, milliseconds: 500)];
    }

    // ── Words ───────────────────────────────────────────────────────

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        var g = Read(board);
        if (Shifting(board)) return $"From {Names[board.GetCount(ShiftFrom) - 1]} to {Names[board.GetCount(ShiftTo) - 1]}: how many? This ends your turn.";
        return g.Now switch
        {
            Phase.Muster when g.Claiming => "Claim a free region with one army.",
            Phase.Muster when g.OneByOne => $"Place one army on a region of yours. You have {g.Spare[g.Turn]} left.",
            Phase.Muster => $"Place {g.Left} {(g.Left == 1 ? "army" : "armies")} on your regions, a click for each.",
            Phase.Place when g.MustTrade => "You have too many cards: hand in three.",
            Phase.Place => $"Place {g.Left} new {(g.Left == 1 ? "army" : "armies")} on your regions.",
            Phase.Attack => "Attack: click your region, then one next to it. Or make one last march between your own regions, or end your turn.",
            Phase.March => $"{Names[g.To]} is yours! How many march in?",
            _ => null
        };
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom && from < DealFrom + Seeds) return before.Variant == Classic ? "The map laid out" : "The regions shared out";
        var g = Read(before);
        string Fight(int a, int b) => $"{Names[a]} attacks {Names[b]}{(after[b] == mover ? ", and takes it" : "")}";
        return from switch
        {
            -1 => $"An army to {Names[to]}",
            RestFrom => $"{Counted.Of(g.Left, "army", "armies")} to {Names[Math.Max(0, before.GetCount(PlacedCell) - 1)]}",
            ForMeFrom => "Places the armies",
            DefendFrom => (after.GetCount(DefenceCell) >> (int)mover - 1 & 1) == 1 ? "Will defend with one die" : "Will defend with two dice",
            > DiceFrom and <= DiceFrom + 3 => from == DiceFrom + 1 ? "Will throw 1 die" : $"Will throw up to {from - DiceFrom} dice",
            TradeFrom => $"Hands in cards for {SetWorth(g.Sets)} armies",
            AgainFrom or FightFrom => Fight(g.From, g.To),
            EndFrom => "Ends the turn",
            BackFrom => "Thinks again",
            >= MarchFrom => Shifting(before) ? $"{from - MarchFrom} from {Names[before.GetCount(ShiftFrom) - 1]} to {Names[before.GetCount(ShiftTo) - 1]}" : $"{from - MarchFrom} march in",
            _ => before[to] == mover ? $"Thinks of marching to {Names[to]}" : Fight(from, to)
        };
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => Size;
    public override int Rows(int size) => 10;
    public override bool HidesInformation => true;
    public override bool IsPrivate(int cell, PieceType piece) => piece == PieceType.Pawn;
    public override bool IsSecret(int cell) => cell >= Deck && cell <= SeedCell;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("🚩", true);

    public static string CardName(int card) => card >= Wild ? "Flag, stands for any" : $"{CardKinds[KindOf(card)]}, {Names[card]}";

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (piece == PieceType.None) return cell < Regions ? Names[cell] : "";
        if (cell < Regions) return $"{Names[cell]}, {ContinentNames[Continent[cell]]}, {count} {(count == 1 ? "army" : "armies")}{(owner == Player.None ? count == 0 ? ", free to claim" : ", nobody's" : "")}";
        if (cell == WorthCell) return $"The next three cards bring {Counted.Of(count, "army", "armies")}";
        if (cell < 3 * Size) return count > 0 ? $"{(cell < DiceCells + 3 ? "Attacker's" : "Defender's")} die: {count}" : "";
        if (!visible) return "Hidden";
        return (cell % Size) switch { < HandSpots => CardName(count - 1), HandSpots => Counted.Of(count, "card"), HandSpots + 1 => Counted.Of(count, "region"), HandSpots + 2 => Counted.Of(count, "army", "armies"), HandSpots + 4 => count > 0 ? $"Secret mission: {MissionText(Missions[count - 1], p => p == owner ? "yourself, so hold 24 regions" : PlayerWord(p))}" : "", _ => $"{count} new armies a turn" };
    }

    private static string PlayerWord(Player p) => p switch { Player.X => "X", Player.O => "O", _ => $"player {(int)p}" };

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible) =>
        piece == PieceType.None ? ("", "look-off") : !visible ? ("?", LookOf(owner)) : cell >= 4 * Size && cell % Size < HandSpots ? (CardKinds[KindOf(count - 1)][..2], LookOf(owner)) : ($"{count}", LookOf(owner));
}
