using System;
using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Services;

/// <summary>
/// A game of Market Town as a compact position, used by <see cref="MarketTownRules"/> for the real game and by the
/// computer to play games out. Hands, discards and cards in play are counts by kind; packs are lists with the top last.
/// </summary>
public sealed class TownDeck
{
    public const int Penny = 1, Florin = 2, Crown = 3, Cottage = 4, Manor = 5, Castle = 6, Rumour = 7,
        Bonfire = 8, Cart = 9, Watchdog = 10, Inn = 11, Stall = 12, Workshop = 13, Goldsmith = 14, Schoolhouse = 15, Bailiff = 16, Carpenter = 17,
        MarketHall = 18, Academy = 19, Fair = 20, Council = 21, Gossip = 22, Mint = 23, BackStreet = 24, Procession = 25, VillageGreen = 26, Landlady = 27, Storehouse = 28, Pickpocket = 29,
        Kinds = 29, MostInHand = 40;

    public static readonly int[] Cost = [0, 0, 3, 6, 2, 5, 8, 0, 2, 2, 2, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 5, 5, 3, 4, 3, 4, 3, 4];
    public static readonly int[] Points = [0, 0, 0, 0, 1, 3, 6, -1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0];
    /// <summary>What an action gives at once: cards, actions, buys and coins.</summary>
    private static readonly (int Cards, int Actions, int Buys, int Coins)[] Gives =
    [
        default, default, default, default, default, default, default, default,
        (0, 0, 0, 0), (0, 1, 0, 0), (2, 0, 0, 0), (1, 2, 0, 0), (0, 0, 1, 2), (0, 0, 0, 0), (0, 0, 0, 0), (3, 0, 0, 0), (0, 0, 0, 2), (0, 0, 0, 0),
        (1, 1, 1, 1), (2, 1, 0, 0), (0, 2, 1, 2), (4, 0, 1, 0), (2, 0, 0, 0), (0, 0, 0, 0),
        (0, 2, 0, 0), (0, 0, 0, 2), (1, 1, 0, 0), (0, 0, 1, 0), (3, 1, 0, 0), (0, 0, 0, 2)
    ];

    /// <summary>
    /// Act: play action cards. Market: buy. The rest are choices a card asks for: Toss (discard any number, then draw as
    /// many), Burn (get rid of up to four), Rebuild (get rid of one for a better one), Gain (take a card up to a price),
    /// Recoin (a coin for the next better one), Hand (another player discards down to three) and Drop (discard so many).
    /// </summary>
    public enum Phase { Act = 0, Market = 1, Toss = 2, Burn = 3, Rebuild = 4, Gain = 5, Recoin = 6, Hand = 7, Over = 8, Drop = 9 }
    /// <summary>Card: a card of one's own hand. Pile: one of the market's. Done: finished with this.</summary>
    public enum Kind { Card, Pile, Done }
    public readonly record struct Move(Kind Kind, int What = 0);

    public int N, Turn, Actor, Actions = 1, Buys = 1, Coins, Count;      // Count: cards tossed or burnt so far, or the most a gained card may cost
    public Phase Now;
    public int[] Supply = new int[Kinds + 1];
    public bool[] Sold = new bool[Kinds + 1];                            // which kinds this market has
    public int[][] Hand = [], Used = [];                                 // Used: the discards
    public List<int>[] Pack = [];
    public int[] Played = new int[Kinds + 1], Turns = [], TopOf = [];    // TopOf: the last card discarded by each

    public int ToAct => Now == Phase.Hand ? Actor : Turn;

    public TownDeck Copy() => new()
    {
        N = N, Turn = Turn, Actor = Actor, Actions = Actions, Buys = Buys, Coins = Coins, Count = Count, Now = Now, Supply = [.. Supply], Sold = Sold, Hand = [.. Hand.Select(h => (int[])h.Clone())],
        Used = [.. Used.Select(h => (int[])h.Clone())], Pack = [.. Pack.Select(p => new List<int>(p))], Played = [.. Played], Turns = [.. Turns], TopOf = [.. TopOf]
    };

    public static TownDeck Deal(int players, IEnumerable<int> market, Random rng)
    {
        var d = new TownDeck
        {
            N = players, Turn = rng.Next(players), Hand = [.. Enumerable.Range(0, players).Select(_ => new int[Kinds + 1])], Used = [.. Enumerable.Range(0, players).Select(_ => new int[Kinds + 1])],
            Pack = [.. Enumerable.Range(0, players).Select(_ => new List<int>())], Turns = new int[players], TopOf = new int[players]
        };
        int estates = players == 2 ? 8 : 12;
        (d.Supply[Penny], d.Supply[Florin], d.Supply[Crown]) = (60 - 7 * players, 40, 30);
        (d.Supply[Cottage], d.Supply[Manor], d.Supply[Castle], d.Supply[Rumour]) = (estates, estates, estates, 10 * (players - 1));
        foreach (int k in market) d.Supply[k] = 10;
        d.Sold = [.. d.Supply.Select(n => n > 0)];
        for (int p = 0; p < players; p++)
        {
            (d.Used[p][Penny], d.Used[p][Cottage]) = (7, 3);
            d.Draw(p, 5, rng);
        }
        d.Settle();
        return d;
    }

    public static bool IsCoin(int k) => k is >= Penny and <= Crown;
    public static bool IsAction(int k) => k >= Bonfire;
    public int HandSize(int p) => Hand[p].Sum();
    private static int ActionsIn(int[] cards) { int n = 0; for (int k = Bonfire; k <= Kinds; k++) n += cards[k]; return n; }
    public int CardsOf(int p, int k) => Hand[p][k] + Used[p][k] + Pack[p].Count(c => c == k) + (p == Turn ? Played[k] : 0);
    public int Score(int p)
    {
        int sum = 0;
        for (int k = Cottage; k <= Kinds; k++) if (Points[k] != 0) sum += Points[k] * CardsOf(p, k);
        return sum;
    }

    public void Draw(int p, int n, Random rng)
    {
        for (; n > 0 && HandSize(p) < MostInHand; n--)
        {
            if (Pack[p].Count == 0)
            {
                for (int k = 1; k <= Kinds; k++) { for (int i = 0; i < Used[p][k]; i++) Pack[p].Add(k); Used[p][k] = 0; }
                TopOf[p] = 0;
                Mix(Pack[p], rng);
                if (Pack[p].Count == 0) return;
            }
            Hand[p][Pack[p][^1]]++;
            Pack[p].RemoveAt(Pack[p].Count - 1);
        }
    }

    private static void Mix(List<int> a, Random rng) { for (int i = a.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (a[i], a[j]) = (a[j], a[i]); } }

    private void Discard(int p, int k) { Hand[p][k]--; Used[p][k]++; TopOf[p] = k; }
    private void Take(int p, int k) { if (Supply[k] == 0) return; Supply[k]--; Used[p][k]++; TopOf[p] = k; }

    public List<Move> Options()
    {
        var list = new List<Move>();
        var hand = Hand[ToAct];
        void Cards(Func<int, bool> which) { for (int k = 1; k <= Kinds; k++) if (hand[k] > 0 && which(k)) list.Add(new(Kind.Card, k)); }
        void Piles(int most) { for (int k = 1; k <= Kinds; k++) if (Supply[k] > 0 && Cost[k] <= most) list.Add(new(Kind.Pile, k)); }
        switch (Now)
        {
            case Phase.Act: list.Add(new(Kind.Done)); Cards(IsAction); break;
            case Phase.Market: list.Add(new(Kind.Done)); Piles(Coins); break;
            case Phase.Toss or Phase.Burn: list.Add(new(Kind.Done)); Cards(_ => true); break;
            case Phase.Rebuild or Phase.Hand or Phase.Drop: Cards(_ => true); break;
            case Phase.Gain: Piles(Count); break;
            case Phase.Recoin: list.Add(new(Kind.Done)); Cards(k => k is Penny or Florin && Supply[k + 1] > 0); break;
        }
        return list;
    }

    public void Do(Move m, Random rng)
    {
        int p = ToAct, k = m.What;
        switch (Now)
        {
            case Phase.Act when m.Kind == Kind.Done: ToMarket(); return;
            case Phase.Act: PlayCard(k, rng); return;
            case Phase.Market when m.Kind == Kind.Done: EndTurn(rng); return;
            case Phase.Market:
                Coins -= Cost[k];
                Take(p, k);
                if (--Buys == 0) EndTurn(rng);
                return;
            case Phase.Toss when m.Kind == Kind.Done: Now = Phase.Act; Draw(p, Count, rng); break;
            case Phase.Toss: Discard(p, k); Count++; if (HandSize(p) == 0) { Now = Phase.Act; Draw(p, Count, rng); } break;
            case Phase.Burn when m.Kind == Kind.Done: Now = Phase.Act; break;
            case Phase.Burn: Hand[p][k]--; if (++Count == 4 || HandSize(p) == 0) Now = Phase.Act; break;
            case Phase.Rebuild: Hand[p][k]--; Count = Cost[k] + 2; Now = Phase.Gain; break;
            case Phase.Gain: Take(p, k); Now = Phase.Act; break;
            case Phase.Recoin: if (m.Kind == Kind.Card) { Hand[p][k]--; Supply[k + 1]--; Hand[p][k + 1]++; } Now = Phase.Act; break;
            case Phase.Hand: Discard(p, k); if (HandSize(p) <= 3) NextToDiscard(); break;
            case Phase.Drop: Discard(p, k); if (--Count == 0) Now = Phase.Act; break;
        }
        Settle();
    }

    private void PlayCard(int k, Random rng)
    {
        int p = Turn;
        Hand[p][k]--;
        Played[k]++;
        var (cards, actions, buys, coins) = Gives[k];
        (Actions, Buys, Coins) = (Actions - 1 + actions, Buys + buys, Coins + coins);
        Draw(p, cards, rng);
        bool any = HandSize(p) > 0;
        Count = 0;
        switch (k)
        {
            case Bonfire: if (any) Now = Phase.Burn; break;
            case Cart: if (any) Now = Phase.Toss; break;
            case Workshop: Count = 4; Now = Phase.Gain; break;
            case Carpenter: if (any) Now = Phase.Rebuild; break;
            case Goldsmith: if (Hand[p][Penny] > 0) { Hand[p][Penny]--; Coins += 3; } break;
            case Mint: if (Hand[p][Penny] > 0 && Supply[Florin] > 0 || Hand[p][Florin] > 0 && Supply[Crown] > 0) Now = Phase.Recoin; break;
            case Bailiff: Actor = Turn; NextToDiscard(); break;
            case Council: for (int q = 0; q < N; q++) if (q != p) Draw(q, 1, rng); break;
            case Gossip: for (int i = 1; i < N; i++) { int q = (p + i) % N; if (Hand[q][Watchdog] == 0) Take(q, Rumour); } break;
            case BackStreet: if (ActionsIn(Hand[p]) == 0) Draw(p, 2, rng); break;
            case Procession: if (ActionsIn(Played) >= 3) { Actions++; Draw(p, 1, rng); } break;
            case Landlady: if (Hand[p][Cottage] > 0) { Discard(p, Cottage); Coins += 4; } else Take(p, Cottage); break;
            case Storehouse: if (any) (Now, Count) = (Phase.Drop, Math.Min(3, HandSize(p))); break;
            case Pickpocket: for (int q = 0; q < N; q++) if (q != p && Hand[q][Penny] > 0 && Hand[q][Watchdog] == 0) Discard(q, Penny); break;
        }
        Settle();
    }

    /// <summary>The next player round who must discard down to three. A watchdog in the hand keeps the bailiff out.</summary>
    private void NextToDiscard()
    {
        Now = Phase.Act;
        for (int q = (Actor + 1) % N; q != Turn; q = (q + 1) % N)
            if (HandSize(q) > 3 && Hand[q][Watchdog] == 0) { (Actor, Now) = (q, Phase.Hand); return; }
    }

    /// <summary>Goes on by itself where there is nothing to choose.</summary>
    private void Settle()
    {
        if (Now == Phase.Gain && !Enumerable.Range(1, Kinds).Any(k => Supply[k] > 0 && Cost[k] <= Count)) Now = Phase.Act;
        if (Now != Phase.Act) return;
        if (Actions > 0) for (int k = Bonfire; k <= Kinds; k++) if (Hand[Turn][k] > 0) return;
        ToMarket();
    }

    /// <summary>All the coins in the hand go on the table: there is never a reason to hold one back.</summary>
    private void ToMarket()
    {
        for (int k = Penny; k <= Crown; k++) { Coins += k * Hand[Turn][k]; Played[k] += Hand[Turn][k]; Hand[Turn][k] = 0; }
        (Now, Actions) = (Phase.Market, 0);
    }

    private void EndTurn(Random rng)
    {
        int p = Turn;
        for (int k = 1; k <= Kinds; k++)
        {
            if (Hand[p][k] + Played[k] > 0) TopOf[p] = k;
            Used[p][k] += Hand[p][k] + Played[k];
            Hand[p][k] = Played[k] = 0;
        }
        Turns[p]++;
        if (Supply[Castle] == 0 || Enumerable.Range(1, Kinds).Count(k => Sold[k] && Supply[k] == 0) >= 3) { Now = Phase.Over; return; }
        Draw(p, 5, rng);
        (Turn, Now, Actions, Buys, Coins, Count) = ((p + 1) % N, Phase.Act, 1, 1, 0, 0);
        Settle();
    }

    // ── How a sensible player plays ─────────────────────────────────

    /// <summary>The order in which to play actions: first those that give an action back.</summary>
    private static readonly int[] PlayOrder = [Inn, Academy, MarketHall, Fair, VillageGreen, Storehouse, Cart, BackStreet, Gossip, Council, Schoolhouse, Goldsmith, Landlady, Bailiff, Pickpocket, Mint, Bonfire, Watchdog, Stall, Carpenter, Workshop, Procession];
    private static bool Ends(int k) => Gives[k].Actions == 0;

    /// <summary>
    /// How much a player wants a card, with so much to spend. Coins and castles carry the game; of the action cards a
    /// deck can only use so many that end the actions, unless it has inns and fairs to go with them.
    /// </summary>
    public double Wish(int p, int k)
    {
        int size = 0, ends = 0, more = 0;
        Span<int> own = stackalloc int[Kinds + 1];
        for (int c = 1; c <= Kinds; c++) own[c] = Hand[p][c] + Used[p][c] + (p == Turn ? Played[c] : 0);
        foreach (int c in Pack[p]) own[c]++;
        for (int c = 1; c <= Kinds; c++)
        {
            size += own[c];
            if (c >= Bonfire) { if (Ends(c)) ends += own[c]; else more += own[c] * (Gives[c].Actions - 1); }
        }
        int left = Supply[Castle];
        double room = 1 + size / 9.0 + more - ends;      // how many more cards that end the actions would fit
        double fits = room >= 1 ? 1 : room > 0 ? 0.55 : 0.1;
        double early = Math.Clamp((left - 2) / 5.0, 0, 1);
        switch (k)
        {
            case Penny: return own[Bonfire] > 0 ? -1 : -0.2;
            case Florin: return 3.2 * (0.4 + 0.6 * early);
            case Crown: return 7.5 * (0.35 + 0.65 * early);
            case Castle: return own[Crown] + own[Florin] >= 2 || left < 6 ? 12 : 6.5;
            case Manor: return left <= 2 ? 9 : left <= 4 ? 6.2 : left <= 5 ? 4 : -1;
            case Cottage: return left <= 1 ? 6 : left <= 2 ? 3.6 : -1;
            case Rumour: return -10;
            case Bonfire: return own[Bonfire] == 0 && Turns[p] < 4 ? 4 : -1;
            case Cart: return 1.2 * early;
            case Watchdog: return (Sold[Gossip] || Sold[Bailiff] || Sold[Pickpocket] ? 2.2 : 1.4) * fits * early;
            case Inn: return (ends - more >= 2 ? 4.4 : 2) * early;
            case Stall: return 2.4 * fits * early;
            case Workshop: return 1.8 * fits * early;
            case Goldsmith: return own[Goldsmith] == 0 && own[Penny] >= 5 ? 4.6 * early : 0;
            case Schoolhouse: return 5.1 * fits * early;
            case Bailiff: return (own[Bailiff] == 0 ? 5 : 3.4) * fits * early;
            case Carpenter: return 3.1 * fits * early;
            case MarketHall: return 5.8 * early;
            case Academy: return 6.4 * early;
            case Fair: return (ends > 0 ? 5.6 : 4.8) * early;
            case Council: return 5.6 * fits * early;
            case Gossip: return (Supply[Rumour] > 3 ? 7.4 : 4.4) * (own[Gossip] < 2 ? fits : 0.4) * early;
            case BackStreet: return (ends - more >= 1 ? 4.2 : 2.8) * early;
            case Procession: return 4.2 * fits * early;
            case VillageGreen: return 3.4 * early + (left <= 3 ? 3.7 : 0);
            case Landlady: return (own[Landlady] == 0 ? 4.9 : 2) * fits * early;
            case Storehouse: return (own[Storehouse] < 2 ? 4.3 : 2) * early;
            case Pickpocket: return (own[Pickpocket] == 0 ? 4.9 : 3.4) * fits * early;
            default: return own[Mint] == 0 ? 5 * fits * early : 0.5;
        }
    }

    /// <summary>How little a card in the hand is missed when it has to go for this turn: points first, then the poorest.</summary>
    private double Keep(int p, int k) => k is >= Cottage and <= Rumour ? 0 : IsCoin(k) ? k * 1.5 : Actions > 0 || p != Turn ? 1 + Cost[k] * 0.6 : 0.5;
    private static bool Waste(int k) => k is Rumour or Cottage or Penny;

    public Move Sensible(Random rng, double doubt)
    {
        int p = ToAct;
        var hand = Hand[p];
        int Least(Func<int, double> worth) { int best = 0; double low = double.MaxValue; for (int k = 1; k <= Kinds; k++) if (hand[k] > 0 && worth(k) is var v && v < low) (best, low) = (k, v); return best; }
        int Best(int most) { int best = 0; double top = 0; for (int k = 1; k <= Kinds; k++) if (Supply[k] > 0 && Cost[k] <= most && Wish(p, k) + rng.NextDouble() * doubt is var v && v > top) (best, top) = (k, v); return best; }
        switch (Now)
        {
            case Phase.Act:
                // From the third action on a procession costs nothing. A back street waits while there are actions enough for the rest.
                if (hand[Procession] > 0 && ActionsIn(Played) >= 2) return new(Kind.Card, Procession);
                int others = hand[BackStreet] > 0 ? ActionsIn(hand) - hand[BackStreet] : 0;
                foreach (int k in PlayOrder)
                    if (hand[k] > 0 && !(k == Goldsmith && hand[Penny] == 0) && !(k == Carpenter && Least(c => Waste(c) ? 0 : 5 + Cost[c]) is var c && c == 0)
                        && !(k == BackStreet && others > 0 && Actions > others)) return new(Kind.Card, k);
                return new(Kind.Done);
            case Phase.Market: return Best(Coins) is var buy and > 0 ? new(Kind.Pile, buy) : new(Kind.Done);
            case Phase.Toss: for (int k = Cottage; k <= Rumour; k++) if (hand[k] > 0) return new(Kind.Card, k); return new(Kind.Done);
            case Phase.Burn:
                if (hand[Rumour] > 0) return new(Kind.Card, Rumour);
                if (hand[Cottage] > 0 && Supply[Castle] > 3) return new(Kind.Card, Cottage);
                // Keep enough coins to go on buying.
                return hand[Penny] > 0 && CardsOf(p, Penny) + 2 * CardsOf(p, Florin) + 3 * CardsOf(p, Crown) > 5 ? new(Kind.Card, Penny) : new(Kind.Done);
            case Phase.Rebuild: return new(Kind.Card, Least(k => k == Crown && Supply[Castle] <= 4 ? -1 : Waste(k) ? (k == Rumour ? 0 : k == Cottage ? 1 : 2) : 3 + Cost[k]));
            case Phase.Gain:
                if (Best(Count) is var gain and > 0) return new(Kind.Pile, gain);
                return Options().MaxBy(m => Wish(p, m.What));
            case Phase.Recoin: return hand[Florin] > 0 && Supply[Crown] > 0 ? new(Kind.Card, Florin) : hand[Penny] > 0 && Supply[Florin] > 0 ? new(Kind.Card, Penny) : new(Kind.Done);
            default: return new(Kind.Card, Least(k => Keep(p, k)));
        }
    }

    /// <summary>
    /// The same game as this player knows it: what everyone has bought is no secret, but which of it is in a hand and
    /// how the packs lie is.
    /// </summary>
    public TownDeck Guessed(int me, Random rng)
    {
        var d = Copy();
        for (int q = 0; q < N; q++)
        {
            if (q != me)
            {
                int size = HandSize(q);
                for (int k = 1; k <= Kinds; k++) { for (int i = 0; i < d.Hand[q][k]; i++) d.Pack[q].Add(k); d.Hand[q][k] = 0; }
                Mix(d.Pack[q], rng);
                for (int i = 0; i < size; i++) { d.Hand[q][d.Pack[q][^1]]++; d.Pack[q].RemoveAt(d.Pack[q].Count - 1); }
            }
            else Mix(d.Pack[q], rng);
        }
        return d;
    }
}
