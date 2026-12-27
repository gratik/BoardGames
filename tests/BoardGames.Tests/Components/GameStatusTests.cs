using Bunit;
using Moq;
using BoardGames.App.Components.Game;

namespace BoardGames.Tests.Components;

public class GameStatusTests : BunitContext
{
    private static Mock<IGameEngine> CreateMock(
        GameResult result = GameResult.InProgress,
        Player currentPlayer = Player.X,
        GameMode mode = GameMode.PvP)
    {
        var mock = new Mock<IGameEngine>();
        mock.Setup(e => e.Result).Returns(result);
        mock.Setup(e => e.CurrentPlayer).Returns(currentPlayer);
        mock.Setup(e => e.Mode).Returns(mode);
        return mock;
    }

    // ── StatusText ──────────────────────────────────────────────────────────

    [Theory, InlineData(Player.None, null), InlineData(Player.X, "Evil"), InlineData(Player.O, "Good"), InlineData(Player.P3, "Good")]
    public void HomeworldsOnlyShowsTheViewingSeat(Player viewer, string? role)
    {
        var board = new Board(new BoardConfiguration(28, 28) { Players = 3, Variant = HomeworldsRules.Secret });
        var rules = new HomeworldsRules();
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, TableGame.DealFrom, 0, Player.X);
        var engine = CreateMock(mode: GameMode.Online);
        engine.SetupGet(e => e.GameType).Returns(GameType.Homeworlds);
        engine.SetupGet(e => e.Board).Returns(board);
        engine.SetupGet(e => e.Rules).Returns(rules);
        var cut = Render<GameStatus>(p => p.Add(s => s.Engine, engine.Object)
            .Add(s => s.RoleBoard, board).Add(s => s.RoleViewer, viewer)
            .Add(s => s.Players, PlayerTurns.InPlay(3).Select(x => new PlayerInfo(x, x.ToString(), "#222")).ToArray()));
        Assert.Equal(role == "Good", cut.Markup.Contains("Good"));
        Assert.Equal(role == "Evil", cut.Markup.Contains("Evil"));
    }

    [Fact]
    public void StatusText_ShowsXWins_WhenXWins()
    {
        var cut = Render<GameStatus>(p => p
            .Add(s => s.Engine, CreateMock(GameResult.XWins).Object));

        Assert.Contains("Player X wins", cut.Find(".status-text").TextContent);
    }

    [Fact]
    public void StatusText_ShowsOWins_WhenOWins()
    {
        var cut = Render<GameStatus>(p => p
            .Add(s => s.Engine, CreateMock(GameResult.OWins).Object));

        Assert.Contains("Player O wins", cut.Find(".status-text").TextContent);
    }

    [Fact]
    public void StatusText_ShowsDraw_WhenDraw()
    {
        var cut = Render<GameStatus>(p => p
            .Add(s => s.Engine, CreateMock(GameResult.Draw).Object));

        Assert.Contains("draw", cut.Find(".status-text").TextContent, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void StatusText_ShowsPlayerXTurn_InPvP_WhenXTurn()
    {
        var cut = Render<GameStatus>(p => p
            .Add(s => s.Engine, CreateMock(GameResult.InProgress, Player.X, GameMode.PvP).Object));

        Assert.Contains("Player X", cut.Find(".status-text").TextContent);
    }

    [Fact]
    public void StatusText_ShowsPlayerOTurn_InPvP_WhenOTurn()
    {
        var cut = Render<GameStatus>(p => p
            .Add(s => s.Engine, CreateMock(GameResult.InProgress, Player.O, GameMode.PvP).Object));

        Assert.Contains("Player O", cut.Find(".status-text").TextContent);
    }

    [Fact]
    public void StatusText_ShowsYourTurn_InPvC_WhenXTurn()
    {
        var cut = Render<GameStatus>(p => p
            .Add(s => s.Engine, CreateMock(GameResult.InProgress, Player.X, GameMode.PvC).Object));

        Assert.Contains("Player X's turn", cut.Find(".status-text").TextContent);
    }

    [Fact]
    public void StatusText_ShowsComputerTurn_InPvC_WhenOTurn()
    {
        var cut = Render<GameStatus>(p => p
            .Add(s => s.Engine, CreateMock(GameResult.InProgress, Player.O, GameMode.PvC).Object));

        Assert.Contains("Player O's turn", cut.Find(".status-text").TextContent);
    }

    [Fact]
    public void StatusText_ShowsThinking_WhenIsAiThinkingIsTrue()
    {
        var cut = Render<GameStatus>(p => p
            .Add(s => s.Engine, CreateMock(GameResult.InProgress, Player.X, GameMode.CvC).Object)
            .Add(s => s.IsAiThinking, true));

        Assert.Contains("thinking", cut.Find(".status-text").TextContent, StringComparison.OrdinalIgnoreCase);
    }

    // ── StatusIcon ───────────────────────────────────────────────────────────

    [Fact]
    public void StatusIcon_IsTrophy_WhenXWins()
    {
        var cut = Render<GameStatus>(p => p
            .Add(s => s.Engine, CreateMock(GameResult.XWins).Object));

        Assert.Contains("🏆", cut.Find(".status-icon").TextContent);
    }

    [Fact]
    public void StatusIcon_IsTrophy_WhenOWins()
    {
        var cut = Render<GameStatus>(p => p
            .Add(s => s.Engine, CreateMock(GameResult.OWins).Object));

        Assert.Contains("🏆", cut.Find(".status-icon").TextContent);
    }

    [Fact]
    public void StatusIcon_IsHandshake_WhenDraw()
    {
        var cut = Render<GameStatus>(p => p
            .Add(s => s.Engine, CreateMock(GameResult.Draw).Object));

        Assert.Contains("🤝", cut.Find(".status-icon").TextContent);
    }

    [Fact]
    public void StatusIcon_IsX_WhenXTurn()
    {
        var cut = Render<GameStatus>(p => p
            .Add(s => s.Engine, CreateMock(GameResult.InProgress, Player.X).Object));

        Assert.Contains("✖️", cut.Find(".status-icon").TextContent);
    }

    [Fact]
    public void StatusIcon_IsO_WhenOTurn()
    {
        var cut = Render<GameStatus>(p => p
            .Add(s => s.Engine, CreateMock(GameResult.InProgress, Player.O).Object));

        Assert.Contains("⭕", cut.Find(".status-icon").TextContent);
    }

    // ── StatusClass ──────────────────────────────────────────────────────────

    [Fact]
    public void StatusClass_IsStatusWinX_WhenXWins()
    {
        var cut = Render<GameStatus>(p => p
            .Add(s => s.Engine, CreateMock(GameResult.XWins).Object));

        var classes = cut.Find(".status").ClassList;
        Assert.Contains("status-win", classes);
        Assert.Contains("status-x", classes);
    }

    [Fact]
    public void StatusClass_IsStatusWinO_WhenOWins()
    {
        var cut = Render<GameStatus>(p => p
            .Add(s => s.Engine, CreateMock(GameResult.OWins).Object));

        var classes = cut.Find(".status").ClassList;
        Assert.Contains("status-win", classes);
        Assert.Contains("status-o", classes);
    }

    [Fact]
    public void StatusClass_IsStatusDraw_WhenDraw()
    {
        var cut = Render<GameStatus>(p => p
            .Add(s => s.Engine, CreateMock(GameResult.Draw).Object));

        Assert.Contains("status-draw", cut.Find(".status").ClassList);
    }

    [Fact]
    public void StatusClass_IsStatusPlaying_WhenInProgress()
    {
        var cut = Render<GameStatus>(p => p
            .Add(s => s.Engine, CreateMock(GameResult.InProgress).Object));

        Assert.Contains("status-playing", cut.Find(".status").ClassList);
    }

    // ── Player plates, move count and captures ──────────────────────────────

    [Fact]
    public void ActivePlate_IsThePlayerToMove()
    {
        var cut = Render<GameStatus>(p => p
            .Add(s => s.Engine, CreateMock(currentPlayer: Player.O).Object));

        Assert.Contains("plate-active", cut.Find(".plate-o").ClassList);
        Assert.Contains("plate-waiting", cut.Find(".plate-x").ClassList);
    }

    [Fact]
    public void MoveCount_IsShown_OnceMovesAreMade()
    {
        var mock = CreateMock();
        mock.Setup(e => e.MoveHistory).Returns([4, 0, 8]);
        var cut = Render<GameStatus>(p => p.Add(s => s.Engine, mock.Object));

        Assert.Equal("3 moves", cut.Find(".status-moves").TextContent);
    }

    [Fact]
    public void Captures_AreShownOnTheCapturingPlayersPlate()
    {
        var config = new BoardConfiguration(8, 8);
        var start = new Board(config);
        start.MakeMove(0, Player.O, PieceType.Knight);
        start.MakeMove(63, Player.X, PieceType.Pawn);
        var now = new Board(config);
        now.MakeMove(63, Player.X, PieceType.Pawn);

        var mock = CreateMock();
        mock.Setup(e => e.GameType).Returns(GameType.Chess);
        mock.Setup(e => e.MoveHistory).Returns([1]);
        mock.Setup(e => e.Board).Returns(now);
        mock.Setup(e => e.GetPositionAfter(0)).Returns((start, Player.X));
        var cut = Render<GameStatus>(p => p.Add(s => s.Engine, mock.Object));

        Assert.Equal("♞", cut.Find(".plate-x .capture").TextContent.Trim());
        Assert.Empty(cut.FindAll(".plate-o .capture"));
    }

    [Theory]
    [InlineData(GameType.Chess, Player.X, "♔")]
    [InlineData(GameType.Chess, Player.O, "♚")]
    [InlineData(GameType.Go, Player.X, "⚫")]
    [InlineData(GameType.Mancala, Player.O, "🫘")]
    public void TurnIcon_IsTheGamesOwnPiece(GameType game, Player toMove, string glyph)
    {
        var mock = CreateMock(currentPlayer: toMove);
        mock.Setup(e => e.GameType).Returns(game);
        var cut = Render<GameStatus>(p => p.Add(s => s.Engine, mock.Object));

        Assert.Equal(glyph, cut.Find(".status-icon").TextContent.Trim());
    }

    [Fact]
    public void PlainShapeIcons_AreTintedInThePlayersColour()
    {
        var mock = CreateMock(currentPlayer: Player.O);
        mock.Setup(e => e.GameType).Returns(GameType.ConnectFour);
        var cut = Render<GameStatus>(p => p.Add(s => s.Engine, mock.Object).Add(s => s.PlayerOColor, "#123456"));

        Assert.Contains("color:#123456", cut.Find(".status-icon").GetAttribute("style"));
    }

    [Fact]
    public void GoStones_InPlayerColours_ShowATintedDisc()
    {
        var mock = CreateMock(currentPlayer: Player.X);
        mock.Setup(e => e.GameType).Returns(GameType.Go);
        var cut = Render<GameStatus>(p => p.Add(s => s.Engine, mock.Object).Add(s => s.TraditionalStones, false).Add(s => s.PlayerXColor, "#abcdef"));

        Assert.Equal("●", cut.Find(".status-icon").TextContent.Trim());
        Assert.Contains("color:#abcdef", cut.Find(".status-icon").GetAttribute("style"));
    }

    // ── More than two players ───────────────────────────────────────────────

    private static readonly IReadOnlyList<PlayerInfo> FourPlayers =
    [
        new(Player.X, "Ann", "#1976d2"), new(Player.O, "Bob", "#d32f2f"),
        new(Player.P3, "Cat", "#2e9d4f"), new(Player.P4, "Dan", "#e0a800"),
    ];

    [Fact]
    public void MultiPlayer_ShowsAPlateForEveryone_AndTheThirdPlayersTurn()
    {
        var cut = Render<GameStatus>(p => p
            .Add(s => s.Engine, CreateMock(currentPlayer: Player.P3).Object)
            .Add(s => s.PlayerXName, "Ann").Add(s => s.PlayerOName, "Bob")
            .Add(s => s.Players, FourPlayers));

        Assert.Equal(4, cut.FindAll(".player-plate").Count);
        Assert.Contains("Cat's turn", cut.Find(".status-text").TextContent);
        Assert.Contains("Cat", cut.Find(".plate-active").TextContent);
    }

    [Fact]
    public void MultiPlayer_NamesTheWinner()
    {
        var cut = Render<GameStatus>(p => p
            .Add(s => s.Engine, CreateMock(GameResult.P4Wins).Object)
            .Add(s => s.Players, FourPlayers));

        Assert.Contains("Dan wins", cut.Find(".status-text").TextContent);
        Assert.Contains("Dan", cut.Find(".plate-won").TextContent);
    }
}
