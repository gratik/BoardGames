using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Dominoes: the draw game with a double-six set, for 2 to 4 players.
/// <list type="bullet">
/// <item>X shuffles and deals: 7 tiles each for two players, 5 each for three or four; the rest are the boneyard.</item>
/// <item>Whoever holds the highest double leads with it (with no doubles, the heaviest tile).</item>
/// <item>In turn, each player adds one tile to either end of the line, matching the pips at that end.
/// A player who can't must draw from the boneyard until they can; with the boneyard empty, they pass.</item>
/// <item>The first player to empty their hand wins. If nobody can play and the boneyard is empty, the line
/// is blocked: the lowest total of pips in hand wins, and a tie for lowest is a draw.</item>
/// </list>
///
/// The shuffle is part of the deal move (a seed), so replays, undo and shared games deal the same tiles.
///
/// Board cells: a 14×14 grid with nothing to look at in grid order. A tile is stored in a cell's count as
/// 1 + left pips × 7 + right pips. The cells are: the bookkeeping cells in the top row; the boneyard's
/// shuffled order (<see cref="BoneyardStart"/>, kept secret); the line of play, <see cref="ChainSlots"/>
/// slots either side of <see cref="Centre"/>; and each seat's hand, <see cref="HandSlots"/> slots from
/// <see cref="HandStart"/>, kept packed from the first slot.
/// </summary>
public sealed class DominoesRules : IGameRules, IAiMoveProvider, IGameActions, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.Dominoes;

    public const int Size = 14;
    public const int TurnCell = 0, DealtCell = 1, PassCell = 2, LeftCountCell = 3, RightCountCell = 4, BoneyardCell = 5, LacksStart = 6;
    public const int BoneyardStart = 14, Tiles = 28;
    public const int ChainStart = 42, ChainSlots = 27, Centre = ChainStart + ChainSlots, ChainEnd = ChainStart + 2 * ChainSlots; // inclusive
    public const int HandStart = 98, HandSlots = 21;
    public const int DealFrom = 1000, Seeds = 100_000, PassFrom = 900;
    public static readonly int[] PlayerCounts = [2, 3, 4];

    private readonly Random _random;

    public DominoesRules() : this(new Random()) { }

    public DominoesRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1 && board.Players is >= 2 and <= 4;

    // ── Tiles ───────────────────────────────────────────────────────

    /// <summary>A tile as stored in a cell's count.</summary>
    public static int Code(int left, int right) => 1 + left * 7 + right;

    public static (int Left, int Right) Pips(int code) => ((code - 1) / 7, (code - 1) % 7);

    /// <summary>"5|6".</summary>
    public static string Name(int code) => Pips(code) is var (l, r) ? $"{l}|{r}" : "";

    /// <summary>The Unicode domino for a tile ("🀱" is 0|0), or the back for hidden ones.</summary>
    public static string Glyph(int code) => code <= 0 ? "\U0001F030" : char.ConvertFromUtf32(0x1F031 + code - 1);

    private static int Total(int code) => Pips(code) is var (l, r) ? l + r : 0;

    // ── Cells ───────────────────────────────────────────────────────

    public static int SeatOf(Player p) => (int)p - 1;
    public static Player PlayerAt(int seat) => (Player)(seat + 1);

    public static int HandCell(int seat, int slot) => HandStart + seat * HandSlots + slot;
    public static bool IsHandCell(int cell) => cell >= HandStart && cell < HandStart + 4 * HandSlots;
    public static int HandSeat(int cell) => (cell - HandStart) / HandSlots;
    public static bool IsChainCell(int cell) => cell >= ChainStart && cell <= ChainEnd;

    /// <summary>Cells whose counts must never reach a player's screen: the boneyard's order.</summary>
    public static bool IsSecret(int cell) => cell >= BoneyardStart && cell < BoneyardStart + Tiles;

    public static bool Dealt(Board board) => board.GetCount(DealtCell) == 1;
    public static int BoneyardLeft(Board board) => board.GetCount(BoneyardCell);
    public static Player ToMove(Board board) => PlayerAt(board.GetCount(TurnCell));

    private static int HandSize(int players) => players == 2 ? 7 : 5;

    public static List<int> Hand(Board board, int seat)
    {
        var tiles = new List<int>();
        for (int j = 0; j < HandSlots && board.GetCount(HandCell(seat, j)) > 0; j++) tiles.Add(board.GetCount(HandCell(seat, j)));
        return tiles;
    }

    public static int HandCount(Board board, int seat) => Hand(board, seat).Count;

    public static int PipsInHand(Board board, int seat) => Hand(board, seat).Sum(Total);

    private static void SetHand(Board board, int seat, IReadOnlyList<int> tiles)
    {
        for (int j = 0; j < HandSlots; j++)
        {
            int cell = HandCell(seat, j);
            board.UndoMove(cell);
            if (j < tiles.Count)
            {
                board.MakeMove(cell, PlayerAt(seat), PieceType.Pawn);
                board.SetCount(cell, tiles[j]);
            }
        }
    }

    private static void SetBoneyard(Board board, int left)
    {
        board.UndoMove(BoneyardCell);
        if (left == 0) return;
        board.MakeMove(BoneyardCell, Player.None, PieceType.Pawn); // the face-down pile
        board.SetCount(BoneyardCell, left);
    }

    /// <summary>The line of play, left to right.</summary>
    public static List<int> Chain(Board board)
    {
        var line = new List<int>();
        for (int c = Centre - board.GetCount(LeftCountCell); c <= Centre + board.GetCount(RightCountCell); c++)
            if (board.GetCount(c) > 0) line.Add(board.GetCount(c));
        return line;
    }

    private static bool ChainEmpty(Board board) => board.GetCount(Centre) == 0;
    private static int LeftSlot(Board board) => Centre - board.GetCount(LeftCountCell);
    private static int RightSlot(Board board) => Centre + board.GetCount(RightCountCell);
    public static int LeftEnd(Board board) => Pips(board.GetCount(LeftSlot(board))).Left;
    public static int RightEnd(Board board) => Pips(board.GetCount(RightSlot(board))).Right;

    // ── Setting up ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        // Not yet dealt: the set waits in order in the boneyard, X to shuffle.
        int k = 0;
        for (int a = 0; a <= 6; a++)
            for (int b = a; b <= 6; b++)
                board.SetCount(BoneyardStart + k++, Code(a, b));
        SetBoneyard(board, Tiles);
    }

    private static void Deal(Board board, int seed)
    {
        var set = Enumerable.Range(0, Tiles).Select(i => board.GetCount(BoneyardStart + i)).ToArray();
        var rng = new Random(seed);
        for (int i = set.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (set[i], set[j]) = (set[j], set[i]);
        }
        int players = board.Players, size = HandSize(players);
        for (int seat = 0; seat < players; seat++)
            SetHand(board, seat, set.Skip(seat * size).Take(size).OrderBy(t => t).ToList());
        var rest = set.Skip(players * size).ToArray();
        for (int i = 0; i < Tiles; i++) board.SetCount(BoneyardStart + i, i < rest.Length ? rest[i] : 0);
        SetBoneyard(board, rest.Length);
        board.SetCount(DealtCell, 1);
        board.SetCount(TurnCell, Leader(board).Seat);
    }

    /// <summary>Who leads, and with which tile: the highest double, or with no doubles the heaviest tile.</summary>
    private static (int Seat, int Tile) Leader(Board board)
    {
        (int Seat, int Tile, int Rank) best = (0, 0, -1);
        for (int seat = 0; seat < board.Players; seat++)
            foreach (var t in Hand(board, seat))
            {
                var (l, r) = Pips(t);
                int rank = l == r ? 1000 + l : (l + r) * 10 + Math.Max(l, r);
                if (rank > best.Rank) best = (seat, t, rank);
            }
        return (best.Seat, best.Tile);
    }

    // ── Moves ───────────────────────────────────────────────────────

    /// <summary>Where <paramref name="tile"/> can go: the chain slots beyond each end it matches.</summary>
    private static IEnumerable<int> Targets(Board board, int tile)
    {
        var (a, b) = Pips(tile);
        if (ChainEmpty(board)) { yield return Centre; yield break; }
        int left = LeftEnd(board), right = RightEnd(board);
        if ((a == left || b == left) && LeftSlot(board) > ChainStart) yield return LeftSlot(board) - 1;
        if ((a == right || b == right) && RightSlot(board) < ChainEnd) yield return RightSlot(board) + 1;
    }

    private static bool CanPlay(Board board, int seat)
    {
        if (ChainEmpty(board)) return true; // the lead
        return Hand(board, seat).Any(t => Targets(board, t).Any());
    }

    private static int FirstFreeSlot(Board board, int seat) => HandCell(seat, HandCount(board, seat));

    private static IEnumerable<int> Destinations(Board board, int from, Player player)
    {
        int seat = SeatOf(player);
        if (!Dealt(board))
        {
            if (from >= DealFrom && from < DealFrom + Seeds && seat == 0) yield return BoneyardCell;
            yield break;
        }
        if (ChainEmpty(board))
        {
            // The leader must set the tile that makes them leader.
            var (leadSeat, leadTile) = Leader(board);
            if (seat == leadSeat && IsHandCell(from) && HandSeat(from) == seat && board.GetCount(from) == leadTile) yield return Centre;
            yield break;
        }
        bool canPlay = CanPlay(board, seat);
        if (IsHandCell(from) && HandSeat(from) == seat && board.GetCount(from) > 0)
        {
            foreach (var t in Targets(board, board.GetCount(from))) yield return t;
            yield break;
        }
        if (!canPlay && from == BoneyardCell && BoneyardLeft(board) > 0) yield return FirstFreeSlot(board, seat);
        if (!canPlay && from == PassFrom && BoneyardLeft(board) == 0) yield return PassCell;
    }

    private static IEnumerable<int> Sources(Board board, Player player)
    {
        int seat = SeatOf(player);
        if (!Dealt(board)) yield break; // dealing is an action
        for (int j = 0; j < HandSlots; j++)
        {
            int cell = HandCell(seat, j);
            if (board.GetCount(cell) == 0) break;
            if (Destinations(board, cell, player).Any()) yield return cell;
        }
        if (Destinations(board, BoneyardCell, player).Any()) yield return BoneyardCell;
    }

    private static bool Turn(Board board, Player player) =>
        IsValidBoard(board) && player != Player.None && SeatOf(player) < board.Players && ToMove(board) == player && !Over(board);

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!Turn(board, player)) return [];
        if (!Dealt(board)) return [DealFrom];
        var moves = Sources(board, player).ToList();
        if (moves.Count == 0 && Destinations(board, PassFrom, player).Any()) moves.Add(PassFrom);
        return moves;
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        Turn(board, player) ? Destinations(board, from, player).ToList() : [];

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!Turn(board, player)) return [];
        if (!Dealt(board)) return [new GameAction("🁣 Shuffle and deal", DealFrom + _random.Next(Seeds), BoneyardCell, Primary: true, Cell: BoneyardCell)];
        if (Destinations(board, BoneyardCell, player).FirstOrDefault(-1) is var slot and >= 0)
            return [new GameAction("Draw a tile", BoneyardCell, slot, Primary: true, Cell: BoneyardCell)];
        if (Destinations(board, PassFrom, player).Any()) return [new GameAction("Pass", PassFrom, PassCell, Primary: true)];
        return [];
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        Apply(board, from, to, player);
    }

    private static void Apply(Board board, int from, int to, Player player)
    {
        int seat = SeatOf(player), players = board.Players;
        if (from >= DealFrom)
        {
            Deal(board, from - DealFrom);
            return;
        }
        if (from == BoneyardCell)
        {
            int left = BoneyardLeft(board);
            int tile = board.GetCount(BoneyardStart + left - 1);
            board.SetCount(BoneyardStart + left - 1, 0);
            SetBoneyard(board, left - 1);
            var hand = Hand(board, seat);
            hand.Add(tile);
            SetHand(board, seat, hand);
            board.SetCount(LacksStart + seat, 0); // what they lack is no longer known
            board.SetCount(PassCell, 0);
            return; // the same player goes on: draw until you can play
        }
        if (from == PassFrom)
        {
            board.SetCount(LacksStart + seat, board.GetCount(LacksStart + seat) | (1 << LeftEnd(board)) | (1 << RightEnd(board)));
            board.SetCount(PassCell, board.GetCount(PassCell) + 1);
            board.SetCount(TurnCell, (seat + 1) % players);
            return;
        }

        // Playing a tile from the hand onto the line.
        int code = board.GetCount(from);
        var rest = Hand(board, seat);
        rest.RemoveAt(from - HandCell(seat, 0));
        SetHand(board, seat, rest);
        var (a, b) = Pips(code);
        int placed;
        if (to == Centre && ChainEmpty(board)) placed = Code(a, b);
        else if (to < Centre)
        {
            int end = LeftEnd(board);
            placed = b == end ? Code(a, b) : Code(b, a); // the matching pips face inwards (right)
            board.SetCount(LeftCountCell, board.GetCount(LeftCountCell) + 1);
        }
        else
        {
            int end = RightEnd(board);
            placed = a == end ? Code(a, b) : Code(b, a); // the matching pips face inwards (left)
            board.SetCount(RightCountCell, board.GetCount(RightCountCell) + 1);
        }
        board.MakeMove(to, player, PieceType.Pawn);
        board.SetCount(to, placed);
        board.SetCount(PassCell, 0);
        board.SetCount(TurnCell, (seat + 1) % players);
    }

    // ── Result ──────────────────────────────────────────────────────

    private static bool Over(Board board) => Result(board) != GameResult.InProgress;

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) => IsValidBoard(board) ? Result(board) : GameResult.InProgress;

    /// <summary>Whether nobody can play and nothing is left to draw.</summary>
    public static bool Blocked(Board board) =>
        Dealt(board) && !ChainEmpty(board) && BoneyardLeft(board) == 0 && Enumerable.Range(0, board.Players).All(s => !CanPlay(board, s));

    private static GameResult Result(Board board)
    {
        if (!Dealt(board) || ChainEmpty(board)) return GameResult.InProgress;
        for (int seat = 0; seat < board.Players; seat++)
            if (HandCount(board, seat) == 0) return PlayerAt(seat).WinFor();
        if (!Blocked(board)) return GameResult.InProgress;
        var totals = Enumerable.Range(0, board.Players).Select(s => PipsInHand(board, s)).ToList();
        int low = totals.Min();
        var lowest = Enumerable.Range(0, board.Players).Where(s => totals[s] == low).ToList();
        return lowest.Count == 1 ? PlayerAt(lowest[0]).WinFor() : GameResult.Draw;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Notation and prompts ────────────────────────────────────────

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (from >= DealFrom) return "shuffles and deals";
        if (from == BoneyardCell) return "draws";
        if (from == PassFrom) return "passes";
        if (!IsChainCell(to)) return null;
        string tile = Name(after.GetCount(to));
        return ChainEmpty(before) ? $"{tile} leads" : to < Centre ? $"{tile} left" : $"{tile} right";
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || Over(board) || ToMove(board) != toMove) return null;
        if (!Dealt(board)) return "Shuffle the tiles and deal them out.";
        if (ChainEmpty(board)) return $"You hold the leading tile, {Name(Leader(board).Tile)}: set it down to start the line.";
        string ends = $"The ends are {LeftEnd(board)} and {RightEnd(board)}.";
        int seat = SeatOf(toMove);
        if (CanPlay(board, seat)) return $"{ends} Pick a tile with matching pips, then the end to put it on.";
        return BoneyardLeft(board) > 0 ? $"{ends} You can't play: draw from the boneyard." : $"{ends} You can't play and the boneyard is empty: pass.";
    }

    // ── Computer player ─────────────────────────────────────────────
    //
    // It sees only what a player at the table would: its own hand, the line, how many tiles the others
    // hold, and which numbers a player has passed on. Easy plays any tile; Medium gets rid of its
    // heaviest tile; Hard keeps its hand flexible and blocks numbers the next player is known to lack.

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        int me = SeatOf(maximizer);
        int others = Enumerable.Range(0, board.Players).Where(s => s != me).Select(s => HandCount(board, s)).DefaultIfEmpty(0).Min();
        return (others - HandCount(board, me)) * 10;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!Turn(board, player)) return null;
        if (!Dealt(board)) return Encode(DealFrom + _random.Next(Seeds), BoneyardCell);
        int seat = SeatOf(player);
        var plays = Sources(board, player).Where(IsHandCell)
            .SelectMany(from => Destinations(board, from, player).Select(to => (From: from, To: to))).ToList();
        if (plays.Count == 0)
        {
            if (Destinations(board, BoneyardCell, player).FirstOrDefault(-1) is var slot and >= 0) return Encode(BoneyardCell, slot);
            return Encode(PassFrom, PassCell);
        }
        if (difficulty == Difficulty.Easy) return Encode(plays[_random.Next(plays.Count)]);

        var scored = plays.Select(m => (Move: m, Score: difficulty == Difficulty.Medium ? MediumScore(board, m.From) : HardScore(board, seat, m.From, m.To, player))).ToList();
        int best = scored.Max(s => s.Score);
        var pool = scored.Where(s => s.Score == best).ToList();
        return Encode(pool[_random.Next(pool.Count)].Move);
    }

    private static int MediumScore(Board board, int from)
    {
        var (a, b) = Pips(board.GetCount(from));
        return (a + b) * 2 + (a == b ? 1 : 0);
    }

    private static int HardScore(Board board, int seat, int from, int to, Player player)
    {
        var after = board.Clone();
        Apply(after, from, to, player);
        if (HandCount(after, seat) == 0) return 10_000;
        var (a, b) = Pips(board.GetCount(from));
        var hand = Hand(after, seat);
        int left = LeftEnd(after), right = RightEnd(after);
        // Tiles I could still play on the new ends: keep options open.
        int playable = hand.Count(t => Pips(t) is var (x, y) && (x == left || y == left || x == right || y == right));
        // How much of my hand is in each suit: ends in my strong suits are ends I control.
        int control = hand.Sum(t => Pips(t) is var (x, y) ? (x == left || y == left ? 1 : 0) + (x == right || y == right ? 1 : 0) : 0);
        int next = (seat + 1) % board.Players;
        int lacks = board.GetCount(LacksStart + next);
        int block = ((lacks >> left) & 1) + ((lacks >> right) & 1);
        // Doubles are hard to place later: play them while they fit.
        int doubleBonus = a == b ? 6 : 0;
        return (a + b) * 2 + playable * 5 + control * 2 + block * 9 + doubleBonus;
    }

    private static int Encode((int From, int To) m) => Encode(m.From, m.To);
    private static int Encode(int from, int to) => (from + 1) * 10000 + to;
}
