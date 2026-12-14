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

    /// <summary>
    /// Moves in the engine's history encoding ((from + 1) * 10000 + to). Most puzzles below were found
    /// by playing the computer against itself and searching each position for a single forced win, so
    /// their setups are whole games: easier to paste than to write as squares.
    /// </summary>
    private static TutorialMove[] Encoded(params int[] moves) => [.. moves.Select(m => new TutorialMove(m / 10000 - 1, m % 10000))];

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

        new("c4-fill-the-gap", GameType.ConnectFour, "Win in 2",
            "You move second. Win within two moves, whatever the computer does.",
            Encoded(
            45, 47, 44, 43, 42, 35, 46, 36, 48, 40, 28, 39, 33),
            Player.O, 2, M(-1, 38),
            "Your disc in column 4 leaves you two ways to make four on the second row: column 3 would join columns 1 to 4, and column 7 would join 4 to 7. Both are ready to drop into, and the computer can only block one."),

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

        new("chess-smothered", GameType.Chess, "Mate in 1",
            "You are White. Black's knight left the king boxed in: checkmate in one move.",
            [C("e2", "e4"), C("c7", "c6"), C("d2", "d4"), C("d7", "d5"), C("b1", "c3"), C("d5", "e4"), C("c3", "e4"),
             C("b8", "d7"), C("d1", "e2"), C("g8", "f6")],
            Player.X, 1, C("e4", "d6"),
            "The knight jumps to d6 with check. The king is boxed in by its own pieces, and the e7 pawn can't take the knight: it's pinned by your queen on e2. A smothered mate from the Caro-Kann opening."),

        new("chess-qh5-g6", GameType.Chess, "Mate in 2",
            "You are White. Checkmate in two moves, whatever Black does.",
            Encoded(
            500033, 160023, 540037, 90016, 530036, 70021, 620016, 110026, 380029, 220015, 490040, 140021),
            Player.X, 2, M(59, 31),
            "Queen to h5 checks along the diagonal. The king can't step to f7, which the queen also sees, so the only answer is to block with g6. Queen takes g6 checks again down the same diagonal: the knight on h7 doesn't reach g6, nothing else can block or take, and the king's own pieces fill its other squares."),

        new("chess-qxf7-ne6", GameType.Chess, "Mate in 2",
            "You are White. Checkmate in two moves, whatever Black does.",
            Encoded(
            500041, 160023, 580040, 150022, 630045, 100017, 510034, 110018, 460030, 120027, 550038, 60014,
            540045, 90016, 600050, 70021, 570057, 220038, 510036, 20011, 350027, 40010, 610059, 190027,
            580049, 10001, 370037, 150028),
            Player.X, 2, M(37, 13),
            "Queen takes f7 with check. The knight on g5 guards the queen, so the king can't take it, and its only square is d8. Then the knight jumps to e6: check, nothing can take it, and the king is boxed in by the queen and its own pieces."),

        new("gomoku-open-three", GameType.Gomoku, "Win in 2",
            "You are Black. Win within two moves, whatever the computer does.",
            [P(G(7, 7)), P(G(0, 0)), P(G(7, 6)), P(G(0, 14)), P(G(7, 5)), P(G(14, 0))],
            Player.X, 2, P(G(7, 8)),
            "Extend your open three to an open four: with both ends empty the computer can only block one, and five in a row follows."),

        new("draughts-shut-in", GameType.Draughts, "Win in 2",
            "You move first. Win within two moves: take the last piece or leave it no move.",
            Encoded(
            430035, 180026, 360017, 90026, 450035, 270044, 520037, 200028, 380019, 110028, 540044, 290037,
            450030, 240037, 470028, 220035, 500042, 360049, 570042, 130019, 430033, 150023, 560046, 200028,
            470037, 290046, 630055, 470053, 610046, 240030, 470039, 40010, 400021, 110019, 220012, 200026,
            340019, 20010, 200001, 60019, 560046, 200028, 20010, 290035, 590051, 360044, 520037, 80014),
            Player.X, 2, M(37, 30),
            "Step forward to g5. If the last enemy piece steps to f6 next to you, you jump it. If it steps to h6 instead, move up to f4: now it can't step onto g5 or jump it, so it has no move, and a side with no move loses."),

        new("draughts-last-man", GameType.Draughts, "Win in 2",
            "You move first. Win within two moves: take the last piece or leave it no move.",
            Encoded(
            430035, 180026, 360017, 110024, 410033, 250042, 520033, 200026, 340019, 130026, 450035, 270044,
            540035, 20010, 500040, 220028, 360021, 150028, 470037, 290046, 560037, 60012, 410033, 130019,
            340024, 110017, 250010, 40017, 630055, 180024, 610053, 250033, 540046, 340042, 380028, 200037,
            470028, 80014, 560046, 430049, 590040, 90017, 470039, 180024, 570049, 150021, 290014, 240030),
            Player.X, 2, M(39, 21),
            "Jump g5 to take it. The only enemy piece left must then step forward from a5 to b4, right in front of your piece on a3, which jumps it to win."),

        new("breakthrough-diagonal", GameType.Breakthrough, "Win in 2",
            "You move first. Reach the far row within two moves, whatever the computer does.",
            Encoded(
            510043, 120019, 600050, 130020, 520042, 110018, 540045, 210027, 500041, 140022, 550046, 60013,
            490040, 280035, 560047, 40011, 410032, 50012, 460036, 190026, 580048, 230030, 630055, 270033,
            430034, 200026, 640054, 140021, 510042, 150022, 370029, 90017, 300020, 30010),
            Player.X, 2, M(20, 11),
            "Take on d7. Pieces only capture diagonally forwards, so the only pieces that could take you back would have to stand on c8 or e8, and both are empty. Next move you step onto the far row."),

        new("breakthrough-straight", GameType.Breakthrough, "Win in 2",
            "You move second. Reach the far row within two moves, whatever the computer does.",
            Encoded(
            540046, 140022, 500041, 150023, 610053, 60014, 470039, 240030, 490040, 90016, 400030, 110017,
            510043, 150021, 580050, 10008, 570049, 230031, 420034, 220030, 500041, 30010, 520044, 120020,
            560047, 70013, 600051, 40011, 440035, 210027, 640055, 80014, 410032, 280034, 360028, 170025,
            530045, 100018, 290019, 20009, 420034, 100016, 460037, 170024, 450035, 160023, 550046, 310039,
            380028, 90016, 200010, 110001, 630054, 150022, 350027, 400046, 480038, 240030, 590049, 20008,
            550047, 320038, 620052, 190026, 280020, 120020, 510042, 390047, 290019, 260032, 560046, 270035,
            430033, 140021, 200012, 130003, 520042, 210029, 340024, 480054, 550061, 40010, 530045, 180026,
            540044, 110017, 250017, 360043, 450037, 50012, 180008, 90000, 620054, 230031, 470038, 130019,
            390029, 310037, 500041, 320038, 460038, 170025, 390030, 200028, 550047, 290036, 430034, 260033,
            420032, 370044, 480039, 220028, 300022, 450052, 530059),
            Player.O, 2, M(43, 51),
            "Step straight to d2. The piece on d1 is right in front of you, but pieces only capture diagonally, so it can't touch you, and nothing else is near. Next move you step diagonally onto c1 or e1. Going to c2 or e2 instead would let d1 take you."),

        new("hex-bridge-to-the-edge", GameType.Hex, "Win in 2",
            "You move first. Connect your two edges within two moves, whatever the computer does.",
            Encoded(
            60, 0, 6, 7, 17, 21, 28, 19, 39, 30, 50, 69, 32, 117, 43, 20, 71, 61, 82, 40, 93, 120, 113, 103),
            Player.X, 2, M(-1, 104),
            "Your chain already runs down to f3. A stone on f2 touches two empty cells on your edge row, so the computer can only block one of them, and you play the other to complete the chain."),

        new("hnefatafl-corner-run", GameType.Hnefatafl, "Win in 2",
            "You defend the king. Get the king to a corner within two moves, whatever the attackers do.",
            Encoded(
            880083, 510017, 80018, 630084, 40002, 500051, 70039, 490047, 30068, 730074, 60008, 520050, 50003,
            480045, 340034, 590047, 40036, 600058, 350001, 610059, 370037, 710103, 650075, 600092, 1050093),
            Player.O, 2, M(92, 88),
            "The king slides along the third row to a3, at the edge. From there it can run down to the a1 corner, and no attacker can reach a2 or a1 in time to stop it."),

        new("xiangqi-advisor", GameType.Xiangqi, "Checkmate in 2",
            "You play Red. Checkmate in two moves, whatever Black does.",
            Encoded(
            780087, 280022, 880086, 230062, 670056, 80028, 720077, 330042, 960084, 220061, 910080, 620064,
            970074, 10020, 980085, 650044, 810081, 90018, 820001, 190017, 870096, 60014, 570046, 370046,
            990078, 30024, 20031, 180037, 970097, 380036, 780027, 150025, 790075, 630082, 920072, 430052,
            320061, 530062, 620031, 630072, 320051, 390048, 280087, 370026, 520055, 260014, 980096, 290036,
            880057, 210023, 970097, 450040, 580007, 150005),
            Player.X, 2, M(55, 5),
            "The rook takes the advisor on f10 with check, and the general's only move is up to e9. The rook follows to f9 with check again: your other rook guards it from f3, up the open f-file, so the general can't take it and has nowhere left to go."),
    ];

    /// <summary>The puzzles for <paramref name="game"/>, easiest first (empty if none).</summary>
    public static IReadOnlyList<Puzzle> For(GameType game) => [.. All.Where(p => p.Game == game)];

    /// <summary>Every puzzle, for tests and counts.</summary>
    public static IReadOnlyList<Puzzle> Everything => All;

    /// <summary>
    /// The puzzles in daily order: shuffled by a fixed hash of their ids, so neighbouring days are
    /// usually different games, and the order is the same on every server and every run.
    /// </summary>
    private static readonly Lazy<IReadOnlyList<Puzzle>> DailyOrder = new(() => [.. All.OrderBy(p => StableHash(p.Id)).ThenBy(p => p.Id, StringComparer.Ordinal)]);

    /// <summary>Today's puzzle: the same for everyone on <paramref name="day"/>, cycling through them all.</summary>
    public static Puzzle Daily(DateOnly day)
    {
        var order = DailyOrder.Value;
        return order[day.DayNumber % order.Count];
    }

    /// <summary>FNV-1a: unlike <see cref="string.GetHashCode()"/>, the same in every process.</summary>
    private static uint StableHash(string s)
    {
        uint h = 2166136261;
        foreach (char c in s) { h ^= c; h *= 16777619; }
        return h;
    }
}
