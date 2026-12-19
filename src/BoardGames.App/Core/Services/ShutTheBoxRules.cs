using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Shut the Box, the pub dice game, for 2 to 4 players taking a turn each at the same box. A box of
/// tiles numbered 1 to 9 (or 1 to 12, the variant) starts all open. Roll two dice and shut any open
/// tiles that add up to the roll; roll again and carry on until a roll can't be made. Your score is the
/// total of the tiles still open, and the tiles all open again for the next player. Shut every tile and
/// you have shut the box: you win at once. Otherwise, when everyone has had a turn, the lowest score
/// wins. Once the 7 and every tile above it are shut, you may roll a single die instead.
///
/// The board is a grid of <see cref="SizeFor"/> (10 for nine tiles, 13 for twelve) of which three rows
/// show: row 0 the tiles (count 0 open, 1 picked, 2 shut), row 1 the two dice and the turn cell
/// (<see cref="TurnCell"/>: owner = the player rolling, count = 100 while choosing tiles + the roll),
/// row 2 each player's score once played. A roll is <c>from = <see cref="RollFrom"/> + 10 × die + die</c>
/// (the second 0 for one die); clicking open tiles picks them, and the tiles shut when the picked ones
/// make the roll. The computer shuts a whole set at once with <c>from = <see cref="ShutFrom"/> + mask</c>.
/// </summary>
public sealed class ShutTheBoxRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.ShutTheBox;

    public const int Rows = 3, RollFrom = 120_000, ShutFrom = 121_000;
    public const int Open = 0, Picked = 1, Shut = 2, Choosing = 100;
    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly IReadOnlyList<string> Variants = ["Nine tiles", "Twelve tiles"];
    public static readonly int[] Sizes = [10, 13];

    public static int SizeFor(int variant) => Sizes[variant == 1 ? 1 : 0];

    private readonly Random _random;

    public ShutTheBoxRules() : this(new Random()) { }
    public ShutTheBoxRules(Random random) => _random = random;

    // ── Cells and state ─────────────────────────────────────────────

    private static bool IsValidBoard(Board board) => board.Size is 10 or 13 && board.Depth == 1;

    public static int Tiles(Board board) => board.Size - 1;
    public static int Tiles(int size) => size - 1;

    /// <summary>The cell of tile <paramref name="n"/> (1-based).</summary>
    public static int TileCell(int n) => n - 1;
    public static int DieCell(int size, int k) => size + k;
    public static int TurnCellOf(int size) => size + 2;
    public static int TurnCell(Board board) => TurnCellOf(board.Size);
    public static int ScoreCell(int size, Player p) => 2 * size + (int)p - 1;

    public static bool IsTile(Board board, int cell) => cell >= 0 && cell < Tiles(board);

    public static int TileState(Board board, int n) => board.GetCount(TileCell(n));

    /// <summary>The open tiles (not shut; picked ones count as open) as a mask, bit n−1 for tile n.</summary>
    public static int OpenMask(Board board)
    {
        int mask = 0;
        for (int n = 1; n <= Tiles(board); n++) if (TileState(board, n) != Shut) mask |= 1 << (n - 1);
        return mask;
    }

    public static int PickedMask(Board board)
    {
        int mask = 0;
        for (int n = 1; n <= Tiles(board); n++) if (TileState(board, n) == Picked) mask |= 1 << (n - 1);
        return mask;
    }

    public static int SumOf(int mask)
    {
        int sum = 0;
        for (int n = 1; mask != 0; n++, mask >>= 1) if ((mask & 1) != 0) sum += n;
        return sum;
    }

    public static Player ToAct(Board board) => board[TurnCell(board)];
    public static bool IsChoosing(Board board) => board.GetCount(TurnCell(board)) >= Choosing;
    public static int RollTotal(Board board) => board.GetCount(TurnCell(board)) % Choosing;

    public static (int D1, int D2) Dice(Board board) =>
        (board.GetPiece(DieCell(board.Size, 0)) == PieceType.None ? 0 : board.GetCount(DieCell(board.Size, 0)),
         board.GetPiece(DieCell(board.Size, 1)) == PieceType.None ? 0 : board.GetCount(DieCell(board.Size, 1)));

    public static int? ScoreOf(Board board, Player p) =>
        board.GetPiece(ScoreCell(board.Size, p)) == PieceType.King ? board.GetCount(ScoreCell(board.Size, p)) : null;

    /// <summary>One die may be rolled once the 7 and every tile above it are shut.</summary>
    public static bool MayRollOne(Board board) => (OpenMask(board) >> 6) == 0;

    private static int PlayersIn(Board board) => Math.Clamp(board.Players, 2, 4);

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        for (int n = 1; n <= Tiles(board); n++) Set(board, TileCell(n), Player.X, PieceType.Pawn, Open);
        Set(board, TurnCell(board), Player.X, PieceType.Queen, 0);
    }

    private static void Set(Board board, int cell, Player p, PieceType piece, int count)
    {
        board.MakeMove(cell, p, piece);
        board.SetCount(cell, count);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        var players = PlayerTurns.InPlay(PlayersIn(board));
        if (players.FirstOrDefault(p => ScoreOf(board, p) == 0) is { } shut && shut != Player.None) return shut.WinFor();
        if (players.Any(p => ScoreOf(board, p) is null)) return GameResult.InProgress;
        int best = players.Min(p => ScoreOf(board, p)!.Value);
        var low = players.Where(p => ScoreOf(board, p) == best).ToList();
        return low.Count == 1 ? low[0].WinFor() : GameResult.Draw;
    }

    private bool CanAct(Board board, Player p) =>
        IsValidBoard(board) && p != Player.None && ToAct(board) == p && CheckResult(board) == GameResult.InProgress;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => CanAct(board, player) ? [-1] : [];

    /// <summary>Whether some open tiles outside <paramref name="picked"/> add up to <paramref name="need"/>.</summary>
    private static bool CanMake(int open, int need)
    {
        if (need == 0) return true;
        if (need < 0) return false;
        for (int sub = open; sub != 0; sub = (sub - 1) & open)
            if (SumOf(sub) == need) return true;
        return false;
    }

    /// <summary>The sets of open tiles adding up to <paramref name="roll"/>.</summary>
    public static IEnumerable<int> Ways(int open, int roll)
    {
        for (int sub = open; sub != 0; sub = (sub - 1) & open)
            if (SumOf(sub) == roll) yield return sub;
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!CanAct(board, player)) return [];
        int turn = TurnCell(board);
        if (IsRoll(from)) return IsChoosing(board) || ((from - RollFrom) % 10 == 0 && !MayRollOne(board)) ? [] : [turn];
        if (IsShut(from))
            return IsChoosing(board) && PickedMask(board) == 0 && Ways(OpenMask(board), RollTotal(board)).Contains(from - ShutFrom) ? [turn] : [];
        if (from != -1) return [];
        if (!IsChoosing(board)) return [turn];
        // A tile can be picked if the picked ones and it can still be made up to the roll; a picked one can be put back.
        int open = OpenMask(board), picked = PickedMask(board), need = RollTotal(board) - SumOf(picked);
        var cells = new List<int>();
        for (int n = 1; n <= Tiles(board); n++)
        {
            int bit = 1 << (n - 1);
            if ((picked & bit) != 0) cells.Add(TileCell(n));
            else if ((open & bit) != 0 && n <= need && CanMake(open & ~picked & ~bit, need - n)) cells.Add(TileCell(n));
        }
        return cells;
    }

    public static bool IsRoll(int from) => from >= RollFrom + 10 && from <= RollFrom + 66 && (from - RollFrom) / 10 is >= 1 and <= 6 && (from - RollFrom) % 10 <= 6;
    public static bool IsShut(int from) => from > ShutFrom && from < ShutFrom + (1 << 12);

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That isn't a move open now.");
        if (IsRoll(from)) { Roll(board, player, (from - RollFrom) / 10, (from - RollFrom) % 10); return; }
        if (IsShut(from)) { ShutTiles(board, player, from - ShutFrom); return; }
        if (IsTile(board, to))
        {
            int n = to + 1;
            board.SetCount(to, TileState(board, n) == Picked ? Open : Picked);
            if (SumOf(PickedMask(board)) == RollTotal(board)) ShutTiles(board, player, PickedMask(board));
        }
    }

    private static void Roll(Board board, Player p, int d1, int d2)
    {
        Set(board, DieCell(board.Size, 0), p, PieceType.Hit, d1);
        if (d2 > 0) Set(board, DieCell(board.Size, 1), p, PieceType.Hit, d2);
        else board.UndoMove(DieCell(board.Size, 1));
        int total = d1 + d2;
        if (CanMake(OpenMask(board), total)) board.SetCount(TurnCell(board), Choosing + total);
        else EndTurn(board, p);
    }

    private static void ShutTiles(Board board, Player p, int mask)
    {
        for (int n = 1; n <= Tiles(board); n++)
            if ((mask & 1 << (n - 1)) != 0) board.SetCount(TileCell(n), Shut);
        board.SetCount(TurnCell(board), 0);
        if (OpenMask(board) == 0) EndTurn(board, p); // shut the box
    }

    /// <summary>Scores the open tiles, opens the box again and hands the dice on (or ends the game).</summary>
    private static void EndTurn(Board board, Player p)
    {
        Set(board, ScoreCell(board.Size, p), p, PieceType.King, SumOf(OpenMask(board)));
        bool over = PlayerTurns.InPlay(PlayersIn(board)).All(q => ScoreOf(board, q) is not null) || ScoreOf(board, p) == 0;
        if (over)
        {
            board.UndoMove(TurnCell(board)); // the tiles and dice stay as they ended
            return;
        }
        for (int n = 1; n <= Tiles(board); n++) board.SetCount(TileCell(n), Open);
        board.UndoMove(DieCell(board.Size, 0));
        board.UndoMove(DieCell(board.Size, 1));
        Set(board, TurnCell(board), p.Next(PlayersIn(board)), PieceType.Queen, 0);
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => 0;
    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Actions ─────────────────────────────────────────────────────

    private int Die() => _random.Next(1, 7);

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!CanAct(board, player) || IsChoosing(board)) return [];
        int turn = TurnCell(board);
        var actions = new List<GameAction> { new("🎲 Roll", RollFrom + 10 * Die() + Die(), turn, Primary: true, Cell: turn) };
        if (MayRollOne(board)) actions.Add(new GameAction("🎲 Roll one die", RollFrom + 10 * Die(), turn));
        return actions;
    }

    // ── Computer play ───────────────────────────────────────────────

    public static int Encode(int from, int to) => (from + 1) * 10000 + to;

    /// <summary>For each set of open tiles, the expected score left with the best play from here: one table per box size.</summary>
    private static readonly Dictionary<int, double[]> Expected = new();
    private static readonly object ExpectedLock = new();

    private static readonly (int Total, double P)[] TwoDice =
        Enumerable.Range(2, 11).Select(t => (t, (6 - Math.Abs(t - 7)) / 36.0)).ToArray();

    /// <summary>Best play: E[open] = the average over rolls of the best set to shut, or the open total when no set makes the roll.</summary>
    public static double[] ExpectedScores(int tiles)
    {
        lock (ExpectedLock)
        {
            if (Expected.TryGetValue(tiles, out var cached)) return cached;
            int all = 1 << tiles;
            var e = new double[all];
            for (int open = 1; open < all; open++)
            {
                double two = AfterRoll(e, open, TwoDice);
                double one = (open >> 6) == 0 ? AfterRoll(e, open, Enumerable.Range(1, 6).Select(t => (t, 1 / 6.0)).ToArray()) : double.MaxValue;
                e[open] = Math.Min(two, one);
            }
            return Expected[tiles] = e;
        }
    }

    private static double AfterRoll(double[] e, int open, (int Total, double P)[] rolls)
    {
        double sum = 0;
        foreach (var (total, p) in rolls)
        {
            double best = SumOf(open);
            foreach (var way in Ways(open, total)) best = Math.Min(best, e[open & ~way]);
            sum += p * best;
        }
        return sum;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!CanAct(board, player)) return null;
        int open = OpenMask(board), turn = TurnCell(board);
        if (!IsChoosing(board))
        {
            bool one = MayRollOne(board) && difficulty switch
            {
                Difficulty.Easy => _random.Next(2) == 0,
                Difficulty.Medium => SumOf(open) <= 6,
                _ => OneDieBetter(open, Tiles(board)),
            };
            return Encode(one ? RollFrom + 10 * Die() : RollFrom + 10 * Die() + Die(), turn);
        }
        var ways = Ways(open, RollTotal(board)).ToList();
        int pick = difficulty switch
        {
            Difficulty.Easy => ways[_random.Next(ways.Count)],
            // Medium follows the pub rule of thumb: as few tiles as possible, the highest ones.
            Difficulty.Medium => ways.OrderBy(w => BitOperations.PopCount((uint)w)).ThenByDescending(w => 31 - BitOperations.LeadingZeroCount((uint)w)).First(),
            _ => ways.OrderBy(w => ExpectedScores(Tiles(board))[open & ~w]).First(),
        };
        return Encode(ShutFrom + pick, turn);
    }

    private static bool OneDieBetter(int open, int tiles)
    {
        var e = ExpectedScores(tiles);
        return AfterRoll(e, open, Enumerable.Range(1, 6).Select(t => (t, 1 / 6.0)).ToArray()) < AfterRoll(e, open, TwoDice);
    }

    // ── Prompts and notation ────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!CanAct(board, toMove)) return null;
        int open = SumOf(OpenMask(board));
        if (!IsChoosing(board))
            return MayRollOne(board) ? $"Roll the dice, or just one die now the 7 and up are shut. Open tiles add up to {open}." : $"Roll the dice. Open tiles add up to {open}.";
        int left = RollTotal(board) - SumOf(PickedMask(board));
        return $"You rolled {RollTotal(board)}: click open tiles that add up to it{(left < RollTotal(board) ? $" ({left} still to pick)" : "")}.";
    }

    public string? DescribeResult(Board board, Func<Player, string> name)
    {
        var players = PlayerTurns.InPlay(PlayersIn(board));
        if (players.FirstOrDefault(p => ScoreOf(board, p) == 0) is { } shut && shut != Player.None) return $"{name(shut)} shut the box";
        return "Scores: " + string.Join(", ", players.Where(p => ScoreOf(board, p) is not null).OrderBy(p => ScoreOf(board, p)).Select(p => $"{name(p)} {ScoreOf(board, p)}"));
    }

    private static string Tiles(int mask, int count)
    {
        var list = Enumerable.Range(1, count).Where(n => (mask & 1 << (n - 1)) != 0).Select(n => n.ToString()).ToList();
        return list.Count == 1 ? list[0] : string.Join(" + ", list);
    }

    /// <summary>"Rolled 4 and 5", "Rolled 3 and 6: stuck, scores 17", "Shut 9", "Shut 4 + 5", "Picked the 4".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (IsRoll(from))
        {
            int d1 = (from - RollFrom) / 10, d2 = (from - RollFrom) % 10;
            string text = d2 == 0 ? $"Rolled one die: {d1}" : $"Rolled {d1} and {d2}";
            if (ScoreOf(after, mover) is { } s && ScoreOf(before, mover) is null) text += $": stuck, scores {s}";
            return text;
        }
        if (IsShut(from)) return $"Shut {Tiles(from - ShutFrom, Tiles(before))}{(ScoreOf(after, mover) == 0 ? ": shut the box!" : "")}";
        if (!IsTile(before, to)) return null;
        if (TileState(after, to + 1) == Shut)
            return $"Shut {Tiles(PickedMask(before) | 1 << to, Tiles(before))}{(ScoreOf(after, mover) == 0 ? ": shut the box!" : "")}";
        return TileState(after, to + 1) == Picked ? $"Picked the {to + 1}" : $"Put back the {to + 1}";
    }
}
