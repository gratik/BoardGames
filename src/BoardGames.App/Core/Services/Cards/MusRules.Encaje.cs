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
    private const int FirstEncaje = 12;
    private static bool Encaje(CardTable t) => t.Variant >= FirstEncaje;
    private static bool FiveCards(CardTable t) => t.Variant is 13 or 15;

    // A session goes on until somebody has lost five games. The place that keeps who was out first
    // also keeps the losses, a digit for each seat.
    internal const int SessionLosses = 5;
    private static bool Session(CardTable t) => t.Variant >= 14;
    private static readonly int[] LossDigits = [10, 100, 1_000, 10_000, 100_000];
    internal static int Losses(CardTable t, int seat) => t.Score(FirstOutScore) / LossDigits[seat] % 10;
    private static int FirstOut(CardTable t) => t.Score(FirstOutScore) % 10;
    private static bool GameOver(CardTable t) => t.HandNo > 0 && int.IsPow2(Living(t));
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

    /// <summary>The first one out, or in a session the one with the fewest losses; everyone but the loser is credited.</summary>
    private static int EncajeWinner(CardTable t) => LoserOf(t) < 0 ? -1 : !Session(t) ? FirstOut(t) - 1
        : Enumerable.Range(0, t.Players).MinBy(s => Losses(t, s));

    /// <summary>Who has lost the game, or the session, or −1.</summary>
    private static int LoserOf(CardTable t) => Session(t)
        ? Enumerable.Range(0, t.Players).FirstOrDefault(s => Losses(t, s) == SessionLosses, -1)
        : GameOver(t) ? After(t, t.Dealer, Living(t)) : -1;

    public static Player EncajeLoser(Board board)
    {
        if (board.Variant < FirstEncaje) return Player.None;
        var t = CardTable.Load(board);
        return t.Stage == DealStage ? (Player)(LoserOf(t) + 1) : Player.None;
    }

    public override string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (board.Variant < FirstEncaje) return base.DescribeResult(board, name);
        if (CheckResult(board) == GameResult.InProgress) return null;
        var t = CardTable.Load(board);
        int loser = LoserOf(t);
        string N(int seat) => name((Player)(seat + 1));
        if (Session(t)) return $"{N(loser)} has lost {SessionLosses} games and loses the session. {LossesText(t, N)}".Trim();
        return $"{name((Player)(loser + 1))} loses with {Count(t.Score(loser), "stone")}.";
    }

    private static void DealEncaje(CardTable t, Random rng)
    {
        if (t.HandNo == 1 || Session(t) && GameOver(t)) // a new game
        {
            for (int s = 0; s < t.Players; s++) t.SetScore(s, 15);
            t.AddScore(FirstOutScore, -FirstOut(t));
        }
        t.SitOut(Enumerable.Range(0, t.Players).Where(s => t.Score(s) == 0));
        t.Stock.AddRange(Shuffle(Deck, rng));
        t.Numbers[Seed] = rng.Next(1_000_000);
        int seat = Mano(t);
        for (int i = 0; i < (FiveCards(t) ? 5 : 4) * t.TrickSize; i++)
        {
            t.Hands[seat].AddRange(Take(t.Stock, 1));
            seat = t.Next(seat);
        }
        t.Turn = Mano(t);
        t.Stage = FiveCards(t) ? Discard : Ask;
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
        if (t.Stage == Discard && FiveCards(t)) return [Draw + 1, Draw + 2, Draw + 4, Draw + 8, Draw + 16];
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
                if (FiveCards(t)) t.Hands[s].RemoveAt(BitOperations.TrailingZeroCount(code - Draw));
                else Replace(t, s, code - Draw);
                if (t.Turn != Mano(t)) return;
                if (!FiveCards(t)) { t.Stage = Ask; return; }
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
        if (outMask != 0 && FirstOut(t) == 0)
            t.AddScore(FirstOutScore, After(t, t.Dealer, outMask) + 1);
        // After a game of a session everyone is back in, so the next player on the right deals.
        bool next = Session(t) && GameOver(t);
        if (next) t.AddScore(FirstOutScore, LossDigits[After(t, t.Dealer, Living(t))]);
        t.SitOut(Enumerable.Range(0, t.Players).Where(s => !next && t.Score(s) == 0));
        t.Turn = t.Next(t.Dealer);
    }

    private static string LossesText(CardTable t, Func<int, string> name) => !Session(t) ? "" :
        $"Games lost: {string.Join(", ", Enumerable.Range(0, t.Players).Select(s => $"{name(s)} {Losses(t, s)}"))}. ";

    private static string EncajeSummary(CardTable t, Func<int, string> name) =>
        Session(t) && GameOver(t) ? $"{name(After(t, t.Dealer, Living(t)))} loses this game. {LossesText(t, name)}" :
        string.Join(" · ", Enumerable.Range(0, t.Players).Select(s => $"{name(s)} {Count(t.Score(s), "stone")}"));
}
