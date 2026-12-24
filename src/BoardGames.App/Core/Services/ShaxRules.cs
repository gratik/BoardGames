using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Shax, the morris of the Somali nomads, on the Nine Men's Morris board (<see cref="NineMensMorrisRules"/>)
/// with twelve men each, so that placing them fills every point.
/// <list type="bullet">
/// <item>A line of three (a <em>jare</em>) made while placing takes nothing, but the side that made the first
/// one opens the board: it takes any enemy man, the other side takes one in reply, and then the first side
/// moves. If nobody made one, the second player opens.</item>
/// <item>Men then slide to the next point along a line, and each new line of three takes a man. There is no
/// flying.</item>
/// <item>A side that can't move passes, and the other must open a way for it if it can; a line made by that
/// move takes nothing.</item>
/// <item>A side down to two men loses.</item>
/// </list>
/// Spare cells, besides the base game's: <see cref="FirstLineCell"/> is owned by whoever made the first line,
/// and <see cref="ReplyCell"/> by the side still to take a man in reply.
/// </summary>
public sealed class ShaxRules : NineMensMorrisRules
{
    public const int MenEach = 12, FirstLineCell = 7, ReplyCell = 13;

    private static readonly Dictionary<int, int[]> Lines = BuildNeighbours(Mills);

    public ShaxRules() : this(new Random()) { }
    public ShaxRules(Random random) : base(random, GameType.Shax, MenEach, Mills, Lines) { }

    private static Player Other(Player p) => p == Player.X ? Player.O : Player.X;

    protected override bool MayFly => false;
    protected override bool BlockedLoses => false;

    protected override bool MillCounts(Board board, int from, int to, Player player)
    {
        if (from >= 0) return !WasFreeing(board, from, to, player);
        if (board[FirstLineCell] == Player.None && InMill(board, to)) board.MakeMove(FirstLineCell, player, PieceType.Mark);
        if (!IsPlacing(board, Player.X) && !IsPlacing(board, Player.O))
        {
            // The board is full: open it.
            var opener = board[FirstLineCell] == Player.None ? Player.O : board[FirstLineCell];
            board.MakeMove(RemoveMarkerCell, opener, PieceType.Hit);
            board.MakeMove(ReplyCell, Other(opener), PieceType.Mark);
        }
        return false;
    }

    /// <summary>Whether the move just made was one to let a blocked side out.</summary>
    private bool WasFreeing(Board board, int from, int to, Player player)
    {
        var before = board.Clone();
        before.UndoMove(to);
        before.MakeMove(from, player, PieceType.Pawn);
        return !HasSlide(before, Other(player));
    }

    protected override void AfterRemoval(Board board, int point, Player remover)
    {
        var reply = board[ReplyCell];
        if (reply == Player.None) return;
        board.UndoMove(ReplyCell);
        board.MakeMove(RemoveMarkerCell, reply, PieceType.Hit);
    }

    /// <summary>While the other side is blocked, only men that let it out may move, if there are any.</summary>
    protected override bool SlideAllowed(Board board, Player player, int from)
    {
        var them = Other(player);
        if (HasSlide(board, them)) return true;
        // Leaving a point frees the enemy men next to it (the man can't at once block them again elsewhere).
        bool Frees(int man) => Lines[man].Any(n => board[n] == them) && Slides(board, man, player).Any();
        return Frees(from) || !Points.Any(p => board[p] == player && Frees(p));
    }

    public override GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        var result = base.CheckResult(board, playerToMove);
        if (result != GameResult.InProgress || board.Size != BoardDimension || board[RemoveMarkerCell] != Player.None) return result;
        bool moving = !IsPlacing(board, Player.X) && !IsPlacing(board, Player.O);
        return moving && !HasSlide(board, Player.X) && !HasSlide(board, Player.O) ? GameResult.Draw : result;
    }

    protected override string MillWord => "Capture!";
    protected override string RemovePrompt => "Take one of your opponent's men (men in a line of three are safe unless every one is).";

    public override string? DescribePhase(Board board, Player toMove)
    {
        if (board.Size != BoardDimension || toMove == Player.None) return null;
        if (board[RemoveMarkerCell] == toMove && board[ReplyCell] != Player.None)
            return $"The board is full. {(board[FirstLineCell] == toMove ? "You made the first line of three" : "Nobody made a line of three, and you placed last")}, so you open it: take one of your opponent's men.";
        if (IsPlacing(board, toMove)) return $"{base.DescribePhase(board, toMove)} The first line of three opens the board later.";
        if (board[RemoveMarkerCell] == Player.None && !HasSlide(board, Other(toMove)))
            return "Your opponent can't move, so you must open a way. A line made this turn takes nothing.";
        return base.DescribePhase(board, toMove);
    }
}
