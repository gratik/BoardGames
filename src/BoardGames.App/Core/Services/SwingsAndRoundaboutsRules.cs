using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Swings and Roundabouts: the app's own road-of-life game, in the family of Milton Bradley's games of 1860 and
/// 1960, with its own name, road, jobs, cards and sums. Two to six cars drive from leaving school to retirement:
/// <list type="bullet">
/// <item>Spin 1 to 10 and drive that far. Passing or landing on a pay day pays your salary, plus a partner's wage,
/// less rent and £5k interest on each loan. Signposts (the coloured stops) always stop you: decide, then spin again.</item>
/// <item>University is the longer road and costs two loans, but leads to the better-paid jobs. A job is held by one player at a time.</item>
/// <item>Settle down (a wedding to pay for, then a second wage) or stay footloose (every spin goes one space further).</item>
/// <item>Rent, or buy a home that sells for more at the end; then insure against mishaps, or not.</item>
/// <item>The family way or the fast lane; the sensible road or the scenic route.</item>
/// <item>Short of money, you borrow in £50k loans, repaid before any spin or at the end.</item>
/// <item>The first cars home get a bonus. At the end you may have one last flutter: £100k, double or nothing.</item>
/// <item>When everyone has retired, the best off wins: cash, the home's price, £40k a child, less the loans.</item>
/// </list>
/// Money is counted in thousands of pounds.
///
/// Board cells: a 14×14 grid. Cells 0–97 are the spaces (<see cref="Track"/>), their count a bitmask of the cars
/// there. Row 7 keeps the turn, the spinner, the offers and the cards used; rows 8–13 are a player each (<see cref="Col"/>).
/// All chance is in the move: a spin is <c>from = <see cref="SpinFrom"/> + 1000·(number − 1) + r</c>, where r (0–999)
/// settles whatever the landing draws (a card, two jobs, a share's number).
/// </summary>
public sealed class SwingsAndRoundaboutsRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.SwingsAndRoundabouts;

    public const int Size = 14, Spaces = 98, TrackRows = 7;
    public const int StartCash = 20, LoanSize = 50, LoanInterest = 5, StudentLoans = 2, Raise = 10, Rent = 5,
        Wedding = 100, Gift = 10, PartnerWage = 10, Insurance = 20, SharePrice = 40, ShareWin = 15, ChildWorth = 40, Flutter = 100;
    /// <summary>What the first, second and third cars home are given.</summary>
    public static readonly int[] HomeFirst = [60, 40, 20];
    public static readonly int[] PlayerCounts = [2, 3, 4, 5, 6];

    public const int SpinFrom = 100_000, UniFrom = 120_000, WorkFrom = 121_000, JobFrom = 122_000, KeepFrom = 122_002, SettleFrom = 122_010, FootlooseFrom = 122_011,
        HomeFrom = 122_020, InsureFrom = 122_030, UninsuredFrom = 122_031, FamilyFrom = 122_040, FastFrom = 122_041, SensibleFrom = 122_042, ScenicFrom = 122_043,
        ShareFrom = 122_050, NoShareFrom = 122_051, RepayFrom = 122_060, QuietFrom = 122_070, FlutterFrom = 123_000;
    private const int Seeds = 1000;

    public enum Phase { Start, Spin, Job, Love, Home, Insure, Crossroads, Midlife, Share, Retire }

    public enum Kind { Start, Graduation, Love, Home, Crossroads, Midlife, Finish, PayDay, Cash, Baby, Twins, Card, Raise, Job, Share, School, Tax }

    /// <summary>A space on the road: what it does, its picture, what it says, and the money it gives or takes.</summary>
    public readonly record struct Space(Kind Kind, string Icon, string Text, int Amount = 0);

    public readonly record struct Job(string Name, string Icon, int Salary, bool Graduate);
    public readonly record struct Home(string Name, string Icon, int Price, int Worth, int Repairs);

    public enum Effect { Cash, Insured, Repairs, PerChild, FromEach, FromRichest, Raise, Redundant, Baby }
    public readonly record struct Card(string Text, Effect Effect, int Amount = 0);

    // ── The road ────────────────────────────────────────────────────

    public const int University = 1, FirstJob = 12, Joined = 19, FamilyWay = 45, FastLane = 56, Rejoined = 65, SensibleRoad = 76, ScenicRoute = 84, HomeStraight = 92, Finish = 97;

    private static Space Pay(string text = "Pay day") => new(Kind.PayDay, "💷", text);
    private static Space Cash(string icon, int amount, string text) => new(Kind.Cash, icon, text, amount);
    private static readonly Space Draw = new(Kind.Card, "🎠", "Swings and roundabouts: draw a card");

    /// <summary>The road from leaving school to retirement. The board's pictures (ROAD in boards.js) follow the same order; a test keeps them in step.</summary>
    public static readonly IReadOnlyList<Space> Track =
    [
        new(Kind.Start, "🎒", "Leaving school: university, or straight to work?"),
        // University
        Cash("🎉", -30, "Freshers' week. Nobody remembers it, but it was expensive"),
        Draw,
        Cash("📚", -5, "You buy every book on the list and open none"),
        Cash("🍺", 10, "Bar job. You are paid mostly in crisps, but not only"),
        Cash("🚧", -10, "Fined for the traffic cone in your bedroom"),
        Draw,
        Cash("🏅", 10, "You win the essay prize. The other entry was late"),
        Cash("☕", -10, "Tea meets laptop. Tea wins"),
        Cash("📝", 10, "You sell your lecture notes to someone more hopeful"),
        Draw,
        new(Kind.Graduation, "🎓", "Graduation: a hat, a handshake and two job offers"),
        // Straight to work
        Cash("👔", -5, "You buy a suit. It fits somebody"),
        Pay("Pay day, your first"),
        Draw,
        Cash("⭐", 10, "Employee of the week. You were the only one in"),
        Cash("📧", -10, "You reply to all. Cakes for the whole office"),
        Pay(),
        Draw,
        // Together
        Pay(),
        Cash("📦", -20, "A flat of your own: the deposit, and a man to look at the boiler"),
        Draw,
        new(Kind.Raise, "📈", "You ask for a rise and, to general surprise, get one"),
        Cash("🏋️", -10, "Gym membership. You go once, for the café"),
        new(Kind.Share, "🍀", "A man in the pub has a tip"),
        Pay(),
        Draw,
        Cash("🎤", 15, "You win the karaoke. The judges were asleep"),
        new(Kind.Love, "💍", "Love: settle down, or stay footloose?"),
        Cash("🌧️", -10, "A romantic weekend in Skegness. It rains sideways"),
        Pay(),
        Draw,
        Cash("🪑", -15, "Flat-pack wardrobe. Four screws left over, and one door"),
        new(Kind.Job, "📰", "The jobs page: stay put, or try something new?"),
        Cash("🎟️", 20, "Your raffle ticket wins the hamper, and the hamper is mostly gin"),
        Draw,
        Pay(),
        new(Kind.Home, "🏠", "A place to live: rent, or buy?"),
        Cash("🛋️", -10, "The sofa will not go round the stairs. You buy a smaller sofa"),
        Draw,
        new(Kind.Baby, "👶", "A baby! It looks like your uncle Ken"),
        Pay(),
        Cash("🫖", 20, "Car boot sale: that ugly teapot was worth something"),
        new(Kind.Tax, "🧾", "The tax office writes. It is not a birthday card"),
        new(Kind.Crossroads, "🔀", "Crossroads: the family way, or the fast lane?"),
        // The family way
        new(Kind.Baby, "👶", "A baby! It has your eyes and everyone else's sleep"),
        Cash("🎨", -10, "A mural appears on the living room wall. It is of you"),
        new(Kind.Baby, "👶", "A baby! You are running out of names you both like"),
        Pay(),
        new(Kind.Twins, "👯", "Twins! You bought one of everything"),
        Draw,
        new(Kind.School, "🚌", "School trip to a sewage works", -5),
        new(Kind.Baby, "👶", "A baby! The midwife knows you by name"),
        Pay(),
        Cash("🍰", 20, "Your lemon drizzle wins the village fête. There is a feud now"),
        Draw,
        // The fast lane
        new(Kind.Raise, "📈", "Promoted. You now have a chair that goes up and down"),
        Draw,
        Pay(),
        Cash("🥂", -20, "Drinks with clients. They were not clients"),
        new(Kind.Raise, "📈", "Promoted again. You may now ignore emails"),
        new(Kind.Job, "📞", "A headhunter calls: stay put, or move on?"),
        Pay(),
        Cash("💼", 30, "A bonus, for reasons nobody can explain"),
        Draw,
        // Together again
        Pay(),
        Draw,
        new(Kind.School, "🎻", "Violin lessons. Everybody pays", -10),
        new(Kind.Share, "🍀", "The man from the pub is back, with another tip"),
        Cash("🚿", -20, "A new bathroom. The old one was fine"),
        new(Kind.Raise, "📈", "Long service: a rise, and a clock"),
        Pay(),
        Cash("🐎", 25, "Your horse comes in. It was going that way anyway"),
        Draw,
        new(Kind.Tax, "🧾", "The tax office again. They have found the teapot"),
        new(Kind.Midlife, "🏍️", "Midlife: the sensible road, or the scenic route?"),
        // The sensible road
        Cash("🧦", 10, "You cancel the subscriptions you had forgotten"),
        Cash("🌱", -5, "You take up gardening. The slugs are delighted"),
        Pay(),
        Cash("🫙", 10, "You sell chutney. People are polite about it"),
        Draw,
        Cash("🏦", 15, "Your savings account pays interest. You tell everyone"),
        Cash("🥾", -5, "Sensible shoes"),
        Pay(),
        // The scenic route
        Cash("🏍️", -60, "A motorbike. You have had it out twice"),
        Cash("🎸", 70, "Your band reforms, and one song is used to sell gravy"),
        Pay(),
        Cash("🪂", -40, "Sponsored skydive. You were the sponsor"),
        Pay(),
        Cash("📖", 60, "Your memoir sells. Most of it is even true"),
        Cash("🦙", -50, "A llama farm. The llamas have views"),
        Cash("🎬", 60, "Your llama is in a film"),
        // The home straight
        Draw,
        Pay(),
        Cash("🚢", -20, "A cruise. You see eleven ports and one buffet"),
        Cash("🖼️", 25, "The picture in the hall is by somebody"),
        new(Kind.Tax, "🧾", "The tax office, one last time, for old times' sake"),
        new(Kind.Finish, "🏖️", "Retirement! The kettle is on"),
    ];

    public static readonly IReadOnlyList<Job> Jobs =
    [
        new("Dog groomer", "🐩", 45, false),
        new("Lighthouse keeper", "🗼", 45, false),
        new("Postie", "📮", 45, false),
        new("Bus driver", "🚌", 45, false),
        new("Fish fryer", "🍟", 50, false),
        new("Stand-up comic", "🎙️", 50, false),
        new("Tree surgeon", "🌳", 55, false),
        new("Plumber", "🔧", 60, false),
        new("Museum curator", "🏺", 55, true),
        new("Teacher", "🍎", 55, true),
        new("Astronomer", "🔭", 60, true),
        new("Vet", "🐈", 65, true),
        new("Architect", "📐", 70, true),
        new("Dentist", "🦷", 75, true),
        new("Barrister", "⚖️", 80, true),
        new("Brain surgeon", "🧠", 85, true),
    ];

    /// <summary>The homes to choose from; 0 is renting.</summary>
    public static readonly IReadOnlyList<Home> Homes =
    [
        new("Rented flat", "🔑", 0, 0, 0),
        new("Narrowboat", "🛶", 60, 75, 1),
        new("Terraced house", "🏠", 140, 160, 2),
        new("Country pile", "🏰", 260, 290, 4),
    ];

    /// <summary>The cards of the swings and roundabouts spaces. Each is drawn once before any comes round again.</summary>
    public static readonly IReadOnlyList<Card> Cards =
    [
        new("You find a tenner in an old coat. And another nine hundred and ninety-nine", Effect.Cash, 10),
        new("Your marrow wins Best in Show", Effect.Cash, 15),
        new("Great-aunt Maud leaves you her savings, and her parrot", Effect.Cash, 40),
        new("You come second in a beauty contest. There were two of you, but the prize was good", Effect.Cash, 10),
        new("Your home-made jam is discovered by a posh shop", Effect.Cash, 25),
        new("You invent a teapot that does not dribble", Effect.Cash, 50),
        new("Premium Bonds: your number comes up at last", Effect.Cash, 30),
        new("You are on a quiz show, and the last question is about your own street", Effect.Cash, 35),
        new("The bank makes an error in your favour and is too embarrassed to say", Effect.Cash, 20),
        new("You sell the shed. The buyer thinks it is a studio flat", Effect.Cash, 30),
        new("The cat needs an operation. The cat is not grateful", Effect.Cash, -15),
        new("You lend your brother-in-law money for a sure thing", Effect.Cash, -20),
        new("Parking fine. The sign was behind a tree, behind a bus", Effect.Cash, -10),
        new("You bid at an auction by scratching your nose. You own a stuffed bear", Effect.Cash, -20),
        new("You take up golf. Golf does not take to you", Effect.Cash, -15),
        new("Your phone goes swimming", Effect.Cash, -10),
        new("You order one paperclip and accidentally subscribe to paperclips", Effect.Cash, -10),
        new("The dentist looks in your mouth and smiles", Effect.Cash, -15),
        new("The roof leaks, but only on you", Effect.Repairs, -15),
        new("Squirrels in the loft have started a family", Effect.Repairs, -10),
        new("The boiler dies on the coldest day of the year, as boilers do", Effect.Repairs, -15),
        new("The garden wall moves in with next door", Effect.Repairs, -10),
        new("You reverse into a tree that was not there yesterday", Effect.Insured, -30),
        new("A seagull flies off with your wallet", Effect.Insured, -20),
        new("You leave the bath running and go on holiday", Effect.Insured, -40),
        new("Your suitcase goes to Peru. You go to Paignton", Effect.Insured, -20),
        new("School shoes, all round. They will fit until Thursday", Effect.PerChild, -5),
        new("Child benefit arrives, years of it at once", Effect.PerChild, 10),
        new("It is your birthday, and everybody remembers", Effect.FromEach, 10),
        new("You organise the office sweepstake, and win it", Effect.FromEach, 5),
        new("You sell a rival your old car. It gets them home, nearly", Effect.FromRichest, 25),
        new("A judge agrees that it was your parking space", Effect.FromRichest, 20),
        new("Your boss calls you by the right name, and gives you a rise", Effect.Raise),
        new("You fix the photocopier. A rise, at once", Effect.Raise),
        new("Your firm is 'restructured', and you are the structure. Find another job", Effect.Redundant),
        new("A surprise: a baby! Nobody is more surprised than you", Effect.Baby),
    ];

    // ── Cells ───────────────────────────────────────────────────────

    /// <summary>What each column of a player's row keeps.</summary>
    public enum Col { Car, Cash, Loans, Job, Raises, Heart, Home, Insured, Children, Share, Place, Event, Change, Road }

    public const int TurnCell = 98, SpinnerCell = 99, OfferCell = 100, UsedLowCell = 101, UsedHighCell = 102, PaidCell = 106;
    public static int CellFor(Player p, Col col) => (8 + Seat(p)) * Size + (int)col;
    private static int Seat(Player p) => (int)p - 1;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    private static int Players(Board board) => Math.Clamp(board.Players, 2, 6);
    private static IReadOnlyList<Player> All(Board board) => PlayerTurns.InPlay(Players(board));
    private static int Get(Board board, Player p, Col col) => board.GetCount(CellFor(p, col));
    private static void Set(Board board, Player p, Col col, int value) => board.SetCount(CellFor(p, col), value);

    public static int SpaceOf(Board board, Player p) => Get(board, p, Col.Car);
    public static int Purse(Board board, Player p) => Get(board, p, Col.Cash);
    public static int Loans(Board board, Player p) => Get(board, p, Col.Loans);
    public static Job? JobOf(Board board, Player p) => Get(board, p, Col.Job) is > 0 and var j ? Jobs[j - 1] : null;
    public static bool HasPartner(Board board, Player p) => Get(board, p, Col.Heart) == 1;
    public static bool IsFootloose(Board board, Player p) => Get(board, p, Col.Heart) == 2;
    /// <summary>The home chosen, or null before the choice.</summary>
    public static Home? HomeOf(Board board, Player p) => Get(board, p, Col.Home) is > 0 and var h ? Homes[h - 1] : null;
    public static bool IsInsured(Board board, Player p) => Get(board, p, Col.Insured) == 1;
    public static int Children(Board board, Player p) => Get(board, p, Col.Children);
    /// <summary>The spinner number this player holds a share in, or 0.</summary>
    public static int ShareOf(Board board, Player p) => Get(board, p, Col.Share);
    /// <summary>1 for the first car home, and so on; 0 while still on the road.</summary>
    public static int Place(Board board, Player p) => Get(board, p, Col.Place);
    public static bool Retired(Board board, Player p) => Place(board, p) > 0 && !(ToAct(board) == p && PhaseOf(board) == Phase.Retire);

    public static Player ToAct(Board board) => board[TurnCell];
    public static Phase PhaseOf(Board board) => (Phase)board.GetCount(TurnCell);
    /// <summary>The number the spinner shows, or 0 before the first spin.</summary>
    public static int Spinner(Board board) => board.GetCount(SpinnerCell);
    /// <summary>The two jobs on offer, as indexes into <see cref="Jobs"/>.</summary>
    public static (int First, int Second) Offer(Board board) => (board.GetCount(OfferCell) / 100 - 1, board.GetCount(OfferCell) % 100 - 1);

    public static int Salary(Board board, Player p) => JobOf(board, p) is { } job ? job.Salary + Raise * Get(board, p, Col.Raises) : 0;

    /// <summary>What a pay day brings now: salary and a partner's wage, less rent and interest (it can be less than nothing).</summary>
    public static int PayDay(Board board, Player p) =>
        Salary(board, p) + (HasPartner(board, p) ? PartnerWage : 0) - (Get(board, p, Col.Home) == 1 ? Rent : 0) - LoanInterest * Loans(board, p);

    /// <summary>What a player is worth: cash, the home's price, £40k a child, less the loans.</summary>
    public static int Worth(Board board, Player p) =>
        Purse(board, p) + (HomeOf(board, p)?.Worth ?? 0) + ChildWorth * Children(board, p) - LoanSize * Loans(board, p);

    public static IReadOnlyList<Player> CarsOn(Board board, int space) => All(board).Where(p => (board.GetCount(space) >> Seat(p) & 1) == 1).ToList();

    private static void SetTurn(Board board, Player p, Phase phase)
    {
        board.MakeMove(TurnCell, p, PieceType.Mark);
        board.SetCount(TurnCell, (int)phase);
    }

    private static void MoveCar(Board board, Player p, int to)
    {
        int from = SpaceOf(board, p), bit = 1 << Seat(p);
        SetMask(board, from, board.GetCount(from) & ~bit);
        SetMask(board, to, board.GetCount(to) | bit);
        Set(board, p, Col.Car, to);
    }

    private static void SetMask(Board board, int space, int mask)
    {
        if (mask == 0) { board.UndoMove(space); return; }
        board.MakeMove(space, Player.None, PieceType.Mark);
        board.SetCount(space, mask);
    }

    // ── Money ───────────────────────────────────────────────────────

    /// <summary>Adds to a purse, or takes from it, borrowing £50k at a time when it runs short.</summary>
    private static void Add(Board board, Player p, int amount)
    {
        int cash = Purse(board, p) + amount, loans = Loans(board, p);
        while (cash < 0) { cash += LoanSize; loans++; }
        Set(board, p, Col.Cash, cash);
        Set(board, p, Col.Loans, loans);
    }

    /// <summary>What a mishap really costs: nothing if insured, and by the size of the home for repairs.</summary>
    private static int CardAmount(Board board, Player p, Card card) => card.Effect switch
    {
        Effect.Cash => card.Amount,
        Effect.Insured => IsInsured(board, p) ? 0 : card.Amount,
        Effect.Repairs => IsInsured(board, p) ? 0 : card.Amount * (HomeOf(board, p)?.Repairs ?? 0),
        Effect.PerChild => card.Amount * Children(board, p),
        Effect.FromEach => card.Amount * (Players(board) - 1),
        Effect.FromRichest => card.Amount,
        _ => 0,
    };

    private static int TaxDue(Board board, Player p) => Salary(board, p) / 10 * 5; // half a pay day, in fives

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (var p in All(board))
        {
            foreach (var col in Enum.GetValues<Col>())
            {
                board.MakeMove(CellFor(p, col), p, col == Col.Car ? PieceType.Pawn : PieceType.Mark);
                Set(board, p, col, 0);
            }
            Set(board, p, Col.Cash, StartCash);
            board.SetCount(PaidCell + Seat(p), 0);
        }
        SetMask(board, 0, (1 << Players(board)) - 1);
        board.MakeMove(SpinnerCell, Player.None, PieceType.Hit);
        board.SetCount(SpinnerCell, 0);
        SetTurn(board, Player.X, Phase.Start);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        var players = All(board);
        if (!players.All(p => Retired(board, p))) return GameResult.InProgress;
        int best = players.Max(p => Worth(board, p));
        var top = players.Where(p => Worth(board, p) == best).ToList();
        return top.Count == 1 ? top[0].WinFor() : GameResult.Draw;
    }

    private static bool CanAct(Board board, Player p) =>
        IsValidBoard(board) && p != Player.None && (int)p <= Players(board) && ToAct(board) == p && !Retired(board, p);

    /// <summary>A click on your space spins. The other choices have only their buttons, so there are just their codes.</summary>
    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        !CanAct(board, player) ? [] : Choices(board, player) is var open && open.Contains(SpinFrom) ? [-1] : open;

    /// <summary>The cell a click can act on is your own space; every coded choice goes to the turn cell.</summary>
    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!CanAct(board, player)) return [];
        if (from == -1) return Choices(board, player).Contains(SpinFrom) ? [SpaceOf(board, player)] : [];
        return IsOpen(board, player, from) ? [TurnCell] : [];
    }

    public static bool IsSpin(int from) => from >= SpinFrom && from < SpinFrom + 10 * Seeds;
    private static int SpinOf(int from) => (from - SpinFrom) / Seeds + 1;
    private static bool IsFlutter(int from) => from > FlutterFrom && from <= FlutterFrom + 10;
    private static bool IsWork(int from) => from >= WorkFrom && from < WorkFrom + Seeds;

    private static bool IsOpen(Board board, Player player, int from)
    {
        var choices = Choices(board, player);
        return IsSpin(from) ? choices.Contains(SpinFrom) : IsWork(from) ? choices.Contains(WorkFrom) : IsFlutter(from) ? choices.Contains(FlutterFrom)
            : from != FlutterFrom && choices.Contains(from);
    }

    /// <summary>Every choice open now, with a move that holds chance (a spin, the first job, the flutter) as its base code.</summary>
    private static List<int> Choices(Board board, Player player)
    {
        switch (PhaseOf(board))
        {
            case Phase.Start: return [UniFrom, WorkFrom];
            case Phase.Job: return JobOf(board, player) is null || Track[SpaceOf(board, player)].Kind == Kind.Card ? [JobFrom, JobFrom + 1] : [JobFrom, JobFrom + 1, KeepFrom];
            case Phase.Love: return [SettleFrom, FootlooseFrom];
            case Phase.Home: return [HomeFrom, HomeFrom + 1, HomeFrom + 2, HomeFrom + 3];
            case Phase.Insure: return [InsureFrom, UninsuredFrom];
            case Phase.Crossroads: return [FamilyFrom, FastFrom];
            case Phase.Midlife: return [SensibleFrom, ScenicFrom];
            case Phase.Share: return [ShareFrom, NoShareFrom];
            case Phase.Retire: return Purse(board, player) >= Flutter ? [QuietFrom, FlutterFrom] : [QuietFrom];
            default: return Loans(board, player) > 0 && Purse(board, player) >= LoanSize ? [SpinFrom, RepayFrom] : [SpinFrom];
        }
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!CanAct(board, player)) throw new InvalidOperationException("It isn't this player's turn.");
        if (!IsOpen(board, player, from)) throw new ArgumentOutOfRangeException(nameof(from), "Not a choice open now.");
        if (IsSpin(from)) { Spin(board, player, SpinOf(from), (from - SpinFrom) % Seeds); return; }

        int before = Purse(board, player);
        if (from != RepayFrom) board.SetCount(PaidCell + Seat(player), 0);
        switch (from)
        {
            case RepayFrom:
                Set(board, player, Col.Cash, before - LoanSize);
                Set(board, player, Col.Loans, Loans(board, player) - 1);
                return; // still to spin
            case UniFrom:
                Set(board, player, Col.Loans, StudentLoans);
                Set(board, player, Col.Road, 0);
                break;
            case FamilyFrom or SensibleFrom:
                Set(board, player, Col.Road, 0);
                break;
            case FastFrom or ScenicFrom:
                Set(board, player, Col.Road, 1);
                break;
            case SettleFrom:
                Set(board, player, Col.Heart, 1);
                Add(board, player, -Wedding);
                foreach (var guest in All(board).Where(p => p != player)) Add(board, guest, -Gift);
                Add(board, player, Gift * (Players(board) - 1));
                break;
            case FootlooseFrom:
                Set(board, player, Col.Heart, 2);
                break;
            case >= HomeFrom and < HomeFrom + 4:
                Set(board, player, Col.Home, from - HomeFrom + 1);
                Add(board, player, -Homes[from - HomeFrom].Price);
                Note(board, player, from, 0);
                SetTurn(board, player, Phase.Insure);
                return;
            case InsureFrom:
                Set(board, player, Col.Insured, 1);
                Add(board, player, -Insurance);
                break;
            case ShareFrom:
                Add(board, player, -SharePrice);
                Set(board, player, Col.Share, board.GetCount(OfferCell));
                break;
            case JobFrom or JobFrom + 1:
                var (first, second) = Offer(board);
                Set(board, player, Col.Job, (from == JobFrom ? first : second) + 1);
                Set(board, player, Col.Raises, 0);
                break;
            case QuietFrom or KeepFrom or UninsuredFrom or NoShareFrom:
                break;
            default:
                if (IsWork(from))
                {
                    Set(board, player, Col.Road, 1);
                    OfferJobs(board, player, from - WorkFrom, graduate: false);
                    Note(board, player, WorkFrom, 0);
                    return;
                }
                board.SetCount(SpinnerCell, from - FlutterFrom); // 6 to 10 doubles it
                Add(board, player, from - FlutterFrom > 5 ? Flutter : -Flutter);
                break;
        }
        Note(board, player, IsFlutter(from) ? FlutterFrom : from, 0);
        // A stop or a start: the same player drives on. A choice met on the way ends the turn.
        if (IsStop(SpaceOf(board, player)) && SpaceOf(board, player) != Finish) SetTurn(board, player, Phase.Spin);
        else PassTurn(board, player);
    }

    /// <summary>The spaces that always stop a car, whatever the spinner says.</summary>
    public static bool IsStop(int space) => Track[space].Kind is Kind.Start or Kind.Graduation or Kind.Love or Kind.Home or Kind.Crossroads or Kind.Midlife or Kind.Finish;

    /// <summary>The space after <paramref name="space"/>; <paramref name="road"/> picks the branch at a fork.</summary>
    public static int Next(int space, int road) => space switch
    {
        0 => road == 0 ? University : FirstJob,
        FirstJob - 1 => Joined,
        FamilyWay - 1 => road == 0 ? FamilyWay : FastLane,
        FastLane - 1 => Rejoined,
        SensibleRoad - 1 => road == 0 ? SensibleRoad : ScenicRoute,
        ScenicRoute - 1 => HomeStraight,
        >= Finish => Finish,
        _ => space + 1,
    };

    private static void Spin(Board board, Player player, int number, int seed)
    {
        board.MakeMove(SpinnerCell, player, PieceType.Hit);
        board.SetCount(SpinnerCell, number);
        foreach (var holder in All(board).Where(p => ShareOf(board, p) == number)) Add(board, holder, ShareWin);

        int at = SpaceOf(board, player), road = Get(board, player, Col.Road), paid = 0;
        for (int left = number + (IsFootloose(board, player) ? 1 : 0); left > 0; left--)
        {
            at = Next(at, road);
            if (Track[at].Kind == Kind.PayDay)
            {
                int pay = PayDay(board, player);
                Add(board, player, pay);
                paid += pay;
            }
            if (IsStop(at)) break;
        }
        MoveCar(board, player, at);
        board.SetCount(PaidCell + Seat(player), 10_000 + paid);
        Land(board, player, at, seed);
    }

    private static void Land(Board board, Player player, int at, int seed)
    {
        var space = Track[at];
        int change = 0;
        switch (space.Kind)
        {
            case Kind.Cash: change = space.Amount; break;
            case Kind.School: change = space.Amount * Children(board, player); break;
            case Kind.Tax: change = -TaxDue(board, player); break;
            case Kind.Baby: Set(board, player, Col.Children, Children(board, player) + 1); break;
            case Kind.Twins: Set(board, player, Col.Children, Children(board, player) + 2); break;
            case Kind.Raise: Set(board, player, Col.Raises, Get(board, player, Col.Raises) + 1); break;
            case Kind.Card: DrawCard(board, player, seed); return;
            case Kind.Job:
                Note(board, player, at, 0);
                OfferJobs(board, player, seed, JobOf(board, player)?.Graduate ?? false);
                return;
            case Kind.Graduation:
                Note(board, player, at, 0);
                OfferJobs(board, player, seed, graduate: true);
                return;
            case Kind.Share when ShareOf(board, player) == 0:
                Note(board, player, at, 0);
                board.SetCount(OfferCell, seed % 10 + 1);
                SetTurn(board, player, Phase.Share);
                return;
            case Kind.Love: Note(board, player, at, 0); SetTurn(board, player, Phase.Love); return;
            case Kind.Home: Note(board, player, at, 0); SetTurn(board, player, Phase.Home); return;
            case Kind.Crossroads: Note(board, player, at, 0); SetTurn(board, player, Phase.Crossroads); return;
            case Kind.Midlife: Note(board, player, at, 0); SetTurn(board, player, Phase.Midlife); return;
            case Kind.Finish:
                int place = All(board).Max(p => Place(board, p)) + 1;
                Set(board, player, Col.Place, place);
                change = place <= HomeFirst.Length && place < Players(board) ? HomeFirst[place - 1] : 0;
                Add(board, player, change);
                Note(board, player, at, change);
                if (Purse(board, player) >= Flutter) SetTurn(board, player, Phase.Retire);
                else PassTurn(board, player);
                return;
        }
        Add(board, player, change);
        Note(board, player, at, change);
        PassTurn(board, player);
    }

    private static void DrawCard(Board board, Player player, int seed)
    {
        // The cards not yet drawn, as two bitmasks; when all are gone they are shuffled again.
        long used = (uint)board.GetCount(UsedLowCell) | (long)(uint)board.GetCount(UsedHighCell) << 20;
        var left = Enumerable.Range(0, Cards.Count).Where(c => (used >> c & 1) == 0).ToList();
        if (left.Count == 0) { used = 0; left = Enumerable.Range(0, Cards.Count).ToList(); }
        int drawn = left[seed % left.Count];
        used |= 1L << drawn;
        board.SetCount(UsedLowCell, (int)(used & 0xFFFFF));
        board.SetCount(UsedHighCell, (int)(used >> 20));

        var card = Cards[drawn];
        int change = CardAmount(board, player, card);
        if (card.Effect == Effect.FromEach)
            foreach (var other in All(board).Where(p => p != player)) Add(board, other, -card.Amount);
        if (card.Effect == Effect.FromRichest)
            Add(board, All(board).Where(p => p != player).MaxBy(p => Worth(board, p)), -card.Amount);
        if (card.Effect == Effect.Raise) Set(board, player, Col.Raises, Get(board, player, Col.Raises) + 1);
        if (card.Effect == Effect.Baby) Set(board, player, Col.Children, Children(board, player) + 1);
        Add(board, player, change);
        Note(board, player, 1000 + drawn, change);
        // A student has no job to lose.
        if (card.Effect == Effect.Redundant && JobOf(board, player) is { } job) OfferJobs(board, player, seed, job.Graduate);
        else PassTurn(board, player);
    }

    /// <summary>Two different jobs nobody holds, from the graduates' or the others.</summary>
    private static void OfferJobs(Board board, Player player, int seed, bool graduate)
    {
        var taken = All(board).Select(p => Get(board, p, Col.Job) - 1).ToHashSet();
        var free = Enumerable.Range(0, Jobs.Count).Where(j => Jobs[j].Graduate == graduate && !taken.Contains(j)).ToList();
        int first = free[seed % free.Count];
        free.Remove(first);
        int second = free[seed / 10 % free.Count];
        board.SetCount(OfferCell, (first + 1) * 100 + second + 1);
        SetTurn(board, player, Phase.Job);
    }

    private static void PassTurn(Board board, Player player)
    {
        SetTurn(board, player, Phase.Spin); // so a car that has just retired counts as retired
        var next = player;
        for (int tried = 0; tried < Players(board); tried++)
        {
            next = next.Next(Players(board));
            if (Place(board, next) == 0) { SetTurn(board, next, SpaceOf(board, next) == 0 ? Phase.Start : Phase.Spin); return; }
        }
        board.UndoMove(TurnCell); // everyone is home
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board) || maximizer == Player.None || (int)maximizer > Players(board)) return 0;
        return Worth(board, maximizer) - All(board).Where(p => p != maximizer).Max(p => Worth(board, p));
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── What last happened to each player (for the panel under the board) ─

    /// <summary>Keeps what a player last did: a space (0–97), a card (1000 on) or a choice (its move code), and the money it moved.</summary>
    private static void Note(Board board, Player p, int what, int change)
    {
        Set(board, p, Col.Event, what + 1);
        Set(board, p, Col.Change, change + 10_000);
    }

    /// <summary>What last happened to a player: its picture and words, the money that came with it, and any pay on the way. Null before their first move.</summary>
    public static (string Icon, string Text, int Change, int Paid)? LastEvent(Board board, Player p)
    {
        int what = Get(board, p, Col.Event) - 1;
        if (what < 0) return null;
        int change = Get(board, p, Col.Change) - 10_000, paid = board.GetCount(PaidCell + Seat(p)) is > 0 and var n ? n - 10_000 : 0;
        if (what < Spaces) return (Track[what].Icon, Track[what].Text, change, paid);
        if (what < 1000 + Cards.Count) return ("🎠", CardText(board, p, Cards[what - 1000]), change, paid);
        return (ChoiceIcon(what), ChoiceDone(board, p, what), change, paid);
    }

    private static string CardText(Board board, Player p, Card card) => card.Text + (card.Effect switch
    {
        Effect.Insured or Effect.Repairs when IsInsured(board, p) => ". The insurance pays",
        Effect.Repairs when (HomeOf(board, p)?.Repairs ?? 0) == 0 => ". It isn't your house, so you tell the landlord",
        Effect.PerChild when Children(board, p) == 0 => ". You have no children, so nothing happens",
        Effect.Redundant when JobOf(board, p) is null => ". You have no job to lose",
        _ => "",
    });

    private static string ChoiceIcon(int from) => from switch
    {
        UniFrom => "🎓", WorkFrom => "🧰", SettleFrom => "💍", FootlooseFrom => "🎈", >= HomeFrom and < HomeFrom + 4 => Homes[from - HomeFrom].Icon,
        InsureFrom or UninsuredFrom => "☂️", FamilyFrom => "🍼", FastFrom => "🏎️", SensibleFrom => "🧦", ScenicFrom => "🏞️", ShareFrom or NoShareFrom => "🍀",
        QuietFrom => "🏖️", FlutterFrom => "🎰", _ => "💼",
    };

    private static string ChoiceDone(Board board, Player p, int from) => from switch
    {
        UniFrom => $"Off to university, with {Money(LoanSize * StudentLoans)} of loans",
        WorkFrom => "Straight to work",
        SettleFrom => "Settled down",
        FootlooseFrom => "Stayed footloose",
        HomeFrom => "Rents a flat",
        > HomeFrom and < HomeFrom + 4 => $"Bought a {Homes[from - HomeFrom].Name.ToLowerInvariant()}",
        InsureFrom => "Insured against almost everything",
        UninsuredFrom => "Didn't insure. What could go wrong?",
        FamilyFrom => "Took the family way",
        FastFrom => "Took the fast lane",
        SensibleFrom => "Took the sensible road",
        ScenicFrom => "Took the scenic route",
        ShareFrom => $"Bought a share in number {ShareOf(board, p)}",
        NoShareFrom => "Said no to the man in the pub",
        KeepFrom => "Stayed in the same job",
        QuietFrom => "Retired quietly",
        FlutterFrom => Spinner(board) > 5 ? $"One last flutter, and it came in: {Money(Flutter)}" : $"One last flutter, and it's gone: {Money(-Flutter)}",
        _ => JobOf(board, p) is { } job ? $"Took a job: {job.Name.ToLowerInvariant()}, {Money(job.Salary)}" : "Took a job",
    };

    // ── Computer play ───────────────────────────────────────────────

    private readonly Random _random;
    public SwingsAndRoundaboutsRules() : this(new Random()) { }
    public SwingsAndRoundaboutsRules(Random random) => _random = random;

    /// <summary>How many lives Hard imagines for each choice before it makes one.</summary>
    public int Lives { get; init; } = 120;

    private static int Encode(int from) => (from + 1) * 10000 + TurnCell;

    /// <summary>Fills in the chance in a choice's base code.</summary>
    private static int WithChance(int code, Random random) => code switch
    {
        SpinFrom => SpinFrom + random.Next(10 * Seeds),
        WorkFrom => WorkFrom + random.Next(Seeds),
        FlutterFrom => FlutterFrom + random.Next(1, 11),
        _ => code,
    };

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!CanAct(board, player)) return null;
        var choices = Choices(board, player);
        int code = choices.Count == 1 ? choices[0]
            : difficulty == Difficulty.Easy ? choices[_random.Next(choices.Count)]
            : difficulty == Difficulty.Medium || PhaseOf(board) == Phase.Spin ? Sensible(board, player, choices)
            : BestLife(board, player, choices);
        return Encode(WithChance(code, _random));
    }

    /// <summary>A plain rule of thumb for each choice: Medium's play, and how Hard imagines everyone going on.</summary>
    private static int Sensible(Board board, Player player, List<int> choices)
    {
        int cash = Purse(board, player);
        switch (PhaseOf(board))
        {
            case Phase.Start: return WorkFrom;
            case Phase.Job:
                var (first, second) = Offer(board);
                int better = Jobs[first].Salary >= Jobs[second].Salary ? JobFrom : JobFrom + 1;
                return choices.Contains(KeepFrom) && Salary(board, player) >= Math.Max(Jobs[first].Salary, Jobs[second].Salary) ? KeepFrom : better;
            case Phase.Love: return SettleFrom;
            case Phase.Home: return HomeFrom + (cash >= Homes[2].Price ? 2 : cash >= Homes[1].Price ? 1 : 0);
            case Phase.Insure: return InsureFrom;
            case Phase.Crossroads: return FamilyFrom;
            case Phase.Midlife: return SensibleFrom;
            case Phase.Share: return cash >= SharePrice ? ShareFrom : NoShareFrom;
            case Phase.Retire: return QuietFrom;
            default: return choices.Contains(RepayFrom) ? RepayFrom : SpinFrom;
        }
    }

    /// <summary>
    /// Hard's choice: play each one out many times to the end of everyone's road, and take the one that wins most.
    /// Every choice meets the same luck (the same seeds), so fewer lives are needed to tell them apart.
    /// </summary>
    private int BestLife(Board board, Player player, List<int> choices)
    {
        int seed = _random.Next();
        return choices.MaxBy(choice => Enumerable.Range(0, Lives).Sum(k => Live(board, player, choice, new Random(seed + k))));
    }

    /// <summary>One imagined life: 1 for a win, plus a little for finishing well ahead (it settles close calls).</summary>
    private double Live(Board board, Player player, int choice, Random random)
    {
        var b = board.Clone();
        ExecuteMove(b, WithChance(choice, random), TurnCell, player);
        while (ToAct(b) is not Player.None and var p) ExecuteMove(b, WithChance(Sensible(b, p, Choices(b, p)), random), TurnCell, p);
        int lead = HeuristicEvaluate(b, player);
        return (lead > 0 ? 1 : lead == 0 ? 0.5 : 0) + Math.Clamp(lead, -500, 500) / 2000.0;
    }

    // ── Buttons and prompts ─────────────────────────────────────────

    /// <summary>"£45,000", or "−£45,000".</summary>
    public static string Money(int thousands) => thousands == 0 ? "£0" : $"{(thousands < 0 ? "−" : "")}£{Math.Abs(thousands)},000";

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!CanAct(board, player)) return [];
        int here = SpaceOf(board, player);
        var (first, second) = PhaseOf(board) == Phase.Job ? Offer(board) : (0, 0);
        GameAction On(string label, int from, bool primary = false) => new(label, WithChance(from, _random), TurnCell, Primary: primary, Cell: primary ? here : null);
        string JobLabel(int j) => $"{Jobs[j].Icon} {Jobs[j].Name}, {Money(Jobs[j].Salary)}";
        return Choices(board, player).Select(from => from switch
        {
            SpinFrom => On("🎡 Spin", from, true),
            RepayFrom => On($"🏦 Repay a {Money(LoanSize)} loan", from),
            UniFrom => On($"🎓 University (borrow {Money(LoanSize * StudentLoans)})", from),
            WorkFrom => On("🧰 Straight to work", from),
            JobFrom => On(JobLabel(first), from),
            JobFrom + 1 => On(JobLabel(second), from),
            KeepFrom => On($"Stay a {JobOf(board, player)!.Value.Name.ToLowerInvariant()}, {Money(Salary(board, player))}", from),
            SettleFrom => On("💍 Settle down", from),
            FootlooseFrom => On("🎈 Stay footloose", from),
            HomeFrom => On($"🔑 Rent ({Money(Rent)} a pay day)", from),
            > HomeFrom and < HomeFrom + 4 => On($"{Homes[from - HomeFrom].Icon} {Homes[from - HomeFrom].Name}, {Money(Homes[from - HomeFrom].Price)}", from),
            InsureFrom => On($"☂️ Insure for {Money(Insurance)}", from),
            UninsuredFrom => On("Take your chances", from),
            FamilyFrom => On("🍼 The family way", from),
            FastFrom => On("🏎️ The fast lane", from),
            SensibleFrom => On("🧦 The sensible road", from),
            ScenicFrom => On("🏞️ The scenic route", from),
            ShareFrom => On($"🍀 Buy number {board.GetCount(OfferCell)} for {Money(SharePrice)}", from),
            NoShareFrom => On("No thanks", from),
            QuietFrom => On("🏖️ Retire quietly", from),
            _ => On($"🎰 One last flutter: {Money(Flutter)}", from),
        }).ToList();
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!CanAct(board, toMove)) return null;
        string purse = $"You have {Money(Purse(board, toMove))}" + (Loans(board, toMove) > 0 ? $" and owe {Money(LoanSize * Loans(board, toMove))}." : ".");
        return PhaseOf(board) switch
        {
            Phase.Start => $"School's out. University is the longer road and starts with {Money(LoanSize * StudentLoans)} of loans, but most of its jobs pay more. Or start earning now.",
            Phase.Job => "Two jobs are going. Which will you have?",
            Phase.Love => $"Settle down: a wedding costs {Money(Wedding)}, every other player gives {Money(Gift)}, and your partner earns {Money(PartnerWage)} each pay day. Or stay footloose, and every spin takes you one space further.",
            Phase.Home => $"Somewhere to live. A home sells for more when you retire: {string.Join(", ", Homes.Skip(1).Select(h => $"{h.Name.ToLowerInvariant()} {Money(h.Worth)}"))}. Bigger homes cost more to mend. {purse}",
            Phase.Insure => $"Insurance for the rest of your life, {Money(Insurance)} once. It pays for repairs and mishaps. {purse}",
            Phase.Crossroads => $"The family way: more spaces and more children, each worth {Money(ChildWorth)} at the end. The fast lane: shorter, with rises and offers.",
            Phase.Midlife => "The sensible road has small sums; the scenic route has big ones, both ways. Two pay days on each.",
            Phase.Share => $"A share in number {board.GetCount(OfferCell)} costs {Money(SharePrice)}. Whenever anyone spins it, you get {Money(ShareWin)}. {purse}",
            Phase.Retire => $"Home at last. One last flutter? Spin 6 to 10 and win {Money(Flutter)}; 1 to 5 and lose it. {purse}",
            _ => $"Spin and drive. {purse}" + (JobOf(board, toMove) is null ? "" : $" Your next pay day is worth {Money(PayDay(board, toMove))}."),
        };
    }

    public string? DescribeResult(Board board, Func<Player, string> name) =>
        IsValidBoard(board) && CheckResult(board) != GameResult.InProgress
            ? string.Join(", ", All(board).OrderByDescending(p => Worth(board, p)).Select(p => $"{name(p)} {Money(Worth(board, p))}"))
            : null;

    /// <summary>"Spun 7: pay £45,000; Tea meets laptop. Tea wins, −£10,000".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from == RepayFrom) return $"Repaid a {Money(LoanSize)} loan";
        if (LastEvent(after, mover) is not { } last) return null;
        if (!IsSpin(from)) return last.Text;
        string text = $"Spun {SpinOf(from)}: ";
        if (last.Paid != 0) text += $"pay {Money(last.Paid)}; ";
        if (Track[SpaceOf(after, mover)].Kind != Kind.PayDay) text += last.Text;
        else text = text.TrimEnd(' ', ';');
        if (last.Change != 0) text += $", {Money(last.Change)}";
        if (Loans(after, mover) > Loans(before, mover)) text += $" (borrowed {Money(LoanSize * (Loans(after, mover) - Loans(before, mover)))})";
        return text;
    }
}
