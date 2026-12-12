using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;

namespace BoardGames.App.Core.Tutorials;

/// <summary>
/// A short guided first game for every game. Scripted moves use the engine's cell indices;
/// <c>TutorialTests</c> plays every tutorial through the real rules to keep them legal.
/// </summary>
public static class TutorialCatalog
{
    private static TutorialStep Say(string text) => new(text);
    private static TutorialStep Play(string text, bool showMoves = true) => new(text, AnyMove: true, ShowMoves: showMoves);
    private static TutorialStep Do(string text, int from, int to, int? replyFrom = null, int? replyTo = null) =>
        new(text, Expect: new TutorialMove(from, to), Reply: replyTo is int r ? new TutorialMove(replyFrom ?? -1, r) : null);

    private const string Finish = "That's the basics. Press Finish to start a real game against the computer.";

    private static readonly Dictionary<GameType, Tutorial> Tutorials = new Tutorial[]
    {
        new(GameType.TicTacToe,
        [
            Say("Tic-Tac-Toe is played on a 3×3 grid. You are X; you and the computer take turns placing a mark."),
            Do("The centre is the strongest opening: it sits on four lines. Place your X in the middle.", -1, 4, -1, 0),
            Say("The computer took a corner. Make three in a row (across, down or diagonally) to win, and block the computer when it has two."),
            Play("Your turn: place an X on any free square."),
            Say("Keep going until someone makes a line, or the grid fills up for a draw. " + Finish),
        ]),
        new(GameType.Draughts,
        [
            Say("You play from the bottom of the board. Pieces move one square diagonally forward, on the dark squares only."),
            Do("Move your left-hand piece forward diagonally.", 40, 33, 17, 24),
            Say("When an enemy piece is diagonally in front of you with an empty square behind it, jump over it to capture it. Capturing is compulsory, and jumps can chain."),
            Play("Your move: the pieces you can move are highlighted."),
            Say("Reach the far row to be crowned king: kings move backwards too. Take or block every enemy piece to win. " + Finish),
        ]),
        new(GameType.TakeTheBrain,
        [
            Say("Each side has a Brain, Numskulls and Ninnies. Capture your opponent's Brain to win."),
            Say("Look at the arrows on the square a piece starts from: it may only move the way they point. Ninnies and the Brain step one square; Numskulls slide any distance in a straight line."),
            Play("Your move: choose a highlighted piece, then one of the squares it can reach."),
            Say("Land on an enemy piece to capture it. A Ninny that reaches one of the enemy Numskulls' starting squares becomes a Numskull again, once you have lost one. Guard your Brain, and hunt theirs. " + Finish),
        ]),
        new(GameType.ConnectFour,
        [
            Say("Drop discs into the columns: each falls to the lowest free slot."),
            Play("Drop a disc. The middle column gives you the most ways to make four."),
            Say("Line up four of your discs across, up or diagonally to win. Watch for the computer's threes and block them!"),
            Play("Your turn again."),
            Say(Finish),
        ]),
        new(GameType.Othello,
        [
            Say("Place a disc so that it traps a straight line of the computer's discs between it and one of yours. Every trapped disc flips to your colour."),
            Play("The highlighted squares are your legal moves. Pick one and watch the discs flip."),
            Say("If you have no legal move, your turn passes. Corners can never be flipped, so they are worth a lot."),
            Play("Your turn again."),
            Say("When the board is full (or nobody can move), whoever has more discs wins. " + Finish),
        ]),
        new(GameType.Chess,
        [
            Say("You play White and move first. Each kind of piece moves differently; capture by moving onto an enemy piece."),
            Do("Pawns move straight ahead and capture diagonally; on their first move they may advance two squares. Move your king's pawn from e2 to e4.", 52, 36, 12, 28),
            Do("Knights jump in an L shape, the only piece that can hop over others. Move your knight from g1 to f3, attacking Black's pawn.", 62, 45, 1, 18),
            Do("Bishops slide diagonally. Bring your bishop to c4, aiming at f7, the weak square next to Black's king.", 61, 34, 6, 21),
            Say("Rooks slide in straight lines, the queen moves like a rook or a bishop, and the king one square in any direction."),
            Play("Your move. Try castling: move your king two squares towards the rook on h1, and the rook jumps over to guard it."),
            Say("Put the enemy king in check with no escape (checkmate) to win. A pawn that reaches the far rank is promoted: you pick the piece. " + Finish),
        ]),
        new(GameType.Gomoku,
        [
            Say("Take turns placing stones on the intersections. Stones never move."),
            Play("Place a stone, somewhere near the middle is best.", showMoves: false),
            Say("Five in an unbroken row (across, down or diagonally) wins. Block the computer's open threes and fours before they grow!"),
            Play("Your turn again.", showMoves: false),
            Say(Finish),
        ]),
        new(GameType.Breakthrough,
        [
            Say("Your pieces move one square straight or diagonally forward, but capture only diagonally forward."),
            Play("Your move: pick a highlighted piece, then where it goes."),
            Say("Get any piece to the computer's back row, or capture all its pieces, to win. Pieces that guard each other diagonally are hard to break through."),
            Play("Your turn again."),
            Say(Finish),
        ]),
        new(GameType.Battleship,
        [
            Say("First you place your fleet on your own ocean, then you take turns firing at the computer's hidden fleet."),
            Play("Place your ships: click a square to place the next ship (click again to turn it), or press Random fleet."),
            Say("Now fire at the computer's ocean. A hit catches fire; a miss splashes."),
            Play("Fire a shot at the enemy ocean."),
            Say("Sink every enemy ship before yours are sunk. " + Finish),
        ]),
        new(GameType.CodeBreaker,
        [
            Say("The computer has hidden a code of four coloured pegs. You have ten guesses to crack it."),
            new("Click the four holes of the bottom row to pick colours (each click changes the colour), then press ✓ to submit your guess.",
                AnyMove: true, ShowMoves: true, Done: GuessSubmitted),
            Say("Each black peg means a right colour in the right place; each white peg, a right colour in the wrong place. Use them to narrow down the code."),
            new("Make your next guess.", AnyMove: true, ShowMoves: true, Done: GuessSubmitted),
            Say(Finish),
        ]),
        new(GameType.Mancala,
        [
            Say("Your pits are the near row and your store is on the right. Pick a pit: its seeds are sown one at a time anticlockwise, into your store too but never the computer's."),
            Play("Pick one of your pits. If your last seed lands in your store, you go again."),
            Say("If your last seed lands in an empty pit on your side, you capture it along with all the seeds in the pit opposite."),
            Play("Your turn again."),
            Say("When one side runs out of seeds the game ends, and the most seeds in a store wins. " + Finish),
        ]),
        new(GameType.NineMensMorris,
        [
            Say("First you and the computer take turns placing your nine men on the points of the board."),
            Play("Place a man on a free point."),
            Say("Three of your men in a line along the board's lines make a mill, and then you remove one of the computer's men."),
            Play("Place another man. Can you start building a mill?"),
            Say("Once all men are placed, slide them to neighbouring points. Leave the computer with two men, or with no move, to win. " + Finish),
        ]),
        new(GameType.Hex,
        [
            Say("Hex is played on a diamond of hexagons. You own two opposite edges; the computer owns the other two."),
            Play("Place a stone. The centre is strong.", showMoves: false),
            Say("Connect your two edges with an unbroken chain of stones to win. Someone always wins: Hex can't be drawn."),
            Play("Your turn again.", showMoves: false),
            Say(Finish),
        ]),
        new(GameType.DotsAndBoxes,
        [
            Say("Take turns drawing a line between two neighbouring dots."),
            Play("Draw a line."),
            Say("Draw the fourth side of a box to claim it, and then you must draw again. Try not to draw the third side of a box: it hands it to the computer."),
            Play("Your turn again."),
            Say("When every line is drawn, whoever has more boxes wins. " + Finish),
        ]),
        new(GameType.Hnefatafl,
        [
            Say("You lead the attackers around the edge and move first. The defenders guard their king in the centre."),
            Play("Every piece moves like a chess rook: any distance in a straight line, never through others. Make a move."),
            Say("Capture an enemy by trapping it between two of your pieces (or one of yours and the empty throne or a corner)."),
            Play("Your turn again."),
            Say("The defenders win if the king reaches a corner; you win by surrounding the king on all four sides. " + Finish),
        ]),
        new(GameType.Go,
        [
            Say("You play Black and go first. Take turns placing stones on the intersections; stones never move."),
            Play("Place a stone. The points near the corners and the star points are good starts.", showMoves: false),
            Say("A stone or connected group is captured when the computer fills every empty point next to it (its liberties)."),
            Play("Your turn again.", showMoves: false),
            Say("Surround empty areas to make territory. When nothing useful is left, both players pass; the bigger area wins (White gets 6.5 points of komi). " + Finish),
        ]),
        new(GameType.ChineseCheckers,
        [
            Say("Race all your marbles across the star into the point opposite."),
            Play("Step a marble to a neighbouring hole, or hop over one marble to the empty hole beyond it."),
            Say("Hops can chain: keep jumping in one turn to cross the board quickly."),
            Play("Your turn again."),
            Say("The first to fill the far point wins. " + Finish),
        ]),
        new(GameType.Backgammon,
        [
            Say("Race your checkers around the board and off it. You move towards your home board; the computer moves the other way."),
            Play("Roll the dice (click them), then move checkers by the numbers rolled: pick a checker, then a highlighted point."),
            Say("A single checker on a point is a blot: land on it to send it to the bar. Two or more checkers make a point the computer can't land on."),
            Play("Your turn again: roll, then move."),
            Say("When all your checkers are home, bear them off. The first to bear off all fifteen wins. " + Finish),
        ]),
        new(GameType.Shogi,
        [
            Say("You play Black (sente), at the bottom, and move first. The pieces point at the opponent: that's how you tell them apart."),
            Play("Open the bishop's diagonal: move the pawn in front of your bishop (7g) one square forward."),
            Say("When you capture a piece it goes to your stand beside the board. On a later turn you can drop it on any empty square as your own."),
            Play("Make your next move. Pieces that reach the far three ranks may promote: you'll be asked."),
            Say("Checkmate the enemy king to win. " + Finish),
        ]),
        new(GameType.LinesOfAction,
        [
            Say("You play Black, on the top and bottom rows. Your aim is to join all twelve of your pieces into one group, touching across sides or corners."),
            Play("A piece moves in a straight line exactly as many squares as there are pieces on that line. Pick a piece to see where it can go, then move it."),
            Say("You can jump your own pieces but not White's, and landing on a white piece captures it. Captures don't win by themselves: they can break up White's group."),
            Play("Bring another piece towards the middle."),
            Say("The first side whose pieces all join up wins. " + Finish),
        ]),
        new(GameType.Fanorona,
        [
            Say("Fanorona fills the board with 22 pieces each, leaving only the centre empty. You are White, and you move first."),
            Play("Capture by approach: move a piece into the centre, up to an enemy piece in line. That piece and the unbroken line behind it are taken."),
            Say("You can also capture by withdrawal: step straight away from an enemy piece next to you. Capturing is compulsory, and after the first turn a piece may keep capturing, changing direction each time."),
            Play("Make your next capture. If the piece can carry on, keep going or press Stop capturing."),
            Say("Take every enemy piece to win. " + Finish),
        ]),
        new(GameType.Konane,
        [
            Say("Kōnane starts with the board full: black and white stones alternate like a chessboard. You play Black, and Black opens."),
            Play("Lift one of your stones from the centre or a corner. The ringed stones are the ones you may lift."),
            Say("White lifts one of theirs next to the hole. From then on every move is a jump along a row or column, over an enemy stone into the empty point beyond."),
            Play("Make a jump. A stone can keep jumping in the same direction, and you choose where it stops."),
            Say("There's no passing: whoever can't jump on their turn loses, so try to keep jumps for yourself and leave your opponent none. " + Finish),
        ]),
        new(GameType.Alquerque,
        [
            Say("Alquerque is the ancestor of draughts. Twelve pieces each fill the board, all but the centre point. Pieces move along the lines."),
            Play("Move a piece into the empty centre. Pieces step forward, diagonally forward or sideways, never back."),
            Say("Capture by jumping an enemy piece next to yours, along a line, to the empty point beyond. If you can capture, you must, and the same piece keeps jumping while it can."),
            Play("Make your next move. If a capture is open, it's the only move you can make."),
            Say("Take every enemy piece, or leave them no move, to win. " + Finish),
        ]),
        new(GameType.HareAndHounds,
        [
            Say("You are the three hounds, on the left; the hare is on the right. Each turn, move one hound one step along a line."),
            Play("Hounds can go forward (right) or straight up or down, but never back. Move a hound."),
            Say("Keep the hounds level with each other. If the hare gets to the left of all three, it has escaped and wins."),
            Play("Move another hound."),
            Say("Corner the hare so it can't move and you win, but don't shuffle up and down for 10 moves in a row, or the hare wins. " + Finish),
        ]),
        new(GameType.AaduPuli,
        [
            Say("You are the goats: 15 of them against 3 tigers, which start at the top of the triangle. Pieces move along the lines, one step at a time."),
            Play("First, place your goats one at a time on any empty point. The base of the triangle is a safe start."),
            Say("A tiger takes a goat by jumping over it to the empty point beyond. Keep a goat behind every goat that faces a tiger."),
            Play("Place another goat."),
            Say("Once all 15 are down, goats move a step at a time. Block every tiger so none can move and you win. " + Finish),
        ]),
        new(GameType.BaghChal,
        [
            Say("You are the goats: 20 of them against 4 tigers, which start on the corners. Pieces move along the lines, one step at a time."),
            Play("First, place your goats one at a time on any empty point. Try an edge, away from the tigers."),
            Say("A tiger takes a goat by jumping over it to the empty point beyond. Never leave a goat with an empty point behind it on a tiger's line."),
            Play("Place another goat, keeping your goats together."),
            Say("Once all 20 are down, goats move a step at a time. Block every tiger so none can move and you win; if the tigers take 5 goats, they win. " + Finish),
        ]),
        new(GameType.FoxAndGeese,
        [
            Say("You are the geese: a flock of 13 against one fox. Pieces move a step along the lines to the next empty point."),
            Play("Geese move forwards or sideways, never backwards. Move a goose up the board."),
            Say("The fox moves any way, and takes a goose by jumping over it to the empty point beyond, like draughts. It must keep jumping while it can."),
            Play("Your turn: keep the flock together, so no goose has an empty point behind it."),
            Say("Trap the fox so it can't move and the geese win. If fewer than 4 geese are left, the fox wins. " + Finish),
        ]),
        new(GameType.Goose,
        [
            Say("Race round the spiral to square 63. The squares wind inwards from the bottom-left corner, and nobody makes any choices: the dice and the squares decide."),
            Play("Roll the two dice (press Roll or click your token on the start square). A first throw of 9 jumps ahead to square 26 or 53."),
            Say("Land on a goose and you fly on again by the same throw. The bridge (6) takes you to 12; the inn (19) costs a turn; the maze (42) sends you back to 30; death (58) sends you back to the start."),
            Say("Fall into the well (31) or the prison (52) and you wait until another player lands there and frees you."),
            Play("Your turn again: roll."),
            Say("You must land on 63 exactly: the rest of a throw that goes past it counts back. The first to reach 63 wins. " + Finish),
        ]),
        new(GameType.SnakesAndLadders,
        [
            Say("Race from the start to square 100. The squares wind up the board: left to right along the bottom, then back the other way, row by row."),
            Play("Roll the die (press Roll or click your token beside square 1) and your token moves that many squares."),
            Say("Land at the foot of a ladder to climb it. Land on a snake's head and you slide down to its tail."),
            Play("Your turn again: roll."),
            Say("You must land on 100 exactly; a roll that overshoots is lost. The first to reach 100 wins. " + Finish),
        ]),
        new(GameType.Ludo,
        [
            Say("Get your four tokens from your yard (bottom-left) round the board and up your coloured home column to the centre."),
            Play("Roll the die (press Roll or click the die). A 6 brings a token out onto your start square and earns another roll; then pick a token to move."),
            Say("Land on another player's token to send it back to their yard. Start squares and star squares are safe: nobody can be sent home from them."),
            Play("Your turn again: roll, then move."),
            Say("Tokens need the exact number to get home. The first with all four home wins. " + Finish),
        ]),
        new(GameType.Pachisi,
        [
            Say("Your four pieces start in the Charkoni, the big square in the middle. They go down the middle of your arm (the bottom one), anticlockwise right round the board, and back up to the centre."),
            Play("Throw the six cowries (press Throw or click them). Count the shells mouth up: 2 to 6 score that many, 1 up scores 10 and none up scores 25. Only a grace throw (6, 10 or 25) brings a piece out, and it earns another throw."),
            Say("Land on an opponent's piece to send it back to the Charkoni. The castle squares, marked with a cross, are safe."),
            Play("Your turn again: throw, then move."),
            Say("Any throw that reaches the Charkoni takes a piece home. The first with all four home wins; with four players, opposite players are partners and win together. " + Finish),
        ]),
        new(GameType.Ur,
        [
            Say("Race your seven pieces along the board and off the end. Yours start beside your fourth square (nearest you), go up your own side, down the shared middle row and back along your side to finish."),
            Play("Throw the four pyramid dice (press Throw or click them) and count the marked tips: 0 to 4. Then pick a piece to move that many squares, or start a new one."),
            Say("Land on an opponent in the middle row to send it back to its start. The five rosettes give you another throw, and nobody can be taken on the middle rosette."),
            Play("Your turn again: throw, then move."),
            Say("You can't land on your own piece, and a piece needs the exact throw to finish. The first with all seven off the board wins. " + Finish),
        ]),
        new(GameType.Senet,
        [
            Say("Race your five pieces along the 30 squares and off the board. The path snakes: along the far row, back along the middle row, then along the near row. Your pieces start on squares 1, 3, 5, 7 and 9."),
            Play("Throw the four sticks (press Throw sticks or click them) and count the white sides up; none up scores 5. Then move a piece that many squares. A 1, 4 or 5 throws again."),
            Say("Land on a lone opponent to swap places with it. Two of a side's pieces next to each other guard each other, and three in a row can't be passed. If no piece can move forward, one must move back."),
            Play("Your turn again: throw, then move."),
            Say("Every piece must stop on square 26, the House of Beauty. A 1 from there falls into the House of Water and washes back to square 15. The first to bear off all five pieces wins. " + Finish),
        ]),
        new(GameType.RainbowTrail,
        [
            Say("Race along the garden path of coloured stepping stones from the Start gate to the Rainbow's End."),
            Play("Draw a card (press Draw a card or click the pile). Your token hops to the next stone of that colour; a double card takes you to the second one."),
            Say("Landmark cards send you straight to the Old Bridge, the Windmill or the Treehouse, even if it is behind you. Stop on the Hollow Log or the Stepping Stones to take a shortcut."),
            Play("Your turn again: draw a card."),
            Say("When no stone of your colour is left ahead, you reach the Rainbow's End. The first one there wins. " + Finish),
        ]),
        new(GameType.Knockabout,
        [
            Say("Race your four tokens from your base (bottom-left) clockwise round the board, up your coloured home row and into the centre. Cards move you, not dice."),
            Play("Draw a card (press Draw a card or click the pile), then pick a token and where it goes. Only Launch (or Knock!) brings a token out of base."),
            Say("Land on another player's token to send it back to its base. Back Four moves backwards, Split Seven can be shared between two tokens, Trade Places swaps with an opponent's token, and Knock! jumps straight out onto one."),
            Play("Your turn again: draw, then move. If a card has no move, it is thrown away."),
            Say("You can't land on your own tokens, and you need the exact count to get home. The first with all four home wins. " + Finish),
        ]),
        new(GameType.Xiangqi,
        [
            Say("You play Red and move first. Pieces stand on the points where the lines cross. A river divides the board, and each general stays in its palace, the square marked with an X."),
            Do("The cannon moves like a chariot but captures by jumping over exactly one piece. The classic opening: move your cannon from h3 to the centre, e3, aiming at Black's central soldier.", 77, 74, 7, 26),
            Do("Horses move one point straight then one diagonally, but a piece right next to them blocks the way. Develop your horse from h1 to g3, which also guards the soldier on g4.", 97, 76, 8, 7),
            Say("Chariots move any distance along a line. Elephants move two points diagonally and never cross the river; advisors and the general stay in the palace. Soldiers step forward, and sideways once across the river."),
            Play("Your move."),
            Say("The two generals may never face each other on an open file. Checkmate wins, and so does leaving your opponent with no legal move. " + Finish),
        ]),
        new(GameType.Janggi,
        [
            Say("You play Cho and move first. There is no river, the palace diagonals count as lines, and soldiers may step forward or sideways from the start."),
            Do("Move the soldier on c4 one point to the left, to b4.", 62, 61, 34, 33),
            Do("A cannon must jump over exactly one piece every time it moves. Your soldier is now a screen: jump the cannon from b3 over it to b5.", 71, 51, 7, 26),
            Say("Horses go one straight and one diagonal; elephants one straight and two diagonal, and either is blocked by a piece in the way. Chariots slide along lines and palace diagonals."),
            Play("Your move. You may also press Pass instead of moving, unless you are in check."),
            Say("Checkmate wins. If the game stops otherwise, the pieces left are counted, with 1.5 points for Han, and the higher total wins. " + Finish),
        ]),
    }.ToDictionary(t => t.Game);

    /// <summary>The tutorial for <paramref name="game"/>, if there is one.</summary>
    public static Tutorial? For(GameType game) => Tutorials.GetValueOrDefault(game);

    private static bool GuessSubmitted(Services.Interfaces.IGameEngine engine, int movesAtStart) =>
        CodeBreakerRules.ReadHistory(engine.Board).Count > CodeBreakerRules.ReadHistory(engine.GetPositionAfter(movesAtStart).Board).Count;
}
