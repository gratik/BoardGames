using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using static BoardGames.App.Core.Services.Railway;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Branch Lines: collect cards, build railways across Great Britain and join the towns on your tickets, for 2 to 5,
/// in the manner of Ticket to Ride. The game itself is in <see cref="Railway"/>; this keeps it on the grid and turns
/// clicks into plays.
/// <para>
/// 30×30 grid. Rows 0 to 2: the lines, owned or not. Row 3: the five open cards (colour + 1), the pack (5) and the tickets left (6).
/// Rows 4 to 8, a player each: cards by colour (0 to 8), how many cards (9), carriages left (10), points for lines
/// (11), how many tickets (12) and the tickets themselves (from 13, ticket + 1). Row 8 (with five players, row 3 from 10): the new tickets
/// to choose from, + 100 when picked. Row 9: the bookkeeping. Row 10: the used cards by colour. From row 11: the pack, and
/// from row 16 the pack of tickets (both secret).
/// </para>
/// <para>
/// The fuller game has ferries, tunnels and stations. The cards turned up for a tunnel lie in row 3 from 7, how many
/// stations each has left at 26 of their row, and the stations themselves in cells nothing else uses (<see cref="TownCell"/>).
/// </para>
/// </summary>
public sealed class BranchLinesRules(Random random) : TableGame(random)
{
    public BranchLinesRules() : this(new Random()) { }

    public const int Size = 30, OpenCells = 3 * Size, PackCell = OpenCells + 5, TicketCell = OpenCells + 6, OfferCells = 8 * Size, OfferCellsOfFive = 3 * Size + 10, State = 9 * Size, UsedCells = 10 * Size, Deck = 11 * Size, TicketDeck = 16 * Size, Picked = 100;
    private const int PhaseCell = State, LeftCell = State + 1, StartedCell = State + 2, PassesCell = State + 3, SeedCell = State + 4;
    /// <summary>The line clicked and waiting to be paid for, + 1.</summary>
    public const int ChosenCell = State + 5;
    /// <summary>How many engines more than needed go into the payment.</summary>
    private const int ExtraCell = State + 6;
    private const int TunnelCell = State + 7, TunnelColour = State + 8, TunnelExtra = State + 9, MoreCell = State + 10;
    /// <summary>In <see cref="ChosenCell"/>: about to choose a town for a station, and the town chosen (+ 1).</summary>
    private const int Siting = 900, SitedAt = 1000;
    public const int TurnedCells = OpenCells + 7;
    public const int StationFrom = 10_004, StopFrom = 10_005, DigFrom = 10_030;
    public const int KeepFrom = 10_000, BackFrom = 10_001, PassFrom = 10_002, MoreFrom = 10_003, PayFrom = 10_010;

    public static readonly int[] PlayerCounts = [2, 3, 4, 5];
    public static readonly string[] Variants = ["Lines and tickets", "With ferries, tunnels and stations"];
    public static readonly string[] ColourNames = ["engine", "red", "orange", "yellow", "green", "blue", "purple", "black", "white"];

    public override GameType Type => GameType.BranchLines;
    protected override int GridSize => Size;
    protected override int MostPlayers => 5;

    /// <summary>Where the new tickets lie: a fifth player needs the row they are in otherwise.</summary>
    public static int Offered(Board board) => board.Players > 4 ? OfferCellsOfFive : OfferCells;

    /// <summary>Where a town's station lies: the eight cells after the lines, then row 3 from 13, then the last three of the first players' rows.</summary>
    public static int TownCell(int town) => town < 8 ? 3 * Size - 8 + town : town < 25 ? 3 * Size + 5 + town : (4 + (town - 25) / 3) * Size + 27 + (town - 25) % 3;
    private static readonly Dictionary<int, int> TownAt = Enumerable.Range(0, Cities.Length).ToDictionary(TownCell);
    public static int StationsCell(Player p) => CardCell(p, 26);

    public static int CardCell(Player p, int colour) => ((int)p + 3) * Size + colour;
    public static int InfoCell(Player p, int k) => CardCell(p, 9 + k);
    public static int HeldCell(Player p, int k) => CardCell(p, 13 + k);

    // ── To and from the grid ────────────────────────────────────────

    public Railway Read(Board board)
    {
        var all = Everyone(board);
        return new Railway
        {
            Fuller = board.Variant == 1, Station = board.Variant == 1 ? [.. Enumerable.Range(0, Cities.Length).Select(c => (int)board[TownCell(c)])] : new int[Cities.Length], Turned = [.. Row(board, TurnedCells, 3).Where(c => c > 0).Select(c => c - 1)],
            Tunnelling = new(Kind.Build, board.GetCount(TunnelCell) - 1, board.GetCount(TunnelColour), board.GetCount(TunnelExtra)), More = board.GetCount(MoreCell),
            N = all.Count, Turn = (int)ToAct(board) - 1, Left = board.GetCount(LeftCell) - 1, Now = (Phase)board.GetCount(PhaseCell), Started = board.GetCount(StartedCell), Passes = board.GetCount(PassesCell),
            Hand = [.. all.Select(p => Row(board, CardCell(p, 0), Colours + 1))], Trains = [.. all.Select(p => board.GetCount(InfoCell(p, 1)))], Points = [.. all.Select(p => board.GetCount(InfoCell(p, 2)))],
            Held = [.. all.Select(p => Row(board, HeldCell(p, 0), board.GetCount(InfoCell(p, 3))).Select(t => t - 1).ToList())], Offer = [.. Row(board, Offered(board), 3).Where(c => c > 0).Select(c => c % Picked - 1)],
            Owner = [.. Enumerable.Range(0, Lines.Length).Select(l => (int)board[l])], Open = Row(board, OpenCells, OpenCards), Pack = [.. Row(board, Deck, board.GetCount(PackCell)).Select(c => c - 1)],
            TicketPack = [.. Row(board, TicketDeck, board.GetCount(TicketCell)).Select(c => c - 1)], Used = Row(board, UsedCells, Colours + 1)
        };
    }

    private static int[] Row(Board board, int first, int n) => [.. Enumerable.Range(first, n).Select(board.GetCount)];

    private static void Lay(Board board, int cell, Player owner, int count, PieceType piece)
    {
        board.UndoMove(cell);
        if (count > 0) Set(board, cell, owner, piece, count);
    }

    private void Write(Board board, Railway r)
    {
        for (int l = 0; l < Lines.Length; l++) if (r.Owner[l] > 0 && board[l] == Player.None) Set(board, l, (Player)r.Owner[l], PieceType.Rook, 1);
        for (int k = 0; k < OpenCards; k++) Lay(board, OpenCells + k, Player.None, r.Open[k], PieceType.Queen);
        Set(board, PackCell, Player.None, PieceType.Mark, r.Pack.Count);
        Set(board, TicketCell, Player.None, PieceType.Mark, r.TicketPack.Count);
        for (int k = 0; k < 110; k++) board.SetCount(Deck + k, k < r.Pack.Count ? r.Pack[k] + 1 : 0);
        for (int k = 0; k < Tickets.Length; k++) board.SetCount(TicketDeck + k, k < r.TicketPack.Count ? r.TicketPack[k] + 1 : 0);
        for (int c = 0; c <= Colours; c++) board.SetCount(UsedCells + c, r.Used[c]);
        foreach (var p in Everyone(board))
        {
            int i = (int)p - 1;
            for (int c = 0; c <= Colours; c++) Set(board, CardCell(p, c), p, PieceType.Pawn, r.Hand[i][c]);
            int[] info = [r.Hand[i].Sum(), r.Trains[i], r.Points[i], r.Held[i].Count];
            for (int k = 0; k < info.Length; k++) Set(board, InfoCell(p, k), p, k == 2 ? PieceType.King : PieceType.Mark, info[k]);
            if (r.Fuller) Set(board, StationsCell(p), p, PieceType.Mark, r.StationsLeft(i));
            // At the end everybody's tickets are laid open.
            for (int k = 0; k < (r.Fuller ? 13 : Size - 13); k++) Lay(board, HeldCell(p, k), p, k < r.Held[i].Count ? r.Held[i][k] + 1 : 0, r.Now == Phase.Over ? PieceType.Queen : PieceType.Pawn);
        }
        if (r.Fuller)
        {
            for (int c = 0; c < Cities.Length; c++) if (r.Station[c] > 0 && board[TownCell(c)] == Player.None) Set(board, TownCell(c), (Player)r.Station[c], PieceType.Bishop, 1);
            for (int k = 0; k < 3; k++) Lay(board, TurnedCells + k, Player.None, k < r.Turned.Length ? r.Turned[k] + 1 : 0, PieceType.Queen);
            bool digging = r.Now == Phase.Digging;
            foreach (var (cell, value) in new[] { (TunnelCell, digging ? r.Tunnelling.What + 1 : 0), (TunnelColour, digging ? r.Tunnelling.Colour : 0), (TunnelExtra, digging ? r.Tunnelling.Extra : 0), (MoreCell, digging ? r.More : 0) }) board.SetCount(cell, value);
        }
        var turn = (Player)(r.Turn + 1);
        for (int k = 0; k < 3; k++) Lay(board, Offered(board) + k, turn, k < r.Offer.Length ? r.Offer[k] + 1 : 0, PieceType.Pawn);
        foreach (var (cell, value) in new[] { (PhaseCell, (int)r.Now), (LeftCell, r.Left + 1), (StartedCell, r.Started), (PassesCell, r.Passes), (ChosenCell, 0), (ExtraCell, 0) }) board.SetCount(cell, value);
        SetTurn(board, turn);
        if (r.Now == Phase.Over) Finish(board);
    }

    // ── The deal and the moves ──────────────────────────────────────

    protected override void LayOut(Board board)
    {
        foreach (var p in Everyone(board))
        {
            Set(board, InfoCell(p, 1), p, PieceType.Mark, TrainsEach);
            Set(board, InfoCell(p, 2), p, PieceType.King, 0);
            if (board.Variant == 1) Set(board, StationsCell(p), p, PieceType.Mark, StationsEach);
        }
    }

    protected override void Deal(Board board, Random rng)
    {
        board.SetCount(SeedCell, 1 + rng.Next(1_000_000_000));
        Write(board, Railway.Deal(PlayersIn(board), rng, board.Variant == 1));
    }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        var r = Read(board);
        if (r.Now == Phase.Choosing) { for (int k = 0; k < r.Offer.Length; k++) into.Add((-1, Offered(board) + k)); return; }
        if (board.GetCount(ChosenCell) is var sited && (sited == Siting || sited >= SitedAt))
        {
            for (int c = 0; c < Cities.Length; c++) if (r.Station[c] == 0) into.Add((-1, TownCell(c)));
            return;
        }
        foreach (int cell in r.Options().Select(m => m.Kind switch { Kind.Open => OpenCells + m.What, Kind.Blind => PackCell, Kind.Ask => TicketCell, Kind.Build => m.What, _ => -1 }).Where(c => c >= 0).Distinct()) into.Add((-1, cell));
    }

    private static int PickedBits(Board board) => Enumerable.Range(0, 3).Where(k => board.GetCount(Offered(board) + k) > Picked).Sum(k => 1 << k);

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        var r = Read(board);
        if (r.Now == Phase.Choosing)
        {
            int n = System.Numerics.BitOperations.PopCount((uint)PickedBits(board));
            if (n >= Math.Min(r.LeastToKeep, r.Offer.Length)) yield return new GameAction(n == 1 ? "Keep this ticket" : $"Keep these {n} tickets", KeepFrom, 0, Primary: true);
        }
        else if (r.Now == Phase.Digging)
        {
            bool main = true;
            for (int e = 0; e <= r.More; e++)
            {
                if (!r.CanDig(e)) continue;
                int own = r.More - e;
                yield return new GameAction($"Pay {(own > 0 ? Some(own, r.Tunnelling.Colour) : "")}{(own > 0 && e > 0 ? " and " : "")}{(e > 0 ? Some(e, 0) : "")} more", DigFrom + e, 0, Primary: main);
                main = false;
            }
            yield return new GameAction("Leave the tunnel", StopFrom, 0, Primary: main);
        }
        else if (board.GetCount(ChosenCell) is var sited && (sited == Siting || sited >= SitedAt))
        {
            int cost = r.StationCost(r.Turn);
            for (int c = 1; c <= Colours + 1 && sited > SitedAt; c++)
            {
                int colour = c % (Colours + 1);
                if (!r.CanPayStation(r.Turn, colour)) continue;
                int own = Math.Min(cost, r.Hand[r.Turn][colour]);
                yield return new GameAction($"Pay {Some(own, colour)}{(cost > own ? $" and {Some(cost - own, 0)}" : "")}", PayFrom + colour, 0);
            }
            yield return new GameAction("Never mind", BackFrom, 0);
        }
        else if (board.GetCount(ChosenCell) is var chosen and > 0)
        {
            int length = Lines[chosen - 1].Length, extra = board.GetCount(ExtraCell);
            for (int c = 1; c <= Colours + 1; c++)
            {
                int colour = c % (Colours + 1);
                if (!r.CanPay(r.Turn, chosen - 1, colour, extra)) continue;
                int own = r.Own(r.Turn, chosen - 1, colour, extra), engines = length - own;
                yield return new GameAction($"Pay {Some(own, colour)}{(engines > 0 ? $" and {Some(engines, 0)}" : "")}", PayFrom + colour, 0, Primary: Lines[chosen - 1].Colour == colour);
            }
            if (Enumerable.Range(1, Colours).Any(c => r.CanPay(r.Turn, chosen - 1, c, extra + 1))) yield return new GameAction("Use one more engine", MoreFrom, 0);
            yield return new GameAction("Never mind", BackFrom, 0);
        }
        else if (r.Now == Phase.Turn && Enumerable.Range(0, Colours + 1).Any(c => r.CanPayStation(r.Turn, c)))
            yield return new GameAction($"Build a station ({(r.StationCost(r.Turn) is var n && n == 1 ? "1 card" : $"{n} cards")})", StationFrom, 0);
        else if (r.Options()[0].Kind == Kind.Pass) yield return new GameAction("Nothing to do: pass", PassFrom, 0);
    }

    private static string Some(int n, int colour) => colour == Engine ? n == 1 ? "1 engine" : $"{n} engines" : $"{n} {ColourNames[colour]}";

    protected override void Play(Board board, int from, int to, Player player)
    {
        int chosen = board.GetCount(ChosenCell), extra = board.GetCount(ExtraCell);
        if (from == MoreFrom) { board.SetCount(ExtraCell, extra + 1); return; }
        if (from == StationFrom) { board.SetCount(ChosenCell, Siting); return; }
        if (from == -1 && chosen >= Siting) { board.SetCount(ChosenCell, SitedAt + 1 + TownAt[to]); return; }
        board.SetCount(ChosenCell, 0);
        board.SetCount(ExtraCell, 0);
        if (from == BackFrom) return;
        if (from == -1 && to < Lines.Length) { board.SetCount(ChosenCell, chosen == to + 1 ? 0 : to + 1); return; }
        if (from == -1 && to >= Offered(board)) { board.SetCount(to, (board.GetCount(to) + Picked) % (2 * Picked)); return; }

        // The packs are shuffled by a hidden number that moves on with every play, so that a game replays the same way.
        int seed = board.GetCount(SeedCell);
        board.SetCount(SeedCell, (int)(seed * 48271L % 2147483647));
        var r = Read(board);
        r.Do(from switch
        {
            KeepFrom => new(Kind.Keep, PickedBits(board)),
            PassFrom => new(Kind.Pass),
            StopFrom => new(Kind.Stop),
            >= DigFrom => new(Kind.Dig, from - DigFrom),
            >= PayFrom when chosen > SitedAt => new(Kind.Station, chosen - SitedAt - 1, from - PayFrom),
            >= PayFrom => new(Kind.Build, chosen - 1, from - PayFrom, extra),
            _ => to == PackCell ? new(Kind.Blind) : to == TicketCell ? new(Kind.Ask) : new Railway.Move(Kind.Open, to - OpenCells)
        }, new Random(seed));
        Write(board, r);
    }

    /// <summary>Points for lines while the game goes on; tickets and the longest railway are counted at the end.</summary>
    public override int ScoreOf(Board board, Player player) => !IsValidBoard(board) ? 0 : StageOf(board) == Stage.Over ? Read(board).Totals()[(int)player - 1] : board.GetCount(InfoCell(player, 2));

    /// <summary>With equal points: more tickets done, then (in the fuller game) fewer stations built, then the longer railway.</summary>
    protected override int TieBreak(Board board, Player player)
    {
        var r = Read(board);
        int p = (int)player - 1;
        return r.TicketsDone(p) * 1000 + r.StationsLeft(p) * 100 + r.Longest(p);
    }

    public override string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (!IsValidBoard(board) || StageOf(board) != Stage.Over) return null;
        var r = Read(board);
        var total = r.Totals();
        return string.Join(" ", Everyone(board).Select(p => (int)p - 1).Select(p => $"{name((Player)(p + 1))} {total[p]}: lines {r.Points[p]}, tickets {r.TicketScore(p)}{(r.Fuller ? $", unused stations {r.StationsLeft(p) * StationWorth}" : "")}{(total[p] > r.Points[p] + r.TicketScore(p) + r.StationsLeft(p) * StationWorth ? $", longest railway {LongestBonus}" : "")}."));
    }

    // ── The computer ────────────────────────────────────────────────

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        if (board.GetCount(ChosenCell) > 0) return Encode(BackFrom, 0);
        var r = Read(board);
        var m = difficulty switch
        {
            Difficulty.Easy => r.Likely(Random, 9)[0],
            Difficulty.Medium => r.Likely(Random, 0.8)[0],
            _ => PlayedOut(r)
        };
        switch (m.Kind)
        {
            case Kind.Open: return Encode(-1, OpenCells + m.What);
            case Kind.Blind: return Encode(-1, PackCell);
            case Kind.Ask: return Encode(-1, TicketCell);
            case Kind.Pass: return Encode(PassFrom, 0);
            case Kind.Stop: return Encode(StopFrom, 0);
            case Kind.Dig: return Encode(DigFrom + m.What, 0);
            case Kind.Station: return Plan(board, player, [Encode(StationFrom, 0), Encode(-1, TownCell(m.What)), Encode(PayFrom + m.Colour, 0)]);
            case Kind.Build: return Plan(board, player, [Encode(-1, m.What), Encode(PayFrom + m.Colour, 0)]);
        }
        var clicks = Enumerable.Range(0, r.Offer.Length).Where(k => (m.What >> k & 1) == 1 != board.GetCount(Offered(board) + k) > Picked).Select(k => Encode(-1, Offered(board) + k)).ToList();
        clicks.Add(Encode(KeepFrom, 0));
        return Plan(board, player, clicks);
    }

    /// <summary>Hard: plays its best options on to the end many times, the unseen cards and tickets dealt anew each time.</summary>
    private Railway.Move PlayedOut(Railway now)
    {
        int me = now.Turn;
        var options = now.Likely(Random, 0).Take(6).ToList();
        if (options.Count == 1) return options[0];
        var total = new double[options.Count];
        int rounds = 0;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (; rounds < 150 && (rounds < 5 || clock.ElapsedMilliseconds < 700); rounds++)
        {
            var guess = now.Guessed(me, Random);
            int luck = Random.Next();
            for (int i = 0; i < options.Count; i++)
            {
                var r = guess.Copy();
                var rng = new Random(luck);
                r.Do(options[i], rng);
                for (int k = 0; k < 600 && r.Now != Phase.Over; k++) r.Do(r.Likely(rng, 0.8)[0], rng);
                var points = r.Totals();
                int best = Enumerable.Range(0, r.N).Where(q => q != me).Max(q => points[q]);
                total[i] += Math.Clamp(points[me] - best, -60, 60) + (points[me] > best ? 25 : 0);
            }
        }
        // A little weight for its first judgement, which the order gives.
        return options[Enumerable.Range(0, options.Count).MaxBy(i => total[i] / rounds - i * 0.6)];
    }

    // ── Words ───────────────────────────────────────────────────────

    public static string LineName(int l) => $"{Cities[Lines[l].A]} to {Cities[Lines[l].B]}";
    public static string TicketName(int t) => $"{Cities[Tickets[t].A]} to {Cities[Tickets[t].B]}, {Counted.Of(Tickets[t].Points, "point")}";

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        var r = Read(board);
        if (r.Now == Phase.Choosing) return $"Click the tickets you want to keep, at least {(r.LeastToKeep == 2 ? "two" : "one")}. A ticket you don't finish costs its points.";
        if (r.Now == Phase.Digging) return $"{LineName(r.Tunnelling.What)} is a tunnel, and {(r.More == 1 ? "one card turned up matches" : $"{r.More} cards turned up match")}. {(r.CanDig(0) || Enumerable.Range(0, 4).Any(r.CanDig) ? $"Pay {r.More} more, or take your cards back and end your turn." : "You can't pay for that, so you take your cards back.")}";
        if (board.GetCount(ChosenCell) == Siting) return "Click the town for your station. At the end it lets you use one line of another player's into that town, for your tickets.";
        if (board.GetCount(ChosenCell) is var at and > SitedAt) return $"A station in {Cities[at - SitedAt - 1]}. How do you pay?";
        if (r.Now == Phase.Second) return "One more card. An open engine can't be taken now.";
        if (board.GetCount(ChosenCell) is var chosen and > 0) return $"{LineName(chosen - 1)}: {Counted.Of(Lines[chosen - 1].Length, "carriage")}, {Counted.Of(PointsFor[Lines[chosen - 1].Length], "point")}{(!r.Fuller ? "" : Tunnel[chosen - 1] ? ", through a tunnel: it may cost up to three cards more" : Ferry[chosen - 1] is var f and > 0 ? $", a ferry: {Some(f, 0)} must be among the cards" : "")}. How do you pay?";
        return $"{(r.Left >= 0 ? "Last turn! " : "")}Take two cards, build a line{(r.StationsLeft(r.Turn) > 0 ? ", build a station" : "")} or draw new tickets.";
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom && from < DealFrom + Seeds) return "Cards dealt";
        if (from == StationFrom || from == -1 && before.GetCount(ChosenCell) >= Siting) return "Looks for a town for a station";
        if (from == StopFrom) return "Leaves the tunnel";
        if (from >= DigFrom) return $"Pays more, and builds {LineName(before.GetCount(TunnelCell) - 1)}";
        if (from >= PayFrom && before.GetCount(ChosenCell) is var town and > SitedAt) return $"Builds a station in {Cities[town - SitedAt - 1]}";
        if (from >= PayFrom && after.GetCount(TunnelCell) > 0) return $"Digs from {LineName(before.GetCount(ChosenCell) - 1)}, and needs {after.GetCount(MoreCell)} more";
        if (from >= PayFrom) return $"Builds {LineName(before.GetCount(ChosenCell) - 1)}";
        if (from == KeepFrom) return System.Numerics.BitOperations.PopCount((uint)PickedBits(before)) is var n && n == 1 ? "Keeps a ticket" : $"Keeps {n} tickets";
        if (from == PassFrom) return "Passes";
        if (from == BackFrom) return "Thinks again";
        if (from == MoreFrom) return "Will pay with one more engine";
        return to < Lines.Length ? $"Looks at {LineName(to)}" : to >= Offered(before) ? "Picks a ticket" : to == PackCell ? "Draws a card" : to == TicketCell ? "Draws tickets" : $"Takes {ColourNames[before.GetCount(to) - 1]}";
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => Size;
    public override int Rows(int size) => 9;
    public override bool HidesInformation => true;
    public override bool IsPrivate(int cell, PieceType piece) => piece == PieceType.Pawn;
    public override bool IsSecret(int cell) => cell >= Deck && cell < Deck + 110 || cell >= TicketDeck && cell < TicketDeck + Tickets.Length || cell == SeedCell;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("🚂", false);

    private static string NewTicket(int count) => count > 0 ? $"New ticket: {TicketName(count % Picked - 1)}{(count > Picked ? ", picked" : "")}" : "";

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (cell < Lines.Length) return $"{LineName(cell)}, {Lines[cell].Length} {(Lines[cell].Colour == 0 ? "of any colour" : ColourNames[Lines[cell].Colour])}{(owner == Player.None ? "" : ", built")}";
        if (piece == PieceType.Bishop) return $"Station in {Cities[TownAt[cell]]}";
        if (piece == PieceType.None) return TownAt.TryGetValue(cell, out int free) ? Cities[free] : "";
        int col = cell % Size;
        if (cell / Size == 3) return col < OpenCards ? count > 0 ? $"Open card: {ColourNames[count - 1]}" : "" : col == 5 ? $"The pack, {Counted.Of(count, "card")}" : col == 6 ? $"Tickets, {count} left" : col < 10 ? count > 0 ? $"Turned up for the tunnel: {ColourNames[count - 1]}" : "" : !visible ? "Hidden" : NewTicket(count);
        if (!visible) return "Hidden";
        if (cell / Size == 8 && (int)owner < 5) return NewTicket(count); // a fifth player's own row otherwise
        return col switch { <= Colours => $"{ColourNames[col]}: {count}", 9 => Counted.Of(count, "card"), 10 => $"{Counted.Of(count, "carriage")} left", 11 => Counted.Of(count, "point"), 12 => Counted.Of(count, "ticket"), 26 when piece == PieceType.Mark => $"{Counted.Of(count, "station")} left", _ => count > 0 ? $"Ticket: {TicketName(count - 1)}" : "" };
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (cell < Lines.Length) return owner == Player.None ? ($"{Lines[cell].Length}", "look-tile") : ("■", LookOf(owner));
        if (piece == PieceType.None) return ("", "look-off");
        if (piece == PieceType.Bishop) return ("⌂", LookOf(owner));
        return !visible ? ("?", LookOf(owner)) : cell / Size == 3 && (cell % Size < 5 || cell % Size is >= 7 and < 10) && count > 0 ? (ColourNames[count - 1][..2], "look-tile") : ($"{count % Picked}", LookOf(owner));
    }
}
