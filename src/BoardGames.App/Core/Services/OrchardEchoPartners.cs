using BoardGames.App.Core.Models;
using BoardGames.App.Core.Words;

namespace BoardGames.App.Core.Services;

public sealed partial class OrchardEchoRules
{
    // The eleven two-cell clue records end at 110. Each pair is X's colour then O's.
    private const int SecondKey = 111, Phase = 136, SoleGuide = 137, Passed = 138;
    private const int PickPhase = 1, LastPhase = 2;
    public const int HandOver = 20001;
    private static readonly int[] Pairs = [11,11,11, 13,13,13,13,13, 31,31,31,31,31, 14,41,44,43,34, 33,33,33,33,33,33,33];

    public static bool Together(Board b) => b.Variant is >= 1 and <= 3 && b.Players == 2;
    public static bool Giving(Board b, Player p) => Together(b) ? b.GetCount(Phase)==0 : Guide(p);
    private static bool Picking(Board b) => b.GetCount(Phase)==PickPhase;
    public static bool Last(Board b) => b.GetCount(Phase)==LastPhase;
    public static int Remaining(Board b) => 8 + b.Variant - TurnCount(b);
    public static int Found(Board b) => Tiles.Count(i => b.GetPiece(i)==PieceType.Queen && b.GetCount(i)/1000%10==1);
    public static Player OnlyGuide(Board b) => (Player)b.GetCount(SoleGuide);
    private static int Side(Board b, Player p, int i) =>
        b.GetCount((p==Player.X ? Key : SecondKey) + i/Size*5 + i%Size);

    // Thousands show the visible colour. Ten-thousands are public leaf bits by picker.
    private static string LeafLabel(int count) => (count/10000) switch
    {
        1 => " (leaf for player 1)", 2 => " (leaf for player 2)", 3 => " (leaf for both)", _ => ""
    };
    private static IEnumerable<int> Choices(Board b, Player p) =>
        Open(b).Where(i => !Together(b) || (b.GetCount(i)/10000 & (int)p)==0);

    private static Board PartnerView(Board b, Board copy, Player viewer)
    {
        if (Guide(viewer) && StageOf(b)==Stage.Playing)
            foreach (int i in Open(b))
                copy.SetCount(i,b.GetCount(i)+1000*Side(b,viewer,i));
        for (int j=0;j<25;j++)
        {
            copy.SetCount(Key+j,0);
            copy.SetCount(SecondKey+j,0);
        }
        return copy;
    }

    // The second cell stores hits in hundreds, recipient in tens and the spoken number in units.
    // The recipient is explicit because a guide can give consecutive clues.
    private static IEnumerable<(int Cell, Player Picker, string Word, int Number)> History(Board b)
    {
        for (int j=Log;j<=Current(b);j+=2)
            yield return (j,(Player)(b.GetCount(j+1)/10%10),OrchardClues.At(b.GetCount(j)),b.GetCount(j+1)%10);
    }

    public static IEnumerable<string> CluesFor(Board b, Player p) =>
        History(b).Where(c => c.Picker==p).Select(c => $"{c.Word} {c.Number}");

    private static bool CanPass(Board b) => Last(b) && OnlyGuide(b)==Player.None && b.GetCount(Passed)==0;
    private static IEnumerable<GameAction> PartnerButtons(Board b) =>
        CanPass(b) ? [new("Hand over",HandOver,0)] :
        Picking(b) && b.GetCount(Guesses)>0 ? [new("Stop",Stop,0)] : [];

    private static void PartnerMove(Board b,int from,int to,Player p)
    {
        Player other = Other(p);
        if (Giving(b,p))
        {
            b.SetCount(Turns,TurnCount(b)+1);
            b.SetCount(Current(b),Id(from,to));
            b.SetCount(Current(b)+1,10*(int)other+to%11);
            b.SetCount(Number,to%11);
            b.SetCount(Guesses,0);
            b.SetCount(Phase,PickPhase);
            SetTurn(b,other);
            return;
        }
        if (from==HandOver)
        {
            b.SetCount(Passed,1);
            SetTurn(b,other);
            return;
        }
        if (from!=Stop)
        {
            int k = Side(b,other,to);
            if (k==3) b.SetCount(to,b.GetCount(to)+10000*(int)p);
            else Set(b,to,Player.None,PieceType.Queen,b.GetCount(to)%1000+1000*k);
            if (k==4 || Last(b) && k==3 || Found(b)==15)
            {
                Finish(b);
                return;
            }
            if (k==1)
            {
                // Credit a public hit to the best matching unfinished clue for this picker.
                var match = History(b).Reverse().Where(c => c.Picker==p && b.GetCount(c.Cell+1)/100<c.Number)
                    .OrderByDescending(c => Weights(c.Word)[b.GetCount(to)%1000-1]).FirstOrDefault();
                if (match.Cell!=0) b.SetCount(match.Cell+1,b.GetCount(match.Cell+1)+100);
                b.SetCount(Guesses,b.GetCount(Guesses)+1);
                if (!Open(b).Any(i => Side(b,other,i)==1)) b.SetCount(SoleGuide,(int)p);
                else if (!Open(b).Any(i => Side(b,p,i)==1)) b.SetCount(SoleGuide,(int)other);
                if (!Last(b) && OnlyGuide(b)!=p) return;
            }
        }
        Player guide = OnlyGuide(b)==Player.None ? p : OnlyGuide(b);
        b.SetCount(Passed,0);
        b.SetCount(Phase,Remaining(b)==0 ? LastPhase : 0);
        SetTurn(b,Last(b) ? Other(guide) : guide);
    }

    internal static void Timeout(Board b)
    {
        b.SetCount(Winner,1);
        Finish(b);
    }

    private static string PartnerResult(Board b) => Found(b)==15 ? "You found all 15 words together." :
        b.GetCount(Winner)==1 ? "Out of time" :
        Tiles.Any(i => b.GetCount(i)/1000%10==4) ? "You picked frost." : "You picked a leaf on the last picks.";

    private static string PartnerHint(Board b,Player p,Func<Player,string> name) =>
        Last(b) ? $"{name(p)} must pick fruit.{(CanPass(b) ? " You can hand over once." : "")}" :
        Giving(b,p) ? $"{name(p)} gives one word and a number from 0 to 9." :
        $"{name(p)} picks for {ClueInPlay(b)} {b.GetCount(Number)}." +
        (b.GetCount(Guesses)>0 ? " Pick again or stop." : " Pick at least once.");

    private static string PartnerDescription(Board b,int from,int to,Player p) => from switch
    {
        HandOver => "Handed over",
        Stop => "Stopped",
        FirebreakRules.TimeoutMove / 10000 - 1 => "Out of time",
        -1 => $"{Word(b,to)} · " + (b.GetPiece(to)==PieceType.Queen ? Mark(b.GetCount(to)/1000) : $"Leaf for player {(int)p}"),
        _ => $"{OrchardClues.At(Id(from,to))} {to%11}"
    };
}
