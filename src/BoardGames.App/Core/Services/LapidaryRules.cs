using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using static BoardGames.App.Core.Services.GemShop;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Lapidary: collect gems, turn them into jewellery that makes later pieces cheaper, and be first to fifteen
/// points, for 2 to 4, in the manner of Splendor. The game itself is in <see cref="GemShop"/>; this keeps it on the
/// grid and turns clicks into plays.
/// <para>
/// 20×20 grid. Row 0: the patrons (number + 1). Row 1: the supply of each gem, and gold in column 5. Rows 2 to 4:
/// the cards of level 3, 2 and 1 (card + 1), with the pack in column 0. Rows 5 to 8: a row for each player with
/// gems and gold (0 to 5), jewellery by gem (6 to 10), points (11), reserved cards (12 to 14; a pawn was taken
/// unseen, a queen openly) and cards bought (15). Row 9: the gems picked so far this turn. Row 10: the
/// bookkeeping. From row 11: the packs in order (secret).
/// </para>
/// </summary>
public sealed class LapidaryRules(Random random) : TableGame(random)
{
    public LapidaryRules() : this(new Random()) { }

    public const int Size = 20, BankCells = Size, PickedCells = 9 * Size, PackCells = 11 * Size;
    private const int State = 10 * Size, ChosenCell = State, FirstCell = State + 1, LastCell = State + 2, CallingCell = State + 3, SpareCells = State + 5;
    public const int TakeFrom = 10_000, BackFrom = 10_001, BuyFrom = 10_002, ReserveFrom = 10_003, PassFrom = 10_004, SpareFrom = 10_010;
    private static readonly int[] PackStart = [PackCells, PackCells + 40, PackCells + 70];

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] Gems = ["garnet", "jade", "lapis", "pearl", "jet", "gold"];

    public override GameType Type => GameType.Lapidary;
    protected override int GridSize => Size;

    public static int HeldCell(Player p, int gem) => ((int)p + 4) * Size + gem;
    public static int MadeCell(Player p, int gem) => HeldCell(p, 6 + gem);
    public static int PointsCell(Player p) => HeldCell(p, 11);
    public static int ReservedCell(Player p, int k) => HeldCell(p, 12 + k);
    public static int BoughtCell(Player p) => HeldCell(p, 15);
    public static int TableCell(int slot) => (4 - slot / 4) * Size + 1 + slot % 4;
    public static int PackCell(int level) => (4 - level) * Size;

    // ── To and from the grid ────────────────────────────────────────

    public GemShop Read(Board board)
    {
        var all = Everyone(board);
        return new GemShop
        {
            N = all.Count, Turn = (int)ToAct(board) - 1, First = board.GetCount(FirstCell), Last = board.GetCount(LastCell) == 1, AsksWhom = true, Calling = board.GetCount(CallingCell) == 1, Bank = [.. Enumerable.Range(0, 6).Select(g => board.GetCount(BankCells + g))],
            Held = [.. all.Select(p => Enumerable.Range(0, 6).Select(g => board.GetCount(HeldCell(p, g))).ToArray())], Made = [.. all.Select(p => Enumerable.Range(0, Colours).Select(g => board.GetCount(MadeCell(p, g))).ToArray())],
            Points = [.. all.Select(p => board.GetCount(PointsCell(p)))], Bought = [.. all.Select(p => board.GetCount(BoughtCell(p)))],
            Reserved = [.. all.Select(p => Enumerable.Range(0, MostReserved).Where(k => board.GetCount(ReservedCell(p, k)) > 0).Select(k => (board.GetCount(ReservedCell(p, k)) - 1, board.GetPiece(ReservedCell(p, k)) == PieceType.Pawn)).ToList())],
            Table = [.. Enumerable.Range(0, Slots).Select(s => board.GetCount(TableCell(s)) - 1)], Left = [.. Enumerable.Range(0, 3).Select(l => board.GetCount(PackCell(l)))],
            Packs = [.. Enumerable.Range(0, 3).Select(l => Enumerable.Range(0, board.GetCount(PackCell(l))).Select(k => board.GetCount(PackStart[l] + k) - 1).ToArray())],
            Waiting = [.. Enumerable.Range(0, 5).Select(board.GetCount).Where(c => c > 0).Select(c => c - 1)]
        };
    }

    private static void Lay(Board board, int cell, Player owner, int count, PieceType piece)
    {
        board.UndoMove(cell);
        if (count > 0) Set(board, cell, owner, piece, count);
    }

    private void Write(Board board, GemShop s)
    {
        for (int k = 0; k < 5; k++) Lay(board, k, Player.None, k < s.Waiting.Count ? s.Waiting[k] + 1 : 0, PieceType.Queen);
        for (int g = 0; g < 6; g++) Set(board, BankCells + g, Player.None, PieceType.Mark, s.Bank[g]);
        for (int k = 0; k < Slots; k++) Lay(board, TableCell(k), Player.None, s.Table[k] + 1, PieceType.Queen);
        for (int l = 0; l < 3; l++)
        {
            Lay(board, PackCell(l), Player.None, s.Left[l], PieceType.Rook);
            for (int k = 0; k < (l == 0 ? 40 : l == 1 ? 30 : 20); k++) board.SetCount(PackStart[l] + k, k < s.Left[l] ? s.Packs[l][k] + 1 : 0);
        }
        foreach (var p in Everyone(board))
        {
            int i = (int)p - 1;
            for (int g = 0; g < 6; g++) Set(board, HeldCell(p, g), p, PieceType.Mark, s.Held[i][g]);
            for (int g = 0; g < Colours; g++) Set(board, MadeCell(p, g), p, PieceType.Bishop, s.Made[i][g]);
            Set(board, PointsCell(p), p, PieceType.King, s.Points[i]);
            Set(board, BoughtCell(p), p, PieceType.Mark, s.Bought[i]);
            for (int k = 0; k < MostReserved; k++) Lay(board, ReservedCell(p, k), p, k < s.Reserved[i].Count ? s.Reserved[i][k].Card + 1 : 0, k < s.Reserved[i].Count && s.Reserved[i][k].Hidden ? PieceType.Pawn : PieceType.Queen);
        }
        board.SetCount(FirstCell, s.First);
        board.SetCount(LastCell, s.Last ? 1 : 0);
        board.SetCount(CallingCell, s.Calling ? 1 : 0);
        SetTurn(board, (Player)(s.Turn + 1));
        if (s.Over) Finish(board);
    }

    // ── The deal and the moves ──────────────────────────────────────

    protected override void LayOut(Board board)
    {
        foreach (var p in Everyone(board)) Set(board, PointsCell(p), p, PieceType.King, 0);
    }

    protected override void Deal(Board board, Random rng) => Write(board, GemShop.Deal(PlayersIn(board), rng));

    private static int[] PickedGems(Board board) => [.. Enumerable.Range(0, Colours).Select(g => board.GetCount(PickedCells + g))];
    private static int HeldBy(Board board, Player p) => Enumerable.Range(0, 6).Sum(g => board.GetCount(HeldCell(p, g)));

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        if (board.GetCount(CallingCell) == 1)
        {
            var s = Read(board);
            for (int k = 0; k < s.Waiting.Count; k++) if (s.Pleased(s.Turn, s.Waiting[k])) into.Add((-1, k));
            return;
        }
        if (HeldBy(board, player) > MostHeld)
        {
            for (int g = 0; g < 6; g++) if (board.GetCount(HeldCell(player, g)) > 0) into.Add((-1, HeldCell(player, g)));
            return;
        }
        var picked = PickedGems(board);
        int n = picked.Sum();
        // A second of the same gem only as the second pick, and only from a pile that had four.
        for (int g = 0; g < Colours; g++)
            if (board.GetCount(BankCells + g) > 0 && (picked[g] == 0 || n == 1 && board.GetCount(BankCells + g) >= 3)) into.Add((-1, BankCells + g));
        if (n > 0) return;
        for (int k = 0; k < Slots; k++) if (board.GetCount(TableCell(k)) > 0) into.Add((-1, TableCell(k)));
        for (int k = 0; k < MostReserved; k++) if (board.GetCount(ReservedCell(player, k)) > 0) into.Add((-1, ReservedCell(player, k)));
        if (board.GetCount(ReservedCell(player, MostReserved - 1)) == 0) for (int l = 0; l < 3; l++) if (board.GetCount(PackCell(l)) > 0) into.Add((-1, PackCell(l)));
    }

    /// <summary>What a cell means to a buyer or reserver: a place on the table, a reserved card (12 and up) or a pack (100 and up).</summary>
    private static int WhatIs(int cell, Player p) => cell % Size == 0 && cell / Size <= 4 ? 100 + 4 - cell / Size : cell / Size <= 4 ? (4 - cell / Size) * 4 + cell % Size - 1 : Slots + cell - ReservedCell(p, 0);

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        if (HeldBy(board, player) > MostHeld || board.GetCount(CallingCell) == 1) yield break;
        if (PickedGems(board).Sum() is var n and > 0)
        {
            yield return new GameAction(n == 1 ? "Take only this one" : "Take only these", TakeFrom, 0);
            yield return new GameAction("Put back", BackFrom, 0);
            yield break;
        }
        var s = Read(board);
        if (board.GetCount(ChosenCell) is var chosen and > 0)
        {
            int what = WhatIs(chosen, player);
            if (what < 100 && s.GoldFor(s.Turn, s.CardAt(s.Turn, what)) is var gold and >= 0)
            {
                int[] spare = Spare(board);
                gold += spare.Sum();
                yield return new GameAction(gold > 0 ? $"Buy it, with {gold} gold" : "Buy it", BuyFrom, 0, Primary: true);
                if (s.Held[s.Turn][Gold] > gold)
                    for (int g = 0; g < Colours; g++)
                        if (Math.Min(s.Held[s.Turn][g], GemShop.Cards[s.CardAt(s.Turn, what)].Cost[g] - s.Made[s.Turn][g]) > spare[g]) yield return new GameAction($"Keep a {Gems[g]}, pay gold", SpareFrom + g, 0);
            }
            if ((what < Slots || what >= 100) && s.Reserved[s.Turn].Count < MostReserved) yield return new GameAction(what >= 100 ? "Reserve the top card unseen" : "Reserve it", ReserveFrom, 0);
            yield return new GameAction("Never mind", BackFrom, 0);
        }
        else if (s.Options()[0].Kind == Kind.Pass) yield return new GameAction("Nothing to do: put back one of each gem", PassFrom, 0);
    }

    protected override void Play(Board board, int from, int to, Player player)
    {
        if (from >= SpareFrom && from < SpareFrom + Colours)
        {
            int cell = SpareCells + from - SpareFrom;
            board.SetCount(cell, board.GetCount(cell) + 1);
            return;
        }
        int chosen = board.GetCount(ChosenCell);
        int[] spare = Spare(board);
        board.SetCount(ChosenCell, 0);
        for (int g = 0; g < Colours; g++) board.SetCount(SpareCells + g, 0);
        switch (from)
        {
            case TakeFrom: TakePicked(board); return;
            case BackFrom:
                for (int g = 0; g < Colours; g++)
                {
                    board.SetCount(BankCells + g, board.GetCount(BankCells + g) + board.GetCount(PickedCells + g));
                    board.UndoMove(PickedCells + g);
                }
                return;
            case BuyFrom: Done(board, new(Kind.Buy, WhatIs(chosen, player)), spare); return;
            case ReserveFrom: Done(board, new(Kind.Reserve, WhatIs(chosen, player) is var w and >= 100 ? Slots + w - 100 : WhatIs(chosen, player))); return;
            case PassFrom: Done(board, new(Kind.Pass)); return;
        }
        if (board.GetCount(CallingCell) == 1)
        {
            var s = Read(board);
            s.Welcome(to);
            EndTurn(board, s);
        }
        else if (HeldBy(board, player) > MostHeld)
        {
            var s = Read(board);
            s.GiveBack(to % Size);
            if (!s.TooMany(s.Turn)) s.EndTurn();
            Write(board, s);
        }
        else if (to is >= BankCells and < BankCells + Colours)
        {
            int cell = PickedCells + to - BankCells;
            board.SetCount(to, board.GetCount(to) - 1);
            Set(board, cell, player, PieceType.Mark, board.GetCount(cell) + 1);
            var picked = PickedGems(board);
            // The third gem, a second alike, or the last there is ends the picking.
            var more = new List<(int From, int To)>();
            AddMoves(board, player, more);
            if (picked.Sum() == 3 || picked.Max() == 2 || more.Count == 0) TakePicked(board);
        }
        else if (chosen != to) board.SetCount(ChosenCell, to);
    }

    private void TakePicked(Board board)
    {
        var s = Read(board);
        for (int g = 0; g < Colours; g++)
        {
            s.Held[s.Turn][g] += board.GetCount(PickedCells + g);
            board.UndoMove(PickedCells + g);
        }
        EndTurn(board, s);
    }

    /// <summary>The gems the buyer has said they'd rather keep.</summary>
    private static int[] Spare(Board board) => [.. Enumerable.Range(0, Colours).Select(g => board.GetCount(SpareCells + g))];

    private void Done(Board board, Act act, int[]? spare = null)
    {
        var s = Read(board);
        s.Do(act, spare);
        EndTurn(board, s);
    }

    /// <summary>Ends the turn, unless there are gems to give back or a patron to choose first.</summary>
    private void EndTurn(Board board, GemShop s)
    {
        if (!s.TooMany(s.Turn) && !s.Calling) s.EndTurn();
        Write(board, s);
    }

    public override int ScoreOf(Board board, Player player) => IsValidBoard(board) ? board.GetCount(PointsCell(player)) : 0;
    protected override int TieBreak(Board board, Player player) => -board.GetCount(BoughtCell(player));

    // ── The computer ────────────────────────────────────────────────

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        var s = Read(board);
        if (PickedGems(board).Sum() > 0) return Encode(BackFrom, 0);
        // Of several patrons, the one somebody else is nearest to.
        if (s.Calling)
            return Encode(-1, Enumerable.Range(0, s.Waiting.Count).Where(k => s.Pleased(s.Turn, s.Waiting[k]))
                .MinBy(k => Enumerable.Range(0, s.N).Where(q => q != s.Turn).Min(q => Enumerable.Range(0, Colours).Sum(g => Math.Max(0, Patrons[s.Waiting[k]][g] - s.Made[q][g])))));
        s.AsksWhom = false; // from here on it only looks ahead
        if (s.TooMany(s.Turn)) return Encode(-1, HeldCell(player, s.Trim()[0]));
        var act = difficulty switch
        {
            Difficulty.Easy => s.Ranked(Random, 5)[0].Act,
            Difficulty.Medium => s.Ranked(Random, 0.6)[0].Act,
            _ => PlayedOut(s)
        };
        var clicks = act.Kind switch
        {
            Kind.Take when act.What >= 100 => [Encode(-1, BankCells + act.What - 100), Encode(-1, BankCells + act.What - 100)],
            Kind.Take => Enumerable.Range(0, Colours).Where(g => (act.What >> g & 1) == 1).Select(g => Encode(-1, BankCells + g)).ToList(),
            Kind.Buy => [Encode(-1, act.What < Slots ? TableCell(act.What) : ReservedCell(player, act.What - Slots)), Encode(BuyFrom, 0)],
            Kind.Reserve => [Encode(-1, act.What < Slots ? TableCell(act.What) : PackCell(act.What - Slots)), Encode(ReserveFrom, 0)],
            _ => new List<int> { Encode(PassFrom, 0) }
        };
        // Only one kind left, with four or more of it: a second could be picked, so say that one is all.
        if (act.Kind == Kind.Take && act.What < 100 && clicks.Count == 1 && s.Bank[System.Numerics.BitOperations.TrailingZeroCount(act.What)] >= 4) clicks.Add(Encode(TakeFrom, 0));
        // A card that is already chosen would be let go by a second click.
        if (board.GetCount(ChosenCell) > 0 && clicks.Count > 1 && clicks[0] == Encode(-1, board.GetCount(ChosenCell))) clicks.RemoveAt(0);
        s.Do(act);
        if (s.TooMany(s.Turn)) clicks.AddRange(s.Trim().Select(g => Encode(-1, HeldCell(player, g))));
        return Plan(board, player, clicks);
    }

    /// <summary>Hard: plays the likeliest options on for some rounds many times, with the packs shuffled anew each time, and sees who stands better.</summary>
    private Act PlayedOut(GemShop now)
    {
        int me = now.Turn;
        var ranked = now.Ranked(Random, 0);
        if (ranked[0].Value >= 40) return ranked[0].Act;
        ranked = [.. ranked.Take(7)];
        if (ranked.Count == 1) return ranked[0].Act;
        var total = new double[ranked.Count];
        int rounds = 0;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (; rounds < 120 && (rounds < 4 || clock.ElapsedMilliseconds < 700); rounds++)
        {
            var guess = now.Guessed(me, Random);
            for (int i = 0; i < ranked.Count; i++)
            {
                var s = guess.Copy();
                Step(s, ranked[i].Act);
                for (int k = 0; k < now.N * 7 && !s.Over; k++) Step(s, s.Ranked(Random, 0.6)[0].Act);
                if (s.Over) { var won = s.Winners(); total[i] += won.Contains(me) ? 12.0 / won.Count : -12; }
                else
                {
                    double best = Enumerable.Range(0, s.N).Where(q => q != me).Max(s.Standing);
                    total[i] += 10 * Math.Tanh((s.Standing(me) - best) / 7);
                }
            }
        }
        return ranked[Enumerable.Range(0, ranked.Count).MaxBy(i => total[i] / rounds + ranked[i].Value * 0.35)].Act;
    }

    private static void Step(GemShop s, Act act)
    {
        s.Do(act);
        s.Trim();
        s.EndTurn();
    }

    // ── Words ───────────────────────────────────────────────────────

    private static string Price(GemShop.Card c) => string.Join(", ", Enumerable.Range(0, Colours).Where(g => c.Cost[g] > 0).Select(g => $"{c.Cost[g]} {Gems[g]}"));
    private static string Named(int id) => GemShop.Cards[id] is var c && c.Points > 0 ? $"a {Gems[c.Gem]} piece worth {c.Points}" : $"a {Gems[c.Gem]} piece";

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        string last = board.GetCount(LastCell) == 1 ? "Last round! " : "";
        if (board.GetCount(CallingCell) == 1) return "More than one patron would come. Click the one you want: only one comes each turn.";
        if (HeldBy(board, player) is var held && held > MostHeld) return $"You can keep ten. Click {(held == MostHeld + 1 ? "a gem" : $"{held - MostHeld} gems")} of yours to give back.";
        if (PickedGems(board).Sum() is var n and > 0) return n == 1 ? "Pick two more, each different, or another of the same if there were four." : "Pick one more, different again.";
        if (board.GetCount(ChosenCell) is var chosen and > 0)
        {
            var s = Read(board);
            int what = WhatIs(chosen, player);
            if (what >= 100) return "The top card of this pack, taken unseen. You get a gold with it if there is one.";
            int id = s.CardAt(s.Turn, what);
            string about = $"{char.ToUpperInvariant(Named(id)[0])}{Named(id)[1..]}, for {Price(GemShop.Cards[id])}.";
            int[] spare = Spare(board);
            if (spare.Sum() > 0) about += $" You keep {string.Join(", ", Enumerable.Range(0, Colours).Where(g => spare[g] > 0).Select(g => $"{spare[g]} {Gems[g]}"))} and pay gold instead.";
            return s.GoldFor(s.Turn, id) >= 0 ? about : $"{about} You're short of {string.Join(", ", Enumerable.Range(0, Colours).Where(g => GemShop.Cards[id].Cost[g] > s.Made[s.Turn][g] + s.Held[s.Turn][g]).Select(g => $"{GemShop.Cards[id].Cost[g] - s.Made[s.Turn][g] - s.Held[s.Turn][g]} {Gems[g]}"))}.";
        }
        return $"{last}Take gems by clicking them, or click a card to buy or reserve it. First to {Goal}.";
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom && from < DealFrom + Seeds) return "Lays out the shop";
        if (from == PassFrom) return "Can do nothing: puts back one of each gem";
        if (from == BackFrom) return "Thinks again";
        if (from >= SpareFrom && from < SpareFrom + Colours) return $"Keeps a {Gems[from - SpareFrom]}, for gold";
        if (from == -1 && to < Size) return "Chooses which patron comes";
        var s = Read(before);
        int me = (int)mover - 1, chosen = before.GetCount(ChosenCell);
        if (from == BuyFrom)
        {
            bool guest = Enumerable.Range(0, 5).Count(k => after.GetCount(k) > 0) < Enumerable.Range(0, 5).Count(k => before.GetCount(k) > 0);
            return $"Buys {Named(s.CardAt(me, WhatIs(chosen, mover)))}{(guest ? ", and a patron calls" : "")}";
        }
        if (from == ReserveFrom) return WhatIs(chosen, mover) >= 100 ? "Reserves a card unseen" : $"Reserves {Named(s.CardAt(me, WhatIs(chosen, mover)))}";
        if (from == -1 && to / Size >= 5 && to % Size < 6) return $"Gives back {Gems[to % Size]}";
        if (from == TakeFrom || from == -1 && to / Size == 1)
        {
            var took = PickedGems(before);
            if (from == -1) took[to - BankCells]++;
            return "Takes " + string.Join(", ", Enumerable.Range(0, Colours).Where(g => took[g] > 0).Select(g => took[g] == 2 ? $"two {Gems[g]}" : Gems[g]));
        }
        return "Looks at a card";
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => Size;
    public override int Rows(int size) => 10;
    public override bool HidesInformation => true;
    public override bool IsPrivate(int cell, PieceType piece) => piece == PieceType.Pawn;
    public override bool IsSecret(int cell) => cell >= PackCells && cell < PackCells + 90;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("💎", false);

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        int row = cell / Size, col = cell % Size;
        if (piece == PieceType.None) return "";
        if (row == 0) return count > 0 ? $"Patron, 3 points: wants {string.Join(", ", Enumerable.Range(0, Colours).Where(g => Patrons[count - 1][g] > 0).Select(g => $"{Patrons[count - 1][g]} {Gems[g]}"))}" : "";
        if (row == 1) return $"{Gems[col]}: {count} left";
        if (row <= 4) return col == 0 ? $"Pack of level {5 - row}, {Counted.Of(count, "card")}" : count > 0 ? $"{Named(count - 1)}, for {Price(GemShop.Cards[count - 1])}" : "";
        if (row == 9) return $"{count} {Gems[col]} picked";
        return col switch
        {
            < 6 => $"{count} {Gems[col]}",
            < 11 => $"{count} {Gems[col - 6]} jewellery",
            11 => Counted.Of(count, "point"),
            < 15 => !visible ? "A reserved card, unseen" : count > 0 ? $"Reserved: {Named(count - 1)}, for {Price(GemShop.Cards[count - 1])}" : "",
            _ => $"{Counted.Of(count, "card")} bought"
        };
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        int row = cell / Size, col = cell % Size;
        if (piece == PieceType.None) return ("", "look-off");
        if (!visible) return ("?", LookOf(owner));
        bool card = row is >= 2 and <= 4 && col > 0 || row >= 5 && col is >= 12 and < 15;
        return (row == 0 ? "👑" : card && count > 0 ? $"{GemShop.Cards[count - 1].Points}" : $"{count}", LookOf(owner));
    }
}
