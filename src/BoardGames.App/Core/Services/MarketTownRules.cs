using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using static BoardGames.App.Core.Services.TownDeck;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Market Town: everyone starts with the same poor pack of cards and buys better ones for it, for 2 to 4, in the
/// manner of Dominion. The game itself is in <see cref="TownDeck"/>; this keeps it on the grid and turns clicks into plays.
/// <para>
/// 40×40 grid. Rows 0 to 3: the hands, sorted. Rows 4 to 7, a player each: cards in the pack, in the discards, the
/// last discard, points, turns taken and the size of the hand (columns 0 to 5), then from column 10 the cards in play by kind (row 4
/// only). Row 8: how many are left in each of the market's seventeen piles. Row 9: the bookkeeping, and from column
/// 10 which kind each pile is. Rows 10 to
/// 21: the packs in order, three rows each, and rows 22 to 25 the discards by kind (all secret).
/// </para>
/// </summary>
public sealed class MarketTownRules(Random random) : TableGame(random)
{
    public MarketTownRules() : this(new Random()) { }

    public const int Size = 40, PlayedCells = 4 * Size + 10, PileCells = 8 * Size, State = 9 * Size, Packs = 10 * Size, PackRoom = 3 * Size, UsedCells = 22 * Size;
    private const int PhaseCell = State, ActorCell = State + 1, ActionsCell = State + 2, BuysCell = State + 3, CoinsCell = State + 4, CountCell = State + 5, TurnOfCell = State + 6, SeedCell = State + 7, KindCells = State + 10, Piles = 17, FirstKinds = 16;
    public const int DoneFrom = 10_000;

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] Variants = ["First market", "Another market each time", "Market with new cards"];
    private static readonly int[] FirstMarket = [Cart, Watchdog, Inn, Stall, Workshop, Schoolhouse, Bailiff, Carpenter, MarketHall, Academy];
    public static readonly string[] Names = ["", "Penny", "Florin", "Crown", "Cottage", "Manor", "Castle", "Rumour", "Bonfire", "Pedlar's Cart", "Watchdog", "Inn", "Stall", "Workshop", "Goldsmith", "Schoolhouse", "Bailiff", "Carpenter",
        "Market Hall", "Academy", "Fair", "Town Council", "Gossip", "Mint", "Back Street", "Procession", "Village Green", "Landlady", "Storehouse", "Pickpocket"];

    public override GameType Type => GameType.MarketTown;
    protected override int GridSize => Size;

    public static int HandCell(Player p, int k) => ((int)p - 1) * Size + k;
    public static int InfoCell(Player p, int k) => ((int)p + 3) * Size + k;
    public static int KindAt(Board board, int pileCell) => board.GetCount(KindCells + pileCell - PileCells);
    public static int PileCell(Board board, int kind) => Enumerable.Range(PileCells, Piles).First(c => KindAt(board, c) == kind);

    // ── To and from the grid ────────────────────────────────────────

    public TownDeck Read(Board board)
    {
        var all = Everyone(board);
        var (supply, sold) = (new int[Kinds + 1], new bool[Kinds + 1]);
        for (int j = 0; j < Piles; j++) if (board.GetCount(KindCells + j) is var kind and > 0) (supply[kind], sold[kind]) = (board.GetCount(PileCells + j), true);
        return new TownDeck
        {
            N = all.Count, Turn = board.GetCount(TurnOfCell), Actor = board.GetCount(ActorCell), Actions = board.GetCount(ActionsCell), Buys = board.GetCount(BuysCell), Coins = board.GetCount(CoinsCell),
            Count = board.GetCount(CountCell), Now = (Phase)board.GetCount(PhaseCell), Supply = supply, Sold = sold, Played = Row(board, PlayedCells),
            Hand = [.. all.Select(p =>
            {
                var hand = new int[Kinds + 1];
                for (int k = 0; k < MostInHand; k++) if (board.GetCount(HandCell(p, k)) is var c and > 0) hand[c]++;
                return hand;
            })],
            Used = [.. all.Select(p => Row(board, UsedCells + ((int)p - 1) * Size))],
            Pack = [.. all.Select(p => Enumerable.Range(0, board.GetCount(InfoCell(p, 0))).Select(k => board.GetCount(Packs + ((int)p - 1) * PackRoom + k)).ToList())],
            TopOf = [.. all.Select(p => board.GetCount(InfoCell(p, 2)))], Turns = [.. all.Select(p => board.GetCount(InfoCell(p, 4)))]
        };
    }

    private static int[] Row(Board board, int first) => [.. Enumerable.Range(0, Kinds + 1).Select(k => k == 0 ? 0 : board.GetCount(first + k))];

    private static void Lay(Board board, int cell, Player owner, int count, PieceType piece)
    {
        if (count > 0 && board.GetCount(cell) == count && board[cell] == owner && board.GetPiece(cell) == piece) return;
        board.UndoMove(cell);
        if (count > 0) Set(board, cell, owner, piece, count);
    }

    private void Write(Board board, TownDeck d)
    {
        for (int k = 1, pile = 0; k <= Kinds; k++)
        {
            if (d.Sold[k])
            {
                Set(board, PileCells + pile, Player.None, PieceType.Rook, d.Supply[k]);
                board.SetCount(KindCells + pile++, k);
            }
            Lay(board, PlayedCells + k, Player.None, d.Played[k], PieceType.Queen);
        }
        foreach (var p in Everyone(board))
        {
            int i = (int)p - 1;
            var cards = Enumerable.Range(1, Kinds).SelectMany(k => Enumerable.Repeat(k, d.Hand[i][k])).ToList();
            for (int k = 0; k < MostInHand; k++) Lay(board, HandCell(p, k), p, k < cards.Count ? cards[k] : 0, PieceType.Pawn);
            for (int k = 0; k < PackRoom; k++) board.SetCount(Packs + i * PackRoom + k, k < d.Pack[i].Count ? d.Pack[i][k] : 0);
            for (int k = 1; k <= Kinds; k++) board.SetCount(UsedCells + i * Size + k, d.Used[i][k]);
            int[] info = [d.Pack[i].Count, d.Used[i].Sum(), d.TopOf[i], Math.Max(0, d.Score(i)), d.Turns[i], cards.Count];
            for (int k = 0; k < info.Length; k++) Set(board, InfoCell(p, k), p, k == 3 ? PieceType.King : PieceType.Mark, info[k]);
        }
        foreach (var (cell, value) in new[] { (PhaseCell, (int)d.Now), (ActorCell, d.Actor), (ActionsCell, d.Actions), (BuysCell, d.Buys), (CoinsCell, d.Coins), (CountCell, d.Count), (TurnOfCell, d.Turn) }) board.SetCount(cell, value);
        SetTurn(board, (Player)(d.ToAct + 1));
        if (d.Now == Phase.Over) Finish(board);
    }

    // ── The deal and the moves ──────────────────────────────────────

    protected override string DealLabel => "Open the market";

    protected override void LayOut(Board board)
    {
        foreach (var p in Everyone(board)) Set(board, InfoCell(p, 3), p, PieceType.King, 0);
    }

    protected override void Deal(Board board, Random rng)
    {
        var market = board.Variant switch { 0 => FirstMarket, 1 => [.. Shuffled(FirstKinds, rng).Take(10).Select(i => Bonfire + i)], _ => WithNewCards(rng) };
        board.SetCount(SeedCell, 1 + rng.Next(1_000_000_000));
        Write(board, TownDeck.Deal(PlayersIn(board), market, rng));
    }

    /// <summary>Ten of all the action cards, at least three of them from the six that came later.</summary>
    private static int[] WithNewCards(Random rng)
    {
        var kinds = Shuffled(Kinds - Bonfire + 1, rng).Select(i => Bonfire + i).ToList();
        var some = kinds.Where(k => k >= BackStreet).Take(3).ToList();
        return [.. some, .. kinds.Except(some).Take(7)];
    }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        foreach (var m in Read(board).Options())
            if (m.Kind == Kind.Pile) into.Add((-1, PileCell(board, m.What)));
            else if (m.Kind == Kind.Card) for (int k = 0; k < MostInHand; k++) if (board.GetCount(HandCell(player, k)) == m.What) into.Add((-1, HandCell(player, k)));
    }

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        var d = Read(board);
        if (d.Options().All(m => m.Kind != Kind.Done)) yield break;
        yield return new GameAction(d.Now switch
        {
            Phase.Act => "No more actions: buy",
            Phase.Market => "End turn",
            Phase.Toss => d.Count == 0 ? "Discard nothing" : $"That's all: draw {d.Count}",
            Phase.Burn => d.Count == 0 ? "Burn nothing" : "That's all",
            _ => "Leave them"
        }, DoneFrom, 0, Primary: d.Now != Phase.Act);
    }

    protected override void Play(Board board, int from, int to, Player player)
    {
        // Shuffling goes by a hidden number that moves on with every click, so that a game replays the same way.
        int seed = board.GetCount(SeedCell);
        board.SetCount(SeedCell, (int)(seed * 48271L % 2147483647));
        var d = Read(board);
        d.Do(from == DoneFrom ? new(Kind.Done) : to >= PileCells ? new(Kind.Pile, KindAt(board, to)) : new(Kind.Card, board.GetCount(to)), new Random(seed));
        Write(board, d);
    }

    /// <summary>Points can't be kept below nothing on the grid, so the true count is worked out from the cards.</summary>
    public override int ScoreOf(Board board, Player player) => !IsValidBoard(board) || StageOf(board) == Stage.Undealt ? 0 : Read(board).Score((int)player - 1);
    /// <summary>With equal points, whoever has had fewer turns wins.</summary>
    protected override int TieBreak(Board board, Player player) => -board.GetCount(InfoCell(player, 4));

    // ── The computer ────────────────────────────────────────────────

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        var d = Read(board);
        var move = difficulty switch
        {
            Difficulty.Easy => d.Sensible(Random, 6),
            Difficulty.Hard when d.Now is Phase.Market or Phase.Gain => PlayedOut(d, (int)player - 1),
            _ => d.Sensible(Random, 0.8)
        };
        return move.Kind switch
        {
            Kind.Done => Encode(DoneFrom, 0),
            Kind.Pile => Encode(-1, PileCell(board, move.What)),
            _ => Encode(-1, Enumerable.Range(0, MostInHand).Select(k => HandCell(player, k)).First(c => board.GetCount(c) == move.What))
        };
    }

    /// <summary>Hard: plays each thing worth buying on for some rounds many times, the packs shuffled anew each time, and sees who is ahead.</summary>
    private Move PlayedOut(TownDeck now, int me)
    {
        var options = now.Options().Where(m => m.What is not (Penny or Rumour) || now.Now == Phase.Gain).OrderByDescending(m => m.Kind == Kind.Done ? 0 : now.Wish(me, m.What)).Take(8).ToList();
        if (options.Count == 1) return options[0];
        var total = new double[options.Count];
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int round = 0; round < 250 && (round < 10 || clock.ElapsedMilliseconds < 600); round++)
        {
            var guess = now.Guessed(me, Random);
            int luck = Random.Next();
            for (int i = 0; i < options.Count; i++)
            {
                var d = guess.Copy();
                var rng = new Random(luck);
                d.Do(options[i], rng);
                for (int k = 0; k < 2500 && d.Now != Phase.Over; k++) d.Do(d.Sensible(rng, 0.8), rng);
                int mine = d.Score(me), best = Enumerable.Range(0, d.N).Where(q => q != me).Max(d.Score);
                bool ahead = mine > best || mine == best && d.Turns[me] < d.Turns.Max();
                total[i] += (ahead ? 20 : 0) + Math.Clamp(mine - best, -25, 25) * 0.5;
            }
        }
        return options[Array.IndexOf(total, total.Max())];
    }

    // ── Words ───────────────────────────────────────────────────────

    private static string Some(int n, string one) => $"{n} {one}{(n == 1 ? "" : "s")}";

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        var d = Read(board);
        return d.Now switch
        {
            Phase.Act => $"Click an action card to play it ({Some(d.Actions, "action")} left), or go on to buying.",
            Phase.Market => $"You have {Some(d.Coins, "coin")} and {Some(d.Buys, "buy")}: click what you want in the market.",
            Phase.Toss => "Click the cards you want to discard. You draw as many.",
            Phase.Burn => $"Click up to {Some(4 - d.Count, d.Count == 0 ? "card" : "more card")} to be rid of for good.",
            Phase.Rebuild => "Click the card to be rebuilt. You lose it, and take one that costs up to 2 more.",
            Phase.Gain => $"Take a card that costs up to {d.Count} from the market. It is free.",
            Phase.Recoin => "Click a penny to make it a florin, or a florin to make it a crown.",
            Phase.Hand => $"{name((Player)(d.Turn + 1))} sends the bailiff. Discard down to three cards.",
            Phase.Drop => $"Discard {Counted.Of(d.Count, "more card")} from your hand.",
            _ => null
        };
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom && from < DealFrom + Seeds) return "Opens the market";
        var d = Read(before);
        if (from == DoneFrom) return d.Now switch { Phase.Act => "Goes to buy", Phase.Market => "Ends the turn", Phase.Toss => $"Draws {d.Count}", Phase.Burn => $"Burnt {d.Count}", _ => "Leaves it" };
        string card = to >= PileCells ? Names[KindAt(before, to)] : Names[before.GetCount(to)];
        return d.Now switch
        {
            Phase.Act => $"Plays {card}", Phase.Market => $"Buys {card}", Phase.Gain => $"Gains {card}", Phase.Burn => $"Burns {card}", Phase.Rebuild => $"Rebuilds {card}", Phase.Recoin => $"Recoins {card}",
            _ => "Discards a card"
        };
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => Size;
    public override int Rows(int size) => 9;
    public override bool HidesInformation => true;
    public override bool IsPrivate(int cell, PieceType piece) => cell < 4 * Size && piece == PieceType.Pawn;
    public override bool IsSecret(int cell) => cell >= Packs && cell < UsedCells + 4 * Size || cell == SeedCell;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("🏘️", false);

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (piece == PieceType.None) return "";
        int row = cell / Size, col = cell % Size;
        if (row < 4) return !visible ? "A hidden card" : count > 0 ? $"In hand: {Names[count]}" : "";
        if (row == 8) return $"{count} left in this pile";
        if (row == 4 && col >= 10) return $"In play: {count} {Names[col - 10]}";
        return col switch { 0 => $"{Counted.Of(count, "card")} in the pack", 1 => Counted.Of(count, "discard"), 2 => count > 0 ? $"Last discard: {Names[count]}" : "", 3 => Counted.Of(count, "point"), 4 => $"{Some(count, "turn")} taken", _ => $"{count} in hand" };
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible) =>
        piece == PieceType.None ? ("", "look-off") : !visible ? ("?", LookOf(owner)) : cell < 4 * Size && count > 0 ? (Names[count][..1], LookOf(owner)) : ($"{count}", LookOf(owner));
}
