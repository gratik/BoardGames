using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Knockabout, a card-driven race with bumping for 2 to 4 players, four tokens each, on the Ludo
/// cross (<see cref="LudoBoard"/>). Instead of a die you draw a card, and each card has its own rule:
/// Launch brings a token out of base (or moves 1), Back Four moves backwards, Split Seven can be
/// shared between two tokens, Ten or Back One, Trade Places swaps with an opponent's token (or moves
/// 11), and Knock! jumps a token out of base straight onto an opponent's token. Landing on an
/// opponent anywhere on the track sends it back to its base; you can't land on your own tokens.
/// Tokens go round once, up their home row and need an exact count to get home. First with all four
/// home wins.
///
/// Board cells (15×15, Ludo's geometry): token cells hold each player's tokens as base-5 digits, as in
/// Ludo. Cell 0 marks who draws next; cells 1–5 and 15–20 count the cards left of each kind
/// (<see cref="CardDeck"/>); 14 is the pile, 29 the card in hand (owner = who holds it, count = card + 1)
/// and 44 a split move in progress (count = steps left × 1000 + the cell of the token already moved + 1).
/// Drawing is a move <c>from = <see cref="DrawFrom"/> + card</c>, <c>to = <see cref="HandCell"/></c>.
/// A token's progress is a Ludo step (0–50 the track, 51–55 the home row, 56 home), plus -1 for the
/// base and <see cref="BehindStart"/> for the square just behind its start, which only a backward move reaches.
/// </summary>
public sealed partial class KnockaboutRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions, IPartnerships
{
    public GameType Type => GameType.Knockabout;

    public const int BoardDimension = LudoBoard.Size;
    public const int DrawerCell = 0, PileCell = 14, HandCell = 29, SplitCell = 44;
    public const int DrawFrom = 200_000;
    public const int Tokens = 4, Base = -1, BehindStart = -2;
    public static readonly int[] PlayerCounts = [2, 3, 4];

    public const int Launch = 0, Two = 1, Three = 2, BackFour = 3, Five = 4, SplitSeven = 5, Eight = 6,
        TenOrBackOne = 7, TradePlaces = 8, Twelve = 9, Knock = 10, CardKinds = 11;

    public static readonly string[] CardNames =
        ["Launch", "Two", "Three", "Back Four", "Five", "Split Seven", "Eight", "Ten or Back One", "Trade Places", "Twelve", "Knock!"];

    /// <summary>How far each card moves a token forward (Launch's 1, Trade Places' 11), or 0.</summary>
    private static readonly int[] Forward = [1, 2, 3, 0, 5, 7, 8, 10, 11, 12, 0];

    private static readonly int[] FullDeck = [5, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4];
    public static readonly CardDeck Deck = new([1, 2, 3, 4, 5, 15, 16, 17, 18, 19, 20], PileCell, FullDeck);

    // Here, not with the island rules, because the bookkeeping cells below need them first.
    public static readonly int[] PlayedCells = [9, 10, 11, 12, 13, 24, 25, 26, 27, 28, 200];
    private static readonly int[] HandStarts = [195, 204, 210, 220];

    private readonly Random _random;

    public KnockaboutRules() : this(new Random()) { }

    public KnockaboutRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == BoardDimension && board.Depth == 1;
    private static int Players(Board board) => Math.Clamp(board.Players, 2, 4);
    private static bool InGame(Board board, Player p) => p != Player.None && (int)p <= Players(board);
    private static int SeatOf(Board board, Player p) => LudoBoard.SeatOf(p, Players(board));

    // ── Tokens on cells ─────────────────────────────────────────────

    private static readonly int[] Pow5 = [1, 5, 25, 125, 625, 3125];
    private static readonly HashSet<int> BookCells = [DrawerCell, PileCell, HandCell, SplitCell, .. Deck.CountCells,
        SeedCell, LeftCell, .. PlayedCells, .. HandStarts.SelectMany(h => Enumerable.Range(h, HandSize))];
    private static readonly HashSet<int> TrackCells = [.. LudoBoard.Track];

    public static int TokensOn(Board board, int cell, Player p) =>
        BookCells.Contains(cell) ? 0 : board.GetCount(cell) / Pow5[(int)p - 1] % 5;

    private static void AddTokens(Board board, int cell, Player p, int delta)
    {
        int code = board.GetCount(cell) + delta * Pow5[(int)p - 1];
        if (code <= 0) { board.UndoMove(cell); return; }
        int first = Enumerable.Range(1, 6).First(i => code / Pow5[i - 1] % 5 > 0);
        board.MakeMove(cell, (Player)first, PieceType.Pawn);
        board.SetCount(cell, code);
    }

    /// <summary>The cell for <paramref name="step"/> of a token in <paramref name="seat"/> (not the base).</summary>
    public static int CellAt(int seat, int step) =>
        step == BehindStart ? LudoBoard.Track[(LudoBoard.StartIndex(seat) + LudoBoard.TrackLength - 1) % LudoBoard.TrackLength] : LudoBoard.CellAt(seat, step);

    /// <summary>Where on its way a token of <paramref name="seat"/> on <paramref name="cell"/> is: a step, -1 base, -2 behind the start, null if not on its path.</summary>
    public static int? StepOf(int seat, int cell)
    {
        if (LudoBoard.YardCells(seat).Contains(cell)) return Base;
        if (cell == CellAt(seat, BehindStart)) return BehindStart;
        for (int step = 0; step <= LudoBoard.HomeStep; step++)
            if (LudoBoard.CellAt(seat, step) == cell) return step;
        return null;
    }

    private static bool OnTrack(int step) => step == BehindStart || step is >= 0 and <= LudoBoard.LastTrackStep;

    /// <summary>The step <paramref name="n"/> squares forward, or null if that overshoots home.</summary>
    public static int? StepForward(int step, int n)
    {
        if (step == Base || step >= LudoBoard.HomeStep) return null;
        int s = step;
        for (int k = 0; k < n; k++) s = s == BehindStart ? 0 : s + 1;
        return s <= LudoBoard.HomeStep ? s : null;
    }

    /// <summary>The step <paramref name="n"/> squares back along the track; tokens in the home row or base can't go back.</summary>
    public static int? StepBack(int step, int n)
    {
        if (!OnTrack(step)) return null;
        int d = step == BehindStart ? LudoBoard.TrackLength - 1 : step;
        int back = ((d - n) % LudoBoard.TrackLength + LudoBoard.TrackLength) % LudoBoard.TrackLength;
        return back == LudoBoard.TrackLength - 1 ? BehindStart : back;
    }

    /// <summary>Each of <paramref name="p"/>'s tokens as (cell, step).</summary>
    public static List<(int Cell, int Step)> TokensOf(Board board, Player p)
    {
        int seat = SeatOf(board, p);
        var list = new List<(int, int)>();
        foreach (var cell in LudoBoard.YardCells(seat))
            for (int n = TokensOn(board, cell, p); n > 0; n--) list.Add((cell, Base));
        for (int step = BehindStart; step <= LudoBoard.HomeStep; step++)
        {
            if (step == Base) continue;
            int cell = CellAt(seat, step);
            for (int n = TokensOn(board, cell, p); n > 0; n--) list.Add((cell, step));
        }
        return list;
    }

    private static IEnumerable<Player> Opponents(Board board, Player me) => PlayerTurns.InPlay(Players(board)).Where(o => o != me);

    /// <summary>Opponents' tokens on the track, as (cell, owner).</summary>
    private static IEnumerable<(int Cell, Player Owner)> OpponentsOnTrack(Board board, Player me) =>
        Opponents(board, me).SelectMany(o => TokensOf(board, o).Where(t => OnTrack(t.Step)).Select(t => (t.Cell, o)));

    // ── Cards and turns ─────────────────────────────────────────────

    public static Player Drawer(Board board) => board[DrawerCell];
    public static (Player Owner, int Card) InHand(Board board) =>
        board[HandCell] == Player.None ? (Player.None, -1) : (board[HandCell], board.GetCount(HandCell) - 1);

    /// <summary>A split seven half played: how many steps are left, and the cell of the token that moved first.</summary>
    public static (int Left, int MovedCell) Split(Board board)
    {
        int code = board[SplitCell] == Player.None ? 0 : board.GetCount(SplitCell);
        return code == 0 ? (0, -1) : (code / 1000, code % 1000 - 1);
    }

    public static bool IsDraw(int from) => from >= DrawFrom && from < DrawFrom + CardKinds;

    private bool MustDraw(Board board, Player p) =>
        IsValidBoard(board) && InGame(board, p) && Drawer(board) == p && InHand(board).Owner == Player.None
        && CheckResult(board) == GameResult.InProgress;

    // ── Legal moves ─────────────────────────────────────────────────

    /// <summary>A token move from one cell to another; <c>Swap</c> trades places with the token on <c>To</c>.</summary>
    private readonly record struct TokenMove(int From, int To, int FromStep, int ToStep, bool Swap = false, int Split = 0);

    /// <summary>Whether a token of <paramref name="p"/> may end on <paramref name="cell"/>: never on its own tokens (except home).</summary>
    private static bool Free(Board board, Player p, int cell, int seat) =>
        cell == LudoBoard.HomeCell(seat) || TokensOn(board, cell, p) == 0;

    private List<TokenMove> LegalMoves(Board board, Player p)
    {
        var (owner, card) = InHand(board);
        if (owner != p || card < 0 || CheckResult(board) != GameResult.InProgress) return [];
        int seat = SeatOf(board, p);
        var tokens = TokensOf(board, p);
        var moves = new List<TokenMove>();

        void Ahead(int n, int split = 0, int skip = -1)
        {
            foreach (var (cell, step) in tokens.Where(t => t.Cell != skip).Distinct())
                if (StepForward(step, n) is int to && Free(board, p, CellAt(seat, to), seat))
                    moves.Add(new TokenMove(cell, CellAt(seat, to), step, to, Split: split));
        }

        void Back(int n)
        {
            foreach (var (cell, step) in tokens.Distinct())
                if (StepBack(step, n) is int to && Free(board, p, CellAt(seat, to), seat))
                    moves.Add(new TokenMove(cell, CellAt(seat, to), step, to));
        }

        var (left, moved) = Split(board);
        if (left > 0)
        {
            Ahead(left, skip: moved);
            return moves;
        }

        var inBase = tokens.Where(t => t.Step == Base).Select(t => t.Cell).Distinct().ToList();
        switch (card)
        {
            case Launch:
                int start = CellAt(seat, 0);
                if (Free(board, p, start, seat)) moves.AddRange(inBase.Select(c => new TokenMove(c, start, Base, 0)));
                Ahead(1);
                break;
            case BackFour:
                Back(4);
                break;
            case TenOrBackOne:
                Ahead(10);
                Back(1);
                break;
            case TradePlaces:
                Ahead(11);
                foreach (var (cell, step) in tokens.Where(t => OnTrack(t.Step)).Distinct())
                    foreach (var (target, _) in OpponentsOnTrack(board, p).Distinct())
                        if (!moves.Any(m => m.From == cell && m.To == target)) // moving 11 onto them is better
                            moves.Add(new TokenMove(cell, target, step, StepOf(seat, target) ?? 0, Swap: true));
                break;
            case Knock:
                foreach (var (target, _) in OpponentsOnTrack(board, p).Distinct())
                    if (StepOf(seat, target) is int at && OnTrack(at))
                        moves.AddRange(inBase.Select(c => new TokenMove(c, target, Base, at)));
                break;
            case SplitSeven:
                Ahead(7);
                for (int k = 1; k < 7; k++)
                {
                    var part = new List<TokenMove>();
                    foreach (var (cell, step) in tokens.Distinct())
                        if (StepForward(step, k) is int to && Free(board, p, CellAt(seat, to), seat))
                            part.Add(new TokenMove(cell, CellAt(seat, to), step, to, Split: k));
                    // Only if another token can then use the rest.
                    moves.AddRange(part.Where(m => CanFinishSplit(board, p, m)));
                }
                break;
            default:
                Ahead(Forward[card]);
                break;
        }
        return moves;
    }

    private bool CanFinishSplit(Board board, Player p, TokenMove first)
    {
        var copy = board.Clone();
        Apply(copy, p, first);
        copy.MakeMove(SplitCell, p, PieceType.Mark);
        copy.SetCount(SplitCell, (7 - first.Split) * 1000 + first.To + 1);
        return LegalMoves(copy, p).Count > 0;
    }

    /// <summary>Moves (or swaps) the token, sending any opponent it lands on back to base.</summary>
    private static void Apply(Board board, Player p, TokenMove m)
    {
        int players = Players(board);
        if (m.Swap)
        {
            var other = Opponents(board, p).First(o => TokensOn(board, m.To, o) > 0);
            AddTokens(board, m.From, p, -1);
            AddTokens(board, m.To, other, -1);
            AddTokens(board, m.From, other, 1);
            AddTokens(board, m.To, p, 1);
            return;
        }
        AddTokens(board, m.From, p, -1);
        if (TrackCells.Contains(m.To))
            foreach (var other in Opponents(board, p))
                for (int n = TokensOn(board, m.To, other); n > 0; n--)
                {
                    AddTokens(board, m.To, other, -1);
                    var bases = LudoBoard.YardCells(LudoBoard.SeatOf(other, players));
                    AddTokens(board, bases.First(c => TokensOn(board, c, other) == 0), other, 1);
                }
        AddTokens(board, m.To, p, 1);
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        int players = Players(board);
        foreach (var p in PlayerTurns.InPlay(players))
            foreach (var cell in LudoBoard.YardCells(LudoBoard.SeatOf(p, players)))
                AddTokens(board, cell, p, 1);
        Deck.Fill(board);
        board.MakeMove(DrawerCell, Player.X, PieceType.Mark);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (Island(board)) return IslandResult(board);
        if (!IsValidBoard(board)) return GameResult.InProgress;
        int players = Players(board);
        foreach (var p in PlayerTurns.InPlay(players))
            if (TokensOn(board, LudoBoard.HomeCell(LudoBoard.SeatOf(p, players)), p) >= Tokens) return p.WinFor();
        return GameResult.InProgress;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (Island(board)) return IslandSources(board, player);
        if (!IsValidBoard(board) || !InGame(board, player)) return [];
        if (MustDraw(board, player)) return [-1];
        return LegalMoves(board, player).Select(m => m.From).Distinct().ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (Island(board)) return IslandDestinations(board, from, player);
        if (!IsValidBoard(board) || !InGame(board, player)) return [];
        if (MustDraw(board, player))
            return from == -1 ? [PileCell] : IsDraw(from) && Deck.CanDraw(board, from - DrawFrom) ? [HandCell] : [];
        return LegalMoves(board, player).Where(m => m.From == from).Select(m => m.To).Distinct().ToList();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (Island(board)) { IslandPlay(board, from, to, player); return; }
        if (IsDraw(from))
        {
            if (!MustDraw(board, player)) throw new InvalidOperationException("It isn't this player's draw.");
            int card = from - DrawFrom;
            Deck.Draw(board, card);
            board.UndoMove(DrawerCell);
            board.MakeMove(HandCell, player, PieceType.Hit);
            board.SetCount(HandCell, card + 1);
            if (LegalMoves(board, player).Count == 0) EndTurn(board, player); // no move: the card is discarded
            return;
        }
        if (from == -1) throw new ArgumentException("Draw a card with an encoded draw move.", nameof(from));

        var moves = LegalMoves(board, player).Where(m => m.From == from && m.To == to).ToList();
        if (moves.Count == 0) throw new ArgumentOutOfRangeException(nameof(to), "Not a legal Knockabout move with this card.");
        var move = moves[0];
        Apply(board, player, move);

        if (move.Split is > 0 and < 7 && Split(board).Left == 0)
        {
            board.MakeMove(SplitCell, player, PieceType.Mark);
            board.SetCount(SplitCell, (7 - move.Split) * 1000 + move.To + 1);
            return;
        }
        EndTurn(board, player);
    }

    /// <summary>The card is played (or can't be): discard it and pass the draw on.</summary>
    private void EndTurn(Board board, Player player)
    {
        board.UndoMove(HandCell);
        board.UndoMove(SplitCell);
        if (CheckResult(board) != GameResult.InProgress) return;
        board.MakeMove(DrawerCell, player.Next(Players(board)), PieceType.Mark);
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer play ───────────────────────────────────────────────

    private int EncodeDraw(Board board) => (DrawFrom + Deck.Pick(board, _random) + 1) * 10000 + HandCell;

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (Island(board)) return IslandChoice(board, player, difficulty);
        if (!IsValidBoard(board)) return null;
        if (MustDraw(board, player)) return EncodeDraw(board);
        var moves = LegalMoves(board, player);
        if (moves.Count == 0) return null;
        var pick = difficulty == Difficulty.Easy
            ? moves[_random.Next(moves.Count)]
            : moves.OrderByDescending(m => Score(board, player, m, difficulty == Difficulty.Hard) + _random.NextDouble()).First();
        return (pick.From + 1) * 10000 + pick.To;
    }

    /// <summary>How much better off the move leaves me than my opponents, with a penalty for landing within reach of them.</summary>
    private double Score(Board board, Player me, TokenMove m, bool hard)
    {
        var after = board.Clone();
        Apply(after, me, m);
        double score = Progress(after, me) - Progress(board, me);
        foreach (var o in Opponents(board, me)) score += Progress(board, o) - Progress(after, o);
        if (m.Split > 0 && m.Split < 7) score += 1; // the rest of the seven still to come
        if (OnTrack(m.ToStep)) score -= (hard ? 6 : 3) * Threats(after, me, m.To);
        return score;
    }

    /// <summary>How many opponent tokens sit 1–12 squares behind <paramref name="cell"/> on the track.</summary>
    private static int Threats(Board board, Player me, int cell)
    {
        int index = Array.IndexOf(LudoBoard.Track, cell);
        if (index < 0) return 0;
        int threats = 0;
        for (int back = 1; back <= 12; back++)
        {
            int behind = LudoBoard.Track[(index - back + LudoBoard.TrackLength) % LudoBoard.TrackLength];
            threats += Opponents(board, me).Sum(o => TokensOn(board, behind, o));
        }
        return threats;
    }

    private static double Progress(Board board, Player p) =>
        TokensOf(board, p).Sum(t => t.Step switch { Base => -8.0, BehindStart => -1.0, LudoBoard.HomeStep => 70.0, var s => s });

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (Island(board)) return (int)Lead(board, maximizer);
        if (!IsValidBoard(board)) return 0;
        double best = Opponents(board, maximizer).Select(p => Progress(board, p)).DefaultIfEmpty(0).Max();
        return (int)(Progress(board, maximizer) - best);
    }

    // ── Describing ──────────────────────────────────────────────────

    public static string CardRule(int card) => card switch
    {
        Launch => "bring a token out of base, or move one token 1",
        BackFour => "move a token 4 squares back",
        SplitSeven => "move one token 7, or split the 7 between two tokens",
        TenOrBackOne => "move a token 10 forward or 1 back",
        TradePlaces => "swap places with an opponent's token, or move 11",
        Knock => "jump a token out of base onto an opponent's token",
        _ => $"move a token {Forward[card]}",
    };

    public string? DescribePhase(Board board, Player toMove)
    {
        if (Island(board)) return IslandPhase(board, toMove);
        if (!IsValidBoard(board) || !InGame(board, toMove) || CheckResult(board) != GameResult.InProgress) return null;
        if (MustDraw(board, toMove)) return "Draw a card.";
        var (owner, card) = InHand(board);
        if (owner != toMove) return null;
        var (left, _) = Split(board);
        return left > 0 ? $"Split Seven: move another token {left}." : $"You drew {CardNames[card]}: {CardRule(card)}.";
    }

    private static string Where(int step) => step switch
    {
        Base => "base",
        BehindStart => "behind the start",
        LudoBoard.HomeStep => "home",
        > LudoBoard.LastTrackStep => $"home row {step - LudoBoard.LastTrackStep}",
        _ => (step + 1).ToString(),
    };

    /// <summary>"Drew Five", "Drew Twelve: no move", "Out onto the start", "12 → 17 ×1", "12 → 8 (back)", "Traded places: 12 ↔ 30", "Knock! out onto 23 ×1".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (Island(before)) return IslandNotation(before, after, from, to, mover);
        if (IsDraw(from))
        {
            string drew = $"Drew {CardNames[from - DrawFrom]}";
            return InHand(after).Owner == Player.None ? drew + ": no move" : drew;
        }
        if (from < 0) return null;
        int seat = SeatOf(before, mover);
        var (_, card) = InHand(before);
        if (StepOf(seat, from) is not int s0 || StepOf(seat, to) is not int s1) return null;
        int sent = Opponents(before, mover).Sum(o => TokensOn(before, to, o) - TokensOn(after, to, o));
        bool swapped = card == TradePlaces && sent > 0 && Opponents(before, mover).Any(o => TokensOn(after, from, o) > 0);
        if (swapped) return $"Traded places: {Where(s0)} ↔ {Where(s1)}";
        string tail = sent > 0 && !swapped ? $" ×{sent}" : "";
        if (s0 == Base) return (card == Knock ? $"Knock! out onto {Where(s1)}" : "Out onto the start") + tail;
        bool back = card is BackFour || (card == TenOrBackOne && StepBack(s0, 1) == s1);
        string text = $"{Where(s0)} → {Where(s1)}{(back ? " (back)" : "")}{tail}";
        return card == SplitSeven && (Split(before).Left > 0 || Split(after).Left > 0) ? "Split: " + text : text;
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (Island(board)) return IslandActions(board, player);
        if (!MustDraw(board, player)) return [];
        int card = Deck.Pick(board, _random);
        return [new GameAction("🃏 Draw a card", DrawFrom + card, HandCell, Primary: true, Cell: PileCell)];
    }
}
