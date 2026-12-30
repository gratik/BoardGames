using BoardGames.App.Core.Models;
using BoardGames.App.Core.Words;

namespace BoardGames.App.Core.Services;

public sealed partial class OrchardEchoRules
{
    // Broader associations for linking different categories. Keep the old vocabulary
    // and its iteration order unchanged for the four-player computer.
    private static readonly Dictionary<string,string> Themes = new()
    {
        ["food"]="bakery dairy fruit garden kitchen meal",
        ["picnic"]="meal fruit garden beach camp dairy bakery",
        ["holiday"]="beach nautical ocean flight rail camp country",
        ["wildlife"]="ocean pond insect safari bird forest",
        ["creature"]="insect farm pet safari bird ocean",
        ["plants"]="garden fruit forest flowers pond farm",
        ["outdoors"]="country weather camp forest beach farm sport",
        ["home"]="house furniture kitchen meal pet garden",
        ["craft"]="tools sewing art wood paper",
        ["classroom"]="school art music chess sport",
        ["entertainment"]="theatre music magic sport chess party",
        ["celebration"]="party music meal flowers bakery",
        ["journey"]="road rail flight nautical country",
        ["adventure"]="treasure magic space camp nautical",
        ["costume"]="winter sewing theatre magic party",
        ["health"]="body face sport dairy fruit",
        ["business"]="money post office rail road",
        ["shopping"]="money fashion furniture tools treasure",
        ["story"]="magic treasure forest space royal",
        ["science"]="space weather body insect flight",
        ["colour"]="art flowers fruit bird",
        ["building"]="house tools furniture road",
        ["summer"]="beach sport flowers insect camp",
        ["cold"]="winter weather dairy space",
        ["farmhouse"]="farm house kitchen garden pet",
        ["water"]="pond ocean beach nautical weather",
        ["travel"]="road rail flight nautical camp",
        // The first 30 themes are available to Medium. Hard also links individual words below.
        ["christmas"]="snow tree gift ribbon candle star bell cake winter",
        ["round"]="ball moon coin clock wheel ring plate orange sun",
        ["yellow"]="lemon sun cheese butter bee gold chick",
        ["white"]="snow milk cream cloud sheep swan tooth dove chalk",
        ["red"]="rose cherry robin poppy fire heart tomato",
        ["sharp"]="knife nail saw pin needle tooth horn claw",
        ["paper"]="school post money map book ticket card label",
        ["wooden"]="forest furniture pencil door boat deck bat guitar",
        ["glass"]="bottle window lamp cup mirror light eye",
        ["soft"]="pillow fur wool blanket rabbit kitten cloud",
        ["sweet"]="fruit cake muffin honey tart pie dairy",
        ["breakfast"]="bakery milk butter egg juice tea coffee",
        ["hot"]="sun fire kettle soup tea coffee summer",
        ["flying"]="bird flight insect fairy dragon rocket",
        ["swimming"]="ocean pond beach seal duck goose",
        ["noisy"]="music thunder storm train dog engine party",
        ["bright"]="sun moon star light lamp fire torch candle",
        ["dark"]="night cave tunnel ghost crow shadow",
        ["fast"]="car train plane jet rocket tiger horse",
        ["green"]="forest garden frog grass lime pea leaf",
        ["pair"]="shoe sock glove boot eye ear hand arm leg foot",
        ["royalty"]="royal crown castle treasure theatre",
        ["pirate"]="nautical treasure map chest parrot island",
        ["circus"]="clown lion tiger stage trick horse ball tent",
        ["safety"]="guard lock safe key door gate helmet",
        ["rainbow"]="colour rain sky sun flowers paint",
        ["writing"]="school pen letter note card ink label",
        ["plastic"]="bottle bag toy ball cup box card tape",
        ["silver"]="metal moon spoon coin chain key watch",
        ["market"]="farm fruit garden money fish bread",
        ["medical"]="body face needle pill blood doctor",
        ["birthday"]="party cake candle card balloon gift",
        ["bedtime"]="sleep moon star story night book lamp",
        ["cinema"]="film actor ticket play scene light star",
        ["castle"]="magic royal gate wall crown knight",
        ["circle"]="round ring wheel coin ball clock sun",
        ["sailing"]="nautical wind wave sea lake river",
        ["tail"]="pet safari horse cow mouse bird comet",
        ["black"]="crow coal night ink chess cat",
        ["exercise"]="sport body hiking bike dance",
        ["seaside"]="beach ocean nautical ice cream",
        ["fire"]="dragon match candle camp heat smoke",
        ["fabric"]="sewing winter blanket pillow tent sail",
        ["electric"]="light lamp train guitar drill clock",
        ["fishing"]="fish net river lake boat pond ocean",
        ["golden"]="treasure sun crown coin honey wheat",
        ["trees"]="forest fruit bird nest leaf wood",
        ["leather"]="boot belt glove ball bag seat",
        ["frozen"]="winter snow ice cream cold fridge",
        ["country"]="farm field forest hiking garden"
    };

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string,int[]> PartnerWeights = new();
    private static int[] Weights(string clue) => WordList.Contains(clue)
        ? PartnerWeights.GetOrAdd(clue, CalculateWeights) : CalculateWeights(clue);

    private static int[] CalculateWeights(string c)
    {
        var tags = Themes.GetValueOrDefault(c)?.Split(' ');
        return [.. Words.Select(w => Math.Max(tags!=null && (tags.Contains(w) || tags.Any(Links[w].ContainsKey)) ? 5 : 0,Affinity(w,c)))];
    }

    private static int PartnerChoice(Board view,Player p,Difficulty level)
    {
        var choices = Choices(view,Giving(view,p) ? Other(p) : p).ToArray();
        int Weight(int[] weights,int i) => weights[view.GetCount(i)%1000-1];
        int ColourOf(int i) => view.GetCount(i)/1000%10;
        if (Giving(view,p))
        {
            var candidates = choices.Where(i => ColourOf(i)==1).SelectMany(i => Links[Word(view,i)].Keys)
                .Concat(Themes.Keys.Take(level switch { Difficulty.Easy => 0, Difficulty.Medium => 30, _ => Themes.Count }));
            // A clue the partner already has tells them nothing new, so it's only a last resort.
            var given = History(view).Where(c => c.Picker==Other(p)).Select(c => c.Word).ToHashSet();
            GameAction? action = null;
            int best = int.MinValue;
            foreach (string clue in candidates.Distinct())
            {
                var weights = Weights(clue);
                int danger = choices.Where(i => ColourOf(i)!=1).Select(i => Weight(weights,i)).DefaultIfEmpty().Max();
                if (choices.Any(i => ColourOf(i)==4 && Weight(weights,i)>=Enough)) continue;
                int[] hits = [.. choices.Where(i => ColourOf(i)==1 && Weight(weights,i)>=Enough && Weight(weights,i)>danger)];
                int score = hits.Length*20 + hits.Select(i => Weight(weights,i)).DefaultIfEmpty().Max() - danger - (given.Contains(clue) ? 1000 : 0);
                if (hits.Length==0 || score<=best || !WordList.Contains(clue) || !Allowed(view,clue)) continue;
                action = Clue(clue,hits.Length);
                best = score;
            }
            var a = action ?? Clue(WordList.Words.First(w => Allowed(view,w)),0); // nothing safe to say: zero points at no word
            return Encode(a.From,a.To);
        }

        int target = choices[0], confidence = -1;
        foreach (var c in History(view).Reverse().Where(c => c.Picker==p))
        {
            var weights = Weights(c.Word);
            bool current = !Last(view) && c.Cell==Current(view);
            if (c.Number==0 || view.GetCount(c.Cell+1)/100>=c.Number) continue;
            foreach (int i in choices)
            {
                int score = Weight(weights,i) - (current || level==Difficulty.Hard ? 0 : 1);
                if (score>confidence) (target,confidence)=(i,score);
            }
        }
        if (confidence<Enough)
        {
            if (CanPass(view)) return Encode(HandOver,0);
            if (!Last(view) && view.GetCount(Guesses)>0) return Encode(Stop,0);
            // With no lead, favour a word that is not already fruit on our own side.
            var avoid = History(view).LastOrDefault(c => c.Picker==p && c.Number==0);
            if (confidence<=0)
                target = choices.OrderBy(i => avoid.Word==null ? 0 : Weight(Weights(avoid.Word),i))
                    .ThenBy(i => ColourOf(i)==3 ? 0 : 1).First();
        }
        return Encode(-1,target);
    }
}
