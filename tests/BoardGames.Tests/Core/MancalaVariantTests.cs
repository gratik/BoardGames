using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

/// <summary>Oware and Congkak, the Mancala rules' variants 1 and 2.</summary>
public class MancalaVariantTests
{
    private static BoardConfiguration Config(int variant) =>
        new(MancalaRules.Variants[variant].BoardSize, MancalaRules.Variants[variant].BoardSize) { Variant = variant };

    private static (MancalaRules Rules, Board Board) NewGame(int variant, int seed = 1)
    {
        var rules = new MancalaRules(new Random(seed));
        var board = new Board(Config(variant));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>Sets every pit and store: x pits, X's store, o pits, O's store (pits = x.Length a side).</summary>
    private static Board Position(int variant, int[] x, int xStore, int[] o, int oStore)
    {
        var board = new Board(Config(variant));
        int p = x.Length;
        void Put(int cell, int n, Player who) { if (n > 0) { board.MakeMove(cell, who, PieceType.Mark); board.SetCount(cell, n); } }
        for (int i = 0; i < p; i++) { Put(i, x[i], Player.X); Put(p + 1 + i, o[i], Player.O); }
        Put(p, xStore, Player.X);
        Put(2 * p + 1, oStore, Player.O);
        return board;
    }

    private static int[] Counts(Board b, int ring) => Enumerable.Range(0, ring).Select(b.GetCount).ToArray();

    // ── Oware ───────────────────────────────────────────────────────

    [Fact]
    public void Oware_Sowing_SkipsBothStores()
    {
        var (rules, board) = NewGame(MancalaRules.Oware);
        rules.ExecuteMove(board, -1, 5, Player.X);   // X's last pit: 4 seeds straight onto O's row
        Assert.Equal(0, board.GetCount(MancalaRules.XStore));
        Assert.Equal([5, 5, 5, 5], new[] { 7, 8, 9, 10 }.Select(board.GetCount));
        Assert.Equal(48, Counts(board, 14).Sum());
    }

    [Fact]
    public void Oware_ABigSowing_SkipsThePitItCameFrom()
    {
        var board = Position(MancalaRules.Oware, [12, 0, 0, 0, 0, 1], 0, [1, 1, 1, 1, 1, 1], 0);
        new MancalaRules().ExecuteMove(board, -1, 0, Player.X);
        Assert.Equal(0, board.GetCount(0));          // skipped on the way round
        Assert.Equal(2, board.GetCount(1));          // the 12th seed lands here instead
    }

    [Fact]
    public void Oware_CapturesTwosAndThrees_AndTheRunBehindThem()
    {
        // X's 3 seeds land in O's pits 1–3, making 2, 3, 2: all three are taken.
        var board = Position(MancalaRules.Oware, [0, 0, 0, 0, 0, 3], 0, [1, 2, 1, 4, 0, 0], 0);
        new MancalaRules().ExecuteMove(board, -1, 5, Player.X);
        Assert.Equal(7, board.GetCount(MancalaRules.XStore));
        Assert.Equal([0, 0, 0, 4], new[] { 7, 8, 9, 10 }.Select(board.GetCount));
    }

    [Fact]
    public void Oware_TakingEverySeed_TakesNothing()
    {
        var board = Position(MancalaRules.Oware, [1, 0, 0, 0, 0, 2], 0, [1, 2, 0, 0, 0, 0], 0);
        new MancalaRules().ExecuteMove(board, -1, 5, Player.X); // would make 2 and 3: the whole row
        Assert.Equal(0, board.GetCount(MancalaRules.XStore));
        Assert.Equal([2, 3], new[] { 7, 8 }.Select(board.GetCount));
    }

    [Fact]
    public void Oware_AnOpponentWithNoSeeds_MustBeFed()
    {
        var board = Position(MancalaRules.Oware, [3, 0, 0, 0, 0, 1], 10, [0, 0, 0, 0, 0, 0], 10);
        Assert.Equal([5], new MancalaRules().GetValidDestinations(board, -1, Player.X)); // pit 0 can't reach O's row
    }

    [Fact]
    public void Oware_WhenNobodyCanFeedTheStarvingSide_TheOtherKeepsItsSeeds()
    {
        // O sows its last seed onto X's row; X's seeds sit too far back to reach O, so the game ends
        // and X keeps the seeds on its own row.
        var board = Position(MancalaRules.Oware, [0, 1, 0, 0, 0, 0], 20, [0, 0, 0, 0, 0, 1], 20);
        var rules = new MancalaRules();
        rules.ExecuteMove(board, -1, 12, Player.O);
        Assert.Equal(22, board.GetCount(MancalaRules.XStore));
        Assert.Equal(0, Enumerable.Range(0, 6).Sum(board.GetCount));
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public void Oware_TwentyFiveSeeds_Wins()
    {
        var board = Position(MancalaRules.Oware, [0, 0, 0, 0, 0, 3], 22, [1, 2, 1, 4, 1, 1], 10);
        var rules = new MancalaRules();
        rules.ExecuteMove(board, -1, 5, Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void Oware_ARepeatedPosition_EndsWithEachSideKeepingItsRow()
    {
        var rules = new MancalaRules();
        var a = Position(MancalaRules.Oware, [0, 0, 0, 0, 0, 1], 23, [0, 0, 0, 0, 0, 1], 22);
        var b = a.Clone();
        var positions = new List<Board> { a, b, a, b, a, b, a, b, a };
        Assert.Equal((GameResult.XWins, "Repeated position: each side keeps its own row, 24 to 23"), rules.CheckHistory(positions, Player.X));
        Assert.Null(rules.CheckHistory(positions.Take(5).ToList(), Player.X));
    }

    // ── Congkak ─────────────────────────────────────────────────────

    [Fact]
    public void Congkak_HasSevenPitsOfSevenSeeds_OnAFiveByFiveBoard()
    {
        var (rules, board) = NewGame(MancalaRules.Congkak);
        Assert.Equal(5, board.Size);
        Assert.Equal(7, Enumerable.Range(0, 7).Select(board.GetCount).Distinct().Single());
        Assert.Equal(7, Enumerable.Range(8, 7).Select(board.GetCount).Distinct().Single());
        Assert.Equal(0, board.GetCount(7) + board.GetCount(15));
        Assert.Equal(Enumerable.Range(0, 7).ToList(), rules.GetValidDestinations(board, -1, Player.X));
        Assert.Equal(16, MancalaRules.RingFor(board.Size));
    }

    [Fact]
    public void Congkak_RelaySowing_PicksUpAndCarriesOn()
    {
        // Pit 0's 2 seeds end in pit 2 (3 seeds): lift 3 → pits 3, 4, 5, ending in pit 5, which was empty.
        var board = Position(MancalaRules.Congkak, [2, 0, 2, 0, 0, 0, 0], 0, [1, 1, 5, 1, 1, 1, 1], 0);
        var rules = new MancalaRules();
        rules.ExecuteMove(board, -1, 0, Player.X);
        // Last seed in X's own empty pit 5: it captures with the pit facing it (cell 9).
        Assert.Equal([0, 1, 0, 1, 1, 0, 0], Enumerable.Range(0, 7).Select(board.GetCount));
        Assert.Equal(2, board.GetCount(7));
        Assert.Equal(0, board.GetCount(9));
        Assert.Equal(5, board.GetCount(10));
    }

    [Fact]
    public void Congkak_LastSeedInYourStore_GoesAgain()
    {
        var (rules, board) = NewGame(MancalaRules.Congkak);
        rules.ExecuteMove(board, -1, 0, Player.X); // 7 seeds from the first pit end exactly in the store
        Assert.Equal(1, board.GetCount(7));
        Assert.NotEmpty(rules.GetAvailableMoves(board, Player.X));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
    }

    // ── Shared ──────────────────────────────────────────────────────

    [Theory]
    [InlineData(MancalaRules.Oware, 48)]
    [InlineData(MancalaRules.Congkak, 98)]
    public async Task ComputerVsComputer_KeepsEverySeed_AndFinishes(int variant, int seeds)
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new MancalaRules(new Random(variant))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.Mancala, GameMode.CvC, Difficulty.Medium, Config(variant));
        int ring = MancalaRules.RingFor(Config(variant).Size);
        for (int i = 0; i < 1000 && engine.Result == GameResult.InProgress; i++)
        {
            await engine.TriggerAiMove();
            Assert.Equal(seeds, Counts(engine.Board, ring).Sum());
        }
        Assert.NotEqual(GameResult.InProgress, engine.Result);
    }

    [Theory]
    [InlineData(MancalaRules.Oware)]
    [InlineData(MancalaRules.Congkak)]
    public void HardComputer_BeatsRandomPlay_Quickly(int variant)
    {
        int hardWins = 0;
        Timing.Within(TimeSpan.FromSeconds(20), () =>
        {
            hardWins = 0;
            for (int game = 0; game < 4; game++)
            {
                var (rules, board) = NewGame(variant, game);
                var hard = game % 2 == 0 ? Player.X : Player.O;
                var positions = new List<Board> { board.Clone() };
                var toMove = Player.X;
                for (int i = 0; i < 400 && rules.CheckResult(board) == GameResult.InProgress; i++)
                {
                    if (rules.GetAvailableMoves(board, toMove).Count == 0) toMove = toMove == Player.X ? Player.O : Player.X;
                    int m = rules.ChooseAiMove(board, toMove, toMove == hard ? Difficulty.Hard : Difficulty.Easy)!.Value;
                    rules.ExecuteMove(board, -1, m, toMove);
                    positions.Add(board.Clone());
                    toMove = toMove == Player.X ? Player.O : Player.X;
                    if (rules.CheckHistory(positions, toMove) is not null) break;
                }
                int ring = MancalaRules.RingFor(board.Size), xStore = ring / 2 - 1, oStore = ring - 1;
                int mine = board.GetCount(hard == Player.X ? xStore : oStore);
                int theirs = board.GetCount(hard == Player.X ? oStore : xStore);
                if (mine > theirs) hardWins++;
            }
        });
        Assert.True(hardWins >= 3, $"Hard won {hardWins} of 4");
    }

    [Fact]
    public void Catalog_OffersEveryRuleSet()
    {
        var variants = GameCatalog.Get(GameType.Mancala).Variants!;
        Assert.Equal(["Kalah", "Oware", "Congkak / Sungka", "Songo", "Ohvalhu", "Congkak, starting together", "Ohvalhu, played to the end",
            "Ohvalhu, 6 pits, to the end", "Ohvalhu, 7 pits, to the end", "Ohvalhu, 10 pits, to the end", "Anywoli"], variants.Select(v => v.Name));
        Assert.Equal([4, 4, 5, 5, 7, 5, 7, 8, 9, 10, 11], variants.Select(v => v.BoardSize));
    }
}
