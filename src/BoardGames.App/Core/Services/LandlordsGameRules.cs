using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// The Landlord's Game, Lizzie Magie's 1904 game (US patent 748,626) that Monopoly was later copied
/// from, now in the public domain. Two to four players go round a square track of 40 spaces with two
/// dice, as in the patent:
/// <list type="bullet">
/// <item>Everyone starts with $500. Passing or landing on Mother Earth pays $100 wages and counts a
/// round; after the last round (five in 1904, or three for a quicker game) a player stops.</item>
/// <item>Landing on a free lot (22 of them, Lot 1 at $10 to Lot 22 at $220): buy it for its price, or
/// rent it for a tenth of that; either way the money goes to the public treasury. Landing on someone
/// else's lot pays them its rent.</item>
/// <item>Bread, Shelter, Coal and Clothing (the absolute necessities) cost $5 each, and so does each
/// railroad fare. The first to stop on the light or water franchise takes its charter, and then
/// collects $5 from everyone else who stops there.</item>
/// <item>A luxury costs $50 and its ticket counts $60 at the end; you may decline. The legacy pays $100.</item>
/// <item>No Trespassing sends you to jail. Get out by rolling a double, or paying a $50 fine; after
/// three tries you pay the fine and go. The Public Park is free.</item>
/// <item>Short of money, you borrow from the bank in $100 notes against your lots (worth $10 more
/// than the loans), paying $5 a note each time you collect wages. You may repay a note before you
/// roll. Short with nothing left to borrow on, you pay all you have and go to the poorhouse (the
/// Public Park corner) and carry on from there.</item>
/// <item>When everyone has finished, the richest wins: cash, plus lots at their price, plus $60 a
/// luxury ticket, less $100 a note.</item>
/// </list>
///
/// Board cells: an 11×11 grid whose outer ring is the track, Mother Earth in the bottom-right corner
/// and play going clockwise (left along the bottom). A space's owner is the holder of its lot or
/// charter, and its count a bitmask of the players standing there (bit k = player k+1). Inside the
/// ring: <see cref="DiceCell"/> (owner the roller, count 10·d1 + d2), <see cref="TurnCell"/> (owner the
/// player to act, count the <see cref="Phase"/>), <see cref="TreasuryCell"/> (what the public treasury
/// has taken), and for each player a purse (cash), rounds, notes, luxury tickets and jail cell.
/// Moves are coded: a roll is <c>from = <see cref="RollFrom"/> + 10·d1 + d2</c>, and the choices
/// (fine, buy, rent, luxury, decline, repay) each have their own <c>from</c>.
/// </summary>
public sealed class LandlordsGameRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.LandlordsGame;

    public const int Size = 11, Spaces = 40;
    public const int StartCash = 500, Wages = 100, NoteSize = 100, NoteInterest = 5, Necessity = 5, Fare = 5, FranchiseFee = 5;
    public const int LuxuryCost = 50, LuxuryWorth = 60, Legacy = 100, Fine = 50, JailTries = 3;
    public const int RollFrom = 150_000, FineFrom = 150_100, BuyFrom = 150_200, RentFrom = 150_300, LuxuryFrom = 150_400, DeclineFrom = 150_500, RepayFrom = 150_600;
    public const int Start = 0, Jail = 10, Park = 20;
    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly IReadOnlyList<string> Variants = ["Five rounds (1904)", "Three rounds"];

    public enum Phase { Roll = 0, Buy = 1, Luxury = 2 }

    public enum Kind { MotherEarth, Lot, Necessity, NoTrespassing, Railroad, Luxury, Jail, Franchise, Park, Legacy }

    /// <summary>A space on the track: what it is, its name, and for a lot its number (price $10 × n, rent $n).</summary>
    public readonly record struct Space(Kind Kind, string Name, int Lot = 0)
    {
        public int Price => Lot * 10;
        public int Rent => Lot;
    }

    /// <summary>The 1904 board, from Mother Earth round.</summary>
    public static readonly IReadOnlyList<Space> Track = BuildTrack();

    private static Space[] BuildTrack()
    {
        var specials = new Dictionary<int, Space>
        {
            [0] = new(Kind.MotherEarth, "Mother Earth"),
            [2] = new(Kind.Necessity, "Bread"),
            [4] = new(Kind.NoTrespassing, "No Trespassing"),
            [5] = new(Kind.Railroad, "Railroad"),
            [8] = new(Kind.Luxury, "Luxury"),
            [10] = new(Kind.Jail, "Jail"),
            [12] = new(Kind.Necessity, "Shelter"),
            [15] = new(Kind.Railroad, "Railroad"),
            [17] = new(Kind.Franchise, "Light franchise"),
            [20] = new(Kind.Park, "Public Park"),
            [22] = new(Kind.Necessity, "Coal"),
            [25] = new(Kind.Railroad, "Railroad"),
            [27] = new(Kind.Franchise, "Water franchise"),
            [30] = new(Kind.NoTrespassing, "No Trespassing"),
            [32] = new(Kind.Necessity, "Clothing"),
            [35] = new(Kind.Railroad, "Railroad"),
            [37] = new(Kind.Legacy, "Legacy"),
            [39] = new(Kind.Luxury, "Luxury"),
        };
        var track = new Space[Spaces];
        int lot = 0;
        for (int s = 0; s < Spaces; s++)
            track[s] = specials.TryGetValue(s, out var space) ? space : new Space(Kind.Lot, $"Lot {++lot}", lot);
        return track;
    }

    private readonly Random _random;

    public LandlordsGameRules() : this(new Random()) { }
    public LandlordsGameRules(Random random) => _random = random;

    // ── Geometry ────────────────────────────────────────────────────

    private static int CellAt(int row, int col) => row * Size + col;

    /// <summary>The cell of track space <paramref name="space"/>: clockwise from the bottom-right corner.</summary>
    public static int CellOf(int space)
    {
        space = ((space % Spaces) + Spaces) % Spaces;
        return space switch
        {
            <= 10 => CellAt(10, 10 - space),
            <= 20 => CellAt(10 - (space - 10), 0),
            <= 30 => CellAt(0, space - 20),
            _ => CellAt(space - 30, 10),
        };
    }

    private static readonly int[] SpaceOfCell = BuildSpaceOfCell();

    private static int[] BuildSpaceOfCell()
    {
        var map = Enumerable.Repeat(-1, Size * Size).ToArray();
        for (int s = 0; s < Spaces; s++) map[CellOf(s)] = s;
        return map;
    }

    /// <summary>The track space at <paramref name="cell"/>, or -1 inside the ring.</summary>
    public static int SpaceAt(int cell) => cell >= 0 && cell < SpaceOfCell.Length ? SpaceOfCell[cell] : -1;

    public static readonly int DiceCell = CellAt(5, 5), TurnCell = CellAt(5, 4), TreasuryCell = CellAt(5, 6);

    private static int Seat(Player p) => (int)p - 1;

    /// <summary>Each player's purse, in a corner of the board's centre: X bottom-left, O top-left, then top-right, bottom-right.</summary>
    public static int PurseCell(Player p) => Seat(p) switch { 0 => CellAt(7, 3), 1 => CellAt(3, 3), 2 => CellAt(3, 7), _ => CellAt(7, 7) };
    public static int RoundsCell(Player p) => CellAt(1, 1 + Seat(p));
    public static int NotesCell(Player p) => CellAt(1, 5 + Seat(p));
    public static int TicketsCell(Player p) => CellAt(9, 1 + Seat(p));
    public static int JailCell(Player p) => CellAt(9, 5 + Seat(p));

    /// <summary>How many rounds this game lasts, for the purses to show (the rules read it from the variant).</summary>
    public static readonly int GoalCell = CellAt(9, 9);

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    private static int Players(Board board) => Math.Clamp(board.Players, 2, 4);
    private static bool InGame(Board board, Player p) => p != Player.None && (int)p <= Players(board);
    public static int RoundsToPlay(Board board) => board.Variant == 1 ? 3 : 5;

    // ── State ───────────────────────────────────────────────────────

    private static int Bit(Player p) => 1 << Seat(p);

    public static int SpaceOf(Board board, Player p)
    {
        for (int s = 0; s < Spaces; s++) if ((board.GetCount(CellOf(s)) & Bit(p)) != 0) return s;
        return Start;
    }

    public static IReadOnlyList<Player> PlayersOn(Board board, int space) =>
        PlayerTurns.InPlay(Players(board)).Where(p => (board.GetCount(CellOf(space)) & Bit(p)) != 0).ToList();

    /// <summary>The holder of a lot or franchise charter, or <see cref="Player.None"/>.</summary>
    public static Player Holder(Board board, int space) => board[CellOf(space)];

    public static int Cash(Board board, Player p) => board.GetCount(PurseCell(p));
    public static int Rounds(Board board, Player p) => board.GetCount(RoundsCell(p));
    public static int Notes(Board board, Player p) => board.GetCount(NotesCell(p));
    public static int Tickets(Board board, Player p) => board.GetCount(TicketsCell(p));

    /// <summary>0 when free; otherwise 1 + the tries made to roll out of jail.</summary>
    public static int JailState(Board board, Player p) => board.GetCount(JailCell(p));
    public static bool InJail(Board board, Player p) => JailState(board, p) > 0;
    public static int Treasury(Board board) => board.GetCount(TreasuryCell);
    public static bool Finished(Board board, Player p) => Rounds(board, p) >= RoundsToPlay(board);

    public static Player ToAct(Board board) => board[TurnCell];
    public static Phase PhaseOf(Board board) => (Phase)board.GetCount(TurnCell);

    public static (int D1, int D2) Dice(Board board) => (board.GetCount(DiceCell) / 10, board.GetCount(DiceCell) % 10);

    public static IEnumerable<int> LotsOf(Board board, Player p) =>
        Enumerable.Range(0, Spaces).Where(s => Track[s].Kind == Kind.Lot && Holder(board, s) == p);

    public static int LotValue(Board board, Player p) => LotsOf(board, p).Sum(s => Track[s].Price);

    /// <summary>What a player is worth at the end: cash, lots at their price, $60 a luxury ticket, less $100 a note.</summary>
    public static int Worth(Board board, Player p) =>
        Cash(board, p) + LotValue(board, p) + LuxuryWorth * Tickets(board, p) - NoteSize * Notes(board, p);

    private static void Set(Board board, int cell, Player owner, int count)
    {
        board.MakeMove(cell, owner, PieceType.Mark);
        board.SetCount(cell, count);
    }

    private static void SetCash(Board board, Player p, int cash) => Set(board, PurseCell(p), p, Math.Max(0, cash));
    private static void AddCash(Board board, Player p, int amount) => SetCash(board, p, Cash(board, p) + amount);

    /// <summary>A track space keeps its holder (lot or charter) and the players on it; the piece shows if either is there.</summary>
    private static void SetSpace(Board board, int space, Player holder, int mask)
    {
        int cell = CellOf(space);
        if (holder == Player.None && mask == 0) { board.UndoMove(cell); return; }
        board.MakeMove(cell, holder, PieceType.Pawn);
        board.SetCount(cell, mask);
    }

    private static void SetHolder(Board board, int space, Player holder) => SetSpace(board, space, holder, board.GetCount(CellOf(space)));

    private static void Place(Board board, Player p, int from, int to)
    {
        SetSpace(board, from, Holder(board, from), board.GetCount(CellOf(from)) & ~Bit(p));
        SetSpace(board, to, Holder(board, to), board.GetCount(CellOf(to)) | Bit(p));
    }

    private static void SetTurn(Board board, Player p, Phase phase) => Set(board, TurnCell, p, (int)phase);

    // ── Money ───────────────────────────────────────────────────────

    /// <summary>Notes are lent against lots worth at least $10 more than all the notes.</summary>
    private static bool CanBorrow(Board board, Player p) => LotValue(board, p) >= (Notes(board, p) + 1) * (NoteSize + 10);

    /// <summary>
    /// <paramref name="p"/> pays <paramref name="amount"/> to <paramref name="payee"/> (a player, or
    /// <see cref="Player.None"/> for the public treasury), borrowing notes from the bank if short.
    /// Returns false if they couldn't pay in full: they pay all they have and go to the poorhouse.
    /// </summary>
    private static bool Pay(Board board, Player p, int amount, Player payee = Player.None, bool toTreasury = true)
    {
        while (Cash(board, p) < amount && CanBorrow(board, p))
        {
            Set(board, NotesCell(p), p, Notes(board, p) + 1);
            AddCash(board, p, NoteSize);
        }
        int paid = Math.Min(amount, Cash(board, p));
        AddCash(board, p, -paid);
        if (payee != Player.None) AddCash(board, payee, paid);
        else if (toTreasury) Set(board, TreasuryCell, Player.None, Treasury(board) + paid);
        if (paid == amount) return true;
        Place(board, p, SpaceOf(board, p), Park); // the poorhouse
        return false;
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        int mask = 0;
        foreach (var p in PlayerTurns.InPlay(Players(board)))
        {
            mask |= Bit(p);
            SetCash(board, p, StartCash);
            Set(board, RoundsCell(p), p, 0);
            Set(board, NotesCell(p), p, 0);
            Set(board, TicketsCell(p), p, 0);
            Set(board, JailCell(p), p, 0);
        }
        SetSpace(board, Start, Player.None, mask);
        Set(board, TreasuryCell, Player.None, 0);
        Set(board, GoalCell, Player.None, RoundsToPlay(board));
        SetTurn(board, Player.X, Phase.Roll);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        var players = PlayerTurns.InPlay(Players(board));
        if (!players.All(p => Finished(board, p))) return GameResult.InProgress;
        int best = players.Max(p => Worth(board, p));
        var top = players.Where(p => Worth(board, p) == best).ToList();
        return top.Count == 1 ? top[0].WinFor() : GameResult.Draw;
    }

    private bool CanAct(Board board, Player p) =>
        IsValidBoard(board) && InGame(board, p) && ToAct(board) == p && CheckResult(board) == GameResult.InProgress;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => CanAct(board, player) ? [-1] : [];

    /// <summary>The cells a click can act on: your token to roll, or the space you're deciding about.</summary>
    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!CanAct(board, player)) return [];
        if (from == -1) return [CellOf(SpaceOf(board, player))];
        if (IsRoll(from)) return PhaseOf(board) == Phase.Roll ? [DiceCell] : [];
        return Choices(board, player).Where(c => c.From == from).Select(c => c.To).ToList(); // a coded choice: fine, buy, rent…
    }

    /// <summary>Every move open to <paramref name="player"/> but the dice's actual numbers: (from, to) pairs, with a roll as <see cref="RollFrom"/>.</summary>
    private static List<(int From, int To)> Choices(Board board, Player player)
    {
        var moves = new List<(int, int)>();
        int here = SpaceOf(board, player);
        int cash = Cash(board, player);
        switch (PhaseOf(board))
        {
            case Phase.Roll:
                moves.Add((RollFrom, DiceCell));
                if (InJail(board, player) && cash >= Fine) moves.Add((FineFrom, CellOf(Jail)));
                if (!InJail(board, player) && Notes(board, player) > 0 && cash >= NoteSize) moves.Add((RepayFrom, NotesCell(player)));
                break;
            case Phase.Buy:
                if (cash >= Track[here].Price) moves.Add((BuyFrom, CellOf(here)));
                moves.Add((RentFrom, CellOf(here)));
                break;
            case Phase.Luxury:
                if (cash >= LuxuryCost) moves.Add((LuxuryFrom, CellOf(here)));
                moves.Add((DeclineFrom, CellOf(here)));
                break;
        }
        return moves;
    }

    public static bool IsRoll(int from) => from >= RollFrom + 11 && from <= RollFrom + 66 && (from - RollFrom) % 10 is >= 1 and <= 6;

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!CanAct(board, player)) throw new InvalidOperationException("It isn't this player's turn.");
        var phase = PhaseOf(board);
        if (IsRoll(from))
        {
            if (phase != Phase.Roll) throw new InvalidOperationException("Not the time to roll.");
            Roll(board, player, (from - RollFrom) / 10, (from - RollFrom) % 10);
            return;
        }
        if (!Choices(board, player).Any(c => c.From == from)) throw new ArgumentOutOfRangeException(nameof(from), "Not a choice open now.");
        int here = SpaceOf(board, player);
        switch (from)
        {
            case FineFrom:
                Pay(board, player, Fine);
                Set(board, JailCell(player), player, 0);
                return; // still their turn: now they roll
            case RepayFrom:
                AddCash(board, player, -NoteSize);
                Set(board, NotesCell(player), player, Notes(board, player) - 1);
                return;
            case BuyFrom:
                Pay(board, player, Track[here].Price);
                SetHolder(board, here, player);
                break;
            case RentFrom:
                Pay(board, player, Track[here].Rent);
                break;
            case LuxuryFrom:
                Pay(board, player, LuxuryCost);
                Set(board, TicketsCell(player), player, Tickets(board, player) + 1);
                break;
            case DeclineFrom:
                break;
        }
        PassTurn(board, player);
    }

    private static void Roll(Board board, Player player, int d1, int d2)
    {
        board.MakeMove(DiceCell, player, PieceType.Hit);
        board.SetCount(DiceCell, d1 * 10 + d2);
        int jail = JailState(board, player);
        if (jail > 0)
        {
            if (d1 != d2)
            {
                if (jail < JailTries) { Set(board, JailCell(player), player, jail + 1); PassTurn(board, player); return; }
                Pay(board, player, Fine); // the third try: pay the fine and go
            }
            Set(board, JailCell(player), player, 0);
        }

        int start = SpaceOf(board, player), total = d1 + d2;
        int end = (start + total) % Spaces;
        Place(board, player, start, end);
        if (start + total >= Spaces)
        {
            // Mother Earth: wages, interest on any notes, and a round done.
            AddCash(board, player, Wages);
            if (Notes(board, player) > 0) Pay(board, player, NoteInterest * Notes(board, player), toTreasury: false);
            Set(board, RoundsCell(player), player, Rounds(board, player) + 1);
            if (Finished(board, player))
            {
                Place(board, player, SpaceOf(board, player), Start);
                PassTurn(board, player);
                return;
            }
        }
        if (SpaceOf(board, player) != end || Land(board, player, end)) PassTurn(board, player); // the interest can send you to the poorhouse
    }

    /// <summary>What the space does. Returns false if the player now has a choice to make.</summary>
    private static bool Land(Board board, Player player, int space)
    {
        var at = Track[space];
        var holder = Holder(board, space);
        switch (at.Kind)
        {
            case Kind.Lot when holder == Player.None:
                SetTurn(board, player, Phase.Buy);
                return false;
            case Kind.Lot when holder != player:
                Pay(board, player, at.Rent, holder);
                break;
            case Kind.Necessity:
                Pay(board, player, Necessity);
                break;
            case Kind.Railroad:
                Pay(board, player, Fare);
                break;
            case Kind.Franchise when holder == Player.None:
                SetHolder(board, space, player);
                break;
            case Kind.Franchise when holder != player:
                Pay(board, player, FranchiseFee, holder);
                break;
            case Kind.Luxury:
                SetTurn(board, player, Phase.Luxury);
                return false;
            case Kind.Legacy:
                AddCash(board, player, Legacy);
                break;
            case Kind.NoTrespassing:
                Place(board, player, space, Jail);
                Set(board, JailCell(player), player, 1);
                break;
        }
        return true;
    }

    /// <summary>The next player round the table who still has rounds to go takes the dice.</summary>
    private static void PassTurn(Board board, Player player)
    {
        int n = Players(board);
        var next = player;
        for (int tried = 0; tried < n; tried++)
        {
            next = next.Next(n);
            if (!Finished(board, next)) { SetTurn(board, next, Phase.Roll); return; }
        }
        board.UndoMove(TurnCell); // everyone has finished
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board) || !InGame(board, maximizer)) return 0;
        int best = PlayerTurns.InPlay(Players(board)).Where(p => p != maximizer).Select(p => Worth(board, p)).DefaultIfEmpty(0).Max();
        return Worth(board, maximizer) - best;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer play ───────────────────────────────────────────────

    public static int Encode(int from, int to) => (from + 1) * 10000 + to;

    private int RollCode() => RollFrom + _random.Next(1, 7) * 10 + _random.Next(1, 7);

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!CanAct(board, player)) return null;
        var choices = Choices(board, player);
        if (difficulty == Difficulty.Easy)
        {
            var (f, t) = choices[_random.Next(choices.Count)];
            return Encode(f == RollFrom ? RollCode() : f, t);
        }

        int cash = Cash(board, player);
        bool hard = difficulty == Difficulty.Hard;
        int reserve = hard ? 30 : 70;
        bool Has(int code) => choices.Any(c => c.From == code);
        int To(int code) => choices.First(c => c.From == code).To;

        switch (PhaseOf(board))
        {
            case Phase.Buy:
                // A lot counts its full price at the end and earns rent meanwhile, so buy whenever it leaves a cushion.
                int price = Track[SpaceOf(board, player)].Price;
                return Encode(Has(BuyFrom) && cash - price >= reserve ? BuyFrom : RentFrom, CellOf(SpaceOf(board, player)));
            case Phase.Luxury:
                // A ticket is $10 of profit at the end; Medium sometimes passes it up.
                bool take = Has(LuxuryFrom) && cash - LuxuryCost >= reserve && (hard || _random.Next(3) > 0);
                return Encode(take ? LuxuryFrom : DeclineFrom, CellOf(SpaceOf(board, player)));
            default:
                // Notes cost $5 a round: repay them when there's plenty in hand.
                if (hard && Has(RepayFrom) && cash >= NoteSize + 120) return Encode(RepayFrom, To(RepayFrom));
                // In jail no rent is paid, so roll for doubles rather than pay the fine (Medium pays when rich).
                if (!hard && Has(FineFrom) && cash >= 400) return Encode(FineFrom, To(FineFrom));
                return Encode(RollCode(), DiceCell);
        }
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!CanAct(board, player)) return [];
        int here = SpaceOf(board, player);
        var space = Track[here];
        var actions = new List<GameAction>();
        foreach (var (from, to) in Choices(board, player))
        {
            actions.Add(from switch
            {
                RollFrom => new GameAction(InJail(board, player) ? "🎲 Roll for a double" : "🎲 Roll", RollCode(), DiceCell, Primary: true, Cell: CellOf(here)),
                FineFrom => new GameAction($"💵 Pay the ${Fine} fine", from, to),
                RepayFrom => new GameAction($"🏦 Repay a ${NoteSize} note", from, to),
                BuyFrom => new GameAction($"🏠 Buy {space.Name} for ${space.Price}", from, to, Primary: true, Cell: to),
                RentFrom => new GameAction($"Rent it for ${space.Rent}", from, to),
                LuxuryFrom => new GameAction($"💎 Buy a luxury for ${LuxuryCost}", from, to, Primary: true, Cell: to),
                _ => new GameAction("No thanks", from, to),
            });
        }
        return actions;
    }

    // ── Prompts and notation ────────────────────────────────────────

    public static string Money(int amount) => $"${amount}";

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!CanAct(board, toMove)) return null;
        int here = SpaceOf(board, toMove);
        var space = Track[here];
        string purse = $"You have {Money(Cash(board, toMove))}" + (Notes(board, toMove) > 0 ? $" and owe {Notes(board, toMove)} {(Notes(board, toMove) == 1 ? "note" : "notes")}" : "")
            + $"; round {Math.Min(Rounds(board, toMove) + 1, RoundsToPlay(board))} of {RoundsToPlay(board)}.";
        return PhaseOf(board) switch
        {
            Phase.Buy => $"{space.Name} is free: buy it for {Money(space.Price)}, or rent it for {Money(space.Rent)}. {purse}",
            Phase.Luxury => $"A luxury: {Money(LuxuryCost)} for a ticket worth {Money(LuxuryWorth)} at the end. {purse}",
            _ when InJail(board, toMove) => $"In jail: roll a double to get out, or pay the {Money(Fine)} fine (try {JailState(board, toMove)} of {JailTries}). {purse}",
            _ => $"Roll the dice. {purse}",
        };
    }

    private static string Name(Player p) => p switch { Player.X => "X", Player.O => "O", _ => $"player {(int)p}" };

    /// <summary>"Rolled 3+4: Lot 6, paid O $6 rent", "Bought Lot 6 for $60", "Rented Lot 2 for $2", "Paid the $50 fine".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        int here = SpaceOf(before, mover);
        var space = Track[here];
        switch (from)
        {
            case FineFrom: return $"Paid the {Money(Fine)} fine";
            case RepayFrom: return $"Repaid a {Money(NoteSize)} note";
            case BuyFrom: return $"Bought {space.Name} for {Money(space.Price)}";
            case RentFrom: return $"Rented {space.Name} for {Money(space.Rent)}";
            case LuxuryFrom: return $"Bought a luxury ticket";
            case DeclineFrom: return "Passed up the luxury";
        }
        if (!IsRoll(from)) return null;
        int d1 = (from - RollFrom) / 10, d2 = (from - RollFrom) % 10;
        string text = $"Rolled {d1}+{d2}";
        if (InJail(before, mover) && d1 != d2 && InJail(after, mover)) return text + ": still in jail";
        if (InJail(before, mover)) text += d1 == d2 ? ", out of jail" : ", paid the fine";
        int landed = (here + d1 + d2) % Spaces;
        int end = SpaceOf(after, mover);
        text += $": {Track[landed].Name}";
        if (Rounds(after, mover) > Rounds(before, mover)) text += Finished(after, mover) ? " (wages, finished)" : " (wages)";
        var at = Track[landed];
        var holder = Holder(before, landed);
        if (at.Kind == Kind.Lot && holder != Player.None && holder != mover) text += $", paid {Name(holder)} {Money(at.Rent)} rent";
        else if (at.Kind == Kind.Franchise && holder == Player.None) text += ", took the charter";
        else if (at.Kind == Kind.Franchise && holder != mover) text += $", paid {Name(holder)} {Money(FranchiseFee)}";
        else if (at.Kind is Kind.Necessity) text += $", paid {Money(Necessity)}";
        else if (at.Kind is Kind.Railroad) text += $", paid the {Money(Fare)} fare";
        else if (at.Kind is Kind.Legacy) text += $", {Money(Legacy)} legacy";
        else if (at.Kind is Kind.Jail) text += ", just visiting";
        else if (at.Kind is Kind.NoTrespassing) text += ", to jail";
        if (Notes(after, mover) > Notes(before, mover)) text += $", borrowed {Money(NoteSize * (Notes(after, mover) - Notes(before, mover)))}";
        if (end == Park && landed != Park && at.Kind != Kind.NoTrespassing && !Finished(after, mover)) text += ", to the poorhouse";
        return text;
    }
}
