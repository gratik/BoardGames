using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

public sealed partial class TrucoRules(Random random) : CardRules(random)
{
    public TrucoRules() : this(new Random()) { }
    public override GameType Type => GameType.Truco;
    public override Pack Pack => Pack.Latin;
    protected override bool PlaysWith(int players) => players is 2 or 3 or 4 or 6;
    protected override bool Partners(int players) => players > 3;
    public static readonly string[] Variants = ["Argentina, without Flor", "Argentina, with Flor", "Paraguay, with Flor (to 20)",
        "Argentina, with Flor, best of three games", "Argentina, with Flor and signals", "Argentina, with Flor you may keep quiet",
        "Brazil, Truco Paulista (to 12)", "Brazil, Truco Mineiro (to 12)", "Uruguay, with Flor and the muestra (to 40)",
        "Brazil, Truco Mineiro the old way (to 12)"];
    public static int Target(CardTable t) => Brazil(t) ? 12 : t.Variant == 2 ? 20 : Uruguay(t) ? 40 : 30;
    /// <summary>The best of three games: the games won stand in the third and fourth score.</summary>
    private static bool Match(CardTable t) => t.Variant == 3;
    private static int GameWinner(CardTable t) => Trio(t) ? TrioWinner(t) : t.Score(0) >= Target(t) ? 0 : t.Score(1) >= Target(t) ? 1 : -1;
    protected override int Winner(CardTable t) => Match(t)
        ? t.Score(2) >= 2 ? 0 : t.Score(3) >= 2 ? 1 : -1
        : GameWinner(t);
    protected override double Value(CardTable t, int seat) => Trio(t) ? t.Score(seat) - Enumerable.Range(0, 3).Where(s => s != seat).Max(t.Score) :
        t.Score(seat % 2) - t.Score(1 - seat % 2) + (Match(t) ? 30 * (t.Score(2 + seat % 2) - t.Score(3 - seat % 2)) : 0);

    public const int PlayCard = 1, Answer = 2, Compare = 3;
    public const int Raise = 100, Accept = 101, Refuse = 102, Envido = 103, Real = 104, Falta = 105;
    // Independent response cursors let Envido interrupt either partner's answer.
    internal const int Worth = 20, Right = 21, Resume = 22, Second = 23, Offer = 24,
        Previous = 25, Call = 26, ReturnStage = 27, ReturnSeat = 28, Other = 29,
        Paid = 30, Payee = 31, Best = 32, Said = 33, Tricks = 37, Results = 38,
        HandSide = 41, Bidders = 42, Challengers = 43, Passed = 44, WinningValue = 45;
    // What the fifth and sixth seat said shares a place, as only two are left.
    internal const int SaidMore = 58, FlorToldMore = 59;
    private static readonly int[] Deck = [.. Suited(1, 2, 3, 4, 5, 6, 7, 11, 12, 13)];

    // ── Six players ─────────────────────────────────────────────────
    //
    // Deals for all (redonda) take turns with rounds of three duels (pica-pica), until a side has 25 points.

    /// <summary>The score that keeps which duel this is, 1 to 3, or 0 when everyone plays. Scores outlast the hand.</summary>
    private const int DuelAt = 4;
    private const int LastRoundFrom = 25;
    internal static int Duel(CardTable t) => t.Score(DuelAt);

    /// <summary>The seats in play, from the mano.</summary>
    private static IEnumerable<int> Seats(CardTable t)
    {
        for (int i = t.TrickSize, s = t.Next(t.Dealer); i > 0; i--, s = t.Next(s)) yield return s;
    }

    protected override int NextDealer(CardTable t) =>
        Duel(t) is 1 or 2 && GameWinner(t) < 0 ? t.Dealer : (t.Dealer + 1) % t.Players;

    private static void SeatSix(CardTable t, bool newGame)
    {
        int last = Duel(t);
        int duel = newGame ? 0 : last > 0 ? (last + 1) % 4 : Math.Max(t.Score(0), t.Score(1)) < LastRoundFrom ? 1 : 0;
        t.SetScore(DuelAt, duel);
        // The first pair after the dealer, the next, and last the dealer with the player opposite.
        if (duel > 0) t.SitOut(Enumerable.Range(0, 6).Where(s => (s - t.Dealer - duel + 9) % 3 != 0));
    }

    /// <summary>What a seat told of its Envido or Flor.</summary>
    internal static int Told(CardTable t, int at, int seat)
    {
        if (seat < 4) return t.Numbers[at + seat];
        int more = t.Numbers[at == Said ? SaidMore : FlorToldMore];
        return (seat == 4 ? more % 100 : more / 100) is var v && v == 99 ? -1 : v;
    }
    private static void SetTold(CardTable t, int at, int seat, int value)
    {
        if (seat < 4) t.Numbers[at + seat] = value;
        else t.Numbers[at == Said ? SaidMore : FlorToldMore] += (value < 0 ? 99 : value) * (seat == 4 ? 1 : 100);
    }
    /// <summary>Where the cards that prove an Envido or Flor lie, beside the trick.</summary>
    private static int Proof(CardTable t) => t.Players == 6 ? 6 : 4;

    protected override void DealHand(CardTable t, Random rng)
    {
        if (t.Players == 6) SeatSix(t, t.HandNo == 1 || GameWinner(t) >= 0);
        if (Match(t) && GameWinner(t) >= 0)
        {
            t.SetScore(0, 0);
            t.SetScore(1, 0);
        }
        t.Stage = PlayCard;
        t.Turn = t.Leader = t.Next(t.Dealer);
        t.Numbers[Worth] = 1;
        if (t.Players == 6) t.Piles[0] = 1; // the slate, as all six plates belong to seats
        else t.Plates[4] = CardWords.Plate("points");
        t.Stock.AddRange(Shuffle(Deck, rng));
        if (OldMineiro(t) && MayRaise(t)) { OfferCards(t); return; }
        for (int k = 0; k < 3; k++)
            foreach (int s in Seats(t)) t.Hands[s].AddRange(Take(t.Stock, 1));
        if (Signals(t)) t.Numbers[SignalSeed] = rng.Next(1_000_000);
        if (Brazil(t)) OpenBrazil(t, rng);
        else if (t.Variant > 0)
        {
            if (Uruguay(t)) OpenUruguay(t);
            if (Trio(t))
            {
                t.Hands[t.Turn].AddRange(Take(t.Stock, 1));
                t.Stage = DiscardStage;
                return;
            }
            OpenFlor(t);
        }
    }

    public static int Rank(int card) => (Card.Rank(card), Card.Suit(card)) switch
    {
        (1, 0) => 14,
        (1, 3) => 13,
        (7, 0) => 12,
        (7, 2) => 11,
        (3, _) => 10,
        (2, _) => 9,
        (1, _) => 8,
        (var r, _) => r >= 11 ? r - 6 : r - 3
    };

    private static int Pip(int c) => Card.Rank(c) is var r && r <= 7 ? r : 0;
    private static int Pair(int a, int b) => Card.Suit(a) == Card.Suit(b)
        ? 20 + Pip(a) + Pip(b) : Math.Max(Pip(a), Pip(b));
    public static int Points(int a, int b, int c) => Math.Max(Pair(a, b), Math.Max(Pair(b, c), Pair(a, c)));

    public override IReadOnlyList<int> Moves(CardTable t)
    {
        int[] n = t.Numbers;
        if (t.Stage == DealStage) return [];
        if (t.Stage == FlorStage) return FlorMoves(t);
        if (t.Stage == AskStage) return [Pass, .. Suspects(t, t.Turn).Select(x => AskFor + x)];
        if (t.Stage == ElevenStage) return [Accept, Refuse];
        if (t.Stage == RejectStage) return RejectMoves(t);
        if (t.Stage == DiscardStage) return [.. t.Hands[t.Turn]];
        if (Iron(t)) return [BlindCard(t)];
        List<int> moves = t.Stage == PlayCard ? [.. t.Hands[t.Turn]] : [Accept, Refuse];
        if (CanSignal(t)) moves.Add(Signal);
        if (t.Stage == Compare)
        {
            // Paraguay's bids are two Envidos and a Real envido. Argentina's go on until the points decide the game anyway.
            bool more = t.Variant != 2 && n[Offer] < Amount(t, Falta);
            if (n[Call] == Envido && (more || n[Offer] == 2)) moves.Add(Envido);
            if (n[Call] == Envido || n[Call] == Real && more) moves.Add(Real);
            if (n[Call] != Falta) moves.Add(Falta);
            return moves;
        }
        int top = TopWorth(t);
        if (MayRaise(t) && (t.Stage == Answer ? n[Worth] < top - 1 && !Enough(t) : n[Worth] == 1 || n[Worth] < top && n[Right] == SideOf(t, t.Turn) && !OldMineiro(t)))
            moves.Add(Raise);
        if (!Brazil(t) && EnvidoOpen(t))
            moves.AddRange([Envido, Real, Falta]);
        if (OldMineiro(t) && t.Stage == PlayCard && n[Tricks] > 0) moves.AddRange(t.Hands[t.Turn].Select(c => FaceDownFrom + c));
        return moves;
    }

    private static int Amount(CardTable t, int code) => code == Falta
        ? Rest(t) : t.Numbers[Offer] + (code == Real ? 3 : 2);

    public override void Play(CardTable t, int code)
    {
        Do(t, code);
        if (Brazil(t)) ShowPartners(t);
    }

    private void Do(CardTable t, int code)
    {
        int[] n = t.Numbers;
        if (t.Stage == FlorStage) { PlayFlor(t, code); return; }
        if (t.Stage == AskStage) { Ask(t, code); return; }
        if (t.Stage == RejectStage) { Reject(t, code); return; }
        if (t.Stage == DiscardStage) { Discard(t, code); return; }
        if (code == Signal) { Send(t); return; }
        int s = t.Turn, side = SideOf(t, s);
        t.Turn = t.Next(s);
        if (code < CardTable.Cards)
        {
            if (!Brazil(t) && t.Hands[s].Count == 3 && n[Paid] == 0 && n[Worth] == 1) n[Passed] |= 1 << s;
            Lay(t, s, code);
            return;
        }
        if (code >= FaceDownFrom) { Lay(t, s, code - FaceDownFrom, true); return; }
        if (code == Refuse && t.TrickSize > 2 && n[t.Stage == Compare ? Other : Second]++ < Mates(t, side))
        {
            t.Turn = Mate(t, s);
            return;
        }
        if (code >= Envido)
        {
            if (t.Stage != Compare)
            {
                n[ReturnStage] = t.Stage;
                n[ReturnSeat] = s;
            }
            n[Bidders] |= 1 << s;
            n[Previous] = n[Offer];
            n[Offer] = Amount(t, code);
            n[Call] = code;
            n[Other] = 0;
            t.Stage = Compare;
            t.Turn = Foe(t, s);
            return;
        }
        if (t.Stage == Compare)
        {
            int winner = code == Refuse ? 1 - side : Announce(t);
            n[Paid] = code == Refuse ? Math.Max(1, n[Previous]) : n[Offer];
            n[Payee] = winner + 1;
            Pay(t, winner, n[Paid]);
            t.Stage = n[ReturnStage];
            t.Turn = n[ReturnSeat];
            if (GameWinner(t) >= 0) Finish(t);
            return;
        }
        if (code == Refuse) { Finish(t, 1 - side); return; }
        if (t.Stage == ElevenStage)
        {
            n[Worth] = 2;
            t.Stage = PlayCard;
            t.Turn = t.Leader;
            return;
        }
        if (t.Stage == Answer)
        {
            n[Worth]++;
            n[Right] = side;
        }
        else
        {
            n[Resume] = s;
            if (OldMineiro(t)) n[Before] = t.TrickFull ? 0 : t.TrickCount;
        }
        if (code == Accept)
        {
            t.Stage = PlayCard;
            t.Turn = n[Resume];
        }
        else
        {
            n[Challengers] |= 1 << s;
            t.Stage = Answer;
            t.Turn = Foe(t, s);
            n[Second] = 0;
        }
    }

    // Zero is unannounced, -1 is "good", positives encode value + 1.
    private static int Announce(CardTable t)
    {
        int best = -1, winner = -1, spoken = -1, leadingSide = -1;
        foreach (int s in Seats(t))
        {
            var h = t.Hands[s];
            int p = Points(t, h[0], h[1], h.Count == 3 ? h[2] : t.Table[s]);
            bool speaks = leadingSide != SideOf(t, s) && p > spoken;
            SetTold(t, Said, s, speaks ? p + 1 : -1);
            if (speaks)
            {
                spoken = p;
                leadingSide = SideOf(t, s);
            }
            if (p > best) { best = p; winner = s; }
        }
        t.Numbers[WinningValue] = best;
        t.Numbers[Best] = winner + 1;
        return SideOf(t, winner);
    }

    private static void Finish(CardTable t, int side = -1)
    {
        int[] n = t.Numbers;
        if (side >= 0)
        {
            n[HandSide] = side + 1;
            Pay(t, side, Stake(t, n[Worth]));
        }
        if (Match(t) && GameWinner(t) is >= 0 and var gameWinner)
            t.AddScore(gameWinner + 2, 1);
        if (!OpenAsking(t)) Close(t);
    }

    private static void Close(CardTable t)
    {
        int[] n = t.Numbers;
        t.Stage = DealStage;
        t.Turn = t.Next(t.Dealer);
        if (n[FlorSeat] > 0) { ShowFlor(t); return; }
        int s = n[Best] - 1;
        if (s < 0) return;
        // Redisplay just the proof, including cards played in earlier tricks.
        var cards = t.Hands[s].Concat(Deck.Where(c => t.Where[c] == s + 1)).ToArray();
        int value = n[WinningValue];
        for (int i = 0; i < cards.Length; i++)
        {
            int a = cards[i], b = cards[(i + 1) % 3];
            if (value < 20 ? Pip(a) != value : Pair(t, a, b) != value) continue;
            if (t.Table[s] == a || value >= 20 && t.Table[s] == b) t.Table[s] = -1;
            t.Table[Proof(t)] = a;
            t.Hands[s].Remove(a);
            if (value >= 20)
            {
                t.Table[Proof(t) + 1] = b;
                t.Hands[s].Remove(b);
            }
            break;
        }
    }

    // Results are zero for a tie, one or two for a side.
    private static void Lay(CardTable t, int s, int card, bool faceDown = false)
    {
        if (t.TrickFull) t.ClearTable();
        t.Hands[s].Remove(card);
        t.Table[s] = faceDown ? CardTable.FaceDown : card;
        if (faceDown) t.Stock.Insert(0, card);
        else t.Where[card] = s + 1;
        t.TrickCount++;
        if (!t.TrickFull) return;
        int high = 0, lead = t.Leader, result = 0;
        foreach (var (seat, c) in t.Trick())
        {
            int rank = Rank(t, c);
            if (rank > high) { high = rank; lead = seat; result = SideOf(t, seat) + 1; }
            else if (rank == high && SideOf(t, seat) + 1 != result) result = 0;
        }
        var played = OldMineiro(t) ? t.Trick() : null;
        if (result != 0 || played is not null) t.Leader = lead;
        t.Turn = t.Leader;
        int[] n = t.Numbers;
        n[Results + n[Tricks]++] = result;
        if (BetOn(t))
        {
            SettleBet(t, result, high > 0 && played!.Take(n[Before]).Any(p => Rank(t, p.Card) == high));
            return;
        }
        int a = n[Results], b = n[Results + 1];
        if (n[Tricks] == 2 && (a != 0 || b != 0) && (a == b || a * b == 0))
            Finish(t, Math.Max(a, b) - 1);
        if (n[Tricks] == 3)
            Finish(t, result != 0 ? result - 1 : a != 0 ? a - 1 : Brazil(t) ? -1 : SideOf(t, Mano(t)));
    }

    private static string Bet(CardTable t, int worth) => worth switch
    {
        2 => "Truco",
        3 => Brazil(t) ? "Seis" : "Retruco",
        4 => Brazil(t) ? "Nove" : "Vale cuatro",
        _ => "Doze"
    };
    protected override string Label(CardTable t, int code) => t.Stage == FlorStage ? FlorLabel(t, code) : t.Stage == AskStage ? AskLabel(t, code) : code switch
    {
        Signal => PartnerSignals.Label,
        Keep => "Keep",
        Burn => "Burn",
        PassOver => "Pass to partner",
        >= FaceDownFrom => $"Face down: {Name(code - FaceDownFrom)}",
        Accept => t.Stage == ElevenStage ? $"Play for {Stake(t, 2)}" : "Accept",
        Refuse => t.Stage == ElevenStage ? $"Give up {Stake(t, 1)}" : "Refuse",
        Raise => Bet(t, t.Numbers[Worth] + (t.Stage == Answer ? 2 : 1)),
        Envido => "Envido",
        Real => "Real envido",
        Falta => "Falta envido",
        _ => Name(code)
    };
    protected override string Tell(CardTable before, CardTable after, int code) => before.Stage == FlorStage ? TellFlor(after, code) :
        before.Stage == AskStage ? TellAsk(before, code) :
        code == Signal ? SignalNotation(after, before.Turn) :
        before.Stage == RejectStage ? code == Keep ? "keeps the cards" : code == Burn ? $"burns {Names(before.Hands[before.Turn])}" : "passes the cards on" :
        before.Stage == DiscardStage ? "puts a card back unseen" :
        code >= FaceDownFrom ? "plays a card face down" :
        code == Accept && before.Stage == Compare ? "Accept · " + string.Join(" · ",
            Seats(after).Select(s =>
            {
                int v = Told(after, Said, s);
                return $"{Seat(s)} {(v < 0 ? "good" : (v - 1).ToString())}";
            })) + $" · {Seat(after.Numbers[Best] - 1)} wins with {after.Numbers[WinningValue]}" : Label(before, code);
    protected override string Prompt(CardTable t, Func<int, string> name) => t.Stage switch
    {
        FlorStage => FlorPrompt(t, name),
        AskStage => $"{HandText(t, name)} Did the other side keep a Flor quiet?",
        Answer => $"{Bet(t, t.Numbers[Worth] + 1)} for {Stake(t, t.Numbers[Worth] + 1)}. Your answer?",
        ElevenStage => $"Your side has {LastPoint(t)}. Play this hand for {Stake(t, 2)}, or give up {Stake(t, 1)}?",
        RejectStage => t.Players == 2 ? "Keep these cards, or burn them for new ones?" : "Keep these cards, burn them for new ones, or pass them to your partner unseen?",
        DiscardStage => "You play alone and have a fourth card. Tap the one to put back.",
        Compare => $"{Label(t, t.Numbers[Call])} for {t.Numbers[Offer]}. Your answer?",
        _ => Iron(t) ? $"Both sides have {LastPoint(t)}, so the cards are played blind. Tap the one that can be played." : BetOn(t) ? "This trick decides the hand. Tap a card." : MayRaise(t) ? "Tap a card or call." : "Tap a card."
    };
    protected override string ScoreText(CardTable t, Func<int, string> name) =>
        (t.Players < 6 ? "" : Duel(t) == 0 ? "Redonda · " : $"Pica-pica {Duel(t)} of 3: {string.Join(" against ", Seats(t).Select(name))} · ") +
        (Match(t) ? $"{t.Score(2)}–{t.Score(3)} in games · " : "") +
        (Trio(t) ? $"{string.Join(", ", Enumerable.Range(0, 3).Select(s => $"{name(s)} {t.Score(s)}"))} · {(t.Stage == DealStage ? "" : $"{name(Mano(t))} plays alone · ")}" : $"{t.Score(0)}–{t.Score(1)} · ") +
        $"{(t.Turned < 0 ? "" : Uruguay(t) ? $"Muestra: {Name(t.Turned)} · " : $"Trumps: {TrumpText(t)} · ")}Hand {Stake(t, Math.Max(1, t.Numbers[Worth]))}.";
    protected override string HandText(CardTable t, Func<int, string> name) =>
        FlorText(t, name) + (t.Numbers[HandSide] == 0 ? Brazil(t) ? BetOn(t) ? "The last trick tied, so nobody scores." : "Three tied tricks, so nobody scores." : t.Numbers[FlorPaid] > 0 ? "That decided the game." : "Envido decided the game." :
        Trio(t) ? $"{SideText(t, t.Numbers[HandSide] - 1, name)} {(t.Numbers[HandSide] == 1 ? "wins" : "win")} {Stake(t, t.Numbers[Worth])}{(t.Numbers[HandSide] == 1 ? "" : " each")}." :
        t.TrickSize > 2 ? $"{SideNames(t, t.Numbers[HandSide] - 1, name)} win {Stake(t, t.Numbers[Worth])}." :
        $"{name(Seats(t).First(s => s % 2 == t.Numbers[HandSide] - 1))} wins {Stake(t, t.Numbers[Worth])}.");
    private static string FlorText(CardTable t, Func<int, string> name) =>
        t.Numbers[FlorPaid] > 0 ? $"{name(t.Numbers[FlorSeat] - 1)}’s Flor of {t.Numbers[FlorBest]} scored {t.Numbers[FlorPaid]}. " : "";
}
