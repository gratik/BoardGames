using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using BoardGames.App.Components.Game.Rendering;
using System.Linq;
using H = BoardGames.App.Core.Services.HomeworldsRules;

namespace BoardGames.Tests.Core;

/// <summary>Homeworlds: setting up, the four powers, sacrifices, catastrophes, the end, and the computer.</summary>
public class HomeworldsTests
{
    private const int Small = 0, Medium = 1, Large = 2;

    [Fact]
    public void ShipCells_RoundTripForEveryLayoutAndPreserveFourOldLiterals()
    {
        Assert.Equal(2, H.ShipCell(0, 0, 0));
        Assert.Equal(25, H.ShipCell(0, 1, 11));
        Assert.Equal(476, H.ShipCell(0, 2, 0));
        Assert.Equal(499, H.ShipCell(0, 3, 11));

        var cells = new HashSet<int>();
        for (int system = 0; system < 15; system++)
            for (int side = 0; side < 6; side++)
                for (int kind = 0; kind < 12; kind++)
                {
                    int cell = H.ShipCell(system, side, kind);
                    Assert.True(cells.Add(cell));
                    Assert.True(cell < 1681);
                    Assert.False(cell >= 0 && cell < H.Systems * H.Size && cell % H.Size < 2);
                    Assert.NotInRange(cell, H.BankRow * H.Size, H.BankRow * H.Size + 11);
                    Assert.NotInRange(cell, H.StateRow * H.Size, H.StateRow * H.Size + 27);
                    Assert.InRange(cell, 0, 1680);
                }
    }

    [Theory, InlineData(5, 10, 2), InlineData(6, 20, 3)]
    public void EvilMasks_AreAllAscendingAndEvenlyDistributed(int players, int count, int evil)
    {
        var masks = Enumerable.Range(TableGame.DealFrom, count)
            .Select(deal => H.EvilMask(players, deal))
            .Distinct()
            .ToArray();
        Assert.Equal(count, masks.Length);
        Assert.All(masks, mask => Assert.Equal(evil, System.Numerics.BitOperations.PopCount((uint)mask)));
    }

    [Fact]
    public void EvilMasks_ThreeAndFourKeepTheirLiterals()
    {
        Assert.Equal([1, 2, 4, 1], Enumerable.Range(TableGame.DealFrom, 4).Select(d => H.EvilMask(3, d)));
        Assert.Equal([3, 5, 9, 6, 10, 12], Enumerable.Range(TableGame.DealFrom, 6).Select(d => H.EvilMask(4, d)));
    }

    [Theory, InlineData(2), InlineData(3), InlineData(4)]
    public void SmallBoardAndLargeBoardGiveTheSameMediumMoves(int players)
    {
        var smallRules = new H(new Random(123)) { CountOnly = true };
        var largeRules = new H(new Random(123)) { CountOnly = true };
        var small = new Board(new BoardConfiguration(H.Size, H.Size) { Players = players });
        var large = new Board(new BoardConfiguration(H.BigSize, H.BigSize) { Players = players });
        smallRules.InitializeBoard(small);
        largeRules.InitializeBoard(large);
        for (int click = 0; click < 60
            && smallRules.CheckResult(small) == GameResult.InProgress
            && largeRules.CheckResult(large) == GameResult.InProgress; click++)
        {
            var player = Turn(small);
            int move = smallRules.ChooseAiMove(small, player, Difficulty.Medium)!.Value;
            Assert.Equal(move, largeRules.ChooseAiMove(large, player, Difficulty.Medium));
            smallRules.ExecuteMove(small, move / 10000 - 1, move % 10000, player);
            largeRules.ExecuteMove(large, move / 10000 - 1, move % 10000, player);
        }
    }

    [Fact]
    public void SixPlayerBoardRoundTripsEveryFarAndNearSide()
    {
        var rules = new H(new Random(5));
        var board = new Board(new BoardConfiguration(H.BigSize, H.BigSize) { Players = 6 });
        rules.InitializeBoard(board);
        var galaxy = new H.Galaxy(board);
        foreach (int system in new[] { 0, 5, 11, 12, 14 })
            foreach (int side in Enumerable.Range(0, 6))
                for (int kind = 0; kind < H.Kinds; kind++)
                    galaxy.Ship(system, side, kind) = 1;
        galaxy.Write(board);
        var read = new H.Galaxy(board);
        foreach (int system in new[] { 0, 5, 11, 12, 14 })
            foreach (int side in Enumerable.Range(0, 6))
                for (int kind = 0; kind < H.Kinds; kind++)
                    Assert.Equal(1, read.Ship(system, side, kind));

        var clone = board.Clone();
        read.Write(clone);
        Assert.Equal(clone.CellCount, board.CellCount);
        for (int i = 0; i < board.CellCount; i++)
        {
            Assert.Equal(clone[i], board[i]);
            Assert.Equal(clone.GetCount(i), board.GetCount(i));
        }
    }

    /// <summary>South: large blue and small yellow stars, a large green ship. North: medium blue and large red, a large green ship.</summary>
    private static (H Rules, Board Board) NewGame()
    {
        var rules = new H(new Random(1));
        var board = new Board(new BoardConfiguration(H.Size, H.Size));
        rules.InitializeBoard(board);
        foreach (var (p, kinds) in new[] { (Player.X, new[] { H.Kind(H.Blue, Large), H.Kind(H.Yellow, Small), H.Kind(H.Green, Large) }), (Player.O, [H.Kind(H.Blue, Medium), H.Kind(H.Red, Large), H.Kind(H.Green, Large)]) })
            foreach (int k in kinds) rules.ExecuteMove(board, -1, H.BankCell(k), p);
        return (rules, board);
    }

    private static void Edit(Board board, Action<H.Galaxy> change)
    {
        var g = new H.Galaxy(board);
        change(g);
        g.Write(board);
    }

    private static int Pieces(Board board) => Enumerable.Range(0, 16 * H.Size)
        .Sum(c => c / H.Size == H.BankRow || c % H.Size >= 2 ? board.GetCount(c) : Math.Min(1, board.GetCount(c)));

    [Fact]
    public void SettingUp_TakesTwoStarsAndALargeShip()
    {
        var (rules, board) = NewGame();
        Assert.Equal(2, board.GetCount(H.BankCell(H.Kind(H.Blue, Large))));
        Assert.Equal(1, board.GetCount(H.ShipCell(0, 0, H.Kind(H.Green, Large))));
        Assert.Equal(36, Pieces(board));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        // South can move (yellow star), build (green ship) and trade (blue star), but not attack.
        Assert.Equal(["Move", "Build", "Trade", "Sacrifice a ship", "Pass"], rules.GetActions(board, Player.X).Select(a => a.Label));
    }

    [Fact]
    public void Building_GivesTheSmallestThereIs_AndEndsTheTurn()
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, H.ActFrom + H.Green, 0, Player.X);
        rules.ExecuteMove(board, -1, H.ShipCell(0, 0, H.Kind(H.Green, Large)), Player.X);
        Assert.Equal(1, board.GetCount(H.ShipCell(0, 0, H.Kind(H.Green, Small))));
        Assert.Empty(rules.GetAvailableMoves(board, Player.X));
        Assert.NotEmpty(rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void Moving_FindsStarsOfOtherSizes_AndEmptyOnesGoBack()
    {
        var (rules, board) = NewGame();
        Edit(board, g => { g.Ship(0, 0, H.Kind(H.Yellow, Small))++; g.Bank[H.Kind(H.Yellow, Small)]--; });
        rules.ExecuteMove(board, H.ActFrom + H.Yellow, 0, Player.X);
        int scout = H.ShipCell(0, 0, H.Kind(H.Yellow, Small));
        // The homeworld has a small and a large star, so only medium stars can be reached.
        Assert.All(rules.GetValidDestinations(board, scout, Player.X), c => Assert.Equal(Medium, c % H.Size % 3));
        rules.ExecuteMove(board, scout, H.BankCell(H.Kind(H.Red, Medium)), Player.X);
        Assert.Equal(H.Kind(H.Red, Medium) + 1, board.GetCount(H.StarCell(2)));
        rules.ExecuteMove(board, H.EndFrom, 0, Player.O);
        rules.ExecuteMove(board, H.ActFrom + H.Yellow, 0, Player.X);
        rules.ExecuteMove(board, H.ShipCell(2, 0, H.Kind(H.Yellow, Small)), H.StarCell(0), Player.X);
        Assert.Equal(0, board.GetCount(H.StarCell(2)));
        Assert.Equal(36, Pieces(board));
    }

    [Fact]
    public void Attacking_TakesShipsNoBiggerThanYourBiggest()
    {
        var (rules, board) = NewGame();
        Edit(board, g => { g.Ship(1, 0, H.Kind(H.Red, Medium))++; g.Ship(1, 1, H.Kind(H.Yellow, Small))++; g.Bank[H.Kind(H.Red, Medium)]--; g.Bank[H.Kind(H.Yellow, Small)]--; });
        rules.ExecuteMove(board, H.ActFrom + H.Red, 0, Player.X);
        Assert.Equal([H.ShipCell(1, 1, H.Kind(H.Yellow, Small))], rules.GetValidDestinations(board, -1, Player.X));
        rules.ExecuteMove(board, -1, H.ShipCell(1, 1, H.Kind(H.Yellow, Small)), Player.X);
        Assert.Equal(Player.X, board[H.ShipCell(1, 0, H.Kind(H.Yellow, Small))]);
    }

    [Fact]
    public void ASacrificedLargeShip_GivesThreeActions()
    {
        var (rules, board) = NewGame();
        Edit(board, g => { g.Ship(0, 0, H.Kind(H.Yellow, Medium))++; g.Bank[H.Kind(H.Yellow, Medium)]--; });
        rules.ExecuteMove(board, H.ActFrom + 4, 0, Player.X);
        rules.ExecuteMove(board, -1, H.ShipCell(0, 0, H.Kind(H.Green, Large)), Player.X);
        int yellow = H.ShipCell(0, 0, H.Kind(H.Yellow, Medium));
        rules.ExecuteMove(board, -1, yellow, Player.X); // no green left there, but the sacrifice carries it
        rules.ExecuteMove(board, -1, yellow, Player.X);
        Assert.Equal(2, board.GetCount(H.ShipCell(0, 0, H.Kind(H.Yellow, Small))));
        Assert.NotEmpty(rules.GetValidDestinations(board, -1, Player.X)); // one action still to go; four yellows with the star: a catastrophe is on offer too
        Assert.Contains(rules.GetActions(board, Player.X), a => a.From >= H.BoomFrom);
    }

    [Fact]
    public void ACatastrophe_ClearsAColour_AndAnEmptyHomeworldLoses()
    {
        var (rules, board) = NewGame();
        Edit(board, g => { g.Ship(1, 1, H.Kind(H.Green, Small)) += 2; g.Ship(1, 0, H.Kind(H.Green, Medium))++; g.Bank[H.Kind(H.Green, Small)] -= 2; g.Bank[H.Kind(H.Green, Medium)]--; });
        rules.ExecuteMove(board, H.BoomFrom + 1 * 4 + H.Green, 0, Player.X);
        Assert.Equal(0, board.GetCount(H.ShipCell(1, 1, H.Kind(H.Green, Large))));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board)); // the turn isn't over
        rules.ExecuteMove(board, H.EndFrom, 0, Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Equal(36, Pieces(board));
    }

    [Theory, InlineData(Difficulty.Medium), InlineData(Difficulty.Hard)]
    public void TheComputer_BlowsUpAnOpenHomeworld(Difficulty level)
    {
        var (rules, board) = NewGame();
        Edit(board, g => { g.Ship(1, 1, H.Kind(H.Green, Small)) += 2; g.Ship(1, 0, H.Kind(H.Green, Medium))++; g.Bank[H.Kind(H.Green, Small)] -= 2; g.Bank[H.Kind(H.Green, Medium)]--; });
        for (int k = 0; k < 8 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            int move = rules.ChooseAiMove(board, Player.X, level)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.X);
        }
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Theory, InlineData(H.Blue), InlineData(H.Yellow), InlineData(H.Red)]
    public void TheComputerSettles_EvenWhenAColourHasRunOut(int colour)
    {
        // South takes all it can of the large pieces of one colour, so North may want one that is gone.
        for (int seed = 0; seed < 40; seed++)
        {
            var rules = new H(new Random(seed));
            var board = new Board(new BoardConfiguration(H.Size, H.Size));
            rules.InitializeBoard(board);
            for (int k = 0; k < 3; k++) rules.ExecuteMove(board, -1, H.BankCell(H.Kind(colour, Large)), Player.X);
            for (int k = 0; k < 3; k++)
            {
                int move = rules.ChooseAiMove(board, Player.O, Difficulty.Easy)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.O);
            }
            Assert.Equal(36, Pieces(board));
        }
    }

    // Seed 10001 just before South shuttled six ships and North passed six times.
    // North's medium and large stars need a small neighbour. All 36 pieces are in play.
    private static Board[] IsolatedNorth()
    {
        var (rules, board) = NewGame();
        var g = new H.Galaxy { Picks = 6, Fresh = 1 };
        Array.Clear(g.Bank);
        new byte[] { 12, 1, 12, 2, 8, 0, 5, 0, 3, 0, 11, 0, 11, 0, 11, 0, 3, 0 }.CopyTo(g.Stars, 0);
        int[][] south = [[5, 5, 6, 8, 11], [], [3, 3], [0, 1, 1, 9], [4], [3, 4], [6, 7], [6, 8], [0, 2]];
        for (int s = 0; s < south.Length; s++)
            foreach (int kind in south[s]) g.Ship(s, 0, kind)++;
        foreach (int kind in new[] { 5, 7, 8, 9, 9 }) g.Ship(1, 1, kind)++;
        g.Write(board);
        Assert.Equal(36, Pieces(board));
        var history = new List<Board> { board.Clone() };
        (int System, int Kind, int Destination)[] moves =
            [(3, 1, 4), (2, 3, 8), (8, 2, 7), (0, 5, 7), (8, 0, 5), (0, 11, 2)];
        foreach (var (system, kind, destination) in moves)
        {
            Play(H.ActFrom + H.Yellow, 0);
            Play(H.ShipCell(system, 0, kind), H.StarCell(destination));
            Play(H.EndFrom, 0);
        }
        return history.ToArray();

        void Play(int from, int to)
        {
            rules.ExecuteMove(board, from, to, Turn(board));
            history.Add(board.Clone());
        }
    }

    [Theory, InlineData(Difficulty.Medium), InlineData(Difficulty.Hard)]
    public void QuietFleet_OpensARouteToTheIsolatedHome(Difficulty level)
    {
        var history = IsolatedNorth();
        var board = history[^1].Clone();
        var rules = new H(new Random(1)) { CountOnly = true };
        for (int i = 0; i < 3 && Turn(board) == Player.X; i++)
        {
            int move = rules.ChooseAiMove(board, Player.X, level, history)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.X);
        }
        var g = new H.Galaxy(board);
        Assert.Equal(Player.O, Turn(board));
        Assert.Contains(Enumerable.Range(2, H.Systems - 2), s => g.Exists(s) && g.Linked(s, 1) && g.Has(s, 0));
    }

    [Theory, InlineData(Difficulty.Easy), InlineData(Difficulty.Medium), InlineData(Difficulty.Hard)]
    public void WhenEveryTurnLoses_ItPasses(Difficulty level)
    {
        // South's only ship is a large red one at home, with yellow and blue stars there and nothing to trade for.
        // It can attack nobody, so whatever it does with that ship leaves home empty.
        var board = new Board(new BoardConfiguration(H.Size, H.Size));
        var g = new H.Galaxy { Picks = 6, Fresh = 1 };
        Array.Clear(g.Bank);
        new byte[] { 12, 5, 11, 1, 10, 0 }.CopyTo(g.Stars, 0);
        g.Ship(0, 0, H.Kind(H.Red, Large)) = 1;
        g.Ship(1, 1, H.Kind(H.Green, Large)) = 1;
        g.Write(board);
        int move = new H(new Random(1)) { CountOnly = true }.ChooseAiMove(board, Player.X, level)!.Value;
        Assert.Equal((H.EndFrom, 0), (move / 10000 - 1, move % 10000));
    }

    [Fact]
    public void AGameForTwo_IsDrawnAfterFiveHundredTurnsEach()
    {
        var (rules, board) = NewGame();
        // Every turn starts in another position, as the number of a small green ship tells them apart.
        var starts = Enumerable.Range(0, H.TurnLimit + 1).Select(i =>
        {
            var b = board.Clone();
            b.SetCount(H.ShipCell(2, 0, 0), 1 + i);
            return b;
        }).ToList();
        Assert.Null(rules.CheckHistory(starts[..H.TurnLimit], Player.X));
        Assert.Equal(GameResult.Draw, rules.CheckHistory(starts, Player.X)!.Value.Result);
    }

    [Fact]
    public void HardStagesACatastropheAgainstMixedDefenders()
    {
        // Seed 3 after 372 clicks. North already controls the approach at E.
        // South has two greens and two reds at home and can take a lone arrival.
        var rules = new H(new Random(1)) { CountOnly = true };
        var board = new Board(new BoardConfiguration(H.Size, H.Size));
        var g = new H.Galaxy { Side = 1, Picks = 6, Fresh = 1 };
        Array.Clear(g.Bank);
        new byte[] { 12, 5, 11, 1, 3, 0, 11, 0, 3, 0, 10, 0, 1, 0 }.CopyTo(g.Stars, 0);
        int[][] ships = [[1, 2, 6, 7], [4, 5, 6, 11], [3, 3, 8, 9], [4, 7], [3, 5, 7, 8, 10], [0, 1, 1, 6, 8, 9], [5, 11]];
        for (int s = 0; s < ships.Length; s++)
            foreach (int k in ships[s]) g.Ship(s, s is 0 or 5 ? 0 : 1, k)++;
        g.Write(board);
        Assert.Equal(36, Pieces(board));

        // Only the length of the earlier history matters. Replay the twelve quiet turns.
        var history = Enumerable.Repeat(new Board(new BoardConfiguration(H.Size, H.Size)), 372).ToList();
        history.Add(board.Clone());
        Move(4, H.Yellow, Small, 3);
        Rebuild(0);
        Move(4, H.Green, Medium, 1);
        Rebuild(5);
        Move(1, H.Yellow, Medium, 4);
        Rebuild(0);
        Move(1, H.Green, Small, 2);
        Rebuild(5);
        Rebuild(2, 3);
        Rebuild(0);
        Move(1, H.Blue, Large, 2);
        Rebuild(0);
        Assert.True(H.Quiet(history));
        Assert.Equal(0, H.Siege(new H.Galaxy(board), 1));
        // Either star can be attacked. Start bringing matching ships to E.
        var staged = board.Clone();
        for (int i = 0; i < 3 && Turn(staged) == Player.O; i++)
        {
            int click = rules.ChooseAiMove(staged, Player.O, Difficulty.Hard, history)!.Value;
            rules.ExecuteMove(staged, click / 10000 - 1, click % 10000, Player.O);
        }
        Assert.Equal(Player.X, Turn(staged));
        var after = new H.Galaxy(staged);
        Assert.Equal(2, Math.Max(after.Crowd(6, H.Blue), after.Crowd(6, H.Yellow)));

        // Continue the actual blue attack. Sacrificing a large yellow and
        // three blues to destroy just one star looks bad on material alone.
        Move(2, H.Blue, Small, 6);
        Rebuild(5);
        Move(4, H.Blue, Medium, 6);
        Rebuild(5);
        for (int i = 0; i < 7 && Turn(board) == Player.O; i++)
            Play(rules.ChooseAiMove(board, Player.O, Difficulty.Hard, history)!.Value);
        Assert.Equal(Player.X, Turn(board));
        Assert.Equal(0, board.GetCount(H.StarCell(0, 1)));

        void Move(int from, int colour, int size, int to)
        {
            Play((H.ActFrom + H.Yellow + 1) * 10000);
            Play((H.ShipCell(from, 1, H.Kind(colour, size)) + 1) * 10000 + H.StarCell(to));
        }

        void Rebuild(int from, int? to = null)
        {
            int side = (int)Turn(board) - 1;
            Play((H.ActFrom + 5) * 10000);
            Play(H.ShipCell(from, side, H.Kind(H.Green, Small)));
            Play(H.ShipCell(to ?? from, side, H.Kind(H.Green, from == 5 ? Large : Medium)));
        }

        void Play(int click)
        {
            rules.ExecuteMove(board, click / 10000 - 1, click % 10000, Turn(board));
            history.Add(board.Clone());
        }
    }

    [Fact]
    public void Siege_NeedsEnoughMovesToOvercrowdAllDefendersAtOnce()
    {
        var (_, board) = NewGame();
        var g = new H.Galaxy(board);
        // North has one green defender. Three green arrivals would destroy it.
        g.Stars[4] = (byte)(H.Kind(H.Blue, Small) + 1);
        g.Ship(2, 0, H.Kind(H.Green, Small)) = 2;
        g.Ship(2, 0, H.Kind(H.Yellow, Medium)) = 1;
        Assert.Equal(0, H.Siege(g, 0));
        g.Ship(0, 0, H.Kind(H.Yellow, Large)) = 1;
        int two = H.Siege(g, 0);
        Assert.True(two > 0);
        g.Ship(2, 0, H.Kind(H.Green, Small))++;
        Assert.True(H.Siege(g, 0) > two);
        g.Ship(1, 1, H.Kind(H.Red, Small))++;
        Assert.Equal(0, H.Siege(g, 0));
    }

    [Fact]
    public void QuietFleet_RebuildingTheSameSmallGreenShipIsNoGain()
    {
        var (rules, board) = NewGame();
        int green = H.Kind(H.Green, Small);
        Edit(board, g => { g.Ship(0, 0, green)++; g.Bank[green]--; });
        var history = new List<Board> { board.Clone() };
        for (int i = 0; i < 6; i++)
        {
            Play(H.ActFrom + 4, 0);
            Play(-1, H.ShipCell(0, 0, green));
            Play(-1, H.ShipCell(0, 0, H.Kind(H.Green, Large)));
            Play(H.EndFrom, 0);
        }
        Assert.True(H.Quiet(history));

        void Play(int from, int to)
        {
            rules.ExecuteMove(board, from, to, Turn(board));
            history.Add(board.Clone());
        }
    }

    [Fact]
    public void QuietFleet_CountsTurnsAndNotClicksOrNetShipCount()
    {
        var history = IsolatedNorth();
        Assert.False(H.Quiet(history[1..]));
        Assert.True(H.Quiet(history));
        // A trade changes the colour even though the number and size stay the same.
        Edit(history[^1], g => { g.Ship(0, 0, 5)--; g.Ship(0, 0, 2)++; });
        Assert.False(H.Quiet(history));
    }

    // ── Three and four ──────────────────────────────────────────────

    private static (H Rules, Board Board) Crowd(int players, int variant = 0, int seed = 0)
    {
        var rules = new H(new Random(2)) { RoleThinkMs = int.MaxValue };
        int size = players <= 4 ? H.Size : H.BigSize;
        var board = new Board(new BoardConfiguration(size, size) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        if (variant == H.Secret) rules.ExecuteMove(board, TableGame.DealFrom + seed, 0, Player.X);
        for (int p = 1; p <= players; p++)
            foreach (int k in new[] { H.Kind(H.Blue, p % 2), H.Kind(H.Red, Large), H.Kind(H.Green, Large) }) rules.ExecuteMove(board, -1, H.BankCell(k), (Player)p);
        return (rules, board);
    }

    private static Player Turn(Board board) => board[H.StateRow * H.Size];
    private static int All(H.Galaxy g) => g.Ships.Sum(n => n) + g.Bank.Sum(n => n) + g.Stars.Count(n => n > 0);
    /// <summary>Takes the only ship off an empire's homeworld, as if it had been lost there.</summary>
    private static void Empty(Board board, int side) => Edit(board, g => { g.Ship(side, side, H.Kind(H.Green, Large))--; g.Bank[H.Kind(H.Green, Large)]++; });

    [Theory, InlineData(3), InlineData(4), InlineData(5), InlineData(6)]
    public void MoreEmpires_HaveMorePieces_AndEachItsOwnHomeworld(int players)
    {
        var (rules, board) = Crowd(players);
        var g = new H.Galaxy(board);
        Assert.Equal((players + 1) * H.Kinds, All(g));
        Assert.All(Enumerable.Range(0, players), s => Assert.True(g.Alive(s)));
        Assert.Equal((Player.X, GameResult.InProgress), (Turn(board), rules.CheckResult(board)));
        Assert.Contains("Knock out North", rules.DescribePhase(board, Player.X));
        rules.ExecuteMove(board, H.ActFrom + H.Green, 0, Player.X);
        rules.ExecuteMove(board, -1, H.ShipCell(0, 0, H.Kind(H.Green, Large)), Player.X);
        Assert.Equal(Player.O, Turn(board));
    }

    [Fact]
    public void KnockingOutTheNextEmpireWins_AndAnyOtherOnlyLeaves()
    {
        var (rules, board) = Crowd(4);
        Empty(board, 1);
        rules.ExecuteMove(board, H.EndFrom, 0, Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));

        (rules, board) = Crowd(4);
        Empty(board, 2);
        rules.ExecuteMove(board, H.EndFrom, 0, Player.X);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        Assert.Contains("Knock out East", rules.DescribePhase(board, Player.O)); // West is gone
        rules.ExecuteMove(board, H.EndFrom, 0, Player.O);
        Assert.Equal(Player.P4, Turn(board));
        Assert.Equal(60, All(new H.Galaxy(board)));
    }

    [Fact]
    public void SoutheastKnocksOutSouthAndWinsWhileAnOtherVictimOnlyLeaves()
    {
        var (rules, board) = Crowd(6);
        Edit(board, g => g.Side = 5);
        Empty(board, 0);
        rules.ExecuteMove(board, H.EndFrom, 0, Player.P6);
        Assert.Equal(GameResult.P6Wins, rules.CheckResult(board));

        (rules, board) = Crowd(6);
        Edit(board, g => g.Side = 0);
        Empty(board, 2);
        rules.ExecuteMove(board, H.EndFrom, 0, Player.X);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        Assert.True(new H.Galaxy(board).IsOut(2));
    }

    [Fact]
    public void TheLastEmpireStandingWins()
    {
        var (rules, board) = Crowd(3, 1);
        Empty(board, 1);
        rules.ExecuteMove(board, H.EndFrom, 0, Player.X);
        Assert.Equal((GameResult.InProgress, Player.P3), (rules.CheckResult(board), Turn(board)));
        Empty(board, 0);
        rules.ExecuteMove(board, H.EndFrom, 0, Player.P3);
        Assert.Equal(GameResult.P3Wins, rules.CheckResult(board));
        Assert.Equal("South and North are knocked out", rules.CheckHistory([board], Player.X)!.Value.Reason);
    }

    [Fact]
    public void WestsShips_MoveAndAreTaken_LikeAnyOthers()
    {
        var (rules, board) = Crowd(4);
        int small = H.Kind(H.Yellow, Small);
        Edit(board, g => { g.Side = 2; g.Ship(2, 2, small)++; g.Bank[small]--; });
        rules.ExecuteMove(board, H.ActFrom + H.Yellow, 0, Player.P3);
        Assert.DoesNotContain(H.StarCell(1), rules.GetValidDestinations(board, H.ShipCell(2, 2, small), Player.P3)); // both have a large star
        rules.ExecuteMove(board, H.ShipCell(2, 2, small), H.BankCell(small), Player.P3);
        Assert.Equal(1, new H.Galaxy(board).Ship(4, 2, small));

        Edit(board, g => { g.Side = 3; g.Ship(4, 3, H.Kind(H.Red, Small))++; g.Bank[H.Kind(H.Red, Small)]--; });
        rules.ExecuteMove(board, H.ActFrom + H.Red, 0, Player.P4);
        rules.ExecuteMove(board, -1, H.ShipCell(4, 2, small), Player.P4);
        Assert.Equal((0, 1), (new H.Galaxy(board).Ship(4, 2, small), new H.Galaxy(board).Ship(4, 3, small)));
    }

    private static GameEngine Engine() => new(Mock.Of<IAiPlayer>(), [new TicTacToeRules(), new H()], Mock.Of<ILogger<GameEngine>>());

    [Theory, InlineData(3), InlineData(4)]
    public async Task PrivateDealAndReplay(int players)
    {
        var engine = Engine();
        var config = new BoardConfiguration(H.Size, H.Size) { Players = players, Variant = H.Secret };
        await engine.StartGame(GameType.Homeworlds, GameMode.Online, Difficulty.Medium, config);
        await engine.HumanMove(TableGame.DealFrom + 7421, 0);
        var seats = PlayerTurns.InPlay(players);
        string? Own(Player p) => H.Role(engine.Board, p, p);
        var dealt = seats.Select(Own).ToArray();
        Assert.Equal(2, dealt.Count(r => r == "Good"));
        Assert.Equal(players - 2, dealt.Count(r => r == "Evil"));
        Assert.Equal("Roles dealt", Assert.Single(engine.MoveNotations));
        foreach (var viewer in seats.Append(Player.None))
        {
            foreach (var seat in seats) Assert.Equal(seat == viewer ? Own(seat) : null, H.Role(engine.Board, seat, viewer));
            var state = BoardSceneState.Build(engine, new(), [], null, viewer: viewer);
            Assert.Empty(state.LastMove);
            Assert.DoesNotContain(TableGame.DealFrom + 7421, state.Counts);
        }
        await engine.HumanMove(-1, H.BankCell(1));
        await engine.UndoMove();
        Assert.Single(engine.MoveHistory);
        Assert.Equal(dealt, seats.Select(Own));
        await engine.RestoreGame(GameType.Homeworlds, GameMode.PvP, Difficulty.Medium, config, engine.MoveHistory.ToArray());
        Assert.Equal(dealt, seats.Select(Own));
    }

    [Fact]
    public async Task LegacyThreeSeatGameStillDrawsOnRepetition()
    {
        var engine = Engine();
        await engine.RestoreGame(GameType.Homeworlds, GameMode.PvP, Difficulty.Medium,
            new BoardConfiguration(28, 28) { Players = 3 },
            [430, 422, 428, 429, 422, 428, 430, 422, 428,
             2000110000, 2000110000, 2000110000, 2000110000, 2000110000, 2000110000]);
        Assert.Equal(GameResult.Draw, engine.Result);
        Assert.Equal(15, engine.MoveHistory.Count);
    }

    [Theory, InlineData(1), InlineData(2), InlineData(3)]
    public void EvilTakingAnyOpponentWinsEvenIfAlsoLost(int victim)
    {
        var (rules, board) = Crowd(4, H.Secret);
        Empty(board, victim);
        if (victim == 3) Empty(board, 0);
        rules.ExecuteMove(board, H.EndFrom, 0, Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.False(rules.ArePartners(board, Player.X, Player.O));
        Assert.Equal("Evil", H.Role(board, Player.X, Player.None));
        Assert.NotNull(H.Role(board, (Player)(victim + 1), Player.None));
        Assert.Null(H.Role(board, (Player)(victim == 2 ? 4 : 3), Player.None));
    }

    [Fact]
    public void GoodSharesEvenAfterElimination()
    {
        var (rules, board) = Crowd(4, H.Secret, 5);
        Empty(board, 0);
        rules.ExecuteMove(board, H.EndFrom, 0, Player.X);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        Assert.Equal("Good", H.Role(board, Player.X, Player.None));
        Assert.Null(H.Role(board, Player.O, Player.None));
        Empty(board, 2);
        Empty(board, 3);
        rules.ExecuteMove(board, H.EndFrom, 0, Player.O);
        var engine = new Mock<IGameEngine>();
        engine.SetupGet(e => e.Board).Returns(board);
        engine.SetupGet(e => e.Rules).Returns(rules);
        engine.SetupGet(e => e.Result).Returns(rules.CheckResult(board));
        Assert.Equal("X and O", engine.Object.WinnerNames(p => p.ToString()));
        Assert.True(engine.Object.WonBy(Player.O));
        Assert.False(engine.Object.WonBy(Player.P4));
    }

    [Fact]
    public void SelfDestructionIsNotAnEvilWin()
    {
        var (rules, board) = Crowd(3, H.Secret);
        Assert.Equal(GameResult.Draw, rules.CheckHistory([board, board, board], Player.X)?.Result);
        Empty(board, 0);
        rules.ExecuteMove(board, H.EndFrom, 0, Player.X);
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));
        Assert.True(rules.ArePartners(board, Player.O, Player.P3));
    }

    [Theory, InlineData(Difficulty.Easy), InlineData(Difficulty.Medium), InlineData(Difficulty.Hard)]
    public void IdenticalPublicBoardGivesIdenticalAdvice(Difficulty level)
    {
        var (a, first) = Crowd(4, H.Secret, 3);
        var (b, second) = Crowd(4, H.Secret, 4);
        Assert.NotEqual(H.Role(first, Player.P3, Player.P3), H.Role(second, Player.P3, Player.P3));
        for (int i = 0; i < 8 && Turn(first) == Player.X; i++)
        {
            int move = a.ChooseAiMove(first, Player.X, level)!.Value; // with no clock, so that a busy PC can't change the answer
            Assert.Equal(move, b.ChooseAiMove(second, Player.X, level));
            foreach (var board in new[] { first, second }) a.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.X);
        }
    }

    [Theory, InlineData(3, Difficulty.Easy), InlineData(4, Difficulty.Easy),
        InlineData(3, Difficulty.Medium), InlineData(4, Difficulty.Medium),
        InlineData(3, Difficulty.Hard), InlineData(4, Difficulty.Hard)]
    public void CompleteRoleGame(int players, Difficulty level)
    {
        var rules = new H(new Random(37));
        var board = new Board(new BoardConfiguration(H.Size, H.Size) { Players = players, Variant = H.Secret });
        rules.InitializeBoard(board);
        var positions = new List<Board> { board.Clone() };
        for (int i = 0; i < 1500; i++)
        {
            var player = Turn(board);
            // Hard takes its time, so it plays the opening and Medium the rest.
            int move = rules.ChooseAiMove(board, player, i < 60 ? level : (Difficulty)Math.Min((int)level, (int)Difficulty.Medium), positions)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, player);
            Assert.Equal((players + 1) * H.Kinds, All(new H.Galaxy(board)));
            positions.Add(board.Clone());
            if (rules.CheckHistory(positions, Turn(board)) is { } end)
            {
                Assert.NotEqual(GameResult.InProgress, end.Result);
                return;
            }
        }
        Assert.Fail("The computers did not finish the game.");
    }

    [Fact]
    public void AGoodPlayerCanDeclineACatastropheOrExposeBothRoles()
    {
        var (rules, board) = Crowd(4, H.Secret, 3); // North and West are Evil
        int green = H.Kind(H.Green, Small);
        Edit(board, g =>
        {
            g.Ship(1, 1, green) += 3;
            g.Ship(0, 1, green)++;
            g.Bank[green] -= 4;
        });
        var pass = board.Clone();
        rules.ExecuteMove(pass, H.EndFrom, 0, Player.X);
        Assert.Equal(3, pass.GetCount(H.ShipCell(1, 1, green)));
        Assert.Null(H.Role(pass, Player.X, Player.None));

        rules.ExecuteMove(board, H.BoomFrom + 4 + H.Green, 0, Player.X);
        Assert.Null(H.Role(board, Player.O, Player.None));
        var before = board.Clone();
        rules.ExecuteMove(board, H.EndFrom, 0, Player.X);
        Assert.Equal(Player.P3, Turn(board));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        Assert.Equal(1, board.GetCount(H.ShipCell(0, 1, green)));
        Assert.Equal("Good", H.Role(board, Player.X, Player.None));
        Assert.Equal("Evil", H.Role(board, Player.O, Player.None));
        Assert.Null(H.Role(board, Player.P3, Player.None));
        Assert.Null(H.Role(board, Player.P4, Player.None));
        var notation = rules.Describe(before, board, H.EndFrom, 0, Player.X);
        Assert.Contains("North Evil (out)", notation);
        Assert.DoesNotContain("West", notation);
    }

    [Fact]
    public void LastEvilWithoutAVictimDraws()
    {
        var (rules, board) = Crowd(3, H.Secret, 2);
        Empty(board, 0);
        Empty(board, 1);
        rules.ExecuteMove(board, H.EndFrom, 0, Player.X);
        Assert.Equal(GameResult.Draw, rules.CheckResult(board));
        Assert.Null(H.Role(board, Player.P3, Player.None));
    }

    [Theory]
    [InlineData(5, 0, Difficulty.Easy)]
    [InlineData(5, 1, Difficulty.Easy)]
    [InlineData(5, 2, Difficulty.Easy)]
    [InlineData(6, 0, Difficulty.Easy)]
    [InlineData(6, 1, Difficulty.Easy)]
    [InlineData(6, 2, Difficulty.Easy)]
    [InlineData(5, 0, Difficulty.Medium)]
    [InlineData(5, 1, Difficulty.Medium)]
    [InlineData(5, 2, Difficulty.Medium)]
    [InlineData(6, 0, Difficulty.Medium)]
    [InlineData(6, 1, Difficulty.Medium)]
    [InlineData(6, 2, Difficulty.Medium)]
    public void WholeFiveAndSixPlayerGamesStayComplete(int players, int variant, Difficulty level)
    {
        var rules = new H(new Random(19)) { CountOnly = true, RoleThinkMs = int.MaxValue };
        var board = new Board(new BoardConfiguration(H.BigSize, H.BigSize) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        if (variant == H.Secret) rules.ExecuteMove(board, TableGame.DealFrom + 19, 0, Player.X);
        for (int p = 1; p <= players; p++)
            foreach (int k in new[] { H.Kind(H.Blue, p % 2), H.Kind(H.Red, Large), H.Kind(H.Green, Large) })
                rules.ExecuteMove(board, -1, H.BankCell(k), (Player)p);
        int pieces = All(new H.Galaxy(board));
        int click;
        for (click = 0; click < 150 && rules.CheckResult(board) == GameResult.InProgress; click++)
        {
            var player = Turn(board);
            var available = rules.GetAvailableMoves(board, player);
            Assert.NotEmpty(available);
            int move = rules.ChooseAiMove(board, player, level)!.Value;
            Assert.Contains(move / 10000 - 1, available);
            Assert.Contains(move % 10000, rules.GetValidDestinations(board, move / 10000 - 1, player));
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, player);
            Assert.Equal(pieces, All(new H.Galaxy(board)));
        }
    }

    [Theory, InlineData(3, 0), InlineData(4, 0), InlineData(3, 1)]
    public void TheComputersFightItOut(int players, int variant)
    {
        var (rules, board) = Crowd(players, variant);
        int all = All(new H.Galaxy(board));
        for (int k = 0; k < 400 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            var p = Turn(board);
            int move = rules.ChooseAiMove(board, p, Difficulty.Medium)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
            Assert.Equal(all, All(new H.Galaxy(board)));
        }
    }
}
