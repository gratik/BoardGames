using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Goofspiel, the game of secret bids (also the Game of Pure Strategy), for 2 or 3. Each player holds
/// one suit, ace (1) to king (13); the diamonds are shuffled face down as the prizes. Each round a prize
/// is turned up and everyone bids for it with one card from their hand, all face down at once. The
/// highest bid takes the prize's value; the bids are spent. If the highest bids tie, the prize is thrown
/// away, or in the "Ties carry over" rules it is added to the next prize. After thirteen rounds the
/// highest total wins.
///
/// The board is a 14×14 grid. Row 0: the turn (<see cref="TurnCell"/>: owner = next to bid, count 0 until
/// the deal), the prize on offer (<see cref="PrizeCell"/>, count = its value), the prizes carried over
/// (<see cref="PotCell"/>), the round (<see cref="RoundCell"/>). Row p (players 1–3): the cards in hand
/// (count = value) and the score (<see cref="ScoreCol"/>). Row 4: each player's bid this round, hidden from
/// the others until everyone has bid. Row 5: last round's bids, face up, and its prize
/// (<see cref="LastPrizeCell"/>, owner = who took it). Row 13 keeps the order of the prizes, which no one
/// sees.
///
/// Bids are made one player after another, but a bid stays face down until the last one is in, so it
/// plays as if they were made together. The deal is <c>from = <see cref="DealFrom"/> + a seed</c>.
/// </summary>
public sealed class GoofspielRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.Goofspiel;

    public const int Size = 14, Cards = 13, ScoreCol = 13, BidRow = 4, LastRow = 5, OrderRow = 13;
    public const int TurnCell = 0, PrizeCell = 1, PotCell = 2, RoundCell = 3, LastPrizeCell = LastRow * Size + 5;
    public const int DealFrom = 100_000, Seeds = 100_000;
    public static readonly int[] PlayerCounts = [2, 3];
    public static readonly IReadOnlyList<string> Variants = ["Ties: prize thrown away", "Ties carry over"];

    private readonly Random _random;

    public GoofspielRules() : this(new Random()) { }
    public GoofspielRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    private static int PlayersIn(Board board) => Math.Clamp(board.Players, 2, 3);
    public static bool TiesCarry(Board board) => board.Variant == 1;

    // ── Cells ───────────────────────────────────────────────────────

    public static int HandCell(Player p, int value) => (int)p * Size + value - 1;
    public static int ScoreCell(Player p) => (int)p * Size + ScoreCol;
    public static int BidCell(Player p) => BidRow * Size + (int)p - 1;
    public static int LastBidCell(Player p) => LastRow * Size + (int)p - 1;
    public static bool IsHandCell(int index) => index / Size is >= 1 and <= 3 && index % Size < Cards;
    public static bool IsBidCell(int index) => index / Size == BidRow && index % Size < 3;

    /// <summary>The order of the prizes: no one may see it.</summary>
    public static bool IsSecret(int index) => index / Size == OrderRow;

    // ── State ───────────────────────────────────────────────────────

    public static Player ToAct(Board board) => board[TurnCell];
    public static bool Dealt(Board board) => board.GetCount(TurnCell) == 1;
    public static int Prize(Board board) => board.GetCount(PrizeCell);
    public static int Pot(Board board) => board.GetCount(PotCell);
    public static int Round(Board board) => board.GetCount(RoundCell);
    public static int ScoreOf(Board board, Player p) => board.GetCount(ScoreCell(p));
    public static bool HasBid(Board board, Player p) => board.GetPiece(BidCell(p)) != PieceType.None;
    public static int BidOf(Board board, Player p) => board.GetCount(BidCell(p));

    public static List<int> Hand(Board board, Player p) =>
        Enumerable.Range(1, Cards).Where(v => board.GetPiece(HandCell(p, v)) != PieceType.None).ToList();

    /// <summary>The prizes still to come after the one showing, in no particular order (what anyone may know).</summary>
    public static List<int> PrizesLeft(Board board)
    {
        var seen = new HashSet<int>(Enumerable.Range(0, Round(board)).Select(r => board.GetCount(OrderRow * Size + r)));
        return Enumerable.Range(1, Cards).Where(v => !seen.Contains(v)).ToList();
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (var p in PlayerTurns.InPlay(PlayersIn(board)))
        {
            for (int v = 1; v <= Cards; v++) Set(board, HandCell(p, v), p, PieceType.Pawn, v);
            Set(board, ScoreCell(p), p, PieceType.King, 0);
        }
        Set(board, TurnCell, Player.X, PieceType.Pawn, 0);
    }

    private static void Set(Board board, int cell, Player p, PieceType piece, int count)
    {
        board.MakeMove(cell, p, piece);
        board.SetCount(cell, count);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || ToAct(board) != Player.None) return GameResult.InProgress;
        var players = PlayerTurns.InPlay(PlayersIn(board));
        int best = players.Max(p => ScoreOf(board, p));
        var top = players.Where(p => ScoreOf(board, p) == best).ToList();
        return top.Count == 1 ? top[0].WinFor() : GameResult.Draw;
    }

    private static bool CanAct(Board board, Player p) => IsValidBoard(board) && p != Player.None && ToAct(board) == p;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => CanAct(board, player) ? [-1] : [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!CanAct(board, player)) return [];
        if (!Dealt(board)) return from == -1 || IsDeal(from) ? [PrizeCell] : [];
        if (from != -1) return [];
        return Hand(board, player).Select(v => HandCell(player, v)).ToList();
    }

    public static bool IsDeal(int from) => from >= DealFrom && from < DealFrom + Seeds;

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to))
            throw new InvalidOperationException("That isn't a move open now.");
        if (IsDeal(from)) { Deal(board, from - DealFrom); return; }
        if (!Dealt(board)) throw new InvalidOperationException("Shuffle the prizes with the deal action.");
        // The card stays in the hand until the cards turn over: a gap would give the bid away.
        Set(board, BidCell(player), player, PieceType.Hit, board.GetCount(to));
        var players = PlayerTurns.InPlay(PlayersIn(board));
        var next = players.FirstOrDefault(p => !HasBid(board, p));
        if (next != Player.None) { board.MakeMove(TurnCell, next, PieceType.Pawn); return; }
        Resolve(board, players);
    }

    private static void Deal(Board board, int seed)
    {
        var rng = new Random(seed);
        var order = Enumerable.Range(1, Cards).OrderBy(_ => rng.Next()).ToArray();
        for (int r = 0; r < Cards; r++) board.SetCount(OrderRow * Size + r, order[r]);
        board.SetCount(TurnCell, 1);
        TurnUp(board, 0);
    }

    private static void TurnUp(Board board, int round)
    {
        Set(board, PrizeCell, Player.None, PieceType.Hit, board.GetCount(OrderRow * Size + round));
        board.SetCount(RoundCell, round + 1);
    }

    /// <summary>Everyone has bid: the bids turn over and the highest takes the prize, unless the highest tie.</summary>
    private static void Resolve(Board board, IReadOnlyList<Player> players)
    {
        int best = players.Max(p => BidOf(board, p));
        var top = players.Where(p => BidOf(board, p) == best).ToList();
        int stake = Prize(board) + Pot(board);
        var winner = top.Count == 1 ? top[0] : Player.None;
        if (winner != Player.None)
        {
            board.SetCount(ScoreCell(winner), ScoreOf(board, winner) + stake);
            board.SetCount(PotCell, 0);
        }
        else board.SetCount(PotCell, TiesCarry(board) ? stake : 0);

        foreach (var p in players)
        {
            Set(board, LastBidCell(p), p, PieceType.Revealed, BidOf(board, p));
            board.UndoMove(HandCell(p, BidOf(board, p)));
            board.UndoMove(BidCell(p));
        }
        Set(board, LastPrizeCell, winner, PieceType.Mark, Prize(board));
        board.SetCount(LastPrizeCell + 1, stake); // what was at stake, prize and pot
        int round = Round(board);
        if (round >= Cards)
        {
            board.SetCount(PotCell, 0);
            board.UndoMove(PrizeCell);
            Set(board, TurnCell, Player.None, PieceType.None, 1);
            return;
        }
        TurnUp(board, round);
        board.MakeMove(TurnCell, players[0], PieceType.Pawn);
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int mine = ScoreOf(board, maximizer);
        int best = PlayerTurns.InPlay(PlayersIn(board)).Where(p => p != maximizer).Select(p => ScoreOf(board, p)).DefaultIfEmpty(0).Max();
        return mine - best;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Actions ─────────────────────────────────────────────────────

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!CanAct(board, player) || Dealt(board)) return [];
        return [new GameAction("🃏 Shuffle the prizes", DealFrom + _random.Next(Seeds), PrizeCell, Primary: true, Cell: PrizeCell)];
    }

    // ── Computer play ───────────────────────────────────────────────

    public static int Encode(int from, int to) => (from + 1) * 10000 + to;

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!CanAct(board, player)) return null;
        if (!Dealt(board)) return Encode(DealFrom + _random.Next(Seeds), PrizeCell);
        var hand = Hand(board, player);
        int stake = Prize(board) + Pot(board);
        int card = difficulty switch
        {
            Difficulty.Easy => Nearest(hand, Prize(board) + _random.Next(-3, 4)),
            Difficulty.Medium => Nearest(hand, Math.Min(Cards, stake) + _random.Next(-1, 2)), // about what the prize is worth
            _ => BestByPlayouts(board, player),
        };
        return Encode(-1, HandCell(player, card));
    }

    /// <summary>The card in hand closest to <paramref name="target"/> (the higher on a tie).</summary>
    private static int Nearest(List<int> hand, int target) =>
        hand.OrderBy(v => Math.Abs(v - target)).ThenByDescending(v => v).First();

    /// <summary>
    /// Hard: try each card, and play the rest of the game out many times with every player bidding near
    /// what each prize is worth, the unseen prizes in a random order. Only what is public is used: the
    /// hands, the scores, the prizes left. Bids already made this round are face down, so they're guessed
    /// like the rest.
    /// </summary>
    private int BestByPlayouts(Board board, Player player)
    {
        var players = PlayerTurns.InPlay(PlayersIn(board)).ToList();
        var hand = Hand(board, player);
        if (hand.Count == 1) return hand[0];
        var future = PrizesLeft(board);
        int me = players.IndexOf(player);
        const int Runs = 160;
        int bestCard = hand[0];
        double bestValue = double.NegativeInfinity;
        var rng = new Random(_random.Next());
        foreach (int card in hand)
        {
            double total = 0;
            for (int run = 0; run < Runs; run++)
            {
                // A bid already made is face down and still in its hand, so the playout lets them make it again.
                var hands = players.Select(p => new List<int>(p == player ? hand : Hand(board, p))).ToArray();
                var scores = players.Select(p => ScoreOf(board, p)).ToArray();
                var prizes = future.OrderBy(_ => rng.Next()).ToList();
                int prize = Prize(board), pot = Pot(board);
                bool first = true;
                while (true)
                {
                    int stake = prize + pot;
                    var bids = new int[players.Count];
                    for (int k = 0; k < players.Count; k++)
                        bids[k] = k == me && first ? card : Noisy(hands[k], stake, rng);
                    for (int k = 0; k < players.Count; k++) hands[k].Remove(bids[k]);
                    int top = bids.Max();
                    var winners = Enumerable.Range(0, players.Count).Where(k => bids[k] == top).ToList();
                    if (winners.Count == 1) { scores[winners[0]] += stake; pot = 0; }
                    else pot = TiesCarry(board) ? stake : 0;
                    first = false;
                    if (prizes.Count == 0 || hands[me].Count == 0) break;
                    prize = prizes[0];
                    prizes.RemoveAt(0);
                }
                int others = Enumerable.Range(0, players.Count).Where(k => k != me).Max(k => scores[k]);
                // Winning matters most; the margin breaks ties between cards.
                total += (scores[me] > others ? 1 : scores[me] == others ? 0.5 : 0) + (scores[me] - others) * 0.01;
            }
            if (total > bestValue) { bestValue = total; bestCard = card; }
        }
        return bestCard;
    }

    /// <summary>Bids near what the stake is worth, a little either way.</summary>
    private static int Noisy(List<int> hand, int stake, Random rng)
    {
        int target = Math.Min(Cards, stake) + rng.Next(-2, 3);
        return hand.OrderBy(v => Math.Abs(v - target) + rng.NextDouble() * 0.5).First();
    }

    // ── Prompts and notation ────────────────────────────────────────

    private static readonly string[] Names = ["", "ace", "2", "3", "4", "5", "6", "7", "8", "9", "10", "jack", "queen", "king"];
    public static string CardName(int v) => v is >= 1 and <= 13 ? Names[v] : "?";

    public string? DescribePhase(Board board, Player toMove) => DescribePhase(board, toMove, p => p.ToString());

    public string? DescribePhase(Board board, Player toMove, Func<Player, string> name)
    {
        if (!CanAct(board, toMove)) return null;
        if (!Dealt(board)) return "Shuffle the thirteen diamonds: they are the prizes.";
        string last = "";
        if (board.GetPiece(LastPrizeCell) != PieceType.None)
        {
            var w = board[LastPrizeCell];
            last = w == Player.None ? "Last round tied" + (Pot(board) > 0 ? ", so the prize carries over. " : ", so the prize was thrown away. ")
                : $"{name(w)} took {board.GetCount(LastPrizeCell + 1)} last round. ";
        }
        string pot = Pot(board) > 0 ? $" plus {Pot(board)} carried over" : "";
        int waiting = PlayerTurns.InPlay(PlayersIn(board)).Count(p => HasBid(board, p));
        string bids = waiting > 0 ? $" {waiting} {(waiting == 1 ? "bid is" : "bids are")} in, face down." : "";
        return $"{last}Round {Round(board)} of {Cards}: the prize is worth {Prize(board)}{pot}. Click a card from your hand to bid it.{bids}";
    }

    public string? DescribeResult(Board board, Func<Player, string> name)
    {
        var players = PlayerTurns.InPlay(PlayersIn(board));
        int lost = Cards * (Cards + 1) / 2 - players.Sum(p => ScoreOf(board, p));
        return "Scores: " + string.Join(", ", players.OrderByDescending(p => ScoreOf(board, p)).Select(p => $"{name(p)} {ScoreOf(board, p)}"))
            + (lost > 0 ? $". Unawarded points: {lost}" : "");
    }

    /// <summary>"Shuffled the prizes", "Bid a card" (it's face down), and the last bid of a round shows them all.</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (IsDeal(from)) return "Shuffled the prizes";
        if (from != -1 || !IsHandCell(to)) return null;
        if (HasBid(after, mover)) return "Bid a card, face down";
        // The round is over: show what everyone bid and who took the prize.
        var players = PlayerTurns.InPlay(PlayersIn(after));
        string bids = string.Join(", ", players.Select(p => $"{p} {CardName(after.GetCount(LastBidCell(p)))}"));
        var w = after[LastPrizeCell];
        return $"Bid; cards up: {bids}. " + (w == Player.None ? "Tied" : $"{w} takes {after.GetCount(LastPrizeCell + 1)}");
    }
}
