using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Hanahuda, as played in Palau with the flower cards: take cards by month and score the sets (yaks) they make.
/// For 2 or 3, or for 4 as partners sitting opposite, whose cards count together. The cards are Koi-Koi's
/// (<see cref="KoiKoiRules.CardTable"/>), but sorted into other kinds and other sets.
/// </summary>
public sealed class HanahudaRules(Random random) : TableGame(random)
{
    public HanahudaRules() : this(new Random()) { }

    public const int Size = 16, Cards = 48, HandSlots = 10, FieldSlots = 24;
    public const int FieldStart = 48, TakenStart = 96, StateStart = 144, PackStart = 176;
    /// <summary>What everyone sees. The totals and the last round's points have a cell for each player, and partners' cells say the same.</summary>
    public const int Totals = StateStart, RoundNumber = StateStart + 4, TurnCard = StateStart + 5, PackCount = StateStart + 6, Awaited = StateStart + 7,
        Starter = StateStart + 8, LastPoints = StateStart + 9, Asked = StateStart + 13;

    public const int AwaitHand = 0, AwaitTurnChoice = 1, AwaitEnd = 2, AwaitNext = 3;
    public const int EndFrom = 2000, PlayOnFrom = 2001, NextFrom = 10_000;

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] Variants = ["First to 2,000", "First to 1,000", "First to 5,000"];
    public static readonly int[] Targets = [2000, 1000, 5000];

    public override GameType Type => GameType.Hanahuda;
    protected override int GridSize => Size;

    // ── The cards and the sets. A group of cards is a mask, card 1 in its lowest bit ────

    public static readonly int[] Fifties = [1, 5, 9, 29, 41, 45], Ribbons = [2, 6, 10, 14, 18, 22, 26, 34, 38, 43], Tens = [13, 17, 21, 25, 30, 33, 37, 42, 46];
    public const int Arasi = 1000, Nanatang = 700;

    private static ulong Bit(int card) => 1UL << (card - 1);
    private static ulong MaskOf(IEnumerable<int> cards) => cards.Aggregate(0UL, (m, c) => m | Bit(c));
    private static readonly ulong FiftyMask = MaskOf(Fifties), RibbonMask = MaskOf(Ribbons), TenMask = MaskOf(Tens);
    private static readonly ulong ChumeMask = MaskOf([1, 5, 9]);

    /// <summary>The sets that always count.</summary>
    private static readonly (string Name, ulong Mask, int Points)[] Plain =
    [
        ("Ksaiak", MaskOf([14, 18, 26]), 100), ("Chauotang", MaskOf([22, 34, 38]), 150), ("Kodangko", MaskOf([2, 6, 10]), 150),
        ("Nisoro", MaskOf([41, 42, 43]), 200), ("Inoskasio", MaskOf([21, 25, 37]), 300),
    ];
    private static readonly ulong[] IppaiMasks = [MaskOf([9, 33]), MaskOf([29, 33])];

    /// <summary>Each of these holds the one after it: only the best counts.</summary>
    private static readonly (string Name, ulong Mask, int Points)[] Ladder =
    [
        ("Arasi", FiftyMask, Arasi), ("Kokok", MaskOf([1, 9, 29, 41, 45]), 700), ("Skok", MaskOf([1, 9, 29, 45]), 500), ("Mats kiri bo", MaskOf([1, 29, 45]), 300),
    ];

    private static bool Has(ulong cards, ulong set) => (cards & set) == set;

    public static IReadOnlyList<(string Name, int Points)> SetsIn(IEnumerable<int> cards) => SetsIn(MaskOf(cards));

    private static List<(string Name, int Points)> SetsIn(ulong cards)
    {
        var found = new List<(string, int)>();
        int ippai = IppaiMasks.Count(m => Has(cards, m));
        if (ippai > 0) found.Add(ippai == 2 ? ("Teppo", 300) : ("Ippai", 150));
        foreach (var (name, mask, points) in Plain) if (Has(cards, mask)) found.Add((name, points));
        if (Has(cards, ChumeMask) && !Has(cards, FiftyMask)) found.Add(("Chume mats sakura", 300));
        foreach (var (name, mask, points) in Ladder) if (Has(cards, mask)) { found.Add((name, points)); break; }
        if (BitOperations.PopCount(cards & RibbonMask) >= 7) found.Add(("Nanatang", Nanatang));
        if (Has(cards, TenMask)) found.Add(("Toiak", 10_000));
        return found;
    }

    private static int Worth(ulong cards) => SetsIn(cards).Sum(s => s.Points);

    // ── The table ───────────────────────────────────────────────────

    public static int HandCell(Player p, int slot) => ((int)p - 1) * HandSlots + slot;
    public static int FieldCell(int slot) => FieldStart + slot;
    public static int TakenCell(int card) => TakenStart + card - 1;
    private static int Seat(Player p) => (int)p - 1;

    /// <summary>The cards each player gets, and the field too: ten, nine with three players, eight with four.</summary>
    public static int DealtTo(int players) => 12 - players;

    /// <summary>Partners sit opposite when four play; otherwise everyone is a side.</summary>
    public static int SideOf(Board board, Player p) => board.Players == 4 ? Seat(p) % 2 : Seat(p);

    private static IEnumerable<int> Hand(Board board, Player p) => Enumerable.Range(HandCell(p, 0), HandSlots).Select(board.GetCount).Where(c => c != 0);

    private static ulong Taken(Board board, int side)
    {
        ulong mask = 0;
        for (int c = 1; c <= Cards; c++) if (board[TakenCell(c)] is var p && p != Player.None && SideOf(board, p) == side) mask |= Bit(c);
        return mask;
    }

    /// <summary>The cards a player's side has taken.</summary>
    public static IReadOnlyList<int> SideCards(Board board, Player p) => [.. Enumerable.Range(1, Cards).Where(c => (Taken(board, SideOf(board, p)) & Bit(c)) != 0)];

    public static IReadOnlyList<int> Matches(Board board, int card) => KoiKoiRules.Matches(board, card, FieldStart, FieldSlots);

    protected override void LayOut(Board board)
    {
        foreach (var p in Everyone(board))
        {
            Set(board, Totals + Seat(p), p, PieceType.Mark, 0);
            Set(board, LastPoints + Seat(p), p, PieceType.Mark, 0);
        }
        foreach (int shown in new[] { RoundNumber, TurnCard, PackCount }) Set(board, shown, Player.None, PieceType.Mark, 0);
        board.SetCount(Starter, (int)Player.X);
    }

    // Original deal moves use 100000..189999. Keep those rounds on the old path.
    public const int Cut = DealFrom + Seeds, NoCut = Cut + 10_000, Order = 2010, Keep = 2020, Trade = 2030;
    public const int AwaitOrder = 4, AwaitTrade = 5;
    // 0 legacy, 1 ordinary deal, 2 cut (the starter knows the last card).
    private const int Modern = Asked + 4;

    protected override bool IsDeal(int from) => base.IsDeal(from) || from is >= Cut and < NoCut + 10_000;
    protected override string DealHint => "Cut the pack to see the last card and choose the order of the deal";
    protected override int DealMove() => NoCut + Random.Next(10_000);
    protected override IReadOnlyList<GameAction> DealActions(Board board) =>
    [
        new("Shuffle and deal", DealMove(), TurnCellOf(board), Primary: true),
        new("Cut the pack first", Cut + Random.Next(10_000), TurnCellOf(board)),
    ];

    protected override void StartDeal(Board board, int from)
    {
        if (from < Cut) { base.StartDeal(board, from); return; }
        board.SetCount(Modern, from < NoCut ? 2 : 1);
        if (from >= NoCut)
        {
            Deal(board, new Random(from - NoCut));
            OfferTrade(board, (Player)board.GetCount(Starter));
            return;
        }

        // Lift five. Reject shuffles with a complete field month in any order
        // before showing the cutter a card, so no later reshuffle can change it.
        var rng = new Random(from - Cut);
        int each = DealtTo(PlayersIn(board));
        int[] cards;
        do
        {
            var pack = Shuffled(Cards, rng);
            cards = [.. pack.Skip(5).Concat(pack.Take(5)).Select(i => i + 1)];
        } while (Enumerable.Range(0, 3).Any(order => InOrder(cards, each, order).Take(each)
            .GroupBy(KoiKoiRules.MonthOf).Any(g => g.Count() == 4)));
        for (int k = 0; k < Cards; k++) Set(board, PackStart + k, Player.None, PieceType.Pawn, cards[k]);
        board.SetCount(PackCount, Cards);
        board.SetCount(Awaited, AwaitOrder);
    }

    // Return field, starter, then the other hands and stock in sequence.
    private static IEnumerable<int> InOrder(int[] cards, int n, int order)
    {
        if (order == 1) return cards;
        if (order == 0) return cards[n..(2 * n)].Concat(cards[..n]).Concat(cards[(2 * n)..]);
        int half = n / 2;
        return cards[half..(2 * half)].Concat(cards[(n + half)..(2 * n)])
            .Concat(cards[..half]).Concat(cards[(2 * half)..(n + half)]).Concat(cards[(2 * n)..]);
    }

    protected override void Deal(Board board, Random rng)
    {
        int each = DealtTo(PlayersIn(board));
        int[] cards;
        do cards = [.. Shuffled(Cards, rng).Select(i => i + 1)];
        while (cards.Take(each).GroupBy(KoiKoiRules.MonthOf).Any(m => m.Count() == 4));

        Distribute(board, cards, false);
    }

    private void Distribute(Board board, IEnumerable<int> cards, bool cut)
    {
        int each = DealtTo(PlayersIn(board));
        var left = new Queue<int>(cards);
        for (int i = 0; i < Cards; i++) board.UndoMove(PackStart + i);
        for (int i = 0; i < StateStart; i++) board.UndoMove(i);
        foreach (var p in Everyone(board)) board.SetCount(Asked + Seat(p), 0);
        board.SetCount(RoundNumber, board.GetCount(RoundNumber) + 1);
        board.SetCount(TurnCard, 0);
        board.SetCount(Awaited, AwaitHand);

        for (int k = 0; k < each; k++) Set(board, FieldCell(k), Player.None, PieceType.Pawn, left.Dequeue());
        var starter = (Player)board.GetCount(Starter);
        var recipient = cut ? starter : Player.X;
        for (int i = 0; i < PlayersIn(board); i++, recipient = After(board, recipient))
            for (int k = 0; k < each; k++) Set(board, HandCell(recipient, k), recipient, PieceType.Pawn, left.Dequeue());
        board.SetCount(PackCount, left.Count);
        for (int k = 0; left.Count > 0; k++) Set(board, PackStart + k, Player.None, PieceType.Pawn, left.Dequeue());
        SetTurn(board, (Player)board.GetCount(Starter));
    }

    private static IEnumerable<int> TradeSlots(Board board, Player player) =>
        Enumerable.Range(0, HandSlots).Where(k => board.GetCount(HandCell(player, k)) != 0)
            .GroupBy(k => KoiKoiRules.MonthOf(board.GetCount(HandCell(player, k))))
            .Where(group => group.Count() == 3).SelectMany(group => group);

    private void OfferTrade(Board board, Player player)
    {
        var starter = (Player)board.GetCount(Starter);
        do
        {
            if (TradeSlots(board, player).Any())
            {
                board.SetCount(Awaited, AwaitTrade);
                SetTurn(board, player);
                return;
            }
            player = After(board, player);
        } while (player != starter);
        board.SetCount(Awaited, AwaitHand);
        SetTurn(board, starter);
    }

    // ── A turn ──────────────────────────────────────────────────────

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        if (board.GetCount(Awaited) == AwaitTurnChoice)
        {
            foreach (int c in Matches(board, board.GetCount(TurnCard))) into.Add((-1, c));
            return;
        }
        if (board.GetCount(Awaited) != AwaitHand) return;
        for (int k = 0; k < HandSlots; k++)
        {
            int from = HandCell(player, k), card = board.GetCount(from);
            if (card == 0) continue;
            var matches = Matches(board, card);
            if (matches.Count == 0) into.Add((from, FirstGap(board)));
            foreach (int c in matches) into.Add((from, c));
        }
    }

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        if (board.GetCount(Awaited) == AwaitOrder)
        {
            yield return new("Me first", Order, TurnCellOf(board), Primary: true);
            yield return new("Field first", Order + 1, TurnCellOf(board));
            yield return new("Half each", Order + 2, TurnCellOf(board));
        }
        if (board.GetCount(Awaited) == AwaitTrade)
        {
            yield return new("Keep my hand", Keep, TurnCellOf(board), Primary: true);
            foreach (int k in TradeSlots(board, player))
                yield return new($"Trade {KoiKoiRules.CardName(board.GetCount(HandCell(player, k)))}", Trade + k, TurnCellOf(board));
        }
        if (board.GetCount(Awaited) == AwaitEnd)
        {
            yield return new GameAction($"End the round and score {EndingPoints(board, player):N0}", EndFrom, TurnCellOf(board), Primary: true);
            yield return new GameAction("Play on", PlayOnFrom, TurnCellOf(board));
        }
        if (board.GetCount(Awaited) == AwaitNext && StageOf(board) != Stage.Over)
        {
            if (board.GetCount(Modern) != 0)
                foreach (var action in DealActions(board)) yield return action;
            else yield return new GameAction("Deal the next round", NextFrom + Random.Next(80_000), 0, Primary: true);
        }
    }

    protected override bool AllowsHidden(Board board, Player player, int from, int to) =>
        board.GetCount(Awaited) == AwaitNext && StageOf(board) != Stage.Over &&
        (board.GetCount(Modern) != 0 ? to == TurnCellOf(board) && from >= Cut && IsDeal(from)
            : to == 0 && from >= NextFrom && from < NextFrom + 80_000);

    /// <summary>What a side may end the round for: Arasi, or seven ribbons. 0 without either.</summary>
    private static int EndingPoints(Board board, Player p)
    {
        ulong cards = Taken(board, SideOf(board, p));
        return Has(cards, FiftyMask) ? Arasi : BitOperations.PopCount(cards & RibbonMask) >= 7 ? Nanatang : 0;
    }

    /// <summary>What a card takes from the field: the one chosen of two, or all of one or three.</summary>
    private static IReadOnlyList<int> Taking(Board board, int card, int chosen) => Matches(board, card) is var m && m.Count == 2 ? [chosen] : m;

    /// <summary>A card takes its match from the field, or joins it when there is none.</summary>
    private static void PutDown(Board board, Player p, int card, int chosen)
    {
        var taking = Taking(board, card, chosen);
        if (taking.Count == 0) { Set(board, FirstGap(board), Player.None, PieceType.Pawn, card); return; }
        foreach (int cell in taking)
        {
            int taken = board.GetCount(cell);
            board.UndoMove(cell);
            Set(board, TakenCell(taken), p, PieceType.Pawn, taken);
        }
        Set(board, TakenCell(card), p, PieceType.Pawn, card);
    }

    /// <summary>There always is one: only a month missing from the field joins it, and ten cards show at least four months, so it never holds more than 18.</summary>
    private static int FirstGap(Board board) => Enumerable.Range(FieldStart, FieldSlots).First(c => board.GetCount(c) == 0);

    /// <summary>Turns the pack's top card over and puts it down; false if the player must choose what it takes first. The pack runs out before the hands do.</summary>
    private static bool TurnOver(Board board, Player p)
    {
        int count = board.GetCount(PackCount), card = board.GetCount(PackStart);
        if (count == 0) return true;
        for (int k = 0; k < count - 1; k++) board.SetCount(PackStart + k, board.GetCount(PackStart + k + 1));
        board.UndoMove(PackStart + count - 1);
        board.SetCount(PackCount, count - 1);
        if (Matches(board, card).Count != 2) { PutDown(board, p, card, -1); return true; }
        board.SetCount(TurnCard, card);
        board.SetCount(Awaited, AwaitTurnChoice);
        return false;
    }

    protected override void Play(Board board, int from, int to, Player player)
    {
        switch (board.GetCount(Awaited))
        {
            case AwaitOrder:
                int[] pack = [.. Enumerable.Range(PackStart, Cards).Select(board.GetCount)];
                Distribute(board, InOrder(pack, DealtTo(PlayersIn(board)), from - Order), true);
                OfferTrade(board, player);
                break;
            case AwaitTrade:
                if (from != Keep)
                {
                    int slot = HandCell(player, from - Trade), outgoing = board.GetCount(slot);
                    board.SetCount(slot, board.GetCount(PackStart));
                    int aboveBottom = PackStart + board.GetCount(PackCount) - 2;
                    for (int i = PackStart; i < aboveBottom; i++) board.SetCount(i, board.GetCount(i + 1));
                    board.SetCount(aboveBottom, outgoing);
                }
                var next = After(board, player);
                if ((int)next != board.GetCount(Starter)) OfferTrade(board, next);
                else { board.SetCount(Awaited, AwaitHand); SetTurn(board, next); }
                break;
            case AwaitNext:
                if (from >= Cut) StartDeal(board, from);
                else Deal(board, new Random(from - NextFrom));
                break;
            case AwaitTurnChoice:
                PutDown(board, player, board.GetCount(TurnCard), to);
                AfterTurn(board, player);
                break;
            case AwaitEnd when from == EndFrom:
                int points = EndingPoints(board, player), side = SideOf(board, player);
                EndRound(board, s => s == side ? points : 0);
                break;
            case AwaitEnd:
                board.SetCount(Awaited, AwaitHand);
                SetTurn(board, After(board, player));
                break;
            default:
                int card = board.GetCount(from);
                board.UndoMove(from);
                PutDown(board, player, card, to);
                if (TurnOver(board, player)) AfterTurn(board, player);
                break;
        }
    }

    private void AfterTurn(Board board, Player player)
    {
        board.SetCount(Awaited, AwaitHand);
        board.SetCount(TurnCard, 0);
        int asked = Asked + SideOf(board, player), points = EndingPoints(board, player);
        if (Everyone(board).All(p => !Hand(board, p).Any())) EndRound(board, side => Worth(Taken(board, side)));
        else if (points > board.GetCount(asked))
        {
            // Asked once for each: after playing on with seven ribbons, only Arasi asks again.
            board.SetCount(asked, points);
            board.SetCount(Awaited, AwaitEnd);
        }
        else SetTurn(board, After(board, player));
    }

    private void EndRound(Board board, Func<int, int> pointsOfSide)
    {
        var everyone = Everyone(board);
        foreach (var p in everyone)
        {
            int points = pointsOfSide(SideOf(board, p));
            board.SetCount(LastPoints + Seat(p), points);
            board.SetCount(Totals + Seat(p), board.GetCount(Totals + Seat(p)) + points);
        }
        foreach (var p in everyone)
            for (int k = 0; k < HandSlots; k++)
                if (board.GetCount(HandCell(p, k)) is var card && card != 0) Set(board, HandCell(p, k), p, PieceType.Queen, card);

        // The side with the fewest points deals, and the player after the dealer starts. If level, the first of them from the last starter on deals.
        var dealer = everyone.MinBy(p => (board.GetCount(LastPoints + Seat(p)), (Seat(p) + 1 - board.GetCount(Starter) + everyone.Count) % everyone.Count));
        board.SetCount(Starter, (int)After(board, dealer));
        board.SetCount(Awaited, AwaitNext);
        SetTurn(board, After(board, dealer));

        int best = everyone.Max(p => ScoreOf(board, p));
        bool alone = everyone.Where(p => ScoreOf(board, p) == best).Select(p => SideOf(board, p)).Distinct().Count() == 1;
        if (best >= Targets[board.Variant] && alone) Finish(board);
    }

    public override int ScoreOf(Board board, Player player) => IsValidBoard(board) ? board.GetCount(Totals + Seat(player)) : 0;

    /// <summary>Partners win together, which is told as a win for the first of them, as in the other games for partners.</summary>
    public override GameResult CheckResult(Board board, Player playerToMove = Player.None) =>
        !IsValidBoard(board) || StageOf(board) != Stage.Over ? GameResult.InProgress : Winners(board)[0].WinFor();

    public override string? DescribeResult(Board board, Func<Player, string> name) =>
        !IsValidBoard(board) || StageOf(board) != Stage.Over ? null
        : board.Players != 4 ? base.DescribeResult(board, name)
        : $"{Partners(Winners(board)[0], name)} win. {Partners(Player.X, name)} {ScoreOf(board, Player.X)}, {Partners(Player.O, name)} {ScoreOf(board, Player.O)}.";

    private static string Partners(Player first, Func<Player, string> name) => $"{name(first)} and {name(first + 2)}";

    public override int HeuristicEvaluate(Board board, Player maximizer) => IsValidBoard(board) ? Lead(board, maximizer, p => ScoreOf(board, p)) : 0;

    /// <summary>How far a player's side is ahead of the best of the others.</summary>
    private int Lead(Board board, Player player, Func<Player, int> points) =>
        points(player) - Everyone(board).Where(p => SideOf(board, p) != SideOf(board, player)).Max(points);

    // ── The computer. It looks only at its own hand, the field, what was taken and how many cards the others hold ────

    // In paired trials Hard gained at two and three seats only.
    private static bool CutAndTrade(Board board, Difficulty level) =>
        level == Difficulty.Medium || level == Difficulty.Hard && board.Players != 4;

    protected override int ComputerDeal(Board board, Difficulty difficulty) =>
        CutAndTrade(board, difficulty) ? Cut + Random.Next(10_000) : DealMove();

    // Only the starter saw the bottom card, and only on a cut deal.
    internal static int KnownLast(Board board, Player player) =>
        board.GetCount(Modern) == 2 && board.GetCount(Starter) == (int)player && board.GetCount(PackCount) is > 0 and var n
            ? board.GetCount(PackStart + n - 1) : 0;

    private static int TradeChoice(Board board, Player player)
    {
        // Keep a guaranteed pair when the fourth is on the field. Otherwise
        // replace a spare plain, keeping both scoring cards if possible.
        foreach (int slot in TradeSlots(board, player))
        {
            int card = board.GetCount(HandCell(player, slot));
            if (KindOf(card) == "plain" && Matches(board, card).Count == 0) return Trade + slot;
        }
        return Keep;
    }

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        if (board.GetCount(Awaited) == AwaitOrder) return Encode(CutAndTrade(board, difficulty) ? Order + 1 : Order, TurnCellOf(board));
        if (board.GetCount(Awaited) == AwaitTrade) return Encode(CutAndTrade(board, difficulty) ? TradeChoice(board, player) : Keep, TurnCellOf(board));
        if (board.GetCount(Awaited) == AwaitNext && board.GetCount(Modern) != 0) return Encode(ComputerDeal(board, difficulty), TurnCellOf(board));
        if (board.GetCount(Awaited) == AwaitNext) return Encode(NextFrom + Random.Next(80_000), 0);
        var (from, to) = difficulty switch { Difficulty.Easy => ChooseEasy(board, player), Difficulty.Medium => ChooseMedium(board, player, remember: true), _ => ChooseHard(board, player) };
        return Encode(from, to);
    }

    private List<(int From, int To)> Options(Board board, Player p)
    {
        var moves = new List<(int From, int To)>();
        if (board.GetCount(Awaited) == AwaitEnd) moves.AddRange([(EndFrom, TurnCellOf(board)), (PlayOnFrom, TurnCellOf(board))]);
        else AddMoves(board, p, moves);
        return moves;
    }

    private (int From, int To) ChooseEasy(Board board, Player p)
    {
        var moves = Options(board, p);
        if (board.GetCount(Awaited) == AwaitEnd) return moves[0];
        var taking = moves.Where(m => board.GetCount(m.To) != 0).ToList();
        if (taking.Count != 0) moves = taking;
        return moves[Random.Next(moves.Count)];
    }

    /// <summary>The sets as steps towards them: the ladder's are what each adds to the one below.</summary>
    private static readonly (ulong Mask, int Points)[] Steps =
    [
        .. IppaiMasks.Select(m => (m, 150)), .. Plain.Select(s => (s.Mask, s.Points)), (ChumeMask, 300),
        .. Ladder.Select((s, k) => (s.Mask, s.Points - (k + 1 < Ladder.Length ? Ladder[k + 1].Points : 0))),
    ];

    /// <summary>What a set is worth by how many of its cards are still to come, this one included: a third as much for each more.</summary>
    private static readonly double[] Hope = [1, 0.33, 0.11, 0.04, 0.013, 0.004, 0.0015, 0.0005, 0.0002];

    /// <summary>How much a card is worth to a side with these cards, when the others have those, for the sets that can still be made with it.</summary>
    private static double Use(int card, ulong mine, ulong others)
    {
        ulong bit = Bit(card);
        double use = 0;
        foreach (var (mask, points) in Steps)
            if ((mask & bit) != 0 && (mask & others) == 0) use += points * Hope[BitOperations.PopCount(mask & ~mine) - 1];
        if ((bit & RibbonMask) != 0 && BitOperations.PopCount(others & RibbonMask) <= 3 && BitOperations.PopCount(mine & RibbonMask) is var ribbons and < 7)
            use += Nanatang * Hope[6 - ribbons];
        if ((bit & TenMask) != 0 && (others & TenMask) == 0) use += 10_000 * Hope[BitOperations.PopCount(TenMask & ~mine) - 1];
        return use;
    }

    private (int From, int To) ChooseMedium(Board board, Player p, bool remember = false)
    {
        int sides = board.Players == 4 ? 2 : PlayersIn(board), own = SideOf(board, p);
        var taken = Enumerable.Range(0, sides).Select(s => Taken(board, s)).ToArray();
        if (board.GetCount(Awaited) == AwaitEnd)
        {
            // Playing on keeps every set, but lets the others score theirs: only with a hundred more in hand than ending the round brings.
            int ending = EndingPoints(board, p), playing = Worth(taken[own]) - taken.Where((_, s) => s != own).Max(Worth);
            bool wins = ScoreOf(board, p) + ending >= Targets[board.Variant] && Lead(board, p, q => ScoreOf(board, q)) + ending > 0;
            return (wins || playing <= ending + 100 ? EndFrom : PlayOnFrom, TurnCellOf(board));
        }

        ulong all = taken.Aggregate((a, b) => a | b);
        // What a card is worth to the side, and to whichever of the others wants it most.
        double Mine(int c) => Use(c, taken[own], all & ~taken[own]);
        double Theirs(int c) => taken.Where((_, s) => s != own).Max(t => Use(c, t, all & ~t));

        // The stock lasts a whole number of circuits. The player before the
        // cutter turns the last card, so don't leave them its match.
        int last = remember && board.GetCount(PackCount) == PlayersIn(board) ? KnownLast(board, p) : 0;
        var best = (From: 0, To: 0);
        double top = double.MinValue;
        foreach (var move in Options(board, p))
        {
            int card = board.GetCount(move.From < 0 ? TurnCard : move.From);
            var taking = Taking(board, card, move.To);
            // Laid on the field, a card may be taken by anyone.
            double rank = taking.Count == 0 ? -1 - Mine(card) - Theirs(card) : taking.Select(c => board.GetCount(c)).Append(card).Sum(c => Mine(c) + Theirs(c));
            if (taking.Count == 0 && last > 0 && KoiKoiRules.MonthOf(card) == KoiKoiRules.MonthOf(last))
                rank -= 1 + Theirs(last);
            rank += Random.NextDouble() * 0.01;
            if (rank > top) (top, best) = (rank, move);
        }
        return best;
    }

    internal int SimulationDeals { get; init; } = 60;

    /// <summary>Deals the cards it can't see at random again and again, and plays each round out from every move with Medium in all the seats.</summary>
    private (int From, int To) ChooseHard(Board board, Player player)
    {
        const int Win = 1500;
        var moves = Options(board, player);
        if (moves.Count == 1) return moves[0];
        var unseen = Unseen(board, player);
        int last = CutAndTrade(board, Difficulty.Hard) ? KnownLast(board, player) : 0;
        if (last != 0) unseen.Remove(last);
        var values = new double[moves.Count];
        for (int d = 0; d < SimulationDeals; d++)
        {
            var shuffled = Shuffled(unseen.Count, Random).Select(i => unseen[i]);
            var dealt = DealUnseen(board, player, last == 0 ? [.. shuffled] : [.. shuffled, last]);
            for (int i = 0; i < moves.Count; i++)
            {
                var clone = dealt.Clone();
                Play(clone, moves[i].From, moves[i].To, player);
                while (clone.GetCount(Awaited) != AwaitNext)
                {
                    var p = ToAct(clone);
                    var (from, to) = ChooseMedium(clone, p);
                    Play(clone, from, to, p);
                }
                int lead = Lead(clone, player, p => ScoreOf(clone, p));
                values[i] += lead + (StageOf(clone) == Stage.Over ? Math.Sign(lead) * Win : 0);
            }
        }
        return moves[Array.IndexOf(values, values.Max())];
    }

    private static List<int> Unseen(Board board, Player player)
    {
        var seen = Hand(board, player).Concat(Enumerable.Range(FieldStart, StateStart - FieldStart).Select(board.GetCount)).Append(board.GetCount(TurnCard)).ToHashSet();
        return [.. Enumerable.Range(1, Cards).Where(c => !seen.Contains(c))];
    }

    /// <summary>The same table, with these cards in the other hands and the pack.</summary>
    private Board DealUnseen(Board board, Player player, int[] cards)
    {
        var dealt = board.Clone();
        int next = 0;
        foreach (var p in Everyone(board).Where(p => p != player))
            for (int k = 0; k < HandSlots; k++)
                if (board.GetCount(HandCell(p, k)) != 0) dealt.SetCount(HandCell(p, k), cards[next++]);
        for (int k = 0; k < board.GetCount(PackCount); k++) dealt.SetCount(PackStart + k, cards[next++]);
        return dealt;
    }

    // ── Words ───────────────────────────────────────────────────────

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (from is >= Cut and < NoCut) return "Cut the pack";
        if (from is >= Order and <= Order + 2) return from == Order ? "Dealt to self first" : from == Order + 1 ? "Dealt to the field first" : "Dealt half each";
        if (from == Keep) return "Kept the hand";
        if (from is >= Trade and < Trade + HandSlots)
            return $"Traded one of three cards of month {KoiKoiRules.MonthOf(before.GetCount(HandCell(mover, from - Trade)))}";
        if (from >= NextFrom) return "Dealt a round";
        if (from == EndFrom) return $"Ended the round and scored {EndingPoints(before, mover):N0}";
        if (from == PlayOnFrom) return "Played on";
        int card = before.GetCount(from < 0 ? TurnCard : from);
        var words = $"{(from < 0 ? "Turned" : "Played")} the {KoiKoiRules.CardName(card)}";
        // What was taken with it, and the card turned from the pack if it took something too.
        var gained = Enumerable.Range(1, Cards).Where(c => c != card && before[TakenCell(c)] == Player.None && after[TakenCell(c)] != Player.None).Select(KoiKoiRules.CardName).ToList();
        if (gained.Count > 0) words += ", taking the " + string.Join(", ", gained);
        return after.GetCount(Awaited) != AwaitNext ? words : $"{words}; {RoundInWords(after, p => p.ToString())}";
    }

    private static string RoundInWords(Board board, Func<Player, string> name)
    {
        int sides = board.Players == 4 ? 2 : board.Players;
        var scored = Enumerable.Range(0, sides).Select(s => (Player)(s + 1)).Where(p => board.GetCount(LastPoints + Seat(p)) != 0)
            .Select(p => $"{(board.Players == 4 ? Partners(p, name) : name(p))} scored {board.GetCount(LastPoints + Seat(p)):N0}").ToList();
        return scored.Count == 0 ? "nobody scored" : string.Join(", ", scored);
    }

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        int awaited = board.GetCount(Awaited);
        if (awaited == AwaitOrder) return "Choose who gets cards first";
        if (awaited == AwaitTrade) return "Keep your hand or trade one card from a month with three";
        if (awaited == AwaitTurnChoice) return $"The {KoiKoiRules.CardName(board.GetCount(TurnCard))} was turned over: choose which card it takes";
        if (awaited == AwaitNext) return RoundInWords(board, name) is var round ? $"{char.ToUpperInvariant(round[0])}{round[1..]}. Deal the next round" : null;
        var sets = SetsIn(Taken(board, SideOf(board, player)));
        string has = string.Join(", ", sets.Select(s => $"{s.Name} {s.Points:N0}"));
        if (awaited == AwaitEnd)
            return $"{has}. End the round now and only {(EndingPoints(board, player) == Arasi ? "Arasi" : "Nanatang")} counts, for you alone. Play on and every set counts, the others' too";
        return $"Play a card from your hand. {(sets.Count == 0 ? "You have no sets yet" : $"{(board.Players == 4 ? "Your side has" : "You have")} {has}")}";
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => Size;
    public override int Rows(int size) => Size;
    public override bool HidesInformation => true;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("❀", true);
    public override bool IsPrivate(int cell, PieceType piece) => piece == PieceType.Pawn && cell < FieldStart;
    public override bool IsSecret(int cell) => cell is >= PackStart and < PackStart + Cards;

    private static bool IsCard(int cell) => cell < StateStart || cell == TurnCard;

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (IsCard(cell)) return count == 0 ? "" : !visible ? "Hidden card" : KoiKoiRules.CardInfo(count) is var c ? $"{c.Name}, {KindOf(count)}, {c.Month}" : "";
        return cell switch
        {
            >= Totals and < Totals + 4 when owner != Player.None => $"{count:N0} points",
            >= LastPoints and < LastPoints + 4 when owner != Player.None => $"{count:N0} points in the last round",
            RoundNumber => $"Round {count}",
            PackCount => $"{count} cards left in the pack",
            _ => "",
        };
    }

    /// <summary>"fifty", "ribbon", "ten" or "plain".</summary>
    public static string KindOf(int card) => Fifties.Contains(card) ? "fifty" : Ribbons.Contains(card) ? "ribbon" : Tens.Contains(card) ? "ten" : "plain";

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible) =>
        !visible || count == 0 && IsCard(cell) ? ("", LookOf(owner))
        : IsCard(cell) ? ($"{KoiKoiRules.CardInfo(count).Name}\n{KindOf(count)}", LookOf(owner))
        : (cell is >= Totals and < Awaited or >= LastPoints and < Asked ? $"{count}" : "", LookOf(owner));
}
