using System;
using System.Linq;
using System.Threading.Tasks;
using BoardGames.App.Components.Game.Rendering;
using BoardGames.App.Core.Words;
using Microsoft.Extensions.Logging.Abstractions;
using R = BoardGames.App.Core.Services.OrchardEchoRules;

namespace BoardGames.Tests.Core;

public class OrchardEchoTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private readonly R rules = new(new Random(7));
    private static readonly BoardConfiguration Config = new(R.Size,R.Size) { Players = 4 };
    private Board Deal(int seed = 7)
    {
        var b = new Board(Config);
        rules.InitializeBoard(b);
        rules.ExecuteMove(b,R.DealFrom+seed,b.CellCount-1,Player.X);
        return b;
    }

    private static int Colour(Board b,int i) => b.GetCount(60+i/R.Size*5+i%R.Size);
    private static int[] Of(Board b,int k) => R.Tiles.Where(i=>Colour(b,i)==k).ToArray();
    private static GameAction Give(Board b,int n) => R.Clue(new[]{"orchard","purple","voyage","harmony"}.First(w=>R.Legal(b,w)),n);
    private void Start(Board b,int n)
    {
        var a = Give(b,n);
        rules.ExecuteMove(b,a.From,a.To,R.ToAct(b));
    }

    [Theory]
    [InlineData(4, 0, "quorvex")]
    [InlineData(2, 1, "quorvexquorvexzz")]
    public async Task CustomCluesSurviveReplay(int seats, int variant, string word)
    {
        var config = new BoardConfiguration(R.Size, R.Size) { Players = seats, Variant = variant };
        var e = new GameEngine(Mock.Of<IAiPlayer>(), [new TicTacToeRules(), rules], NullLogger<GameEngine>.Instance);
        await e.StartGame(rules.Type, GameMode.PvP, Difficulty.Hard, config);
        await e.HumanMove(R.DealFrom + 7, 143);
        Assert.False(WordList.Contains(word));
        foreach (var action in R.ClueMoves(word, 2))
        {
            Assert.Equal(0, R.TurnCount(e.Board));
            await e.HumanMove(action.From, action.To);
        }
        Assert.Equal(1, R.TurnCount(e.Board));
        Assert.Equal(word, R.ClueInPlay(e.Board.Clone()));
        await e.RestoreGame(rules.Type, GameMode.Online, Difficulty.Hard, config, e.MoveHistory.ToArray());
        Assert.Equal(word, R.ClueInPlay(e.Board));
        if (seats == 2) Assert.Contains(word + " 2", R.CluesFor(e.Board, e.CurrentPlayer));
    }

    [Fact]
    public void Vocabulary()
    {
        Assert.InRange(R.Links.Count,250,999);
        foreach (var (word,links) in R.Links)
        {
            Assert.True(WordList.Contains(word),word);
            Assert.True(links.Count>=4);
            foreach (string tag in links.Keys)
            {
                Assert.True(WordList.Contains(tag),tag);
                Assert.DoesNotContain(word,tag);
                Assert.DoesNotContain(tag,word);
                Assert.InRange(links[tag],1,10);
            }
        }
    }

    [Fact]
    public void ThePickersKnowOtherWordsForEveryTheme()
    {
        var themes = R.Links.Values.SelectMany(l => l.Where(t => t.Value is 5 or 6 or 8).Select(t => t.Key)).ToHashSet();
        Assert.Empty(themes.Except(R.Near.Values.SelectMany(t => t)));
        Assert.Empty(R.Near.Values.SelectMany(t => t).Except(themes));
        Assert.All(R.Near.Keys, w => Assert.True(WordList.Contains(w), w));
    }

    [Theory,InlineData(Difficulty.Easy),InlineData(Difficulty.Hard)]
    public void APickerFollowsAPersonsOwnWord(Difficulty level)
    {
        int tried = 0;
        for (int seed = 0; seed < 60; seed++)
        {
            var b = Deal(seed);
            foreach (var (clue, themes) in R.Near.Where(n => n.Value.Count == 1 && !R.Links.ContainsKey(n.Key)))
            {
                if (!R.Legal(b, clue) || !R.Tiles.Any(i => R.Links[R.Word(b,i)].GetValueOrDefault(themes[0]) == 8)) continue;
                if (R.Links.Values.Any(l => l.ContainsKey(clue))) continue;
                var c = b.Clone();
                var a = R.Clue(clue,1);
                rules.ExecuteMove(c,a.From,a.To,Player.X);
                int pick = rules.ChooseAiMove(c,Player.P3,level)!.Value % 10000;
                Assert.True(R.Links[R.Word(c,pick)].ContainsKey(themes[0]) || level == Difficulty.Easy, $"{clue}: {R.Word(c,pick)}");
                tried++;
                break;
            }
        }
        Assert.True(tried > 30);
    }

    [Fact]
    public void OtherFormsAreRefusedOnlyForNewClues()
    {
        string[] words = [.. R.Links.Keys];
        foreach (var (word, forms) in R.OtherForms)
        {
            Assert.Contains(word, words);
            var b = Deal();
            foreach (string form in forms)
            {
                Assert.True(WordList.Contains(form), form);
                foreach (int i in R.Tiles) b.SetCount(i, Array.IndexOf(words, "piano") + 1);
                Assert.True(R.Allowed(b, form), form);
                b.SetCount(R.Tiles[3], Array.IndexOf(words, word) + 1);
                Assert.False(R.Allowed(b, form), form);
                // The list holds only what the older check lets through, and saved games may hold such a clue.
                var a = R.Clue(form, 1);
                Assert.True(rules.IsLegalAction(b, a.From, a.To, Player.X), form);
                // Once the word is picked, its forms may be used.
                b.SetCount(R.Tiles[3], b.GetCount(R.Tiles[3]) + 1000);
                Assert.True(R.Allowed(b, form), form);
            }
        }
        Assert.DoesNotContain("pumice", R.OtherForms["mouse"]);
    }

    [Fact]
    public void DealAndClues()
    {
        var b = Deal();
        Assert.Equal(new[]{9,8,7,1},Enumerable.Range(1,4).Select(k=>Of(b,k).Length));
        Assert.Equal(25,R.Tiles.Select(i=>R.Word(b,i)).Distinct().Count());
        foreach (var i in R.Tiles)
        {
            var word = R.Word(b,i);
            Assert.False(R.Legal(b,word));
            Assert.False(R.Legal(b,word+"s"));
            Assert.False(R.Legal(b,word[..^1]));
            var a = R.Clue(word,1);
            Assert.False(rules.IsLegalAction(b,a.From,a.To,Player.X));
        }
        Assert.False(R.Legal(b,"two words"));
        Assert.Throws<ArgumentException>(()=>R.Clue("apple",11));
        Start(b,1);
        Assert.Empty(rules.GetActions(b,Player.P3));
        foreach (int i in Of(b,1).Take(2))
        {
            rules.ExecuteMove(b,-1,i,Player.P3);
            Assert.False(rules.IsLegalAction(b,-1,i,Player.P3));
            if (R.ToAct(b)==Player.P3) Assert.Single(rules.GetActions(b,Player.P3));
        }
        Assert.Equal(Player.O,R.ToAct(b));
    }

    [Theory,InlineData(2),InlineData(3),InlineData(4)]
    public void Miss(int k)
    {
        var b = Deal();
        Start(b,2);
        rules.ExecuteMove(b,-1,Of(b,k)[0],Player.P3);
        Assert.Equal(k==4 ? GameResult.OWins : GameResult.InProgress,rules.CheckResult(b));
        if (k!=4) Assert.Equal(Player.O,R.ToAct(b));
        Assert.Equal(k==2 ? 1 : 0,rules.ScoreOf(b,Player.O));
    }

    [Theory,InlineData(0,false),InlineData(10,true)]
    public void LastWord(int n,bool gift)
    {
        var b = Deal();
        Start(b,n);
        foreach (int i in Of(b,1).Take(8)) rules.ExecuteMove(b,-1,i,Player.P3);
        if (gift)
        {
            rules.ExecuteMove(b,R.Stop,0,Player.P3);
            Start(b,1);
        }
        rules.ExecuteMove(b,-1,Of(b,1).Last(),R.ToAct(b));
        Assert.Equal(GameResult.XWins,rules.CheckResult(b));
    }

    [Fact]
    public async Task ReplayUndoAndViews()
    {
        var e = new GameEngine(Mock.Of<IAiPlayer>(),[new TicTacToeRules(),rules],NullLogger<GameEngine>.Instance);
        await e.StartGame(rules.Type,GameMode.PvP,Difficulty.Hard,Config);
        await e.HumanMove(R.DealFrom+7,143);
        var a = Give(e.Board,2);
        await e.HumanMove(a.From,a.To);
        Assert.Equal(Player.P3,e.CurrentPlayer);
        var history = e.MoveHistory.ToArray();
        await e.UndoMove();
        Assert.Equal(Player.X,e.CurrentPlayer);
        await e.RestoreGame(rules.Type,GameMode.Online,Difficulty.Hard,Config,history);
        Assert.True(PieceVisibility.HasPrivateInformation(rules.Type));
        Assert.Equal(Player.P3,e.CurrentPlayer);
        var b = e.Board;
        foreach (var viewer in new[]{Player.None,Player.X,Player.O,Player.P3,Player.P4})
        {
            var scene = BoardSceneState.Build(e,new(),[],null,viewer:viewer);
            var flat = PieceVisibility.SeenBoard(rules,b,e.Result,GameMode.PvC,e.CurrentPlayer,viewer);
            Assert.All(scene.Counts.Skip(60).Take(25),v=>Assert.Equal(0,v));
            foreach (int i in R.Tiles)
            {
                Assert.Equal(R.Guide(viewer)?Colour(b,i):0,scene.Counts[i]/1000);
                Assert.Equal(scene.Counts[i],flat.GetCount(i));
                if (R.Guide(viewer)) continue;
                Assert.Equal(R.Word(b,i),rules.Label(i,R.Size,b[i],b.GetPiece(i),flat.GetCount(i),true));
                Assert.Contains("fruit-0",rules.Face(i,R.Size,b[i],b.GetPiece(i),flat.GetCount(i),true).Class);
            }
        }
        var changed = b.Clone();
        for(int i=60;i<85;i++) changed.SetCount(i,5-b.GetCount(i));
        foreach (Difficulty level in Enum.GetValues<Difficulty>())
            Assert.Equal(rules.ChooseAiMove(b,Player.P3,level),rules.ChooseAiMove(changed,Player.P3,level));
    }

    [Theory,InlineData(Difficulty.Easy),InlineData(Difficulty.Medium),InlineData(Difficulty.Hard)]
    public void Matches(Difficulty opponent)
    {
        int wins=0, turns=0, frost=0;
        for(int game=0;game<100;game++)
        {
            var b=Deal(game/2);
            var hard=game%2==0 ? Player.X : Player.O;
            for(int m=0;m<80 && rules.CheckResult(b)==GameResult.InProgress;m++)
            {
                var p=R.ToAct(b);
                var team=p is Player.X or Player.P3 ? Player.X : Player.O;
                int move=rules.ChooseAiMove(b,p,team==hard ? Difficulty.Hard : opponent)!.Value;
                rules.ExecuteMove(b,move/10000-1,move%10000,p);
            }
            Assert.NotEqual(GameResult.InProgress,rules.CheckResult(b));
            if(rules.CheckResult(b)==hard.WinFor()) wins++;
            turns+=R.TurnCount(b);
            if(R.Tiles.Any(i=>b.GetCount(i)>=4000)) frost++;
        }
        output.WriteLine($"Hard vs {opponent} {wins}/100, turns {turns/100.0}, frost {frost}");
    }
}
