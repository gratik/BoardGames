using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Sharing;

namespace BoardGames.Tests.Core;

public class GameImportTests
{
    // Morphy v the Duke of Brunswick and Count Isouard, Paris 1858 (the "Opera Game"), with a comment,
    // an annotation glyph and a side line added, as other programs write them.
    private const string OperaGame = """
        [Event "Casual game"]
        [Site "Paris FRA"]
        [Date "1858.??.??"]
        [Round "?"]
        [White "Paul Morphy"]
        [Black "Duke Karl / Count Isouard"]
        [Result "1-0"]

        1. e4 e5 2. Nf3 d6 {Philidor's Defence} 3. d4 Bg4 $2 (3... exd4 4. Nxd4) 4. dxe5 Bxf3
        5. Qxf3 dxe5 6. Bc4 Nf6 7. Qb3 Qe7 8. Nc3 c6 9. Bg5 b5 10. Nxb5 cxb5 11. Bxb5+ Nbd7
        12. O-O-O Rd8 13. Rxd7 Rxd7 14. Rd1 Qe6 15. Bxd7+ Nxd7 16. Qb8+ Nxb8 17. Rd8# 1-0
        """;

    private static (GameResult Result, IReadOnlyList<string> Notations) Replay(SharedGame game)
    {
        var engine = new GameEngine(Mock.Of<IAiPlayer>(), [new TicTacToeRules(), new ChessRules(), new GoRules()], Mock.Of<ILogger<GameEngine>>());
        engine.RestoreGame(game.Game, GameMode.PvP, Difficulty.Medium, game.Configuration, game.Moves).GetAwaiter().GetResult();
        Assert.Equal(game.Moves.Count, engine.MoveHistory.Count); // every move replayed
        return (engine.Result, engine.MoveNotations);
    }

    [Fact]
    public void APgnGame_OpensWithItsPlayers_AndReplaysToMate()
    {
        var game = GameImport.TryRead(OperaGame, out var problem);
        Assert.Null(problem);
        Assert.NotNull(game);
        Assert.Equal(GameType.Chess, game.Game);
        Assert.Equal(33, game.Moves.Count); // the side line isn't played
        Assert.Equal(["Paul Morphy", "Duke Karl / Count Isouard"], game.Names);
        Assert.Null(game.Date); // the day and month aren't known

        var (result, notations) = Replay(game);
        Assert.Equal(GameResult.XWins, result);
        Assert.Equal("Nbd7", notations[21]);
        Assert.Equal("O-O-O", notations[22]);
        Assert.Equal("Rd8#", notations[^1]);
    }

    [Theory]
    [InlineData("cxb8=Q")]
    [InlineData("cxb8Q")]
    public void EnPassant_AndPromotion_AreRead_HoweverTheyreWritten(string promotion)
    {
        var pgn = $"1. e4 a6 2. e5 d5 3. exd6 e.p. a5 4. dxc7 a4 5. {promotion} Rxb8 *";
        var game = GameImport.TryRead(pgn, out var problem)!;
        Assert.Null(problem);
        var (_, notations) = Replay(game);
        Assert.Equal("exd6 e.p.", notations[4]);
        Assert.Equal("cxb8=Q", notations[8]);
    }

    [Fact]
    public void AnExportedGame_ReadsBack_AsTheSameMoves()
    {
        var original = GameImport.TryRead(OperaGame, out _)!;
        var (result, notations) = Replay(original);
        var pgn = GameExport.ToPgn(original with { Date = "2026-12-14" }, notations, result, "Board Games");
        var back = GameImport.TryRead(pgn, out var problem)!;
        Assert.Null(problem);
        Assert.Equal(original.Moves, back.Moves);
        Assert.Equal("2026-12-14", back.Date);
    }

    [Theory]
    [InlineData("[FEN \"8/8/8/8/8/8/8/K6k w - - 0 1\"]\n[SetUp \"1\"]\n\n1. Kb1 *", "set-up position")]
    [InlineData("[Variant \"Chess960\"]\n\n1. e4 *", "Chess960")]
    [InlineData("1. e4 e5 2. Ke3 *", "Ke3 isn't legal")]
    [InlineData("1. Zz9 *", "first move couldn't be read")]
    public void AChessGameThatCantBeReplayed_SaysWhy(string pgn, string reason)
    {
        Assert.Null(GameImport.TryRead(pgn, out var problem));
        Assert.Contains(reason, problem);
    }

    [Fact]
    public void AnSgfGame_OpensOnItsBoard_FollowingTheMainLine()
    {
        // Two side lines at move 2, a pass, escaped brackets in a comment, and FF[3]-style property names.
        const string sgf = "(;GM[1]FF[4]SZ[9]PB[Ann]PW[Bo]DT[2026-11-30]KM[7]C[a [note\\] here]" +
                           ";B[ee](;W[cc];B[gg];W[];B[cg])(;W[gc];B[cc]))";
        var game = GameImport.TryRead(sgf, out var problem);
        Assert.Null(problem);
        Assert.NotNull(game);
        Assert.Equal((GameType.Go, 9, 0), (game.Game, game.Size, game.Variant));
        Assert.Equal(["Ann", "Bo"], game.Names);
        Assert.Equal("2026-11-30", game.Date);
        int pass = (GoRules.PassFrom + 1) * 10000;
        Assert.Equal([4 * 9 + 4, 2 * 9 + 2, 6 * 9 + 6, pass, 6 * 9 + 2], game.Moves);
        Replay(game);
    }

    [Fact]
    public void AnSgfWithEveryMoveInItsOwnBranch_StillReads()
    {
        var game = GameImport.TryRead("(;SZ[13](;B[aa](;W[bb](;B[cc]))))", out var problem)!;
        Assert.Null(problem);
        Assert.Equal((13, 1), (game.Size, game.Variant));
        Assert.Equal([0, 14, 28], game.Moves);
    }

    [Fact]
    public void AnExportedGoGame_ReadsBack_AsTheSameMoves()
    {
        int pass = (GoRules.PassFrom + 1) * 10000;
        var original = new SharedGame { Game = GameType.Go, Size = 19, WinLength = 19, Variant = 2, Moves = [72, 288, pass, 300], Names = ["Ann", "Bo"], Date = "2026-12-14" };
        var sgf = GameExport.ToSgf(original, [Player.X, Player.O, Player.X, Player.O], GameResult.InProgress);
        var back = GameImport.TryRead(sgf, out var problem)!;
        Assert.Null(problem);
        Assert.Equal(original.Moves, back.Moves);
        Assert.Equal(original.Names, back.Names);
        Assert.Equal(2, back.Variant);
    }

    [Theory]
    [InlineData("(;GM[1]SZ[15];B[aa])", "15×15")]
    [InlineData("(;GM[1]SZ[9]HA[2]AB[cc][gg];W[ee])", "handicap")]
    [InlineData("(;GM[1]SZ[9];B[aa];B[bb])", "same colour plays twice")]
    [InlineData("(;GM[1]SZ[9];B[zz])", "isn't a point")]
    [InlineData("(;GM[2]SZ[9];B[aa])", "isn't a game of Go")]
    public void AGoGameThatCantBeReplayed_SaysWhy(string sgf, string reason)
    {
        Assert.Null(GameImport.TryRead(sgf, out var problem));
        Assert.Contains(reason, problem);
    }

    [Fact]
    public void ABracketBomb_IsTurnedAwayWithoutCrashing()
    {
        var sgf = "(;SZ[9]" + new string('(', 200_000);
        Assert.Null(GameImport.TryRead(sgf, out var problem));
        Assert.NotNull(problem);
    }

    [Fact]
    public void TheAppsOwnFiles_AreLeftToSharedGame()
    {
        var own = new SharedGame { Game = GameType.TicTacToe, Size = 3, WinLength = 3, Moves = [4] }.ToFile();
        Assert.Null(GameImport.TryRead(own, out var problem));
        Assert.Null(problem);
    }
}
