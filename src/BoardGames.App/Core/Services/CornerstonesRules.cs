using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Cornerstones, a shape-placing game for 2 to 4 in the family of Blokus (Bernard Tavitian, 2000), under its own
/// name. Everyone has the same 21 shapes, of one to five squares. The first of each colour covers its starting
/// square; every later one must touch a shape of its own colour at a corner, and never along an edge. A colour
/// with nowhere to go is out. When all are out, each square placed is a point, with 15 more for placing all 21
/// shapes, and 5 more again if the single square went last.
/// <para>
/// Two can play the quick game, 14 × 14 with a colour each and starts near the middle (variant 0), or the full
/// 20 × 20 with two colours each (variant 1). Three or four always play on 20 × 20; with three, the fourth
/// colour is nobody's and they take turns to place it.
/// </para>
/// <para>
/// The grid is 24 × 24 with the garden in the top-left corner: a covered cell's owner is the player and its count
/// the shade (1 a player's colour, 2 their second colour, 3 the shared one) + 10 × (shape + 1). Row
/// <see cref="TrayRow"/> shows the shapes left to the colour in turn, row <see cref="PointsRow"/> the points.
/// Row <see cref="StateRow"/>: the player to act (count = the colour in turn), the shape in hand + 1, how it is
/// turned, whether it is over. Row <see cref="LeftRow"/>: each colour's shapes left, as a bit mask, and row
/// <see cref="LeftRow"/> + 1 the last shape each placed, + 1.
/// Every move may be made in one go: from = <see cref="PlaceFrom"/> + shape × 8 + turning, to = where its middle goes.
/// </para>
/// </summary>
public sealed class CornerstonesRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions, ICellLook
{
    public GameType Type => GameType.Cornerstones;

    public const int Size = 24, TrayRow = 20, PointsRow = 21, StateRow = 22, LeftRow = 22;
    public const int TurnCell = StateRow * Size, HandCell = TurnCell + 1, TurningCell = TurnCell + 2, OverCell = TurnCell + 3, SharedCell = TurnCell + 4;
    private const int LeftCell = TurnCell + 6, LastCell = TurnCell + 12;
    public const int RotateFrom = 90_000, FlipFrom = 90_001, PlaceFrom = 100_000;
    public const int AllPlacedBonus = 15, SingleLastBonus = 5;
    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly IReadOnlyList<string> Variants = ["Quick game for two (14 × 14)", "Full game (20 × 20)"];

    private readonly Random _random;
    public CornerstonesRules() : this(new Random()) { }
    public CornerstonesRules(Random random) => _random = random;

    // ── The shapes ──────────────────────────────────────────────────

    /// <summary>The 21 shapes, rows split by '/'. The browser's copy (modern/cornerstones.js) must match.</summary>
    public static readonly string[] Drawn =
    [
        "#", "##", "###", "##/#.", "####", "###/#..", "###/.#.", "##/##", "##./.##",
        "#####", "####/#...", "####/.#..", "###/##.", "###/#.#", "##../.###", "###/#../#..", "###/.#./.#.",
        "##./.#./.##", "#../##./.##", ".#./###/.#.", ".##/##./.#.",
    ];

    private static readonly string[] Names =
    [
        "single square", "domino", "line of three", "small corner", "line of four", "L of four", "T of four", "block of four", "step of four",
        "line of five", "long L", "long line with a bump", "block with a tail", "U", "long step", "big corner", "tall T", "Z", "staircase", "cross", "crooked cross",
    ];

    public static int Shapes => Drawn.Length;
    public static string ShapeName(int shape) => Names[shape];

    /// <summary>For each shape and turning (0–3 quarter turns, + 4 flipped), its squares as (row, column) from its middle one.</summary>
    public static readonly (int R, int C)[][][] Squares = [.. Drawn.Select(Turnings)];

    /// <summary>For each shape, the turnings that look different.</summary>
    private static readonly int[][] Distinct = [.. Squares.Select(turnings => Enumerable.Range(0, 8)
        .GroupBy(t => { var s = turnings[t]; int r0 = s.Min(q => q.R), c0 = s.Min(q => q.C); return string.Join(' ', s.Select(q => (q.R - r0) * 8 + q.C - c0).Order()); })
        .Select(g => g.First()).ToArray())];

    private static (int R, int C)[][] Turnings(string drawn)
    {
        var rows = drawn.Split('/');
        var squares = rows.SelectMany((row, r) => row.Select((ch, c) => (ch, r, c))).Where(x => x.ch == '#').Select(x => (R: x.r, C: x.c)).ToList();
        double mr = squares.Average(s => s.R), mc = squares.Average(s => s.C);
        var middle = squares.OrderBy(s => (s.R - mr) * (s.R - mr) + (s.C - mc) * (s.C - mc)).First();
        return [.. Enumerable.Range(0, 8).Select(t => squares.Select(s =>
        {
            int r = s.R - middle.R, c = s.C - middle.C;
            if (t >= 4) c = -c;
            for (int k = 0; k < t % 4; k++) (r, c) = (c, -r);
            return (r, c);
        }).ToArray())];
    }

    // ── Reading the board ───────────────────────────────────────────

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    private static int PlayersIn(Board board) => Math.Clamp(board.Players, 2, 4);
    /// <summary>How wide the garden is: 14 for the quick game for two, else 20.</summary>
    public static int Garden(int variant, int players) => variant == 0 && players <= 2 ? 14 : 20;
    private static int Garden(Board board) => Garden(board.Variant, PlayersIn(board));
    public static int Colours(Board board) => Garden(board) == 14 ? 2 : 4;
    private static bool InGarden(Board board, int cell) => cell >= 0 && cell / Size < Garden(board) && cell % Size < Garden(board);
    public static Player ToAct(Board board) => board[TurnCell];
    public static int ColourInTurn(Board board) => board.GetCount(TurnCell);
    public static int InHand(Board board) => board.GetCount(HandCell) - 1;
    public static int Turning(Board board) => board.GetCount(TurningCell);
    public static int Left(Board board, int colour) => board.GetCount(LeftCell + colour);
    public static int PointsCell(Player p) => PointsRow * Size + (int)p - 1;
    public static int PointsOf(Board board, Player p) => board.GetCount(PointsCell(p));
    private static bool Over(Board board) => board.GetCount(OverCell) > 0;

    /// <summary>Whose colour it is; null for the shared fourth colour with three players.</summary>
    public static Player? OwnerOf(Board board, int colour)
    {
        int players = PlayersIn(board);
        return players == 3 && colour == 3 ? null : (Player)(colour % players + 1);
    }

    private static int Shade(Board board, int colour) => OwnerOf(board, colour) is null ? 3 : colour >= PlayersIn(board) ? 2 : 1;

    /// <summary>The square each colour must cover first.</summary>
    public static int StartOf(Board board, int colour)
    {
        if (Garden(board) == 14) return colour == 0 ? 9 * Size + 4 : 4 * Size + 9;
        return colour switch { 0 => 19 * Size, 1 => 0, 2 => 19, _ => 19 * Size + 19 };
    }

    /// <summary>The garden as one colour sees it: where it can't go, and the corners it can grow from.</summary>
    private sealed class View
    {
        public int N;
        /// <summary>For each square (row × 32 + column, shifted by 5 so shapes can hang over the edge): 0 no, 1 free, 2 free and a corner.</summary>
        public readonly byte[] At = new byte[32 * 32];
        public readonly List<int> Corners = [];
    }

    private static int Key(int r, int c) => (r + 5) * 32 + c + 5;

    /// <summary>Which colour covers each square of the garden (0 = none, else colour + 1).</summary>
    private static int[] Read(Board board)
    {
        int n = Garden(board);
        var g = new int[32 * 32];
        for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
            {
                int cell = r * Size + c;
                if (board.GetCount(cell) == 0) continue;
                int shade = board.GetCount(cell) % 10;
                g[Key(r, c)] = shade == 3 ? 4 : (shade - 1) * PlayersIn(board) + (int)board[cell];
            }
        return g;
    }

    private static readonly int[] Sides = [-32, 32, -1, 1], Diagonals = [-33, -31, 31, 33];

    private static View ViewOf(int[] g, int n, int colour, int start, bool begun)
    {
        var v = new View { N = n };
        int me = colour + 1;
        for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
            {
                int k = Key(r, c);
                if (g[k] != 0 || g[k - 32] == me || g[k + 32] == me || g[k - 1] == me || g[k + 1] == me) continue;
                bool corner = begun ? g[k - 33] == me || g[k - 31] == me || g[k + 31] == me || g[k + 33] == me : k == start;
                v.At[k] = (byte)(corner ? 2 : 1);
                if (corner) v.Corners.Add(k);
            }
        return v;
    }

    private static View ViewOf(Board board, int colour)
    {
        int start = StartOf(board, colour);
        return ViewOf(Read(board), Garden(board), colour, Key(start / Size, start % Size), Left(board, colour) != All);
    }

    private const int All = (1 << 21) - 1;

    private readonly record struct Placement(int Shape, int Turning, int At);

    /// <summary>Whether a shape fits with its middle at a key: every square free, and one of them on a corner.</summary>
    private static bool Fits(View v, (int R, int C)[] squares, int at)
    {
        bool corner = false;
        foreach (var (r, c) in squares)
        {
            int k = at + r * 32 + c;
            if (k < 0 || k >= 1024) return false;
            byte b = v.At[k];
            if (b == 0) return false;
            corner |= b == 2;
        }
        return corner;
    }

    private static IEnumerable<Placement> Placements(View v, int left, int only = -1)
    {
        var seen = new HashSet<int>();
        for (int s = 0; s < Drawn.Length; s++)
        {
            if ((left >> s & 1) == 0 || only >= 0 && s != only) continue;
            foreach (int t in Distinct[s])
            {
                seen.Clear();
                var squares = Squares[s][t];
                foreach (int corner in v.Corners)
                    foreach (var (r, c) in squares)
                    {
                        int at = corner - r * 32 - c;
                        if (at >= 0 && seen.Add(at) && Fits(v, squares, at)) yield return new Placement(s, t, at);
                    }
            }
        }
    }

    private static int CellOf(int key) => (key / 32 - 5) * Size + key % 32 - 5;

    /// <summary>Where the middle of a shape, turned this way, may go.</summary>
    public static List<int> Spots(Board board, int shape, int turning)
    {
        var v = ViewOf(board, ColourInTurn(board));
        var squares = Squares[shape][turning];
        var list = new List<int>();
        for (int r = 0; r < v.N; r++)
            for (int c = 0; c < v.N; c++)
                if (Fits(v, squares, Key(r, c))) list.Add(r * Size + c);
        return list;
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        for (int p = 1; p <= PlayersIn(board); p++) board.MakeMove(PointsCell((Player)p), (Player)p, PieceType.King);
        for (int c = 0; c < Colours(board); c++) board.SetCount(LeftCell + c, All);
        board.MakeMove(TurnCell, Player.X, PieceType.None);
        FillTray(board);
    }

    private static void FillTray(Board board)
    {
        int colour = ColourInTurn(board), left = Over(board) ? 0 : Left(board, colour);
        for (int s = 0; s < Shapes; s++)
        {
            int cell = TrayRow * Size + s;
            board.UndoMove(cell);
            if ((left >> s & 1) == 0) continue;
            board.MakeMove(cell, ToAct(board), PieceType.Queen);
            board.SetCount(cell, Shade(board, colour) + 10 * (s + 1));
        }
        board.MakeMove(HandCell, ToAct(board), InHand(board) >= 0 ? PieceType.Rook : PieceType.None);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || !Over(board)) return GameResult.InProgress;
        var players = PlayerTurns.InPlay(PlayersIn(board));
        int best = players.Max(p => PointsOf(board, p));
        var top = players.Where(p => PointsOf(board, p) == best).ToList();
        return top.Count == 1 ? top[0].WinFor() : GameResult.Draw;
    }

    private static bool CanAct(Board board, Player p) => IsValidBoard(board) && p != Player.None && ToAct(board) == p && !Over(board);

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => CanAct(board, player) ? [-1] : [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!CanAct(board, player)) return [];
        int hand = InHand(board);
        if (from is RotateFrom or FlipFrom) return hand >= 0 ? [HandCell] : [];
        if (from >= PlaceFrom && from < PlaceFrom + 8 * Shapes)
        {
            int shape = (from - PlaceFrom) / 8;
            return (Left(board, ColourInTurn(board)) >> shape & 1) == 1 ? Spots(board, shape, (from - PlaceFrom) % 8) : [];
        }
        if (from != -1) return [];
        int left = Left(board, ColourInTurn(board));
        var v = ViewOf(board, ColourInTurn(board));
        var list = Enumerable.Range(0, Shapes).Where(s => (left >> s & 1) == 1 && s != hand && Placements(v, left, s).Any()).Select(s => TrayRow * Size + s).ToList();
        if (hand >= 0) list.InsertRange(0, Spots(board, hand, Turning(board)));
        return list;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That shape doesn't fit there.");
        int colour = ColourInTurn(board);
        if (from is RotateFrom or FlipFrom)
        {
            board.SetCount(TurningCell, from == RotateFrom ? Turning(board) / 4 * 4 + (Turning(board) + 1) % 4 : (Turning(board) + 4) % 8);
            return;
        }
        if (from == -1 && to / Size == TrayRow)
        {
            // Pick a shape up the first way round that fits somewhere.
            int picked = to % Size;
            board.SetCount(HandCell, picked + 1);
            board.SetCount(TurningCell, Distinct[picked].First(t => Spots(board, picked, t).Count > 0));
            FillTray(board);
            return;
        }
        int shape = from == -1 ? InHand(board) : (from - PlaceFrom) / 8, turning = from == -1 ? Turning(board) : (from - PlaceFrom) % 8;
        foreach (var (r, c) in Squares[shape][turning])
        {
            int cell = to + r * Size + c;
            board.MakeMove(cell, player, PieceType.Mark);
            board.SetCount(cell, Shade(board, colour) + 10 * (shape + 1));
        }
        board.SetCount(LeftCell + colour, Left(board, colour) & ~(1 << shape));
        if (OwnerOf(board, colour) is { } owner)
        {
            int gained = Squares[shape][0].Length;
            if (Left(board, colour) == 0) gained += AllPlacedBonus + (shape == 0 ? SingleLastBonus : 0);
            board.SetCount(PointsCell(owner), PointsOf(board, owner) + gained);
        }
        board.SetCount(LastCell + colour, shape + 1);
        board.SetCount(HandCell, 0);
        board.SetCount(TurningCell, 0);

        // The next colour that can still place something; if none can, it's over.
        if (colour == 3) board.SetCount(SharedCell, board.GetCount(SharedCell) + 1); // once more round
        int colours = Colours(board);
        for (int k = 1; k <= colours; k++)
        {
            int next = (colour + k) % colours;
            if (Left(board, next) == 0 || !Placements(ViewOf(board, next), Left(board, next)).Any()) continue;
            var who = OwnerOf(board, next) ?? (Player)(board.GetCount(SharedCell) % 3 + 1);
            board.MakeMove(TurnCell, who, PieceType.None);
            board.SetCount(TurnCell, next);
            FillTray(board);
            return;
        }
        board.SetCount(OverCell, 1);
        FillTray(board);
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    public IReadOnlyList<GameAction> GetActions(Board board, Player player) =>
        CanAct(board, player) && InHand(board) >= 0 ? [new GameAction("↻ Turn", RotateFrom, HandCell, Cell: HandCell), new GameAction("⇋ Flip", FlipFrom, HandCell)] : [];

    // ── The computer ────────────────────────────────────────────────

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        var players = PlayerTurns.InPlay(PlayersIn(board));
        return PointsOf(board, maximizer) - players.Where(p => p != maximizer).Max(p => PointsOf(board, p));
    }

    /// <summary>
    /// How much room a colour has to grow: the squares it could reach by stepping from its corners through free
    /// squares, near ones counting more, and the corners themselves.
    /// </summary>
    private static double Room(View v)
    {
        double room = 0;
        Span<byte> seen = stackalloc byte[1024];
        var ring = new List<int>(v.Corners);
        foreach (int k in ring) seen[k] = 1;
        for (int step = 0; step < 5 && ring.Count > 0; step++)
        {
            room += ring.Count * (1.0 - 0.17 * step);
            var next = new List<int>();
            foreach (int k in ring)
                foreach (int d in Sides)
                    if (v.At[k + d] != 0 && seen[k + d] == 0) { seen[k + d] = 1; next.Add(k + d); }
            ring = next;
        }
        return room + 1.5 * v.Corners.Count;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!CanAct(board, player)) return null;
        int colour = ColourInTurn(board), n = Garden(board), left = Left(board, colour), colours = Colours(board);
        var g = Read(board);
        int StartKey(int c) => Key(StartOf(board, c) / Size, StartOf(board, c) % Size);
        var all = Placements(ViewOf(board, colour), left).ToList();
        if (all.Count == 0) return null;
        int Encode(Placement p) => (PlaceFrom + p.Shape * 8 + p.Turning + 1) * 10000 + CellOf(p.At);
        if (difficulty == Difficulty.Easy)
        {
            // Any of the bigger shapes, wherever.
            int big = all.Max(p => Squares[p.Shape][0].Length);
            var some = all.Where(p => Squares[p.Shape][0].Length >= big - 1).ToList();
            return Encode(some[_random.Next(some.Count)]);
        }

        double mid = (n - 1) / 2.0;
        int used = Shapes - System.Numerics.BitOperations.PopCount((uint)left);
        double Quick(Placement p)
        {
            var squares = Squares[p.Shape][p.Turning];
            double score = 6 * squares.Length + _random.NextDouble();
            // Early on head for the middle, where there is most to share out.
            if (used < 6) score -= squares.Min(s => Math.Abs(p.At / 32 - 5 + s.R - mid) + Math.Abs(p.At % 32 - 5 + s.C - mid)) * 0.8;
            // Corners opened for later, and rivals' corners sat on.
            foreach (var (r, c) in squares)
            {
                int k = p.At + r * 32 + c;
                foreach (int d in Diagonals)
                {
                    int q = g[k + d];
                    if (q > 0 && q != colour + 1 && OwnerOf(board, q - 1) != player) score += 1.2;
                }
            }
            return score;
        }

        var ranked = all.Select(p => (p, s: Quick(p))).OrderByDescending(x => x.s).ToList();
        // Then weigh the room everyone would have left: Medium for a few of the best, Hard for many more.
        int look = difficulty == Difficulty.Hard ? 160 : 10;
        double weight = difficulty == Difficulty.Hard ? 0.55 : 0.25;
        var views = Enumerable.Range(0, colours).ToArray();
        var best = ranked[0].p;
        double bestScore = double.MinValue;
        foreach (var (p, s) in ranked.Take(look))
        {
            var squares = Squares[p.Shape][p.Turning];
            foreach (var (r, c) in squares) g[p.At + r * 32 + c] = colour + 1;
            double score = s;
            foreach (int c in views)
            {
                if (Left(board, c) == 0) continue;
                double room = Room(ViewOf(g, n, c, StartKey(c), c == colour || Left(board, c) != All));
                var owner = OwnerOf(board, c);
                if (owner == player) score += weight * room;
                else if (owner is not null) score -= weight * room / (PlayersIn(board) - 1);
            }
            foreach (var (r, c) in squares) g[p.At + r * 32 + c] = 0;
            if (score > bestScore) { bestScore = score; best = p; }
        }
        return Encode(best);
    }

    // ── Words ───────────────────────────────────────────────────────

    private static string SquareName(Board board, int cell) => $"{(char)('a' + cell % Size)}{Garden(board) - cell / Size}";

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!CanAct(board, toMove)) return null;
        int colour = ColourInTurn(board);
        string which = Shade(board, colour) switch { 2 => " your lighter colour:", 3 => " the shared grey colour:", _ => "" };
        if (InHand(board) < 0)
            return $"Place{(which == "" ? " a shape:" : which)} click one beside the garden to pick it up.{(Left(board, colour) == All ? " The first must cover the marked starting square." : "")}";
        return Spots(board, InHand(board), Turning(board)).Count > 0
            ? "Click where its middle goes: it must touch your colour at a corner, never along an edge. Or turn it, flip it, or pick another."
            : "It doesn't fit anywhere this way round. Turn it, flip it, or pick another.";
    }

    public string? DescribeResult(Board board, Func<Player, string> name) =>
        IsValidBoard(board) && Over(board) ? string.Join(", ", PlayerTurns.InPlay(PlayersIn(board)).Select(p => $"{name(p)} {PointsOf(board, p)}")) + " points." : null;

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from == RotateFrom) return "turns it";
        if (from == FlipFrom) return "flips it";
        if (to / Size == TrayRow) return $"picks up the {ShapeName(to % Size)}";
        int shape = from == -1 ? InHand(before) : (from - PlaceFrom) / 8;
        return $"{char.ToUpper(ShapeName(shape)[0])}{ShapeName(shape)[1..]} at {SquareName(before, to)}";
    }

    // ── How the cells look ──────────────────────────────────────────

    int ICellLook.Columns(int size) => Shapes;
    int ICellLook.Rows(int size) => StateRow;
    bool ICellLook.ShowsGhost => true;
    (string, bool) ICellLook.TurnIcon(Player side) => ("▙", true);

    private static string Shaded(int count) => (count % 10) switch { 2 => " (lighter)", 3 => " (shared)", _ => "" };

    string ICellLook.Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        string who = owner == Player.None ? "" : this.Seat(owner);
        if (cell / Size < TrayRow && cell % Size < 20)
            return $"Row {cell / Size + 1}, column {cell % Size + 1}, {(piece == PieceType.None ? "empty" : $"{who}{Shaded(count)}, {ShapeName(count / 10 - 1)}")}";
        if (cell / Size == TrayRow && cell % Size < Shapes) return piece == PieceType.None ? $"The {ShapeName(cell % Size)}, already placed" : $"Pick up the {ShapeName(cell % Size)}";
        if (cell / Size == PointsRow && piece == PieceType.King) return $"{who}'s points: {count}";
        return "Beside the garden";
    }

    (string, string) ICellLook.Face(int cell, int size, Player owner, PieceType piece, int count, bool visible) => piece switch
    {
        PieceType.Mark => (count % 10 == 2 ? "▒" : count % 10 == 3 ? "░" : "█", Tint(owner)),
        PieceType.Queen => ($"{Squares[count / 10 - 1][0].Length}", "look-tile"),
        PieceType.King => ($"{count}", Tint(owner)),
        _ => ("", ""),
    };

    private static string Tint(Player owner) => owner switch { Player.X => "look-x", Player.O => "look-o", _ => "look-p" };
}
