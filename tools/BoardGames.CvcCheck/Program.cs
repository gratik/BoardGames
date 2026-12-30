// Computer-vs-computer checker: plays every game's computer against itself through the real game
// engine and flags games whose computers mostly draw, where one side nearly always wins, that don't
// finish, that think too long, or where Hard fails to beat Medium. Exit code 1 when anything is flagged.
//
//   dotnet run --project tools/BoardGames.CvcCheck -c Release -- [options]
//     --games N        games per matchup (default 20)
//     --only A,B       just these games (GameType names, e.g. Chess,Fanorona)
//     --budget S       stop a matchup after S seconds, once it has played a game (default 90)
//     --strength       Easy and Hard against Medium in every seat
//     --matrix         all configurations with replay checks
//     --trace          print move histories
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
var setups = games.SelectMany(g => Setup.For(g, options.Matrix)).ToList();
var reports = new ConcurrentBag<string>();
int flagged = 0;
await Parallel.ForEachAsync(setups, async (setup, _) =>
{
    var game = setup.Game;
    var seats = Enumerable.Range(1, game.Solo ? 1 : setup.Config.Players).Select(i => (Player)i).ToArray();
    var levels = options.Strength && !Expectations.LuckOnly.Contains(game.Type)
        ? new[] { Difficulty.Medium, Difficulty.Easy, Difficulty.Hard } : [Difficulty.Medium];
    var rows = (from level in levels from seat in seats select new Tally(level, seat)).ToList();
    var flags = new List<string>();
    var timer = Stopwatch.StartNew();
    for (int i = 0; i < options.Games && (i == 0 || timer.Elapsed.TotalSeconds < options.BudgetSeconds); i++)
    {
        int seed = options.Seed * 10000 + i;
        Tally active = rows[0];
        try
        {
            // Complete the whole deal before checking the budget so comparisons stay paired.
            var baseline = await Matchups.PlayOneAsync(setup, active, seed, options);
            foreach (var row in rows)
            {
                active = row;
                row.Add(row.Level == Difficulty.Medium ? baseline : await Matchups.PlayOneAsync(setup, row, seed, options), setup);
            }
        }
        catch (Exception ex)
        {
            flags.Add($"{active.Level} {active.Seat} seed {seed}: {ex.Message}");
            break;
        }
    }
    int sides = PlayOptions.Team(game.Type, seats.Length) ? 2 : seats.Length;
    // A crew wins or loses together, so there is no fair share: Easy and Hard are measured against Medium's own rate.
    bool crew = GameCatalog.Cooperative(game.Type, setup.Config.Variant);
    var b = rows[0];
    if (!game.Solo && b.Finished >= 10)
    {
        if (b.Draws >= Options.DrawLimit * b.Finished && !Expectations.Drawish.ContainsKey(game.Type))
            flags.Add("mostly draws");
        if (!crew && rows.Take(sides).Any(r => r.Wins >= Options.OneSidedLimit * b.Finished) && !Expectations.OneSided.ContainsKey(game.Type))
            flags.Add("one-sided");
        if (crew && rows.All(r => r.Wins == 0)) flags.Add("the crew never wins");
    }
    foreach (var level in levels.Skip(1))
    {
        var trials = rows.Where(r => r.Level == level).ToList();
        int n = trials.Sum(r => r.Finished);
        if (game.Solo || trials.Any(r => r.Finished < 10)) continue;
        double fair = crew ? (double)b.Wins / b.Finished : 1.0 / sides;
        double score = trials.Sum(r => r.Wins + fair * r.Draws) / n;
        // Medium's rate is itself measured, from fewer games, so its own error counts too.
        double margin = 2 * Math.Sqrt(fair * (1 - fair) * (1.0 / n + (crew ? 1.0 / b.Finished : 0)));
        if (level == Difficulty.Easy ? score > fair + margin : score < fair - margin && !Expectations.HardNoStronger.ContainsKey(game.Type))
            flags.Add($"{level} scored {score:P1} vs {fair:P1} expected, seeds {options.Seed * 10000}–{options.Seed * 10000 + b.Played - 1}");
    }
    if (rows.Any(r => r.Unfinished > 0)) flags.Add("unfinished");
    if (rows.Any(r => r.Slowest > Options.SlowMoveSeconds)) flags.Add("slow move");
    if (flags.Count > 0) Interlocked.Increment(ref flagged);
    string notes = string.Join(", ", flags);
    if (Expectations.LuckOnly.Contains(game.Type)) notes += " chance only";
    string line = $"| {setup.Name} | {string.Join("<br>", rows)} | {rows.Max(r => r.Slowest):F2}s | {notes.Replace("|", "/")} |";
    reports.Add(line);
    Console.WriteLine(line);
});
var markdown = $"## Computer matches · {setups.Count} configurations · seed {options.Seed} · {flagged} flagged\n\n" +
    "W/D/L by seat (team results for partners, crew results for games won together). Solo wins are clears. Progress is the mean final count.\n\n" +
    "| Game | Results | Slowest | Notes |\n|---|---|---|---|\n" + string.Join("\n", reports.Order()) + "\n";
if (options.Summary is { } summary) await File.AppendAllTextAsync(summary, markdown);
Console.WriteLine($"{flagged} flagged in {setups.Count} configurations");
return flagged == 0 ? 0 : 1;

sealed record Setup(GameDescriptor Game, BoardConfiguration Config)
{
    public string Name => $"{Game.Name} ({Game.Variants?[Config.Variant].Name ?? Config.Size.ToString()}, depth {Config.Depth}, {(Game.Solo ? 1 : Config.Players)}p)";
    public static IEnumerable<Setup> For(GameDescriptor g, bool matrix)
    {
        foreach (int v in Enumerable.Range(0, matrix ? g.Variants?.Count ?? 1 : 1))
        foreach (int p in matrix ? g.PlayerCountsFor(v) : new[] { g.DefaultPlayers })
        {
            if (matrix && g.Type == GameType.TicTacToe)
            {
                foreach (int n in Enumerable.Range(3, 6))
                foreach (int depth in new[] { 1, n }) yield return new(g, new(n, n, depth));
                continue;
            }
            int size = g.BoardSizeFor(v);
            yield return new(g, new(size, g.WinLength ?? size, Math.Max(1, g.Depth)) { Players = p, Variant = v });
        }
    }
}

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

sealed record Options(int Games, HashSet<GameType>? Only, int BudgetSeconds, bool Strength, int Seed, string? Summary, bool Matrix, bool Trace)
{
    // Games run in parallel and compete for the processor, so move times are rough: a slow move is
    // flagged only well past anything a player would wait for, as a sign of a hang.
    public const double DrawLimit = 0.8, OneSidedLimit = 0.95, SlowMoveSeconds = 30, HardMinimumScore = 0.5;
    public const int MoveCap = 3000;

    public static Options Parse(string[] args)
    {
        int games = 20, budget = 90, seed = 1;
        HashSet<GameType>? only = null;
        bool matrix = false, trace = false, strength = false;
        string? summary = null;
        for (int i = 0; i < args.Length; i++)
        {
            string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} needs a value");
            switch (args[i])
            {
                case "--games": games = int.Parse(Next()); break;
                case "--only": only = [.. Next().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(Enum.Parse<GameType>)]; break;
                case "--budget": budget = int.Parse(Next()); break;
                case "--trace": trace = true; break;
                case "--matrix": matrix = true; break;
                case "--strength": strength = true; break;
                case "--seed": seed = int.Parse(Next()); break;
                case "--summary": summary = Next(); break;
                default: throw new ArgumentException($"Unknown option {args[i]}");
            }
        }
        return new Options(Math.Max(1, games), only, budget, strength, seed, summary, matrix, trace);
    }
}

/// <summary>Plays each side at its own level: the engine passes one difficulty for both.</summary>
sealed class PerSideAi(IAiPlayer inner, Tally row) : IAiPlayer
{
    private Difficulty For(Player player) => player == row.Seat ? row.Level : Difficulty.Medium;
    public int ChooseMove(Board board, Player player, Difficulty difficulty, IGameRules rules) => inner.ChooseMove(board, player, For(player), rules);
    public int ChooseMove(Board board, Player player, Difficulty difficulty, IGameRules rules, IReadOnlyList<Board> positions) =>
        inner.ChooseMove(board, player, For(player), rules, positions);
    public IReadOnlyList<AiMoveEvaluation> GetMoveEvaluations(Board board, Player player, Difficulty difficulty, IGameRules rules) =>
        inner.GetMoveEvaluations(board, player, For(player), rules);
}

sealed record Trial(GameResult Result, int Moves, double Slowest, (string Unit, int Value) Progress);

sealed class Tally(Difficulty level, Player seat)
{
    public Difficulty Level => level;
    public Player Seat => seat;
    public int Wins, Draws, Unfinished, Played;
    public int Finished => Played - Unfinished;
    public double Slowest;
    private long moves, progress;
    private string unit = "";

    public void Add(Trial t, Setup setup)
    {
        Played++;
        moves += t.Moves;
        Slowest = Math.Max(Slowest, t.Slowest);
        unit = t.Progress.Unit;
        progress += t.Progress.Value;
        // A win for a whole crew is a win for every seat in it.
        var winner = t.Result == GameResult.SharedWin ? seat : t.Result.Winner();
        if (t.Result == GameResult.InProgress) Unfinished++;
        else if (t.Result == GameResult.Draw) Draws++;
        else if (winner != Player.None && (winner == seat ||
            PlayOptions.Team(setup.Game.Type, setup.Config.Players) && (int)winner % 2 == (int)seat % 2)) Wins++;
    }

    public override string ToString() =>
        $"{level} {seat} {Wins}/{Draws}/{Finished - Wins - Draws} n={Finished} unfinished={Unfinished}" +
        (Finished < 10 ? " inconclusive" : "") +
        (Played == 0 ? "" : $" {moves / (double)Played:F1} moves" + (unit == "" ? "" : $" {progress / (double)Played:F2} {unit}"));
}

static class Matchups
{
    private static (string, int) Progress(IGameRules rules, Board board) => rules.Type switch
    {
        GameType.Golf => ("cards left", GolfRules.Left(board)),
        GameType.Pyramid => ("cards left", PyramidRules.Left(board)),
        GameType.MahjongSolitaire => ("tiles left", MahjongSolitaireRules.Left(board)),
        GameType.Spider => ("runs cleared", SpiderRules.ClearedCount(board)),
        GameType.PegSolitaire => ("pegs left", PegSolitaireRules.Pegs(board)),
        GameType.Nonogram => ("lines matched", rules.HeuristicEvaluate(board, Player.X)),
        GameType.Minesweeper => ("cells open", rules.HeuristicEvaluate(board, Player.X)),
        GameType.FreeCell => ("cards home", Enumerable.Range(0, 4).Sum(s => FreeCellRules.FoundationRank(board, s))),
        GameType.Klondike => ("cards home", Enumerable.Range(0, 4).Sum(s => KlondikeRules.FoundationRank(board, s))),
        _ => ("", 0)
    };

    public static async Task<Trial> PlayOneAsync(Setup setup, Tally row, int seed, Options options)
    {
        var game = setup.Game;
        var config = setup.Config;
        double slowest = 0;
        var random = new Random(seed);
        var ai = new AiPlayer([new RandomStrategy(new Random(seed + 1)), new WeightedStrategy(new Random(seed + 2)), new MinimaxStrategy()]);
        var rules = Rules(game.Type, random);
        var engine = new GameEngine(new PerSideAi(ai, row), [Rules(GameType.TicTacToe, random), rules], NullLogger<GameEngine>.Instance);
        await engine.StartGame(game.Type, GameMode.CvC, Difficulty.Medium, config);

        // Long Ohvalhu variants can play 100 rounds, each with many individual sowings.
        int cap = game.Type == GameType.Mancala && config.Variant is >= MancalaRules.OhvalhuToTheEnd and < MancalaRules.Anywoli
            ? MancalaRules.OhvalhuLongestGame * 150
            // What one wins the others lose, so a game to 2,500 can swing to and fro for 10,000 moves and more.
            : game.Type == GameType.Remi ? 20_000 : Options.MoveCap;
        while (engine.Result == GameResult.InProgress && engine.MoveHistory.Count < cap)
        {
            int before = engine.MoveHistory.Count;
            var mover = engine.CurrentPlayer;
            var position = engine.Board.Clone();
            var move = Stopwatch.StartNew();
            await engine.TriggerAiMove();
            slowest = Math.Max(slowest, move.Elapsed.TotalSeconds);
            if (engine.MoveHistory.Count == before)
                throw new InvalidOperationException($"the computer found no move after {before} moves");
            // Checked as a human's move is (dice rolls and actions like Pass aren't in the list of pieces to move).
            int played = engine.MoveHistory[before], from = played / 10000 - 1, to = played % 10000;
            if (rules is CodeBreakerRules && from >= CodeBreakerRules.EncodedMoveBase)
                rules.ExecuteMove(position, from, to, mover); // ExecuteWholeCode validates range, phase, seat and submission cell.
            else if (rules is TableGame table ? !table.IsLegalAction(position, from, to, mover)
                : !rules.GetValidDestinations(position, from, mover).Contains(to))
                throw new InvalidOperationException($"the computer ({mover}) played an illegal move, {engine.MoveNotations[before]}, at move {before + 1}");
        }

        var history = engine.MoveHistory.ToArray();
        if (options.Trace) Console.WriteLine($"{setup.Name} {row.Level} {row.Seat} {seed} {engine.Result} {string.Join(",", history)}");
        var trial = new Trial(engine.Result, history.Length, slowest, Progress(rules, engine.Board));
        if (options.Matrix)
        {
            var end = engine.Board.Clone();
            var next = engine.CurrentPlayer;
            await engine.RestoreGame(game.Type, GameMode.CvC, Difficulty.Medium, config, history);
            if (engine.Result != trial.Result || engine.CurrentPlayer != next || !engine.MoveHistory.SequenceEqual(history)
                || Enumerable.Range(0, end.CellCount).Any(i => end[i] != engine.Board[i]
                    || end.GetPiece(i) != engine.Board.GetPiece(i) || end.GetCount(i) != engine.Board.GetCount(i)))
                throw new InvalidOperationException("Replay mismatch");
        }
        return trial;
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
