using System;
using System.Linq;

namespace BoardGames.App.Core.Services;

/// <summary>
/// A game of Trente et quarante without its cards: counters, bets and whose turn it is. <see cref="TrenteEtQuaranteRules"/>
/// uses it for the real game and the computer to play games out, each with its own way of laying the two rows.
/// The chances are 0 Rouge, 1 Noir, 2 Couleur and 3 Inverse, so that the other one of a pair is <c>c ^ 1</c>.
/// </summary>
public sealed class TrenteTable
{
    public const int Start = 200, Least = 10, Limit = 200, Chances = 4;
    public static readonly int[] Chips = [10, 50, 100];

    /// <summary>What a deal came to: both totals, and whether the very first card, in Black's row, was red.</summary>
    public readonly record struct Coup(int Black, int Red, bool FirstRed)
    {
        public bool Barred => Black == 31 && Red == 31;
        public bool Void => Black == Red;
        public bool Wins(int chance) => !Void && chance switch { 0 => Red < Black, 1 => Black < Red, 2 => FirstRed == Red < Black, _ => FirstRed != Red < Black };
    }

    public int N, Most, Deals, Opener, Turn;
    public bool Answering, Over;
    public int[] Purse = [], Change = [], Chip = [];
    public bool[] Done = [], Insured = [];
    public int[,] Bet = new int[0, 0], Barred = new int[0, 0];

    public static TrenteTable Open(int players, int deals, int opener) => new()
    {
        N = players, Most = deals, Opener = opener, Turn = opener, Purse = [.. Enumerable.Repeat(Start, players)], Change = new int[players], Chip = new int[players],
        Done = new bool[players], Insured = new bool[players], Bet = new int[players, Chances], Barred = new int[players, Chances]
    };

    public TrenteTable Copy() => new()
    {
        N = N, Most = Most, Deals = Deals, Opener = Opener, Turn = Turn, Answering = Answering, Over = Over, Purse = [.. Purse], Change = [.. Change], Chip = [.. Chip], Done = [.. Done], Insured = [.. Insured],
        Bet = (int[,])Bet.Clone(), Barred = (int[,])Barred.Clone()
    };

    private static int Sum(int[,] a, int p) => a[p, 0] + a[p, 1] + a[p, 2] + a[p, 3];
    public int Staked(int p) => Sum(Bet, p);
    public int Held(int p) => Sum(Barred, p);
    /// <summary>Everything a player has, on the cloth or off it.</summary>
    public int Worth(int p) => Purse[p] + Staked(p) + Held(p);

    /// <summary>What it costs to insure every bet of a hundred or more against 31 twice: a counter for each started hundred.</summary>
    public int InsurancePremium(int p) => Enumerable.Range(0, Chances).Sum(c => Bet[p, c] >= 100 ? (Bet[p, c] + 99) / 100 : 0);
    public bool CanInsure(int p) => InsurancePremium(p) is var cost and > 0 && Purse[p] >= cost;

    /// <summary>Pays the premium and stops betting.</summary>
    public void Insure(int p, Func<Coup> lay)
    {
        if (!CanInsure(p)) return;
        Purse[p] -= InsurancePremium(p);
        Insured[p] = true;
        Stop(lay);
    }

    public bool CanBet(int p, int chance, int size) => !Answering && !Over && size <= Purse[p] && Bet[p, chance] + size <= Limit && Bet[p, chance ^ 1] == 0;
    public bool CanStop(int p) => Staked(p) >= Least || Held(p) > 0;

    public void Place(int p, int chance, int size)
    {
        Purse[p] -= size;
        Bet[p, chance] += size;
        Fit(p);
    }

    public void TakeBack(int p)
    {
        Purse[p] += Staked(p);
        for (int c = 0; c < Chances; c++) Bet[p, c] = 0;
    }

    /// <summary>A chip too big for what is left in the purse makes way for the next smaller one.</summary>
    private void Fit(int p) { while (Chip[p] > 0 && Chips[Chip[p]] > Purse[p]) Chip[p]--; }

    /// <summary>The player to act has no more to bet. Once nobody has, <paramref name="lay"/> lays the cards.</summary>
    public void Stop(Func<Coup> lay) { Done[Turn] = true; GoOn(lay); }

    /// <summary>After 31 twice: half of the barred bets back now, or all of them wait for the next deal.</summary>
    public void Answer(bool divide, Func<Coup> lay)
    {
        if (divide) Divide(Turn);
        Done[Turn] = true;
        GoOn(lay);
    }

    private void Divide(int p)
    {
        Purse[p] += Held(p) / 2;
        for (int c = 0; c < Chances; c++) Barred[p, c] = 0;
    }

    private void GoOn(Func<Coup> lay)
    {
        while (!Over)
        {
            for (int k = 0; k < N; k++)
            {
                int p = (Opener + k) % N;
                if (!Done[p] && (Answering ? Held(p) > 0 : Purse[p] >= Least)) { Turn = p; Fit(p); return; }
            }
            if (Answering) NextDeal(); else Settle(lay());
        }
    }

    private void Settle(Coup coup)
    {
        Deals++;
        for (int p = 0; p < N; p++)
        {
            int before = Worth(p) + (Insured[p] ? InsurancePremium(p) : 0);
            for (int c = 0; c < Chances; c++)
            {
                if (coup.Barred && !(Insured[p] && Bet[p, c] >= 100)) Barred[p, c] += Bet[p, c];
                else if (coup.Void) Purse[p] += Bet[p, c];
                else
                {
                    if (coup.Wins(c)) Purse[p] += 2 * Bet[p, c] + Barred[p, c]; // a barred bet is only set free
                    Barred[p, c] = 0;
                }
                Bet[p, c] = 0;
            }
            Change[p] = Worth(p) - before;
        }
        Array.Clear(Done);
        Array.Clear(Insured);
        if (coup.Barred && Deals < Most && Enumerable.Range(0, N).Any(p => Held(p) > 0)) Answering = true;
        else NextDeal();
    }

    private void NextDeal()
    {
        Answering = false;
        Array.Clear(Done);
        Opener = (Opener + 1) % N;
        if (Deals < Most && Enumerable.Range(0, N).Count(p => Purse[p] >= Least || Held(p) > 0) > 1) return;
        for (int p = 0; p < N; p++) Divide(p);
        Over = true;
    }
}
