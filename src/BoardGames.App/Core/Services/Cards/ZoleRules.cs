using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Zole (or Zolīte), the Latvian national card game, for three (or four, the dealer sitting out), as Pagat gives it:
/// <list type="bullet">
/// <item>26 cards: diamonds from 7, and 9, king, 10 and ace of the other suits, with all queens and jacks. The
/// queens (♣ ♠ ♥ ♦), the jacks and the diamonds are all trumps, fourteen in all.</item>
/// <item>Eight cards each and two in the talon. Each player in turn passes or plays alone: an ordinary game takes
/// the talon and buries two cards; zole leaves it, for the others; small zole is played to take no trick.</item>
/// <item>Alone against the other two, take 61 of the 120 points. The stakes rise at 91 and for every trick.</item>
/// <item>If all pass, everyone plays for themselves, and whoever takes the most tricks pays the others. With pools, the
/// cards are thrown in instead and a common pool of a stake each goes in the middle; whoever loses alone while there is
/// a pool owes one of their own, and whoever wins alone takes one.</item>
/// <item>Before the third trick the lone player may give up, or an opponent may offer to.</item>
/// </list>
/// </summary>
public sealed class ZoleRules(Random random) : SoloRules(random)
{
    public ZoleRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [3, 4];
    public static readonly string[] Variants = ["6 deals", "12 deals", "24 deals", "8 deals", "12 deals, with pools", "24 deals, with pools"];
    public const int Table = 0, Ordinary = 1, Zole = 2, Small = 3; // contracts; codes are Pass + contract
    private const int CalledAt = Own, GainAt = Own + 1, OfferedAt = Own + 2, PoolAt = Own + 3;
    public const int AnswerStage = 4, Accept = 104, Refuse = 105;
    private const int PoolsScore = 5, PoolCap = 31; // the pools live on between hands in a score no seat uses
    private static readonly int[] TrumpOrder = [.. new[] { (2, 7), (2, 8), (2, 9), (2, 13), (2, 10), (2, 1), (2, 11), (1, 11), (0, 11), (3, 11), (2, 12), (1, 12), (0, 12), (3, 12) }.Select(x => Card.Of(x.Item1, x.Item2))];
    private static readonly int[] AllCards = [.. TrumpOrder, .. new[] { 0, 1, 3 }.SelectMany(s => new[] { 9, 13, 10, 1 }.Select(r => Card.Of(s, r)))];

    public override GameType Type => GameType.Zole;
    protected override bool PlaysWith(int players) => players is 3 or 4;
    protected override IReadOnlyList<int> PackCards => AllCards;
    public override int Trumps(CardTable t) => 4;
    protected override int SuitOf(CardTable t, int card) => Array.IndexOf(TrumpOrder, card) >= 0 ? 4 : Card.Suit(card);
    public override int Strength(CardTable t, int card) => Array.IndexOf(TrumpOrder, card) is var k and >= 0 ? k : Card.Rank(card) switch { 1 => 12, 10 => 11, 13 => 10, _ => 9 };
    public override int Points(CardTable t, int card) => Card.Rank(card) switch { 1 => 11, 10 => 10, 13 => 4, 12 => 3, 11 => 2, _ => 0 };
    public override int Deals(CardTable t) => t.Variant switch { 1 or 4 => 12, 2 or 5 => 24, 3 => 8, _ => 6 };
    private static bool WithPools(CardTable t) => t.Variant >= 4;
    /// <summary>The pools: the common ones (−1), or those a seat owes.</summary>
    public static int Pools(CardTable t, int seat) => t.Score(PoolsScore) >> (seat + 1) * 5 & PoolCap;
    private static void AddPool(CardTable t, int seat, int n)
    {
        if (Pools(t, seat) + n is >= 0 and <= PoolCap) t.AddScore(PoolsScore, n << (seat + 1) * 5);
    }
    private static bool AnyPool(CardTable t) => t.Score(PoolsScore) > 0;
    protected override bool Avoids(CardTable t, int seat) => t.Stage == PlayStage && (Declarer(t) < 0 || Contract(t) == Small && seat == Declarer(t));

    protected override void DealHand(CardTable t, Random rng)
    {
        var pack = Shuffle(AllCards, rng);
        SitOut(t);
        int fore = t.Next(t.Dealer);
        foreach (int s in new[] { fore, t.Next(fore), t.Next(t.Next(fore)) }) t.Hands[s].AddRange(Take(pack, 8));
        t.Stock.AddRange(pack);
        t.Stage = BidStage;
        t.Turn = fore;
    }

    protected override IReadOnlyList<int> Calls(CardTable t) => t.Stage == AnswerStage ? [Accept, Refuse] :
        t.Stage == BidStage ? [Pass, .. Enumerable.Range(1, 3).Where(c => c > Contract(t)).Select(c => Pass + c)] : base.Calls(t);

    protected override void Call(CardTable t, int code)
    {
        if (t.Stage == AnswerStage)
        {
            if (code == Accept) { GiveUp(t); return; }
            t.Stage = PlayStage;
            t.Turn = t.Numbers[OfferedAt] - 1;
            return;
        }
        if (t.Stage != BidStage) { base.Call(t, code); return; }
        int seat = t.Turn;
        if (code > Pass)
        {
            if (Declarer(t) >= 0) t.Plates[Declarer(t)] = 0;
            SetDeclarer(t, seat);
            SetContract(t, code - Pass);
            t.Plates[seat] = CardWords.Plate(code - Pass == Ordinary ? "takes" : code - Pass == Zole ? "solo" : "small");
        }
        else t.Plates[seat] = CardWords.Plate("pass");
        if (++t.Numbers[CalledAt] < 3) { t.Turn = t.Next(seat); return; }
        if (Declarer(t) < 0 && WithPools(t))
        {
            AddPool(t, -1, 1);
            t.Stage = DealStage;
            t.Turn = NextDealer(t);
        }
        else if (Contract(t) == Ordinary) TakeTalon(t, Declarer(t));
        else Lead(t, t.Next(t.Dealer));
    }

    protected override bool HandDone(CardTable t) => base.HandDone(t) || Contract(t) == Small && TricksOf(t, Declarer(t)) > 0;

    /// <summary>Before the third trick the lone player may give up, and each opponent may offer to once.</summary>
    protected override bool MayConcede(CardTable t) => Declarer(t) >= 0 && (t.Piles.Sum() < 2 || t.Piles.Sum() == 2 && t.TrickFull)
        && (t.Turn == Declarer(t) || Contract(t) != Small && t.Numbers[OfferedAt] == 0);

    protected override void Offered(CardTable t)
    {
        t.Numbers[OfferedAt] = t.Turn + 1;
        t.Stage = AnswerStage;
        t.Turn = Declarer(t);
    }

    /// <summary>What each opponent pays the lone player (negative: is paid).</summary>
    public static int Stake(int contract, int points, int tricks)
    {
        if (contract == Small) return tricks == 0 ? 6 : -7;
        int stake = tricks == 8 ? 3 : points >= 91 ? 2 : points >= 61 ? 1 : tricks == 0 ? -4 : points > 30 ? -2 : -3;
        return contract == Zole ? stake + (stake > 0 ? 3 : -3) : stake;
    }

    protected override void EndHand(CardTable t)
    {
        int alone = Declarer(t);
        if (alone < 0)
        {
            // The most tricks, then the most points, pays two stakes to each of the others.
            int loser = Enumerable.Range(0, t.Players).OrderByDescending(s => TricksOf(t, s) * 1000 + PointsOf(t, s)).First();
            for (int s = 0; s < t.Players; s++) if (s != t.Aside) t.AddScore(s, s == loser ? -4 : 2);
            t.Numbers[GainAt] = loser;
            return;
        }
        int buried = t.Stock.Sum(c => Points(t, c));
        if (Contract(t) == Ordinary) AddPoints(t, alone, buried);
        else AddPoints(t, t.Next(alone), buried);
        // Given up, it counts as 31 to 60 points, or 61 to 90 when the opponents gave up.
        int stake = !Conceded(t) ? Stake(Contract(t), PointsOf(t, alone), TricksOf(t, alone))
            : Contract(t) == Small ? -7 : Stake(Contract(t), t.Numbers[OfferedAt] > 0 && t.Stage == AnswerStage ? 61 : 60, 4);
        for (int s = 0; s < t.Players; s++) t.AddScore(s, s == alone ? (t.Players - 1) * stake : -stake);
        t.Numbers[GainAt] = stake;
        if (WithPools(t) && AnyPool(t)) SettlePool(t, alone, stake > 0);
    }

    /// <summary>The lone player loses: one more pool of their own. Wins: their own goes, or a common one pays, or an opponent's.</summary>
    private static void SettlePool(CardTable t, int alone, bool won)
    {
        if (!won) { AddPool(t, alone, 1); t.Numbers[PoolAt] = 1; return; }
        if (Pools(t, alone) > 0) { AddPool(t, alone, -1); t.Numbers[PoolAt] = 2; return; }
        if (Pools(t, -1) > 0)
        {
            AddPool(t, -1, -1);
            t.Numbers[PoolAt] = 3;
            for (int s = 0; s < t.Players; s++) if (s != t.Aside) t.AddScore(s, s == alone ? 2 : -1);
            return;
        }
        int owes = Enumerable.Range(0, t.Players).Where(s => s != alone).MaxBy(s => Pools(t, s));
        AddPool(t, owes, -1);
        t.AddScore(owes, -3);
        t.AddScore(alone, 3);
        t.Numbers[PoolAt] = 10 + owes;
    }

    // ── Medium ──────────────────────────────────────────────────────

    /// <summary>How strong a hand is to play alone: about 100 is an even chance with the talon.</summary>
    private double Power(CardTable t, IReadOnlyList<int> hand)
    {
        double power = 0;
        foreach (int c in hand) power += SuitOf(t, c) == 4 ? 9 + Strength(t, c) * 0.9 : Card.Rank(c) == 1 ? 10 : Card.Rank(c) == 10 ? 2 : -3;
        return power;
    }

    protected override int CallPolicy(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        if (t.Stage == BuryStage) return BuryPolicy(t, moves);
        if (t.Stage == AnswerStage) return PointsOf(t, t.Turn) >= 35 ? Refuse : Accept;
        var hand = t.Hands[t.Turn];
        double power = Power(t, hand);
        if (moves.Contains(Pass + Small) && hand.All(c => SuitOf(t, c) == 4 ? Strength(t, c) <= 3 : Card.Rank(c) != 1) && hand.Count(c => SuitOf(t, c) == 4) <= 3) return Pass + Small;
        if (power >= 112 && moves.Contains(Pass + Zole)) return Pass + Zole;
        return power >= 78 && moves.Contains(Pass + Ordinary) ? Pass + Ordinary : Pass;
    }

    // ── Words ───────────────────────────────────────────────────────

    private static string Word(int contract) => contract switch { Ordinary => "an ordinary game", Zole => "zole", Small => "small zole", _ => "the table" };

    protected override string Label(CardTable t, int code) => code switch { Concede => "Give up", Offer => "Offer to give up", Accept => "Accept", Refuse => "Play on", _ => BidLabel(code) };
    private static string BidLabel(int code) => (code - Pass) switch { 0 => "Pass", Ordinary => "Take the talon", Zole => "Zole", _ => "Small zole" };
    protected override string TellCall(CardTable before, CardTable after, int code) => before.Stage == AnswerStage ? code == Accept ? "accepts" : "plays on" :
        before.Stage == BidStage ? code == Pass ? "passes" : code == Pass + Ordinary ? "takes the talon" : $"plays {Word(code - Pass)}" : base.TellCall(before, after, code);

    protected override string HandText(CardTable t, Func<int, string> name)
    {
        int alone = Declarer(t), n = t.Numbers[GainAt];
        if (alone < 0 && WithPools(t)) return "Everyone passed: a common pool goes in the middle.";
        if (alone < 0) return $"Everyone passed. {name(n)} took the most tricks and pays 2 to each of the others.";
        string took = Conceded(t) ? t.Numbers[OfferedAt] > 0 && n > 0 ? "won when the others gave up" : "gave up" : Contract(t) == Small ? TricksOf(t, alone) == 0 ? "took no trick" : "took a trick" : $"took {Counted.Of(PointsOf(t, alone), "point")}";
        return $"{name(alone)} played {Word(Contract(t))} and {took}: {Math.Abs(n)} {(n > 0 ? "from" : "to")} each of the others.{PoolText(t, name)}";
    }

    private static string PoolText(CardTable t, Func<int, string> name) => t.Numbers[PoolAt] switch
    {
        0 => "", 1 => $" {name(Declarer(t))} owes a pool.", 2 => $" {name(Declarer(t))}'s own pool is cleared.", 3 => " A common pool is won: 1 more from each.",
        var n => $" {name(n - 10)}'s pool is won: 3 more.",
    };

    protected override string ScoreText(CardTable t, Func<int, string> name)
    {
        var owed = Enumerable.Range(-1, t.Players + 1).Where(s => AnyPool(t) && Pools(t, s) > 0).Select(s => $"{(s < 0 ? "common" : name(s))} {Pools(t, s)}").ToList();
        return base.ScoreText(t, name) + (owed.Count > 0 ? $" Pools: {string.Join(", ", owed)}." : "");
    }

    protected override string Prompt(CardTable t, Func<int, string> name)
    {
        if (t.Stage == AnswerStage) return $"{name(t.Numbers[OfferedAt] - 1)} offers to give up. Accept, to score as with 61 points, or play on for more.";
        if (t.Stage == BidStage) return Declarer(t) < 0 ? "Play alone, or pass." : $"{name(Declarer(t))} plays {Word(Contract(t))}. Bid higher, or pass.";
        if (t.Stage == BuryStage) return $"Bury {Count(2 - Buried(t), "card")}: pick a card, then the talon. Their points count for you.";
        int alone = Declarer(t);
        if (alone < 0) return $"Everyone passed: take as few tricks as you can. You have {TricksOf(t, t.Turn)}. {TrickPrompt(t)}";
        string who = alone == t.Turn ? "You play" : $"{name(alone)} plays";
        return Contract(t) == Small ? $"{who} small zole, to take no trick. {TrickPrompt(t)}"
            : $"{who} {Word(Contract(t))}. Points in tricks: your side {SidePoints(t, t.Turn)}. {TrickPrompt(t)}";
    }
}
