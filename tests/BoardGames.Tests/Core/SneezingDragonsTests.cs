using System;
using System.Collections.Generic;
using System.Linq;
using static BoardGames.App.Core.Services.DragonDen;
using S = BoardGames.App.Core.Services.SneezingDragonsRules;

namespace BoardGames.Tests.Core;

/// <summary>Sneezing Dragons: the deal, each card, saying Nuh-uh, dragons and hankies, secrecy and the computer.</summary>
public class SneezingDragonsTests
{
    private static (S Rules, Board Board) NewGame(int players = 3, int seed = 7)
    {
        var rules = new S(new Random(1));
        var board = new Board(new BoardConfiguration(S.Size, S.Size) { Players = players });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, S.DealFrom + seed, board.CellCount - 1, Player.X);
        return (rules, board);
    }

    private static int[] Hand(params int[] cards) { var h = new int[Kinds + 1]; foreach (int c in cards) h[c]++; return h; }

    /// <summary>A game where the first player is to move. The pack is given from the top.</summary>
    private static DragonDen Den(int[] pack, params int[][] hands) => new()
    {
        N = hands.Length, Hands = hands, Out = new bool[hands.Length], Known = [.. hands.Select(_ => new int[Memory])], Pack = [.. pack.Reverse()]
    };

    private static readonly Random Rng = new(3);

    [Theory, InlineData(2), InlineData(3), InlineData(5)]
    public void EveryoneGetsSevenAndAHanky_AndThereIsOneDragonFewerThanPlayers(int players)
    {
        var (rules, board) = NewGame(players);
        var d = rules.Read(board);
        Assert.All(d.Hands, h => Assert.True(h.Sum() == 8 && h[Hanky] >= 1 && h[Dragon] == 0));
        Assert.Equal(players - 1, d.Pack.Count(c => c == Dragon));
        Assert.Equal(players == 2 ? 2 : 6 - players, d.Pack.Count(c => c == Hanky));
        Assert.Equal(56, S.HowMany.Sum());
        Assert.True(rules.IsSecret(S.Deck) && rules.IsSecret(S.SeedCell) && rules.IsPrivate(S.HandCell(Player.O, 0), PieceType.Pawn) && rules.IsPrivate(S.KnownCell(Player.O, 0), PieceType.Pawn));
    }

    [Fact]
    public void ADragonPutsYouOut_UnlessYouHaveAHanky()
    {
        var d = Den([Dragon, Toast, Toast, Dragon], Hand(Hanky, Peek), Hand(Stir), Hand(Stir));
        d.Do(new(Act.Draw), Rng);
        Assert.Equal((Phase.Tuck, 0, 0), (d.Now, d.ToAct, d.Hands[0][Hanky]));
        d.Do(new(Act.Tuck, 0), Rng);
        Assert.Equal((1, Dragon), (d.Turn, d.Known[0][0]));
        d.Do(new(Act.Draw), Rng);
        Assert.True(d.Out[1] && d.Turn == 2 && d.Used[Stir] == 1);
        d.Do(new(Act.Draw), Rng);
        Assert.Equal(0, d.Turn);
    }

    [Fact]
    public void ShovesPileUp_AndATiptoeOnlyTakesOffOne()
    {
        var d = Den([Toast, Toast, Toast, Toast, Dragon, Dragon], Hand(Shove), Hand(Shove, Tiptoe), Hand(Tiptoe, Shove));
        d.Do(new(Act.Play, Shove, 1), Rng);
        Assert.Equal((1, 2), (d.Turn, d.Owed));
        d.Do(new(Act.Play, Shove, 1), Rng);
        Assert.Equal((2, 4), (d.Turn, d.Owed));
        d.Do(new(Act.Play, Tiptoe, 1), Rng);
        Assert.Equal((2, 3), (d.Turn, d.Owed));
        d.Do(new(Act.Draw), Rng);
        d.Do(new(Act.Play, Shove, 1), Rng);
        Assert.Equal((0, 4), (d.Turn, d.Owed)); // two still to take, and two more
    }

    [Fact]
    public void NuhUh_StopsACard_AndCanBeStopped()
    {
        var d = Den([Toast, Toast, Dragon, Dragon], Hand(Tiptoe, Tiptoe, NuhUh), Hand(NuhUh), Hand(NuhUh));
        d.Do(new(Act.Play, Tiptoe, 1), Rng);
        Assert.Equal((Phase.React, 1), (d.Now, d.ToAct));
        d.Do(new(Act.Nope), Rng);
        Assert.Equal(2, d.ToAct);           // the others are asked again, whoever played it too
        d.Do(new(Act.Let), Rng);
        Assert.Equal(0, d.ToAct);
        d.Do(new(Act.Nope), Rng);           // no to the no
        Assert.Equal(2, d.ToAct);
        d.Do(new(Act.Let), Rng);
        Assert.Equal((Phase.Turn, 1), (d.Now, d.Turn));

        d = Den([Toast, Dragon, Dragon], Hand(Tiptoe), Hand(NuhUh), Hand(Toast));
        d.Do(new(Act.Play, Tiptoe, 1), Rng);
        d.Do(new(Act.Nope), Rng);
        Assert.Equal((Phase.Turn, 0, 0), (d.Now, d.Turn, d.Hands[0][Tiptoe]));
    }

    [Fact]
    public void Stealing_WithTwoThreeAndFive()
    {
        var d = Den([Toast, Dragon], Hand(Toast, Toast, 10, 10, 10, Peek, Shove, Stir, 11, 12), Hand(Hanky, Hanky));
        d.Do(new(Act.Play, Toast, 2, 1), Rng);
        Assert.Equal((1, 1), (d.Hands[0][Hanky], d.Hands[1][Hanky]));
        d.Do(new(Act.Play, 10, 3, 1, Peek), Rng);
        Assert.Equal(1, d.Hands[1][Hanky]);  // asked for something they don't have
        d.Do(new(Act.Play, 0, 5, -1, 10), Rng, [Peek, Shove, Stir, 11, 12]);
        Assert.Equal((1, 2, 2), (d.Hands[0][10], d.Used[10], d.HandSize(0)));
    }

    [Fact]
    public void PrettyPlease_LetsThemChoose_AndPeekIsForYouAlone()
    {
        var d = Den([Shove, Dragon, Toast, Stir], Hand(Please, Peek), Hand(Hanky, Toast));
        d.Do(new(Act.Play, Please, 1, 1), Rng);
        Assert.Equal((Phase.Give, 1), (d.Now, d.ToAct));
        d.Do(d.Sensible(Rng), Rng);
        Assert.Equal((0, 1, 1), (d.ToAct, d.Hands[0][Toast], d.Hands[1][Hanky]));
        d.Do(new(Act.Play, Peek, 1), Rng);
        Assert.Equal([Shove, Dragon, Toast, 0, 0], d.Known[0]);
        Assert.All(d.Known[1], k => Assert.Equal(0, k));
        d.Do(new(Act.Draw), Rng);
        Assert.Equal([Dragon, Toast, 0, 0, 0], d.Known[0]);
    }

    [Fact]
    public void CardsArePlayedByClicking()
    {
        var (rules, board) = NewGame(2);
        var p = S.ToAct(board);
        var foe = p == Player.X ? Player.O : Player.X;
        int[] cards = [Goat, Goat, Goat, Tiptoe];
        for (int k = 0; k < S.HandRoom; k++) { board.UndoMove(S.HandCell(p, k)); board.UndoMove(S.HandCell(foe, k)); }
        for (int k = 0; k < cards.Length; k++) { board.MakeMove(S.HandCell(p, k), p, PieceType.Pawn); board.SetCount(S.HandCell(p, k), cards[k]); }
        board.MakeMove(S.HandCell(foe, 0), foe, PieceType.Pawn); board.SetCount(S.HandCell(foe, 0), Hanky);
        for (int k = 0; k < 3; k++) rules.ExecuteMove(board, -1, S.HandCell(p, k), p);
        Assert.DoesNotContain(S.DrawFrom, rules.GetAvailableMoves(board, p));
        rules.ExecuteMove(board, -1, S.PlateCell(foe), p);
        rules.ExecuteMove(board, -1, S.KindCell(Hanky), p);
        Assert.Equal((1, 0), (rules.Read(board).Hands[(int)p - 1][Hanky], rules.Read(board).HandSize((int)foe - 1)));
    }

    private const int Goat = 10;

    [Fact]
    public void AGuess_KeepsToWhatThePlayerKnows()
    {
        var (rules, board) = NewGame(4);
        for (int k = 0; k < 40 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            var d = rules.Read(board);
            int me = d.ToAct;
            var g = d.Guessed(me, S.InGame(4), Rng);
            Assert.Equal(d.Hands[me], g.Hands[me]);
            Assert.Equal(Enumerable.Range(0, 4).Select(d.HandSize), Enumerable.Range(0, 4).Select(g.HandSize));
            Assert.Equal(d.Pack.Count(c => c == Dragon), g.Pack.Count(c => c == Dragon));
            for (int c = 1; c <= Kinds; c++) Assert.Equal(d.Pack.Count(x => x == c) + d.Hands.Sum(h => h[c]), g.Pack.Count(x => x == c) + g.Hands.Sum(h => h[c]));
            var p = S.ToAct(board);
            int move = rules.ChooseAiMove(board, p, Difficulty.Medium)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
        }
    }

    [Theory, InlineData(2, Difficulty.Medium), InlineData(3, Difficulty.Easy), InlineData(5, Difficulty.Medium), InlineData(2, Difficulty.Hard)]
    public void TheComputersPlayAWholeGame(int players, Difficulty level)
    {
        for (int seed = 0; seed < (level == Difficulty.Hard ? 1 : 10); seed++)
        {
            var (rules, board) = NewGame(players, seed);
            for (int k = 0; k < 1500 && rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                var p = S.ToAct(board);
                int move = rules.ChooseAiMove(board, p, level)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
            Assert.Equal(1, Enumerable.Range(1, players).Sum(p => rules.ScoreOf(board, (Player)p)));
        }
    }

    [Fact]
    public void WhenEveryoneIsAsked_ThoseWithoutANuhUhCanOnlyLetItBe()
    {
        var d = Den([Toast, Toast, Dragon, Dragon], Hand(Stir, Peek), Hand(Toast), Hand(NuhUh));
        d.AskAll = true;
        d.Do(new(Act.Play, Peek, 1), Rng);
        Assert.Equal((Phase.React, 1), (d.Now, d.ToAct));
        Assert.Equal([new Option(Act.Let)], d.Options());
        Assert.Equal(Act.Let, d.Sensible(Rng).Act);
        d.Do(new(Act.Let), Rng);
        Assert.Equal(2, d.ToAct);
        Assert.Equal(2, d.Options().Count);
        d.Do(new(Act.Let), Rng);
        Assert.Equal((Phase.Turn, 0, Toast), (d.Now, d.ToAct, d.Known[0][0]));
    }

    [Fact]
    public void WhenEveryoneIsAsked_TheComputersFinishTheGame()
    {
        var rules = new S(new Random(4));
        var board = new Board(new BoardConfiguration(S.Size, S.Size) { Players = 4, Variant = 1 });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, S.DealFrom + 7, board.CellCount - 1, Player.X);
        for (int k = 0; k < 3000 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            var p = S.ToAct(board);
            Assert.All(rules.GetActions(board, p), a => Assert.Contains(a.To, rules.GetValidDestinations(board, a.From, p)));
            int move = rules.ChooseAiMove(board, p, Difficulty.Medium)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
    }

    private static DragonDen Bigger(int[] pack, params int[][] hands) { var d = Den(pack, hands); d.Bigger = true; return d; }

    [Theory, InlineData(2, 1), InlineData(3, 1), InlineData(5, 3)]
    public void TheBiggerPack_HasTheDragonWithFlu_AndOneOtherDragonFewer(int players, int dragons)
    {
        var rules = new S(new Random(1));
        var board = new Board(new BoardConfiguration(S.Size, S.Size) { Players = players, Variant = 2 });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, S.DealFrom + 5, board.CellCount - 1, Player.X);
        var d = rules.Read(board);
        Assert.True(d.Bigger && d.DragonsLeft == dragons);
        Assert.Equal((dragons, 1), (d.Pack.Count(c => c == Dragon), d.Pack.Count(c => c == Flu)));
        Assert.All(d.Hands, h => Assert.True(h.Sum() == 8 && h[Flu] == 0));
        Assert.Equal(20, S.Added.Sum(a => a.Count));
        Assert.True(d.Pack.Count <= S.DeckRoom);
    }

    [Fact]
    public void TheDragonWithFlu_GoesBackFaceUp_AndThenNoHankyHelps()
    {
        var d = Bigger([Flu, Toast, Toast, Dragon], Hand(Hanky), Hand(Hanky), Hand(Hanky));
        d.Do(new(Act.Draw), Rng);
        Assert.Equal((Phase.Tuck, 0, 1), (d.Now, d.ToAct, d.Hands[0][Hanky]));
        d.Do(new(Act.Tuck, 1), Rng);
        Assert.Equal((1, FluUp, 0, Dragon), (d.Turn, d.Known[0][1], d.Known[1][1], d.Tucking));
        d.Do(new(Act.Draw), Rng);
        Assert.All(d.Known, k => Assert.Equal(FluUp, k[0])); // it lies on top for all to see
        d.Do(new(Act.Draw), Rng);
        Assert.True(d.Out[2] && d.Turn == 0 && d.Used[FluUp] == 1 && d.DragonsLeft == 1);
    }

    [Fact]
    public void YouThere_AboutTurn_AndFromBelow()
    {
        var d = Bigger([Toast, Toast, Peek, Dragon, Stir], Hand(Point), Hand(Toast), Hand(About, Below), Hand(Toast));
        d.Do(new(Act.Play, Point, 1, 2), Rng);
        Assert.Equal((2, 2), (d.Turn, d.Owed));
        d.Do(new(Act.Play, About, 1), Rng);
        Assert.Equal((2, 1), (d.Turn, d.Owed));  // it ends only one of the two turns
        d.Do(new(Act.Play, Below, 1), Rng);
        Assert.Equal((1, 1, 4), (d.Turn, d.Hands[2][Stir], d.Pack.Count));
        d.Do(new(Act.Draw), Rng);
        Assert.Equal(0, d.Turn);
    }

    [Fact]
    public void TidyUp_PutsTheTopThreeInOrder()
    {
        var d = Bigger([Dragon, Toast, Peek, Stir, Dragon], Hand(Tidy), Hand(Toast));
        d.Known[1] = [Dragon, Toast, Peek, Stir, 0];
        d.Do(new(Act.Play, Tidy, 1), Rng);
        Assert.Equal((Phase.Order, 0, 3), (d.Now, d.ToAct, d.Options().Count));
        d.Do(new(Act.Order, 2), Rng);
        d.Do(new(Act.Order, 1), Rng);
        Assert.Equal(Phase.Turn, d.Now);
        Assert.Equal([Peek, Dragon, Toast, 0, 0], d.Known[0]);
        Assert.Equal([0, 0, 0, Stir, 0], d.Known[1]);
        Assert.Equal([Peek, Dragon, Toast, Stir, Dragon], Enumerable.Reverse(d.Pack));
    }

    [Fact]
    public void ACousin_PassesForACardThatDoesNothing_AndForNoOther()
    {
        var d = Bigger([Toast, Dragon], Hand(Toast, Cousin, Cousin, Peek), Hand(Hanky, Stir));
        Assert.Contains(new Option(Act.Play, Toast, 3, 1, Hanky), d.Options());
        Assert.DoesNotContain(d.Options(), o => o.Kind == Peek && o.Count > 1);
        d.Do(new(Act.Play, Toast, 3, 1, Hanky), Rng);
        Assert.Equal((1, 2, 1, 2), (d.Used[Toast], d.Used[Cousin], d.Hands[0][Hanky], d.HandSize(0)));
    }

    [Theory, InlineData(2, 2), InlineData(3, 3), InlineData(5, 2)]
    public void WithTheBiggerPack_GuessesFit_AndTheComputersFinish(int players, int variant)
    {
        for (int seed = 0; seed < 12; seed++)
        {
            var rules = new S(new Random(seed));
            var board = new Board(new BoardConfiguration(S.Size, S.Size) { Players = players, Variant = variant });
            rules.InitializeBoard(board);
            rules.ExecuteMove(board, S.DealFrom + seed, board.CellCount - 1, Player.X);
            for (int k = 0; k < 3000 && rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                var p = S.ToAct(board);
                var d = rules.Read(board);
                var g = d.Guessed(d.ToAct, S.InGame(players, true), Rng);
                for (int c = 1; c <= Kinds; c++) Assert.Equal(d.Pack.Count(x => x == c) + d.Hands.Sum(h => h[c]), g.Pack.Count(x => x == c) + g.Hands.Sum(h => h[c]));
                Assert.All(rules.GetActions(board, p), a => Assert.Contains(a.To, rules.GetValidDestinations(board, a.From, p)));
                int move = rules.ChooseAiMove(board, p, seed % 2 == 0 ? Difficulty.Medium : Difficulty.Easy)!.Value;
                Assert.Contains(move % 10000, rules.GetValidDestinations(board, move / 10000 - 1, p));
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
        }
    }
}
