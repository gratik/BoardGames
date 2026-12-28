using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;

static class Matches
{
    public static void Run(bool baseline)
    {
        string[] kinds = ["Hard", "Medium"];
#if OLD
        if (!baseline) kinds = [.. kinds, "OldX", "OldO", "MediumX", "MediumO"];
#else
        if (baseline) throw new InvalidOperationException("See README for OldRules.cs");
        kinds = [.. kinds, "MediumX", "MediumO"];
#endif
        var games = from kind in kinds
                    from i in Enumerable.Range(0, kind is "Hard" or "Medium" ? 50 : 25)
                    from batch in new[] { 301, 402, 502, 731 }
                    select (kind, seed: batch * 10000 + i);
        Parallel.ForEach(games, new ParallelOptions { MaxDegreeOfParallelism = 3 }, trial =>
        {
            var (kind, seed) = trial;
            var random = new Random(seed);
            var rules = new AlquerqueRules(random);
#if OLD
            var old = new OldRules(random);
#endif
            var board = new Board(new BoardConfiguration(6, 6));
            rules.InitializeBoard(board);
            var history = new List<int>();
            while (rules.CheckResult(board) == GameResult.InProgress)
            {
                var p = AlquerqueRules.ToMove(board);
                var level = kind == "Medium" || kind == "Medium" + p ? Difficulty.Medium : Difficulty.Hard;
                JumpChainRules ai = rules;
#if OLD
                if (baseline || kind == "Old" + p) ai = old;
#endif
                int m = ai.ChooseAiMove(board, p, level)!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
                history.Add(m);
            }
            Console.WriteLine($"{kind} {seed} {rules.CheckResult(board)} {string.Join(',', history)}");
        });
    }
}
