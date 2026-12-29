using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Picnic: a quick game of picking a card and passing the rest on, for 2 to 6, in the manner of Sushi Go!.
/// Everyone picks in secret, all picks are shown together, and the hands go round to the left. Three rounds.
/// Every menu has lemonade, cakes, dishes and extras of its own and something for the end, in the manner of Sushi Go Party!. The first menu is the plain game.
/// <para>
/// 24×24 grid. Rows 0 to 3: the hands (columns 0 to 9) and what is picked but not yet shown (10 and 11).
/// Rows 4 to 7: what each player has on their blanket, in order (columns 0 to 15), then the pies (18), points (19)
/// and points of the round just scored (20). Row 8: round and trick, the used cards of kinds 24 and up (12 to 17) and
/// each player's fruit of earlier rounds (18 to 22). Row 9: the cards used up in earlier rounds, by kind. From row 10: the rest of the pack (secret). The fifth player's cards lie to the right of the others': the
/// hand and picks in row 0 from column 12, the blanket in row 1 from column 12, and the pies and points in row 2.
/// The menu, a bit for each kind of card in the pack, lies in the last cell of row 3.
/// </para>
/// </summary>
public sealed class PicnicRules(Random random) : TableGame(random)
{
    public PicnicRules() : this(new Random()) { }

    public const int Size = 24, HandRoom = 10, TableRoom = 16, Rounds = 3, Kinds = 32, PointsZero = 100;
    public const int RoundCell = 8 * Size, PassedCell = RoundCell + 1, PauseCell = RoundCell + 2, UsedCells = 9 * Size, Deck = 10 * Size;
    private const int BasketCell = RoundCell + 3;
    public const int DeckCount = RoundCell + 4;
    public const int NextFrom = 10_000, UseFrom = 10_001, BackFrom = 10_002;
    /// <summary>AskFrom is followed by the kind of card asked for.</summary>
    public const int KeepFrom = 10_003, AskFrom = 10_100;
    /// <summary>Who may still use a spoon before the hands go round: a bit for each player, the lowest first.</summary>
    public const int AskCell = RoundCell + 5;

    public const int Sandwich = 1, Cheese = 2, Berries = 3, OneGlass = 4, TwoGlasses = 5, ThreeGlasses = 6, Biscuit = 7, Cupcake = 8, Gateau = 9, Cream = 10, Pie = 11, Basket = 12, Eggs = 13, Grapes = 14, Olives = 15, Soup = 16, Teapot = 17, Cloth = 18, Lolly = 19, RoundCracker = 20, SquareCracker = 21, TriangleCracker = 22, StarCracker = 23, Melon = 24, Orange = 25, Pineapple = 26, MelonOrange = 27, OrangePineapple = 28, MelonPineapple = 29, Seconds = 30, Spoon = 31, ShoppingList = 32, CopyOf = 32;
    public const int MenuCell = 3 * Size + 23;
    /// <summary>A kind's place in a menu, which is a set of bits. The spoon has bit 0, as bit 31 would make the count negative.</summary>
    private static int BitOf(int kind) => 1 << kind % 31;
    private static bool Has(int menu, int kind) => kind == ShoppingList
        ? Has(menu, Soup) && Has(menu, Seconds) // Only the ninth menu combines these. Keep the original 31 bits.
        : (menu & BitOf(kind)) != 0;
    private static int Menu(params int[] kinds) => kinds.Sum(BitOf);
    private static readonly int Always = Menu(OneGlass, TwoGlasses, ThreeGlasses, Biscuit, Cupcake, Gateau);
    /// <summary>The dishes three of which are on a menu, the extras (two), and what counts at the end (one). Keep these fixed: games replay from their seed, and adding crackers here would change old surprise deals.</summary>
    private static readonly int[] Dishes = [Sandwich, Cheese, Berries, Eggs, Grapes, Olives, Soup], Extras = [Cream, Basket, Teapot, Cloth], Desserts = [Pie, Lolly];
    public static readonly string[] Variants = ["The usual menu", "Eggs, grapes and tea", "Soup, olives and ice lollies", "A surprise menu", "Crackers, berries and olives", "Crackers and fruit", "Second helpings", "A spoon to share", "Shopping list"];
    public static readonly int Usual = Always + Menu(Sandwich, Cheese, Berries, Cream, Basket, Pie);
    private const int Surprise = 3;
    public static readonly int[] PlayerCounts = [2, 3, 4, 5, 6];
    public static readonly string[] Names = ["", "Sandwich", "Cheese", "Berries", "Lemonade, one glass", "Lemonade, two glasses", "Lemonade, three glasses", "Biscuit", "Cupcake", "Slice of cake", "Cream", "Pie", "Basket", "Boiled egg", "Grapes", "Olives", "Soup", "Teapot", "Checked cloth", "Ice lolly", "Round cracker", "Square cracker", "Three-cornered cracker", "Star cracker", "Melon", "Orange", "Pineapple", "Melon and orange", "Orange and pineapple", "Melon and pineapple", "Second helping", "Spoon", "Shopping list"];
    public static readonly int[] HowMany = [0, 14, 14, 14, 6, 12, 8, 5, 10, 5, 6, 10, 4, 14, 14, 14, 14, 4, 4, 10, 3, 3, 3, 3, 2, 2, 2, 2, 2, 2, 4, 4, 4];
    private static readonly int[] BerryPoints = [0, 1, 3, 6, 10, 15];

    public override GameType Type => GameType.Picnic;
    protected override int GridSize => Size;
    protected override int MostPlayers => 6;

    // Reserve 128 pack cells. Seat six uses 368..398. Offers mirror the pack as private pawns.
    public const int Offer = 400;
    public const int ShuffleCell = 404;
    private const int SoupCell = 405;
    internal const int Sixth = 368;

    public static int HandCell(Player p, int k) => (p == Player.P6 ? Sixth : (int)p == 5 ? Side : ((int)p - 1) * Size) + k;
    public static int PickCell(Player p, int k) => HandCell(p, 10 + k);
    public static int TableCell(Player p, int k) => (p == Player.P6 ? Sixth + 12 : p == (Player)5 ? Size + Side : ((int)p + 3) * Size) + k;
    /// <summary>How many cards a blanket holds. Five players get seven cards each, and a few more by the basket.</summary>
    public static int Room(Player p) => (int)p == 5 ? Size - Side : TableRoom;
    private const int Side = 12;
    public static int PiesCell(Player p) => p == Player.P6 ? Sixth + 28 : (int)p == 5 ? 2 * Size + Side : TableCell(p, 18);
    public static int PointsCell(Player p) => PiesCell(p) + 1;
    public static int GainCell(Player p) => PiesCell(p) + 2;
    /// <summary>The fruit a player laid in earlier rounds: how many melons, oranges and pineapples, five bits each.</summary>
    public static int FruitCell(Player p) => p == Player.P6 ? 406 : RoundCell + 17 + (int)p;
    /// <summary>Where the used cards of a kind are counted. Row 9 has room for kinds up to 23.</summary>
    public static int UsedCell(int kind) => kind == ShoppingList ? 407 : kind == Seconds ? RoundCell + 23 : kind == Spoon ? RoundCell + 6 : kind < Size ? UsedCells + kind : RoundCell + 12 + kind - Size;
    /// <summary>The menu a rule set has, or 0 for one that the deal chooses. With two players olives would be worth almost nothing.</summary>
    public static int MenuOf(int variant, int players) => variant switch
    {
        1 => Always + Menu(Sandwich, Eggs, Grapes, Cream, Teapot, Pie),
        2 => Always + Menu(Cheese, Soup, players > 2 ? Olives : Berries, Basket, Cloth, Lolly),
        4 => Always + Menu(RoundCracker, SquareCracker, TriangleCracker, StarCracker, Berries, players > 2 ? Olives : Grapes, Cream, Teapot, Lolly),
        5 => Always + Menu(Sandwich, RoundCracker, SquareCracker, TriangleCracker, StarCracker, Grapes, Basket, Cloth, Melon, Orange, Pineapple, MelonOrange, OrangePineapple, MelonPineapple),
        6 => Always + Menu(Cheese, Berries, RoundCracker, SquareCracker, TriangleCracker, StarCracker, Cream, Seconds, Pie),
        7 => Always + Menu(Sandwich, Eggs, Grapes, players > 2 ? Spoon : Basket, Cloth, Pie),
        8 => Always + Menu(Sandwich, Berries, Soup, Cream, Seconds, Basket, Spoon, Pie),
        Surprise => 0,
        _ => Usual,
    };
    private static int ChooseMenu(int players, Random rng)
    {
        int[] dishes = [.. Dishes.Where(d => d != Olives || players > 2)];
        return Always + Menu([.. Shuffled(dishes.Length, rng).Take(3).Select(k => dishes[k])]) + Menu([.. Shuffled(Extras.Length, rng).Take(2).Select(k => Extras[k])]) + BitOf(Desserts[rng.Next(2)]);
    }
    private static int MenuOn(Board board) => board.GetCount(MenuCell) is var m and > 0 ? m : Usual;
    /// <summary>How many cards of each kind a pack has.</summary>
    public static int[] PackOf(int menu) => [.. HowMany.Select((n, kind) => Has(menu, kind) ? n : 0)];
    /// <summary>What a card on a blanket counts as: a second helping is the card it copies.</summary>
    public static int As(int card) => card > CopyOf ? card - CopyOf : card;
    /// <summary>The colour of a card, which is one for all the lemonade, all the cakes, all the crackers and all the fruit.</summary>
    private static int ColourOf(int card) { card = As(card); return card is TwoGlasses or ThreeGlasses ? OneGlass : card is Cupcake or Gateau ? Biscuit : card is >= RoundCracker and <= StarCracker ? RoundCracker : IsFruit(card) ? Melon : card; }
    public static bool IsDessert(int card) { card = As(card); return card is Pie or Lolly || IsFruit(card); }
    private static bool IsFruit(int card) => card is >= Melon and <= MelonPineapple;
    /// <summary>What fruit a card shows, packed as in <see cref="FruitCell"/>, so that cards can be added up.</summary>
    public static int FruitOn(int card) => As(card) switch { Melon => 1, Orange => 1 << 5, Pineapple => 1 << 10, MelonOrange => 1 + (1 << 5), OrangePineapple => (1 << 5) + (1 << 10), MelonPineapple => 1 + (1 << 10), _ => 0 };

    /// <summary>How many cards each player is dealt in the plain game, with six players, and in party games saved before 29 December 2026.</summary>
    public static int HandSize(int players) => players == 6 ? 8 : 12 - players;
    /// <summary>How many cards each player is dealt in this game.</summary>
    public static int HandSize(Board board) => board.GetCount(FreshCell) == 2 ? board.Players > 3 ? 9 : 10 : HandSize(Math.Clamp(board.Players, 2, 6));
    private static bool Pausing(Board board) => board.GetCount(PauseCell) == 1;

    // ── A round, for the rules and the computer alike ───────────────

    public sealed class Blankets
    {
        public int N, Passed;                         // how often the hands have gone round
        public List<int>[] Hands = [], Table = [];    // Table: this round's cards in the order laid, pies too
        public int[] Pies = [], Points = [];          // pies (or lollies) of earlier rounds; points so far
        public int[] Fruit = [];                      // the fruit of earlier rounds, packed
        public int Dessert = Pie;                     // what counts at the end: Pie, Lolly or Melon for fruit
        public int Spilt, SpiltCopies;                             // soups thrown away, as several were laid in one turn
        public int Thrown;                            // second helpings with nothing to copy, spoons nobody could answer

        public Blankets Copy() => new() { N = N, Passed = Passed, Hands = [.. Hands.Select(h => new List<int>(h))], Table = [.. Table.Select(t => new List<int>(t))], Pies = [.. Pies], Points = [.. Points], Fruit = [.. Fruit], Dessert = Dessert, Spilt = Spilt, Thrown = Thrown };

        public bool Done => Hands[0].Count == 0;
        public bool HasBasket(int p) => Hands[p].Count >= 2 && Table[p].Any(c => As(c) == Basket);

        // A copy works on the blanket. Once passed back it is a physical second helping again.
        private int ReturnCard(int p, int kind)
        {
            int index = Table[p].FindIndex(c => As(c) == kind);
            int card = Table[p][index];
            Table[p].RemoveAt(index);
            return card > CopyOf ? Seconds : card;
        }

        /// <summary>The card on a player's blanket that a second helping would do most with, the first laid if equal; 0 on an empty one.</summary>
        public int BestCopy(int p) => Table[p].Count == 0 ? 0 : Table[p].Select(As).Where(c => c != ShoppingList).Distinct().DefaultIfEmpty().MaxBy(card => Liking(p, card, Table[p]));

        /// <summary>Lays a card. A second helping nobody chose for copies the best it can, and is thrown away if there is nothing.</summary>
        public void Lay(int p, int card)
        {
            if (card == Seconds) card = BestCopy(p) is var best and > 0 ? CopyOf + best : 0;
            if (card == 0) Thrown++; else Table[p].Add(card);
        }

        /// <summary>Lays everyone's picks and puts used baskets back, before any hands are passed.</summary>
        public void LayPicks(IReadOnlyList<IReadOnlyList<int>> picks, bool deferSoup = false)
        {
            for (int p = 0; p < N; p++)
            {
                if (picks[p].Count == 2) Hands[p].Add(ReturnCard(p, Basket));
                foreach (int card in picks[p]) Lay(p, card);
            }
            if (!deferSoup) Spill([.. picks.Select(p => p.Count(c => c == Soup))]);
        }

        /// <summary>Passes the hands to the left. A last card lays itself.</summary>
        public void Pass(bool deferSoup = false)
        {
            Hands = [.. Enumerable.Range(0, N).Select(p => Hands[(p + N - 1) % N])];
            Passed++;
            if (Hands[0].Count != 1) return;
            int[] last = [.. Hands.Select(h => h[0] == Soup ? 1 : 0)];
            for (int p = 0; p < N; p++) { Lay(p, Hands[p][0]); Hands[p] = []; }
            if (!deferSoup) Spill(last);
        }

        /// <summary>A whole turn: the picks, the spoons laid before it, and the pass.</summary>
        public void Show(IReadOnlyList<IReadOnlyList<int>> picks, Func<int, int>? wanted = null, List<int>? pack = null, Random? rng = null)
        {
            int[] asking = [.. Enumerable.Range(0, N).Where(HasSpoon)];
            int[]? safe = pack == null ? null : Table.Select(t => t.Count(c => As(c) == Soup)).ToArray();
            LayPicks(picks, pack != null);
            foreach (int p in asking) if (wanted?.Invoke(p) is { } card and not 0) Ask(p, card);
            if (pack == null) { Pass(); return; }
            Shop();
            if (Hands[0].Count == 1)
            {
                safe = Table.Select(t => t.Count(c => As(c) == Soup)).ToArray();
                Pass(true);
                Shop();
            }
            else Pass();

            void Shop()
            {
                for (int seat = 0; seat < N; seat++)
                {
                    while (Table[seat].Remove(ShoppingList))
                    {
                        int best = -1;
                        double value = double.MinValue;
                        for (int k = 0; k < Math.Min(4, pack.Count); k++)
                        {
                            int j = rng!.Next(k, pack.Count);
                            (pack[k], pack[j]) = (pack[j], pack[k]);
                            if (pack[k] == ShoppingList) continue;
                            double score = Liking(seat, pack[k], Table[seat]);
                            if (score > value) (best, value) = (k, score);
                        }
                        if (best < 0) continue;
                        Lay(seat, pack[best]);
                        pack.RemoveAt(best);
                    }
                }
                Spill([.. Table.Select((t, seat) => t.Count(c => As(c) == Soup) - safe![seat])]);
            }
        }

        public bool HasSpoon(int p) => Table[p].Any(c => As(c) == Spoon);

        /// <summary>The first player to the left with a card in the hand, or -1.</summary>
        public int GiverOf(int p, int card) => Enumerable.Range(1, N - 1).Select(k => (p + k) % N).FirstOrDefault(q => Hands[q].Contains(card), -1);

        /// <summary>Uses a player's spoon to ask for a card: it is swapped for it, or thrown away if nobody has one.</summary>
        public void Ask(int p, int card)
        {
            int returned = ReturnCard(p, Spoon);
            int giver = GiverOf(p, card);
            if (giver < 0) { Thrown++; return; }
            Hands[giver].Remove(card);
            Hands[giver].Add(returned);
            Lay(p, card);
        }

        /// <summary>
        /// What a player should ask for, or 0 to keep the spoon. <paramref name="unseen"/> counts the cards of each kind that
        /// may be in a hand that isn't <paramref name="known"/>.
        /// </summary>
        public int Wanted(int p, int[] unseen, bool[] known)
        {
            int all = unseen.Sum(), hidden = Enumerable.Range(0, N).Where(q => q != p && !known[q]).Sum(q => Hands[q].Count), best = 0;
            double top = Hands[p].Count <= 2 ? 0.01 : 3;
            for (int card = 1; card <= Kinds; card++)
            {
                if (card == Spoon) continue;
                bool seen = Enumerable.Range(0, N).Any(q => q != p && known[q] && Hands[q].Contains(card));
                if (!seen && (unseen[card] <= 0 || hidden == 0)) continue;
                double worth = Liking(p, card, Table[p]) * (seen ? 1 : 1 - Math.Pow(1 - (double)unseen[card] / all, hidden));
                if (worth >= top) { best = card; top = worth; }
            }
            return best;
        }

        /// <summary>Two soups or more laid in the same turn are all thrown away.</summary>
        public void Spill(int[] soups)
        {
            if (soups.Sum() < 2) return;
            for (int p = 0; p < N; p++) for (int k = 0; k < soups[p]; k++)
            {
                int index = Table[p].FindLastIndex(c => As(c) == Soup);
                if (Table[p][index] == Soup) Spilt++; else SpiltCopies++;
                Table[p].RemoveAt(index);
            }
        }

        /// <summary>What a blanket is worth by itself: all but the lemonade, the olives, the cloths and what counts at the end.</summary>
        public static int Worth(List<int> table)
        {
            int sandwiches = 0, cheese = 0, berries = 0, cream = 0, eggs = 0, grapes = 0, points = 0;
            foreach (int c in table)
            {
                int card = As(c);
                switch (card)
                {
                    case Sandwich: if (++sandwiches % 2 == 0) points += 5; break;
                    case Cheese: if (++cheese % 3 == 0) points += 10; break;
                    case Berries: berries++; break;
                    case Cream: cream++; break;
                    case Eggs: eggs++; break;
                    case Grapes: grapes++; break;
                    case Soup: points += 3; break;
                    case Teapot: points += Largest(table); break;
                    case Biscuit or Cupcake or Gateau: points += (card - Biscuit + 1) * (cream > 0 ? 3 : 1); cream = Math.Max(0, cream - 1); break;
                }
            }
            return points + CrackerWorth(table) + BerryPoints[Math.Min(5, berries)] + (eggs == 1 ? -3 : eggs > 1 ? 7 : 0) + (grapes == 1 ? 2 : grapes == 2 ? 6 : 0);
        }

        /// <summary>The crackers in sets of different shapes, each set worth the square of its size: the first set has every shape, the second every shape there are two of, and so on.</summary>
        private static int CrackerWorth(List<int> table)
        {
            int[] shapes = [.. Enumerable.Range(RoundCracker, 4).Select(shape => table.Count(c => As(c) == shape))];
            int points = 0;
            for (int set = 1; set <= shapes.Max(); set++) { int size = shapes.Count(n => n >= set); points += size * size; }
            return points;
        }

        /// <summary>The most cards of one colour, for a teapot.</summary>
        private static int Largest(List<int> table)
        {
            var many = new int[Kinds + 1];
            foreach (int c in table) many[ColourOf(c)]++;
            return many.Max();
        }

        private static int Colours(List<int> table) => table.Select(ColourOf).Distinct().Count();
        /// <summary>What each olive is worth to a player: a point for every other with olives, up to four.</summary>
        private int OliveWorth(int p) => Math.Min(4, Enumerable.Range(0, N).Count(q => q != p && Table[q].Any(c => As(c) == Olives)));

        public static int Glasses(List<int> table) => table.Sum(c => As(c) is >= OneGlass and <= ThreeGlasses ? As(c) - OneGlass + 1 : 0);

        /// <summary>Each player's points for the round.</summary>
        public int[] Score()
        {
            var gain = Table.Select(Worth).ToArray();
            if (Table.Any(t => t.Any(c => As(c) == Olives))) for (int p = 0; p < N; p++) gain[p] += Table[p].Count(c => As(c) == Olives) * OliveWorth(p);
            if (Table.Any(t => t.Any(c => As(c) == Cloth)))
            {
                var colours = Table.Select(Colours).ToArray();
                for (int p = 0; p < N; p++) if (colours[p] == colours.Max()) gain[p] += 4 * Table[p].Count(c => As(c) == Cloth);
            }
            var glasses = Table.Select(Glasses).ToArray();
            int most = glasses.Max();
            if (most == 0) return gain;
            if (N == 6)
            {
                int rank = 0;
                foreach (int level in glasses.Where(g => g > 0).Distinct().OrderDescending())
                {
                    Share(glasses, level, 6 - 2 * rank);
                    rank += glasses.Count(g => g == level);
                    if (rank >= 3) break;
                }
                return gain;
            }
            Share(glasses, most, 6);
            if (glasses.Count(g => g == most) == 1 && glasses.Where(g => g < most).Max() is var second and > 0) Share(glasses, second, 3);
            return gain;

            void Share(int[] have, int level, int prize) { int each = prize / have.Count(g => g == level); for (int p = 0; p < N; p++) if (have[p] == level) gain[p] += each; }
        }

        /// <summary>What the pies bring at the end: most +6, fewest −6 (not with two players), shared if equal; nothing if all are equal. Lollies bring 12 for every four, and fruit counts by <see cref="FruitWorth"/>.</summary>
        public int[] PieScore()
        {
            if (Dessert == Melon) return [.. Enumerable.Range(0, N).Select(p => FruitWorth(Fruit[p] + Table[p].Sum(FruitOn)))];
            var pies = Enumerable.Range(0, N).Select(p => Pies[p] + Table[p].Count(IsDessert)).ToArray();
            if (Dessert == Lolly) return [.. pies.Select(n => n / 4 * 12)];
            var score = new int[N];
            int most = pies.Max(), least = pies.Min();
            if (most == least) return score;
            for (int p = 0; p < N; p++)
            {
                if (pies[p] == most) score[p] = 6 / pies.Count(x => x == most);
                else if (pies[p] == least && N > 2) score[p] = -6 / pies.Count(x => x == least);
            }
            return score;
        }

        private static readonly int[] FruitPoints = [-2, 0, 1, 3, 6, 10];
        /// <summary>What fruit is worth at the end, each of the three by itself. Without any it is −6.</summary>
        public static int FruitWorth(int packed) => Enumerable.Range(0, 3).Sum(k => FruitPoints[Math.Min(5, packed >> 5 * k & 31)]);

        /// <summary>Roughly what one more card is worth to a player, with so many cards still to come.</summary>
        public double Liking(int p, int card, List<int> table)
        {
            card = As(card);
            int left = Math.Max(0, Hands[p].Count - 1);
            int Of(int c) => table.Count(x => As(x) == c);
            double hope = Math.Min(1, left / 6.0);
            switch (card)
            {
                case ShoppingList: return 3.9;
                case Spoon: return 2.5 * hope;
                case Seconds: return table.Count == 0 ? -3 : table.Select(As).Distinct().Max(copied => Liking(p, copied, table));
                case Sandwich: return Of(Sandwich) % 2 == 1 ? 5 : 2.6 * hope;
                case Cheese: return (Of(Cheese) % 3) switch { 2 => 10, 1 => left >= 2 ? 4.2 * hope + 0.5 : 0, _ => left >= 4 ? 3.4 * hope : 0 };
                case Berries: int b = Of(Berries); return b >= 5 ? 0 : b + 1 + (left >= 3 ? 1.2 * hope : 0);
                case >= OneGlass and <= ThreeGlasses: return (card - OneGlass + 1) * 1.15;
                case >= Biscuit and <= Gateau:
                    int cream = 0;
                    foreach (int c in table) { int counted = As(c); cream = counted == Cream ? cream + 1 : counted is >= Biscuit and <= Gateau ? Math.Max(0, cream - 1) : cream; }
                    return (card - Biscuit + 1) * (cream > 0 ? 3 : 1);
                case Cream: return left >= 2 ? 3 * hope + 0.4 : 0;
                case Pie: return N > 2 ? 2.4 : 1.8;
                case Lolly: return ((Pies[p] + Of(Lolly)) % 4) switch { 3 => 11, 2 => 4, 1 => 2.6, _ => 1.6 };
                case Eggs: return Of(Eggs) switch { 0 => left >= 2 ? 5.5 * hope - 2 : -3, 1 => 10, _ => 0 };
                case Grapes: return Of(Grapes) switch { 0 => 2 + 1.6 * hope, 1 => 4, 2 => -6, _ => 0 };
                case Olives: int others = OliveWorth(p); return others + 0.35 * hope * (N - 1 - others) + (others > 0 ? 0 : 0.2);
                case Soup: return N > 3 ? 1.9 : 2.3;
                case Teapot: return Math.Max(1, Largest(table)) + 1.8 * hope;
                case Cloth: return Colours(table) >= Enumerable.Range(0, N).Where(q => q != p).Max(q => Colours(Table[q])) ? 3 : 1.8;
                case >= RoundCracker and <= StarCracker:
                    // What it adds now, and a little for each shape that would still be missing.
                    List<int> with = [.. table, card];
                    return CrackerWorth(with) - CrackerWorth(table) + 0.35 * hope * Enumerable.Range(RoundCracker, 4).Count(shape => !with.Any(c => As(c) == shape));
                case >= Melon and <= MelonPineapple:
                    int fruit = Fruit[p] + table.Sum(FruitOn);
                    return FruitWorth(fruit + FruitOn(card)) - FruitWorth(fruit) + 0.4 * hope;
                default: return left >= 4 ? 1.6 * hope : 0;
            }
        }

        /// <summary>A sensible pick: one card, or two with the basket when both are worth having.</summary>
        public List<int> Sensible(int p, Random rng, double doubt)
        {
            var hand = Hands[p];
            int best = 0; double top = double.MinValue;
            foreach (int c in hand) if (Liking(p, c, Table[p]) + rng.NextDouble() * doubt is var v && v > top) (best, top) = (c, v);
            if (!HasBasket(p)) return [best];
            var after = new List<int>(Table[p]);
            if (best != Seconds) after.Add(best);
            int next = 0; double second = double.MinValue;
            bool skipped = false;
            foreach (int c in hand)
            {
                if (c == best && !skipped) { skipped = true; continue; }
                if (Liking(p, c, after) is var v && v > second) (next, second) = (c, v);
            }
            if (second < 2.9 && hand.Count > 3) return [best];
            return Order(best, next);
        }

        /// <summary>Cream goes down before a cake.</summary>
        public static List<int> Order(int a, int b) => b == Cream && a is >= Biscuit and <= Gateau ? [b, a] : [a, b];
    }

    internal Blankets Read(Board board)
    {
        var all = Everyone(board);
        return new Blankets
        {
            N = all.Count, Passed = board.GetCount(PassedCell),
            Hands = [.. all.Select(p => Cards(board, HandCell(p, 0), HandRoom))], Table = [.. all.Select(p => Cards(board, TableCell(p, 0), Room(p)))],
            Pies = [.. all.Select(p => board.GetCount(PiesCell(p)))], Points = [.. all.Select(p => board.GetCount(PointsCell(p)) - PointsZero)],
            Fruit = [.. all.Select(p => board.GetCount(FruitCell(p)))], Dessert = new[] { Lolly, Melon }.FirstOrDefault(d => Has(MenuOn(board), d), Pie)
        };
    }

    private static List<int> Cards(Board board, int first, int room) => [.. Enumerable.Range(first, room).Select(board.GetCount).Where(c => c > 0)];

    private static void Lay(Board board, int first, int room, Player owner, List<int> cards, PieceType piece)
    {
        for (int k = 0; k < room; k++)
        {
            board.UndoMove(first + k);
            if (k < cards.Count) Set(board, first + k, owner, piece, cards[k]);
        }
    }

    private void Write(Board board, Blankets b)
    {
        foreach (var p in Everyone(board))
        {
            Lay(board, HandCell(p, 0), HandRoom, p, [.. b.Hands[(int)p - 1].Order()], PieceType.Pawn);
            Lay(board, PickCell(p, 0), 2, p, [], PieceType.Pawn);
            Lay(board, TableCell(p, 0), Room(p), p, b.Table[(int)p - 1], PieceType.Queen);
        }
        board.SetCount(PassedCell, b.Passed);
    }

    // ── The deal and the moves ──────────────────────────────────────

    protected override void LayOut(Board board)
    {
        foreach (var p in Everyone(board))
        {
            Set(board, PointsCell(p), p, PieceType.King, PointsZero);
            Set(board, PiesCell(p), p, PieceType.Mark, 0);
        }
        if (MenuOf(board.Variant, PlayersIn(board)) is var menu and > 0) Set(board, MenuCell, Player.None, PieceType.Mark, menu);
    }

    protected override void Deal(Board board, Random rng)
    {
        if (MenuOf(board.Variant, PlayersIn(board)) == 0) Set(board, MenuCell, Player.None, PieceType.Mark, ChooseMenu(PlayersIn(board), rng));
        if (Fresh(board) || board.Variant == 8) board.SetCount(ShuffleCell, rng.Next());
        if (!Fresh(board)) Shuffle(board, rng, Expand(PackOf(MenuOn(board))));
        NewRound(board);
    }

    /// <summary>Whether all the cards are shuffled again for every round. The plain game has one pack for all three.</summary>
    private static bool Fresh(Board board) => Math.Clamp(board.Players, 2, 6) == 6 || board.GetCount(FreshCell) > 0;

    protected override IReadOnlyList<GameAction> DealActions(Board board) =>
        [new GameAction(DealLabel, DealMove(board), TurnCellOf(board), Primary: true)];
    protected override int ComputerDeal(Board board, Difficulty difficulty) => DealMove(board);
    /// <summary>
    /// Deals of the party menus from here up have the party set's hands too. Those from LaterFrom have only the fresh pack, and
    /// older ones one pack for all three rounds: games saved then still replay as they were played. An encoded move leaves room for no more seeds.
    /// </summary>
    public const int PartyFrom = LaterFrom + LaterSeeds, PartySeeds = 4_500;
    private int DealMove(Board board) => board.Variant > 0 && PlayersIn(board) < 6 ? PartyFrom + Random.Next(PartySeeds) : DealMove();
    protected override bool IsDeal(int from) => from >= DealFrom && from < PartyFrom + PartySeeds;

    protected override void StartDeal(Board board, int from)
    {
        if (from >= LaterFrom && board.Variant > 0 && PlayersIn(board) < 6) board.SetCount(FreshCell, from >= PartyFrom ? 2 : 1);
        base.StartDeal(board, from);
    }

    private static int[] Expand(int[] pack) => [.. pack.SelectMany((count, kind) => Enumerable.Repeat(kind, count))];

    private static Random NextShuffle(Board board)
    {
        var rng = new Random(board.GetCount(ShuffleCell));
        board.SetCount(ShuffleCell, rng.Next());
        return rng;
    }

    private static void Shuffle(Board board, Random rng, int[] all)
    {
        int[] order = Shuffled(all.Length, rng);
        for (int k = 0; k < order.Length; k++) board.SetCount(Deck + k, all[order[k]]);
        board.SetCount(DeckCount, order.Length);
    }

    // Cumulative supplies. Undealt desserts stay available, and only real dessert cards are withheld.
    public static int[] PackForRound(int menu, int round, int players)
    {
        var pack = PackOf(menu);
        int total = (players == 6 ? new[] { 7, 12, 15 } : [5, 8, 10])[Math.Clamp(round, 1, Rounds) - 1];
        if (Has(menu, Melon))
            for (int i = 0; i < 6; i++) pack[Melon + i] = (total + 5 - i) / 6;
        else pack[Has(menu, Pie) ? Pie : Lolly] = total;
        return pack;
    }

    private void NewRound(Board board)
    {
        var b = Read(board);
        bool fresh = Fresh(board);
        if (fresh)
        {
            var pack = PackForRound(MenuOn(board), board.GetCount(RoundCell) + 1, b.N);
            for (int c = 1; c <= Kinds; c++)
            {
                if (IsDessert(c)) pack[c] -= board.GetCount(UsedCell(c)) + b.Table.Sum(t => t.Count(x => x == c));
                else board.SetCount(UsedCell(c), 0);
            }
            Shuffle(board, NextShuffle(board), Expand(pack));
        }
        int left = board.GetCount(DeckCount);
        for (int p = 0; p < b.N; p++)
        {
            foreach (int c in b.Table[p])
            {
                int card = c > CopyOf ? Seconds : c;
                if (!fresh || IsDessert(card)) board.SetCount(UsedCell(card), board.GetCount(UsedCell(card)) + 1);
                if (IsDessert(c)) b.Pies[p]++;
            }
            Set(board, PiesCell((Player)(p + 1)), (Player)(p + 1), PieceType.Mark, b.Pies[p]);
            board.SetCount(FruitCell((Player)(p + 1)), b.Fruit[p] + b.Table[p].Sum(FruitOn));
            board.UndoMove(GainCell((Player)(p + 1)));
            b.Table[p] = [];
            for (int k = 0; k < HandSize(board); k++) { b.Hands[p].Add(board.GetCount(Deck + --left)); board.SetCount(Deck + left, 0); }
        }
        board.SetCount(ChangedHands, 0);
        b.Passed = 0;
        Write(board, b);
        board.SetCount(DeckCount, left);
        board.SetCount(PauseCell, 0);
        board.SetCount(RoundCell, board.GetCount(RoundCell) + 1);
        SetTurn(board, Player.X);
    }

    private static List<int> Picks(Board board, Player p) => Cards(board, PickCell(p, 0), 2);

    /// <summary>Asks the next player with a spoon, or passes the hands on when nobody is left to ask.</summary>
    private void GoOn(Board board, Blankets b)
    {
        int asking = board.GetCount(AskCell);
        if (asking != 0)
        {
            Write(board, b);
            SetTurn(board, (Player)(System.Numerics.BitOperations.TrailingZeroCount(asking) + 1));
            return;
        }
        if (board.Variant == 8)
        {
            if (OfferList(board, b)) return;
            if (!b.Done)
            {
                RememberSoup(board, b);
                b.Pass(true);
                if (b.Done && OfferList(board, b)) return;
                board.SetCount(SoupCell, 0);
            }
        }
        else b.Pass();
        board.SetCount(UsedCells + Soup, board.GetCount(UsedCells + Soup) + b.Spilt);
        Write(board, b);
        SetTurn(board, Player.X);
        if (!b.Done) return;

        int[] gain = b.Score(), pies = board.GetCount(RoundCell) == Rounds ? b.PieScore() : new int[b.N];
        foreach (var p in Everyone(board))
        {
            int i = (int)p - 1;
            board.SetCount(PointsCell(p), PointsZero + b.Points[i] + gain[i] + pies[i]);
            Set(board, GainCell(p), p, PieceType.Mark, PointsZero + gain[i] + pies[i]);
        }
        if (board.GetCount(RoundCell) == Rounds) Finish(board);
        else board.SetCount(PauseCell, 1);
    }

    // Record the soups already safe on each blanket before a reveal, including the last automatic one.
    private static void RememberSoup(Board board, Blankets b) =>
        board.SetCount(SoupCell, b.Table.Select((t, p) => t.Count(c => As(c) == Soup) << (4 * p)).Sum());

    private static void Discard(Board board, int kind, int count = 1) =>
        board.SetCount(UsedCell(kind), board.GetCount(UsedCell(kind)) + count);

    private static bool Choosing(Board board) => board.GetCount(Offer) != 0;

    private bool OfferList(Board board, Blankets b)
    {
        Discard(board, Seconds, b.Thrown);
        b.Thrown = 0;
        while (Array.FindIndex(b.Table, t => t.Contains(ShoppingList)) is var seat and >= 0)
        {
            b.Table[seat].Remove(ShoppingList);
            Discard(board, ShoppingList);
            int left = board.GetCount(DeckCount);
            int[] top = [.. Enumerable.Range(1, Math.Min(4, left)).Select(i => board.GetCount(Deck + left - i))];
            if (top.Any(c => c != ShoppingList))
            {
                var owner = (Player)(seat + 1);
                Write(board, b);
                Lay(board, Offer, 4, owner, [.. top], PieceType.Pawn);
                SetTurn(board, owner);
                return true;
            }
            Shuffle(board, NextShuffle(board), [.. Cards(board, Deck, left)]);
        }
        int safe = board.GetCount(SoupCell);
        b.Spill([.. b.Table.Select((t, p) => t.Count(c => As(c) == Soup) - ((safe >> (4 * p)) & 15))]);
        Discard(board, Seconds, b.SpiltCopies);
        Discard(board, Soup, b.Spilt);
        b.Spilt = b.SpiltCopies = 0;
        board.SetCount(SoupCell, 0);
        return false;
    }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        if (Pausing(board) || board.GetCount(AskCell) != 0) return;
        if (Choosing(board))
        {
            foreach (int i in Enumerable.Range(Offer, 4))
                if (board.GetCount(i) is > 0 and not ShoppingList) into.Add((-1, i));
            return;
        }
        var laid = Enumerable.Range(0, Room(player)).Select(k => TableCell(player, k)).Where(cell => board.GetCount(cell) > 0).ToList();
        for (int k = 0; k < HandRoom; k++)
        {
            int cell = HandCell(player, k);
            // A second helping goes from the hand to the card it copies, in one move: two would show the others what it is.
            if (board.GetCount(cell) == Seconds && laid.Count > 0) into.AddRange(laid.Select(copied => (cell, copied)));
            else if (board.GetCount(cell) > 0) into.Add((-1, cell));
        }
    }

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        if (Choosing(board)) yield break;
        if (board.GetCount(AskCell) != 0)
        {
            yield return new GameAction("Keep the spoon", KeepFrom, 0, Primary: true);
            for (int kind = 1; kind <= Kinds; kind++)
                if (kind != Spoon && Has(MenuOn(board), kind))
                    yield return new GameAction($"Ask for: {Names[kind]}", AskFrom + kind, 0);
            yield break;
        }
        if (Pausing(board)) yield return new GameAction("Deal the next round", NextFrom, 0, Primary: true);
        else if (board.GetCount(BasketCell) == 1) yield return new GameAction("Take only one", BackFrom, 0);
        else if (Read(board).HasBasket((int)player - 1)) yield return new GameAction("Use the basket: take two", UseFrom, 0);
    }

    protected override void Play(Board board, int from, int to, Player player)
    {
        if (Choosing(board))
        {
            var state = Read(board);
            state.Lay((int)player - 1, board.GetCount(to));
            Lay(board, Offer, 4, player, [], PieceType.Pawn);
            int left = board.GetCount(DeckCount);
            var pack = Cards(board, Deck, left);
            pack.RemoveAt(left - 1 - (to - Offer));
            board.SetCount(Deck + left - 1, 0);
            Shuffle(board, NextShuffle(board), [.. pack]);
            GoOn(board, state);
            return;
        }
        if (board.GetCount(AskCell) is var asking and not 0)
        {
            board.SetCount(AskCell, asking & (asking - 1));
            var now = Read(board);
            if (from != KeepFrom)
            {
                int seat = (int)player - 1;
                int spoon = now.Table[seat].First(c => As(c) == Spoon);
                int giver = now.GiverOf(seat, from - AskFrom);
                bool failed = giver < 0;
                if (!failed && (board.Variant == 8 || now.N == 6))
                {
                    int shift = 4 * ((giver - now.Passed % now.N + now.N) % now.N);
                    board.SetCount(ChangedHands, (board.GetCount(ChangedHands) & ~(15 << shift)) | ((now.Passed + 1) << shift));
                }
                now.Ask(seat, from - AskFrom);
                if (now.Thrown > 0) Discard(board, failed && spoon == Spoon ? Spoon : Seconds);
                now.Thrown = 0;
            }
            GoOn(board, now);
            return;
        }
        switch (from)
        {
            case NextFrom: NewRound(board); return;
            case UseFrom: board.SetCount(BasketCell, 1); return;
            case BackFrom when Picks(board, player).Count == 0: board.SetCount(BasketCell, 0); return;
        }
        if (from < board.CellCount)
        {
            int k = Picks(board, player).Count, cell = from == -1 ? to : from;
            Set(board, PickCell(player, k), player, PieceType.Pawn, from == -1 ? board.GetCount(to) : CopyOf + As(board.GetCount(to)));
            board.UndoMove(cell);
            if (board.GetCount(BasketCell) == 1 && k == 0) return;
        }
        // The hidden picks stay face down until everyone has picked.
        board.SetCount(BasketCell, 0);
        if ((int)player < PlayersIn(board)) { SetTurn(board, After(board, player)); return; }

        var b = Read(board);
        // A spoon laid now can't be used yet.
        board.SetCount(AskCell, Enumerable.Range(0, b.N).Where(b.HasSpoon).Sum(p => 1 << p));
        if (board.Variant == 8) RememberSoup(board, b);
        b.LayPicks([.. Everyone(board).Select(p => (IReadOnlyList<int>)Picks(board, p))], board.Variant == 8);
        Discard(board, Seconds, b.Thrown);
        b.Thrown = 0;
        GoOn(board, b);
        Discard(board, Seconds, b.Thrown);
    }

    public override int ScoreOf(Board board, Player player) => IsValidBoard(board) ? board.GetCount(PointsCell(player)) - PointsZero : 0;
    protected override int TieBreak(Board board, Player player) => AllPies(board, player);
    private static int AllPies(Board board, Player player) => board.GetCount(PiesCell(player)) + Cards(board, TableCell(player, 0), Room(player)).Count(IsDessert);

    // ── The computer ────────────────────────────────────────────────

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        if (Pausing(board)) return Encode(NextFrom, 0);
        var b = Read(board);
        int me = (int)player - 1;
        if (Choosing(board))
        {
            int safe = board.GetCount(SoupCell);
            bool soupShown = b.Table.Where((table, seat) =>
                table.Count(c => As(c) == Soup) > ((safe >> (4 * seat)) & 15)).Any();
            double Value(int card)
            {
                int laid = card == Seconds ? b.BestCopy(me) : card;
                if (laid == Soup) return soupShown ? -1 : 3;
                if (b.Done && laid is Basket or Spoon or Cream) return 0;
                return b.Liking(me, card, b.Table[me]);
            }
            int choice = Enumerable.Range(Offer, 4).Where(i => board.GetCount(i) is > 0 and not ShoppingList)
                .MaxBy(i => Value(board.GetCount(i)));
            return Encode(-1, choice);
        }
        if (board.GetCount(AskCell) != 0)
        {
            var known = Known(board, b, me);
            // Easy asks for what it likes best, whether or not anybody is likely to have it.
            int card = difficulty == Difficulty.Easy ? Enumerable.Range(1, Kinds).Where(c => c != Spoon && Has(MenuOn(board), c)).MaxBy(c => b.Liking(me, c, b.Table[me])) : b.Wanted(me, Unseen(board, b, known), known);
            return Encode(card == 0 ? KeepFrom : AskFrom + card, 0);
        }
        if (Picks(board, player).Count > 0 || board.GetCount(BasketCell) == 1)
        {
            int best = b.Hands[me].MaxBy(c => b.Liking(me, c, b.Table[me]));
            int cell = HandCell(player, IndexOf(board, player, best));
            return best == Seconds && b.Table[me].Count > 0
                ? Encode(cell, TableCell(player, b.Table[me].FindIndex(c => As(c) == b.BestCopy(me))))
                : Encode(-1, cell);
        }
        var pick = difficulty switch
        {
            Difficulty.Easy => b.Sensible(me, Random, 7),
            Difficulty.Medium => b.Sensible(me, Random, 1.5),
            _ => PlayedOut(board, b, me)
        };
        if (pick.Count == 2 && pick.Contains(Seconds))
        {
            var pair = new List<int> { Encode(UseFrom, 0) };
            foreach (int c in pick)
            {
                int slot = IndexOf(board, player, c) + (pair.Count == 2 && pick[0] == c ? 1 : 0);
                int source = HandCell(player, slot);
                pair.Add(c == Seconds
                    ? Encode(source, TableCell(player, b.Table[me].FindIndex(x => As(x) == b.BestCopy(me))))
                    : Encode(-1, source));
            }
            return Plan(board, player, pair);
        }
        if (pick[0] == Seconds && b.Table[me].Count > 0) pick = [CopyOf + b.BestCopy(me)];
        if (pick[0] > CopyOf) return Encode(HandCell(player, IndexOf(board, player, Seconds)), TableCell(player, b.Table[me].FindIndex(c => As(c) == As(pick[0]))));
        var clicks = pick.Select(c => Encode(-1, HandCell(player, IndexOf(board, player, c)))).ToList();
        if (pick.Count == 2)
        {
            if (pick[0] == pick[1]) clicks[1]++;
            clicks.Insert(0, Encode(UseFrom, 0));
        }
        return Plan(board, player, clicks);
    }

    private static int IndexOf(Board board, Player p, int card) => Enumerable.Range(0, HandRoom).First(k => board.GetCount(HandCell(p, k)) == card);

    // One nibble per original hand. After an exchange trust it only once held again.
    // On the old spoon menu both the requested card and the returned spoon are public.
    private const int ChangedHands = 408;
    /// <summary>1 in a game whose rounds each have a fresh pack, as in the party set, and 2 if the hands are the party set's too. Six players always have both.</summary>
    public const int FreshCell = 409;
    internal static bool[] Known(Board board, Blankets b, int me)
    {
        var known = new bool[b.N];
        for (int q = 0; q < b.N; q++)
        {
            int original = (q - b.Passed % b.N + b.N) % b.N;
            int changed = board.GetCount(ChangedHands) >> (4 * original) & 15;
            int lastHeld = b.Passed - (q - me + b.N) % b.N;
            known[q] = q == me || lastHeld >= changed;
        }
        return known;
    }

    /// <summary>How many cards of each kind may be in the hands that aren't known, or left in the pack.</summary>
    internal static int[] Unseen(Board board, Blankets b, bool[] known)
    {
        var left = Fresh(board) ? PackForRound(MenuOn(board), board.GetCount(RoundCell), b.N) : PackOf(MenuOn(board));
        for (int c = 1; c <= Kinds; c++) left[c] -= board.GetCount(UsedCell(c));
        foreach (int c in b.Table.SelectMany(t => t)) left[c > CopyOf ? Seconds : c]--;
        for (int q = 0; q < b.N; q++) if (known[q]) foreach (int c in b.Hands[q]) left[c]--;
        return left;
    }

    internal int? SimulationCount { get; init; }

    /// <summary>
    /// Hard: deals the hands it hasn't held at random from the cards it hasn't seen, and plays the round out many times
    /// for each pick. A hand it has held it knows, since everything taken from it since lies open on a blanket.
    /// </summary>
    private List<int> PlayedOut(Board board, Blankets now, int me)
    {
        // Undo the secret picks made before this player's: those hands count as whole, and what a second helping will copy isn't known.
        now = now.Copy();
        for (int q = 0; q < now.N; q++)
        {
            if (q == me) continue;
            now.Hands[q].AddRange(Picks(board, (Player)(q + 1)).Select(c => c > CopyOf ? Seconds : c));
            // The restored card's position must not identify the secret pick.
            now.Hands[q].Sort();
        }

        var hand = now.Hands[me];
        var kinds = hand.Distinct().ToList();
        var options = kinds.Select(c => new List<int> { c }).ToList();
        if (kinds.Contains(Seconds) && now.Table[me].Count > 0)
            options = [.. options.Where(o => o[0] != Seconds), .. now.Table[me].Select(As).Distinct().Select(copied => new List<int> { CopyOf + copied })];
        if (now.HasBasket(me))
            options.AddRange(kinds.SelectMany((a, i) => kinds.Skip(i).Where(b => b != a || hand.Count(c => c == a) > 1).Select(b => Blankets.Order(a, b)))
                .OrderByDescending(o => now.Liking(me, o[0], now.Table[me]) + now.Liking(me, o[1], o[0] == Seconds ? now.Table[me] : [.. now.Table[me], o[0]])).Take(8));
        if (options.Count == 1) return options[0];

        var known = Known(board, now, me);
        int[] left = Unseen(board, now, known);
        var pool = left.SelectMany((n, c) => Enumerable.Repeat(c, Math.Max(0, n))).ToArray();

        // In the rounds it makes up, everybody asks by the odds, not by what the made-up hands hold.
        int[] spoons = Unseen(board, now, [.. known.Select((_, q) => q == me)]);
        var nobody = new bool[now.N];
        bool last = board.GetCount(RoundCell) == Rounds;
        var total = new double[options.Count];
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int round = 0; round < (SimulationCount ?? 300) && (SimulationCount.HasValue || round == 0 || clock.ElapsedMilliseconds < 500); round++)
        {
            var guess = now.Copy();
            int[] order = Shuffled(pool.Length, Random);
            int at = 0;
            for (int q = 0; q < now.N; q++) if (!known[q]) guess.Hands[q] = [.. now.Hands[q].Select(_ => pool[order[at++]])];
            int luck = Random.Next();
            for (int i = 0; i < options.Count; i++)
            {
                var b = guess.Copy();
                var rng = new Random(luck);
                List<int>? pack = board.Variant == 8 ? [.. order.Skip(at).Select(k => pool[k])] : null;
                for (bool first = true; !b.Done; first = false)
                {
                    var picks = Enumerable.Range(0, b.N).Select(q => q == me && first ? options[i] : b.Sensible(q, rng, 1.5)).ToList();
                    for (int q = 0; q < b.N; q++) foreach (int c in picks[q]) b.Hands[q].Remove(c > CopyOf ? Seconds : c);
                    b.Show(picks, p => b.Wanted(p, spoons, nobody), pack, rng);
                }
                int[] gain = b.Score(), pies = b.PieScore();
                double Points(int q) => b.Points[q] + gain[q] + pies[q] * (last ? 1 : 0.6);
                double mine = Points(me), best = Enumerable.Range(0, b.N).Where(q => q != me).Max(Points);
                total[i] += mine - best + (last ? mine > best ? 15 : 0 : 0);
            }
        }
        return options[Array.IndexOf(total, total.Max())];
    }

    // ── Words ───────────────────────────────────────────────────────

    private static string CardName(int card) => card > CopyOf ? $"Second helping of {Names[As(card)].ToLowerInvariant()}" : Names[card];

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        int round = board.GetCount(RoundCell);
        if (Choosing(board)) return "Choose one card from the pack. The others go back. You cannot take another list.";
        if (board.GetCount(AskCell) != 0) return $"{name(player)} can ask for a card or keep the spoon.";
        if (Pausing(board)) return $"End of round {round}: {string.Join(", ", Everyone(board).Select(p => $"{name(p)} +{board.GetCount(GainCell(p)) - PointsZero}"))}.";
        if (board.GetCount(BasketCell) == 1) return Picks(board, player).Count == 0 ? "Pick two cards. The basket goes back in the hand you pass on." : "Pick the second card.";
        return $"Round {round} of {Rounds}. Pick a card to keep. The rest go to {name(After(board, player))}."
            + (Has(MenuOn(board), Seconds) ? " For a second helping, click it and then the card on your blanket that it copies." : "");
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (IsDeal(from) || from == NextFrom) return "Dealt a round";
        if (Choosing(before)) return "Uses a shopping list";
        if (from == UseFrom) return "Uses the basket";
        if (from == BackFrom) return "Takes only one";
        var (was, now) = (Read(before), Read(after));
        string end = now.Done && !Pausing(before) ? $". The last cards: {string.Join("; ", now.Table.Select(t => t.Count > 0 ? CardName(t[^1]) : "none"))}" : "";
        if (from == KeepFrom) return "Keeps the spoon" + end;
        if (from >= AskFrom && from <= AskFrom + Kinds)
        {
            int me = (int)mover - 1, giver = was.GiverOf(me, from - AskFrom);
            return $"Asks for a card with the spoon: {Names[from - AskFrom]}" + (giver < 0 ? ". Nobody has one, and the spoon is put away"
                : $", from the {new[] { "", "next", "second", "third", "fourth", "fifth" }[(giver - me + was.N) % was.N]} player{(giver == (me + 1) % was.N ? "" : " to the left")}") + end;
        }
        if ((int)mover < PlayersIn(before)) return "Picks a card";
        // All the picks are shown now: say what everyone took.
        if (Picks(before, mover).Count == 0 && before.GetCount(BasketCell) == 1) return "Picks a card";
        string spilt = after.GetCount(UsedCells + Soup) > before.GetCount(UsedCells + Soup) ? ". Too many soups at once: they are thrown away" : "";
        return "All show: " + string.Join("; ", Enumerable.Range(0, now.N).Select(p =>
        {
            string text = string.Join(" + ", now.Table[p].Skip(Math.Max(0, was.Table[p].Count - (Picks(before, (Player)(p + 1)).Count == 2 || p == now.N - 1 && before.GetCount(BasketCell) == 1 ? 1 : 0))).Select(CardName));
            return text.Length > 0 ? text : "nothing that stays";
        })) + spilt;
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => Size;
    public override int Rows(int size) => 8;
    public override bool HidesInformation => true;
    public override bool IsPrivate(int cell, PieceType piece) => piece == PieceType.Pawn;
    public override bool IsSecret(int cell) => cell >= Deck && cell < Sixth || cell == ShuffleCell || cell == BasketCell;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("🧺", false);

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (piece == PieceType.None) return "";
        if (cell == MenuCell) return $"The menu: {string.Join(", ", Enumerable.Range(1, Kinds).Where(k => Has(count, k)).Select(k => Names[k].ToLowerInvariant()))}";
        var (kind, col) = WhatIs(cell);
        return kind switch
        {
            'h' when cell >= Offer => visible ? $"From the pack. {CardName(count)}." : "A hidden card",
            'h' => !visible ? "A hidden card" : count > 0 ? $"{(col < HandRoom ? "In hand" : "Picked")}: {CardName(count)}" : "",
            't' => count > 0 ? $"On the blanket: {CardName(count)}" : "",
            _ when col == 0 => $"{count} pies, lollies or fruit cards from earlier rounds",
            _ when col == 1 => Counted.Of(count - PointsZero, "point"),
            _ => $"{Counted.Of(count - PointsZero, "point")} this round"
        };
    }

    /// <summary>A hand (h), a blanket (t) or the numbers (n: pies, points and the round's points), and which place in it.</summary>
    private static (char Kind, int Col) WhatIs(int cell)
    {
        if (cell >= Offer) return ('h', cell - Offer);
        if (cell >= Sixth + 28) return ('n', cell - Sixth - 28);
        if (cell >= Sixth + 12) return ('t', cell - Sixth - 12);
        if (cell >= Sixth) return ('h', cell - Sixth);
        int row = cell / Size, col = cell % Size;
        if (row < 4 && col >= Side) return (row == 0 ? 'h' : row == 1 ? 't' : 'n', col - Side);
        return row < 4 ? ('h', col) : col < TableRoom ? ('t', col) : ('n', col - 18);
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (piece == PieceType.None || cell == MenuCell) return ("", "look-off");
        if (!visible) return ("?", LookOf(owner));
        var (kind, col) = WhatIs(cell);
        if (kind != 'n' && count > CopyOf) return ($"🍽️{Glyphs[As(count)]}", LookOf(owner));
        return (kind == 'n' && col > 0 ? $"{count - PointsZero}" : kind == 'n' ? $"{count}🥧" : count is > 0 and <= Kinds ? Glyphs[count] : "", LookOf(owner));
    }

    internal static readonly string[] Glyphs = ["", "🥪", "🧀", "🍓", "1🍋", "2🍋", "3🍋", "🍪", "🧁", "🍰", "🍦", "🥧", "🧺", "🥚", "🍇", "🫒", "🍲", "🫖", "🏁", "🍡", "●🍘", "■🍘", "▲🍘", "★🍘", "🍉", "🍊", "🍍", "🍉🍊", "🍊🍍", "🍉🍍", "🍽️", "🥄", "📝"];
}
