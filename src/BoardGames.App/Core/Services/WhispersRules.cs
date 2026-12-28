using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Whispers at Court: sixteen cards, one in each hand, for 2 to 4, in the manner of Love Letter; or the larger court
/// of twenty-one, for 2 to 6, with the Eavesdropper and the Counsellor besides. Draw a card, play
/// one of your two and do what it says; the last one in, or the highest card when the pack runs out, wins the
/// round. So many rounds win the game.
/// <para>
/// 20×20 grid. Rows 0 to 4 and 11 are the players: hand in columns 0 and 1 (and 2 while the Counsellor's cards are
/// looked at), played cards from column 3, rounds won in 17 and whether they are safe or out in 18. Row 5: the pack,
/// the card laid aside (secret) and the three shown ones for two players. Row 6: the characters, which are clicked to
/// name one. Rows 7 to 10: what each player has seen of each other's hand, for their eyes only (the fifth and sixth
/// from column 6). Row 12: the pack in order (secret), row 13 the rest. A card's count is its character, not its value.
/// A hidden card is a pawn; one laid open is a queen.
/// </para>
/// </summary>
public sealed class WhispersRules(Random random) : TableGame(random)
{
    public WhispersRules() : this(new Random()) { }

    public const int Size = 20, PackRoom = 16, PlayedRoom = 13;
    public const int PackCell = 5 * Size, AsideCell = PackCell + 2, ShownCells = PackCell + 4, CourtCells = 6 * Size, SeenCells = 7 * Size, Deck = 12 * Size,
        TargetCell = 13 * Size, ChoosingCell = TargetCell + 1, PauseCell = TargetCell + 2, RoundCell = TargetCell + 3;
    public const int NextFrom = 10_000, NextSeeds = 80_000;
    public const int Page = 1, Lady = 2, Fencer = 3, Friar = 4, Steward = 5, Envoy = 6, Duchess = 7, Heir = 8, Eavesdropper = 9, Counsellor = 10, Characters = 10;
    private const int Safe = 1, Out = 2;

    public static readonly int[] PlayerCounts = [2, 3, 4, 5, 6];
    public static readonly string[] Variants = ["Short game", "Full game", "Larger court (21 cards)"];
    public static readonly string[] Names = ["", "Page", "Lady-in-waiting", "Fencer", "Friar", "Steward", "Envoy", "Duchess", "Heir", "Eavesdropper", "Counsellor"];
    public static readonly int[] HowMany = [0, 5, 2, 2, 2, 2, 1, 1, 1, 0, 0], HowManyLarge = [0, 6, 2, 2, 2, 2, 1, 1, 1, 2, 2];

    /// <summary>Whether the larger court is played: by choice, and always with five or six, for whom sixteen cards are too few.</summary>
    public static bool Large(Board board) => board.Variant == 2 || board.Players > 4;

    /// <summary>A character's value. In the larger court the Counsellor is a 6, and those above move up one.</summary>
    public static int Value(int card, bool large) => card switch { Eavesdropper => 0, Counsellor => 6, >= Envoy when large => card + 1, _ => card };

    public override GameType Type => GameType.Whispers;
    protected override int GridSize => Size;
    protected override int MostPlayers => 6;

    // ── Where things lie ────────────────────────────────────────────

    public static int HandCell(Player p, int k) => ((int)p == 6 ? 11 : (int)p - 1) * Size + k;
    public static int PlayedCell(Player p, int k) => HandCell(p, 3 + k);
    public static int WonCell(Player p) => HandCell(p, 17);
    public static int StateCell(Player p) => HandCell(p, 18);
    private static bool IsSeat(int cell) => cell / Size is <= 4 or 11;
    /// <summary>Whose row a cell lies in, from 0.</summary>
    private static int SeatAt(int cell) => cell / Size == 11 ? 5 : cell / Size;
    private static bool IsCourt(int cell) => cell >= CourtCells && cell < CourtCells + Characters;
    /// <summary>What <paramref name="p"/> knows to be in <paramref name="other"/>'s hand.</summary>
    public static int SeenCell(Player p, Player other) => SeenCells + ((int)p - 1) % 4 * Size + (int)p / 5 * 6 + (int)other - 1;
    public static int CourtCell(int rank) => CourtCells + rank - 1;
    private static bool Pausing(Board board) => board.GetCount(PauseCell) == 1;

    /// <summary>Rounds to win: a full game is as printed, a short one a good deal quicker.</summary>
    public int Goal(Board board) => Large(board) ? PlayersIn(board) switch { 2 => 6, 3 => 5, 4 => 4, _ => 3 } : PlayersIn(board) switch { 2 => board.Variant == 1 ? 7 : 4, 3 => board.Variant == 1 ? 5 : 3, _ => board.Variant == 1 ? 4 : 2 };

    // ── A round, for the rules and the computer alike ───────────────

    private sealed class Round
    {
        public int N, Turn, Drawn, Aside;                // Drawn: the second card of whoever is to play
        public int[] Hand = [], State = [];
        public List<int>[] Played = [];
        public List<int> Pack = [], Shown = [];          // the pack's last card is drawn next
        public int[,] Seen = new int[0, 0];
        public bool Done, Large;
        public List<int> Extra = [];                     // the cards the counsellor has shown, while one is chosen

        public int Worth(int card) => Value(card, Large);
        public int[] Counts => Large ? HowManyLarge : HowMany;
        /// <summary>The characters a page can ask for.</summary>
        public IEnumerable<int> Askable() => Enumerable.Range(2, (Large ? Characters : Heir) - 1);

        public Round Copy() => new()
        {
            N = N, Turn = Turn, Drawn = Drawn, Aside = Aside, Hand = [.. Hand], State = [.. State], Played = [.. Played.Select(p => new List<int>(p))],
            Pack = [.. Pack], Shown = Shown, Seen = (int[,])Seen.Clone(), Done = Done, Large = Large, Extra = [.. Extra]
        };

        public bool In(int p) => State[p] != Out;
        public IEnumerable<int> Targets() { for (int q = 0; q < N; q++) if (q != Turn && State[q] == 0) yield return q; }

        /// <summary>The cards that may be played: with the duchess and the steward or envoy, only the duchess.</summary>
        public IEnumerable<int> Playable()
        {
            int a = Hand[Turn], b = Drawn;
            if (a == Duchess && b is Steward or Envoy) return [Duchess];
            if (b == Duchess && a is Steward or Envoy) return [Duchess];
            return a == b ? [a] : [a, b];
        }

        /// <summary>Everything the player to move could do: a card, on whom (-1 for nobody) and what is named (0 for nothing).</summary>
        public List<(int Card, int Target, int Named)> Options()
        {
            var list = new List<(int, int, int)>();
            var targets = Targets().ToList();
            foreach (int c in Playable())
            {
                if (c is Friar or Duchess or Heir or Eavesdropper or Counsellor) { list.Add((c, -1, 0)); continue; }
                if (c == Steward) list.Add((c, Turn, 0));
                else if (targets.Count == 0) list.Add((c, -1, 0));
                foreach (int t in targets)
                    if (c == Page) foreach (int r in Askable()) list.Add((c, t, r)); else list.Add((c, t, 0));
            }
            return list;
        }

        public void Play(int card, int target, int named)
        {
            int p = Turn;
            if (Hand[p] == card) Hand[p] = Drawn;
            Drawn = 0;
            Played[p].Add(card);
            Forget(p, card);
            if (target >= 0)
                switch (card)
                {
                    case Page: if (Hand[target] == named) Leave(target); break;
                    case Lady: Seen[p, target] = Hand[target]; break;
                    case Fencer:
                        if (Hand[p] == Hand[target]) (Seen[p, target], Seen[target, p]) = (Hand[target], Hand[p]);
                        else
                        {
                            int low = Worth(Hand[p]) < Worth(Hand[target]) ? p : target, high = low == p ? target : p;
                            Seen[low, high] = 0;
                            Leave(low);
                        }
                        break;
                    case Steward:
                        int was = Hand[target];
                        if (was == Heir) { Leave(target); break; }
                        Played[target].Add(was);
                        Forget(target, 0);
                        if (Pack.Count > 0) { Hand[target] = Pack[^1]; Pack.RemoveAt(Pack.Count - 1); }
                        else { Hand[target] = Aside; Aside = 0; }
                        break;
                    case Envoy:
                        (Hand[p], Hand[target]) = (Hand[target], Hand[p]);
                        Forget(p, 0);
                        Forget(target, 0);
                        (Seen[p, target], Seen[target, p]) = (Hand[target], Hand[p]);
                        break;
                }
            if (card == Friar) State[p] = Safe;
            if (card == Heir) Leave(p);
            if (card == Counsellor && Pack.Count > 0)
            {
                // Two more to look at, or the one there is. The turn ends once a card is kept.
                Extra = [.. Pack.TakeLast(2).Reverse()];
                Pack.RemoveRange(Pack.Count - Extra.Count, Extra.Count);
                return;
            }
            Next();
        }

        /// <summary>After the counsellor: keeps one card, and the rest go under the pack, the last of them at the very bottom.</summary>
        public void Keep(int card, IReadOnlyList<int> under)
        {
            Hand[Turn] = card;
            Extra = [];
            foreach (int c in under) Pack.Insert(0, c);
            Forget(Turn, 0);
            Next();
        }

        /// <summary>Keeps what a sensible player would: something high near the end, something handy before that.</summary>
        public void KeepBest()
        {
            var all = new List<int>(Extra) { Hand[Turn] };
            all = [.. all.OrderByDescending(c => Pack.Count + Extra.Count <= N + 1 ? Worth(c) : Handy[c])];
            Keep(all[0], all[1..]);
        }

        private static readonly double[] Handy = [0, 5, 4.5, 4, 6, 4.2, 3, 3.5, 2, 5.5, 5.2];

        private void Next()
        {
            if (Enumerable.Range(0, N).Count(In) == 1 || Pack.Count == 0) { Done = true; return; }
            do Turn = (Turn + 1) % N; while (!In(Turn));
            State[Turn] = 0;
            Drawn = Pack[^1];
            Pack.RemoveAt(Pack.Count - 1);
        }

        /// <summary>What others knew of a hand is out of date once that card is played (or, with 0, whatever it was).</summary>
        private void Forget(int p, int card) { for (int q = 0; q < N; q++) if (card == 0 || Seen[q, p] == card && Hand[p] != card) Seen[q, p] = 0; }

        private void Leave(int p)
        {
            if (Hand[p] > 0) Played[p].Add(Hand[p]);
            Hand[p] = 0;
            State[p] = Out;
            Forget(p, 0);
        }

        /// <summary>Who wins the round: the highest card still in, then the most played in points.</summary>
        public List<int> Winners()
        {
            var still = Enumerable.Range(0, N).Where(In).ToList();
            if (still.Count == 1) return still;
            int top = still.Max(p => Worth(Hand[p]));
            still = [.. still.Where(p => Worth(Hand[p]) == top)];
            if (Large) return still;
            int sum = still.Max(p => Played[p].Sum());
            return [.. still.Where(p => Played[p].Sum() == sum)];
        }

        /// <summary>Who alone of those still in has laid down an eavesdropper, for a point more; or -1.</summary>
        public int Listener() => Enumerable.Range(0, N).Where(p => In(p) && Played[p].Contains(Eavesdropper)).ToList() is [var one] ? one : -1;
    }

    private Round Read(Board board)
    {
        int n = PlayersIn(board);
        var r = new Round
        {
            N = n, Turn = (int)ToAct(board) - 1, Aside = board.GetCount(AsideCell), Hand = new int[n], State = new int[n], Played = new List<int>[n], Seen = new int[n, n], Done = Pausing(board), Large = Large(board),
            Pack = [.. Enumerable.Range(0, board.GetCount(PackCell)).Select(k => board.GetCount(Deck + k))],
            Shown = [.. Enumerable.Range(0, 3).Select(k => board.GetCount(ShownCells + k)).Where(c => c > 0)]
        };
        for (int i = 0; i < n; i++)
        {
            var p = (Player)(i + 1);
            r.Hand[i] = board.GetCount(HandCell(p, 0));
            if (i == r.Turn) r.Drawn = board.GetCount(HandCell(p, 1));
            r.State[i] = board.GetCount(StateCell(p));
            r.Played[i] = [.. Enumerable.Range(0, PlayedRoom).Select(k => board.GetCount(PlayedCell(p, k))).Where(c => c > 0)];
            for (int q = 0; q < n; q++) r.Seen[i, q] = board.GetCount(SeenCell(p, (Player)(q + 1)));
        }
        return r;
    }

    private static void Lay(Board board, int cell, Player owner, int card, PieceType piece)
    {
        board.UndoMove(cell);
        if (card > 0) Set(board, cell, owner, piece, card);
    }

    private static void Write(Board board, Round r)
    {
        for (int k = 0; k < PackRoom; k++) board.SetCount(Deck + k, k < r.Pack.Count ? r.Pack[k] : 0);
        Lay(board, PackCell, Player.None, r.Pack.Count, PieceType.Mark);
        Lay(board, AsideCell, Player.None, r.Aside, PieceType.Pawn);
        for (int k = 0; k < 3; k++) Lay(board, ShownCells + k, Player.None, k < r.Shown.Count ? r.Shown[k] : 0, PieceType.Queen);
        for (int i = 0; i < r.N; i++)
        {
            var p = (Player)(i + 1);
            Lay(board, HandCell(p, 0), p, r.Hand[i], r.Done ? PieceType.Queen : PieceType.Pawn);
            Lay(board, HandCell(p, 1), p, i != r.Turn ? 0 : r.Extra.Count > 0 ? r.Extra[0] : r.Drawn, PieceType.Pawn);
            Lay(board, HandCell(p, 2), p, i == r.Turn && r.Extra.Count > 1 ? r.Extra[1] : 0, PieceType.Pawn);
            for (int k = 0; k < PlayedRoom; k++) Lay(board, PlayedCell(p, k), p, k < r.Played[i].Count ? r.Played[i][k] : 0, PieceType.Queen);
            Lay(board, StateCell(p), p, r.State[i], PieceType.Mark);
            for (int q = 0; q < r.N; q++) Lay(board, SeenCell(p, (Player)(q + 1)), p, r.Done ? 0 : r.Seen[i, q], PieceType.Pawn);
        }
        board.SetCount(ChoosingCell, r.Extra.Count > 0 ? 1 : 0);
        SetTurn(board, (Player)(r.Turn + 1));
    }

    // ── The deal and the moves ──────────────────────────────────────

    protected override void LayOut(Board board)
    {
        foreach (var p in Everyone(board)) Set(board, WonCell(p), p, PieceType.King, 0);
        for (int r = 1; r <= (Large(board) ? Characters : Heir); r++) Set(board, CourtCell(r), Player.None, PieceType.Rook, r);
    }

    protected override void Deal(Board board, Random rng) => NewRound(board, rng, rng.Next(PlayersIn(board)));

    private void NewRound(Board board, Random rng, int first)
    {
        int n = PlayersIn(board);
        int[] all = [.. (Large(board) ? HowManyLarge : HowMany).SelectMany((count, rank) => Enumerable.Repeat(rank, count))];
        var pack = Shuffled(all.Length, rng).Select(i => all[i]).ToList();
        int Take() { int c = pack[^1]; pack.RemoveAt(pack.Count - 1); return c; }
        var r = new Round { N = n, Large = Large(board), Turn = first, Aside = Take(), State = new int[n], Seen = new int[n, n], Played = [.. Enumerable.Range(0, n).Select(_ => new List<int>())] };
        if (n == 2) r.Shown = [Take(), Take(), Take()];
        r.Hand = [.. Enumerable.Range(0, n).Select(_ => Take())];
        r.Drawn = Take();
        r.Pack = pack;
        board.SetCount(PauseCell, 0);
        board.SetCount(TargetCell, 0);
        board.SetCount(RoundCell, board.GetCount(RoundCell) + 1);
        Write(board, r);
    }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        if (Pausing(board)) return;
        if (board.GetCount(TargetCell) > 0) { foreach (int r in Read(board).Askable()) into.Add((-1, CourtCell(r))); return; }
        if (Choosing(board) is var choosing and > 0)
        {
            for (int k = choosing - 1; k < 3; k++) if (board.GetCount(HandCell(player, k)) > 0) into.Add((-1, HandCell(player, k)));
            return;
        }
        var round = Read(board);
        foreach (var o in round.Options().Select(o => (o.Card, o.Target)).Distinct())
            for (int k = 0; k < 2; k++)
                if (board.GetCount(HandCell(player, k)) == o.Card)
                    into.Add((HandCell(player, k), o.Target < 0 ? CourtCell(o.Card) : WonCell((Player)(o.Target + 1))));
    }

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        if (Pausing(board)) yield return new GameAction("Deal the next round", NextFrom + Random.Next(NextSeeds), 0, Primary: true);
    }

    protected override bool AllowsHidden(Board board, Player player, int from, int to) => Pausing(board) && to == 0 && from >= NextFrom && from < NextFrom + NextSeeds;

    protected override void Play(Board board, int from, int to, Player player)
    {
        if (from >= NextFrom) { NewRound(board, new Random(from), (int)player - 1); return; }
        int card, target, named = 0;
        if (Choosing(board) is var choosing and > 0)
        {
            int[] shown = [.. Enumerable.Range(0, 3).Select(k => board.GetCount(HandCell(player, k)))];
            int at = to - HandCell(player, 0);
            if (choosing == 1 && shown[2] > 0)
            {
                // Kept. Of the other two, one goes at the very bottom.
                int[] rest = [.. Enumerable.Range(0, 3).Where(k => k != at)];
                Lay(board, HandCell(player, 0), player, shown[at], PieceType.Pawn);
                for (int k = 0; k < 2; k++) Lay(board, HandCell(player, k + 1), player, shown[rest[k]], PieceType.Pawn);
                board.SetCount(ChoosingCell, 2);
                return;
            }
            var looked = Read(board);
            looked.Drawn = 0;
            if (choosing == 1) looked.Keep(shown[at], [shown[1 - at]]);
            else looked.Keep(shown[0], [shown[3 - at], shown[at]]);
            Settle(board, looked);
            return;
        }
        if (from == -1)
        {
            (card, target, named) = (Page, board.GetCount(TargetCell) - 1, to - CourtCells + 1);
            board.SetCount(TargetCell, 0);
        }
        else
        {
            card = board.GetCount(from);
            target = IsCourt(to) ? -1 : SeatAt(to);
            // The page's question comes in two steps: whom, then which card.
            if (card == Page && target >= 0) { board.SetCount(TargetCell, target + 1); return; }
        }
        var r = Read(board);
        r.Play(card, target, named);
        Settle(board, r);
    }

    /// <summary>1 while the counsellor's player picks a card to keep, 2 while they pick the one for the very bottom.</summary>
    private static int Choosing(Board board) => board.GetCount(ChoosingCell);

    /// <summary>Puts the round back on the table and, if it is over, counts it.</summary>
    private void Settle(Board board, Round r)
    {
        if (!r.Done) { Write(board, r); return; }

        var won = r.Winners();
        r.Turn = won[0];
        Write(board, r);
        board.SetCount(PauseCell, 1);
        foreach (int w in won) board.SetCount(WonCell((Player)(w + 1)), board.GetCount(WonCell((Player)(w + 1))) + 1);
        if (r.Large && r.Listener() is var ear and >= 0) board.SetCount(WonCell((Player)(ear + 1)), board.GetCount(WonCell((Player)(ear + 1))) + 1);
        // Two may reach the goal together by an even round: then they play on.
        var top = Winners(board);
        if (top.Count == 1 && ScoreOf(board, top[0]) >= Goal(board)) Finish(board);
    }

    public override int ScoreOf(Board board, Player player) => IsValidBoard(board) ? board.GetCount(WonCell(player)) : 0;

    // ── The computer ────────────────────────────────────────────────

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        if (Pausing(board)) return Encode(NextFrom + Random.Next(NextSeeds), 0);
        var r = Read(board);
        if (board.GetCount(TargetCell) > 0)
        {
            // Asked already (the plan was lost): name the likeliest.
            int t = board.GetCount(TargetCell) - 1;
            return Encode(-1, CourtCell(r.Askable().MaxBy(x => Chance(r, r.Turn, t, x) + x * 0.001)));
        }
        if (Choosing(board) is var choosing and > 0)
        {
            int[] shown = [.. Enumerable.Range(0, 3).Select(k => board.GetCount(HandCell(player, k)))];
            // Of the two that go under the pack, the lower goes last: it matters least.
            if (choosing == 2) return Encode(-1, HandCell(player, r.Worth(shown[1]) < r.Worth(shown[2]) ? 1 : 2));
            int seen = shown.Count(c => c > 0);
            if (difficulty == Difficulty.Easy) return Encode(-1, HandCell(player, Random.Next(seen)));
            r.Drawn = 0;
            r.Extra = [.. shown[1..seen]];
            r.Done = true; // only the choice is wanted, not the turn after it
            r.KeepBest();
            return Encode(-1, HandCell(player, Array.IndexOf(shown, r.Hand[(int)player - 1])));
        }
        var options = r.Options();
        var pick = difficulty switch
        {
            Difficulty.Easy => options[Random.Next(options.Count)] is var o && o.Card == Heir ? options.First(x => x.Card != Heir) : options[Random.Next(options.Count)],
            Difficulty.Medium => options.MaxBy(x => Liking(r, x) + Random.NextDouble() * 6),
            _ => PlayedOut(r, options)
        };
        if (pick.Card == Heir && options.Any(x => x.Card != Heir)) pick = options.First(x => x.Card != Heir);
        int from = board.GetCount(HandCell(player, 0)) == pick.Card ? HandCell(player, 0) : HandCell(player, 1);
        var steps = new List<int> { Encode(from, pick.Target < 0 ? CourtCell(pick.Card) : WonCell((Player)(pick.Target + 1))) };
        if (pick.Named > 0) steps.Add(Encode(-1, CourtCell(pick.Named)));
        return Plan(board, player, steps);
    }

    /// <summary>How many of each card player p hasn't seen.</summary>
    private static int[] Unseen(Round r, int p)
    {
        var left = (int[])r.Counts.Clone();
        foreach (int c in r.Shown) left[c]--;
        foreach (var played in r.Played) foreach (int c in played) left[c]--;
        left[r.Hand[p]]--;
        if (r.Turn == p && r.Drawn > 0) left[r.Drawn]--;
        left[0] = 0;
        return left;
    }

    /// <summary>How likely p thinks it that q holds a card.</summary>
    private static double Chance(Round r, int p, int q, int card)
    {
        if (r.Seen[p, q] > 0) return r.Seen[p, q] == card ? 1 : 0;
        var left = Unseen(r, p);
        return (double)left[card] / Math.Max(1, left.Sum());
    }

    /// <summary>How good an option looks from what the player can know.</summary>
    private static double Liking(Round r, (int Card, int Target, int Named) o)
    {
        int p = r.Turn, held = r.Hand[p] == o.Card ? r.Drawn : r.Hand[p], keep = r.Worth(held);
        double v = keep * (r.Pack.Count <= r.N ? 5 : 1.5);
        if (o.Card == Heir) return -1000;
        if (o.Target < 0) return v + (o.Card == Friar ? 9 : o.Card == Duchess ? -2 : o.Card == Eavesdropper ? 7 : o.Card == Counsellor ? 6 : 0);
        double Of(Func<int, bool> which) => Enumerable.Range(1, Characters).Where(which).Sum(c => Chance(r, p, o.Target, c));
        return o.Card switch
        {
            Page => v + 70 * Chance(r, p, o.Target, o.Named),
            Lady => v + (r.Seen[p, o.Target] > 0 ? 0 : 7),
            Fencer => v + 60 * Of(c => r.Worth(c) < keep) - 75 * Of(c => r.Worth(c) > keep),
            Steward when o.Target == p => v - keep * 4,
            Steward => v + 70 * Of(c => c == Heir) + 3 * Of(c => r.Worth(c) >= 5),
            Envoy => v - keep * 5 + 5 * Enumerable.Range(1, Characters).Sum(c => r.Worth(c) * Chance(r, p, o.Target, c)) - 6,
            _ => v
        };
    }

    /// <summary>Hard: deals the cards it can't see at random, in keeping with what it knows, and plays the round out many times for each option.</summary>
    private (int Card, int Target, int Named) PlayedOut(Round now, List<(int Card, int Target, int Named)> options)
    {
        int me = now.Turn;
        // Naming a card that can't be there isn't worth a thought.
        options = [.. options.Where(o => o.Card != Page || o.Named == 0 || Chance(now, me, o.Target, o.Named) > 0)];
        if (options.Count == 0) options = now.Options();
        if (options.Count == 1) return options[0];
        var wins = new double[options.Count];
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int round = 0; round < 400 && (round < 20 || clock.ElapsedMilliseconds < 500); round++)
        {
            var guess = now.Copy();
            var left = Unseen(now, me);
            for (int q = 0; q < now.N; q++) if (q != me && now.Seen[me, q] > 0) left[now.Seen[me, q]]--;
            var pool = left.SelectMany((n, c) => Enumerable.Repeat(c, Math.Max(0, n))).ToArray();
            int[] order = Shuffled(pool.Length, Random);
            int at = 0;
            for (int q = 0; q < now.N; q++) if (q != me && now.In(q)) guess.Hand[q] = now.Seen[me, q] > 0 ? now.Seen[me, q] : pool[order[at++]];
            // What others know of each other must agree with the cards just dealt.
            for (int q = 0; q < now.N; q++) for (int t = 0; t < now.N; t++) if (q != me && guess.Seen[q, t] > 0) guess.Seen[q, t] = guess.Hand[t];
            if (now.Aside > 0) guess.Aside = pool[order[at++]];
            guess.Pack = [.. order.Skip(at).Take(now.Pack.Count).Select(i => pool[i])];
            for (int i = 0; i < options.Count; i++)
            {
                var r = guess.Copy();
                r.Play(options[i].Card, options[i].Target, options[i].Named);
                while (!r.Done)
                {
                    if (r.Extra.Count > 0) { r.KeepBest(); continue; }
                    var next = r.Options();
                    var best = next[0];
                    double top = double.MinValue;
                    foreach (var o in next) if (Liking(r, o) + Random.NextDouble() * 6 is var v && v > top) (best, top) = (o, v);
                    r.Play(best.Card, best.Target, best.Named);
                }
                var won = r.Winners();
                if (won.Contains(me)) wins[i] += r.Large ? 1 : 1.0 / won.Count;
                if (r.Large && r.Listener() == me) wins[i] += 1;
            }
        }
        return options[Array.IndexOf(wins, wins.Max())];
    }

    // ── Words ───────────────────────────────────────────────────────

    private static string With(int card) => $"the {Names[card]}";

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        if (Pausing(board)) return $"{name(player)} wins the round. First to {Goal(board)}.";
        if (board.GetCount(TargetCell) is var t and > 0) return $"Which card is {name((Player)t)} holding? Click it in the row of characters.";
        if (Choosing(board) == 1) return "The Counsellor shows you more cards. Click the one to keep: the rest go under the pack.";
        if (Choosing(board) == 2) return "You keep the first. Click the one of the other two that goes at the very bottom.";
        var r = Read(board);
        if (r.Playable().Count() == 1 && r.Playable().First() == Duchess && r.Hand[r.Turn] != r.Drawn) return "With the Steward or the Envoy in hand, the Duchess must be played. Click her, then her picture in the row.";
        return "Play one of your two cards: click it, then the player it is meant for, or its picture in the row if it is for nobody.";
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom && from < DealFrom + Seeds || from >= NextFrom && from < NextFrom + NextSeeds) return "Dealt a round";
        string Who(int cell) => $"player {SeatAt(cell) + 1}";
        bool Left(int q) => before.GetCount(StateCell((Player)(q + 1))) != Out && after.GetCount(StateCell((Player)(q + 1))) == Out;
        if (Choosing(before) > 0) return Choosing(before) == 1 ? "Keeps one of the Counsellor's cards" : "Puts the others under the pack";
        if (from == -1)
        {
            int t = before.GetCount(TargetCell) - 1;
            return $"asks player {t + 1} for {With(to - CourtCells + 1)}: {(Left(t) ? "right, and out" : "no")}";
        }
        int card = before.GetCount(from);
        if (card == Page && !IsCourt(to)) return $"Page, to {Who(to)}";
        string s = Names[card] + (!IsCourt(to) && SeatAt(to) != (int)mover - 1 ? $", to {Who(to)}" : "");
        var gone = Enumerable.Range(0, PlayersIn(before)).Where(Left).ToList();
        return gone.Count == 0 ? s : $"{s}: player {gone[0] + 1} is out";
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => 19;
    public override int Rows(int size) => 12;
    public override bool HidesInformation => true;
    public override bool IsPrivate(int cell, PieceType piece) => piece == PieceType.Pawn && cell != AsideCell && (IsSeat(cell) && cell % Size < 3 || cell >= SeenCells && cell < SeenCells + 4 * Size);
    public override bool IsSecret(int cell) => cell == AsideCell || cell >= Deck && cell < Deck + PackRoom;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("♛", true);

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        int row = cell / Size, col = cell % Size;
        if (IsSeat(cell))
        {
            if (owner == Player.None) return "";
            if (col < 3) return !visible ? "A hidden card" : count > 0 ? $"In hand: {Valued(count)}" : "";
            if (col == 17) return $"{Counted.Of(count, "round")} won";
            if (col == 18) return count == Safe ? "Safe until their next turn" : count == Out ? "Out of this round" : "";
            return count > 0 ? $"Played: {Valued(count)}" : "";
        }
        if (cell == PackCell) return $"{Counted.Of(count, "card")} in the pack";
        if (cell == AsideCell) return "A card laid aside unseen";
        if (row == 5) return count > 0 ? $"Laid aside: {Names[count]}" : "";
        if (row == 6 && count > 0) return Valued(count);
        return row is >= 7 and < 11 && visible && count > 0 && owner != Player.None ? $"You saw player {col % 6 + 1} holding {With(count)}" : "";
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        int row = cell / Size, col = cell % Size;
        if (count == 0 || piece == PieceType.None) return ("", "look-off");
        if (IsSeat(cell)) return !visible ? ("?", LookOf(owner)) : col == 18 ? (count == Safe ? "safe" : "out", LookOf(owner)) : (col == 17 ? $"{count}" : Short(count), LookOf(owner));
        if (cell == AsideCell) return ("?", "look-tile");
        if (row >= 7) return row < 11 && visible ? ($"{col % 6 + 1}:{Short(count)}", LookOf(owner)) : ("", "look-off");
        return (cell == PackCell ? $"{count}" : Short(count), "look-tile");
    }

    private static string Valued(int card) => $"{Names[card]}, {Value(card, false)}{(card is >= Envoy and <= Heir ? $" ({card + 1} in the larger court)" : "")}";

    /// <summary>A character in a letter or two, for the flat board: its value depends on which court is played.</summary>
    private static string Short(int card) => card is > 0 and <= Characters ? Names[card][..2] : "";
}
