using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

public sealed partial class MusRules
{
    // Encaje has its own layout in the game-specific part of CardTable.
    // A contest keeps its entrants and pot until all four contests are over.
    private const int Entrants = 60, Pots = 65, Waiting = 70, PriorBettor = 71, FirstOutScore = 5;
    private static bool Encaje(CardTable t) => t.Variant is 12 or 13;
    private static int Pot(CardTable t) => t.Numbers[Pots] + t.Numbers[Pots + 1] + t.Numbers[Pots + 2]
        + t.Numbers[Pots + 3] + t.Numbers[Pots + 4];
    private static int Living(CardTable t)
    {
        int mask = 0;
        for (int s = 0; s < t.Players; s++)
            if (t.Score(s) > 0) mask |= 1 << s;
        return mask;
    }

    private static int After(CardTable t, int seat, int mask)
    {
        for (int i = 0; i < t.Players; i++)
        {
            seat = (seat + 1) % t.Players;
            if ((mask & (1 << seat)) != 0) return seat;
        }
        throw new InvalidOperationException("No player can answer.");
    }

    private static int EncajeWinner(CardTable t) => t.HandNo == 0 || !int.IsPow2(Living(t))
        ? -1 : t.Score(FirstOutScore) - 1;

    public static Player EncajeLoser(Board board)
    {
        if (board.Variant is not (12 or 13)) return Player.None;
        var t = CardTable.Load(board);
        return t.Stage == DealStage && EncajeWinner(t) >= 0
            ? (Player)(After(t, t.Dealer, Living(t)) + 1) : Player.None;
    }

    public override string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (board.Variant < 12) return base.DescribeResult(board, name);
        if (CheckResult(board) == GameResult.InProgress) return null;
        var t = CardTable.Load(board);
        int loser = After(t, t.Dealer, Living(t));
        return $"{name((Player)(loser + 1))} loses with {Count(t.Score(loser), "stone")}.";
    }

    private static void DealEncaje(CardTable t, Random rng)
    {
        if (t.HandNo == 1)
            for (int s = 0; s < t.Players; s++) t.SetScore(s, 15);
        t.SitOut(Enumerable.Range(0, t.Players).Where(s => t.Score(s) == 0));
        t.Stock.AddRange(Shuffle(Deck, rng));
        t.Numbers[Seed] = rng.Next(1_000_000);
        int seat = Mano(t);
        for (int i = 0; i < (t.Variant == 13 ? 5 : 4) * t.TrickSize; i++)
        {
            t.Hands[seat].AddRange(Take(t.Stock, 1));
            seat = t.Next(seat);
        }
        t.Turn = Mano(t);
        t.Stage = t.Variant == 13 ? Discard : Ask;
        StonePlates(t);
    }

    private static void StonePlates(CardTable t)
    {
        for (int s = 0; s < t.Players; s++)
        {
            string call = t.Score(s) == 0 ? "out" : "";
            if (call == "" && Round(t) is Lance.Pares or Lance.Juego &&
                (t.Stage == Betting || t.Stage == Declare && (t.Numbers[Waiting] & (1 << s)) == 0))
                call = (t.Numbers[Round(t) == Lance.Pares ? Pairs : Games] & (1 << s)) != 0 ? "yes" : "no";
            if (call != "no" && t.Score(s) > 0 && t.Stage == Betting && (t.Numbers[Entrants + (int)Round(t)] & (1 << s)) == 0)
                call = "fold";
            t.Plates[s] = CardWords.Plate(call, t.Score(s));
        }
        t.Plates[5] = CardWords.Plate("pot", Pot(t));
    }

    private static IReadOnlyList<int> EncajeMoves(CardTable t)
    {
        if (t.Stage == Discard && t.Variant == 13) return [Draw + 1, Draw + 2, Draw + 4, Draw + 8, Draw + 16];
        if (t.Stage != Betting) return OrdinaryMoves(t);
        List<int> moves = CurrentBet(t) == 0 ? [Pass] : [Fold, See];
        if (Maximum(t) >= 2) moves.Add(Two);
        if (Maximum(t) >= 5) moves.Add(Five);
        return moves;
    }

    private static void PlayEncaje(CardTable t, int code)
    {
        int s = t.Turn;
        if (t.Stage is Ask or Discard)
        {
            t.Turn = t.Next(s);
            if (code == Mus)
            {
                if (t.Turn == Mano(t)) t.Stage = Discard;
                return;
            }
            if (code != Cut)
            {
                if (t.Variant == 13) t.Hands[s].RemoveAt(BitOperations.TrailingZeroCount(code - Draw));
                else Replace(t, s, code - Draw);
                if (t.Turn != Mano(t)) return;
                if (t.Variant == 12) { t.Stage = Ask; return; }
            }
            BeginContest(t, Lance.Grande);
        }
        else Answer(t, s, code);
        StonePlates(t);
    }

    private static void BeginContest(CardTable t, Lance round)
    {
        int mask = Living(t);
        if (mask == 0 || int.IsPow2(mask))
        {
            SettlePots(t);
            return;
        }
        Start(t, round);
        t.Numbers[Waiting] = t.Numbers[Entrants + (int)round] = mask;
        t.Turn = After(t, t.Dealer, mask);
    }

    private static void Answer(CardTable t, int s, int code)
    {
        var n = t.Numbers;
        int r = n[RoundAt], bit = 1 << s;
        ref int active = ref n[Entrants + r];
        ref int waiting = ref n[Waiting];
        waiting &= ~bit;
        switch (code)
        {
            case Yes or No:
                if (code == Yes) n[Round(t) == Lance.Pares ? Pairs : Games] |= bit;
                else active &= ~bit;
                if (waiting == 0)
                {
                    if (active == 0) { BeginContest(t, Round(t) + 1); return; }
                    t.Stage = Betting;
                    if (!int.IsPow2(active)) waiting = active;
                }
                break;
            case Fold:
                active &= ~bit;
                break;
            case Pass or See:
                break;
            default:
                n[PriorBettor] = n[Bettor];
                n[Bettor] = s;
                n[Previous] = n[Stake];
                n[Stake] += Amount(code);
                waiting = active & ~bit;
                break;
        }
        if (waiting != 0) { t.Turn = After(t, s, waiting); return; }

        if (n[Stake] > 0)
        {
            if (int.IsPow2(active))
            {
                int amount = Math.Max(1, n[Previous]);
                t.AddScore(n[Bettor], -amount);
                if (n[Previous] > 0) t.AddScore(n[PriorBettor], amount);
                n[Folded + r] = n[Bettor] + 1;
                n[Paid + r] = amount;
            }
            else
            {
                n[Accepted + r] = n[Stake];
                for (int i = 0; i < t.Players; i++)
                {
                    if ((active & (1 << i)) == 0) continue;
                    int amount = Math.Min(n[Stake], t.Score(i));
                    t.AddScore(i, -amount);
                    n[Pots + r] += amount;
                }
            }
        }
        if (Round(t) >= Lance.Juego) SettlePots(t);
        else BeginContest(t, Round(t) + 1);
    }

    private static void SettlePots(CardTable t)
    {
        var n = t.Numbers;
        t.Stage = DealStage;
        t.Open = (1 << t.Players) - 1;
        for (int r = 0; r <= n[RoundAt]; r++)
        {
            int mask = n[Entrants + r];
            if (mask == 0) continue;
            int best = -1, worst = -1, high = -1, low = int.MaxValue;
            var round = (Lance)r;
            for (int i = 1; i <= t.Players; i++)
            {
                int seat = (t.Dealer + i) % t.Players;
                if ((mask & (1 << seat)) == 0) continue;
                int key = Holding(t, seat).Key(round);
                if (key > high) { high = key; best = seat; }
                if (key <= low) { low = key; worst = seat; }
            }
            int pot = n[Pots + r];
            int bonus = round switch
            {
                Lance.Grande or Lance.Chica => pot == 0 && n[Folded + r] == 0 ? 1 : 0,
                Lance.Punto => 1,
                _ => Holding(t, best).Bonus(round)
            };
            int paid = Math.Min(t.Score(best), bonus);
            t.AddScore(best, -paid);
            if (pot > 0) t.AddScore(worst, pot + paid);
            n[Pots + r] = 0;
            n[Won + r] = best + 1;
            n[Paid + r] += paid;
        }
        // If everyone went out together the last seat in mano order keeps one.
        if (Living(t) == 0) t.SetScore(t.Dealer, 1);
        int outMask = ((1 << t.Players) - 1) & ~Living(t);
        if (outMask != 0 && t.Score(FirstOutScore) == 0)
            t.SetScore(FirstOutScore, After(t, t.Dealer, outMask) + 1);
        t.SitOut(Enumerable.Range(0, t.Players).Where(s => t.Score(s) == 0));
        t.Turn = t.Next(t.Dealer);
    }

    private static string EncajeSummary(CardTable t, Func<int, string> name) =>
        string.Join(" · ", Enumerable.Range(0, t.Players).Select(s => $"{name(s)} {Count(t.Score(s), "stone")}"));
}
