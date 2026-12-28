using System;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

public sealed partial class MusRules
{
    public const int Signal = PartnerSignals.Code;
    private const int Enabled = 28, Messages = 58, SignalSeed = 59;
    private enum Sign { None, FourKings, FourAces, Duples, Medias, ThirtyOne, Kings, Aces, Bad }
    private static bool Signals(CardTable t) => t.Variant is 10 or 11;
    private static int Message(CardTable t, int seat) => PartnerSignals.Message(t.Numbers[Messages], seat);
    private static bool CanSignal(CardTable t) => !PendingSee(t) && Signals(t) && t.Numbers[Enabled] != 0
        && t.Stage is Ask or Declare or Betting && Message(t, t.Turn) == 0;

    private static Sign Fact(Hand h) => h.Pair switch
    {
        768 + 17 * 13 => Sign.FourKings,
        768 + 17 => Sign.FourAces,
        >= 768 => Sign.Duples,
        >= 512 => Sign.Medias,
        _ when h.Total == 31 => Sign.ThirtyOne,
        269 => Sign.Kings,
        257 => Sign.Aces,
        _ => Sign.Bad
    };

    private static string Word(Sign sign) => sign switch
    {
        Sign.FourKings => "4 kings", Sign.FourAces => "4 aces", Sign.Duples => "Duples",
        Sign.Medias => "Medias", Sign.ThirtyOne => "31", Sign.Kings => "2 kings",
        Sign.Aces => "2 aces", Sign.Bad => "Bad", _ => ""
    };

    private static void Send(CardTable t, int seat) =>
        PartnerSignals.Send(t.Numbers, Messages, SignalSeed, seat, (int)Fact(Holding(t, seat)));
    private static Sign Heard(CardTable t, int sender, int viewer) => (Sign)PartnerSignals.Heard(t.Numbers[Messages], sender, viewer);
    private static string SignalNotation(CardTable t, int sender) =>
        PartnerSignals.Notation(t.Numbers[Messages], sender, s => Word((Sign)s));

    internal static string[]? SignalPlates(Board board, GameMode mode, Player current, Player human)
    {
        if (board.Variant is not (10 or 11) || CardTable.BetweenHands(board)) return null;
        var t = CardTable.Load(board);
        return PartnerSignals.Plates(t.Numbers[Messages], t.Players, mode, current, human, s => Word((Sign)s));
    }
}
