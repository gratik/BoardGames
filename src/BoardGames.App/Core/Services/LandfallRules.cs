using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using static BoardGames.App.Core.Services.Island;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Landfall: settle a new island with camps, towns and roads, and trade for what your land doesn't give, for 2 to 4,
/// in the manner of Catan. The game itself is in <see cref="Island"/>; this keeps it on the grid and turns clicks
/// into plays.
/// <para>
/// 20×20 grid. Rows 0 to 2: the 54 corners (rook = camp, king = town). Rows 3 to 6: the 72 edges. Row 7: the lands (terrain × 20 +
/// number + 1). Row 8: the bank's goods (0 to 4), the fortune pack (5), the dice (6 and 7) and the harbours (from 8, good + 1).
/// Rows 9 to 12, a player each: goods (0 to 4), how many cards (5), points seen (6), roads, camps and towns left (7 to 9),
/// watchmen played (10), longest road (11), how many fortune cards (12) and which (13 to 17). Row 13: the bookkeeping.
/// Row 14: the fortune pack and the cards bought this turn (both secret).
/// </para>
/// </summary>
public sealed class LandfallRules(Random random) : TableGame(random)
{
    public LandfallRules() : this(new Random()) { }

    public const int Size = 20, EdgeCells = 3 * Size, LandCells = 7 * Size, BankCells = 8 * Size, PackCell = BankCells + 5, DiceCells = BankCells + 6, HarbourCells = BankCells + 8, State = 13 * Size, Deck = 14 * Size, FreshCells = Deck + 25, SeedCell = Deck + 30;
    private const int PhaseCell = State, TurnOf = State + 1, StepCell = State + 2, FreeCell = State + 4, OffersCell = State + 5, LongestCell = State + 6, WatchCell = State + 7, TurnsCell = State + 8, FlagsCell = State + 9;
    /// <summary>The land the smuggler is on, + 1.</summary>
    public const int SmugglerCell = State + 3;
    private const int OfferCell = State + 10, OwedCells = State + 11;
    /// <summary>What the player to act has clicked for a trade: the good to give × 10 + how many, and the good wanted + 1.</summary>
    public const int GivingCell = State + 15, WantingCell = State + 16;
    private const int OfferToCell = State + 17;
    public const int RollFrom = 10_000, EndFrom = 10_001, BuyFrom = 10_002, BackFrom = 10_003, AcceptFrom = 10_004, RefuseFrom = 10_005, BankFrom = 10_006, OfferFrom = 10_007, MoreFrom = 10_008, CardFrom = 10_010;

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] GoodNames = ["timber", "clay", "wool", "grain", "ore"], LandNames = ["Forest", "Clay pit", "Pasture", "Field", "Hills", "Marsh"], CardNames = ["Watchman", "Good harvest", "Levy", "Road gang", "Landmark"];

    public override GameType Type => GameType.Landfall;
    protected override int GridSize => Size;

    public static int GoodCell(Player p, int good) => ((int)p + 8) * Size + good;
    public static int InfoCell(Player p, int k) => GoodCell(p, 5 + k);
    public static int CardCell(Player p, int card) => GoodCell(p, 13 + card);
    public static int EdgeCell(int e) => EdgeCells + e;

    // ── To and from the grid ────────────────────────────────────────

    public Island Read(Board board)
    {
        var all = Everyone(board);
        int C(int cell) => board.GetCount(cell);
        int[] Row(int first, int n) => [.. Enumerable.Range(first, n).Select(C)];
        int offer = C(OfferCell), flags = C(FlagsCell);
        return new Island
        {
            N = all.Count, Turn = C(TurnOf), Actor = (int)ToAct(board) - 1, Now = (Phase)C(PhaseCell), Step = C(StepCell), Hexed = C(SmugglerCell) - 1, FreeRoads = C(FreeCell), Offers = C(OffersCell),
            LongestBy = C(LongestCell) - 1, WatchBy = C(WatchCell) - 1, Turns = C(TurnsCell), Rolled = (flags & 1) != 0, Played = (flags & 2) != 0, DieA = C(DiceCells), DieB = C(DiceCells + 1),
            OfferGive = offer / 100, OfferWant = offer / 10 % 10, OfferMany = offer % 10, OfferTo = C(OfferToCell) - 1, Terrain = [.. Row(LandCells, Lands).Select(x => (x - 1) / 20)], Number = [.. Row(LandCells, Lands).Select(x => (x - 1) % 20)],
            Harbour = [.. Row(HarbourCells, Harbours).Select(x => x - 1)], Camp = [.. Enumerable.Range(0, Corners).Select(c => board[c] == Player.None ? 0 : (int)board[c] + (board.GetPiece(c) == PieceType.King ? 10 : 0))],
            Road = [.. Enumerable.Range(0, Edges).Select(e => (int)board[EdgeCell(e)])], Hand = [.. all.Select(p => Row(GoodCell(p, 0), Goods))], Fortune = [.. all.Select(p => Row(CardCell(p, 0), 5))],
            Watch = [.. all.Select(p => C(InfoCell(p, 5)))], Owed = Row(OwedCells, all.Count), Bank = Row(BankCells, Goods), Fresh = Row(FreshCells, 5), Pack = [.. Row(Deck, C(PackCell)).Select(x => x - 1)]
        };
    }

    private void Write(Board board, Island g)
    {
        for (int c = 0; c < Corners; c++) if (g.Camp[c] != 0) Set(board, c, (Player)(OwnerOf(g.Camp[c]) + 1), IsTown(g.Camp[c]) ? PieceType.King : PieceType.Rook, 1);
        for (int e = 0; e < Edges; e++) if (g.Road[e] != 0) Set(board, EdgeCell(e), (Player)g.Road[e], PieceType.Bishop, 1);
        for (int k = 0; k < Goods; k++) Set(board, BankCells + k, Player.None, PieceType.Queen, g.Bank[k]);
        Set(board, PackCell, Player.None, PieceType.Mark, g.Pack.Count);
        Set(board, DiceCells, Player.None, PieceType.Mark, g.DieA);
        Set(board, DiceCells + 1, Player.None, PieceType.Mark, g.DieB);
        for (int k = 0; k < 25; k++) board.SetCount(Deck + k, k < g.Pack.Count ? g.Pack[k] + 1 : 0);
        for (int k = 0; k < 5; k++) board.SetCount(FreshCells + k, g.Fresh[k]);
        foreach (var p in Everyone(board))
        {
            int i = (int)p - 1;
            for (int k = 0; k < Goods; k++) Set(board, GoodCell(p, k), p, PieceType.Pawn, g.Hand[i][k]);
            int[] info = [g.Total(i), g.Seen(i), RoadsEach - g.RoadsOf(i), CampsEach - g.CampsOf(i), TownsEach - g.TownsOf(i), g.Watch[i], g.Longest(i), g.Fortune[i].Sum()];
            for (int k = 0; k < info.Length; k++) Set(board, InfoCell(p, k), p, k == 1 ? PieceType.King : PieceType.Mark, info[k]);
            // At the end the fortune cards are laid open.
            for (int k = 0; k < 5; k++) Set(board, CardCell(p, k), p, g.Now == Phase.Over ? PieceType.Queen : PieceType.Pawn, g.Fortune[i][k]);
            board.SetCount(OwedCells + i, g.Owed[i]);
        }
        foreach (var (cell, value) in new[] { (PhaseCell, (int)g.Now), (TurnOf, g.Turn), (StepCell, g.Step), (SmugglerCell, g.Hexed + 1), (FreeCell, g.FreeRoads), (OffersCell, g.Offers), (LongestCell, g.LongestBy + 1), (WatchCell, g.WatchBy + 1), (TurnsCell, g.Turns),
            (FlagsCell, (g.Rolled ? 1 : 0) + (g.Played ? 2 : 0)), (OfferCell, g.OfferGive * 100 + g.OfferWant * 10 + g.OfferMany), (OfferToCell, g.OfferTo + 1), (GivingCell, 0), (WantingCell, 0) }) board.SetCount(cell, value);
        SetTurn(board, (Player)(g.Actor + 1));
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
        var g = Island.Deal(PlayersIn(board), rng);
        for (int l = 0; l < Lands; l++) Set(board, LandCells + l, Player.None, PieceType.Mark, g.Terrain[l] * 20 + g.Number[l] + 1);
        for (int h = 0; h < Harbours; h++) Set(board, HarbourCells + h, Player.None, PieceType.Mark, g.Harbour[h] + 1);
        Write(board, g);
    }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        var g = Read(board);
        foreach (var m in g.Options())
        {
            int cell = m.Kind switch
            {
                Kind.Camp or Kind.Town => m.A,
                Kind.Road => EdgeCell(m.A),
                Kind.Move => LandCells + m.A,
                Kind.Rob => InfoCell((Player)(m.A + 1), 0),
                Kind.Drop => GoodCell(player, m.A),
                Kind.Take => BankCells + m.A,
                Kind.Buy => PackCell,
                Kind.Play => CardCell(player, m.A),
                _ => -1
            };
            if (cell >= 0) into.Add((-1, cell));
        }
        if (g.Now != Phase.Main) return;
        for (int k = 0; k < Goods; k++)
        {
            if (g.Hand[g.Turn][k] > 0) into.Add((-1, GoodCell(player, k)));
            if (board.GetCount(GivingCell) is var giving and > 0 && giving / 10 - 1 != k) into.Add((-1, BankCells + k));
        }
    }

    private static (int Give, int Many, int Want) Trade(Board board) => (board.GetCount(GivingCell) / 10 - 1, board.GetCount(GivingCell) % 10, board.GetCount(WantingCell) - 1);
    private static string Some(int n, int good) => $"{n} {GoodNames[good]}";

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        var g = Read(board);
        switch (g.Now)
        {
            case Phase.Roll: yield return new GameAction("Roll the dice", RollFrom, 0, Primary: true); break;
            case Phase.Answer:
                yield return new GameAction($"Yes: give {Some(1, g.OfferWant)}, get {Some(g.OfferMany, g.OfferGive)}", AcceptFrom, 0, Primary: true);
                if (g.OfferMany < MostGiven) yield return new GameAction($"Only for {Some(g.OfferMany + 1, g.OfferGive)}", MoreFrom, 0);
                yield return new GameAction("No, thanks", RefuseFrom, 0);
                break;
            case Phase.Counter:
                if (g.Hand[g.Turn][g.OfferGive] >= g.OfferMany) yield return new GameAction($"Yes: give {Some(g.OfferMany, g.OfferGive)}, get {Some(1, g.OfferWant)}", AcceptFrom, 0, Primary: true);
                yield return new GameAction("No, thanks", RefuseFrom, 0);
                break;
            case Phase.Main:
                var (give, many, want) = Trade(board);
                if (give >= 0)
                {
                    if (want >= 0 && g.CanBank(give, want)) yield return new GameAction($"Bank: {Some(g.Rate(g.Turn, give), give)} for {Some(1, want)}", BankFrom, 0, Primary: true);
                    if (want >= 0 && g.CanOffer(give, many, want))
                    {
                        yield return new GameAction($"Offer {(g.N > 2 ? "everyone" : "them")} {Some(many, give)} for {Some(1, want)}", OfferFrom, 0);
                        if (g.N > 2) for (int q = 0; q < g.N; q++) if (q != g.Turn && g.Total(q) > 0) yield return new GameAction($"Only to {(q == 0 ? "X" : q == 1 ? "O" : $"player {q + 1}")}", OfferFrom, q + 1);
                    }
                    yield return new GameAction("No trade", BackFrom, 0);
                    break;
                }
                if (g.Has(g.Turn, Cost[3]) && g.Pack.Count > 0) yield return new GameAction("Buy a fortune card", BuyFrom, 0);
                yield return new GameAction("End turn", EndFrom, 0, Primary: true);
                break;
        }
        if (g.Now is Phase.Roll or Phase.Main && board.GetCount(GivingCell) == 0)
            foreach (var m in g.Options()) if (m.Kind == Kind.Play) yield return new GameAction($"Play {CardNames[m.A]}", CardFrom + m.A, 0);
    }

    protected override void Play(Board board, int from, int to, Player player)
    {
        var g = Read(board);
        var (give, many, want) = Trade(board);
        if (from == BackFrom) { board.SetCount(GivingCell, 0); board.SetCount(WantingCell, 0); return; }
        if (from == -1 && g.Now == Phase.Main)
        {
            int good = to - GoodCell(player, 0);
            if (good is >= 0 and < Goods)
            {
                // Each click on the same good offers one more, and then starts again.
                int next = give != good ? 1 : many % Math.Min(4, g.Hand[g.Turn][good]) + 1;
                board.SetCount(GivingCell, (good + 1) * 10 + next);
                if (want == good) board.SetCount(WantingCell, 0);
                return;
            }
            if (to >= BankCells && to < BankCells + Goods) { board.SetCount(WantingCell, to - BankCells + 1); return; }
        }
        // Dice and packs go by a hidden number that moves on with every play, so that a game replays the same way.
        int seed = board.GetCount(SeedCell);
        board.SetCount(SeedCell, (int)(seed * 48271L % 2147483647));
        g.Do(from switch
        {
            RollFrom => new(Kind.Roll),
            EndFrom => new(Kind.End),
            BuyFrom => new(Kind.Buy),
            AcceptFrom => new(Kind.Accept),
            RefuseFrom => new(Kind.Refuse),
            BankFrom => new(Kind.Bank, give, want),
            OfferFrom => new(Kind.Offer, give, want, many, to - 1),
            MoreFrom => new(Kind.More),
            >= CardFrom => new(Kind.Play, from - CardFrom),
            _ => Clicked(g, to, player)
        }, new Random(seed));
        Write(board, g);
    }

    private static Island.Move Clicked(Island g, int cell, Player player) => cell switch
    {
        < Corners => new(g.Camp[cell] == 0 ? Kind.Camp : Kind.Town, cell),
        < LandCells => new(Kind.Road, cell - EdgeCells),
        < BankCells => new(Kind.Move, cell - LandCells),
        PackCell => new(Kind.Buy),
        < PackCell => new(Kind.Take, cell - BankCells),
        _ => g.Now switch { Phase.Victim => new(Kind.Rob, cell / Size - 9), Phase.Discard => new(Kind.Drop, cell % Size), _ => new Island.Move(Kind.Play, cell - CardCell(player, 0)) }
    };

    /// <summary>The points on the table while the game goes on; the landmarks as well at the end.</summary>
    public override int ScoreOf(Board board, Player player) => !IsValidBoard(board) ? 0 : board.GetCount(InfoCell(player, 1)) + (StageOf(board) == Stage.Over ? board.GetCount(CardCell(player, (int)Island.Card.Landmark)) : 0);

    /// <summary>Whoever has ten on their own turn has won, whatever the others hold.</summary>
    protected override int TieBreak(Board board, Player player) => ToAct(board) == player ? 1 : 0;

    // ── The computer ────────────────────────────────────────────────

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        if (board.GetCount(GivingCell) > 0) return Encode(BackFrom, 0);
        var g = Read(board);
        var m = difficulty switch
        {
            Difficulty.Easy => g.Pick(Random, 6),
            Difficulty.Medium => g.Pick(Random, 0.3),
            _ => PlayedOut(g)
        };
        int Click(int cell) => Encode(-1, cell);
        return m.Kind switch
        {
            Kind.Camp or Kind.Town => Click(m.A),
            Kind.Road => Click(EdgeCell(m.A)),
            Kind.Move => Click(LandCells + m.A),
            Kind.Rob => Click(InfoCell((Player)(m.A + 1), 0)),
            Kind.Drop => Click(GoodCell(player, m.A)),
            Kind.Take => Click(BankCells + m.A),
            Kind.Roll => Encode(RollFrom, 0),
            Kind.Buy => Encode(BuyFrom, 0),
            Kind.Play => Encode(CardFrom + m.A, 0),
            Kind.Accept => Encode(AcceptFrom, 0),
            Kind.Refuse => Encode(RefuseFrom, 0),
            Kind.More => Encode(MoreFrom, 0),
            Kind.Bank => Plan(board, player, [Click(GoodCell(player, m.A)), Click(BankCells + m.B), Encode(BankFrom, 0)]),
            Kind.Offer => Plan(board, player, [.. Enumerable.Repeat(Click(GoodCell(player, m.A)), m.Many), Click(BankCells + m.B), Encode(OfferFrom, 0)]),
            _ => Encode(EndFrom, 0)
        };
    }

    /// <summary>Hard: plays its best options on for some rounds many times, with what it can't see dealt anew each time.</summary>
    private Island.Move PlayedOut(Island now)
    {
        int me = now.Actor;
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
                for (int k = 0; k < 2000 && g.Now != Phase.Over && g.Turns < now.Turns + now.N * 5; k++) g.Do(g.Pick(rng, 0.3), rng);
                return Math.Clamp(g.Standing(me) - Enumerable.Range(0, g.N).Where(q => q != me).Max(g.Standing), -90, 90);
            };
        })];
    }

    // ── Words ───────────────────────────────────────────────────────

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        var g = Read(board);
        var (give, many, want) = Trade(board);
        return g.Now switch
        {
            Phase.Camp => "Click a corner for a camp. It brings goods from the lands it touches, most often for the numbers 6 and 8.",
            Phase.FirstRoad => "Click an edge next to the camp for a road.",
            Phase.Roll => "Roll the dice to see which lands give goods.",
            Phase.Discard => $"A seven, and you hold more than {HandLimit} cards: click {g.Owed[g.Actor]} more to give up.",
            Phase.Smuggler => "Click a land for the smuggler. It gives nothing while they are there, and you take a card from someone beside it.",
            Phase.Victim => "Whom do you take a card from? Click their cards.",
            Phase.Roads => $"Click an edge for a free road, {g.FreeRoads} to go.",
            Phase.Harvest => $"Click {(g.Step == 2 ? "two goods" : "one more good")} in the bank to take.",
            Phase.Levy => "Click a good in the bank: everyone gives you all they have of it.",
            Phase.Answer => $"{name((Player)(g.Turn + 1))} offers {Some(g.OfferMany, g.OfferGive)} for {Some(1, g.OfferWant)}. Will you trade?",
            Phase.Counter => $"{name((Player)(g.Asked + 1))} would trade {Some(1, g.OfferWant)} for {Some(g.OfferMany, g.OfferGive)}. Will you?",
            Phase.Main when give >= 0 && want < 0 => $"Giving {Some(many, give)}. Click it again to give more, and click the good you want at the top.",
            Phase.Main when give >= 0 => $"{Some(many, give)} for {Some(1, want)}: from the bank or from the others?",
            Phase.Main => "Build on the ringed places, click one of your goods to trade it, or end your turn.",
            _ => null
        };
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom && from < DealFrom + Seeds) return "The island laid out";
        var g = Read(before);
        var (give, many, want) = Trade(before);
        switch (from)
        {
            case RollFrom: return $"Rolls {after.GetCount(DiceCells) + after.GetCount(DiceCells + 1)}";
            case EndFrom: return "Ends the turn";
            case BuyFrom: return "Buys a fortune card";
            case BackFrom: return "No trade";
            case AcceptFrom: return $"Trades {Some(1, g.OfferWant)} for {Some(g.OfferMany, g.OfferGive)}";
            case RefuseFrom: return "Doesn't trade";
            case MoreFrom: return $"Wants {Some(g.OfferMany + 1, g.OfferGive)} for {Some(1, g.OfferWant)}";
            case BankFrom: return $"Bank: {Some(g.Rate(g.Turn, give), give)} for {Some(1, want)}";
            case OfferFrom: return $"Offers {Some(many, give)} for {Some(1, want)}";
            case >= CardFrom: return $"Plays {CardNames[from - CardFrom]}";
        }
        if (g.Now == Phase.Main && to >= BankCells && to != PackCell && !(to % Size >= 13)) return "Thinks of a trade";
        var m = Clicked(g, to, mover);
        return m.Kind switch
        {
            Kind.Camp => "Builds a camp", Kind.Town => "Builds a town", Kind.Road => "Builds a road", Kind.Buy => "Buys a fortune card", Kind.Move => $"Sends the smuggler to the {LandNames[g.Terrain[m.A]].ToLowerInvariant()}",
            Kind.Rob => "Takes a card", Kind.Drop => $"Gives up {Some(1, m.A)}", Kind.Play => $"Plays {CardNames[m.A]}", Kind.Take => g.Now == Phase.Levy ? $"Takes everyone's {GoodNames[m.A]}" : $"Takes {Some(1, m.A)}", _ => null
        };
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => Size;
    public override int Rows(int size) => 13;
    public override bool HidesInformation => true;
    public override bool IsPrivate(int cell, PieceType piece) => piece == PieceType.Pawn;
    public override bool IsSecret(int cell) => cell >= Deck && cell <= SeedCell;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("⛺", true);

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (cell < Corners) return $"Corner {cell + 1}{(owner == Player.None ? "" : piece == PieceType.King ? ", town" : ", camp")}";
        if (cell >= EdgeCells && cell < EdgeCells + Edges) return $"Edge {cell - EdgeCells + 1}{(owner == Player.None ? "" : ", road")}";
        if (piece == PieceType.None) return "";
        int col = cell % Size;
        if (cell / Size == 7) return (count - 1) % 20 is var n && n == 0 ? "Marsh, gives nothing" : $"{LandNames[(count - 1) / 20]}, {n}";
        if (cell / Size == 8) return col switch { < 5 => $"Bank: {count} {GoodNames[col]}", 5 => $"Fortune cards, {count} left", < 8 => $"Die: {count}", _ => count == 6 ? "Harbour, three for one" : $"Harbour, two {GoodNames[count - 1]} for one" };
        if (!visible) return "Hidden";
        return col switch { < 5 => Some(count, col), 5 => $"{count} cards", 6 => $"{count} points", 7 => $"{count} roads left", 8 => $"{count} camps left", 9 => $"{count} towns left", 10 => $"{count} watchmen played", 11 => $"Longest road {count}", 12 => $"{count} fortune cards", _ => $"{CardNames[col - 13]}: {count}" };
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (cell < Corners || cell >= EdgeCells && cell < EdgeCells + Edges) return owner == Player.None ? ("·", "look-tile") : (piece == PieceType.King ? "🏠" : piece == PieceType.Rook ? "⛺" : "▬", LookOf(owner));
        if (piece == PieceType.None) return ("", "look-off");
        if (cell / Size == 7) return ($"{LandNames[(count - 1) / 20][..2]}{(count - 1) % 20}", "look-tile");
        return !visible ? ("?", LookOf(owner)) : ($"{count}", LookOf(owner));
    }
}
