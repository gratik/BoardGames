using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Battleship on two 10×10 grids (board depth 2): layer 0 is X's ocean, layer 1 is O's.
///
/// Phases:
/// <list type="number">
///   <item>X places a fleet on layer 0, then O places on layer 1. Each click places the next ship
///   (largest first) starting at that square: across if it fits, otherwise down. Clicking the
///   first square of the ship just placed rotates it. A whole random fleet is one encoded move:
///   <c>from = <see cref="RandomFleetBase"/> + seed</c>.</item>
///   <item>Players take turns firing at the other grid. Hits and misses are marked on the
///   target grid, owned by the shooter.</item>
/// </list>
/// </summary>
public sealed class BattleshipRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.Battleship;

    public const int Dimension = 10;
    private const int LayerCells = Dimension * Dimension;
    public const int RandomFleetBase = 100_000;
    private const int MaxSeed = 99_999;

    /// <summary>Ships in placement order with their lengths.</summary>
    public static readonly (PieceType Ship, int Length)[] Fleet =
    [
        (PieceType.Carrier, 5),
        (PieceType.Battleship, 4),
        (PieceType.Cruiser, 3),
        (PieceType.Submarine, 3),
        (PieceType.Destroyer, 2),
    ];

    private static readonly int FleetCells = Fleet.Sum(f => f.Length);

    private readonly Random _random;

    public BattleshipRules() : this(new Random()) { }

    public BattleshipRules(Random random) => _random = random;

    /// <summary>Both oceans start empty; fleets are placed as the opening moves.</summary>
    public void InitializeBoard(Board board) { }

    public static int LayerOf(Player player) => player == Player.X ? 0 : 1;
    public static int LayerStart(Player player) => LayerOf(player) * LayerCells;
    private static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;
    private static bool IsShip(PieceType type) => Fleet.Any(f => f.Ship == type);
    private static bool IsValidBoard(Board board) => board.Size == Dimension && board.Depth == 2;

    // ── Phase detection ─────────────────────────────────────────────

    private static bool AnyShotsFired(Board board)
    {
        for (int i = 0; i < board.CellCount; i++)
        {
            var p = board.GetPiece(i);
            if (p == PieceType.Hit || p == PieceType.Miss) return true;
        }
        return false;
    }

    private static int ShipCells(Board board, Player player)
    {
        int start = LayerStart(player), count = 0;
        for (int i = start; i < start + LayerCells; i++)
            if (board[i] == player && IsShip(board.GetPiece(i))) count++;
        return count;
    }

    public static bool FleetComplete(Board board, Player player) => ShipCells(board, player) == FleetCells;

    private static bool InBattle(Board board) =>
        AnyShotsFired(board) || (FleetComplete(board, Player.X) && FleetComplete(board, Player.O));

    /// <summary>Whose fleet is being placed right now (X first), or None once battle has begun.</summary>
    private static Player PlacingPlayer(Board board)
    {
        if (InBattle(board)) return Player.None;
        return FleetComplete(board, Player.X) ? Player.O : Player.X;
    }

    /// <summary>The next ship this player must place, or null if their fleet is complete.</summary>
    private static (PieceType Ship, int Length)? NextShip(Board board, Player player)
    {
        int start = LayerStart(player);
        foreach (var f in Fleet)
        {
            bool placed = false;
            for (int i = start; i < start + LayerCells && !placed; i++)
                placed = board[i] == player && board.GetPiece(i) == f.Ship;
            if (!placed) return f;
        }
        return null;
    }

    /// <summary>The most recently placed ship and its cells (for rotation).</summary>
    private static (PieceType Ship, int Length, List<int> Cells)? LastShip(Board board, Player player)
    {
        int start = LayerStart(player);
        for (int k = Fleet.Length - 1; k >= 0; k--)
        {
            var (ship, length) = Fleet[k];
            var cells = Enumerable.Range(start, LayerCells).Where(i => board[i] == player && board.GetPiece(i) == ship).ToList();
            if (cells.Count > 0) return (ship, length, cells);
        }
        return null;
    }

    // ── Geometry ────────────────────────────────────────────────────

    private static IEnumerable<int> ShipSquares(int bow, int length, bool across)
    {
        int layerStart = bow / LayerCells * LayerCells;
        int local = bow - layerStart, r = local / Dimension, c = local % Dimension;
        for (int k = 0; k < length; k++)
            yield return layerStart + (across ? r * Dimension + c + k : (r + k) * Dimension + c);
    }

    private static bool Fits(Board board, int bow, int length, bool across, ICollection<int>? ignore = null)
    {
        int local = bow % LayerCells, r = local / Dimension, c = local % Dimension;
        if (across ? c + length > Dimension : r + length > Dimension) return false;
        return ShipSquares(bow, length, across).All(i => board[i] == Player.None || (ignore?.Contains(i) ?? false));
    }

    private static void PlaceShip(Board board, Player player, PieceType ship, int bow, int length, bool across)
    {
        foreach (var i in ShipSquares(bow, length, across)) board.MakeMove(i, player, ship);
    }

    private static void ClearLayer(Board board, Player player)
    {
        int start = LayerStart(player);
        for (int i = start; i < start + LayerCells; i++) board.UndoMove(i);
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || !InBattle(board)) return GameResult.InProgress;
        if (ShipCells(board, Player.O) == 0) return GameResult.XWins;
        if (ShipCells(board, Player.X) == 0) return GameResult.OWins;
        return GameResult.InProgress;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board)) return [];
        var placing = PlacingPlayer(board);
        if (placing != Player.None) return placing == player ? [-1] : [];
        return GetShootableCells(board, player).Count > 0 ? [-1] : [];
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board)) return [];
        var placing = PlacingPlayer(board);

        if (from >= RandomFleetBase)
            return placing == player ? [LayerStart(player)] : [];
        if (from != -1) return [];

        if (placing == Player.None) return GetShootableCells(board, player);
        if (placing != player) return [];

        var dests = new List<int>();
        var next = NextShip(board, player);
        int start = LayerStart(player);
        if (next is { } ship)
        {
            for (int i = start; i < start + LayerCells; i++)
                if (Fits(board, i, ship.Length, true) || Fits(board, i, ship.Length, false)) dests.Add(i);
        }
        // Clicking the bow of the ship just placed rotates it.
        if (LastShip(board, player) is { } last && CanRotate(board, last.Cells, last.Length))
            dests.Add(last.Cells.Min());
        return dests.Distinct().ToList();
    }

    private static bool CanRotate(Board board, List<int> cells, int length)
    {
        int bow = cells.Min();
        bool across = cells.Count < 2 || cells[1] - cells[0] == 1;
        return Fits(board, bow, length, !across, cells);
    }

    private static IReadOnlyList<int> GetShootableCells(Board board, Player shooter)
    {
        var moves = new List<int>();
        int start = LayerStart(Opponent(shooter));
        for (int i = start; i < start + LayerCells; i++)
        {
            var type = board.GetPiece(i);
            if (type != PieceType.Hit && type != PieceType.Miss) moves.Add(i);
        }
        return moves;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!IsValidBoard(board)) throw new InvalidOperationException("Battleship needs a 10×10×2 board.");
        var placing = PlacingPlayer(board);

        if (from >= RandomFleetBase)
        {
            if (placing != player) throw new InvalidOperationException("Not this player's turn to place a fleet.");
            PlaceRandomFleet(board, player, new Random(from - RandomFleetBase));
            return;
        }
        if (from != -1) throw new ArgumentException("Battleship requires from == -1 or a random-fleet move.");

        if (placing != Player.None)
        {
            if (placing != player) throw new InvalidOperationException("Not this player's turn to place a fleet.");
            PlaceOrRotate(board, player, to);
            return;
        }

        if (!GetShootableCells(board, player).Contains(to))
            throw new ArgumentOutOfRangeException(nameof(to), "Cell is not a valid shot.");

        if (board[to] == Opponent(player) && IsShip(board.GetPiece(to)))
        {
            board.UndoMove(to);
            board.MakeMove(to, player, PieceType.Hit);
        }
        else
        {
            board.MakeMove(to, player, PieceType.Miss);
        }
    }

    private static void PlaceOrRotate(Board board, Player player, int to)
    {
        if (LastShip(board, player) is { } last && last.Cells.Min() == to && CanRotate(board, last.Cells, last.Length))
        {
            bool across = last.Cells.Count < 2 || last.Cells[1] - last.Cells[0] == 1;
            foreach (var i in last.Cells) board.UndoMove(i);
            PlaceShip(board, player, last.Ship, to, last.Length, !across);
            return;
        }

        var next = NextShip(board, player) ?? throw new InvalidOperationException("Fleet already complete.");
        if (Fits(board, to, next.Length, true)) PlaceShip(board, player, next.Ship, to, next.Length, true);
        else if (Fits(board, to, next.Length, false)) PlaceShip(board, player, next.Ship, to, next.Length, false);
        else throw new ArgumentOutOfRangeException(nameof(to), "The ship doesn't fit there.");
    }

    private static void PlaceRandomFleet(Board board, Player player, Random random)
    {
        ClearLayer(board, player);
        int start = LayerStart(player);
        foreach (var (ship, length) in Fleet)
        {
            while (true)
            {
                bool across = random.Next(2) == 0;
                int bow = start + random.Next(LayerCells);
                if (!Fits(board, bow, length, across)) continue;
                PlaceShip(board, player, ship, bow, length, across);
                break;
            }
        }
    }

    // ── Computer play ───────────────────────────────────────────────

    /// <summary>
    /// Fleet placement is always a random fleet. Shooting uses only what the shooter can see
    /// (its own hits and misses): Easy fires at random, Medium hunts around hits, Hard aims at
    /// the squares most likely to hold a ship given every possible remaining placement.
    /// </summary>
    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board)) return null;
        var placing = PlacingPlayer(board);
        if (placing == player)
            return (RandomFleetBase + _random.Next(MaxSeed) + 1) * 10000 + LayerStart(player);
        if (placing != Player.None) return null;

        var targets = GetShootableCells(board, player);
        if (targets.Count == 0) return null;

        int shot = difficulty switch
        {
            Difficulty.Easy => targets[_random.Next(targets.Count)],
            Difficulty.Medium => HuntAndTarget(board, player, targets),
            _ => ProbabilityShot(board, player, targets),
        };
        return shot; // a shot is from = -1, which encodes as (−1 + 1) × 10000 + to = to
    }

    private int HuntAndTarget(Board board, Player shooter, IReadOnlyList<int> targets)
    {
        int start = LayerStart(Opponent(shooter));
        var open = new HashSet<int>(targets);
        var neighbours = new List<int>();
        for (int i = start; i < start + LayerCells; i++)
        {
            if (board.GetPiece(i) != PieceType.Hit) continue;
            int local = i - start, r = local / Dimension, c = local % Dimension;
            foreach (var (dr, dc) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
            {
                int nr = r + dr, nc = c + dc;
                if (nr < 0 || nr >= Dimension || nc < 0 || nc >= Dimension) continue;
                int n = start + nr * Dimension + nc;
                if (open.Contains(n)) neighbours.Add(n);
            }
        }
        if (neighbours.Count > 0) return neighbours[_random.Next(neighbours.Count)];

        // Hunt on a checkerboard: every ship is at least 2 long, so this misses nothing.
        var parity = targets.Where(t => ((t - start) / Dimension + (t - start) % Dimension) % 2 == 0).ToList();
        var pool = parity.Count > 0 ? parity : targets.ToList();
        return pool[_random.Next(pool.Count)];
    }

    private int ProbabilityShot(Board board, Player shooter, IReadOnlyList<int> targets)
    {
        int start = LayerStart(Opponent(shooter));
        var weight = new int[LayerCells];
        bool Miss(int i) => board.GetPiece(i) == PieceType.Miss;
        bool Hit(int i) => board.GetPiece(i) == PieceType.Hit;

        foreach (var (_, length) in Fleet)
        {
            for (int bow = start; bow < start + LayerCells; bow++)
            {
                foreach (var across in new[] { true, false })
                {
                    int local = bow - start, r = local / Dimension, c = local % Dimension;
                    if (across ? c + length > Dimension : r + length > Dimension) continue;
                    var cells = ShipSquares(bow, length, across).ToList();
                    if (cells.Any(Miss)) continue;
                    int hits = cells.Count(Hit);
                    // Placements through known hits are far more likely (target mode).
                    int w = hits == 0 ? 1 : 30 * hits;
                    foreach (var cell in cells)
                        if (!Hit(cell)) weight[cell - start] += w;
                }
            }
        }

        int best = targets[0], bestWeight = -1;
        foreach (var t in targets)
        {
            int w = weight[t - start];
            if (w > bestWeight || (w == bestWeight && _random.Next(2) == 0)) { best = t; bestWeight = w; }
        }
        return best;
    }

    // ── Phase prompt ────────────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || PlacingPlayer(board) != toMove) return null;
        var next = NextShip(board, toMove);
        if (next is null) return null;
        return $"Place your {next.Value.Ship} ({next.Value.Length}) on your grid: click its first square. "
             + "Click that square again to turn it, or use Random fleet.";
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        var result = CheckResult(board);
        if (result == (maximizer == Player.X ? GameResult.XWins : GameResult.OWins)) return 10000;
        if (result == (maximizer == Player.X ? GameResult.OWins : GameResult.XWins)) return -10000;
        return ShipCells(board, maximizer) - ShipCells(board, Opponent(maximizer));
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Notation ────────────────────────────────────────────────────

    /// <summary>Grid squares as row letter A–J and column 1–10: "Fired at B7 — hit", "Carrier at A1".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (from >= RandomFleetBase) return "Random fleet";
        if (from != -1) return null;
        int cell = to % LayerCells;
        var square = $"{(char)('A' + cell / Dimension)}{cell % Dimension + 1}";
        var shot = after.GetPiece(to);
        if (after[to] == mover && shot is PieceType.Hit or PieceType.Miss && before.GetPiece(to) != shot)
            return $"Fired at {square} — {(shot == PieceType.Hit ? "hit" : "miss")}";
        var ship = after.GetPiece(to);
        bool rotated = before.GetPiece(to) == ship && IsShip(ship);
        return IsShip(ship) ? $"{ship} at {square}{(rotated ? " (turned)" : "")}" : square;
    }

    // ── Actions ─────────────────────────────────────────────────────

    /// <summary>While placing, the whole fleet can be placed (or re-placed) at random.</summary>
    public IReadOnlyList<GameAction> GetActions(Board board, Player player) =>
        IsValidBoard(board) && PlacingPlayer(board) == player
            ? [new GameAction("Random fleet", RandomFleetBase + _random.Next(1, MaxSeed), LayerStart(player))]
            : [];
}
