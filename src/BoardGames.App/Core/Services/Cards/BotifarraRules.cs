using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Botifarra, the partnership trick game of Catalonia and Andorra: 48 Latin cards, 72 points,
/// four duties at the table, and a hand doubled from Contra through Sant Vicenç.
/// </summary>
public sealed class BotifarraRules(Random random) : TrickRules(random)
{
    public BotifarraRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [4];
    public static readonly string[] Variants =
        ["Every duty (to 101)", "Free discards (to 101)", "Every duty (to 51, a short match)"];

    public const int NameStage = 2, DoubleStage = 3;
    public const int NameTrumps = 110, Botifarra = 114, LeavePartner = 115;
    public const int Double = 120, No = 121;

    private const int TrumpAt = CardTable.Free, NamerAt = CardTable.Free + 1,
        DoublerAt = CardTable.Free + 2, DoubledAt = CardTable.Free + 3,
        AskedAt = CardTable.Free + 4, GainAt = CardTable.Free + 5;
    private static readonly int[] AllCards = [.. Suited(1, 2, 3, 4, 5, 6, 7, 8, 9, 11, 12, 13)];

    public override GameType Type => GameType.Botifarra;
    public override Pack Pack => Pack.Latin;
    protected override bool PlaysWith(int players) => players == 4;
    protected override bool Partners(int players) => true;
    protected override IReadOnlyList<int> PackCards => AllCards;

    public static int Target(CardTable t) => t.Variant == 2 ? 51 : 101;
    public static int Doubling(CardTable t) => t.Numbers[DoubledAt];
    public static int Namer(CardTable t) => t.Numbers[NamerAt] - 1;
    public static int Doubler(CardTable t) => t.Numbers[DoublerAt] - 1;
    public override int Trumps(CardTable t) => t.Numbers[TrumpAt] == 5 ? -1 : t.Numbers[TrumpAt] - 1;

    /// <summary>The nine, the ace, king, horse and jack, then the rest down to the two.</summary>
    public override int Strength(CardTable t, int card) => Card.Rank(card) switch { 9 => 15, 1 => 14, var rank => rank };

    public override int Points(CardTable t, int card) => CardPoints(card);
    /// <summary>The cards make 60 points, and the twelve tricks the other 12.</summary>
    protected override int PointsPerTrick => 1;
    public static int CardPoints(int card) => Card.Rank(card) switch
    {
        9 => 5,
        1 => 4,
        13 => 3,
        12 => 2,
        11 => 1,
        _ => 0,
    };

    public static int Worth(CardTable t)
    {
        int worth = 1 << Doubling(t);
        if (t.Numbers[TrumpAt] == 5) worth *= 2;
        return worth;
    }

    protected override void DealHand(CardTable t, Random rng)
    {
        var pack = Shuffle(AllCards, rng);
        for (int round = 0; round < 3; round++)
            for (int k = 1; k <= 4; k++)
                t.Hands[(t.Dealer + k) % 4].AddRange(Take(pack, 4));
        t.Stage = NameStage;
        t.Turn = t.Dealer;
    }

    protected override IReadOnlyList<int> Calls(CardTable t)
    {
        if (t.Stage == NameStage)
        {
            var names = new List<int>();
            for (int suit = 0; suit < 4; suit++) names.Add(NameTrumps + suit);
            names.Add(Botifarra);
            if (t.Turn == t.Dealer && t.Numbers[NamerAt] == 0) names.Add(LeavePartner);
            return names;
        }
        if (t.Stage == DoubleStage) return [Double, No];
        return [];
    }

    protected override void Call(CardTable t, int code)
    {
        if (t.Stage == NameStage)
        {
            if (code == LeavePartner)
            {
                t.Plates[t.Turn] = CardWords.Plate("pass");
                t.Turn = t.Next(t.Next(t.Dealer));
                t.Numbers[NamerAt] = t.Turn + 1;
                return;
            }

            int namer = t.Turn;
            t.Numbers[NamerAt] = namer + 1;
            if (code == Botifarra)
            {
                t.Numbers[TrumpAt] = 5;
                t.Plates[namer] = CardWords.Plate("no trumps");
            }
            else
            {
                int suit = code - NameTrumps;
                t.Numbers[TrumpAt] = suit + 1;
                t.Plates[namer] = CardWords.Plate("trumps", -1, suit);
            }
            t.Stage = DoubleStage;
            t.Turn = t.Next(namer);
            return;
        }

        if (t.Stage == DoubleStage)
        {
            if (code == Double)
            {
                t.Numbers[DoubledAt]++;
                t.Numbers[DoublerAt] = t.Turn + 1;
                t.Plates[t.Turn] = t.Numbers[DoubledAt] switch
                {
                    1 => CardWords.Plate("Contra"),
                    2 => CardWords.Plate("Recontra"),
                    _ => CardWords.Plate("Sant Vicenç"),
                };
                t.Numbers[AskedAt] = 0;
                if (t.Numbers[DoubledAt] == 3)
                {
                    Lead(t, t.Next(t.Dealer));
                }
                else
                {
                    t.Turn = t.Next(t.Turn);
                }
                return;
            }

            t.Numbers[AskedAt]++;
            if (t.Numbers[AskedAt] < 2)
            {
                t.Turn = t.Next(t.Next(t.Turn));
            }
            else
            {
                Lead(t, t.Next(t.Dealer));
            }
        }
    }

    public override List<int> Legal(CardTable t)
    {
        var hand = t.Hands[t.Turn];
        if (t.TrickCount == 0 || t.TrickFull) return [.. hand];

        // Follow suit.
        int led = SuitOf(t, t.Table[t.Leader]), best = WinningCard(t);
        List<int> allowed = [.. hand.Where(c => SuitOf(t, c) == led)];
        bool follows = allowed.Count > 0, partner = PartnerIsWinning(t);
        if (!follows) allowed = [.. hand];

        // Win the trick, unless your partner is winning it.
        List<int> wins = [.. allowed.Where(c => Beats(t, c, best))];
        if (!partner && wins.Count > 0) return wins;
        if (t.Variant == 1) return allowed;

        // Otherwise the lowest card of a suit. A counting card may go to a partner, or be risked by the second to play.
        bool counting = partner || t.TrickCount == 1 && !follows;
        return [.. allowed.Where(c => counting && CardPoints(c) > 0 || wins.Contains(c)
            || allowed.All(other => Card.Suit(other) != Card.Suit(c) || Strength(t, other) >= Strength(t, c)))];
    }

    private bool PartnerIsWinning(CardTable t)
    {
        if (t.TrickCount == 0) return false;
        var trick = t.Trick();
        int winning = Winning(t, trick);
        return winning % 2 == t.Turn % 2;
    }

    private int WinningCard(CardTable t)
    {
        var trick = t.Trick();
        int winning = Winning(t, trick);
        foreach (var played in trick)
            if (played.Seat == winning) return played.Card;
        return trick[0].Card;
    }

    protected override void EndHand(CardTable t)
    {
        int ours = SidePoints(t, 0);
        t.Numbers[GainAt] = 0;
        if (ours == 36) return;
        int side = ours > 36 ? 0 : 1;
        int gain = (Math.Abs(ours - 36)) * Worth(t);
        t.AddScore(side, gain);
        t.Numbers[GainAt] = gain;
    }

    protected override int Winner(CardTable t) =>
        t.Score(0) >= Target(t) ? 0 : t.Score(1) >= Target(t) ? 1 : -1;

    protected override double Value(CardTable t, int seat)
    {
        int side = seat % 2;
        int match = t.Score(side) - t.Score(1 - side);
        if (t.Stage == DealStage) return match;
        int points = SidePoints(t, side) - SidePoints(t, 1 - side);
        return match + points / 2.0 * Worth(t);
    }

    protected override double Cost(CardTable t, int card) =>
        Points(t, card) * 3 + Strength(t, card) * 0.35 +
        (SuitOf(t, card) == Trumps(t) ? 10 : 0);
    protected override double WorthATrump => 5;

    protected override int Easy(CardTable t, IReadOnlyList<int> moves)
    {
        if (t.Stage == DoubleStage) return No;
        return base.Easy(t, moves);
    }

    protected override int CallPolicy(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        if (t.Stage == NameStage)
            return NameCall(t, moves);

        if (t.Stage == DoubleStage)
        {
            double power = HandPower(t, Trumps(t));
            int level = Doubling(t);
            if ((level == 0 && power > 24) ||
                (level == 1 && power > 30) ||
                (level == 2 && power > 34))
                return Double;
            return No;
        }
        return moves[0];
    }

    private int NameCall(CardTable t, IReadOnlyList<int> moves)
    {
        int bestSuit = 0, bestValue = -100;
        for (int suit = 0; suit < 4; suit++)
        {
            int value = 0, length = 0;
            foreach (int card in t.Hands[t.Turn])
            {
                if (Card.Suit(card) != suit) continue;
                length++;
                int rank = Card.Rank(card);
                if (rank == 9) value += 5;
                else if (rank == 1) value += 4;
                else if (rank == 13) value += 3;
                else if (rank == 12) value += 2;
                else if (rank == 11) value += 1;
            }
            if (length >= 5) value += 3;
            if (value > bestValue) { bestValue = value; bestSuit = suit; }
        }

        int nines = 0, aces = 0, suitCount = 0;
        var seen = new bool[4];
        foreach (int card in t.Hands[t.Turn])
        {
            seen[Card.Suit(card)] = true;
            if (Card.Rank(card) == 9) nines++;
            if (Card.Rank(card) == 1) aces++;
        }
        foreach (bool suit in seen) if (suit) suitCount++;
        bool botifarra = nines >= 3 || nines >= 2 && aces >= 3 && suitCount >= 3;

        if (t.Turn == t.Dealer && t.Numbers[NamerAt] == 0)
        {
            int longest = 0;
            bool strong = false;
            for (int suit = 0; suit < 4; suit++)
            {
                int length = 0;
                foreach (int card in t.Hands[t.Turn])
                    if (Card.Suit(card) == suit) length++;
                if (length > longest) longest = length;
            }
            for (int suit = 0; suit < 4; suit++)
                foreach (int card in t.Hands[t.Turn])
                    if (Card.Suit(card) == suit && (Card.Rank(card) == 9 || Card.Rank(card) == 1))
                        strong = true;
            if (longest < 4 || !strong) return LeavePartner;
        }

        if (botifarra) return Botifarra;
        return NameTrumps + bestSuit;
    }

    private double HandPower(CardTable t, int trumps)
    {
        double power = 0;
        foreach (int card in t.Hands[t.Turn])
        {
            int rank = Card.Rank(card);
            if (rank == 9) power += 5;
            else if (rank == 1) power += Card.Suit(card) == trumps ? 5 : 4;
            else if (rank == 13) power += 3;
            else if (rank == 12) power += 2;
            else if (rank == 11) power += 1;
        }
        int longSuit = 0;
        if (trumps >= 0)
            for (int suit = 0; suit < 4; suit++)
            {
                int count = 0;
                foreach (int card in t.Hands[t.Turn])
                    if (Card.Suit(card) == suit) count++;
                if (count > longSuit) longSuit = count;
            }
        if (longSuit >= 5) power += 3;
        return power;
    }

    protected override string Label(CardTable t, int code) => code switch
    {
        LeavePartner => "Leave it to my partner",
        Botifarra => "Botifarra",
        Double => t.Numbers[DoubledAt] == 0 ? "Contra" :
                  t.Numbers[DoubledAt] == 1 ? "Recontra" : "Sant Vicenç",
        No => "No",
        >= NameTrumps and <= 113 => Capital(SuitName(t, code - NameTrumps)),
        _ => base.Label(t, code),
    };

    protected override string TellCall(CardTable before, CardTable after, int code)
    {
        if (code == LeavePartner) return "leaves the choice to the partner";
        if (code == Botifarra) return "names Botifarra";
        if (code == Double) return after.Numbers[DoubledAt] == 1 ? "says Contra" :
            after.Numbers[DoubledAt] == 2 ? "says Recontra" : "says Sant Vicenç";
        if (code == No) return "says No";
        return $"names {SuitName(before, code - NameTrumps)}";
    }

    protected override string HandText(CardTable t, Func<int, string> name)
    {
        int ours = SidePoints(t, 0);
        if (ours == 36) return "36 and 36 points each: nobody scores.";
        int winner = ours > 36 ? 0 : 1;
        int points = winner == 0 ? ours : SidePoints(t, 1);
        int gain = t.Numbers[GainAt];
        return $"{name(winner)} and {name(winner + 2)} took {points} of 72 points: the hand scores {Count(gain, "point")}.";
    }

    protected override string ScoreText(CardTable t, Func<int, string> name) =>
        $"Points: {name(0)} and {name(2)} {t.Score(0)}, {name(1)} and {name(3)} {t.Score(1)}.";

    protected override string Prompt(CardTable t, Func<int, string> name)
    {
        if (t.Stage == NameStage)
            return t.Turn == t.Dealer ? "Name trumps, play without them, or leave it to your partner." : "Your partner leaves it to you. Name trumps, or play without them.";
        if (t.Stage == DoubleStage)
        {
            int namer = Namer(t);
            int level = Doubling(t);
            if (level == 1) return "They said Contra. Double again?";
            if (level == 2) return "They said Recontra. Double again?";
            if (namer >= 0)
            {
                int suit = Trumps(t);
                string named = suit < 0 ? "no trumps" : SuitName(t, suit);
                return $"They named {named}. Double the hand?";
            }
            return "Double the hand?";
        }

        string trumps = Trumps(t) < 0 ? "No trumps." : $"Trumps are {SuitName(t, Trumps(t))}.";
        string stakes = Worth(t) switch { 1 => "", 2 => " The hand counts double.", var n => $" The hand counts {n} times." };
        return $"{trumps}{stakes} {Duty(t)}";
    }

    private string Duty(CardTable t)
    {
        if (t.TrickCount == 0 || t.TrickFull) return "You lead.";
        int led = SuitOf(t, t.Table[t.Leader]), best = WinningCard(t);
        bool follows = t.Hands[t.Turn].Any(c => SuitOf(t, c) == led);
        string suit = follows ? $"Follow with {SuitName(t, led)}" : $"You have no {SuitName(t, led)}";
        if (PartnerIsWinning(t))
            return t.Variant == 1 ? $"{suit}. Your partner is winning." : $"{suit}. Your partner is winning: play a counting card, one that wins, or the lowest of a suit.";
        if (Legal(t).Any(c => Beats(t, c, best))) return $"{suit}, and win the trick.";
        return t.Variant == 1 ? $"{suit}. You can't win the trick."
            : t.TrickCount == 1 && !follows ? $"{suit} and can't win: play the lowest of a suit, or risk a counting card."
            : $"{suit}. You can't win the trick, so play the lowest{(follows ? "" : " of a suit")}.";
    }
}
