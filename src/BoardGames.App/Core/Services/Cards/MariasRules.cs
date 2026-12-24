using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Mariáš, the favourite card game of Czechia and Slovakia, for three, as Pagat gives it:
/// <list type="bullet">
/// <item>32 German cards: ace, ten, king, over, under, 9, 8, 7. Aces and tens are worth 10 points and the last trick
/// 10. A king and over of one suit, a <em>mariáš</em>, is worth 20 when the over is played, 40 in trumps.</item>
/// <item>The player after the dealer picks trumps from their first seven cards, takes up the rest and buries two (no
/// ace or ten). They play alone: a suit game, or betl (take no trick) or durch (take them all), without trumps. The
/// others may take the talon over for a higher game.</item>
/// <item>Follow suit and beat the trick if you can; if you can't follow, trump, and overtrump if you can.</item>
/// <item>A suit game is won with more points than the others together. Winning the last trick with the seven of trumps
/// and taking a hundred points pay extra, and more if announced. Hearts count double, and so does each flek.</item>
/// </list>
/// </summary>
public sealed class MariasRules(Random random) : SoloRules(random)
{
    public MariasRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [3];
    public static readonly string[] Variants = ["6 deals", "12 deals", "24 deals"];
    public const int TrumpStage = 4, AnnounceStage = 5, ReplyStage = 6, FlekStage = 7;
    /// <summary>Contracts: a suit game, then those without trumps.</summary>
    public const int Suit = 1, Betl = 2, Durch = 3, OpenBetl = 4, OpenDurch = 5;
    public const int Good = 101, Flek = 102, PickTrumps = 110, Announce = 120; // Announce + contract × 4 + 1 for the seven + 2 for the hundred
    private const int TrumpAt = Own, ExtrasAt = Own + 1, FlekAt = Own + 2, QuietAt = Own + 3, MarriageAt = Own + 4, GainAt = Own + 7, LastAt = Own + 8, TrumpMarriageAt = Own + 9;
    private const int Seven = 1, Hundred = 2;
    private static readonly int[] AllCards = [.. Suited(1, 7, 8, 9, 10, 11, 12, 13)];

    public override GameType Type => GameType.Marias;
    public override Pack Pack => Pack.German;
    protected override bool PlaysWith(int players) => players == 3;
    protected override IReadOnlyList<int> PackCards => AllCards;
    public override int Deals(CardTable t) => t.Variant switch { 1 => 12, 2 => 24, _ => 6 };
    private static bool Plain(CardTable t) => Contract(t) > Suit;
    public override int Trumps(CardTable t) => Plain(t) ? -1 : t.Numbers[TrumpAt] - 1;
    public override int Strength(CardTable t, int card) => Card.Rank(card) switch { 1 => 14, 10 => Plain(t) ? 10 : 13, 13 => Plain(t) ? 13 : 12, 12 => Plain(t) ? 12 : 11, 11 => Plain(t) ? 11 : 10, var r => r };
    public override int Points(CardTable t, int card) => !Plain(t) && Card.Rank(card) is 1 or 10 ? 10 : 0;
    protected override bool Avoids(CardTable t, int seat) => Contract(t) is Betl or OpenBetl && seat == Declarer(t);
    /// <summary>The marriages a seat has shown, 20 or 40 each.</summary>
    public static int Marriages(CardTable t, int seat) => t.Numbers[MarriageAt + seat];

    protected override void DealHand(CardTable t, Random rng)
    {
        var pack = Shuffle(AllCards, rng);
        int fore = t.Next(t.Dealer);
        t.Hands[fore].AddRange(Take(pack, 7));
        t.Hands[t.Next(fore)].AddRange(Take(pack, 10));
        t.Hands[t.Dealer].AddRange(Take(pack, 10));
        t.Stock.AddRange(pack);
        SetDeclarer(t, fore);
        t.Stage = TrumpStage;
        t.Turn = fore;
    }

    protected override IReadOnlyList<int> Calls(CardTable t) => t.Stage switch
    {
        TrumpStage => [.. t.Hands[t.Turn].Select(Card.Suit).Distinct().Order().Select(s => PickTrumps + s)],
        AnnounceStage => Announcements(t),
        ReplyStage => [Good, .. Enumerable.Range(Contract(t) + 1, OpenDurch - Contract(t)).Where(c => c > Suit).Select(c => Announce + c * 4)],
        FlekStage => [Good, Flek],
        _ => base.Calls(t),
    };

    private static List<int> Announcements(CardTable t)
    {
        var some = new List<int>();
        var hand = t.Hands[t.Turn];
        int trumps = t.Numbers[TrumpAt] - 1;
        if (Contract(t) == 0 && !t.Stock.Any(IsSharp))
        {
            bool seven = hand.Contains(Card.Of(trumps, 7)), marriage = Enumerable.Range(0, 4).Any(s => hand.Contains(Card.Of(s, 12)) && hand.Contains(Card.Of(s, 13)));
            for (int x = 0; x < 4; x++) if ((seven || (x & Seven) == 0) && (marriage || (x & Hundred) == 0)) some.Add(Announce + Suit * 4 + x);
        }
        for (int c = Betl; c <= OpenDurch; c++) if (c >= Contract(t)) some.Add(Announce + c * 4);
        return some;
    }

    private static bool IsSharp(int card) => Card.Rank(card) is 1 or 10;

    protected override void AfterBury(CardTable t) => t.Stage = AnnounceStage;

    protected override void Call(CardTable t, int code)
    {
        int seat = t.Turn;
        switch (t.Stage)
        {
            case TrumpStage:
                t.Numbers[TrumpAt] = code - PickTrumps + 1;
                TakeTalon(t, seat); // the five cards left: twelve in hand
                return;
            case AnnounceStage:
                SetContract(t, (code - Announce) / 4);
                t.Numbers[ExtrasAt] = (code - Announce) % 4;
                t.Plates[seat] = Contract(t) == Suit ? CardWords.Plate("game", -1, t.Numbers[TrumpAt] - 1) : CardWords.Plate(Contract(t) is Betl or OpenBetl ? "misère" : "solo");
                t.Numbers[QuietAt] = 0;
                t.Stage = ReplyStage;
                t.Turn = t.Next(seat);
                return;
            case ReplyStage:
                if (code == Good)
                {
                    if (++t.Numbers[QuietAt] < 2) { t.Turn = t.Next(seat); return; }
                    t.Stage = FlekStage;
                    t.Numbers[QuietAt] = 0;
                    t.Turn = t.Next(Declarer(t));
                    return;
                }
                // Takes the game over: the talon, and a higher contract to announce after burying two.
                t.Plates[Declarer(t)] = 0;
                SetDeclarer(t, seat);
                SetContract(t, (code - Announce) / 4);
                t.Numbers[ExtrasAt] = 0;
                TakeTalon(t, seat);
                return;
            case FlekStage:
                bool alone = seat == Declarer(t);
                if (code == Flek)
                {
                    t.Numbers[FlekAt]++;
                    t.Numbers[QuietAt] = 0;
                    t.Plates[seat] = CardWords.Plate(alone ? "redouble" : "double");
                    if (t.Numbers[FlekAt] < 4) { t.Turn = alone ? t.Next(seat) : Declarer(t); return; }
                }
                else if (!alone && ++t.Numbers[QuietAt] < 2) { t.Turn = t.Next(seat) == Declarer(t) ? t.Next(t.Next(seat)) : t.Next(seat); return; }
                if (Contract(t) >= OpenBetl) t.Open = 1 << Declarer(t);
                Lead(t, Declarer(t));
                return;
            default: base.Call(t, code); return;
        }
    }

    /// <summary>Follow and beat it if you can; else trump, and overtrump if you can. An over goes before its king.</summary>
    public override List<int> Legal(CardTable t)
    {
        var hand = t.Hands[t.Turn];
        var legal = hand.ToList();
        if (t.TrickCount > 0 && t.TrickCount < t.Players)
        {
            var trick = t.Trick();
            int led = Card.Suit(trick[0].Card), trumps = Trumps(t), best = trick.First(x => x.Seat == Winning(t, trick)).Card;
            var follow = hand.Where(c => Card.Suit(c) == led).ToList();
            if (follow.Count > 0) legal = follow;
            else if (trumps >= 0 && hand.Where(c => Card.Suit(c) == trumps).ToList() is { Count: > 0 } ruff) legal = ruff;
            if (legal.Where(c => Beats(t, c, best)).ToList() is { Count: > 0 } beat) legal = beat;
        }
        if (Plain(t)) return legal;
        for (int s = 0; s < 4; s++)
        {
            int king = Card.Of(s, 13), over = Card.Of(s, 12);
            if (!legal.Contains(king) || !hand.Contains(over)) continue;
            legal.Remove(king);
            if (!legal.Contains(over)) legal.Add(over);
        }
        return legal;
    }

    public override void Play(CardTable t, int code)
    {
        if (t.Stage == PlayStage && !Plain(t) && Card.Rank(code) == 12 && t.Hands[t.Turn].Contains(Card.Of(Card.Suit(code), 13)))
        {
            bool trumps = Card.Suit(code) == Trumps(t);
            t.Numbers[MarriageAt + t.Turn] += trumps ? 40 : 20;
            if (trumps) t.Numbers[TrumpMarriageAt + t.Turn] = 1;
            t.Where[Card.Of(Card.Suit(code), 13)] = CardTable.InHand + t.Turn + 1;
        }
        base.Play(t, code);
    }

    protected override void AfterTrick(CardTable t, int winner, IReadOnlyList<(int Seat, int Card)> trick)
    {
        if (t.Hands[winner].Count > 0 || Plain(t)) return;
        AddPoints(t, winner, 10);
        t.Numbers[LastAt] = trick.First(x => x.Seat == winner).Card + 1;
    }

    protected override bool HandDone(CardTable t) => base.HandDone(t)
        || Contract(t) is Betl or OpenBetl && TricksOf(t, Declarer(t)) > 0
        || Contract(t) is Durch or OpenDurch && t.Piles.Sum() > TricksOf(t, Declarer(t));

    /// <summary>A side's points with its marriages.</summary>
    private int Total(CardTable t, int seat) => SidePoints(t, seat) + Enumerable.Range(0, 3).Where(s => Together(t, s, seat)).Sum(s => Marriages(t, s));

    /// <summary>The one marriage that may count towards a hundred.</summary>
    private static int BestMarriage(CardTable t, int seat) => t.Numbers[TrumpMarriageAt + seat] == 1 ? 40 : Math.Min(20, Marriages(t, seat));

    /// <summary>What each opponent pays the lone player (negative: is paid).</summary>
    private int Units(CardTable t)
    {
        int alone = Declarer(t), other = t.Next(alone), extras = t.Numbers[ExtrasAt];
        if (Plain(t))
        {
            bool won = Contract(t) is Betl or OpenBetl ? TricksOf(t, alone) == 0 : TricksOf(t, alone) == 10;
            int worth = Contract(t) switch { Betl => 5, Durch => 10, OpenBetl => 10, _ => 20 };
            return (won ? worth : -worth) << t.Numbers[FlekAt];
        }
        int mine = Total(t, alone), theirs = Total(t, other), units;
        int best = BestMarriage(t, alone), theirBest = Enumerable.Range(0, 3).Where(s => s != alone).Max(s => BestMarriage(t, s));
        if ((extras & Hundred) != 0)
        {
            // Announced: made, it pays 4 and doubles for each ten above; missed, one marriage counts, and it doubles for each ten short.
            int counted = SidePoints(t, alone) + best;
            units = counted >= 100 ? 4 << Math.Min(8, (mine - 100) / 10) : -(4 << Math.Min(8, (90 - counted) / 10));
        }
        else if (best > 0 && SidePoints(t, alone) + best >= 100) units = 2 << Math.Min(8, (mine - 100) / 10);
        else if (theirBest > 0 && SidePoints(t, other) + theirBest >= 100) units = -(2 << Math.Min(8, (theirs - 100) / 10));
        else units = mine > theirs ? 1 : -1;
        bool lastSeven = t.Numbers[LastAt] - 1 == Card.Of(Trumps(t), 7);
        if ((extras & Seven) != 0) units += lastSeven && t.Turn == alone ? 2 : -2;
        else if (lastSeven) units += t.Turn == alone ? 1 : -1;
        if (Trumps(t) == 1) units *= 2;
        return units << t.Numbers[FlekAt];
    }

    protected override void EndHand(CardTable t)
    {
        int alone = Declarer(t), units = Units(t);
        for (int s = 0; s < 3; s++) t.AddScore(s, s == alone ? 2 * units : -units);
        t.Numbers[GainAt] = units;
    }

    // ── Medium ──────────────────────────────────────────────────────

    private static double SuitPower(IReadOnlyCollection<int> hand, int s)
    {
        var ranks = hand.Where(c => Card.Suit(c) == s).Select(Card.Rank).ToHashSet();
        return ranks.Count * 2 + (ranks.Contains(1) ? 2 : 0) + (ranks.Contains(10) ? 1.5 : 0) + (ranks.Contains(12) && ranks.Contains(13) ? 4 : 0) + (ranks.Contains(7) ? 0.7 : 0);
    }

    /// <summary>About how surely a hand takes no trick.</summary>
    private static double BetlChance(IReadOnlyCollection<int> hand)
    {
        double risk = 0;
        for (int s = 0; s < 4; s++)
        {
            var ranks = hand.Where(c => Card.Suit(c) == s).Select(c => Card.Rank(c) == 1 ? 14 : Card.Rank(c)).Order().ToList();
            for (int k = 0; k < ranks.Count; k++) risk += Math.Max(0, ranks[k] - (8 + 2 * k)) * 0.11;
        }
        return Math.Max(0, 0.95 - risk);
    }

    protected override int CallPolicy(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        var hand = t.Hands[t.Turn];
        switch (t.Stage)
        {
            case TrumpStage: return moves.MaxBy(m => SuitPower(hand, m - PickTrumps));
            case BuryStage:
                if (Contract(t) == 0 && t.Numbers[TrumpAt] > 0)
                {
                    var plain = moves.Where(m => !IsSharp(m - Bury) && Card.Suit(m - Bury) != Trumps(t)).ToList();
                    if (plain.Count == 0) plain = moves.Where(m => !IsSharp(m - Bury)).ToList();
                    if (plain.Count == 0) return moves[0];
                    return plain.MinBy(m => hand.Count(c => Card.Suit(c) == Card.Suit(m - Bury)) * 3
                        + (Card.Rank(m - Bury) is 12 or 13 && hand.Contains(Card.Of(Card.Suit(m - Bury), 25 - Card.Rank(m - Bury))) ? 20 : 0));
                }
                return BuryPolicy(t, moves);
            case AnnounceStage:
                if (Contract(t) != 0 || !moves.Contains(Announce + Suit * 4)) return moves.First(m => m >= Announce + Betl * 4);
                int trumps = t.Numbers[TrumpAt] - 1, long_ = hand.Count(c => Card.Suit(c) == trumps), aces = hand.Count(IsSharp);
                int extras = 0;
                if (long_ >= 6 && moves.Contains(Announce + Suit * 4 + Seven)) extras |= Seven;
                if (hand.Contains(Card.Of(trumps, 12)) && hand.Contains(Card.Of(trumps, 13)) && aces >= 4 && long_ >= 5) extras |= Hundred;
                return Announce + Suit * 4 + extras;
            case ReplyStage:
                return moves.Contains(Announce + Betl * 4) && BetlChance(hand) > 0.72 ? Announce + Betl * 4 : Good;
            default:
                if (Plain(t) || t.Numbers[FlekAt] > 0) return Good;
                return hand.Count(c => Card.Suit(c) == Trumps(t)) >= 4 && hand.Count(IsSharp) >= 3 ? Flek : Good;
        }
    }

    protected override IReadOnlyList<int> Candidates(CardTable t, IReadOnlyList<int> moves, Random rng) =>
        t.Stage == BuryStage ? [Policy(t, moves, rng), .. moves.Where(m => Contract(t) != 0 || !IsSharp(m - Bury)).Take(5)]
        : t.Stage == FlekStage && t.Numbers[FlekAt] >= 2 ? [Good] : moves;

    protected override double Cost(CardTable t, int card) => Points(t, card) * 2 + Strength(t, card) * 0.5 + (Card.Suit(card) == Trumps(t) ? 9 : 0);

    // ── Words ───────────────────────────────────────────────────────

    private string ContractWord(CardTable t, int contract, int extras) => contract switch
    {
        Suit => $"{SuitName(t, t.Numbers[TrumpAt] - 1)}{((extras & Seven) != 0 ? ", the seven" : "")}{((extras & Hundred) != 0 ? ", a hundred" : "")}",
        Betl => "betl", Durch => "durch", OpenBetl => "open betl", _ => "open durch",
    };

    protected override string Label(CardTable t, int code) => code switch
    {
        Good => t.Stage == FlekStage ? "Leave it" : "Good", Flek => t.Turn == Declarer(t) ? "Double back" : "Flek (double)",
        < Announce => $"Trumps: {CardWords.Suit(Pack, code - PickTrumps)}",
        _ => t.Stage == ReplyStage ? $"Bad: play {ContractWord(t, (code - Announce) / 4, 0)}" : Capital(ContractWord(t, (code - Announce) / 4, (code - Announce) % 4)),
    };

    protected override string TellCall(CardTable before, CardTable after, int code) => code switch
    {
        Good => before.Stage == FlekStage ? "leaves it" : "says good", Flek => "doubles",
        >= Bury => "buries a card",
        < Announce => $"picks {CardWords.Suit(Pack, code - PickTrumps)} as trumps",
        _ => before.Stage == ReplyStage ? $"says bad, and takes over to play {ContractWord(before, (code - Announce) / 4, 0)}" : $"announces {ContractWord(before, (code - Announce) / 4, (code - Announce) % 4)}",
    };

    protected override string Tell(CardTable before, CardTable after, int code)
    {
        string text = base.Tell(before, after, code);
        int more = before.Stage == PlayStage ? Marriages(after, before.Turn) - Marriages(before, before.Turn) : 0;
        return more > 0 ? $"{text}, with a mariáš of {more}" : text;
    }

    protected override string HandText(CardTable t, Func<int, string> name)
    {
        int alone = Declarer(t), units = t.Numbers[GainAt];
        string took = Plain(t) ? $"took {Count(TricksOf(t, alone), "trick")}" : $"took {Total(t, alone)} points to {Total(t, t.Next(alone))}";
        return $"{name(alone)} played {ContractWord(t, Contract(t), t.Numbers[ExtrasAt])} and {took}: {Math.Abs(units)} {(units > 0 ? "from" : "to")} each of the others.";
    }

    protected override string Prompt(CardTable t, Func<int, string> name)
    {
        int alone = Declarer(t);
        switch (t.Stage)
        {
            case TrumpStage: return "Pick the trumps from your first seven cards. You get the rest afterwards.";
            case BuryStage: return $"Bury {Count(2 - Buried(t), "card")}: pick a card, then the talon.{(Contract(t) == 0 ? " An ace or ten there rules out a suit game." : "")}";
            case AnnounceStage: return "Announce what you play.";
            case ReplyStage: return $"{name(alone)} plays {ContractWord(t, Contract(t), t.Numbers[ExtrasAt])}. Good, or will you take over with something higher?";
            case FlekStage: return $"{(alone == t.Turn ? "You play" : $"{name(alone)} plays")} {ContractWord(t, Contract(t), t.Numbers[ExtrasAt])}{(t.Numbers[FlekAt] > 0 ? $", doubled {Count(t.Numbers[FlekAt], "time")}" : "")}. Double the stakes, or leave them?";
        }
        string who = alone == t.Turn ? "You play" : $"{name(alone)} plays";
        string points = Plain(t) ? "" : $"Points: your side {Total(t, t.Turn)}. ";
        return $"{who} {ContractWord(t, Contract(t), t.Numbers[ExtrasAt])}. {points}{(t.TrickCount is 0 or 3 ? "Your lead." : "Follow suit and beat the trick if you can; if you can't follow, trump.")}";
    }
}
