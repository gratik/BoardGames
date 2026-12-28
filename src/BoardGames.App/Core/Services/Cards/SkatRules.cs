using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Skat, Germany's national card game, for three (or four, the dealer sitting out), by the official rules as Pagat gives them:
/// <list type="bullet">
/// <item>32 cards: ten each and two in the skat. Middlehand bids to forehand, then rearhand to whoever is left, along
/// the values a game can have (18, 20, 22…). The last one in plays alone against the other two.</item>
/// <item>The lone player may take up the skat and lay two cards away, or play from the hand. Then a suit game (the four
/// jacks and a suit are trumps), grand (only the jacks) or null (no trumps, take no trick).</item>
/// <item>Suit games and grand need 61 of the 120 points. Their value is the suit's (♦ 9, ♥ 10, ♠ 11, ♣ 12, grand 24)
/// times one for the game, one for each matador with or without, and one each for hand, schneider, schwarz, their
/// announcement and playing open.</item>
/// <item>Won, the value is scored; lost, or worth less than the bid, it counts double against.</item>
/// </list>
/// </summary>
public sealed class SkatRules(Random random) : SoloRules(random)
{
    public SkatRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [3, 4];
    public static readonly string[] Variants = ["6 deals", "12 deals", "24 deals", "8 deals"];
    public const int SkatStage = 4, NameStage = 5;
    public const int Yes = 101, Raise = 102, Jump = 200, TakeSkat = 103, Hand = 104, NameGame = 120;
    /// <summary>How many values ahead the bidder may jump (codes from <see cref="Jump"/> + 1 on).</summary>
    public const int Furthest = 8;
    /// <summary>Contracts: 1 to 4 for ♠ ♥ ♦ ♣ (suit + 1), grand, null and null open.</summary>
    public const int Grand = 5, Null = 6, NullOpen = 7;
    // Asking says whose turn it is to raise; the other one answers.
    private const int BidAt = Own, AskerAt = Own + 1, AnswererAt = Own + 2, HandAt = Own + 3, AnnouncedAt = Own + 4, MatadorsAt = Own + 5, GainAt = Own + 6, AskedAt = Own + 7;
    private static readonly int[] AllCards = [.. Suited(1, 7, 8, 9, 10, 11, 12, 13)];
    private static readonly int[] Base = [0, 11, 10, 9, 12, 24];
    private static readonly int[] JackOrder = [2, 1, 0, 3]; // ♦ ♥ ♠ ♣
    /// <summary>Every value a game can have, in order: what may be bid.</summary>
    public static readonly int[] Values = [18, 20, 22, 23, 24, 27, 30, 33, 35, 36, 40, 44, 45, 46, 48, 50, 54, 55, 59, 60, 63, 66, 70, 72, 77, 80, 81, 84, 88, 90, 96, 99, 100, 108, 110, 117, 120, 121, 126, 130, 132, 135, 140, 143, 144, 150, 153, 154, 156, 160, 162, 165, 168, 170, 176, 180, 187, 192, 198, 204, 216, 240, 264];

    public override GameType Type => GameType.Skat;
    protected override bool PlaysWith(int players) => players is 3 or 4;
    protected override IReadOnlyList<int> PackCards => AllCards;
    public override int Deals(CardTable t) => t.Variant switch { 1 => 12, 2 => 24, 3 => 8, _ => 6 };

    private static bool IsNull(CardTable t) => Contract(t) is Null or NullOpen;
    public override int Trumps(CardTable t) => IsNull(t) ? -1 : 4;
    protected override int SuitOf(CardTable t, int card) =>
        !IsNull(t) && (Card.Rank(card) == 11 || Contract(t) is >= 1 and <= 4 && Card.Suit(card) == Contract(t) - 1) ? 4 : Card.Suit(card);
    public override int Strength(CardTable t, int card) => IsNull(t) ? Natural(card) : Card.Rank(card) switch
    {
        11 => 20 + Array.IndexOf(JackOrder, Card.Suit(card)), 1 => 14, 10 => 13, 13 => 12, 12 => 11, var r => r,
    };
    private static int Natural(int card) => Card.Rank(card) == 1 ? 14 : Card.Rank(card);
    public override int Points(CardTable t, int card) => Card.Rank(card) switch { 1 => 11, 10 => 10, 13 => 4, 12 => 3, 11 => 2, _ => 0 };
    protected override bool Avoids(CardTable t, int seat) => IsNull(t) && seat == Declarer(t);
    protected override bool IsSecretNumber(int number) => number == MatadorsAt;

    public static int Bid(CardTable t) => t.Numbers[BidAt] == 0 ? 0 : Values[t.Numbers[BidAt] - 1];

    protected override void DealHand(CardTable t, Random rng)
    {
        var pack = Shuffle(AllCards, rng);
        SitOut(t);
        int fore = t.Next(t.Dealer);
        foreach (int s in new[] { fore, t.Next(fore), t.Next(t.Next(fore)) }) t.Hands[s].AddRange(Take(pack, 10));
        t.Stock.AddRange(pack);
        t.Stage = BidStage;
        // Middlehand asks forehand first.
        t.Numbers[AskerAt] = t.Turn = t.Next(fore);
        t.Numbers[AnswererAt] = fore;
    }

    protected override IReadOnlyList<int> Calls(CardTable t)
    {
        switch (t.Stage)
        {
            case BidStage:
                if (t.Numbers[AskedAt] == 1) return [Pass, Yes];
                int left = Values.Length - t.Numbers[BidAt];
                return left == 0 ? [Pass] : t.Numbers[AskerAt] == t.Numbers[AnswererAt] ? [Pass, Raise] : [Pass, Raise, .. Enumerable.Range(1, Math.Min(Furthest, left - 1)).Select(k => Jump + k)];
            case SkatStage: return [TakeSkat, Hand];
            case NameStage:
                var names = new List<int>();
                for (int g = 1; g <= NullOpen; g++)
                    for (int a = 0; a <= (t.Numbers[HandAt] == 1 && g <= Grand ? 3 : 0); a++) names.Add(NameGame + g * 4 + a);
                return names;
            default: return base.Calls(t);
        }
    }

    protected override void AfterBury(CardTable t) => t.Stage = NameStage;

    protected override void Call(CardTable t, int code)
    {
        int seat = t.Turn;
        switch (t.Stage)
        {
            case BidStage: Auction(t, code); return;
            case SkatStage:
                if (code == TakeSkat) { TakeTalon(t, seat); return; }
                t.Numbers[HandAt] = 1;
                t.Stage = NameStage;
                return;
            case NameStage:
                int game = (code - NameGame) / 4, announced = (code - NameGame) % 4;
                SetContract(t, game);
                t.Numbers[AnnouncedAt] = announced;
                t.Numbers[MatadorsAt] = game <= Grand ? Matadors([.. t.Hands[seat], .. t.Stock], game) : 0;
                if (announced == 3 || game == NullOpen) { t.Open = 1 << seat; }
                t.Plates[seat] = game <= 4 ? CardWords.Plate("", -1, game - 1) : CardWords.Plate(game == Grand ? "grand" : "null");
                Lead(t, t.Next(t.Dealer));
                return;
            default: base.Call(t, code); return;
        }
    }

    private static void Auction(CardTable t, int code)
    {
        int asker = t.Numbers[AskerAt], answerer = t.Numbers[AnswererAt], rear = t.Next(t.Next(t.Next(t.Dealer)));
        if (code is Raise or > Jump)
        {
            t.Numbers[BidAt] += code == Raise ? 1 : code - Jump + 1;
            t.Plates[asker] = CardWords.Plate("bid", Bid(t));
            if (answerer == asker) { Play(asker); return; } // the last one left takes 18
            t.Numbers[AskedAt] = 1;
            t.Turn = answerer;
            return;
        }
        if (code == Yes)
        {
            t.Plates[answerer] = CardWords.Plate("yes");
            t.Numbers[AskedAt] = 0;
            t.Turn = asker;
            return;
        }
        // A pass: the other one stays, and rearhand comes in if they haven't yet.
        int left = t.Turn == asker ? answerer : asker;
        t.Plates[t.Turn] = CardWords.Plate("pass");
        t.Numbers[AskedAt] = 0;
        if (asker == answerer) { t.Stage = DealStage; t.Turn = t.Next(t.Dealer); return; } // everyone passed
        if (asker != rear)
        {
            t.Numbers[AskerAt] = t.Turn = rear;
            t.Numbers[AnswererAt] = left;
            return;
        }
        if (Bid(t) > 0) { Play(left); return; }
        // Nobody has bid: forehand may still play at 18.
        t.Numbers[AskerAt] = t.Numbers[AnswererAt] = t.Turn = left;

        void Play(int seat)
        {
            SetDeclarer(t, seat);
            for (int s = 0; s < t.Players; s++) t.Plates[s] = s == seat ? CardWords.Plate("bid", Bid(t)) : 0;
            t.Stage = SkatStage;
            t.Turn = seat;
        }
    }

    /// <summary>The unbroken run of top trumps from the jack of clubs that a hand has, or lacks.</summary>
    public static int Matadors(IReadOnlyCollection<int> cards, int game)
    {
        var order = new List<int> { Card.Of(3, 11), Card.Of(0, 11), Card.Of(1, 11), Card.Of(2, 11) };
        if (game <= 4) order.AddRange(new[] { 1, 10, 13, 12, 9, 8, 7 }.Select(r => Card.Of(game - 1, r)));
        bool with = cards.Contains(order[0]);
        return order.TakeWhile(c => cards.Contains(c) == with).Count();
    }

    protected override bool HandDone(CardTable t) => base.HandDone(t) || IsNull(t) && TricksOf(t, Declarer(t)) > 0;

    /// <summary>What a finished game counts for the lone player: its value, or minus twice it.</summary>
    public static int Score(int game, bool hand, int announced, int matadors, int bid, int points, int tricks)
    {
        if (game >= Null)
        {
            int worth = game == Null ? hand ? 35 : 23 : hand ? 59 : 46;
            return tricks == 0 && worth >= bid ? worth : -2 * worth;
        }
        bool schneider = points >= 90 || points <= 30, schwarz = tricks is 0 or 10;
        bool won = points >= 61 && (announced < 1 || points >= 90) && (announced < 2 || tricks == 10);
        int times = matadors + 1 + (hand ? 1 : 0) + (schneider || announced >= 1 ? 1 : 0) + (announced >= 1 ? 1 : 0)
            + (schwarz || announced >= 2 ? 1 : 0) + (announced >= 2 ? 1 : 0) + (announced == 3 ? 1 : 0);
        int value = Base[game] * times;
        if (value >= bid) return won ? value : -2 * value;
        while (value < bid) value += Base[game];
        return -2 * value; // overbid
    }

    protected override void EndHand(CardTable t)
    {
        int alone = Declarer(t);
        AddPoints(t, alone, t.Stock.Sum(c => Points(t, c)));
        int gain = Score(Contract(t), t.Numbers[HandAt] == 1, t.Numbers[AnnouncedAt], t.Numbers[MatadorsAt], Bid(t), PointsOf(t, alone), TricksOf(t, alone));
        t.AddScore(alone, gain);
        t.Numbers[GainAt] = gain;
    }

    protected override double Value(CardTable t, int seat)
    {
        double others = Enumerable.Range(0, t.Players).Where(s => s != seat).Average(t.Score);
        return t.Score(seat) - others + (IsNull(t) || Declarer(t) < 0 ? 0 : SidePoints(t, seat) * 0.05);
    }

    // ── Medium ──────────────────────────────────────────────────────

    /// <summary>The chance, roughly, that a hand wins a game played alone.</summary>
    public static double Chance(IReadOnlyCollection<int> hand, int game)
    {
        if (game >= Null)
        {
            // Every suit needs low cards under its high ones.
            double risk = 0;
            for (int s = 0; s < 4; s++)
            {
                var ranks = hand.Where(c => Card.Suit(c) == s).Select(Natural).Order().ToList();
                for (int k = 0; k < ranks.Count; k++) risk += Math.Max(0, ranks[k] - (8 + 2 * k)) * 0.09;
            }
            return Math.Max(0, 0.95 - risk - (game == NullOpen ? 0.2 : 0));
        }
        double power = 0;
        foreach (int c in hand)
        {
            int r = Card.Rank(c);
            if (r == 11) power += (game == Grand ? 1.5 : 1.15) + (Card.Suit(c) is 3 or 0 ? 0.35 : 0);
            else if (game <= 4 && Card.Suit(c) == game - 1) power += r == 1 ? 1.15 : r == 10 ? 1.0 : 0.8;
            else if (r == 1) power += 1.1;
            else if (r == 10) power += hand.Contains(Card.Of(Card.Suit(c), 1)) ? 0.9 : 0.15;
            else if (r == 13 && hand.Contains(Card.Of(Card.Suit(c), 1))) power += 0.25;
            else power -= 0.1;
        }
        return Math.Clamp((power - (game == Grand ? 4.7 : 4.6)) / 3.2, 0, 1);
    }

    /// <summary>The game with the best prospects and what it would be worth without the hand's extras.</summary>
    private static (int Game, double Chance, int Worth) Best(IReadOnlyCollection<int> hand, int bid)
    {
        var best = (Game: 0, Chance: 0.0, Worth: 0);
        double top = double.MinValue;
        for (int g = 1; g <= Null; g++)
        {
            double chance = Chance(hand, g);
            int worth = g == Null ? 23 : Base[g] * (Matadors(hand, g) + 1);
            double gain = worth < bid ? -200 : chance * worth - (1 - chance) * 2 * worth;
            if (gain > top) { top = gain; best = (g, chance, worth); }
        }
        return best;
    }

    protected override int CallPolicy(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        var hand = t.Hands[t.Turn];
        switch (t.Stage)
        {
            case BidStage:
                int next = t.Numbers[AskedAt] == 1 ? Bid(t) : Values[Math.Min(t.Numbers[BidAt], Values.Length - 1)];
                bool able = Enumerable.Range(1, Null).Any(g => Chance(hand, g) >= (g == Null ? 0.75 : 0.5) && (g == Null ? 23 : Base[g] * (Matadors(hand, g) + 1)) >= next);
                return !able ? Pass : t.Numbers[AskedAt] == 1 ? Yes : moves.Contains(Raise) ? Raise : Pass;
            case SkatStage:
                var plan = Best(hand, Bid(t));
                return plan.Chance >= 0.95 ? Hand : TakeSkat;
            case NameStage:
                var all = t.Numbers[HandAt] == 1 ? hand : [.. hand, .. t.Stock];
                return NameGame + Best(t.Numbers[HandAt] == 1 ? hand : all, Bid(t)).Game * 4;
            default:
                // Bury for the game it means to play.
                SetContract(t, Best([.. hand, .. t.Stock], Bid(t)).Game);
                int choice = BuryPolicy(t, moves);
                SetContract(t, 0);
                return choice;
        }
    }

    protected override IReadOnlyList<int> Candidates(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        if (t.Stage == BidStage) return [.. moves.Where(m => m < Jump)];
        if (t.Stage == NameStage)
        {
            var hand = t.Hands[t.Turn];
            var some = moves.Where(m => (m - NameGame) % 4 == 0).OrderByDescending(m => Chance(hand, (m - NameGame) / 4)).Take(3).ToList();
            some.Add(Policy(t, moves, rng));
            if (t.Numbers[HandAt] == 1) some.AddRange(moves.Where(m => (m - NameGame) % 4 is 1 && (m - NameGame) / 4 == (some[0] - NameGame) / 4));
            return some;
        }
        return t.Stage == BuryStage ? [.. moves.OrderByDescending(m => m == Policy(t, moves, rng)).Take(5)] : moves;
    }

    // ── Words ───────────────────────────────────────────────────────

    private static string GameName(int game) => game switch { Grand => "grand", Null => "null", NullOpen => "null open", _ => Card.SuitWords[game - 1] };
    private static readonly string[] Announced = ["", ", schneider announced", ", schwarz announced", ", open"];

    protected override string Label(CardTable t, int code) => code switch
    {
        Pass => "Pass", Yes => $"Yes to {Bid(t)}", Raise => $"Bid {Values[t.Numbers[BidAt]]}", > Jump and < Bury => $"Jump to {Values[t.Numbers[BidAt] + code - Jump]}", TakeSkat => "Take the skat", Hand => "Play from the hand",
        _ => (code - NameGame) / 4 is var g && g <= 4 ? $"{Card.Suits[g - 1]} {Capital(GameName(g))}{Announced[(code - NameGame) % 4]}" : $"{Capital(GameName(g))}{Announced[(code - NameGame) % 4]}",
    };

    protected override string TellCall(CardTable before, CardTable after, int code) => code switch
    {
        Pass => "passes", Yes => $"says yes to {Bid(before)}", Raise => $"bids {Bid(after)}", > Jump and < Bury => $"jumps to {Bid(after)}", TakeSkat => "takes up the skat", Hand => "plays from the hand",
        >= Bury => "lays a card in the skat",
        _ => $"plays {GameName((code - NameGame) / 4)}{Announced[(code - NameGame) % 4]}",
    };

    protected override string HandText(CardTable t, Func<int, string> name)
    {
        int alone = Declarer(t), gain = t.Numbers[GainAt];
        if (alone < 0) return "Everyone passed.";
        string took = IsNull(t) ? TricksOf(t, alone) == 0 ? "took no trick" : "took a trick" : $"took {Counted.Of(PointsOf(t, alone), "point")}";
        string over = gain < 0 && !IsNull(t) && PointsOf(t, alone) >= 61 && t.Numbers[AnnouncedAt] == 0 ? " but had bid too high" : "";
        return $"{name(alone)} played {GameName(Contract(t))}{(t.Numbers[HandAt] == 1 ? " from the hand" : "")} and {took}{over}: {(gain > 0 ? "+" : "−")}{Math.Abs(gain)}.";
    }

    protected override string Prompt(CardTable t, Func<int, string> name)
    {
        switch (t.Stage)
        {
            case BidStage:
                return t.Numbers[AskedAt] == 1 ? $"{name(t.Numbers[AskerAt])} bids {Bid(t)}. Would you play for that much?"
                    : t.Numbers[AskerAt] == t.Numbers[AnswererAt] ? "Both others passed. Play for 18, or pass and throw the cards in."
                    : $"Bid to {name(t.Numbers[AnswererAt])}, or pass.";
            case SkatStage: return $"You play alone, for at least {Bid(t)}. Take up the skat, or play from the hand for a higher value.";
            case BuryStage: return $"Lay {Count(2 - Buried(t), "card")} away: pick a card, then the skat. Their points count for you.";
            case NameStage: return $"Name your game. It must be worth at least {Bid(t)}.";
        }
        int alone = Declarer(t);
        string who = alone == t.Turn ? "You play" : $"{name(alone)} plays";
        return $"{who} {GameName(Contract(t))}{(IsNull(t) ? ", to take no trick" : "")}. {(IsNull(t) ? "" : $"Points in tricks: your side {SidePoints(t, t.Turn)}. ")}{TrickPrompt(t)}";
    }
}
