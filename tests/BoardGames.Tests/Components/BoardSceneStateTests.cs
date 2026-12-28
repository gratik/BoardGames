using System.Text.Json;
using BoardGames.App.Components.Game.Rendering;
using BoardGames.App.Core.Interfaces;

using BoardGames.Tests.Core;

namespace BoardGames.Tests.Components;

public class BoardSceneStateTests
{
    private static Mock<IGameEngine> Engine(IGameRules rules, Board board, GameMode mode, Player current, GameResult result = GameResult.InProgress)
    {
        var mock = new Mock<IGameEngine>();
        mock.Setup(e => e.Board).Returns(board);
        mock.Setup(e => e.Rules).Returns(rules);
        mock.Setup(e => e.GameType).Returns(rules.Type);
        mock.Setup(e => e.Mode).Returns(mode);
        mock.Setup(e => e.CurrentPlayer).Returns(current);
        mock.Setup(e => e.Result).Returns(result);
        return mock;
    }

    [Theory]
    [InlineData(GameType.Bao, BaoRules.HandX, 22)]                       // seeds in hand
    [InlineData(GameType.Mancala, 0, 4)]                                  // seeds in a pit
    public void GamesThatDrawCounts_SendThem(GameType game, int cell, int expected)
    {
        var preview = BoardSceneState.Preview(GameCatalog.Get(game));
        Assert.Equal(expected, preview.Counts[cell]);
    }

    [Fact]
    public void Shogi_SendsCounts_ForPromotionsAndHands()
    {
        Assert.NotEmpty(BoardSceneState.Preview(GameCatalog.Get(GameType.Shogi)).Counts);
    }

    [Fact]
    public void MahjongSolitaire_SendsEachTile_ForItsFace()
    {
        var rules = new MahjongSolitaireRules(new Random(1));
        var board = new Board(new BoardConfiguration(MahjongSolitaireRules.Size, MahjongSolitaireRules.Size));
        rules.ExecuteMove(board, MahjongSolitaireRules.DealFrom + 5, rules.GetValidDestinations(board, -1, Player.X)[0], Player.X);
        var state = BoardSceneState.Build(Engine(rules, board, GameMode.PvC, Player.X).Object, new(), [], null);
        Assert.All(MahjongSolitaireRules.Slots, s => Assert.Equal(MahjongSolitaireRules.TileAt(board, s.Cell) + 1, state.Counts[s.Cell]));
    }

    [Fact]
    public void AnArmyBehindACurtain_NeverReachesTheOtherSidesBrowser()
    {
        var rules = new SittuyinRules(new Random(1));
        var board = new Board(new BoardConfiguration(SittuyinRules.Size, SittuyinRules.Size) { Variant = 1 });
        rules.InitializeBoard(board);
        int king = SittuyinRules.HandCell(Player.X, 0), to = rules.GetValidDestinations(board, king, Player.X)[0];
        rules.ExecuteMove(board, king, to, Player.X);
        var engine = Engine(rules, board, GameMode.Online, Player.O);
        engine.Setup(e => e.MoveHistory).Returns([(king + 1) * 10000 + to]);

        var theirs = BoardSceneState.Build(engine.Object, new(), [], null, viewer: Player.O);
        Assert.Equal(0, theirs.Owners[to]);
        Assert.Equal((int)Player.X, theirs.Owners[king]);
        Assert.Empty(theirs.LastMove);
        var own = BoardSceneState.Build(engine.Object, new(), [], null, viewer: Player.X);
        Assert.Equal((int)Player.X, own.Owners[to]);
        engine.Setup(e => e.Result).Returns(GameResult.OWins);
        Assert.Equal((int)Player.X, BoardSceneState.Build(engine.Object, new(), [], null, viewer: Player.O).Owners[to]);
    }

    [Fact]
    public void Battleship_HidesOpponentFleet_FromTheBrowser()
    {
        var rules = new BattleshipRules();
        var board = BattleshipTests.FleetsPlaced(rules);
        var engine = Engine(rules, board, GameMode.PvP, Player.X);

        var state = BoardSceneState.Build(engine.Object, new(), [], null);

        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == Player.O)
            {
                Assert.Equal(0, state.Owners[i]);
                Assert.Equal(string.Empty, state.Pieces[i]);
            }
        }
        Assert.Contains("Carrier", state.Pieces); // own fleet is still shown
    }

    [Theory]
    [InlineData(GameMode.PvC, Player.X, GameResult.InProgress, false)] // you crack the computer's code
    [InlineData(GameMode.PvC, Player.O, GameResult.InProgress, true)]  // you set the code: you see it
    [InlineData(GameMode.CvC, Player.X, GameResult.InProgress, false)] // spectators wait for the reveal
    [InlineData(GameMode.PvC, Player.X, GameResult.OWins, true)]       // revealed when the game ends
    public void CodeBreaker_SecretCode_IsOnlyShownToTheCodeMaker(GameMode mode, Player humanSide, GameResult result, bool visible)
    {
        var rules = new CodeBreakerRules();
        var board = new Board(new BoardConfiguration(11, 3));
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, CodeBreakerRules.EncodedMoveBase + 0, CodeBreakerRules.LockCell, Player.O);
        var engine = Engine(rules, board, mode, Player.X, result);
        engine.Setup(e => e.HumanSide).Returns(humanSide);

        var state = BoardSceneState.Build(engine.Object, new(), [], null);

        for (int i = PieceVisibility.CodeBreakerSecretStart; i < PieceVisibility.CodeBreakerSecretStart + 4; i++)
            Assert.Equal(visible, state.Pieces[i] != string.Empty);
    }

    [Fact]
    public void Battleship_PvC_ShowsTheHumansFleet_EvenOnTheComputersTurn()
    {
        var rules = new BattleshipRules();
        var board = BattleshipTests.FleetsPlaced(rules);
        var engine = Engine(rules, board, GameMode.PvC, Player.O); // computer (O) to move
        engine.Setup(e => e.HumanSide).Returns(Player.X);

        var state = BoardSceneState.Build(engine.Object, new(), [], null);

        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == Player.X) Assert.NotEqual(string.Empty, state.Pieces[i]);
            if (board[i] == Player.O) Assert.Equal(string.Empty, state.Pieces[i]);
        }
    }

    [Fact]
    public void Heatmap_NormalisesScores_AndSkipsOccupiedCells()
    {
        var rules = new TicTacToeRules();
        var board = new Board();
        board.MakeMove(4, Player.X, PieceType.Mark);
        var engine = Engine(rules, board, GameMode.PvC, Player.X);
        var view = new BoardSceneState.ViewOptions
        {
            AiEvaluations = [new(0, 10), new(1, 0), new(4, 99), new(2, 5, "Fork")],
        };

        var state = BoardSceneState.Build(engine.Object, view, [], null);

        Assert.DoesNotContain(state.Heat, h => h.Index == 4);
        Assert.Equal(1.0, state.Heat.Single(h => h.Index == 0).T);
        Assert.Equal(0.0, state.Heat.Single(h => h.Index == 1).T);
        Assert.Equal("Fork", state.Heat.Single(h => h.Index == 2).Label);
    }

    [Fact]
    public void ToJson_UsesCamelCase_ForTheJavaScriptRenderer()
    {
        var engine = Engine(new TicTacToeRules(), new Board(), GameMode.PvP, Player.X);
        var json = BoardSceneState.Build(engine.Object, new() { ValidDestinations = [3], HoveredValidDestinations = [1, 3] }, [0, 1], null).ToJson();

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.Equal("TicTacToe", root.GetProperty("game").GetString());
        Assert.Equal(9, root.GetProperty("owners").GetArrayLength());
        Assert.Equal("[1,3]", root.GetProperty("validDestinations").GetRawText());
        Assert.Equal(1, root.GetProperty("currentPlayer").GetInt32());
    }

    [Fact]
    public void LastMove_DecodesTheEnginesLastMove()
    {
        var rules = new ChessRules();
        var board = new Board(new BoardConfiguration(8, 8));
        var engine = Engine(rules, board, GameMode.PvP, Player.O);
        engine.Setup(e => e.MoveHistory).Returns([(52 + 1) * 10000 + 36]); // e2–e4

        var state = BoardSceneState.Build(engine.Object, new(), [], null);

        Assert.Equal([52, 36], state.LastMove);
    }

    [Fact]
    public void LastMove_IsTheCell_ForPlacements_AndFollowsReplays()
    {
        var rules = new TicTacToeRules();
        var board = new Board();
        var engine = Engine(rules, board, GameMode.PvP, Player.O);
        engine.Setup(e => e.MoveHistory).Returns([4]);

        engine.Setup(e => e.MoveHistory).Returns([4, 0]);
        Assert.Equal([0], BoardSceneState.Build(engine.Object, new(), [], null).LastMove);
        // A replay shows the last move played so far; without a count it shows none.
        Assert.Equal([4], BoardSceneState.Build(engine.Object, new(), [], null, board: new Board(), movesPlayed: 1).LastMove);
        Assert.Empty(BoardSceneState.Build(engine.Object, new(), [], null, board: new Board(), movesPlayed: 0).LastMove);
        Assert.Empty(BoardSceneState.Build(engine.Object, new(), [], null, board: new Board()).LastMove);
    }

    /// <summary>A button's move is a number beyond the board. In a deal it is the seed, from which every hidden card could be worked out.</summary>
    [Fact]
    public void OnlyCellsOfTheBoard_ReachTheBrowser_InEveryGame()
    {
        int beyond = 0;
        foreach (var game in GameCatalog.All)
        {
            var rules = (IGameRules)Activator.CreateInstance(game.RulesType)!;
            var board = new Board(new BoardConfiguration(game.BoardSize, game.WinLength ?? game.BoardSize, game.Depth) { Players = game.PlayerCountsFor(0).Max() });
            rules.InitializeBoard(board);
            List<int> available = [.. rules.GetAvailableMoves(board, Player.X)];
            var moves = available.SelectMany(from => rules.GetValidDestinations(board, from, Player.X).Select(to => (From: from, To: to))).ToList();
            if (rules is IGameActions actions) moves.AddRange(actions.GetActions(board, Player.X).Select(a => (a.From, a.To)));
            foreach (var (from, to) in moves.DistinctBy(m => m.From))
            {
                var engine = Engine(rules, board, GameMode.Online, Player.X);
                engine.Setup(e => e.MoveHistory).Returns([(from + 1) * 10000 + to]);
                var view = new BoardSceneState.ViewOptions { Hint = from, Spotlight = [from, to], ValidDestinations = [from], HoveredValidDestinations = [to] };
                foreach (var viewer in new[] { Player.None, Player.X, Player.O })
                {
                    var state = BoardSceneState.Build(engine.Object, view, [from, .. available], null, viewer: viewer);
                    int[] sent = [.. state.LastMove, .. state.Clickable, .. state.ValidDestinations, .. state.Spotlight, state.Hint ?? 0];
                    Assert.True(sent.All(i => i < board.CellCount), $"{game.Type}: {sent.Max()} was sent after {from} → {to}");
                }
                if (from >= board.CellCount) beyond++;
            }
        }
        Assert.True(beyond > 50); // most card games deal this way
    }

    [Fact]
    public void Captured_ListsEachLostPiece_ForCaptureGames()
    {
        var rules = new ChessRules();
        var config = new BoardConfiguration(8, 8);
        var start = new Board(config);
        start.MakeMove(0, Player.O, PieceType.Rook);
        start.MakeMove(1, Player.O, PieceType.Pawn);
        start.MakeMove(63, Player.X, PieceType.Pawn);
        var now = new Board(config);
        now.MakeMove(63, Player.X, PieceType.Pawn);
        var engine = Engine(rules, now, GameMode.PvP, Player.O);
        engine.Setup(e => e.MoveHistory).Returns([10001, 20002]);
        engine.Setup(e => e.GetPositionAfter(0)).Returns((start, Player.X));

        var state = BoardSceneState.Build(engine.Object, new(), [], null);

        Assert.Equal([new(2, "Rook"), new(2, "Pawn")], state.Captured);
    }

    [Fact]
    public void Captured_InAReplay_IsCountedForTheReplayedPosition()
    {
        var rules = new ChessRules();
        var config = new BoardConfiguration(8, 8);
        var start = new Board(config);
        start.MakeMove(0, Player.O, PieceType.Rook);
        start.MakeMove(63, Player.X, PieceType.Pawn);
        var live = new Board(config); // both pieces gone by now
        var replayed = new Board(config);
        replayed.MakeMove(63, Player.X, PieceType.Pawn); // only the rook was gone at this point
        var engine = Engine(rules, live, GameMode.PvP, Player.O);
        engine.Setup(e => e.MoveHistory).Returns([10001, 20002, 30003]);
        engine.Setup(e => e.GetPositionAfter(0)).Returns((start, Player.X));

        var state = BoardSceneState.Build(engine.Object, new(), [], null, board: replayed, toMove: Player.O, movesPlayed: 1);

        Assert.Equal([new(2, "Rook")], state.Captured);
        Assert.Equal([0, 1], state.LastMove);
    }

    [Fact]
    public void Preview_BuildsEveryGamesOpeningPosition()
    {
        foreach (var game in GameCatalog.All)
        {
            var state = BoardSceneState.Preview(game);
            Assert.Equal(game.Type.ToString(), state.Game);
            Assert.False(state.Graphics.Animations);
        }
        var chess = BoardSceneState.Preview(GameCatalog.Get(GameType.Chess));
        Assert.Equal(32, chess.Pieces.Count(p => p.Length > 0));
    }

    [Fact]
    public void PicnicHidesDealShuffleAndShoppingChoices()
    {
        var rules = new PicnicRules();
        var board = new Board(new BoardConfiguration(24, 24) { Players = 6, Variant = 8 });
        rules.InitializeBoard(board);
        int deal = PicnicRules.DealFrom + 271;
        rules.ExecuteMove(board, deal, 575, Player.X);
        for (int i = 0; i < 4; i++)
        {
            board.MakeMove(PicnicRules.Offer + i, Player.P6, PieceType.Pawn);
            board.SetCount(PicnicRules.Offer + i, i + 1);
        }
        foreach (var mode in new[] { GameMode.Online, GameMode.PvP, GameMode.PvC, GameMode.CvC })
        foreach (var seat in new[] { Player.P6, Player.X, Player.None })
        {
            var engine = Engine(rules, board, mode, Player.P6);
            engine.Setup(e => e.MoveHistory).Returns([(deal + 1) * 10000 + 575]);
            var scene = BoardSceneState.Build(engine.Object, new() { Hint = PicnicRules.Offer },
                [deal, PicnicRules.Offer], null, viewer: seat);
            bool choosing = mode == GameMode.PvP || mode != GameMode.CvC && seat == Player.P6;
            Assert.Empty(scene.LastMove);
            Assert.DoesNotContain(deal, scene.Clickable);
            Assert.Equal(choosing, scene.Clickable.Contains(PicnicRules.Offer));
            Assert.Equal(choosing, scene.Hint.HasValue);
            Assert.Equal(0, scene.Counts[PicnicRules.ShuffleCell]);
            Assert.All(scene.Counts.Skip(PicnicRules.Deck).Take(128), n => Assert.Equal(0, n));
            for (int i = 0; i < 4; i++) Assert.Equal(choosing ? i + 1 : 0, scene.Counts[PicnicRules.Offer + i]);
            Assert.Equal("A hidden card", rules.Label(PicnicRules.Offer, 24, Player.P6, PieceType.Pawn, 1, false));
        }
    }

    [Theory]
    [InlineData(GameMode.PvP, Player.O, 2)]    // passed round: whoever is to act
    [InlineData(GameMode.PvP, Player.P3, 3)]
    [InlineData(GameMode.PvC, Player.P3, 1)]   // the person at the screen, whoever's turn it is
    [InlineData(GameMode.CvC, Player.O, 1)]
    public void AGameThatDrawsOnlyTheNearSeatsCards_TurnsAPassedBoardToWhoeverIsToAct(GameMode mode, Player toAct, int seat)
    {
        foreach (var type in new[] { GameType.Landfall, GameType.BranchLines, GameType.BlackthornManor, GameType.SneezingDragons, GameType.Continents, GameType.MarketTown, GameType.Whispers,
            GameType.Hanahuda, GameType.Lapidary, GameType.TileRummy, GameType.Okey101, GameType.RemiEtalat })
        {
            var entry = GameCatalog.Get(type);
            var rules = (IGameRules)Activator.CreateInstance(entry.RulesType)!;
            var board = new Board(new BoardConfiguration(entry.BoardSizeFor(0), entry.BoardSizeFor(0)) { Players = 3 });
            rules.InitializeBoard(board);
            var engine = Engine(rules, board, mode, toAct);
            engine.Setup(e => e.HumanSide).Returns(Player.X);
            Assert.Equal((type, seat), (type, BoardSceneState.Build(engine.Object, new(), [], null).Viewer));
        }
    }
}
