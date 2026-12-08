using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Pachisi, the traditional Indian race game, for 2 to 4 players with four pieces each
/// (<see cref="PachisiBoard"/>). Six cowrie shells are thrown and the number landing mouth up
/// scores: 2–6 as shown, 1 up scores 10, none up scores 25. Grace throws (6, 10, 25) bring a piece
/// out of the Charkoni and earn another throw. Pieces go down their own arm, anticlockwise round the
/// board and back up to the Charkoni; any throw that reaches it takes a piece home (no throw scores 1,
/// so an exact finish could leave a piece stuck one square away). Landing on an opponent's
/// pieces sends them back to the Charkoni, except on the castle squares. With four players, opposite
/// players are partners: they never capture each other, and a pair wins when all eight of their pieces are home.
///
/// Board cells (19×19): a cell's count holds every piece on it, one base-5 digit per player and
/// direction (digit 2k: player k+1 going out or round, 2k+1: coming back up the middle column, which
/// the same cells carry on the way out). <see cref="ThrowCell"/> (the centre) holds the throw in hand
/// (owner = thrower, count = shells up + 1); <see cref="ThrowerCell"/> says who throws next.
/// A throw is a move <c>from = <see cref="ThrowFrom"/> + shells up</c>, <c>to = <see cref="ThrowCell"/></c>.
/// </summary>
public sealed class PachisiRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.Pachisi;

    public const int BoardDimension = PachisiBoard.Size;
    public const int ThrowCell = PachisiBoard.CentreCell, ThrowerCell = 0;
    public const int ThrowFrom = 200_000;
    public const int Pieces = 4;
    public static readonly int[] PlayerCounts = [2, 3, 4];

    private readonly Random _random;

    public PachisiRules() : this(new Random()) { }

    public PachisiRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == BoardDimension && board.Depth == 1;
    private static int Players(Board board) => Math.Clamp(board.Players, 2, 4);
    private static bool InGame(Board board, Player p) => p != Player.None && (int)p <= Players(board);
    private static int Seat(Board board, Player p) => PachisiBoard.SeatOf(p, Players(board));

    // ── Pieces on cells ─────────────────────────────────────────────

    private static int Digit(Player p, bool returning) => ((int)p - 1) * 2 + (returning ? 1 : 0);
    private static int Pow5(int k) => k == 0 ? 1 : 5 * Pow5(k - 1);

    /// <summary>How many of <paramref name="p"/>'s pieces are on <paramref name="cell"/>, going one way.</summary>
    public static int PiecesOn(Board board, int cell, Player p, bool returning = false) =>
        cell == ThrowCell || cell == ThrowerCell ? 0 : board.GetCount(cell) / Pow5(Digit(p, returning)) % 5;

    private static int AllPiecesOn(Board board, int cell, Player p) => PiecesOn(board, cell, p) + PiecesOn(board, cell, p, true);

    private static void AddPieces(Board board, int cell, Player p, bool returning, int delta)
    {
        int code = board.GetCount(cell) + delta * Pow5(Digit(p, returning));
        if (code <= 0) { board.UndoMove(cell); return; }
        int digit = Enumerable.Range(0, 8).First(k => code / Pow5(k) % 5 > 0);
        board.MakeMove(cell, (Player)(digit / 2 + 1), PieceType.Pawn);
        board.SetCount(cell, code);
    }

    /// <summary>Each of <paramref name="p"/>'s pieces as progress: -1 waiting in the Charkoni, up to 82 home.</summary>
    public static List<int> Steps(Board board, Player p)
    {
        int seat = Seat(board, p);
        var steps = Enumerable.Repeat(-1, PiecesOn(board, PachisiBoard.WaitingCell(seat), p)).ToList();
        for (int step = 0; step <= PachisiBoard.HomeStep; step++)
            for (int n = PiecesOn(board, PachisiBoard.CellAt(seat, step), p, PachisiBoard.Returning(step)); n > 0; n--) steps.Add(step);
        return steps;
    }

    /// <summary>The steps reached by <paramref name="p"/>'s pieces on <paramref name="cell"/> (out and back can share a middle square).</summary>
    private static IEnumerable<int> StepsAt(Board board, int cell, Player p)
    {
        int seat = Seat(board, p);
        if (cell == PachisiBoard.WaitingCell(seat) && PiecesOn(board, cell, p) > 0) yield return -1;
        for (int step = 0; step <= PachisiBoard.HomeStep; step++)
            if (PachisiBoard.CellAt(seat, step) == cell && PiecesOn(board, cell, p, PachisiBoard.Returning(step)) > 0) yield return step;
    }

    private static bool AllHome(Board board, Player p) =>
        PiecesOn(board, PachisiBoard.HomeCell(Seat(board, p)), p) >= Pieces;

    // ── Throws ──────────────────────────────────────────────────────

    /// <summary>The throw in hand: who threw it and how many shells are mouth up (-1 for none in hand).</summary>
    public static (Player Owner, int MouthsUp) ThrowInHand(Board board) =>
        board.GetCount(ThrowCell) > 0 ? (board[ThrowCell], board.GetCount(ThrowCell) - 1) : (Player.None, -1);

    public static Player Thrower(Board board) => board[ThrowerCell];

    private static void SetThrow(Board board, Player owner, int mouthsUp)
    {
        if (mouthsUp < 0) { board.UndoMove(ThrowCell); return; }
        board.MakeMove(ThrowCell, owner, PieceType.Hit);
        board.SetCount(ThrowCell, mouthsUp + 1);
    }

    private static void SetThrower(Board board, Player p) => board.MakeMove(ThrowerCell, p, PieceType.Mark);

    public static bool IsThrow(int from) => from >= ThrowFrom && from <= ThrowFrom + 6;

    // ── Moves ───────────────────────────────────────────────────────

    private readonly record struct PieceMove(int From, int To, int FromStep, int ToStep);

    private static List<PieceMove> LegalMoves(Board board, Player p)
    {
        var (owner, up) = ThrowInHand(board);
        if (owner != p || up < 0) return [];
        int seat = Seat(board, p), score = PachisiBoard.Score(up);
        var moves = new List<PieceMove>();
        int waiting = PachisiBoard.WaitingCell(seat);
        if (PachisiBoard.IsGrace(up) && PiecesOn(board, waiting, p) > 0)
            moves.Add(new PieceMove(waiting, PachisiBoard.CellAt(seat, 0), -1, 0));
        var seen = new HashSet<(int, int)>();
        foreach (var step in Steps(board, p).Where(s => s >= 0 && s < PachisiBoard.HomeStep).Distinct())
        {
            int end = Math.Min(PachisiBoard.HomeStep, step + score);
            var m = new PieceMove(PachisiBoard.CellAt(seat, step), PachisiBoard.CellAt(seat, end), step, end);
            if (seen.Add((m.From, m.To))) moves.Add(m);
        }
        return moves;
    }

    private bool MustThrow(Board board, Player p) =>
        IsValidBoard(board) && InGame(board, p) && ThrowInHand(board).MouthsUp < 0 && Thrower(board) == p
        && CheckResult(board) == GameResult.InProgress;

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (var p in PlayerTurns.InPlay(Players(board)))
            AddPieces(board, PachisiBoard.WaitingCell(Seat(board, p)), p, false, Pieces);
        SetThrower(board, Player.X);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        int players = Players(board);
        foreach (var p in PlayerTurns.InPlay(players))
        {
            if (!AllHome(board, p)) continue;
            var partner = PachisiBoard.PartnerOf(p, players);
            if (partner == Player.None) return p.WinFor();
            // A partnership wins when both are home; the result names its first player (X or O).
            if (AllHome(board, partner)) return ((int)p < (int)partner ? p : partner).WinFor();
        }
        return GameResult.InProgress;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || !InGame(board, player)) return [];
        if (MustThrow(board, player)) return [-1];
        return LegalMoves(board, player).Select(m => m.From).Distinct().ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board) || !InGame(board, player)) return [];
        if (MustThrow(board, player)) return from == -1 || IsThrow(from) ? [ThrowCell] : [];
        return LegalMoves(board, player).Where(m => m.From == from).Select(m => m.To).Distinct().ToList();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (IsThrow(from))
        {
            if (!MustThrow(board, player)) throw new InvalidOperationException("It isn't this player's throw.");
            SetThrow(board, player, from - ThrowFrom);
            board.UndoMove(ThrowerCell);
            if (LegalMoves(board, player).Count == 0) EndTurn(board, player);
            return;
        }
        if (from == -1) throw new ArgumentException("Throw the shells with an encoded throw move.", nameof(from));

        // Where a middle square holds pieces going both ways, move the one furthest along that can make it.
        var move = LegalMoves(board, player).Where(m => m.From == from && m.To == to).OrderByDescending(m => m.FromStep).FirstOrDefault();
        if (move == default) throw new ArgumentOutOfRangeException(nameof(to), "Not a legal Pachisi move with this throw.");

        int players = Players(board);
        AddPieces(board, from, player, PachisiBoard.Returning(move.FromStep), -1);
        bool onLoop = move.ToStep is >= PachisiBoard.LoopStart and <= PachisiBoard.LastLoopStep;
        if (onLoop && !PachisiBoard.Castles.Contains(to))
        {
            var partner = PachisiBoard.PartnerOf(player, players);
            foreach (var other in PlayerTurns.InPlay(players).Where(o => o != player && o != partner))
            {
                int n = PiecesOn(board, to, other);
                if (n == 0) continue;
                AddPieces(board, to, other, false, -n);
                AddPieces(board, PachisiBoard.WaitingCell(Seat(board, other)), other, false, n);
            }
        }
        AddPieces(board, to, player, PachisiBoard.Returning(move.ToStep), 1);
        EndTurn(board, player);
    }

    /// <summary>The throw is used (or can't be): a grace throw throws again, anything else passes on.</summary>
    private void EndTurn(Board board, Player player)
    {
        int up = ThrowInHand(board).MouthsUp;
        SetThrow(board, player, -1);
        if (CheckResult(board) != GameResult.InProgress) { board.UndoMove(ThrowerCell); return; }
        var next = PachisiBoard.IsGrace(up) && !AllHome(board, player) ? player : player.Next(Players(board));
        // Players with every piece home sit out (only in partnerships can the game go on without them).
        for (int i = 0; i < 4 && AllHome(board, next); i++) next = next.Next(Players(board));
        SetThrower(board, next);
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer play ───────────────────────────────────────────────

    /// <summary>Six shells, each landing mouth up about half the time.</summary>
    private int ThrowShells() => Enumerable.Range(0, 6).Count(_ => _random.Next(2) == 0);

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board)) return null;
        if (MustThrow(board, player)) return (ThrowFrom + ThrowShells() + 1) * 10000 + ThrowCell;
        var moves = LegalMoves(board, player);
        if (moves.Count == 0) return null;
        var pick = difficulty == Difficulty.Easy
            ? moves[_random.Next(moves.Count)]
            : moves.OrderByDescending(m => Score(board, player, m, difficulty == Difficulty.Hard) + _random.NextDouble()).First();
        return (pick.From + 1) * 10000 + pick.To;
    }

    private static double Score(Board board, Player me, PieceMove m, bool hard)
    {
        int players = Players(board);
        var partner = PachisiBoard.PartnerOf(me, players);
        double score = m.ToStep - Math.Max(0, m.FromStep);
        bool onLoop = m.ToStep is >= PachisiBoard.LoopStart and <= PachisiBoard.LastLoopStep;
        if (onLoop && !PachisiBoard.Castles.Contains(m.To))
            foreach (var o in PlayerTurns.InPlay(players).Where(o => o != me && o != partner))
                score += 35 * PiecesOn(board, m.To, o);
        if (m.ToStep == PachisiBoard.HomeStep) score += 30;
        else if (m.ToStep > PachisiBoard.LastLoopStep && m.FromStep <= PachisiBoard.LastLoopStep) score += 18; // safe on the way home
        if (m.FromStep == -1) score += 22;
        if (onLoop && PachisiBoard.Castles.Contains(m.To)) score += 9;
        if (onLoop && !PachisiBoard.Castles.Contains(m.To)) score -= (hard ? 12 : 7) * Threats(board, me, m.To);
        if (hard && m.FromStep is >= PachisiBoard.LoopStart and <= PachisiBoard.LastLoopStep && !PachisiBoard.Castles.Contains(m.From))
            score += 5 * Threats(board, me, m.From);
        return score;
    }

    /// <summary>Opponent pieces on the loop within one ordinary throw (2–6) or a 10 behind <paramref name="cell"/>.</summary>
    private static int Threats(Board board, Player me, int cell)
    {
        int index = Array.IndexOf(PachisiBoard.Loop, cell);
        if (index < 0) return 0;
        int players = Players(board);
        var partner = PachisiBoard.PartnerOf(me, players);
        int threats = 0;
        foreach (var o in PlayerTurns.InPlay(players).Where(o => o != me && o != partner))
            foreach (var back in new[] { 2, 3, 4, 5, 6, 10 })
            {
                int behind = PachisiBoard.Loop[(index - back + PachisiBoard.LoopLength) % PachisiBoard.LoopLength];
                if (StepsAt(board, behind, o).Any(s => s >= PachisiBoard.LoopStart && s + back <= PachisiBoard.LastLoopStep))
                    threats += PiecesOn(board, behind, o);
            }
        return threats;
    }

    private static double Progress(Board board, Player p) =>
        Steps(board, p).Sum(s => s < 0 ? -10.0 : s == PachisiBoard.HomeStep ? 100.0 : s);

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        int players = Players(board);
        var partner = PachisiBoard.PartnerOf(maximizer, players);
        double mine = Progress(board, maximizer) + (partner == Player.None ? 0 : Progress(board, partner));
        double best = PlayerTurns.InPlay(players).Where(p => p != maximizer && p != partner)
            .Select(p => Progress(board, p) + (PachisiBoard.PartnerOf(p, players) is var q && q != Player.None ? Progress(board, q) : 0))
            .DefaultIfEmpty(0).Max();
        return (int)(mine - best);
    }

    // ── Describing ──────────────────────────────────────────────────

    public static string ThrowName(int mouthsUp) =>
        $"{PachisiBoard.Score(mouthsUp)} ({mouthsUp} {(mouthsUp == 1 ? "shell" : "shells")} up)";

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || !InGame(board, toMove) || CheckResult(board) != GameResult.InProgress) return null;
        if (MustThrow(board, toMove)) return Steps(board, toMove).All(s => s < 0)
            ? "Throw the cowries: you need a grace throw (6, 10 or 25) to bring a piece out."
            : "Throw the cowries.";
        var (owner, up) = ThrowInHand(board);
        if (owner != toMove || up < 0) return null;
        return PachisiBoard.IsGrace(up)
            ? $"You threw {ThrowName(up)}, a grace throw: bring a piece out or move one, then throw again."
            : $"You threw {ThrowName(up)}: pick a piece to move.";
    }

    /// <summary>"Threw 10 (1 shell up)", "Out of the Charkoni", "12 → 22", "12 → 22 ×1", "78 → home".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (IsThrow(from)) return $"Threw {ThrowName(from - ThrowFrom)}";
        if (from < 0) return null;
        var (_, up) = ThrowInHand(before);
        if (up < 0) return null;
        int seat = Seat(before, mover), score = PachisiBoard.Score(up);
        int? start = StepsAt(before, from, mover).Where(s => s == -1 ? PachisiBoard.CellAt(seat, 0) == to : PachisiBoard.CellAt(seat, Math.Min(PachisiBoard.HomeStep, s + score)) == to)
            .Cast<int?>().OrderByDescending(s => s).FirstOrDefault();
        if (start is null) return null;
        int players = Players(before);
        int sent = PlayerTurns.InPlay(players).Where(o => o != mover).Sum(o => Math.Max(0, PiecesOn(before, to, o) - PiecesOn(after, to, o)));
        int end = start == -1 ? 0 : Math.Min(PachisiBoard.HomeStep, start.Value + score);
        string text = start == -1 ? "Out of the Charkoni" : $"{start + 1} → {(end == PachisiBoard.HomeStep ? "home" : (end + 1).ToString())}";
        return sent > 0 ? $"{text} ×{sent}" : text;
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!MustThrow(board, player)) return [];
        return [new GameAction("🐚 Throw", ThrowFrom + ThrowShells(), ThrowCell, Primary: true, Cell: ThrowCell)];
    }
}
