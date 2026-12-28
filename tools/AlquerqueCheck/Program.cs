using static BoardGames.App.Core.Services.JumpChainRules;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using System.Numerics;
using static BoardGames.App.Core.Services.AlquerqueRules;

if (args is ["play"] or ["baseline"])
{
    Matches.Run(args[0] == "baseline");
    return;
}
if (args is not ["export" or "analyse", _])
    throw new ArgumentException("Use play, baseline, export FILE or analyse FILE");
var table = new Solver();
for (int n = 2; n <= 5; n++) table.Solve(n);
if (args[0] == "export")
{
    table.Export(args[1]);
    return;
}
Console.WriteLine("level\tseed\tply\trun\tmover\tX\tO\tquiet\tchain\tplayed\twinning\tbudget");
foreach (var line in File.ReadLines(args[1]).Order(StringComparer.Ordinal))
{
    var fields = line.Split(' ');
    if (fields.Length != 4 || fields[2] != "Draw") continue;
    var rules = new AlquerqueRules();
    var board = new Board(new BoardConfiguration(6, 6));
    rules.InitializeBoard(board);
    int ply = 0, run = 0;
    Player last = Player.None;
    foreach (int move in fields[3].Split(',').Select(int.Parse))
    {
        ply++;
        var p = ToMove(board);
        int count = Grid.Points.Count(i => board[i] != Player.None);

        int value = count <= 5 ? table.Read(board) : 0;
        var winner = value > 0 ? p : value == 0 ? Player.None : p == Player.X ? Player.O : Player.X;
        run = winner == last ? run + 1 : 1;
        last = winner;
        var next = board.Clone();
        rules.ExecuteMove(next, move / 10000 - 1, move % 10000, p);
        if (value > 0 && table.Read(next) * (ToMove(next) == p ? 1 : -1) <= 0)
        {
            var wins = new List<string>();
            foreach (int f in rules.GetAvailableMoves(board, p))
                foreach (int t in rules.GetValidDestinations(board, f, p))
                {
                    var b = board.Clone();
                    rules.ExecuteMove(b, f, t, p);
                    if (table.Read(b) * (ToMove(b) == p ? 1 : -1) > 0) wins.Add($"{f}-{t}");
                }
            string Pieces(Player side) => string.Join(',', Grid.Points.Where(i => board[i] == side));
            Console.WriteLine(string.Join("\t", fields[0], fields[1], ply, run, p, Pieces(Player.X), Pieces(Player.O),
                Quiet(board), Chaining(board), $"{move / 10000 - 1}-{move % 10000}", string.Join(",", wins), value - 1));
        }
        board = next;
    }
    if (rules.CheckResult(board) != GameResult.Draw) throw new InvalidDataException(line);
}

sealed class Solver
{
    // Dense 0..24 coordinates. Rotate and swap colours when passing the turn.
    static readonly int[] Points = Grid.Points.ToArray();
    static readonly int[][] Steps = Points.Select(i => Grid.Neighbours(i).Where(j => j / 6 <= i / 6)
        .Select(j => 1 << Array.IndexOf(Points, j)).ToArray()).ToArray();
    static readonly (int, int)[][] Jumps = Points.Select(i => Grid.Jumps(i)
        .Select(j => (1 << Array.IndexOf(Points, j.Over), 1 << Array.IndexOf(Points, j.To))).ToArray()).ToArray();
    readonly Dictionary<(int, int), int> index = new(1800000);
    readonly List<int> scores = new(1800000);

    static int Flip(int bits)
    {
        int result = 0;
        for (; bits != 0; bits &= bits - 1) result |= 1 << (24 - BitOperations.TrailingZeroCount(bits));
        return result;
    }

    public int Read(Board b)
    {
        int Mask(Player side) => Points.Select((p, i) => b[p] == side ? 1 << i : 0).Sum();
        int us = Mask(Player.X), them = Mask(Player.O), chain = Array.IndexOf(Points, Chaining(b));
        if (ToMove(b) == Player.O)
        {
            (us, them) = (Flip(them), Flip(us));
            if (chain >= 0) chain = 24 - chain;
        }
        if (us == 0) return -1;
        if (chain >= 0) return Capture(us, them, 1 << chain);
        int score = scores[index[(us, them)]];
        return Math.Abs(score) + Quiet(b) <= DrawAfter + 1 ? score : 0;
    }

    // A jump resets the clock. Continue with the landing piece only.
    int Capture(int us, int them, int sources)
    {
        int best = int.MinValue;
        for (; sources != 0; sources &= sources - 1)
        {
            int i = BitOperations.TrailingZeroCount(sources);
            foreach (var (over, to) in Jumps[i])
            {
                if ((them & over) == 0 || ((us | them) & to) != 0) continue;
                if (them == over) return 2;
                int a = us ^ (1 << i) ^ to, b = them ^ over;
                int child = Capture(a, b, to);
                if (child == int.MinValue) child = -scores[index[(Flip(b), Flip(a))]];
                best = Math.Max(best, Math.Sign(child) * 2);
            }
        }
        return best;
    }

    public void Export(string path)
    {
        static int Mirror(int x)
        {
            int m = 0;
            for (int i = 0; i < 25; i++) if ((x & (1 << i)) != 0) m |= 1 << (i + 4 - 2 * (i % 5));
            return m;
        }
        using var file = File.Open(path, FileMode.CreateNew);
        using var stream = new System.IO.Compression.BrotliStream(file, System.IO.Compression.CompressionLevel.SmallestSize);
        foreach (var ((a, b), id) in index.OrderBy(x => BitOperations.PopCount((uint)x.Key.Item1)).ThenBy(x => BitOperations.PopCount((uint)x.Key.Item2)).ThenBy(x => x.Key))
        {
            stream.WriteByte((a, b).CompareTo((Mirror(a), Mirror(b))) > 0 ? (byte)0 : unchecked((byte)scores[id]));
        }

    }

    public void Solve(int n)
    {
        int start = scores.Count;
        void Place(int us, int them, int first, int left)
        {
            if (left == 0)
            {
                if (us == 0 || them == 0) return;
                index.Add((us, them), scores.Count);
                scores.Add(0);
                return;
            }
            for (int i = first; i <= 25 - left; i++)
            {
                Place(us | (1 << i), them, i + 1, left - 1);
                Place(us, them | (1 << i), i + 1, left - 1);
            }
        }
        Place(0, 0, 0, n);
        var edges = new List<int>();
        var pending = new List<(int id, int begin, int end)>();
        foreach (var ((us, them), id) in index)
        {
            if (id < start) continue;
            int result = Capture(us, them, us);
            if (result != int.MinValue) { scores[id] = result; continue; }
            int begin = edges.Count;
            for (int bits = us; bits != 0; bits &= bits - 1)
            {
                int i = BitOperations.TrailingZeroCount(bits);
                foreach (int to in Steps[i])
                    if (((us | them) & to) == 0) edges.Add(index[(Flip(them), Flip(us ^ (1 << i) ^ to))]);
            }
            if (begin == edges.Count) scores[id] = -1;
            else pending.Add((id, begin, edges.Count));
        }

        // Magnitude minus one is the quiet budget needed to force the result.
        // Blockade precedes the draw check, a jump needs one move left.
        for (int budget = 1; budget <= DrawAfter; budget++)
        {
            bool changed = false;
            foreach (var (id, begin, end) in pending)
            {
                if (scores[id] != 0) continue;
                bool loss = true;
                for (int j = begin; j < end; j++)
                {
                    int child = scores[edges[j]];
                    if (child < 0 && -child <= budget) { scores[id] = budget + 1; loss = false; break; }
                    if (child <= 0 || child > budget) loss = false;
                }
                if (loss) scores[id] = -budget - 1;
                changed |= scores[id] != 0;
            }
            if (!changed && budget >= 2) break;
        }
    }
}
