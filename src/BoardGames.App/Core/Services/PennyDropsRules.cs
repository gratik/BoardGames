using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// The Penny Drops: a board that stands between two players with five notched wheels through it, in the manner of
/// Downfall. Each has five pennies to bring from the top of their own face to the bottom. On your turn, turn one
/// wheel up to half way round, but not the one just turned, and something has to fall. The same wheel turns on the
/// other side too, so what helps you may help them.
/// <para>
/// 16×16 grid. Rows 0 to 4: the first side's wheels, rows 5 to 9 the second's, columns 0 to 11 the clock places as
/// that side sees them (<see cref="PennyTable"/>): a mark where there is a notch, a pawn for a penny in it (count = its
/// number). Column 12 is the wheel itself, clicked to turn it. Rows 10 and 11: how far to turn it, clockwise and
/// anticlockwise, as the one turning sees it. Rows 12 and 13: each side's pennies waiting at the top, and how many are home (with
/// two colours, the second five wait after that, and then comes how many of those home are copper).
/// Rows 14 and 15: how the wheels stand, the last turn, and which turns drop something (<see cref="OpenCells"/>).
/// </para>
/// </summary>
public sealed class PennyDropsRules(Random random) : TableGame(random), IConcealing, IPartnerships
{
    public PennyDropsRules() : this(new Random()) { }

    public const int Size = 16, Each = PennyTable.Pennies, W = PennyTable.Wheels, Clicks = PennyTable.MostClicks,
        HubColumn = PennyTable.Clock, TurnCells = 10 * Size, WaitCells = 12 * Size, HomeColumn = 5,
        CopperHomeColumn = 11, Ten = 2 * Each,
        StandCells = 14 * Size, RestCell = StandCells + 5, QuietCell = StandCells + 6, CountCell = StandCells + 7, LastTurnCell = StandCells + 8,
        SetupCell = StandCells + 9, LostCell = StandCells + 10,
        OpenCells = 15 * Size, QuietLimit = 12, LongestGame = 100;
    /// <summary>The turns after which a game is counted: twice as many with twice the pennies.</summary>
    public static int Longest(Board board) => TwoColours(board) ? 2 * LongestGame : LongestGame;
    /// <summary>Encoded "from" of putting a penny next in the other side's line: + its number.</summary>
    public const int LineUpFrom = 5_000;

    public static readonly string[] Variants = ["First to the bottom", "In order, 1 to 5", "Far side hidden", "In order, far side hidden", "In order, the other side lines up your pennies", "In order, and one home out of order loses", "Two colours each, in order"];
    private static readonly string[] WheelNames = ["top left", "top right", "middle", "bottom left", "bottom right"];

    public override GameType Type => GameType.PennyDrops;
    protected override int GridSize => Size;
    protected override int MostPlayers => 4;
    protected override string DealLabel => "Set the wheels";

    public static bool InOrder(Board board) => board.Variant is 1 or 3 or 4 or 5 or 6;
    public static bool TwoColours(Board board) => board.Variant == 6;
    public static bool InPairs(Board board) => board.Variant == 6 && board.Players == 4;
    public static int CountOf(Board board) => TwoColours(board) ? Ten : Each;
    /// <summary>Before the first turn, each side chooses the order the other's pennies start in.</summary>
    public static bool LinesUp(Board board) => board.Variant == 4;
    public static bool Strict(Board board) => board.Variant == 5;
    public static bool FarSideHidden(Board board) => board.Variant is 2 or 3;

    // ── Where things lie ────────────────────────────────────────────

    public static int SideOf(Player p) => ((int)p - 1) % 2;
    public bool ArePartners(Board board, Player a, Player b) => IsValidBoard(board) && InPairs(board) && a != b && a != Player.None && b != Player.None && SideOf(a) == SideOf(b);
    private static Player PlayerOf(int side) => side == 0 ? Player.X : Player.O;
    /// <summary>A place on a wheel's face, both as that side sees them.</summary>
    public static int PlaceCell(int side, int wheel, int at) => (side * W + wheel) * Size + at;
    /// <summary>The wheel itself, clicked by the side whose face it is on.</summary>
    public static int WheelCell(int side, int wheel) => PlaceCell(side, wheel, HubColumn);
    public static int TurnCell(bool clockwise, int clicks) => TurnCells + (clockwise ? 0 : Size) + clicks - 1;
    public static int WaitCell(int side, int place) => WaitCells + side * Size + (place < HomeColumn ? place : place + 1);
    public static int HomeCell(int side) => WaitCells + side * Size + HomeColumn;
    public static int CopperHomeCell(int side) => WaitCells + side * Size + CopperHomeColumn;

    private static bool IsWheel(int cell) => cell >= 0 && cell < TurnCells && cell % Size == HubColumn;
    private static bool IsTurn(int cell) => cell >= TurnCells && cell < WaitCells && cell % Size < Clicks;

    /// <summary>A click on a wheel and one on how far, as the side sees them, in the table's terms.</summary>
    private static PennyTurn Read(int side, int from, int to) =>
        new(PennyTable.Seen(side, from / Size % W), to / Size == 10 == (side == 0), to % Size + 1);

    private static (int From, int To) Cells(int side, PennyTurn t) =>
        (WheelCell(side, PennyTable.Seen(side, t.Wheel)), TurnCell(t.Clockwise == (side == 0), t.Clicks));

    public static PennyTable Read(Board board)
    {
        var t = new PennyTable
        {
            InOrder = InOrder(board),
            TwoColours = TwoColours(board),
            Strict = Strict(board),
            Resting = board.GetCount(RestCell) - 1,
            Turn = SideOf(ToAct(board))
        };
        for (int w = 0; w < W; w++) t.SetWheel(w, board.GetCount(StandCells + w));
        for (int side = 0; side < 2; side++)
        {
            t.SetHome(side, board.GetCount(HomeCell(side)));
            t.SetCopperHome(side, TwoColours(board) ? board.GetCount(CopperHomeCell(side)) : 0);
            for (int k = 0; k < CountOf(board); k++) t.SetWaiting(side, k, board.GetCount(WaitCell(side, k)));
            for (int w = 0; w < W; w++)
                for (int at = 0; at < PennyTable.Clock; at++)
                    if (board.GetPiece(PlaceCell(side, w, at)) == PieceType.Pawn) t.SetPenny(side, w, at, board.GetCount(PlaceCell(side, w, at)));
        }
        return t;
    }

    private static void Write(Board board, in PennyTable t)
    {
        for (int side = 0; side < 2; side++)
        {
            var p = PlayerOf(side);
            for (int w = 0; w < W; w++)
            {
                Set(board, WheelCell(side, w), p, PieceType.Rook, t.Resting == PennyTable.Seen(side, w) ? 1 : 0);
                for (int at = 0; at < PennyTable.Clock; at++)
                {
                    int penny = t.Penny(side, w, at), cell = PlaceCell(side, w, at);
                    if (penny != 0) Set(board, cell, p, PieceType.Pawn, penny);
                    else if (t.IsNotch(side, w, at)) Set(board, cell, p, PieceType.Mark, 0);
                    else board.UndoMove(cell);
                }
            }
            for (int k = 0; k < CountOf(board); k++)
            {
                if (t.Waiting(side, k) is var penny and not 0) Set(board, WaitCell(side, k), p, PieceType.Pawn, penny);
                else board.UndoMove(WaitCell(side, k));
            }
            Set(board, HomeCell(side), p, PieceType.King, t.Home(side));
            board.UndoMove(CopperHomeCell(side));
            if (t.TwoColours) board.SetCount(CopperHomeCell(side), t.CopperHome(side));
        }
        board.SetCount(RestCell, t.Resting + 1);

        // Which turns are open, for each wheel as the side to move sees it: a bit for 1 to 6 clicks clockwise, then 1 to 6 back.
        var open = new int[W];
        foreach (var (turn, _) in Turns(t))
        {
            var (from, to) = Cells(t.Turn, turn);
            open[from / Size % W] |= 1 << (to / Size - 10) * Clicks + to % Size;
        }
        for (int w = 0; w < W; w++) board.SetCount(OpenCells + w, open[w]);
    }

    private static List<(PennyTurn Turn, PennyTable After)> Turns(in PennyTable t)
    {
        Span<PennyTable> after = stackalloc PennyTable[PennyTable.MostTurns];
        Span<PennyTurn> how = stackalloc PennyTurn[PennyTable.MostTurns];
        int n = t.Turns(after, how);
        var list = new List<(PennyTurn, PennyTable)>(n);
        for (int k = 0; k < n; k++) list.Add((how[k], after[k]));
        return list;
    }

    // ── The deal and the moves ──────────────────────────────────────

    protected override void LayOut(Board board)
    {
        var t = new PennyTable { InOrder = InOrder(board), TwoColours = TwoColours(board), Resting = -1 };
        for (int w = 0; w < W; w++) t.SetWheel(w, 0);
        for (int side = 0; side < 2; side++) for (int k = 0; k < CountOf(board); k++) t.SetWaiting(side, k, !t.TwoColours ? k + 1 : k / 2 + 1 + k % 2 * Each);
        Write(board, t);
        for (int w = 0; w < W; w++) board.SetCount(OpenCells + w, 0);
    }

    protected override void Deal(Board board, Random rng)
    {
        // Both faces start alike: a wheel on the left and its twin on the right are turned the same way as each side sees its own.
        int top, bottom = rng.Next(PennyTable.Clock);
        do top = rng.Next(PennyTable.Clock); while (PennyTable.Notches[0].Any(n => (n + top) % PennyTable.Clock == 0) || PennyTable.Notches[1].Any(n => (n + PennyTable.Clock - top) % PennyTable.Clock == 0));
        int[] stand = [top, PennyTable.Clock - top, 6 * rng.Next(2), bottom, PennyTable.Clock - bottom];
        for (int w = 0; w < W; w++) board.SetCount(StandCells + w, stand[w] % PennyTable.Clock);
        SetTurn(board, (Player)(rng.Next(InPairs(board) ? 4 : 2) + 1));
        Write(board, Read(board));
        if (!LinesUp(board)) return;
        board.SetCount(SetupCell, 1);
        for (int w = 0; w < W; w++) board.SetCount(OpenCells + w, 0); // no turning until both lines are set
    }

    // ── Lining up the other side's pennies ──────────────────────────
    //
    // The count at SetupCell is how many pennies have been placed so far, by both, plus one. The line is always
    // whole: placing a penny moves it up to the next place.

    private static bool IsLiningUp(Board board) => board.GetCount(SetupCell) > 0;
    private static int Placed(Board board) => (board.GetCount(SetupCell) - 1) % Each;

    private void LineUp(Board board, int penny, Player player)
    {
        int side = 1 - SideOf(player), place = Placed(board), at = place;
        while (board.GetCount(WaitCell(side, at)) != penny) at++;
        for (; at > place; at--) board.SetCount(WaitCell(side, at), board.GetCount(WaitCell(side, at - 1)));
        board.SetCount(WaitCell(side, place), penny);
        // The last one goes where it must.
        board.SetCount(SetupCell, board.GetCount(SetupCell) + (place == Each - 2 ? 2 : 1));
        if (place < Each - 2) return;
        SetTurn(board, PlayerOf(side));
        if (board.GetCount(SetupCell) <= 2 * Each) return;
        board.SetCount(SetupCell, 0);
        Write(board, Read(board));
    }

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        if (!IsLiningUp(board)) yield break;
        int side = 1 - SideOf(player), place = Placed(board);
        foreach (int penny in Enumerable.Range(place, Each - place).Select(k => board.GetCount(WaitCell(side, k))).Order())
            yield return new GameAction($"Penny {penny}", LineUpFrom + penny, WaitCell(side, place));
    }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        int side = SideOf(player);
        for (int w = 0; w < W; w++)
        {
            int open = board.GetCount(OpenCells + w);
            for (int k = 0; k < 2 * Clicks; k++) if ((open >> k & 1) != 0) into.Add((WheelCell(side, w), TurnCell(k < Clicks, k % Clicks + 1)));
        }
    }

    /// <summary>Makes a turn, stopping short if it brings a side's last penny home. Returns the clicks made.</summary>
    private static int Make(ref PennyTable t, PennyTurn turn)
    {
        int made = 0;
        while (made < turn.Clicks && t.Winner < 0) { t.Click(turn.Wheel, turn.Clockwise); made++; }
        t.Resting = turn.Wheel;
        return made;
    }

    protected override void Play(Board board, int from, int to, Player player)
    {
        if (from > LineUpFrom) { LineUp(board, from - LineUpFrom, player); return; }
        var t = Read(board);
        var turn = Read(SideOf(player), from, to);
        int made = Make(ref t, turn), stand = StandCells + turn.Wheel;
        board.SetCount(stand, (board.GetCount(stand) + (turn.Clockwise ? made : PennyTable.Clock - made)) % PennyTable.Clock);
        board.SetCount(LastTurnCell, 1 + turn.Wheel * 2 * Clicks + (turn.Clockwise ? 0 : Clicks) + turn.Clicks - 1);
        board.SetCount(CountCell, board.GetCount(CountCell) + 1);
        board.SetCount(QuietCell, t.Fell(0) + t.Fell(1) > 0 ? 0 : board.GetCount(QuietCell) + 1);
        bool over = t.Winner >= 0 || board.GetCount(QuietCell) >= QuietLimit || board.GetCount(CountCell) >= Longest(board);
        if (!over) t.Turn = 1 - t.Turn;
        Write(board, t);
        if (over && t.Lost != 0 && t.Home(t.Winner) < CountOf(board)) board.SetCount(LostCell, 2 - t.Winner);
        if (over) Finish(board); // the turn stays with whoever made the last one
        else SetTurn(board, InPairs(board) ? After(board, player) : PlayerOf(t.Turn));
    }

    public override int ScoreOf(Board board, Player player) => IsValidBoard(board) ? board.GetCount(HomeCell(SideOf(player))) : 0;

    /// <summary>With as many home: all of them, whoever turned the wheel wins; otherwise, whoever's other pennies are further down.</summary>
    protected override int TieBreak(Board board, Player player) =>
        ScoreOf(board, player) == CountOf(board) ? (SideOf(ToAct(board)) == SideOf(player) ? 1 : 0) : Read(board).Progress(SideOf(player));

    /// <summary>Whoever let a penny come home out of order has lost, however many the other has. Partners win together.</summary>
    public override GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || StageOf(board) != Stage.Over) return base.CheckResult(board, playerToMove);
        if (board.GetCount(LostCell) is var lost and > 0) return PlayerOf(2 - lost).WinFor();
        return InPairs(board) && Winners(board) is [var a, var b] && ArePartners(board, a, b) ? a.WinFor() : base.CheckResult(board, playerToMove);
    }

    public override string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (!IsValidBoard(board) || StageOf(board) != Stage.Over) return null;
        int x = ScoreOf(board, Player.X), o = ScoreOf(board, Player.O);
        string home = InPairs(board)
            ? $"Pennies home: {name(Player.X)} and {name(Player.P3)} {x}, {name(Player.O)} and {name(Player.P4)} {o}."
            : $"Pennies home: {base.DescribeResult(board, name)}";
        if (board.GetCount(LostCell) is var lost and > 0) return $"A penny of {name(PlayerOf(lost - 1))}'s came home out of order, which loses the game. {home}";
        int count = CountOf(board);
        if (x == count && o == count) return $"{home} Both finished on the same click, so whoever turned the wheel wins.";
        if (x == count || o == count) return home;
        string why = board.GetCount(QuietCell) >= QuietLimit ? $"{QuietLimit} turns without a penny falling" : $"{Longest(board)} turns played";
        return $"{why}, so they are counted. {home}" + (x == o ? " When level, the side whose pennies are further down wins." : "");
    }

    // ── The far side ────────────────────────────────────────────────

    /// <summary>With the far side hidden, a player sees nothing of the other's wheels and pennies but how many are home.</summary>
    public Board SeenBy(Board board, Player viewer)
    {
        if (!IsValidBoard(board) || !FarSideHidden(board) || StageOf(board) != Stage.Playing) return board;
        var seen = board.Clone();
        for (int side = 0; side < 2; side++)
        {
            if (PlayerOf(side) == viewer) continue;
            for (int cell = PlaceCell(side, 0, 0); cell < PlaceCell(side, W, 0); cell++) seen.UndoMove(cell);
            for (int k = 0; k < Each; k++) seen.UndoMove(WaitCell(side, k));
        }
        return seen;
    }

    // ── The computer ────────────────────────────────────────────────
    //
    // It sees both sides even when a player can't: how everything stands follows from the start and the turns made,
    // all of them in the open, so it only has the memory for it.

    private const int Won = 100_000;
    /// <summary>From this turn on Medium looks a turn further ahead.</summary>
    private const int LongGame = 40;

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        if (IsLiningUp(board))
        {
            // The highest number first is the worst line there is: every penny has to be passed by the ones behind it.
            var left = Buttons(board, player).ToList();
            var next = difficulty == Difficulty.Easy ? left[Random.Next(left.Count)] : left[^1];
            return Encode(next.From, next.To);
        }
        var t = Read(board);
        var turns = Turns(t);
        // Two turns deep, two medium players can circle for ever in the games in order. A third turn finds the way out.
        int deepest = difficulty switch { Difficulty.Easy => 1, Difficulty.Medium => board.GetCount(CountCell) >= LongGame ? 3 : 2, _ => 7 };
        if (difficulty == Difficulty.Easy && Random.Next(4) == 0) return Pack(turns[Random.Next(turns.Count)].Turn);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        long looked = 0;
        bool late = false;
        var order = Shuffled(turns.Count, Random).Select(k => (turns[k].Turn, turns[k].After, Value: 0)).ToList();
        // A turn deeper each time until the time is up; a search cut short is thrown away.
        for (int depth = 1; depth <= deepest; depth++)
        {
            var now = new List<(PennyTurn Turn, PennyTable After, int Value)>();
            int alpha = -10 * Won;
            foreach (var (turn, after, _) in order)
            {
                int v = Worth(after, depth, alpha, 10 * Won, Late);
                if (Late()) break;
                now.Add((turn, after, v));
                alpha = Math.Max(alpha, v);
            }
            if (now.Count < order.Count) break;
            order = [.. now.OrderByDescending(m => m.Value)];
            if (Math.Abs(order[0].Value) > Won / 2) break;
        }
        return Pack(order[0].Turn);

        bool Late() => late = late || difficulty == Difficulty.Hard && (looked++ & 63) == 0 && clock.ElapsedMilliseconds > 700;
        int Pack(PennyTurn turn) { var (from, to) = Cells(SideOf(player), turn); return Encode(from, to); }
    }

    /// <summary>What a turn just made is worth to the side that made it, looking <paramref name="depth"/> turns deep, itself included.</summary>
    private static int Worth(in PennyTable made, int depth, int alpha, int beta, Func<bool> late)
    {
        int win = made.Winner;
        if (win >= 0) return win == made.Turn ? Won + depth : -Won - depth;
        if (depth <= 1) return made.Progress(made.Turn) - made.Progress(1 - made.Turn);
        var t = made;
        t.Turn = 1 - made.Turn;
        return -Best(t, depth - 1, -beta, -alpha, late);
    }

    /// <summary>Alpha-beta for the side to move, the turns that look best first.</summary>
    private static int Best(in PennyTable t, int depth, int alpha, int beta, Func<bool> late)
    {
        Span<PennyTable> after = stackalloc PennyTable[PennyTable.MostTurns];
        Span<PennyTurn> how = stackalloc PennyTurn[PennyTable.MostTurns];
        Span<int> look = stackalloc int[PennyTable.MostTurns], at = stackalloc int[PennyTable.MostTurns];
        int n = t.Turns(after, how), best = -10 * Won;
        for (int k = 0; k < n; k++) (look[k], at[k]) = (-Worth(after[k], 1, 0, 0, late), k);
        look[..n].Sort(at[..n]);
        for (int k = 0; k < n; k++)
        {
            int v = depth <= 1 ? -look[k] : Worth(after[at[k]], depth, alpha, beta, late);
            best = Math.Max(best, v);
            alpha = Math.Max(alpha, v);
            if (alpha >= beta || late()) break;
        }
        return best;
    }

    // ── Words ───────────────────────────────────────────────────────

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        if (IsLiningUp(board))
        {
            var line = Enumerable.Range(0, Placed(board)).Select(k => board.GetCount(WaitCell(1 - SideOf(player), k)));
            return $"Choose the order {name(PlayerOf(1 - SideOf(player)))}'s pennies start in. They must come home in the order 1 to 5. {(Placed(board) == 0 ? "Which goes in first?" : $"So far: {string.Join(", ", line)}. Which is next?")}";
        }
        int rest = board.GetCount(RestCell) - 1;
        bool drops = Turns(Read(board)).Any(m => m.After.Fell(0) + m.After.Fell(1) > 0);
        return "Turn a wheel: drag it round, or click it and pick where its top should go. "
            + (drops ? "Something has to fall, on your side or theirs." : "Nothing can fall this turn, so turn any wheel.")
            + (InOrder(board) ? $" Your next penny home must be {NextHome(board, SideOf(player))}{(Strict(board) ? ", or you lose" : "")}." : "")
            + (rest < 0 ? "" : $" The {WheelNames[PennyTable.Seen(SideOf(player), rest)]} wheel was just turned, so it rests.");
    }

    private static string NextHome(Board board, int side)
    {
        int home = board.GetCount(HomeCell(side)), copper = board.GetCount(CopperHomeCell(side)), silver = home - copper;
        if (!TwoColours(board)) return $"number {home + 1}";
        return copper == Each ? $"white {silver + 1}" : silver == Each ? $"coloured {copper + 1}" : $"coloured {copper + 1} or white {silver + 1}"; // as their faces are painted
    }

    /// <summary>A penny by its number. Only a silver one is called by its colour: a label isn't told which rule set it is for.</summary>
    private static string PennyName(int penny) => penny > Each ? $"white penny {penny - Each}" : $"penny {penny}";

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom) return "Set the wheels";
        if (from > LineUpFrom && from <= LineUpFrom + Each) return $"Put penny {from - LineUpFrom} next in the other side's line";
        if (!IsWheel(from) || !IsTurn(to)) return null;
        int side = SideOf(mover);
        var t = Read(before);
        var turn = Read(side, from, to);
        int[] home = [t.Home(0), t.Home(1)];
        int made = Make(ref t, turn);
        var parts = new List<string>();
        foreach (int s in new[] { side, 1 - side })
        {
            if (t.Fell(s) == 0) continue;
            int came = t.Home(s) - home[s];
            parts.Add($"{t.Fell(s)} {(t.Fell(s) == 1 ? "drop" : "drops")} {(s == side ? "on this side" : "on the other")}{(came > 0 ? $" ({came} home)" : "")}");
        }
        string wheel = WheelNames[from / Size % W];
        return $"{char.ToUpperInvariant(wheel[0])}{wheel[1..]} {(to / Size == 10 ? "↻" : "↺")}{made}" + (parts.Count == 0 ? "" : $": {string.Join(", ", parts)}");
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => HubColumn + 1;
    public override int Rows(int size) => 14;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("●", true);

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        int col = cell % Size;
        if (IsTurn(cell)) return $"Turn {col + 1} {(col == 0 ? "click" : "clicks")} {(cell / Size == 10 ? "clockwise" : "anticlockwise")}";
        if (owner == Player.None) return "";
        if (cell >= WaitCells)
            return piece == PieceType.King ? $"Player {(int)owner} has {Counted.Of(count, "penny", "pennies")} home"
                : $"{(count > Each ? "Silver penny" : "Penny")} {(count - 1) % Each + 1} of player {(int)owner}, waiting at the top";
        string wheel = $"{WheelNames[cell / Size % W]} wheel of player {(int)owner}";
        if (piece == PieceType.Rook) return $"The {wheel}{(count == 1 ? ", resting" : "")}";
        return $"{(col == 0 ? 12 : col)} o'clock on the {wheel}: {(piece == PieceType.Pawn ? PennyName(count) : "an empty notch")}";
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (IsTurn(cell)) return ($"{(cell / Size == 10 ? "↻" : "↺")}{cell % Size + 1}", "look-tile");
        return piece switch
        {
            PieceType.Pawn => (count > Each ? $"S{count - Each}" : $"{count}", LookOf(owner)),
            PieceType.Mark => ("○", LookOf(owner)),
            PieceType.Rook => (count == 1 ? "✋" : "⚙", LookOf(owner)),
            PieceType.King => ($"🏠{count}", LookOf(owner)),
            _ => ("", "look-off"),
        };
    }
}
