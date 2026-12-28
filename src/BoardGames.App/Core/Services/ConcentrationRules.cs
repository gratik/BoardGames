using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Concentration (also Pairs, Memory, Pelmanism), the memory game for 2 to 4. Cards lie face down in a
/// grid. On your turn turn over two. If they make a pair (the same rank and colour: the 7♥ and 7♦), you
/// keep them and go again; if not, they turn back and play passes on. When every pair is taken, whoever
/// holds the most pairs wins.
///
/// Three layouts (the variant): 12 pairs in 4 rows of 6, 18 pairs in 6 rows of 6, and the whole pack, 26
/// pairs in 4 rows of 13. The board is a 14×14 grid. The cards fill the top-left (count = card + 1 while
/// face up). A face-down card is a <see cref="PieceType.Pawn"/> until it has been seen, then a
/// <see cref="PieceType.Hit"/>, so everyone knows which cards have been shown; which card it is lives in
/// rows 10–13, which are never sent to the browser (<see cref="IsSecret"/>). Row 6 keeps the turn
/// (<see cref="TurnCell"/>: owner = to act, count = 0 before the deal, 1 for the first card, 2 for the
/// second) and the first card turned (<see cref="FirstCell"/>, count = its cell + 1). Row 7: each
/// player's pairs. Two cards that don't match stay face up until the next player turns a card.
/// The deal is <c>from = <see cref="DealFrom"/> + a seed</c>.
/// </summary>
public sealed class ConcentrationRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.Concentration;

    public const int Size = 14, StateRow = 6, PairsRow = 7, SecretRow = 10;
    public const int TurnCell = StateRow * Size, FirstCell = StateRow * Size + 1, DealCell = StateRow * Size + 2;
    public const int DealFrom = 100_000, Seeds = 100_000;
    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly IReadOnlyList<string> Variants = ["12 pairs (4 × 6)", "18 pairs (6 × 6)", "The whole pack (4 × 13)"];
    private static readonly (int Rows, int Cols)[] Layouts = [(4, 6), (6, 6), (4, 13)];

    private readonly Random _random;

    public ConcentrationRules() : this(new Random()) { }
    public ConcentrationRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    private static int PlayersIn(Board board) => Math.Clamp(board.Players, 2, 4);
    public static (int Rows, int Cols) Layout(int variant) => Layouts[Math.Clamp(variant, 0, Layouts.Length - 1)];
    public static int Pairs(int variant) => Layout(variant).Rows * Layout(variant).Cols / 2;

    // ── Cells ───────────────────────────────────────────────────────

    public static IEnumerable<int> Grid(int variant)
    {
        var (rows, cols) = Layout(variant);
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++) yield return r * Size + c;
    }

    public static bool IsGrid(int cell, int variant) => cell / Size < Layout(variant).Rows && cell % Size < Layout(variant).Cols;
    public static bool IsSecret(int index) => index / Size >= SecretRow;
    public static int PairsCell(Player p) => PairsRow * Size + (int)p - 1;
    private static int SecretCell(int cell, int variant) => SecretRow * Size + cell / Size * Layout(variant).Cols + cell % Size;

    /// <summary>The card at a grid cell (0–51, as <see cref="Card"/>), known or not: for the rules, never for display.</summary>
    private static int CardAt(Board board, int cell) => board.GetCount(SecretCell(cell, board.Variant)) - 1;

    /// <summary>Two cards pair when they have the same rank and colour.</summary>
    public static bool Pair(int a, int b) => a != b && Card.Rank(a) == Card.Rank(b) && Card.IsRed(a) == Card.IsRed(b);

    // ── State ───────────────────────────────────────────────────────

    public static Player ToAct(Board board) => board[TurnCell];
    public static bool Dealt(Board board) => board.GetCount(TurnCell) > 0;
    public static int First(Board board) => board.GetCount(FirstCell) - 1;
    public static int PairsOf(Board board, Player p) => board.GetCount(PairsCell(p));
    public static bool IsFaceDown(Board board, int cell) => board.GetPiece(cell) is PieceType.Pawn or PieceType.Hit;
    public static bool IsFaceUp(Board board, int cell) => board.GetPiece(cell) == PieceType.Revealed;
    public static bool WasSeen(Board board, int cell) => board.GetPiece(cell) == PieceType.Hit;
    public static int Left(Board board) => Grid(board.Variant).Count(c => board.GetPiece(c) != PieceType.None);

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (var p in PlayerTurns.InPlay(PlayersIn(board))) { board.MakeMove(PairsCell(p), p, PieceType.King); board.SetCount(PairsCell(p), 0); }
        board.MakeMove(TurnCell, Player.X, PieceType.Pawn);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || !Dealt(board) || Left(board) > 0) return GameResult.InProgress;
        var players = PlayerTurns.InPlay(PlayersIn(board));
        int best = players.Max(p => PairsOf(board, p));
        var top = players.Where(p => PairsOf(board, p) == best).ToList();
        return top.Count == 1 ? top[0].WinFor() : GameResult.Draw;
    }

    private static bool CanAct(Board board, Player p) => IsValidBoard(board) && p != Player.None && ToAct(board) == p && (!Dealt(board) || Left(board) > 0);

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => CanAct(board, player) ? [-1] : [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!CanAct(board, player)) return [];
        if (!Dealt(board)) return from == -1 || IsDeal(from) ? [DealCell] : [];
        if (from != -1) return [];
        // For the first card, last turn's odd pair counts as face down: it turns back as the card turns up.
        bool first = board.GetCount(TurnCell) == 1;
        return Grid(board.Variant).Where(c => IsFaceDown(board, c) || first && IsFaceUp(board, c)).ToList();
    }

    public static bool IsDeal(int from) => from >= DealFrom && from < DealFrom + Seeds;

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to))
            throw new InvalidOperationException("That card can't be turned now.");
        if (IsDeal(from)) { Deal(board, from - DealFrom); return; }
        if (board.GetCount(TurnCell) == 1)
        {
            // Last turn's odd pair goes back face down, then the first card turns up.
            foreach (int c in Grid(board.Variant).Where(c => IsFaceUp(board, c)).ToList()) { board.MakeMove(c, Player.None, PieceType.Hit); board.SetCount(c, 0); }
            TurnUp(board, to);
            board.SetCount(FirstCell, to + 1);
            board.SetCount(TurnCell, 2);
            return;
        }
        TurnUp(board, to);
        int first = First(board);
        board.SetCount(FirstCell, 0);
        board.SetCount(TurnCell, 1);
        if (Pair(CardAt(board, first), CardAt(board, to)))
        {
            foreach (int c in new[] { first, to }) board.UndoMove(c);
            board.SetCount(PairsCell(player), PairsOf(board, player) + 1);
            if (Left(board) == 0) board.MakeMove(TurnCell, Player.None, PieceType.None);
            board.MakeMove(LastPairCell, player, PieceType.Mark);
            board.SetCount(LastPairCell, CardAt(board, first) * 100 + CardAt(board, to) + 1);
            return; // a pair: go again
        }
        board.UndoMove(LastPairCell);
        board.MakeMove(TurnCell, player.Next(PlayersIn(board)), PieceType.Pawn);
    }

    /// <summary>The last pair taken (count = first card × 100 + second + 1), shown beside the grid.</summary>
    public const int LastPairCell = StateRow * Size + 3;

    private static void TurnUp(Board board, int cell)
    {
        board.MakeMove(cell, Player.None, PieceType.Revealed);
        board.SetCount(cell, CardAt(board, cell) + 1);
    }

    private static void Deal(Board board, int seed)
    {
        int variant = board.Variant, pairs = Pairs(variant);
        var rng = new Random(seed);
        // Which pairs: every rank in each colour, as many as the layout needs, chosen at random.
        var kinds = Enumerable.Range(0, 26).OrderBy(_ => rng.Next()).Take(pairs).ToList();
        var cards = new List<int>();
        foreach (int k in kinds)
        {
            int rank = k % 13 + 1;
            if (k < 13) { cards.Add(Card.Of(0, rank)); cards.Add(Card.Of(3, rank)); } // black: spades and clubs
            else { cards.Add(Card.Of(1, rank)); cards.Add(Card.Of(2, rank)); } // red: hearts and diamonds
        }
        var order = cards.OrderBy(_ => rng.Next()).ToList();
        int i = 0;
        foreach (int cell in Grid(variant))
        {
            board.SetCount(SecretCell(cell, variant), order[i++] + 1);
            board.MakeMove(cell, Player.None, PieceType.Pawn);
            board.SetCount(cell, 0);
        }
        board.SetCount(TurnCell, 1);
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int mine = PairsOf(board, maximizer);
        int best = PlayerTurns.InPlay(PlayersIn(board)).Where(p => p != maximizer).Select(p => PairsOf(board, p)).DefaultIfEmpty(0).Max();
        return mine - best;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Actions ─────────────────────────────────────────────────────

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!CanAct(board, player) || Dealt(board)) return [];
        return [new GameAction("🃏 Shuffle and lay out", DealFrom + _random.Next(Seeds), DealCell, Primary: true, Cell: DealCell)];
    }

    // ── Computer play ───────────────────────────────────────────────

    public static int Encode(int from, int to) => (from + 1) * 10000 + to;

    /// <summary>
    /// Plays from memory of the cards everyone has seen: a known pair first; for the second card, the
    /// partner of the first if it has been seen; otherwise a card no one has seen. Easy remembers few of
    /// the cards it has seen, Medium most, Hard all of them. Cards never shown are never peeked at.
    /// </summary>
    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!CanAct(board, player)) return null;
        if (!Dealt(board)) return Encode(DealFrom + _random.Next(Seeds), DealCell);
        double recall = difficulty switch { Difficulty.Easy => 0.3, Difficulty.Medium => 0.7, _ => 1.0 };
        var open = GetValidDestinations(board, -1, player).ToList();
        int first = board.GetCount(TurnCell) == 2 ? First(board) : -1;
        // What it remembers: cards that have been shown (and last turn's odd pair), each kept with the recall chance.
        var known = new Dictionary<int, int>();
        foreach (int c in open)
            if ((WasSeen(board, c) || IsFaceUp(board, c)) && _random.NextDouble() < recall) known[c] = CardAt(board, c);
        var unseen = open.Where(c => board.GetPiece(c) == PieceType.Pawn).ToList();
        int Pick(List<int> from) => from[_random.Next(from.Count)];

        if (first < 0)
        {
            foreach (var (a, ca) in known)
                foreach (var (b, cb) in known)
                    if (a < b && Pair(ca, cb)) return Encode(-1, a);
            return Encode(-1, unseen.Count > 0 ? Pick(unseen) : Pick(open));
        }
        int card = CardAt(board, first); // face up for all to see
        foreach (var (c, k) in known) if (Pair(k, card)) return Encode(-1, c);
        // No partner remembered: a card nobody has seen, else one not remembered as something else.
        if (unseen.Count > 0) return Encode(-1, Pick(unseen));
        var rest = open.Where(c => !known.ContainsKey(c)).ToList();
        return Encode(-1, rest.Count > 0 ? Pick(rest) : Pick(open));
    }

    // ── Prompts and notation ────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove) => DescribePhase(board, toMove, p => p.ToString());

    public string? DescribePhase(Board board, Player toMove, Func<Player, string> name)
    {
        if (!CanAct(board, toMove)) return null;
        if (!Dealt(board)) return "Shuffle the cards and lay them out face down.";
        string left = $"{Counted.Of(Left(board) / 2, "pair")} left.";
        if (board.GetCount(TurnCell) == 2) return $"Turn over a second card. A pair is the same rank and colour. {left}";
        return board[LastPairCell] == toMove && board.GetPiece(LastPairCell) != PieceType.None
            ? $"A pair! Go again: turn over a card. {left}"
            : $"Turn over a card. {left}";
    }

    public string? DescribeResult(Board board, Func<Player, string> name) =>
        "Pairs: " + string.Join(", ", PlayerTurns.InPlay(PlayersIn(board)).OrderByDescending(p => PairsOf(board, p)).Select(p => $"{name(p)} {PairsOf(board, p)}"));

    /// <summary>"Turned the 7♥", "Turned the 7♦: a pair!", "Turned the Q♠: no pair".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (IsDeal(from)) return "Laid out the cards";
        if (from != -1 || !IsGrid(to, before.Variant)) return null;
        int card = after.GetPiece(to) == PieceType.Revealed ? after.GetCount(to) - 1 : CardAt(after, to);
        string text = $"Turned the {Card.Name(card)}";
        if (before.GetCount(TurnCell) != 2) return text;
        return after.GetPiece(to) == PieceType.None ? text + ": a pair!" : text + ": no pair";
    }
}
