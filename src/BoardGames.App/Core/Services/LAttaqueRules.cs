using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// L'Attaque, Hermance Edan's game of hidden ranks (patented 1908, sold from 1910): the game Stratego copied.
/// A board 9 files (a–i) by 10 ranks, with three two-square lakes across the middle (b, e and h on ranks 5–6).
/// Red (X) holds ranks 1–4 and moves first; Blue (O) holds ranks 7–10. Each side has 36 pieces whose ranks only
/// their owner sees: see <see cref="Army"/>.
/// <list type="number">
/// <item><b>Setup:</b> Red, then Blue, arranges their army: <see cref="ShuffleBase"/> deals a fresh arrangement
/// (one encoded move, the seed in it, so it replays exactly), and clicking one of your pieces then another swaps
/// them. <see cref="ReadyMove"/> ends your setup; you must shuffle at least once first, so no army starts in a
/// layout everyone knows.</item>
/// <item><b>Moving:</b> one square up, down or across, never into a lake. Mines and the Flag never move. Scouts move
/// any distance in a straight line over empty squares.</item>
/// <item><b>Attacking:</b> move onto an enemy piece. Both are revealed; the higher rank wins and an attacker that
/// wins takes the square; equal ranks both go. A Mine destroys any attacker but a Sapper, which clears it. The
/// Spy, attacking, takes the Commander-in-Chief; anything else beats the Spy. Nothing but a Mine or an attacking Spy
/// takes the Commander-in-Chief. A Scout can't take a Scout (both stay), and an attacking Scout that wins goes back
/// to its square.</item>
/// <item><b>Winning:</b> take the enemy Flag, or leave the enemy no move. So that games end, <see cref="QuietLimit"/>
/// moves in a row without a capture is a draw (the app's rule).</item>
/// </list>
/// Cells are a 10×10 grid: row 0 is rank 10, files a–i are columns 0–8, and column 9 keeps the state
/// (<see cref="PhaseCell"/>, <see cref="QuietCell"/>, the shuffled flags and each side's losses). A piece's
/// count is its rank (<see cref="Rank"/>), plus <see cref="MovedBit"/> once it has moved; its <see cref="PieceType"/>
/// is <see cref="PieceType.Concealed"/> until a battle shows it, then <see cref="PieceType.Revealed"/>.
/// </summary>
public sealed class LAttaqueRules : IGameRules, IAiMoveProvider, IMoveNotation, IPhaseDescriber, IGameActions
{
    public GameType Type => GameType.LAttaque;

    public const int Size = 10, Columns = 9, Ranks = 10;
    public const int PhaseCell = 9, QuietCell = 19, ShuffledX = 29, ShuffledO = 39, LostX1 = 49, LostX2 = 59, LostO1 = 69, LostO2 = 79;
    public const int SetupX = 0, SetupO = 1, Playing = 2;
    public const int QuietLimit = 120, MovedBit = 16;
    public const int ShuffleBase = 100_000, MaxSeed = 99_999, ReadyMove = 99_000;

    /// <summary>The ranks, as the cell count holds them.</summary>
    public const int Spy = 1, Scout = 2, Sapper = 3, Sergeant = 4, Lieutenant = 5, Captain = 6, Commandant = 7,
        Colonel = 8, Brigadier = 9, Commander = 10, Mine = 11, Flag = 12;

    /// <summary>Each side's 36 pieces: rank → how many.</summary>
    public static readonly IReadOnlyDictionary<int, int> Army = new Dictionary<int, int>
    {
        [Commander] = 1, [Brigadier] = 1, [Colonel] = 2, [Commandant] = 2, [Captain] = 4, [Lieutenant] = 4,
        [Sergeant] = 4, [Sapper] = 4, [Scout] = 8, [Spy] = 1, [Flag] = 1, [Mine] = 4,
    };

    public static string RankName(int rank) => rank switch
    {
        Spy => "Spy", Scout => "Scout", Sapper => "Sapper", Sergeant => "Sergeant", Lieutenant => "Lieutenant",
        Captain => "Captain", Commandant => "Commandant", Colonel => "Colonel", Brigadier => "Brigadier General",
        Commander => "Commander-in-Chief", Mine => "Mine", Flag => "Flag", _ => "piece",
    };

    private readonly Random _random;

    public LAttaqueRules() : this(new Random()) { }

    public LAttaqueRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    // ── The board ───────────────────────────────────────────────────

    public static int Cell(int file, int rank) => (Ranks - rank) * Size + file;
    public static int FileOf(int cell) => cell % Size;
    public static int RankOf(int cell) => Ranks - cell / Size;
    public static string SquareName(int cell) => $"{(char)('a' + FileOf(cell))}{RankOf(cell)}";
    public static int Parse(string square) => Cell(char.ToLowerInvariant(square[0]) - 'a', int.Parse(square[1..]));

    public static bool IsLake(int cell) => RankOf(cell) is 5 or 6 && FileOf(cell) is 1 or 4 or 7;
    public static bool IsSquare(int cell) => cell >= 0 && cell < Size * Size && FileOf(cell) < Columns && !IsLake(cell);
    public static bool OnBoard(int cell) => cell >= 0 && cell < Size * Size && FileOf(cell) < Columns;

    public static readonly IReadOnlyList<int> AllSquares = Enumerable.Range(0, Size * Size).Where(IsSquare).ToArray();

    /// <summary>A side's home: the four ranks it sets up on.</summary>
    public static bool InHome(int cell, Player side) => IsSquare(cell) && (side == Player.X ? RankOf(cell) <= 4 : RankOf(cell) >= 7);

    public static IEnumerable<int> Home(Player side) => AllSquares.Where(c => InHome(c, side));

    public static int Rank(Board board, int cell) => board.GetCount(cell) & 15;
    public static bool HasMoved(Board board, int cell) => (board.GetCount(cell) & MovedBit) != 0;
    public static bool IsRevealed(Board board, int cell) => board.GetPiece(cell) == PieceType.Revealed;
    public static int Phase(Board board) => board.GetCount(PhaseCell);
    private static int ShuffledCell(Player p) => p == Player.X ? ShuffledX : ShuffledO;
    public static bool HasShuffled(Board board, Player p) => board.GetCount(ShuffledCell(p)) > 0;

    private static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;

    private static readonly (int Dr, int Dc)[] Directions = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private static int Step(int cell, int dr, int dc)
    {
        int r = cell / Size + dr, c = cell % Size + dc;
        return r < 0 || r >= Ranks || c < 0 || c >= Columns ? -1 : r * Size + c;
    }

    /// <summary>How many of each rank a side has lost: two cells of six 4-bit counters.</summary>
    public static int Lost(Board board, Player side, int rank)
    {
        int cell = side == Player.X ? (rank <= 6 ? LostX1 : LostX2) : (rank <= 6 ? LostO1 : LostO2);
        return (board.GetCount(cell) >> (4 * ((rank - 1) % 6))) & 15;
    }

    private static void AddLost(Board board, Player side, int rank)
    {
        int cell = side == Player.X ? (rank <= 6 ? LostX1 : LostX2) : (rank <= 6 ? LostO1 : LostO2);
        board.SetCount(cell, board.GetCount(cell) + (1 << (4 * ((rank - 1) % 6))));
    }

    // ── Setup ───────────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        // Both armies start in a fixed layout, so a game replays from its moves; each side must shuffle before it's ready.
        Deploy(board, Player.X, new Random(1));
        Deploy(board, Player.O, new Random(2));
        board.SetCount(PhaseCell, SetupX);
    }

    /// <summary>
    /// A sensible random army: the Flag on the back rank, Mines beside and in front of it where they fit, the
    /// rest dealt at random, with the Scouts and Sappers more often forward.
    /// </summary>
    private static void Deploy(Board board, Player side, Random random)
    {
        foreach (int c in Home(side)) board.MakeMove(c, Player.None, PieceType.None);
        int back = side == Player.X ? 1 : Ranks, toward = side == Player.X ? 1 : -1;
        var free = new HashSet<int>(Home(side));
        void Put(int cell, int rank) { board.MakeMove(cell, side, PieceType.Concealed); board.SetCount(cell, rank); free.Remove(cell); }

        int flag = Cell(random.Next(Columns), back);
        Put(flag, Flag);
        int mines = Army[Mine];
        var guards = new[] { Step(flag, 0, -1), Step(flag, 0, 1), Step(flag, -toward, 0) }
            .Where(c => c >= 0 && free.Contains(c)).OrderBy(_ => random.Next()).Take(random.Next(2, 4)).ToList();
        foreach (int g in guards) { Put(g, Mine); mines--; }
        var rest = new List<int>();
        foreach (var (rank, n) in Army)
            if (rank is not Flag and not Mine) rest.AddRange(Enumerable.Repeat(rank, n));
        rest.AddRange(Enumerable.Repeat(Mine, mines));
        // Front ranks first, the lighter pieces weighted towards them.
        var order = free.OrderByDescending(c => toward * RankOf(c) + random.NextDouble() * 2.5).ToList();
        var pieces = rest.OrderBy(r => (r is Scout or Sapper or Sergeant ? 0 : r is Mine ? 2.2 : 1.2) + random.NextDouble() * 1.6).ToList();
        for (int k = 0; k < order.Count; k++) Put(order[k], pieces[k]);
    }

    // ── Moves ───────────────────────────────────────────────────────

    public static bool CanMovePiece(int rank) => rank is not Mine and not Flag and > 0;

    /// <summary>Where the piece on <paramref name="from"/> can go in play: empty squares, or an enemy to attack.</summary>
    private static IEnumerable<int> PlayDestinations(Board board, int from, Player p)
    {
        int rank = Rank(board, from);
        if (!CanMovePiece(rank)) yield break;
        foreach (var (dr, dc) in Directions)
        {
            int at = from;
            while (true)
            {
                at = Step(at, dr, dc);
                if (at < 0 || IsLake(at) || board[at] == p) break;
                yield return at;
                if (board[at] != Player.None || rank != Scout) break;
            }
        }
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || CheckResult(board, player) != GameResult.InProgress) return [];
        return Phase(board) switch
        {
            SetupX => player == Player.X ? Home(Player.X).ToArray() : [],
            SetupO => player == Player.O ? Home(Player.O).ToArray() : [],
            _ => AllSquares.Where(c => board[c] == player && PlayDestinations(board, c, player).Any()).ToArray(),
        };
    }

    private static bool Arranging(Board board, Player p) => Phase(board) == (p == Player.X ? SetupX : SetupO);

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board)) return [];
        if (Arranging(board, player))
        {
            if (from >= ShuffleBase && from <= ShuffleBase + MaxSeed) return [Home(player).First()];
            if (from == ReadyMove) return HasShuffled(board, player) ? [Home(player).First()] : [];
            return InHome(from, player) ? Home(player).Where(c => c != from).ToArray() : [];
        }
        if (Phase(board) != Playing || !IsSquare(from) || board[from] != player) return [];
        return PlayDestinations(board, from, player).ToArray();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) return;
        if (Arranging(board, player))
        {
            if (from == ReadyMove) board.SetCount(PhaseCell, Phase(board) + 1);
            else if (from >= ShuffleBase)
            {
                Deploy(board, player, new Random(from - ShuffleBase));
                board.SetCount(ShuffledCell(player), 1);
            }
            else
            {
                int a = board.GetCount(from), b = board.GetCount(to);
                board.SetCount(from, b);
                board.SetCount(to, a);
            }
            return;
        }
        Attack(board, from, to, player);
    }

    /// <summary>A move, or a battle when the square holds an enemy.</summary>
    private static void Attack(Board board, int from, int to, Player player)
    {
        int mine = board.GetCount(from) | MovedBit;
        int a = mine & 15;
        if (board[to] == Player.None)
        {
            board.MakeMove(to, player, board.GetPiece(from));
            board.SetCount(to, mine);
            Clear(board, from);
            board.SetCount(QuietCell, board.GetCount(QuietCell) + 1);
            return;
        }
        var foe = board[to];
        int theirs = board.GetCount(to), d = theirs & 15;
        var outcome = Outcome(a, d);
        board.SetCount(QuietCell, outcome == Result.Neither ? board.GetCount(QuietCell) + 1 : 0); // only a capture counts
        switch (outcome)
        {
            case Result.AttackerWins:
                AddLost(board, foe, d);
                if (a == Scout && d != Flag)
                {
                    // A Scout reports back: the defender is gone, the Scout stays where it was.
                    Clear(board, to);
                    board.MakeMove(from, player, PieceType.Revealed);
                    board.SetCount(from, mine);
                    break;
                }
                board.MakeMove(to, player, PieceType.Revealed);
                board.SetCount(to, mine);
                Clear(board, from);
                break;
            case Result.DefenderWins:
                AddLost(board, player, a);
                Clear(board, from);
                board.MakeMove(to, foe, PieceType.Revealed);
                break;
            case Result.Both:
                AddLost(board, player, a);
                AddLost(board, foe, d);
                Clear(board, from);
                Clear(board, to);
                break;
            case Result.Neither:
                board.MakeMove(from, player, PieceType.Revealed);
                board.SetCount(from, mine);
                board.MakeMove(to, foe, PieceType.Revealed);
                break;
        }
    }

    private static void Clear(Board board, int cell)
    {
        board.MakeMove(cell, Player.None, PieceType.None);
        board.SetCount(cell, 0);
    }

    public enum Result { AttackerWins, DefenderWins, Both, Neither }

    /// <summary>What happens when a piece of rank <paramref name="a"/> attacks one of rank <paramref name="d"/>.</summary>
    public static Result Outcome(int a, int d) => (a, d) switch
    {
        (_, Flag) => Result.AttackerWins,
        (Sapper, Mine) => Result.AttackerWins,
        (_, Mine) => Result.DefenderWins,
        (Spy, Commander) => Result.AttackerWins,
        (Scout, Scout) => Result.Neither,
        _ when a == d => Result.Both,
        _ when a > d => Result.AttackerWins,
        _ => Result.DefenderWins,
    };

    // ── The end ─────────────────────────────────────────────────────

    public static bool HasFlag(Board board, Player p) => AllSquares.Any(c => board[c] == p && Rank(board, c) == Flag);

    private static bool CanPlay(Board board, Player p) => AllSquares.Any(c => board[c] == p && PlayDestinations(board, c, p).Any());

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || Phase(board) != Playing) return GameResult.InProgress;
        if (!HasFlag(board, Player.O)) return GameResult.XWins;
        if (!HasFlag(board, Player.X)) return GameResult.OWins;
        bool x = CanPlay(board, Player.X), o = CanPlay(board, Player.O);
        if (!x && !o) return GameResult.Draw;
        if (!o) return GameResult.XWins;
        if (!x) return GameResult.OWins;
        return board.GetCount(QuietCell) >= QuietLimit ? GameResult.Draw : GameResult.InProgress;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    /// <summary>Lost material, from <paramref name="maximizer"/>'s side: public knowledge only.</summary>
    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int score = 0;
        foreach (var (rank, _) in Army)
            score += Value(rank) * (Lost(board, Opponent(maximizer), rank) - Lost(board, maximizer, rank));
        return score;
    }

    private static int Value(int rank) => rank switch
    {
        Flag => 1000, Commander => 100, Brigadier => 80, Colonel => 60, Commandant => 45, Captain => 32,
        Lieutenant => 22, Sergeant => 15, Sapper => 24, Scout => 9, Spy => 40, Mine => 18, _ => 0,
    };

    // ── Computer play ───────────────────────────────────────────────
    // The computer plays fair: of enemy pieces it knows only what a player at the table would. A revealed piece's
    // rank, which pieces have moved (so aren't Mines or the Flag), and what each side has lost.

    /// <summary>The enemy ranks still hidden somewhere: the army, less losses, less pieces already revealed.</summary>
    private static Dictionary<int, int> Unseen(Board board, Player enemy)
    {
        var left = Army.ToDictionary(kv => kv.Key, kv => kv.Value - Lost(board, enemy, kv.Key));
        foreach (int c in AllSquares)
            if (board[c] == enemy && IsRevealed(board, c)) left[Rank(board, c)]--;
        return left;
    }

    /// <summary>
    /// The chance of each rank for the hidden enemy piece on <paramref name="cell"/>. Mines and the Flag are among the
    /// pieces that have never moved; the rest are spread over every hidden piece. The Flag is far likelier near the
    /// back, so a back-rank piece carries more of its chance (a rough prior, not exact).
    /// </summary>
    private static Dictionary<int, double> Guess(Board board, int cell, Dictionary<int, int> unseen)
    {
        var enemy = board[cell];
        int still = 0, moved = 0;
        foreach (int c in AllSquares)
            if (board[c] == enemy && !IsRevealed(board, c)) { if (HasMoved(board, c)) moved++; else still++; }
        int immobile = unseen.Where(kv => !CanMovePiece(kv.Key)).Sum(kv => Math.Max(0, kv.Value));
        int mobile = Math.Max(1, moved + still - immobile);
        var odds = new Dictionary<int, double>();
        bool hasMoved = HasMoved(board, cell);
        double share = hasMoved || still == 0 ? 1 : Math.Max(0, still - immobile) / (double)still;
        foreach (var (rank, n) in unseen)
        {
            if (n <= 0) continue;
            if (CanMovePiece(rank)) odds[rank] = share * n / mobile;
            else if (!hasMoved && still > 0) odds[rank] = n / (double)still;
        }
        if (odds.TryGetValue(Flag, out double flag))
        {
            int depth = enemy == Player.X ? RankOf(cell) : Ranks + 1 - RankOf(cell); // 1 = its back rank
            odds[Flag] = flag * (depth == 1 ? 3 : depth == 2 ? 1 : 0.15);
        }
        double total = odds.Values.Sum();
        return total <= 0 ? [] : odds.ToDictionary(kv => kv.Key, kv => kv.Value / total);
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board) || CheckResult(board, player) != GameResult.InProgress) return null;
        if (Arranging(board, player))
        {
            if (!HasShuffled(board, player)) return (ShuffleBase + _random.Next(1, MaxSeed) + 1) * 10000 + Home(player).First();
            return (ReadyMove + 1) * 10000 + Home(player).First();
        }
        var unseen = Unseen(board, Opponent(player));
        double noise = difficulty switch { Difficulty.Easy => 60, Difficulty.Medium => 25, _ => 2 };

        var scored = new List<(int From, int To, double Score)>();
        foreach (int from in AllSquares.Where(c => board[c] == player))
        {
            int rank = Rank(board, from);
            foreach (int to in PlayDestinations(board, from, player))
                scored.Add((from, to, Score(board, from, to, rank, player, unseen) + _random.NextDouble() * noise));
        }
        if (scored.Count == 0) return null;
        scored.Sort((a, b) => b.Score.CompareTo(a.Score));
        var best = difficulty == Difficulty.Hard ? LookAhead(board, player, unseen, scored.Take(8).ToList()) : (scored[0].From, scored[0].To);
        return (best.From + 1) * 10000 + best.To;
    }

    /// <summary>
    /// Hard's search: each candidate move tried against <see cref="Samples"/> guesses at the hidden enemy ranks (each
    /// consistent with all that's known), answered by the opponent's best capture in that guess. The move with the
    /// best material on average wins, with the quick score to break near-ties. No real hidden rank is looked at.
    /// </summary>
    private (int From, int To) LookAhead(Board board, Player me, Dictionary<int, int> unseen, List<(int From, int To, double Score)> candidates)
    {
        const int Samples = 12;
        var totals = new double[candidates.Count];
        for (int s = 0; s < Samples; s++)
        {
            var world = Imagine(board, Opponent(me), unseen);
            int now = Material(world, me);
            for (int k = 0; k < candidates.Count; k++)
            {
                var after = world.Clone();
                Attack(after, candidates[k].From, candidates[k].To, me);
                if (Phase(after) == Playing) BestCapture(after, Opponent(me));
                totals[k] += Material(after, me) - now;
            }
        }
        int pick = 0;
        double top = double.MinValue;
        for (int k = 0; k < candidates.Count; k++)
        {
            double value = totals[k] / Samples + 0.25 * candidates[k].Score;
            if (value > top) { top = value; pick = k; }
        }
        return (candidates[pick].From, candidates[pick].To);
    }

    /// <summary>A copy of the board with the enemy's hidden ranks dealt at random, as <see cref="Guess"/> would weigh them.</summary>
    private Board Imagine(Board board, Player enemy, Dictionary<int, int> unseen)
    {
        var world = board.Clone();
        var still = new List<int>();
        var all = new List<int>();
        foreach (int c in AllSquares)
            if (board[c] == enemy && !IsRevealed(board, c)) { all.Add(c); if (!HasMoved(board, c)) still.Add(c); }
        var free = new HashSet<int>(all);
        void Deal(int cell, int rank) { world.SetCount(cell, (world.GetCount(cell) & MovedBit) | rank); free.Remove(cell); }

        // The Flag, likeliest at the back; then the Mines among the pieces that have never moved.
        if (unseen.GetValueOrDefault(Flag) > 0 && still.Count > 0)
        {
            double Weight(int c) { int depth = enemy == Player.X ? RankOf(c) : Ranks + 1 - RankOf(c); return depth == 1 ? 3 : depth == 2 ? 1 : 0.15; }
            double roll = _random.NextDouble() * still.Sum(Weight);
            int flag = still.First(c => (roll -= Weight(c)) <= 0 || c == still[^1]);
            Deal(flag, Flag);
        }
        foreach (int c in still.Where(free.Contains).OrderBy(_ => _random.Next()).Take(Math.Max(0, unseen.GetValueOrDefault(Mine))).ToList())
            Deal(c, Mine);
        var rest = unseen.Where(kv => CanMovePiece(kv.Key)).SelectMany(kv => Enumerable.Repeat(kv.Key, Math.Max(0, kv.Value))).OrderBy(_ => _random.Next()).ToList();
        int i = 0;
        foreach (int c in free.ToList()) Deal(c, i < rest.Count ? rest[i++] : Scout);
        return world;
    }

    /// <summary>Plays <paramref name="side"/>'s most profitable capture, if any gains material.</summary>
    private static void BestCapture(Board world, Player side)
    {
        Board? best = null;
        int bestGain = 0, before = Material(world, side);
        foreach (int from in AllSquares)
        {
            if (world[from] != side) continue;
            foreach (int to in PlayDestinations(world, from, side))
            {
                if (world[to] == Player.None) continue;
                var copy = world.Clone();
                Attack(copy, from, to, side);
                int gain = Material(copy, side) - before;
                if (gain > bestGain) { bestGain = gain; best = copy; }
            }
        }
        if (best is null) return;
        foreach (int c in AllSquares) { world.MakeMove(c, best[c], best.GetPiece(c)); world.SetCount(c, best.GetCount(c)); }
    }

    /// <summary>Material from <paramref name="me"/>'s side, with a lost Flag the whole game.</summary>
    private static int Material(Board board, Player me)
    {
        int score = 0;
        bool myFlag = false, theirFlag = false;
        foreach (int c in AllSquares)
        {
            if (board[c] == Player.None) continue;
            int rank = Rank(board, c);
            if (rank == Flag) { if (board[c] == me) myFlag = true; else theirFlag = true; continue; }
            score += board[c] == me ? Value(rank) : -Value(rank);
        }
        return score + (myFlag ? 0 : -5000) + (theirFlag ? 0 : 5000);
    }

    private static double Score(Board board, int from, int to, int rank, Player me, Dictionary<int, int> unseen)
    {
        var enemy = Opponent(me);
        if (board[to] == enemy)
        {
            double battle = AttackValue(board, from, rank, to, unseen);
            // Throwing a Scout at an unknown piece to find out what it is.
            if (rank == Scout && !IsRevealed(board, to)) battle += 12;
            // The longer nothing has been taken, the more a fight is worth: games mustn't stall into draws.
            battle += board.GetCount(QuietCell) * 0.4;
            return battle;
        }
        // A quiet move: forward a little, towards known weaker pieces, away from known stronger ones.
        double score = (RankOf(to) - RankOf(from)) * (me == Player.X ? 1 : -1) * (rank is Scout or Sapper ? 3 : 1.5)
            * (1 + board.GetCount(QuietCell) / 30.0);
        if (rank is Commander or Brigadier or Spy) score -= 2; // keep the big guns and the Spy home early on
        foreach (var (dr, dc) in Directions)
        {
            int n = Step(to, dr, dc);
            if (n < 0 || board[n] != enemy || !IsRevealed(board, n)) continue;
            if (Outcome(Rank(board, n), rank) is Result.AttackerWins or Result.Both) score -= Value(rank) * 0.6;
            else score += 6; // it's in reach and it can't hurt us
        }
        // Get away from a known threat.
        foreach (var (dr, dc) in Directions)
        {
            int n = Step(from, dr, dc);
            if (n >= 0 && board[n] == enemy && IsRevealed(board, n) && Outcome(Rank(board, n), rank) is Result.AttackerWins)
                score += Value(rank) * 0.5;
        }
        return score;
    }

    /// <summary>The expected gain of the piece on <paramref name="from"/> attacking <paramref name="target"/>, from what's known.</summary>
    private static double AttackValue(Board board, int from, int rank, int target, Dictionary<int, int> unseen)
    {
        var odds = IsRevealed(board, target) ? new Dictionary<int, double> { [Rank(board, target)] = 1 } : Guess(board, target, unseen);
        double score = 0;
        foreach (var (d, p) in odds)
        {
            score += p * Outcome(rank, d) switch
            {
                Result.AttackerWins => Value(d) + (d == Flag ? 600 : 0),
                Result.DefenderWins => -Value(rank),
                Result.Both => Value(d) - Value(rank),
                _ => IsRevealed(board, target) ? -6 : 2, // two Scouts: something learned, the first time
            };
        }
        return score;
    }

    // ── Notation, prompts and buttons ───────────────────────────────

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (Arranging(before, mover))
        {
            if (from == ReadyMove) return "Ready";
            if (from >= ShuffleBase) return "Shuffled the army";
            return $"Swapped {SquareName(from)} and {SquareName(to)}";
        }
        if (before[to] == Player.None) return $"{SquareName(from)}-{SquareName(to)}";
        // A battle: both ranks are now known to both sides.
        int a = Rank(before, from), d = Rank(before, to);
        string verdict = Outcome(a, d) switch
        {
            Result.AttackerWins => d == Flag ? "captures the Flag" : $"takes the {RankName(d)}",
            Result.DefenderWins => d == Mine ? "is blown up by a Mine" : $"loses to the {RankName(d)}",
            Result.Both => $"and the {RankName(d)} both fall",
            _ => "can't take a Scout",
        };
        return $"{SquareName(from)}x{SquareName(to)}: {RankName(a)} {verdict}";
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || CheckResult(board, toMove) != GameResult.InProgress) return null;
        if (Arranging(board, toMove))
            return HasShuffled(board, toMove)
                ? "Swap any two of your pieces by clicking one then the other, or shuffle again. Press Ready when you're done."
                : "Arrange your army: shuffle it, then swap any pieces you like. Only you can see your ranks.";
        if (Phase(board) != Playing) return null;
        return "Move a piece one square (Scouts as far as they like), or attack an enemy piece next to it.";
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!IsValidBoard(board) || !Arranging(board, player)) return [];
        int to = Home(player).First();
        var shuffle = new GameAction(HasShuffled(board, player) ? "Shuffle again" : "Shuffle", ShuffleBase + _random.Next(1, MaxSeed), to,
            Primary: !HasShuffled(board, player));
        return HasShuffled(board, player) ? [shuffle, new GameAction("Ready", ReadyMove, to, Primary: true)] : [shuffle];
    }
}
