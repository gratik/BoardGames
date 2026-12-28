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
    protected override bool PlaysWith(int players) => players is >= 3 and <= 6;
    protected override bool Valid(Board board) => base.Valid(board) && (uint)board.Variant < Variants.Length &&
        (board.Variant >= FirstEncaje ? board.Players is 3 or 5 : board.Players is 4 or 6);
    protected override bool Partners(int players) => players is 4 or 6;

    protected override string SideNames(CardTable t, int seat, Func<int, string> name) =>
        t.Players == 6 ? $"{name(seat)}, {name(seat + 2)} and {name(seat + 4)}" : base.SideNames(t, seat, name);

    // Saved variant bits: 1 best of three, 2 four kings, 4 Juego Real.
    public static readonly string[] Variants = ["Eight kings · Single game", "Eight kings · Best of three",
        "Four kings · Single game", "Four kings · Best of three",
        "Eight kings · Juego Real", "Eight kings · Juego Real · Best of three",
        "Four kings · Juego Real", "Four kings · Juego Real · Best of three",
        "Ten kings · Single game", "Ten kings · Best of three",
        "Eight kings · Signals · Single game", "Eight kings · Signals · Best of three",
        "Encaje · Four cards with mus", "Encaje · Five cards without mus",
        "Encaje · Four cards · Until someone has lost five games", "Encaje · Five cards · Until someone has lost five games"];
    private static bool Real(CardTable t) => !Encaje(t) && (t.Variant & 4) != 0;
    private static bool Four(CardTable t) => !Encaje(t) && !Signals(t) && (t.Variant & 2) != 0;
    private static bool Match(CardTable t) => (t.Variant & 1) != 0;

    public enum Lance { Grande, Chica, Pares, Juego, Punto }
    public const int Ask = 1, Discard = 2, Declare = 3, Betting = 4, Choose = 5;
    public const int Mus = 100, Cut = 101, Yes = 102, No = 103, Pass = 104, Fold = 105,
        See = 106, Two = 107, Five = 108, Ordago = 109, Reading = 110, Draw = 120;
    // Numbers 30..34 hold accepted bets, 35..39 the side paid on a fold (plus one),
    // 40..44 points actually paid, 45..49 the winning side plus one.
    private const int RoundAt = 20, Stake = 21, Previous = 22, Second = 23, Pairs = 24,
        Games = 25, Seed = 26, Bettor = 27, Accepted = 30, Folded = 35, Paid = 40, Won = 45,
        Choice = 50, Sudden = 56, OwnDiscard = 57;
    // Older four-seat moves replaced cards in the next hand. Preserve their seeded replays.
    protected override int DealVersionSlot(CardTable t) => t.Players == 4 && !Ten(t) && !Signals(t) ? OwnDiscard : -1;
    // Only the original four-seat editions used both old seed ranges.
    private const int Reply = 29;
    private static bool PendingSee(CardTable t) => t.Numbers[Reply] == 2;
    protected override int FirstDeal(CardTable t) => Encaje(t) ? DealFrom : DealVersionSlot(t) >= 0 ? CodeFrom : DealFrom + Seeds;
    protected override int DealLimit(CardTable t) => !Encaje(t) && t.HandNo == 0
        ? DealVersionSlot(t) >= 0 ? CodeFrom + CodeStride : CodeFrom
        : base.DealLimit(t);
    protected override void ClearForDeal(CardTable t, int seed)
    {
        bool replies = !Encaje(t) && (t.HandNo == 0 ? seed + DealFrom >= FirstDeal(t) : t.Numbers[Reply] != 0);
        t.Clear();
        if (replies) t.Numbers[Reply] = 1;
    }

    private static readonly int[] Deck = [.. Suited(1, 2, 3, 4, 5, 6, 7, 11, 12, 13)];
    public static Lance Round(CardTable t) => (Lance)t.Numbers[RoundAt];
    public static bool Showing(Board board) => CardTable.HasOpenHands(board);
    public static int Mano(CardTable t) => Encaje(t) ? t.Next(t.Dealer) : (t.Dealer + 1) % t.Players;
    protected override bool IsSecretNumber(int number) => number is Seed or Messages or SignalSeed;
    protected override int Winner(CardTable t) => Encaje(t) ? EncajeWinner(t) : Match(t)
        ? t.Score(2) == 2 ? 0 : t.Score(3) == 2 ? 1 : -1
        : GameWinner(t);
    private static int GameWinner(CardTable t) => t.Score(0) >= 40 ? 0 : t.Score(1) >= 40 ? 1 : -1;
    protected override double Value(CardTable t, int seat) => Encaje(t) ? -t.Score(seat) : t.Score(seat % 2) - t.Score(1 - seat % 2);

    protected override void DealHand(CardTable t, Random rng)
    {
        if (Encaje(t)) { DealEncaje(t, rng); return; }
        if (Match(t) && GameWinner(t) >= 0)
        {
            t.SetScore(0, 0);
            t.SetScore(1, 0);
        }
        if (Signals(t) && (t.Score(0) != 0 || t.Score(1) != 0)) t.Numbers[Enabled] = 1;
        if (t.Players == 4) t.Plates[4] = CardWords.Plate("points");
        else t.Piles[0] = 1; // Centre score panel, leaving all six plates free.
        t.Stock.AddRange(Shuffle(Deck, rng));
        t.Numbers[Seed] = rng.Next(1_000_000);
        for (int i = 0; i < 4 * t.Players; i++) t.Hands[(Mano(t) + i) % t.Players].AddRange(Take(t.Stock, 1));
        if (Signals(t)) t.Numbers[SignalSeed] = rng.Next(1_000_000);
        t.Stage = Ask;
        t.Turn = Mano(t);
    }

    public static int Rank(int card, bool four = false) => four ? Card.Rank(card) : Card.Rank(card) switch { 2 => 1, 3 => 13, var r => r };
    protected override int SortKey(CardTable t, int card) => Rank(card, Four(t)) * 52 + card;

    // Larger keys win. The upper byte of the pair key also gives the bonus
    // (base 256 leaves two four-bit ranks for duples).
    public readonly record struct Hand(int High, int Low, int Pair, int Total, bool Royal = false)
    {
        public int Key(Lance round) => round switch
        {
            Lance.Grande => High,
            Lance.Chica => Low,
            Lance.Pares => Pair,
            Lance.Juego => Royal ? 44 : Total switch { 31 => 43, 32 => 42, >= 33 => Total, _ => 0 },
            _ => Total
        };
        public int Bonus(Lance round) => round switch
        {
            Lance.Pares => Pair / 256,
            Lance.Juego => Total switch { 31 => 3, > 31 => 2, _ => 0 },
            _ => 0
        };
    }

    public static Hand Evaluate(int a, int b, int c, int d, bool four = false, bool real = false)
    {
        Span<int> r = stackalloc int[] { Rank(a, four), Rank(b, four), Rank(c, four), Rank(d, four) };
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
        return new(high, low, pair, total, real && total == 31 && r[0] == 7 && r[2] == 7);
    }

    public static Hand Holding(CardTable t, int seat)
    {
        var h = t.Hands[seat];
        return ReadAs(t, h[0], h[1], h[2], h[3], t.Numbers[Choice + seat] - 1);
    }

    // A replay packs (from + 1) * 10000 + to. Reserve offsets below 200 for
    // ordinary actions. Each remaining source holds 10,000 consecutive amounts.
    private const int Custom = 200;
    private const int Capacity = (CodeStride - Custom) * 10_000 - 1;
    public static int CurrentBet(CardTable t) => t.Numbers[Stake];
    public static int Maximum(CardTable t) =>
        Encaje(t) ? t.Score(t.Turn) - CurrentBet(t) : Math.Min(Capacity, int.MaxValue / 2 - 64 - CurrentBet(t)); // signed counts, scores and bonuses

    private static readonly int[] FullBucket = Enumerable.Range(0, 10_000).ToArray();
    private static readonly int[] FirstBucket = FullBucket[2..];

    public static GameAction Wager(int amount) =>
        new("Bet", CodeFrom + Custom + amount / 10_000, amount % 10_000);

    protected override IReadOnlyList<int>? ExtraDestinations(CardTable t, int from)
    {
        if (from is < CodeFrom + Custom or >= CodeFrom + CodeStride) return null;
        if (t.Stage != Betting || CurrentBet(t) < 0) return [];
        int start = (from - CodeFrom - Custom) * 10_000;
        int first = start == 0 ? 2 : 0;
        int last = Math.Min(9999, Maximum(t) - start);
        if (last == 9999) return first == 0 ? FullBucket : FirstBucket;
        return last < first ? [] : Enumerable.Range(first, last - first + 1).ToArray();
    }

    private static int Amount(int code) => code switch
    {
        Two => 2, Five => 5,
        _ => (code % CodeStride - Custom) * 10_000 + code / CodeStride
    };

    public override IReadOnlyList<int> Moves(CardTable t) =>
        Encaje(t) ? EncajeMoves(t) : CanSignal(t) ? [.. OrdinaryMoves(t), Signal] : OrdinaryMoves(t);

    private static IReadOnlyList<int> OrdinaryMoves(CardTable t) => t.Stage switch
    {
        Ask => [Mus, Cut],
        Discard => Enumerable.Range(Draw + 1, 15).ToArray(),
        Choose => Enumerable.Range(Reading, Jokers(t, t.Turn) + 1).ToArray(),
        Declare => [Holding(t, t.Turn).Key(Round(t)) > 0 ? Yes : No],
        Betting => t.Numbers[Stake] switch
        {
            _ when PendingSee(t) => Maximum(t) switch
            {
                < 2 => [See, Ordago],
                < 5 => [See, Two, Ordago],
                _ => [See, Two, Five, Ordago]
            },
            0 => [Pass, Two, Five, Ordago],
            -1 => [Fold, See],
            _ when Maximum(t) < 2 => [Fold, See, Ordago],
            _ when Maximum(t) < 5 => [Fold, See, Two, Ordago],
            _ => [Fold, See, Two, Five, Ordago]
        },
        _ => []
    };

    protected override bool SinglePick(CardTable t) => FiveCards(t);
    protected override bool Picks(CardTable t) => t.Stage == Discard;
    protected override IReadOnlyList<int>? CardsOf(CardTable t, int code) => code is > Draw and <= Draw + 16
        ? t.Hands[t.Turn].Where((_, k) => ((code - Draw) & (1 << k)) != 0).ToArray() : null;

    private static void Replace(CardTable t, int seat, int mask)
    {
        var h = t.Hands[seat];
        for (int k = 0; k < 4; k++)
        {
            if ((mask & (1 << k)) == 0) continue;
            // With an empty stock the pack minus all hands is exactly the muck.
            if (t.Stock.Count == 0)
                t.Stock.AddRange(Shuffle(Deck.Except(t.Hands.SelectMany(x => x)), new Random(t.Numbers[Seed]++)));
            h[k] = t.Stock[^1];
            t.Stock.RemoveAt(t.Stock.Count - 1);
        }
    }

    public override void Play(CardTable t, int code)
    {
        if (Encaje(t)) { PlayEncaje(t, code); return; }
        int[] n = t.Numbers;
        int s = t.Turn, r = n[RoundAt];
        if (code == Signal)
        {
            Send(t, s);
            return;
        }
        t.Turn = t.Next(s);
        switch (code)
        {
            case Mus:
                if (t.Turn == Mano(t)) t.Stage = Discard;
                return;
            case Cut:
                Start(t, Lance.Grande);
                return;
            case > Draw and <= Draw + 15:
                if (Signals(t)) n[Messages] &= ~(31 << (5 * s));
                Replace(t, t.Players == 4 && !Ten(t) && !Signals(t) && n[OwnDiscard] == 0 ? t.Turn : s, code - Draw);
                if (t.Turn == Mano(t)) t.Stage = Ask;
                return;
            case >= Reading and <= Reading + 2:
                Fix(t, s, code - Reading);
                NextChoice(t);
                return;
            case Yes or No:
                int at = Round(t) == Lance.Pares ? Pairs : Games;
                if (code == Yes) n[at] |= 1 << s;
                t.Plates[s] = CardWords.Plate(code == Yes ? "yes" : "no");
                if (t.Turn != Mano(t)) return;
                if (at == Games && n[at] == 0) Start(t, Lance.Punto);
                else if ((n[at] & 0b010101) == 0 || (n[at] & 0b101010) == 0) Advance(t);
                else t.Stage = Betting;
                return;
            case Pass:
                if (t.Turn == Mano(t)) Advance(t);
                return;
            case Fold:
                if (++n[Second] < t.Players / 2) { t.Turn = (s + 2) % t.Players; return; }
                int side = n[Bettor] % 2;
                n[Folded + r] = side + 1;
                Pay(t, r, side, Math.Max(1, n[Previous]));
                if (GameWinner(t) >= 0) { t.Stage = DealStage; return; }
                Advance(t);
                return;
            case See:
                if (n[Stake] < 0) Show(t, r);
                else if (n[Reply] != 0 && ++n[Second] < t.Players / 2)
                {
                    n[Reply] = 2;
                    t.Turn = (s + 2) % t.Players;
                }
                else
                {
                    if (PendingSee(t)) n[Reply] = 1;
                    n[Accepted + r] = n[Stake];
                    Advance(t);
                }
                return;
            default:
                if (PendingSee(t)) n[Reply] = 1;
                n[Previous] = n[Stake];
                n[Stake] = code == Ordago ? -1 : n[Stake] + Amount(code);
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
        Array.Clear(t.Plates, 0, t.Players);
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
        // Scores 2 and 3 survive the hand reset and count games for the two teams.
        if (Match(t) && t.Score(side) >= 40)
        {
            t.AddScore(side + 2, 1);
            t.Turn = Mano(t);
        }
    }

    private void Show(CardTable t, int sudden = -1)
    {
        t.Open = (1 << t.Players) - 1;
        Array.Clear(t.Plates, 0, t.Players);
        if (!Ten(t)) { Settle(t, sudden); return; }
        t.Numbers[Sudden] = sudden + 1;
        t.Turn = Mano(t);
        NextChoice(t);
    }

    private static void Settle(CardTable t, int sudden)
    {
        t.Stage = DealStage;
        t.Turn = t.Next(t.Dealer);
        for (int r = Math.Max(0, sudden); r <= t.Numbers[RoundAt]; r++)
        {
            var round = (Lance)r;
            int best = 0, side = -1;
            for (int i = 0; i < t.Players; i++)
            {
                int s = (Mano(t) + i) % t.Players;
                int key = Holding(t, s).Key(round);
                if (key > best) { best = key; side = s % 2; }
            }
            if (side < 0) continue;
            if (sudden >= 0) { Pay(t, r, side, 40 - t.Score(side)); return; }
            bool folded = t.Numbers[Folded + r] > 0;
            if (folded) side = t.Numbers[Folded + r] - 1;
            int points = t.Numbers[Accepted + r];
            if (!folded && points == 0 && round <= Lance.Chica) points = 1;
            if (round == Lance.Punto) points++;
            for (int s = side; s < t.Players; s += 2) points += Holding(t, s).Bonus(round);
            Pay(t, r, side, points);
            if (GameWinner(t) >= 0) break;
        }
    }

    private static string Stakes(CardTable t) => t.Numbers[Stake] < 0 ? "Órdago" : $"{t.Numbers[Stake]}";
    protected override string Label(CardTable t, int code) => code switch
    {
        >= Reading and <= Reading + 2 => ReadingLabel(t, code - Reading),
        Signal => PartnerSignals.Label, Mus => "Mus", Cut => "No mus", Yes => $"Yes · {Round(t)}", No => $"No · {Round(t)}",
        Pass => "Pass", Fold => "Fold", See => PendingSee(t) ? "Let it stand" : "See", Ordago => "Órdago",
        Two or Five or >= Custom => (t.Numbers[Stake] == 0 ? "Bet " : "Raise +") + Amount(code),
        _ => $"Discard {BitOperations.PopCount((uint)(code - Draw))}"
    };
    protected override string Tell(CardTable before, CardTable after, int code) =>
        code == Signal ? SignalNotation(after, before.Turn) :
        before.Stage == Betting ? $"{Round(before)} · {Label(before, code)}" : Label(before, code);
    protected override string Prompt(CardTable t, Func<int, string> name) => t.Stage switch
    {
        Choose => "Is your joker a king or an ace? One answer counts for every contest.",
        Ask => "Ask to draw or stop mus." + (Ten(t) ? " The jacks of cups and coins are jokers." : ""),
        Discard when FiveCards(t) => "Tap one card to discard face down.",
        Discard => "Tap one to four cards to discard.",
        Declare => $"{Round(t)} · Declare your hand.",
        _ when Encaje(t) => CurrentBet(t) == 0
            ? Maximum(t) < 2 ? $"{Round(t)} · With one stone you can only pass." : $"{Round(t)} · Pass or bet."
            :
            $"{Round(t)} · {name(t.Numbers[Bettor])} bet {CurrentBet(t)}. " + (Maximum(t) >= 2 ? "Fold, see or raise." : "Fold or see."),
        _ => $"{Round(t)} · {Stakes(t)} · " + (t.Numbers[Stake] == 0 ? "Pass or bet." :
            PendingSee(t) ? "Your partner has seen the bet. Let it stand or raise." :
            t.Numbers[Second] == t.Players / 2 - 1 ? "You have the last word for your team." :
            t.Numbers[Second] > 0 ? "One teammate folded. You can still answer." :
            t.Numbers[Stake] < 0 ? "Fold or see for the game." : "Fold, see or raise.")
    };
    protected override string ScoreText(CardTable t, Func<int, string> name) =>
        Encaje(t) ? $"{(t.Stage == DealStage ? "" : LossesText(t, name))}The pot holds {Count(Pot(t), "stone")}." :
        (Match(t) ? $"Games {t.Score(2)}–{t.Score(3)} · " : "") +
        $"{t.Score(0)}–{t.Score(1)} · " +
        (Match(t) && GameWinner(t) >= 0 && Winner(t) < 0
            ? $"{name(Mano(t))} deals next game." : $"Mano {name(Mano(t))}.");
    protected override string HandText(CardTable t, Func<int, string> name) => Encaje(t) ? EncajeSummary(t, name) : string.Join(" · ",
        Enumerable.Range(0, 5).Where(r => t.Numbers[Won + r] != 0)
            .Select(r => $"{(Lance)r} {SideNames(t, t.Numbers[Won + r] - 1, name)} +{t.Numbers[Paid + r]}"));
}
