// Computer-vs-computer checker: plays every game's computer against itself through the real game
// engine and flags games whose computers mostly draw, where one side nearly always wins, that don't
// finish, that think too long, or where Hard fails to beat Medium. Exit code 1 when anything is flagged.
//
//   dotnet run --project tools/BoardGames.CvcCheck -c Release -- [options]
//     --games N        games per matchup (default 20)
//     --only A,B       just these games (GameType names, e.g. Chess,Fanorona)
//     --budget S       stop a matchup after S seconds, once it has played a game (default 90)
//     --strength       also play Hard against Medium, seated both ways
//     --seed N         seed for the rules' and computers' randomness (default 1)
//     --summary FILE   append the Markdown report to FILE (CI passes $GITHUB_STEP_SUMMARY)
//
// See docs/testing.md. Expected results (Tic-Tac-Toe always draws, and so on) live in Expectations below.
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Services.Strategies;

var options = Options.Parse(args);
var games = GameCatalog.All.Where(g => options.Only is null || options.Only.Contains(g.Type)).ToList();
Console.WriteLine($"Playing {games.Count} games, {options.Games} per matchup{(options.Strength ? ", with Hard v Medium" : "")}, seed {options.Seed}…");

var reports = new ConcurrentBag<GameReport>();
var clock = Stopwatch.StartNew();
await Parallel.ForEachAsync(games, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, async (game, _) =>
{
    var report = new GameReport(game);
    report.Balance = await Matchups.PlayAsync(game, Difficulty.Medium, Difficulty.Medium, options.Games, options, report.Problems);
    if (options.Strength && !Expectations.LuckOnly.Contains(game.Type))
    {
        int half = Math.Max(1, options.Games / 2);
        report.HardAsX = await Matchups.PlayAsync(game, Difficulty.Hard, Difficulty.Medium, half, options, report.Problems);
        report.HardAsO = await Matchups.PlayAsync(game, Difficulty.Medium, Difficulty.Hard, half, options, report.Problems);
    }
    report.Judge(options);
    reports.Add(report);
    Console.WriteLine($"  {game.Name,-24} {report.Balance}{(report.Flags.Count > 0 ? "  ⚑ " + string.Join("; ", report.Flags) : "")}");
});

var markdown = Report.Markdown([.. reports.OrderBy(r => r.Game.Name)], options, clock.Elapsed);
if (options.Summary is { } summary) await File.AppendAllTextAsync(summary, markdown);
int flagged = reports.Count(r => r.Flags.Count > 0);
Console.WriteLine(flagged == 0 ? $"\nNo problems in {clock.Elapsed.TotalMinutes:F1} min." : $"\n{flagged} game(s) flagged in {clock.Elapsed.TotalMinutes:F1} min.");
return flagged == 0 ? 0 : 1;

/// <summary>Results expected by the nature of the game, so they aren't flagged. Each says why.</summary>
static class Expectations
{
    /// <summary>Games where both computers playing well should mostly draw.</summary>
    public static readonly Dictionary<GameType, string> Drawish = new()
    {
        [GameType.TicTacToe] = "perfect play is a draw",
        [GameType.AaduPuli] = "both sides defend well: the goats win about 1 game in 4 at Medium, the rest are drawn",
    };

    /// <summary>Games one side should nearly always win when both play well.</summary>
    public static readonly Dictionary<GameType, string> OneSided = new()
    {
        [GameType.CodeBreaker] = "the code breaker always cracks the code; the game is about how many guesses it takes",
        [GameType.Sprouts] = "with 3 spots on the grid, lines rarely seal a spot off, so games run to all 8 lines and the second player draws the last (Medium as the first player wins about 1 in 10)",
    };

    /// <summary>Games where Hard can't be expected to beat Medium clearly.</summary>
    public static readonly Dictionary<GameType, string> HardNoStronger = new()
    {
        [GameType.Knockabout] = "only about 1 turn in 5 offers a choice: on the rest the card drawn leaves one legal move",
        [GameType.Mahjong] = "four-handed, the draw decides most hands: Hard edges its 25% share against three Mediums (about 27–28% over 1,200 games), no more",
        [GameType.LandlordsGame] = "the dice decide nearly everything: buying, saving and paying off notes barely move the result (Hard 46–50% over 400 games with any cash reserve tried)",
    };

    /// <summary>Games with no decisions to make (the dice decide), so Hard can't be stronger.</summary>
    public static readonly HashSet<GameType> LuckOnly = [GameType.SnakesAndLadders, GameType.Goose];
}

sealed record Options(int Games, HashSet<GameType>? Only, int BudgetSeconds, bool Strength, int Seed, string? Summary)
{
    // Games run in parallel and compete for the processor, so move times are rough: a slow move is
    // flagged only well past anything a player would wait for, as a sign of a hang.
    public const double DrawLimit = 0.8, OneSidedLimit = 0.95, SlowMoveSeconds = 30, HardMinimumScore = 0.5;
    public const int MoveCap = 3000;

    public static Options Parse(string[] args)
    {
        int games = 20, budget = 90, seed = 1;
        HashSet<GameType>? only = null;
        bool strength = false;
        string? summary = null;
        for (int i = 0; i < args.Length; i++)
        {
            string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} needs a value");
            switch (args[i])
            {
                case "--games": games = int.Parse(Next()); break;
                case "--only": only = [.. Next().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(Enum.Parse<GameType>)]; break;
                case "--budget": budget = int.Parse(Next()); break;
                case "--strength": strength = true; break;
                case "--seed": seed = int.Parse(Next()); break;
                case "--summary": summary = Next(); break;
                default: throw new ArgumentException($"Unknown option {args[i]}");
            }
        }
        return new Options(Math.Max(1, games), only, budget, strength, seed, summary);
    }
}

/// <summary>Plays each side at its own level: the engine passes one difficulty for both.</summary>
sealed class PerSideAi(IAiPlayer inner, Difficulty x, Difficulty o) : IAiPlayer
{
    // Seats beyond the first two (Hearts, Whist, Mahjong) are always Medium, so "Hard v Medium" seats one Hard.
    private Difficulty For(Player player) => player == Player.X ? x : player == Player.O ? o : Difficulty.Medium;
    public int ChooseMove(Board board, Player player, Difficulty difficulty, IGameRules rules) => inner.ChooseMove(board, player, For(player), rules);
    public int ChooseMove(Board board, Player player, Difficulty difficulty, IGameRules rules, IReadOnlyList<Board> positions) =>
        inner.ChooseMove(board, player, For(player), rules, positions);
    public IReadOnlyList<AiMoveEvaluation> GetMoveEvaluations(Board board, Player player, Difficulty difficulty, IGameRules rules) =>
        inner.GetMoveEvaluations(board, player, For(player), rules);
}

sealed record Tally(Difficulty X, Difficulty O)
{
    public int XWins, OWins, OthersWins, Draws, Unfinished, Played;
    public long Moves;
    public double SlowestMs;
    public bool OutOfTime;

    public double DrawShare => Played == 0 ? 0 : (double)Draws / Played;
    public double TopWinShare => Played == 0 ? 0 : (double)Math.Max(XWins, OWins) / Played;
    public double AverageMoves => Played == 0 ? 0 : (double)Moves / Played;

    public override string ToString() =>
        $"X {XWins} · O {OWins}{(OthersWins > 0 ? $" · others {OthersWins}" : "")} · draws {Draws}{(Unfinished > 0 ? $" · unfinished {Unfinished}" : "")} of {Played} · {AverageMoves:F0} moves · slowest {SlowestMs / 1000:F1}s";
}

static class Matchups
{
    public static async Task<Tally> PlayAsync(GameDescriptor game, Difficulty x, Difficulty o, int count, Options options, List<string> problems)
    {
        var tally = new Tally(x, o);
        var budget = Stopwatch.StartNew();
        for (int g = 0; g < count; g++)
        {
            if (g > 0 && budget.Elapsed.TotalSeconds > options.BudgetSeconds)
            {
                tally.OutOfTime = true;
                break;
            }
            try { await PlayOneAsync(game, x, o, options.Seed * 10_000 + g, tally); }
            catch (Exception ex)
            {
                lock (problems) problems.Add($"{x} v {o}, game {g + 1}: {ex.GetType().Name}: {ex.Message}");
                break;
            }
        }
        return tally;
    }

    private static async Task PlayOneAsync(GameDescriptor game, Difficulty x, Difficulty o, int seed, Tally tally)
    {
        var random = new Random(seed);
        var ai = new AiPlayer([new RandomStrategy(new Random(seed + 1)), new WeightedStrategy(), new MinimaxStrategy()]);
        var rules = Rules(game.Type, random);
        var engine = new GameEngine(new PerSideAi(ai, x, o), [Rules(GameType.TicTacToe, random), rules], NullLogger<GameEngine>.Instance);
        int size = game.BoardSizeFor(0);
        var config = new BoardConfiguration(size, game.WinLength ?? size, game.Depth > 1 ? game.Depth : 1) { Players = game.DefaultPlayers }; // Hearts needs four: the rest are Medium
        await engine.StartGame(game.Type, GameMode.CvC, Difficulty.Medium, config);

        while (engine.Result == GameResult.InProgress && engine.MoveHistory.Count < Options.MoveCap)
        {
            int before = engine.MoveHistory.Count;
            var mover = engine.CurrentPlayer;
            var position = engine.Board.Clone();
            var move = Stopwatch.StartNew();
            await engine.TriggerAiMove();
            tally.SlowestMs = Math.Max(tally.SlowestMs, move.Elapsed.TotalMilliseconds);
            if (engine.MoveHistory.Count == before)
                throw new InvalidOperationException($"the computer found no move after {before} moves");
            // Checked as a human's move is (dice rolls and actions like Pass aren't in the list of pieces to move).
            int played = engine.MoveHistory[before], from = played / 10000 - 1, to = played % 10000;
            bool boardMove = from == -1 || (from >= 0 && from < position.CellCount); // Code Breaker's moves carry the code instead
            if (boardMove && !rules.GetValidDestinations(position, from, mover).Contains(to))
                throw new InvalidOperationException($"the computer ({mover}) played an illegal move, {engine.MoveNotations[before]}, at move {before + 1}");
        }

        tally.Played++;
        tally.Moves += engine.MoveHistory.Count;
        switch (engine.Result)
        {
            case GameResult.XWins: tally.XWins++; break;
            case GameResult.OWins: tally.OWins++; break;
            case GameResult.InProgress: tally.Unfinished++; break;
            case GameResult.Draw: tally.Draws++; break;
            default: tally.OthersWins++; break; // a third or later seat
        }
    }

    // A rules class with its own seeded randomness where it takes one (dice, shuffles, the computer's choices).
    private static IGameRules Rules(GameType type, Random random)
    {
        var rulesType = GameCatalog.Get(type).RulesType;
        return (IGameRules)(rulesType.GetConstructor([typeof(Random)]) is { } seeded
            ? seeded.Invoke([random])
            : Activator.CreateInstance(rulesType)!);
    }
}

sealed class GameReport(GameDescriptor game)
{
    public GameDescriptor Game { get; } = game;
    public Tally Balance { get; set; } = new(Difficulty.Medium, Difficulty.Medium);
    public Tally? HardAsX { get; set; }
    public Tally? HardAsO { get; set; }
    public List<string> Problems { get; } = [];
    public List<string> Flags { get; } = [];

    /// <summary>Hard's share of the points against Medium (a draw is half), seated both ways.</summary>
    public double? HardScore => HardAsX is { Played: > 0 } hx && HardAsO is { Played: > 0 } ho
        ? (hx.XWins + ho.OWins + 0.5 * (hx.Draws + ho.Draws)) / (hx.Played + ho.Played)
        : null;

    public void Judge(Options options)
    {
        Flags.AddRange(Problems);
        var b = Balance;
        if (b.Played == 0) return;
        if (b.DrawShare >= Options.DrawLimit && !Expectations.Drawish.ContainsKey(Game.Type))
            Flags.Add($"mostly draws ({b.DrawShare:P0})");
        if (b.TopWinShare >= Options.OneSidedLimit && b.Played >= 4 && !Expectations.OneSided.ContainsKey(Game.Type) && !Game.Solo) // patience has one side: X solving every deal is the point
            Flags.Add($"one-sided: {(b.XWins > b.OWins ? "X" : "O")} won {b.TopWinShare:P0}");
        foreach (var t in new[] { b, HardAsX, HardAsO })
        {
            if (t is null) continue;
            if (t.Unfinished > 0) Flags.Add($"{t.X} v {t.O}: {t.Unfinished} game(s) not finished after {Options.MoveCap} moves");
            if (t.SlowestMs > Options.SlowMoveSeconds * 1000) Flags.Add($"{t.X} v {t.O}: a move took {t.SlowestMs / 1000:F1}s");
        }
        // With more than two sides at the table a fair share is less than half: Hard should beat its share.
        int sides = Game.Type == GameType.Whist ? 2 : Game.DefaultPlayers; // Whist is two partnerships
        // Dice and shuffles make a few dozen games a rough measure, so Hard is flagged only when it falls
        // clearly short: by more than two standard errors of a fair share over the games played.
        int games = (HardAsX?.Played ?? 0) + (HardAsO?.Played ?? 0);
        double fair = Options.HardMinimumScore * 2 / sides;
        double margin = games > 0 ? 2 * Math.Sqrt(fair * (1 - fair) / games) : 0;
        if (HardScore is { } score && score < fair - margin && !Expectations.HardNoStronger.ContainsKey(Game.Type))
            Flags.Add($"Hard scored only {score:P0} against Medium (under {fair - margin:P0} over {games} games)");
    }
}

static class Report
{
    public static string Markdown(IReadOnlyList<GameReport> reports, Options options, TimeSpan took)
    {
        var md = new StringBuilder();
        int flagged = reports.Count(r => r.Flags.Count > 0);
        md.AppendLine("## Computer-vs-computer check").AppendLine();
        md.AppendLine($"{reports.Count} games, {options.Games} per matchup, seed {options.Seed}, {took.TotalMinutes:F1} min. "
                      + (flagged == 0 ? "**Nothing flagged.**" : $"**{flagged} flagged.**")).AppendLine();
        md.AppendLine("| Game | Medium v Medium: X · O · draws | Avg moves | Slowest move | Hard v Medium | Flags |");
        md.AppendLine("|------|------|------|------|------|------|");
        foreach (var r in reports)
        {
            var b = r.Balance;
            string balance = $"{b.XWins} · {b.OWins}{(b.OthersWins > 0 ? $" (+{b.OthersWins} others)" : "")} · {b.Draws}{(b.Unfinished > 0 ? $" (+{b.Unfinished} unfinished)" : "")}{(b.OutOfTime ? $" ({b.Played} played: out of time)" : "")}";
            string hard = r.HardScore is { } s ? $"{s:P0}" : Expectations.LuckOnly.Contains(r.Game.Type) ? "luck only" : "–";
            double slowest = new[] { b, r.HardAsX, r.HardAsO }.Max(t => t?.SlowestMs ?? 0);
            string flags = r.Flags.Count > 0 ? "⚑ " + string.Join("; ", r.Flags)
                : Expectations.Drawish.TryGetValue(r.Game.Type, out var why) ? $"draws expected: {why}"
                : Expectations.OneSided.TryGetValue(r.Game.Type, out why) ? $"one-sided by design: {why}"
                : Expectations.HardNoStronger.TryGetValue(r.Game.Type, out why) && r.HardScore < Options.HardMinimumScore ? $"Hard ≈ Medium, known: {why}" : "";
            md.AppendLine($"| {r.Game.Name} | {balance} | {b.AverageMoves:F0} | {slowest / 1000:F1}s | {hard} | {flags.Replace("|", "/")} |");
        }
        return md.AppendLine().ToString();
    }
}
