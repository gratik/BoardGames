using System;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using Clat = BoardGames.App.Core.Services.ClatterRules;
using Donkey = BoardGames.App.Core.Services.GrumpyDonkeyRules;
using Faces = BoardGames.App.Core.Services.FaceFactsRules;
using Marble = BoardGames.App.Core.Services.LastMarbleRules;
using Teeth = BoardGames.App.Core.Services.MindTheTeethRules;

namespace BoardGames.Tests.Core;

/// <summary>Last Marble Standing, Face Facts, Clatter, Mind the Teeth and Grumpy Donkey: the rules, the skill moves and the computer.</summary>
public class ChildhoodToysTests
{
    private static Board NewGame(TableGame rules, int size, int players = 2, int variant = 0, int seed = 7)
    {
        var board = new Board(new BoardConfiguration(size, size) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, TableGame.DealFrom + seed, board.CellCount - 1, Player.X);
        return board;
    }

    private static void Click(TableGame rules, Board board, int cell) => rules.ExecuteMove(board, -1, cell, TableGame.ToAct(board));
    private static void Press(TableGame rules, Board board, int from, int to) => rules.ExecuteMove(board, from, to, TableGame.ToAct(board));
    private static Player Other(Player p) => p == Player.X ? Player.O : Player.X;

    private static void PlayOut(TableGame rules, Board board, Difficulty level)
    {
        for (int k = 0; k < 1500 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            var p = TableGame.ToAct(board);
            int move = rules.ChooseAiMove(board, p, level)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
    }

    public static TheoryData<GameType, int, int, Difficulty> Tables() => new()
    {
        { GameType.LastMarble, 2, 0, Difficulty.Medium }, { GameType.LastMarble, 3, 1, Difficulty.Easy }, { GameType.LastMarble, 4, 0, Difficulty.Medium },
        { GameType.FaceFacts, 2, 0, Difficulty.Hard }, { GameType.FaceFacts, 2, 1, Difficulty.Easy }, { GameType.FaceFacts, 2, 1, Difficulty.Medium },
        { GameType.FaceFacts, 2, 2, Difficulty.Medium }, { GameType.FaceFacts, 2, 3, Difficulty.Hard }, { GameType.FaceFacts, 2, 3, Difficulty.Easy },
        { GameType.Clatter, 2, 0, Difficulty.Medium }, { GameType.Clatter, 3, 1, Difficulty.Easy }, { GameType.Clatter, 4, 0, Difficulty.Medium },
        { GameType.Clatter, 2, 3, Difficulty.Medium }, { GameType.Clatter, 3, 2, Difficulty.Easy },
        { GameType.MindTheTeeth, 2, 0, Difficulty.Hard }, { GameType.MindTheTeeth, 3, 0, Difficulty.Medium }, { GameType.MindTheTeeth, 4, 0, Difficulty.Easy },
        { GameType.GrumpyDonkey, 2, 0, Difficulty.Medium }, { GameType.GrumpyDonkey, 3, 0, Difficulty.Easy }, { GameType.GrumpyDonkey, 4, 0, Difficulty.Medium },
        { GameType.GrumpyDonkey, 2, 1, Difficulty.Easy }, { GameType.GrumpyDonkey, 3, 2, Difficulty.Medium }, { GameType.GrumpyDonkey, 2, 3, Difficulty.Medium },
    };

    [Theory, MemberData(nameof(Tables))]
    public void TheComputersPlayAWholeGame(GameType type, int players, int variant, Difficulty level)
    {
        var game = GameCatalog.Get(type);
        var rules = (TableGame)Activator.CreateInstance(game.RulesType, new Random(3))!;
        PlayOut(rules, NewGame(rules, game.BoardSize, players, variant), level);
    }

    // ── Last Marble Standing ────────────────────────────────────────

    /// <summary>A table past the setting up: every slide solid and in the middle but for those a test opens.</summary>
    private static (Marble Rules, Board Board) MarbleTable(params (int Square, Player Owner)[] marbles)
    {
        var rules = new Marble(new Random(1));
        var board = NewGame(rules, Marble.Size, variant: 1);
        for (int s = 0; s < Marble.Slides; s++) { board.SetCount(Marble.Holes + s, 0); board.SetCount(Marble.SlideCell(s), 1); }
        foreach (var (cell, owner) in marbles) board.MakeMove(cell, owner, PieceType.Pawn);
        board.SetCount(Marble.PlacedCell, Marble.Each * 2);
        board.MakeMove(board.CellCount - 1, Player.X, PieceType.None);
        return (rules, board);
    }

    [Fact]
    public void AMarbleDrops_WhereBothSlidesHaveAHole()
    {
        int at = Marble.CellAt(2, 3);
        var (rules, board) = MarbleTable((at, Player.O), (Marble.CellAt(6, 6), Player.O), (Marble.CellAt(0, 0), Player.X));
        board.SetCount(Marble.Holes + 2, 1 << Marble.SlotUnder(3, 2)); // row 3 is open there once it is pushed on
        Click(rules, board, Marble.PushCell(2, false));
        Assert.Equal(Player.O, board[at]); // the slide going down is still solid

        (rules, board) = MarbleTable((at, Player.O), (Marble.CellAt(6, 6), Player.O), (Marble.CellAt(0, 0), Player.X));
        board.SetCount(Marble.Holes + 2, 1 << Marble.SlotUnder(3, 2));
        board.SetCount(Marble.Holes + Marble.N + 3, 1 << Marble.SlotUnder(2, 1));
        Click(rules, board, Marble.PushCell(2, false));
        Assert.Equal(PieceType.Mark, board.GetPiece(at));
        Assert.Equal((1, 1), (board.GetCount(Marble.LeftCell(Player.X)), board.GetCount(Marble.LeftCell(Player.O))));
    }

    [Fact]
    public void TheLastThreeSlidesPushed_StayPut_AndTheHintNamesThem()
    {
        var (rules, board) = MarbleTable((Marble.CellAt(6, 6), Player.O), (Marble.CellAt(0, 0), Player.X));
        foreach (int s in new[] { 0, 7, 1 }) Click(rules, board, Marble.PushCell(s, false));
        var open = rules.GetValidDestinations(board, -1, TableGame.ToAct(board));
        Assert.All(new[] { 0, 7, 1 }, s => Assert.DoesNotContain(Marble.PushCell(s, true), open));
        Assert.Contains("row 2, column A and row 1", rules.DescribePhase(board, TableGame.ToAct(board)));
        Click(rules, board, Marble.PushCell(2, false));
        Assert.Contains(Marble.PushCell(0, true), rules.GetValidDestinations(board, -1, TableGame.ToAct(board)));
    }

    [Fact]
    public void WhenTheLastMarblesAllDropTogether_ThePusherWins()
    {
        var (rules, board) = MarbleTable((Marble.CellAt(2, 3), Player.O), (Marble.CellAt(2, 4), Player.X));
        board.SetCount(Marble.Holes + 2, 1 << Marble.SlotUnder(3, 2) | 1 << Marble.SlotUnder(4, 2));
        foreach (int c in new[] { 3, 4 }) board.SetCount(Marble.Holes + Marble.N + c, 1 << Marble.SlotUnder(2, 1));
        Click(rules, board, Marble.PushCell(2, false));
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public void TheHoles_StaySecret_AndNoMarbleStartsOverOne()
    {
        var rules = new Marble(new Random(1));
        var board = NewGame(rules, Marble.Size);
        Assert.All(Enumerable.Range(Marble.Holes, Marble.Slides), c => Assert.True(rules.IsSecret(c)));
        Assert.All(rules.GetValidDestinations(board, -1, TableGame.ToAct(board)), c => Assert.NotEqual((1, 1), Marble.Look(board.GetCount(c))));
    }

    // ── Face Facts ──────────────────────────────────────────────────

    [Fact]
    public void EveryCast_HasTwentyFourPeople_NoTwoAlike()
    {
        for (int seed = 0; seed < 20; seed++)
        {
            var cast = Faces.Cast(new Random(seed));
            Assert.Equal(24, cast.Select(p => p & (1 << Faces.Questions) - 1).Distinct().Count());
            Assert.Equal(24, cast.Select(Faces.NameOf).Distinct().Count());
        }
    }

    [Fact]
    public void AnAnswer_IsTrue_AndRulesOutTheRest()
    {
        var rules = new Faces(new Random(1));
        var board = NewGame(rules, Faces.Size);
        var me = TableGame.ToAct(board);
        int hidden = board.GetCount(Faces.HiddenCell(Other(me)));
        Click(rules, board, Faces.QuestionCell(9));
        var standing = Enumerable.Range(0, 24).Select(k => Faces.FrameCell(me, k)).Where(c => board.GetPiece(c) == PieceType.Pawn).Select(board.GetCount).ToList();
        Assert.Contains(hidden, standing);
        Assert.All(standing, p => Assert.Equal(Faces.Has(hidden, 9), Faces.Has(p, 9)));
        Assert.Equal(Other(me), TableGame.ToAct(board));
        Click(rules, board, Faces.QuestionCell(10)); // the other asks, and the first still sees their own answer
        Assert.Contains($"glasses?\" was {(Faces.Has(hidden, 9) ? "yes" : "no")}", rules.DescribePhase(board, me));
        Assert.True(rules.IsPrivate(Faces.HiddenCell(me), PieceType.Queen));
    }

    [Theory, InlineData(0, true), InlineData(0, false), InlineData(1, false)]
    public void NamingSomeone_WinsOrLoses_OrCostsATurn(int variant, bool right)
    {
        var rules = new Faces(new Random(1));
        var board = NewGame(rules, Faces.Size, variant: variant);
        var me = TableGame.ToAct(board);
        int hidden = board.GetCount(Faces.HiddenCell(Other(me)));
        int cell = Enumerable.Range(0, 24).Select(k => Faces.FrameCell(me, k)).First(c => board.GetCount(c) == hidden == right);
        Click(rules, board, cell);
        Press(rules, board, Faces.NameFrom, cell);
        var expected = right ? me : variant == 0 ? Other(me) : Player.None;
        Assert.Equal(expected == Player.None ? GameResult.InProgress : expected.WinFor(), rules.CheckResult(board));
        if (expected == Player.None) Assert.Equal((PieceType.Miss, Other(me)), (board.GetPiece(cell), TableGame.ToAct(board)));
    }

    // ── Clatter ─────────────────────────────────────────────────────

    [Theory, InlineData(0, 24, 18), InlineData(1, 20, 12)]
    public void TheTube_StartsFullAndStill(int variant, int marbles, int sticks)
    {
        for (int seed = 0; seed < 10; seed++)
        {
            var tube = Clat.Read(NewGame(new Clat(new Random(1)), Clat.Size, variant: variant, seed: seed));
            Assert.Equal((marbles, sticks), (tube.Count, System.Numerics.BitOperations.PopCount(tube.Sticks)));
            Assert.Equal(0, tube.Copy().Settle());
        }
    }

    /// <summary>A tube with marbles let go where they are told to be, once they have come to rest.</summary>
    private static MarbleTube Tube(uint sticks, params (double X, double Y, double Z)[] marbles)
    {
        var tube = new MarbleTube(marbles.Length) { Sticks = sticks };
        for (int m = 0; m < marbles.Length; m++) (tube.In[m], tube.X[m], tube.Y[m], tube.Z[m]) = (true, marbles[m].X, marbles[m].Y, marbles[m].Z);
        tube.Settle();
        return tube;
    }

    [Fact]
    public void AMarble_NeverBalancesOnOneStick()
    {
        Assert.Equal(0, Tube(1u << 2, (0, 3, 0)).Count); // dropped dead centre on a single stick: it rolls off and out
        Assert.Equal(0, Tube(1u << 2, (0, 3, 0), (0, 4.2, 0)).Count); // and so do two, one on the other
        var held = Tube(1u << 2 | 1u << 3, (0, 3, 0.5)); // between two sticks side by side it stays
        Assert.Equal(1, held.Count);
        Assert.Equal((1, 1), (held.Resting(2), held.Resting(3)));
        Assert.Equal(1, held.Pull(2)); // until one of them is gone
    }

    [Theory, InlineData(0), InlineData(1)]
    public void EveryMarble_IsHeldInTwoPlaces_ThroughAWholeGame(int variant)
    {
        for (int seed = 0; seed < 8; seed++)
        {
            var tube = Clat.Read(NewGame(new Clat(new Random(1)), Clat.Size, variant: variant, seed: seed));
            foreach (int stick in Enumerable.Range(0, 30).Where(tube.Has).OrderBy(s => s * 7 % 30).ToList())
            {
                Assert.All(Enumerable.Range(0, Clat.MostMarbles).Where(m => tube.In[m]), m => Assert.True(tube.Supports(m) >= 2, $"seed {seed}, before stick {stick}: marble {m}"));
                var again = tube.Copy();
                Assert.Equal(again.Pull(stick), tube.Pull(stick)); // no luck in a fall
                Assert.Equal(again.Fingerprint(), tube.Fingerprint());
            }
            Assert.Equal(0, tube.Count);
        }
    }

    [Fact]
    public void AQuietPull_MayBeFollowedByOneMore()
    {
        var rules = new Clat(new Random(1));
        var board = NewGame(rules, Clat.Size);
        var me = TableGame.ToAct(board);
        int quiet = Enumerable.Range(0, 30).First(s => board.GetPiece(Clat.StickCell(s)) == PieceType.Rook && Clat.Read(board).Pull(s) == 0);
        Click(rules, board, Clat.StickCell(quiet));
        Press(rules, board, Clat.PullFrom, Clat.StickCell(quiet));
        Assert.Equal(me, TableGame.ToAct(board));
        Press(rules, board, Clat.StopFrom, Clat.AgainCell);
        Assert.Equal(Other(me), TableGame.ToAct(board));
        // A noisy one ends the turn, and what falls is theirs.
        int noisy = Enumerable.Range(0, 30).Where(s => board.GetPiece(Clat.StickCell(s)) == PieceType.Rook).MaxBy(s => Clat.Read(board).Pull(s));
        int falls = Clat.Read(board).Pull(noisy);
        Assert.True(falls > 0);
        Click(rules, board, Clat.StickCell(noisy));
        Press(rules, board, Clat.PullFrom, Clat.StickCell(noisy));
        Assert.Equal((falls, me), (board.GetCount(Clat.TrayCell(Other(me))), TableGame.ToAct(board)));
    }

    // ── Mind the Teeth ──────────────────────────────────────────────

    [Fact]
    public void ASteadyHook_LandsThePiece_AndNeedsNoMoreThanThePrompt()
    {
        var rules = new Teeth(new Random(1));
        var board = NewGame(rules, Teeth.Size);
        var me = TableGame.ToAct(board);
        int junk = board.GetCount(12), held = Teeth.Held(board);
        Click(rules, board, 12);
        var hook = Assert.Single(rules.GetActions(board, me));
        Assert.Equal("steady", hook.Hand!.Kind);
        Assert.True(hook.AtOnce && hook.Cell == 12); // clicking it is enough to start
        // Any result of the steady hand is allowed on the piece picked, and on no other.
        Assert.Equal([12], rules.GetValidDestinations(board, Teeth.HookFrom + 507, me));
        Assert.Empty(rules.GetValidDestinations(board, Teeth.HookFrom + 1000, me));
        Assert.Throws<InvalidOperationException>(() => rules.ExecuteMove(board, Teeth.HookFrom + 1, 11, me));
        Press(rules, board, Teeth.HookFrom, 12);
        Assert.Equal((junk, 1, Other(me)), (board.GetCount(Teeth.LandedCell(me, 0)), rules.ScoreOf(board, me), TableGame.ToAct(board)));
        Assert.Equal(held - Teeth.Junk[junk].Weight, Teeth.Held(board));
    }

    [Fact]
    public void TheJawSnaps_WhenTooLittleHoldsIt_AndEverythingGoesBack()
    {
        var rules = new Teeth(new Random(1));
        var board = NewGame(rules, Teeth.Size, players: 3);
        var me = TableGame.ToAct(board);
        Click(rules, board, 12);
        Press(rules, board, Teeth.HookFrom, 12);
        Click(rules, board, 11); Press(rules, board, Teeth.HookFrom, 11);
        Click(rules, board, 10); Press(rules, board, Teeth.HookFrom, 10);
        Assert.Equal(me, TableGame.ToAct(board));
        board.SetCount(Teeth.SpringCell, Teeth.Held(board)); // not an ounce to spare
        int others = Enumerable.Range(1, 3).Where(p => (Player)p != me).Sum(p => Teeth.Junk[board.GetCount(Teeth.LandedCell((Player)p, 0))].Weight);
        Click(rules, board, 0);
        Press(rules, board, Teeth.HookFrom, 0);
        Assert.True(Teeth.IsOut(board, me));
        Assert.Equal((0, 41 - others), (rules.ScoreOf(board, me), Teeth.Held(board)));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
    }

    [Fact]
    public void ABuriedPiece_IsHarderToHook()
    {
        var full = Enumerable.Range(1, 13).ToArray();
        Assert.True(Teeth.Tightness(full, 12) < Teeth.Tightness(full, 9) && Teeth.Tightness(full, 9) < Teeth.Tightness(full, 4));
        Assert.True(Teeth.Jerk(999, 0.5) > Teeth.Jerk(333, 0.5) && Teeth.Jerk(0, 0.5) <= Teeth.Jerk(333, 0.5));
    }

    // ── Grumpy Donkey ───────────────────────────────────────────────

    private static void Load(Donkey rules, Board board, int thing, int place, int digit = 0)
    {
        Click(rules, board, thing - 1);
        int to = Donkey.BackCell(place, board.GetCount(Donkey.BackCell(place, 0)) > 0 ? 1 : 0);
        if (board.GetCount(Donkey.PlaceCell) != place + 1) Click(rules, board, to);
        Press(rules, board, Donkey.LowerFrom + digit, to);
    }

    [Fact]
    public void AnUnevenLoad_CostsFarMoreThanAnEvenOne()
    {
        var empty = new Donkey.Burden { Patience = 70 };
        Assert.Equal(12 * Donkey.LoadCost, empty.With(12, 4).With(11, 4).With(1, 4).Temper); // all on the saddle
        Assert.Equal(empty.With(9, 3).With(9, 5).Weight * Donkey.LoadCost, empty.With(9, 3).With(9, 5).Temper); // side against side
        Assert.True(empty.With(9, 0).Temper > empty.With(9, 3).Temper);
        Assert.True(Donkey.Jolt(12, 5) > Donkey.Jolt(1, 5) && Donkey.Jolt(12, 0) == 0);
    }

    [Fact]
    public void LoadingIt_PicksAThing_APlace_AndALowering()
    {
        var rules = new Donkey(new Random(1));
        var board = NewGame(rules, Donkey.Size);
        var me = TableGame.ToAct(board);
        Click(rules, board, 0);
        Assert.Empty(rules.GetActions(board, me));
        Click(rules, board, Donkey.BackCell(4, 0));
        Assert.True(Assert.Single(rules.GetActions(board, me)) is { AtOnce: true } lower && lower.Cell == Donkey.BackCell(4, 0)); // choosing the place is enough to start
        Load(rules, board, 12, 4);
        Assert.Equal((12, 0, Other(me)), (board.GetCount(Donkey.BackCell(4, 0)), board.GetCount(11), TableGame.ToAct(board)));
        Load(rules, board, 11, 4);
        // A place takes two things and no more.
        Click(rules, board, 0);
        Assert.DoesNotContain(rules.GetValidDestinations(board, -1, me), c => c % Donkey.Size == 4 && c is >= Donkey.BackCells and < Donkey.PlateCells);
    }

    [Fact]
    public void ABuck_PutsThePlayerOut_AndEverythingBack()
    {
        var rules = new Donkey(new Random(1));
        var board = NewGame(rules, Donkey.Size, players: 3);
        var me = TableGame.ToAct(board);
        board.SetCount(Donkey.PatienceCell, 10);
        Load(rules, board, 12, 0, 9);
        Assert.True(Donkey.IsOut(board, me));
        Assert.All(Enumerable.Range(0, Donkey.Things), k => Assert.Equal(k + 1, board.GetCount(k)));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        var next = TableGame.ToAct(board);
        Load(rules, board, 12, 0, 9);
        var last = Enumerable.Range(1, 3).Select(p => (Player)p).Single(p => p != me && p != next);
        Assert.Equal(last.WinFor(), rules.CheckResult(board));
    }

    [Fact]
    public void TheVeryLastThingOn_Wins()
    {
        var rules = new Donkey(new Random(1));
        var board = NewGame(rules, Donkey.Size);
        board.SetCount(Donkey.PatienceCell, 1000);
        var last = Player.None;
        for (int thing = 1; thing <= Donkey.Things; thing++) { last = TableGame.ToAct(board); Load(rules, board, thing, thing % Donkey.Places); }
        Assert.Equal(last.WinFor(), rules.CheckResult(board));
    }

    [Fact]
    public void AMatch_GoesOnToThreeRounds_AndTheLoserAsksFirst()
    {
        var rules = new Faces(new Random(1));
        var board = NewGame(rules, Faces.Size, variant: 2);
        var winner = TableGame.ToAct(board);
        for (int round = 1; round <= 3; round++)
        {
            if (TableGame.ToAct(board) != winner) Click(rules, board, Faces.QuestionCell(Enumerable.Range(0, Faces.Questions).First(q => rules.GetValidDestinations(board, -1, TableGame.ToAct(board)).Contains(Faces.QuestionCell(q)))));
            int hidden = board.GetCount(Faces.HiddenCell(Other(winner)));
            int cell = Enumerable.Range(0, 24).Select(k => Faces.FrameCell(winner, k)).First(c => board.GetCount(c) == hidden);
            Click(rules, board, cell);
            Press(rules, board, Faces.NameFrom, cell);
            Assert.Equal((round, 0), (rules.ScoreOf(board, winner), rules.ScoreOf(board, Other(winner))));
            Assert.Equal(round == 3 ? winner.WinFor() : GameResult.InProgress, rules.CheckResult(board));
            if (round == 3) break;
            Assert.Equal(Other(winner), TableGame.ToAct(board));
            var next = Assert.Single(rules.GetActions(board, Other(winner)));
            Press(rules, board, next.From, next.To);
            Assert.Equal((Other(winner), 24, 24), (TableGame.ToAct(board), board.GetCount(Faces.LeftCell(Player.X)), board.GetCount(Faces.LeftCell(Player.O))));
        }
        Assert.Contains("by 3 rounds to 0", rules.DescribeResult(board, p => p.ToString()));
    }

    [Fact]
    public void AQuestion_MayJoinTwoFacts_OrAskOnlyOne()
    {
        var rules = new Faces(new Random(1));
        var board = NewGame(rules, Faces.Size, variant: 3);
        var me = TableGame.ToAct(board);
        int hidden = board.GetCount(Faces.HiddenCell(Other(me)));
        Click(rules, board, Faces.QuestionCell(9));
        Assert.Equal(me, TableGame.ToAct(board));
        Click(rules, board, Faces.QuestionCell(9)); // put back
        Assert.Empty(rules.GetActions(board, me));
        Click(rules, board, Faces.QuestionCell(9));
        Click(rules, board, Faces.QuestionCell(10));
        bool either = Faces.Has(hidden, 9) || Faces.Has(hidden, 10);
        var standing = Enumerable.Range(0, 24).Select(k => Faces.FrameCell(me, k)).Where(c => board.GetPiece(c) == PieceType.Pawn).Select(board.GetCount).ToList();
        Assert.Contains(hidden, standing);
        Assert.All(standing, p => Assert.Equal(either, Faces.Has(p, 9) || Faces.Has(p, 10)));
        // The other asks about one fact alone, and the first still sees their own answer.
        Click(rules, board, Faces.QuestionCell(11));
        Press(rules, board, Faces.AskFrom, Faces.QuestionCell(11));
        Assert.Contains($"glasses, or do they wear a hat?\" was {(either ? "yes" : "no")}", rules.DescribePhase(board, me));
    }

    [Fact]
    public void WithOneStickATurn_TheFirstOneTouchedIsPulled()
    {
        var rules = new Clat(new Random(1));
        var board = NewGame(rules, Clat.Size, variant: 2);
        var me = TableGame.ToAct(board);
        int quiet = Enumerable.Range(0, 30).First(s => board.GetPiece(Clat.StickCell(s)) == PieceType.Rook && Clat.Read(board).Pull(s) == 0);
        Click(rules, board, Clat.StickCell(quiet));
        Assert.Equal((PieceType.None, Other(me)), (board.GetPiece(Clat.StickCell(quiet)), TableGame.ToAct(board)));
    }

    [Fact]
    public void WithTheSaddleFirst_TheFirstThingGoesOnTheSaddle()
    {
        var rules = new Donkey(new Random(1));
        var board = NewGame(rules, Donkey.Size, variant: 3);
        Click(rules, board, 0);
        Assert.Equal([Donkey.BackCell(4, 0)], rules.GetValidDestinations(board, -1, TableGame.ToAct(board)).Where(c => c >= Donkey.BackCells));
        Load(rules, board, 2, 4);
        Click(rules, board, 0);
        Assert.Equal(9, rules.GetValidDestinations(board, -1, TableGame.ToAct(board)).Count(c => c >= Donkey.BackCells));
    }
}
