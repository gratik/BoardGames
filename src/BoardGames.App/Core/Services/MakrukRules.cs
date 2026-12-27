using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;
using H = BoardGames.App.Core.Services.HeritageChess;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Makruk (Thai chess) and Ouk Chatrang (Cambodian chess). Pawns start on the third row and promote to
/// a met on the sixth; the khon steps diagonally or straight ahead. In Ouk the king may leap like a
/// knight and the queen two squares ahead as their first move. When no pawns are left the weaker side
/// counts its moves, and a mate must come before the count runs out.
/// </summary>
public sealed class MakrukRules : HeritageChessRules
{
    public MakrukRules() : this(new Random()) { }
    public MakrukRules(Random random) : base(random) { }

    public override GameType Type => GameType.Makruk;

    public static IReadOnlyList<string> Variants { get; } = ["Makruk (Thailand)", "Ouk Chatrang (Cambodia)"];

    private static readonly H Chess = new() { Queens = H.QueenMove.Ferz, PromotionRank = 5, MovesToMate = (s, side) => MovesToMate(s, side, Limit) };

    protected override H Game(Board board) => Chess;
    protected override bool HasLeaps(Board board) => board.Variant == 1;
    protected override int QuietLimit => 200; // the counts decide endings; this only stops a game going nowhere

    public override void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        int k = HasLeaps(board) ? H.LeapKing : H.King, q = HasLeaps(board) ? H.LeapQueen : H.Queen;
        // Each king stands on its own player's left of centre.
        SetUp(board, [H.Rook, H.Knight, H.Elephant, k, q, H.Elephant, H.Knight, H.Rook],
                     [H.Rook, H.Knight, H.Elephant, q, k, H.Elephant, H.Knight, H.Rook], 2);
    }

    /// <summary>How many moves the stronger side has to mate a bare king, by the best pieces it has.</summary>
    public static int Limit(int[] s, int side)
    {
        int Count(int kind) => s.Count(p => Math.Sign(p) == side && H.Kind(p) == kind);
        return Count(H.Rook) >= 2 ? 8 : Count(H.Rook) == 1 ? 16
            : Count(H.Elephant) >= 2 ? 22 : Count(H.Knight) >= 2 ? 32 : Count(H.Elephant) == 1 ? 44 : 64;
    }

    protected override void Remember(Board board, int[] s, Player mover, bool capture, ref int mine, ref int theirs) =>
        Count(s, mover, ref mine, ref theirs, wholeBoard: true, Limit);

    protected override string Letter(PieceType piece) => piece switch
    {
        PieceType.King => "K", PieceType.Queen => "M", PieceType.Elephant => "S", PieceType.Knight => "N", PieceType.Rook => "R", _ => "",
    };
}
