using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;
using Microsoft.JSInterop;

namespace BoardGames.App.ViewModels;

/// <summary>
/// Owns board selection, hover preview, pending chess promotion, steady-hand control invocation,
/// and patience auto-finish state for <see cref="HomeViewModel"/>.
/// </summary>
internal sealed class MoveInteraction
{
    private readonly IJSRuntime _js;
    private bool _finishing;
    private bool _steadying;

    public MoveInteraction(IJSRuntime js)
    {
        _js = js;
    }

    public int? SelectedSourceIndex { get; set; }
    public IReadOnlyList<int>? ValidDestinations { get; set; }
    public int? HoveredIndex { get; set; }
    public IReadOnlyList<int>? HoveredValidDestinations { get; set; }
    public (int From, int To)? PendingPromotion { get; set; }
    public bool IsFinishing => _finishing;

    public void ClearSelection()
    {
        SelectedSourceIndex = null;
        ValidDestinations = null;
    }

    public void ClearHover()
    {
        HoveredIndex = null;
        HoveredValidDestinations = null;
    }

    public void ClearAll()
    {
        ClearSelection();
        ClearHover();
        PendingPromotion = null;
    }

    /// <summary>Destinations that are real cells (chess under-promotions are encoded beyond the board).</summary>
    public static IReadOnlyList<int> OnBoard(IGameEngine engine, IReadOnlyList<int> destinations) =>
        destinations.Where(d => d < engine.Board.CellCount).ToList();

    public void UpdateHover(IGameEngine engine, int index)
    {
        HoveredIndex = index;
        var availableMoves = engine.GetAvailableMoves() ?? Array.Empty<int>();

        if (!availableMoves.Contains(-1)) // Movement game
        {
            HoveredValidDestinations = availableMoves.Contains(index)
                ? OnBoard(engine, engine.GetValidDestinations(index))
                : null;
        }
        else // Placement game
        {
            var destinations = engine.GetValidDestinations(-1);
            HoveredValidDestinations = destinations.Contains(index)
                ? new List<int> { index }
                : null;
        }
    }

    /// <summary>
    /// When the piece just moved is the only one that may move next, in the same turn (an Amazons queen
    /// firing its arrow, a chain of jumps), keep it selected so the next click is just the destination.
    /// </summary>
    public void KeepSelectedIfItMustGoOn(IGameEngine engine, int movedTo, Player mover, bool isAiTurn)
    {
        if (engine.Result != GameResult.InProgress || engine.CurrentPlayer != mover || isAiTurn) return;
        // Codes beyond the board are buttons ("Stay here and build"), which can still be pressed.
        if (engine.GetAvailableMoves().Where(m => m < engine.Board.CellCount).ToList() is not [var only] || only != movedTo) return;
        SelectedSourceIndex = movedTo;
        ValidDestinations = OnBoard(engine, engine.GetValidDestinations(movedTo));
    }

    public async Task AutoFinishAsync(
        IGameEngine engine,
        IPatienceAssist assist,
        Func<int, int, Task<bool>> playMoveAsync,
        Action notifyStateChanged)
    {
        if (_finishing) return;
        _finishing = true;
        ClearSelection();
        try
        {
            while (engine.Result == GameResult.InProgress)
            {
                var board = engine.Board;
                int from = Enumerable.Range(0, board.CellCount).FirstOrDefault(c => assist.HomeFor(board, c) is not null, -1);
                if (from < 0) break;
                if (!await playMoveAsync(from, assist.HomeFor(board, from)!.Value)) break;
                notifyStateChanged();
                await Task.Delay(140);
            }
        }
        finally
        {
            _finishing = false;
            notifyStateChanged();
        }
    }

    /// <summary>
    /// Runs a steady-hand control (wwwroot/js/steady.js). Returns its result (see <see cref="HandControl"/>),
    /// or -1 if the player let go, or null if a steady-hand control is already active.
    /// </summary>
    public async Task<int?> RunSteadyHandAsync(HandControl hand)
    {
        if (_steadying) return null;
        _steadying = true;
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
        finally
        {
            _steadying = false;
        }
    }
}
