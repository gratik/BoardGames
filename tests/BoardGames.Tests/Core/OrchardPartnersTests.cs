using System;
using System.Linq;
using System.Threading.Tasks;
using BoardGames.App.Components.Game.Rendering;
using Microsoft.Extensions.Logging.Abstractions;
using R = BoardGames.App.Core.Services.OrchardEchoRules;

namespace BoardGames.Tests.Core;

public class OrchardPartnersTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private readonly R rules = new(new Random(42));
    private static BoardConfiguration Config(int v) => new(12,12) { Players=2,Variant=v };
    private Board Deal(int seed=0,int v=1)
    {
        var b = new Board(Config(v));
        rules.InitializeBoard(b);
        Move(b,R.DealFrom+seed,143);
        return b;
    }
    private void Move(Board b,int from,int to=0) => rules.ExecuteMove(b,from,to,R.ToAct(b));
    private void Give(Board b,int n=1)
    {
        var a = R.Clue(new[]{"orchard","purple","voyage","harmony"}.First(w => R.Allowed(b,w)),n);
        Move(b,a.From,a.To);
    }
    private static int Side(Board b,int i,Player p) => b.GetCount((p==Player.X?60:111)+i/12*5+i%12);
    private static int Pair(Board b,int i) => 10*Side(b,i,Player.X)+Side(b,i,Player.O);

    [Fact]
    public async Task FourPlayerRecordingStillReplays()
    {
        var engine=new GameEngine(Mock.Of<IAiPlayer>(),[new TicTacToeRules(),rules],NullLogger<GameEngine>.Instance);
        // Seed 7, harmony with unlimited picks, rocket, tray.
        int[] recording=[1000080143,75750032,3,24];
        await engine.RestoreGame(rules.Type,GameMode.PvP,Difficulty.Medium,
            new BoardConfiguration(12,12) { Players=4 },recording);
        Assert.Equal(recording,engine.MoveHistory);
        Assert.Equal("harmony",R.ClueInPlay(engine.Board));
        Assert.Equal("rocket",R.Word(engine.Board,3));
        Assert.Equal("tray",R.Word(engine.Board,24));
        Assert.Equal(1,rules.ScoreOf(engine.Board,Player.X));
        Assert.Equal(GameResult.OWins,engine.Result);
    }

    [Fact]
    public async Task TimeoutAndProgressAreShared()
    {
        var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();
        var e = new GameEngine(Mock.Of<IAiPlayer>(),[new TicTacToeRules(),rules],NullLogger<GameEngine>.Instance,time);
        var config = Config(1) with { Clock=new(1,0) };
        await e.StartGame(rules.Type,GameMode.Online,Difficulty.Medium,config);
        await e.HumanMove(R.DealFrom+7,143);
        var clue=R.Clue("harmony",1);
        await e.HumanMove(clue.From,clue.To);
        time.Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(GameResult.SharedLoss,e.Result);
        await e.RestoreGame(rules.Type,GameMode.Online,Difficulty.Medium,config,e.MoveHistory.ToArray());
        Assert.Equal(GameResult.SharedLoss,e.Result);
        Assert.Equal("Out of time",e.ResultReason);

        var browser = new BoardGames.Tests.Infrastructure.FakeBrowser();
        var progress = new BoardGames.App.Infrastructure.LocalStorageProgressService(browser.Storage);
        await progress.RecordSharedGameAsync(rules.Type,BoardGames.App.Core.Progress.Outcome.Win,20,GameMode.PvC);
        await progress.RecordSharedGameAsync(rules.Type,BoardGames.App.Core.Progress.Outcome.Loss,10,GameMode.Online);
        var record = (await progress.GetAsync()).RecordFor(rules.Type);
        Assert.Equal(1,record.Wins);
        Assert.Equal(1,record.Losses);
        Assert.Null(record.Rating);
        Assert.Equal(0,record.HardWins);
    }

    [Fact]
    public void CatalogueAndOverlap()
    {
        var game=GameCatalog.Get(rules.Type);
        Assert.Equal(4,game.DefaultPlayers);
        Assert.Equal([4],game.PlayerCountsFor(0));
        for (int seed=0;seed<300;seed++)
        {
            int v=seed%3+1;
            Assert.Equal([2],game.PlayerCountsFor(v));
            var b=Deal(seed,v);
            Assert.Equal(25,R.Tiles.Select(i => R.Word(b,i)).Distinct().Count());
            Assert.Equal(new[]{3,5,1,5,7,1,1,1,1},new[]{11,13,14,31,33,34,41,43,44}
                .Select(pair => R.Tiles.Count(i => Pair(b,i)==pair)));
        }
    }

    [Fact]
    public void OnlyGuideSideCountsAndOneClueCanFindAllNine()
    {
        var b=Deal();
        var invalid=R.Clue(R.Word(b,0),1);
        Assert.False(rules.IsLegalAction(b,invalid.From,invalid.To,Player.X));
        var unlimited=R.Clue("harmony",10);
        Assert.False(rules.IsLegalAction(b,unlimited.From,unlimited.To,Player.X));
        Give(b,0);
        Assert.False(rules.IsLegalAction(b,R.Stop,0,Player.O));
        foreach (int i in R.Tiles.Where(i => Side(b,i,Player.X)==1))
        {
            Move(b,-1,i);
            Assert.False(rules.IsLegalAction(b,-1,i,Player.O));
        }
        Assert.Equal(9,R.Found(b));
        Assert.Equal(Player.O,R.OnlyGuide(b));
        Assert.Equal(Player.O,R.ToAct(b));
        Give(b,9);
        Move(b,-1,R.Tiles.First(i => Pair(b,i)==41));
        Move(b,R.Stop);
        Assert.Equal(Player.O,R.ToAct(b));
        Give(b);
        Assert.Equal(2,R.CluesFor(b,Player.X).Count());
        foreach (int i in R.Tiles.Where(i => Pair(b,i)==31)) Move(b,-1,i);
        Assert.Equal(GameResult.SharedWin,rules.CheckResult(b));
        Assert.Equal(15,rules.ScoreOf(b,Player.X));
        Assert.Equal(15,rules.ScoreOf(b,Player.O));
    }

    [Fact]
    public void LeafIsPersonalAndFrostIsFinal()
    {
        var b=Deal();
        int i=R.Tiles.First(x => Pair(b,x)==31);
        Give(b);
        Move(b,-1,i);
        Assert.Equal(Player.O,R.ToAct(b));
        Assert.Contains("player 2",rules.Describe(b,b,-1,i,Player.O));
        Give(b);
        Move(b,-1,i);
        Assert.Equal(1,R.Found(b));
        Move(b,-1,R.Tiles.First(x => Pair(b,x)==14));
        Assert.Equal(GameResult.SharedLoss,rules.CheckResult(b));
        Assert.Contains("frost",rules.DescribeResult(b,p=>p.ToString()));
    }

    private Board LastPicks(int v)
    {
        var b=Deal(0,v);
        for (int n=0;n<v+8;n++)
        {
            Assert.False(R.Last(b));
            Assert.Equal(v+8-n,R.Remaining(b));
            Player guide=R.ToAct(b);
            Give(b);
            var picker=R.ToAct(b);
            int i=rules.GetValidDestinations(b,-1,picker).First(x => Pair(b,x)==33);
            Move(b,-1,i);
            Assert.Equal((int)picker,b.GetCount(i)/10000 & (int)picker);
            Assert.Equal(n==v+7 ? guide : picker,R.ToAct(b));
        }
        Assert.True(R.Last(b));
        Assert.Null(R.ClueInPlay(b));
        return b;
    }

    [Theory,InlineData(1),InlineData(2),InlineData(3)]
    public void LastPicksAlternateWithOnePassAndNoClues(int v)
    {
        var b=LastPicks(v);
        var first=R.ToAct(b);
        var clue=R.Clue("purple",1);
        Assert.False(rules.IsLegalAction(b,clue.From,clue.To,first));
        Move(b,R.HandOver);
        Assert.NotEqual(first,R.ToAct(b));
        Assert.Empty(rules.GetActions(b,R.ToAct(b)));
        Move(b,-1,R.Tiles.First(i => Pair(b,i)==11));
        Assert.Equal(first,R.ToAct(b));
        Move(b,R.HandOver);
        Move(b,-1,rules.GetValidDestinations(b,-1,R.ToAct(b)).First(i => Pair(b,i)==33));
        Assert.Equal(GameResult.SharedLoss,rules.CheckResult(b));
        Assert.Contains("leaf",rules.DescribeResult(b,p=>p.ToString()));
    }

    [Fact]
    public void LastPicksSkipAnIneligibleSeat()
    {
        var b=LastPicks(1);
        while (rules.CheckResult(b)==GameResult.InProgress)
        {
            var picker=R.ToAct(b);
            if (R.OnlyGuide(b)!=Player.None)
            {
                Assert.Empty(rules.GetActions(b,picker));
                Assert.NotEqual(R.OnlyGuide(b),picker);
            }
            int i=rules.GetValidDestinations(b,-1,picker)
                .First(x => Side(b,x,picker==Player.X?Player.O:Player.X)==1);
            Move(b,-1,i);
        }
        Assert.Equal(GameResult.SharedWin,rules.CheckResult(b));
    }

    [Fact]
    public async Task PrivateViewsAfterOnlineReplay()
    {
        var engine=new GameEngine(Mock.Of<IAiPlayer>(),[new TicTacToeRules(),rules],NullLogger<GameEngine>.Instance);
        var clue=R.Clue("harmony",2);
        var deal=Deal();
        int apple=R.Tiles.First(i=>Pair(deal,i)==11);
        await engine.RestoreGame(rules.Type,GameMode.Online,Difficulty.Hard,Config(1),
            [(R.DealFrom+1)*10000+143,(clue.From+1)*10000+clue.To,apple]);
        var b=engine.Board;
        foreach (var p in new[]{Player.None,Player.X,Player.O})
        {
            var scene=BoardSceneState.Build(engine,new(),[],null,viewer:p);
            var flat=rules.SeenBy(b,p);
            Assert.All(scene.Counts.Skip(60).Take(25).Concat(scene.Counts.Skip(111).Take(25)),n=>Assert.Equal(0,n));
            foreach (int i in R.Tiles)
            {
                Assert.Equal(i==apple?1:p==Player.None?0:Side(b,i,p),scene.Counts[i]/1000);
                Assert.Equal(flat.GetCount(i),scene.Counts[i]);
            }
            Assert.Equal("harmony",scene.OrchardWords![85]);
        }
        Assert.Equal("Apple",rules.Describe(b,b,-1,apple,Player.O).Split(" · ")[1]);
    }

    [Fact]
    public void PickerRecallsAnEarlierClueAndStopsWhenItIsSpent()
    {
        var b=Deal(7);
        var launch=R.Clue("launch",1);
        Move(b,launch.From,launch.To);
        int leaf=R.Tiles.First(i=>Pair(b,i)==33);
        Move(b,-1,leaf);
        Give(b);
        Move(b,-1,leaf);
        Give(b,0);
        Assert.Equal("rocket",R.Word(b,3));
        Assert.DoesNotContain(leaf,rules.GetValidDestinations(b,-1,Player.O));
        Assert.Equal(3,rules.ChooseAiMove(b,Player.O,Difficulty.Hard));
        Move(b,-1,3);
        Assert.Equal((R.Stop+1)*10000,rules.ChooseAiMove(b,Player.O,Difficulty.Hard));
    }

    [Fact]
    public void PassingTheScreenChangesTheKeyOnlyWhenTheSeatChanges()
    {
        var b=Deal();
        foreach (var p in new[]{Player.X,Player.O})
        {
            Assert.Equal(p,R.ToAct(b));
            var flat=PieceVisibility.SeenBoard(rules,b,GameResult.InProgress,GameMode.PvP,p,Player.X);
            Assert.All(R.Tiles,i=>Assert.Equal(Side(b,i,p),flat.GetCount(i)/1000));
            if (p==Player.X) Give(b);
        }
    }

    [Fact]
    public void HiddenKeyCannotAffectAdviceChoicesOrMessages()
    {
        var b=Deal();
        for (int m=0;m<4;m++)
        {
            Player p=R.ToAct(b);
            var changed=b.Clone();
            int key=p==Player.X?111:60;
            for (int i=key;i<key+25;i++) changed.SetCount(i,4);
            Assert.Equal(rules.DescribePhase(b,p),rules.DescribePhase(changed,p));
            Assert.Equal(rules.GetValidDestinations(b,-1,p),rules.GetValidDestinations(changed,-1,p));
            foreach (Difficulty level in Enum.GetValues<Difficulty>())
                Assert.Equal(rules.ChooseAiMove(b,p,level),rules.ChooseAiMove(changed,p,level));
            if (m%2==0) Give(b);
            else Move(b,-1,R.Tiles.First(i=>Pair(b,i)==33));
        }
        Assert.Equal(3,b.GetCount(R.Tiles.First(i=>Pair(b,i)==33))/10000);
    }

    [Fact]
    public void TheComputerSaysSomethingNewEachTurn()
    {
        int repeats=0,clues=0;
        for (int seed=0;seed<40;seed++)
        {
            var b=Deal(seed);
            for (int turn=0;turn<9;turn++)
            {
                int a=rules.ChooseAiMove(b,R.ToAct(b),Difficulty.Medium)!.Value;
                Move(b,a/10000-1,a%10000);
                // The partner misses every time, so every clue stays open.
                Move(b,-1,rules.GetValidDestinations(b,-1,R.ToAct(b)).First(i => Pair(b,i)==33));
            }
            foreach (var p in new[]{Player.X,Player.O})
            {
                var words=R.CluesFor(b,p).Select(c=>c.Split(' ')[0]).ToArray();
                clues+=words.Length;
                repeats+=words.Length-words.Distinct().Count();
            }
        }
        output.WriteLine($"{repeats} of {clues} clues repeated");
        Assert.True(repeats*20<=clues,$"{repeats} of {clues} clues repeated"); // only when nothing else is safe
    }

    [Theory,InlineData(Difficulty.Easy),InlineData(Difficulty.Medium),InlineData(Difficulty.Hard)]
    public void Strength(Difficulty level)
    {
        for (int v=1;v<=3;v++)
        {
            int games=v==1?300:12, wins=0,frost=0,found=0;
            var watch = new System.Diagnostics.Stopwatch();
            double slowest=0;
            for (int seed=0;seed<games;seed++)
            {
                var b=Deal(seed,v);
                for (int m=0;m<75 && rules.CheckResult(b)==GameResult.InProgress;m++)
                {
                    watch.Restart();
                    int a=rules.ChooseAiMove(b,R.ToAct(b),level)!.Value;
                    slowest=Math.Max(slowest,watch.Elapsed.TotalMilliseconds);
                    Move(b,a/10000-1,a%10000);
                }
                Assert.True(rules.CheckResult(b).IsShared());
                if (rules.CheckResult(b)==GameResult.SharedWin) wins++;
                if (R.Tiles.Any(i => b.GetCount(i)/1000%10==4)) frost++;
                found+=R.Found(b);
                Assert.InRange(R.TurnCount(b),1,8+v);
            }
            output.WriteLine($"{level} {8+v} turns {wins}/{games}, frost {frost}, found {found/(double)games:F3}, max ms {slowest:F1}");
        }
    }
}
