using BoardGames.App.Core.Models;
using BoardGames.App.Core.Tutorials;

namespace BoardGames.App.Core.Puzzles;

/// <summary>
/// The puzzles for each game, easiest first. Every puzzle is checked by <c>PuzzleTests</c>: the setup
/// must be legal and the key move must reach the goal in time against the computer's defence.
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

    // Go (9×9) points by name: columns A to J without I, rows from 1 at the bottom.
    private static int Pt(string name) => (9 - (name[1] - '0')) * 9 + "ABCDEFGHJ".IndexOf(name[0]);
    private static int[] Pts(string names) => [.. names.Split(' ').Select(Pt)];

    /// <summary>A Go position, by playing the stones in turn: as many black as white leaves Black to move.</summary>
    private static TutorialMove[] Stones(string black, string white) => [.. Pts(black).Zip(Pts(white), (b, w) => new[] { P(b), P(w) }).SelectMany(m => m)];

    /// <summary>The Go points in the bottom-left <paramref name="columns"/> × <paramref name="rows"/>.</summary>
    private static int[] Corner(int columns, int rows) => [.. Enumerable.Range(0, 81).Where(i => i % 9 < columns && 9 - i / 9 <= rows)];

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

        new("go-two-eyes", GameType.Go, "Make two eyes",
            "You are Black. White has shut in the ringed group: make it safe for good with one stone.",
            Stones("A2 B2 C2 D2 D1 G7", "A3 B3 C3 D3 E2 E1"),
            Player.X, 1, P(Pt("B1")),
            "B1 splits the space into two eyes, A1 and C1. White can never fill both, because a stone in either would have no liberties, so the group can't be captured. Anywhere else, White takes B1 and there is only room for one eye.") { Aim = PuzzleAim.MakeLife, Target = Pts("A2 B2 C2 D2 D1"), Region = Corner(5, 3) },

        new("go-snapback", GameType.Go, "Capture in 2",
            "You are Black. Capture the two ringed stones within two moves, whatever White does.",
            Stones("A3 B3 C2 D3 E3", "A2 B2 C1 E1 E2"),
            Player.X, 2, P(Pt("B1")),
            "Throw a stone in at B1. White can take it from A1, but that fills White's own last liberty: play B1 again and all three stones come off. If White plays elsewhere, A1 takes the two stones at once. This is a snapback.") { Aim = PuzzleAim.Capture, Target = Pts("A2 B2"), Region = Corner(6, 4) },

        new("go-second-eye", GameType.Go, "Live in 2",
            "You are Black. Make the ringed group safe for good within two moves, whatever White does.",
            Stones("A4 B4 B3 C3 C2 C1 G7 G3", "A5 B5 D4 D3 D2 D1 B2 B1"),
            Player.X, 2, P(Pt("A2")),
            "A2 makes one eye at A3 and leaves the two white stones with a single liberty, A1. White can't save them, so you take them there next and their space is your second eye. Going straight to A1 is a mistake: White answers at A2, takes that stone, and your group is left with one eye.")
            { Aim = PuzzleAim.MakeLife, Target = Pts("A4 B4 B3 C3 C2 C1"), Region = Corner(4, 5) },

        new("go-net", GameType.Go, "Capture in 3",
            "You are Black. Capture the ringed stone within three moves, whatever White does.",
            Stones("D4 D5 E6 F6", "E5 C4 D7 F8"),
            Player.X, 3, P(Pt("F4")),
            "Don't chase the stone: F4, diagonally in front of it, catches it in a net. If it runs to F5 you block at G5, and if it runs to E4 you block at E3. Every way out is a dead end. Playing next to the stone instead (E4 or F5) lets it run out the other way.") { Aim = PuzzleAim.Capture, Target = [Pt("E5")], Region = [.. Corner(8, 7).Except(Corner(2, 7)).Except(Corner(8, 1))] },

        new("reversi-x-square", GameType.Othello, "Corner in 2",
            "You move second. Take a corner within two moves, whatever the computer does.",
            Encoded(
            19, 18, 44, 20, 9),
            Player.O, 2, P(17),
            "b6 turns the disc on c6. Now the enemy disc on b7 is caught between your c6 and the empty corner, so a8 is yours next move, and no reply can stop it. This is why the square diagonally next to a corner is dangerous to take early.") { Aim = PuzzleAim.Occupy, Target = [0, 7, 56, 63] },

        new("reversi-long-diagonal", GameType.Othello, "Corner in 2",
            "You move first. Take a corner within two moves, whatever the computer does.",
            Encoded(
            19, 34, 45, 11, 42, 54, 3, 18),
            Player.X, 2, P(26),
            "c5 turns the disc on d5, at the far end of the long diagonal. The enemy discs on e4, f3 and g2 now lie in one line between your d5 and the empty corner h1, and no reply breaks that line.") { Aim = PuzzleAim.Occupy, Target = [0, 7, 56, 63] },

        new("reversi-last-squares", GameType.Othello, "Win the count",
            "You move first, with six squares left. Play the game out and finish with more discs.",
            Encoded(
            44, 45, 19, 52, 60, 18, 37, 29, 9, 43, 38, 10, 51, 8, 30, 59, 1, 11, 4, 61, 20, 23, 26, 21, 22, 12, 53, 33,
            46, 25, 42, 62, 24, 41, 17, 32, 49, 16, 50, 47, 39, 14, 3, 0, 58, 31, 15, 40, 34, 48, 63, 13, 6, 5),
            Player.X, 3, P(7),
            "h8 takes the corner, and leaves the computer just one move: c8. Take the next corner with h2, and again it has only one move, g2. Then b1 turns enough discs to win the count. Near the end, look for moves that leave the other side no choice.") { Aim = PuzzleAim.WinTheCount },

        new("shogi-gold-drop", GameType.Shogi, "Mate in 1",
            "You are Black, with a gold in hand. Checkmate in one move.",
            Encoded(
            1060093, 150025, 1090097, 400050, 840072, 170028, 940092, 410051, 1070094, 350045, 950106, 200040, 850073,
            130023, 810069, 410063, 860074, 510061, 750063, 460056, 910030, 2000010000, 190030, 730061, 180029, 1070094,
            290017, 620050, 300040, 1170061, 80019, 1140012, 160014, 620040, 2000010000, 200029),
            Player.X, 1, M(114, 28),
            "Drop the gold on 4b, right in front of the king. Your promoted knight on 3c guards it, so the king can't take it, and the gold covers 5a, 3a and 5b. White's own bishop fills 3b. A gold dropped at the king's head is the most common checkmate in shogi."),

        new("shogi-discovered-guard", GameType.Shogi, "Mate in 1",
            "You are White. Checkmate in one move.",
            Encoded(
            1060094, 250027, 1050105, 180028, 1040093, 410051, 1090097, 290017, 850073, 350045, 950095, 180028, 790067,
            400050, 870075, 130034, 940094, 380048, 980086, 310040, 800068, 170017, 830071, 150024, 950082, 160025,
            820070, 510061, 910078, 410052, 970097, 530082, 2000010000, 960084, 830081, 980093, 430053, 1030091, 820070,
            1070095, 70082, 940104),
            Player.O, 1, M(82, 94),
            "The gold steps from 5g to 4h, right in front of the king. Leaving 5g also opens the diagonal for your promoted bishop on 6f, which now guards the gold. The gold covers 5h and 3i, and Black's own rook and silver fill 5i and 3h."),

        new("shogi-back-rank", GameType.Shogi, "Mate in 2",
            "You are White, with a rook in hand. Checkmate in two moves, whatever Black does.",
            Encoded(
            850073, 170028, 860074, 150025, 1060093, 130023, 970095, 180029, 810069, 350045, 870075, 390049, 940094,
            240034, 1090097, 160027, 950084, 210031, 700058, 290017, 840072, 180028, 960093, 250023, 910060, 500060,
            940090, 280016, 1020080, 80038, 910096, 170026, 970095, 360046, 960092, 460056, 850095, 260035, 1050093,
            270025, 940105, 290016, 930094, 170015, 980086, 160027, 1040093, 420052, 830071, 610071, 1030091, 470057,
            950083, 360046, 760064, 240012, 590047, 370047, 960084, 410051, 940094, 390050, 820070, 510070, 1070095,
            720082, 2000010000, 840082, 710082, 2000010000, 1190058),
            Player.O, 2, M(8, 102),
            "Drop the rook on 7i, behind Black's pieces: check along the back rank. Your promoted bishop on 5g guards that corner of the board, and Black has nothing in hand to block with, so the silver must step back to 6i. The rook takes it with check again. The king has nowhere to go: the rook covers the back rank, the bishop covers 5h, and Black's own gold and silver fill 4h and 3h."),

        new("morris-shared-corner", GameType.NineMensMorris, "Take a man in 2",
            "You move second. Make a mill and take a man within two turns, whatever the computer does.",
            Encoded(
            30, 45, 31, 32, 0, 16, 18, 3, 12, 22, 26, 27, 23, 40, 38),
            Player.O, 2, P(48),
            "g1 is where two lines meet. With your men on d1 and g4 it threatens a mill along the bottom (a1) and another up the right side (g7). The computer can only block one, and you fill the other.") { Aim = PuzzleAim.Capture },

        new("morris-second-mill", GameType.NineMensMorris, "Win in 2",
            "You move first. Bring the computer down to two men within two turns, taking a man for each mill.",
            Encoded(
            38, 10, 36, 40, 8, 23, 22, 10, 30, 32, 16, 38, 31, 18, 17, 12, 26, 45, 48, 0, 330025, 460042, 370038,
            130010, 490027, 0, 430045, 390036, 10, 410038, 270040, 460048, 410026, 48, 390045, 320038, 460048, 230021,
            310031, 220022, 18, 320030, 17, 230021, 240022),
            Player.X, 2, M(26, 40),
            "Slide from f4 to f2: it completes b2, d2 and f2. Take the man on b4. Now you threaten two mills: back to f4, or a4 to b4 to join b2 and b6. The computer's three men can fly anywhere, but they can only block one, and the next man you take leaves two."),

        new("loa-jump-to-join", GameType.LinesOfAction, "Win in 1",
            "You move second. Join all your pieces into one group with one move.",
            Encoded(
            110016, 710060, 750054, 530076, 550064, 440059, 760055, 280047, 130021, 190054, 120029, 480067, 740046,
            770046, 790068, 460047, 170012, 620056, 780076, 260033, 130030, 350042, 150046, 610055, 160047, 340051,
            140037, 430050, 310054, 520047, 300030, 680037, 690052, 510046, 530068, 640039, 770067, 370066, 690058),
            Player.O, 1, M(37, 67),
            "There are three pieces on the diagonal through b5: your own on b5 and c4, and the enemy on e2. So b5 moves exactly three squares, over your own piece, and takes e2. That links your pieces on d2 and f3, and everything touches."),

        new("loa-bring-the-straggler", GameType.LinesOfAction, "Win in 2",
            "You move second. Join all your pieces into one group within two moves, whatever the computer does.",
            Encoded(
            790072, 190028, 130032, 530032, 120027, 260024, 280019, 460046, 110018, 440041, 160031, 620031, 750065,
            420077, 770046, 290012, 760055, 320028, 150038, 130021, 740028, 370038, 290064, 780069, 730073, 220031,
            560010, 390039, 140011, 350042, 110055, 330012, 120029, 130032, 470045, 710060, 460075, 430040, 190045,
            700065, 740037, 330064, 200021, 610057, 380064),
            Player.O, 2, M(24, 48),
            "Bring the stray piece in from g7: three pieces stand on its diagonal, so it moves three squares, over your own e5, to d4. Next, e5 can go three squares down the same diagonal and take b2, which joins your two halves. If the enemy piece leaves b2, step into the gap yourself from a3."),

        new("alquerque-give-and-take", GameType.Alquerque, "Win in 2",
            "You move first. Take the last enemy piece within two turns.",
            Encoded(
            270020, 150026, 330020, 190032, 210018, 140014, 320025, 330031, 310032, 70013, 190006, 70020, 150026,
            330020, 90014, 210008, 90006, 160014, 260020, 150026, 280025, 100008, 290027, 170028, 290026, 260027,
            110016, 220022, 170028, 290026, 340032, 90009, 330020, 100008, 250025, 90009, 260026, 100008, 70007, 90006,
            350027, 70007, 210019, 80008, 270025, 90014, 260024, 150015),
            Player.X, 2, M(19, 20),
            "Step to c3 and offer the piece. Captures are compulsory, so the enemy must jump it from d4 and land on b2, right next to your piece on a2, which jumps it. Giving one piece to choose where the enemy lands is the heart of the game."),

        new("alquerque-cornered", GameType.Alquerque, "Win in 3",
            "You move first. Take the last enemy piece within three turns.",
            Encoded(
            270020, 150026, 330020, 190032, 210018, 140020, 220019, 130013, 200020, 160025, 320019, 140025, 310020,
            330031, 230021, 320032, 340031, 170022, 290016, 110022, 230032, 330030, 190012, 310018, 130024, 70012,
            210019, 90015, 250018, 160027, 190006, 70008, 90010, 280032, 200018, 330031),
            Player.X, 3, M(34, 33),
            "The enemy piece has reached its far row, so it can only shuffle sideways. Step to d1. If it comes to c1, next to you, you jump it. If it backs into the corner on a1, follow to c1: it must come back to b1, and then you jump it."),

        new("konane-last-jump", GameType.Konane, "Win in 2",
            "You are Black. Leave White with no jump within two moves.",
            Encoded(
            79, 70, 780079, 610078, 600077, 670068, 500067, 530070, 800061, 510052, 480049, 570058, 780079, 310048,
            680069, 530070, 760077, 290030, 740075, 350052, 800061, 330034, 160051, 530070, 220057, 150050, 380039,
            650066, 580059, 550056, 600041, 110028, 460047, 410042, 260043, 430060, 280029, 610078, 780079, 570038,
            300047, 130010, 760057, 230058),
            Player.X, 2, M(57, 59),
            "White has two jumps left: a1 over a2, and e3 over d3. Jump d3 over e3 yourself, and the second one is gone for good. White must use up a1 over a2, you still have a jump in hand, and White has none."),

        new("konane-take-the-reply", GameType.Konane, "Win in 2",
            "You are White. Leave Black with no jump within two moves.",
            Encoded(
            79, 70, 780079, 610078, 800077, 430060, 500051, 770078, 600077, 530050, 780079, 350052, 420059, 670068,
            600077, 750076, 620059, 590060, 780075, 570074, 480049, 750076, 640065, 410058, 580061, 730074, 460063,
            470064, 620043, 310048, 240041, 250042, 380039, 230040, 280045, 170034, 300027, 410038, 440025, 150016,
            420043, 130014, 120047, 170052, 100011, 190020, 220019),
            Player.O, 2, M(48, 46),
            "Black is about to jump c4 over your d4, so get in first: jump d4 over c4 to b4. Now Black's only jump is a4 over b4, and after it nothing is left. You still have b2 over c2 in hand, so you make the last jump. Using up b2 first would let c4 jump, and leave you without one."),

        new("fox-shut-the-door", GameType.FoxAndGeese, "Trap the fox in 1",
            "You are the geese. Leave the fox no move.",
            Encoded(
            290021, 250023, 300028, 240016, 310029, 170010, 390030, 110017, 470038, 180010, 310022, 110009, 350026,
            100010, 270020, 110018, 320030, 190010, 230014, 110004, 460046, 50010, 470045, 110004, 310031, 50011,
            390030, 120010, 450038, 110016, 310022, 170017, 460046, 180016, 380030, 170017, 340034, 180010, 230023,
            110003, 220022, 40010, 330026, 110003, 240024, 40004, 270019, 50010, 400032, 110018, 250025, 190026, 330033,
            270027),
            Player.X, 1, M(33, 26),
            "Step from f3 to f4, the only empty point the fox could reach. It can't jump f4, because your goose on e4 stands right behind it, and there is no board beyond the geese on g5 and g3."),

        new("fox-back-up-the-wall", GameType.FoxAndGeese, "Trap the fox in 2",
            "You are the geese. Leave the fox no move within two turns, whatever it does.",
            Encoded(
            290021, 250018, 300028, 190010, 290022, 110002, 230014, 30003, 150015, 40010, 220014, 110016, 350027,
            170024, 340034, 250025, 310024, 260018, 330026, 190030, 310032, 330020, 400032, 210019, 390031, 200018,
            460038, 190024, 380030, 250025, 470039, 260018, 450037, 190010, 280026, 110018, 270027, 190010, 330033,
            110017, 340032, 180016, 280026, 170010, 270027, 110018, 320024, 190017, 390031, 180010, 400038, 110009,
            280026, 100016, 270018, 170017, 190019, 180018, 350026, 190020, 250018, 210019, 330033, 200020, 320032,
            210027, 330025, 280034, 390032, 350027, 160016, 280020, 170017, 210019, 310023, 200020, 340034, 210027,
            190019, 280020),
            Player.X, 2, M(17, 18),
            "Step from d5 to e5, behind the goose on f5, so the fox can't jump it. Its only move is down to g4. Then f5 steps across to g5 and the door is shut: the goose on f4 has e4 behind it, and g5 and g3 are at the edge."),

        new("fox-out-of-moves", GameType.FoxAndGeese, "Win in 2",
            "You are the fox. Leave the geese no move within two turns.",
            Encoded(
            350027, 250016, 280020, 170017, 340034, 180024, 210019, 250023, 200020, 240016, 350026, 170010, 210019,
            110018, 270020, 190017, 330026, 180018, 270025, 190024, 260026, 250016, 270027, 170015, 290021, 160014,
            220022, 150021, 230014, 220022, 300028, 230023, 290029, 240016, 150015, 170010, 160014, 110016, 390032,
            170009, 330033, 100016, 460038, 170017, 400032, 180018, 320024, 190026, 330031, 270034, 320032, 350026,
            200018, 270010, 310022, 110016, 390030, 170023, 230016, 240025, 260039, 340034, 400032, 170015, 330024,
            450038, 250017, 470045, 180010, 210019, 110018, 280020, 190010, 350027, 110018, 390031, 190011, 320024,
            120004, 200018, 50003, 300022, 40010, 160016, 110026, 460046, 270018, 150015, 190025, 210019, 260018,
            280020, 190025, 380038, 260023, 240021, 470045, 220014, 460046, 150022, 160014, 230010, 390039, 110002,
            310022, 30003, 150015, 40002, 230023, 30009, 400038, 100016, 390039, 170014, 240016, 150022, 170009, 230015,
            100010, 160014, 470038, 150022, 110004, 230016, 400032, 170010, 390031, 110018, 330033, 190024, 320032,
            250018, 340034, 190025, 330026, 260027, 200018, 280026, 190010, 270032, 110011, 330031, 350027, 320030,
            210019, 310022, 280020, 230030, 200018, 310037, 190017, 380038, 180010, 390032, 110009, 330031, 120010,
            320032, 110011, 330039, 120010, 400032, 110003, 330039, 100010, 400038, 110011, 390044, 120010, 450038,
            40002, 390031, 50003, 320032, 110011, 330031, 120004, 320024, 210019),
            Player.O, 2, M(24, 18),
            "Geese never move back, and three of them are packed along the top row, so only the goose on f5 can move. Step to e5, beside it: it can only go to g5. Then follow to f5, and it is stuck at the edge. When the geese can't move, the fox wins."),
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
