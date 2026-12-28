using static BoardGames.App.Core.Services.TableGame;

namespace BoardGames.Tests.Core;

/// <summary>Kalik and Tika: no seat has the better of it, and games saved before that was so still replay.</summary>
public class FairStartTests
{
    private static (Board Board, Player Starter) Play(TableGame rules, int size, int players, int deal, Difficulty level)
    {
        var b = new Board(new BoardConfiguration(size, size) { Players = players });
        rules.InitializeBoard(b);
        rules.ExecuteMove(b, deal, TurnCellOf(b), Player.X);
        var starter = rules is TikaRules ? ToAct(b) : Player.None;
        while (rules.CheckResult(b) == GameResult.InProgress)
        {
            int code = rules.ChooseAiMove(b, ToAct(b), level)!.Value;
            rules.ExecuteMove(b, code / 10000 - 1, code % 10000, ToAct(b));
            if (starter == Player.None && b.GetCount(KalikRules.Pending) == 0) starter = ToAct(b);
        }
        return (b, starter);
    }

    private static TableGame New(bool kalik, int seed) => kalik ? new KalikRules(new Random(seed)) : new TikaRules(new Random(seed));
    private static int SizeOf(bool kalik) => kalik ? KalikRules.Size : TikaRules.Size;

    [Theory]
    [InlineData(true, 1898472854u)]
    [InlineData(false, 2095582465u)]
    public void GamesWithTheFirstDeals_EndAsTheyDid(bool kalik, uint expected)
    {
        uint hash = 2166136261;
        for (int seed = 0; seed < 60; seed++)
        {
            var b = Play(New(kalik, seed), SizeOf(kalik), kalik ? 2 + seed % 4 : 2 + seed % 3 * 2, DealFrom + seed, (Difficulty)(seed % 3)).Board;
            for (int i = 0; i < b.CellCount; i++) hash = unchecked((hash ^ (uint)(b.GetCount(i) * 7 + (int)b[i])) * 16777619);
        }
        Assert.Equal(expected, hash);
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(true, 4)]
    [InlineData(false, 2)]
    public void WithEqualComputers_EverySeatStartsAndWinsAboutAsOften(bool kalik, int players)
    {
        const int games = 1200;
        int sides = kalik ? players : 2;
        var wins = new int[sides];
        var starts = new int[sides];
        for (int seed = 0; seed < games; seed++)
        {
            var rules = New(kalik, seed);
            var (b, starter) = Play(rules, SizeOf(kalik), players, (kalik ? KalikRules.RotatingFrom : LaterFrom) + seed, Difficulty.Hard);
            if (rules.CheckResult(b).Winner() is var w && w != Player.None) wins[(int)w - 1]++;
            starts[(int)starter - 1]++;
        }
        // Before, the first seat started 59% of the games of Kalik for two and 54% of those for four, and Tika's second party won 64%.
        Assert.All(wins.Concat(starts), n => Assert.InRange(n * sides / (double)games, 0.85, 1.15));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheDealOffered_IsOneOfToday_AndFitsAMove(bool kalik)
    {
        var rules = New(kalik, 1);
        var b = new Board(new BoardConfiguration(SizeOf(kalik), SizeOf(kalik)) { Players = 2 });
        rules.InitializeBoard(b);
        int start = kalik ? KalikRules.RotatingFrom : LaterFrom;
        int end = start + (kalik ? KalikRules.RotatingSeeds : LaterSeeds);
        Assert.InRange(rules.GetActions(b, Player.X).Single().From, start, end - 1);
        Assert.True((end + 1L) * 10000 < int.MaxValue);
        Assert.False(rules.IsLegalAction(b, end, TurnCellOf(b), Player.X));
    }
}
