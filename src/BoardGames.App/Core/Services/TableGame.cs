using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// The common part of the modern table games for 2 to 4 (tiles, cards, dice and points): a deal decided by a
/// seed, whose turn it is, the end on points, and a computer that plans a whole turn and then plays it a click
/// at a time. The grid's last cell keeps the turn: its owner is to act, and its count is the <see cref="Stage"/>.
/// <para>
/// A game says what can be done (<see cref="AddMoves"/>, <see cref="Buttons"/>), does it (<see cref="Play"/>) and
/// counts points (<see cref="ScoreOf"/>). Its state lives on the grid as usual: nothing here is remembered
/// between calls but the computer's plan, which is only a saving and is worked out again if it is lost.
/// </para>
/// </summary>
public abstract class TableGame(Random random) : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions, ICellLook
{
    public enum Stage { Undealt = 0, Playing = 1, Over = 2 }

    /// <summary>Encoded "from" of the deal: + a seed.</summary>
    public const int DealFrom = 100_000, Seeds = 90_000;

    protected Random Random { get; } = random;

    public abstract GameType Type { get; }
    protected abstract int GridSize { get; }
    /// <summary>For a game whose rule sets are played on boards of different sizes.</summary>
    protected virtual int GridSizeFor(int variant) => GridSize;
    protected virtual int MostPlayers => 4;
    protected virtual string DealLabel => "Deal";
    /// <summary>What to say before the first deal, if there is something to choose.</summary>
    protected virtual string? DealHint => null;

    // ── The turn ────────────────────────────────────────────────────

    protected bool IsValidBoard(Board board) => board.Size == GridSizeFor(board.Variant) && board.Depth == 1;
    protected int PlayersIn(Board board) => Math.Clamp(board.Players, 2, MostPlayers);
    protected IReadOnlyList<Player> Everyone(Board board) => PlayerTurns.InPlay(PlayersIn(board));
    public static int TurnCellOf(Board board) => board.CellCount - 1;
    public static Player ToAct(Board board) => board[TurnCellOf(board)];
    public static Stage StageOf(Board board) => (Stage)board.GetCount(TurnCellOf(board));
    protected static void SetTurn(Board board, Player p) => board.MakeMove(TurnCellOf(board), p, PieceType.None);
    protected static void Finish(Board board) => board.SetCount(TurnCellOf(board), (int)Stage.Over);
    protected Player After(Board board, Player p) => (Player)((int)p % PlayersIn(board) + 1);
    protected bool CanAct(Board board, Player p) => IsValidBoard(board) && p != Player.None && ToAct(board) == p && StageOf(board) != Stage.Over;
    protected static int Encode(int from, int to) => (from + 1) * 10000 + to;

    protected static void Set(Board board, int cell, Player p, PieceType piece, int count)
    {
        board.MakeMove(cell, p, piece);
        board.SetCount(cell, count);
    }

    /// <summary>The numbers from 0, shuffled the same way for the same seed.</summary>
    protected static int[] Shuffled(int n, Random rng)
    {
        var a = Enumerable.Range(0, n).ToArray();
        for (int i = n - 1; i > 0; i--) { int j = rng.Next(i + 1); (a[i], a[j]) = (a[j], a[i]); }
        return a;
    }

    // ── What a game provides ────────────────────────────────────────

    /// <summary>What lies on the table before the deal (plates for the points, and so on).</summary>
    protected virtual void LayOut(Board board) { }
    /// <summary>Shuffles and deals. May call <see cref="SetTurn"/>; the first player starts otherwise.</summary>
    protected abstract void Deal(Board board, Random rng);
    /// <summary>The moves made by clicking the board: from -1 for a single click.</summary>
    protected abstract void AddMoves(Board board, Player player, List<(int From, int To)> into);
    /// <summary>The moves with buttons.</summary>
    protected virtual IEnumerable<GameAction> Buttons(Board board, Player player) => [];
    /// <summary>Whether a "from" is a button's that carries a seed or the like, so any in its range will do.</summary>
    protected virtual bool AllowsHidden(Board board, Player player, int from, int to) => false;
    /// <summary>Where a "from" that no button lists may go: a skill move, whose steady-hand pushes are added to its button's "from".</summary>
    protected virtual IEnumerable<int> SkillDestinations(Board board, Player player, int from) => [];
    protected abstract void Play(Board board, int from, int to, Player player);
    public abstract int ScoreOf(Board board, Player player);
    /// <summary>Settles equal points: more is better.</summary>
    protected virtual int TieBreak(Board board, Player player) => 0;
    protected abstract int Choose(Board board, Player player, Difficulty difficulty);
    protected abstract string? Hint(Board board, Player player, Func<Player, string> name);
    public abstract string? Describe(Board before, Board after, int from, int to, Player mover);

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        SetTurn(board, Player.X);
        LayOut(board);
    }

    protected virtual int ComputerDeal(Board board, Difficulty difficulty) => DealMove();
    protected virtual int DealMove() => DealFrom + Random.Next(Seeds);
    protected virtual IReadOnlyList<GameAction> DealActions(Board board) =>
        [new GameAction(DealLabel, DealMove(), TurnCellOf(board), Primary: true)];
    protected virtual void StartDeal(Board board, int from) => Deal(board, new Random(from - DealFrom));

    protected virtual bool IsDeal(int from) => from >= DealFrom && from < DealFrom + Seeds;

    /// <summary>
    /// Deals from here up belong to a later edition of a game's rules, so that games saved under the first one still
    /// replay as they were played. There is room for <see cref="LaterSeeds"/> seeds: a move must fit in an int once encoded.
    /// </summary>
    public const int LaterFrom = DealFrom + Seeds, LaterSeeds = 20_000;

    private List<(int From, int To)> Moves(Board board, Player player)
    {
        var list = new List<(int From, int To)>();
        if (CanAct(board, player) && StageOf(board) == Stage.Playing) AddMoves(board, player, list);
        return list;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!CanAct(board, player)) return [];
        return [.. Moves(board, player).Select(m => m.From).Concat(GetActions(board, player).Select(a => a.From)).Distinct()];
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!CanAct(board, player)) return [];
        if (StageOf(board) == Stage.Undealt) return IsDeal(from) ? [TurnCellOf(board)] : [];
        var list = Moves(board, player).Where(m => m.From == from).Select(m => m.To).ToList();
        if (list.Count == 0) list.AddRange(Buttons(board, player).Where(a => a.From == from).Select(a => a.To));
        if (StageOf(board) == Stage.Playing && (list.Count == 0 || this is OrchardEchoRules)) list.AddRange(SkillDestinations(board, player, from));
        // A button that draws a number at random (deal the next round, swap these tiles) offers a new one each time it is
        // looked at: the one that was pressed counts just as much.
        if (list.Count == 0 && StageOf(board) == Stage.Playing && from >= board.CellCount)
            list.AddRange(new[] { 0, TurnCellOf(board) }.Where(to => AllowsHidden(board, player, from, to)));
        return [.. list.Distinct()];
    }

    /// <summary>Checks both visible choices and encoded computer actions without playing them.</summary>
    public bool IsLegalAction(Board board, int from, int to, Player player) =>
        CanAct(board, player) && (GetValidDestinations(board, from, player).Contains(to)
            || StageOf(board) == Stage.Playing && AllowsHidden(board, player, from, to));

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!IsLegalAction(board, from, to, player)) throw new InvalidOperationException("That isn't a move open now.");
        if (StageOf(board) == Stage.Undealt)
        {
            board.SetCount(TurnCellOf(board), (int)Stage.Playing);
            StartDeal(board, from);
            RefreshTable(board);
            return;
        }
        Play(board, from, to, player);
        RefreshTable(board);
    }

    protected virtual void RefreshTable(Board board) { }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player) => !CanAct(board, player) ? []
        : StageOf(board) == Stage.Undealt ? DealActions(board)
        : [.. Buttons(board, player)];

    /// <summary>Those in front once the game is over: more than one only when even <see cref="TieBreak"/> can't part them.</summary>
    protected List<Player> Winners(Board board)
    {
        var order = Everyone(board).Select(p => (Player: p, Score: ScoreOf(board, p), Tie: TieBreak(board, p))).OrderByDescending(x => x.Score).ThenByDescending(x => x.Tie).ToList();
        return [.. order.Where(x => x.Score == order[0].Score && x.Tie == order[0].Tie).Select(x => x.Player)];
    }

    public virtual GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || StageOf(board) != Stage.Over) return GameResult.InProgress;
        var top = Winners(board);
        return top.Count == 1 ? top[0].WinFor() : GameResult.Draw;
    }

    public virtual int HeuristicEvaluate(Board board, Player maximizer) => !IsValidBoard(board) ? 0
        : ScoreOf(board, maximizer) - Everyone(board).Where(p => p != maximizer).Max(p => ScoreOf(board, p));

    public virtual int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── The computer ────────────────────────────────────────────────

    private readonly Dictionary<ulong, int> _plan = [];

    private static ulong Fingerprint(Board board)
    {
        ulong h = 14695981039346656037;
        for (int i = 0; i < board.CellCount; i++)
        {
            h = (h ^ (uint)board.GetCount(i)) * 1099511628211;
            h = (h ^ (uint)board[i] * 31u) * 1099511628211;
        }
        return h;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!CanAct(board, player)) return null;
        if (StageOf(board) == Stage.Undealt) return Encode(ComputerDeal(board, difficulty), TurnCellOf(board));
        if (_plan.Count != 0 && _plan.TryGetValue(Fingerprint(board), out int planned)
            && (GetValidDestinations(board, planned / 10000 - 1, player).Contains(planned % 10000) || AllowsHidden(board, player, planned / 10000 - 1, planned % 10000))) return planned;
        return Choose(board, player, difficulty);
    }

    /// <summary>Keeps the rest of a turn for the clicks that follow, and returns its first.</summary>
    protected int Plan(Board board, Player player, IReadOnlyList<int> clicks)
    {
        _plan.Clear();
        var b = board.Clone();
        for (int i = 0; i < clicks.Count && ToAct(b) == player; i++)
        {
            _plan[Fingerprint(b)] = clicks[i];
            if (i + 1 < clicks.Count) ExecuteMove(b, clicks[i] / 10000 - 1, clicks[i] % 10000, player);
        }
        return clicks[0];
    }

    // ── Words ───────────────────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove) => DescribePhase(board, toMove, p => p.ToString());

    public string? DescribePhase(Board board, Player toMove, Func<Player, string> name) =>
        !CanAct(board, toMove) ? null : StageOf(board) == Stage.Undealt ? DealHint : Hint(board, toMove, name);

    public virtual string? DescribeResult(Board board, Func<Player, string> name) => !IsValidBoard(board) || StageOf(board) != Stage.Over ? null
        : string.Join(", ", Everyone(board).Select(p => $"{name(p)} {ScoreOf(board, p)}")) + ".";

    // ── How the cells look: each game says its own ──────────────────

    public abstract int Columns(int size);
    public abstract int Rows(int size);
    public virtual bool HidesInformation => false;
    public virtual bool IsPrivate(int cell, PieceType piece) => false;
    public virtual bool IsSecret(int cell) => false;
    public virtual bool MarksEveryChoice => true;
    public virtual bool ShowsGhost => false;
    public virtual (string Glyph, bool Tinted) TurnIcon(Player side) => ("●", true);
    public abstract string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible);
    public abstract (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible);

    protected static string LookOf(Player owner) => owner switch { Player.X => "look-x", Player.O => "look-o", Player.None => "look-tile", _ => "look-p" };
}
