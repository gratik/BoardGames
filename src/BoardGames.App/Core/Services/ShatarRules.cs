using System;
using System.Linq;
using BoardGames.App.Core.Models;
using H = BoardGames.App.Core.Services.HeritageChess;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Shatar (Mongolian chess) by its old rules. The bers moves as a rook or one step diagonally; the game
/// opens with both queen's pawns two squares forward and no other pawn may step twice. Checks have names:
/// shak from a bers, rook or horse, tuk from a camel, zod from a pawn. Mate wins only with a shak from a
/// bers or rook, or at the end of an unbroken run of checks that included a shak; a horse can't give
/// mate. Any other mate is niol, a draw, and so is leaving the enemy with a bare king.
/// <para>Each king's note: 0 not in check, 1 in a run of checks without a shak, 2 in a run with one.</para>
/// </summary>
public sealed class ShatarRules : HeritageChessRules
{
    public ShatarRules() : this(new Random()) { }
    public ShatarRules(Random random) : base(random) { }

    public override GameType Type => GameType.Shatar;

    private static readonly H Chess = Create();

    private static H Create()
    {
        H? game = null;
        return game = new H
        {
            Queens = H.QueenMove.Bers,
            Drawn = s => H.Bare(s, 1) || H.Bare(s, -1),
            SpoiltMate = (s, side) => !game!.Attackers(s, H.KingOf(s, side), -side).Any(k => k is H.Queen or H.Rook),
        };
    }

    protected override H Game(Board board) => Chess;

    public override void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        int[] back = [H.Rook, H.Knight, H.Bishop, H.Queen, H.King, H.Bishop, H.Knight, H.Rook];
        SetUp(board, back, back, 1);
        // The first move of each side is always the same: the pawn before the bers goes two squares.
        Put(board, 51, 0); Put(board, 35, H.Pawn);
        Put(board, 11, 0); Put(board, 27, -H.Pawn);
    }

    private static bool IsShak(int kind) => kind is H.Queen or H.Rook or H.Knight;

    protected override void Remember(Board board, int[] s, Player mover, bool capture, ref int mine, ref int theirs)
    {
        int them = -H.SideOf(mover);
        var checks = Chess.Attackers(s, H.KingOf(s, them), -them).ToList();
        theirs = checks.Count == 0 ? 0 : theirs == 2 || checks.Any(IsShak) ? 2 : 1;
    }

    protected override string? Drawn(H game, int[] s) =>
        H.Bare(s, 1) || H.Bare(s, -1) ? "Robado: a bare king is a draw" : null;

    protected override (GameResult Result, string Reason) JudgeMate(Board board, H game, int[] s, Player mated)
    {
        int side = H.SideOf(mated);
        var checks = game.Attackers(s, H.KingOf(s, side), -side).ToList();
        if (checks.Any(k => k is H.Queen or H.Rook)) return (Opponent(mated).WinFor(), "Checkmate");
        if (checks.All(k => k == H.Knight)) return (GameResult.Draw, "Niol: a horse can't give mate");
        return Note(board, mated) == 2
            ? (Opponent(mated).WinFor(), "Checkmate, after a run of checks with a shak")
            : (GameResult.Draw, "Niol: mate without a shak");
    }

    protected override string KingWord => "noyon";

    protected override string Letter(PieceType piece) => piece switch
    {
        PieceType.King => "K", PieceType.Queen => "B", PieceType.Bishop => "C", PieceType.Knight => "H", PieceType.Rook => "R", _ => "",
    };

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        var text = base.Describe(before, after, from, to, mover);
        if (text is null || !IsInCheck(after, Opponent(mover))) return text;
        int them = H.SideOf(Opponent(mover));
        var s = Snapshot(after);
        var checks = Chess.Attackers(s, H.KingOf(s, them), -them).ToList();
        return $"{text} {(checks.Any(IsShak) ? "shak" : checks.Contains(H.Bishop) ? "tuk" : "zod")}";
    }
}
