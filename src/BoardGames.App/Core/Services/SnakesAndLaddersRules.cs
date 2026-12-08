using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Snakes and Ladders for 2 to 6 players on a 10×10 board of squares numbered 1–100, winding up
/// from the bottom-left (row 1 runs left to right, row 2 right to left, and so on). Everyone starts
/// off the board; each turn is one roll of a die. Land at the foot of a ladder to climb it, on a
/// snake's head to slide down it. The first to land exactly on 100 wins; a roll that would go past
/// 100 is lost and the token stays put.
///
/// Board cells: each square's count is a bitmask of the players on it (bit k = player k+1), and its
/// owner is one of them, so the square shows a token. A player not on any square is still at the start.
/// A roll is a move <c>from = <see cref="RollFrom"/> + die</c>, <c>to = the square the token ends on</c>
/// (after any snake or ladder), so replays, undo and online games reproduce the same rolls. The rules
/// keep no turn state: every player always has a roll to make, so the engine passes the turn round the table.
/// </summary>
public sealed class SnakesAndLaddersRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.SnakesAndLadders;

    public const int BoardDimension = 10;
    public const int LastSquare = 100;
    public const int RollFrom = 200_000;
    public static readonly int[] PlayerCounts = [2, 3, 4, 5, 6];

    /// <summary>Ladders (foot → top) and snakes (head → tail), by square number.</summary>
    public static readonly IReadOnlyDictionary<int, int> Ladders = new Dictionary<int, int>
    {
        [3] = 22, [8] = 30, [17] = 44, [28] = 55, [36] = 57, [50] = 69, [63] = 82, [71] = 92,
    };

    public static readonly IReadOnlyDictionary<int, int> Snakes = new Dictionary<int, int>
    {
        [25] = 6, [34] = 12, [48] = 26, [62] = 19, [66] = 46, [77] = 58, [87] = 64, [93] = 73, [98] = 79,
    };

    private readonly Random _random;

    public SnakesAndLaddersRules() : this(new Random()) { }

    public SnakesAndLaddersRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == BoardDimension && board.Depth == 1;

    // ── Squares and cells ───────────────────────────────────────────

    /// <summary>The cell for square 1–100: row 1 is the bottom row, and rows alternate direction.</summary>
    public static int CellOf(int square)
    {
        if (square is < 1 or > LastSquare) throw new ArgumentOutOfRangeException(nameof(square));
        int r = (square - 1) / BoardDimension, k = (square - 1) % BoardDimension;
        int col = r % 2 == 0 ? k : BoardDimension - 1 - k;
        return (BoardDimension - 1 - r) * BoardDimension + col;
    }

    /// <summary>The square number (1–100) shown on a cell.</summary>
    public static int SquareOf(int cell)
    {
        int r = BoardDimension - 1 - cell / BoardDimension, col = cell % BoardDimension;
        int k = r % 2 == 0 ? col : BoardDimension - 1 - col;
        return r * BoardDimension + k + 1;
    }

    private static int Bit(Player p) => 1 << ((int)p - 1);

    /// <summary>Where <paramref name="player"/> is: 1–100, or 0 while still at the start.</summary>
    public static int SquareOf(Board board, Player player)
    {
        for (int cell = 0; cell < BoardDimension * BoardDimension; cell++)
            if ((board.GetCount(cell) & Bit(player)) != 0) return SquareOf(cell);
        return 0;
    }

    /// <summary>The players on a cell, in turn order.</summary>
    public static IReadOnlyList<Player> PlayersOn(Board board, int cell) =>
        Enumerable.Range(1, PlayerTurns.Max).Where(i => (board.GetCount(cell) & (1 << (i - 1))) != 0).Select(i => (Player)i).ToList();

    private static void SetMask(Board board, int cell, int mask)
    {
        if (mask == 0) { board.UndoMove(cell); return; }
        int lowest = Enumerable.Range(1, PlayerTurns.Max).First(i => (mask & (1 << (i - 1))) != 0);
        board.MakeMove(cell, (Player)lowest, PieceType.Pawn);
        board.SetCount(cell, mask);
    }

    private static void Place(Board board, Player player, int from, int to)
    {
        if (from > 0) SetMask(board, CellOf(from), board.GetCount(CellOf(from)) & ~Bit(player));
        if (to > 0) SetMask(board, CellOf(to), board.GetCount(CellOf(to)) | Bit(player));
    }

    /// <summary>Where a token on <paramref name="square"/> ends after rolling <paramref name="die"/>.</summary>
    public static int Destination(int square, int die)
    {
        int to = square + die;
        if (to > LastSquare) return square; // must land exactly on 100
        if (Ladders.TryGetValue(to, out var top)) return top;
        if (Snakes.TryGetValue(to, out var tail)) return tail;
        return to;
    }

    /// <summary>The cell a roll "starts" from: the token's square, or square 1 for a token still at the start.</summary>
    private static int RollCell(Board board, Player p) => CellOf(Math.Max(1, SquareOf(board, p)));

    public static bool IsRoll(int from) => from > RollFrom && from <= RollFrom + 6;

    private static bool InGame(Board board, Player p) => p != Player.None && (int)p <= board.Players;

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        // Everyone starts off the board, so there is nothing to place.
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        var home = PlayersOn(board, CellOf(LastSquare));
        return home.Count > 0 ? home[0].WinFor() : GameResult.InProgress;
    }

    private bool CanRoll(Board board, Player p) =>
        IsValidBoard(board) && InGame(board, p) && CheckResult(board) == GameResult.InProgress;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => CanRoll(board, player) ? [-1] : [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!CanRoll(board, player)) return [];
        if (from == -1) return [RollCell(board, player)];
        if (IsRoll(from)) return [CellOf(Math.Max(1, Destination(SquareOf(board, player), from - RollFrom)))];
        return [];
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!IsRoll(from)) throw new ArgumentException("Roll the die with an encoded roll move.", nameof(from));
        if (!CanRoll(board, player)) throw new InvalidOperationException("This player can't roll now.");
        int square = SquareOf(board, player);
        int end = Destination(square, from - RollFrom);
        if (end != square) Place(board, player, square, end);
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int mine = SquareOf(board, maximizer);
        int best = PlayerTurns.InPlay(board.Players).Where(p => p != maximizer).Select(p => SquareOf(board, p)).DefaultIfEmpty(0).Max();
        return mine - best;
    }

    // ── Dice ────────────────────────────────────────────────────────

    /// <summary>A roll move for a die of <paramref name="die"/>, encoded the way the engine stores moves.</summary>
    public static int EncodeRoll(Board board, Player player, int die) =>
        (RollFrom + die + 1) * 10000 + CellOf(Math.Max(1, Destination(SquareOf(board, player), die)));

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty) =>
        CanRoll(board, player) ? EncodeRoll(board, player, _random.Next(1, 7)) : null;

    /// <summary>Rolling is a button (or a click on your token); the number is rolled here and recorded with the move.</summary>
    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!CanRoll(board, player)) return [];
        int die = _random.Next(1, 7);
        int square = SquareOf(board, player);
        return [new GameAction("🎲 Roll", RollFrom + die, CellOf(Math.Max(1, Destination(square, die))), Primary: true, Cell: RollCell(board, player))];
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!CanRoll(board, toMove)) return null;
        int square = SquareOf(board, toMove);
        return square == 0
            ? "Roll the die to enter the board."
            : LastSquare - square <= 6
                ? $"On square {square}: you need exactly {LastSquare - square} to finish."
                : $"On square {square}. Roll the die.";
    }

    /// <summary>"Rolled 4: 17 → 21", "Rolled 5: 3 → 8, ladder up to 30", "Rolled 6: needs exactly 2, stays on 98".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsRoll(from)) return null;
        int die = from - RollFrom;
        int start = SquareOf(before, mover), landed = start + die, end = SquareOf(after, mover);
        string Where(int s) => s == 0 ? "start" : s.ToString();
        if (landed > LastSquare) return $"Rolled {die}: needs exactly {LastSquare - start}, stays on {start}";
        if (Ladders.ContainsKey(landed)) return $"Rolled {die}: {Where(start)} → {landed}, ladder up to {end}";
        if (Snakes.ContainsKey(landed)) return $"Rolled {die}: {Where(start)} → {landed}, snake down to {end}";
        return $"Rolled {die}: {Where(start)} → {end}";
    }
}
