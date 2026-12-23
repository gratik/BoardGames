using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using L = BoardGames.App.Core.Services.LandlordsGameRules;

namespace BoardGames.Tests.Core;

/// <summary>The Landlord's Game: the 1904 board, buying and renting, wages, taxes, jail, notes and the poorhouse.</summary>
public class LandlordsGameTests
{
    private static (L Rules, Board Board) NewGame(int players = 2, int variant = 0)
    {
        var rules = new L(new Random(1));
        var board = new Board(new BoardConfiguration(L.Size, L.Size) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static void Roll(L rules, Board board, Player p, int d1, int d2) =>
        rules.ExecuteMove(board, L.RollFrom + d1 * 10 + d2, L.DiceCell, p);

    private static void Choose(L rules, Board board, Player p, int code) =>
        rules.ExecuteMove(board, code, L.CellOf(L.SpaceOf(board, p)), p);

    /// <summary>Moves a player's token straight to <paramref name="space"/> (test set-up only).</summary>
    private static void Put(Board board, Player p, int space)
    {
        int bit = 1 << ((int)p - 1);
        for (int s = 0; s < L.Spaces; s++)
        {
            int cell = L.CellOf(s);
            int mask = board.GetCount(cell) & ~bit;
            if (s == space) mask |= bit;
            var holder = board[cell];
            if (holder == Player.None && mask == 0) board.UndoMove(cell);
            else { board.MakeMove(cell, holder, PieceType.Pawn); board.SetCount(cell, mask); }
        }
    }

    private static void SetCash(Board board, Player p, int cash) => board.SetCount(L.PurseCell(p), cash);

    [Fact]
    public void TheBoard_Is1904s_FortySpaces_TwentyTwoLots()
    {
        Assert.Equal(40, L.Track.Count);
        Assert.Equal(22, L.Track.Count(s => s.Kind == L.Kind.Lot));
        Assert.Equal(2530, L.Track.Sum(s => s.Price));
        Assert.Equal(4, L.Track.Count(s => s.Kind == L.Kind.Railroad));
        Assert.Equal(4, L.Track.Count(s => s.Kind == L.Kind.Necessity));
        Assert.Equal("Mother Earth", L.Track[0].Name);
        Assert.Equal("Jail", L.Track[10].Name);
        Assert.Equal("Lot 22", L.Track[38].Name);
        // The track is the outer ring of the 11×11 grid, every space on its own cell.
        Assert.Equal(40, Enumerable.Range(0, 40).Select(L.CellOf).Distinct().Count());
        Assert.All(Enumerable.Range(0, 40), s => Assert.Equal(s, L.SpaceAt(L.CellOf(s))));
    }

    [Fact]
    public void TheStart_EveryoneOnMotherEarthWith500_XRolls()
    {
        var (rules, board) = NewGame(players: 3);
        foreach (var p in new[] { Player.X, Player.O, Player.P3 })
        {
            Assert.Equal(0, L.SpaceOf(board, p));
            Assert.Equal(500, L.Cash(board, p));
        }
        Assert.Equal(Player.X, L.ToAct(board));
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void LandingOnAFreeLot_OffersBuyOrRent_AndBuyingMakesItYours()
    {
        var (rules, board) = NewGame();
        Roll(rules, board, Player.X, 1, 2); // space 3: Lot 2
        Assert.Equal(L.Phase.Buy, L.PhaseOf(board));
        Assert.Equal(Player.X, L.ToAct(board));
        var labels = rules.GetActions(board, Player.X).Select(a => a.Label).ToList();
        Assert.Contains("🏠 Buy Lot 2 for $20", labels);
        Assert.Contains("Rent it for $2", labels);

        Choose(rules, board, Player.X, L.BuyFrom);
        Assert.Equal(Player.X, L.Holder(board, 3));
        Assert.Equal(480, L.Cash(board, Player.X));
        Assert.Equal(20, L.Treasury(board));
        Assert.Equal(Player.O, L.ToAct(board));
        Assert.Equal(L.Phase.Roll, L.PhaseOf(board));
    }

    [Fact]
    public void RentingAFreeLot_PaysTheTreasury_AndLeavesItFree()
    {
        var (rules, board) = NewGame();
        Roll(rules, board, Player.X, 3, 4); // space 7: Lot 4
        Choose(rules, board, Player.X, L.RentFrom);
        Assert.Equal(Player.None, L.Holder(board, 7));
        Assert.Equal(496, L.Cash(board, Player.X));
        Assert.Equal(4, L.Treasury(board));
    }

    [Fact]
    public void SomeoneElsesLot_PaysThemRent()
    {
        var (rules, board) = NewGame();
        Roll(rules, board, Player.X, 3, 4);
        Choose(rules, board, Player.X, L.BuyFrom); // X owns Lot 4 (space 7)
        Roll(rules, board, Player.O, 2, 5);
        Assert.Equal(460 + 4, L.Cash(board, Player.X));
        Assert.Equal(496, L.Cash(board, Player.O));
        Assert.Equal(Player.X, L.ToAct(board)); // no choice for O: the turn passes
    }

    [Fact]
    public void NecessitiesAndRailroads_CostFive()
    {
        var (rules, board) = NewGame();
        Roll(rules, board, Player.X, 1, 1); // space 2: Bread
        Assert.Equal(495, L.Cash(board, Player.X));
        Roll(rules, board, Player.O, 2, 3); // space 5: railroad
        Assert.Equal(495, L.Cash(board, Player.O));
        Assert.Equal(10, L.Treasury(board));
    }

    [Fact]
    public void AFranchise_GoesToTheFirstToStop_ThenEarnsFive()
    {
        var (rules, board) = NewGame();
        Put(board, Player.X, 11);
        Put(board, Player.O, 11);
        Roll(rules, board, Player.X, 3, 3); // space 17: light franchise
        Assert.Equal(Player.X, L.Holder(board, 17));
        Assert.Equal(500, L.Cash(board, Player.X));
        Roll(rules, board, Player.O, 4, 2);
        Assert.Equal(505, L.Cash(board, Player.X));
        Assert.Equal(495, L.Cash(board, Player.O));
    }

    [Fact]
    public void PassingMotherEarth_PaysWages_AndCountsARound()
    {
        var (rules, board) = NewGame();
        Put(board, Player.X, 36);
        Roll(rules, board, Player.X, 3, 3); // 36 + 6 = 42 → space 2 (Bread)
        Assert.Equal(2, L.SpaceOf(board, Player.X));
        Assert.Equal(500 + 100 - 5, L.Cash(board, Player.X));
        Assert.Equal(1, L.Rounds(board, Player.X));
    }

    [Fact]
    public void ALuxury_CanBeBoughtOrDeclined()
    {
        var (rules, board) = NewGame();
        Roll(rules, board, Player.X, 4, 4); // space 8: luxury
        Assert.Equal(L.Phase.Luxury, L.PhaseOf(board));
        Choose(rules, board, Player.X, L.LuxuryFrom);
        Assert.Equal(1, L.Tickets(board, Player.X));
        Assert.Equal(450, L.Cash(board, Player.X));
        Assert.Equal(450 + 60, L.Worth(board, Player.X));

        Roll(rules, board, Player.O, 4, 4);
        Choose(rules, board, Player.O, L.DeclineFrom);
        Assert.Equal(0, L.Tickets(board, Player.O));
        Assert.Equal(500, L.Cash(board, Player.O));
    }

    [Fact]
    public void NoTrespassing_SendsYouToJail_ADoubleOrTheFineGetsYouOut()
    {
        var (rules, board) = NewGame();
        Roll(rules, board, Player.X, 1, 3); // space 4: No Trespassing
        Assert.Equal(L.Jail, L.SpaceOf(board, Player.X));
        Assert.True(L.InJail(board, Player.X));
        Roll(rules, board, Player.O, 1, 2);
        Choose(rules, board, Player.O, L.RentFrom);

        Roll(rules, board, Player.X, 1, 2); // not a double: stay
        Assert.Equal(L.Jail, L.SpaceOf(board, Player.X));
        Assert.Equal(Player.O, L.ToAct(board));
        Roll(rules, board, Player.O, 1, 1); // 3 + 2: space 5, a railroad
        Roll(rules, board, Player.X, 2, 2); // a double: out, and on 4 to space 14 (Lot 8)
        Assert.False(L.InJail(board, Player.X));
        Assert.Equal(14, L.SpaceOf(board, Player.X));
    }

    [Fact]
    public void PayingTheFine_LeavesJail_ThenYouRoll()
    {
        var (rules, board) = NewGame();
        Roll(rules, board, Player.X, 1, 3);
        Roll(rules, board, Player.O, 1, 1);
        rules.ExecuteMove(board, L.FineFrom, L.CellOf(L.Jail), Player.X);
        Assert.False(L.InJail(board, Player.X));
        Assert.Equal(450, L.Cash(board, Player.X));
        Assert.Equal(Player.X, L.ToAct(board));
        Assert.Equal(L.Phase.Roll, L.PhaseOf(board));
    }

    [Fact]
    public void TheThirdFailedTry_PaysTheFineAndMoves()
    {
        var (rules, board) = NewGame();
        Roll(rules, board, Player.X, 1, 3);
        for (int k = 0; k < 2; k++)
        {
            Roll(rules, board, Player.O, 1, 1);
            Roll(rules, board, Player.X, 1, 2);
            Assert.True(L.InJail(board, Player.X));
        }
        Roll(rules, board, Player.O, 1, 1);
        Roll(rules, board, Player.X, 1, 2);
        Assert.False(L.InJail(board, Player.X));
        Assert.Equal(13, L.SpaceOf(board, Player.X));
    }

    [Fact]
    public void ShortOfCash_YouBorrowNotesAgainstYourLots_AndPayInterest()
    {
        var (rules, board) = NewGame();
        Roll(rules, board, Player.X, 3, 4); // Lot 4, $40
        Choose(rules, board, Player.X, L.BuyFrom);
        // O owns Lot 21 (space 36); X has only $2 and lands there.
        board.MakeMove(L.CellOf(36), Player.O, PieceType.Pawn);
        board.MakeMove(L.CellOf(29), Player.X, PieceType.Pawn); // Lot 17, $170: X's collateral
        Put(board, Player.X, 30);
        Put(board, Player.O, 20);
        SetCash(board, Player.X, 2);
        board.MakeMove(L.TurnCell, Player.X, PieceType.Mark);
        // From the jail-free corner: X is on No Trespassing's square only for set-up; roll from 30 to 36.
        board.SetCount(L.JailCell(Player.X), 0);
        Roll(rules, board, Player.X, 3, 3);
        Assert.Equal(36, L.SpaceOf(board, Player.X));
        Assert.Equal(1, L.Notes(board, Player.X));
        Assert.Equal(2 + 100 - 21, L.Cash(board, Player.X));

        // Wages next time round carry $5 interest a note.
        Put(board, Player.X, 38);
        board.MakeMove(L.TurnCell, Player.X, PieceType.Mark);
        board.SetCount(L.TurnCell, 0);
        int before = L.Cash(board, Player.X);
        Roll(rules, board, Player.X, 1, 1); // 38 + 2 → Mother Earth
        Assert.Equal(before + 100 - 5, L.Cash(board, Player.X));
    }

    [Fact]
    public void WithNothingToBorrowOn_YouPayAllYouHave_AndGoToThePoorhouse()
    {
        var (rules, board) = NewGame();
        board.MakeMove(L.CellOf(38), Player.O, PieceType.Pawn); // Lot 22, rent $22
        Put(board, Player.X, 34);
        SetCash(board, Player.X, 7);
        Roll(rules, board, Player.X, 2, 2);
        Assert.Equal(0, L.Cash(board, Player.X));
        Assert.Equal(507, L.Cash(board, Player.O));
        Assert.Equal(L.Park, L.SpaceOf(board, Player.X));
    }

    [Fact]
    public void RepayingANote_CostsAHundred()
    {
        var (rules, board) = NewGame();
        board.SetCount(L.NotesCell(Player.X), 2);
        Assert.Contains(rules.GetActions(board, Player.X), a => a.From == L.RepayFrom);
        rules.ExecuteMove(board, L.RepayFrom, L.NotesCell(Player.X), Player.X);
        Assert.Equal(1, L.Notes(board, Player.X));
        Assert.Equal(400, L.Cash(board, Player.X));
        Assert.Equal(Player.X, L.ToAct(board)); // still to roll
    }

    [Fact]
    public void AfterTheLastRound_APlayerStops_AndTheRichestWins()
    {
        var (rules, board) = NewGame(variant: 1); // three rounds
        board.SetCount(L.RoundsCell(Player.X), 2);
        Put(board, Player.X, 39);
        Roll(rules, board, Player.X, 1, 2);
        Assert.True(L.Finished(board, Player.X));
        Assert.Equal(0, L.SpaceOf(board, Player.X));
        Assert.Equal(Player.O, L.ToAct(board));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));

        // O finishes too, poorer: X (600) wins.
        board.SetCount(L.RoundsCell(Player.O), 2);
        Put(board, Player.O, 38);
        SetCash(board, Player.O, 100);
        Roll(rules, board, Player.O, 1, 1);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Empty(rules.GetAvailableMoves(board, Player.X));
    }

    [Fact]
    public void Notation_SaysWhatHappened()
    {
        var (rules, board) = NewGame();
        var before = board.Clone();
        Roll(rules, board, Player.X, 1, 2);
        Assert.Equal("Rolled 1+2: Lot 2", rules.Describe(before, board, L.RollFrom + 12, L.DiceCell, Player.X));
        before = board.Clone();
        Choose(rules, board, Player.X, L.BuyFrom);
        Assert.Equal("Bought Lot 2 for $20", rules.Describe(before, board, L.BuyFrom, L.CellOf(3), Player.X));
        before = board.Clone();
        Roll(rules, board, Player.O, 2, 1);
        Assert.Equal("Rolled 2+1: Lot 2, paid X $2 rent", rules.Describe(before, board, L.RollFrom + 21, L.DiceCell, Player.O));
    }

    [Fact]
    public async Task EveryButton_PlaysThroughTheEngine_AsAPersonWouldPressIt()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var rules = new L(new Random(3));
        var engine = new GameEngine(ai, [new TicTacToeRules(), rules], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.LandlordsGame, GameMode.PvP, Difficulty.Medium, new BoardConfiguration(L.Size, L.Size) { Players = 2 });
        var pressed = new System.Collections.Generic.HashSet<int>();
        for (int i = 0; i < 400 && engine.Result == GameResult.InProgress; i++)
        {
            var actions = rules.GetActions(engine.Board, engine.CurrentPlayer);
            Assert.NotEmpty(actions);
            // Mostly the main button; now and then another one, so buying, renting and declining all get pressed.
            var action = actions.Count > 1 && i % 3 == 0 ? actions[^1] : actions[0];
            int moves = engine.MoveHistory.Count;
            await engine.HumanMove(action.From, action.To);
            Assert.True(engine.MoveHistory.Count == moves + 1, $"'{action.Label}' wasn't played");
            pressed.Add(L.IsRoll(action.From) ? L.RollFrom : action.From);
        }
        Assert.Contains(L.RollFrom, pressed);
        Assert.Contains(L.BuyFrom, pressed);
        Assert.Contains(L.RentFrom, pressed);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public async Task Computers_PlayAGameToTheEnd_AndMoneyIsAccountedFor(int players)
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new L(new Random(7))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.LandlordsGame, GameMode.CvC, Difficulty.Medium,
            new BoardConfiguration(L.Size, L.Size) { Players = players, Variant = 1 });
        for (int i = 0; i < 2000 && engine.Result == GameResult.InProgress; i++)
        {
            await engine.TriggerAiMove();
            var b = engine.Board;
            // Every player is on exactly one space.
            foreach (var p in PlayerTurns.InPlay(players))
                Assert.Equal(1, Enumerable.Range(0, L.Spaces).Count(s => (b.GetCount(L.CellOf(s)) & (1 << ((int)p - 1))) != 0));
        }
        Assert.NotEqual(GameResult.InProgress, engine.Result);
        Assert.All(PlayerTurns.InPlay(players), p => Assert.True(L.Finished(engine.Board, p)));
    }

    // ── All the patent's rules ──────────────────────────────────────

    private static (L Rules, Board Board) PatentGame(int players = 2)
    {
        var (rules, board) = NewGame(players, 2);
        rules.ExecuteMove(board, L.DrawFrom + 5, L.DiceCell, Player.X);
        for (int k = 0; k < L.TicketsDrawn; k++) rules.ExecuteMove(board, L.DeclineFrom, L.CellOf(L.DrawnLots(board)[k]), L.ToAct(board));
        return (rules, board);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Patent_TwelveTicketsAreDrawn_AndEachMayBeBought(int players)
    {
        var (rules, board) = NewGame(players, 2);
        Assert.Equal(L.Phase.Draw, L.PhaseOf(board));
        rules.ExecuteMove(board, L.DrawFrom + 5, L.DiceCell, Player.X);
        var lots = L.DrawnLots(board);
        Assert.Equal(12, lots.Distinct().Count());
        Assert.All(lots, s => Assert.Equal(L.Kind.Lot, L.Track[s].Kind));
        rules.ExecuteMove(board, L.BuyFrom, L.CellOf(lots[0]), Player.X);
        Assert.Equal(Player.X, L.Holder(board, lots[0]));
        Assert.Equal(500 - L.Track[lots[0]].Price, L.Cash(board, Player.X));
        for (int k = 1; k < 12; k++)
        {
            Assert.Equal((Player)(k % players + 1), L.ToAct(board));
            rules.ExecuteMove(board, L.DeclineFrom, L.CellOf(lots[k]), L.ToAct(board));
        }
        Assert.Equal(L.Phase.Roll, L.PhaseOf(board));
        Assert.Equal(Player.X, L.ToAct(board));
    }

    [Fact]
    public void Patent_ADoublePastARailroad_MayJumpToTheNext()
    {
        var (rules, board) = PatentGame();
        Put(board, Player.X, 3);
        Roll(rules, board, Player.X, 2, 2); // past the railroad on 5
        Assert.Equal(L.Phase.Jump, L.PhaseOf(board));
        var other = board.Clone();
        var before = board.Clone();
        rules.ExecuteMove(board, L.JumpFrom, L.CellOf(3), Player.X);
        Assert.Equal(17, L.SpaceOf(board, Player.X));
        Assert.Equal(Player.X, L.Holder(board, 17)); // took the light charter
        Assert.Contains("Light franchise", rules.Describe(before, board, L.JumpFrom, L.CellOf(3), Player.X));
        rules.ExecuteMove(other, L.StayFrom, L.CellOf(3), Player.X);
        Assert.Equal(7, L.SpaceOf(other, Player.X));
        // Stopping on the railroad isn't passing it, and nor does a plain throw jump.
        var (r2, b2) = PatentGame();
        Put(b2, Player.X, 3);
        Roll(r2, b2, Player.X, 1, 1);
        Assert.Equal(5, L.SpaceOf(b2, Player.X));
        Put(b2, Player.O, 3);
        Roll(r2, b2, Player.O, 1, 3);
        Assert.Equal(7, L.SpaceOf(b2, Player.O));
    }

    [Fact]
    public void Patent_TheSecondOnALotPaysTheFirstHalf_AndThereIsNoRoomForAThird()
    {
        var (rules, board) = PatentGame(3);
        int lot = 24;
        Assert.Equal(L.Kind.Lot, L.Track[lot].Kind);
        Put(board, Player.O, lot);
        Put(board, Player.X, lot - 3);
        Roll(rules, board, Player.X, 1, 2);
        int half = (L.Track[lot].Rent + 1) / 2;
        Assert.Equal(500 - half, L.Cash(board, Player.X));
        Assert.Equal(500 + half, L.Cash(board, Player.O));
        Assert.Equal(Player.O, L.ToAct(board)); // nothing to decide
        Put(board, Player.O, 0);
        Put(board, Player.P3, lot);
        Put(board, Player.O, lot - 3);
        Roll(rules, board, Player.O, 1, 2);
        Assert.Equal(lot - 1, L.SpaceOf(board, Player.O));
    }

    [Fact]
    public void Patent_AnOwnerStandingThereTakesTheWholeRent()
    {
        var (rules, board) = PatentGame();
        board.MakeMove(L.CellOf(24), Player.O, PieceType.Pawn);
        Put(board, Player.O, 24);
        Put(board, Player.X, 21);
        Roll(rules, board, Player.X, 1, 2);
        Assert.Equal(500 - L.Track[24].Rent, L.Cash(board, Player.X));
    }

    [Fact]
    public void Patent_PlayersLendToEachOther()
    {
        var (rules, board) = PatentGame();
        Assert.DoesNotContain(rules.GetActions(board, Player.X), a => a.From >= L.AskFrom && a.From < L.LendFrom); // no lots, no loan
        board.MakeMove(L.CellOf(24), Player.X, PieceType.Pawn);
        board.SetCount(L.CellOf(24), 0);
        int ask = L.AskFrom + 10 + 1; // O, at $10
        rules.ExecuteMove(board, ask, L.PurseCell(Player.O), Player.X);
        Assert.Equal(Player.O, L.ToAct(board));
        rules.ExecuteMove(board, L.LendFrom, L.CellOf(L.SpaceOf(board, Player.O)), Player.O);
        Assert.Equal(Player.X, L.ToAct(board));
        Assert.Equal(600, L.Cash(board, Player.X));
        Assert.Equal(400, L.Cash(board, Player.O));
        Assert.Equal(500, L.Worth(board, Player.O));
        Put(board, Player.X, 38);
        Roll(rules, board, Player.X, 1, 3); // past Mother Earth to Bread: wages, $10 to O, $5
        Assert.Equal(600 + 100 - 10 - 5, L.Cash(board, Player.X));
        Assert.Equal(410, L.Cash(board, Player.O));
        Put(board, Player.O, 1);
        Roll(rules, board, Player.O, 1, 3);
        rules.ExecuteMove(board, L.RepayLoanFrom + 1, L.PurseCell(Player.O), Player.X);
        Assert.Equal(0, L.LoanRate(board, Player.X, Player.O));
        // Asked and refused: not again this turn.
        rules.ExecuteMove(board, ask, L.PurseCell(Player.O), Player.X);
        rules.ExecuteMove(board, L.RefuseFrom, L.CellOf(L.SpaceOf(board, Player.O)), Player.O);
        Assert.DoesNotContain(rules.GetActions(board, Player.X), a => a.From >= L.AskFrom && a.From < L.LendFrom);
    }

    [Theory]
    [InlineData(2, Difficulty.Easy)]
    [InlineData(4, Difficulty.Easy)]
    [InlineData(3, Difficulty.Medium)]
    [InlineData(4, Difficulty.Hard)]
    public void Patent_GamesFinish_AndEveryMoveIsDescribed(int players, Difficulty level)
    {
        for (int seed = 0; seed < 25; seed++)
        {
            var rules = new L(new Random(seed));
            var board = new Board(new BoardConfiguration(L.Size, L.Size) { Players = players, Variant = 2 });
            rules.InitializeBoard(board);
            for (int moves = 0; rules.CheckResult(board) == GameResult.InProgress; moves++)
            {
                Assert.True(moves < 5000, "The game should end.");
                var p = L.ToAct(board);
                Assert.NotNull(rules.DescribePhase(board, p));
                Assert.NotEmpty(rules.GetActions(board, p));
                int m = rules.ChooseAiMove(board, p, level)!.Value, from = m / 10000 - 1, to = m % 10000;
                Assert.Contains(to, rules.GetValidDestinations(board, from, p));
                var before = board.Clone();
                rules.ExecuteMove(board, from, to, p);
                Assert.False(string.IsNullOrEmpty(rules.Describe(before, board, from, to, p)));
            }
        }
    }
}
