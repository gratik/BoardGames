using System;
using System.Diagnostics;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using static BoardGames.App.Core.Services.LAttaqueRules;

namespace BoardGames.Tests.Core;

/// <summary>L'Attaque: setup, moving, battles, hidden ranks, and the end.</summary>
public class LAttaqueTests
{
    private readonly LAttaqueRules _rules = new(new Random(1));

    private static int Sq(string name) => Parse(name);

    private static Board Empty()
    {
        var board = new Board(new BoardConfiguration(Size, Size));
        board.SetCount(PhaseCell, Playing);
        return board;
    }

    private static void Put(Board board, string square, Player p, int rank, bool revealed = false)
    {
        board.MakeMove(Sq(square), p, revealed ? PieceType.Revealed : PieceType.Concealed);
        board.SetCount(Sq(square), rank);
    }

    /// <summary>A board in play with both Flags tucked away, so a battle elsewhere doesn't end the game.</summary>
    private static Board Battlefield()
    {
        var board = Empty();
        Put(board, "a1", Player.X, Flag);
        Put(board, "i10", Player.O, Flag);
        return board;
    }

    private void Move(Board board, string from, string to, Player p) => _rules.ExecuteMove(board, Sq(from), Sq(to), p);

    [Fact]
    public void TheBoard_Is9By10_WithThreeLakes_AndEachArmyFillsItsFourRanks()
    {
        Assert.Equal(90 - 6, AllSquares.Count);
        Assert.True(IsLake(Sq("b5")) && IsLake(Sq("e6")) && IsLake(Sq("h5")));
        Assert.False(IsLake(Sq("a5")));
        Assert.Equal(36, Army.Values.Sum());
        var board = new Board(new BoardConfiguration(Size, Size));
        _rules.InitializeBoard(board);
        foreach (var p in new[] { Player.X, Player.O })
        {
            Assert.Equal(36, Home(p).Count());
            Assert.All(Home(p), c => Assert.Equal(p, board[c]));
            foreach (var (rank, n) in Army)
                Assert.Equal(n, Home(p).Count(c => Rank(board, c) == rank));
        }
    }

    [Fact]
    public void Setup_RedThenBlue_MustShuffleBeforeReady_AndSwapsKeepTheArmy()
    {
        var board = new Board(new BoardConfiguration(Size, Size));
        _rules.InitializeBoard(board);
        Assert.NotEmpty(_rules.GetAvailableMoves(board, Player.X));
        Assert.Empty(_rules.GetAvailableMoves(board, Player.O));
        int home = Home(Player.X).First();
        Assert.Empty(_rules.GetValidDestinations(board, ReadyMove, Player.X)); // not before a shuffle
        Assert.Single(((IGameActions)_rules).GetActions(board, Player.X));

        _rules.ExecuteMove(board, ShuffleBase + 42, home, Player.X);
        Assert.True(HasShuffled(board, Player.X));
        int a = Sq("a1"), b = Sq("i4");
        int ra = Rank(board, a), rb = Rank(board, b);
        _rules.ExecuteMove(board, a, b, Player.X);
        Assert.Equal((rb, ra), (Rank(board, a), Rank(board, b)));

        _rules.ExecuteMove(board, ReadyMove, home, Player.X);
        Assert.Equal(SetupO, Phase(board));
        Assert.Empty(_rules.GetAvailableMoves(board, Player.X));
        Assert.NotEmpty(_rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void AShuffle_IsTheSameEveryTimeForTheSameSeed_AndHidesTheFlagAtTheBack()
    {
        Board Shuffled(int seed)
        {
            var board = new Board(new BoardConfiguration(Size, Size));
            _rules.InitializeBoard(board);
            _rules.ExecuteMove(board, ShuffleBase + seed, Home(Player.X).First(), Player.X);
            return board;
        }
        var one = Shuffled(5);
        Assert.Equal(Home(Player.X).Select(c => Rank(one, c)), Home(Player.X).Select(c => Rank(Shuffled(5), c)));
        Assert.NotEqual(Home(Player.X).Select(c => Rank(one, c)), Home(Player.X).Select(c => Rank(Shuffled(6), c)));
        Assert.All(Enumerable.Range(1, 20).Select(Shuffled), b => Assert.Equal(1, RankOf(AllSquares.First(c => b[c] == Player.X && Rank(b, c) == Flag))));
    }

    [Fact]
    public void Pieces_StepOneSquare_ScoutsRun_MinesAndTheFlagStay_AndNoOneSwims()
    {
        var board = Battlefield();
        Put(board, "d4", Player.X, Captain);
        Assert.Equal(new[] { "c4", "d3", "d5", "e4" }.Select(Sq).Order(), _rules.GetValidDestinations(board, Sq("d4"), Player.X).Order());
        Put(board, "e4", Player.X, Sergeant);
        Assert.DoesNotContain(Sq("e5"), _rules.GetValidDestinations(board, Sq("e4"), Player.X)); // a lake

        Put(board, "g1", Player.X, Scout);
        var run = _rules.GetValidDestinations(board, Sq("g1"), Player.X);
        Assert.Contains(Sq("g10"), run);
        Assert.Contains(Sq("i1"), run);
        Assert.DoesNotContain(Sq("a1"), run); // own Flag in the way

        Put(board, "c2", Player.X, Mine);
        Assert.Empty(_rules.GetValidDestinations(board, Sq("c2"), Player.X));
        Assert.Empty(_rules.GetValidDestinations(board, Sq("a1"), Player.X));
    }

    [Fact]
    public void ScoutsStopAtTheFirstPiece_AndCanAttackIt_ButNotJumpLakes()
    {
        var board = Battlefield();
        Put(board, "b2", Player.X, Scout);
        Put(board, "b8", Player.O, Sergeant);
        var run = _rules.GetValidDestinations(board, Sq("b2"), Player.X);
        Assert.Contains(Sq("b4"), run);
        Assert.DoesNotContain(Sq("b5"), run); // a lake
        Put(board, "a2", Player.X, Scout);
        run = _rules.GetValidDestinations(board, Sq("a2"), Player.X);
        Assert.Contains(Sq("a10"), run);
        Put(board, "a7", Player.O, Lieutenant);
        run = _rules.GetValidDestinations(board, Sq("a2"), Player.X);
        Assert.Contains(Sq("a7"), run);
        Assert.DoesNotContain(Sq("a8"), run);
    }

    [Theory]
    [InlineData(Captain, Sergeant, Result.AttackerWins)]
    [InlineData(Sergeant, Captain, Result.DefenderWins)]
    [InlineData(Colonel, Colonel, Result.Both)]
    [InlineData(Commander, Mine, Result.DefenderWins)]
    [InlineData(Sapper, Mine, Result.AttackerWins)]
    [InlineData(Spy, Commander, Result.AttackerWins)]
    [InlineData(Commander, Spy, Result.AttackerWins)]
    [InlineData(Spy, Scout, Result.DefenderWins)]
    [InlineData(Brigadier, Commander, Result.DefenderWins)]
    [InlineData(Scout, Scout, Result.Neither)]
    [InlineData(Spy, Flag, Result.AttackerWins)]
    public void Battles_FollowTheRanks_AndTheSpecialPowers(int attacker, int defender, Result expected) =>
        Assert.Equal(expected, Outcome(attacker, defender));

    [Fact]
    public void AWinningAttacker_TakesTheSquare_AndBothAreRevealed()
    {
        var board = Battlefield();
        Put(board, "d4", Player.X, Captain);
        Put(board, "d5", Player.O, Sergeant);
        Move(board, "d4", "d5", Player.X);
        Assert.Equal(Player.X, board[Sq("d5")]);
        Assert.Equal(Player.None, board[Sq("d4")]);
        Assert.True(IsRevealed(board, Sq("d5")));
        Assert.Equal(1, Lost(board, Player.O, Sergeant));

        Put(board, "d6", Player.O, Colonel);
        Move(board, "d6", "d5", Player.O);
        Assert.Equal(Player.O, board[Sq("d5")]);
        Assert.Equal(Colonel, Rank(board, Sq("d5")));
        Assert.True(IsRevealed(board, Sq("d5")));
        Assert.Equal(1, Lost(board, Player.X, Captain));
    }

    [Fact]
    public void AMine_StaysPut_AndRevealed_UnlessASapperClearsIt()
    {
        var board = Battlefield();
        Put(board, "d4", Player.X, Colonel);
        Put(board, "d5", Player.O, Mine);
        Move(board, "d4", "d5", Player.X);
        Assert.Equal(Player.None, board[Sq("d4")]);
        Assert.Equal(Player.O, board[Sq("d5")]);
        Assert.True(IsRevealed(board, Sq("d5")));

        Put(board, "c5", Player.X, Sapper);
        Move(board, "c5", "d5", Player.X);
        Assert.Equal(Player.X, board[Sq("d5")]);
        Assert.Equal(Sapper, Rank(board, Sq("d5")));
    }

    [Fact]
    public void AnAttackingScout_ThatWins_GoesBackToItsSquare()
    {
        var board = Battlefield();
        Put(board, "a2", Player.X, Scout);
        Put(board, "a7", Player.O, Spy);
        Move(board, "a2", "a7", Player.X);
        Assert.Equal(Player.None, board[Sq("a7")]);
        Assert.Equal(Player.X, board[Sq("a2")]);
        Assert.True(IsRevealed(board, Sq("a2")));
    }

    [Fact]
    public void TakingTheFlag_Wins_AndSoDoesLeavingTheEnemyNoMove()
    {
        var board = Battlefield();
        Put(board, "i9", Player.X, Sergeant);
        Put(board, "e8", Player.O, Sergeant);
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board, Player.X));
        Move(board, "i9", "i10", Player.X);
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board, Player.O));

        var stuck = Battlefield();
        Put(stuck, "d4", Player.X, Sergeant);
        Put(stuck, "h10", Player.O, Mine);
        Put(stuck, "i9", Player.O, Mine);
        Assert.Equal(GameResult.XWins, _rules.CheckResult(stuck, Player.O)); // Blue has only a Flag and Mines
    }

    [Fact]
    public void ManyMovesWithoutABattle_IsADraw()
    {
        var board = Battlefield();
        Put(board, "d4", Player.X, Sergeant);
        Put(board, "e8", Player.O, Sergeant);
        board.SetCount(QuietCell, QuietLimit - 1);
        Move(board, "d4", "d3", Player.X);
        Assert.Equal(GameResult.Draw, _rules.CheckResult(board, Player.O));
    }

    [Fact]
    public void EachSide_SeesOnlyItsOwnRanks_UntilABattleShowsThem()
    {
        var board = Battlefield();
        Put(board, "d4", Player.X, Captain);
        Put(board, "d5", Player.O, Sergeant);
        bool Sees(string sq, Player seat) => PieceVisibility.IsVisible(GameType.LAttaque, Sq(sq), board[Sq(sq)], board.GetPiece(Sq(sq)),
            GameResult.InProgress, GameMode.Online, Player.X, seat);
        Assert.True(Sees("d4", Player.X));
        Assert.False(Sees("d5", Player.X));
        Assert.False(Sees("d4", Player.None)); // a spectator sees no ranks
        Move(board, "d5", "d4", Player.O); // the Sergeant attacks and loses
        Assert.True(Sees("d4", Player.O)); // the Captain is revealed
    }

    [Fact]
    public void AHiddenPiece_SendsItsPlaceButNotItsRank()
    {
        var engine = new Mock<IGameEngine>();
        var board = Battlefield();
        Put(board, "d5", Player.O, Commander);
        engine.SetupGet(e => e.GameType).Returns(GameType.LAttaque);
        engine.SetupGet(e => e.Board).Returns(board);
        engine.SetupGet(e => e.Result).Returns(GameResult.InProgress);
        engine.SetupGet(e => e.Mode).Returns(GameMode.Online);
        engine.SetupGet(e => e.CurrentPlayer).Returns(Player.X);
        engine.SetupGet(e => e.HumanSide).Returns(Player.X);
        engine.SetupGet(e => e.Rules).Returns(_rules);
        var state = BoardGames.App.Components.Game.Rendering.BoardSceneState.Build(engine.Object, new(), [], null, viewer: Player.X);
        int d5 = Sq("d5");
        Assert.Equal((int)Player.O, state.Owners[d5]);
        Assert.Equal("Concealed", state.Pieces[d5]);
        Assert.Equal(0, state.Counts[d5]);
        Assert.Equal(Flag, state.Counts[Sq("a1")]); // your own ranks you see
        Assert.Equal("d5, Blue piece, rank hidden", CellDescription.Describe(GameType.LAttaque, d5, Size, Player.O, PieceType.Concealed, Commander, visible: false));
    }

    [Fact]
    public void Notation_NamesBattlesButNotHiddenRanks()
    {
        var board = Battlefield();
        Put(board, "d4", Player.X, Captain);
        Put(board, "d6", Player.O, Sergeant);
        var before = board.Clone();
        Move(board, "d4", "d5", Player.X);
        Assert.Equal("d4-d5", _rules.Describe(before, board, Sq("d4"), Sq("d5"), Player.X));
        before = board.Clone();
        Move(board, "d5", "d6", Player.X);
        Assert.Equal("d5xd6: Captain takes the Sergeant", _rules.Describe(before, board, Sq("d5"), Sq("d6"), Player.X));
    }

    [Fact]
    public void TheComputer_DoesntPeek()
    {
        // The same position, one hidden Blue piece in front of Red's Captain: a Sergeant in one game, a Commander in
        // the other. The computer can't tell them apart, so it plays the same move.
        int? Choice(int hidden)
        {
            var board = Battlefield();
            Put(board, "d4", Player.X, Captain);
            Put(board, "d5", Player.O, hidden);
            Put(board, "a9", Player.O, Scout);
            return new LAttaqueRules(new Random(9)).ChooseAiMove(board, Player.X, Difficulty.Hard);
        }
        Assert.Equal(Choice(Sergeant), Choice(Commander));
    }

    [Fact]
    public void TheComputer_AttacksAKnownWeakerPiece_AndTakesAKnownFlag()
    {
        var board = Battlefield();
        Put(board, "d4", Player.X, Captain);
        Put(board, "d5", Player.O, Sergeant, revealed: true);
        Assert.Equal((Sq("d4") + 1) * 10000 + Sq("d5"), _rules.ChooseAiMove(board, Player.X, Difficulty.Hard));

        var flag = Battlefield();
        Put(flag, "i9", Player.X, Scout);
        Put(flag, "d4", Player.X, Commander);
        flag.MakeMove(Sq("i10"), Player.O, PieceType.Revealed);
        Put(flag, "a8", Player.O, Sergeant);
        Assert.Equal((Sq("i9") + 1) * 10000 + Sq("i10"), _rules.ChooseAiMove(flag, Player.X, Difficulty.Medium));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_SetsUp_AndPlaysWholeGames_Legally(Difficulty difficulty)
    {
        var slowest = TimeSpan.Zero;
        Timing.Within(TimeSpan.FromSeconds(2), () =>
        {
            var board = new Board(new BoardConfiguration(Size, Size));
            _rules.InitializeBoard(board);
            var p = Player.X;
            slowest = TimeSpan.Zero;
            for (int ply = 0; ply < 2000 && _rules.CheckResult(board, p) == GameResult.InProgress; ply++)
            {
                if (_rules.GetAvailableMoves(board, p).Count == 0) { p = p == Player.X ? Player.O : Player.X; continue; }
                var watch = Stopwatch.StartNew();
                int move = _rules.ChooseAiMove(board, p, difficulty)!.Value;
                slowest = watch.Elapsed > slowest ? watch.Elapsed : slowest;
                int from = move / 10000 - 1, to = move % 10000;
                Assert.Contains(to, _rules.GetValidDestinations(board, from, p));
                _rules.ExecuteMove(board, from, to, p);
                if (Phase(board) == Playing) p = p == Player.X ? Player.O : Player.X;
            }
            Assert.NotEqual(GameResult.InProgress, _rules.CheckResult(board, p));
            return slowest;
        });
        Assert.True(slowest < TimeSpan.FromSeconds(2), $"slowest move {slowest.TotalSeconds:0.0}s");
    }
}
