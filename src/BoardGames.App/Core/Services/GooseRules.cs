using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// The Game of Goose, the European race game printed since the 1500s, for 2 to 6 players. Tokens
/// race round a spiral of 63 squares, two dice at a time; there are no choices, only the squares:
/// <list type="bullet">
/// <item>Geese (5, 9, 14, 18, 23, 27, 32, 36, 41, 45, 50, 54, 59) move you on again by your throw.</item>
/// <item>A first throw of 6 and 3 goes straight to 26, and 5 and 4 to 53 (otherwise the geese would
/// carry a 9 all the way home).</item>
/// <item>The bridge (6) takes you to 12; the maze (42) sends you back to 30; death (58) back to the start.</item>
/// <item>The inn (19) costs a turn. The well (31) and the prison (52) hold you until someone else
/// lands there and takes your place.</item>
/// <item>63 needs the exact throw: the rest of it counts back from 63 (and a goose then sends you back further).</item>
/// </list>
///
/// Board cells: a 9×9 grid with 8 columns in play (<see cref="BoardShape"/>). Squares 0 (the start)
/// to 63 spiral inwards round the top 8×8, from the bottom-left corner. A square's count is a
/// bitmask of the players on it (bit k = player k+1); everyone begins on square 0. The last row
/// keeps the turn: <see cref="DiceCell"/> shows the last throw (owner = thrower, count = 10·d1 + d2),
/// <see cref="RollerCell"/> says who rolls next, and each player's status cell holds the turns they
/// still miss at the inn, or <see cref="Waiting"/> in the well or prison.
/// A roll is a move <c>from = <see cref="RollFrom"/> + 10·d1 + d2</c>, <c>to = the cell the token ends on</c>.
/// </summary>
public sealed class GooseRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.Goose;

    public const int BoardDimension = 9;
    public const int Columns = 8;
    public const int LastSquare = 63;
    public const int RollFrom = 200_000;
    public const int DiceCell = 72, RollerCell = 73;
    public const int Waiting = 100;
    public const int Bridge = 6, BridgeTo = 12, Inn = 19, Well = 31, Maze = 42, MazeTo = 30, Prison = 52, Death = 58;
    public static readonly int[] PlayerCounts = [2, 3, 4, 5, 6];
    public static readonly IReadOnlySet<int> Geese = new HashSet<int> { 5, 9, 14, 18, 23, 27, 32, 36, 41, 45, 50, 54, 59 };

    private readonly Random _random;

    public GooseRules() : this(new Random()) { }

    public GooseRules(Random random) => _random = random;

    // ── Squares and cells ───────────────────────────────────────────

    /// <summary>Cells of squares 0–63: a spiral inwards from the bottom-left corner of the 8×8.</summary>
    private static readonly int[] Spiral = BuildSpiral();

    private static int[] BuildSpiral()
    {
        var cells = new List<int>();
        int top = 0, bottom = 7, left = 0, right = 7;
        while (top <= bottom && left <= right)
        {
            for (int c = left; c <= right; c++) cells.Add(bottom * BoardDimension + c);
            bottom--;
            for (int r = bottom; r >= top; r--) cells.Add(r * BoardDimension + right);
            right--;
            if (top <= bottom) { for (int c = right; c >= left; c--) cells.Add(top * BoardDimension + c); top++; }
            if (left <= right) { for (int r = top; r <= bottom; r++) cells.Add(r * BoardDimension + left); left++; }
        }
        return [.. cells];
    }

    public static int CellOf(int square) => Spiral[Math.Clamp(square, 0, LastSquare)];

    /// <summary>The square (0–63) at <paramref name="cell"/>, or -1 off the track.</summary>
    public static int SquareAt(int cell) => Array.IndexOf(Spiral, cell);

    public static int StatusCell(Player p) => RollerCell + (int)p;

    private static int Bit(Player p) => 1 << ((int)p - 1);

    /// <summary>Where <paramref name="player"/> is: 0 (the start) to 63.</summary>
    public static int SquareOf(Board board, Player player)
    {
        for (int s = 0; s <= LastSquare; s++)
            if ((board.GetCount(CellOf(s)) & Bit(player)) != 0) return s;
        return 0;
    }

    public static IReadOnlyList<Player> PlayersOn(Board board, int square) =>
        PlayerTurns.InPlay(Players(board)).Where(p => (board.GetCount(CellOf(square)) & Bit(p)) != 0).ToList();

    private static void SetMask(Board board, int cell, int mask)
    {
        if (mask == 0) { board.UndoMove(cell); return; }
        int lowest = Enumerable.Range(1, PlayerTurns.Max).First(i => (mask & (1 << (i - 1))) != 0);
        board.MakeMove(cell, (Player)lowest, PieceType.Pawn);
        board.SetCount(cell, mask);
    }

    private static void Place(Board board, Player p, int from, int to)
    {
        SetMask(board, CellOf(from), board.GetCount(CellOf(from)) & ~Bit(p));
        SetMask(board, CellOf(to), board.GetCount(CellOf(to)) | Bit(p));
    }

    /// <summary>Turns <paramref name="p"/> still misses at the inn, or <see cref="Waiting"/> in the well or prison.</summary>
    public static int Status(Board board, Player p) => board.GetCount(StatusCell(p));

    /// <summary>A player's status cell is owned by them for the whole game (count 0 = free to roll), so empty ones belong to nobody playing.</summary>
    private static void SetStatus(Board board, Player p, int status)
    {
        board.MakeMove(StatusCell(p), p, PieceType.Mark);
        board.SetCount(StatusCell(p), status);
    }

    public static Player Roller(Board board) => board[RollerCell];
    private static void SetRoller(Board board, Player p) => board.MakeMove(RollerCell, p, PieceType.Mark);

    public static bool IsRoll(int from) => from >= RollFrom + 11 && from <= RollFrom + 66 && (from - RollFrom) % 10 is >= 1 and <= 6;

    private static int Players(Board board) => Math.Clamp(board.Players, 2, 6);
    private static bool IsValidBoard(Board board) => board.Size == BoardDimension && board.Depth == 1;
    private static bool InGame(Board board, Player p) => p != Player.None && (int)p <= Players(board);

    // ── The squares' effects ────────────────────────────────────────

    /// <summary>One stage of a throw's journey: the square reached, and why it moved on ("goose", "bridge"…) if it did.</summary>
    public readonly record struct Stage(int Square, string? Note);

    /// <summary>Where a token on <paramref name="start"/> goes with a throw of <paramref name="d1"/> and <paramref name="d2"/>, stage by stage.</summary>
    public static List<Stage> Journey(int start, int d1, int d2)
    {
        int total = d1 + d2;
        var stages = new List<Stage>();
        if (start == 0 && total == 9)
        {
            stages.Add(new Stage(Math.Max(d1, d2) == 6 ? 26 : 53, "first throw of 9"));
            return stages;
        }
        int at = start, dir = 1;
        for (int guard = 0; guard < 20; guard++)
        {
            int to = at + dir * total;
            if (to > LastSquare) { to = 2 * LastSquare - to; dir = -1; } // the rest of the throw counts back from 63
            if (Geese.Contains(to)) { stages.Add(new Stage(to, "goose")); at = to; continue; }
            stages.Add(new Stage(to, null));
            switch (to)
            {
                case Bridge: stages.Add(new Stage(BridgeTo, "bridge")); break;
                case Maze: stages.Add(new Stage(MazeTo, "maze")); break;
                case Death: stages.Add(new Stage(0, "death")); break;
            }
            break;
        }
        return stages;
    }

    public static int Destination(int start, int d1, int d2) => Journey(start, d1, d2)[^1].Square;

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        SetMask(board, CellOf(0), (1 << Players(board)) - 1);
        foreach (var p in PlayerTurns.InPlay(Players(board))) SetStatus(board, p, 0);
        SetRoller(board, Player.X);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) => Result(board);

    private static GameResult Result(Board board)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        var home = PlayersOn(board, LastSquare);
        return home.Count > 0 ? home[0].WinFor() : GameResult.InProgress;
    }

    private static bool CanRoll(Board board, Player p) =>
        IsValidBoard(board) && InGame(board, p) && Roller(board) == p && Result(board) == GameResult.InProgress;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => CanRoll(board, player) ? [-1] : [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!CanRoll(board, player)) return [];
        if (from == -1) return [CellOf(SquareOf(board, player))];
        if (IsRoll(from)) return [CellOf(Destination(SquareOf(board, player), (from - RollFrom) / 10, (from - RollFrom) % 10))];
        return [];
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!IsRoll(from)) throw new ArgumentException("Roll the dice with an encoded roll move.", nameof(from));
        if (!CanRoll(board, player)) throw new InvalidOperationException("This player can't roll now.");
        int d1 = (from - RollFrom) / 10, d2 = (from - RollFrom) % 10;
        board.MakeMove(DiceCell, player, PieceType.Hit);
        board.SetCount(DiceCell, d1 * 10 + d2);

        int start = SquareOf(board, player), end = Destination(start, d1, d2);
        if (end != start) Place(board, player, start, end);
        if (end is Well or Prison)
        {
            // Whoever was waiting here is free; the newcomer takes their place.
            foreach (var other in PlayersOn(board, end).Where(o => o != player && Status(board, o) == Waiting))
                SetStatus(board, other, 0);
            SetStatus(board, player, Waiting);
        }
        else if (end == Inn) SetStatus(board, player, 1);

        if (Result(board) != GameResult.InProgress) { board.UndoMove(RollerCell); return; }
        PassTurn(board, player);
    }

    /// <summary>
    /// Hands the dice round the table: a player at the inn misses this turn, and one waiting in the
    /// well or prison misses every turn. If everyone is waiting, nobody could ever free them, so the
    /// next of them climbs out and rolls.
    /// </summary>
    private static void PassTurn(Board board, Player player)
    {
        int n = Players(board);
        var next = player;
        for (int tried = 0; tried < 4 * n; tried++)
        {
            next = next.Next(n);
            int status = Status(board, next);
            if (status == 0) { SetRoller(board, next); return; }
            if (status != Waiting) SetStatus(board, next, status - 1);
        }
        next = player.Next(n);
        SetStatus(board, next, 0);
        SetRoller(board, next);
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int mine = SquareOf(board, maximizer);
        int best = PlayerTurns.InPlay(Players(board)).Where(p => p != maximizer).Select(p => SquareOf(board, p)).DefaultIfEmpty(0).Max();
        return mine - best;
    }

    // ── Dice ────────────────────────────────────────────────────────

    public static int EncodeRoll(Board board, Player player, int d1, int d2) =>
        (RollFrom + d1 * 10 + d2 + 1) * 10000 + CellOf(Destination(SquareOf(board, player), d1, d2));

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty) =>
        CanRoll(board, player) ? EncodeRoll(board, player, _random.Next(1, 7), _random.Next(1, 7)) : null;

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!CanRoll(board, player)) return [];
        int d1 = _random.Next(1, 7), d2 = _random.Next(1, 7);
        int square = SquareOf(board, player);
        return [new GameAction("🎲 Roll", RollFrom + d1 * 10 + d2, CellOf(Destination(square, d1, d2)), Primary: true, Cell: CellOf(square))];
    }

    // ── Prompts and notation ────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!CanRoll(board, toMove)) return null;
        int square = SquareOf(board, toMove);
        if (square == 0) return "Roll the two dice to set off. A first throw of 9 jumps ahead: 6 and 3 to square 26, 5 and 4 to 53.";
        if (LastSquare - square <= 12) return $"On square {square}: you need exactly {LastSquare - square} to reach 63; the rest counts back.";
        return $"On square {square}. Roll the dice.";
    }

    private static string Name(Player p) => p switch { Player.X => "X", Player.O => "O", _ => $"player {(int)p}" };

    /// <summary>"Rolled 2+3: 4 → 9, goose → 14, goose → 19 (the inn: miss a turn)", "Rolled 1+2: 55 → 58, death → start", "Rolled 6+3: start → 26 (first throw of 9)".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsRoll(from) || !IsValidBoard(before)) return null;
        int d1 = (from - RollFrom) / 10, d2 = (from - RollFrom) % 10;
        int start = SquareOf(before, mover);
        string Where(int s) => s == 0 ? "start" : s.ToString();
        var text = $"Rolled {d1}+{d2}: {Where(start)}";
        bool afterGoose = false;
        foreach (var stage in Journey(start, d1, d2))
        {
            text += afterGoose ? $", goose → {Where(stage.Square)}"
                : stage.Note is "bridge" or "maze" or "death" ? $", {stage.Note} → {Where(stage.Square)}"
                : $" → {Where(stage.Square)}";
            afterGoose = stage.Note == "goose";
        }
        int end = Destination(start, d1, d2);
        text += end switch
        {
            Inn => " (the inn: miss a turn)",
            Well => " (the well)",
            Prison => " (the prison)",
            26 or 53 when start == 0 && d1 + d2 == 9 => " (first throw of 9)",
            _ => "",
        };
        foreach (var other in PlayerTurns.InPlay(Players(before)).Where(o => o != mover))
        {
            int was = Status(before, other), now = Status(after, other);
            if (was == Waiting && now == 0 && end is Well or Prison && SquareOf(after, other) == end) text += $"; {Name(other)} is freed";
            else if (was is > 0 and < Waiting && now < was) text += $"; {Name(other)} misses a turn";
        }
        return text;
    }
}
