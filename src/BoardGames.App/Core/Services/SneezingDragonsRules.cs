using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using static BoardGames.App.Core.Services.DragonDen;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Sneezing Dragons: a card game of nerve for 2 to 5, in the manner of Exploding Kittens. Play as many cards as you
/// like, then draw one. Draw a dragon and it sneezes on you: you're out, unless you have a hanky. The last one
/// left wins. The game itself is in <see cref="DragonDen"/>; this keeps it on the grid and turns clicks into plays.
/// <para>
/// 30×30 grid. Rows 0 to 4: the hands, sorted (+ <see cref="Picked"/> on a card picked to be played). Row 5: the
/// pack, the last discard and the turns owed. Row 6: what each player knows of the top of the pack, five cells
/// each, for their eyes only. Row 7: a plate for each player with the size of their hand. Row 8: the
/// kinds, which are clicked to name one, with how many are discarded in row 9. Rows 10 and 11: the pack in order
/// (secret, its top last). Row 12: the bookkeeping.
/// </para>
/// </summary>
public sealed class SneezingDragonsRules(Random random) : TableGame(random)
{
    public SneezingDragonsRules() : this(new Random()) { }

    public const int Size = 30, HandRoom = 30, Picked = 100, OutMark = 200, StartHand = 7;
    public const int PackCell = 5 * Size, TopCell = PackCell + 1, OwedCell = PackCell + 2, FaceUpCell = PackCell + 3, KnownCells = 6 * Size, Plates = 7 * Size, KindCells = 8 * Size, UsedCells = 9 * Size, Deck = 10 * Size, DeckRoom = 60;
    private const int State = 12 * Size, ShovedCell = State + 1, PhaseCell = State + 2, ActorCell = State + 3, AskedCell = State + 4, NopedCell = State + 5,
        PendKind = State + 6, PendCount = State + 7, PendTarget = State + 8, PendNamed = State + 9, NameForCell = State + 11, TurnOfCell = State + 12, WayCell = State + 13, TuckingCell = State + 14, PlacedCell = State + 15;
    public const int SeedCell = State + 10;
    private const int FromDiscards = 9;
    public const int DrawFrom = 200_000, PlayFrom = 200_001, NopeFrom = 200_002, LetFrom = 200_003, BackFrom = 200_004, FiveFrom = 200_005, TuckFrom = 200_100;

    public static readonly int[] PlayerCounts = [2, 3, 4, 5];
    public static readonly string[] Variants = ["Those with a Nuh-uh are asked", "Everyone is asked about a Nuh-uh", "The bigger pack, with a dragon with flu", "The bigger pack, and everyone is asked about a Nuh-uh"];
    public static bool AsksAll(int variant) => variant is 1 or 3;
    public static bool IsBigger(int variant) => variant >= 2;
    public static readonly string[] Names = ["", "Dragon", "Hanky", "Nuh-uh", "Shove", "Tiptoe", "Pretty Please", "Stir", "Peek", "Burnt Toast", "Goat in a Hat", "Soggy Knight", "Lost Wizard", "Tax Collector",
        "Dragon with Flu", "Dragon with Flu, face up", "Somebody's Cousin", "You There!", "Tidy Up", "From Below", "About Turn"];
    /// <summary>How many of each kind there are; dragons and hankies depend on the number of players.</summary>
    public static readonly int[] HowMany = [0, 4, 6, 5, 4, 4, 4, 4, 5, 4, 4, 4, 4, 4];

    /// <summary>What the bigger pack adds: the dragon with flu and nineteen other cards.</summary>
    public static readonly (int Kind, int Count)[] Added = [(Flu, 1), (Cousin, 4), (Point, 3), (Tidy, 4), (Below, 4), (About, 4)];

    public override GameType Type => GameType.SneezingDragons;
    protected override int GridSize => Size;
    protected override int MostPlayers => 5;

    public static int HandCell(Player p, int k) => ((int)p - 1) * Size + k;
    public static int KnownCell(Player p, int k) => KnownCells + ((int)p - 1) * Memory + k;
    public static int PlateCell(Player p) => Plates + (int)p - 1;
    public static int KindCell(int kind) => KindCells + kind - 1;
    private static bool IsHand(int cell) => cell >= 0 && cell < 5 * Size;

    /// <summary>The cards in a game for so many: one dragon fewer than players, and with two, two hankies stay in the box.</summary>
    public static int[] InGame(int players, bool bigger = false)
    {
        var all = new int[Kinds + 1];
        HowMany.CopyTo(all, 0);
        if (bigger) foreach (var (kind, count) in Added) all[kind] = count;
        all[Dragon] = bigger ? DragonsIn(players) : players - 1;
        if (players == 2) all[Hanky] = 4;
        return all;
    }

    // ── To and from the grid ────────────────────────────────────────

    public DragonDen Read(Board board)
    {
        int n = PlayersIn(board);
        return new DragonDen
        {
            N = n, AskAll = AsksAll(board.Variant), Bigger = IsBigger(board.Variant), Way = board.GetCount(WayCell) == 1 ? -1 : 1, Tucking = Math.Max(Dragon, board.GetCount(TuckingCell)), Placed = board.GetCount(PlacedCell),
            Turn = board.GetCount(TurnOfCell), Owed = Math.Max(1, board.GetCount(OwedCell)), Shoved = board.GetCount(ShovedCell) == 1, Now = (Phase)board.GetCount(PhaseCell),
            Actor = board.GetCount(ActorCell) - 1, Asked = board.GetCount(AskedCell), Noped = board.GetCount(NopedCell) == 1, Top = board.GetCount(TopCell),
            Pending = new Option(Act.Play, board.GetCount(PendKind), board.GetCount(PendCount), board.GetCount(PendTarget) - 1, board.GetCount(PendNamed)),
            Hands = [.. Enumerable.Range(1, n).Select(p =>
            {
                var hand = new int[Kinds + 1];
                for (int k = 0; k < HandRoom; k++) if (board.GetCount(HandCell((Player)p, k)) % Picked is var c and > 0) hand[c]++;
                return hand;
            })],
            Out = [.. Enumerable.Range(1, n).Select(p => board.GetCount(PlateCell((Player)p)) == OutMark)],
            Known = [.. Enumerable.Range(1, n).Select(p => Enumerable.Range(0, Memory).Select(k => board.GetCount(KnownCell((Player)p, k))).ToArray())],
            Pack = [.. Enumerable.Range(0, board.GetCount(PackCell)).Select(k => board.GetCount(Deck + k))],
            Used = [.. Enumerable.Range(0, Kinds + 1).Select(k => k == 0 ? 0 : board.GetCount(UsedCells + k))]
        };
    }

    private static void Lay(Board board, int cell, Player owner, int count, PieceType piece)
    {
        if (count > 0 && board.GetCount(cell) == count && board[cell] == owner && board.GetPiece(cell) == piece) return;
        board.UndoMove(cell);
        if (count > 0) Set(board, cell, owner, piece, count);
    }

    private static void Write(Board board, DragonDen d)
    {
        for (int k = 0; k < DeckRoom; k++) board.SetCount(Deck + k, k < d.Pack.Count ? d.Pack[k] : 0);
        Lay(board, PackCell, Player.None, d.Pack.Count, PieceType.Mark);
        Lay(board, TopCell, Player.None, d.Top, PieceType.Mark);
        Lay(board, FaceUpCell, Player.None, d.Pack.Count > 0 && d.Pack[^1] == FluUp ? FluUp : 0, PieceType.Mark);
        Lay(board, OwedCell, Player.None, d.Owed, PieceType.Mark);
        for (int q = 0; q < d.N; q++)
        {
            var p = (Player)(q + 1);
            var cards = Enumerable.Range(1, Kinds).SelectMany(k => Enumerable.Repeat(k, d.Hands[q][k])).ToList();
            for (int k = 0; k < HandRoom; k++) Lay(board, HandCell(p, k), p, k < cards.Count ? cards[k] : 0, PieceType.Pawn);
            for (int k = 0; k < Memory; k++) Lay(board, KnownCell(p, k), p, d.Out[q] || k >= d.Pack.Count ? 0 : d.Known[q][k], PieceType.Pawn);
            Set(board, PlateCell(p), p, PieceType.King, d.Out[q] ? OutMark : cards.Count);
        }
        for (int k = 1; k <= Kinds; k++) board.SetCount(UsedCells + k, d.Used[k]);
        foreach (var (cell, value) in new[] { (ShovedCell, d.Shoved ? 1 : 0), (PhaseCell, (int)d.Now), (ActorCell, d.Actor + 1), (AskedCell, d.Asked), (NopedCell, d.Noped ? 1 : 0), (PendKind, d.Pending.Kind),
            (PendCount, d.Pending.Count), (PendTarget, d.Pending.Target + 1), (PendNamed, d.Pending.Named), (NameForCell, 0), (TurnOfCell, d.Turn), (WayCell, d.Way < 0 ? 1 : 0), (TuckingCell, d.Tucking == Dragon ? 0 : d.Tucking), (PlacedCell, d.Placed) }) board.SetCount(cell, value);
        SetTurn(board, (Player)(d.ToAct + 1));
        if (d.Now == Phase.Over) Finish(board);
    }

    // ── The deal and the moves ──────────────────────────────────────

    protected override void LayOut(Board board)
    {
        foreach (var p in Everyone(board)) Set(board, PlateCell(p), p, PieceType.King, 0);
        for (int k = 1; k <= Kinds; k++) if (k <= Collector || IsBigger(board.Variant) && k != FluUp) Set(board, KindCell(k), Player.None, PieceType.Rook, k);
    }

    protected override void Deal(Board board, Random rng)
    {
        int n = PlayersIn(board);
        var all = InGame(n, IsBigger(board.Variant));
        // Everyone is dealt seven cards and a hanky; only then do the dragons and the other hankies go in.
        int[] plain = [.. Enumerable.Range(NuhUh, Kinds - NuhUh + 1).Where(k => k is not (Flu or FluUp)).SelectMany(k => Enumerable.Repeat(k, all[k]))];
        var pack = Shuffled(plain.Length, rng).Select(i => plain[i]).ToList();
        var d = new DragonDen { N = n, AskAll = AsksAll(board.Variant), Bigger = IsBigger(board.Variant), Turn = rng.Next(n), Out = new bool[n], Known = [.. Enumerable.Range(0, n).Select(_ => new int[Memory])], Hands = [.. Enumerable.Range(0, n).Select(_ => new int[Kinds + 1])] };
        foreach (var hand in d.Hands)
        {
            hand[Hanky] = 1;
            for (int k = 0; k < StartHand; k++) { hand[pack[^1]]++; pack.RemoveAt(pack.Count - 1); }
        }
        pack.AddRange(Enumerable.Repeat(Dragon, all[Dragon]));
        pack.AddRange(Enumerable.Repeat(Hanky, all[Hanky] - n));
        pack.AddRange(Enumerable.Repeat(Flu, all[Flu]));
        d.Pack = [.. Shuffled(pack.Count, rng).Select(i => pack[i])];
        board.SetCount(SeedCell, 1 + rng.Next(1_000_000_000));
        Write(board, d);
    }

    /// <summary>The kinds picked in the hand of the player to act.</summary>
    private static List<int> PickedKinds(Board board, Player p) => [.. Enumerable.Range(0, HandRoom).Select(k => board.GetCount(HandCell(p, k))).Where(c => c > Picked).Select(c => c - Picked)];

    /// <summary>Two or three alike, where a cousin passes for any of the cards that do nothing alone.</summary>
    private static bool Alike(List<int> picked) => picked.Count is 2 or 3 && picked.All(k => k == AlikeKind(picked) || k == Cousin && Plain(AlikeKind(picked)));

    /// <summary>What a pair or three is made of: the first card that isn't a cousin.</summary>
    private static int AlikeKind(List<int> picked) => picked.Find(k => k != Cousin) is var k and > 0 ? k : Cousin;

    /// <summary>Five different cards, where each cousin passes for a card that isn't among them.</summary>
    private static bool FiveDifferent(List<int> picked)
    {
        var plain = picked.Where(k => k != Cousin).ToList();
        int cousins = picked.Count - plain.Count;
        return picked.Count == 5 && plain.Distinct().Count() == plain.Count && (cousins <= 1 || cousins + plain.Count(Plain) <= 5);
    }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        var phase = (Phase)board.GetCount(PhaseCell);
        if (phase is Phase.React or Phase.Tuck) return;
        if (phase == Phase.Order)
        {
            for (int k = board.GetCount(PlacedCell); k < Math.Min(3, board.GetCount(PackCell)); k++) into.Add((-1, KnownCell(player, k)));
            return;
        }
        int naming = board.GetCount(NameForCell);
        if (naming > 0)
        {
            for (int k = Hanky; k <= Kinds; k++) if (Nameable(k, IsBigger(board.Variant)) && (naming != FromDiscards || board.GetCount(UsedCells + k) > 0)) into.Add((-1, KindCell(k)));
            return;
        }
        for (int k = 0; k < HandRoom; k++) if (board.GetCount(HandCell(player, k)) > 0) into.Add((-1, HandCell(player, k)));
        if (phase == Phase.Give) return;
        var picked = PickedKinds(board, player);
        if (picked.Count == 0) into.Add((-1, PackCell));
        if (Alike(picked) || picked is [Please or Point])
            foreach (var q in Everyone(board)) if (q != player && board.GetCount(PlateCell(q)) is var size && size != OutMark && (size > 0 || picked is [Point])) into.Add((-1, PlateCell(q)));
    }

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        switch ((Phase)board.GetCount(PhaseCell))
        {
            case Phase.React:
                yield return new GameAction("Let it be", LetFrom, 0, Primary: true);
                if (Read(board).Options().Count > 1) yield return new GameAction("Nuh-uh!", NopeFrom, 0);
                yield break;
            case Phase.Give or Phase.Order: yield break;
            case Phase.Tuck:
                int n = board.GetCount(PackCell);
                var spots = new List<(string Label, int At)> { ("On top", 0), ("2nd", 1), ("3rd", 2), ("4th", 3), ("5th", 4), ("Halfway", n / 2), ("At the bottom", n) };
                foreach (var (label, at) in spots.Where(s => s.At <= n).DistinctBy(s => s.At)) yield return new GameAction(label, TuckFrom + at, 0);
                yield break;
        }
        var picked = PickedKinds(board, player);
        if (board.GetCount(NameForCell) == 0)
        {
            if (picked is [Shove or Tiptoe or Stir or Peek or Tidy or Below or About]) yield return new GameAction($"Play {Names[picked[0]]}", PlayFrom, 0, Primary: true);
            if (FiveDifferent(picked) && Enumerable.Range(Hanky, Kinds - 1).Any(k => Nameable(k, IsBigger(board.Variant)) && board.GetCount(UsedCells + k) > 0))
                yield return new GameAction("Take a card from the discards", FiveFrom, 0, Primary: true);
            if (picked.Count == 0) yield return new GameAction("Draw a card", DrawFrom, 0, Primary: true, Cell: PackCell);
        }
        if (picked.Count > 0) yield return new GameAction("Never mind", BackFrom, 0);
    }

    /// <summary>The dragon may go anywhere in the pack; the buttons offer the usual places.</summary>
    protected override bool AllowsHidden(Board board, Player player, int from, int to) =>
        to == 0 && from >= TuckFrom && from <= TuckFrom + board.GetCount(PackCell) && (Phase)board.GetCount(PhaseCell) == Phase.Tuck;

    protected override void Play(Board board, int from, int to, Player player)
    {
        var picked = PickedKinds(board, player);
        int naming = board.GetCount(NameForCell);
        switch (from)
        {
            case BackFrom:
                board.SetCount(NameForCell, 0);
                for (int k = 0; k < HandRoom; k++) board.SetCount(HandCell(player, k), board.GetCount(HandCell(player, k)) % Picked);
                return;
            case FiveFrom: board.SetCount(NameForCell, FromDiscards); return;
            case DrawFrom: Apply(board, new(Act.Draw)); return;
            case PlayFrom: Apply(board, new(Act.Play, picked[0], 1)); return;
            case NopeFrom: Apply(board, new(Act.Nope)); return;
            case LetFrom: Apply(board, new(Act.Let)); return;
            case >= TuckFrom: Apply(board, new(Act.Tuck, from - TuckFrom)); return;
        }
        if (to == PackCell) Apply(board, new(Act.Draw));
        else if (to >= KnownCells && to < Plates) Apply(board, new(Act.Order, (to - KnownCells) % Memory));
        else if (IsHand(to))
        {
            if ((Phase)board.GetCount(PhaseCell) == Phase.Give) Apply(board, new(Act.Give, board.GetCount(to)));
            else board.SetCount(to, (board.GetCount(to) + Picked) % (2 * Picked));
        }
        else if (to >= KindCells)
        {
            int kind = to - KindCells + 1;
            Apply(board, naming == FromDiscards ? new(Act.Play, 0, 5, -1, kind) : new(Act.Play, AlikeKind(picked), 3, naming - 1, kind), picked);
        }
        else if (picked.Count == 3) board.SetCount(NameForCell, to - Plates + 1);
        else Apply(board, new(Act.Play, AlikeKind(picked), picked.Count, to - Plates), picked);
    }

    private void Apply(Board board, Option option, IReadOnlyList<int>? five = null)
    {
        // Luck comes from a hidden number that moves on with every play, so that a game replays the same way.
        int seed = board.GetCount(SeedCell);
        board.SetCount(SeedCell, (int)((seed * 48271L) % 2147483647));
        var d = Read(board);
        d.Do(option, new Random(seed), five);
        Write(board, d);
    }

    public override int ScoreOf(Board board, Player player) => IsValidBoard(board) && StageOf(board) == Stage.Over && board.GetCount(PlateCell(player)) != OutMark ? 1 : 0;

    public override int HeuristicEvaluate(Board board, Player maximizer) => !IsValidBoard(board) || StageOf(board) == Stage.Undealt ? 0
        : board.GetCount(PlateCell(maximizer)) == OutMark ? -100 : board.GetCount(PlateCell(maximizer));

    public override string? DescribeResult(Board board, Func<Player, string> name) =>
        !IsValidBoard(board) || StageOf(board) != Stage.Over ? null : $"{name(Winners(board)[0])} is the only one not covered in dragon sneeze.";

    // ── The computer ────────────────────────────────────────────────

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        if (PickedKinds(board, player).Count > 0 || board.GetCount(NameForCell) > 0) return Encode(BackFrom, 0);
        var d = Read(board);
        var pick = difficulty switch
        {
            _ when d.Now == Phase.Order && difficulty != Difficulty.Easy => d.Sensible(Random),
            Difficulty.Easy when Random.Next(3) == 0 => d.Now == Phase.Turn ? new Option(Act.Draw) : d.Options()[Random.Next(d.Options().Count)],
            Difficulty.Easy or Difficulty.Medium => d.Sensible(Random),
            _ => PlayedOut(d, (int)player - 1)
        };
        switch (pick.Act)
        {
            case Act.Draw: return Encode(DrawFrom, 0);
            case Act.Nope: return Encode(NopeFrom, 0);
            case Act.Let: return Encode(LetFrom, 0);
            case Act.Tuck: return Encode(TuckFrom + pick.Kind, 0);
            case Act.Order: return Encode(-1, KnownCell(player, pick.Kind));
            case Act.Give: return Encode(-1, Slots(board, player, [pick.Kind])[0]);
        }
        var clicks = Slots(board, player, pick.Count == 5 ? CheapFive(d.Hands[d.Turn]) : [.. Enumerable.Range(0, pick.Count).Select(k => k < d.Hands[d.Turn][pick.Kind] ? pick.Kind : Cousin)]).Select(c => Encode(-1, c)).ToList();
        clicks.Add(pick.Count == 5 ? Encode(FiveFrom, 0) : pick.Target >= 0 ? Encode(-1, Plates + pick.Target) : Encode(PlayFrom, 0));
        if (pick.Named > 0) clicks.Add(Encode(-1, KindCell(pick.Named)));
        return Plan(board, player, clicks);
    }

    private static List<int> Slots(Board board, Player p, IEnumerable<int> kinds)
    {
        var cells = new List<int>();
        foreach (int kind in kinds) cells.Add(Enumerable.Range(0, HandRoom).Select(k => HandCell(p, k)).First(c => board.GetCount(c) == kind && !cells.Contains(c)));
        return cells;
    }

    /// <summary>Hard: deals the cards it can't see at random, in keeping with what it knows, and plays each choice out to the end many times.</summary>
    private Option PlayedOut(DragonDen now, int me)
    {
        var options = Likely(now);
        if (options.Count == 1) return options[0];
        var all = InGame(now.N, now.Bigger);
        var wins = new double[options.Count];
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int round = 0; round < 500 && (round < 20 || clock.ElapsedMilliseconds < 500); round++)
        {
            var guess = now.Guessed(me, all, Random);
            guess.AskAll = false; // it makes no difference to how a game ends, only to how long it takes
            int luck = Random.Next();
            for (int i = 0; i < options.Count; i++)
            {
                var d = guess.Copy();
                var rng = new Random(luck);
                d.Do(options[i], rng);
                for (int k = 0; k < 600 && d.Now != Phase.Over && !d.Out[me]; k++) d.Do(d.Sensible(rng), rng);
                if (!d.Out[me]) wins[i]++;
            }
        }
        // Among equals, the choice that spends nothing (they are listed first).
        return options[Array.IndexOf(wins, wins.Max())];
    }

    /// <summary>The choices worth trying: not every pair on every player, only the cheapest on whoever has the most to take.</summary>
    private static List<Option> Likely(DragonDen d)
    {
        var all = d.Options();
        if (d.Now == Phase.Tuck) return [.. new[] { 0, 1, 2, 3, 4, d.Pack.Count / 2, d.Pack.Count }.Where(k => k <= d.Pack.Count).Distinct().Select(k => new Option(Act.Tuck, k))];
        if (d.Now == Phase.Give) return [.. all.OrderBy(o => Worth[o.Kind]).Take(3)];
        if (d.Now != Phase.Turn) return all;
        var list = all.Where(o => o.Act == Act.Draw || o.Count == 1 && o.Target < 0).ToList();
        var rich = Enumerable.Range(0, d.N).Where(q => q != d.Turn && !d.Out[q]).OrderByDescending(d.HandSize).Take(2).ToList();
        list.AddRange(all.Where(o => o.Count == 1 && rich.Contains(o.Target)));
        if (all.Where(o => o.Count == 2).OrderBy(o => Worth[o.Kind]).FirstOrDefault() is { Count: 2 } pair) list.AddRange(rich.Where(q => d.HandSize(q) > 0).Select(q => pair with { Target = q }));
        list.AddRange(all.Where(o => o.Count == 3 && o.Kind >= Toast && o.Named == Hanky && o.Target == rich[0]).Take(1));
        list.AddRange(all.Where(o => o.Count == 5).OrderByDescending(o => Worth[o.Named]).Take(1));
        return list;
    }

    // ── Words ───────────────────────────────────────────────────────

    private static string Said(DragonDen d, Func<Player, string> name)
    {
        string who = name((Player)(d.Turn + 1)), whom = d.Pending.Target >= 0 ? name((Player)(d.Pending.Target + 1)) : "";
        return d.Pending.Count switch
        {
            5 => $"{who} wants the {Names[d.Pending.Named]} from the discards",
            3 => $"{who} wants a {Names[d.Pending.Named]} from {whom}",
            2 => $"{who} wants to steal a card from {whom}",
            _ => d.Pending.Kind == Please ? $"{who} says Pretty Please to {whom}" : d.Pending.Kind == Point ? $"{who} says You There! to {whom}" : $"{who} plays {Names[d.Pending.Kind]}"
        };
    }

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        var d = Read(board);
        switch (d.Now)
        {
            case Phase.React: return $"{Said(d, name)}{(d.Noped ? ", and was told Nuh-uh" : "")}. {(d.Options().Count > 1 ? $"Do you say Nuh-uh{(d.Noped ? " to that" : "")}?" : "You have no Nuh-uh to say, but nobody else knows.")}";
            case Phase.Give: return $"{name((Player)(d.Turn + 1))} says Pretty Please. Click the card you'll give away.";
            case Phase.Order: return d.Placed == 0 ? $"Which of the {(d.Pack.Count == 2 ? "two" : "three")} is to be drawn first? Click it in what you know of the pack." : "And which comes next?";
            case Phase.Tuck when d.Tucking == Flu: return "The dragon with flu! It does nothing the first time. Where in the pack do you put it back, face up? Nobody will be told where, though on top everyone sees it, and no hanky helps whoever draws it next.";
            case Phase.Tuck: return "A dragon! You caught the sneeze in a hanky. Where in the pack do you tuck the dragon back in? Nobody else will know.";
        }
        if (board.GetCount(NameForCell) is var naming and > 0) return naming == FromDiscards ? "Which discard do you want? Click it in the row of cards." : "Which card do you ask for? Click it in the row of cards.";
        var picked = PickedKinds(board, player);
        if (picked.Count == 0)
            return $"{(d.Owed > 1 ? $"You have {d.Owed} turns to take. " : "")}Click cards to play them, or draw. {Counted.Of(d.DragonsLeft, "dragon")} in {Counted.Of(d.Pack.Count, "card")}{(!d.Pack.Any(k => k is Flu or FluUp) ? "" : d.Pack[^1] == FluUp ? ", and the dragon with flu is on top" : d.Pack.Contains(FluUp) ? ", and one with flu, face up" : ", and one with flu")}.";
        if (picked is [Please]) return "Click the player who is to give you a card.";
        if (picked is [Point]) return "Click the player who is to take two turns.";
        if (Alike(picked)) return picked.Count == 2 ? "Two alike: click a player to steal a card from." : "Three alike: click a player, then name the card you want.";
        if (picked is [Shove or Tiptoe or Stir or Peek or Tidy or Below or About]) return "Play it, or pick another of the same to steal with.";
        return picked is [Hanky or NuhUh] ? "That one is played when it's needed. Two or three alike can be used to steal." : "Pick two or three alike to steal a card, or five different ones to take a discard.";
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom && from < DealFrom + Seeds) return "Cards dealt";
        if (from == BackFrom) return "Thinks again";
        if (from == FiveFrom || from == -1 && (IsHand(to) && (Phase)before.GetCount(PhaseCell) != Phase.Give || to >= Plates && to < KindCells && after.GetCount(NameForCell) > 0)) return "Picks cards";
        var (was, now) = (Read(before), Read(after));
        int me = (int)mover - 1;
        string s;
        if (from == DrawFrom || to == PackCell) s = now.Out[me] && !was.Out[me] ? now.Top == FluUp ? "Draws the dragon with flu: ACHOO! Out" : "Draws a dragon: ACHOO! Out" : now.Now == Phase.Tuck && now.Tucking == Flu ? "Draws the dragon with flu" : now.Now == Phase.Tuck ? "Draws a dragon, and has a hanky" : "Draws a card";
        else if (from >= TuckFrom) s = was.Tucking == Flu ? "Puts the dragon with flu back, face up" : "Tucks the dragon back in the pack";
        else if (was.Now == Phase.Order) s = "Puts the next cards in order";
        else if (from == NopeFrom) s = "Nuh-uh!";
        else if (from == LetFrom) s = "Lets it be";
        else if (was.Now == Phase.Give) s = "Gives a card";
        else s = Said(now, p => p == mover ? "" : $"player {(int)p}").Trim() is var t ? char.ToUpperInvariant(t[0]) + t[1..] : "";
        // A card from below is drawn as soon as nobody objects.
        if (from != DrawFrom && to != PackCell && Enumerable.Range(0, now.N).Any(q => now.Out[q] && !was.Out[q])) s += ", and it's a dragon: ACHOO! Out";
        return s;
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => Size;
    public override int Rows(int size) => 9;
    public override bool HidesInformation => true;
    public override bool IsPrivate(int cell, PieceType piece) => IsHand(cell) || cell >= KnownCells && cell < Plates;
    public override bool IsSecret(int cell) => cell >= Deck && cell < Deck + DeckRoom || cell == SeedCell;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("🐉", false);

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (IsHand(cell)) return count == 0 && visible ? "" : !visible ? (owner == Player.None ? "" : "A hidden card") : $"In hand: {Names[count % Picked]}{(count > Picked ? ", picked" : "")}";
        if (cell == PackCell) return $"The pack, {Counted.Of(count, "card")}";
        if (cell == TopCell) return count > 0 ? $"Last discard: {Names[count]}" : "";
        if (cell == FaceUpCell) return count > 0 ? "On top of the pack: the dragon with flu" : "";
        if (cell == OwedCell) return count > 1 ? $"{count} turns to take" : "";
        if (cell / Size == 6) return visible && count > 0 ? $"{Names[count]} is number {(cell - KnownCells) % Memory + 1} in the pack" : "";
        if (cell / Size == 7) return owner == Player.None ? "" : count == OutMark ? "Out" : $"{Counted.Of(count, "card")} in hand";
        return cell / Size == 8 && count > 0 ? Names[count] : "";
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (count == 0 || piece == PieceType.None) return ("", "look-off");
        if (IsHand(cell)) return visible ? (Glyphs[count % Picked], LookOf(owner)) : ("?", LookOf(owner));
        if (cell == PackCell) return ($"{count}", "look-tile");
        if (cell == OwedCell) return count > 1 ? ($"×{count}", "look-tile") : ("", "look-off");
        if (cell / Size == 6) return visible ? (Glyphs[count], LookOf(owner)) : ("", "look-off");
        if (cell / Size == 7) return (count == OutMark ? "💦" : $"{count}", LookOf(owner));
        return (Glyphs[count], "look-tile");
    }

    private static readonly string[] Glyphs = ["", "🐉", "🤧", "🙅", "💨", "👣", "🥺", "🌀", "🔦", "🍞", "🐐", "🤺", "🧙", "🧾", "🤒", "🤒", "🥸", "👉", "🧹", "👇", "🔄"];
}
