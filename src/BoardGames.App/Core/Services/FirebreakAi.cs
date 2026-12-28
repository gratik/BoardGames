using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

public sealed partial class FirebreakRules
{
    // Only towns, open hands and public counters. Never simulate a draw.
    protected override int Choose(Board b, Player p, Difficulty difficulty)
    {
        var buttons = Buttons(b, p).ToList();
        int Click(GameAction a) => Encode(a.From, a.To);
        if (buttons.FirstOrDefault(a => a.From >= PlanSet || a.From == Cancel) is { } plan) return Click(plan);
        int here = At(b, p);
        bool hard = difficulty == Difficulty.Hard;
        var crew = Everyone(b);
        var hands = crew.ToDictionary(q => q, q => Cards(b, q).Where(c => c < 48).ToArray());
        int Count(Player q, int r) => hands[q].Count(c => Region(c) == r);
        int Value(Player q, int r) => Count(q, r) * 10 - Need(b, q) * 5 - hands[q].Length;
        Player Collector(int r) => crew.MaxBy(q => Value(q, r));
        bool Ready(Player q) => Enumerable.Range(0, 4).Any(r => !Planned(b, r) && Count(q, r) >= Need(b, q));
        // Keep stations that save the most travel, especially for a crew
        // member who can already make a plan.
        int[] towns = Enumerable.Range(0, 48).ToArray();
        int Cost(GameAction move)
        {
            int source = Source(move.To), target = Target(move.To);
            var remaining = towns.Where(i => i != source && Base(b, i)).Append(target).ToArray();
            int Extra(int i) => Math.Max(0, remaining.Min(j => Distance(i, j)) - Distance(i, source));
            return towns.Sum(Extra) + crew.Sum(q => Extra(At(b, q)) * (Ready(q) ? 1000 : 20));
        }
        int StationClick(GameAction move) => move.To < Relocate ? Click(move) :
            Click(buttons.Where(a => a.From == move.From && a.To >= Relocate && Target(a.To) == Target(move.To)).MinBy(Cost)!);
        int hot = towns.Count(i => Fire(b, i) == 3);
        int Priority(GameAction a)
        {
            int i = Target(a.To);
            return EventCard(a.To) switch
            {
                48 => Fire(b,i) == 3 ? 30 : 0,
                49 => hot > 0 ? Fire(b,i) + Roads(i).Sum(j => Fire(b,j)) : 0,
                50 => b.GetCount(Actions) == 0 ? 1 : 0,
                51 => crew.Any(q => Ready(q) && At(b,q) == i) ? 20 : 0,
                _ => hot >= 2 ? 40 : 0
            };
        }
        if (buttons.Where(a => EventHolder(b,a.From,a.To) == p).MaxBy(Priority) is { } play && Priority(play) > 0)
            return StationClick(play);
        if (Cards(b, p).Length > 7)
            return Click(buttons.Where(a => a.From == Drop).MinBy(a =>
                a.To >= 48 ? 5 : Planned(b, Region(a.To)) ? -1 :
                Count(p, Region(a.To)) + (Collector(Region(a.To)) == p ? 6 : 0))!);
        if (buttons.FirstOrDefault(a => a.From is Draw or Burn) is { } draw) return Click(draw);
        bool ready = Ready(p);
        if (ready && buttons.FirstOrDefault(a => a.From == Build && (Job(b,p) == Works ||
            Planned(b, Region(here)) || Count(p, Region(here)) != Need(b,p))) is { } build) return StationClick(build);

        int Gain(Player giver, Player receiver, int c)
        {
            int r = Region(c);
            if (Planned(b, r) || Count(giver,r) >= Need(b,giver) || Count(receiver,r) >= Need(b,receiver)) return 0;
            if (Count(receiver,r) == Need(b,receiver) - 1) return 100;
            if (Collector(r) != receiver || hands[receiver].Length >= 7) return 0;
            return 5 + Count(receiver,r);
        }
        int Benefit(GameAction a) => a.From >= Take ? Gain((Player)(a.From - Take), p, a.To)
            : Gain(p, (Player)(a.From - Give), a.To);
        var share = buttons.Where(a => a.From is > Give and < PlanSet).MaxBy(Benefit);
        if (share != null && Benefit(share) >= (hard ? 5 : 6)) return Click(share);

        var moves = new List<(int From, int To)>();
        AddMoves(b, p, moves);
        moves.RemoveAll(m => m.To % Size >= 8);
        if (difficulty == Difficulty.Easy && Random.Next(3) == 0)
            return Encode(-1, moves[Random.Next(moves.Count)].To);
        int Risk(int i) => Fire(b, i) * 5 + (Fire(b,i) == 3 ? 10 + Roads(i).Sum(j => Fire(b,j)) : 0);
        int target = towns.Where(i => Base(b, i)).MinBy(i => Distance(i, here));
        if (!ready)
        {
            var goals = towns.Select(Risk).ToArray();
            if (hard && hot < 4)
            {
                foreach (var q in crew.Where(q => q != p))
                {
                    bool link = Job(b,p) == Link || Job(b,q) == Link;
                    foreach (int c in hands[p].Concat(hands[q]))
                    {
                        int gain = b[Hand+c] == p ? Gain(p,q,c) : Gain(q,p,c);
                        if (gain == 0) continue;
                        int meet = link ? At(b,q) : c;
                        if (!link && Distance(At(b,q), c) > 2) continue;
                        if (meet != here)
                            goals[meet] = Math.Max(goals[meet], gain == 100 ? 42 : 6 + gain);
                    }
                }
            }
            target = towns.MaxBy(i => goals[i] - Distance(i, here) * 4);
            if (Fire(b, here) > 0 && (target == here || Fire(b,here) == 3))
                return Encode(Douse, here);
        }
        if (target == here) return Encode(End, 0);
        var step = moves.MinBy(m => Distance(Array.IndexOf(Towns, m.To), target));
        if (hard && buttons.FirstOrDefault(a => (a.From == Shuttle || a.From == Direct && Planned(b, Region(a.To)))
            && Distance(a.To, target) < Distance(Array.IndexOf(Towns, step.To), target)) is { } jump) return Click(jump);
        return Encode(-1, step.To);
    }
}
