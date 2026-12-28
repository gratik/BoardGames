using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using static BoardGames.App.Core.Services.TrenteTable;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Trente et quarante for 2 to 4, by the rules of the Casino de Monte-Carlo, for counters only. The betting is in
/// <see cref="TrenteTable"/>; this lays the cards, keeps everything on the grid and turns clicks into bets.
/// <para>
/// 30×30 grid. Rows 0 and 1: Black's and Red's cards (card + 1). Row 2, columns 0 to 3: the four chances. Rows 3 to 6, a
/// player each: the purse, the bets (1 to 4), the barred bets (5 to 8), the last deal's change + 10,000, whether done,
/// the chosen chip, and whether insured. Row 7: the bookkeeping. Row 8: the last totals, Black's and Red's. Rows 10 to 20: the shoe (secret).
/// </para>
/// </summary>
public sealed class TrenteEtQuaranteRules(Random random) : TableGame(random)
{
    public TrenteEtQuaranteRules() : this(new Random()) { }

    public const int Size = 30, Areas = 2 * Size, Totals = 8 * Size, Shoe = 10 * Size, Cards = 6 * Card.Count;
    /// <summary>With fewer cards than this left, all six packs are shuffled again: two rows can't need more.</summary>
    public const int Enough = 60;
    public const int ChipFrom = 10_000, BackFrom = 10_010, DoneFrom = 10_020, DivideFrom = 10_030, WaitFrom = 10_031, InsureFrom = 10_040;
    private const int AnsweringCell = 7 * Size, DealsCell = AnsweringCell + 1, OpenerCell = AnsweringCell + 2, PlaceCell = AnsweringCell + 3, SeedCell = AnsweringCell + 4, NoChange = 10_000;

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] Variants = ["Ten deals", "Twenty deals"];
    public static readonly string[] Names = ["Rouge", "Noir", "Couleur", "Inverse"];
    private static readonly string[] Points = ["un", "deux", "trois", "quatre", "cinq", "six", "sept", "huit", "neuf", "quarante"];

    public override GameType Type => GameType.TrenteEtQuarante;
    protected override int GridSize => Size;
    protected override string DealLabel => "Open the table";

    public static int Cell(Player p, int column) => ((int)p + 2) * Size + column;
    public static int ValueOf(int card) => Math.Min(Card.Rank(card), 10);
    private static int DealsIn(Board board) => board.Variant == 0 ? 10 : 20;

    // ── To and from the grid ────────────────────────────────────────

    public TrenteTable Read(Board board)
    {
        int n = PlayersIn(board);
        var t = Open(n, DealsIn(board), board.GetCount(OpenerCell));
        (t.Deals, t.Turn, t.Answering, t.Over) = (board.GetCount(DealsCell), (int)ToAct(board) - 1, board.GetCount(AnsweringCell) == 1, StageOf(board) == Stage.Over);
        for (int p = 0; p < n; p++)
        {
            int at = Cell((Player)(p + 1), 0);
            (t.Purse[p], t.Change[p], t.Done[p], t.Chip[p]) = (board.GetCount(at), board.GetCount(at + 9) - NoChange, board.GetCount(at + 10) == 1, board.GetCount(at + 11));
            t.Insured[p] = board.GetCount(at + 12) == 1;
            for (int c = 0; c < Chances; c++) (t.Bet[p, c], t.Barred[p, c]) = (board.GetCount(at + 1 + c), board.GetCount(at + 5 + c));
        }
        return t;
    }

    private static void Lay(Board board, int cell, Player owner, PieceType piece, int count)
    {
        if (count == board.GetCount(cell) && (count == 0 || board[cell] == owner && board.GetPiece(cell) == piece)) return;
        board.UndoMove(cell);
        if (count > 0) Set(board, cell, owner, piece, count);
    }

    private static void Write(Board board, TrenteTable t)
    {
        for (int p = 0; p < t.N; p++)
        {
            var owner = (Player)(p + 1);
            Set(board, Cell(owner, 0), owner, PieceType.King, t.Purse[p]);
            for (int c = 0; c < Chances; c++) { Lay(board, Cell(owner, 1 + c), owner, PieceType.Queen, t.Bet[p, c]); Lay(board, Cell(owner, 5 + c), owner, PieceType.Rook, t.Barred[p, c]); }
            board.SetCount(Cell(owner, 9), t.Change[p] + NoChange);
            board.SetCount(Cell(owner, 10), t.Done[p] ? 1 : 0);
            board.SetCount(Cell(owner, 11), t.Chip[p]);
            board.SetCount(Cell(owner, 12), t.Insured[p] ? 1 : 0);
        }
        (int, int)[] state = [(AnsweringCell, t.Answering ? 1 : 0), (DealsCell, t.Deals), (OpenerCell, t.Opener)];
        foreach (var (cell, value) in state) board.SetCount(cell, value);
        SetTurn(board, (Player)(t.Turn + 1));
        if (t.Over) Finish(board);
    }

    // ── The cards ───────────────────────────────────────────────────

    private static void Shuffle(Board board, Random rng)
    {
        int k = 0;
        foreach (int c in Shuffled(Cards, rng)) board.SetCount(Shoe + k++, c % Card.Count + 1);
        board.SetCount(PlaceCell, 0);
        board.SetCount(SeedCell, 1 + rng.Next(1_000_000_000));
    }

    /// <summary>Lays both rows from the shoe, Black's first, each until it is over thirty.</summary>
    private static Coup LayRows(Board board)
    {
        if (Cards - board.GetCount(PlaceCell) < Enough) Shuffle(board, new Random(board.GetCount(SeedCell)));
        int at = board.GetCount(PlaceCell);
        bool firstRed = Card.IsRed(board.GetCount(Shoe + at) - 1);
        var totals = new int[2];
        for (int row = 0; row < 2; row++)
        {
            int k = 0;
            for (; totals[row] <= 30; k++)
            {
                int card = board.GetCount(Shoe + at++) - 1;
                totals[row] += ValueOf(card);
                Lay(board, row * Size + k, Player.None, PieceType.Pawn, card + 1);
            }
            for (; k < Size; k++) Lay(board, row * Size + k, Player.None, PieceType.Pawn, 0);
            Lay(board, Totals + row, Player.None, PieceType.Mark, totals[row]);
        }
        board.SetCount(PlaceCell, at);
        return new(totals[0], totals[1], firstRed);
    }

    /// <summary>The deal whose rows lie on the table, or null before the first.</summary>
    public static Coup? Last(Board board) => board.GetCount(Totals) == 0 ? null : new(board.GetCount(Totals), board.GetCount(Totals + 1), Card.IsRed(board.GetCount(0) - 1));

    // ── The deal and the moves ──────────────────────────────────────

    protected override void LayOut(Board board)
    {
        foreach (var p in Everyone(board)) Set(board, Cell(p, 0), p, PieceType.King, Start);
    }

    protected override void Deal(Board board, Random rng)
    {
        Shuffle(board, rng);
        Write(board, Open(PlayersIn(board), DealsIn(board), 0));
    }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        var t = Read(board);
        for (int c = 0; c < Chances; c++) if (t.CanBet(t.Turn, c, Chips[t.Chip[t.Turn]])) into.Add((-1, Areas + c));
    }

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        var t = Read(board);
        int p = t.Turn;
        if (t.Answering)
        {
            yield return new GameAction($"Divide: take {t.Held(p) / 2} back", DivideFrom, 0, Primary: true);
            yield return new GameAction("Wait for the next deal", WaitFrom, 0);
            yield break;
        }
        if (t.CanStop(p)) yield return new GameAction("Done", DoneFrom, 0, Primary: true);
        if (t.CanInsure(p)) yield return new GameAction($"Insure for {t.InsurancePremium(p)} and finish", InsureFrom, 0);
        for (int k = 0; k < Chips.Length; k++) if (k != t.Chip[p] && Chips[k] <= t.Purse[p]) yield return new GameAction($"Chip of {Chips[k]}", ChipFrom + k, 0);
        if (t.Staked(p) > 0) yield return new GameAction("Take my bets back", BackFrom, 0);
    }

    protected override void Play(Board board, int from, int to, Player player)
    {
        var t = Read(board);
        int p = t.Turn;
        Coup Rows() => LayRows(board);
        switch (from)
        {
            case DivideFrom or WaitFrom: t.Answer(from == DivideFrom, Rows); break;
            case DoneFrom: t.Stop(Rows); break;
            case InsureFrom: t.Insure(p, Rows); break;
            case BackFrom: t.TakeBack(p); break;
            case >= ChipFrom: t.Chip[p] = from - ChipFrom; break;
            default: t.Place(p, to - Areas, Chips[t.Chip[p]]); break;
        }
        Write(board, t);
    }

    public override int ScoreOf(Board board, Player player) => !IsValidBoard(board) ? 0 : Enumerable.Range(0, 9).Sum(k => board.GetCount(Cell(player, k)));

    // ── The computer ────────────────────────────────────────────────

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        var t = Read(board);
        int me = t.Turn;
        if (t.Answering)
        {
            bool divide = difficulty switch { Difficulty.Easy => Random.Next(2) == 0, Difficulty.Hard => BestAnswer(board, t, me), _ => Divides(t, me) };
            return Encode(divide ? DivideFrom : WaitFrom, 0);
        }
        // What is on the cloth already (a click made before a reload, say) comes back first, so that the whole plan can be laid.
        var clicks = new List<int>();
        if (t.Staked(me) > 0) { clicks.Add(Encode(BackFrom, 0)); t.TakeBack(me); }
        var bets = difficulty switch { Difficulty.Easy => Wild(t, me), Difficulty.Hard => BestBets(board, t, me), _ => Sensible(t, me, Random) };
        foreach (var (chance, amount) in bets)
            for (int left = amount; left >= Least;)
            {
                int k = Array.FindLastIndex(Chips, c => c <= left);
                if (k != t.Chip[me]) { clicks.Add(Encode(ChipFrom + k, 0)); t.Chip[me] = k; }
                clicks.Add(Encode(-1, Areas + chance));
                t.Place(me, chance, Chips[k]);
                left -= Chips[k];
            }
        clicks.Add(Encode(difficulty != Difficulty.Easy && ShouldInsure(t, me) ? InsureFrom : DoneFrom, 0));
        return Plan(board, player, clicks);
    }

    /// <summary>31 twice comes about once in 46 deals and costs half the bet, so insurance pays, just, when it costs no more than a hundredth.</summary>
    public static bool ShouldInsure(TrenteTable t, int p) => t.CanInsure(p) && Enumerable.Range(0, Chances).All(c => t.Bet[p, c] is < 100 or 100 or 200);

    private static int Round(int amount, int purse) => Math.Clamp((amount + 9) / 10 * 10, Least, Math.Min(Limit, purse / 10 * 10));

    private List<(int Chance, int Amount)> Wild(TrenteTable t, int me) => [(Random.Next(Chances), Round(10 * (1 + Random.Next(5)), t.Purse[me]))];

    /// <summary>
    /// In front: the least, and with the nearest rival, so that both win or lose together. Behind: enough to get past
    /// the leader, a part of it while there is time, and against the leader's bet.
    /// </summary>
    private static List<(int Chance, int Amount)> Sensible(TrenteTable t, int me, Random rng)
    {
        int rival = -1;
        for (int q = 0; q < t.N; q++) if (q != me && (rival < 0 || t.Worth(q) > t.Worth(rival))) rival = q;
        int gap = t.Worth(rival) - t.Worth(me), left = t.Most - t.Deals, theirs = -1;
        for (int c = 0; c < Chances; c++) if (t.Bet[rival, c] > 0) theirs = c;
        if (gap < 0) return [(theirs >= 0 ? theirs : rng.Next(Chances), Least)];
        int amount = left <= 2 ? gap + Least : gap / Math.Min(left, 4) + 2 * Least;
        return [(theirs >= 0 ? theirs ^ 1 : rng.Next(Chances), Round(amount, t.Purse[me]))];
    }

    /// <summary>Half now is sure and a wait is worth a little less, so only someone behind near the end waits.</summary>
    private static bool Divides(TrenteTable t, int me) => t.Most - t.Deals > 2 || Enumerable.Range(0, t.N).All(q => t.Worth(q) <= t.Worth(me));

    private static List<List<(int, int)>> Candidates(TrenteTable t, int me)
    {
        int purse = t.Purse[me], gap = Enumerable.Range(0, t.N).Where(q => q != me).Max(t.Worth) - t.Worth(me);
        var amounts = new[] { Least, 50, 100, Round(gap + Least, purse), Round(purse, purse) }.Where(a => a <= purse).Distinct().ToList();
        var list = new List<List<(int, int)>>();
        for (int c = 0; c < Chances; c++) foreach (int a in amounts) list.Add([(c, a)]);
        int each = Round(purse / 2 / 10 * 10, purse);
        if (purse >= 2 * Least) foreach (int c in new[] { 0, 1 }) foreach (int d in new[] { 2, 3 }) list.Add([(c, each), (d, each)]);
        return list;
    }

    private List<(int Chance, int Amount)> BestBets(Board board, TrenteTable now, int me)
    {
        var options = Candidates(now, me);
        return options[PlayedOut(board, now, options.Count, (t, k, lay) =>
        {
            foreach (var (c, a) in options[k]) t.Place(me, c, a);
            if (ShouldInsure(t, me)) t.Insure(me, lay); else t.Stop(lay);
        })];
    }

    private bool BestAnswer(Board board, TrenteTable now, int me) => PlayedOut(board, now, 2, (t, k, lay) => t.Answer(k == 0, lay)) == 0;

    /// <summary>
    /// Hard: tries each option in the same few hundred games, played on by the medium player for everyone, and takes the
    /// one that wins most. The cards are drawn from all that nobody has seen yet: the packs less what this shoe has shown.
    /// </summary>
    private int PlayedOut(Board board, TrenteTable now, int options, Action<TrenteTable, int, Func<Coup>> choose)
    {
        int me = now.Turn, seen = board.GetCount(PlaceCell);
        var left = Enumerable.Repeat(6, Card.Count).ToArray();
        for (int k = 0; k < seen; k++) left[board.GetCount(Shoe + k) - 1]--;
        var unseen = Enumerable.Range(0, Card.Count).SelectMany(c => Enumerable.Repeat((Value: ValueOf(c), Red: Card.IsRed(c)), left[c])).ToArray();
        var won = new double[options];
        for (int game = 0; game < 300; game++)
        {
            int luck = Random.Next();
            for (int k = 0; k < options; k++)
            {
                // The cards and the others' whims each have their own luck, so that every option meets the same rows.
                Random cards = new(luck), whims = new(luck ^ 0x5bd1e995);
                Coup Rows()
                {
                    var first = unseen[cards.Next(unseen.Length)];
                    int black = first.Value, red = 0;
                    while (black <= 30) black += unseen[cards.Next(unseen.Length)].Value;
                    while (red <= 30) red += unseen[cards.Next(unseen.Length)].Value;
                    return new(black, red, first.Red);
                }
                var t = now.Copy();
                choose(t, k, Rows);
                while (!t.Over)
                {
                    int p = t.Turn;
                    if (t.Answering) { t.Answer(Divides(t, p), Rows); continue; }
                    foreach (var (c, a) in Sensible(t, p, whims)) t.Place(p, c, a);
                    if (ShouldInsure(t, p)) t.Insure(p, Rows); else t.Stop(Rows);
                }
                int mine = t.Purse[me], best = t.Purse.Max();
                if (mine == best) won[k] += 1.0 / t.Purse.Count(x => x == best);
            }
        }
        return Array.IndexOf(won, won.Max());
    }

    // ── Words ───────────────────────────────────────────────────────

    private static string Counters(int n) => Counted.Of(n, "counter");

    /// <summary>The last deal in words, as the dealer would sum it up.</summary>
    public static string? Announce(Board board) => Last(board) is not { } coup ? null
        : coup.Barred ? "Un après: 31 in both rows, so bets are barred unless insured."
        : coup.Void ? $"{char.ToUpperInvariant(Points[coup.Red - 31][0])}{Points[coup.Red - 31][1..]} après: {coup.Red} in both rows, so the bets came back."
        : $"Red {coup.Red}, Black {coup.Black}: {(coup.Wins(0) ? Names[0] : Names[1])} and {(coup.Wins(2) ? Names[2] : Names[3])} win.";

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        var t = Read(board);
        int p = t.Turn, change = t.Change[p];
        string last = Announce(board) is { } said ? $"{said} {(change > 0 ? $"You won {change}. " : change < 0 ? $"You lost {-change}. " : "")}" : "";
        if (t.Answering) return $"{last}Take half of your {t.Held(p)} back, or leave it all: if it wins the next deal it is free again.";
        string deal = $"Deal {t.Deals + 1} of {t.Most}. ", held = t.Held(p) > 0 ? $"Your {t.Held(p)} from before is still barred. " : "";
        return last + deal + held + (t.Staked(p) > 0 ? $"You have bet {Counters(t.Staked(p))}: add more, or press Done." : $"Click a chance to bet {Chips[t.Chip[p]]} on it.");
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom) return "Opens the table";
        string rows = after.GetCount(DealsCell) > before.GetCount(DealsCell) ? $". {Announce(after)}" : "";
        return from switch
        {
            DivideFrom => "Takes half back" + rows, WaitFrom => "Waits for the next deal" + rows, DoneFrom => "Has bet" + rows, BackFrom => "Takes the bets back",
            InsureFrom => $"Insures for {Read(before).InsurancePremium(Read(before).Turn)} and has bet" + rows,
            >= ChipFrom => $"Takes chips of {Chips[from - ChipFrom]}", _ => $"Bets {after.GetCount(Cell(mover, 1 + to - Areas)) - before.GetCount(Cell(mover, 1 + to - Areas))} on {Names[to - Areas]}"
        };
    }

    public override string? DescribeResult(Board board, Func<Player, string> name) => base.DescribeResult(board, name) is { } counters ? $"{Announce(board)} Counters: {counters}" : null;

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => Size;
    public override int Rows(int size) => 9;
    public override bool HidesInformation => true;
    public override bool IsSecret(int cell) => cell >= Shoe && cell < Shoe + Cards || cell == SeedCell;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("🎩", false);

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        int row = cell / Size, col = cell % Size;
        if (row == 2) return col < Chances ? Names[col] : "";
        if (piece == PieceType.None || count == 0 && col > 0) return "";
        if (row < 2) return $"{(row == 0 ? "Black" : "Red")}'s row: {Card.Name(count - 1)}";
        if (row == 8) return $"{(col == 0 ? "Black" : "Red")}'s total: {count}";
        return col == 0 ? $"Player {(int)owner} has {Counters(count)}" : $"Player {(int)owner}: {Counters(count)} on {Names[(col - 1) % 4]}{(col > 4 ? ", barred" : "")}";
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible) =>
        cell >= Areas && cell < Areas + Chances ? (Names[cell - Areas][..1], "look-tile") : piece == PieceType.None ? ("", "look-off") : ($"{(cell < Areas ? ValueOf(count - 1) : count)}", LookOf(owner));
}
