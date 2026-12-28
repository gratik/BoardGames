using BoardGames.App.Core.Hints;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;

namespace BoardGames.Tests.Core;

public class HintExplainerTests
{
    private static readonly TimeSpan Plenty = TimeSpan.FromSeconds(30);

    private static HintText Explain(IGameRules rules, Board board, Player player, int from, int to, Func<Board, Player, bool>? inCheck = null) =>
        new HintExplainer(rules) { TimeLimit = Plenty }.Explain(board, player, from, to, inCheck);

    private static Board Noughts(string cells)
    {
        var board = new Board();
        for (int i = 0; i < 9; i++)
            if (cells[i] != '.') board.MakeMove(i, cells[i] == 'X' ? Player.X : Player.O, PieceType.None);
        return board;
    }

    [Theory]
    [InlineData("XX..OO...", 2, "This wins the game.")]
    [InlineData("X...OO.X.", 3, "This stops the other side winning next move.")]
    [InlineData("X...O....", 1, "This threatens to win next turn.")]
    [InlineData(".........", 4, HintExplainer.NothingForcing)]
    public void NoughtsAndCrosses_SaysWhatTheMoveDoes(string cells, int to, string reason) =>
        Assert.Equal(reason, Explain(new TicTacToeRules(), Noughts(cells), Player.X, -1, to).Reason);

    [Fact]
    public void Chess_NamesThePieceTaken_AndTheCheck()
    {
        var rules = new ChessRules();
        var board = Empty(rules);
        Put(board, "e1", Player.X, PieceType.King);
        Put(board, "a1", Player.X, PieceType.Rook);
        Put(board, "a8", Player.O, PieceType.Knight);
        Put(board, "h8", Player.O, PieceType.King);

        var hint = Explain(rules, board, Player.X, Cell("a1"), Cell("a8"), ChessRules.IsInCheck);

        Assert.Equal("This takes a knight or bishop. It also gives check.", hint.Reason);
        Assert.Contains("a8", hint.Move);
    }

    [Fact]
    public void Chess_SaysWhenAMoveSavesAPiece()
    {
        var rules = new ChessRules();
        var board = Empty(rules);
        Put(board, "e1", Player.X, PieceType.King);
        Put(board, "d4", Player.X, PieceType.Rook);
        Put(board, "g7", Player.O, PieceType.Bishop);
        Put(board, "h8", Player.O, PieceType.King);

        Assert.Equal("This keeps a rook from being taken.", Explain(rules, board, Player.X, Cell("d4"), Cell("d2"), ChessRules.IsInCheck).Reason);
    }

    [Fact]
    public void OutOfTime_FallsBackToAnHonestLine()
    {
        var hints = new HintExplainer(new ConnectFourRules()) { TimeLimit = TimeSpan.FromTicks(1) };
        var board = new Board(new BoardConfiguration(7, 4));
        int centreDrop = (board.Size - 1) * board.Size + 3;
        Assert.Equal(HintExplainer.ComputersChoice, hints.Explain(board, Player.X, -1, centreDrop).Reason);
    }

    /// <summary>Whatever is face down or still to be rolled, a hint says nothing about it.</summary>
    [Fact]
    public void HiddenGames_OnlyPointAtTheMove()
    {
        var rules = new WhistRules();
        var board = new Board(new BoardConfiguration(WhistRules.Size, WhistRules.Size) { Players = 4 });
        rules.InitializeBoard(board);
        var deal = rules.GetActions(board, Player.X).Single();

        var hint = Explain(rules, board, Player.X, deal.From, deal.To);

        Assert.Equal(HintExplainer.ComputersChoice, hint.Reason);
        Assert.Equal($"press {deal.Label}", hint.Move);
    }

    /// <summary>Every game that can be looked into: a few moves of the computer's own play are all explained.</summary>
    [Fact]
    public void EveryOpenGame_ExplainsItsOpeningMoves()
    {
        foreach (var game in GameCatalog.All.Where(g => BoardGames.App.Core.Review.GameReviewer.Supports(g.Type)))
        {
            var rules = (IGameRules)Activator.CreateInstance(game.RulesType)!;
            var board = new Board(new BoardConfiguration(game.BoardSize, game.WinLength ?? game.BoardSize, game.Depth));
            rules.InitializeBoard(board);
            var player = Player.X;
            for (int i = 0; i < 4 && rules.CheckResult(board, player) == GameResult.InProgress; i++)
            {
                var from = rules.GetAvailableMoves(board, player);
                if (from.Count == 0) break;
                int f = from[from.Count / 2];
                var tos = rules.GetValidDestinations(board, f, player);
                if (tos.Count == 0) break;
                var hint = new HintExplainer(rules).Explain(board, player, f, tos[0]);
                Assert.True(hint.Move is { Length: > 0 } && hint.Reason.EndsWith('.') && !hint.Reason.Contains("  "), $"{game.Name}: {hint}");
                rules.ExecuteMove(board, f, tos[0], player);
                player = player == Player.X ? Player.O : Player.X;
            }
        }
    }

    /// <summary>Yoté gives no moves out of turn, so a hint can't say that nothing is at stake there.</summary>
    [Fact]
    public void Yote_AJumpTakesTwo_AndAQuietMoveClaimsNothing()
    {
        var rules = new YoteRules();
        var board = new Board(new BoardConfiguration(YoteRules.Size, YoteRules.Size));
        rules.InitializeBoard(board);
        int a3 = YoteRules.Cell(2, 0), b3 = YoteRules.Cell(2, 1), c3 = YoteRules.Cell(2, 2);
        rules.ExecuteMove(board, YoteRules.HandX, a3, Player.X);
        rules.ExecuteMove(board, YoteRules.HandO, b3, Player.O);
        HintText Hint(int from, int to) => new HintExplainer(rules) { TimeLimit = TimeSpan.FromMinutes(1) }.Explain(board, Player.X, from, to);
        Assert.Equal("This takes 2 pieces.", Hint(a3, c3).Reason);
        Assert.Equal(HintExplainer.ComputersChoice, Hint(YoteRules.HandX, YoteRules.Cell(4, 5)).Reason);
    }

    [Fact]
    public void Highstead_AStepSaysOnlyWhetherItWins()
    {
        var rules = new HighsteadRules();
        var board = new Board(new BoardConfiguration(HighsteadRules.Size, HighsteadRules.Size) { Players = 2 });
        rules.InitializeBoard(board);
        int b2 = HighsteadRules.Cell(3, 1), b3 = HighsteadRules.Cell(2, 1);
        Assert.Equal(HintExplainer.ComputersChoice, Explain(rules, board, Player.X, -1, b2).Reason);
        foreach (var (side, cell) in new[] { (Player.X, b2), (Player.X, 28), (Player.O, 0), (Player.O, 4) }) rules.ExecuteMove(board, -1, cell, side);
        board.SetCount(b2, 2);
        board.SetCount(b3, 3);
        Assert.Equal("This wins the game.", Explain(rules, board, Player.X, b2, b3).Reason);
        Assert.Equal(HintExplainer.ComputersChoice, Explain(rules, board, Player.X, b2, HighsteadRules.Cell(3, 2)).Reason);
    }

    [Fact]
    public void Senterej_WereraQuietMoveAndButtonsUseTheComputerChoice()
    {
        var rules = new SenterejRules();
        var board = new Board(new BoardConfiguration(8, 8));
        rules.InitializeBoard(board);

        var hint = Explain(rules, board, Player.X, Cell("g1"), Cell("f3"));
        Assert.Equal(HintExplainer.ComputersChoice, hint.Reason);

        rules.ExecuteMove(board, Cell("g1"), Cell("f3"), Player.X);
        var actions = rules.GetActions(board, Player.X);
        foreach (var action in actions)
        {
            var button = Explain(rules, board, Player.X, action.From, action.To);
            Assert.Equal(HintExplainer.ComputersChoice, button.Reason);
        }
    }

    [Fact]
    public void Senterej_WereraCaptureCanNameItsValue()
    {
        var rules = new SenterejRules();
        var board = new Board(new BoardConfiguration(8, 8));
        rules.InitializeBoard(board);
        for (int i = 0; i < 64; i++) board.UndoMove(i);
        board.MakeMove(Cell("e1"), Player.X, PieceType.King);
        board.SetCount(Cell("e1"), 1);
        board.MakeMove(Cell("e8"), Player.O, PieceType.King);
        board.SetCount(Cell("e8"), 1);
        board.MakeMove(Cell("a1"), Player.X, PieceType.Rook);
        board.MakeMove(Cell("a8"), Player.O, PieceType.Rook);
        board.MakeMove(Cell("b2"), Player.X, PieceType.Knight);
        board.MakeMove(Cell("b7"), Player.O, PieceType.Knight);

        var hint = Explain(rules, board, Player.X, Cell("a1"), Cell("a8"));
        Assert.Equal("This takes a rook.", hint.Reason);
    }

    [Fact]
    public void Kharbga_AskingForAnExchange_IsNotAnExtraTurn()
    {
        var rules = new KharbgaRules(new Random(1));
        var size = GameCatalog.Get(GameType.Kharbga).BoardSize;
        var board = new Board(new BoardConfiguration(size, size));
        rules.InitializeBoard(board);
        for (int k = 0; k < 200 && rules.GetActions(board, Player.O).Count == 0; k++)
        {
            var side = rules.GetAvailableMoves(board, Player.X).Count > 0 ? Player.X : Player.O;
            int move = rules.ChooseAiMove(board, side, Difficulty.Medium)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, side);
        }
        var ask = Assert.Single(rules.GetActions(board, Player.O));

        Assert.Equal(HintExplainer.ComputersChoice, Explain(rules, board, Player.O, ask.From, ask.To).Reason);
    }

    [Fact]
    public void ChineseCheckers_TwoPlayerHintNamesTheTrueStepGain()
    {
        var rules = new ChineseCheckersRules();
        var board = new Board(new BoardConfiguration(ChineseCheckersRules.GridSize, 3) { Players = 2 });
        int from = ChineseCheckersRules.Index(0, 4);
        int to = ChineseCheckersRules.Index(0, 0);
        board.MakeMove(from, Player.X, PieceType.Pawn);
        board.MakeMove(ChineseCheckersRules.Index(0, 3), Player.O, PieceType.Pawn);
        board.MakeMove(ChineseCheckersRules.Index(0, 1), Player.O, PieceType.Pawn);
        board.MakeMove(ChineseCheckersRules.Index(4, -8), Player.O, PieceType.Pawn);

        int before = ChineseCheckersRules.StepsToGoal(board, Player.X);
        var after = board.Clone();
        rules.ExecuteMove(after, from, to, Player.X);
        int gain = before - ChineseCheckersRules.StepsToGoal(after, Player.X);

        Assert.Equal($"This gains {gain} steps.", Explain(rules, board, Player.X, from, to).Reason);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(6)]
    public void ChineseCheckers_MultiPlayerHintsUseTheComputerChoice(int players)
    {
        var rules = new ChineseCheckersRules();
        var board = new Board(new BoardConfiguration(ChineseCheckersRules.GridSize, 3) { Players = players });
        int from = ChineseCheckersRules.Index(0, 4);
        board.MakeMove(from, Player.X, PieceType.Pawn);

        Assert.Equal(HintExplainer.ComputersChoice,
            Explain(rules, board, Player.X, from, ChineseCheckersRules.Index(0, 3)).Reason);
    }

    [Fact]
    public void BaoAndOmweso_MidTurnAndLayoutUseTheComputerChoice()
    {
        var bao = new BaoRules();
        var beforeBao = new Board(new BoardConfiguration(BaoRules.Size, BaoRules.Size));
        bao.InitializeBoard(beforeBao);
        for (int k = 0; k < 16; k++) beforeBao.SetCount(BaoRules.CellOf(0, k), 0);
        beforeBao.SetCount(BaoRules.CellOf(0, 1), 1);
        beforeBao.SetCount(BaoRules.HandX, 1);
        Assert.Equal(HintExplainer.ComputersChoice,
            Explain(bao, beforeBao, Player.X, BaoRules.HandX, BaoRules.CellOf(0, 1)).Reason);

        var omweso = new OmwesoRules();
        var beforeOmweso = new Board(new BoardConfiguration(OmwesoRules.Size, OmwesoRules.Size) { Variant = 5 });
        omweso.InitializeBoard(beforeOmweso);
        Assert.Equal(HintExplainer.ComputersChoice,
            Explain(omweso, beforeOmweso, Player.X, OmwesoRules.LayoutFrom, 0).Reason);
    }

    private static Board Empty(ChessRules rules)
    {
        var board = new Board(new BoardConfiguration(8, 8));
        rules.InitializeBoard(board);
        for (int i = 0; i < 64; i++) board.UndoMove(i);
        return board;
    }

    private static int Cell(string square) => (8 - (square[1] - '0')) * 8 + square[0] - 'a';

    private static void Put(Board board, string square, Player owner, PieceType piece) => board.MakeMove(Cell(square), owner, piece);
}
