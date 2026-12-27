using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Scopa, Italy's fishing game, and its Spanish relative Escoba, by Pagat's rules:
/// <list type="bullet">
/// <item>40 cards, three to each player at a time and four on the table to begin with. Two or three players, or four in
/// partnerships; play goes to the right.</item>
/// <item>In Scopa a card takes one card of its worth, or else a set adding up to it, and must. In Escoba a card takes a
/// set that makes 15 with it, if the player likes.</item>
/// <item>A point each for the most cards, the most coins, the seven of coins and the best <em>primiera</em> (a card of
/// each suit), and one for every sweep but the last card's.</item>
/// <item>Rule sets of their own: the king of coins and the <em>napola</em> (ace, 2, 3 and so on of coins) as extra points;
/// an ace that takes the whole table; and Scopone, with all the cards dealt out at once, four of them to the table or,
/// in Scopone scientifico, none.</item>
/// </list>
/// </summary>
public class ScopaRules(Random random) : FishingRules(random)
{
    public ScopaRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] Variants = ["Scopa, to 11", "Scopa, to 21", "Escoba, to 21", "Napola and the king of coins, to 21", "An ace takes all, to 21", "Scopone, to 11", "Scopone scientifico, to 11"];
    protected const int Napola = 3, AceTakes = 4, Scopone = 5, Scientifico = 6;
    /// <summary>Which of Scopa's rule sets is played.</summary>
    protected virtual int Form(CardTable t) => t.Variant;
    protected const int Coins = 2;
    private static readonly int[] AllCards = [.. Suited(1, 2, 3, 4, 5, 6, 7, 11, 12, 13)];

    public override GameType Type => GameType.Scopa;
    public override Pack Pack => Pack.Latin;
    protected override bool PlaysWith(int players) => players is >= 2 and <= 4;
    protected override IReadOnlyList<int> PackCards => AllCards;
    protected override int HandSize => 3;
    protected override int TableSize(CardTable t) => Form(t) == Scientifico && AllCards.Length % t.Players == 0 ? 0 : 4;
    protected override int Dealt(CardTable t) => Form(t) >= Scopone ? (AllCards.Length - TableSize(t)) / t.Players : HandSize;
    protected virtual int Target(CardTable t) => t.Variant is 0 or >= Scopone ? 11 : 21;
    protected static bool Escoba(CardTable t) => t.Variant == 2;

    /// <summary>What a card counts for when taking: its number, and 8, 9 and 10 for page, horse and king.</summary>
    public virtual int Number(int card) => Card.Rank(card) switch { 11 => 8, 12 => 9, 13 => 10, var r => r };

    protected virtual bool Makes15(CardTable t) => Escoba(t);

    public override List<List<int>> Takes(CardTable t, int card)
    {
        var table = OnTable(t);
        if (Makes15(t)) return Sums(table, 15 - Number(card), Number);
        // The ace takes everything, unless there is another ace to take.
        if (Form(t) == AceTakes && Card.Rank(card) == 1 && table.Count > 0 && table.All(c => Card.Rank(c) != 1)) return [table];
        var same = table.Where(c => Number(c) == Number(card)).Select(c => new List<int> { c }).ToList();
        return same.Count > 0 ? same : Sums(table, Number(card), Number);
    }

    // Declining is Escoba's; FishingRules asks without a table, so the moves are filtered here.
    protected override bool MayDecline => true;
    public override IReadOnlyList<int> Moves(CardTable t)
    {
        var moves = base.Moves(t);
        return Makes15(t) ? moves : moves.Where(m => m >= 100 || Takes(t, m).Count == 0).ToList();
    }

    protected override bool SweepCounts(CardTable t) => Makes15(t) || base.SweepCounts(t);

    protected override bool GoodTable(CardTable t, List<int> table) => Makes15(t) || table.Count(c => Card.Rank(c) == 13) < 3;

    protected override void DealHand(CardTable t, Random rng)
    {
        base.DealHand(t, rng);
        int sum = OnTable(t).Sum(Number);
        if (!Makes15(t) || sum is not (15 or 30)) return;
        // The first four make 15 or 30: they are the dealer's, for one sweep or two.
        foreach (int c in OnTable(t)) { t.Where[c] = t.Dealer + 1; t.Piles[t.Dealer]++; }
        t.ClearTable();
        SetLastTaker(t, t.Dealer);
        AddSweep(t, Side(t, t.Dealer));
        if (sum == 30) AddSweep(t, Side(t, t.Dealer));
    }

    // ── Scoring ─────────────────────────────────────────────────────

    private static int PrimeWorth(int card) => Card.Rank(card) switch { 7 => 21, 6 => 18, 1 => 16, 5 => 15, 4 => 14, 3 => 13, 2 => 12, _ => 10 };

    /// <summary>The best card of each suit a side took, added up; 0 when it has none of a suit.</summary>
    public static int Prime(CardTable t, int side)
    {
        int sum = 0;
        for (int s = 0; s < 4; s++)
        {
            int best = AllCards.Where(c => Card.Suit(c) == s && t.Where[c] is >= 1 and <= 4 && Side(t, t.Where[c] - 1) == side).Select(PrimeWorth).DefaultIfEmpty(0).Max();
            if (best == 0) return 0;
            sum += best;
        }
        return sum;
    }

    /// <summary>Who has the best primiera, or whatever takes its place; −1 for nobody.</summary>
    protected virtual int FourthPoint(CardTable t) => Most(t, s => Prime(t, s));
    protected virtual string FourthWord => "primiera";
    protected static int SevenOfCoins => Card.Of(Coins, 7);

    private (int Cards, int Coins, int Seven, int Fourth) Points(CardTable t) =>
        (Most(t, s => Taken(t, s, _ => true)), Most(t, s => Taken(t, s, c => Card.Suit(c) == Coins)), t.Where[SevenOfCoins] is >= 1 and <= 4 and var w ? Side(t, w - 1) : -1, FourthPoint(t));

    protected override void EndDeal(CardTable t)
    {
        var (cards, coins, seven, fourth) = Points(t);
        foreach (int side in new[] { cards, coins, seven, fourth }) if (side >= 0) t.AddScore(side, 1);
        for (int s = 0; s < Sides(t); s++) t.AddScore(s, Sweeps(t, s));
        if (Form(t) != Napola) return;
        if (Taker(t, Card.Of(Coins, 13)) is >= 0 and var king) t.AddScore(king, 1);
        var (owner, run) = CoinRun(t);
        if (run == 10) t.SetScore(owner, Target(t) + Enumerable.Range(0, Sides(t)).Max(t.Score)); // every coin wins the game
        else if (run >= 3) t.AddScore(owner, run);
    }

    /// <summary>The side that took a card, or −1.</summary>
    private static int Taker(CardTable t, int card) => t.Where[card] is >= 1 and <= 4 and var w ? Side(t, w - 1) : -1;

    /// <summary>The napola: how many coins in a row from the ace one side has, 1 or 2 being worth nothing.</summary>
    public static (int Side, int Length) CoinRun(CardTable t)
    {
        int side = Taker(t, Card.Of(Coins, 1)), n = 0;
        while (side >= 0 && n < 10 && Taker(t, Card.Of(Coins, n < 7 ? n + 1 : n + 4)) == side) n++;
        return (side, n);
    }

    protected override int Winner(CardTable t) => Reached(t, Target(t));

    protected override string HandText(CardTable t, Func<int, string> name)
    {
        var (cards, coins, seven, fourth) = Points(t);
        string coinWord = Pack == Pack.Latin ? "coins" : "diamonds";
        string Of(int side)
        {
            var won = new List<string>();
            if (cards == side) won.Add("most cards");
            if (coins == side) won.Add($"most {coinWord}");
            if (seven == side) won.Add($"the seven of {coinWord}");
            if (fourth == side) won.Add(FourthWord);
            if (Form(t) == Napola && Taker(t, Card.Of(Coins, 13)) == side) won.Add("the king of coins");
            if (Form(t) == Napola && CoinRun(t) is var (owner, run) && owner == side && run >= 3) won.Add($"a napola of {run}");
            if (Sweeps(t, side) > 0) won.Add(Count(Sweeps(t, side), SweepWord));
            return $"{SideName(t, side, name)}: {(won.Count == 0 ? "nothing" : string.Join(", ", won))}.";
        }
        return string.Join(" ", Enumerable.Range(0, Sides(t)).Select(Of));
    }

    protected override string SweepWord => "scopa";

    protected override string Prompt(CardTable t, Func<int, string> name)
    {
        int side = Side(t, t.Turn);
        string rule = Makes15(t) ? "Take cards that make 15 with yours, or lay one down." : "Take a card of the same number, or cards that add up to it, or lay one down.";
        if (Form(t) == AceTakes) rule += " An ace takes everything.";
        return $"{(t.Stock.Count == 0 && Form(t) < Scopone ? "Last cards. " : "")}You have {Count(Taken(t, side, _ => true), "card")}, {Taken(t, side, c => Card.Suit(c) == Coins)} of them {(Pack == Pack.Latin ? "coins" : "diamonds")}. {rule}";
    }

    protected override double Worth(CardTable t, int card) =>
        0.06 + (Card.Suit(card) == Coins ? Form(t) == Napola ? Card.Rank(card) switch { 13 => 1.1, <= 3 => 0.6, _ => 0.2 } : 0.14 : 0) + (card == SevenOfCoins ? 1 : 0) + Card.Rank(card) switch { 7 => 0.25, 6 => 0.1, 1 => 0.06, _ => 0 };
}

/// <summary>
/// Chkobba, the Scopa of Tunisia and Algeria: French cards with the queen worth 8 and the jack 9, a point for the most
/// sevens (<em>barmila</em>; sixes if they are level) in place of the primiera, and 21 points to win. The player after the
/// dealer cuts a card, and keeps it or lays it on the table.
/// </summary>
public sealed class ChkobbaRules(Random random) : ScopaRules(random)
{
    public ChkobbaRules() : this(new Random()) { }

    public static readonly new string[] Variants = ["To 21", "To 11", "To 31"];

    public const int CutStage = 2, Keep = 95;

    public override GameType Type => GameType.Chkobba;
    protected override int Form(CardTable t) => 0;
    public override Pack Pack => Pack.French;
    protected override int Target(CardTable t) => t.Variant switch { 1 => 11, 2 => 31, _ => 21 };
    protected override bool Makes15(CardTable t) => false;
    public override int Number(int card) => Card.Rank(card) switch { 12 => 8, 11 => 9, 13 => 10, var r => r };
    protected override bool GoodTable(CardTable t, List<int> table) => table.GroupBy(Card.Rank).All(g => g.Count() < 3);
    protected override int FourthPoint(CardTable t) => Most(t, s => Taken(t, s, c => Card.Rank(c) == 7) * 10 + Taken(t, s, c => Card.Rank(c) == 6));
    protected override string FourthWord => "barmila";
    protected override string SweepWord => "chkobba";

    // ── The cut ─────────────────────────────────────────────────────

    protected override void DealHand(CardTable t, Random rng)
    {
        List<int> pack;
        int cut;
        // Cards that will do for the table whether the cut card goes there or not.
        do { pack = Shuffle(PackCards, rng); cut = CardRules.Take(pack, 1)[0]; }
        while (!GoodTable(t, pack[^4..]) || !GoodTable(t, [cut, .. pack[^3..]]));
        t.Stock.AddRange(pack);
        t.Stage = CutStage;
        t.Turn = t.Next(t.Dealer);
        t.Hands[t.Turn].Add(cut);
    }

    public override IReadOnlyList<int> Moves(CardTable t) => t.Stage == CutStage ? [t.Hands[t.Turn][0], Keep] : base.Moves(t);

    public override void Play(CardTable t, int code)
    {
        if (t.Stage != CutStage) { base.Play(t, code); return; }
        if (code != Keep) { t.Hands[t.Turn].Clear(); LayDown(t, code); }
        foreach (int c in CardRules.Take(t.Stock, code == Keep ? 4 : 3)) LayDown(t, c);
        for (int k = 1; k <= t.Players; k++)
        {
            var hand = t.Hands[(t.Dealer + k) % t.Players];
            hand.AddRange(CardRules.Take(t.Stock, 3 - hand.Count));
        }
        t.Stage = PlayStage;
    }

    protected override (int Card, int Cell)? PlayedTo(CardTable t, int code) => t.Stage == CutStage ? code == Keep ? null : (code, CardTable.TableCell(0)) : base.PlayedTo(t, code);
    protected override int Policy(CardTable t, IReadOnlyList<int> moves, Random rng) => t.Stage != CutStage ? base.Policy(t, moves, rng) : Worth(t, moves[0]) > 0.15 ? Keep : moves[0];
    protected override string Label(CardTable t, int code) => code == Keep ? $"Keep the {Name(t.Hands[t.Turn][0])}" : base.Label(t, code);
    protected override string Tell(CardTable before, CardTable after, int code) => before.Stage != CutStage ? base.Tell(before, after, code) : code == Keep ? "keeps the card cut" : $"lays the {Name(code)}, the card cut, on the table";
    protected override string Prompt(CardTable t, Func<int, string> name) => t.Stage == CutStage ? "You cut this card. Keep it as the first of your three, or lay it on the table as the first of the four." : base.Prompt(t, name);
}
