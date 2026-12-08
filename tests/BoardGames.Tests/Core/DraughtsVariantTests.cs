using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

public class DraughtsVariantTests
{
    private static BoardConfiguration Config(int variant)
    {
        int n = DraughtsVariant.All[variant].Size;
        return new BoardConfiguration(n, n) { Variant = variant };
    }

    /// <summary>An empty board for <paramref name="variant"/>, to set positions on.</summary>
    private static Board Empty(int variant) => new(Config(variant));

    private static int At(Board b, int r, int c) => r * b.Size + c;

    private static void Put(Board b, int r, int c, Player p, bool king = false) =>
        b.MakeMove(At(b, r, c), p, king ? PieceType.King : PieceType.Pawn);

    private static readonly DraughtsRules Rules = new(new Random(1));

    private static void Play(Board b, Player p, int from, int to)
    {
        Assert.Contains(to, Rules.GetValidDestinations(b, from, p));
        Rules.ExecuteMove(b, from, to, p);
    }

    [Theory]
    [InlineData(DraughtsVariant.English, 8, 12)]
    [InlineData(DraughtsVariant.International, 10, 20)]
    [InlineData(DraughtsVariant.Brazilian, 8, 12)]
    [InlineData(DraughtsVariant.Russian, 8, 12)]
    [InlineData(DraughtsVariant.Pool, 8, 12)]
    public void Setup_FillsTheDarkSquares(int variant, int size, int each)
    {
        var b = Empty(variant);
        Rules.InitializeBoard(b);
        Assert.Equal(size, b.Size);
        Assert.Equal(each, Enumerable.Range(0, b.CellCount).Count(i => b[i] == Player.X));
        Assert.Equal(each, Enumerable.Range(0, b.CellCount).Count(i => b[i] == Player.O));
        Assert.All(Enumerable.Range(0, b.CellCount).Where(i => b[i] != Player.None), i => Assert.True((i / size + i % size) % 2 == 1));
    }

    [Fact]
    public void Catalog_OffersTheVariants_AndSizesTheBoard()
    {
        var game = GameCatalog.Get(GameType.Draughts);
        Assert.Equal("Draughts / Checkers", game.Name);
        Assert.Equal(5, game.Variants!.Count);
        Assert.Equal(10, game.BoardSizeFor(DraughtsVariant.International));
        Assert.Equal(8, game.BoardSizeFor(DraughtsVariant.Russian));
        Assert.Equal(DraughtsVariant.Russian, Empty(DraughtsVariant.Russian).Clone().Variant);
    }

    [Fact]
    public void MultiJump_IsPlayedJumpByJump_AndTheTurnStaysWithTheJumper()
    {
        var b = Empty(DraughtsVariant.English);
        Put(b, 5, 2, Player.X);
        Put(b, 4, 3, Player.O);
        Put(b, 2, 5, Player.O);
        Put(b, 0, 7, Player.O); // something left for O afterwards
        Play(b, Player.X, At(b, 5, 2), At(b, 3, 4));
        Assert.Equal(At(b, 3, 4), DraughtsRules.Capturing(b));
        Assert.Equal(Player.O, b[At(b, 4, 3)]); // jumped, still on the board until the sequence ends
        Assert.Equal([At(b, 3, 4)], Rules.GetAvailableMoves(b, Player.X));
        Assert.Empty(Rules.GetAvailableMoves(b, Player.O));
        Assert.Equal(GameResult.InProgress, Rules.CheckResult(b, Player.O));
        Play(b, Player.X, At(b, 3, 4), At(b, 1, 6));
        Assert.Equal(-1, DraughtsRules.Capturing(b));
        Assert.Equal(Player.None, b[At(b, 4, 3)]);
        Assert.Equal(Player.None, b[At(b, 2, 5)]);
    }

    [Fact]
    public void CapturingIsCompulsory()
    {
        var b = Empty(DraughtsVariant.English);
        Put(b, 5, 2, Player.X);
        Put(b, 5, 6, Player.X);
        Put(b, 4, 3, Player.O);
        Assert.Equal([At(b, 5, 2)], Rules.GetAvailableMoves(b, Player.X));
    }

    [Theory]
    [InlineData(DraughtsVariant.English, false)]
    [InlineData(DraughtsVariant.Pool, true)]
    [InlineData(DraughtsVariant.Russian, true)]
    [InlineData(DraughtsVariant.International, true)]
    public void MenCaptureBackwards_OnlyOutsideEnglish(int variant, bool can)
    {
        var b = Empty(variant);
        Put(b, 3, 2, Player.X);
        Put(b, 4, 3, Player.O); // behind the X man
        Put(b, 0, 7, Player.O);
        Assert.Equal(can, Rules.GetValidDestinations(b, At(b, 3, 2), Player.X).Contains(At(b, 5, 4)));
    }

    [Theory]
    [InlineData(DraughtsVariant.English, 1)]
    [InlineData(DraughtsVariant.Russian, 7)]
    public void Kings_FlyOutsideEnglish(int variant, int reach)
    {
        var b = Empty(variant);
        Put(b, 7, 0, Player.X, king: true);
        Put(b, 0, 1, Player.O);
        Assert.Equal(reach, Rules.GetValidDestinations(b, At(b, 7, 0), Player.X).Count);
    }

    [Fact]
    public void FlyingKing_CapturesFromAfar_AndLandsAnywhereBeyond()
    {
        var b = Empty(DraughtsVariant.Pool);
        Put(b, 7, 0, Player.X, king: true);
        Put(b, 4, 3, Player.O);
        Put(b, 0, 1, Player.O);
        var dests = Rules.GetValidDestinations(b, At(b, 7, 0), Player.X);
        Assert.Equal([At(b, 3, 4), At(b, 2, 5), At(b, 1, 6), At(b, 0, 7)], dests.OrderByDescending(d => d).ToList());
    }

    [Theory]
    [InlineData(DraughtsVariant.Brazilian, 1)]
    [InlineData(DraughtsVariant.Russian, 2)]
    public void MostCaptures_IsCompulsoryInBrazilian(int variant, int choices)
    {
        // X can take one piece to the left, or two in a row to the right.
        var b = Empty(variant);
        Put(b, 5, 4, Player.X);
        Put(b, 4, 3, Player.O);
        Put(b, 4, 5, Player.O);
        Put(b, 2, 5, Player.O);
        Put(b, 0, 1, Player.O);
        var dests = Rules.GetValidDestinations(b, At(b, 5, 4), Player.X);
        Assert.Equal(choices, dests.Count);
        Assert.Contains(At(b, 3, 6), dests);
    }

    [Fact]
    public void Russian_ManCrownedMidCapture_CarriesOnAsAKing()
    {
        var b = Empty(DraughtsVariant.Russian);
        Put(b, 2, 1, Player.X);
        Put(b, 1, 2, Player.O);
        Put(b, 2, 5, Player.O); // only a king (moving back down) can reach this one
        Put(b, 7, 0, Player.O);
        Play(b, Player.X, At(b, 2, 1), At(b, 0, 3));
        Assert.Equal(PieceType.King, b.GetPiece(At(b, 0, 3)));
        Assert.Equal(At(b, 0, 3), DraughtsRules.Capturing(b));
    }

    [Fact]
    public void English_CrowningEndsTheMove()
    {
        var b = Empty(DraughtsVariant.English);
        Put(b, 2, 1, Player.X);
        Put(b, 1, 2, Player.O);
        Put(b, 1, 4, Player.O); // a king could take this next, but the move ends on crowning
        Play(b, Player.X, At(b, 2, 1), At(b, 0, 3));
        Assert.Equal(PieceType.King, b.GetPiece(At(b, 0, 3)));
        Assert.Equal(-1, DraughtsRules.Capturing(b));
        Assert.Equal(Player.O, b[At(b, 1, 4)]);
    }

    [Fact]
    public void International_ManPassingTheCrownRowStaysAMan()
    {
        var b = Empty(DraughtsVariant.International);
        Put(b, 2, 1, Player.X);
        Put(b, 1, 2, Player.O);
        Put(b, 1, 4, Player.O); // jumping on takes it back off the crown row
        Put(b, 9, 0, Player.O);
        Play(b, Player.X, At(b, 2, 1), At(b, 0, 3));
        Assert.Equal(PieceType.Pawn, b.GetPiece(At(b, 0, 3)));
        Play(b, Player.X, At(b, 0, 3), At(b, 2, 5));
        Assert.Equal(PieceType.Pawn, b.GetPiece(At(b, 2, 5)));
    }

    [Fact]
    public void KingsShufflingWithoutCaptures_IsADraw()
    {
        var b = Empty(DraughtsVariant.Russian);
        Put(b, 7, 2, Player.X, king: true);
        Put(b, 0, 1, Player.O, king: true);
        int x = At(b, 7, 2), o = At(b, 0, 1);
        for (int k = 0; k < DraughtsRules.DrawAfter / 2; k++)
        {
            Assert.Equal(GameResult.InProgress, Rules.CheckResult(b, Player.X));
            int nx = x == At(b, 7, 2) ? At(b, 6, 1) : At(b, 7, 2);
            Play(b, Player.X, x, nx); x = nx;
            int no = o == At(b, 0, 1) ? At(b, 1, 0) : At(b, 0, 1);
            Play(b, Player.O, o, no); o = no;
        }
        Assert.Equal(GameResult.Draw, Rules.CheckResult(b, Player.X));
    }

    [Fact]
    public void Notation_ShowsJumpsAndCrowning()
    {
        var b = Empty(DraughtsVariant.English);
        Put(b, 2, 1, Player.X);
        Put(b, 1, 2, Player.O);
        var before = b.Clone();
        Play(b, Player.X, At(b, 2, 1), At(b, 0, 3));
        Assert.Equal("b6×d8, crowned", Rules.Describe(before, b, At(b, 2, 1), At(b, 0, 3), Player.X));
    }

    [Theory]
    [InlineData(DraughtsVariant.English)]
    [InlineData(DraughtsVariant.International)]
    [InlineData(DraughtsVariant.Brazilian)]
    [InlineData(DraughtsVariant.Russian)]
    [InlineData(DraughtsVariant.Pool)]
    public async Task Engine_ComputersPlay_AndReplayTheSame(int variant)
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new DraughtsRules(new Random(3))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.Draughts, GameMode.CvC, Difficulty.Easy, Config(variant));
        Assert.Equal(variant, engine.Board.Variant);

        for (int i = 0; i < 400 && engine.Result == GameResult.InProgress; i++) await engine.TriggerAiMove();

        var history = engine.MoveHistory.ToList();
        Assert.True(history.Count > 20);
        var result = engine.Result;
        await engine.RestoreGame(GameType.Draughts, GameMode.CvC, Difficulty.Easy, Config(variant), history);
        Assert.Equal(result, engine.Result);
        Assert.Equal(history.Count, engine.MoveHistory.Count);
    }
}
