using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

public sealed partial class MusRules(Random random) : CardRules(random)
{
    public MusRules() : this(new Random()) { }
    public override GameType Type => GameType.Mus;
    public override Pack Pack => Pack.Latin;
    protected override bool PlaysWith(int players) => players == 4;
    protected override bool Partners(int players) => true;

    public enum Lance { Grande, Chica, Pares, Juego, Punto }
    public const int Ask = 1, Discard = 2, Declare = 3, Betting = 4;
    public const int Mus = 100, Cut = 101, Yes = 102, No = 103, Pass = 104, Fold = 105,
        See = 106, Two = 107, Five = 108, Ordago = 109, Draw = 120;
    // Numbers 30..34 hold accepted bets, 35..39 the side paid on a fold (plus one),
    // 40..44 points actually paid, 45..49 the winning side plus one.
    private const int RoundAt = 20, Stake = 21, Previous = 22, Second = 23, Pairs = 24,
        Games = 25, Seed = 26, Bettor = 27, Accepted = 30, Folded = 35, Paid = 40, Won = 45;
    private static readonly int[] Deck = [.. Suited(1, 2, 3, 4, 5, 6, 7, 11, 12, 13)];
    public static Lance Round(CardTable t) => (Lance)t.Numbers[RoundAt];
    public static bool Showing(Board board) => CardTable.HasOpenHands(board);
    public static int Mano(CardTable t) => (t.Dealer + 1) % 4;
    protected override bool IsSecretNumber(int number) => number == Seed;
    protected override int Winner(CardTable t) => t.Score(0) >= 40 ? 0 : t.Score(1) >= 40 ? 1 : -1;
    protected override double Value(CardTable t, int seat) => t.Score(seat % 2) - t.Score(1 - seat % 2);

    protected override void DealHand(CardTable t, Random rng)
    {
        t.Plates[4] = CardWords.Plate("points"); // Centre score panel
        t.Stock.AddRange(Shuffle(Deck, rng));
        t.Numbers[Seed] = rng.Next(1_000_000);
        for (int i = 0; i < 16; i++) t.Hands[(Mano(t) + i) % 4].AddRange(Take(t.Stock, 1));
        t.Stage = Ask;
        t.Turn = Mano(t);
    }

    public static int Rank(int card) => Card.Rank(card) switch { 2 => 1, 3 => 13, var r => r };
    protected override int SortKey(CardTable t, int card) => Rank(card) * 52 + card;

    // Larger keys win. The upper byte of the pair key also gives the bonus
    // (base 256 leaves two four-bit ranks for duples).
    public readonly record struct Hand(int High, int Low, int Pair, int Total)
    {
        public int Key(Lance round) => round switch
        {
            Lance.Grande => High,
            Lance.Chica => Low,
            Lance.Pares => Pair,
            Lance.Juego => Total switch { 31 => 43, 32 => 42, >= 33 => Total, _ => 0 },
            _ => Total
        };
        public int Bonus(Lance round) => round switch
        {
            Lance.Pares => Pair / 256,
            Lance.Juego => Total switch { 31 => 3, > 31 => 2, _ => 0 },
            _ => 0
        };
    }

    public static Hand Evaluate(int a, int b, int c, int d)
    {
        Span<int> r = stackalloc int[] { Rank(a), Rank(b), Rank(c), Rank(d) };
        r.Sort();
        int high = 0, low = 0, total = 0;
        for (int i = 0; i < 4; i++)
        {
            high = high * 16 + r[3 - i];
            low = low * 16 + 14 - r[i];
            total += Math.Min(10, r[i]);
        }
        int pair = r[0] == r[1] && r[2] == r[3] ? 768 + 16 * r[3] + r[0]
            : r[0] == r[2] || r[1] == r[3] ? 512 + r[1]
            : r[0] == r[1] || r[1] == r[2] ? 256 + r[1] : r[2] == r[3] ? 256 + r[3] : 0;
        return new(high, low, pair, total);
    }

    public static Hand Holding(CardTable t, int seat)
    {
        var h = t.Hands[seat];
        return Evaluate(h[0], h[1], h[2], h[3]);
    }

    public override IReadOnlyList<int> Moves(CardTable t) => t.Stage switch
    {
        Ask => [Mus, Cut],
        Discard => Enumerable.Range(Draw + 1, 15).ToArray(),
        Declare => [Holding(t, t.Turn).Key(Round(t)) > 0 ? Yes : No],
        Betting => t.Numbers[Stake] switch
        {
            0 => [Pass, Two, Five, Ordago],
            -1 => [Fold, See],
            >= 40 => [Fold, See, Ordago],
            _ => [Fold, See, Two, Five, Ordago]
        },
        _ => []
    };

    protected override bool Picks(CardTable t) => t.Stage == Discard;
    protected override IReadOnlyList<int>? CardsOf(CardTable t, int code) => code > Draw
        ? t.Hands[t.Turn].Where((_, k) => ((code - Draw) & (1 << k)) != 0).ToArray() : null;

    private static void Replace(CardTable t, int mask)
    {
        var h = t.Hands[t.Turn];
        for (int k = 0; k < 4; k++)
        {
            if ((mask & (1 << k)) == 0) continue;
            // With an empty stock the pack minus the four hands is exactly the muck.
            if (t.Stock.Count == 0)
                t.Stock.AddRange(Shuffle(Deck.Except(t.Hands.SelectMany(x => x)), new Random(t.Numbers[Seed]++)));
            h[k] = t.Stock[^1];
            t.Stock.RemoveAt(t.Stock.Count - 1);
        }
    }

    public override void Play(CardTable t, int code)
    {
        int[] n = t.Numbers;
        int s = t.Turn, r = n[RoundAt];
        t.Turn = t.Next(s);
        switch (code)
        {
            case Mus:
                if (t.Turn == Mano(t)) t.Stage = Discard;
                return;
            case Cut:
                Start(t, Lance.Grande);
                return;
            case > Draw:
                Replace(t, code - Draw);
                if (t.Turn == Mano(t)) t.Stage = Ask;
                return;
            case Yes or No:
                int at = Round(t) == Lance.Pares ? Pairs : Games;
                if (code == Yes) n[at] |= 1 << s;
                t.Plates[s] = CardWords.Plate(code == Yes ? "yes" : "no");
                if (t.Turn != Mano(t)) return;
                if (at == Games && n[at] == 0) Start(t, Lance.Punto);
                else if ((n[at] & 5) == 0 || (n[at] & 10) == 0) Advance(t);
                else t.Stage = Betting;
                return;
            case Pass:
                if (t.Turn == Mano(t)) Advance(t);
                return;
            case Fold:
                if (n[Second]++ == 0) { t.Turn = (s + 2) % 4; return; }
                int side = n[Bettor] % 2;
                n[Folded + r] = side + 1;
                Pay(t, r, side, Math.Max(1, n[Previous]));
                if (Winner(t) >= 0) { t.Stage = DealStage; return; }
                Advance(t);
                return;
            case See:
                if (n[Stake] < 0) Show(t, r);
                else { n[Accepted + r] = n[Stake]; Advance(t); }
                return;
            default:
                n[Previous] = n[Stake];
                n[Stake] = code == Ordago ? -1 : n[Stake] + (code == Two ? 2 : 5);
                n[Bettor] = s;
                n[Second] = 0;
                return;
        }
    }

    private static void Start(CardTable t, Lance round)
    {
        t.Turn = Mano(t);
        t.Stage = round is Lance.Pares or Lance.Juego ? Declare : Betting;
        t.Numbers[RoundAt] = (int)round;
        t.Numbers[Stake] = t.Numbers[Previous] = t.Numbers[Second] = 0;
        Array.Clear(t.Plates, 0, 4);
    }

    private void Advance(CardTable t)
    {
        if (Round(t) < Lance.Juego) Start(t, Round(t) + 1);
        else Show(t);
    }

    private static void Pay(CardTable t, int r, int side, int points)
    {
        t.Numbers[Won + r] = side + 1;
        t.Numbers[Paid + r] += points;
        t.AddScore(side, points);
    }

    private void Show(CardTable t, int sudden = -1)
    {
        t.Open = 15;
        t.Stage = DealStage;
        t.Turn = t.Next(t.Dealer);
        Array.Clear(t.Plates, 0, 4);
        for (int r = Math.Max(0, sudden); r <= t.Numbers[RoundAt]; r++)
        {
            var round = (Lance)r;
            int best = 0, side = -1;
            for (int i = 0; i < 4; i++)
            {
                int s = (Mano(t) + i) % 4;
                int key = Holding(t, s).Key(round);
                if (key > best) { best = key; side = s % 2; }
            }
            if (side < 0) continue;
            if (sudden >= 0) { Pay(t, r, side, 40 - t.Score(side)); return; }
            bool folded = t.Numbers[Folded + r] > 0;
            if (folded) side = t.Numbers[Folded + r] - 1;
            int points = t.Numbers[Accepted + r];
            if (!folded && points == 0 && round <= Lance.Chica) points = 1;
            points += round == Lance.Punto ? 1 : Holding(t, side).Bonus(round) + Holding(t, side + 2).Bonus(round);
            Pay(t, r, side, points);
            if (Winner(t) >= 0) break;
        }
    }

    private static string Stakes(CardTable t) => t.Numbers[Stake] < 0 ? "Órdago" : $"{t.Numbers[Stake]}";
    protected override string Label(CardTable t, int code) => code switch
    {
        Mus => "Mus", Cut => "No mus", Yes => $"Yes · {Round(t)}", No => $"No · {Round(t)}",
        Pass => "Pass", Fold => "Fold", See => "See", Ordago => "Órdago",
        Two or Five => (t.Numbers[Stake] == 0 ? "Bet " : "Raise +") + (code == Two ? 2 : 5),
        _ => $"Discard {BitOperations.PopCount((uint)(code - Draw))}"
    };
    protected override string Tell(CardTable before, CardTable after, int code) =>
        before.Stage == Betting ? $"{Round(before)} · {Label(before, code)}" : Label(before, code);
    protected override string Prompt(CardTable t, Func<int, string> name) => t.Stage switch
    {
        Ask => "Ask to draw or stop mus.",
        Discard => "Tap one to four cards to discard.",
        Declare => $"{Round(t)} · Declare your hand.",
        _ => $"{Round(t)} · {Stakes(t)} · " + (t.Numbers[Stake] == 0 ? "Pass or bet." :
            t.Numbers[Second] == 1 ? "Partner folded. Your answer stands." :
            t.Numbers[Stake] < 0 ? "Fold or see for the game." : "Fold, see or raise.")
    };
    protected override string ScoreText(CardTable t, Func<int, string> name) =>
        $"{t.Score(0)}–{t.Score(1)} · Mano {name(Mano(t))}.";
    protected override string HandText(CardTable t, Func<int, string> name) => string.Join(" · ",
        Enumerable.Range(0, 5).Where(r => t.Numbers[Won + r] != 0)
            .Select(r => $"{(Lance)r} {name(t.Numbers[Won + r] - 1)} & {name(t.Numbers[Won + r] + 1)} +{t.Numbers[Paid + r]}"));
}
