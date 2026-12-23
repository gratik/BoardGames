using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Quiz;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Services.Strategies;
using BoardGames.App.ViewModels;
using BoardGames.Tests.Infrastructure;

namespace BoardGames.Tests.Core;

/// <summary>Both quizzes remember what has been shown, from one game to the next.</summary>
public class QuestionMemoryTests
{
    [Fact]
    public void NothingComesTwice_UntilEverythingHasBeenShown_ThenTheOldestComeFirst()
    {
        int[] ids = [.. Enumerable.Range(1, 40)];
        var memory = new QuestionMemory();
        var random = new Random(4);
        var first = new List<int>();
        for (int k = 0; k < 40; k++)
        {
            first.Add(memory.Choose(ids, random));
            memory.Add(first[^1]);
        }
        Assert.Equal(ids, first.Order());

        for (int k = 0; k < 50; k++) Assert.Contains(memory.Choose(ids, random), first.Take(10));
    }

    [Fact]
    public void MergingKeepsEveryQuestion_AndHowRecentlyAnyoneSawIt()
    {
        var memory = new QuestionMemory([1, 2, 3]);
        memory.Merge([3, 4, 1]);
        Assert.Equal([1, 2, 3, 4], memory.Seen.Order());
        Assert.Equal([2, 4], memory.Seen.Take(2).Order()); // each last seen one question ago; 1 and 3 just now
    }

    private static Board NewShow(KnowYourOnionsRules rules)
    {
        var board = new Board(new BoardConfiguration(KnowYourOnionsRules.Size, 3, 1) { Players = 2, Variant = 1 });
        rules.InitializeBoard(board);
        return board;
    }

    [Fact]
    public void KnowYourOnions_ShowsEveryStraightQuestion_BeforeAnyComesAgain()
    {
        var rules = new KnowYourOnionsRules(new Random(8));
        var asked = new List<int>();
        int shows = OnionBank.Of(Round.Straight).Count / 6; // six in a Full show
        for (int show = 0; show < shows; show++)
        {
            var board = NewShow(rules);
            while (rules.NextHostMove(board, _ => Difficulty.Medium) is { } next)
            {
                if (rules.QuestionAsked(next.From) is { } id) { asked.Add(id); rules.QuestionsShown.Add(id); }
                rules.ExecuteMove(board, next.From, next.To, board[KnowYourOnionsRules.TurnCell]);
            }
        }
        var straight = asked.Where(id => OnionBank.Find(id)!.Round == Round.Straight).ToList();
        Assert.Equal(OnionBank.Of(Round.Straight).Count, straight.Count);
        Assert.Equal(straight.Count, straight.Distinct().Count());
    }

    [Fact]
    public void SixFeathers_LeavesOutWhatWasShownInEarlierGames()
    {
        var places = QuestionBank.Of(Subject.Places).Select(q => q.Id).ToList();
        var shown = new QuestionMemory(places.Skip(1));
        Assert.Equal(places[0], QuestionBank.Pick(Subject.Places, new HashSet<int>(), new Random(1), shown).Id);
    }

    [Theory]
    [InlineData(GameType.KnowYourOnions)]
    [InlineData(GameType.SixFeathers)]
    public async Task ThePageKeepsTheList_ForTheNextVisit(GameType game)
    {
        var browser = new FakeBrowser();
        var vm = Page(browser);
        await vm.InitializeAsync();
        await vm.PlayFromLobbyAsync(game);
        var quiz = Assert.IsAssignableFrom<IRemembersQuestions>(vm.Engine.Rules);

        int asked = await AskOneAsync(vm);
        Assert.Contains(asked, quiz.QuestionsShown.Seen);

        var next = Page(browser);
        await next.InitializeAsync();
        await next.PlayFromLobbyAsync(game);
        Assert.Contains(asked, Assert.IsAssignableFrom<IRemembersQuestions>(next.Engine.Rules).QuestionsShown.Seen);
    }

    private static async Task<int> AskOneAsync(HomeViewModel vm)
    {
        var quiz = (IRemembersQuestions)vm.Engine.Rules;
        for (int k = 0; k < 40; k++)
        {
            var (from, to) = quiz is KnowYourOnionsRules show
                ? k == 0 ? show.Start() : (show.NextHostMove(vm.Engine.Board, _ => null)!.Value.From, show.NextHostMove(vm.Engine.Board, _ => null)!.Value.To)
                : Decode(((IAiMoveProvider)quiz).ChooseAiMove(vm.Engine.Board, vm.Engine.CurrentPlayer, Difficulty.Medium)!.Value);
            if (quiz is KnowYourOnionsRules) await vm.Engine.HostMove(from, to);
            else await vm.Engine.HumanMove(from, to);
            if (quiz.QuestionsIn(vm.Engine.MoveHistory) is { Count: > 0 } asked) return asked[^1];
        }
        throw new InvalidOperationException("Nothing was asked.");
    }

    private static (int, int) Decode(int move) => (move / 10000 - 1, move % 10000);

    private static HomeViewModel Page(FakeBrowser browser)
    {
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        var rules = GameCatalog.All.Select(g => (IGameRules)Activator.CreateInstance(g.RulesType)!).ToArray();
        var engine = new GameEngine(ai, rules, Mock.Of<ILogger<GameEngine>>());
        return new HomeViewModel(engine, ai, Mock.Of<IStatsService>(), browser.Storage, browser,
            Mock.Of<ILogger<HomeViewModel>>(), Mock.Of<ILogger<CvcScheduler>>(), Mock.Of<ILogger<CameraOverlayManager>>());
    }
}
