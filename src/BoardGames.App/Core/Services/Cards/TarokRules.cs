using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Slovenian Tarok for three or four, as Pagat gives it:
/// <list type="bullet">
/// <item>54 cards: eight in each suit, and 22 taroks, trumps from I (the pagat) to XXI (the mond) and the fool (škis).
/// Sixteen each, or twelve with four players, and six in the talon.</item>
/// <item>The highest bidder plays alone: three, two or one take that many cards of the talon, beggar is to take no
/// trick, and solo without leaves the talon alone. If all pass, everyone plays klop, to take few points.</item>
/// <item>Follow suit; if you can't, you must play a tarok. When fool, mond and pagat meet, the pagat wins.</item>
/// <item>Kings and the three great taroks are worth 5, queens 4, knights 3, jacks 2, the rest 1, counted in threes:
/// 70 in all, and 36 win.</item>
/// <item>With four, the bidder of three, two or one calls a king, whose holder is their secret partner. The solo games
/// are played alone.</item>
/// <item>Before the play each side may announce bonuses for twice their worth, and double (kontra) the game or an
/// announcement of the other side, up to sixteen times.</item>
/// <item>Radli, in their own rule sets: after klop, a game from beggar up or a valat, everyone owes a double game.</item>
/// </list>
/// Card points are kept in thirds, so that a card alone is worth (3 × its value − 2) and the pack 210.
/// </summary>
public sealed class TarokRules(Random random) : SoloRules(random)
{
    public TarokRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [3, 4];
    public static readonly string[] Variants = ["6 deals", "12 deals", "24 deals", "12 deals, with radli", "24 deals, with radli", "12 deals, with radli, compulsory klop and raising your own bid"];
    public const int PickStage = 4, KingStage = 5, AnnounceStage = 6, RaiseStage = 7;
    private static bool Full(CardTable t) => t.Variant == 5;
    /// <summary>Whether only solo without and higher may be bid in this deal.</summary>
    public static bool Compulsory(CardTable t) => t.Numbers[CompulsoryAt] == 1;
    /// <summary>Contracts, lowest first; klop is what's left when all pass. A bid is <see cref="SoloRules.Pass"/> + the contract.</summary>
    public const int Klop = 0, Three = 1, Two = 2, One = 3, Beggar = 4, Without = 5;
    /// <summary>The solo games of four players, and the bids to take every trick, which came later than the numbers above.</summary>
    public const int SoloThree = 6, SoloTwo = 7, SoloOne = 8, OpenBeggar = 9, ColourValat = 10, ValatWithout = 11;
    /// <summary>The contracts from the lowest bid to the highest.</summary>
    private static readonly int[] Ladder = [Klop, Three, Two, One, SoloThree, SoloTwo, SoloOne, Beggar, Without, OpenBeggar, ColourValat, ValatWithout];
    private static int Rung(int contract) => Array.IndexOf(Ladder, contract);
    /// <summary>What a contract is worth, before the difference where that counts.</summary>
    public static int BaseWorth(int contract) => contract switch { ColourValat => 125, ValatWithout => 500, _ => Rung(contract) * 10 };
    public const int PickSet = 110;
    /// <summary>Codes: calling a king (+ its suit), being done with announcements, announcing something, doubling something.</summary>
    public const int CallKing = 150, Done = 120, Say = 130, Kontra = 140;
    /// <summary>What can be announced and doubled; the game itself is only doubled.</summary>
    public const int Game = 0, Trula = 1, Kings = 2, KingLast = 3, PagatLast = 4, Valat = 5;
    private static readonly int[] QuietWorth = [0, 10, 10, 10, 25, 250];
    public const int Pagat = CardWords.FirstTarot, Mond = Pagat + 20, Skis = Pagat + 21;
    /// <summary>Where the talon lies open on the table while the lone player picks from it.</summary>
    public const int TalonSlot = 4;
    private const int PassedAt = Own, GainAt = Own + 1, DiffAt = Own + 2, BonusAt = Own + 3, LastAt = Own + 4, BuriesAt = Own + 5,
        KingAt = Own + 6, ShownAt = Own + 7, SaidAt = Own + 8, LevelAt = Own + 9, SpokenAt = Own + 10, QuietAt = Own + 11, SideShownAt = Own + 12,
        RestAt = Own + 13, TalonKingAt = Own + 14, KingLastAt = Own + 15, SettledAt = Own + 16, DoubledAt = Own + 17, CompulsoryAt = Own + 18;
    private const int RadliScore = 5; // kept between hands in a score no seat uses
    private const int KlopNext = 1 << 24; // beside the radli: the next deal is a compulsory klop
    private static readonly int[] AllCards = BuildPack();

    private static int[] BuildPack()
    {
        var pack = new List<int>();
        for (int s = 0; s < 4; s++)
        {
            pack.AddRange((s is 1 or 2 ? [4, 3, 2, 1] : new[] { 7, 8, 9, 10 }).Select(r => Card.Of(s, r)));
            pack.AddRange([Card.Of(s, 11), CardWords.FirstKnight + s, Card.Of(s, 12), Card.Of(s, 13)]);
        }
        pack.AddRange(Enumerable.Range(Pagat, 22));
        return [.. pack];
    }

    public override GameType Type => GameType.Tarok;
    public override Pack Pack => Pack.Tarock;
    protected override bool PlaysWith(int players) => players is 3 or 4;
    protected override IReadOnlyList<int> PackCards => AllCards;
    public override int Deals(CardTable t) => t.Variant switch { 1 or 3 or 5 => 12, 2 or 4 => 24, _ => 6 };
    /// <summary>The double games a seat still owes.</summary>
    public static int Radli(CardTable t, int seat) => t.Score(RadliScore) >> seat * 6 & 63;
    private static bool WithRadli(CardTable t) => t.Variant >= 3;
    /// <summary>How many tricks there are.</summary>
    private static int AllTricks(CardTable t) => t.Players == 4 ? 12 : 16;
    protected override int TalonSize => 3; // at most; see Call
    public override int Trumps(CardTable t) => Contract(t) == ColourValat ? -1 : 4;
    protected override int SuitOf(CardTable t, int card) => CardWords.IsTarot(card) ? 4 : CardWords.IsKnight(card) ? card - CardWords.FirstKnight : Card.Suit(card);
    public override int Strength(CardTable t, int card) => CardWords.IsTarot(card) ? card - Pagat + 1 : Order(card);
    /// <summary>A suit card's place among its eight, from 1.</summary>
    private static int Order(int card) => CardWords.IsKnight(card) ? 6 : Card.Rank(card) switch { 13 => 8, 12 => 7, 11 => 5, var r and >= 7 => r - 6, var r => 5 - r };

    /// <summary>What a card is worth: 5 for a king, the fool, the mond and the pagat, down to 1.</summary>
    public static int Worth(int card) => card is Pagat or Mond or Skis ? 5 : CardWords.IsTarot(card) ? 1 : Order(card) switch { 8 => 5, 7 => 4, 6 => 3, 5 => 2, _ => 1 };
    public override int Points(CardTable t, int card) => Worth(card) * 3 - 2;
    private static int Whole(int thirds) => (thirds + 1) / 3;
    protected override string PointWord(int points) => Whole(points) == 0 ? "nothing" : Count(Whole(points), "point");
    protected override bool Avoids(CardTable t, int seat) => t.Stage == PlayStage && (Declarer(t) < 0 || NoTricks(t) && seat == Declarer(t));
    private static bool NoTricks(CardTable t) => Contract(t) is Beggar or OpenBeggar;
    private static bool Every(CardTable t) => Contract(t) is ColourValat or ValatWithout;
    private static bool Negative(CardTable t) => Contract(t) == Klop || NoTricks(t);
    /// <summary>How many cards of the talon a contract takes.</summary>
    private static int Taken(int contract) => contract switch { Three or SoloThree => 3, Two or SoloTwo => 2, One or SoloOne => 1, _ => 0 };

    // ── The called king ─────────────────────────────────────────────

    /// <summary>The king called with four players, or −1.</summary>
    public static int King(CardTable t) => t.Numbers[KingAt] == 0 ? -1 : Card.Of(t.Numbers[KingAt] - 1, 13);
    /// <summary>The lone player's partner, known to all or not; −1 for none.</summary>
    public static int Partner(CardTable t)
    {
        if (King(t) < 0) return -1;
        int seat = t.Numbers[ShownAt] > 0 ? t.Numbers[ShownAt] - 1 : Array.FindIndex(t.Hands, h => h.Contains(King(t)));
        return seat == Declarer(t) ? -1 : seat;
    }
    private static bool OnContract(CardTable t, int seat) => seat == Declarer(t) || seat == Partner(t);
    /// <summary>What everyone, or the player to move, can tell of who plays with whom.</summary>
    protected override bool Together(CardTable t, int a, int b)
    {
        if (King(t) < 0 || t.Numbers[ShownAt] > 0) return a == b || Declarer(t) >= 0 && OnContract(t, a) == OnContract(t, b);
        bool mine(int s) => s == Declarer(t) || s == t.Turn && Partner(t) == s;
        return a == b || mine(a) == mine(b);
    }
    /// <summary>Whether the player to move is sure that another seat is on the other side.</summary>
    private static bool Against(CardTable t, int seat)
    {
        int me = t.Turn;
        if (King(t) < 0 || t.Numbers[ShownAt] > 0 || OnContract(t, me) && me != Declarer(t) || seat == Declarer(t)) return OnContract(t, me) != OnContract(t, seat);
        return (t.Numbers[SideShownAt] >> seat & 1) == 1 && OnContract(t, me) != OnContract(t, seat);
    }

    protected override void DealHand(CardTable t, Random rng)
    {
        if ((t.Score(RadliScore) & KlopNext) != 0) { t.Numbers[CompulsoryAt] = 1; t.AddScore(RadliScore, -KlopNext); }
        List<int> pack;
        while (true)
        {
            pack = Shuffle(AllCards, rng);
            for (int k = 1; k <= t.Players; k++) t.Hands[(t.Dealer + k) % t.Players].AddRange(Take(pack, AllTricks(t)));
            if (!Full(t) || t.Hands.Take(t.Players).All(h => h.Any(CardWords.IsTarot))) break;
            // A hand without a tarok is thrown in, and what is dealt instead is a compulsory klop.
            foreach (var h in t.Hands) h.Clear();
            t.Numbers[CompulsoryAt] = 1;
        }
        t.Stock.AddRange(pack);
        t.Stage = BidStage;
        t.Turn = t.Next(t.Dealer);
        if (t.Players == 4) t.Turn = t.Next(t.Turn); // the first player speaks last, and alone may bid three
    }

    private static int Seniority(CardTable t, int seat) => (seat - t.Dealer + t.Players - 1) % t.Players; // 0 for the player after the dealer

    protected override IReadOnlyList<int> Calls(CardTable t)
    {
        if (t.Stage == PickStage) return [.. Enumerable.Range(PickSet, 6 / Taken(Contract(t)))];
        if (t.Stage == KingStage) return [.. Enumerable.Range(CallKing, 4)];
        if (t.Stage == AnnounceStage) return [Done, .. Enumerable.Range(1, 5).Where(x => MaySay(t, x)).Select(x => Say + x), .. Enumerable.Range(0, 6).Where(x => MayDouble(t, x)).Select(x => Kontra + x)];
        if (t.Stage == RaiseStage) return [Done, .. Ladder.Skip(Rung(Contract(t)) + 1).Where(c => t.Players == 4 || c is <= Without or >= ColourValat).Select(c => Pass + c)];
        if (t.Stage != BidStage) return base.Calls(t);
        // A senior player may take over a bid by matching it.
        bool four = t.Players == 4, senior = Seniority(t, t.Turn) == 0;
        int least = Declarer(t) < 0 ? four && !senior ? Rung(Two) : 1 : Rung(Contract(t)) + (Seniority(t, t.Turn) < Seniority(t, Declarer(t)) ? 0 : 1);
        if (Compulsory(t)) least = Math.Max(least, Rung(Without));
        return [Pass, .. Ladder.Skip(least).Where(c => four || c is <= Without or >= ColourValat).Select(c => Pass + c)];
    }

    // ── Announcements ───────────────────────────────────────────────

    /// <summary>Who announced something, or −1; the game is the lone player's.</summary>
    private static int Sayer(CardTable t, int item) => item == Game ? Declarer(t) : (t.Numbers[SaidAt] >> 3 * item & 7) - 1;
    public static int Level(CardTable t, int item) => t.Numbers[LevelAt] >> 3 * item & 7;

    private static bool MaySay(CardTable t, int item)
    {
        if (Taken(Contract(t)) == 0) return false;
        var hand = t.Hands[t.Turn];
        if (Enumerable.Range(0, t.Players).Any(s => s == Sayer(t, item)) || (t.Numbers[SpokenAt] >> t.Turn & 1) == 1) return false;
        return item switch { KingLast => King(t) >= 0 && hand.Contains(King(t)) && t.Turn != Declarer(t), PagatLast => hand.Contains(Pagat), _ => true };
    }

    private static bool MayDouble(CardTable t, int item)
    {
        int sayer = Sayer(t, item), n = Level(t, item);
        if (sayer < 0 || n >= 4) return false;
        // The other side starts, then the two take turns.
        return n % 2 == 0 ? Against(t, sayer) : OnContract(t, t.Turn) == OnContract(t, sayer) && (t.Turn == sayer || King(t) < 0 || OnContract(t, t.Turn) || (t.Numbers[SideShownAt] >> sayer & 1) == 1);
    }

    private void StartAnnouncing(CardTable t)
    {
        t.Stage = AnnounceStage;
        t.Turn = Declarer(t);
    }

    private void Announce(CardTable t, int code)
    {
        int seat = t.Turn;
        if (code >= Say)
        {
            t.Numbers[QuietAt] = -1;
            int item = code % 10;
            if (code >= Kontra) t.Numbers[LevelAt] += 1 << 3 * item;
            else t.Numbers[SaidAt] |= seat + 1 << 3 * item;
            if (code >= Kontra || item == KingLast) t.Numbers[SideShownAt] |= 1 << seat;
            if (item == KingLast) t.Where[King(t)] = CardTable.InHand + seat + 1;
            if (item == PagatLast && code < Kontra) t.Where[Pagat] = CardTable.InHand + seat + 1;
            t.Plates[seat] = CardWords.Plate(code < Kontra ? "hold" : Level(t, item) % 2 == 1 ? "double" : "redouble");
            return;
        }
        t.Numbers[SpokenAt] |= 1 << seat;
        t.Numbers[QuietAt] = t.Numbers[QuietAt] < 0 ? 0 : t.Numbers[QuietAt] + 1;
        if (t.Numbers[SpokenAt] == (1 << t.Players) - 1 && t.Numbers[QuietAt] >= t.Players - 1) { Lead(t, Taken(Contract(t)) == 0 ? Declarer(t) : t.Next(t.Dealer)); return; }
        t.Turn = t.Next(seat);
    }

    protected override bool MayBury(CardTable t, int card) => Worth(card) < 5;
    protected override void AfterBury(CardTable t) => StartAnnouncing(t);

    protected override void Call(CardTable t, int code)
    {
        int seat = t.Turn;
        switch (t.Stage)
        {
            case BidStage:
                if (code == Pass) { t.Numbers[PassedAt] |= 1 << seat; t.Plates[seat] = CardWords.Plate("pass"); }
                else
                {
                    if (Declarer(t) >= 0 && Declarer(t) != seat) t.Plates[Declarer(t)] = 0;
                    SetDeclarer(t, seat);
                    Name(t, code - Pass);
                }
                int all = (1 << t.Players) - 1;
                if (t.Numbers[PassedAt] == all) { Lead(t, t.Next(t.Dealer)); return; } // klop
                if (Declarer(t) >= 0 && (t.Numbers[PassedAt] | 1 << Declarer(t)) == all)
                {
                    if (!Full(t) || Contract(t) == ValatWithout) { Begin(t); return; }
                    t.Stage = RaiseStage;
                    t.Turn = Declarer(t);
                    return;
                }
                do t.Turn = t.Next(t.Turn); while ((t.Numbers[PassedAt] >> t.Turn & 1) == 1);
                return;
            case RaiseStage:
                if (code != Done) Name(t, code - Pass);
                Begin(t);
                return;
            case PickStage:
                int size = Taken(Contract(t)), pick = code - PickSet;
                for (int k = 0; k < 6; k++)
                {
                    int card = t.Table[TalonSlot + k];
                    if (k / size == pick) { if (card == King(t)) t.Numbers[TalonKingAt] = 1; t.Hands[seat].Add(card); t.Where[card] = CardTable.InHand + seat + 1; }
                    else
                    {
                        // The rest goes to the others, and a mond left lying there costs as much as one that is caught.
                        if (King(t) >= 0) t.Numbers[RestAt] += Points(t, card); // settled when the sides are known
                        else AddPoints(t, t.Next(seat), Points(t, card));
                        t.Where[card] = CardTable.Gone;
                        if (card == Mond) t.AddScore(seat, -21);
                    }
                }
                t.ClearTable();
                t.Numbers[BuriesAt] = size;
                t.Stage = BuryStage;
                return;
            case KingStage:
                t.Numbers[KingAt] = code - CallKing + 1;
                LayOutTalon(t);
                return;
            case AnnounceStage: Announce(t, code); return;
            default:
                if (CardWords.IsTarot(code - Bury)) t.Where[code - Bury] = CardTable.Gone; // a tarok is laid away face up
                base.Call(t, code);
                if (t.Stage == BuryStage && Buried(t) == t.Numbers[BuriesAt]) AfterBury(t);
                return;
        }
    }

    /// <summary>The declarer's contract, and the plate that shows it.</summary>
    private static void Name(CardTable t, int contract)
    {
        SetContract(t, contract);
        t.Plates[Declarer(t)] = contract switch
        {
            Beggar or OpenBeggar => CardWords.Plate("misère"), Without => CardWords.Plate("solo"), ColourValat or ValatWithout => CardWords.Plate("grand"),
            _ => CardWords.Plate(contract >= SoloThree ? "solo" : "takes", Taken(contract)),
        };
    }

    private static void Begin(CardTable t)
    {
        int alone = Declarer(t);
        for (int s = 0; s < t.Players; s++) if (s != alone) t.Plates[s] = 0;
        t.Turn = alone;
        if (Every(t)) { Lead(t, alone); return; }
        if (Taken(Contract(t)) == 0) { t.Stage = AnnounceStage; return; }
        if (t.Players == 4 && Contract(t) <= One) t.Stage = KingStage;
        else LayOutTalon(t);
    }

    private static void LayOutTalon(CardTable t)
    {
        for (int k = 0; k < 6; k++) t.Table[TalonSlot + k] = t.Stock[k];
        t.Stock.Clear();
        t.Stage = PickStage;
    }

    // ── Play ────────────────────────────────────────────────────────

    public override List<int> Legal(CardTable t)
    {
        var hand = t.Hands[t.Turn];
        var legal = hand.ToList();
        if (t.TrickCount > 0 && !t.TrickFull)
        {
            var trick = t.Trick();
            int led = SuitOf(t, trick[0].Card);
            var follow = hand.Where(c => SuitOf(t, c) == led).ToList();
            legal = follow.Count > 0 ? follow : hand.Where(c => SuitOf(t, c) == 4).ToList() is { Count: > 0 } taroks ? taroks : legal;
            if (Negative(t))
            {
                int best = trick.First(x => x.Seat == Winning(t, trick)).Card;
                if (legal.Where(c => Beats(t, c, best)).ToList() is { Count: > 0 } beat) legal = beat;
            }
        }
        if (Negative(t) && legal.Count > 1 && !(t.TrickCount >= 2 && !t.TrickFull && t.Trick().Count(x => x.Card is Mond or Skis) == 2)) legal.Remove(Pagat);
        // A card announced for the last trick is kept as long as it can be.
        if (legal.Count > 1 && Sayer(t, PagatLast) == t.Turn) legal.Remove(Pagat);
        if (legal.Count > 1 && Sayer(t, KingLast) == t.Turn) legal.Remove(King(t));
        return legal;
    }

    /// <summary>The emperor's trick: with the fool, the mond and the pagat all in it, the pagat wins.</summary>
    protected override int Taker(CardTable t, IReadOnlyList<(int Seat, int Card)> trick) =>
        Trumps(t) == 4 && trick.Count(x => x.Card is Pagat or Mond or Skis) == 3 ? trick.First(x => x.Card == Pagat).Seat : Winning(t, trick);

    protected override void AfterTrick(CardTable t, int winner, IReadOnlyList<(int Seat, int Card)> trick)
    {
        if (Declarer(t) < 0 && t.Stock.Count > 0) AddPoints(t, winner, Points(t, Take(t.Stock, 1)[0])); // in klop the talon goes with the first tricks
        if (!Negative(t) && trick.Any(x => x.Card == Skis) && trick.Any(x => x.Card == Mond)) t.AddScore(trick.First(x => x.Card == Mond).Seat, -21);
        if (Contract(t) == OpenBeggar) t.Open = 1 << Declarer(t);
        foreach (var (seat, card) in trick)
        {
            if (card == King(t))
            {
                t.Numbers[ShownAt] = seat + 1;
                // The lone player who found the called king in the talon wins the rest of it with that king.
                if (seat == Declarer(t) && winner == seat && t.Numbers[TalonKingAt] == 1) { AddPoints(t, seat, t.Numbers[RestAt]); t.Numbers[RestAt] = 0; }
            }
            // The pagat, or the called king, in the last trick: won (+) or lost (−) by whoever played it.
            if (t.Hands[winner].Count > 0) continue;
            if (card == Pagat) t.Numbers[LastAt] = seat == winner ? seat + 1 : -seat - 1;
            if (card == King(t) && seat != Declarer(t)) t.Numbers[KingLastAt] = seat == winner ? 1 : -1;
        }
    }

    protected override bool HandDone(CardTable t) => base.HandDone(t) || NoTricks(t) && TricksOf(t, Declarer(t)) > 0 || Every(t) && t.Piles.Sum() > TricksOf(t, Declarer(t));

    private static int Round5(int n) => (int)Math.Round(n / 5.0, MidpointRounding.AwayFromZero) * 5;

    protected override void EndHand(CardTable t)
    {
        var before = Enumerable.Range(0, t.Players).Select(t.Score).ToArray();
        ScoreHand(t);
        if (Full(t) && t.HandNo < Deals(t) && Enumerable.Range(0, t.Players).Any(s => before[s] != 0 && t.Score(s) == 0)) t.AddScore(RadliScore, KlopNext);
    }

    private void ScoreHand(CardTable t)
    {
        int alone = Declarer(t);
        if (alone < 0)
        {
            var points = Enumerable.Range(0, t.Players).Select(s => Whole(PointsOf(t, s))).ToArray();
            bool special = Enumerable.Range(0, t.Players).Any(s => points[s] > 35 || TricksOf(t, s) == 0);
            for (int s = 0; s < t.Players; s++)
            {
                bool wins = special && points[s] <= 35 && TricksOf(t, s) == 0, twice = wins && Radli(t, s) > 0;
                t.AddScore(s, special ? points[s] > 35 ? -70 : wins ? twice ? 140 : 70 : 0 : -Round5(points[s]));
                if (twice) AddRadl(t, s, -1);
            }
            OweRadli(t);
            return;
        }
        AddPoints(t, Contract(t) == Without ? t.Next(alone) : alone, t.Stock.Sum(c => Points(t, c)));
        int gain, partner = Partner(t), took = TricksOf(t, alone) + (partner >= 0 ? TricksOf(t, partner) : 0), worth = BaseWorth(Contract(t));
        bool made, valat = false;
        if (NoTricks(t) || Every(t))
        {
            made = NoTricks(t) ? took == 0 : took == AllTricks(t);
            gain = (made ? worth : -worth) << Level(t, Game);
        }
        else
        {
            int points = Whole(PointsOf(t, alone) + (partner >= 0 ? PointsOf(t, partner) : 0)), diff = Round5(Math.Abs(points - 35));
            made = points >= 36;
            t.Numbers[DiffAt] = Contract(t) == Without ? 0 : diff;
            gain = ((worth + t.Numbers[DiffAt]) * (made ? 1 : -1)) << Level(t, Game);
            valat = Contract(t) != Without && (took == 0 || took == AllTricks(t) || Sayer(t, Valat) >= 0);
            if (valat)
            {
                // A valat stands in place of everything else.
                int sayer = Sayer(t, Valat), side = sayer < 0 ? 0 : OnContract(t, sayer) ? 1 : -1;
                gain = side == 0 ? took == 0 ? -250 : 250 : (took == (side == 1 ? AllTricks(t) : 0) ? side * 500 : -side * 500) << Level(t, Valat);
            }
            else if (Contract(t) != Without) { t.Numbers[BonusAt] = Bonus(t); gain += t.Numbers[BonusAt]; }
        }
        if (Radli(t, alone) > 0)
        {
            gain *= 2;
            t.Numbers[DoubledAt] = 1;
            if (made) AddRadl(t, alone, -1);
        }
        t.AddScore(alone, gain);
        if (partner >= 0) t.AddScore(partner, gain);
        t.Numbers[GainAt] = gain;
        if (valat || Rung(Contract(t)) >= Rung(Beggar)) OweRadli(t);
        else SettleRadli(t);
    }

    private static void AddRadl(CardTable t, int seat, int n) { if (Radli(t, seat) + n is >= 0 and < 64) t.AddScore(RadliScore, n * (1 << seat * 6)); }

    /// <summary>Everyone owes one more double game.</summary>
    private void OweRadli(CardTable t)
    {
        if (WithRadli(t)) for (int s = 0; s < t.Players; s++) AddRadl(t, s, 1);
        SettleRadli(t);
    }

    /// <summary>At the end of the game each radl left costs 100.</summary>
    private void SettleRadli(CardTable t)
    {
        if (t.HandNo < Deals(t)) return;
        for (int s = 0; s < t.Players; s++) t.AddScore(s, -100 * Radli(t, s));
        t.Numbers[SettledAt] = t.Score(RadliScore);
        t.SetScore(RadliScore, 0);
    }

    /// <summary>The bonuses, for the lone player's side or (negative) against: all three great taroks, all four kings, the last trick with the called king or the pagat. Announced they count double, and go to the other side if they fail.</summary>
    private static int Bonus(CardTable t)
    {
        int Side(int card) => t.Where[card] is >= 1 and <= 4 ? OnContract(t, t.Where[card] - 1) ? 1 : -1 : 0;
        int Whole(int[] cards, int worth) => cards.All(c => Side(c) == 1) ? worth : cards.All(c => Side(c) == -1) ? -worth : 0;
        int last = t.Numbers[LastAt];
        int[] quiet = [0, Whole([Pagat, Mond, Skis], 10), Whole([.. Enumerable.Range(0, 4).Select(s => Card.Of(s, 13))], 10), 10 * t.Numbers[KingLastAt],
            last == 0 ? 0 : (OnContract(t, Math.Abs(last) - 1) ? 25 : -25) * Math.Sign(last)];
        int bonus = 0;
        for (int x = Trula; x <= PagatLast; x++)
        {
            int sayer = Sayer(t, x);
            if (sayer < 0) { bonus += quiet[x]; continue; }
            int side = OnContract(t, sayer) ? 1 : -1;
            bonus += (Math.Sign(quiet[x]) == side ? side : -side) * 2 * QuietWorth[x] << Level(t, x);
        }
        return bonus;
    }

    protected override double Value(CardTable t, int seat)
    {
        double others = Enumerable.Range(0, t.Players).Where(s => s != seat).Average(t.Score);
        return t.Score(seat) - others + (Negative(t) ? 0 : SidePoints(t, seat) * 0.02);
    }

    // ── Medium ──────────────────────────────────────────────────────

    private static double Power(IReadOnlyCollection<int> hand)
    {
        double power = 0;
        foreach (int c in hand) power += CardWords.IsTarot(c) ? 2 + (c - Pagat) * 0.17 + (c >= Mond ? 3 : 0) : Worth(c) switch { 5 => 4, 4 => 1.8, _ => 0 };
        return power;
    }

    protected override int CallPolicy(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        var hand = t.Hands[t.Turn];
        if (t.Stage == PickStage)
        {
            int size = Taken(Contract(t));
            return moves.MaxBy(m => Enumerable.Range((m - PickSet) * size, size).Sum(k => t.Table[TalonSlot + k] is var c && CardWords.IsTarot(c) ? 8 + (c - Pagat) * 0.4 + (Worth(c) == 5 ? 6 : 0) : Worth(c) * 2.0));
        }
        if (t.Stage == BuryStage)
        {
            // Points in short suits first, and no taroks if it can be helped.
            return moves.MaxBy(m => m - Bury is var c && CardWords.IsTarot(c) ? -100 - Strength(t, c) : Worth(c) * 3 - hand.Count(x => SuitOf(t, x) == SuitOf(t, c)) * 2.5);
        }
        if (t.Stage == RaiseStage) return Done;
        int taroks = hand.Count(CardWords.IsTarot);
        if (t.Stage == KingStage)
            return moves.OrderBy(m => hand.Contains(Card.Of(m - CallKing, 13)) ? 1 : 0).ThenBy(m => hand.Contains(Card.Of(m - CallKing, 12)) ? 0 : 1).ThenBy(m => hand.Count(c => SuitOf(t, c) == m - CallKing)).First();
        if (t.Stage == AnnounceStage)
        {
            if (moves.Contains(Say + PagatLast) && taroks >= AllTricks(t) * 0.62) return Say + PagatLast;
            if (moves.Contains(Say + Trula) && hand.Count(c => c is Pagat or Mond or Skis) == 3) return Say + Trula;
            if (moves.Contains(Kontra + PagatLast) && Level(t, PagatLast) == 0 && taroks >= AllTricks(t) * 0.55) return Kontra + PagatLast;
            if (moves.Contains(Kontra) && Level(t, Game) == 0 && !NoTricks(t) && Power(hand) >= (t.Players == 4 ? 34 : 46)) return Kontra;
            return Done;
        }
        double power = Power(hand);
        int most = t.Players == 4
            ? power >= 52 ? Without : power >= 47 ? SoloOne : power >= 43 ? SoloTwo : power >= 39 ? SoloThree : power >= 32 ? One : power >= 26 ? Two : power >= 19 ? Three : 0
            : power >= 62 ? Without : power >= 50 ? One : power >= 43 ? Two : power >= 36 ? Three : 0;
        int best = moves.Where(m => m > Pass && m != Pass + Beggar && Rung(m - Pass) <= Rung(most)).DefaultIfEmpty(Pass).MinBy(m => m == Pass ? 0 : Rung(m - Pass));
        if (best == Pass && moves.Contains(Pass + Beggar) && hand.Count(c => CardWords.IsTarot(c)) <= 3 && hand.All(c => CardWords.IsTarot(c) ? c < Pagat + 8 : Worth(c) < 5)) return Pass + Beggar;
        return best;
    }

    /// <summary>The Easy computer doesn't throw a game away on a promise of every trick.</summary>
    protected override int Easy(CardTable t, IReadOnlyList<int> moves) =>
        t.Stage == RaiseStage ? Done : base.Easy(t, [.. moves.Where(m => !(t.Stage == BidStage && m - Pass >= ColourValat) && !(t.Stage == AnnounceStage && m == Say + Valat))]);

    protected override double Cost(CardTable t, int card) => Points(t, card) * 1.5 + Strength(t, card) * 0.4 + (CardWords.IsTarot(card) ? 6 : 0);
    protected override double WorthATrump => 6;

    protected override IReadOnlyList<int> Candidates(CardTable t, IReadOnlyList<int> moves, Random rng) =>
        t.Stage == BuryStage ? [Policy(t, moves, rng), .. moves.Where(m => !CardWords.IsTarot(m - Bury)).OrderByDescending(m => Worth(m - Bury)).Take(4)]
        : t.Stage == RaiseStage ? [Done, .. moves.Where(m => m - Pass is > 0 and < ColourValat && m != Done).Take(2)]
        : t.Stage == AnnounceStage ? [Done, Policy(t, moves, rng), .. moves.Where(m => m == Kontra && Level(t, Game) < 2 || m is Say + PagatLast or Say + Trula or Say + Kings)]
        : t.Stage == BidStage ? [Pass, Policy(t, moves, rng), .. moves.Where(m => m > Pass && m - Pass < ColourValat).Take(3)] : moves;

    // ── Words ───────────────────────────────────────────────────────

    private static string Word(int contract) => contract switch { Klop => "klop", Three => "three", Two => "two", One => "one", Beggar => "beggar", Without => "solo without",
        SoloThree => "solo three", SoloTwo => "solo two", SoloOne => "solo one", OpenBeggar => "open beggar", ColourValat => "colour valat", _ => "valat" };
    private static string ItemWord(int item) => item switch { Game => "the game", Trula => "the trula", Kings => "all four kings", KingLast => "the called king in the last trick", PagatLast => "the pagat in the last trick", _ => "valat, every trick" };
    private static string KontraWord(int level) => level switch { 0 => "kontra", 1 => "rekontra", 2 => "subkontra", _ => "mordkontra" };

    protected override string Label(CardTable t, int code)
    {
        if (t.Stage == KingStage) return $"The {Name(Card.Of(code - CallKing, 13))}{(t.Hands[t.Turn].Contains(Card.Of(code - CallKing, 13)) ? " (your own: play alone)" : "")}";
        if (t.Stage == AnnounceStage) return code == Done ? t.Numbers[QuietAt] < 0 ? "Done" : "Nothing to say"
            : code < Kontra ? $"Announce {ItemWord(code - Say)} ({2 * QuietWorth[code - Say]})" : $"{Capital(KontraWord(Level(t, code - Kontra)))}: {ItemWord(code - Kontra)} (×{2 << Level(t, code - Kontra)})";
        if (t.Stage == RaiseStage && code == Done) return $"Play {Word(Contract(t))}";
        if (code == Pass) return Declarer(t) < 0 && t.Players == 4 && Seniority(t, t.Turn) == 0 ? "Klop" : "Pass";
        if (t.Stage != PickStage) return (code - Pass) switch { SoloThree or SoloTwo or SoloOne => $"{Capital(Word(code - Pass))} (alone)", OpenBeggar => "Open beggar", ColourValat => "Colour valat (every trick, no trumps)", ValatWithout => "Valat (every trick)", Three => "Three (take 3 cards)", Two => "Two (take 2)", One => "One (take 1)", Beggar => "Beggar (no trick)", _ => "Solo without" };
        int size = Taken(Contract(t));
        return "Take " + Names(Enumerable.Range((code - PickSet) * size, size).Select(k => t.Table[TalonSlot + k]));
    }

    protected override string TellCall(CardTable before, CardTable after, int code) => before.Stage switch
    {
        BuryStage => CardWords.IsTarot(code - Bury) ? $"lays the {Name(code - Bury)} away, face up" : "lays a card away",
        KingStage => $"calls the {Name(Card.Of(code - CallKing, 13))}",
        AnnounceStage => code == Done ? "has nothing more to say" : code < Kontra ? $"announces {ItemWord(code - Say)}" : $"says {KontraWord(Level(before, code - Kontra))} to {ItemWord(code - Kontra)}",
        RaiseStage => $"plays {Word(code == Done ? Contract(before) : code - Pass)}",
        PickStage => "takes " + Names(Enumerable.Range((code - PickSet) * Taken(Contract(before)), Taken(Contract(before))).Select(k => before.Table[TalonSlot + k])),
        _ => code == Pass ? "passes" : $"bids {Word(code - Pass)}",
    };

    protected override string? TableWord(int slot) => slot < 4 ? base.TableWord(slot) : "in the talon";

    protected override string HandText(CardTable t, Func<int, string> name)
    {
        int alone = Declarer(t), gain = t.Numbers[GainAt];
        if (alone < 0) return $"Klop. Points taken: {string.Join(", ", Enumerable.Range(0, t.Players).Select(s => $"{name(s)} {Whole(PointsOf(t, s))}"))}.{RadliText(t, name)}";
        int partner = Partner(t);
        string took = NoTricks(t) ? TricksOf(t, alone) == 0 ? "took no trick" : "took a trick" : Every(t) ? $"took {Count(TricksOf(t, alone), "trick")}" : $"took {Whole(PointsOf(t, alone) + (partner >= 0 ? PointsOf(t, partner) : 0))} of 70 points";
        string bonus = t.Numbers[BonusAt] != 0 ? $", with {Math.Abs(t.Numbers[BonusAt])} in bonuses {(t.Numbers[BonusAt] > 0 ? "for" : "against")} them" : "";
        string twice = t.Numbers[DoubledAt] == 1 ? ", doubled for a radl" : "";
        return $"{name(alone)} played {Word(Contract(t))}{(partner >= 0 ? $", with {name(partner)}," : "")} and {took}{bonus}{twice}: {(gain > 0 ? "+" : "−")}{Math.Abs(gain)}{(partner >= 0 ? " each" : "")}.{RadliText(t, name)}";
    }

    private static string RadliText(CardTable t, Func<int, string> name)
    {
        if (t.Numbers[SettledAt] > 0) return $" 100 off for each radl left: {string.Join(", ", Enumerable.Range(0, t.Players).Where(s => (t.Numbers[SettledAt] >> s * 6 & 63) > 0).Select(s => $"{name(s)} {t.Numbers[SettledAt] >> s * 6 & 63}"))}.";
        return "";
    }

    protected override string ScoreText(CardTable t, Func<int, string> name)
    {
        string owed = string.Join(", ", Enumerable.Range(0, t.Players).Where(s => Radli(t, s) > 0).Select(s => $"{name(s)} {Radli(t, s)}"));
        return base.ScoreText(t, name) + (owed.Length > 0 ? $" Radli: {owed}." : "");
    }

    /// <summary>What has been announced and doubled.</summary>
    private static string SaidText(CardTable t, Func<int, string> name)
    {
        string text = "";
        for (int x = 0; x < 6; x++)
        {
            if (x != Game && Sayer(t, x) >= 0) text += $"{name(Sayer(t, x))} announced {ItemWord(x)}{(Level(t, x) > 0 ? $", ×{1 << Level(t, x)}" : "")}. ";
            else if (x == Game && Level(t, x) > 0) text += $"The game counts ×{1 << Level(t, x)}. ";
        }
        return text;
    }

    protected override string Prompt(CardTable t, Func<int, string> name)
    {
        int alone = Declarer(t);
        switch (t.Stage)
        {
            case BidStage: return (Compulsory(t) ? "Compulsory klop: only solo without or higher may be bid. " : "") + (alone < 0 ? "Bid to play alone, or pass." : $"{name(alone)} bids {Word(Contract(t))}. Bid higher, or pass.");
            case RaiseStage: return $"You won the bidding with {Word(Contract(t))}. Play that, or name a higher game.";
            case KingStage: return $"You play {Word(Contract(t))}. Call a king: whoever holds it is your partner, and only they know.";
            case AnnounceStage: return $"{(alone == t.Turn ? "You play" : $"{name(alone)} plays")} {Word(Contract(t))}. {KingText(t, name)}{SaidText(t, name)}Announce bonuses, double the other side's, or say nothing.";
            case PickStage: return "Pick your cards from the talon. The rest goes to the others.";
            case BuryStage: return $"Lay {Count(t.Numbers[BuriesAt] - Buried(t), "card")} away, but no king, fool, mond or pagat: pick a card, then the stock.";
        }
        string rule = t.TrickCount == 0 || t.TrickFull ? "Your lead." : $"Follow suit, or play a tarok if you can't{(Negative(t) ? ". You must beat the trick if you can" : "")}.";
        if (alone < 0) return $"Klop: take as few points as you can. You have {Whole(PointsOf(t, t.Turn))}. {rule}";
        string who = alone == t.Turn ? "You play" : $"{name(alone)} plays";
        return $"{who} {Word(Contract(t))}. {KingText(t, name)}{SaidText(t, name)}{(NoTricks(t) || Every(t) ? "" : $"Points: your side {Whole(SidePoints(t, t.Turn))}. ")}{rule}";
    }

    private string KingText(CardTable t, Func<int, string> name) => King(t) < 0 ? ""
        : t.Numbers[ShownAt] > 0 ? Partner(t) >= 0 ? $"{name(Partner(t))} is {name(Declarer(t))}'s partner. " : $"{name(Declarer(t))} plays alone. "
        : t.Turn == Partner(t) ? $"You hold the {Name(King(t))}, so you are the secret partner. " : $"The {Name(King(t))} is called. ";

    protected override string SuitName(CardTable t, int suit) => suit < 4 ? base.SuitName(t, suit) : "taroks";
}
