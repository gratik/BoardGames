using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

public class KnockaboutTests
{
    private const int Size = KnockaboutRules.BoardDimension;
    private static BoardConfiguration Config(int players = 2) => new(Size, Size) { Players = players };
    private static int Draw(int card) => KnockaboutRules.DrawFrom + card;

    private static (KnockaboutRules Rules, Board Board) NewGame(int players = 2)
    {
        var rules = new KnockaboutRules(new Random(1));
        var board = new Board(Config(players));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static int Seat(Player p, int players = 2) => LudoBoard.SeatOf(p, players);
    private static int Cell(Player p, int step, int players = 2) => KnockaboutRules.CellAt(Seat(p, players), step);
    private static int Pow(Player p) => (int)Math.Pow(5, (int)p - 1);

    /// <summary>Takes one of <paramref name="p"/>'s tokens out of base and puts it on <paramref name="step"/>.</summary>
    private static void Put(Board board, Player p, int step, int players = 2)
    {
        int from = LudoBoard.YardCells(Seat(p, players)).First(c => KnockaboutRules.TokensOn(board, c, p) > 0);
        Add(board, from, p, -1);
        Add(board, Cell(p, step, players), p, 1);
    }

    private static void Add(Board board, int cell, Player p, int delta)
    {
        int code = board.GetCount(cell) + delta * Pow(p);
        if (code == 0) { board.UndoMove(cell); return; }
        board.MakeMove(cell, Enumerable.Range(1, 4).Select(i => (Player)i).First(q => code / Pow(q) % 5 > 0), PieceType.Pawn);
        board.SetCount(cell, code);
    }

    /// <summary>Draws <paramref name="card"/> for <paramref name="who"/> (whose draw it must be).</summary>
    private static void DrawCard(KnockaboutRules rules, Board board, Player who, int card)
    {
        Assert.Equal([KnockaboutRules.HandCell], rules.GetValidDestinations(board, Draw(card), who));
        rules.ExecuteMove(board, Draw(card), KnockaboutRules.HandCell, who);
    }

    private static void Move(KnockaboutRules rules, Board board, Player who, int from, int to)
    {
        Assert.Contains(to, rules.GetValidDestinations(board, from, who));
        rules.ExecuteMove(board, from, to, who);
    }

    private static int StepOf(Board board, Player p, int cell) => KnockaboutRules.StepOf(Seat(p), cell)!.Value;

    [Fact]
    public void Start_TokensInBase_FullDeck_XDraws()
    {
        var (rules, board) = NewGame();
        Assert.All(KnockaboutRules.TokensOf(board, Player.X), t => Assert.Equal(KnockaboutRules.Base, t.Step));
        Assert.Equal(4, KnockaboutRules.TokensOf(board, Player.O).Count);
        Assert.Equal(45, KnockaboutRules.Deck.Left(board));
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
        Assert.Equal([KnockaboutRules.PileCell], rules.GetValidDestinations(board, -1, Player.X));
    }

    [Fact]
    public void Launch_BringsATokenOut_ThenTheDrawPasses()
    {
        var (rules, board) = NewGame();
        DrawCard(rules, board, Player.X, KnockaboutRules.Launch);
        int from = rules.GetAvailableMoves(board, Player.X)[0];
        Move(rules, board, Player.X, from, Cell(Player.X, 0));
        Assert.Equal(1, KnockaboutRules.TokensOn(board, Cell(Player.X, 0), Player.X));
        Assert.Equal(Player.O, KnockaboutRules.Drawer(board));
        Assert.Equal(Player.None, KnockaboutRules.InHand(board).Owner);
    }

    [Fact]
    public void CardWithNoMove_IsDiscarded()
    {
        var (rules, board) = NewGame();
        DrawCard(rules, board, Player.X, KnockaboutRules.Five);
        Assert.Equal(Player.None, KnockaboutRules.InHand(board).Owner);
        Assert.Equal(Player.O, KnockaboutRules.Drawer(board));
        var after = board.Clone();
        Assert.Equal("Drew Five: no move", rules.Describe(after, board, Draw(KnockaboutRules.Five), KnockaboutRules.HandCell, Player.X));
    }

    [Fact]
    public void LandingOnAnOpponent_SendsItBackToBase()
    {
        var (rules, board) = NewGame();
        Put(board, Player.X, 5);
        int target = Cell(Player.X, 10);
        Put(board, Player.O, StepOf(board, Player.O, target)); // O's token on X's step 10
        DrawCard(rules, board, Player.X, KnockaboutRules.Five);
        var before = board.Clone();
        Move(rules, board, Player.X, Cell(Player.X, 5), target);
        Assert.Equal(0, KnockaboutRules.TokensOn(board, target, Player.O));
        Assert.Equal(4, KnockaboutRules.TokensOf(board, Player.O).Count(t => t.Step == KnockaboutRules.Base));
        Assert.Equal("6 → 11 ×1", rules.Describe(before, board, Cell(Player.X, 5), target, Player.X));
    }

    [Fact]
    public void YouCantLandOnYourOwnToken()
    {
        var (rules, board) = NewGame();
        Put(board, Player.X, 5);
        Put(board, Player.X, 8);
        DrawCard(rules, board, Player.X, KnockaboutRules.Three);
        Assert.DoesNotContain(Cell(Player.X, 8), rules.GetValidDestinations(board, Cell(Player.X, 5), Player.X));
        Assert.Equal([Cell(Player.X, 8)], rules.GetAvailableMoves(board, Player.X));
    }

    [Fact]
    public void BackFour_PastTheStart_PutsYouNearYourHomeRow()
    {
        Assert.Equal(KnockaboutRules.BehindStart, KnockaboutRules.StepBack(0, 1));
        Assert.Equal(48, KnockaboutRules.StepBack(0, 4));
        Assert.Equal(0, KnockaboutRules.StepForward(KnockaboutRules.BehindStart, 1));
        Assert.Equal(51, KnockaboutRules.StepForward(48, 3)); // into the home row
        Assert.Null(KnockaboutRules.StepBack(52, 1));          // no going back down the home row
        Assert.Null(KnockaboutRules.StepForward(55, 2));       // exact count home

        var (rules, board) = NewGame();
        Put(board, Player.X, 2);
        DrawCard(rules, board, Player.X, KnockaboutRules.BackFour);
        Move(rules, board, Player.X, Cell(Player.X, 2), Cell(Player.X, 50));
        Assert.Equal(1, KnockaboutRules.TokensOn(board, Cell(Player.X, 50), Player.X));
    }

    [Fact]
    public void SplitSeven_SharedBetweenTwoTokens()
    {
        var (rules, board) = NewGame();
        Put(board, Player.X, 0);
        Put(board, Player.X, 20);
        DrawCard(rules, board, Player.X, KnockaboutRules.SplitSeven);
        Move(rules, board, Player.X, Cell(Player.X, 0), Cell(Player.X, 3));
        Assert.Equal((4, Cell(Player.X, 3)), KnockaboutRules.Split(board));
        // Only the other token can take the remaining 4.
        Assert.Equal([Cell(Player.X, 20)], rules.GetAvailableMoves(board, Player.X));
        Assert.Equal([Cell(Player.X, 24)], rules.GetValidDestinations(board, Cell(Player.X, 20), Player.X));
        Move(rules, board, Player.X, Cell(Player.X, 20), Cell(Player.X, 24));
        Assert.Equal((0, -1), KnockaboutRules.Split(board));
        Assert.Equal(Player.O, KnockaboutRules.Drawer(board));
    }

    [Fact]
    public void SplitSeven_WithOneToken_IsJustSeven()
    {
        var (rules, board) = NewGame();
        Put(board, Player.X, 0);
        DrawCard(rules, board, Player.X, KnockaboutRules.SplitSeven);
        Assert.Equal([Cell(Player.X, 7)], rules.GetValidDestinations(board, Cell(Player.X, 0), Player.X));
    }

    [Fact]
    public void TradePlaces_SwapsWithAnOpponent()
    {
        var (rules, board) = NewGame();
        Put(board, Player.X, 3);
        int theirs = Cell(Player.X, 30);
        Put(board, Player.O, StepOf(board, Player.O, theirs));
        DrawCard(rules, board, Player.X, KnockaboutRules.TradePlaces);
        var dests = rules.GetValidDestinations(board, Cell(Player.X, 3), Player.X);
        Assert.Contains(Cell(Player.X, 14), dests); // or move 11
        Assert.Contains(theirs, dests);
        var before = board.Clone();
        Move(rules, board, Player.X, Cell(Player.X, 3), theirs);
        Assert.Equal(1, KnockaboutRules.TokensOn(board, theirs, Player.X));
        Assert.Equal(1, KnockaboutRules.TokensOn(board, Cell(Player.X, 3), Player.O));
        Assert.Equal("Traded places: 4 ↔ 31", rules.Describe(before, board, Cell(Player.X, 3), theirs, Player.X));
    }

    [Fact]
    public void Knock_JumpsOutOfBaseOntoAnOpponent()
    {
        var (rules, board) = NewGame();
        int theirs = Cell(Player.X, 40);
        Put(board, Player.O, StepOf(board, Player.O, theirs));
        DrawCard(rules, board, Player.X, KnockaboutRules.Knock);
        int from = rules.GetAvailableMoves(board, Player.X)[0];
        Assert.Equal([theirs], rules.GetValidDestinations(board, from, Player.X));
        Move(rules, board, Player.X, from, theirs);
        Assert.Equal(1, KnockaboutRules.TokensOn(board, theirs, Player.X));
        Assert.Equal(4, KnockaboutRules.TokensOf(board, Player.O).Count(t => t.Step == KnockaboutRules.Base));
    }

    [Fact]
    public void Actions_DrawButton_OnThePile()
    {
        var (rules, board) = NewGame();
        var draw = Assert.Single(rules.GetActions(board, Player.X));
        Assert.Equal(KnockaboutRules.PileCell, draw.Cell);
        Assert.Equal([KnockaboutRules.HandCell], rules.GetValidDestinations(board, draw.From, Player.X));
        Assert.Throws<ArgumentException>(() => rules.ExecuteMove(board, -1, KnockaboutRules.HandCell, Player.X));
    }

    [Theory]
    [InlineData(2, Difficulty.Easy)]
    [InlineData(4, Difficulty.Hard)]
    public async Task Engine_Computers_PlayToAWin_AndReplayTheSame(int players, Difficulty difficulty)
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new KnockaboutRules(new Random(7))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.Knockabout, GameMode.CvC, difficulty, Config(players));

        for (int i = 0; i < 6000 && engine.Result == GameResult.InProgress; i++) await engine.TriggerAiMove();

        Assert.True(engine.Result.IsWin());
        var winner = engine.Result.Winner();
        Assert.Equal(4, KnockaboutRules.TokensOf(engine.Board, winner).Count(t => t.Step == LudoBoard.HomeStep));

        var history = engine.MoveHistory.ToList();
        await engine.RestoreGame(GameType.Knockabout, GameMode.CvC, difficulty, Config(players), history);
        Assert.Equal(winner, engine.Result.Winner());
    }

    [Fact]
    public async Task Variant0_BaselineMovesAndResults()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        foreach (int players in new[] { 2, 3, 4 })
        {
            var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            for (int seed = 1; seed <= 20; seed++)
            {
                var engine = new GameEngine(ai, [new TicTacToeRules(), new KnockaboutRules(new Random(seed))], Mock.Of<ILogger<GameEngine>>());
                await engine.StartGame(GameType.Knockabout, GameMode.CvC, Difficulty.Medium, Config(players));
                for (int i = 0; i < 6000 && engine.Result == GameResult.InProgress; i++)
                    await engine.TriggerAiMove();

                foreach (int move in engine.MoveHistory)
                {
                    var bytes = BitConverter.GetBytes(move);
                    hash.AppendData(bytes);
                }
                var result = (int)engine.Result;
                hash.AppendData(BitConverter.GetBytes(result));
                hash.AppendData(BitConverter.GetBytes((int)engine.Result.Winner()));
            }
            string text = Convert.ToHexString(hash.GetHashAndReset());
            Console.WriteLine($"KNOCKABOUT_V0_BASELINE {players} {text}");
            Assert.Equal(players switch
            {
                2 => "C704CAED8CBF24AE12294016EA4004EF3B9230868095F4A1321E2CD54E5A6950",
                3 => "0BAC7258D2C89FAAFED7FF628A027A5F0A2DB6C321621E18888A7A40EEC78F8C",
                _ => "9ECE4DED9A7509AAA76553F4B36272BB973ED0C3D34097E8FB1A6C89DC52104C"
            }, text);
        }
    }
}
