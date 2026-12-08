using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Ludo for 2 to 4 players, four tokens each, on the cross-shaped board (<see cref="LudoBoard"/>).
/// Roll the die, then move one token that many squares clockwise. A 6 brings a token out of the yard
/// onto your start square, and earns another roll. Landing on other players' tokens sends them back
/// to their yard, except on the safe squares (the start squares and the stars). After going round,
/// tokens turn up their own home column and need an exact roll to reach home. First with all four
/// home wins.
///
/// Board cells (15×15): a cell's count holds every token on it, one base-5 digit per player
/// (digit k = player k+1's tokens), and its owner is one of them. Yards, home columns and the four
/// home cells in the centre are cells like the track. <see cref="DiceCell"/> (the centre) holds the die
/// in hand (owner = whoever rolled, count = the number); <see cref="RollerCell"/> says who rolls next.
/// A roll is a move <c>from = <see cref="RollFrom"/> + die</c>, <c>to = <see cref="DiceCell"/></c>, so
/// replays, undo and online games reproduce the same rolls.
/// </summary>
public sealed class LudoRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.Ludo;

    public const int BoardDimension = LudoBoard.Size;
    public const int DiceCell = LudoBoard.CentreCell, RollerCell = 0;
    public const int RollFrom = 200_000;
    public const int Tokens = 4;
    public static readonly int[] PlayerCounts = [2, 3, 4];

    private readonly Random _random;

    public LudoRules() : this(new Random()) { }

    public LudoRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == BoardDimension && board.Depth == 1;
    private static int Players(Board board) => Math.Clamp(board.Players, 2, 4);
    private static bool InGame(Board board, Player p) => p != Player.None && (int)p <= Players(board);

    // ── Tokens on cells ─────────────────────────────────────────────

    private static readonly int[] Pow5 = [1, 5, 25, 125, 625, 3125];

    /// <summary>How many of <paramref name="p"/>'s tokens are on <paramref name="cell"/>.</summary>
    public static int TokensOn(Board board, int cell, Player p) =>
        cell == DiceCell || cell == RollerCell ? 0 : board.GetCount(cell) / Pow5[(int)p - 1] % 5;

    private static void AddTokens(Board board, int cell, Player p, int delta)
    {
        int code = board.GetCount(cell) + delta * Pow5[(int)p - 1];
        if (code <= 0) { board.UndoMove(cell); return; }
        int first = Enumerable.Range(1, 6).First(i => code / Pow5[i - 1] % 5 > 0);
        board.MakeMove(cell, (Player)first, PieceType.Pawn);
        board.SetCount(cell, code);
    }

    /// <summary>Each of <paramref name="p"/>'s tokens as progress from its start: -1 in the yard, 0–55 on the way, 56 home.</summary>
    public static List<int> Steps(Board board, Player p)
    {
        int seat = LudoBoard.SeatOf(p, Players(board));
        var steps = new List<int>();
        foreach (var cell in LudoBoard.YardCells(seat))
            for (int n = TokensOn(board, cell, p); n > 0; n--) steps.Add(-1);
        for (int step = 0; step <= LudoBoard.HomeStep; step++)
            for (int n = TokensOn(board, LudoBoard.CellAt(seat, step), p); n > 0; n--) steps.Add(step);
        return steps;
    }

    /// <summary>The step a token of <paramref name="p"/> on <paramref name="cell"/> has reached, -1 for the yard, null if none.</summary>
    private static int? StepAt(Board board, int cell, Player p)
    {
        if (TokensOn(board, cell, p) == 0) return null;
        int seat = LudoBoard.SeatOf(p, Players(board));
        if (LudoBoard.YardCells(seat).Contains(cell)) return -1;
        for (int step = 0; step <= LudoBoard.HomeStep; step++)
            if (LudoBoard.CellAt(seat, step) == cell) return step;
        return null;
    }

    // ── Dice ────────────────────────────────────────────────────────

    public static (Player Owner, int Die) DieInHand(Board board) => (board[DiceCell], board.GetCount(DiceCell));
    public static Player Roller(Board board) => board[RollerCell];

    private static void SetDie(Board board, Player owner, int die)
    {
        if (die == 0) { board.UndoMove(DiceCell); return; }
        board.MakeMove(DiceCell, owner, PieceType.Hit);
        board.SetCount(DiceCell, die);
    }

    private static void SetRoller(Board board, Player p) => board.MakeMove(RollerCell, p, PieceType.Mark);

    public static bool IsRoll(int from) => from > RollFrom && from <= RollFrom + 6;

    // ── Moves ───────────────────────────────────────────────────────

    /// <summary>A token move: from a cell to a cell, ending at <c>Step</c> (and the cell it came from was at <c>FromStep</c>).</summary>
    private readonly record struct TokenMove(int From, int To, int FromStep, int ToStep);

    private static List<TokenMove> LegalMoves(Board board, Player p)
    {
        var (owner, die) = DieInHand(board);
        if (owner != p || die == 0) return [];
        int seat = LudoBoard.SeatOf(p, Players(board));
        var moves = new List<TokenMove>();
        foreach (var cell in LudoBoard.YardCells(seat))
            if (die == 6 && TokensOn(board, cell, p) > 0)
                moves.Add(new TokenMove(cell, LudoBoard.CellAt(seat, 0), -1, 0));
        for (int step = 0; step < LudoBoard.HomeStep; step++)
        {
            int cell = LudoBoard.CellAt(seat, step);
            if (TokensOn(board, cell, p) == 0 || step + die > LudoBoard.HomeStep) continue;
            moves.Add(new TokenMove(cell, LudoBoard.CellAt(seat, step + die), step, step + die));
        }
        return moves;
    }

    private bool MustRoll(Board board, Player p) =>
        IsValidBoard(board) && InGame(board, p) && DieInHand(board).Die == 0 && Roller(board) == p
        && CheckResult(board) == GameResult.InProgress;

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        int players = Players(board);
        foreach (var p in PlayerTurns.InPlay(players))
            foreach (var cell in LudoBoard.YardCells(LudoBoard.SeatOf(p, players)))
                AddTokens(board, cell, p, 1);
        SetRoller(board, Player.X);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        int players = Players(board);
        foreach (var p in PlayerTurns.InPlay(players))
            if (TokensOn(board, LudoBoard.HomeCell(LudoBoard.SeatOf(p, players)), p) >= Tokens) return p.WinFor();
        return GameResult.InProgress;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || !InGame(board, player)) return [];
        if (MustRoll(board, player)) return [-1];
        return LegalMoves(board, player).Select(m => m.From).Distinct().ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board) || !InGame(board, player)) return [];
        if (MustRoll(board, player)) return from == -1 || IsRoll(from) ? [DiceCell] : [];
        return LegalMoves(board, player).Where(m => m.From == from).Select(m => m.To).Distinct().ToList();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (IsRoll(from))
        {
            if (!MustRoll(board, player)) throw new InvalidOperationException("It isn't this player's roll.");
            SetDie(board, player, from - RollFrom);
            board.UndoMove(RollerCell);
            if (LegalMoves(board, player).Count == 0) EndTurn(board, player);
            return;
        }
        if (from == -1) throw new ArgumentException("Roll the die with an encoded roll move.", nameof(from));

        var move = LegalMoves(board, player).FirstOrDefault(m => m.From == from && m.To == to);
        if (move == default) throw new ArgumentOutOfRangeException(nameof(to), "Not a legal Ludo move with this roll.");

        AddTokens(board, from, player, -1);
        // Landing on other players' tokens away from the safe squares sends them home to their yards.
        if (move.ToStep <= LudoBoard.LastTrackStep && !LudoBoard.SafeCells.Contains(to))
        {
            foreach (var other in PlayerTurns.InPlay(Players(board)).Where(o => o != player))
            {
                for (int n = TokensOn(board, to, other); n > 0; n--)
                {
                    AddTokens(board, to, other, -1);
                    var yard = LudoBoard.YardCells(LudoBoard.SeatOf(other, Players(board)));
                    AddTokens(board, yard.First(c => TokensOn(board, c, other) == 0), other, 1);
                }
            }
        }
        AddTokens(board, to, player, 1);
        EndTurn(board, player);
    }

    /// <summary>The die is used (or can't be): a 6 rolls again, anything else passes the die on.</summary>
    private void EndTurn(Board board, Player player)
    {
        int die = DieInHand(board).Die;
        SetDie(board, player, 0);
        if (CheckResult(board) != GameResult.InProgress) { board.UndoMove(RollerCell); return; }
        SetRoller(board, die == 6 ? player : player.Next(Players(board)));
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer play ───────────────────────────────────────────────

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board)) return null;
        if (MustRoll(board, player)) return (RollFrom + _random.Next(1, 7) + 1) * 10000 + DiceCell;
        var moves = LegalMoves(board, player);
        if (moves.Count == 0) return null;
        var pick = difficulty == Difficulty.Easy
            ? moves[_random.Next(moves.Count)]
            : moves.OrderByDescending(m => Score(board, player, m, difficulty == Difficulty.Hard) + _random.NextDouble()).First();
        return (pick.From + 1) * 10000 + pick.To;
    }

    /// <summary>
    /// How good a token move looks: captures, getting home or into the home column, leaving the yard
    /// and reaching safety score well; ending where an opponent could land next roll scores badly.
    /// </summary>
    private static double Score(Board board, Player me, TokenMove m, bool hard)
    {
        double score = m.ToStep - Math.Max(0, m.FromStep);
        int players = Players(board);
        bool onTrack = m.ToStep <= LudoBoard.LastTrackStep;
        if (onTrack && !LudoBoard.SafeCells.Contains(m.To))
            foreach (var o in PlayerTurns.InPlay(players).Where(o => o != me))
                if (TokensOn(board, m.To, o) > 0) score += 30 + StepAt(board, m.To, o).GetValueOrDefault() * (hard ? 0.5 : 0);
        if (m.ToStep == LudoBoard.HomeStep) score += 25;
        else if (m.ToStep > LudoBoard.LastTrackStep && m.FromStep <= LudoBoard.LastTrackStep) score += 15;
        if (m.FromStep == -1) score += 20;
        if (onTrack && LudoBoard.SafeCells.Contains(m.To)) score += 8;

        int Danger(int cell) => Threats(board, me, cell, players);
        if (onTrack && !LudoBoard.SafeCells.Contains(m.To)) score -= (hard ? 14 : 8) * Danger(m.To);
        // Moving a token out of danger is worth something too.
        if (hard && m.FromStep is >= 0 and <= LudoBoard.LastTrackStep && !LudoBoard.SafeCells.Contains(m.From))
            score += 6 * Danger(m.From);
        return score;
    }

    /// <summary>How many opponent tokens sit 1–6 squares behind <paramref name="cell"/> on the track.</summary>
    private static int Threats(Board board, Player me, int cell, int players)
    {
        int index = Array.IndexOf(LudoBoard.Track, cell);
        if (index < 0) return 0;
        int threats = 0;
        foreach (var o in PlayerTurns.InPlay(players).Where(o => o != me))
        {
            for (int back = 1; back <= 6; back++)
            {
                int behind = LudoBoard.Track[(index - back + LudoBoard.TrackLength) % LudoBoard.TrackLength];
                // Only tokens still going round (not about to turn into their home column) count.
                if (StepAt(board, behind, o) is int s and >= 0 && s + back <= LudoBoard.LastTrackStep) threats += TokensOn(board, behind, o);
            }
        }
        return threats;
    }

    private static double Progress(Board board, Player p) =>
        Steps(board, p).Sum(s => s < 0 ? -6.0 : s == LudoBoard.HomeStep ? 70.0 : s);

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        double mine = Progress(board, maximizer);
        double best = PlayerTurns.InPlay(Players(board)).Where(p => p != maximizer).Select(p => Progress(board, p)).DefaultIfEmpty(0).Max();
        return (int)(mine - best);
    }

    // ── Describing ──────────────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || !InGame(board, toMove) || CheckResult(board) != GameResult.InProgress) return null;
        if (MustRoll(board, toMove)) return Steps(board, toMove).All(s => s < 0)
            ? "Roll the die: you need a 6 to bring a token out."
            : "Roll the die.";
        var (owner, die) = DieInHand(board);
        if (owner != toMove || die == 0) return null;
        return die == 6 ? "You rolled 6: bring a token out or move one, then roll again." : $"You rolled {die}: pick a token to move.";
    }

    /// <summary>"Rolled 6", "Out onto the start", "12 → 16", "12 → 16 ×1" (sent a token home), "53 → home".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (IsRoll(from)) return $"Rolled {from - RollFrom}";
        if (from < 0) return null;
        var step = StepAt(before, from, mover);
        if (step is null) return null;
        int seat = LudoBoard.SeatOf(mover, Players(before));
        int end = Enumerable.Range(0, LudoBoard.HomeStep + 1).First(s => LudoBoard.CellAt(seat, s) == to);
        int sent = PlayerTurns.InPlay(Players(before)).Where(o => o != mover).Sum(o => TokensOn(before, to, o) - TokensOn(after, to, o));
        string where = end == LudoBoard.HomeStep ? "home" : (end + 1).ToString();
        string text = step == -1 ? "Out onto the start" : $"{step + 1} → {where}";
        return sent > 0 ? $"{text} ×{sent}" : text;
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!MustRoll(board, player)) return [];
        return [new GameAction("🎲 Roll", RollFrom + _random.Next(1, 7), DiceCell, Primary: true, Cell: DiceCell)];
    }
}
