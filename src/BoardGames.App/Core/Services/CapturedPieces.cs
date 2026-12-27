using System.Runtime.CompilerServices;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Each side's lost pieces in the engine's current game (see <see cref="CaptureTally"/>), for games
/// whose catalog entry has <c>ShowsCaptures</c>. Rebuilding the start position replays the game, so
/// the answer is cached per engine until the move list changes.
/// </summary>
public static class CapturedPieces
{
    public sealed record Losses(IReadOnlyList<(PieceType Type, int Count)> X, IReadOnlyList<(PieceType Type, int Count)> O)
    {
        public static readonly Losses None = new([], []);

        /// <summary>The pieces <paramref name="owner"/> has lost.</summary>
        public IReadOnlyList<(PieceType Type, int Count)> Of(Player owner) => owner == Player.X ? X : O;
    }

    private sealed record Entry(int Key, Losses Losses);

    private static readonly ConditionalWeakTable<IGameEngine, Entry> Cache = new();

    public static Losses Of(IGameEngine engine)
    {
        var history = engine.MoveHistory;
        if (history is null || history.Count == 0 || engine.Board is null || !GameCatalog.ShowsCaptures(engine.GameType))
            return Losses.None;

        var hash = new HashCode();
        hash.Add(engine.GameType);
        foreach (var move in history) hash.Add(move);
        int key = hash.ToHashCode();
        if (Cache.TryGetValue(engine, out var cached) && cached.Key == key)
            return cached.Losses;

        var losses = Compare(engine, engine.Board);
        Cache.AddOrUpdate(engine, new Entry(key, losses));
        return losses;
    }

    /// <summary>Each side's losses in <paramref name="position"/> (e.g. a replay step) of the engine's game.</summary>
    public static Losses At(IGameEngine engine, Board position)
    {
        if (!GameCatalog.ShowsCaptures(engine.GameType)) return Losses.None;
        return Compare(engine, position);
    }

    private static Losses Compare(IGameEngine engine, Board position)
    {
        if (LostFrom(engine.GameType) is { } lost) return new Losses(Pawns(lost(position, Player.X)), Pawns(lost(position, Player.O)));
        Board? start;
        try { start = engine.GetPositionAfter(0).Board; }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return Losses.None; }
        return new Losses(CaptureTally.Lost(start, position, Player.X), CaptureTally.Lost(start, position, Player.O));
    }

    /// <summary>Games whose pieces start in hand, where the start position has no pieces to compare with.</summary>
    private static Func<Board, Player, int>? LostFrom(GameType type) => type switch
    {
        GameType.Dara => (b, p) => DaraRules.Pieces - DaraRules.Total(b, p),
        GameType.Kharbga => (b, p) => KharbgaRules.StonesFor(b.Variant) - KharbgaRules.Total(b, p),
        GameType.Shax => (b, p) => NineMensMorrisRules.Placed(b, p) - NineMensMorrisRules.OnBoard(b, p),
        _ => null,
    };

    private static IReadOnlyList<(PieceType Type, int Count)> Pawns(int n) => n > 0 ? [(PieceType.Pawn, n)] : [];
}
