using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

public class RainbowTrailTests
{
    private const int Size = RainbowTrailRules.BoardDimension;
    private static BoardConfiguration Config(int players = 2) => new(Size, Size) { Players = players };
    private static int Draw(int card) => RainbowTrailRules.DrawFrom + card;
    private const int Red = 0, Orange = 1, Purple = 5;
    private static int Double(int colour) => RainbowTrailRules.DoubleOffset + colour;
    private static int Landmark(int k) => RainbowTrailRules.LandmarkOffset + k;

    private static (RainbowTrailRules Rules, Board Board) NewGame(int players = 2)
    {
        var rules = new RainbowTrailRules(new Random(1));
        var board = new Board(Config(players));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>Draws <paramref name="card"/> for <paramref name="who"/>, through the same checks the engine makes.</summary>
    private static void Play(RainbowTrailRules rules, Board board, Player who, int card)
    {
        int to = rules.GetValidDestinations(board, Draw(card), who).Single();
        rules.ExecuteMove(board, Draw(card), to, who);
    }

    [Fact]
    public void Trail_ColoursRepeatInOrder_SkippingLandmarks()
    {
        Assert.Equal(-1, RainbowTrailRules.ColourOf[0]);
        Assert.Equal(Red, RainbowTrailRules.ColourOf[1]);
        Assert.Equal(Purple, RainbowTrailRules.ColourOf[6]);
        Assert.Equal(-1, RainbowTrailRules.ColourOf[10]); // Old Bridge
        Assert.Equal(RainbowTrailRules.ColourOf[9] + 1, RainbowTrailRules.ColourOf[11]);
        Assert.Equal(-1, RainbowTrailRules.ColourOf[RainbowTrailRules.FinishCell]);
        foreach (var sq in RainbowTrailRules.Shortcuts.Keys) Assert.NotEqual(-1, RainbowTrailRules.ColourOf[sq]);
    }

    [Fact]
    public void Start_EveryoneOnTheStart_WithAFullDeck()
    {
        var (rules, board) = NewGame(4);
        Assert.Equal(15, board.GetCount(RainbowTrailRules.StartCell));
        Assert.Equal(51, RainbowTrailRules.Deck.Left(board));
        Assert.Equal(51, RainbowTrailRules.Deck.Size);
        foreach (var p in PlayerTurns.InPlay(4))
        {
            Assert.Equal(0, RainbowTrailRules.SquareOf(board, p));
            Assert.Equal([-1], rules.GetAvailableMoves(board, p));
            Assert.Equal([RainbowTrailRules.PileCell], rules.GetValidDestinations(board, -1, p));
        }
    }

    [Fact]
    public void ColourCard_GoesToTheNextStoneOfThatColour()
    {
        var (rules, board) = NewGame();
        Play(rules, board, Player.X, Orange);
        Assert.Equal(2, RainbowTrailRules.SquareOf(board, Player.X));
        Play(rules, board, Player.X, Red); // 7 is the next red
        Assert.Equal(7, RainbowTrailRules.SquareOf(board, Player.X));
        Assert.Equal(0, RainbowTrailRules.SquareOf(board, Player.O));
        Assert.Equal(Player.X, board[RainbowTrailRules.LastCardCell]);
        Assert.Equal(Red + 1, board.GetCount(RainbowTrailRules.LastCardCell));
        Assert.Equal(49, RainbowTrailRules.Deck.Left(board));
    }

    [Fact]
    public void DoubleCard_GoesToTheSecondStone()
    {
        var (rules, board) = NewGame();
        Play(rules, board, Player.X, Double(Orange));
        Assert.Equal(8, RainbowTrailRules.SquareOf(board, Player.X));
    }

    [Fact]
    public void Shortcut_CarriesYouAlong_AndIsDescribed()
    {
        var (rules, board) = NewGame();
        var before = board.Clone();
        Play(rules, board, Player.X, 3); // square 4 is green: the Hollow Log
        Assert.Equal(23, RainbowTrailRules.SquareOf(board, Player.X));
        Assert.Equal("Drew green: Start → 4 (green), Hollow Log to 23 (" + RainbowTrailRules.Colours[RainbowTrailRules.ColourOf[23]] + ")",
            rules.Describe(before, board, Draw(3), 23, Player.X));
    }

    [Fact]
    public void LandmarkCard_JumpsForwardsOrBack()
    {
        var (rules, board) = NewGame();
        Play(rules, board, Player.X, Landmark(1));
        Assert.Equal(31, RainbowTrailRules.SquareOf(board, Player.X));
        Play(rules, board, Player.X, Landmark(0));
        Assert.Equal(10, RainbowTrailRules.SquareOf(board, Player.X));
    }

    [Fact]
    public void NoColourLeftAhead_ReachesTheEnd_AndWins()
    {
        var (rules, board) = NewGame();
        Play(rules, board, Player.O, Landmark(2)); // the Treehouse, 55
        Play(rules, board, Player.O, Double(Purple)); // 57, then 63
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        Play(rules, board, Player.O, Double(Purple));
        Assert.Equal(RainbowTrailRules.FinishCell, RainbowTrailRules.SquareOf(board, Player.O));
        Assert.Equal(Player.O.WinFor(), rules.CheckResult(board));
        Assert.Empty(rules.GetAvailableMoves(board, Player.X));
    }

    [Fact]
    public void Deck_ReshufflesWhenEmpty()
    {
        var (rules, board) = NewGame();
        var random = new Random(3);
        for (int i = 0; i < 51; i++)
        {
            int card = RainbowTrailRules.Deck.Pick(board, random);
            RainbowTrailRules.Deck.Draw(board, card);
        }
        Assert.Equal(51, RainbowTrailRules.Deck.Left(board));
        Assert.Equal(6, RainbowTrailRules.Deck.Remaining(board, Red));
    }

    [Fact]
    public void Cards_OnlyThoseStillInThePile()
    {
        var (rules, board) = NewGame();
        Play(rules, board, Player.X, Landmark(0));
        Assert.Empty(rules.GetValidDestinations(board, Draw(Landmark(0)), Player.O));
    }

    [Fact]
    public void Actions_DrawIsTheOnlyButton_OnThePile()
    {
        var (rules, board) = NewGame();
        var draw = Assert.Single(rules.GetActions(board, Player.X));
        Assert.Equal(RainbowTrailRules.PileCell, draw.Cell);
        Assert.Contains(draw.To, rules.GetValidDestinations(board, draw.From, Player.X));
        Assert.Throws<ArgumentException>(() => rules.ExecuteMove(board, -1, draw.To, Player.X));
    }

    [Fact]
    public async Task Engine_FourComputers_PlayInTurn_ToAWin_AndReplayTheSame()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new RainbowTrailRules(new Random(5))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.RainbowTrail, GameMode.CvC, Difficulty.Easy, Config(4));

        var expected = Player.X;
        for (int i = 0; i < 2000 && engine.Result == GameResult.InProgress; i++)
        {
            Assert.Equal(expected, engine.CurrentPlayer);
            await engine.TriggerAiMove();
            expected = expected.Next(4);
        }

        Assert.True(engine.Result.IsWin());
        var winner = engine.Result.Winner();
        Assert.Equal(RainbowTrailRules.FinishCell, RainbowTrailRules.SquareOf(engine.Board, winner));

        var history = engine.MoveHistory.ToList();
        await engine.RestoreGame(GameType.RainbowTrail, GameMode.CvC, Difficulty.Easy, Config(4), history);
        Assert.Equal(winner, engine.Result.Winner());
    }
}
