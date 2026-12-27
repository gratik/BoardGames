using System;
using System.Linq;
using W = BoardGames.App.Core.Services.WordweaveRules;

namespace BoardGames.Tests.Core;

/// <summary>Wordweave: the board, laying and scoring words, blanks, swapping, the search and the computer.</summary>
public class WordweaveTests
{
    private static (W Rules, Board Board) NewGame(int players = 2, int seed = 7, int variant = 0)
    {
        var rules = new W(new Random(1));
        var board = new Board(new BoardConfiguration(W.Size, W.Size) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, W.DealFrom + seed, board.CellCount - 1, Player.X);
        return (rules, board);
    }

    private static int Tile(char c) => c == '?' ? W.Blank : c - 'a' + 1;
    private static void Put(Board board, int cell, int tile, Player p) { board.MakeMove(cell, p, PieceType.Mark); board.SetCount(cell, tile); }

    /// <summary>X to play with this rack and one word already across the middle.</summary>
    private static (W Rules, Board Board) With(string rack, string word = "", int variant = 0)
    {
        var (rules, board) = NewGame(variant: variant);
        board.MakeMove(board.CellCount - 1, Player.X, PieceType.None);
        for (int k = 0; k < W.HandSize; k++) if (k < rack.Length) Put(board, W.HandCell(Player.X, k), Tile(rack[k]), Player.X); else board.UndoMove(W.HandCell(Player.X, k));
        for (int k = 0; k < word.Length; k++) Put(board, W.Middle + k, Tile(word[k]), Player.None);
        return (rules, board);
    }

    private static void Lay(W rules, Board board, string letters, int cell, int step)
    {
        foreach (char c in letters)
        {
            rules.ExecuteMove(board, Enumerable.Range(0, 7).Select(k => W.HandCell(Player.X, k)).First(h => board.GetCount(h) == Tile(c)), cell, Player.X);
            cell += step;
        }
    }

    private static bool CanPlay(W rules, Board board) => rules.GetAvailableMoves(board, Player.X).Contains(W.DoneFrom);

    [Fact]
    public void AHundredLetters_AndABoardAlikeOnAllSides()
    {
        Assert.Equal(W.Tiles, W.HowMany.Sum());
        Assert.Equal(27, W.Values.Length);
        for (int r = 0; r < 15; r++)
            for (int c = 0; c < 15; c++)
                Assert.True(W.Premium(W.Cell(r, c)) == W.Premium(W.Cell(c, r)) && W.Premium(W.Cell(r, c)) == W.Premium(W.Cell(14 - r, c)));
    }

    [Fact]
    public void TheFirstWord_CoversTheMiddle_AndCountsDouble()
    {
        var (rules, board) = With("catsxqz");
        Lay(rules, board, "cat", W.Cell(3, 3), 1);
        Assert.False(CanPlay(rules, board));
        rules.ExecuteMove(board, W.BackFrom, 0, Player.X);
        Lay(rules, board, "cat", W.Middle, 1); // the middle doubles the word; the T is on a plain square
        Assert.True(CanPlay(rules, board));
        rules.ExecuteMove(board, W.DoneFrom, 0, Player.X);
        Assert.Equal((3 + 1 + 1) * 2, rules.ScoreOf(board, Player.X));
        Assert.Equal(Player.O, W.ToAct(board));
        Assert.Equal(W.Tiles - 14 - 3, W.InBag(board));
    }

    [Fact]
    public void WordsAreChecked_InBothDirections()
    {
        var (rules, board) = With("sztxqei", "cat");
        Lay(rules, board, "z", W.Middle + 3, 1);
        Assert.False(CanPlay(rules, board));                  // CATZ
        rules.ExecuteMove(board, W.BackFrom, 0, Player.X);
        Lay(rules, board, "si", W.Middle + 3, W.Size);        // CATS and SI
        Assert.True(CanPlay(rules, board));
        rules.ExecuteMove(board, W.HandCell(Player.X, 4), W.Cell(0, 0), Player.X);
        Assert.False(CanPlay(rules, board));                  // a letter far away
    }

    [Fact]
    public void ABlankTakesTheLettersThatWork_AndIsWorthNothing()
    {
        var (rules, board) = With("?", "cat");
        Lay(rules, board, "?", W.Middle - 1, 1);              // SCAT only
        rules.ExecuteMove(board, W.DoneFrom, 0, Player.X);
        Assert.Equal(W.AsBlank + Tile('s'), board.GetCount(W.Middle - 1));
        Assert.Equal(3 + 1 + 1, rules.ScoreOf(board, Player.X));

        (rules, board) = With("?at", "");
        Lay(rules, board, "?at", W.Middle, 1);
        Assert.Contains(W.PickFrom, rules.GetAvailableMoves(board, Player.X)); // bat, cat, eat…
        rules.ExecuteMove(board, W.PickFrom, 0, Player.X);
        rules.ExecuteMove(board, W.DoneFrom, 0, Player.X);
        Assert.Equal(W.AsBlank + Tile('c'), board.GetCount(W.Middle));
    }

    [Fact]
    public void SwappingKeepsTheBagWhole()
    {
        var (rules, board) = NewGame();
        var p = W.ToAct(board);
        rules.ExecuteMove(board, W.SwapFrom, 0, p);
        for (int k = 0; k < 3; k++) rules.ExecuteMove(board, -1, W.HandCell(p, k), p);
        rules.ExecuteMove(board, W.ThrowFrom + 9, 0, p);
        Assert.Equal(W.Tiles - 14, W.InBag(board));
        var all = Enumerable.Range(W.Tiles - W.InBag(board), W.InBag(board)).Select(k => board.GetCount(W.Bag + k))
            .Concat(new[] { Player.X, Player.O }.SelectMany(q => Enumerable.Range(0, 7).Select(k => board.GetCount(W.HandCell(q, k)))));
        Assert.Equal(W.HowMany.SelectMany((n, k) => Enumerable.Repeat(k + 1, n)), all.Order());
        Assert.NotEqual(p, W.ToAct(board));
    }

    [Fact]
    public void TheSearchFindsOnlyRightWords_WithTheRightPoints()
    {
        var (rules, board) = NewGame(seed: 11);
        var rng = new Random(3);
        for (int turn = 0; turn < 8; turn++)
        {
            var p = W.ToAct(board);
            foreach (var lay in W.Lays(board, p).OrderBy(_ => rng.Next()).Take(25))
            {
                var b = board.Clone();
                foreach (var (cell, letter, blank) in lay.Tiles)
                    rules.ExecuteMove(b, Enumerable.Range(0, 7).Select(k => W.HandCell(p, k)).First(h => b.GetCount(h) == (blank ? W.Blank : letter + 1)), W.Cell(cell / 15, cell % 15), p);
                int was = rules.ScoreOf(b, p);
                rules.ExecuteMove(b, W.DoneFrom, 0, p);
                Assert.Equal(lay.Score, rules.ScoreOf(b, p) - was);
            }
            do
            {
                int move = rules.ChooseAiMove(board, p, Difficulty.Hard)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
            } while (W.ToAct(board) == p);
        }
    }

    [Fact]
    public void TheSearchMissesNothing_OnASmallCase()
    {
        // Every way to add one or two letters to CAT, tried square by square, against the search.
        var (rules, board) = With("so", "cat");
        int byHand = 0;
        for (int i = 0; i < 225; i++)
        {
            int a = W.Cell(i / 15, i % 15);
            if (board.GetCount(a) > 0) continue;
            foreach (char c in "so") { var b = board.Clone(); Lay(rules, b, $"{c}", a, 0); if (CanPlay(rules, b)) byHand++; }
            for (int j = 0; j < 225; j++)
            {
                int z = W.Cell(j / 15, j % 15);
                if (z == a || board.GetCount(z) > 0 || z / 30 != a / 30 && z % 30 != a % 30) continue;
                var b = board.Clone(); Lay(rules, b, "s", a, 0); Lay(rules, b, "o", z, 0);
                if (CanPlay(rules, b)) byHand++;
            }
        }
        Assert.Equal(byHand, W.Lays(board, Player.X).Select(l => string.Join(',', l.Tiles.OrderBy(t => t.Cell).Select(t => (t.Cell, t.Letter)))).Distinct().Count());
        Assert.True(byHand > 3);
    }

    [Theory, InlineData(2, Difficulty.Hard), InlineData(3, Difficulty.Easy), InlineData(4, Difficulty.Medium)]
    public void TheComputersPlayAWholeGame(int players, Difficulty level)
    {
        var (rules, board) = NewGame(players);
        for (int k = 0; k < 2000 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            var p = W.ToAct(board);
            int move = rules.ChooseAiMove(board, p, level)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
    }

    [Fact]
    public void BritishSpellingsCount_WithTheAmericanOnes()
    {
        foreach (string w in new[] { "favourite", "favorite", "kilometre", "neighbourhood", "colour", "pyjama" }) Assert.True(BoardGames.App.Core.Services.WordweaveSearch.IsWord(w), w);
        Assert.False(BoardGames.App.Core.Services.WordweaveSearch.IsWord("sheeps"));
        Assert.All(BoardGames.App.Core.Words.WordList.British(), w => Assert.True(w.Length is > 2 and < 16 && w.All(char.IsAsciiLetterLower), w));
    }

    [Fact]
    public void AWrongWordGoesBack_WhenChallenged()
    {
        var (rules, board) = With("s?txqei", "sheep", 1);
        Lay(rules, board, "s", W.Middle + 5, 1);
        rules.ExecuteMove(board, W.DoneFrom, 0, Player.X);                 // SHEEPS
        Assert.True(rules.ScoreOf(board, Player.X) > 0);
        Assert.Equal(6, Enumerable.Range(0, 7).Count(k => board.GetCount(W.HandCell(Player.X, k)) > 0)); // not drawn yet
        Assert.Contains("SHEEPS", rules.DescribePhase(board, Player.O));
        var before = board.Clone();
        rules.ExecuteMove(board, W.ChallengeFrom, 0, Player.O);
        Assert.Contains("isn't a word", rules.Describe(before, board, W.ChallengeFrom, 0, Player.O));
        Assert.Equal(0, rules.ScoreOf(board, Player.X));
        Assert.Equal(0, board.GetCount(W.Middle + 5));
        Assert.Equal(7, Enumerable.Range(0, 7).Count(k => board.GetCount(W.HandCell(Player.X, k)) > 0));
        Assert.Equal(Player.O, W.ToAct(board));                            // and still has a turn
        Assert.DoesNotContain(W.ChallengeFrom, rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void ChallengingARightWord_LosesTheTurn_AndPlayingOnLetsItStand()
    {
        var (rules, board) = With("sztxqei", "cat", 1);
        Lay(rules, board, "s", W.Middle + 3, 1);
        rules.ExecuteMove(board, W.DoneFrom, 0, Player.X);
        int score = rules.ScoreOf(board, Player.X);
        var other = board.Clone();
        rules.ExecuteMove(board, W.ChallengeFrom, 0, Player.O);
        Assert.Equal((Player.X, score), (W.ToAct(board), rules.ScoreOf(board, Player.X)));
        Assert.True(board.GetCount(W.HandCell(Player.X, 0)) > 0);

        rules.ExecuteMove(other, W.HandCell(Player.O, 0), W.Cell(0, 0), Player.O);
        Assert.Equal(Player.None, W.Waiting(other));
        Assert.True(other.GetCount(W.HandCell(Player.X, 0)) > 0);
        Assert.DoesNotContain(W.ChallengeFrom, rules.GetAvailableMoves(other, Player.O));
    }

    [Fact]
    public void ABlankIsNamed_AndComesBackBlank()
    {
        var (rules, board) = With("??", "cat", 1);
        Lay(rules, board, "??", W.Middle + 3, 1);
        Assert.False(CanPlay(rules, board));
        rules.ExecuteMove(board, W.LetterFrom + 23, 0, Player.X);
        rules.ExecuteMove(board, W.LetterFrom + 25, 0, Player.X);
        Assert.Contains(rules.GetActions(board, Player.X), a => a.Label.Contains("CATXZ"));
        rules.ExecuteMove(board, W.DoneFrom, 0, Player.X);
        rules.ExecuteMove(board, W.ChallengeFrom, 0, Player.O);
        Assert.Equal([W.Blank, W.Blank], Enumerable.Range(0, 7).Select(k => board.GetCount(W.HandCell(Player.X, k))).Where(n => n > 0));
    }

    [Theory, InlineData("s", true), InlineData("z", false)]
    public void TheLastWord_WaitsForAnAnswer_BeforeTheGameEnds(string letter, bool right)
    {
        var (rules, board) = With(letter, "cat", 1);
        board.SetCount(W.DrawnCell, W.Tiles);
        Lay(rules, board, letter, W.Middle + 3, 1);
        rules.ExecuteMove(board, W.DoneFrom, 0, Player.X);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        Assert.Equal([W.ChallengeFrom, W.StandFrom], rules.GetAvailableMoves(board, Player.O).Order());
        rules.ExecuteMove(board, W.ChallengeFrom, 0, Player.O);
        Assert.Equal(right, rules.CheckResult(board) != GameResult.InProgress);
    }

    [Theory, InlineData(2, Difficulty.Hard), InlineData(3, Difficulty.Easy), InlineData(4, Difficulty.Medium)]
    public void TheComputersPlayAWholeGame_WithChallenges(int players, Difficulty level)
    {
        var (rules, board) = NewGame(players, 5, 1);
        for (int k = 0; k < 3000 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            var p = W.ToAct(board);
            int move = rules.ChooseAiMove(board, p, level)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
    }
}
