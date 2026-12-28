using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// What Xiangqi and Janggi share as <see cref="IGameRules"/>: the 9×10 board (a 10×10 grid with
/// its last column unused), moves through <see cref="PalaceChess"/>, a searching computer player,
/// coordinate notation and the endings that depend on the game so far.
/// X is the bottom side and moves first (Xiangqi's Red, Janggi's Cho); O is the top side.
/// </summary>
public abstract class PalaceChessRules : IGameRules, IAiMoveProvider, IMoveNotation, IPositionHistoryRules, IPhaseDescriber
{
    public abstract GameType Type { get; }
    protected abstract PalaceChess Game { get; }

    public const int Size = PalaceChess.GridSize;
    /// <summary>Encoded "from" of a pass (Janggi); clear of every other game's special moves.</summary>
    public const int PassFrom = 200_000;

    private readonly Random _random;

    protected PalaceChessRules(Random random) => _random = random;

    protected static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    private static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;

    /// <summary>Puts a piece on row <paramref name="r"/>, column <paramref name="c"/> of the 9×10 board.</summary>
    protected static void Put(Board board, int r, int c, Player p, PieceType piece) => board.MakeMove(r * Size + c, p, piece);

    public abstract void InitializeBoard(Board board);

    // ── Results ─────────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        var s = PalaceChess.Snapshot(board);
        if (PalaceChess.KingOf(s, 1) < 0) return GameResult.OWins;
        if (PalaceChess.KingOf(s, -1) < 0) return GameResult.XWins;
        if (playerToMove is Player.X or Player.O && NoMoveLoses(s, playerToMove))
            return playerToMove == Player.X ? GameResult.OWins : GameResult.XWins;
        return GameResult.InProgress;
    }

    /// <summary>Xiangqi: a side with no legal move loses, in check or not. Janggi: only when checkmated (otherwise it passes).</summary>
    private bool NoMoveLoses(int[] s, Player toMove)
    {
        int side = PalaceChess.SideOf(toMove);
        return Game.LegalMoves(s, side).Count == 0 && (!Game.Janggi || Game.InCheck(s, side));
    }

    /// <summary>Half-moves without a capture after which the game ends (a draw in Xiangqi, a points count in Janggi).</summary>
    protected abstract int QuietLimit { get; }

    /// <summary>How a game that stops without a checkmate is decided: a draw (Xiangqi) or on points (Janggi).</summary>
    protected abstract (GameResult Result, string Reason) Undecided(int[] s, string why);

    public (GameResult Result, string Reason)? CheckHistory(IReadOnlyList<Board> positions, Player toMove)
    {
        if (positions.Count == 0 || !IsValidBoard(positions[^1])) return null;
        var board = positions[^1];
        var s = PalaceChess.Snapshot(board);
        if (PalaceChess.KingOf(s, 1) < 0 || PalaceChess.KingOf(s, -1) < 0) return null;
        int side = PalaceChess.SideOf(toMove);
        var loss = toMove == Player.X ? GameResult.OWins : GameResult.XWins;

        if (Game.LegalMoves(s, side).Count == 0)
        {
            if (Game.InCheck(s, side)) return (loss, "Checkmate");
            if (!Game.Janggi) return (loss, "Stalemate (no legal move loses)");
        }
        if (Game.Janggi && positions.Count >= 3 && Same(positions[^1], positions[^2]) && Same(positions[^2], positions[^3]))
            return Undecided(s, "Both sides passed");
        if (!Game.Janggi && !HasAttackers(s)) return (GameResult.Draw, "Neither side can attack");

        int quiet = 0;
        for (int i = positions.Count - 1; i > 0 && Pieces(positions[i]) == Pieces(positions[i - 1]); i--) quiet++;
        if (quiet >= QuietLimit) return Undecided(s, $"{QuietLimit / 2} moves without a capture");

        // Threefold repetition: the same position with the same side to move, since the last capture.
        int first = -1, seen = 1;
        for (int i = positions.Count - 3; i >= positions.Count - 1 - quiet && i >= 0; i -= 2)
            if (Same(positions[i], board)) { first = i; if (++seen == 3) break; }
        if (seen < 3) return null;
        if (!Game.Janggi && PerpetualChecker(positions, first) is Player checker)
            return (checker == Player.X ? GameResult.OWins : GameResult.XWins, "Perpetual check loses");
        return Undecided(s, "Threefold repetition");
    }

    private static int Pieces(Board b) => b.Cells.Count(c => c != Player.None);

    private static bool Same(Board a, Board b)
    {
        for (int i = 0; i < a.CellCount; i++)
            if (a[i] != b[i] || a.GetPiece(i) != b.GetPiece(i)) return false;
        return true;
    }

    /// <summary>Chariots, horses, cannons or soldiers left on either side: someone can still give mate.</summary>
    private static bool HasAttackers(int[] s) =>
        s.Any(code => Math.Abs(code) is PalaceChess.Horse or PalaceChess.Rook or PalaceChess.Cannon or PalaceChess.Pawn);

    /// <summary>
    /// Xiangqi forbids perpetual check: if, through the repeated stretch, one side checked with every
    /// move and the other didn't, the checking side loses. Otherwise the repetition is a draw.
    /// </summary>
    private Player? PerpetualChecker(IReadOnlyList<Board> positions, int from)
    {
        bool xAlways = true, oAlways = true, xMoved = false, oMoved = false;
        for (int k = from + 1; k < positions.Count; k++)
        {
            var mover = k % 2 == 1 ? Player.X : Player.O; // no passes in Xiangqi: X makes the odd moves
            bool check = Game.InCheck(PalaceChess.Snapshot(positions[k]), -PalaceChess.SideOf(mover));
            if (mover == Player.X) { xMoved = true; xAlways &= check; }
            else { oMoved = true; oAlways &= check; }
        }
        xAlways &= xMoved; oAlways &= oMoved;
        return xAlways == oAlways ? null : xAlways ? Player.X : Player.O;
    }

    // ── Moves ───────────────────────────────────────────────────────

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || player is not (Player.X or Player.O)) return [];
        var s = PalaceChess.Snapshot(board);
        return Game.LegalMoves(s, PalaceChess.SideOf(player)).Select(m => PalaceChess.ToGrid(m.From)).Distinct().ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board) || player is not (Player.X or Player.O)) return [];
        if (from == PassFrom) return CanPass(board, player) ? [0] : [];
        if (from < 0 || from >= board.CellCount || board[from] != player) return [];
        int a = PalaceChess.FromGrid(from);
        if (a < 0) return [];
        return Game.Destinations(PalaceChess.Snapshot(board), a).Select(PalaceChess.ToGrid).ToList();
    }

    /// <summary>Janggi lets a side pass when it isn't in check. Xiangqi has no passing.</summary>
    protected bool CanPass(Board board, Player player) =>
        Game.Janggi && IsValidBoard(board) && CheckResult(board, player) == GameResult.InProgress
        && !Game.InCheck(PalaceChess.Snapshot(board), PalaceChess.SideOf(player));

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (from == PassFrom && CanPass(board, player)) return;
        if (!GetValidDestinations(board, from, player).Contains(to))
            throw new ArgumentOutOfRangeException(nameof(to), $"Not a legal {Type} move.");
        var piece = board.GetPiece(from);
        if (board[to] != Player.None) board.UndoMove(to);
        board.UndoMove(from);
        board.MakeMove(to, player, piece);
    }

    public int HeuristicEvaluate(Board board, Player maximizer) =>
        IsValidBoard(board) ? Game.Evaluate(PalaceChess.Snapshot(board), PalaceChess.SideOf(maximizer)) : 0;

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    /// <summary>Is <paramref name="player"/>'s general in check (for the check sound and the hint)?</summary>
    public bool IsInCheck(Board board, Player player) =>
        IsValidBoard(board) && Game.InCheck(PalaceChess.Snapshot(board), PalaceChess.SideOf(player));

    // ── Computer play ───────────────────────────────────────────────

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board) || CheckResult(board, player) != GameResult.InProgress) return null;
        var (depth, nodes, slack) = difficulty switch
        {
            Difficulty.Easy => (1, 20_000, 250),
            Difficulty.Medium => (3, 60_000, 40),
            _ => (4, 300_000, 0),
        };
        var move = Game.BestMove(PalaceChess.Snapshot(board), PalaceChess.SideOf(player), depth, nodes, slack, _random);
        if (move is { } m) return (PalaceChess.ToGrid(m.From) + 1) * 10000 + PalaceChess.ToGrid(m.To);
        return CanPass(board, player) ? (PassFrom + 1) * 10000 : null;
    }

    // ── Notation and hints ──────────────────────────────────────────

    /// <summary>Piece letters for Move History.</summary>
    protected abstract string Letter(PieceType piece);

    /// <summary>A point as file a–i from X's left and rank 1–10 from X's side: "e1".</summary>
    public static string PointName(int cell) => $"{(char)('a' + cell % Size)}{Size - cell / Size}";

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (from == PassFrom) return "Pass";
        if (from < 0 || from >= before.CellCount) return null;
        bool capture = before[to] != Player.None;
        string text = $"{Letter(before.GetPiece(from))}{PointName(from)}{(capture ? "×" : "–")}{PointName(to)}";
        var them = Opponent(mover);
        if (IsValidBoard(after) && IsInCheck(after, them))
            text += NoMoveLoses(PalaceChess.Snapshot(after), them) ? "#" : "+";
        return text;
    }

    public virtual string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || toMove is not (Player.X or Player.O)) return null;
        return IsInCheck(board, toMove) ? "Your general is in check: move it, block, or capture the attacker." : null;
    }
}

/// <summary>
/// Xiangqi (Chinese chess) on the points of a 9×10 board, divided by the river. X is Red and moves
/// first; O is Black. Checkmate or leaving the opponent without a legal move wins; the generals
/// may never face each other on an open file; perpetual check loses; 60 moves without a capture,
/// a threefold repetition otherwise, or no attacking pieces left draws.
/// </summary>
public sealed class XiangqiRules : PalaceChessRules
{
    public XiangqiRules() : this(new Random()) { }
    public XiangqiRules(Random random) : base(random) { }

    public override GameType Type => GameType.Xiangqi;
    protected override PalaceChess Game => PalaceChess.XiangqiRules;
    protected override int QuietLimit => 120;

    public override void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        var back = new[] { PieceType.Rook, PieceType.Knight, PieceType.Elephant, PieceType.Advisor, PieceType.King,
                           PieceType.Advisor, PieceType.Elephant, PieceType.Knight, PieceType.Rook };
        for (int c = 0; c < 9; c++)
        {
            Put(board, 0, c, Player.O, back[c]);
            Put(board, 9, c, Player.X, back[c]);
        }
        foreach (int c in new[] { 1, 7 })
        {
            Put(board, 2, c, Player.O, PieceType.Cannon);
            Put(board, 7, c, Player.X, PieceType.Cannon);
        }
        for (int c = 0; c < 9; c += 2)
        {
            Put(board, 3, c, Player.O, PieceType.Pawn);
            Put(board, 6, c, Player.X, PieceType.Pawn);
        }
    }

    protected override (GameResult Result, string Reason) Undecided(int[] s, string why) => (GameResult.Draw, why);

    protected override string Letter(PieceType piece) => piece switch
    {
        PieceType.King => "K", PieceType.Advisor => "A", PieceType.Elephant => "E", PieceType.Knight => "H",
        PieceType.Rook => "R", PieceType.Cannon => "C", PieceType.Pawn => "P", _ => "",
    };
}

/// <summary>
/// Janggi (Korean chess) on the same board without a river. X is Cho (moves first), O is Han, who
/// gets 1.5 points of compensation. The palace diagonals are lines too; cannons must jump to move;
/// elephants step one straight and two diagonally; a side not in check may pass. Checkmate wins;
/// a game that stops otherwise (both pass, threefold repetition, 100 moves without a capture) is
/// decided on piece points. The board variant chooses the horse/elephant set-up for both sides.
/// </summary>
public sealed class JanggiRules : PalaceChessRules, IGameActions
{
    public JanggiRules() : this(new Random()) { }
    public JanggiRules(Random random) : base(random) { }

    public override GameType Type => GameType.Janggi;
    protected override PalaceChess Game => PalaceChess.JanggiRules;
    protected override int QuietLimit => 200;

    /// <summary>The four traditional set-ups, read from each player's own left: horse (H) and elephant (E) between chariot and guard.</summary>
    public static IReadOnlyList<(string Name, string Order)> Setups { get; } =
    [
        ("HEEH set-up", "HEEH"),
        ("EHHE set-up", "EHHE"),
        ("EHEH set-up", "EHEH"),
        ("HEHE set-up", "HEHE"),
    ];

    public override void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        var order = Setups[board.Variant >= 0 && board.Variant < Setups.Count ? board.Variant : 0].Order;
        PieceType Of(char k) => k == 'H' ? PieceType.Knight : PieceType.Elephant;

        foreach (var (p, back, kingRow, cannonRow, pawnRow) in new[] { (Player.X, 9, 8, 7, 6), (Player.O, 0, 1, 2, 3) })
        {
            Put(board, back, 0, p, PieceType.Rook);
            Put(board, back, 8, p, PieceType.Rook);
            Put(board, back, 3, p, PieceType.Advisor);
            Put(board, back, 5, p, PieceType.Advisor);
            // X's left is column 0; O sits facing X, so O's left is column 8.
            int[] cols = p == Player.X ? [1, 2, 6, 7] : [7, 6, 2, 1];
            for (int k = 0; k < 4; k++) Put(board, back, cols[k], p, Of(order[k]));
            Put(board, kingRow, 4, p, PieceType.King);
            Put(board, cannonRow, 1, p, PieceType.Cannon);
            Put(board, cannonRow, 7, p, PieceType.Cannon);
            for (int c = 0; c < 9; c += 2) Put(board, pawnRow, c, p, PieceType.Pawn);
        }
    }

    protected override (GameResult Result, string Reason) Undecided(int[] s, string why)
    {
        var (x, o) = PalaceChess.JanggiScore(s);
        double han = o + PalaceChess.JanggiBonus;
        return (x > han ? GameResult.XWins : GameResult.OWins, FormattableString.Invariant($"{why}: Cho {Counted.Of(x, "point")}, Han {han}"));
    }

    protected override string Letter(PieceType piece) => piece switch
    {
        PieceType.King => "K", PieceType.Advisor => "G", PieceType.Elephant => "E", PieceType.Knight => "H",
        PieceType.Rook => "R", PieceType.Cannon => "C", PieceType.Pawn => "P", _ => "",
    };

    public IReadOnlyList<GameAction> GetActions(Board board, Player player) =>
        CanPass(board, player) ? [new GameAction("Pass", PassFrom, 0)] : [];

    public override string? DescribePhase(Board board, Player toMove)
    {
        if (base.DescribePhase(board, toMove) is { } check) return check;
        if (!IsValidBoard(board) || toMove is not (Player.X or Player.O)) return null;
        var (x, o) = PalaceChess.JanggiScore(PalaceChess.Snapshot(board));
        return FormattableString.Invariant($"Points if the game stopped now: Cho {x}, Han {o} + {PalaceChess.JanggiBonus}. You may pass instead of moving.");
    }
}
