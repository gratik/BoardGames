using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Tutorials;
using BoardGames.App.Core.Puzzles;
using BoardGames.App.Core.Progress;
using System.Text.Json;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── Human moves: selection, hover, promotion, actions, undo ─────

    public int? SelectedSourceIndex { get; private set; }
    public IReadOnlyList<int>? ValidDestinations { get; private set; }
    public int? HoveredIndex { get; private set; }
    public IReadOnlyList<int>? HoveredValidDestinations { get; private set; }

    /// <summary>A chess pawn move to the last rank waiting for the player to pick a piece.</summary>
    public (int From, int To)? PendingPromotion { get; private set; }

    public async Task PromoteAsync(PieceType piece)
    {
        if (PendingPromotion is not { } move) return;
        PendingPromotion = null;
        await PlayMoveAsync(move.From, ChessRules.PromotionMove(move.To, piece));
        NotifyStateChanged();
    }

    public void CancelPromotion()
    {
        PendingPromotion = null;
        NotifyStateChanged();
    }

    /// <summary>Destinations that are real cells (chess under-promotions are encoded beyond the board).</summary>
    private IReadOnlyList<int> OnBoard(IReadOnlyList<int> destinations) =>
        destinations.Where(d => d < _engine.Board.CellCount).ToList();

    // ── Patience: drag, double-click home, finish ─────────────────────

    private IPatienceAssist? Assist => GameCatalog.IsSolo(SelectedGame) && !IsOnline ? _engine.Rules as IPatienceAssist : null;

    private bool _finishing;

    /// <summary>Whether a Finish button should show: the deal can no longer be lost.</summary>
    public bool CanAutoFinish =>
        !_finishing && Mode != GameMode.CvC && !InputLocked && Tutorial is null && _engine.Result == GameResult.InProgress
        && Assist?.CanFinish(_engine.Board) == true;

    /// <summary>Patience deals are numbered 1 to <see cref="KlondikeRules.MaxDeal"/>; the number is part of the deal move.</summary>
    public bool CanChooseDeal => IsSolo && SelectedGame != GameType.PegSolitaire /* no deal: the board starts the same */ && Mode != GameMode.CvC && !IsOnline && Tutorial is null && Puzzle is null && !GauntletPlaying && !IsReplaying;

    /// <summary>Starts deal number <paramref name="number"/> again, the same cards in the same places.</summary>
    public async Task PlayDealAsync(int number)
    {
        if (!CanChooseDeal || number < 1 || number > KlondikeRules.MaxDeal) return;
        static bool IsDeal(GameAction a) => a.From > KlondikeRules.DealFrom && a.From <= KlondikeRules.DealFrom + KlondikeRules.MaxDeal;
        if (!Actions.Any(IsDeal)) await StartNewGameAsync();
        if (Actions.FirstOrDefault(IsDeal) is not { } deal) return;
        await PerformActionAsync(deal with { From = KlondikeRules.DealFrom + number });
    }

    /// <summary>A card dropped on a cell: the same as clicking it, then the cell.</summary>
    public async Task HandleDragMoveAsync(int from, int to)
    {
        if (from == to) return;
        SelectedSourceIndex = null;
        ValidDestinations = null;
        await HandleHumanMoveAsync(from);
        if (SelectedSourceIndex == from) await HandleHumanMoveAsync(to);
    }

    /// <summary>A double-clicked card goes home if it can.</summary>
    public async Task HandleCellDoubleClickAsync(int index)
    {
        if (_engine.Result != GameResult.InProgress || Mode == GameMode.CvC || IsAiTurn || InputLocked) return;
        if (Assist?.HomeFor(_engine.Board, index) is not int to) return;
        SelectedSourceIndex = null;
        ValidDestinations = null;
        int before = _engine.MoveHistory.Count;
        await PlayMoveAsync(index, to);
        if (_engine.MoveHistory.Count != before) await PlaySoundAsync("move");
        NotifyStateChanged();
    }

    /// <summary>Plays every card left home, one at a time so it can be watched.</summary>
    public async Task AutoFinishAsync()
    {
        if (!CanAutoFinish) return;
        _finishing = true;
        SelectedSourceIndex = null;
        ValidDestinations = null;
        try
        {
            while (_engine.Result == GameResult.InProgress && Assist is { } assist)
            {
                var board = _engine.Board;
                int from = Enumerable.Range(0, board.CellCount).FirstOrDefault(c => assist.HomeFor(board, c) is not null, -1);
                if (from < 0) break;
                if (!await PlayMoveAsync(from, assist.HomeFor(board, from)!.Value)) break;
                NotifyStateChanged();
                await Task.Delay(140);
            }
        }
        finally
        {
            _finishing = false;
            NotifyStateChanged();
        }
    }

    public async Task HandleHumanMoveAsync(int index)
    {
        if (_engine.Result != GameResult.InProgress || Mode == GameMode.CvC) return;
        if (IsAiTurn || InputLocked || Show is not null) return;

        HintIndex = null;
        HintExplanation = null;
        AiMoveEvaluations = null;
        HoveredIndex = null;
        HoveredValidDestinations = null;

        var availableMoves = _engine.GetAvailableMoves();
        int movesBefore = _engine.MoveHistory.Count;

        // Some actions can also be triggered from the board (clicking Backgammon's dice rolls them).
        if (Actions.FirstOrDefault(a => a.Cell == index) is { } cellAction)
        {
            await PerformActionAsync(cellAction);
            return;
        }

        // Tic-Tac-Toe or other placement games (from == -1)
        if (SelectedGame == GameType.Truco && availableMoves.Contains(index) && index < _engine.Board.CellCount)
        {
            await PlayMoveAsync(index, _engine.GetValidDestinations(index).Single());
        }
        // Picnic: a card is laid with one click, but a second helping also needs the card it copies.
        else if (availableMoves.Contains(-1) && !(SelectedGame == GameType.Picnic
            && (availableMoves.Contains(index) || SelectedSourceIndex is { } card && _engine.GetValidDestinations(card).Contains(index))))
        {
            SelectedSourceIndex = null;
            ValidDestinations = null;
            await PlayMoveAsync(-1, index);
        }
        else // Movement games
        {
            if (SelectedSourceIndex == null)
            {
                if (availableMoves.Contains(index))
                {
                    SelectedSourceIndex = index;
                    ValidDestinations = OnBoard(_engine.GetValidDestinations(index));
                    AnnounceSelection(index);
                    NotifyStateChanged();
                    return;
                }
            }
            else
            {
                var destinations = _engine.GetValidDestinations(SelectedSourceIndex.Value);
                // Chess: a pawn reaching the last rank offers under-promotions; ask which piece first.
                if (_engine.GameType == GameType.Chess && destinations.Contains(index + ChessRules.PromotionStride))
                {
                    PendingPromotion = (SelectedSourceIndex.Value, index);
                    SelectedSourceIndex = null;
                    ValidDestinations = null;
                    NotifyStateChanged();
                    return;
                }
                if (destinations.Contains(index))
                {
                    var mover = _engine.CurrentPlayer;
                    await PlayMoveAsync(SelectedSourceIndex.Value, index);
                    SelectedSourceIndex = null;
                    ValidDestinations = null;
                    KeepSelectedIfItMustGoOn(index, mover);
                }
                else
                {
                    // If clicked another own piece, re-select
                    if (availableMoves.Contains(index))
                    {
                        SelectedSourceIndex = index;
                        ValidDestinations = OnBoard(_engine.GetValidDestinations(index));
                        AnnounceSelection(index);
                    }
                    else
                    {
                        SelectedSourceIndex = null;
                        ValidDestinations = null;
                    }
                    NotifyStateChanged();
                    return;
                }
            }
        }

        if (_engine.MoveHistory.Count != movesBefore) await PlaySoundAsync("move");
        // Nothing happened: a full square, or one of your pieces that can't move, gets a soft buzz.
        else if (availableMoves.Contains(-1) || (index < _engine.Board.CellCount && _engine.Board[index] == _engine.CurrentPlayer))
            await PlaySoundAsync("illegal");
        // Picking a place can start a skill move there and then (not in a lesson, which explains the button first).
        if (_engine.MoveHistory.Count != movesBefore && Tutorial is null && Actions.FirstOrDefault(x => x.AtOnce && x.Cell == index) is { } next)
        {
            NotifyStateChanged();
            await PerformActionAsync(next);
        }
        // The computer's reply is scheduled from OnGameStateChanged once it is actually its turn
        // (turns don't always alternate: passes, multi-click Code Breaker guesses, ...).
    }

    /// <summary>
    /// When the piece just moved is the only one that may move next, in the same turn (an Amazons queen
    /// firing its arrow, a chain of jumps), keep it selected so the next click is just the destination.
    /// </summary>
    private void KeepSelectedIfItMustGoOn(int movedTo, Player mover)
    {
        if (_engine.Result != GameResult.InProgress || _engine.CurrentPlayer != mover || IsAiTurn) return;
        // Codes beyond the board are buttons ("Stay here and build"), which can still be pressed.
        if (_engine.GetAvailableMoves().Where(m => m < _engine.Board.CellCount).ToList() is not [var only] || only != movedTo) return;
        SelectedSourceIndex = movedTo;
        ValidDestinations = OnBoard(_engine.GetValidDestinations(movedTo));
    }

    public void HandleHoverStart(int index)
    {
        if (_engine.Result != GameResult.InProgress || Mode == GameMode.CvC) return;
        if (IsAiTurn || InputLocked || Show is not null) return;

        HoveredIndex = index;
        var availableMoves = _engine.GetAvailableMoves() ?? Array.Empty<int>();
        
        if (!availableMoves.Contains(-1)) // Movement game
        {
             if (availableMoves.Contains(index))
             {
                 HoveredValidDestinations = OnBoard(_engine.GetValidDestinations(index));
             }
             else
             {
                 HoveredValidDestinations = null;
             }
        }
        else // Placement game
        {
            var destinations = _engine.GetValidDestinations(-1);
            HoveredValidDestinations = destinations.Contains(index)
                ? new List<int> { index }
                : null;
        }
        NotifyStateChanged();
    }

    public void HandleHoverEnd()
    {
        if (HoveredIndex == null) return;
        HoveredIndex = null;
        HoveredValidDestinations = null;
        NotifyStateChanged();
    }

    public async Task HandleUndoMoveAsync()
    {
        if (HandOff || !_engine.CanUndo || IsOnline || Tutorial is not null || Puzzle is not null || _gauntletPlaying || _night is not null && !_nightPlaying) return; // a gauntlet game stands, like one with a clock
        IsAiThinking = false;
        _cvcScheduler.Cancel();
        await _engine.UndoMove();
        NotifyStateChanged();
    }

    /// <summary>What the human should do next in games with a setup phase (fleet placement, code setting).</summary>
    /// Once the game is over, how it was decided, where the rules say more than the winner (Gin Rummy's score).
    public string? PhaseHint =>
        _engine.Result != GameResult.InProgress
            ? (_engine.Rules as BoardGames.App.Core.Interfaces.IPhaseDescriber)?.DescribeResult(_engine.Board, NameOf)
        : !IsReplaying && _engine.Rules is FirebreakRules crew ? crew.DescribePhase(_engine.Board, _engine.CurrentPlayer, NameOf)
        : Mode != GameMode.CvC && !IsAiTurn && !InputLocked
            ? (_engine.Rules as BoardGames.App.Core.Interfaces.IPhaseDescriber)?.DescribePhase(_engine.Board, _engine.CurrentPlayer, NameOf)
            : null;

    /// <summary>
    /// Buttons the rules offer the human right now (Pass, Roll dice, Random fleet…), from
    /// <see cref="BoardGames.App.Core.Interfaces.IGameActions"/>. Empty while the computer is to move.
    /// </summary>
    public IReadOnlyList<GameAction> Actions =>
        _engine.Rules is HanahudaRules && Tutorial?.Step.Expect is { From: >= HanahudaRules.NoCut } deal && !InputLocked
            ? [new GameAction("Shuffle and deal", deal.From, deal.To, Primary: true)]
        : _engine.Rules is FirebreakRules crew && Mode != GameMode.CvC && !IsReplaying && SharedView is null
        && (!IsOnline || Room is { IsFull: true } && Seat != Player.None) && !TutorialBusy
            ? crew.GetActions(_engine.Board, _engine.CurrentPlayer).Where(CanUseCrewAction).ToArray()
        : Mode != GameMode.CvC && !IsAiTurn && !InputLocked && _engine.Result == GameResult.InProgress
        && _engine.Rules is BoardGames.App.Core.Interfaces.IGameActions provider
            ? provider.GetActions(_engine.Board, _engine.CurrentPlayer)
            : [];

    private bool CanUseCrewAction(GameAction action)
    {
        var holder = FirebreakRules.EventHolder(_engine.Board, action.From, action.To);
        if (holder == Player.None) return !InputLocked && !IsAiTurn;
        return Mode == GameMode.PvP || holder == (IsOnline ? Seat : HumanSide);
    }

    /// <summary>Whether the quiz question on show is this page's to answer.</summary>
    public bool CanAnswerQuiz =>
        Mode != GameMode.CvC && !IsAiTurn && !InputLocked && _engine.Result == GameResult.InProgress
        && _engine.Rules is SixFeathersRules && SixFeathersRules.PhaseOf(_engine.Board) == SixFeathersRules.Phase.Answer;

    /// <summary>Answers the question on show with a choice (0–3), or null when the time has run out.</summary>
    public Task AnswerQuizAsync(int? choice) => !CanAnswerQuiz ? Task.CompletedTask : PerformActionAsync(choice is { } k
        ? new GameAction("Answer", -1, SixFeathersRules.FirstChoiceCell + k)
        : new GameAction("Time's up", SixFeathersRules.TimeUpFrom, SixFeathersRules.TurnCell));

    /// <summary>Answers the question on show with what was typed.</summary>
    public Task AnswerQuizTypedAsync(string given)
    {
        if (!CanAnswerQuiz) return Task.CompletedTask;
        var (from, to) = SixFeathersRules.TypedMove(_engine.Board, given);
        return PerformActionAsync(new GameAction("Answer", from, to));
    }

    public bool CanGiveOrchardClue => Mode != GameMode.CvC && !IsAiTurn && !InputLocked && _engine.Result == GameResult.InProgress;

    /// <summary>Whether a Face Facts question can be typed now, by whoever is at the screen.</summary>
    public bool CanTypeQuestion => SelectedGame == GameType.FaceFacts && Mode != GameMode.CvC && !IsAiTurn && !InputLocked && !HandOff
        && _engine.Result == GameResult.InProgress && FaceFactsRules.MayType(_engine.Board);

    /// <summary>Plays an action's move, if it is still legal (the button may be from an older render).</summary>
    public async Task PerformActionAsync(GameAction action)
    {
        if (_engine.Rules is FirebreakRules && FirebreakRules.EventHolder(_engine.Board, action.From, action.To) != Player.None)
        {
            if (Actions.Contains(action)) await PlayMoveAsync(action.From, action.To);
            return;
        }
        if (Mode == GameMode.CvC || IsAiTurn || InputLocked || _engine.Result != GameResult.InProgress) return;
        if (!_engine.GetValidDestinations(action.From).Contains(action.To)) return;
        if ((action.Hand ?? (action.Steady is double tight ? TimberstackRules.Hand(tight) : null)) is { } hand)
        {
            if (_steadying) return;
            int pushes;
            _steadying = true;
            try { pushes = await SteadyHandAsync(hand); }
            finally { _steadying = false; }
            if (pushes < 0) return; // let go
            action = action with { From = action.From + pushes, Steady = null, Hand = null };
            // The game may have moved on while the control was up (a resign, a new game).
            if (Mode == GameMode.CvC || IsAiTurn || _engine.Result != GameResult.InProgress) return;
            if (!_engine.GetValidDestinations(action.From).Contains(action.To)) return;
        }
        // A deal carries a number drawn at random: in a lesson the only button on offer plays the deal the lesson was written for.
        if (Tutorial?.Step.Expect is { } expected && expected.From >= _engine.Board.CellCount && expected.To == action.To
            && Actions.Count == 1 && _engine.GetValidDestinations(expected.From).Contains(expected.To))
            action = action with { From = expected.From };
        SelectedSourceIndex = null;
        ValidDestinations = null;
        if (await PlayMoveAsync(action.From, action.To)) await PlaySoundAsync("move");
    }

    private bool _steadying;

    /// <summary>
    /// Runs a steady-hand control (wwwroot/js/steady.js). Returns its result (see <see cref="HandControl"/>),
    /// or -1 if the player let go. Where the control can't run, a middling one.
    /// </summary>
    private async Task<int> SteadyHandAsync(HandControl hand)
    {
        try
        {
            return await _js.InvokeAsync<int>(hand.Kind switch { "lower" => "bgSteady.lower", "drop" => "bgSteady.drop", _ => "bgSteady.run" }, TimeSpan.FromMinutes(10), new
            {
                title = hand.Title,
                zone = hand.Zone,
                swing = hand.Speed,
                feel = hand.Feel,
                good = hand.Good,
                bad = hand.Bad,
            });
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or TaskCanceledException or InvalidOperationException)
        {
            return hand.Plain;
        }
    }
}
