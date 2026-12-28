using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using H = BoardGames.App.Core.Services.HeritageChess;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Senterej (Ethiopian chess): Shatranj's moves with a flying start. In the werera, before the first
/// capture, neither side waits for single turns; here each turn is up to three moves, and a capture may
/// only be the first of them. Taking a piece ends the werera and play goes on move by move. Only a side
/// that still has a piece beside its king and pawns can be mated; otherwise the game is drawn.
/// The last move of a turn may be taken back until the turn is over.
/// <para>
/// During the werera each king's note is 1 + the moves its side has made this turn (<see cref="Undone"/> when
/// they were all taken back), plus <see cref="LastMove"/> times 1 + the last move, as from × 64 + to and 4096 if
/// it made a ferz of a pawn. It is 0 once the werera is over.
/// </para>
/// </summary>
public sealed class SenterejRules : HeritageChessRules, IGameActions
{
    public SenterejRules() : this(new Random()) { }
    public SenterejRules(Random random) : base(random) { }

    public override GameType Type => GameType.Senterej;

    /// <summary>Moves a side may make in one turn of the werera.</summary>
    public const int WereraMoves = 3;
    /// <summary>Encoded "from" of ending a werera turn early.</summary>
    public const int DoneFrom = 200_000;
    /// <summary>Encoded "from" of taking the last move back.</summary>
    public const int BackFrom = 200_001;
    private const int Undone = 5, LastMove = 8;
    /// <summary>A lone last piece's moves before the game is drawn.</summary>
    public const int LastPieceMoves = 7;

    private static readonly H Chess = new()
    {
        Queens = H.QueenMove.Ferz, Elephants = H.ElephantMove.Leaper, Drawn = s => Pieces(s, 1) == 0 || Pieces(s, -1) == 0,
        // Leaving a beaten side two pieces gives all the time in the world to mate it; with one it needs only seven moves.
        Overpressed = (s, side) => Pieces(s, side) == 1 ? 700 : 0,
    };

    protected override H Game(Board board) => Chess;

    private static int Pieces(int[] s, int side) => s.Count(p => Math.Sign(p) == side && H.Kind(p) is not (H.King or H.Pawn));

    public override void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        // Each king stands just right of the middle, as its own player sees it.
        SetUp(board, [H.Rook, H.Knight, H.Elephant, H.Queen, H.King, H.Elephant, H.Knight, H.Rook],
                     [H.Rook, H.Knight, H.Elephant, H.King, H.Queen, H.Elephant, H.Knight, H.Rook], 1);
        SetNote(board, Player.X, 1);
        SetNote(board, Player.O, 1);
    }

    public bool InWerera(Board board) => Note(board, Player.X) > 0;

    /// <summary>
    /// Whether the board alone tells what may follow. In the werera a turn is several moves, and how often a side's
    /// last piece has moved, which draws the game, is only in the game's history.
    /// </summary>
    public bool CanLookAhead(Board board) => !InWerera(board) && Snapshot(board) is var s && Pieces(s, 1) != 1 && Pieces(s, -1) != 1;

    /// <summary>Nobody counts moves here: the kings' notes are the werera's.</summary>
    public override (int Count, int Limit)? Counting(Board board, Player side) => null;

    private bool MidTurn(Board board, Player player) => Note(board, player) % LastMove > 1;
    /// <summary>The moves a side has made in this turn of the werera.</summary>
    private int Made(Board board, Player player) => Note(board, player) % LastMove is var n && n is 0 or Undone ? 0 : n - 1;

    protected override string? Drawn(H game, int[] s) =>
        Pieces(s, 1) == 0 || Pieces(s, -1) == 0 ? "A side with only its king and pawns can't be mated" : null;

    protected override (GameResult Result, string Reason) Judge(Board board, int[] s, Player toMove) =>
        MidTurn(board, Opponent(toMove)) ? (GameResult.InProgress, "") : base.Judge(board, s, toMove);

    public override (GameResult Result, string Reason)? CheckHistory(IReadOnlyList<Board> positions, Player toMove)
    {
        if (positions.Count == 0 || !IsValidBoard(positions[^1])) return null;
        var board = positions[^1];
        if (InWerera(board))
        {
            var now = Judge(board, Snapshot(board), toMove);
            if (now.Result != GameResult.InProgress) return now;
            return positions.Count > 240 ? (GameResult.Draw, "Nobody took a piece in 120 moves each") : null;
        }
        if (base.CheckHistory(positions, toMove) is { } verdict) return verdict;
        // A side down to one piece may be mated only before that piece has moved seven times.
        foreach (var (who, name) in new[] { (Player.X, "White"), (Player.O, "Black") })
        {
            if (MovesOfLastPiece(positions, H.SideOf(who)) >= LastPieceMoves) return (GameResult.Draw, $"{name}'s last piece has moved seven times");
        }
        return null;
    }

    /// <summary>How often a side's last piece has moved since it was the last.</summary>
    private int MovesOfLastPiece(IReadOnlyList<Board> positions, int side)
    {
        int moves = 0;
        for (int i = positions.Count - 1; i > 0; i--)
        {
            var after = Snapshot(positions[i]);
            var before = Snapshot(positions[i - 1]);
            if (Pieces(after, side) != 1 || Pieces(before, side) != 1) break;
            int At(int[] s) => Array.FindIndex(s, p => Math.Sign(p) == side && H.Kind(p) is not (H.King or H.Pawn));
            if (At(after) != At(before)) moves++;
        }
        return moves;
    }

    protected override H.Story StorySoFar(Board board, Player toMove, IReadOnlyList<Board> positions)
    {
        var story = base.StorySoFar(board, toMove, positions);
        if (InWerera(board)) return story;
        var s = Snapshot(board);
        int me = H.SideOf(toMove), lone = Pieces(s, -me) == 1 ? -me : Pieces(s, me) == 1 ? me : 0;
        return lone == 0 ? story : story with { LoneSide = lone, LoneMoves = LastPieceMoves - MovesOfLastPiece(positions, lone) };
    }

    public override IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || player is not (Player.X or Player.O) || MidTurn(board, Opponent(player))) return [];
        var from = base.GetAvailableMoves(board, player);
        return MidTurn(board, player) ? from.Where(f => GetValidDestinations(board, f, player).Count > 0).ToList() : from;
    }

    public override IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board) || player is not (Player.X or Player.O) || MidTurn(board, Opponent(player))) return [];
        if (from == DoneFrom) return Made(board, player) > 0 ? [0] : [];
        if (from == BackFrom) return Note(board, player) >= LastMove ? [0] : [];
        var to = base.GetValidDestinations(board, from, player);
        return Made(board, player) > 0 ? to.Where(t => board[t] == Player.None).ToList() : to; // only a turn's first move may take
    }

    public override void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (from == DoneFrom && Made(board, player) > 0) { SetNote(board, player, 1); return; }
        if (from == BackFrom && Note(board, player) >= LastMove) { TakeBack(board, player); return; }
        bool crowns = Square(from) >= 0 && board.GetPiece(from) == PieceType.Pawn;
        base.ExecuteMove(board, from, to, player);
        if (MidTurn(board, player))
        {
            crowns &= board.GetPiece(to) != PieceType.Pawn;
            SetNote(board, player, Note(board, player) + LastMove * (1 + Square(from) * 64 + Square(to) + (crowns ? 4096 : 0)));
        }
        if (MidTurn(board, player) && GetAvailableMoves(board, player).Count == 0) SetNote(board, player, 1);
    }

    private void TakeBack(Board board, Player player)
    {
        int note = Note(board, player), move = note / LastMove - 1, made = note % LastMove - 1;
        int from = move % 4096 / 64, to = move % 64;
        int piece = move >= 4096 ? H.SideOf(player) * H.Pawn : Snapshot(board)[to];
        Put(board, to, 0);
        Put(board, from, piece);
        SetNote(board, player, made > 1 ? made : Undone);
    }

    protected override void Remember(Board board, int[] s, Player mover, bool capture, ref int mine, ref int theirs)
    {
        if (mine == 0) return;
        mine %= LastMove;
        if (mine == Undone) mine = 1;
        if (capture) (mine, theirs) = (0, 0);
        else if (++mine > WereraMoves) mine = 1;
    }

    public override int? ChooseAiMove(Board board, Player player, Difficulty difficulty, IReadOnlyList<Board> positions)
    {
        if (!IsValidBoard(board) || GetAvailableMoves(board, player).Count == 0) return null;
        if (Made(board, player) == 0) return base.ChooseAiMove(board, player, difficulty, positions);
        return Search(board, player, difficulty, positions, m => board[m.To] == Player.None) ?? (DoneFrom + 1) * 10000;
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player) =>
        !IsValidBoard(board) || Made(board, player) == 0 ? []
        : Note(board, player) < LastMove ? [new GameAction("Done moving", DoneFrom, 0)]
        : [new GameAction("Done moving", DoneFrom, 0), new GameAction("Take the last move back", BackFrom, 0)];

    protected override string KingWord => "negus";

    protected override string Letter(PieceType piece) => piece switch
    {
        PieceType.King => "K", PieceType.Queen => "F", PieceType.Elephant => "E", PieceType.Knight => "H", PieceType.Rook => "R", _ => "",
    };

    public override string? Describe(Board before, Board after, int from, int to, Player mover) =>
        from == DoneFrom ? "Done" : from == BackFrom ? "takes the move back" : base.Describe(before, after, from, to, mover);

    public override string? DescribePhase(Board board, Player toMove)
    {
        if (base.DescribePhase(board, toMove) is { } check) return check;
        if (!IsValidBoard(board) || toMove is not (Player.X or Player.O) || !InWerera(board)) return null;
        int left = WereraMoves - Made(board, toMove);
        return left == WereraMoves
            ? $"Werera, the opening rush: make up to {WereraMoves} moves this turn. Only the first may take a piece, and that ends the rush."
            : $"Werera: {left} more {(left == 1 ? "move" : "moves")} this turn, or press Done moving.";
    }
}
