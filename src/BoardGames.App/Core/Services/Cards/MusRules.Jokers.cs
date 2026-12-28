using System;
using System.Linq;

namespace BoardGames.App.Core.Services.Cards;

public sealed partial class MusRules
{
    private static bool Ten(CardTable t) => t.Variant is 8 or 9;
    private static bool Joker(int card) => card is 23 or 36; // Card.Of(1, 11) cups, Card.Of(2, 11) coins
    private static int Jokers(CardTable t, int seat) => Ten(t) ? t.Hands[seat].Count(Joker) : 0;

    // Before exposure use the best possible key independently for each contest.
    // Never settle with this combined estimate. Each public choice stores kings + 1.
    private static Hand ReadAs(CardTable t, int a, int b, int c, int d, int kings = -1)
    {
        if (!Ten(t)) return Evaluate(a, b, c, d, Four(t), Real(t));
        int count = (Joker(a) ? 1 : 0) + (Joker(b) ? 1 : 0) + (Joker(c) ? 1 : 0) + (Joker(d) ? 1 : 0);
        if (count == 0) return Evaluate(a, b, c, d);

        Hand Read(int left)
        {
            int Face(int card) => !Joker(card) ? card : left-- > 0 ? Card.Of(0, 13) : Card.Of(0, 1);
            return Evaluate(Face(a), Face(b), Face(c), Face(d));
        }
        if (kings >= 0) return Read(kings);
        Hand best = Read(0);
        for (int k = 1; k <= count; k++)
        {
            var h = Read(k);
            best = new(h.High, best.Low, Math.Max(h.Pair, best.Pair),
                best.Total < 31 || h.Key(Lance.Juego) > best.Key(Lance.Juego) ? h.Total : best.Total);
        }
        return best;
    }

    private static string Meaning(int count, int kings) => (count, kings) switch
    {
        (1, 0) => "ace", (1, 1) => "king", (_, 0) => "two aces", (_, 1) => "ace + king", _ => "two kings"
    };

    private static string ReadingLabel(CardTable t, int kings)
    {
        int count = Jokers(t, t.Turn);
        var cards = t.Hands[t.Turn];
        var h = ReadAs(t, cards[0], cards[1], cards[2], cards[3], kings);
        string pairs = h.Bonus(Lance.Pares) switch { 3 => "duples", 2 => "medias", 1 => "pair", _ => "no pair" };
        return $"{(count == 1 ? "Joker" : "Jokers")} as {Meaning(count, kings)}: {pairs}, {h.Total}";
    }

    private static void Fix(CardTable t, int seat, int kings)
    {
        t.Numbers[Choice + seat] = kings + 1;
        t.Plates[seat] = CardWords.Plate(Meaning(Jokers(t, seat), kings));
    }

    private static int Pending(CardTable t)
    {
        for (int i = 0; i < t.Players; i++)
        {
            int s = (Mano(t) + i) % t.Players;
            if (t.Numbers[Choice + s] == 0 && Jokers(t, s) > 0) return s;
        }
        return -1;
    }

    private static void NextChoice(CardTable t)
    {
        t.Stage = Choose;
        int seat;
        while ((seat = Pending(t)) >= 0)
        {
            t.Turn = seat;
            // Compare each contest for every possible later answer, even if
            // the same team would get the same overall total.
            var outcomes = Outcomes(t, 0);
            if (Enumerable.Range(1, Jokers(t, seat)).Any(k => !outcomes.SequenceEqual(Outcomes(t, k)))) return;
            Fix(t, seat, 0);
        }
        Settle(t, t.Numbers[Sudden] - 1);
    }

    private static int[] Outcomes(CardTable t, int kings)
    {
        var copy = t.Clone();
        Fix(copy, t.Turn, kings);
        int other = Pending(copy);
        if (other >= 0)
        {
            copy.Turn = other;
            return [.. Outcomes(copy, 0), .. Outcomes(copy, 1)];
        }
        Settle(copy, copy.Numbers[Sudden] - 1);
        return copy.Numbers[Paid..Choice];
    }

    // At most two exposed jokers. Play out the later holder’s best reply.
    private static int BestReading(CardTable t)
    {
        int side = t.Turn % 2;
        long best = long.MinValue;
        int result = Reading;
        for (int k = 0; k <= Jokers(t, t.Turn); k++)
        {
            var copy = t.Clone();
            Fix(copy, t.Turn, k);
            int other = Pending(copy);
            if (other >= 0)
            {
                copy.Turn = other;
                Fix(copy, other, BestReading(copy) - Reading);
            }
            Settle(copy, copy.Numbers[Sudden] - 1);
            long value = copy.Score(side) - copy.Score(1 - side);
            if (GameWinner(copy) >= 0) value += GameWinner(copy) == side ? 1L << 32 : -(1L << 32);
            if (value > best) { best = value; result = Reading + k; }
        }
        return result;
    }
}
