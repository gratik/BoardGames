using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Konter a Matt, the national card game of Luxembourg, after the rules Wikipedia gives in English and
/// Luxembourgish:
/// <list type="bullet">
/// <item>24 cards from nine to ace, partners opposite. Ace 4, king 3, queen 2 and jack 1 make 40 points.</item>
/// <item>The queens of spades (the <em>Matt</em>), hearts and diamonds (the <em>Konters</em>) are always trumps, just
/// below the ace of trumps.</item>
/// <item>The player after the dealer names trumps from their first three cards, then everyone gets six.</item>
/// <item>Follow suit or play a trump; a trump led must be followed.</item>
/// <item>Whoever holds the Matt, both Konters or all three may say so before their first card: the hand then counts
/// 2, 2 or 3 instead of 1.</item>
/// <item>More than 20 points win. The winners cross out as many lines as the hand counts, and one more if the others
/// took no trick; losers who named trumps add as many. At 20 each only the side that named trumps adds lines.</item>
/// </list>
/// The first side with no lines left wins. If several players announce, the dearest one counts: the sources don't say.
/// </summary>
public sealed class KonterRules(Random random) : TrickRules(random)
{
    public KonterRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [4];
    public static readonly string[] Variants = ["Nine lines", "Five lines (a short match)", "Nine lines, drawn hands carried over"];
    public const int NameStage = 2;
    /// <summary>Codes: naming a trump suit (+ the suit), and announcing Konter, Matt or both (+ 0 to 2).</summary>
    public const int NameTrumps = 110, Announce = 120;
    private const int TrumpAt = CardTable.Free, WorthAt = CardTable.Free + 1, SaidAt = CardTable.Free + 2, CrossedAt = CardTable.Free + 3, AddedAt = CardTable.Free + 4;
    /// <summary>The score after the two sides' holds what is carried: scores last from hand to hand.</summary>
    private const int CarriedScore = 2;
    private static readonly int[] AllCards = [.. Suited(1, 9, 10, 11, 12, 13)];
    private static readonly int Matt = Card.Of(0, 12), HeartKonter = Card.Of(1, 12), DiamondKonter = Card.Of(2, 12);
    private static readonly string[] Calling = ["Konter", "Matt", "Konter a Matt"];

    public override GameType Type => GameType.Konter;
    protected override bool PlaysWith(int players) => players == 4;
    protected override bool Partners(int players) => true;
    protected override IReadOnlyList<int> PackCards => AllCards;

    public static int Lines(int variant) => variant == 1 ? 5 : 9;
    private static bool CarriesOver(CardTable t) => t.Variant == 2;
    /// <summary>What drawn hands have left for the winners of this one.</summary>
    public static int Carried(CardTable t) => CarriesOver(t) ? t.Score(CarriedScore) : 0;
    /// <summary>The lines a side still has to cross out. The score holds those it has crossed out, less any added.</summary>
    public static int Left(CardTable t, int side) => Lines(t.Variant) - t.Score(side);
    /// <summary>What the hand counts: 1, or 2 or 3 once something is announced.</summary>
    public static int Worth(CardTable t) => Math.Max(1, t.Numbers[WorthAt]);
    /// <summary>The seat that names trumps, and leads.</summary>
    private static int Forehand(CardTable t) => t.Next(t.Dealer);

    public override int Trumps(CardTable t) => t.Numbers[TrumpAt] - 1;
    public static bool IsMatador(int card) => Card.Rank(card) == 12 && Card.Suit(card) != 3;
    protected override int SuitOf(CardTable t, int card) => IsMatador(card) && Trumps(t) >= 0 ? Trumps(t) : Card.Suit(card);

    public override int Strength(CardTable t, int card) => Card.Rank(card) switch
    {
        1 => Card.Suit(card) == Trumps(t) ? 20 : 12,
        12 when IsMatador(card) => 18 - Card.Suit(card) * 2,
        13 => 10, 12 => 8, 11 => 6, 10 => 4, _ => 2,
    };
    public override int Points(CardTable t, int card) => CardPoints(card);
    public static int CardPoints(int card) => Card.Rank(card) switch { 1 => 4, 13 => 3, 12 => 2, 11 => 1, _ => 0 };

    // ── Deal and calls ──────────────────────────────────────────────

    protected override void DealHand(CardTable t, Random rng)
    {
        var pack = Shuffle(AllCards, rng);
        t.Hands[Forehand(t)].AddRange(Take(pack, 3));
        t.Stock.AddRange(pack);
        t.Stage = NameStage;
        t.Turn = Forehand(t);
    }

    protected override IReadOnlyList<int> Calls(CardTable t) => [.. Enumerable.Range(NameTrumps, 4)];

    protected override void Call(CardTable t, int code)
    {
        int suit = code - NameTrumps;
        t.Numbers[TrumpAt] = suit + 1;
        t.Plates[t.Turn] = CardWords.Plate("trumps", -1, suit);
        // The rest of the first packets of three, then the second ones.
        for (int k = 2; k <= 8; k++) t.Hands[(t.Dealer + k) % 4].AddRange(Take(t.Stock, 3));
        Lead(t, Forehand(t));
    }

    /// <summary>What the seat to move may announce: only before its first card, and only once.</summary>
    private static List<int> Announcements(CardTable t)
    {
        var hand = t.Hands[t.Turn];
        if (t.Stage != PlayStage || hand.Count < 6 || (t.Numbers[SaidAt] >> t.Turn & 1) == 1) return [];
        bool matt = hand.Contains(Matt), konter = hand.Contains(HeartKonter) && hand.Contains(DiamondKonter);
        var said = new List<int>();
        if (konter) said.Add(Announce);
        if (matt) said.Add(Announce + 1);
        if (matt && konter) said.Add(Announce + 2);
        return said;
    }

    public override IReadOnlyList<int> Moves(CardTable t) => [.. base.Moves(t), .. Announcements(t)];

    // ── Play ────────────────────────────────────────────────────────

    public override List<int> Legal(CardTable t)
    {
        var hand = t.Hands[t.Turn];
        if (t.TrickCount == 0 || t.TrickFull) return [.. hand];
        int led = SuitOf(t, t.Table[t.Leader]), trumps = Trumps(t);
        return hand.Any(c => SuitOf(t, c) == led) ? [.. hand.Where(c => SuitOf(t, c) is var s && (s == led || s == trumps))] : [.. hand];
    }

    // Trumping is allowed with the suit led still in hand, so it shows nothing.
    protected override bool ShowsVoid(CardTable t, int card) => SuitOf(t, card) is var s && s != SuitOf(t, t.Table[t.Leader]) && s != Trumps(t);

    public override void Play(CardTable t, int code)
    {
        if (t.Stage != PlayStage || code < Announce) { base.Play(t, code); return; }
        int what = code - Announce;
        t.Numbers[SaidAt] |= 1 << t.Turn;
        t.Numbers[WorthAt] = Math.Max(t.Numbers[WorthAt], what == 2 ? 3 : 2);
        t.Plates[t.Turn] = CardWords.Plate(Calling[what], -1, t.Turn == Forehand(t) ? Trumps(t) : -1);
        // Everyone now knows who holds them.
        int known = CardTable.InHand + t.Turn + 1;
        if (what != 0) t.Where[Matt] = known;
        if (what != 1) t.Where[HeartKonter] = t.Where[DiamondKonter] = known;
    }

    protected override void EndHand(CardTable t)
    {
        int ours = SidePoints(t, 0), worth = Worth(t), named = Forehand(t) % 2;
        if (ours == 20 && CarriesOver(t)) { t.AddScore(CarriedScore, worth); return; }
        int loser = ours > 20 ? 1 : ours < 20 ? 0 : named;
        if (ours != 20)
        {
            t.Numbers[CrossedAt] = worth + (SideTricks(t, loser) == 0 ? 1 : 0) + Carried(t);
            t.AddScore(1 - loser, t.Numbers[CrossedAt]);
            if (CarriesOver(t)) t.SetScore(CarriedScore, 0);
        }
        if (loser != named) return;
        t.Numbers[AddedAt] = worth;
        t.AddScore(named, -worth);
    }

    protected override int Winner(CardTable t) => Left(t, 0) <= 0 ? 0 : Left(t, 1) <= 0 ? 1 : -1;

    protected override double Value(CardTable t, int seat)
    {
        int side = seat % 2;
        return (t.Score(side) - t.Score(1 - side)) * 25 + SidePoints(t, seat);
    }

    // ── Words ───────────────────────────────────────────────────────

    protected override string Label(CardTable t, int code) => code >= Announce
        ? $"📣 {Calling[code - Announce]}: the hand counts {(code == Announce + 2 ? 3 : 2)}"
        : $"{Card.Suits[code - NameTrumps]} {Capital(Card.SuitWords[code - NameTrumps])}";

    protected override string Tell(CardTable before, CardTable after, int code) => code >= Announce ? $"announces {Calling[code - Announce]}" : base.Tell(before, after, code);
    protected override string TellCall(CardTable before, CardTable after, int code) => $"names {Card.SuitWords[code - NameTrumps]} as trumps";

    protected override string HandText(CardTable t, Func<int, string> name)
    {
        string Side(int side) => $"{name(side)} and {name(side + 2)}";
        int ours = SidePoints(t, 0), added = t.Numbers[AddedAt];
        if (ours == 20 && CarriesOver(t))
            return $"Twenty points each: nobody crosses out a line, and {Carried(t)} {(Carried(t) == 1 ? "is" : "are")} carried over to the next hand.";
        if (ours == 20) return $"Twenty points each: {Side(Forehand(t) % 2)} named trumps and add {Count(added, "line")}.";
        int winner = ours > 20 ? 0 : 1;
        bool all = SideTricks(t, 1 - winner) == 0;
        string took = all ? "every trick" : $"{Math.Max(ours, 40 - ours)} points";
        int drawn = t.Numbers[CrossedAt] - Worth(t) - (all ? 1 : 0);
        return $"{Side(winner)} took {took} and cross out {Count(t.Numbers[CrossedAt], "line")}{(drawn > 0 ? $", {drawn} of them carried over" : "")}.{(added > 0 ? $" {Side(1 - winner)} named trumps and add {added}." : "")}";
    }

    protected override string ScoreText(CardTable t, Func<int, string> name) => $"Lines left: {name(0)} and {name(2)} {Math.Max(0, Left(t, 0))}, {name(1)} and {name(3)} {Math.Max(0, Left(t, 1))}.";

    protected override string Prompt(CardTable t, Func<int, string> name)
    {
        string carried = Carried(t) > 0 ? $" The winners also take the {Count(Carried(t), "line")} carried over." : "";
        if (t.Stage == NameStage) return "Name trumps from your first three cards. The queens of spades, hearts and diamonds are always trumps." + carried;
        string counts = Worth(t) > 1 ? $" The hand counts {Worth(t)}." : "";
        return $"Trumps are {Card.SuitWords[Trumps(t)]}.{counts} Points: yours {SidePoints(t, t.Turn)}, theirs {SidePoints(t, t.Next(t.Turn))}. {Follow(t)}{(Announcements(t).Count > 0 ? " You may announce first." : "")}{carried}";
    }

    private string Follow(CardTable t)
    {
        if (t.TrickCount == 0 || t.TrickFull) return "Your lead.";
        int led = SuitOf(t, t.Table[t.Leader]);
        bool has = t.Hands[t.Turn].Any(c => SuitOf(t, c) == led);
        if (led == Trumps(t)) return has ? "A trump was led: play a trump." : "You have no trump: play any card.";
        return has ? $"Play {Card.SuitWords[led]} or a trump." : $"You have no {Card.SuitWords[led]}: play any card.";
    }

    // ── Computer player ─────────────────────────────────────────────

    /// <summary>The Easy computer never announces: saying so by chance would only cost it lines.</summary>
    protected override int Easy(CardTable t, IReadOnlyList<int> moves) => base.Easy(t, [.. moves.Where(c => c < Announce)]);

    protected override int CallPolicy(CardTable t, IReadOnlyList<int> moves, Random rng) => moves.MaxBy(code =>
    {
        int suit = code - NameTrumps;
        return t.Hands[t.Turn].Sum(c => c == Card.Of(suit, 1) ? 2.4 : IsMatador(c) ? 0 : Card.Suit(c) == suit ? 1 + Strength(t, c) * 0.03 : Card.Rank(c) == 1 ? 0.8 : 0);
    });

    protected override int Policy(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        if (moves[^1] < Announce) return base.Policy(t, moves, rng);
        // Announce the most it can with a hand that should win: about four sure tricks between trumps and aces.
        var hand = t.Hands[t.Turn];
        double power = hand.Sum(c => SuitOf(t, c) == Trumps(t) ? Strength(t, c) >= 16 ? 1.3 : 1 : Card.Rank(c) == 1 ? 0.7 : 0);
        return power >= 4.2 ? moves[^1] : base.Policy(t, [.. moves.Where(c => c < Announce)], rng);
    }

    protected override double WorthATrump => 3;
}
