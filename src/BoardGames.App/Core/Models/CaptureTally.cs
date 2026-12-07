using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Models;

/// <summary>
/// Works out which pieces each side has lost by comparing the current position with the start
/// position. Promotions (a pawn that became a queen or king) are not counted as losses.
/// </summary>
public static class CaptureTally
{
    /// <summary>The pieces <paramref name="owner"/> has lost, grouped by type, most valuable first.</summary>
    public static IReadOnlyList<(PieceType Type, int Count)> Lost(Board? start, Board? now, Player owner)
    {
        if (start is null || now is null || start.CellCount != now.CellCount)
            return [];

        var before = Count(start, owner);
        var after = Count(now, owner);
        var lost = new Dictionary<PieceType, int>();
        int promoted = 0;
        foreach (var type in before.Keys.Union(after.Keys))
        {
            int diff = before.GetValueOrDefault(type) - after.GetValueOrDefault(type);
            if (diff > 0) lost[type] = diff;
            else if (diff < 0 && type != PieceType.Pawn) promoted -= diff;
        }
        // Each extra non-pawn piece came from a pawn, so that pawn wasn't captured.
        if (promoted > 0 && lost.TryGetValue(PieceType.Pawn, out int pawns))
        {
            pawns -= promoted;
            if (pawns > 0) lost[PieceType.Pawn] = pawns;
            else lost.Remove(PieceType.Pawn);
        }
        return lost.OrderBy(kv => Rank(kv.Key))
                   .Select(kv => (kv.Key, kv.Value))
                   .ToList();
    }

    private static int Rank(PieceType type) => type switch
    {
        PieceType.Queen => 0,
        PieceType.Rook => 1,
        PieceType.Bishop => 2,
        PieceType.Knight => 3,
        PieceType.Brain => 4,
        PieceType.Numskull => 5,
        PieceType.King => 6,
        PieceType.Ninny => 7,
        PieceType.Pawn => 9,
        _ => 8
    };

    private static Dictionary<PieceType, int> Count(Board board, Player owner)
    {
        var counts = new Dictionary<PieceType, int>();
        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] != owner || board.GetPiece(i) == PieceType.None) continue;
            var type = board.GetPiece(i);
            counts[type] = counts.GetValueOrDefault(type) + 1;
        }
        return counts;
    }
}
