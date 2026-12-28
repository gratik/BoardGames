using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using static BoardGames.App.Core.Services.CarromPhysics;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Carrom, the flicking game of South Asia, for two: White (X) breaks from the bottom, Black (O) plays
/// from the top. Place your striker on your baseline, aim it and flick: pocket your own nine coins and
/// the red queen, which must be "covered" by pocketing one of your own coins in the same shot or the
/// next one, or it goes back to the centre. Pocket one of yours and you shoot again. Pocketing the
/// striker is a foul: the coins you pocketed that shot come back, with one more as a penalty. Your last
/// coin can't go down before the queen is covered. Clear your coins with the queen covered and you win.
///
/// Positions are continuous (see <see cref="CarromPhysics"/>), kept in the cells' counts in tenths of
/// a millimetre. The board is a 28-square grid:
/// <list type="bullet">
/// <item>rows and columns 0–24: aim points 30 mm apart over the surface (click one to aim there);</item>
/// <item>column 25, rows 0–18: the coins (0–8 White, 9–17 Black, 18 the queen) and row 19 the striker,
/// whose owner is the player to shoot;</item>
/// <item>column 26: the game's state (<see cref="TurnCell"/>, the aim, the last shot for the board to
/// replay, the queen, what the last shot did);</item>
/// <item>rows 25 and 26: 27 spots along White's and Black's baselines (click one to place the striker).</item>
/// </list>
/// Placing, aiming and shooting are separate moves: a click on a baseline spot or <c>from =</c>
/// <see cref="PlaceFrom"/> + x; a click on an aim point or a coin, or <see cref="AimFrom"/> + hundredths
/// of a degree; then <see cref="ShootFrom"/> + power 1–5, which plays the shot out.
/// </summary>
public sealed class CarromRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.Carrom;

    public const int Size = 28, AimGrid = 25, AimStep = 30, Coins = 19, Queen = 18, PerSide = 9, BaselineSpots = 27;
    public const int PlaceFrom = 150_000, AimFrom = 160_000, ShootFrom = 200_000;
    public const int Pocketed = 100_000_000;
    public const double BaselineY = 252, BaselineHalf = 234;
    public const int StrikerCell = 19 * Size + 25;
    public static readonly int TurnCell = State(0), AimCell = State(1), ShotCell = State(2), ShotStrikerCell = State(3),
        ShotTargetCell = State(4), ShotPowerCell = State(5), QueenCell = State(6), ResultCell = State(7);

    /// <summary>What the last shot did (<see cref="ResultCell"/>'s count, as flags).</summary>
    [Flags]
    public enum Outcome { None = 0, StrikerFoul = 1, QueenCovered = 2, QueenPending = 4, QueenReturned = 8, LastCoinFoul = 16, Again = 32 }

    private readonly Random _random;
    private (string Key, int X, int Angle, int Power)? _plan;

    public CarromRules() : this(new Random()) { }
    public CarromRules(Random random) => _random = random;

    private static int State(int k) => k * Size + 26;
    public static int CoinCell(int k) => k * Size + 25;
    public static int AimCellAt(int r, int c) => r * Size + c;
    public static int BaselineCell(Player p, int k) => (p == Player.X ? 25 : 26) * Size + k;

    public static Player ColourOf(int coin) => coin < PerSide ? Player.X : coin < 2 * PerSide ? Player.O : Player.None;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    // ── Positions ───────────────────────────────────────────────────

    public static int EncodePos(double x, double y) =>
        ((int)Math.Round(x * 10) + 4000) * 10000 + (int)Math.Round(y * 10) + 4000;

    public static (double X, double Y) DecodePos(int count) => ((count / 10000 - 4000) / 10.0, (count % 10000 - 4000) / 10.0);

    private static int EncodeAim(int x, int y) => (x + 5000) * 10000 + (y + 5000) + 1;
    public static (int X, int Y)? Aim(Board board)
    {
        int c = board.GetCount(AimCell);
        if (c == 0) return null;
        c -= 1;
        return (c / 10000 - 5000, c % 10000 - 5000);
    }

    public static bool OnBoard(Board board, int coin) => board.GetPiece(CoinCell(coin)) != PieceType.None && board.GetCount(CoinCell(coin)) < Pocketed;
    public static (double X, double Y) CoinAt(Board board, int coin) => DecodePos(board.GetCount(CoinCell(coin)));
    public static (double X, double Y) StrikerAt(Board board) => DecodePos(board.GetCount(StrikerCell));
    public static Player ToAct(Board board) => board[StrikerCell];
    public static int Left(Board board, Player colour) => Enumerable.Range(0, Coins).Count(k => ColourOf(k) == colour && OnBoard(board, k));
    public static int QueenState(Board board) => board.GetCount(QueenCell); // 0 on the board, 1 waiting to be covered, 2 covered
    public static Player QueenHolder(Board board) => board[QueenCell];

    public static (double X, double Y) AimPoint(int r, int c) => (-360 + AimStep * c, 360 - AimStep * r);
    public static double BaselineX(int k) => -BaselineHalf + 18 * k;
    public static double BaselineYOf(Player p) => p == Player.X ? -BaselineY : BaselineY;

    /// <summary>The aim target for an angle in hundredths of a degree from the striker: 2 m away, to the millimetre.</summary>
    public static (int X, int Y) TargetFor((double X, double Y) striker, int hundredths)
    {
        double a = hundredths / 100.0 * Math.PI / 180;
        return ((int)Math.Round(striker.X + 2000 * Math.Cos(a)), (int)Math.Round(striker.Y + 2000 * Math.Sin(a)));
    }

    public static int AngleTo((double X, double Y) from, (double X, double Y) to)
    {
        double deg = Math.Atan2(to.Y - from.Y, to.X - from.X) * 180 / Math.PI;
        int h = (int)Math.Round(deg * 100);
        return ((h % 36000) + 36000) % 36000;
    }

    /// <summary>The start: the queen in the centre, six coins round her and twelve round them, colours alternating.</summary>
    public static (double X, double Y)[] StartPositions()
    {
        var pos = new (double, double)[Coins];
        double d = CoinRadius * 2 + 0.2;
        int w = 0, b = PerSide;
        for (int k = 0; k < 6; k++)
        {
            double a = k * Math.PI / 3 + Math.PI / 2;
            pos[k % 2 == 0 ? w++ : b++] = (d * Math.Cos(a), d * Math.Sin(a));
        }
        for (int k = 0; k < 12; k++)
        {
            double a = k * Math.PI / 6 + Math.PI / 2;
            double r = k % 2 == 0 ? 2 * d : d * Math.Sqrt(3);
            pos[k % 2 == 0 ? b++ : w++] = (r * Math.Cos(a), r * Math.Sin(a));
        }
        pos[Queen] = (0, 0);
        return pos;
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        var start = StartPositions();
        for (int k = 0; k < Coins; k++)
        {
            board.MakeMove(CoinCell(k), k == Queen ? Player.X : ColourOf(k), k == Queen ? PieceType.Queen : PieceType.Pawn);
            board.SetCount(CoinCell(k), EncodePos(start[k].X, start[k].Y));
        }
        PlaceStriker(board, Player.X, 0);
        board.MakeMove(TurnCell, Player.X, PieceType.Mark);
    }

    private static void PlaceStriker(Board board, Player p, double x)
    {
        board.MakeMove(StrikerCell, p, PieceType.King);
        board.SetCount(StrikerCell, EncodePos(x, BaselineYOf(p)));
    }

    /// <summary>Whether the striker sits clear of every coin, so it can be shot.</summary>
    public static bool StrikerClear(Board board)
    {
        var s = StrikerAt(board);
        for (int k = 0; k < Coins; k++)
        {
            if (!OnBoard(board, k)) continue;
            var c = CoinAt(board, k);
            double dx = c.X - s.X, dy = c.Y - s.Y, rr = CoinRadius + StrikerRadius;
            if (dx * dx + dy * dy < rr * rr) return false;
        }
        return true;
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) => Result(board);

    private static GameResult Result(Board board)
    {
        if (!IsValidBoard(board) || QueenState(board) != 2) return GameResult.InProgress;
        if (Left(board, Player.X) == 0) return GameResult.XWins;
        if (Left(board, Player.O) == 0) return GameResult.OWins;
        return GameResult.InProgress;
    }

    private bool CanAct(Board board, Player p) =>
        IsValidBoard(board) && p is Player.X or Player.O && ToAct(board) == p && CheckResult(board) == GameResult.InProgress;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => CanAct(board, player) ? [-1] : [];

    public static bool IsPlace(int from) => from >= PlaceFrom && from <= PlaceFrom + 600;
    public static bool IsAim(int from) => from >= AimFrom && from < AimFrom + 36000;
    public static bool IsShoot(int from) => from > ShootFrom && from <= ShootFrom + 5;

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!CanAct(board, player)) return [];
        if (IsPlace(from)) return Math.Abs(from - PlaceFrom - 300) <= BaselineHalf ? [StrikerCell] : [];
        if (IsAim(from)) return [AimCell];
        if (IsShoot(from)) return Aim(board) is not null && StrikerClear(board) ? [TurnCell] : [];
        if (from != -1) return [];
        var cells = new List<int>(700);
        for (int k = 0; k < BaselineSpots; k++) cells.Add(BaselineCell(player, k));
        for (int r = 0; r < AimGrid; r++)
            for (int c = 0; c < AimGrid; c++) cells.Add(AimCellAt(r, c));
        for (int k = 0; k < Coins; k++) if (OnBoard(board, k)) cells.Add(CoinCell(k));
        cells.Sort();
        return cells;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That isn't a move open now.");
        if (IsPlace(from)) { PlaceStriker(board, player, from - PlaceFrom - 300); return; }
        if (IsAim(from)) { var t = TargetFor(StrikerAt(board), from - AimFrom); board.SetCount(AimCell, EncodeAim(t.X, t.Y)); return; }
        if (IsShoot(from)) { Shoot(board, player, from - ShootFrom); return; }
        if (to / Size is 25 or 26) { PlaceStriker(board, player, BaselineX(to % Size)); return; }
        (double X, double Y) target = to % Size == 25 ? CoinAt(board, to / Size) : AimPoint(to / Size, to % Size);
        board.SetCount(AimCell, EncodeAim((int)Math.Round(target.X), (int)Math.Round(target.Y)));
    }

    // ── A shot ──────────────────────────────────────────────────────

    /// <summary>The discs on the board for the physics: the coins still in play, then the striker.</summary>
    public static (Disc[] Discs, int[] Coin) Discs(Board board)
    {
        var discs = new List<Disc>();
        var which = new List<int>();
        for (int k = 0; k < Coins; k++)
        {
            if (!OnBoard(board, k)) continue;
            var (x, y) = CoinAt(board, k);
            discs.Add(new Disc { X = x, Y = y, R = CoinRadius, M = CoinMass });
            which.Add(k);
        }
        var s = StrikerAt(board);
        discs.Add(new Disc { X = s.X, Y = s.Y, R = StrikerRadius, M = StrikerMass });
        which.Add(-1);
        return (discs.ToArray(), which.ToArray());
    }

    /// <summary>Plays a shot out on a copy of the discs: which coins went down and whether the striker did.</summary>
    public static (Disc[] Discs, int[] Coin) Simulate(Board board, (int X, int Y) target, int power)
    {
        var (discs, which) = Discs(board);
        Launch(discs[^1], target.X, target.Y, power);
        Run(discs);
        return (discs, which);
    }

    private static void Shoot(Board board, Player p, int power)
    {
        var target = Aim(board)!.Value;
        var striker = StrikerAt(board);
        var opp = p.Next();
        int queenBefore = QueenState(board);
        var (discs, which) = Simulate(board, target, power);

        // Record the shot for the board to replay.
        board.MakeMove(ShotCell, p, PieceType.Mark);
        board.SetCount(ShotCell, board.GetCount(ShotCell) + 1);
        board.MakeMove(ShotStrikerCell, p, PieceType.Mark);
        board.SetCount(ShotStrikerCell, EncodePos(striker.X, striker.Y));
        board.MakeMove(ShotTargetCell, p, PieceType.Mark);
        board.SetCount(ShotTargetCell, EncodeAim(target.X, target.Y));
        board.MakeMove(ShotPowerCell, p, PieceType.Mark);
        board.SetCount(ShotPowerCell, power);

        var downOwn = new List<int>();
        var downOpp = new List<int>();
        bool queenDown = false;
        for (int i = 0; i < which.Length - 1; i++)
        {
            int k = which[i];
            var d = discs[i];
            if (d.Live) { board.SetCount(CoinCell(k), EncodePos(d.X, d.Y)); continue; }
            if (k == Queen) queenDown = true;
            else if (ColourOf(k) == p) downOwn.Add(k);
            else downOpp.Add(k);
            ToTray(board, k, k == Queen ? p : ColourOf(k));
        }
        bool strikerDown = !discs[^1].Live;
        var outcome = Outcome.None;

        // Your last coin can't go down before the queen is covered.
        bool covering = downOwn.Count > 0 && (queenDown || queenBefore == 1 && QueenHolder(board) == p);
        bool lastCoinFoul = Left(board, p) == 0 && QueenState(board) != 2 && !covering;
        if (strikerDown || lastCoinFoul)
        {
            outcome |= strikerDown ? Outcome.StrikerFoul : Outcome.LastCoinFoul;
            foreach (int k in downOwn) ToCentre(board, k);
            // A penalty: one more of your pocketed coins comes back.
            int penalty = Enumerable.Range(0, Coins).FirstOrDefault(k => ColourOf(k) == p && !OnBoard(board, k) && !downOwn.Contains(k), -1);
            if (penalty >= 0) ToCentre(board, penalty);
            if (queenDown || queenBefore == 1 && QueenHolder(board) == p) { ToCentre(board, Queen); SetQueen(board, Player.None, 0); outcome |= Outcome.QueenReturned; }
        }
        else
        {
            if (queenBefore == 1 && QueenHolder(board) == p)
            {
                if (downOwn.Count > 0) { SetQueen(board, p, 2); outcome |= Outcome.QueenCovered; }
                else { ToCentre(board, Queen); SetQueen(board, Player.None, 0); outcome |= Outcome.QueenReturned; }
            }
            if (queenDown)
            {
                if (downOwn.Count > 0) { SetQueen(board, p, 2); outcome |= Outcome.QueenCovered; }
                else { SetQueen(board, p, 1); outcome |= Outcome.QueenPending; }
            }
            // The opponent's last coin can't go down before the queen is covered either: it comes back.
            if (Left(board, opp) == 0 && QueenState(board) != 2)
                foreach (int k in downOpp) ToCentre(board, k);
            if (downOwn.Count > 0 || queenDown) outcome |= Outcome.Again;
        }
        board.MakeMove(ResultCell, p, PieceType.Mark);
        board.SetCount(ResultCell, (int)outcome);

        var next = outcome.HasFlag(Outcome.Again) ? p : opp;
        board.SetCount(AimCell, 0);
        if (Result(board) != GameResult.InProgress)
        {
            board.UndoMove(StrikerCell);
            board.MakeMove(TurnCell, Player.None, PieceType.Mark);
            return;
        }
        PlaceStriker(board, next, 0);
        for (int k = 0; k < BaselineSpots && !StrikerClear(board); k++)
            PlaceStriker(board, next, BaselineX((BaselineSpots / 2 + (k % 2 == 0 ? k / 2 : -(k / 2 + 1)) + BaselineSpots) % BaselineSpots));
        board.MakeMove(TurnCell, next, PieceType.Mark);
    }

    private static void SetQueen(Board board, Player holder, int state)
    {
        board.MakeMove(QueenCell, holder, PieceType.Mark);
        board.SetCount(QueenCell, state);
    }

    /// <summary>A pocketed coin goes to its holder's tray: the next free slot.</summary>
    private static void ToTray(Board board, int coin, Player holder)
    {
        int slot = Enumerable.Range(0, Coins).Count(k => k != coin && !OnBoard(board, k) && board.GetCount(CoinCell(k)) / 1000 % 10 == (int)holder);
        board.SetCount(CoinCell(coin), Pocketed + (int)holder * 1000 + slot);
    }

    /// <summary>A coin returned to the board: the centre, or the nearest free place to it.</summary>
    private static void ToCentre(Board board, int coin)
    {
        board.SetCount(CoinCell(coin), Pocketed + 9000); // off the board while a place is found
        for (int ring = 0; ring < 12; ring++)
        {
            int spots = ring == 0 ? 1 : ring * 6;
            for (int s = 0; s < spots; s++)
            {
                double a = 2 * Math.PI * s / spots, r = ring * (CoinRadius * 2 + 0.5);
                double x = Math.Round(r * Math.Cos(a), 1), y = Math.Round(r * Math.Sin(a), 1);
                bool free = true;
                for (int k = 0; k < Coins && free; k++)
                {
                    if (k == coin || !OnBoard(board, k)) continue;
                    var c = CoinAt(board, k);
                    if ((c.X - x) * (c.X - x) + (c.Y - y) * (c.Y - y) < 4 * CoinRadius * CoinRadius) free = false;
                }
                if (!free) continue;
                board.SetCount(CoinCell(coin), EncodePos(x, y));
                return;
            }
        }
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => Left(board, maximizer.Next()) - Left(board, maximizer);
    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Actions ─────────────────────────────────────────────────────

    private static readonly string[] PowerNames = ["Tap", "Soft", "Medium", "Firm", "Hard"];

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!CanAct(board, player)) return [];
        var list = new List<GameAction>();
        var s = StrikerAt(board);
        int x = (int)Math.Round(s.X);
        if (x - 3 >= -BaselineHalf) list.Add(new GameAction("◀", PlaceFrom + 300 + x - 3, StrikerCell));
        if (x + 3 <= BaselineHalf) list.Add(new GameAction("▶", PlaceFrom + 300 + x + 3, StrikerCell));
        if (Aim(board) is { } aim)
        {
            int angle = AngleTo(s, (aim.X, aim.Y));
            list.Add(new GameAction("↺", AimFrom + (angle + 25) % 36000, AimCell));
            list.Add(new GameAction("↻", AimFrom + (angle + 36000 - 25) % 36000, AimCell));
            if (StrikerClear(board))
                for (int pw = 1; pw <= 5; pw++)
                    list.Add(new GameAction($"{(pw == 3 ? "🎯 " : "")}{PowerNames[pw - 1]}", ShootFrom + pw, TurnCell, Primary: pw == 3));
        }
        return list;
    }

    // ── Computer play ───────────────────────────────────────────────

    public static int Encode(int from, int to) => (from + 1) * 10000 + to;

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!CanAct(board, player)) return null;
        string key = $"{player}|{difficulty}|" + string.Join(",", Enumerable.Range(0, Coins).Select(k => board.GetCount(CoinCell(k)))) + $"|{QueenState(board)}";
        if (_plan is not { } plan || plan.Key != key)
        {
            var (x, angle, power) = PlanShot(board, player, difficulty);
            plan = (key, x, angle, power);
            _plan = plan;
        }
        var s = StrikerAt(board);
        if ((int)Math.Round(s.X) != plan.X || Math.Abs(s.Y - BaselineYOf(player)) > 0.01) return Encode(PlaceFrom + 300 + plan.X, StrikerCell);
        var want = TargetFor(s, plan.Angle);
        if (Aim(board) != want) return Encode(AimFrom + plan.Angle, AimCell);
        _plan = null;
        return Encode(ShootFrom + plan.Power, TurnCell);
    }

    /// <summary>
    /// Lines up cut shots: for each of your coins (and the queen) and each pocket, the spot the striker
    /// must hit so the coin runs to the pocket, tried from the baseline places that make the cut
    /// straightest, at a few strengths, each played out with the real physics and scored. Medium tries
    /// fewer and its aim wobbles a little; Easy's wobbles a lot.
    /// </summary>
    private (int X, int Angle, int Power) PlanShot(Board board, Player p, Difficulty difficulty)
    {
        double by = BaselineYOf(p);
        var targets = Enumerable.Range(0, Coins).Where(k => OnBoard(board, k) && (ColourOf(k) == p || k == Queen)).ToList();
        var candidates = new List<(int X, int Angle, int Power)>();
        int perPair = difficulty == Difficulty.Hard ? 5 : 2;
        int[] powers = difficulty == Difficulty.Hard ? [2, 3, 4] : [3];
        foreach (int k in targets)
        {
            var c = CoinAt(board, k);
            foreach (var pocket in Pockets)
            {
                double ux = pocket.X - c.X, uy = pocket.Y - c.Y, ul = Math.Sqrt(ux * ux + uy * uy);
                ux /= ul; uy /= ul;
                double gx = c.X - ux * (CoinRadius + StrikerRadius), gy = c.Y - uy * (CoinRadius + StrikerRadius);
                // Straight at the ghost spot, or off a cushion: aim at its mirror image across the
                // side cushions, the far one or your own back one (how coins behind the baseline are hit).
                double wall = CarromPhysics.Half - StrikerRadius;
                var mirrors = new (double X, double Y, int Flip)[] { (gx, gy, 0), (-2 * wall - gx, gy, 1), (2 * wall - gx, gy, 1), (gx, 2 * wall - gy, 2), (gx, -2 * wall - gy, 2) };
                foreach (var (mx, my, flip) in mirrors)
                {
                    var spots = new List<(double Cos, int X)>();
                    for (int x = (int)-BaselineHalf; x <= BaselineHalf; x += 13)
                    {
                        double dx = mx - x, dy = my - by, dl = Math.Sqrt(dx * dx + dy * dy);
                        if (flip == 1) dx = -dx; else if (flip == 2) dy = -dy; // the heading after the bounce
                        double cos = (dx * ux + dy * uy) / dl;
                        if (cos > 0.35) spots.Add((cos, x));
                    }
                    // The straightest few, spread along the baseline (the very straightest can follow the coin in).
                    var chosen = new List<int>();
                    foreach (var spot in spots.OrderByDescending(s => s.Cos))
                    {
                        if (chosen.Count >= (flip == 0 ? perPair : (perPair + 1) / 2)) break;
                        if (chosen.Any(x => Math.Abs(x - spot.X) < 40)) continue;
                        chosen.Add(spot.X);
                    }
                    foreach (int x in chosen)
                    {
                        int angle = AngleTo((x, by), (mx, my));
                        foreach (int pw in powers) candidates.Add((x, angle, pw));
                        if (flip != 0 && !powers.Contains(4)) candidates.Add((x, angle, 4)); // a bank needs more pace
                    }
                }
            }
        }
        // A break, or a hard shot into the pack when nothing lines up.
        candidates.Add((0, AngleTo((0, by), (0, 0)), 5));

        var scored = new List<((int X, int Angle, int Power) Shot, double Score)>();
        foreach (var shot in candidates)
        {
            var trial = board.Clone();
            PlaceStriker(trial, p, shot.X);
            if (!StrikerClear(trial)) continue;
            scored.Add((shot, ScoreShot(trial, p, shot.Angle, shot.Power)));
        }
        if (scored.Count == 0)
        {
            // Nothing lines up from a clear spot: any clear spot, straight up the board.
            for (int x = 0; x <= BaselineHalf; x += 9)
                foreach (int sx in new[] { x, -x })
                {
                    var trial = board.Clone();
                    PlaceStriker(trial, p, sx);
                    if (StrikerClear(trial)) return (sx, AngleTo((sx, by), (sx, 0)), 3);
                }
            return (0, AngleTo((0, by), (0, 0)), 3);
        }
        var ranked = scored.OrderByDescending(s => s.Score).ToList();
        // Easy picks among the best few; anyone with nothing good picks among the best few too, so two
        // players stuck with an awkward board don't repeat the same shot for ever.
        var pick = difficulty == Difficulty.Easy || ranked[0].Score <= 5
            ? ranked[_random.Next(Math.Min(5, ranked.Count))].Shot
            : ranked[0].Shot;
        int wobble = difficulty switch { Difficulty.Easy => 250, Difficulty.Medium => 60, _ => 15 };
        if (wobble > 0) pick.Angle = (pick.Angle + _random.Next(-wobble, wobble + 1) + 36000) % 36000;
        return pick;
    }

    private static double ScoreShot(Board trial, Player p, int angle, int power)
    {
        var target = TargetFor(StrikerAt(trial), angle);
        var (discs, which) = Simulate(trial, target, power);
        double score = 0;
        bool own = false, queen = false;
        for (int i = 0; i < which.Length - 1; i++)
        {
            if (discs[i].Live) continue;
            int k = which[i];
            if (k == Queen) { queen = true; continue; }
            if (ColourOf(k) == p) { own = true; score += 100; } else score -= 70;
        }
        bool pending = QueenState(trial) == 1 && QueenHolder(trial) == p;
        if (queen) score += own ? 150 : 30;
        if (pending) score += own ? 150 : -30; // cover the queen now, or she goes back
        if (!discs[^1].Live) score -= 250;
        int ownLeft = 0;
        for (int i = 0; i < which.Length - 1; i++) if (discs[i].Live && ColourOf(which[i]) == p) ownLeft++;
        if (own && ownLeft == 0 && QueenState(trial) != 2 && !queen && !pending) score -= 300; // the last coin before the queen: a foul
        // Leave your coins nearer the pockets rather than the cushions' middles: a little for every coin still close to one.
        for (int i = 0; i < which.Length - 1; i++)
        {
            if (!discs[i].Live || ColourOf(which[i]) != p) continue;
            double best = double.MaxValue;
            foreach (var pk in Pockets) best = Math.Min(best, Math.Sqrt((discs[i].X - pk.X) * (discs[i].X - pk.X) + (discs[i].Y - pk.Y) * (discs[i].Y - pk.Y)));
            score += Math.Max(0, 200 - best) * 0.02;
        }
        return score;
    }

    // ── Prompts and notation ────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove) => DescribePhase(board, toMove, p => p == Player.X ? "White" : "Black");

    public string? DescribePhase(Board board, Player toMove, Func<Player, string> name)
    {
        if (!CanAct(board, toMove)) return null;
        var result = (Outcome)board.GetCount(ResultCell);
        string news = board[ResultCell] == Player.None ? "" :
            result.HasFlag(Outcome.StrikerFoul) ? "Foul: the striker went in. " :
            result.HasFlag(Outcome.LastCoinFoul) ? "Foul: the last coin went before the queen was covered. " :
            result.HasFlag(Outcome.QueenPending) ? "The queen is down: pocket one of your coins now to cover it. " :
            result.HasFlag(Outcome.QueenCovered) ? "The queen is covered. " :
            result.HasFlag(Outcome.QueenReturned) ? "The queen wasn't covered and is back in the centre. " :
            result.HasFlag(Outcome.Again) ? "Shoot again. " : "";
        string colour = toMove == Player.X ? "white" : "black";
        string left = $"{Counted.Of(Left(board, toMove), colour + " coin")} left";
        if (!StrikerClear(board)) return $"{news}Move the striker along your baseline: it's sitting on a coin.";
        return Aim(board) is null
            ? $"{news}Click your baseline to place the striker, then click a coin or a spot to aim. {left}."
            : $"{news}Pick a strength to flick, or adjust the aim and the striker. {left}.";
    }

    public string? DescribeResult(Board board, Func<Player, string> name)
    {
        var w = CheckResult(board) == GameResult.XWins ? Player.X : Player.O;
        return $"{name(w)} cleared their coins with {Left(board, w.Next())} of {name(w.Next())}'s left.";
    }

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (IsShoot(from))
        {
            var downs = Enumerable.Range(0, Coins).Where(k => OnBoard(before, k) && !OnBoard(after, k)).ToList();
            var result = (Outcome)after.GetCount(ResultCell);
            string power = PowerNames[from - ShootFrom - 1].ToLowerInvariant();
            int own = Enumerable.Range(0, Coins).Count(k => ColourOf(k) == mover && OnBoard(before, k) && !OnBoard(after, k));
            int opp = Enumerable.Range(0, Coins).Count(k => ColourOf(k) == mover.Next() && OnBoard(before, k) && !OnBoard(after, k));
            var parts = new List<string>();
            string mine = mover == Player.X ? "white" : "black", theirs = mover == Player.X ? "black" : "white";
            if (own > 0) parts.Add($"pocketed {own} {mine}");
            if (opp > 0) parts.Add($"sank {opp} {theirs} for the other side");
            if (result.HasFlag(Outcome.QueenCovered)) parts.Add("covered the queen");
            else if (result.HasFlag(Outcome.QueenPending)) parts.Add("pocketed the queen");
            else if (result.HasFlag(Outcome.QueenReturned)) parts.Add("the queen went back");
            if (result.HasFlag(Outcome.StrikerFoul)) parts.Add("foul: striker in");
            if (result.HasFlag(Outcome.LastCoinFoul)) parts.Add("foul: last coin before the queen");
            return $"A {power} shot" + (parts.Count > 0 ? ": " + string.Join(", ", parts) : "");
        }
        if (IsPlace(from) || to / Size is 25 or 26) return "Placed the striker";
        if (IsAim(from) || to == AimCell || to % Size is 25 or < AimGrid) return "Aimed";
        return null;
    }
}
