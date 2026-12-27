using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// The position of a race game thrown with sticks or dice (<see cref="ThrowRace"/>), read from and written to a board
/// of 12×12 cells: the track (0–63), each side's pieces waiting (<see cref="HomeStart"/>) and brought home
/// (<see cref="DoneStart"/>), the throw as it fell, the throws still to be used, and the game's own numbers.
/// </summary>
public sealed class RaceState
{
    public const int Size = 12, Track = 64, HomeStart = 72, DoneStart = 76, TurnCell = 80, ThrownCell = 81, PendingStart = 84, NumberStart = 96, Numbers = 16, MaxPending = 12;

    public int Players, Turn, Variant;
    /// <summary>Whether the side to move throws next, rather than moves.</summary>
    public bool Throwing = true;
    /// <summary>The last throw, or −1, and who made it.</summary>
    public int Thrown = -1, ThrownBy;
    public List<int> Pending = [];
    /// <summary>The seat holding each place (−1 for none), how many pieces, and whether they carry the game's mark.</summary>
    public int[] Owner = new int[Track], Count = new int[Track];
    public bool[] Marked = new bool[Track];
    public int[] Home = new int[4], Done = new int[4], Own = new int[Numbers];

    public RaceState() => Array.Fill(Owner, -1);

    public RaceState Clone() => new()
    {
        Players = Players, Turn = Turn, Variant = Variant, Throwing = Throwing, Thrown = Thrown, ThrownBy = ThrownBy, Pending = [.. Pending],
        Owner = (int[])Owner.Clone(), Count = (int[])Count.Clone(), Marked = (bool[])Marked.Clone(), Home = (int[])Home.Clone(), Done = (int[])Done.Clone(), Own = (int[])Own.Clone(),
    };

    public void Put(int place, int seat, int count, bool marked = false) => (Owner[place], Count[place], Marked[place]) = count > 0 ? (seat, count, marked) : (-1, 0, false);
    public int OnTrack(int seat) => Enumerable.Range(0, Track).Where(k => Owner[k] == seat).Sum(k => Count[k]);

    public static RaceState Load(Board board)
    {
        var s = new RaceState { Players = board.Players, Variant = board.Variant };
        for (int k = 0; k < Track; k++)
            if (board[k] != Player.None) s.Put(k, (int)board[k] - 1, board.GetCount(k), board.GetPiece(k) == PieceType.King);
        for (int p = 0; p < 4; p++) { s.Home[p] = board.GetCount(HomeStart + p); s.Done[p] = board.GetCount(DoneStart + p); }
        s.Turn = Math.Max(0, (int)board[TurnCell] - 1);
        s.Throwing = board.GetPiece(TurnCell) != PieceType.Mark;
        s.Thrown = board.GetCount(ThrownCell) - 1;
        s.ThrownBy = Math.Max(0, (int)board[ThrownCell] - 1);
        for (int k = 0; k < MaxPending && board.GetCount(PendingStart + k) > 0; k++) s.Pending.Add(board.GetCount(PendingStart + k) - 10);
        for (int k = 0; k < Numbers; k++) s.Own[k] = board.GetCount(NumberStart + k);
        return s;
    }

    public void Save(Board board)
    {
        for (int k = 0; k < Track; k++) Set(board, k, Owner[k], Count[k], Marked[k] ? PieceType.King : PieceType.Pawn);
        for (int p = 0; p < 4; p++) { Set(board, HomeStart + p, p, Home[p]); Set(board, DoneStart + p, p, Done[p]); }
        Set(board, TurnCell, Turn, 1, Throwing ? PieceType.Hit : PieceType.Mark);
        Set(board, ThrownCell, ThrownBy, Thrown + 1, PieceType.Mark);
        for (int k = 0; k < MaxPending; k++) Set(board, PendingStart + k, Turn, k < Pending.Count ? Pending[k] + 10 : 0, PieceType.Mark);
        for (int k = 0; k < Numbers; k++) board.SetCount(NumberStart + k, Own[k]);
    }

    private static void Set(Board board, int cell, int seat, int count, PieceType piece = PieceType.Pawn)
    {
        board.UndoMove(cell);
        board.SetCount(cell, 0);
        if (count <= 0) return;
        board.MakeMove(cell, (Player)(seat + 1), piece);
        board.SetCount(cell, count);
    }
}

/// <summary>One thing a side can do with its throws: a stack from a place (or its waiting pieces) to a place, or home.</summary>
/// <param name="Uses">The throws it uses up.</param>
/// <param name="Single">Whether only one piece leaves the stack.</param>
public sealed record RaceMove(int From, int To, IReadOnlyList<int> Uses, bool Single = false);

/// <summary>
/// The shared part of race games thrown with sticks or dice: the throw is a move
/// (<c><see cref="ThrowFrom"/> + how they fell</c> → the throw's cell), its values are used up by moves from place to
/// place, and a throw or a capture may earn another. The computer weighs each move by the position it leads to; the
/// Hard one also looks at what the next side may throw.
/// </summary>
public abstract class ThrowRace(Random random) : IGameRules, IAiMoveProvider, IGameActions, IPhaseDescriber, IMoveNotation, ICellLook, IPartnerships
{
    public const int ThrowFrom = 100_000, SingleFrom = 150_000;

    // ── What a game provides ────────────────────────────────────────

    public abstract GameType Type { get; }
    protected abstract bool PlaysWith(int players);
    protected abstract void Begin(RaceState s);
    /// <summary>How many ways a throw can fall, all equally likely.</summary>
    protected abstract int Falls { get; }
    /// <summary>What the throw means: adds its values and says whether to throw again before moving.</summary>
    protected abstract bool Land(RaceState s, int fall);
    protected abstract List<RaceMove> Moves(RaceState s);
    /// <summary>Does the move, and says whether it earns another throw.</summary>
    protected abstract bool Go(RaceState s, RaceMove move);
    protected abstract int Winner(RaceState s);
    /// <summary>How well a seat stands, in steps of the track.</summary>
    protected abstract double Standing(RaceState s, int seat);
    protected abstract string ThrowLabel { get; }
    /// <summary>How a throw is called ("gae, 2").</summary>
    protected abstract string FallWord(int fall);
    protected virtual string Rule(RaceState s) => "Pick a piece to move.";
    protected virtual string PieceWord(int n) => n == 1 ? "a piece" : $"{n} pieces";
    protected virtual string PlaceWord(RaceState s, int place) => $"place {place + 1}";

    /// <summary>Whether the players sit in two pairs, each sharing one set of pieces.</summary>
    protected virtual bool InPairs(RaceState s) => false;
    /// <summary>Whose pieces a seat moves: its own, or with pairs those of the first of the two.</summary>
    protected int SideOf(RaceState s, int seat) => InPairs(s) ? seat % 2 : seat;
    protected int Side(RaceState s) => SideOf(s, s.Turn);
    protected int Sides(RaceState s) => InPairs(s) ? 2 : s.Players;

    // ── Playing ─────────────────────────────────────────────────────

    private bool Valid(Board board) => board.Size == RaceState.Size && board.Depth == 1 && PlaysWith(board.Players);

    public void InitializeBoard(Board board)
    {
        if (!Valid(board)) return;
        var s = new RaceState { Players = board.Players, Variant = board.Variant };
        Begin(s);
        s.Save(board);
    }

    private bool Turn(Board board, Player player, out RaceState s)
    {
        s = null!;
        if (!Valid(board) || player == Player.None || board[RaceState.TurnCell] != player) return false;
        s = RaceState.Load(board);
        return Winner(s) < 0;
    }

    private static int FromOf(RaceMove m) => m.Single ? SingleFrom + m.From : m.From;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!Turn(board, player, out var s)) return [];
        return s.Throwing ? [ThrowFrom] : Moves(s).Select(FromOf).Distinct().ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!Turn(board, player, out var s)) return [];
        if (s.Throwing) return from >= ThrowFrom && from < ThrowFrom + Falls ? [RaceState.ThrownCell] : [];
        return Moves(s).Where(m => FromOf(m) == from).Select(m => m.To).Distinct().ToList();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        var s = RaceState.Load(board);
        if (s.Throwing) Throw(s, from - ThrowFrom);
        else Move(s, Moves(s).First(m => FromOf(m) == from && m.To == to));
        s.Save(board);
    }

    private void Throw(RaceState s, int fall)
    {
        s.Thrown = fall;
        s.ThrownBy = s.Turn;
        s.Throwing = Land(s, fall) && s.Pending.Count < RaceState.MaxPending;
        Settle(s);
    }

    private void Move(RaceState s, RaceMove move)
    {
        foreach (int v in move.Uses) s.Pending.Remove(v);
        s.Throwing = Go(s, move);
        if (Winner(s) < 0) Settle(s);
    }

    /// <summary>Passes the turn on when there is nothing left to throw or move.</summary>
    private void Settle(RaceState s)
    {
        if (s.Throwing || s.Pending.Count > 0 && Moves(s).Count > 0) return;
        s.Pending.Clear();
        s.Turn = (s.Turn + 1) % s.Players;
        s.Throwing = true;
    }

    public bool ArePartners(Board board, Player a, Player b) => Valid(board) && RaceState.Load(board) is var s && SideOf(s, (int)a - 1) == SideOf(s, (int)b - 1);

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) =>
        Valid(board) && Winner(RaceState.Load(board)) is >= 0 and var w ? ((Player)(w + 1)).WinFor() : GameResult.InProgress;

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!Turn(board, player, out var s)) return [];
        if (s.Throwing) return [new GameAction(ThrowLabel, ThrowFrom + random.Next(Falls), RaceState.ThrownCell, Primary: true, Cell: RaceState.ThrownCell)];
        return [.. Moves(s).Where(m => m.Single).Select(m => new GameAction($"Move one piece off {PlaceWord(s, m.From)}", FromOf(m), m.To))];
    }

    // ── Words ───────────────────────────────────────────────────────

    protected static string Seat(int seat) => seat switch { 0 => "X", 1 => "O", _ => $"player {seat + 1}" };
    private static string Capital(string s) => char.ToUpperInvariant(s[0]) + s[1..];

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        var b = RaceState.Load(before);
        var a = RaceState.Load(after);
        if (from is >= ThrowFrom and < SingleFrom)
            return $"throws {FallWord(from - ThrowFrom)}{(a.Turn != b.Turn ? ", and can't move" : "")}";
        int seat = SideOf(b, (int)mover - 1), place = from >= SingleFrom ? from - SingleFrom : from;
        int n = place >= RaceState.HomeStart ? b.Home[seat] - a.Home[seat] : from >= SingleFrom ? 1 : b.Count[place];
        if (place >= RaceState.HomeStart) n = to < RaceState.Track ? a.Count[to] - (b.Owner[to] == seat ? b.Count[to] : 0) : n;
        string text = $"{(place >= RaceState.HomeStart ? "enters" : "moves")} {PieceWord(Math.Max(1, n))} {(to >= RaceState.Track ? "home" : $"to {PlaceWord(b, to)}")}";
        if (to < RaceState.Track && b.Owner[to] >= 0) text += b.Owner[to] == seat ? ", joining its own" : $", capturing {PieceWord(b.Count[to])}";
        return text;
    }

    public string? DescribePhase(Board board, Player toMove) => DescribePhase(board, toMove, p => Capital(Seat((int)p - 1)));

    public string? DescribePhase(Board board, Player toMove, Func<Player, string> name)
    {
        if (!Turn(board, toMove, out var s)) return null;
        string last = s.Thrown >= 0 && s.ThrownBy != s.Turn ? $"{name((Player)(s.ThrownBy + 1))} threw {FallWord(s.Thrown)}. " : "";
        string left = s.Pending.Count > 0 ? $"To use: {string.Join(", ", s.Pending)}. " : "";
        return s.Throwing ? $"{last}{left}{(s.ThrownBy == s.Turn && s.Thrown >= 0 ? "Throw again." : "Throw.")}" : $"{left}{Rule(s)}";
    }

    // ── How the cells look ──────────────────────────────────────────

    public int Columns(int size) => RaceState.Size;
    public int Rows(int size) => 8;
    public bool HidesInformation => false;
    public bool IsPrivate(int cell, PieceType piece) => false;
    public bool IsSecret(int cell) => false;

    public string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        string who = owner == Player.None ? "" : Capital(Seat((int)owner - 1));
        if (cell < RaceState.Track) return owner == Player.None ? $"Place {cell + 1}, empty" : $"{who}, {PieceWord(count)}, place {cell + 1}";
        if (cell is >= RaceState.HomeStart and < RaceState.HomeStart + 4) return count > 0 ? $"{who}, {PieceWord(count)} waiting" : "Nobody waiting";
        if (cell is >= RaceState.DoneStart and < RaceState.DoneStart + 4) return count > 0 ? $"{who}, {PieceWord(count)} home" : "Home";
        if (cell == RaceState.ThrownCell) return count > 0 ? $"The throw: {FallWord(count - 1)}" : "Nothing thrown yet";
        if (cell is >= RaceState.PendingStart and < RaceState.PendingStart + RaceState.MaxPending) return count > 0 ? $"{count - 10} still to use" : "";
        return cell == RaceState.TurnCell ? $"{who}'s turn" : "";
    }

    public (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (owner == Player.None) return ("", "");
        if (cell == RaceState.ThrownCell) return (FallWord(count - 1), "look-tile");
        if (cell >= RaceState.PendingStart) return ($"{count - 10}", "look-tile");
        return cell == RaceState.TurnCell ? ("▶", "look-tile") : ($"{(count > 1 ? count : "●")}{(piece == PieceType.King ? "′" : "")}", "look-tile");
    }

    // ── The computer ────────────────────────────────────────────────

    private double Score(RaceState s, int seat)
    {
        int w = Winner(s);
        if (w >= 0) return w == seat ? 10_000 : -10_000;
        return Standing(s, seat) - Enumerable.Range(0, Sides(s)).Where(p => p != seat).Max(p => Standing(s, p));
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => Valid(board) ? (int)(Score(RaceState.Load(board), SideOf(RaceState.Load(board), (int)maximizer - 1)) * 10) : 0;

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!Turn(board, player, out var s)) return null;
        if (s.Throwing) return (ThrowFrom + random.Next(Falls) + 1) * 10_000 + RaceState.ThrownCell;
        var moves = Moves(s);
        var pick = difficulty == Difficulty.Easy || moves.Count == 1 ? moves[random.Next(moves.Count)] : moves.MaxBy(m => Look(s, m, difficulty == Difficulty.Hard ? 1 : 0))!;
        return (FromOf(pick) + 1) * 10_000 + pick.To;
    }

    /// <summary>How many ways of using a last throw are looked at.</summary>
    private const int Width = 6;

    private double Quick(RaceState s, RaceMove move, int seat)
    {
        var next = s.Clone();
        Move(next, move);
        return Score(next, seat);
    }

    /// <summary>The worth of a move to the side making it: the position after its best use of the throws left, and with depth the average over what the next side may throw.</summary>
    private double Look(RaceState s, RaceMove move, int depth)
    {
        int turn = s.Turn, seat = Side(s);
        var next = s.Clone();
        Move(next, move);
        if (Winner(next) >= 0) return Score(next, seat);
        double bonus = next.Turn == turn && next.Throwing ? 3 : 0;
        if (next.Turn == turn && !next.Throwing)
        {
            var moves = Moves(next);
            // With one throw left every move is looked at in full; with more, only the most promising ones, to stay quick.
            if (next.Pending.Count == 1 && moves.Count <= Width) return moves.Max(m => Look(next, m, depth));
            return moves.OrderByDescending(m => Quick(next, m, seat)).Take(next.Pending.Count == 1 ? Width : next.Pending.Count == 2 ? 3 : 1).Max(m => Look(next, m, depth));
        }
        if (depth == 0 || next.Turn == turn) return Score(next, seat) + bonus;
        double total = 0;
        for (int fall = 0; fall < Falls; fall++)
        {
            var reply = next.Clone();
            int other = reply.Turn;
            Throw(reply, fall);
            if (reply.Turn != other || reply.Throwing) { total += Score(reply, seat); continue; }
            var best = Moves(reply).MaxBy(m => Look(reply, m, 0))!;
            Move(reply, best);
            total += Score(reply, seat);
        }
        return total / Falls + bonus;
    }
}
