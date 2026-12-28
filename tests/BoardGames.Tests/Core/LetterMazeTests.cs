using System;
using System.Linq;
using BoardGames.App.Core.Words;
using L = BoardGames.App.Core.Services.LetterMazeRules;

namespace BoardGames.Tests.Core;

/// <summary>Letter Maze: the word list, the shake, tracing, playing, scoring, the end and the computer.</summary>
public class LetterMazeTests
{
    private static (L Rules, Board Board) NewGame(int players = 2, int variant = 0, int seed = 5)
    {
        var rules = new L(new Random(seed));
        var board = new Board(new BoardConfiguration(L.Size, 3) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, L.DealFrom + 1234, L.DealCell, Player.X);
        return (rules, board);
    }

    private static void Trace(L rules, Board board, Player p, int[] path)
    {
        foreach (int c in path) rules.ExecuteMove(board, -1, c, p);
    }

    private static int[] HandPath(Board board, int length)
    {
        int n = L.Side(board.Variant);
        var path = new List<int>();
        for (int r = 0; r < n && path.Count < length; r++)
        {
            var row = Enumerable.Range(r * L.Size, n).ToArray();
            if (r % 2 == 1) Array.Reverse(row);
            path.AddRange(row);
        }
        return path.Take(length).ToArray();
    }

    private static void LayWord(Board board, string word, bool snake = true)
    {
        int place = 0;
        foreach (int i in snake ? HandPath(board, word.Length) : L.Grid(board.Variant).Take(word.Length).ToArray())
        {
            board.MakeMove(i, Player.None, PieceType.Pawn);
            board.SetCount(i, place < word.Length ? word[place] == 'q' ? L.QuLetter : word[place] - 'a' + 1 : 26);
            place++;
        }
    }

    [Fact]
    public void WordListLoadsAndAnswers()
    {
        Assert.True(WordList.Count > 150_000);
        Assert.True(WordList.Contains("cat"));
        Assert.True(WordList.Contains("quiet"));
        Assert.False(WordList.Contains("ca"));
        Assert.False(WordList.Contains("qat")); // no Q without U on the dice
        Assert.False(WordList.Contains("xqzt"));
        Assert.True(WordList.IsPrefix("catt"));
        Assert.False(WordList.IsPrefix("xqz"));
    }

    [Theory]
    [InlineData("colourful")]
    [InlineData("favourite")]
    [InlineData("kilometre")]
    public void BritishWordsPlayScoreAndOnlyOnce(string word)
    {
        var (rules, board) = NewGame();
        LayWord(board, word);
        int[] path = HandPath(board, word.Length);
        Assert.True(WordList.Contains(word, true));
        Assert.True(WordList.IsPrefix(word, true));
        Trace(rules, board, Player.X, path);
        Assert.Equal(word.ToUpperInvariant(), L.Traced(board).ToUpperInvariant());
        Assert.Equal(11, L.Points(word));
        rules.ExecuteMove(board, L.PlayFrom, L.TurnCell, Player.X);
        Assert.Equal(L.Points(word), L.PointsOf(board, Player.X));
        Assert.Contains(word, L.Played(board));
        Trace(rules, board, Player.O, path);
        Assert.Empty(rules.GetValidDestinations(board, L.PlayFrom, Player.O));
    }

    [Fact]
    public void AMadeUpWordIsStillRefused()
    {
        var (rules, board) = NewGame();
        LayWord(board, "zzzz");
        Trace(rules, board, Player.X, [0, 1, 2, 3]);
        Assert.Equal("zzzz", L.Traced(board));
        rules.ExecuteMove(board, L.PlayFrom, L.TurnCell, Player.X);
        Assert.Equal(0, L.PointsOf(board, Player.X));
        Assert.Equal(PieceType.Hit, board.GetPiece(L.LastCell));
        Assert.DoesNotContain("zzzz", L.Played(board));
    }

    [Fact]
    public void BritishWordCanBeWrittenDownInTimedRound()
    {
        var (rules, board) = NewGame(variant: 2);
        rules.ExecuteMove(board, L.StartFrom, L.TurnCell, Player.X);
        LayWord(board, "kilometre");
        Trace(rules, board, Player.X, HandPath(board, 9));
        rules.ExecuteMove(board, L.PlayFrom, L.TurnCell, Player.X);
        Assert.True(L.WasPlayed(board, "kilometre"));
        Assert.Contains(L.Lists(board), w => w.Word == "kilometre" && w.By.Count == 1 && w.By[0] == Player.X);
        rules.ExecuteMove(board, L.StopFrom, L.TurnCell, Player.X);
        rules.ExecuteMove(board, L.StartFrom, L.TurnCell, Player.O);
        rules.ExecuteMove(board, L.StopFrom, L.TurnCell, Player.O);
        Assert.Equal(L.Points("kilometre"), L.PointsOf(board, Player.X));
    }

    [Fact]
    public void FindWordsReturnsBritishWordWithAPath()
    {
        var letters = new int[25];
        const string word = "colourful";
        for (int i = 0; i < letters.Length; i++)
            letters[i] = i < word.Length ? word[i] == 'q' ? L.QuLetter : word[i] - 'a' + 1 : 26;
        var found = L.FindWords(letters, 5, 4, Enumerable.Range(0, 9).ToArray());
        Assert.True(found.TryGetValue("colourful", out var path));
        Assert.Equal("colourful", string.Concat(path.Select(p => L.Face(letters[p]).ToLowerInvariant())));
    }

    [Fact]
    public void BritishWordsKeepFixedPlacesAndMainWordsDoNotMove()
    {
        Assert.Equal(169997, WordList.Count);
        Assert.Equal(21968, WordList.IndexOf("cat") + 1);
        Assert.Equal(22284, WordList.IndexOf("cats") + 1);
        Assert.Equal(33088, WordList.IndexOf("crate") + 1);
        Assert.Equal(33097, WordList.IndexOf("crates") + 1);
        Assert.Equal(57624, WordList.IndexOf("fracture") + 1);
        Assert.Equal(33096, WordList.IndexOf("craters") + 1);
        Assert.Equal(-1, WordList.IndexOf("colourful"));
        var british = WordList.British().Where(w => !w.StartsWith("burqa")).ToList();
        Assert.Equal(1623, british.Count); // the maze's Q reads Qu, so BURQA and BURQAS can't be spelt
        Assert.Equal(Enumerable.Range(WordList.Count, british.Count), british.Select(w => WordList.IndexOf(w, british: true)).Order());
        Assert.All(british, w => Assert.Equal(w, WordList.At(WordList.IndexOf(w, british: true))));
        Assert.False(WordList.Contains("burqa", british: true));
        Assert.DoesNotContain("colourful", WordList.Words); // Orchard Echo and Wordweave read this list
    }

    [Theory, InlineData(0), InlineData(1)]
    public void HardAgainstHard_PlaysOnlyWords_ToTheEnd(int variant)
    {
        var rules = new L(new Random(3));
        var board = NewGame(variant: variant).Board;
        var p = Player.X;
        int k = 0;
        for (; k < 3000 && rules.CheckResult(board, p) == GameResult.InProgress; k++)
        {
            p = L.ToAct(board);
            int move = rules.ChooseAiMove(board, p, Difficulty.Hard)!.Value;
            Assert.Contains(move % 10000, rules.GetValidDestinations(board, move / 10000 - 1, p));
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
        }
        Assert.InRange(k, 1, 2999);
        var played = L.Played(board).ToList();
        Assert.NotEmpty(played);
        Assert.All(played, w => Assert.True(WordList.Contains(w, british: true), w));
        Assert.Equal(played.Count, played.Distinct().Count());
    }

    [Fact]
    public void AStoredMainListWordStillMapsToTheSameWord()
    {
        Assert.Equal("fracture", WordList.At(57624 - 1));
    }

    [Fact]
    public void LettersForSeedsKeepTheirBaselineChecksum()
    {
        uint checksum = 2166136261;
        for (int variant = 0; variant < 2; variant++)
        {
            foreach (char c in $"{variant}|") { checksum ^= c; checksum *= 16777619; }
            for (int seed = 0; seed < 20; seed++)
            {
                foreach (char c in $"{seed}:") { checksum ^= c; checksum *= 16777619; }
                foreach (int letter in L.LettersFor(seed, variant))
                    foreach (char c in $"{letter},") { checksum ^= c; checksum *= 16777619; }
            }
        }
        Assert.Equal(3868808053U, checksum);
    }

    [Theory]
    [InlineData("cat", 1)]
    [InlineData("cats", 1)]
    [InlineData("crate", 2)]
    [InlineData("crates", 3)]
    [InlineData("fracture", 11)]
    [InlineData("craters", 5)]
    public void LongerWordsScoreMore(string word, int points) => Assert.Equal(points, L.Points(word));

    [Theory]
    [InlineData(0, 16)]
    [InlineData(1, 25)]
    public void ShakeFillsTheGridWithEnoughWords(int variant, int dice)
    {
        var (_, board) = NewGame(variant: variant);
        var grid = L.Grid(variant).ToList();
        Assert.Equal(dice, grid.Count);
        Assert.All(grid, c => Assert.InRange(board.GetCount(c), 1, 26));
        Assert.True(L.WordsLeft(board).Count >= 20);
        Assert.Equal(L.LettersFor(1234, variant), L.LettersFor(1234, variant)); // the same seed, the same letters
    }

    [Fact]
    public void LettersMustTouch()
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, -1, 0, Player.X);
        var open = rules.GetValidDestinations(board, -1, Player.X);
        Assert.Contains(1, open);
        Assert.Contains(L.Size + 1, open); // corner to corner
        Assert.DoesNotContain(2, open);
        Assert.Contains(0, open); // back to the first letter
        Assert.Throws<InvalidOperationException>(() => rules.ExecuteMove(board, -1, 3, Player.X));
    }

    [Fact]
    public void ClickingAnEarlierLetterGoesBackToIt()
    {
        var (rules, board) = NewGame();
        Trace(rules, board, Player.X, [0, 1, 2]);
        Assert.Equal(3, L.Path(board).Count);
        rules.ExecuteMove(board, -1, 1, Player.X);
        Assert.Equal([0], L.Path(board));
        rules.ExecuteMove(board, L.ClearFrom, L.TurnCell, Player.X);
        Assert.Empty(L.Path(board));
        Assert.Equal(Player.X, L.ToAct(board)); // tracing and clearing don't use the turn
    }

    [Fact]
    public void PlayingAWordScoresAndPassesTheTurn()
    {
        var (rules, board) = NewGame();
        var (word, path) = L.WordsLeft(board).OrderByDescending(kv => kv.Key.Length).First();
        Trace(rules, board, Player.X, path);
        Assert.Equal(word, L.Traced(board));
        Assert.Contains(rules.GetActions(board, Player.X), a => a.From == L.PlayFrom && a.Label.Contains(word.ToUpperInvariant()));
        rules.ExecuteMove(board, L.PlayFrom, L.TurnCell, Player.X);
        Assert.Equal(L.Points(word), L.PointsOf(board, Player.X));
        Assert.Equal(Player.O, L.ToAct(board));
        Assert.Empty(L.Path(board));
        Assert.Contains(word, L.Played(board));
        Assert.DoesNotContain(word, L.WordsLeft(board).Keys);

        // O can't play it again.
        Trace(rules, board, Player.O, path);
        Assert.Empty(rules.GetValidDestinations(board, L.PlayFrom, Player.O));
    }

    [Fact]
    public void ANonWordScoresNothingAndLosesTheTurn()
    {
        var (rules, board) = NewGame();
        var words = L.WordsLeft(board).Keys.ToHashSet();
        // Find three touching letters that don't spell a word.
        int[]? path = null;
        foreach (int a in L.Grid(0))
            foreach (int b in L.Grid(0).Where(b => L.Touch(a, b)))
                foreach (int c in L.Grid(0).Where(c => c != a && L.Touch(b, c)))
                    if (path is null && !WordList.Contains(L.WordOf(board, [a, b, c]))) path = [a, b, c];
        Assert.NotNull(path);
        Trace(rules, board, Player.X, path!);
        rules.ExecuteMove(board, L.PlayFrom, L.TurnCell, Player.X);
        Assert.Equal(0, L.PointsOf(board, Player.X));
        Assert.Equal(1, L.TurnsTaken(board, Player.X));
        Assert.Equal(PieceType.Hit, board.GetPiece(L.LastCell));
        Assert.Equal(Player.O, L.ToAct(board));
        Assert.Equal(words.Count, L.WordsLeft(board).Count);
    }

    [Fact]
    public void ShortWordsCantBePlayedOnTheBigGrid()
    {
        var (rules, board) = NewGame(variant: 1);
        Trace(rules, board, Player.X, [0, 1, 2]);
        Assert.Empty(rules.GetValidDestinations(board, L.PlayFrom, Player.X));
    }

    [Fact]
    public void EveryonePassingEndsTheGame()
    {
        var (rules, board) = NewGame(players: 3);
        rules.ExecuteMove(board, L.PassFrom, L.TurnCell, Player.X);
        rules.ExecuteMove(board, L.PassFrom, L.TurnCell, Player.O);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        rules.ExecuteMove(board, L.PassFrom, L.TurnCell, (Player)3);
        Assert.Equal(GameResult.Draw, rules.CheckResult(board));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void ComputersPlayAWholeGameOfRealWords(Difficulty difficulty)
    {
        var (rules, board) = NewGame(seed: 9);
        int moves = 0;
        while (rules.CheckResult(board) == GameResult.InProgress && moves++ < 2000)
        {
            var p = L.ToAct(board);
            int move = rules.ChooseAiMove(board, p, difficulty)!.Value;
            int from = move / 10000 - 1, to = move % 10000;
            var before = board.Clone();
            rules.ExecuteMove(board, from, to, p);
            if (from == L.PlayFrom) Assert.Equal(PieceType.Mark, board.GetPiece(L.LastCell)); // never a wrong word
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
        Assert.All(L.Played(board), w => Assert.True(L.Knows(w, difficulty)));
    }

    [Fact]
    public void HardTakesTheBestWord()
    {
        var (rules, board) = NewGame();
        int best = L.WordsLeft(board).Keys.Max(L.Points);
        int guard = 0;
        while (L.ToAct(board) == Player.X && guard++ < 40)
        {
            int move = rules.ChooseAiMove(board, Player.X, Difficulty.Hard)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.X);
        }
        Assert.Equal(best, L.PointsOf(board, Player.X));
    }

    [Fact]
    public void NotationNamesTheWord()
    {
        var (rules, board) = NewGame();
        var (word, path) = L.WordsLeft(board).First();
        Trace(rules, board, Player.X, path);
        var before = board.Clone();
        rules.ExecuteMove(board, L.PlayFrom, L.TurnCell, Player.X);
        Assert.StartsWith($"Played {word.ToUpperInvariant()}", rules.Describe(before, board, L.PlayFrom, L.TurnCell, Player.X));
    }

    // ── The three-minute round ──────────────────────────────────────

    private static void Write(L rules, Board board, Player p, string word)
    {
        Trace(rules, board, p, L.FindWords(L.LettersFor(1234, board.Variant), L.Side(board.Variant), 3)[word].Select(i => i / L.Side(board.Variant) * L.Size + i % L.Side(board.Variant)).ToArray());
        rules.ExecuteMove(board, L.PlayFrom, L.TurnCell, p);
    }

    [Fact]
    public void TimedRound_SharedWordsScoreForNobody()
    {
        var (rules, board) = NewGame(variant: 2);
        Assert.Null(rules.RoundNow(board)); // face down, the clock not running
        Assert.Equal([L.TurnCell], rules.GetValidDestinations(board, -1, Player.X)); // no letter can be used, but there is a move: starting
        rules.ExecuteMove(board, L.StartFrom, L.TurnCell, Player.X);
        Assert.Equal((Player.X, L.RoundSeconds), (rules.RoundNow(board)!.Value.Player, rules.RoundNow(board)!.Value.Seconds));
        var words = L.FindWords(L.LettersFor(1234, 2), 4, 3).Keys.OrderByDescending(w => w.Length).Take(3).ToList();
        Write(rules, board, Player.X, words[0]);
        Assert.Equal(Player.X, L.ToAct(board)); // the round goes on
        Write(rules, board, Player.X, words[1]);
        Assert.True(L.WasPlayed(board, words[0]));
        Assert.Equal(0, L.PointsOf(board, Player.X)); // nothing shows until the lists are compared
        rules.ExecuteMove(board, L.StopFrom, L.TurnCell, Player.X);

        Assert.Equal(Player.O, L.ToAct(board));
        Assert.Null(rules.RoundNow(board));
        rules.ExecuteMove(board, L.StartFrom, L.TurnCell, Player.O);
        Assert.False(L.WasPlayed(board, words[0])); // the other list doesn't count, or show
        Write(rules, board, Player.O, words[0]);
        Write(rules, board, Player.O, words[2]);
        Trace(rules, board, Player.O, [0, 1]);
        rules.ExecuteMove(board, L.StopFrom, L.TurnCell, Player.O); // time runs out in the middle of a word

        Assert.Equal(L.Points(words[1]), L.PointsOf(board, Player.X));
        Assert.Equal(L.Points(words[2]), L.PointsOf(board, Player.O));
        Assert.Empty(L.Path(board));
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
        Assert.Equal(2, L.Lists(board).Single(w => w.Word == words[0]).By.Count);
    }

    [Fact]
    public void TimedRound_LettersAreHiddenUntilYouStart_AndFromEveryoneElse()
    {
        static bool Seen(Board b, GameMode mode, Player current, Player viewer) =>
            PieceVisibility.IsVisible(GameType.LetterMaze, 0, b[0], b.GetPiece(0), GameResult.InProgress, mode, current, viewer);
        var (rules, board) = NewGame(variant: 2);
        Assert.False(Seen(board, GameMode.PvP, Player.X, Player.X));
        rules.ExecuteMove(board, L.StartFrom, L.TurnCell, Player.X);
        Assert.True(Seen(board, GameMode.PvP, Player.X, Player.X));
        Assert.True(Seen(board, GameMode.Online, Player.X, Player.X));
        Assert.False(Seen(board, GameMode.Online, Player.X, Player.O));
        Assert.False(Seen(board, GameMode.Online, Player.X, Player.None));
        var (_, open) = NewGame();
        Assert.True(Seen(open, GameMode.Online, Player.X, Player.O)); // the ordinary game hides nothing
    }

    [Fact]
    public void TimedRound_NotationNeverNamesAWord()
    {
        var (rules, board) = NewGame(variant: 2);
        rules.ExecuteMove(board, L.StartFrom, L.TurnCell, Player.X);
        string word = L.WordsLeft(board).Keys.First();
        Trace(rules, board, Player.X, L.WordsLeft(board)[word]);
        var before = board.Clone();
        rules.ExecuteMove(board, L.PlayFrom, L.TurnCell, Player.X);
        Assert.Equal("Wrote down a word", rules.Describe(before, board, L.PlayFrom, L.TurnCell, Player.X));
    }

    [Theory]
    [InlineData(2, 4)]
    [InlineData(3, 4)]
    public void TimedRound_StrongerComputersFindMore(int variant, int players)
    {
        double[] points = new double[3];
        for (int seed = 0; seed < 12; seed++)
        {
            var rules = new L(new Random(seed));
            var board = new Board(new BoardConfiguration(L.Size, 3) { Players = players, Variant = variant });
            rules.InitializeBoard(board);
            var levels = new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard, Difficulty.Hard };
            int guard = 0;
            while (rules.CheckResult(board) == GameResult.InProgress && guard++ < 10)
            {
                var p = L.ToAct(board);
                int move = rules.ChooseAiMove(board, p, levels[(int)p - 1])!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
            for (int i = 0; i < 3; i++) points[i] += L.PointsOf(board, (Player)(i + 1));
        }
        Assert.True(points[0] < points[1] && points[1] < points[2], string.Join(" ", points));
    }
}
