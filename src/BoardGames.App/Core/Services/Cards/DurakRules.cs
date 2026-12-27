using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Durak, "the fool", the best known card game of Russia and its neighbours, as Pagat gives it:
/// <list type="bullet">
/// <item>36 cards, six each, two to six players, and the next card turned up for trumps (with six players, the dealer's
/// last card). The holder of the lowest trump begins.</item>
/// <item>The attacker plays a card, and the defender beats it with a higher card of its suit or a trump. Then the
/// attacker, and the player beyond the defender, may add cards of any rank already lying there: six at most, and no more
/// than the defender had.</item>
/// <item>A defender who beats everything attacks next. One who can't, or won't, takes all the cards and misses that
/// turn. Everybody then draws up to six, the attacker first and the defender last.</item>
/// <item>In the passing game a defender who has beaten nothing yet may add a card of the same rank and pass the whole
/// attack on. In a third rule set, showing a trump of that rank is enough.</item>
/// <item>Four or six can play in two teams, sitting alternately. The teams take turns, passing over whoever has no cards
/// left, and the team left with cards loses.</item>
/// <item>When the stock is gone, players drop out as they run out of cards. The last one holding any is the fool.</item>
/// </list>
/// </summary>
public sealed class DurakRules(Random random) : CardRules(random)
{
    public DurakRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [2, 3, 4, 5, 6];
    public static readonly string[] Variants = ["Throwing in", "Passing on", "Passing on, or showing a trump", "Two teams (four or six players)"];
    public const int AttackStage = 1, DefendStage = 2, AddStage = 3;
    /// <summary>Codes: the attackers' "no more", taking the cards up, swapping the six of trumps for the turned card, showing a trump to pass the attack on, beating attack k (× 100), and passing the attack on.</summary>
    public const int Done = 95, TakeUp = 96, Swap = 97, Show = 98, Beat = 100, PassOn = 2000;
    private const int TrumpAt = CardTable.Free, AttackerAt = CardTable.Free + 1, DefenderAt = CardTable.Free + 2, LimitAt = CardTable.Free + 3, DoneAt = CardTable.Free + 4,
        TakingAt = CardTable.Free + 5, FirstOutAt = CardTable.Free + 6, FoolAt = CardTable.Free + 7, OutAt = CardTable.Free + 8, ShownAt = CardTable.Free + 9;
    private static readonly int[] AllCards = [.. Suited(1, 6, 7, 8, 9, 10, 11, 12, 13)];
    private const int Most = 6;

    public override GameType Type => GameType.Durak;
    protected override bool PlaysWith(int players) => players is >= 2 and <= 6;
    /// <summary>Whether the seats play in two teams, every other seat together.</summary>
    private static bool Teams(CardTable t) => t.Variant == 3 && t.Players is (4 or 6);
    protected override bool Partners(CardTable t) => Teams(t);
    protected override string SideNames(CardTable t, int seat, Func<int, string> name) => t.Players == 6 ? $"{name(seat)}, {name(seat + 2)} and {name(seat + 4)}" : base.SideNames(t, seat, name);

    public static int Trumps(CardTable t) => t.Numbers[TrumpAt];
    public static int Attacker(CardTable t) => t.Numbers[AttackerAt];
    public static int Defender(CardTable t) => t.Numbers[DefenderAt];
    private static bool Taking(CardTable t) => t.Numbers[TakingAt] == 1;
    private static int Rank(int card) => Card.Rank(card) == 1 ? 14 : Card.Rank(card);
    private static bool Out(CardTable t, int seat) => (t.Numbers[OutAt] >> seat & 1) == 1;

    /// <summary>The next seat still in the game.</summary>
    private static int After(CardTable t, int seat)
    {
        int s = seat;
        do s = (s + 1) % t.Players; while (Out(t, s) && s != seat);
        return s;
    }

    /// <summary>The next of a seat's own team still in the game; itself when it is the last.</summary>
    private static int Mate(CardTable t, int seat)
    {
        int s = seat;
        do s = (s + 2) % t.Players; while (Out(t, s) && s != seat);
        return s;
    }
    /// <summary>The other player who may add to the attack.</summary>
    private static int Helper(CardTable t) => Teams(t) ? Mate(t, Attacker(t)) : After(t, Defender(t));

    /// <summary>Attack k lies in place 2k of the table, and the card that beat it in 2k + 1.</summary>
    private static int Attacks(CardTable t) => Enumerable.Range(0, Most).Count(k => t.Table[2 * k] >= 0);
    private static IEnumerable<int> Open(CardTable t) => Enumerable.Range(0, Most).Where(k => t.Table[2 * k] >= 0 && t.Table[2 * k + 1] < 0);

    public static bool Beats(CardTable t, int card, int attack) =>
        Card.Suit(card) == Card.Suit(attack) ? Rank(card) > Rank(attack) : Card.Suit(card) == Trumps(t);

    protected override int SortKey(CardTable t, int card) => (Card.Suit(card) == Trumps(t) ? 9 : SuitOrder(Card.Suit(card))) * 20 + Rank(card);

    protected override void DealHand(CardTable t, Random rng)
    {
        var pack = Shuffle(AllCards, rng);
        for (int k = 1; k <= t.Players; k++) t.Hands[(t.Dealer + k) % t.Players].AddRange(Take(pack, 6));
        if (pack.Count > 0)
        {
            t.Turned = Take(pack, 1)[0];
            t.Where[t.Turned] = CardTable.Gone; // nobody holds it yet
            t.Numbers[TrumpAt] = Card.Suit(t.Turned);
        }
        else
        {
            // Six players have the whole pack: the dealer's last card is shown for trumps.
            int shown = t.Hands[t.Dealer][^1];
            t.Where[shown] = CardTable.InHand + t.Dealer + 1;
            t.Numbers[TrumpAt] = Card.Suit(shown);
        }
        t.Stock.AddRange(pack);
        int first = Enumerable.Range(0, t.Players).MinBy(s => t.Hands[s].Where(c => Card.Suit(c) == Trumps(t)).Select(Rank).DefaultIfEmpty(99).Min());
        Begin(t, first);
    }

    private static void Begin(CardTable t, int attacker, int defender = -1)
    {
        t.ClearTable();
        Array.Clear(t.Plates);
        t.Numbers[AttackerAt] = attacker;
        t.Numbers[DefenderAt] = defender >= 0 ? defender : After(t, attacker);
        t.Numbers[LimitAt] = Math.Min(Most, t.Hands[Defender(t)].Count);
        t.Numbers[DoneAt] = t.Numbers[TakingAt] = t.Numbers[ShownAt] = 0;
        t.Plates[attacker] = CardWords.Plate("attacks");
        t.Plates[Defender(t)] = CardWords.Plate("defends");
        t.Stage = AttackStage;
        t.Turn = attacker;
    }

    // ── Moves ───────────────────────────────────────────────────────

    public override IReadOnlyList<int> Moves(CardTable t)
    {
        var hand = t.Hands[t.Turn];
        var moves = new List<int>();
        switch (t.Stage)
        {
            case AttackStage: moves.AddRange(hand); break;
            case AddStage:
                moves.AddRange(Additions(t, t.Turn));
                moves.Add(Done);
                break;
            default:
                foreach (int k in Open(t)) moves.AddRange(hand.Where(c => Beats(t, c, t.Table[2 * k])).Select(c => Beat * (k + 1) + c));
                if (MayPassOn(t)) moves.AddRange(hand.Where(c => Rank(c) == Rank(t.Table[0])).Select(c => PassOn + c));
                if (MayShow(t)) moves.Add(Show);
                moves.Add(TakeUp);
                break;
        }
        if (t.Turned >= 0 && Card.Rank(t.Turned) != 6 && hand.Contains(Card.Of(Trumps(t), 6))) moves.Add(Swap);
        return moves;
    }

    private static List<int> Additions(CardTable t, int seat)
    {
        if (Attacks(t) >= t.Numbers[LimitAt]) return [];
        var ranks = t.Table.Where(c => c >= 0).Select(Card.Rank).ToHashSet();
        return t.Hands[seat].Where(c => ranks.Contains(Card.Rank(c))).ToList();
    }

    private static bool MayPassOn(CardTable t) => t.Variant is 1 or 2 && Enumerable.Range(0, Most).All(k => t.Table[2 * k + 1] < 0)
        && t.Hands[After(t, t.Turn)].Count > Attacks(t) && Attacks(t) < Most;

    /// <summary>The trump of the rank attacked with, which may be shown once instead of played.</summary>
    private static int Match(CardTable t) => Card.Of(Trumps(t), Card.Rank(t.Table[0]));
    private static bool MayShow(CardTable t) => t.Variant == 2 && t.Numbers[ShownAt] == 0 && Enumerable.Range(0, Most).All(k => t.Table[2 * k + 1] < 0)
        && t.Hands[t.Turn].Contains(Match(t)) && t.Hands[After(t, t.Turn)].Count >= Attacks(t);

    /// <summary>The defender becomes the attacker of the next player.</summary>
    private static void HandOn(CardTable t, int seat)
    {
        t.Numbers[AttackerAt] = seat;
        t.Numbers[DefenderAt] = After(t, seat);
        t.Numbers[LimitAt] = Math.Min(Most, t.Hands[Defender(t)].Count);
        Array.Clear(t.Plates);
        t.Plates[seat] = CardWords.Plate("attacks");
        t.Plates[Defender(t)] = CardWords.Plate("defends");
        t.Turn = Defender(t);
    }

    public override void Play(CardTable t, int code)
    {
        int seat = t.Turn;
        if (code == Swap)
        {
            int six = Card.Of(Trumps(t), 6);
            t.Hands[seat].Remove(six);
            t.Hands[seat].Add(t.Turned);
            t.Where[t.Turned] = CardTable.InHand + seat + 1;
            t.Where[six] = CardTable.Gone;
            t.Turned = six;
            return;
        }
        if (code == TakeUp) { t.Numbers[TakingAt] = 1; t.Plates[seat] = CardWords.Plate("takes"); Ask(t); return; }
        if (code == Done) { t.Numbers[DoneAt] |= 1 << seat; Ask(t); return; }
        if (code == Show)
        {
            t.Where[Match(t)] = CardTable.InHand + seat + 1;
            t.Numbers[ShownAt] = 1;
            HandOn(t, seat);
            return;
        }
        int card = code % 100;
        t.Hands[seat].Remove(card);
        t.Where[card] = CardTable.Gone;
        if (code >= PassOn)
        {
            t.Table[2 * Attacks(t)] = card;
            HandOn(t, seat);
        }
        else if (code >= Beat)
        {
            t.Table[2 * (code / 100 - 1) + 1] = card;
            if (Open(t).Any()) return;
            t.Numbers[DoneAt] = 0; // there may be new ranks to add
            Ask(t);
        }
        else
        {
            t.Table[2 * Attacks(t)] = card;
            t.Numbers[DoneAt] = 0;
            if (Taking(t)) { Ask(t); return; }
            t.Stage = DefendStage;
            t.Turn = Defender(t);
        }
    }

    /// <summary>Asks the attacker and the player beyond the defender for another card; when neither has one to add, the round is over.</summary>
    private void Ask(CardTable t)
    {
        t.Stage = AddStage;
        if (t.Hands[Defender(t)].Count > 0 || Taking(t))
            foreach (int seat in new[] { Attacker(t), Helper(t) })
            {
                if (seat == Defender(t) || (t.Numbers[DoneAt] >> seat & 1) == 1 || Additions(t, seat).Count == 0) continue;
                t.Turn = seat;
                return;
            }
        EndRound(t);
    }

    private void EndRound(CardTable t)
    {
        int attacker = Attacker(t), defender = Defender(t);
        bool took = Taking(t);
        foreach (int c in t.Table.Where(c => c >= 0).ToList())
        {
            t.Where[c] = took ? CardTable.InHand + defender + 1 : CardTable.Gone;
            if (took) t.Hands[defender].Add(c);
        }
        // Drawing: the attacker first, then round the table, and the defender last.
        for (int k = 0; k <= t.Players; k++)
        {
            int seat = k == t.Players ? defender : (attacker + k) % t.Players;
            if (seat == defender && k < t.Players || Out(t, seat)) continue;
            while (t.Hands[seat].Count < 6 && (t.Stock.Count > 0 || t.Turned >= 0))
            {
                if (t.Stock.Count > 0) { t.Hands[seat].AddRange(Take(t.Stock, 1)); continue; }
                t.Hands[seat].Add(t.Turned);
                t.Where[t.Turned] = CardTable.InHand + seat + 1;
                t.Turned = -1;
            }
        }
        for (int k = 0; k < t.Players; k++)
        {
            int seat = (attacker + k) % t.Players;
            if (Out(t, seat) || t.Hands[seat].Count > 0) continue;
            t.Numbers[OutAt] |= 1 << seat;
            if (t.Numbers[FirstOutAt] == 0) t.Numbers[FirstOutAt] = seat + 1;
        }
        var left = Enumerable.Range(0, t.Players).Where(s => !Out(t, s)).ToList();
        if (Teams(t))
        {
            // The team of whoever defended is next: they attack, or miss the turn if the cards were taken.
            if (left.Any(s => s % 2 == 0) && left.Any(s => s % 2 == 1))
            {
                int rival = Mate(t, attacker), next = took || Out(t, defender) ? Mate(t, defender) : defender;
                if (took) Begin(t, rival, next); else Begin(t, next, rival);
                for (int s = 0; s < t.Players; s++) if (Out(t, s)) t.Plates[s] = CardWords.Plate("out");
                return;
            }
        }
        else if (left.Count > 1)
        {
            int next = took ? After(t, defender) : Out(t, defender) ? After(t, defender) : defender;
            Begin(t, next);
            for (int s = 0; s < t.Players; s++) if (Out(t, s)) t.Plates[s] = CardWords.Plate("out");
            return;
        }
        t.ClearTable();
        Array.Clear(t.Plates);
        t.Numbers[FoolAt] = left.Count == 1 ? left[0] + 1 : 0;
        t.Stage = DealStage;
        t.Turn = t.Next(t.Dealer);
        // The team without cards wins; its side is its first seat.
        if (Teams(t)) { t.SetScore(0, left.Count == 0 ? -2 : 2 - left[0] % 2); return; }
        // One hand is a game. With two the other player wins; with more, the one who was out first.
        t.SetScore(0, left.Count == 0 && t.Players == 2 ? -2 : t.Players == 2 ? 2 - left[0] : t.Numbers[FirstOutAt]);
    }

    protected override int Winner(CardTable t) => t.Score(0) switch { 0 => -1, -2 => -2, var s => s - 1 };

    protected override (int Card, int Cell)? PlayedTo(CardTable t, int code)
    {
        if (code is Done or TakeUp or Swap or Show) return null;
        int slot = code >= PassOn || code < Beat ? 2 * Attacks(t) : 2 * (code / 100 - 1) + 1;
        return (code % 100, CardTable.TableCell(slot));
    }

    protected override bool MayHold(CardTable t, int seat, int card) => true;

    // ── The computer ────────────────────────────────────────────────

    /// <summary>What a card is worth keeping: its rank, and much more for a trump.</summary>
    private static double Keep(CardTable t, int card) => Rank(card) + (Card.Suit(card) == Trumps(t) ? 11 : 0);

    protected override double Value(CardTable t, int seat)
    {
        if (t.Stage != DealStage) return -t.Hands[seat].Count;
        if (Teams(t)) return t.Score(0) == -2 ? 0 : t.Score(0) == seat % 2 + 1 ? 4 : -10;
        if (t.Numbers[FoolAt] == seat + 1) return -10;
        return t.Numbers[FirstOutAt] == seat + 1 ? 4 : 2; // not being the fool is what matters
    }

    protected override int Policy(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        if (moves.Contains(Swap)) return Swap;
        if (moves.Contains(Show)) return Show;
        var hand = t.Hands[t.Turn];
        bool late = t.Stock.Count == 0;
        if (t.Stage == AttackStage) return moves.MinBy(c => Keep(t, c) - (hand.Count(x => Card.Rank(x) == Card.Rank(c)) - 1) * 1.5);
        if (t.Stage == AddStage)
        {
            // Cheap cards go in, more freely when the pack is nearly out; a taker is not given trumps.
            var cards = moves.Where(m => m != Done).ToList();
            if (cards.Count == 0) return Done;
            int best = cards.MinBy(c => Keep(t, c));
            return Keep(t, best) <= (late ? 15 : Taking(t) ? 10 : 11.5) ? best : Done;
        }
        var pass = moves.Where(m => m >= PassOn).ToList();
        if (pass.Count > 0 && pass.MinBy(m => Keep(t, m % 100)) is var p && Keep(t, p % 100) < 20) return p;
        // Every open attack has to be beaten: see what that costs with the cheapest cards.
        var spare = hand.ToList();
        double cost = 0;
        int first = TakeUp;
        foreach (int k in Open(t))
        {
            var beats = spare.Where(c => Beats(t, c, t.Table[2 * k])).ToList();
            if (beats.Count == 0) return TakeUp;
            int c = beats.MinBy(c => Keep(t, c));
            spare.Remove(c);
            cost += Math.Max(0, Keep(t, c) - 13);
            if (first == TakeUp) first = Beat * (k + 1) + c;
        }
        double price = t.Table.Where(c => c >= 0).Sum(c => Math.Max(0.5, 11 - Keep(t, c)) * 0.5) + 3; // the junk that taking would bring
        return late || cost <= price + 3 ? first : TakeUp;
    }

    protected override int Samples => 60;

    // ── Words ───────────────────────────────────────────────────────

    protected override string Label(CardTable t, int code) => code switch
    {
        Done => "No more cards", TakeUp => "Take the cards", Swap => $"Swap the 6 of trumps for the {Name(t.Turned)}", Show => $"Show the {Name(Match(t))} to pass the attack on", _ => "Play",
    };

    protected override string Tell(CardTable before, CardTable after, int code)
    {
        if (code == Swap) return $"swaps the 6 of trumps for the {Name(before.Turned)}";
        if (code == Show) return $"shows the {Name(Match(before))} and passes the attack on";
        if (code == Done) return "adds no more";
        if (code == TakeUp) return "takes the cards";
        int card = code % 100;
        if (code >= PassOn) return $"passes the attack on with the {Name(card)}";
        if (code >= Beat) return $"beats the {Name(before.Table[2 * (code / 100 - 1)])} with the {Name(card)}";
        return before.Stage == AttackStage ? $"attacks with the {Name(card)}" : $"adds the {Name(card)}";
    }

    protected override string? TableWord(int slot) => slot >= 2 * Most ? null : slot % 2 == 0 ? "attacking" : "defending";
    protected override string ScoreText(CardTable t, Func<int, string> name) => "";
    protected override string HandText(CardTable t, Func<int, string> name) => Teams(t) ? t.Score(0) == -2 ? "Both teams are out." : $"{SideNames(t, 2 - t.Score(0), name)} are left with cards." : t.Numbers[FoolAt] > 0 ? $"{name(t.Numbers[FoolAt] - 1)} is the fool." : "Nobody is the fool this time.";

    protected override string Prompt(CardTable t, Func<int, string> name)
    {
        int left = t.Stock.Count + (t.Turned >= 0 ? 1 : 0);
        string start = $"Trumps are {Card.SuitWords[Trumps(t)]}. {(left > 0 ? $"{Count(left, "card")} to draw. " : "")}";
        return start + t.Stage switch
        {
            AttackStage => $"Attack {name(Defender(t))} with any card.",
            AddStage => $"{(Taking(t) ? $"{name(Defender(t))} takes the cards. " : "")}Add a card of a rank on the table, or say no more.",
            _ => $"Beat the attack with a higher card of its suit or a trump{(MayPassOn(t) ? ", pass it on with a card of its rank" : "")}, or take the cards.",
        };
    }
}
