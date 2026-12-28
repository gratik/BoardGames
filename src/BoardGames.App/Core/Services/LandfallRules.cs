using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using static BoardGames.App.Core.Services.Island;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Landfall: settle a new island with camps, towns and roads, and trade for what your land doesn't give, for 2 to 4 or, on a larger island, 5 or 6,
/// in the manner of Catan. The game itself is in <see cref="Island"/>; this keeps it on the grid and turns clicks
/// into plays.
/// <para>
/// 20×20 grid. Rows 0 to 2: the 54 corners (rook = camp, king = town). Rows 3 to 6: the 72 edges. Row 7: the lands (terrain × 20 +
/// number + 1). Row 8: the bank's goods (0 to 4), the fortune pack (5), the dice (6 and 7) and the harbours (from 8, good + 1).
/// Rows 9 to 12, a player each: goods (0 to 4), how many cards (5), points seen (6), roads, camps and towns left (7 to 9),
/// watchmen played (10), longest road (11), how many fortune cards (12) and which (13 to 17). Row 13: the bookkeeping.
/// Row 14: the fortune pack and the cards bought this turn (both secret). Row 17: the trade being talked about, and how many cards
/// everyone still has to give up. Row 18: the open offers. The larger island has the same things in the same order on 24×24 (<see cref="Layout"/>).
/// </para>
/// </summary>
public sealed class LandfallRules(Random random) : TableGame(random)
{
    public LandfallRules() : this(new Random()) { }

    /// <summary>Where everything lies on the grid. The secrets are at the same cells on both, as a cell's number alone must tell.</summary>
    public sealed record Layout(IslandMap Map, int Size, int EdgeCells, int LandCells, int BankCells, int Seats, int State, int Codes)
    {
        public int PackCell => BankCells + 5;
        public int DiceCells => BankCells + 6;
        public int HarbourCells => BankCells + 8;
        public int PhaseCell => State;
        public int TurnOf => State + 1;
        public int StepCell => State + 2;
        /// <summary>The land the smuggler is on, + 1.</summary>
        public int SmugglerCell => State + 3;
        public int FreeCell => State + 4;
        public int OffersCell => State + 5;
        public int LongestCell => State + 6;
        public int WatchCell => State + 7;
        public int TurnsCell => State + 8;
        public int FlagsCell => State + 9;
        public int OfferToCell => State + 10;
        /// <summary>What the player to act has clicked for a trade. In the plain game the good to give × 10 + how many, and the good wanted + 1; in open trading <see cref="OpenFrom"/> + the amounts as one number.</summary>
        public int GivingCell => State + 15;
        public int WantingCell => State + 16;
        /// <summary>The trade being talked about, given and wanted, and the one it began with.</summary>
        public int TradeCells => Codes;
        public int OwedCells => Codes + 4;
        /// <summary>Everyone's open offer, given and wanted, in the last row.</summary>
        public int StandGive(int q) => Codes + Size + q;
        public int StandWant(int q) => Codes + Size + 8 + q;
        public int FreshCells => Deck + Map.CardsOf.Sum();
        public int SeedCell => FreshCells + 5;
        public int EdgeCell(int e) => EdgeCells + e;
        public int GoodCell(Player p, int good) => Seats + ((int)p - 1) * Size + good;
        public int InfoCell(Player p, int k) => GoodCell(p, 5 + k);
        public int CardCell(Player p, int card) => GoodCell(p, 13 + card);
        public bool IsBank(int cell) => cell >= BankCells && cell < BankCells + Goods;
    }

    public const int Size = 20, LargeSize = 24, Deck = 14 * Size, LastSecret = Deck + 39, OpenFrom = 100_000;
    public static readonly Layout Small = new(IslandMap.Small, Size, 3 * Size, 7 * Size, 8 * Size, 9 * Size, 13 * Size, 17 * Size);
    public static readonly Layout Large = new(IslandMap.Large, LargeSize, 4 * LargeSize, 9 * LargeSize, 14 * LargeSize, 15 * LargeSize, 21 * LargeSize, 22 * LargeSize);
    public static Layout Of(Board board) => Of(board.Size);
    private static Layout Of(int size) => size == LargeSize ? Large : Small;
    public const int RollFrom = 10_000, EndFrom = 10_001, BuyFrom = 10_002, BackFrom = 10_003, AcceptFrom = 10_004, RefuseFrom = 10_005, BankFrom = 10_006, OfferFrom = 10_007, MoreFrom = 10_008, CardFrom = 10_010;

    /// <summary>In open trading: asking for offers, making one's own to whoever asked, and offering it.</summary>
    public const int InviteFrom = 10_020, ComposeFrom = 10_021, ProposeFrom = 10_022;
    /// <summary>In open trading: leaving an offer open, taking it back, and taking someone else's.</summary>
    public const int LeaveFrom = 10_023, WithdrawFrom = 10_024, TakeUpFrom = 10_025;

    public static readonly int[] PlayerCounts = [2, 3, 4], LargePlayers = [5, 6];
    public const int OpenTrading = 1, LargerIsland = 2, LargerIslandPlain = 3;
    public static readonly string[] Variants = ["The island", "Open trading", "Larger island, for five and six", "Larger island, plain trading"];
    public static bool IsTradingOpen(int variant) => variant is OpenTrading or LargerIsland;
    public static bool IsLargerIsland(int variant) => variant is LargerIsland or LargerIslandPlain;
    public static int SizeFor(int variant) => IsLargerIsland(variant) ? LargeSize : Size;
    public static readonly string[] GoodNames = ["timber", "clay", "wool", "grain", "ore"], LandNames = ["Forest", "Clay pit", "Pasture", "Field", "Hills", "Marsh"], CardNames = ["Watchman", "Good harvest", "Levy", "Road gang", "Landmark"];

    public override GameType Type => GameType.Landfall;
    protected override int GridSize => Size;
    protected override int GridSizeFor(int variant) => SizeFor(variant);
    protected override int MostPlayers => 6;

    // ── To and from the grid ────────────────────────────────────────

    public Island Read(Board board)
    {
        var all = Everyone(board);
        var at = Of(board);
        int C(int cell) => board.GetCount(cell);
        int[] Row(int first, int n) => [.. Enumerable.Range(first, n).Select(C)];
        int flags = C(at.FlagsCell);
        return new Island
        {
            Map = at.Map, Open = IsTradingOpen(board.Variant), N = all.Count, Turn = C(at.TurnOf), Actor = (int)ToAct(board) - 1, Now = (Phase)C(at.PhaseCell), Step = C(at.StepCell), Hexed = C(at.SmugglerCell) - 1, FreeRoads = C(at.FreeCell), Offers = C(at.OffersCell),
            LongestBy = C(at.LongestCell) - 1, WatchBy = C(at.WatchCell) - 1, Turns = C(at.TurnsCell), Rolled = (flags & 1) != 0, Played = (flags & 2) != 0, DieA = C(at.DiceCells), DieB = C(at.DiceCells + 1),
            Gives = Decode(C(at.TradeCells)), Wants = Decode(C(at.TradeCells + 1)), FirstGives = Decode(C(at.TradeCells + 2)), FirstWants = Decode(C(at.TradeCells + 3)), OfferTo = C(at.OfferToCell) - 1, Terrain = [.. Row(at.LandCells, at.Map.Lands).Select(x => (x - 1) / 20)], Number = [.. Row(at.LandCells, at.Map.Lands).Select(x => (x - 1) % 20)],
            Harbour = [.. Row(at.HarbourCells, at.Map.Harbours).Select(x => x - 1)], Camp = [.. Enumerable.Range(0, at.Map.Corners).Select(c => board[c] == Player.None ? 0 : (int)board[c] + (board.GetPiece(c) == PieceType.King ? 10 : 0))],
            StandGives = [.. Enumerable.Range(0, all.Count).Select(q => Decode(C(at.StandGive(q))))], StandWants = [.. Enumerable.Range(0, all.Count).Select(q => Decode(C(at.StandWant(q))))],
            Road = [.. Enumerable.Range(0, at.Map.Edges).Select(e => (int)board[at.EdgeCell(e)])], Hand = [.. all.Select(p => Row(at.GoodCell(p, 0), Goods))], Fortune = [.. all.Select(p => Row(at.CardCell(p, 0), 5))],
            Watch = [.. all.Select(p => C(at.InfoCell(p, 5)))], Owed = Row(at.OwedCells, all.Count), Bank = Row(at.BankCells, Goods), Fresh = Row(at.FreshCells, 5), Pack = [.. Row(Deck, C(at.PackCell)).Select(x => x - 1)]
        };
    }

    private void Write(Board board, Island g)
    {
        var at = Of(board);
        for (int c = 0; c < at.Map.Corners; c++) if (g.Camp[c] != 0) Set(board, c, (Player)(OwnerOf(g.Camp[c]) + 1), IsTown(g.Camp[c]) ? PieceType.King : PieceType.Rook, 1);
        for (int e = 0; e < at.Map.Edges; e++) if (g.Road[e] != 0) Set(board, at.EdgeCell(e), (Player)g.Road[e], PieceType.Bishop, 1);
        for (int k = 0; k < Goods; k++) Set(board, at.BankCells + k, Player.None, PieceType.Queen, g.Bank[k]);
        Set(board, at.PackCell, Player.None, PieceType.Mark, g.Pack.Count);
        Set(board, at.DiceCells, Player.None, PieceType.Mark, g.DieA);
        Set(board, at.DiceCells + 1, Player.None, PieceType.Mark, g.DieB);
        for (int k = 0; k < g.Map.CardsOf.Sum(); k++) board.SetCount(Deck + k, k < g.Pack.Count ? g.Pack[k] + 1 : 0);
        for (int k = 0; k < 5; k++) board.SetCount(at.FreshCells + k, g.Fresh[k]);
        foreach (var p in Everyone(board))
        {
            int i = (int)p - 1;
            for (int k = 0; k < Goods; k++) Set(board, at.GoodCell(p, k), p, PieceType.Pawn, g.Hand[i][k]);
            int[] info = [g.Total(i), g.Seen(i), RoadsEach - g.RoadsOf(i), CampsEach - g.CampsOf(i), TownsEach - g.TownsOf(i), g.Watch[i], g.Longest(i), g.Fortune[i].Sum()];
            for (int k = 0; k < info.Length; k++) Set(board, at.InfoCell(p, k), p, k == 1 ? PieceType.King : PieceType.Mark, info[k]);
            // At the end the fortune cards are laid open.
            for (int k = 0; k < 5; k++) Set(board, at.CardCell(p, k), p, g.Now == Phase.Over ? PieceType.Queen : PieceType.Pawn, g.Fortune[i][k]);
            board.SetCount(at.OwedCells + i, g.Owed[i]);
        }
        for (int q = 0; q < g.N; q++)
        {
            board.SetCount(at.StandGive(q), Code(g.StandGives[q]));
            board.SetCount(at.StandWant(q), Code(g.StandWants[q]));
        }
        foreach (var (cell, value) in new[] { (at.PhaseCell, (int)g.Now), (at.TurnOf, g.Turn), (at.StepCell, g.Step), (at.SmugglerCell, g.Hexed + 1), (at.FreeCell, g.FreeRoads), (at.OffersCell, g.Offers), (at.LongestCell, g.LongestBy + 1), (at.WatchCell, g.WatchBy + 1), (at.TurnsCell, g.Turns),
            (at.FlagsCell, (g.Rolled ? 1 : 0) + (g.Played ? 2 : 0)), (at.TradeCells, Code(g.Gives)), (at.TradeCells + 1, Code(g.Wants)), (at.TradeCells + 2, Code(g.FirstGives)), (at.TradeCells + 3, Code(g.FirstWants)), (at.OfferToCell, g.OfferTo + 1), (at.GivingCell, 0), (at.WantingCell, 0) }) board.SetCount(cell, value);
        SetTurn(board, (Player)(g.Actor + 1));
        if (g.Now == Phase.Over) Finish(board);
    }

    // ── The deal and the moves ──────────────────────────────────────

    protected override void LayOut(Board board)
    {
        foreach (var p in Everyone(board)) Set(board, Of(board).InfoCell(p, 1), p, PieceType.King, 0);
    }

    protected override void Deal(Board board, Random rng)
    {
        var at = Of(board);
        board.SetCount(at.SeedCell, 1 + rng.Next(1_000_000_000));
        var g = Island.Deal(PlayersIn(board), rng, at.Map, IsTradingOpen(board.Variant));
        for (int l = 0; l < at.Map.Lands; l++) Set(board, at.LandCells + l, Player.None, PieceType.Mark, g.Terrain[l] * 20 + g.Number[l] + 1);
        for (int h = 0; h < at.Map.Harbours; h++) Set(board, at.HarbourCells + h, Player.None, PieceType.Mark, g.Harbour[h] + 1);
        Write(board, g);
    }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        var g = Read(board);
        var at = Of(board);
        foreach (var m in g.Options())
        {
            int cell = m.Kind switch
            {
                Kind.Camp or Kind.Town => m.A,
                Kind.Road => at.EdgeCell(m.A),
                Kind.Move => at.LandCells + m.A,
                Kind.Rob => at.InfoCell((Player)(m.A + 1), 0),
                Kind.Drop => at.GoodCell(player, m.A),
                Kind.Take => at.BankCells + m.A,
                Kind.Buy => at.PackCell,
                Kind.Play => at.CardCell(player, m.A),
                _ => -1
            };
            if (cell >= 0) into.Add((-1, cell));
        }
        if (g.Now != Phase.Main && g.Now != Phase.Compose) return;
        for (int k = 0; k < Goods; k++)
        {
            if (g.Hand[g.Actor][k] > 0) into.Add((-1, at.GoodCell(player, k)));
            if (g.Open) into.Add((-1, at.BankCells + k));
            else if (board.GetCount(at.GivingCell) is var giving and > 0 && giving / 10 - 1 != k) into.Add((-1, at.BankCells + k));
        }
    }

    /// <summary>The plain game's trade: a good to give, how many, and the good wanted, or -1.</summary>
    private static (int Give, int Many, int Want) Trade(Board board)
    {
        var at = Of(board);
        int giving = board.GetCount(at.GivingCell), wanting = board.GetCount(at.WantingCell);
        return giving >= OpenFrom || wanting >= OpenFrom ? (-1, 0, -1) : (giving / 10 - 1, giving % 10, wanting - 1);
    }

    /// <summary>Open trading: the goods clicked so far, on both sides.</summary>
    private static (int[] Give, int[] Want) Basket(Board board)
    {
        var at = Of(board);
        return (Decode(Math.Max(0, board.GetCount(at.GivingCell) - OpenFrom)), Decode(Math.Max(0, board.GetCount(at.WantingCell) - OpenFrom)));
    }

    private static string Some(int[] goods) => goods.Sum() == 0 ? "nothing" : string.Join(" and ", Enumerable.Range(0, Goods).Where(k => goods[k] > 0).Select(k => Some(goods[k], k)));
    private static string SeatName(int q) => q == 0 ? "X" : q == 1 ? "O" : $"player {q + 1}";

    /// <summary>The bank takes one kind for one card of another: which, or null.</summary>
    private static (int Give, int Want)? ForBank(Island g, int[] give, int[] want) =>
        want.Sum() == 1 && give.Count(n => n > 0) == 1 && (Array.FindIndex(give, n => n > 0), Array.IndexOf(want, 1)) is var t && g.CanBank(t.Item1, t.Item2) ? t : null;
    private static string Some(int n, int good) => $"{n} {GoodNames[good]}";

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        var g = Read(board);
        var at = Of(board);
        var (basket, wish) = Basket(board);
        bool picking = basket.Sum() + wish.Sum() > 0;
        switch (g.Now)
        {
            case Phase.Compose:
                if (g.CanPropose(basket, wish)) yield return new GameAction($"Offer {Some(basket)} for {Some(wish)}", ProposeFrom, 0, Primary: true);
                if (picking) yield return new GameAction("Start again", BackFrom, 0);
                yield return new GameAction("No offer", RefuseFrom, 0, Primary: !picking);
                break;
            case Phase.Build:
                if (g.Has(g.Actor, Cost[3]) && g.Pack.Count > 0) yield return new GameAction("Buy a fortune card", BuyFrom, 0);
                yield return new GameAction("Done building", EndFrom, 0, Primary: true);
                break;
            case Phase.Roll: yield return new GameAction("Roll the dice", RollFrom, 0, Primary: true); break;
            case Phase.Answer:
                yield return new GameAction($"Yes: give {Some(g.Wants)}, get {Some(g.Gives)}", AcceptFrom, 0, Primary: true);
                if (g.Open) yield return new GameAction("Offer something else", ComposeFrom, 0);
                else if (g.OfferMany < MostGiven) yield return new GameAction($"Only for {Some(g.OfferMany + 1, g.OfferGive)}", MoreFrom, 0);
                yield return new GameAction("No, thanks", RefuseFrom, 0);
                break;
            case Phase.Counter:
                if (g.Has(g.Turn, g.Gives)) yield return new GameAction($"Yes: give {Some(g.Gives)}, get {Some(g.Wants)}", AcceptFrom, 0, Primary: true);
                yield return new GameAction("No, thanks", RefuseFrom, 0);
                break;
            case Phase.Main when picking:
                if (ForBank(g, basket, wish) is var (from, to)) yield return new GameAction($"Bank: {Some(g.Rate(g.Turn, from), from)} for {Some(1, to)}", BankFrom, 0, Primary: true);
                if (g.CanLeave(basket, wish)) yield return new GameAction("Leave the offer open", LeaveFrom, 0);
                if (g.CanSwap(basket, wish))
                {
                    yield return new GameAction($"Offer {(g.N > 2 ? "everyone" : "them")} {Some(basket)} for {Some(wish)}", OfferFrom, 0);
                    if (g.N > 2) for (int q = 0; q < g.N; q++) if (q != g.Turn && g.Total(q) > 0) yield return new GameAction($"Only to {SeatName(q)}", OfferFrom, q + 1);
                }
                yield return new GameAction("No trade", BackFrom, 0);
                break;
            case Phase.Main:
                var (give, many, want) = Trade(board);
                if (give >= 0)
                {
                    if (want >= 0 && g.CanBank(give, want)) yield return new GameAction($"Bank: {Some(g.Rate(g.Turn, give), give)} for {Some(1, want)}", BankFrom, 0, Primary: true);
                    if (want >= 0 && g.CanOffer(give, many, want))
                    {
                        yield return new GameAction($"Offer {(g.N > 2 ? "everyone" : "them")} {Some(many, give)} for {Some(1, want)}", OfferFrom, 0);
                        if (g.N > 2) for (int q = 0; q < g.N; q++) if (q != g.Turn && g.Total(q) > 0) yield return new GameAction($"Only to {SeatName(q)}", OfferFrom, q + 1);
                    }
                    yield return new GameAction("No trade", BackFrom, 0);
                    break;
                }
                if (g.Has(g.Turn, Cost[3]) && g.Pack.Count > 0) yield return new GameAction("Buy a fortune card", BuyFrom, 0);
                if (g.CanInvite) yield return new GameAction("Ask for offers", InviteFrom, 0);
                if (g.StandGives[g.Turn].Sum() > 0) yield return new GameAction("Take back your open offer", WithdrawFrom, 0);
                for (int q = 0; q < g.N; q++)
                    if (g.CanTakeUp(q)) yield return new GameAction($"Take {SeatName(q)}’s open offer: give {Some(g.StandWants[q])}, get {Some(g.StandGives[q])}", TakeUpFrom, q);
                yield return new GameAction("End turn", EndFrom, 0, Primary: true);
                break;
        }
        if (g.Now is Phase.Roll or Phase.Main && board.GetCount(at.GivingCell) == 0)
            foreach (var m in g.Options()) if (m.Kind == Kind.Play) yield return new GameAction($"Play {CardNames[m.A]}", CardFrom + m.A, 0);
    }

    protected override void Play(Board board, int from, int to, Player player)
    {
        var g = Read(board);
        var at = Of(board);
        var (give, many, want) = Trade(board);
        var (basket, wish) = Basket(board);
        if (from == BackFrom) { board.SetCount(at.GivingCell, 0); board.SetCount(at.WantingCell, 0); return; }
        if (from == -1 && g.Now is Phase.Main or Phase.Compose)
        {
            int good = to - at.GoodCell(player, 0);
            if (g.Open && (good is >= 0 and < Goods || at.IsBank(to)))
            {
                // Each click adds one, up to all there is, and then starts again. A good can be only on one side.
                bool mine = !at.IsBank(to);
                int k = mine ? good : to - at.BankCells;
                var (side, other) = mine ? (basket, wish) : (wish, basket);
                side[k] = (side[k] + 1) % (Math.Min(mine ? g.Hand[g.Actor][k] : MostGiven, 9) + 1);
                other[k] = 0;
                board.SetCount(at.GivingCell, basket.Sum() == 0 ? 0 : OpenFrom + Code(basket));
                board.SetCount(at.WantingCell, wish.Sum() == 0 ? 0 : OpenFrom + Code(wish));
                return;
            }
            if (good is >= 0 and < Goods)
            {
                // Each click on the same good offers one more, and then starts again.
                int next = give != good ? 1 : many % Math.Min(4, g.Hand[g.Turn][good]) + 1;
                board.SetCount(at.GivingCell, (good + 1) * 10 + next);
                if (want == good) board.SetCount(at.WantingCell, 0);
                return;
            }
            if (to >= at.BankCells && to < at.BankCells + Goods) { board.SetCount(at.WantingCell, to - at.BankCells + 1); return; }
        }
        // Dice and packs go by a hidden number that moves on with every play, so that a game replays the same way.
        int seed = board.GetCount(at.SeedCell);
        board.SetCount(at.SeedCell, (int)(seed * 48271L % 2147483647));
        g.Do(from switch
        {
            RollFrom => new(Kind.Roll),
            EndFrom => new(Kind.End),
            BuyFrom => new(Kind.Buy),
            AcceptFrom => new(Kind.Accept),
            RefuseFrom => new(Kind.Refuse),
            BankFrom when g.Open => ForBank(g, basket, wish) is var (gives, gets) ? new(Kind.Bank, gives, gets) : throw new InvalidOperationException("The bank doesn't do that."),
            BankFrom => new(Kind.Bank, give, want),
            OfferFrom when g.Open => new(Kind.Swap, Code(basket), Code(wish), To: to - 1),
            InviteFrom => new(Kind.Invite),
            ComposeFrom => new(Kind.Compose),
            ProposeFrom => new(Kind.Propose, Code(basket), Code(wish)),
            LeaveFrom => new(Kind.Leave, Code(basket), Code(wish)),
            WithdrawFrom => new(Kind.Leave),
            TakeUpFrom => new(Kind.TakeUp, to),
            OfferFrom => new(Kind.Offer, give, want, many, to - 1),
            MoreFrom => new(Kind.More),
            >= CardFrom => new(Kind.Play, from - CardFrom),
            _ => Clicked(g, at, to, player)
        }, new Random(seed));
        Write(board, g);
    }

    private static Island.Move Clicked(Island g, Layout at, int cell, Player player) =>
        cell < at.Map.Corners ? new(g.Camp[cell] == 0 ? Kind.Camp : Kind.Town, cell)
        : cell < at.LandCells ? new(Kind.Road, cell - at.EdgeCells)
        : cell < at.BankCells ? new(Kind.Move, cell - at.LandCells)
        : at.IsBank(cell) ? new(Kind.Take, cell - at.BankCells)
        : cell == at.PackCell ? new(Kind.Buy)
        : g.Now switch { Phase.Victim => new(Kind.Rob, (cell - at.Seats) / at.Size), Phase.Discard => new(Kind.Drop, cell % at.Size), _ => new Island.Move(Kind.Play, cell - at.CardCell(player, 0)) };

    /// <summary>The points on the table while the game goes on; the landmarks as well at the end.</summary>
    public override int ScoreOf(Board board, Player player) => !IsValidBoard(board) ? 0 : board.GetCount(Of(board).InfoCell(player, 1)) + (StageOf(board) == Stage.Over ? board.GetCount(Of(board).CardCell(player, (int)Island.Card.Landmark)) : 0);

    /// <summary>Whoever has ten on their own turn has won, whatever the others hold.</summary>
    protected override int TieBreak(Board board, Player player) => ToAct(board) == player ? 1 : 0;

    // ── The computer ────────────────────────────────────────────────

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        var at = Of(board);
        if (board.GetCount(at.GivingCell) + board.GetCount(at.WantingCell) > 0) return Encode(BackFrom, 0);
        var g = Read(board);
        var m = difficulty switch
        {
            Difficulty.Easy => g.Pick(Random, 6),
            Difficulty.Medium => g.Pick(Random, 0.3),
            _ => PlayedOut(g)
        };
        int Click(int cell) => Encode(-1, cell);
        IEnumerable<int> Clicks(Island.Move trade) => Enumerable.Range(0, Goods).SelectMany(k =>
            Enumerable.Repeat(Click(at.GoodCell(player, k)), Decode(trade.A)[k]).Concat(Enumerable.Repeat(Click(at.BankCells + k), Decode(trade.B)[k])));
        return m.Kind switch
        {
            Kind.Camp or Kind.Town => Click(m.A),
            Kind.Road => Click(at.EdgeCell(m.A)),
            Kind.Move => Click(at.LandCells + m.A),
            Kind.Rob => Click(at.InfoCell((Player)(m.A + 1), 0)),
            Kind.Drop => Click(at.GoodCell(player, m.A)),
            Kind.Take => Click(at.BankCells + m.A),
            Kind.Roll => Encode(RollFrom, 0),
            Kind.Buy => Encode(BuyFrom, 0),
            Kind.Play => Encode(CardFrom + m.A, 0),
            Kind.Accept => Encode(AcceptFrom, 0),
            Kind.Refuse => Encode(RefuseFrom, 0),
            Kind.More => Encode(MoreFrom, 0),
            Kind.Bank => Plan(board, player, [Click(at.GoodCell(player, m.A)), Click(at.BankCells + m.B), Encode(BankFrom, 0)]),
            Kind.Compose => Encode(ComposeFrom, 0),
            Kind.Swap => Plan(board, player, [.. Clicks(m), Encode(OfferFrom, 0)]),
            Kind.Leave => Plan(board, player, [.. Clicks(m), Encode(LeaveFrom, 0)]),
            Kind.TakeUp => Encode(TakeUpFrom, m.A),
            Kind.Propose => Plan(board, player, [.. Clicks(m), Encode(ProposeFrom, 0)]),
            Kind.Offer => Plan(board, player, [.. Enumerable.Repeat(Click(at.GoodCell(player, m.A)), m.Many), Click(at.BankCells + m.B), Encode(OfferFrom, 0)]),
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
        var (basket, wish) = Basket(board);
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
            Phase.Answer => $"{name((Player)(g.Turn + 1))} offers {Some(g.Gives)} for {Some(g.Wants)}. Will you trade?",
            Phase.Counter => $"{name((Player)(g.Asked + 1))} would trade {Some(g.Wants)} for {Some(g.Gives)}. Will you?",
            Phase.Compose => $"{(basket.Sum() + wish.Sum() > 0 ? $"You give {Some(basket)} and get {Some(wish)}." : $"What would you trade with {name((Player)(g.Turn + 1))}?")} Click your goods to give them, and goods in the bank to ask {name((Player)(g.Turn + 1))} for them.",
            Phase.Build => "Between turns you may build or buy a card, if you like. No trading, and no fortune cards.",
            Phase.Main when basket.Sum() + wish.Sum() > 0 => $"You give {Some(basket)} and want {Some(wish)}. Each click adds one. Click your goods to give them, and goods in the bank to ask for them.",
            Phase.Main when give >= 0 && want < 0 => $"Giving {Some(many, give)}. Click it again to give more, and click the good you want at the top.",
            Phase.Main when give >= 0 => $"{Some(many, give)} for {Some(1, want)}: from the bank or from the others?",
            Phase.Main => "Build on the ringed places, click one of your goods to trade it, or end your turn." + OpenOffers(g, name),
            _ => null
        };
    }

    /// <summary>The offers the others left open, whether or not the player to act can take them.</summary>
    private static string OpenOffers(Island g, Func<Player, string> name) => string.Concat(Enumerable.Range(0, g.N).Where(q => q != g.Turn && g.StandGives[q].Sum() > 0)
        .Select(q => $" {name((Player)(q + 1))}’s open offer: {Some(g.StandGives[q])} for {Some(g.StandWants[q])}."));

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom && from < DealFrom + Seeds) return "The island laid out";
        var g = Read(before);
        var at = Of(before);
        var (give, many, want) = Trade(before);
        var (basket, wish) = Basket(before);
        switch (from)
        {
            case RollFrom: return $"Rolls {after.GetCount(at.DiceCells) + after.GetCount(at.DiceCells + 1)}";
            case EndFrom: return g.Now == Phase.Build ? "Has built" : "Ends the turn";
            case BuyFrom: return "Buys a fortune card";
            case BackFrom: return "No trade";
            case AcceptFrom: return $"Trades {Some(g.Wants)} for {Some(g.Gives)}";
            case InviteFrom: return "Asks for offers";
            case ComposeFrom: return "Has another idea";
            case ProposeFrom: return $"Would give {Some(basket)} for {Some(wish)}";
            case LeaveFrom: return $"Leaves an offer open: {Some(basket)} for {Some(wish)}";
            case WithdrawFrom: return "Takes back the open offer";
            case TakeUpFrom: return $"Takes {SeatName(to)}’s open offer: {Some(g.StandWants[to])} for {Some(g.StandGives[to])}";
            case BankFrom when ForBank(g, basket, wish) is var (gives, gets): return $"Bank: {Some(g.Rate(g.Turn, gives), gives)} for {Some(1, gets)}";
            case OfferFrom when g.Open: return $"Offers {Some(basket)} for {Some(wish)}";
            case RefuseFrom: return g.Now == Phase.Compose ? "Makes no offer" : "Doesn't trade";
            case MoreFrom: return $"Wants {Some(g.OfferMany + 1, g.OfferGive)} for {Some(1, g.OfferWant)}";
            case BankFrom: return $"Bank: {Some(g.Rate(g.Turn, give), give)} for {Some(1, want)}";
            case OfferFrom: return $"Offers {Some(many, give)} for {Some(1, want)}";
            case >= CardFrom: return $"Plays {CardNames[from - CardFrom]}";
        }
        if (g.Now is Phase.Main or Phase.Compose && to >= at.BankCells && to != at.PackCell && to % at.Size < 13) return "Thinks of a trade";
        var m = Clicked(g, at, to, mover);
        return m.Kind switch
        {
            Kind.Camp => "Builds a camp", Kind.Town => "Builds a town", Kind.Road => "Builds a road", Kind.Buy => "Buys a fortune card", Kind.Move => $"Sends the smuggler to the {LandNames[g.Terrain[m.A]].ToLowerInvariant()}",
            Kind.Rob => "Takes a card", Kind.Drop => $"Gives up {Some(1, m.A)}", Kind.Play => $"Plays {CardNames[m.A]}", Kind.Take => g.Now == Phase.Levy ? $"Takes everyone's {GoodNames[m.A]}" : $"Takes {Some(1, m.A)}", _ => null
        };
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => size;
    public override int Rows(int size) => Of(size).State / size;
    public override bool HidesInformation => true;
    public override bool IsPrivate(int cell, PieceType piece) => piece == PieceType.Pawn;
    public override bool IsSecret(int cell) => cell is >= Deck and <= LastSecret;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("⛺", true);

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        var at = Of(size);
        if (cell < at.Map.Corners) return $"Corner {cell + 1}{(owner == Player.None ? "" : piece == PieceType.King ? ", town" : ", camp")}";
        if (cell >= at.EdgeCells && cell < at.EdgeCells + at.Map.Edges) return $"Edge {cell - at.EdgeCells + 1}{(owner == Player.None ? "" : ", road")}";
        if (piece == PieceType.None) return "";
        int col = cell % size;
        if (IsLand(at, cell)) return (count - 1) % 20 is var n && n == 0 ? "Marsh, gives nothing" : $"{LandNames[(count - 1) / 20]}, {n}";
        if (cell / size == at.BankCells / size) return col switch { < 5 => $"Bank: {count} {GoodNames[col]}", 5 => $"Fortune cards, {count} left", < 8 => $"Die: {count}", _ => count == 6 ? "Harbour, three for one" : $"Harbour, two {GoodNames[count - 1]} for one" };
        if (!visible) return "Hidden";
        return col switch { < 5 => Some(count, col), 5 => Counted.Of(count, "card"), 6 => Counted.Of(count, "point"), 7 => $"{Counted.Of(count, "road")} left", 8 => $"{Counted.Of(count, "camp")} left", 9 => $"{Counted.Of(count, "town")} left", 10 => $"{Counted.Of(count, "watchman", "watchmen")} played", 11 => $"Longest road {count}", 12 => Counted.Of(count, "fortune card"), _ => $"{CardNames[col - 13]}: {count}" };
    }

    private static bool IsLand(Layout at, int cell) => cell >= at.LandCells && cell < at.LandCells + at.Map.Lands;

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        var at = Of(size);
        if (cell < at.Map.Corners || cell >= at.EdgeCells && cell < at.EdgeCells + at.Map.Edges) return owner == Player.None ? ("·", "look-tile") : (piece == PieceType.King ? "🏠" : piece == PieceType.Rook ? "⛺" : "▬", LookOf(owner));
        if (piece == PieceType.None) return ("", "look-off");
        if (IsLand(at, cell)) return ($"{LandNames[(count - 1) / 20][..2]}{(count - 1) % 20}", "look-tile");
        return !visible ? ("?", LookOf(owner)) : ($"{count}", LookOf(owner));
    }
}
