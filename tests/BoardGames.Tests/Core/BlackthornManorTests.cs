using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static BoardGames.App.Core.Services.Mystery;
using R = BoardGames.App.Core.Services.BlackthornManorRules;
using MysteryMove = BoardGames.App.Core.Services.Mystery.Move;

namespace BoardGames.Tests.Core;

/// <summary>Blackthorn Manor: the house, the deal, walking, questions, notes, naming the thief and the computer detectives.</summary>
public class BlackthornManorTests
{
    private static readonly Random Rng = new(3);

    private static (R Rules, Board Board) NewGame(int players = 3, int seed = 7)
    {
        var rules = new R(new Random(1));
        var board = new Board(new BoardConfiguration(R.Size, R.Size) { Players = players });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, R.DealFrom + seed, board.CellCount - 1, Player.X);
        return (rules, board);
    }

    /// <summary>Three players with six cards each, in order round the table; the answer is the first of each kind.</summary>
    private static Mystery Known()
    {
        var g = Mystery.Deal(3, new Random(1));
        g.Answer = [0, FirstThing, FirstRoom];
        g.Open = [];
        var rest = Enumerable.Range(0, AllCards).Except(g.Answer).ToList();
        for (int p = 0; p < 3; p++) g.Hand[p] = [.. rest.Where((_, k) => k % 3 == p)];
        return g;
    }

    [Fact]
    public void TheHouse_EveryRoomHasDoors_AndIsWithinReach_AndMatchesTheDrawing()
    {
        var g = Mystery.Deal(2, new Random(1));
        Assert.All(Plan, row => Assert.Equal(Wide, row.Length));
        Assert.All(Doors, d => Assert.True(Corridor(At(d.Row, d.Col)) && new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.Any(s => d.Row + s.Item1 is >= 0 and < High && d.Col + s.Item2 is >= 0 and < Wide && Plan[d.Row + s.Item1][d.Col + s.Item2] == 'A' + d.Room)));
        for (int room = 0; room < RoomCount; room++) Assert.Equal('A' + room, Plan[RoomSpot[room] / Wide][RoomSpot[room] % Wide]);
        Assert.All(StartAt, s => Assert.True(Corridor(s)));
        Assert.All(StartAt, s => Assert.All(RoomSpot, r => Assert.True(g.Reach(s, 99, true).ContainsKey(r))));
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root!.FullName, "BoardGames.slnx"))) root = root.Parent;
        string drawn = File.ReadAllText(Path.Combine(root.FullName, "src/BoardGames.App/wwwroot/js/board3d/modern/blackthornManor.js"));
        Assert.All(Plan, row => Assert.Contains($"'{row}'", drawn));
        Assert.Contains(string.Join(", ", Doors.Select(d => $"[{d.Row}, {d.Col}, {d.Room}]")), drawn);
        Assert.Contains(string.Join(", ", CardNames.Select(n => $"'{n}'")), drawn);
    }

    [Theory, InlineData(2, 7, 4), InlineData(3, 6, 0), InlineData(4, 4, 2), InlineData(5, 3, 3), InlineData(6, 3, 0)]
    public void TheDeal_IsEven_AndTheRestLieOpen(int players, int each, int open)
    {
        var (rules, board) = NewGame(players);
        var g = rules.Read(board);
        Assert.All(g.Hand, h => Assert.Equal(each, h.Count));
        Assert.Equal(open, g.Open.Count);
        Assert.Equal(Enumerable.Range(0, AllCards), g.Hand.SelectMany(h => h).Concat(g.Open).Concat(g.Answer).Order());
        Assert.All(g.Answer.Select((c, k) => (c, k)), x => Assert.True(rules.IsSecret(Array.FindIndex(Enumerable.Range(0, board.CellCount).ToArray(), i => rules.IsSecret(i)) + x.k)));
        Assert.True(rules.IsPrivate(R.HandCell(Player.O, 0), PieceType.Pawn) && rules.IsPrivate(R.NoteCell(Player.O, 0), PieceType.Pawn));
        Assert.Equal(PieceType.Pawn, board.GetPiece(R.NoteCell(Player.O, 3)));
        Assert.Equal(PieceType.Pawn, board.GetPiece(R.NoteCell(Player.X, 23)));
    }

    [Fact]
    public void Walking_GoesByCorridorsAndDoors()
    {
        var g = Known();
        var near = g.Reach(At(4, 2), 1);
        Assert.Equal(new[] { RoomSpot[0], At(4, 1), At(4, 3), At(5, 2) }.Order(), near.Keys.Order());
        Assert.Equal([At(3, 5), At(4, 2)], g.Reach(RoomSpot[0], 1).Keys.Order());      // out by either door of the kitchen
        Assert.DoesNotContain(RoomSpot[0], g.Reach(RoomSpot[0], 12).Keys);             // and not straight back in
        g.Place[1] = At(4, 3);
        Assert.DoesNotContain(At(4, 3), g.Reach(At(4, 2), 3).Keys);
        Assert.Contains(At(4, 4), g.Reach(At(4, 2), 2).Keys);                          // people can be walked past
        g.Place[0] = RoomSpot[0];
        g.Do(new(Kind.Passage), Rng);
        Assert.Equal((8, Phase.Ask), (g.RoomNow, g.Now));
    }

    [Fact]
    public void AQuestion_CallsThePersonOver_AndGoesRoundUntilACardIsShown()
    {
        var g = Known();
        (g.Now, g.Place[0]) = (Phase.Ask, RoomSpot[0]);
        int thing = g.Hand[2].First(c => c is >= FirstThing and < FirstRoom), person = g.Hand[2].First(c => c < FirstThing);
        g.Do(new(Kind.Ask, person, thing), Rng);
        Assert.Equal((Phase.Show, 2, RoomSpot[0]), (g.Now, g.Actor, g.Place[person]));  // the second player had none and is passed over
        Assert.Equal([person, thing], g.CanShow(2));
        g.Do(new(Kind.Show, thing), Rng);
        Assert.Equal((Phase.Done, 0, thing), (g.Now, g.Actor, g.LastShown));
        var notes = g.Plain(0);
        Assert.Equal((1, -1, 0), (notes[thing, 2], notes[thing, 1], notes[person, 2]));
        Assert.Equal((-1, -1), (notes[person, 1], notes[FirstRoom, 1]));
        // The third player, who only listened, knows less of it.
        Assert.Equal(0, g.Plain(1)[thing, 2]);

        (g.Now, g.LastShown) = (Phase.Ask, -1);
        g.Do(new(Kind.Ask, 0, FirstThing), Rng);
        Assert.Equal((Phase.Done, -1, -1), (g.Now, g.LastShown, g.Asked[^1].Shown));
        Assert.Equal([0, FirstThing, FirstRoom], g.Settled(g.Deduced(0)));
        Assert.Equal([-1, -1, -1], g.Settled(g.Deduced(1)));                           // for the others it might be a bluff
    }

    [Fact]
    public void WhoeverIsCalledToARoom_MayAskThere()
    {
        var g = Known();
        (g.Now, g.Place[0]) = (Phase.Ask, RoomSpot[4]);
        g.Do(new(Kind.Ask, 1, FirstThing), Rng);
        while (g.Now == Phase.Show) g.Do(g.Options()[0], Rng);
        g.Do(new(Kind.End), Rng);
        Assert.Equal((1, 4), (g.Turn, g.RoomNow));
        Assert.Contains(new MysteryMove(Kind.Stay), g.Options());
        g.Do(new(Kind.Stay), Rng);
        Assert.Equal(Phase.Ask, g.Now);
    }

    [Fact]
    public void NamingTheThief_RightWins_WrongIsOut_AndTheLastOneLeftWins()
    {
        var g = Known();
        var right = g.Copy();
        right.Do(new(Kind.Accuse, 0, FirstThing, FirstRoom), Rng);
        Assert.Equal((Phase.Over, 0), (right.Now, right.Turn));
        g.Do(new(Kind.Accuse, 1, FirstThing, FirstRoom), Rng);
        Assert.Equal((Phase.Start, 1, true), (g.Now, g.Turn, g.Out[0]));
        g.Do(new(Kind.Accuse, 1, FirstThing, FirstRoom), Rng);
        Assert.Equal((Phase.Over, 2), (g.Now, g.Turn));
    }

    [Theory, InlineData(2), InlineData(3), InlineData(4), InlineData(6)]
    public void WhatIsWorkedOut_IsAlwaysTrue_AndTheSamplesFitIt(int players)
    {
        for (int seed = 0; seed < 12; seed++)
        {
            var rng = new Random(seed);
            var g = Mystery.Deal(players, rng);
            for (int k = 0; k < 400 && g.Now != Phase.Over; k++)
            {
                g.Do(g.Pick(rng, 1), rng);
                if (k % 7 != 0) continue;
                for (int p = 0; p < players; p++)
                {
                    var has = g.Deduced(p);
                    for (int c = 0; c < AllCards; c++) for (int q = 0; q < players; q++) if (has[c, q] != 0) Assert.Equal(g.Hand[q].Contains(c), has[c, q] == 1);
                    foreach (var way in g.Samples(p, rng, 3, 60))
                    {
                        for (int q = 0; q < players; q++) Assert.Equal(g.Hand[q].Count, way.Count(w => w == q));
                        Assert.Equal(3, way.Count(w => w == players));
                    }
                }
            }
        }
    }

    [Theory, InlineData(2, Difficulty.Medium), InlineData(3, Difficulty.Easy), InlineData(4, Difficulty.Hard), InlineData(6, Difficulty.Medium)]
    public void TheComputersPlayAWholeGame(int players, Difficulty level)
    {
        for (int seed = 0; seed < (level == Difficulty.Hard ? 2 : 6); seed++)
        {
            var (rules, board) = NewGame(players, seed);
            for (int k = 0; k < 4000 && rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                var p = R.ToAct(board);
                int move = rules.ChooseAiMove(board, p, level)!.Value;
                var before = board.Clone();
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
                string said = rules.Describe(before, board, move / 10000 - 1, move % 10000, p)!;
                Assert.False(string.IsNullOrEmpty(said));
                // Nobody learns from the move list which card was shown.
                if (move % 10000 >= R.HandCells) Assert.Equal("Shows a card", said);
                // Reading the board and writing it back loses nothing.
                var g = rules.Read(board);
                for (int c = 0; c < AllCards; c++) if (g.Seen[(int)p - 1, c] > 0) Assert.Contains(c, g.Hand[g.Seen[(int)p - 1, c] - 1]);
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
            Assert.StartsWith("It was ", rules.DescribeResult(board, p => p.ToString()));
        }
    }

    [Fact]
    public void InTheStrictGame_PeopleBlockTheWay_AndEveryCardIsDealt()
    {
        var g = Mystery.Deal(4, new Random(1), strict: true);
        Assert.Empty(g.Open);
        Assert.Equal([5, 5, 4, 4], g.Hand.Select(h => h.Count));
        // From the corner of the study's corridor, somebody stands in the only way on.
        g.Place[0] = At(0, 6);
        g.Place[1] = At(1, 6);
        g.Place[2] = At(0, 7);
        Assert.Empty(g.Reach(g.Place[0], 12));
        g.Out[1] = true; // whoever is out can be passed
        Assert.NotEmpty(g.Reach(g.Place[0], 12));
        g.Out[1] = g.Strict = false;
        Assert.NotEmpty(g.Reach(g.Place[0], 12));
    }

    [Fact]
    public void MarksOfOnesOwn_StayInTheNotebook()
    {
        var (rules, board) = NewGame(3);
        var p = R.ToAct(board);
        rules.ExecuteMove(board, R.MarkFrom, 0, p);
        rules.ExecuteMove(board, -1, R.ListCells + 13, p);
        rules.ExecuteMove(board, R.MarkedFrom + 2, 0, p);
        rules.ExecuteMove(board, R.MarkedFrom + 1, 0, p);
        rules.ExecuteMove(board, R.MarkedFrom + 1, 0, p);
        rules.ExecuteMove(board, R.BackFrom, 0, p);
        int cell = R.MarkCell(p, 13);
        Assert.Equal((2 << 2 | 1 << 4, true), (board.GetCount(cell), rules.IsPrivate(cell, board.GetPiece(cell))));
        Assert.Contains("Music room: player 2 ✔, player 3 ?", rules.Label(cell, R.Size, p, PieceType.Pawn, board.GetCount(cell), true));
        rules.ExecuteMove(board, R.RollFrom, 0, p);
        Assert.Equal((2 << 2 | 1 << 4, p), (board.GetCount(cell), R.ToAct(board)));
        var all = Enumerable.Range(1, 6).SelectMany(q => Enumerable.Range(0, AllCards).Select(c => R.MarkCell((Player)q, c))).ToList();
        Assert.Equal(126, all.Distinct().Count(c => c < R.PeopleCells && c % R.Size >= Wide));
    }

    [Theory, InlineData(3), InlineData(5)]
    public void TheComputersSolveTheStrictGame(int players)
    {
        var rules = new R(new Random(1));
        var board = new Board(new BoardConfiguration(R.Size, R.Size) { Players = players, Variant = 1 });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, R.DealFrom + 7, board.CellCount - 1, Player.X);
        for (int k = 0; k < 5000 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            var side = R.ToAct(board);
            int move = rules.ChooseAiMove(board, side, Difficulty.Medium)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, side);
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
    }
}
