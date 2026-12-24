using System;
using BoardGames.App.Core.Models;
using H = BoardGames.App.Core.Services.HeritageChess;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Shatranj, chess as played from Persia to Spain between about 600 and 1500. The queen's ancestor (the
/// ferz) steps one square diagonally and the elephant leaps two; pawns move one square and promote to
/// a ferz. Checkmate, stalemate and taking the last piece but the king all win, unless the bared side
/// can bare the other at once.
/// </summary>
public sealed class ShatranjRules : HeritageChessRules
{
    public ShatranjRules() : this(new Random()) { }
    public ShatranjRules(Random random) : base(random) { }

    public override GameType Type => GameType.Shatranj;

    private static readonly H Chess = new()
    {
        Queens = H.QueenMove.Ferz, Elephants = H.ElephantMove.Leaper, StalemateLoses = true, BareKingLoses = true,
    };

    protected override H Game(Board board) => Chess;

    /// <summary>Seventy moves each, the length one medieval custom allowed.</summary>
    protected override int QuietLimit => 140;

    public override void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        int[] back = [H.Rook, H.Knight, H.Elephant, H.Queen, H.King, H.Elephant, H.Knight, H.Rook];
        SetUp(board, back, back, 1);
    }

    protected override string KingWord => "shah";

    protected override string Letter(PieceType piece) => piece switch
    {
        PieceType.King => "K", PieceType.Queen => "F", PieceType.Elephant => "E", PieceType.Knight => "N", PieceType.Rook => "R", _ => "",
    };
}
