using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>Koi-Koi: capture cards by month, complete sets and decide whether to stop or call koi-koi.</summary>
public sealed class KoiKoiRules(Random random) : TableGame(random)
{
    public KoiKoiRules() : this(new Random()) { }

    public const int Size = 24, Cards = 48, FieldSlots = 18;
    public const int OHandStart = 0, OTakenStart = 24, FieldStart = 72, XTakenStart = 96, XHandStart = 144;
    public const int StateStart = 168, PackStart = 216;
    public const int SpecialPoints = 6;
    public const int StopFrom = 2000, KoiFrom = 2001, NextFrom = 10_000;

    public const int XTotal = StateStart, OTotal = StateStart + 1, RoundNumber = StateStart + 2;
    public const int XThreshold = StateStart + 3, OThreshold = StateStart + 4, TurnCard = StateStart + 5;
    public const int PackCount = StateStart + 6, Awaited = StateStart + 7, LastScorer = StateStart + 8;
    public const int LastPoints = StateStart + 9, RoundStarter = StateStart + 10;
    public const int XKoi = StateStart + 11, OKoi = StateStart + 12;

    /// <summary>The cards that the sets call by name.</summary>
    public const int Curtain = 9, Butterflies = 21, Boar = 25, FullMoon = 29, SakeCup = 33, Deer = 37, RainMan = 41;

    public const int AwaitHand = 0, AwaitTurnChoice = 1, AwaitStop = 2, AwaitNext = 3;

    public static readonly string[] Variants = ["Six rounds", "Three rounds", "Twelve rounds", "Six rounds, the sake cup is also a plain", "Six rounds, no cherry or moon viewing", "Six rounds, a point for the starter when nobody scores"];
    public static readonly int[] RoundCounts = [6, 3, 12, 6, 6, 6];
    /// <summary>The rule sets for one house or another.</summary>
    public const int SakeIsPlain = 3, NoViewing = 4, StarterPoint = 5;
    public override GameType Type => GameType.KoiKoi;
    protected override int GridSize => Size;
    protected override int MostPlayers => 2;

    public readonly record struct CardDefinition(int Card, string Kind, string Name, string Month);

    public static readonly CardDefinition[] CardTable =
    [
        new(1,"bright","Crane","January pine"), new(2,"poetry","Poetry ribbon","January pine"), new(3,"plain","Plain","January pine"), new(4,"plain","Plain","January pine"),
        new(5,"animal","Warbler","February plum"), new(6,"poetry","Poetry ribbon","February plum"), new(7,"plain","Plain","February plum"), new(8,"plain","Plain","February plum"),
        new(9,"bright","Curtain","March cherry"), new(10,"poetry","Poetry ribbon","March cherry"), new(11,"plain","Plain","March cherry"), new(12,"plain","Plain","March cherry"),
        new(13,"animal","Cuckoo","April wisteria"), new(14,"red","Red ribbon","April wisteria"), new(15,"plain","Plain","April wisteria"), new(16,"plain","Plain","April wisteria"),
        new(17,"animal","Bridge","May iris"), new(18,"red","Red ribbon","May iris"), new(19,"plain","Plain","May iris"), new(20,"plain","Plain","May iris"),
        new(21,"animal","Butterflies","June peony"), new(22,"blue","Blue ribbon","June peony"), new(23,"plain","Plain","June peony"), new(24,"plain","Plain","June peony"),
        new(25,"animal","Boar","July bush clover"), new(26,"red","Red ribbon","July bush clover"), new(27,"plain","Plain","July bush clover"), new(28,"plain","Plain","July bush clover"),
        new(29,"bright","Full moon","August pampas grass"), new(30,"animal","Geese","August pampas grass"), new(31,"plain","Plain","August pampas grass"), new(32,"plain","Plain","August pampas grass"),
        new(33,"animal","Sake cup","September chrysanthemum"), new(34,"blue","Blue ribbon","September chrysanthemum"), new(35,"plain","Plain","September chrysanthemum"), new(36,"plain","Plain","September chrysanthemum"),
        new(37,"animal","Deer","October maple"), new(38,"blue","Blue ribbon","October maple"), new(39,"plain","Plain","October maple"), new(40,"plain","Plain","October maple"),
        new(41,"bright","Rain man","November willow"), new(42,"animal","Swallow","November willow"), new(43,"red","Red ribbon","November willow"), new(44,"plain","Plain (lightning)","November willow"),
        new(45,"bright","Phoenix","December paulownia"), new(46,"plain","Plain","December paulownia"), new(47,"plain","Plain","December paulownia"), new(48,"plain","Plain","December paulownia")
    ];

    public static int HandCell(Player p, int slot) => p == Player.O ? OHandStart + slot : XHandStart + slot;
    public static int TakenCell(Player p, int card) => (p == Player.O ? OTakenStart : XTakenStart) + card - 1;
    public static int FieldCell(int slot) => FieldStart + slot;
    public static int MonthOf(int card) => card is >= 1 and <= Cards ? (card - 1) / 4 + 1 : 0;

    public static CardDefinition CardInfo(int card) => card is >= 1 and <= Cards ? CardTable[card - 1] : new CardDefinition(0, "", "", "");
    /// <summary>"cherry curtain", "pine plain": the flower, then what is on it.</summary>
    public static string CardName(int card) => $"{CardInfo(card).Month.Split(' ', 2)[1]} {CardInfo(card).Name.ToLowerInvariant()}";

    private static IEnumerable<int> Hand(Board board, Player p)
    {
        for (int k = 0; k < 8; k++) { int c = board.GetCount(HandCell(p, k)); if (c != 0) yield return c; }
    }

    private static IEnumerable<int> Taken(Board board, Player p)
    {
        int start = p == Player.O ? OTakenStart : XTakenStart;
        for (int c = 1; c <= Cards; c++) if (board.GetCount(start + c - 1) != 0) yield return c;
    }

    public static IReadOnlyList<(string Name, int Points)> SetsIn(IEnumerable<int> cards, int variant = 0)
    {
        var set = cards.ToHashSet();
        int Of(params string[] kinds) => set.Count(c => kinds.Contains(CardInfo(c).Kind));
        bool All(params int[] wanted) => wanted.All(set.Contains);
        var result = new List<(string, int)>();

        bool rain = set.Contains(RainMan);
        switch (Of("bright"))
        {
            case 5: result.Add(("Five brights", 10)); break;
            case 4: result.Add(("Four brights", rain ? 7 : 8)); break;
            case 3 when !rain: result.Add(("Three brights", 5)); break;
        }
        if (All(Boar, Deer, Butterflies)) result.Add(("Boar, deer and butterflies", 5));
        if (Of("poetry") == 3) result.Add(("Three poetry ribbons", 5));
        if (Of("blue") == 3) result.Add(("Three blue ribbons", 5));
        if (variant != NoViewing && All(Curtain, SakeCup)) result.Add(("Cherry viewing", 5));
        if (variant != NoViewing && All(FullMoon, SakeCup)) result.Add(("Moon viewing", 5));
        if (Of("animal") is var animals and >= 5) result.Add((animals == 5 ? "Five animals" : $"{animals} animals", animals - 4));
        if (Of("poetry", "blue", "red") is var ribbons and >= 5) result.Add((ribbons == 5 ? "Five ribbons" : $"{ribbons} ribbons", ribbons - 4));
        if (Of("plain") + (variant == SakeIsPlain && set.Contains(SakeCup) ? 1 : 0) is var plains and >= 10) result.Add((plains == 10 ? "Ten plains" : $"{plains} plains", plains - 9));
        return result;
    }

    public static int Worth(IEnumerable<int> cards, int variant = 0) => SetsIn(cards, variant).Sum(s => s.Points);

    /// <summary>Every field cell holding a card of this card's month.</summary>
    public static IReadOnlyList<int> Matches(Board board, int card) =>
        Matches(board, card, FieldStart, FieldSlots);

    /// <summary>Every field cell holding a card of this card's month, for a board layout that supplies the field.</summary>
    public static IReadOnlyList<int> Matches(Board board, int card, int fieldStart, int fieldSlots)
    {
        var result = new List<int>();
        if (card == 0) return result;
        for (int k = 0; k < fieldSlots; k++)
        {
            int c = board.GetCount(fieldStart + k);
            if (c != 0 && MonthOf(c) == MonthOf(card)) result.Add(fieldStart + k);
        }
        return result;
    }

    protected override void LayOut(Board board)
    {
        for (int c = 1; c <= Cards; c++)
        {
            board.UndoMove(TakenCell(Player.O, c));
            board.UndoMove(TakenCell(Player.X, c));
        }
        for (int k = 0; k < FieldSlots; k++) board.UndoMove(FieldCell(k));
        for (int k = 0; k < 48; k++) board.UndoMove(PackStart + k);
        for (int k = 0; k < 8; k++) { board.UndoMove(HandCell(Player.O, k)); board.UndoMove(HandCell(Player.X, k)); }
        Set(board, XTotal, Player.X, PieceType.King, 0); Set(board, OTotal, Player.O, PieceType.King, 0);
        foreach (int shown in new[] { RoundNumber, TurnCard, XKoi, OKoi }) Set(board, shown, Player.None, PieceType.Mark, 0);
        board.SetCount(XThreshold, 0); board.SetCount(OThreshold, 0);
        board.SetCount(PackCount, 0); board.SetCount(Awaited, AwaitHand); board.SetCount(LastScorer, 0);
        board.SetCount(LastPoints, 0); board.SetCount(RoundStarter, 1);
    }

    protected override void Deal(Board board, Random rng)
    {
        int[] cards;
        do { cards = Shuffled(Cards, rng).Select(i => i + 1).ToArray(); }
        while (cards.Skip(16).Take(8).GroupBy(MonthOf).Any(g => g.Count() == 4));

        board.SetCount(RoundNumber, board.GetCount(RoundNumber) + 1);
        board.SetCount(Awaited, AwaitHand); board.SetCount(TurnCard, 0);
        board.SetCount(XThreshold, 0); board.SetCount(OThreshold, 0); board.SetCount(XKoi, 0); board.SetCount(OKoi, 0);

        for (int k = 0; k < 8; k++) board.UndoMove(HandCell(Player.O, k));
        for (int k = 0; k < 8; k++) board.UndoMove(HandCell(Player.X, k));
        for (int k = 0; k < FieldSlots; k++) board.UndoMove(FieldCell(k));
        for (int c = 1; c <= Cards; c++) { board.UndoMove(TakenCell(Player.O, c)); board.UndoMove(TakenCell(Player.X, c)); }
        for (int k = 0; k < 48; k++) board.UndoMove(PackStart + k);

        for (int k = 0; k < 8; k++) Set(board, HandCell(Player.O, k), Player.O, PieceType.Pawn, cards[k]);
        for (int k = 0; k < 8; k++) Set(board, HandCell(Player.X, k), Player.X, PieceType.Pawn, cards[8 + k]);
        for (int k = 0; k < 8; k++) Set(board, FieldCell(k), Player.None, PieceType.Pawn, cards[16 + k]);
        for (int k = 24; k < Cards; k++) Set(board, PackStart + k - 24, Player.None, PieceType.Pawn, cards[k]);
        board.SetCount(PackCount, 24);

        bool o = SpecialHand(cards.Take(8)), x = SpecialHand(cards.Skip(8).Take(8));
        if (o && x) { EndRound(board, Player.None, 0); return; }
        if (o || x) { EndRound(board, o ? Player.O : Player.X, SpecialPoints); return; }
        SetTurn(board, (Player)board.GetCount(RoundStarter));
    }

    /// <summary>Four cards of one month, or four pairs: worth points as soon as it is dealt.</summary>
    public static bool SpecialHand(IEnumerable<int> cards)
    {
        var a = cards.ToArray();
        var months = a.GroupBy(MonthOf).ToArray();
        return months.Any(g => g.Count() == 4) || months.Length == 4 && months.All(g => g.Count() == 2);
    }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        int awaited = board.GetCount(Awaited);
        if (awaited == AwaitTurnChoice)
        {
            int card = board.GetCount(TurnCard);
            var matches = Matches(board, card);
            if (matches.Count == 2) foreach (int c in matches) into.Add((-1, c));
            return;
        }
        if (awaited != AwaitHand) return;

        for (int slot = 0; slot < 8; slot++)
        {
            int from = HandCell(player, slot);
            int card = board.GetCount(from);
            if (card == 0) continue;
            var matches = Matches(board, card);
            if (matches.Count == 0)
            {
                into.Add((from, FirstGap(board)));
            }
            else
            {
                foreach (int c in matches) into.Add((from, c));
            }
        }
    }

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        if (board.GetCount(Awaited) == AwaitStop)
        {
            int points = StoppingPoints(board, player);
            yield return new GameAction($"Stop and score {points}", StopFrom, TurnCellOf(board), Primary: true);
            yield return new GameAction("Koi-koi!", KoiFrom, TurnCellOf(board));
        }
        if (board.GetCount(Awaited) == AwaitNext && StageOf(board) != Stage.Over)
            yield return new GameAction("Deal the next round", NextFrom + Random.Next(80_000), 0, Primary: true);
    }

    protected override bool AllowsHidden(Board board, Player player, int from, int to) =>
        board.GetCount(Awaited) == AwaitNext && StageOf(board) != Stage.Over && to == 0 && from >= NextFrom && from < NextFrom + 80_000;

    public static int StoppingPoints(Board board, Player p)
    {
        int sum = Worth(Taken(board, p), board.Variant);
        if (sum == 0) return 0;
        if (sum >= 7) sum *= 2;
        if (board.GetCount(p == Player.O ? XKoi : OKoi) != 0) sum *= 2;
        return sum;
    }

    /// <summary>What a card takes from the field: the one chosen of two, or all of one or three.</summary>
    private static IReadOnlyList<int> Taking(Board board, int card, int chosen) => Matches(board, card) is { Count: 2 } ? [chosen] : Matches(board, card);

    /// <summary>A card takes its match from the field, or joins it when there is none.</summary>
    private static void PutDown(Board board, Player p, int card, int chosen)
    {
        var taking = Taking(board, card, chosen);
        if (taking.Count == 0) { Set(board, FirstGap(board), Player.None, PieceType.Pawn, card); return; }
        foreach (int cell in taking)
        {
            int taken = board.GetCount(cell);
            board.UndoMove(cell);
            Set(board, TakenCell(p, taken), p, PieceType.Pawn, taken);
        }
        Set(board, TakenCell(p, card), p, PieceType.Pawn, card);
    }

    /// <summary>There always is one: only a month missing from the field joins it, so it never holds more than 17.</summary>
    private static int FirstGap(Board board) => Enumerable.Range(0, FieldSlots).Select(FieldCell).First(c => board.GetCount(c) == 0);

    /// <summary>Turns the pack's top card over and puts it down; false if the player must choose what it takes first.</summary>
    private static bool TurnOver(Board board, Player p)
    {
        int count = board.GetCount(PackCount), card = board.GetCount(PackStart);
        if (count == 0) return true;
        for (int k = 0; k < count - 1; k++) board.SetCount(PackStart + k, board.GetCount(PackStart + k + 1));
        board.UndoMove(PackStart + count - 1);
        board.SetCount(PackCount, count - 1);
        if (Matches(board, card).Count != 2) { PutDown(board, p, card, -1); return true; }
        board.SetCount(TurnCard, card);
        board.SetCount(Awaited, AwaitTurnChoice);
        return false;
    }

    protected override void Play(Board board, int from, int to, Player player)
    {
        if (board.GetCount(Awaited) == AwaitNext)
        {
            if (from >= NextFrom) Deal(board, new Random(from - NextFrom));
            return;
        }
        if (board.GetCount(Awaited) == AwaitTurnChoice)
        {
            PutDown(board, player, board.GetCount(TurnCard), to);
            AfterTurn(board, player);
            return;
        }
        if (from == StopFrom)
        {
            EndRound(board, player, StoppingPoints(board, player));
            return;
        }
        if (from == KoiFrom)
        {
            board.SetCount(player == Player.X ? XThreshold : OThreshold, Worth(Taken(board, player), board.Variant));
            board.SetCount(player == Player.X ? XKoi : OKoi, 1);
            board.SetCount(Awaited, AwaitHand);
            SetTurn(board, Other(player)); // they still hold cards: with none left, the round stops for them instead
            return;
        }

        int played = board.GetCount(from);
        board.UndoMove(from);
        PutDown(board, player, played, to);
        if (TurnOver(board, player)) AfterTurn(board, player);
    }

    private static Player Other(Player p) => p == Player.X ? Player.O : Player.X;

    private static void AfterTurn(Board board, Player p)
    {
        board.SetCount(Awaited, AwaitHand);
        board.SetCount(TurnCard, 0);
        int threshold = board.GetCount(p == Player.X ? XThreshold : OThreshold);
        int worth = Worth(Taken(board, p), board.Variant);
        bool grew = worth > threshold;

        if (grew)
        {
            if (!Hand(board, p).Any())
            {
                EndRound(board, p, StoppingPoints(board, p));
            }
            else
            {
                board.SetCount(Awaited, AwaitStop);
                SetTurn(board, p);
            }
        }
        else if (!Hand(board, Player.X).Any() && !Hand(board, Player.O).Any())
        {
            // In some houses the one who led the round gets a point when nobody has scored.
            if (board.Variant == StarterPoint) EndRound(board, (Player)board.GetCount(RoundStarter), 1);
            else EndRound(board, Player.None, 0);
        }
        else
        {
            SetTurn(board, Other(p));
        }
    }

    private static void EndRound(Board board, Player scored, int points)
    {
        if (scored != Player.None)
            board.SetCount(scored == Player.X ? XTotal : OTotal, board.GetCount(scored == Player.X ? XTotal : OTotal) + points);

        board.SetCount(LastScorer, scored == Player.X ? 1 : scored == Player.O ? 2 : 0);
        board.SetCount(LastPoints, points);
        board.SetCount(RoundStarter, scored == Player.None ? board.GetCount(RoundStarter) : (int)scored);

        for (int k = 0; k < 8; k++)
        {
            int xc = board.GetCount(HandCell(Player.X, k));
            int oc = board.GetCount(HandCell(Player.O, k));
            if (xc != 0) Set(board, HandCell(Player.X, k), Player.X, PieceType.Queen, xc);
            if (oc != 0) Set(board, HandCell(Player.O, k), Player.O, PieceType.Queen, oc);
        }

        board.SetCount(Awaited, AwaitNext);
        if (board.GetCount(RoundNumber) >= RoundCounts[board.Variant]) Finish(board);
        else SetTurn(board, (Player)board.GetCount(RoundStarter));
    }

    private List<(int From, int To)> Options(Board board, Player p)
    {
        var moves = new List<(int From, int To)>();
        if (board.GetCount(Awaited) == AwaitStop) moves.AddRange([(StopFrom, TurnCellOf(board)), (KoiFrom, TurnCellOf(board))]);
        else AddMoves(board, p, moves);
        return moves;
    }

    private int ChooseEasy(Board board, Player p)
    {
        if (board.GetCount(Awaited) == AwaitStop) return Encode(StopFrom, TurnCellOf(board));
        var moves = Options(board, p);
        var taking = moves.Where(m => board.GetCount(m.To) != 0).ToList();
        if (taking.Count != 0) moves = taking;
        var pick = moves[Random.Next(moves.Count)];
        return Encode(pick.From, pick.To);
    }

    private int ChooseMedium(Board board, Player p)
    {
        if (board.GetCount(Awaited) == AwaitStop)
        {
            int worth = Worth(Taken(board, p), board.Variant);
            int left = Hand(board, p).Count();
            bool otherThreat = OneCardFromSet(board, Other(p));
            if (worth < 5 && left >= 4 && !otherThreat)
                return Encode(KoiFrom, TurnCellOf(board));
            return Encode(StopFrom, TurnCellOf(board));
        }
        var ranked = Options(board, p).Select(m =>
        {
            int card = board.GetCount(m.From < 0 ? TurnCard : m.From);
            var taking = Taking(board, card, m.To);
            return (Move: m, Rank: taking.Count == 0 ? LayRank(card, board, p) : MoveRank(board, p, [.. taking.Select(c => board.GetCount(c)), card]));
        }).ToList();
        int top = ranked.Max(r => r.Rank);
        var best = ranked.Where(r => r.Rank == top).ToList();
        var chosen = best[Random.Next(best.Count)].Move;
        return Encode(chosen.From, chosen.To);
    }

    private static readonly int[][] Threes = [[Boar, Deer, Butterflies], [2, 6, 10], [22, 34, 38]];

    /// <summary>How much a card is worth to someone with these cards, when the other player holds those: for itself, and for the sets it brings nearer that can still be made.</summary>
    public static int Use(int card, HashSet<int> mine, HashSet<int> theirs, int variant = 0)
    {
        string kind = CardInfo(card).Kind;
        int use = kind switch { "bright" => 8, "plain" => 2, _ => 4 };
        bool Bright(int c) => CardInfo(c).Kind == "bright";
        if (kind == "bright" && card != RainMan && theirs.Count(Bright) < 3) use += 5 * mine.Count(Bright);
        foreach (var three in Threes) if (three.Contains(card) && !three.Any(theirs.Contains)) use += 5 * (1 + three.Count(mine.Contains));
        if (variant != NoViewing) foreach (int view in new[] { Curtain, FullMoon })
        {
            int partner = card == view ? SakeCup : card == SakeCup ? view : 0;
            if (partner != 0 && !theirs.Contains(partner)) use += mine.Contains(partner) ? 20 : 6;
        }
        return use;
    }

    /// <summary>How good it is to take these: what they are worth to the player, what they keep from the other, and the sets they finish.</summary>
    private static int MoveRank(Board board, Player p, IReadOnlyList<int> gained)
    {
        var mine = Taken(board, p).ToHashSet();
        var theirs = Taken(board, Other(p)).ToHashSet();
        return 20 * (Worth(mine.Concat(gained), board.Variant) - Worth(mine, board.Variant)) + gained.Sum(c => 2 * Use(c, mine, theirs, board.Variant) + Use(c, theirs, mine, board.Variant));
    }

    /// <summary>How little is given away by laying this card on the field: below zero, so taking always comes first.</summary>
    private static int LayRank(int card, Board board, Player p)
    {
        var mine = Taken(board, p).ToHashSet();
        var theirs = Taken(board, Other(p)).ToHashSet();
        return -Use(card, mine, theirs, board.Variant) - 2 * Use(card, theirs, mine, board.Variant);
    }

    private static bool OneCardCompletion(HashSet<int> taken, int candidate, int variant)
    {
        var before = SetsIn(taken, variant);
        var after = SetsIn(taken.Append(candidate), variant);
        return after.Any(s => before.All(t => t.Name != s.Name));
    }

    private static bool OneCardFromSet(Board board, Player p)
    {
        var ownTaken = Taken(board, p).ToHashSet();
        var otherTaken = Taken(board, Other(p)).ToHashSet();
        foreach (int c in Enumerable.Range(1, Cards))
        {
            if (ownTaken.Contains(c) || otherTaken.Contains(c)) continue;
            if (OneCardCompletion(ownTaken, c, board.Variant)) return true;
        }
        return false;
    }

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        if (board.GetCount(Awaited) == AwaitNext)
            return Encode(NextFrom + Random.Next(80_000), 0);
        if (difficulty == Difficulty.Easy) return ChooseEasy(board, player);
        if (difficulty == Difficulty.Medium) return ChooseMedium(board, player);
        return ChooseHard(board, player);
    }

    private int ChooseHard(Board board, Player player)
    {
        var moves = Options(board, player);
        var unseen = Unseen(board, player);
        const int DealCount = 60;
        int seed = unchecked(1000003 + board.GetCount(RoundNumber) * 1009 + board.GetCount(PackCount) * 9176);
        var rng = new Random(seed);
        var values = new double[moves.Count];

        for (int d = 0; d < DealCount; d++)
        {
            var shuffled = Shuffled(unseen.Count, rng).Select(i => unseen[i]).ToArray();
            for (int i = 0; i < moves.Count; i++)
            {
                var clone = board.Clone();
                DealHidden(clone, player, shuffled);
                Play(clone, moves[i].From, moves[i].To, player);
                while (clone.GetCount(Awaited) != AwaitNext)
                {
                    var p = ToAct(clone);
                    int reply = ChooseMedium(clone, p);
                    Play(clone, reply / 10000 - 1, reply % 10000, p);
                }

                values[i] += ScoreOf(clone, player) - ScoreOf(clone, Other(player)); // the same start for every move
            }
        }
        int best = 0;
        for (int i = 1; i < moves.Count; i++) if (values[i] > values[best]) best = i;
        return Encode(moves[best].From, moves[best].To);
    }

    private List<int> Unseen(Board board, Player player)
    {
        var known = new HashSet<int>();
        for (int k = 0; k < FieldSlots; k++) known.Add(board.GetCount(FieldCell(k)));
        int turned = board.GetCount(TurnCard);
        if (turned != 0) known.Add(turned);
        for (int c = 1; c <= Cards; c++)
        {
            known.Add(board.GetCount(TakenCell(Player.X, c)));
            known.Add(board.GetCount(TakenCell(Player.O, c)));
        }
        for (int k = 0; k < 8; k++) known.Add(board.GetCount(HandCell(player, k)));
        known.Remove(0);
        return Enumerable.Range(1, Cards).Where(c => !known.Contains(c)).ToList();
    }

    private void DealHidden(Board board, Player p, int[] shuffled)
    {
        var other = Other(p);
        int packCount = board.GetCount(PackCount);
        int otherCount = Hand(board, other).Count();
        for (int k = 0; k < 8; k++) board.UndoMove(HandCell(other, k));
        for (int k = 0; k < 48; k++) board.UndoMove(PackStart + k);

        int index = 0;
        for (int k = 0; k < otherCount; k++) Set(board, HandCell(other, k), other, PieceType.Pawn, shuffled[index++]);
        for (int k = 0; k < packCount && index < shuffled.Length; k++)
        {
            Set(board, PackStart + k, Player.None, PieceType.Pawn, shuffled[index++]);
        }
        board.SetCount(PackCount, packCount);
    }

    public override int ScoreOf(Board board, Player player) =>
        !IsValidBoard(board) ? 0 : board.GetCount(player == Player.X ? XTotal : OTotal);

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (from is >= NextFrom) return "Dealt a round" + Ending(after);
        if (from == StopFrom) return $"Stopped and scored {StoppingPoints(before, mover)}";
        if (from == KoiFrom) return "Called koi-koi";
        int card = before.GetCount(from == -1 ? TurnCard : from);
        var words = $"{(from == -1 ? "Turned" : "Played")} the {CardName(card)}";
        // What was taken with it, and the card turned from the pack if it took something too.
        var gained = Taken(after, mover).Except(Taken(before, mover)).Where(c => c != card).Select(CardName).ToList();
        if (gained.Count > 0) words += ", taking the " + string.Join(", ", gained);
        return words + Ending(after);
    }

    /// <summary>How the round ended, if a move other than stopping ended it.</summary>
    private static string Ending(Board after) => after.GetCount(Awaited) != AwaitNext ? ""
        : after.GetCount(LastScorer) == 0 ? "; nobody scored" : $"; {(Player)after.GetCount(LastScorer)} scored {after.GetCount(LastPoints)}";

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        int awaited = board.GetCount(Awaited);
        if (awaited == AwaitTurnChoice) return $"The {CardName(board.GetCount(TurnCard))} was turned over: choose which card it takes";
        if (awaited == AwaitNext)
            return board.GetCount(LastScorer) == 0 ? "Nobody scored. Deal the next round" : $"{name((Player)board.GetCount(LastScorer))} scored {board.GetCount(LastPoints)}. Deal the next round";
        if (awaited == AwaitStop)
        {
            var sets = SetsIn(Taken(board, player), board.Variant);
            string setText = sets.Count == 0 ? "No complete sets" : string.Join(", ", sets.Select(s => $"{s.Name} ({s.Points})"));
            return $"{setText}. Stopping would score {StoppingPoints(board, player)}";
        }
        return "Play a card from your hand";
    }

    public override int Columns(int size) => Size;
    public override int Rows(int size) => 8;

    public override bool HidesInformation => true;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("❀", true);

    public override bool IsPrivate(int cell, PieceType piece) =>
        piece == PieceType.Pawn && ((cell >= OHandStart && cell < OHandStart + 8) || (cell >= XHandStart && cell < XHandStart + 8));

    public override bool IsSecret(int cell) => cell >= PackStart && cell < PackStart + 48;

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (visible && count is >= 1 and <= Cards)
        {
            var c = CardInfo(count);
            return $"{c.Name}, {c.Kind}, {c.Month}";
        }
        if ((owner == Player.X || owner == Player.O) && piece == PieceType.Pawn) return "Hidden card";
        return count > 0 ? count.ToString() : "";
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (!visible) return ("", LookOf(owner));
        if (count is >= 1 and <= Cards)
        {
            var c = CardInfo(count);
            return ($"{c.Name}\n{c.Kind}", LookOf(owner));
        }
        if (cell >= StateStart && cell < StateStart + 13) return (count.ToString(), LookOf(owner));
        return ("", LookOf(owner));
    }
}
