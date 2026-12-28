using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Knockabout for island partners, after the way it is played in Kiribati: seats 1 and 3 against 2 and 4, five cards
/// in a secret hand, tokens of a side that meet move on as one until a seven parts them, and slides for everybody.
/// <para>A turn is a card (<c>from</c> its place in the hand, <c>to</c> <see cref="HandCell"/>), then the token's move, a
/// shared seven two of them. If no card can be used, one goes away (<c>to</c> <see cref="PileCell"/>).</para>
/// <para>Hands lie in five cells a player (card + 1), the cards played in <see cref="PlayedCells"/> by kind; the card in
/// play and a seven under way are kept as in the first rule set. <see cref="LeftCell"/> marks the square a shared seven
/// took a token of a mixed pair from. Two tokens of a side on a track square are a pair; nothing else says so.</para>
/// <para>The deal is a move that carries a number (<see cref="SeedCell"/>), and every card drawn follows from it, so a
/// replay draws the same ones.</para>
/// </summary>
public sealed partial class KnockaboutRules
{
    public const int IslandVariant = 1, HandSize = 5;
    public static readonly string[] Variants = ["Knockabout", "Island partners (Kiribati)"];
    public const int SeedCell = 185, LeftCell = 219, DealFrom = 10_000, DealSeeds = 90_000;

    private static bool Island(Board board) => board.Variant == IslandVariant && board.Players == 4 && IsValidBoard(board);
    public static IEnumerable<int> HandCells(Player p) => Enumerable.Range(HandStarts[(int)p - 1], HandSize);
    public static bool IsIslandHand(int cell) => HandStarts.Any(h => cell >= h && cell < h + HandSize);
    /// <summary>What nobody may count: what is left in the pile, and what decides its order.</summary>
    public static bool IsIslandSecret(int cell) => cell == SeedCell || Deck.CountCells.Contains(cell);
    public static bool HasHands(GameType game, Board board) => game == GameType.Knockabout && Island(board) && Dealt(board);
    public static bool Dealt(Board board) => board.GetCount(SeedCell) > 0;

    private static Player Partner(Player p) => (Player)(((int)p + 1) % 4 + 1);
    public bool ArePartners(Board board, Player a, Player b) => Island(board) && a != Player.None && b != Player.None && a != b && Partner(a) == b;
    private static Player[] Foes(Player p) => [p.Next(4), Partner(p.Next(4))];

    private static int SideOn(Board board, int cell, Player p) => TokensOn(board, cell, p) + TokensOn(board, cell, Partner(p));
    private static bool AllHome(Board board, Player p) => TokensOn(board, LudoBoard.HomeCell(SeatOf(board, p)), p) >= Tokens;
    private static GameResult IslandResult(Board board) =>
        AllHome(board, Player.X) && AllHome(board, Player.P3) ? Player.X.WinFor()
        : AllHome(board, Player.O) && AllHome(board, Player.P4) ? Player.O.WinFor() : GameResult.InProgress;

    // ── Moves ───────────────────────────────────────────────────────

    private readonly record struct IslandMove(Player Owner, int From, int To, int FromStep, int ToStep, bool Pair = false, bool Swap = false, int Split = 0);

    /// <summary>Whether a single token may end here: joining one of its side, but never a pair; alone in the home row.</summary>
    private static bool Room(Board board, Player owner, int cell) =>
        TrackCells.Contains(cell) ? SideOn(board, cell, owner) < 2
        : cell == LudoBoard.HomeCell(SeatOf(board, owner)) || TokensOn(board, cell, owner) == 0;

    /// <summary>What a card lets a player do; with a seven half used, what the rest of it can do.</summary>
    private static List<IslandMove> IslandMoves(Board board, Player p, int card)
    {
        var moves = new List<IslandMove>();
        if (card < 0 || IslandResult(board) != GameResult.InProgress) return moves;
        // With all of your own home, you play for your partner.
        var me = AllHome(board, p) ? Partner(p) : p;
        var tokens = TokensOf(board, me).Where(t => t.Step != LudoBoard.HomeStep).Distinct().ToList();
        bool Paired(int cell) => TrackCells.Contains(cell) && SideOn(board, cell, p) == 2;

        void Go(Player owner, int cell, int step, int? to, int split = 0)
        {
            if (to is int s && CellAt(SeatOf(board, owner), s) is var at && Room(board, owner, at))
                moves.Add(new IslandMove(owner, cell, at, step, s, Split: split));
        }

        var (left, moved) = Split(board);
        if (left > 0)
        {
            foreach (var (cell, step) in tokens)
                if (cell != moved || TokensOn(board, cell, me) == 2) Go(me, cell, step, StepForward(step, left));
            if (board.GetCount(LeftCell) - 1 is >= 0 and var behind)
                Go(Partner(me), behind, StepOf(SeatOf(board, Partner(me)), behind)!.Value, StepForward(StepOf(SeatOf(board, Partner(me)), behind)!.Value, left));
            return moves;
        }

        if (card == SplitSeven)
        {
            foreach (var (cell, step) in tokens)
            {
                Go(me, cell, step, StepForward(step, 7));
                for (int k = 1; k < 7; k++) Go(me, cell, step, StepForward(step, k), k);
            }
            moves.RemoveAll(m =>
            {
                if (m.Split == 0) return false;
                var copy = board.Clone();
                Begin(copy, p, m);
                return IslandMoves(copy, p, card).Count == 0;
            });
            return moves;
        }

        var foes = Foes(p).SelectMany(o => TokensOf(board, o)).Where(t => OnTrack(t.Step)).Select(t => t.Cell).Distinct().ToList();
        int[] ways = card switch { BackFour => [-4], TenOrBackOne => [10, -1], Knock => [], _ => [Forward[card]] };
        foreach (var (cell, step) in tokens)
        {
            if (step == Base)
            {
                if (card == Launch) Go(me, cell, Base, 0);
                if (card == Knock) moves.AddRange(foes.Select(f => new IslandMove(me, cell, f, Base, StepOf(SeatOf(board, me), f)!.Value)));
                continue;
            }
            int? Way(Player owner, int n) => StepOf(SeatOf(board, owner), cell) is int s ? n < 0 ? StepBack(s, -n) : StepForward(s, n) : null;
            foreach (int n in ways)
            {
                if (!Paired(cell)) { Go(me, cell, step, Way(me, n)); continue; }
                // Two go together, but not off the track, by the way of either.
                var owners = new[] { me, Partner(me) }.Where(o => TokensOn(board, cell, o) > 0);
                if (Way(me, n) is int to && owners.All(o => Way(o, n) is int s && OnTrack(s))
                    && CellAt(SeatOf(board, me), to) is var at && SideOn(board, at, p) == 0) moves.Add(new IslandMove(me, cell, at, step, to, Pair: true));
            }
            if (card == TradePlaces && OnTrack(step) && !Paired(cell))
                foreach (int f in foes)
                    if (SideOn(board, f, p.Next(4)) == 1 && !moves.Any(m => m.From == cell && m.To == f)) // moving 11 onto them is better
                        moves.Add(new IslandMove(me, cell, f, step, StepOf(SeatOf(board, me), f)!.Value, Swap: true));
        }
        return moves;
    }

    /// <summary>Where a slide that begins here ends, or −1. They run straight up the arms, three squares long.</summary>
    public static int SlideEnd(int cell) => Array.IndexOf(LudoBoard.Track, cell) is >= 0 and var i && i % 13 == 6 ? LudoBoard.Track[i + 2] : -1;

    /// <summary>Moves a token or a pair, sends back whom it lands on or slides over, and tells where it came to rest.</summary>
    private static int Travel(Board board, Player p, IslandMove m)
    {
        Player[] going = m.Pair ? [.. new[] { p, Partner(p) }.SelectMany(o => Enumerable.Repeat(o, TokensOn(board, m.From, o)))] : [m.Owner];
        foreach (var o in going) AddTokens(board, m.From, o, -1);
        int at = m.To;
        if (m.Swap)
        {
            var other = Foes(p).First(o => TokensOn(board, at, o) > 0);
            AddTokens(board, at, other, -1);
            AddTokens(board, m.From, other, 1);
        }
        SendBack(board, p, at);
        if (SlideEnd(at) is >= 0 and var end && SideOn(board, end, p) + going.Length <= 2)
        {
            SendBack(board, p, LudoBoard.Track[Array.IndexOf(LudoBoard.Track, at) + 1]);
            SendBack(board, p, at = end);
        }
        foreach (var o in going) AddTokens(board, at, o, 1);
        return at;
    }

    private static void SendBack(Board board, Player p, int cell)
    {
        if (!TrackCells.Contains(cell)) return;
        foreach (var foe in Foes(p))
            for (int n = TokensOn(board, cell, foe); n > 0; n--)
            {
                AddTokens(board, cell, foe, -1);
                AddTokens(board, LudoBoard.YardCells(SeatOf(board, foe)).First(c => TokensOn(board, c, foe) == 0), foe, 1);
            }
    }

    /// <summary>The first part of a shared seven.</summary>
    private static void Begin(Board board, Player p, IslandMove m)
    {
        bool mixed = TrackCells.Contains(m.From) && TokensOn(board, m.From, Partner(m.Owner)) > 0;
        int at = Travel(board, p, m);
        Note(board, SplitCell, p, (7 - m.Split) * 1000 + at + 1);
        if (mixed) Note(board, LeftCell, p, m.From + 1);
    }

    private static void Note(Board board, int cell, Player p, int count)
    {
        board.MakeMove(cell, p, PieceType.Mark);
        board.SetCount(cell, count);
    }

    // ── Cards ───────────────────────────────────────────────────────

    private static void DrawCard(Board board, Player p, int cell)
    {
        if (Deck.Left(board) == 0)
            for (int k = 0; k < CardKinds; k++)
            {
                Note(board, Deck.CountCells[k], Player.X, board.GetCount(PlayedCells[k]));
                Note(board, PileCell, Player.X, Deck.Left(board) + board.GetCount(PlayedCells[k]));
                board.UndoMove(PlayedCells[k]);
            }
        int seed = (int)((board.GetCount(SeedCell) * 1_103_515_245L + 12_345) & 0x7fff_ffff);
        Note(board, SeedCell, Player.X, Math.Max(1, seed));
        int n = (seed >> 8) % Deck.Left(board), kind = 0;
        while ((n -= Deck.Remaining(board, kind)) >= 0) kind++;
        Note(board, Deck.CountCells[kind], Player.X, Deck.Remaining(board, kind) - 1);
        Note(board, PileCell, Player.X, Deck.Left(board) - 1);
        board.MakeMove(cell, p, PieceType.Hit);
        board.SetCount(cell, kind + 1);
    }

    /// <summary>The card is done with: a new one for it, and the turn goes on.</summary>
    private static void Finish(Board board, Player p, int card)
    {
        Note(board, PlayedCells[card], Player.X, board.GetCount(PlayedCells[card]) + 1);
        foreach (int cell in new[] { HandCell, SplitCell, LeftCell }) board.UndoMove(cell);
        if (IslandResult(board) != GameResult.InProgress) return;
        DrawCard(board, p, HandCells(p).First(c => board.GetCount(c) == 0));
        board.MakeMove(DrawerCell, p.Next(4), PieceType.Mark);
    }

    private static List<int> Usable(Board board, Player p) =>
        [.. HandCells(p).Where(c => board.GetCount(c) > 0 && IslandMoves(board, p, board.GetCount(c) - 1).Count > 0)];

    private static bool OnTurn(Board board, Player p) => Drawer(board) == p && IslandResult(board) == GameResult.InProgress;

    private static IReadOnlyList<int> IslandSources(Board board, Player p)
    {
        if (!OnTurn(board, p)) return [];
        if (!Dealt(board)) return [-1];
        if (InHand(board).Card is >= 0 and var card) return [.. IslandMoves(board, p, card).Select(m => m.From).Distinct()];
        return Usable(board, p) is { Count: > 0 } usable ? usable : [.. HandCells(p)];
    }

    private static IReadOnlyList<int> IslandDestinations(Board board, int from, Player p)
    {
        if (!OnTurn(board, p)) return [];
        if (!Dealt(board)) return from == -1 || from is >= DealFrom and < DealFrom + DealSeeds ? [PileCell] : [];
        if (InHand(board).Card is >= 0 and var card) return [.. IslandMoves(board, p, card).Where(m => m.From == from).Select(m => m.To).Distinct()];
        return !IslandSources(board, p).Contains(from) ? [] : [IslandMoves(board, p, board.GetCount(from) - 1).Count > 0 ? HandCell : PileCell];
    }

    private static void IslandPlay(Board board, int from, int to, Player p)
    {
        if (from == -1) throw new ArgumentException("Deal with an encoded deal move.", nameof(from));
        if (!IslandDestinations(board, from, p).Contains(to)) throw new ArgumentOutOfRangeException(nameof(to), "Not a legal move for island partners.");
        if (!Dealt(board))
        {
            Note(board, SeedCell, Player.X, from - DealFrom + 1);
            for (int k = 0; k < HandSize; k++)
                foreach (var each in PlayerTurns.InPlay(4)) DrawCard(board, each, HandCells(each).ElementAt(k));
            return;
        }
        int card = InHand(board).Card;
        if (card < 0)
        {
            card = board.GetCount(from) - 1;
            board.UndoMove(from);
            if (to == PileCell) { Finish(board, p, card); return; }
            board.MakeMove(HandCell, p, PieceType.Hit);
            board.SetCount(HandCell, card + 1);
            return;
        }
        var move = IslandMoves(board, p, card).First(m => m.From == from && m.To == to);
        if (move.Split > 0) { Begin(board, p, move); return; }
        Travel(board, p, move);
        Finish(board, p, card);
    }

    // ── Computer play ───────────────────────────────────────────────

    /// <summary>Every way to use a card up, by its first move, and the board after it.</summary>
    private static IEnumerable<(IslandMove First, Board After)> Outcomes(Board board, Player p, int card)
    {
        foreach (var m in IslandMoves(board, p, card))
        {
            var after = board.Clone();
            if (m.Split == 0) { Travel(after, p, m); yield return (m, after); continue; }
            Begin(after, p, m);
            foreach (var rest in IslandMoves(after, p, card))
            {
                var done = after.Clone();
                Travel(done, p, rest);
                yield return (m, done);
            }
        }
    }

    /// <summary>How a side stands: how far its tokens are, less what those behind them may send back.</summary>
    private static double Standing(Board board, Player p)
    {
        double total = 0;
        foreach (var o in new[] { p, Partner(p) })
            foreach (var (cell, step) in TokensOf(board, o))
            {
                total += step switch { Base => -10, BehindStart => 44, LudoBoard.HomeStep => 75, > LudoBoard.LastTrackStep => step + 8, _ => step };
                if (!OnTrack(step)) continue;
                int index = Array.IndexOf(LudoBoard.Track, cell);
                int near = Enumerable.Range(1, 12).Sum(b => SideOn(board, LudoBoard.Track[(index - b + LudoBoard.TrackLength) % LudoBoard.TrackLength], p.Next(4)));
                total -= Math.Min(3, near) * (step + 12) * 0.05;
                // A pair near its home row waits for a seven.
                if (step > 38 && SideOn(board, cell, p) == 2) total -= 4;
            }
        return total;
    }

    private static double Lead(Board board, Player p) => Standing(board, p) - Standing(board, p.Next(4));

    /// <summary>What a card is worth to keep.</summary>
    private static double Keep(Board board, Player p, int card)
    {
        var me = AllHome(board, p) ? Partner(p) : p;
        var tokens = TokensOf(board, me);
        bool inBase = tokens.Any(t => t.Step == Base);
        return card switch
        {
            Launch => inBase ? 8 : 1,
            Knock => inBase ? 6 : 0,
            SplitSeven => tokens.Any(t => OnTrack(t.Step) && SideOn(board, t.Cell, p) == 2) ? 8 : 4,
            BackFour => tokens.Any(t => t.Step is >= 0 and < 4) ? 7 : 1,
            TradePlaces => 4,
            TenOrBackOne => tokens.Any(t => t.Step == 0) ? 5 : 3,
            _ => 2
        };
    }

    private int? IslandChoice(Board board, Player p, Difficulty difficulty)
    {
        if (!OnTurn(board, p)) return null;
        static int Encode(int from, int to) => (from + 1) * 10000 + to;
        if (!Dealt(board)) return Encode(DealFrom + _random.Next(DealSeeds), PileCell);
        int inPlay = InHand(board).Card;
        var plans = (inPlay >= 0 ? [HandCell] : HandCells(p).Where(c => board.GetCount(c) > 0).DistinctBy(board.GetCount))
            .SelectMany(c => Outcomes(board, p, board.GetCount(c) - 1).Select(o => (Cell: c, o.First, o.After))).ToList();
        if (plans.Count == 0)
        {
            var hand = HandCells(p).ToList();
            return Encode(difficulty == Difficulty.Easy ? hand[_random.Next(hand.Count)] : hand.MinBy(c => Keep(board, p, board.GetCount(c) - 1)), PileCell);
        }

        double now = Standing(board, p.Next(4));
        (int Cell, IslandMove First, Board After) pick;
        if (difficulty == Difficulty.Easy)
        {
            var good = plans.Where(x => x.First.ToStep == LudoBoard.HomeStep || Bumped(board, x.After, p)).ToList();
            var from = good.Count > 0 ? good : plans;
            pick = from[_random.Next(from.Count)];
        }
        else
        {
            var scored = plans.Select(x => (Plan: x, Score: Lead(x.After, p)
                - (difficulty == Difficulty.Hard && inPlay < 0 ? Keep(board, p, board.GetCount(x.Cell) - 1) : 0))).OrderByDescending(x => x.Score).ToList();
            pick = difficulty == Difficulty.Medium ? scored[0].Plan : Answered(board, p, [.. scored.Take(6)]);
        }
        return inPlay >= 0 ? Encode(pick.First.From, pick.First.To) : Encode(pick.Cell, HandCell);
    }

    private static bool Bumped(Board before, Board after, Player p) =>
        Foes(p).Any(o => TokensOf(after, o).Count(t => t.Step == Base) > TokensOf(before, o).Count(t => t.Step == Base));

    /// <summary>The best of a few plans once the next player answers, over hands dealt from the cards not seen.</summary>
    private (int Cell, IslandMove First, Board After) Answered(Board board, Player p, List<((int Cell, IslandMove First, Board After) Plan, double Score)> plans)
    {
        var foe = p.Next(4);
        var unseen = Enumerable.Range(0, CardKinds).SelectMany(k => Enumerable.Repeat(k,
            FullDeck[k] - board.GetCount(PlayedCells[k]) - HandCells(p).Append(HandCell).Count(c => board.GetCount(c) == k + 1))).ToArray();
        var hands = Enumerable.Range(0, 12).Select(_ => { _random.Shuffle(unseen); return unseen.Take(HandSize).Distinct().ToArray(); }).ToList();
        return plans.MaxBy(x =>
        {
            foreach (int cell in new[] { HandCell, SplitCell, LeftCell }) x.Plan.After.UndoMove(cell);
            double still = Lead(x.Plan.After, p);
            var best = Enumerable.Range(0, CardKinds).Select(k => Outcomes(x.Plan.After, foe, k).Select(o => Lead(o.After, p)).DefaultIfEmpty(still).Min()).ToArray();
            return x.Score - still + hands.Average(h => h.Min(k => best[k]));
        }).Plan;
    }

    // ── Describing ──────────────────────────────────────────────────

    private static string? IslandPhase(Board board, Player p)
    {
        if (!OnTurn(board, p)) return null;
        if (!Dealt(board)) return "Shuffle and deal five cards each.";
        // Says the same whatever is held: the others read it too.
        if (InHand(board).Card is not (>= 0 and var card)) return "Play a card, or throw one away if none can be used.";
        return Split(board).Left is > 0 and var left ? $"Split Seven: move another token {left}." : $"{CardNames[card]}: {CardRule(card)}.";
    }

    /// <summary>"Played Five", "Threw away Knock!", "12 → 17 ×1", "Pair: 12 → 24", "5 → 7, slides to 9, joined".</summary>
    private static string? IslandNotation(Board before, Board after, int from, int to, Player p)
    {
        if (!Dealt(before)) return "Dealt five cards each";
        if (IsIslandHand(from)) return $"{(to == PileCell ? "Threw away" : "Played")} {CardNames[before.GetCount(from) - 1]}";
        int card = InHand(before).Card;
        if (IslandMoves(before, p, card).Where(x => x.From == from && x.To == to).Cast<IslandMove?>().FirstOrDefault() is not { } m) return null;
        int seat = SeatOf(before, m.Owner);
        if (m.Swap) return $"Traded places: {Where(m.FromStep)} ↔ {Where(m.ToStep)}{Slid()}";
        int sent = Foes(p).Sum(o => TokensOf(after, o).Count(t => t.Step == Base) - TokensOf(before, o).Count(t => t.Step == Base));
        bool back = OnTrack(m.FromStep) && OnTrack(m.ToStep) && (card == BackFour || card == TenOrBackOne && StepBack(m.FromStep, 1) == m.ToStep);
        string text = m.FromStep == Base ? card == Knock ? $"Knock! out onto {Where(m.ToStep)}" : "Out onto the start"
            : $"{(m.Pair ? "Pair: " : m.Split > 0 || Split(before).Left > 0 ? "Split: " : "")}{Where(m.FromStep)} → {Where(m.ToStep)}{(back ? " (back)" : "")}";
        return text + Slid() + (sent > 0 ? $" ×{sent}" : "");

        string Slid()
        {
            int end = SlideEnd(to), rest = end >= 0 && TokensOn(after, end, m.Owner) > TokensOn(before, end, m.Owner) ? end : to;
            return (rest == end ? $", slides to {Where(StepOf(seat, end)!.Value)}" : "")
                + (!m.Pair && TrackCells.Contains(rest) && SideOn(after, rest, p) == 2 ? ", joined" : "");
        }
    }

    private IReadOnlyList<GameAction> IslandActions(Board board, Player p)
    {
        if (!OnTurn(board, p) || InHand(board).Card >= 0) return [];
        if (!Dealt(board)) return [new GameAction("🃏 Shuffle and deal", DealFrom + _random.Next(DealSeeds), PileCell, Primary: true, Cell: PileCell)];
        return [.. IslandSources(board, p).Select(c => (Cell: c, To: IslandDestinations(board, c, p)[0]))
            .Select(x => new GameAction($"{(x.To == PileCell ? "Throw away" : "Play")} {CardNames[board.GetCount(x.Cell) - 1]}", x.Cell, x.To, Cell: x.Cell))];
    }
}
