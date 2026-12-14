using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Sharing;

namespace BoardGames.Tests.Core;

public class SharingTests
{
    private static GameEngine Engine(params IGameRules[] rules) =>
        new(new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]), [new TicTacToeRules(), .. rules], Mock.Of<ILogger<GameEngine>>());

    private static SharedGame Sample(IReadOnlyList<int> moves) => new()
    {
        Game = GameType.Go, Size = 19, WinLength = 5, Moves = moves, Names = ["Ann", "Bo"], Date = "2026-12-14",
    };

    [Fact]
    public void Link_And_File_RoundTrip_TheWholeGame()
    {
        var game = Sample([.. Enumerable.Range(0, 300).Select(i => (i * 37) % 361)]);

        var code = game.ToLinkCode();
        Assert.True(code.Length < 1200, $"A 300-move game of Go needs a {code.Length}-character link.");
        Assert.DoesNotContain('+', code); // base64url: safe in an address as it is
        Assert.DoesNotContain('/', code);

        foreach (var text in new[] { code, game.ToFile() })
        {
            var back = SharedGame.TryRead(text, out var problem);
            Assert.Null(problem);
            Assert.NotNull(back);
            Assert.Equal(game.Moves, back.Moves);
            Assert.Equal(game.Names, back.Names);
            Assert.Equal((GameType.Go, 19, "2026-12-14"), (back.Game, back.Size, back.Date));
        }
        Assert.Contains("\"game\": \"Go\"", game.ToFile()); // the file is readable JSON
        Assert.DoesNotContain("configuration", game.ToFile()); // only what's needed to replay it
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a game")]
    [InlineData("{\"format\":\"something.else\",\"game\":\"Go\",\"size\":9,\"winLength\":5,\"moves\":[]}")]
    [InlineData("{\"format\":\"boardgames.game\",\"game\":\"NoSuchGame\",\"size\":9,\"winLength\":5,\"moves\":[]}")]
    [InlineData("{\"format\":\"boardgames.game\",\"game\":\"Go\",\"size\":900,\"winLength\":5,\"moves\":[]}")]
    public void Rejects_AnythingThatIsNotASavedGame(string text)
    {
        Assert.Null(SharedGame.TryRead(text, out var problem));
        Assert.NotNull(problem);
    }

    [Fact]
    public void Rejects_AGameFromANewerVersion_AndTrimsLongNames()
    {
        var newer = Sample([4]) with { Version = SharedGame.CurrentVersion + 1 };
        Assert.Null(SharedGame.TryRead(newer.ToFile(), out var problem));
        Assert.Contains("newer version", problem);

        var named = Sample([4]) with { Names = [new string('a', 500), "Bo"] };
        Assert.Equal(40, SharedGame.TryRead(named.ToLinkCode(), out _)!.Names[0].Length);
    }

    [Fact]
    public void Rejects_ALinkThatExpandsIntoSomethingHuge()
    {
        var huge = Sample([.. Enumerable.Repeat(1, 200_000)]); // compresses to almost nothing
        Assert.Null(SharedGame.TryRead(huge.ToLinkCode(), out _));
    }

    [Fact]
    public async Task Pgn_HasTheTags_TheMoves_AndTheResult()
    {
        var engine = Engine(new ChessRules());
        await engine.StartGame(GameType.Chess, GameMode.PvP, Difficulty.Medium, new BoardConfiguration(8, 3));
        foreach (var (from, to) in new[] { (52, 36), (12, 28), (61, 34), (1, 18), (59, 31), (6, 21), (31, 13) })
            await engine.HumanMove(from, to); // Scholar's mate
        Assert.Equal(GameResult.XWins, engine.Result);
        var game = new SharedGame { Game = GameType.Chess, Size = 8, WinLength = 3, Moves = [.. engine.MoveHistory], Names = ["Ann", "Bo \"the brave\""], Date = "2026-12-14" };

        var pgn = GameExport.ToPgn(game, engine.MoveNotations, engine.Result, "Board Games");

        Assert.Contains("[White \"Ann\"]", pgn);
        Assert.Contains("[Black \"Bo \\\"the brave\\\"\"]", pgn);
        Assert.Contains("[Date \"2026.12.14\"]", pgn);
        Assert.Contains("[Result \"1-0\"]", pgn);
        Assert.Contains("1. e4 e5 2. Bc4 Nc6 3. Qh5 Nf6 4. Qxf7# 1-0", pgn);
    }

    [Fact]
    public async Task Sgf_HasTheBoard_TheStones_AndPasses()
    {
        var engine = Engine(new GoRules());
        await engine.StartGame(GameType.Go, GameMode.PvP, Difficulty.Medium, new BoardConfiguration(9, 3));
        await engine.HumanMove(-1, 0);                     // Black at the top-left corner
        await engine.HumanMove(-1, 9 * 4 + 4);             // White in the centre
        await engine.HumanMove(GoRules.PassFrom, 0);       // Black passes
        var game = new SharedGame { Game = GameType.Go, Size = 9, WinLength = 3, Moves = [.. engine.MoveHistory], Names = ["Ann", "Bo]"] };

        var sgf = GameExport.ToSgf(game, engine.MoveMovers, engine.Result);

        Assert.StartsWith("(;GM[1]FF[4]", sgf);
        Assert.Contains("SZ[9]KM[6.5]", sgf);
        Assert.Contains("PB[Ann]PW[Bo\\]]", sgf);
        Assert.Contains(";B[aa];W[ee];B[])", sgf);
    }
}
