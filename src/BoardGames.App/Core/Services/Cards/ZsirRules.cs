using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Zsírozás, the Hungarian game of "greasing", and the Czech and Slovak Sedma, by Pagat's rules:
/// <list type="bullet">
/// <item>32 German cards, two players or four in partnerships, four cards each and the rest to draw from. Three play
/// each for themselves, with 30 cards.</item>
/// <item>Any card may be played. The last card of the rank that was led takes the trick, and a seven counts as any rank.
/// If the trick is going the other way, the leader may play the same rank or a seven again, and everybody plays another
/// card.</item>
/// <item>Aces and tens are worth 10. In Sedma the last trick is worth 10 too, and the leader may go on even when
/// winning. In <em>Sedma osmová</em> eights are wild too, and a seven doesn't beat one.</item>
/// <item>The side with more scores 1, with all of them 2, and with every trick 3. Five win.</item>
/// <item>With calls, a player may tell the partner whose turn it is to beat the trick or not, or to grease it or not. The
/// partner needn't obey.</item>
/// </list>
/// The card of seat s in round r of a trick lies in place 4r + s of the table.
/// </summary>
public sealed class ZsirRules(Random random) : CardRules(random)
{
    public ZsirRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] Variants = ["Zsírozás, to 5", "Zsírozás, to 10", "Sedma, to 5", "Sedma with wild eights, to 5", "Zsírozás with calls to your partner, to 5"];
    public const int PlayStage = 1;
    /// <summary>The leader's word that the trick is over.</summary>
    public const int Stop = 95;
    /// <summary>The stage in which the partner of the player whose turn it is may call something, and what they may call.</summary>
    public const int CallStage = 2, Beat = 90, DontBeat = 91, Grease = 92, DontGrease = 93, Quiet = 94;
    /// <summary>What the partner of the player to move has just called, or 0.</summary>
    public static int Heard(CardTable t) => t.Numbers[HeardAt];
    private const int HeardAt = CardTable.Free + 8;
    private const int RoundAt = CardTable.Free, LastAt = CardTable.Free + 1, FinishedAt = CardTable.Free + 2, TakingAt = CardTable.Free + 3, ThirdAt = CardTable.Free + 10, PointsAt = CardTable.Free + 4, TricksAt = CardTable.Free + 6;
    private static readonly int[] AllCards = [.. Suited(1, 7, 8, 9, 10, 11, 12, 13)];

    public override GameType Type => GameType.Zsir;
    public override Pack Pack => Pack.German;
    protected override bool PlaysWith(int players) => players is >= 2 and <= 4;
    protected override bool Partners(int players) => players == 4;
    private static bool Sedma(CardTable t) => t.Variant is 2 or 3;
    private static bool WildEights(CardTable t) => t.Variant == 3;
    private static bool MayCall(CardTable t) => t.Variant == 4 && t.Players == 4;
    private static int Sides(CardTable t) => t.Players == 3 ? 3 : 2;
    private static int Side(CardTable t, int seat) => seat % Sides(t);
    private static IEnumerable<int> Rivals(CardTable t, int side) => Enumerable.Range(0, Sides(t)).Where(s => s != side);
    private static int Target(CardTable t) => t.Variant == 1 ? 10 : 5;
    public static int Worth(int card) => Card.Rank(card) is 1 or 10 ? 10 : 0;
    public static int Points(CardTable t, int side) => t.Numbers[PointsOf(side)];
    private static int PointsOf(int side) => side < 2 ? PointsAt + side : ThirdAt;
    private static int TricksOf(int side) => side < 2 ? TricksAt + side : ThirdAt + 1;
    private static int Tricks(CardTable t, int side) => t.Numbers[TricksOf(side)];
    protected override int SortKey(CardTable t, int card) => Card.Rank(card) switch { 7 => 90, 1 => 60, 10 => 50, var r => r } * 10 + SuitOrder(Card.Suit(card));
    protected override bool MayHold(CardTable t, int seat, int card) => true;

    protected override void DealHand(CardTable t, Random rng)
    {
        // With three, two cards that count for nothing are left out.
        var pack = Shuffle(t.Players == 3 ? [.. AllCards.Where(c => Card.Rank(c) != (WildEights(t) ? 9 : 8) || Card.Suit(c) > 1)] : AllCards, rng);
        for (int k = 1; k <= t.Players; k++) t.Hands[(t.Dealer + k) % t.Players].AddRange(Take(pack, 4));
        t.Stock.AddRange(pack);
        t.Stage = PlayStage;
        t.Leader = t.Turn = t.Next(t.Dealer);
    }

    private static int Round(CardTable t) => t.Numbers[RoundAt];
    /// <summary>Whether the cards on the table are those of a trick that is over.</summary>
    private static bool Finished(CardTable t) => t.Numbers[FinishedAt] == 1 || t.TrickCount == 0;
    private static int Led(CardTable t) => Card.Rank(t.Table[t.Leader]);
    private static bool Matches(CardTable t, int card) => Card.Rank(card) == 7 || Card.Rank(card) == Led(t) || WildEights(t) && Card.Rank(card) == 8;
    /// <summary>Whether a card takes the trick from the one that has it: any that matches, but a seven doesn't beat a wild eight.</summary>
    private static bool Takes(CardTable t, int card) => Matches(t, card) && !(WildEights(t) && Card.Rank(card) == 7 && Led(t) is not (7 or 8) && Card.Rank(t.Numbers[TakingAt] - 1) == 8);
    private static int OnTable(CardTable t) => t.Table.Where(c => c >= 0).Sum(Worth);
    /// <summary>The seat now taking the trick.</summary>
    private static int Taker(CardTable t) => t.Numbers[LastAt];
    /// <summary>Whether the leader is being asked to go on or stop.</summary>
    private static bool Deciding(CardTable t) => !Finished(t) && t.TrickCount % t.Players == 0;

    public override IReadOnlyList<int> Moves(CardTable t) => t.Stage == CallStage ? [Quiet, Beat, DontBeat, Grease, DontGrease] : Deciding(t) ? [.. t.Hands[t.Turn].Where(c => Matches(t, c)), Stop] : [.. t.Hands[t.Turn]];

    public override void Play(CardTable t, int code)
    {
        if (t.Stage == CallStage)
        {
            if (code != Quiet) t.Plates[t.Turn] = CardWords.Plate(CallWords[code - Beat]);
            t.Numbers[HeardAt] = code;
            (t.Stage, t.Turn) = (PlayStage, (t.Turn + 2) % 4);
            return;
        }
        t.Numbers[HeardAt] = 0;
        Array.Clear(t.Plates);
        PlayCard(t, code);
        // Before anyone but a leader plays, their partner may call, unless there is nothing to choose.
        if (!MayCall(t) || t.Stage != PlayStage || Finished(t) || Moves(t).Count < 2) return;
        (t.Stage, t.Turn) = (CallStage, (t.Turn + 2) % 4);
    }

    private static readonly string[] CallWords = ["beat it", "don't beat it", "grease it", "don't grease it"];

    private void PlayCard(CardTable t, int code)
    {
        if (code == Stop) { EndTrick(t); return; }
        int seat = t.Turn;
        if (Finished(t))
        {
            t.ClearTable();
            t.Numbers[RoundAt] = t.Numbers[FinishedAt] = 0;
            t.Leader = seat;
        }
        else if (Deciding(t)) t.Numbers[RoundAt]++;
        t.Hands[seat].Remove(code);
        t.Where[code] = CardTable.Gone;
        t.Table[4 * Round(t) + seat] = code;
        t.TrickCount++;
        if (t.TrickCount == 1 || Takes(t, code)) { t.Numbers[LastAt] = seat; t.Numbers[TakingAt] = code + 1; }
        t.Turn = t.Next(seat);
        if (t.TrickCount % t.Players > 0) return;
        // The leader may go on with the same rank or a seven; in Zsírozás only when the trick is being lost.
        bool ours = Side(t, Taker(t)) == Side(t, t.Leader);
        if (t.Hands[t.Leader].Any(c => Matches(t, c)) && (Sedma(t) || !ours)) return;
        EndTrick(t);
    }

    private void EndTrick(CardTable t)
    {
        int taker = Taker(t), side = Side(t, taker);
        foreach (int c in t.Table.Where(c => c >= 0)) t.Where[c] = taker + 1;
        t.Numbers[PointsOf(side)] += OnTable(t);
        t.Numbers[TricksOf(side)]++;
        t.Piles[taker]++;
        t.Numbers[FinishedAt] = 1;
        // Draw up to four again, a card at a time, or share out what is left.
        while (t.Stock.Count > 0 && t.Hands[taker].Count < 4)
            for (int k = 0; k < t.Players && t.Stock.Count > 0; k++) t.Hands[(taker + k) % t.Players].AddRange(Take(t.Stock, 1));
        t.Leader = t.Turn = taker;
        if (t.Hands.Any(h => h.Count > 0)) return;
        if (Sedma(t)) t.Numbers[PointsOf(side)] += 10;
        foreach (int w in Winners(t)) t.AddScore(w, Stakes(t));
        t.Stage = DealStage;
        t.Turn = NextDealer(t);
    }

    /// <summary>The side that won the deal; level points go to whoever took the last trick. Of three players, two who are level both win, and three nobody.</summary>
    private static List<int> Winners(CardTable t)
    {
        int best = Enumerable.Range(0, Sides(t)).Max(s => Points(t, s));
        var top = Enumerable.Range(0, Sides(t)).Where(s => Points(t, s) == best).ToList();
        return top.Count == 3 ? [] : Sides(t) == 2 && top.Count == 2 ? [Side(t, Taker(t))] : top;
    }
    private static int Stakes(CardTable t) => Winners(t) is not [var one] ? 1 : Rivals(t, one).All(s => Tricks(t, s) == 0) ? 3 : Rivals(t, one).All(s => Points(t, s) == 0) ? 2 : 1;

    protected override int Winner(CardTable t)
    {
        int best = Enumerable.Range(0, Sides(t)).Max(t.Score);
        var top = Enumerable.Range(0, Sides(t)).Where(s => t.Score(s) == best).ToList();
        return best >= Target(t) && top.Count == 1 ? top[0] : -1;
    }

    protected override (int Card, int Cell)? PlayedTo(CardTable t, int code) =>
        code == Stop || t.Stage == CallStage ? null : (code, CardTable.TableCell(4 * (Finished(t) ? 0 : Deciding(t) ? Round(t) + 1 : Round(t)) + t.Turn));

    // ── The computer ────────────────────────────────────────────────

    protected override double Value(CardTable t, int seat)
    {
        int side = Side(t, seat), mine = Points(t, side), theirs = Rivals(t, side).Max(s => Points(t, s));
        return Math.Sign(mine - theirs) * 40 + (mine - theirs) * 0.5 + (Rivals(t, side).All(s => Tricks(t, s) == 0) ? 20 : Tricks(t, side) == 0 ? -20 : 0);
    }

    private static double Cost(CardTable t, int card) => Card.Rank(card) switch { 7 => 9, 8 when WildEights(t) => 10, 1 or 10 => 7, var r => r * 0.05 };

    protected override int Policy(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        var hand = t.Hands[t.Turn];
        if (t.Stage == CallStage) return CallPolicy(t);
        moves = Heeding(t, moves);
        if (moves.Count == 1) return moves[0];
        if (Finished(t)) return moves.MinBy(c => Cost(t, c) - (hand.Count(x => Card.Rank(x) == Card.Rank(c)) - 1) * 2.5);
        bool ours = Side(t, Taker(t)) == Side(t, t.Turn);
        int worth = OnTable(t), place = t.TrickCount % t.Players;
        var match = moves.Where(c => c != Stop && Takes(t, c)).ToList();
        if (Deciding(t))
        {
            if (ours || match.Count == 0 || worth < 10) return Stop;
            int go = match.MinBy(c => Cost(t, c));
            return worth >= 20 || Card.Rank(go) != 7 ? go : Stop;
        }
        bool last = place == t.Players - 1 || Heard(t) == Grease;
        if (Heard(t) == Beat && match.Count > 0 && !ours) return match.MinBy(c => Cost(t, c));
        if (Heard(t) == Grease && moves.All(c => Worth(c) > 0)) return moves.MinBy(c => Cost(t, c));
        if (ours)
        {
            // Grease it when nobody is likely to take it back.
            var grease = moves.Where(c => Worth(c) > 0 && !Matches(t, c)).ToList();
            return last && grease.Count > 0 ? grease[0] : moves.MinBy(c => Cost(t, c));
        }
        if (match.Count > 0 && worth >= 10) return match.MinBy(c => Cost(t, c));
        if (match.FirstOrDefault(c => Worth(c) > 0, -1) is >= 0 and var ten && last) return ten; // a ten on a ten is a trick of 20
        return moves.MinBy(c => Cost(t, c));
    }

    /// <summary>What is left to choose from after doing as the partner asks, when that is possible.</summary>
    private static IReadOnlyList<int> Heeding(CardTable t, IReadOnlyList<int> moves)
    {
        var asked = moves.Where(c => Heard(t) switch
        {
            Beat => c != Stop && Takes(t, c), DontBeat => c == Stop || !Takes(t, c),
            Grease => c != Stop && Worth(c) > 0, DontGrease => c == Stop || Worth(c) == 0, _ => true,
        }).ToList();
        return asked.Count > 0 ? asked : moves;
    }

    /// <summary>What Medium calls: from its own hand, whether it can take the trick itself later in the round.</summary>
    private static int CallPolicy(CardTable t)
    {
        int partner = (t.Turn + 2) % 4, worth = OnTable(t), place = t.TrickCount % 4;
        bool ours = Side(t, Taker(t)) == Side(t, t.Turn), mineToCome = place == 1;
        bool can = t.Hands[t.Turn].Any(c => Takes(t, c));
        if (place == 0) return ours || worth < 10 ? Quiet : can ? Beat : worth >= 20 ? Beat : Quiet; // the leader is to go on or stop
        if (ours) return place == 3 ? Grease : Quiet;
        if (mineToCome && can) return worth >= 10 ? DontBeat : Quiet;
        return worth >= 10 ? Beat : place == 3 ? DontGrease : Quiet;
    }

    // ── Words ───────────────────────────────────────────────────────

    protected override string Label(CardTable t, int code) => t.Stage == CallStage ? code == Quiet ? "Say nothing" : Capital(CallWords[code - Beat]) + "!" : Side(t, Taker(t)) == Side(t, t.Turn) ? "Take the trick" : "Let the trick go";

    protected override string Tell(CardTable before, CardTable after, int code)
    {
        if (before.Stage == CallStage) return code == Quiet ? "says nothing" : $"calls “{CallWords[code - Beat]}!”";
        string text = code == Stop ? "ends the trick" : $"plays the {Name(code)}";
        if (code == Stop || after.Numbers[FinishedAt] == 1)
        {
            int points = OnTable(after);
            text += $"; {Seat(Taker(after))} takes it{(points > 0 ? $" ({Counted.Of(points, "point")})" : "")}";
        }
        return text;
    }

    protected override string? TableWord(int slot) => slot < 16 ? $"{Seat(slot % 4)}'s place in the trick" : null;

    private static string SideName(CardTable t, int side, Func<int, string> name) => t.Players == 4 ? $"{name(side)} and {name(side + 2)}" : name(side);

    protected override string HandText(CardTable t, Func<int, string> name)
    {
        int all = Sedma(t) ? 90 : 80;
        if (Winners(t) is not [var won]) return Winners(t).Count == 0 ? $"All three took {Counted.Of(Points(t, 0), "point")}: nobody scores." : $"{name(Winners(t)[0])} and {name(Winners(t)[1])} took {Counted.Of(Points(t, Winners(t)[0]), "point")} each of {all}: +1 for both.";
        return $"{SideName(t, won, name)} took {Counted.Of(Points(t, won), "point")} of {all}{(Stakes(t) switch { 3 => " and every trick", 2 => ", all there are", _ => "" })}: +{Stakes(t)}.";
    }

    protected override string ScoreText(CardTable t, Func<int, string> name) => $"{string.Join(", ", Enumerable.Range(0, Sides(t)).Select(s => $"{SideName(t, s, name)} {t.Score(s)}"))}, to {Target(t)}.";

    protected override string Prompt(CardTable t, Func<int, string> name)
    {
        int side = Side(t, t.Turn);
        string start = $"Points this deal: yours {Points(t, side)}, theirs {string.Join(" and ", Rivals(t, side).Select(s => Points(t, s)))}. ", wild = WildEights(t) ? "a 7 or an 8" : "a 7";
        if (t.Stage == CallStage) return start + $"{name((t.Turn + 2) % 4)}, your partner, is about to play. Call something, or say nothing.";
        if (Heard(t) is > 0 and not Quiet) start += $"Your partner calls: “{CallWords[Heard(t) - Beat]}!” You needn't obey. ";
        if (Finished(t)) return start + "Your lead: play any card.";
        string rank = CardWords.Name(Pack.German, t.Table[t.Leader]).Split(' ')[0];
        if (Deciding(t)) return start + $"{name(Taker(t))} is taking the trick. Play another {rank} or {wild} to go on, or end it.";
        return start + $"Any card may be played. {(rank == "7" && !WildEights(t) ? "Only a 7 takes this trick" : $"A {rank} or {wild} takes the trick{(WildEights(t) && Card.Rank(t.Numbers[TakingAt] - 1) == 8 ? ", but a 7 does not beat the 8" : "")}")}.";
    }
}
