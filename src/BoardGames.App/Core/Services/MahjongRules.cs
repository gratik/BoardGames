using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using static BoardGames.App.Core.Services.MahjongTile;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Mahjong for four, in the Hong Kong old style, with the computer in the other three seats:
/// <list type="bullet">
/// <item>144 tiles: three suits of 1–9, four winds and three dragons (four of each), and eight bonus tiles,
/// flowers and seasons, set aside as soon as they're drawn and replaced from the back of the wall.</item>
/// <item>Thirteen tiles each. On your turn you draw and discard; the aim is four sets (chows, three in a row
/// in one suit; pungs, three alike; or kongs, four alike) and a pair, or the thirteen orphans.</item>
/// <item>Anyone may claim a discard to win with it, or to make a pung or kong; the next player may also
/// claim it for a chow. A win beats a pung, a pung beats a chow; claimed sets lie face up.</item>
/// <item>A winning hand scores faan (doubles) for what it holds: a flush, all pungs, dragons, lucky winds and
/// flowers, a concealed hand, a self-drawn tile and so on, up to a limit of 13. A hand with none
/// (a "chicken hand") may still win.</item>
/// <item>Payment: on a discard, the discarder pays the winner double the hand's value and the others single;
/// self-drawn, all three pay double. The dealer keeps the deal by winning or when the wall runs out.</item>
/// <item>A game is one round (each player deals at least once, the East round) or a full game of four rounds.
/// The highest score wins.</item>
/// </list>
/// Variants 2 and 3 play the same two lengths with more rules (<see cref="Extras"/>): a tile added to a pung can be
/// claimed to win (robbing the kong), the dealer wins and loses double, and more hands score, among them
/// seven pairs, which is a winning hand of its own. Variants 4 and 5 add to those (<see cref="FlowerWins"/>):
/// a player with seven flowers and seasons may win on the spot, or with all eight at the limit, and a dealer who
/// keeps the deal wins and loses one share more each time (<see cref="Streak"/>).
/// Each shuffle is part of its deal move (a seed), so replays, undo and shared games deal the same tiles.
/// <para>
/// Board cells: a 24×24 grid with nothing to look at in grid order. Row 0 keeps the bookkeeping, row 1 the
/// scores and the claims being made (kept secret); the wall (<see cref="WallStart"/>) is kept secret; each
/// seat's discards from <see cref="DiscardStart"/>, its concealed hand from <see cref="HandStart"/>, its
/// sets on the table from <see cref="MeldStart"/> (four slots a set) and its flowers and seasons from
/// <see cref="FlowerStart"/>. A tile's count is the tile + 1.
/// </para>
/// </summary>
public sealed class MahjongRules : IGameRules, IAiMoveProvider, IGameActions, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.Mahjong;

    public const int Size = 24, Seats = 4;
    public const int TurnCell = 0, StageCell = 1, DealerCell = 2, RoundWindCell = 3, HandNoCell = 4, WallFrontCell = 5, WallBackCell = 6,
        DiscarderCell = 7, LastDiscardCell = 8, ClaimMaskCell = 9, LastDrawCell = 10, EndCell = 11, WinnerCell = 12, PayerCell = 13,
        FaanCell = 14, PointsCell = 15, KongDrawCell = 16, DealsCell = 17, WinTileCell = 18, ClaimedCell = 19,
        HandWindsCell = 20; // the last hand's dealer + 4 × its round wind, + 1: the deal has moved on by the time its result is described
    /// <summary>1 while a tile just added to a pung may be robbed; it stays after a win by robbing, for the score.</summary>
    public const int RobCell = 21;
    /// <summary>How many hands running the dealer has kept the deal, and who has let a flower win go by (bit = seat, + 4 with all eight).</summary>
    public const int StreakCell = 22, DeclinedCell = 23;
    public const int ScoreStart = 24, GainStart = 28, ClaimStart = 32, ConcealedKongStart = 36, MeldCountStart = 40;
    public const int WallStart = 48;
    public const int DiscardStart = 200, DiscardSlots = 30;
    public const int HandStart = 320, HandSlots = 14;
    public const int MeldStart = 380, MeldSlots = 16;
    public const int FlowerStart = 450, FlowerSlots = 8;
    public const int DiscardSpot = 490, WallCell = 491;
    public const int DealFrom = 1000, Seeds = 100_000, ActFrom = 110_000;

    /// <summary>Scores can go below zero; they're kept this far above it.</summary>
    public const int Offset = 1_000_000;

    /// <summary>The most faan a hand can score: the limit.</summary>
    public const int Limit = 13;

    public static readonly int[] PlayerCounts = [4];
    public static readonly string[] Variants = ["One round (East wind)", "Full game (four winds)", "One round, extra hands", "Full game, extra hands",
        "One round, extra hands, flower wins and dealer streaks", "Full game, extra hands, flower wins and dealer streaks"];

    /// <summary>Whether robbing a kong, the double dealer and the extra hands are in play.</summary>
    public static bool Extras(Board board) => board.Variant >= 2;

    /// <summary>Whether collecting flowers can win a hand and the dealer's streak counts.</summary>
    public static bool FlowerWins(Board board) => board.Variant >= 4;

    /// <summary>How many times running the dealer has kept the deal, where that counts.</summary>
    public static int Streak(Board board) => FlowerWins(board) ? board.GetCount(StreakCell) : 0;

    /// <summary>Where a hand stands: waiting to be dealt, a player to discard, or the others deciding whether to claim.</summary>
    public enum Stage { Deal = 0, Discard = 1, Claim = 2 }

    /// <summary>What a player can declare: on a discard (pass, chow, pung, kong, win), or on their own turn.</summary>
    public enum Act { Pass = 0, Chow = 1, Pung = 2, Kong = 3, Win = 4, SelfWin = 5, ConcealedKong = 6, AddedKong = 7, FlowerWin = 8 }

    /// <summary>How the last hand ended.</summary>
    public enum Ending { None = 0, SelfDrawn = 1, Discard = 2, WallEmpty = 3, Flowers = 4 }

    private readonly Random _random;

    public MahjongRules() : this(new Random()) { }

    public MahjongRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1 && board.Players == Seats;

    public static int Rounds(Board board) => board.Variant % 2 == 1 ? 4 : 1;

    // ── Seats and tiles ─────────────────────────────────────────────

    public static int SeatOf(Player p) => (int)p - 1;
    public static Player PlayerAt(int seat) => (Player)(seat + 1);

    public static int HandCell(int seat, int slot) => HandStart + seat * HandSlots + slot;
    public static bool IsHandCell(int cell) => cell >= HandStart && cell < HandStart + Seats * HandSlots;
    public static int HandSeat(int cell) => (cell - HandStart) / HandSlots;
    public static int DiscardCell(int seat, int slot) => DiscardStart + seat * DiscardSlots + slot;
    public static bool IsDiscardCell(int cell) => cell >= DiscardStart && cell < DiscardStart + Seats * DiscardSlots;
    public static int MeldCell(int seat, int meld, int k) => MeldStart + seat * MeldSlots + meld * 4 + k;
    public static bool IsMeldCell(int cell) => cell >= MeldStart && cell < MeldStart + Seats * MeldSlots;
    public static int FlowerCell(int seat, int slot) => FlowerStart + seat * FlowerSlots + slot;
    public static bool IsFlowerCell(int cell) => cell >= FlowerStart && cell < FlowerStart + Seats * FlowerSlots;
    public static bool IsWallCell(int cell) => cell >= WallStart && cell < WallStart + MahjongTile.Count;

    /// <summary>Cells whose counts would give hidden tiles away: the wall, the tile just drawn and the claims being made.</summary>
    public static bool IsSecret(int cell) => IsWallCell(cell) || cell == LastDrawCell || (cell >= ClaimStart && cell < ClaimStart + Seats);

    public static Stage StageOf(Board board) => (Stage)board.GetCount(StageCell);
    public static Player ToMove(Board board) => PlayerAt(board.GetCount(TurnCell));
    public static int Score(Board board, int seat) => board.GetCount(ScoreStart + seat) - Offset;
    public static int Dealer(Board board) => board.GetCount(DealerCell);

    /// <summary>The prevailing wind: East in the first round, then South, West and North.</summary>
    public static int RoundWind(Board board) => board.GetCount(RoundWindCell) % 4;

    /// <summary>A seat's own wind this hand: the dealer is East, then South, West and North in turn.</summary>
    public static int SeatWind(Board board, int seat) => (seat - Dealer(board) + Seats) % Seats;

    /// <summary>How many tiles are left in the wall.</summary>
    public static int WallLeft(Board board) => board.GetCount(WallBackCell) - board.GetCount(WallFrontCell);

    public static List<int> Hand(Board board, int seat)
    {
        var tiles = new List<int>();
        for (int j = 0; j < HandSlots && board.GetCount(HandCell(seat, j)) > 0; j++) tiles.Add(board.GetCount(HandCell(seat, j)) - 1);
        return tiles;
    }

    public static int MeldCount(Board board, int seat) => board.GetCount(MeldCountStart + seat);

    /// <summary>The sets a seat has on the table, as tiles, and whether each is a concealed kong.</summary>
    public static List<(List<int> Tiles, bool Concealed)> Melds(Board board, int seat)
    {
        var melds = new List<(List<int>, bool)>();
        int mask = board.GetCount(ConcealedKongStart + seat);
        for (int m = 0; m < MeldCount(board, seat); m++)
        {
            var tiles = new List<int>();
            for (int k = 0; k < 4; k++) if (board.GetCount(MeldCell(seat, m, k)) > 0) tiles.Add(board.GetCount(MeldCell(seat, m, k)) - 1);
            melds.Add((tiles, (mask >> m & 1) == 1));
        }
        return melds;
    }

    public static List<int> Discards(Board board, int seat)
    {
        var tiles = new List<int>();
        for (int j = 0; j < DiscardSlots && board.GetCount(DiscardCell(seat, j)) > 0; j++) tiles.Add(board.GetCount(DiscardCell(seat, j)) - 1);
        return tiles;
    }

    public static List<int> Flowers(Board board, int seat)
    {
        var tiles = new List<int>();
        for (int j = 0; j < FlowerSlots && board.GetCount(FlowerCell(seat, j)) > 0; j++) tiles.Add(board.GetCount(FlowerCell(seat, j)) - 1);
        return tiles;
    }

    /// <summary>Whether a seat's hand has no set claimed from a discard (concealed kongs don't count).</summary>
    public static bool IsConcealed(Board board, int seat) => Melds(board, seat).All(m => m.Concealed);

    private static void Place(Board board, int cell, int tile, Player owner)
    {
        board.UndoMove(cell);
        board.SetCount(cell, 0);
        if (tile < 0) return;
        board.MakeMove(cell, owner, PieceType.Pawn);
        board.SetCount(cell, tile + 1);
    }

    /// <summary>A hand is kept sorted, with the tile just drawn (if any) set apart at the end.</summary>
    private static void SetHand(Board board, int seat, IEnumerable<int> tiles, int drawn = -1)
    {
        var sorted = tiles.OrderBy(t => t).ToList();
        if (drawn >= 0) { sorted.Remove(drawn); sorted.Add(drawn); }
        for (int j = 0; j < HandSlots; j++) Place(board, HandCell(seat, j), j < sorted.Count ? sorted[j] : -1, PlayerAt(seat));
    }

    private static void ShowWall(Board board)
    {
        int left = Math.Max(0, WallLeft(board));
        board.UndoMove(WallCell);
        if (left > 0) board.MakeMove(WallCell, Player.None, PieceType.Pawn);
        board.SetCount(WallCell, left);
    }

    // ── Setting up ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        for (int s = 0; s < Seats; s++)
        {
            board.SetCount(ScoreStart + s, Offset);
            board.SetCount(GainStart + s, Offset);
        }
        board.SetCount(DealerCell, 0);
        board.SetCount(TurnCell, 0);
    }

    private static void Deal(Board board, int seed, int dealer)
    {
        var tiles = FullSet();
        var rng = new Random(seed);
        for (int i = tiles.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (tiles[i], tiles[j]) = (tiles[j], tiles[i]);
        }
        Clear(board);
        for (int i = 0; i < tiles.Length; i++) board.SetCount(WallStart + i, tiles[i] + 1);
        board.SetCount(WallFrontCell, 0);
        board.SetCount(WallBackCell, tiles.Length);
        board.SetCount(DealerCell, dealer);
        board.SetCount(HandNoCell, board.GetCount(HandNoCell) + 1);

        // Thirteen each, the dealer first; then flowers and seasons are set aside and replaced from the back.
        var hands = Enumerable.Range(0, Seats).Select(_ => new List<int>()).ToArray();
        for (int k = 0; k < 13; k++)
            for (int s = 0; s < Seats; s++) hands[(dealer + s) % Seats].Add(TakeFront(board));
        for (int s = 0; s < Seats; s++)
        {
            int seat = (dealer + s) % Seats;
            var hand = hands[seat];
            while (hand.FirstOrDefault(IsBonus, -1) is var bonus and >= 0)
            {
                hand.Remove(bonus);
                AddFlower(board, seat, bonus);
                hand.Add(TakeBack(board));
            }
            SetHand(board, seat, hand);
        }
        // The dealer draws a fourteenth tile and starts.
        Draw(board, dealer, fromBack: false);
        board.SetCount(StageCell, (int)Stage.Discard);
        board.SetCount(TurnCell, dealer);
    }

    /// <summary>Clears the table for a new hand, keeping the scores, the dealer and the round.</summary>
    private static void Clear(Board board)
    {
        for (int cell = WallStart; cell < Size * Size; cell++)
        {
            if (cell >= ScoreStart && cell < WallStart) continue;
            board.UndoMove(cell);
            board.SetCount(cell, 0);
        }
        for (int s = 0; s < Seats; s++)
        {
            board.SetCount(ClaimStart + s, 0);
            board.SetCount(ConcealedKongStart + s, 0);
            board.SetCount(MeldCountStart + s, 0);
        }
        foreach (int cell in new[] { DiscarderCell, LastDiscardCell, ClaimMaskCell, LastDrawCell, EndCell, WinnerCell, PayerCell, FaanCell, PointsCell, KongDrawCell, WinTileCell, ClaimedCell, HandWindsCell, RobCell, DeclinedCell })
            board.SetCount(cell, 0);
    }

    private static int TakeFront(Board board)
    {
        int front = board.GetCount(WallFrontCell);
        int tile = board.GetCount(WallStart + front) - 1;
        board.SetCount(WallStart + front, 0);
        board.SetCount(WallFrontCell, front + 1);
        ShowWall(board);
        return tile;
    }

    private static int TakeBack(Board board)
    {
        int back = board.GetCount(WallBackCell) - 1;
        int tile = board.GetCount(WallStart + back) - 1;
        board.SetCount(WallStart + back, 0);
        board.SetCount(WallBackCell, back);
        ShowWall(board);
        return tile;
    }

    private static void AddFlower(Board board, int seat, int tile)
    {
        int n = Flowers(board, seat).Count;
        if (n < FlowerSlots) Place(board, FlowerCell(seat, n), tile, PlayerAt(seat));
    }

    /// <summary>
    /// A seat draws (from the back after a kong), setting aside any flower or season and drawing again from
    /// the back. False if the wall ran out first.
    /// </summary>
    private static bool Draw(Board board, int seat, bool fromBack)
    {
        board.SetCount(KongDrawCell, fromBack ? 1 : 0);
        while (true)
        {
            if (WallLeft(board) <= 0) return false;
            int tile = fromBack ? TakeBack(board) : TakeFront(board);
            if (IsBonus(tile))
            {
                AddFlower(board, seat, tile);
                fromBack = true;
                continue;
            }
            var hand = Hand(board, seat);
            hand.Add(tile);
            SetHand(board, seat, hand, tile);
            board.SetCount(LastDrawCell, tile + 1);
            return true;
        }
    }

    /// <summary>
    /// Lays out a hand in play as given (for tests): the concealed hands, the sets on the table, with
    /// <paramref name="turn"/> to discard having just drawn <paramref name="drawn"/> (or claimed, if −1),
    /// and the given tiles left in the wall (drawn from the front in order).
    /// </summary>
    public static void Arrange(Board board, IReadOnlyList<IReadOnlyList<int>> hands, int turn, int drawn = -1, IReadOnlyList<int>? wall = null,
        IReadOnlyList<IReadOnlyList<IReadOnlyList<int>>>? melds = null, int dealer = 0, int roundWind = 0)
    {
        Clear(board);
        board.SetCount(DealerCell, dealer);
        board.SetCount(RoundWindCell, roundWind);
        board.SetCount(HandNoCell, Math.Max(1, board.GetCount(HandNoCell)));
        wall ??= Enumerable.Repeat(0, 20).ToList();
        for (int i = 0; i < wall.Count; i++) board.SetCount(WallStart + i, wall[i] + 1);
        board.SetCount(WallFrontCell, 0);
        board.SetCount(WallBackCell, wall.Count);
        for (int s = 0; s < Seats; s++) if (board.GetCount(ScoreStart + s) == 0) board.SetCount(ScoreStart + s, Offset);
        ShowWall(board);
        for (int s = 0; s < Seats; s++)
        {
            SetHand(board, s, hands[s], s == turn ? drawn : -1);
            var sets = melds?[s] ?? [];
            for (int m = 0; m < sets.Count; m++) for (int k = 0; k < sets[m].Count; k++) Place(board, MeldCell(s, m, k), sets[m][k], PlayerAt(s));
            board.SetCount(MeldCountStart + s, sets.Count);
        }
        board.SetCount(LastDrawCell, drawn + 1);
        board.SetCount(StageCell, (int)Stage.Discard);
        board.SetCount(TurnCell, turn);
        // A discard has been made, so this isn't the dealer's first turn.
        Place(board, DiscardCell((turn + 3) % Seats, 0), White, PlayerAt((turn + 3) % Seats));
    }

    // ── What a player may do ────────────────────────────────────────

    private static int Code(Act act, int tile = 99) => ActFrom + (int)act * 100 + tile;
    public static (Act Act, int Tile) Decode(int from) => ((Act)((from - ActFrom) / 100), (from - ActFrom) % 100);
    private static bool IsAct(int from) => from >= ActFrom && from < ActFrom + 900;

    /// <summary>Whether the concealed tiles make a winning hand in this game.</summary>
    private static bool Complete(Board board, int[] c, int melds) => IsComplete(c, melds) || (Extras(board) && melds == 0 && Pairs(c) == 7);

    /// <summary>How many different tiles a hand holds two or more of.</summary>
    private static int Pairs(int[] c) => c.Count(n => n >= 2);

    /// <summary>How far a hand is from ready (see <see cref="Shanten"/>), seven pairs included where they count.</summary>
    private static int Away(Board board, int[] c, int melds)
    {
        int sets = Shanten(c, melds);
        return Extras(board) && melds == 0 ? Math.Min(sets, 6 - Pairs(c) + Math.Max(0, 7 - c.Count(n => n > 0))) : sets;
    }

    /// <summary>Whether a seat may win on its flowers and seasons: it has seven, or all eight, and hasn't let that go by.</summary>
    private static bool CanFlowerWin(Board board, int seat)
    {
        int n = FlowerWins(board) ? Flowers(board, seat).Count : 0;
        return n >= 7 && (board.GetCount(DeclinedCell) >> DeclineBit(seat, n) & 1) == 0;
    }

    private static int DeclineBit(int seat, int flowers) => seat + (flowers == FlowerSlots ? Seats : 0);

    /// <summary>What a seat may declare now, as action codes (see <see cref="Act"/>): on its turn, or on a discard.</summary>
    public static List<int> Declarations(Board board, int seat)
    {
        var codes = new List<int>();
        var hand = Hand(board, seat);
        var c = Counts(hand);
        int melds = MeldCount(board, seat);
        bool wall = WallLeft(board) > 0;
        if (StageOf(board) == Stage.Discard)
        {
            if (board.GetCount(LastDrawCell) == 0) return codes; // after a claim: just discard
            if (Complete(board, c, melds)) codes.Add(Code(Act.SelfWin));
            if (CanFlowerWin(board, seat)) codes.Add(Code(Act.FlowerWin));
            if (!wall || melds >= 4) return codes;
            for (int t = 0; t < Kinds; t++) if (c[t] == 4) codes.Add(Code(Act.ConcealedKong, t));
            foreach (var (tiles, concealed) in Melds(board, seat))
                if (!concealed && tiles.Count == 3 && tiles[0] == tiles[1] && c[tiles[0]] > 0) codes.Add(Code(Act.AddedKong, tiles[0]));
            return codes;
        }
        if (StageOf(board) != Stage.Claim) return codes;
        int tile = board.GetCount(LastDiscardCell) - 1, discarder = board.GetCount(DiscarderCell) - 1;
        if (tile < 0 || seat == discarder) return codes;
        c[tile]++;
        if (Complete(board, c, melds)) codes.Add(Code(Act.Win));
        c[tile]--;
        if (wall && melds < 4 && board.GetCount(RobCell) == 0) // a tile being added to a kong can only be won with
        {
            if (c[tile] >= 3) codes.Add(Code(Act.Kong, tile));
            if (c[tile] >= 2) codes.Add(Code(Act.Pung, tile));
            if (seat == (discarder + 1) % Seats && IsSuited(tile))
                for (int low = tile - 2; low <= tile; low++)
                {
                    if (low < 0 || low / 9 != tile / 9 || low % 9 > 6) continue;
                    if (Enumerable.Range(low, 3).All(t => t == tile || c[t] > 0)) codes.Add(Code(Act.Chow, low));
                }
        }
        if (codes.Count > 0) codes.Add(Code(Act.Pass));
        return codes;
    }

    private static bool Turn(Board board, Player player) =>
        IsValidBoard(board) && player != Player.None && SeatOf(player) < Seats && ToMove(board) == player && !Over(board);

    private static IEnumerable<int> Destinations(Board board, int from, Player player)
    {
        int seat = SeatOf(player);
        switch (StageOf(board))
        {
            case Stage.Deal:
                if (from >= DealFrom && from < DealFrom + Seeds) yield return DiscardSpot;
                break;
            case Stage.Discard:
                if (IsHandCell(from) && HandSeat(from) == seat && board.GetCount(from) > 0) yield return DiscardSpot;
                else if (IsAct(from) && Declarations(board, seat).Contains(from)) yield return DiscardSpot;
                break;
            case Stage.Claim:
                if (IsAct(from) && Declarations(board, seat).Contains(from)) yield return DiscardSpot;
                break;
        }
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!Turn(board, player)) return [];
        int seat = SeatOf(player);
        return StageOf(board) switch
        {
            Stage.Deal => [DealFrom],
            Stage.Claim => Declarations(board, seat),
            _ => Enumerable.Range(0, HandSlots).Select(j => HandCell(seat, j)).Where(c => board.GetCount(c) > 0).ToList(),
        };
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        Turn(board, player) ? Destinations(board, from, player).ToList() : [];

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!Turn(board, player)) return [];
        if (StageOf(board) == Stage.Deal)
        {
            string label = board.GetCount(HandNoCell) == 0 ? "🀄 Shuffle and build the wall" : "🀄 Deal the next hand";
            return [new GameAction(label, DealFrom + _random.Next(Seeds), DiscardSpot, Primary: true, Cell: DiscardSpot)];
        }
        int discard = board.GetCount(LastDiscardCell) - 1;
        return Declarations(board, SeatOf(player)).Select(code =>
        {
            var (act, tile) = Decode(code);
            string label = act switch
            {
                Act.Win or Act.SelfWin => "🀄 Mahjong!",
                Act.FlowerWin => Flowers(board, SeatOf(player)).Count == FlowerSlots ? "🌸 Win with all eight flowers" : "🌸 Win with seven flowers",
                Act.Kong => $"Kong the {Name(discard)}",
                Act.Pung => $"Pung the {Name(discard)}",
                Act.Chow => $"Chow {ChowWords(tile)}",
                Act.ConcealedKong => $"Kong: four {Name(tile)}",
                Act.AddedKong => $"Kong: add the {Name(tile)}",
                _ => "Pass",
            };
            return new GameAction(label, code, DiscardSpot, Primary: act is Act.Win or Act.SelfWin or Act.FlowerWin);
        }).ToList();
    }

    public static string ChowWords(int low) => $"{Number(low)}-{Number(low) + 1}-{Number(low) + 2} {SuitWords[Suit(low)]}";

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        Apply(board, from, player);
    }

    private static void Apply(Board board, int from, Player player)
    {
        int seat = SeatOf(player);
        if (from >= DealFrom && from < DealFrom + Seeds) { Deal(board, from - DealFrom, seat); return; }
        if (IsHandCell(from)) { Discard(board, seat, board.GetCount(from) - 1); return; }
        var (act, tile) = Decode(from);
        switch (act)
        {
            case Act.SelfWin:
                EndWin(board, seat, payer: -1, Hand(board, seat).Last());
                return;
            case Act.FlowerWin:
                EndWin(board, seat, payer: -1, Hand(board, seat).Last(), flowers: true);
                return;
            case Act.ConcealedKong:
            {
                var hand = Hand(board, seat);
                for (int k = 0; k < 4; k++) hand.Remove(tile);
                int m = AddMeld(board, seat, [tile, tile, tile, tile]);
                board.SetCount(ConcealedKongStart + seat, board.GetCount(ConcealedKongStart + seat) | 1 << m);
                SetHand(board, seat, hand);
                AfterKong(board, seat);
                return;
            }
            case Act.AddedKong:
            {
                var hand = Hand(board, seat);
                hand.Remove(tile);
                int m = Melds(board, seat).FindIndex(x => !x.Concealed && x.Tiles.Count == 3 && x.Tiles[0] == tile && x.Tiles[1] == tile);
                Place(board, MeldCell(seat, m, 3), tile, PlayerAt(seat));
                SetHand(board, seat, hand);
                if (!Extras(board) || !OfferToRob(board, seat, tile)) AfterKong(board, seat);
                return;
            }
            default:
                // A decision on the discard, kept secret until everyone who could claim it has decided.
                board.SetCount(ClaimStart + seat, from - ActFrom + 1);
                int next = NextClaimant(board, seat);
                if (next >= 0) board.SetCount(TurnCell, next);
                else Resolve(board);
                return;
        }
    }

    private static int AddMeld(Board board, int seat, IReadOnlyList<int> tiles)
    {
        int m = MeldCount(board, seat);
        for (int k = 0; k < tiles.Count; k++) Place(board, MeldCell(seat, m, k), tiles[k], PlayerAt(seat));
        board.SetCount(MeldCountStart + seat, m + 1);
        return m;
    }

    /// <summary>A tile has been added to a pung: anyone it would complete may rob the kong. False if nobody could.</summary>
    private static bool OfferToRob(Board board, int seat, int tile)
    {
        board.SetCount(RobCell, 1);
        board.SetCount(LastDrawCell, 0);
        board.SetCount(KongDrawCell, 0);
        if (OfferClaims(board, seat, tile)) return true;
        board.SetCount(RobCell, 0);
        board.SetCount(LastDiscardCell, 0);
        return false;
    }

    /// <summary>Offers a tile round the table. False (and nothing waiting) if nobody can claim it.</summary>
    private static bool OfferClaims(Board board, int seat, int tile)
    {
        board.SetCount(LastDiscardCell, tile + 1);
        board.SetCount(DiscarderCell, seat + 1);
        board.SetCount(ClaimedCell, 0);
        int mask = 0;
        for (int s = 0; s < Seats; s++)
        {
            board.SetCount(ClaimStart + s, 0);
            if (s != seat && Declarations(WithStage(board, Stage.Claim), s).Count > 0) mask |= 1 << s;
        }
        board.SetCount(StageCell, (int)Stage.Discard);
        board.SetCount(ClaimMaskCell, mask);
        if (mask == 0) return false;
        board.SetCount(StageCell, (int)Stage.Claim);
        board.SetCount(TurnCell, NextClaimant(board, seat));
        return true;
    }

    /// <summary>A kong is made: its maker draws a replacement from the back of the wall.</summary>
    private static void AfterKong(Board board, int seat)
    {
        board.SetCount(LastDrawCell, 0);
        if (!Draw(board, seat, fromBack: true)) { EndWallEmpty(board, seat); return; }
        board.SetCount(StageCell, (int)Stage.Discard);
        board.SetCount(TurnCell, seat);
    }

    private static void Discard(Board board, int seat, int tile)
    {
        if (board.GetCount(LastDrawCell) > 0 && CanFlowerWin(board, seat)) // playing on lets it go by
            board.SetCount(DeclinedCell, board.GetCount(DeclinedCell) | 1 << DeclineBit(seat, Flowers(board, seat).Count));
        var hand = Hand(board, seat);
        hand.Remove(tile);
        SetHand(board, seat, hand);
        int n = Discards(board, seat).Count;
        if (n < DiscardSlots) Place(board, DiscardCell(seat, n), tile, PlayerAt(seat));
        board.SetCount(LastDrawCell, 0);
        board.SetCount(KongDrawCell, 0);
        if (!OfferClaims(board, seat, tile)) NextDraw(board, seat);
    }

    /// <summary>The board as it would be in another stage (claims are worked out as if the discard were on offer).</summary>
    private static Board WithStage(Board board, Stage stage)
    {
        board.SetCount(StageCell, (int)stage);
        return board;
    }

    /// <summary>The next seat after <paramref name="after"/>, going round from the discarder, that may still claim; −1 if none.</summary>
    private static int NextClaimant(Board board, int after)
    {
        int discarder = board.GetCount(DiscarderCell) - 1, mask = board.GetCount(ClaimMaskCell);
        int pos = (after - discarder + Seats) % Seats;
        for (int k = pos + 1; k < Seats; k++)
        {
            int s = (discarder + k) % Seats;
            if ((mask >> s & 1) == 1 && board.GetCount(ClaimStart + s) == 0) return s;
        }
        return -1;
    }

    /// <summary>The discard goes to whoever claimed it first in priority: a win (nearest the discarder first), then a pung or kong, then a chow.</summary>
    private static void Resolve(Board board)
    {
        int discarder = board.GetCount(DiscarderCell) - 1, tile = board.GetCount(LastDiscardCell) - 1;
        var claims = Enumerable.Range(1, Seats - 1).Select(k => (discarder + k) % Seats)
            .Select(s => (Seat: s, Claim: board.GetCount(ClaimStart + s) - 1))
            .Where(x => x.Claim >= 0 && (Act)(x.Claim / 100) != Act.Pass)
            .Select(x => (x.Seat, Act: (Act)(x.Claim / 100), Tile: x.Claim % 100)).ToList();
        for (int s = 0; s < Seats; s++) board.SetCount(ClaimStart + s, 0);
        board.SetCount(ClaimMaskCell, 0);
        var win = claims.FirstOrDefault(x => x.Act == Act.Win);
        var set = claims.FirstOrDefault(x => x.Act is Act.Pung or Act.Kong);
        var chow = claims.FirstOrDefault(x => x.Act == Act.Chow);
        var taken = claims.Count == 0 ? default : win.Act == Act.Win ? win : set.Act is Act.Pung or Act.Kong ? set : chow;
        bool robbing = board.GetCount(RobCell) == 1;
        if (claims.Count == 0)
        {
            if (!robbing) { NextDraw(board, discarder); return; }
            // Nobody robbed the kong: its maker carries on.
            board.SetCount(RobCell, 0);
            board.SetCount(LastDiscardCell, 0);
            AfterKong(board, discarder);
            return;
        }

        // The tile leaves the discarder's row, or the kong it was being added to.
        if (robbing)
        {
            int kong = Melds(board, discarder).FindIndex(m => m.Tiles.Count == 4 && m.Tiles[0] == tile && !m.Concealed);
            Place(board, MeldCell(discarder, kong, 3), -1, Player.None);
        }
        else Place(board, DiscardCell(discarder, Discards(board, discarder).Count - 1), -1, Player.None);
        board.SetCount(ClaimedCell, taken.Seat + 1 + 10 * (int)taken.Act);
        int seat = taken.Seat;
        var hand = Hand(board, seat);
        if (taken.Act == Act.Win)
        {
            hand.Add(tile);
            SetHand(board, seat, hand, tile);
            EndWin(board, seat, discarder, tile);
            return;
        }
        List<int> meld = taken.Act switch
        {
            Act.Chow => [taken.Tile, taken.Tile + 1, taken.Tile + 2],
            Act.Kong => [tile, tile, tile, tile],
            _ => [tile, tile, tile],
        };
        var fromHand = new List<int>(meld);
        fromHand.Remove(tile);
        foreach (int t in fromHand) hand.Remove(t);
        SetHand(board, seat, hand);
        AddMeld(board, seat, meld);
        board.SetCount(LastDiscardCell, 0);
        if (taken.Act == Act.Kong) { AfterKong(board, seat); return; }
        board.SetCount(StageCell, (int)Stage.Discard);
        board.SetCount(TurnCell, seat);
        board.SetCount(LastDrawCell, 0);
    }

    /// <summary>Nobody wanted the discard: the next player draws, or if the wall is empty the hand is drawn.</summary>
    private static void NextDraw(Board board, int discarder)
    {
        int next = (discarder + 1) % Seats;
        board.SetCount(StageCell, (int)Stage.Discard);
        if (!Draw(board, next, fromBack: false)) { EndWallEmpty(board, next); return; }
        board.SetCount(TurnCell, next);
    }

    // ── The end of a hand ───────────────────────────────────────────

    private static void EndWin(Board board, int winner, int payer, int winTile, bool flowers = false)
    {
        var (faan, _) = flowers ? FlowerFaan(board, winner) : Faan(board, winner, payer < 0, winTile);
        int points = PointsFor(faan);
        var gains = new int[Seats];
        for (int s = 0; s < Seats; s++)
        {
            if (s == winner) continue;
            int pay = payer < 0 || s == payer ? 2 * points : points;
            if (Extras(board) && (s == Dealer(board) || winner == Dealer(board))) pay *= 2 + Streak(board); // the dealer wins and loses double, and a share more for each hand kept
            gains[s] -= pay;
            gains[winner] += pay;
        }
        for (int s = 0; s < Seats; s++)
        {
            board.SetCount(ScoreStart + s, board.GetCount(ScoreStart + s) + gains[s]);
            board.SetCount(GainStart + s, Offset + gains[s]);
        }
        board.SetCount(EndCell, (int)(flowers ? Ending.Flowers : payer < 0 ? Ending.SelfDrawn : Ending.Discard));
        board.SetCount(WinnerCell, winner + 1);
        board.SetCount(PayerCell, payer + 1);
        board.SetCount(FaanCell, faan);
        board.SetCount(PointsCell, points);
        board.SetCount(WinTileCell, winTile + 1);
        board.SetCount(HandWindsCell, Dealer(board) + 4 * RoundWind(board) + 1);
        // The winning hand is laid open for all to see.
        for (int j = 0; j < HandSlots; j++)
        {
            int cell = HandCell(winner, j), count = board.GetCount(cell);
            if (count == 0) continue;
            board.UndoMove(cell);
            board.MakeMove(cell, Player.None, PieceType.Pawn);
            board.SetCount(cell, count); // changing the owner clears the tile
        }
        NextHand(board, keepDealer: winner == Dealer(board));
    }

    /// <summary>What winning on flowers and seasons scores: 3 faan for seven, the limit for all eight.</summary>
    private static (int Faan, List<(string What, int Faan)> Items) FlowerFaan(Board board, int seat) =>
        Flowers(board, seat).Count == FlowerSlots ? (Limit, [("all eight flowers and seasons", Limit)]) : (3, [("seven flowers and seasons", 3)]);

    /// <summary>The wall ran out as <paramref name="seat"/> drew: a drawn hand, unless the last tile was the flower it needed.</summary>
    private static void EndWallEmpty(Board board, int seat)
    {
        if (CanFlowerWin(board, seat)) { EndWin(board, seat, payer: -1, Hand(board, seat).Last(), flowers: true); return; }
        for (int s = 0; s < Seats; s++) board.SetCount(GainStart + s, Offset);
        board.SetCount(EndCell, (int)Ending.WallEmpty);
        board.SetCount(WinnerCell, 0);
        NextHand(board, keepDealer: true);
    }

    private static void NextHand(Board board, bool keepDealer)
    {
        int dealer = Dealer(board);
        if (!keepDealer)
        {
            dealer = (dealer + 1) % Seats;
            int deals = board.GetCount(DealsCell) + 1;
            if (deals == Seats) { deals = 0; board.SetCount(RoundWindCell, board.GetCount(RoundWindCell) + 1); }
            board.SetCount(DealsCell, deals);
        }
        board.SetCount(StreakCell, keepDealer ? board.GetCount(StreakCell) + 1 : 0);
        board.SetCount(DealerCell, dealer);
        board.SetCount(StageCell, (int)Stage.Deal);
        board.SetCount(TurnCell, dealer);
        board.SetCount(LastDrawCell, 0);
        board.SetCount(ClaimMaskCell, 0);
    }

    /// <summary>What a hand of so many faan is worth: doubling from 1 for none, then rising more slowly to the limit.</summary>
    public static int PointsFor(int faan) => faan switch
    {
        <= 0 => 1,
        1 => 2,
        2 => 4,
        3 => 8,
        4 => 16,
        5 => 24,
        6 => 32,
        7 => 48,
        8 => 64,
        9 => 96,
        < Limit => 128,
        _ => 256,
    };

    /// <summary>
    /// The faan a seat's complete hand scores (its concealed tiles include the winning tile), with each
    /// thing it scored for. The best way of reading the hand counts.
    /// </summary>
    public static (int Faan, List<(string What, int Faan)> Items) Faan(Board board, int seat, bool selfDrawn, int winTile) =>
        Faan(board, seat, selfDrawn, winTile, Dealer(board), RoundWind(board));

    private static (int Faan, List<(string What, int Faan)> Items) Faan(Board board, int seat, bool selfDrawn, int winTile, int dealer, int round)
    {
        var hand = Hand(board, seat);
        var c = Counts(hand);
        var melds = Melds(board, seat);
        var flowers = Flowers(board, seat);
        int ownWind = (seat - dealer + Seats) % Seats, seatWind = East + ownWind, roundWind = East + round;
        bool concealed = melds.All(m => m.Concealed);
        bool heavenly = selfDrawn && seat == dealer && melds.Count == 0 && Enumerable.Range(0, Seats).All(s => Discards(board, s).Count == 0 && MeldCount(board, s) == 0);

        // Extras that don't depend on how the hand is read.
        var extras = new List<(string, int)>();
        if (selfDrawn) extras.Add(("self-drawn", 1));
        if (concealed) extras.Add(("concealed hand", 1));
        if (selfDrawn && board.GetCount(KongDrawCell) == 1) extras.Add(("won on a kong's replacement tile", 1));
        bool more = Extras(board);
        if (more && board.GetCount(RobCell) == 1) extras.Add(("robbing the kong", 1));
        if (WallLeft(board) <= 0) extras.Add((selfDrawn ? "won on the last tile of the wall" : "won on the last discard", 1));
        int lucky = flowers.Count(f => BonusNumber(f) == ownWind + 1);
        if (FlowerWins(board)) // a full set of either is worth 2, with the seat's own one in it
            foreach (var (first, what) in new[] { (FirstFlower, "all four flowers"), (FirstFlower + 4, "all four seasons") })
                if (flowers.Count(f => f >= first && f < first + 4) == 4) { extras.Add((what, 2)); lucky--; }
        if (flowers.Count == 0) extras.Add(("no flowers or seasons", 1));
        else if (lucky > 0) extras.Add((lucky == 1 ? "the seat's own flower or season" : $"{lucky} of the seat's own flowers and seasons", lucky));

        var best = (Faan: -1, Items: new List<(string, int)>());
        void Consider(List<(string, int)> items)
        {
            int total = Math.Min(Limit, items.Sum(i => i.Item2));
            if (total > best.Faan) best = (total, items);
        }

        if (melds.Count == 0 && Orphans.All(t => c[t] > 0) && c.Sum() == 14 && Orphans.Sum(t => c[t]) == 14)
            Consider([("thirteen orphans", Limit)]);
        if (heavenly) Consider([("heavenly hand: the dealer's first fourteen tiles", Limit)]);
        if (more && !selfDrawn && seat != dealer && Enumerable.Range(0, Seats).All(s => Discards(board, s).Count == 0 && MeldCount(board, s) == 0))
            Consider([("earthly hand: won on the dealer's first discard", Limit)]);
        if (more && melds.Count == 0 && NineGates(c)) Consider([("nine gates", Limit)]);
        if (more && melds.Count == 0 && Pairs(c) == 7)
        {
            var kinds = Enumerable.Range(0, Kinds).Where(t => c[t] > 0).ToList();
            int inSuits = kinds.Where(t => !IsHonour(t)).Select(Suit).Distinct().Count();
            bool honours = kinds.Any(IsHonour);
            var items = new List<(string, int)>(extras) { ("seven pairs", 4) };
            if (inSuits == 0) items.Add(("all honours", 10));
            else if (inSuits == 1) items.Add(honours ? ("one suit and honours (a half flush)", 3) : ("one suit only (a full flush)", 7));
            Consider(items);
        }

        var all = c.ToArray();
        foreach (var (tiles, _) in melds) foreach (int t in tiles) all[t]++;
        foreach (var (sets, pair) in Decompositions(c))
        {
            var every = sets.Concat(melds.Select(m => new Set(
                m.Tiles.Count == 4 ? SetKind.Kong : m.Tiles[0] == m.Tiles[1] ? SetKind.Pung : SetKind.Chow, m.Tiles.Min(), m.Concealed))).ToList();
            var items = new List<(string, int)>(extras);
            var pungs = every.Where(s => s.Kind != SetKind.Chow).Select(s => s.Tile).ToList();
            int dragonPungs = pungs.Count(IsDragon), windPungs = pungs.Count(IsWind);
            bool honoursOnly = Enumerable.Range(0, 27).All(t => all[t] == 0);
            var suits = Enumerable.Range(0, 27).Where(t => all[t] > 0).Select(t => t / 9).Distinct().Count();
            bool anyHonour = Enumerable.Range(27, 7).Any(t => all[t] > 0);

            if (windPungs == 4) items.Add(("great four winds", Limit));
            else if (windPungs == 3 && IsWind(pair)) items.Add(("small four winds", 10));
            if (honoursOnly) items.Add(("all honours", 10));
            if (dragonPungs == 3) items.Add(("great three dragons", 8));
            else if (dragonPungs == 2 && IsDragon(pair)) items.Add(("small three dragons", 5));
            else foreach (int d in pungs.Where(IsDragon)) items.Add(($"pung of {Name(d)}s", 1));
            if (windPungs < 3)
            {
                if (pungs.Contains(seatWind)) items.Add(($"pung of the seat's own wind ({WindWords[seatWind - East]})", 1));
                if (pungs.Contains(roundWind)) items.Add(($"pung of the round's wind ({WindWords[roundWind - East]})", 1));
            }
            if (!honoursOnly)
            {
                if (suits == 1 && !anyHonour) items.Add(("one suit only (a full flush)", 7));
                else if (suits == 1) items.Add(("one suit and honours (a half flush)", 3));
            }
            if (pungs.Count == 4 && !honoursOnly) items.Add(("all pungs", 3));
            if (more && pungs.Count == 4)
            {
                bool endsOnly = Enumerable.Range(0, Kinds).All(t => all[t] == 0 || IsHonour(t) || IsTerminal(t));
                if (every.All(s => s.Kind == SetKind.Kong)) items.Add(("four kongs", Limit));
                // A pung finished by someone else's tile isn't a concealed one, so then the pair must be what was waiting.
                if (concealed && (selfDrawn || winTile == pair)) items.Add(("four concealed pungs", Limit));
                if (endsOnly && !anyHonour) items.Add(("all ones and nines", Limit));
                else if (endsOnly && !honoursOnly) items.Add(("only ones, nines and honours", 1));
            }
            if (every.All(s => s.Kind == SetKind.Chow)) items.Add(("all chows", 1));
            Consider(items);
        }
        if (best.Faan < 0) Consider(extras);
        return (best.Faan, best.Items);
    }

    /// <summary>1-1-1-2-3-4-5-6-7-8-9-9-9 in one suit and one more of any of them.</summary>
    private static bool NineGates(int[] c)
    {
        for (int s = 0; s < 27; s += 9)
            if (Enumerable.Range(s, 9).Sum(t => c[t]) == 14 && c[s] >= 3 && c[s + 8] >= 3 && Enumerable.Range(s, 9).All(t => c[t] > 0)) return true;
        return false;
    }

    // ── Result ──────────────────────────────────────────────────────

    private static bool Over(Board board) => StageOf(board) == Stage.Deal && board.GetCount(HandNoCell) > 0 && board.GetCount(RoundWindCell) >= Rounds(board);

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || !Over(board)) return GameResult.InProgress;
        var scores = Enumerable.Range(0, Seats).Select(s => Score(board, s)).ToList();
        int high = scores.Max();
        var top = Enumerable.Range(0, Seats).Where(s => scores[s] == high).ToList();
        return top.Count == 1 ? PlayerAt(top[0]).WinFor() : GameResult.Draw;
    }

    public string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (CheckResult(board) == GameResult.InProgress) return null;
        return "Final scores: " + string.Join(", ", Enumerable.Range(0, Seats).OrderByDescending(s => Score(board, s)).Select(s => $"{name(PlayerAt(s))} {Score(board, s)}")) + ".";
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Notation and prompts ────────────────────────────────────────

    /// <summary>
    /// A seat by its wind on <paramref name="board"/>, for the move list: a move's text is kept as written, so it
    /// can't use the players' names (which the live prompts do), and the wind is what the player was at the time.
    /// </summary>
    public static string WindName(Board board, int seat) => WindWords[SeatWind(board, seat)];

    public static string SeatName(int seat) => seat switch { 0 => "X", 1 => "O", _ => $"player {seat + 1}" };

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (from >= DealFrom && from < DealFrom + Seeds) return before.GetCount(HandNoCell) == 0 ? "shuffles, builds the wall and deals" : "deals the next hand";
        string text;
        if (IsHandCell(from)) text = $"discards the {Name(before.GetCount(from) - 1)}";
        else
        {
            var (act, tile) = Decode(from);
            text = act switch
            {
                Act.SelfWin => "draws the winning tile: Mahjong!",
                Act.FlowerWin => $"wins with {(Flowers(before, SeatOf(mover)).Count == FlowerSlots ? "all eight" : "seven")} flowers and seasons!",
                Act.ConcealedKong => $"shows a concealed kong of {Name(tile)}",
                Act.AddedKong => $"adds the {Name(tile)} to a pung, making a kong",
                _ => before.GetCount(RobCell) == 1 ? "considers robbing the kong" : "considers the discard",
            };
            int claimed = after.GetCount(ClaimedCell);
            if (act <= Act.Win && StageOf(after) != Stage.Claim)
            {
                int discard = before.GetCount(LastDiscardCell) - 1;
                if (claimed == 0) text += before.GetCount(RobCell) == 1 ? "; no one does" : "; no one claims it";
                else
                {
                    int seat = claimed % 10 - 1;
                    var how = (Act)(claimed / 10);
                    // The mover's own claim reads "claims …"; someone else's names them by wind.
                    string who = seat == SeatOf(mover) ? "" : $"{WindName(before, seat)} ";
                    string claim = how switch
                    {
                        Act.Win when before.GetCount(RobCell) == 1 => $"{who}robs the kong with the {Name(discard)}: Mahjong!",
                        Act.Win => $"{who}claims the {Name(discard)}: Mahjong!",
                        Act.Kong => $"{who}claims the {Name(discard)} for a kong",
                        Act.Pung => $"{who}claims the {Name(discard)} for a pung",
                        _ => $"{who}claims the {Name(discard)} for a chow ({ChowWords(Melds(after, seat)[^1].Tiles.Min())})",
                    };
                    text = who == "" ? claim : $"{text}; {claim}";
                }
            }
        }
        if (StageOf(after) == Stage.Deal && StageOf(before) != Stage.Deal) text += (text.EndsWith('!') ? " " : ". ") + HandText(after, s => WindName(before, s));
        return text;
    }

    /// <summary>How the last hand ended, in words: who won, how, the faan and the payments.</summary>
    public static string HandText(Board board, Func<int, string> name)
    {
        var ending = (Ending)board.GetCount(EndCell);
        if (ending == Ending.WallEmpty) return "The wall is empty: the hand is drawn, and the dealer deals again.";
        if (ending == Ending.None) return "";
        int winner = board.GetCount(WinnerCell) - 1, payer = board.GetCount(PayerCell) - 1, faan = board.GetCount(FaanCell);
        // Score it with the winds it was played under: the deal may have passed on since.
        int winds = board.GetCount(HandWindsCell) - 1;
        var (_, items) = ending == Ending.Flowers ? FlowerFaan(board, winner) : winds < 0
            ? Faan(board, winner, ending == Ending.SelfDrawn, board.GetCount(WinTileCell) - 1)
            : Faan(board, winner, ending == Ending.SelfDrawn, board.GetCount(WinTileCell) - 1, winds % 4, winds / 4);
        string why = items.Count == 0 ? "a chicken hand, with nothing to score" : string.Join(", ", items.Select(i => $"{i.What} {i.Faan}"));
        int points = board.GetCount(PointsCell);
        string paid = payer < 0 ? $"everyone pays {2 * points}" : $"{name(payer)} pays {2 * points}, the others {points} each";
        if (Extras(board)) // the dealer pays or takes double, so say what each paid
            paid = string.Join(", ", Enumerable.Range(0, Seats).Where(s => s != winner).Select(s => $"{name(s)} pays {Offset - board.GetCount(GainStart + s)}"));
        return $"{Capital(name(winner))} won with {faan} faan ({why}): {paid}.";
    }

    private static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    private static string Scores(Board board, Func<int, string> name) => "Scores: " + string.Join(" · ", Enumerable.Range(0, Seats).Select(s => $"{name(s)} {Score(board, s)}")) + ".";

    public string? DescribePhase(Board board, Player toMove) => DescribePhase(board, toMove, p => WindName(board, SeatOf(p)));

    public string? DescribePhase(Board board, Player toMove, Func<Player, string> playerName)
    {
        string name(int s) => playerName(PlayerAt(s));
        if (!IsValidBoard(board) || Over(board) || ToMove(board) != toMove) return null;
        int seat = SeatOf(toMove);
        string where = $"{WindWords[RoundWind(board)]} round; you're {WindWords[SeatWind(board, seat)]}. {Counted.Of(WallLeft(board), "tile")} in the wall."
            + (Streak(board) is int kept and > 0 ? $" The dealer has kept the deal {(kept == 1 ? "once" : kept == 2 ? "twice" : $"{kept} times")}, so wins and loses ×{2 + kept}." : "");
        switch (StageOf(board))
        {
            case Stage.Deal:
                return board.GetCount(HandNoCell) == 0
                    ? "Shuffle the tiles, build the wall and deal thirteen each."
                    : $"{HandText(board, name)} {Scores(board, name)} Deal the next hand.";
            case Stage.Claim:
            {
                int tile = board.GetCount(LastDiscardCell) - 1, discarder = board.GetCount(DiscarderCell) - 1;
                if (board.GetCount(RobCell) == 1) return $"{Capital(name(discarder))} is adding the {Name(tile)} to a pung. It completes your hand: rob the kong, or pass.";
                return $"{Capital(name(discarder))} discarded the {Name(tile)}. Claim it, or pass.";
            }
            default:
                var acts = Declarations(board, seat).Select(Decode).ToList();
                string extra = acts.Any(a => a.Act == Act.FlowerWin) ? " You can win on your flowers now, or play on and lose the chance."
                    : acts.Any(a => a.Act == Act.SelfWin) ? " You can go out: declare Mahjong!" : acts.Count > 0 ? " You can declare a kong." : "";
                return $"{where} Discard a tile: pick one, then the discard spot.{extra}";
        }
    }

    // ── Computer player ─────────────────────────────────────────────
    //
    // It sees only its own hand and what's on the table. Easy claims every pung it can and often throws a
    // tile at random. Medium throws the tile that leaves its hand nearest to ready (counting how many unseen
    // tiles would bring it nearer), keeps lucky pairs, and claims only when that helps. Hard also heads for a
    // flush early when its hand leans that way, claims a pung that widens its wait, and when another player
    // looks close to going out, prefers tiles they've already thrown. Four-handed, the luck of the draw
    // counts for a lot: Hard wins a little more than its share against three Mediums, no more.
    // Tried 2026-12-20, one Hard against three Mediums, each deal played with Hard in every seat (600 games
    // a try, Hard winning 25% of hands to start with): looking one draw further at the waits, folding to
    // safe tiles when another player is close, staying concealed for the faan, and claiming more or less
    // readily. None beat the noise; staying concealed and claiming everything were clearly worse (14–20%
    // of hands). Easy won 7%. Medium's rule, throw for speed and claim whatever brings the hand nearer, is
    // already close to the best a rule of thumb does here; a real step up would need playing hands out.

    public int HeuristicEvaluate(Board board, Player maximizer) => IsValidBoard(board) ? Score(board, SeatOf(maximizer)) : 0;

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!Turn(board, player)) return null;
        int seat = SeatOf(player);
        if (StageOf(board) == Stage.Deal) return Encode(DealFrom + _random.Next(Seeds), DiscardSpot);
        var acts = Declarations(board, seat);
        var hand = Hand(board, seat);
        var c = Counts(hand);
        int melds = MeldCount(board, seat);
        int Pick(Act act) => acts.FirstOrDefault(a => Decode(a).Act == act, -1);

        if (StageOf(board) == Stage.Claim)
        {
            if (Pick(Act.Win) is var win and >= 0) return Encode(win, DiscardSpot);
            int tile = board.GetCount(LastDiscardCell) - 1;
            int now = Away(board, c, melds);
            int? choice = null;
            foreach (int code in acts)
            {
                var (act, low) = Decode(code);
                if (act is Act.Pass or Act.Win) continue;
                bool take = difficulty == Difficulty.Easy
                    ? act != Act.Chow || _random.Next(2) == 0
                    : ClaimHelps(board, seat, c, melds, act, act == Act.Chow ? low : tile, now, difficulty);
                if (take) { choice = code; break; }
            }
            return Encode(choice ?? Pick(Act.Pass), DiscardSpot);
        }

        if (Pick(Act.FlowerWin) is var eight and >= 0 && Flowers(board, seat).Count == FlowerSlots) return Encode(eight, DiscardSpot);
        if (Pick(Act.SelfWin) is var self and >= 0) return Encode(self, DiscardSpot);
        if (Pick(Act.FlowerWin) is var seven and >= 0) return Encode(seven, DiscardSpot);
        foreach (int code in acts)
        {
            var (act, t) = Decode(code);
            if (act == Act.AddedKong) return Encode(code, DiscardSpot);
            if (act == Act.ConcealedKong)
            {
                var after = (int[])c.Clone();
                after[t] -= 4;
                if (difficulty == Difficulty.Easy || Shanten(after, melds + 1) <= Away(board, c, melds)) return Encode(code, DiscardSpot);
            }
        }
        int discard = ChooseDiscard(board, seat, hand, melds, difficulty);
        return Encode(HandCell(seat, hand.IndexOf(discard)), DiscardSpot);
    }

    /// <summary>Whether claiming a discard (as a chow from <paramref name="tile"/>, or a pung or kong) brings the hand nearer to going out.</summary>
    private static bool ClaimHelps(Board board, int seat, int[] c, int melds, Act act, int tile, int now, Difficulty difficulty)
    {
        var after = (int[])c.Clone();
        int discard = board.GetCount(LastDiscardCell) - 1;
        if (act == Act.Chow) { for (int t = tile; t < tile + 3; t++) if (t != discard) after[t]--; }
        else after[discard] -= act == Act.Kong ? 3 : 2;
        int best = act == Act.Kong ? Shanten(after, melds + 1) : BestAfterDiscard(after, melds + 1);
        bool lucky = act != Act.Chow && IsLucky(board, seat, discard);
        if (lucky) return best <= now;
        if (difficulty == Difficulty.Hard && best == now && act == Act.Pung)
        {
            // Hard also takes a pung that leaves no further to go but more tiles to wait on.
            var seen = Seen(board, seat);
            int before = Waits(board, (int[])c.Clone(), melds, now, seen), wider = 0;
            for (int d = 0; d < Kinds; d++)
            {
                if (after[d] == 0) continue;
                after[d]--;
                if (Shanten(after, melds + 1) == now) wider = Math.Max(wider, Waits(board, after, melds + 1, now, seen));
                after[d]++;
            }
            return wider > before;
        }
        return best < now;
    }

    private static int BestAfterDiscard(int[] c, int melds)
    {
        int best = 99;
        for (int t = 0; t < Kinds; t++)
        {
            if (c[t] == 0) continue;
            c[t]--;
            best = Math.Min(best, Shanten(c, melds));
            c[t]++;
        }
        return best;
    }

    /// <summary>A tile that scores as a pung: a dragon, the seat's own wind or the round's wind.</summary>
    private static bool IsLucky(Board board, int seat, int tile) =>
        IsDragon(tile) || tile == East + SeatWind(board, seat) || tile == East + RoundWind(board);

    /// <summary>How many of each kind this seat can see: its own hand, every discard and every set on the table.</summary>
    private static int[] Seen(Board board, int seat)
    {
        var seen = Counts(Hand(board, seat));
        for (int s = 0; s < Seats; s++)
        {
            foreach (int t in Discards(board, s)) seen[t]++;
            foreach (var (tiles, _) in Melds(board, s)) foreach (int t in tiles) seen[t]++;
        }
        return seen;
    }

    private int ChooseDiscard(Board board, int seat, List<int> hand, int melds, Difficulty difficulty)
    {
        var c = Counts(hand);
        if (difficulty == Difficulty.Easy && _random.Next(3) == 0) return hand[_random.Next(hand.Count)];
        var seen = Seen(board, seat);
        var kinds = hand.Distinct().ToList();
        var shanten = new Dictionary<int, int>();
        foreach (int t in kinds) { c[t]--; shanten[t] = Away(board, c, melds); c[t]++; }
        int low = shanten.Values.Min();

        bool hard = difficulty == Difficulty.Hard;
        var danger = hard ? Threats(board, seat) : [];
        int flushSuit = hard ? FlushSuit(board, seat, c) : -1;

        double Value(int t)
        {
            double v = 0;
            v -= 1000 * shanten[t];
            if (shanten[t] == low)
            {
                c[t]--;
                v += Waits(board, c, melds, shanten[t], seen);
                c[t]++;
            }
            // Throw lonely honours first, then terminals; keep lucky pairs.
            if (IsHonour(t)) v += c[t] == 1 ? (IsLucky(board, seat, t) ? 0.5 : 3) : IsLucky(board, seat, t) ? -6 : -1;
            else if (IsTerminal(t)) v += 1;
            // Early on, a flush is worth going one tile further from ready for; later it only breaks ties.
            if (flushSuit >= 0 && Suit(t) != flushSuit && !IsHonour(t)) v += WallLeft(board) > 40 ? 1000 : 30;
            if (danger.Count > 0) v -= 4 * Danger(board, t, danger, seen);
            return v + _random.NextDouble() * 0.01;
        }
        return kinds.MaxBy(Value);
    }

    /// <summary>How many unseen tiles would bring the hand nearer to going out.</summary>
    private static int Waits(Board board, int[] c, int melds, int shanten, int[] seen)
    {
        int count = 0;
        for (int t = 0; t < Kinds; t++)
        {
            if (seen[t] >= 4) continue;
            if (!Near(c, t)) continue;
            c[t]++;
            if (Away(board, c, melds) < shanten) count += 4 - seen[t];
            c[t]--;
        }
        return count;
    }

    /// <summary>Whether a tile could join anything in the hand: the same tile, or one up to two away in its suit.</summary>
    private static bool Near(int[] c, int t)
    {
        if (c[t] > 0) return true;
        if (!IsSuited(t)) return false;
        for (int d = -2; d <= 2; d++)
        {
            int u = t + d;
            if (d != 0 && u >= 0 && u < 27 && u / 9 == t / 9 && c[u] > 0) return true;
        }
        return false;
    }

    /// <summary>The other players who look close to going out: three sets on the table, or two late in the hand.</summary>
    private static List<int> Threats(Board board, int seat) =>
        Enumerable.Range(0, Seats).Where(s => s != seat && (MeldCount(board, s) >= 3 || (MeldCount(board, s) >= 2 && WallLeft(board) < 30) || WallLeft(board) < 12)).ToList();

    /// <summary>How likely a discard is to complete a threatening hand: 0 for a tile they've thrown themselves, up to 3.</summary>
    private static int Danger(Board board, int t, List<int> threats, int[] seen)
    {
        int worst = 0;
        foreach (int s in threats)
        {
            if (Discards(board, s).Contains(t)) continue;
            int d = IsHonour(t) ? (seen[t] >= 3 ? 0 : seen[t] == 2 ? 1 : 2) : IsTerminal(t) ? 2 : 3;
            worst = Math.Max(worst, d);
        }
        return worst;
    }

    /// <summary>The suit a hand leans to strongly enough to go for a flush, or −1.</summary>
    private static int FlushSuit(Board board, int seat, int[] c)
    {
        var all = (int[])c.Clone();
        foreach (var (tiles, _) in Melds(board, seat)) foreach (int t in tiles) all[t]++;
        var bySuit = Enumerable.Range(0, 3).Select(s => Enumerable.Range(s * 9, 9).Sum(t => all[t])).ToArray();
        int best = Array.IndexOf(bySuit, bySuit.Max());
        int honours = Enumerable.Range(27, 7).Sum(t => all[t]);
        bool meldsFit = Melds(board, seat).All(m => m.Tiles.All(t => IsHonour(t) || Suit(t) == best));
        return meldsFit && bySuit[best] + honours >= 10 ? best : -1;
    }

    private static int Encode(int from, int to) => (from + 1) * 10000 + to;
}
