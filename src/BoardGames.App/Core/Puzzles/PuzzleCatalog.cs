using BoardGames.App.Core.Models;
using BoardGames.App.Core.Tutorials;

namespace BoardGames.App.Core.Puzzles;

/// <summary>
/// The puzzles for each game, easiest first. Every puzzle is checked by <c>PuzzleTests</c>: the setup
/// must be legal and the key move must win in time against the computer's defence.
/// </summary>
public static class PuzzleCatalog
{
    private static TutorialMove P(int to) => new(-1, to);
    private static TutorialMove M(int from, int to) => new(from, to);

    // Chess squares: a8 = 0 … h1 = 63.
    private static int Sq(string s) => (8 - (s[1] - '0')) * 8 + (s[0] - 'a');
    private static TutorialMove C(string from, string to) => new(Sq(from), Sq(to));

    // Connect Four (7×7): the cell a disc dropped in a column lands on, given the discs already there.
    private static TutorialMove[] Drops(params int[] columns)
    {
        var heights = new int[7];
        return [.. columns.Select(c => P((6 - heights[c]++) * 7 + c))];
    }

    // Gomoku (15×15) points by row and column.
    private static int G(int row, int col) => row * 15 + col;

    private static readonly IReadOnlyList<Puzzle> All =
    [
        new("ttt-fork", GameType.TicTacToe, "Win in 2",
            "You are X. Win within two moves, whatever the computer does.",
            [P(0), P(4), P(8), P(2)], Player.X, 2, P(6),
            "Blocking at the bottom-left also opens two lines at once (up the left side and along the bottom). O can only block one of them: that's a fork."),

        new("c4-open-three", GameType.ConnectFour, "Win in 2",
            "You are red. Win within two moves, whatever the computer does.",
            Drops(2, 2, 3, 3), Player.X, 2, Drops(2, 2, 3, 3, 4)[^1],
            "Three in a row on the bottom with both ends empty: the computer can only block one end, and you drop into the other."),

        new("chess-scholar", GameType.Chess, "Mate in 1",
            "You are White. Checkmate in one move.",
            [C("e2", "e4"), C("e7", "e5"), C("f1", "c4"), C("b8", "c6"), C("d1", "h5"), C("g8", "f6")],
            Player.X, 1, C("h5", "f7"),
            "Queen takes f7, defended by the bishop on c4: the king can't take back and has no square to run to. This is Scholar's mate."),

        new("chess-king-walk", GameType.Chess, "Mate in 1",
            "You are White. Black's king wandered out early: checkmate in one move.",
            [C("e2", "e4"), C("e7", "e5"), C("d1", "h5"), C("e8", "e7")],
            Player.X, 1, C("h5", "e5"),
            "Queen takes e5 with check up the e-file, and the queen also covers d6, e6 and f6. The king's own pieces block every other square."),

        new("chess-fools-mate", GameType.Chess, "Mate in 1",
            "You are Black. White weakened their king: checkmate in one move.",
            [C("f2", "f3"), C("e7", "e5"), C("g2", "g4")],
            Player.O, 1, C("d8", "h4"),
            "Queen to h4: the diagonal to the king is open because the f- and g-pawns moved, and nothing can block or capture. The fastest mate in chess: Fool's mate."),

        new("gomoku-open-three", GameType.Gomoku, "Win in 2",
            "You are Black. Win within two moves, whatever the computer does.",
            [P(G(7, 7)), P(G(0, 0)), P(G(7, 6)), P(G(0, 14)), P(G(7, 5)), P(G(14, 0))],
            Player.X, 2, P(G(7, 8)),
            "Extend your open three to an open four: with both ends empty the computer can only block one, and five in a row follows."),
    ];

    /// <summary>The puzzles for <paramref name="game"/>, easiest first (empty if none).</summary>
    public static IReadOnlyList<Puzzle> For(GameType game) => [.. All.Where(p => p.Game == game)];

    /// <summary>Every puzzle, for tests and counts.</summary>
    public static IReadOnlyList<Puzzle> Everything => All;
}
