using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Morabaraba, the morris game of Southern Africa, played as a sport in South Africa under the rules of
/// Mind Sports South Africa. The Nine Men's Morris board (<see cref="NineMensMorrisRules"/>, the same
/// 7×7 grid and spare cells) with four diagonal lines joining the corners of the three squares, which
/// are mills too and lines to slide along; twelve cows each, so the board can fill while placing (then
/// it's a draw, the app's rule). Mills shoot a cow as in Nine Men's Morris, and cows fly at three.
/// <list type="bullet">
/// <item>A mill broken to make another can't be remade on the very next move: a cow moving onto the
/// point just vacated can still shoot for a different mill. Each side stores a bit per broken mill.</item>
/// <item>Once a side is down to three cows, ten moves without a cow shot is a draw.</item>
/// </list>
/// </summary>
public class MorabarabaRules : NineMensMorrisRules
{
    public const int Cows = 12, XBrokeCell = 9, OBrokeCell = 11, ThreeCowDrawAfter = 10;

    /// <summary>The diagonals: from each outer corner through the middle square's corner to the inner one's.</summary>
    public static readonly int[][] Diagonals = [[0, 8, 16], [6, 12, 18], [42, 36, 30], [48, 40, 32]];

    public static readonly int[][] AllMills = [.. Mills, .. Diagonals];

    private static readonly Dictionary<int, int[]> Lines = BuildNeighbours(AllMills);

    public MorabarabaRules() : this(new Random()) { }
    public MorabarabaRules(Random random) : this(random, GameType.Morabaraba) { }
    protected MorabarabaRules(Random random, GameType type) : base(random, type, Cows, AllMills, Lines) { }

    protected override bool MillCounts(Board board, int from, int to, Player player)
    {
        int cell = player == Player.X ? XBrokeCell : OBrokeCell;
        int barred = board.GetCount(cell), broken = 0, made = 0;
        for (int i = 0; i < AllMills.Length; i++)
        {
            var line = AllMills[i];
            if (line.Contains(to) && line.All(p => board[p] == player)) made |= 1 << i;
            if (line.Contains(from) && line.All(p => p == from || p != to && board[p] == player)) broken |= 1 << i;
        }
        // Chamgonu bars an immediate remake even if the intervening move made no mill.
        board.SetCount(cell, made != 0 || Type == GameType.Chamgonu ? broken : 0);
        return (made & ~barred) != 0;
    }

    public override GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        var result = base.CheckResult(board, playerToMove);
        if (result != GameResult.InProgress || board.Size != BoardDimension) return result;
        bool threeCows = new[] { Player.X, Player.O }.Any(p => !IsPlacing(board, p) && OnBoard(board, p) == 3);
        return threeCows && board[RemoveMarkerCell] == Player.None && board.GetCount(QuietMovesCell) >= ThreeCowDrawAfter ? GameResult.Draw : result;
    }

    protected override string ManWord => "a cow";
    protected override string PluralWord => "cows";
    protected override string RemovePrompt => "Shoot one of your opponent's cows (cows in a mill are safe unless every one is).";
}

/// <summary>
/// Chamgonu, Korea's morris on the Morabaraba board (<see cref="MorabarabaRules"/>): twelve pieces each,
/// the diagonals, and one twist while placing: the point a piece is taken from is marked and can't be
/// placed on again until the placing is over, when the marks are wiped and any empty point may be
/// moved to. The marks are a bitmask of <see cref="NineMensMorrisRules.Points"/> on <see cref="MarkedCell"/>.
/// </summary>
public sealed class ChamgonuRules : MorabarabaRules
{
    public const int MarkedCell = 13;

    public ChamgonuRules() : this(new Random()) { }
    public ChamgonuRules(Random random) : base(random, GameType.Chamgonu) { }

    private static bool Placing(Board board) => Placed(board, Player.X) < Cows || Placed(board, Player.O) < Cows;

    public static bool IsMarked(Board board, int point) =>
        Placing(board) && (board.GetCount(MarkedCell) >> Array.IndexOf(Points, point) & 1) == 1;

    protected override bool Placeable(Board board, int point) => base.Placeable(board, point) && !IsMarked(board, point);

    protected override void AfterRemoval(Board board, int point, Player remover)
    {
        if (Placing(board)) board.SetCount(MarkedCell, board.GetCount(MarkedCell) | 1 << Array.IndexOf(Points, point));
        else board.SetCount(MarkedCell, 0);
    }

    protected override string ManWord => "a piece";
    protected override string PluralWord => "pieces";
    protected override string RemovePrompt => "Take one of your opponent's pieces (pieces in a mill are safe unless every one is). While placing, its point is then marked and can't be used.";
}
