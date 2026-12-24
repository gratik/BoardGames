using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Cards;

namespace BoardGames.App.Core.Models;

/// <summary>
/// Everything the app needs to know about a game besides its rules: the player-facing name, the
/// rules class, the board it is played on and what each side is called.
/// </summary>
/// <param name="Type">The game.</param>
/// <param name="Name">Player-facing name (header, help, tab title).</param>
/// <param name="RulesType">The <see cref="Interfaces.IGameRules"/> class, registered in DI from this catalog.</param>
/// <param name="BoardSize">Board width/height in cells.</param>
/// <param name="Depth">Layers; above 1 the board is always layered (Battleship's two oceans).</param>
/// <param name="WinLength">Line length to win, when the rules use one; defaults to <paramref name="BoardSize"/>.</param>
/// <param name="Adjustable">The player may change the board size and switch to 3D (Tic-Tac-Toe).</param>
/// <param name="FirstSide">"Play as" label for X, who moves first.</param>
/// <param name="SecondSide">"Play as" label for O.</param>
/// <param name="Icon">A symbol for the game picker.</param>
/// <param name="Tagline">One line saying what the game is about.</param>
/// <param name="ShowsCaptures">Pieces only ever leave the board by capture, so the status bar shows what each side has taken.</param>
/// <param name="PlayerCounts">How many players the game can be played by; null means two only.</param>
/// <param name="Variants">Rules the player can choose between (the first is the default); null means one set of rules.</param>
/// <param name="NamedByColour">The sides are told apart only by the players' colours (Backgammon's checkers), so two players at one screen are called by their colour ("Blue", "Red") while those are the default colours.</param>
/// <param name="Solo">Played alone (patience): only X ever moves, the computer can play it for you but never against you, and it isn't played online.</param>
public sealed record GameDescriptor(
    GameType Type,
    string Name,
    Type RulesType,
    int BoardSize,
    int Depth = 1,
    int? WinLength = null,
    bool Adjustable = false,
    string FirstSide = "Play first",
    string SecondSide = "Play second",
    string Icon = "🎲",
    string Tagline = "",
    bool ShowsCaptures = false,
    IReadOnlyList<int>? PlayerCounts = null,
    IReadOnlyList<GameVariant>? Variants = null,
    bool Solo = false,
    bool NamedByColour = false)
{
    /// <summary>The player counts on offer (just 2 for most games).</summary>
    public IReadOnlyList<int> SupportedPlayerCounts => PlayerCounts ?? [2];

    /// <summary>How many play when nothing else is chosen: two if the game allows it, else the fewest it allows (Hearts: four).</summary>
    public int DefaultPlayers => SupportedPlayerCounts.Contains(2) ? 2 : SupportedPlayerCounts.Min();

    /// <summary>Whether the game can be played in an online room, which seats two: not patience, and not a game for more.</summary>
    public bool Online => !Solo; // rooms seat two to six, with computers in any seats left empty

    /// <summary>The board size for rules variant <paramref name="variant"/>.</summary>
    public int BoardSizeFor(int variant) =>
        Variants is { } v && variant >= 0 && variant < v.Count ? v[variant].BoardSize : BoardSize;
}

/// <summary>One set of rules for a game that offers several (Draughts: English, International…).</summary>
/// <param name="Name">What the rules choice calls it.</param>
/// <param name="BoardSize">The board it is played on.</param>
public sealed record GameVariant(string Name, int BoardSize);

/// <summary>
/// The game registry: one entry per game, in menu order. The header's game list, the help
/// dialog, the "play as" labels, the board set-up and DI registration all come from here.
/// </summary>
public static class GameCatalog
{
    public static IReadOnlyList<GameDescriptor> All { get; } =
    [
        new(GameType.TicTacToe, "Tic-Tac-Toe", typeof(TicTacToeRules), 3, Adjustable: true,
            Icon: "⭕", Tagline: "Three in a row, on flat or stacked 3D boards"),
        new(GameType.UltimateTicTacToe, "Ultimate Tic-Tac-Toe", typeof(UltimateTicTacToeRules), UltimateTicTacToeRules.Size,
            FirstSide: "X (plays first)", SecondSide: "O",
            Icon: "#️⃣", Tagline: "Nine games of noughts and crosses in one: where you play sends your opponent to that board"),
        new(GameType.Draughts, "Draughts / Checkers", typeof(DraughtsRules), 8,
            Icon: "⛀", Tagline: "Jump and crown your way across the board: English, International, Brazilian, Russian or Pool rules", ShowsCaptures: true,
            Variants: DraughtsVariant.All.Select(v => new GameVariant(v.Name, v.Size)).ToList()),
        new(GameType.TakeTheBrain, "Take the Brain", typeof(TakeTheBrainRules), 8,
            Icon: "🧠", Tagline: "Capture the opponent's Brain", ShowsCaptures: true),
        new(GameType.ConnectFour, "Connect Four", typeof(ConnectFourRules), 7, WinLength: 4,
            Icon: "🔴", Tagline: "Drop discs, line up four"),
        new(GameType.Othello, "Reversi", typeof(OthelloRules), 8,
            Icon: "⚫", Tagline: "Outflank and flip to own the board"),
        new(GameType.Chess, "Chess", typeof(ChessRules), 8, FirstSide: "Play White", SecondSide: "Play Black",
            Icon: "♞", Tagline: "The classic game of kings", ShowsCaptures: true),
        new(GameType.Gomoku, "Gomoku", typeof(GomokuRules), GomokuRules.Size,
            Icon: "⚪", Tagline: "Five in a row on a big board, with or without capturing pairs",
            Variants: GomokuRules.Variants.Select(v => new GameVariant(v, GomokuRules.Size)).ToList()),
        new(GameType.Breakthrough, "Breakthrough", typeof(BreakthroughRules), 8,
            Icon: "♟", Tagline: "Race a pawn to the far side", ShowsCaptures: true),
        new(GameType.Battleship, "Battleship", typeof(BattleshipRules), BattleshipRules.Dimension, Depth: 2,
            Icon: "🚢", Tagline: "Hunt down the hidden fleet"),
        new(GameType.CodeBreaker, "Code Breaker", typeof(CodeBreakerRules), CodeBreakerRules.RowSize, FirstSide: "Crack the code", SecondSide: "Set the code",
            Icon: "🔐", Tagline: "Crack the secret colour code"),
        new(GameType.Mancala, "Mancala", typeof(MancalaRules), MancalaRules.BoardDimension,
            Icon: "🫘", Tagline: "Sow seeds and bank the most: Kalah, Oware, Congkak, Songo or Ohvalhu",
            Variants: MancalaRules.Variants.Select(v => new GameVariant(v.Name, v.BoardSize)).ToList()),
        new(GameType.ToguzKorgool, "Toguz Korgool", typeof(ToguzKorgoolRules), ToguzKorgoolRules.BoardDimension,
            Icon: "🪨", Tagline: "Nine pits, nine stones, and a tuzdyk that banks for you"),
        new(GameType.NineMensMorris, "Nine Men's Morris", typeof(NineMensMorrisRules), NineMensMorrisRules.BoardDimension,
            Icon: "⬡", Tagline: "Form mills to take your rival's men"),
        new(GameType.Morabaraba, "Morabaraba", typeof(MorabarabaRules), NineMensMorrisRules.BoardDimension,
            FirstSide: "Dark cows (moves first)", SecondSide: "Light cows",
            Icon: "🐄", Tagline: "Southern Africa's morris game, a sport in South Africa: twelve cows each and diagonal lines, so mills come thick and fast"),
        new(GameType.Chamgonu, "Chamgonu", typeof(ChamgonuRules), NineMensMorrisRules.BoardDimension,
            FirstSide: "Black (moves first)", SecondSide: "White",
            Icon: "🎎", Tagline: "Korea's morris: twelve pieces each on the board with diagonals, and a point you take from is marked and closed while placing"),
        new(GameType.Hex, "Hex", typeof(HexRules), HexRules.DefaultSize,
            Icon: "⬢", Tagline: "Connect your two edges first"),
        new(GameType.DotsAndBoxes, "Dots and Boxes", typeof(DotsAndBoxesRules), DotsAndBoxesRules.BoardDimension,
            Icon: "▦", Tagline: "Close boxes, take another turn"),
        new(GameType.Hnefatafl, "Hnefatafl", typeof(HnefataflRules), HnefataflRules.Size, FirstSide: "Attack (move first)", SecondSide: "Defend the king",
            Icon: "🛡", Tagline: "Viking chess: escort or capture the king, on 11×11, as Tablut on 9×9 or as Ireland's Brandubh on 7×7", ShowsCaptures: true,
            Variants: [new("Hnefatafl 11×11", HnefataflRules.Size), new("Tablut 9×9", HnefataflRules.TablutSize), new("Brandubh 7×7", HnefataflRules.BrandubhSize)]),
        new(GameType.Go, "Go", typeof(GoRules), GoRules.Size,
            Icon: "◐", Tagline: "Surround territory, capture stones, on 9×9, 13×13 or 19×19",
            Variants: GoRules.Sizes.Select(n => new GameVariant($"{n}×{n}", n)).ToList()),
        new(GameType.ChineseCheckers, "Chinese Checkers", typeof(ChineseCheckersRules), ChineseCheckersRules.GridSize,
            Icon: "✳", Tagline: "Hop your marbles across the star, for 2 to 6 players",
            PlayerCounts: ChineseCheckersRules.PlayerCounts),
        new(GameType.Backgammon, "Backgammon", typeof(BackgammonRules), BackgammonRules.BoardDimension,
            Icon: "🎲", Tagline: "Race your checkers home with the dice, in a single game or a match with the doubling cube, or play Nard, Plakoto or Fevga", NamedByColour: true,
            Variants: BackgammonRules.Variants.Select(v => new GameVariant(v, BackgammonRules.BoardDimension)).ToList()),
        new(GameType.SnakesAndLadders, "Snakes and Ladders", typeof(SnakesAndLaddersRules), SnakesAndLaddersRules.BoardDimension,
            FirstSide: "Roll first", SecondSide: "Roll second",
            Icon: "🐍", Tagline: "Climb the ladders, dodge the snakes, for 2 to 6 players",
            PlayerCounts: SnakesAndLaddersRules.PlayerCounts),
        new(GameType.Ludo, "Ludo", typeof(LudoRules), LudoRules.BoardDimension,
            FirstSide: "Roll first", SecondSide: "Roll second",
            Icon: "🎯", Tagline: "Roll a six, race your tokens home, for 2 to 4 players",
            PlayerCounts: LudoRules.PlayerCounts),
        new(GameType.Pachisi, "Pachisi", typeof(PachisiRules), PachisiRules.BoardDimension,
            FirstSide: "Throw first", SecondSide: "Throw second",
            Icon: "🐚", Tagline: "India's royal race game: throw the cowries, or roll two dice the Western way",
            PlayerCounts: PachisiRules.PlayerCounts,
            Variants: PachisiRules.Variants.Select(v => new GameVariant(v, PachisiRules.BoardDimension)).ToList()),
        new(GameType.RainbowTrail, "Rainbow Trail", typeof(RainbowTrailRules), RainbowTrailRules.BoardDimension,
            FirstSide: "Draw first", SecondSide: "Draw second",
            Icon: "🌈", Tagline: "Draw a colour, hop along the garden path, for 2 to 4 players",
            PlayerCounts: RainbowTrailRules.PlayerCounts),
        new(GameType.Knockabout, "Knockabout", typeof(KnockaboutRules), KnockaboutRules.BoardDimension,
            FirstSide: "Draw first", SecondSide: "Draw second",
            Icon: "💥", Tagline: "Race round with cards: go back, split, trade places, knock them home, 2 to 4 players",
            PlayerCounts: KnockaboutRules.PlayerCounts),
        new(GameType.Xiangqi, "Xiangqi (Chinese Chess)", typeof(XiangqiRules), PalaceChessRules.Size,
            FirstSide: "Play Red (first)", SecondSide: "Play Black",
            Icon: "帥", Tagline: "Chinese chess across the river: cannons, horses and a general in his palace", ShowsCaptures: true),
        new(GameType.Janggi, "Janggi (Korean Chess)", typeof(JanggiRules), PalaceChessRules.Size,
            FirstSide: "Play Cho (first)", SecondSide: "Play Han",
            Icon: "楚", Tagline: "Korean chess: no river, palace diagonals, and cannons that must jump", ShowsCaptures: true,
            Variants: JanggiRules.Setups.Select(v => new GameVariant(v.Name, PalaceChessRules.Size)).ToList()),
        new(GameType.Ur, "Royal Game of Ur", typeof(UrRules), UrRules.BoardDimension,
            FirstSide: "Throw first", SecondSide: "Throw second",
            Icon: "🏺", Tagline: "The oldest race game we know: four-sided dice, rosettes and a 4,500-year-old board"),
        new(GameType.Senet, "Senet", typeof(SenetRules), SenetRules.BoardDimension,
            FirstSide: "Throw first", SecondSide: "Throw second",
            Icon: "𓋹", Tagline: "Ancient Egypt's game of passing: throwing sticks, swaps and the House of Water"),
        new(GameType.Goose, "Game of Goose", typeof(GooseRules), GooseRules.BoardDimension,
            FirstSide: "Roll first", SecondSide: "Roll second",
            Icon: "🪿", Tagline: "Spiral to square 63: geese fly you on, the inn, the well, the maze and death hold you back, for 2 to 6 players",
            PlayerCounts: GooseRules.PlayerCounts),
        new(GameType.FoxAndGeese, "Fox and Geese", typeof(FoxAndGeeseRules), FoxAndGeeseRules.Size,
            FirstSide: "Geese (move first)", SecondSide: "Fox",
            Icon: "🦊", Tagline: "A hunt on the cross-shaped board: one fox jumps to take geese, the flock tries to trap it", ShowsCaptures: true,
            Variants: FoxAndGeeseRules.Variants.Select(v => new GameVariant(v, FoxAndGeeseRules.Size)).ToList()),
        new(GameType.BaghChal, "Bagh Chal", typeof(BaghChalRules), BaghChalRules.BoardDimension,
            FirstSide: "Goats (move first)", SecondSide: "Tigers",
            Icon: "🐅", Tagline: "Nepal's tigers and goats: 20 goats try to pen in 4 tigers before they take 5"),
        new(GameType.AaduPuli, "Aadu Puli Aattam", typeof(AaduPuliRules), AaduPuliRules.BoardDimension,
            FirstSide: "Goats (move first)", SecondSide: "Tigers",
            Icon: "🐐", Tagline: "South India's goats and tigers: 15 goats against 3 tigers on the triangle board",
            Variants: AaduPuliRules.Variants.Select(v => new GameVariant(v, AaduPuliRules.BoardDimension)).ToList()),
        new(GameType.HareAndHounds, "Hare and Hounds", typeof(HareAndHoundsRules), HareAndHoundsRules.Size,
            FirstSide: "Hounds (move first)", SecondSide: "Hare",
            Icon: "🐇", Tagline: "Three hounds that can't turn back try to corner one quick hare on an 11-point board"),
        new(GameType.Alquerque, "Alquerque", typeof(AlquerqueRules), AlquerqueRules.BoardDimension,
            Icon: "🟤", Tagline: "The ancestor of draughts: 12 pieces each, compulsory jumps and chained captures", ShowsCaptures: true),
        new(GameType.Konane, "Kōnane", typeof(KonaneRules), KonaneRules.GridSize(8),
            FirstSide: "Black (moves first)", SecondSide: "White",
            Icon: "🌋", Tagline: "Hawaiian checkers: every move is a jump on a board that starts full, and the last to move wins",
            Variants: KonaneRules.Sizes.Select(s => new GameVariant(s.Name, KonaneRules.GridSize(s.Points))).ToList()),
        new(GameType.Fanorona, "Fanorona", typeof(FanoronaRules), FanoronaRules.Size,
            FirstSide: "White (moves first)", SecondSide: "Black",
            Icon: "🌳", Tagline: "Madagascar's game: capture by approach or withdrawal, in chains that never repeat a direction", ShowsCaptures: true),
        new(GameType.LinesOfAction, "Lines of Action", typeof(LinesOfActionRules), LinesOfActionRules.Size,
            FirstSide: "Black (moves first)", SecondSide: "White",
            Icon: "🔗", Tagline: "Move as far as the line is full, jump your own pieces, and join them all into one group", ShowsCaptures: true),
        new(GameType.Shogi, "Shogi", typeof(ShogiRules), ShogiRules.Size,
            FirstSide: "Black (sente, moves first)", SecondSide: "White (gote)",
            Icon: "☗", Tagline: "Japanese chess: captured pieces change sides and drop back in"),
        new(GameType.Bao, "Bao", typeof(BaoRules), BaoRules.Size,
            FirstSide: "South (moves first)", SecondSide: "North",
            Icon: "🌰", Tagline: "Zanzibar's mancala on four rows: seed in, capture across, sow on in relays"),
        new(GameType.Omweso, "Omweso", typeof(OmwesoRules), OmwesoRules.Size,
            FirstSide: "South (moves first)", SecondSide: "North",
            Icon: "🌰", Tagline: "Uganda's four-row sowing game and its cousins from Rwanda to Mozambique: relay round your side and capture across",
            Variants: OmwesoRules.Variants.Select((v, i) => new GameVariant(v, OmwesoRules.Games[i].GridSize)).ToList()),
        new(GameType.Patolli, "Patolli", typeof(PatolliRules), PatolliRules.Size,
            FirstSide: "Blue (throws first)", SecondSide: "Red",
            Icon: "🫘", Tagline: "The Aztec race round a cross of 52 squares, thrown with five beans",
            Variants: [new GameVariant(PatolliRules.Variants[0], PatolliRules.Size), new GameVariant(PatolliRules.Variants[1], PatolliRules.Size)]),
        new(GameType.Puluc, "Puluc", typeof(PulucRules), PulucRules.Size,
            FirstSide: "Blue (throws first)", SecondSide: "Red",
            Icon: "🌽", Tagline: "The Maya war game: thrown corn kernels, a row of nine, and stacks of prisoners"),
        new(GameType.Surakarta, "Surakarta", typeof(SurakartaRules), SurakartaRules.Size,
            FirstSide: "White (moves first)", SecondSide: "Black",
            Icon: "➰", Tagline: "Java's game of loops: capture by riding the circuits round the corners of the board", ShowsCaptures: true),
        new(GameType.Amazons, "Game of the Amazons", typeof(AmazonsRules), AmazonsRules.Size,
            FirstSide: "White (moves first)", SecondSide: "Black",
            Icon: "🏹", Tagline: "Move a queen, then fire an arrow that blocks a square for good: the last player able to move wins"),
        new(GameType.MuTorere, "Mū Tōrere", typeof(MuTorereRules), MuTorereRules.Size,
            FirstSide: "White (moves first)", SecondSide: "Black",
            Icon: "✴️", Tagline: "The Māori game of the eight-pointed star: four pieces each, one gap, and whoever can't move loses"),
        new(GameType.HasamiShogi, "Hasami Shogi", typeof(HasamiShogiRules), HasamiShogiRules.Size,
            FirstSide: "Black (moves first)", SecondSide: "White", ShowsCaptures: true,
            Icon: "🥪", Tagline: "Sandwich shogi: nine pawns each slide like rooks and capture by trapping enemies between two of their own"),
        new(GameType.MakYek, "Mak-yek", typeof(MakYekRules), MakYekRules.Size,
            FirstSide: "White (moves first)", SecondSide: "Black", ShowsCaptures: true,
            Icon: "🐚", Tagline: "Thailand's sixteen-a-side: slide like rooks, flank one enemy, or step in between two"),
        new(GameType.Kolowis, "Kolowis Awithlaknannai", typeof(KolowisRules), KolowisRules.BoardDimension, ShowsCaptures: true,
            Icon: "🐍", Tagline: "The Zuni 'fighting serpents': 23 pieces each jump their way along a strip of triangles"),
        new(GameType.Yote, "Yoté", typeof(YoteRules), YoteRules.Size,
            FirstSide: "Pebbles (move first)", SecondSide: "Sticks",
            Icon: "🪨", Tagline: "West Africa's fast, fierce game: place or move, jump to capture, and every capture costs two pieces"),
        new(GameType.Dominoes, "Dominoes", typeof(DominoesRules), DominoesRules.Size,
            FirstSide: "Shuffle and deal", SecondSide: "Second seat",
            Icon: "🁣", Tagline: "The draw game with a double-six set: match the ends, draw when you can't, and be first to empty your hand",
            PlayerCounts: DominoesRules.PlayerCounts),
        new(GameType.CrazyEights, "Crazy Eights", typeof(CrazyEightsRules), CrazyEightsRules.Size,
            FirstSide: "Shuffle and deal", SecondSide: "Second seat",
            Icon: "🎴", Tagline: "Follow suit or rank, play an eight to call a new suit, and be first to empty your hand",
            PlayerCounts: CrazyEightsRules.PlayerCounts),
        new(GameType.Whist, "Whist", typeof(WhistRules), WhistRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🎩", Tagline: "Two partnerships, thirteen tricks and a trump suit: the Georgian game that grew into bridge",
            PlayerCounts: WhistRules.PlayerCounts,
            Variants: WhistRules.Variants.Select(v => new GameVariant(v, WhistRules.Size)).ToList()),
        new(GameType.Shires, "Shires", typeof(ShiresRules), ShiresRules.Size,
            FirstSide: "Play first", SecondSide: "Play second",
            Icon: "🗺️", Tagline: "Lay land tiles to build a shared map of roads, towns and abbeys, and post your wardens to claim them. For 2 to 4",
            PlayerCounts: ShiresRules.PlayerCounts,
            Variants: ShiresRules.Variants.Select(v => new GameVariant(v, ShiresRules.Size)).ToList()),
        new(GameType.Spades, "Spades", typeof(SpadesRules), SpadesRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "♠️", Tagline: "Bid your tricks with your partner, spades always trump, and watch your bags: the American partnership classic",
            PlayerCounts: SpadesRules.PlayerCounts,
            Variants: SpadesRules.Variants.Select(v => new GameVariant(v, SpadesRules.Size)).ToList()),
        new(GameType.Baloot, "Baloot", typeof(BalootRules), BalootRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "☀️", Tagline: "Buy the turned card as Hokm or Sun, declare your projects, and race your partner to 152: the card game of the Gulf",
            PlayerCounts: BalootRules.PlayerCounts,
            Variants: BalootRules.Variants.Select(v => new GameVariant(v, BalootRules.Size)).ToList()),
        new(GameType.Belot, "Belot", typeof(BelotRules), BelotRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Bid a trump suit, No trumps or All trumps, declare your runs and fours, and reach 151: the Balkans' favourite card game",
            PlayerCounts: BelotRules.PlayerCounts,
            Variants: BelotRules.Variants.Select(v => new GameVariant(v, BelotRules.Size)).ToList()),
        new(GameType.Hearts, "Hearts", typeof(HeartsRules), HeartsRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "♥️", Tagline: "Four players, thirteen tricks: duck the hearts, dodge the queen of spades, or take them all and shoot the moon",
            PlayerCounts: HeartsRules.PlayerCounts,
            Variants: HeartsRules.Variants.Select(v => new GameVariant(v, HeartsRules.Size)).ToList()),
        new(GameType.Mahjong, "Mahjong", typeof(MahjongRules), MahjongRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🀄", Tagline: "Four players, 144 tiles: draw and discard, claim pungs and chows, and build four sets and a pair to go out",
            PlayerCounts: MahjongRules.PlayerCounts,
            Variants: MahjongRules.Variants.Select(v => new GameVariant(v, MahjongRules.Size)).ToList()),
        new(GameType.Cribbage, "Cribbage", typeof(CribbageRules), CribbageRules.Size,
            FirstSide: "First dealer", SecondSide: "Non-dealer",
            Icon: "🪵", Tagline: "Fifteen two, fifteen four: build a hand, peg through the play to 31, and race round the board to 121",
            Variants: CribbageRules.Variants.Select(v => new GameVariant(v, CribbageRules.Size)).ToList()),
        new(GameType.GinRummy, "Gin Rummy", typeof(GinRummyRules), GinRummyRules.Size,
            FirstSide: "First dealer", SecondSide: "Non-dealer",
            Icon: "🍸", Tagline: "Draw, discard and build sets and runs, then knock with ten or less deadwood, or wait for gin",
            Variants: GinRummyRules.Variants.Select(v => new GameVariant(v, GinRummyRules.Size)).ToList()),
        new(GameType.LandlordsGame, "The Landlord's Game", typeof(LandlordsGameRules), LandlordsGameRules.Size,
            FirstSide: "Roll first", SecondSide: "Roll second",
            Icon: "🏠", Tagline: "Lizzie Magie's 1904 game that Monopoly was copied from: buy lots, pay rent, mind the poorhouse, for 2 to 4",
            PlayerCounts: LandlordsGameRules.PlayerCounts,
            Variants: LandlordsGameRules.Variants.Select(v => new GameVariant(v, LandlordsGameRules.Size)).ToList()),
        new(GameType.SwingsAndRoundabouts, "Swings and Roundabouts", typeof(SwingsAndRoundaboutsRules), SwingsAndRoundaboutsRules.Size,
            FirstSide: "Drive first", SecondSide: "Drive second",
            Icon: "🎡", Tagline: "Spin the wheel and drive the road of life: jobs, love, a home and a llama farm, richest at retirement wins. For 2 to 6",
            PlayerCounts: SwingsAndRoundaboutsRules.PlayerCounts),
        new(GameType.Yacht, "Yacht", typeof(YachtRules), YachtRules.ClassicSize,
            FirstSide: "Roll first", SecondSide: "Roll second",
            Icon: "🎲", Tagline: "Five dice, three rolls, one box to fill each turn: the 1930s game Yahtzee came from, for 2 to 4",
            PlayerCounts: YachtRules.PlayerCounts,
            Variants: YachtRules.Variants.Select((v, i) => new GameVariant(v, YachtRules.Sizes[i])).ToList()),
        new(GameType.Carrom, "Carrom", typeof(CarromRules), CarromRules.Size,
            FirstSide: "White (breaks)", SecondSide: "Black",
            Icon: "🥏", Tagline: "Flick the striker to knock your coins into the corner pockets, then sink the red queen and cover it"),
        new(GameType.Timberstack, "Timberstack", typeof(TimberstackRules), TimberstackRules.Size,
            FirstSide: "Pull first", SecondSide: "Pull second",
            Icon: "🪵", Tagline: "Pull a wooden block from the tower and lay it on top. Feel for a loose one; topple it and you lose. For 2 to 6",
            PlayerCounts: TimberstackRules.PlayerCounts,
            Variants: TimberstackRules.Variants.Select(v => new GameVariant(v, TimberstackRules.Size)).ToList()),
        new(GameType.SixFeathers, "Six Feathers", typeof(SixFeathersRules), SixFeathersRules.Size,
            FirstSide: "Fly first", SecondSide: "Fly second",
            Icon: "🦉", Tagline: "A trivia quiz round a woodland board: win feathers by answering questions, then fly home for the last one. For 2 to 6",
            PlayerCounts: SixFeathersRules.PlayerCounts,
            Variants: SixFeathersRules.Variants.Select(v => new GameVariant(v, SixFeathersRules.Size)).ToList()),
        new(GameType.KnowYourOnions, "Know Your Onions", typeof(KnowYourOnionsRules), KnowYourOnionsRules.Size,
            FirstSide: "First podium", SecondSide: "Second podium",
            Icon: "🧅", Tagline: "A late-night quiz show with a weary host: buzz first, answer fast, and pass your onion to a rival who doesn't know. For 2 to 6",
            PlayerCounts: KnowYourOnionsRules.PlayerCounts,
            Variants: KnowYourOnionsRules.Variants.Select(v => new GameVariant(v, KnowYourOnionsRules.Size)).ToList()),
        new(GameType.TurnToStone, "Turn to Stone", typeof(TurnToStoneRules), TurnToStoneRules.Size,
            FirstSide: "Go first", SecondSide: "Go second",
            Icon: "🐍", Tagline: "Invented here: steal the Gorgon sisters' gold. However far you creep, they turn that far too, and whoever they see is stone. For 2 to 4",
            PlayerCounts: TurnToStoneRules.PlayerCounts,
            Variants: TurnToStoneRules.Variants.Select(v => new GameVariant(v, TurnToStoneRules.Size)).ToList()),
        new(GameType.LiarsDice, "Liar's Dice", typeof(LiarsDiceRules), LiarsDiceRules.Size,
            FirstSide: "Bid first", SecondSide: "Bid second",
            Icon: "🤥", Tagline: "Five dice under your cup and a bid on everyone's: raise it, or call it a lie. Bluffing for 2 to 6",
            PlayerCounts: LiarsDiceRules.PlayerCounts,
            Variants: LiarsDiceRules.Variants.Select(v => new GameVariant(v, LiarsDiceRules.Size)).ToList()),
        new(GameType.Concentration, "Concentration", typeof(ConcentrationRules), ConcentrationRules.Size,
            FirstSide: "Turn first", SecondSide: "Turn second",
            Icon: "🎴", Tagline: "Turn over two cards at a time and remember where they were: match a pair and go again. For 2 to 4",
            PlayerCounts: ConcentrationRules.PlayerCounts,
            Variants: ConcentrationRules.Variants.Select(v => new GameVariant(v, ConcentrationRules.Size)).ToList()),
        new(GameType.LetterMaze, "Letter Maze", typeof(LetterMazeRules), LetterMazeRules.Size,
            FirstSide: "Play first", SecondSide: "Play second",
            Icon: "🔤", Tagline: "Trace words through touching letter dice; every word can be played only once, and long words score big. For 2 to 4",
            PlayerCounts: LetterMazeRules.PlayerCounts,
            Variants: LetterMazeRules.Variants.Select(v => new GameVariant(v, LetterMazeRules.Size)).ToList()),
        new(GameType.Goofspiel, "Goofspiel", typeof(GoofspielRules), GoofspielRules.Size,
            FirstSide: "Spades", SecondSide: "Hearts",
            Icon: "🂮", Tagline: "Thirteen cards each, one prize at a time: everyone bids a card face down, and the highest takes it. For 2 or 3",
            PlayerCounts: GoofspielRules.PlayerCounts,
            Variants: GoofspielRules.Variants.Select(v => new GameVariant(v, GoofspielRules.Size)).ToList()),
        new(GameType.Farkle, "Farkle", typeof(FarkleRules), FarkleRules.Size,
            FirstSide: "Roll first", SecondSide: "Roll second",
            Icon: "🎲", Tagline: "Six dice and a lot of nerve: set aside scorers and roll on, or bank before you farkle. For 2 to 4",
            PlayerCounts: FarkleRules.PlayerCounts,
            Variants: FarkleRules.Variants.Select(v => new GameVariant(v, FarkleRules.Size)).ToList()),
        new(GameType.ShutTheBox, "Shut the Box", typeof(ShutTheBoxRules), ShutTheBoxRules.Sizes[0],
            FirstSide: "Roll first", SecondSide: "Roll second",
            Icon: "📦", Tagline: "Roll two dice and flip down tiles that add up to the roll; whoever leaves the lowest total wins, for 2 to 4",
            PlayerCounts: ShutTheBoxRules.PlayerCounts,
            Variants: ShutTheBoxRules.Variants.Select((v, i) => new GameVariant(v, ShutTheBoxRules.Sizes[i])).ToList()),
        new(GameType.Klondike, "Klondike Solitaire", typeof(KlondikeRules), KlondikeRules.Size,
            FirstSide: "You", SecondSide: "The cards",
            Icon: "🃏", Tagline: "The patience most people just call solitaire: build the four suits up from their aces, for one player",
            Variants: KlondikeRules.Variants.Select(v => new GameVariant(v, KlondikeRules.Size)).ToList(),
            Solo: true),
        new(GameType.Pyramid, "Pyramid", typeof(PyramidRules), PyramidRules.Size,
            FirstSide: "You", SecondSide: "The cards",
            Icon: "🔺", Tagline: "Take pairs that add to 13 off a pyramid of 28 cards, kings on their own, until it's gone",
            Solo: true),
        new(GameType.MahjongSolitaire, "Mahjong Solitaire", typeof(MahjongSolitaireRules), MahjongSolitaireRules.Size,
            FirstSide: "You", SecondSide: "The tiles",
            Icon: "🀄", Tagline: "Take matching pairs of free tiles off a five-layer Turtle of all 144 mahjong tiles until the table is clear",
            Solo: true),
        new(GameType.Minesweeper, "Minesweeper", typeof(MinesweeperRules), MinesweeperRules.Sizes[0],
            FirstSide: "You", SecondSide: "The mines",
            Icon: "💣", Tagline: "Uncover every square without setting off a mine: each number says how many mines touch it. A new field each day",
            Variants: MinesweeperRules.Variants.Select((v, i) => new GameVariant(v, MinesweeperRules.Sizes[i])).ToList(),
            Solo: true),
        new(GameType.Nonogram, "Nonograms", typeof(NonogramRules), NonogramRules.Sizes[0],
            FirstSide: "You", SecondSide: "The puzzle",
            Icon: "🖼️", Tagline: "Fill the squares so each row and column has the runs its numbers say, and a picture appears. A new puzzle each day",
            Variants: NonogramRules.Variants.Select((v, i) => new GameVariant(v, NonogramRules.Sizes[i])).ToList(),
            Solo: true),
        new(GameType.PegSolitaire, "Peg Solitaire", typeof(PegSolitaireRules), PegSolitaireRules.Size,
            FirstSide: "You", SecondSide: "The board",
            Icon: "📍", Tagline: "Jump pegs over each other on a cross of holes until only one is left, ideally in the middle",
            Variants: PegSolitaireRules.Variants.Select(v => new GameVariant(v, PegSolitaireRules.Size)).ToList(),
            Solo: true),
        new(GameType.Golf, "Golf", typeof(GolfRules), GolfRules.Size,
            FirstSide: "You", SecondSide: "The cards",
            Icon: "⛳", Tagline: "Clear seven columns one card at a time, each one higher or lower than the last",
            Variants: GolfRules.Variants.Select(v => new GameVariant(v, GolfRules.Size)).ToList(),
            Solo: true),
        new(GameType.Spider, "Spider", typeof(SpiderRules), SpiderRules.Size,
            FirstSide: "You", SecondSide: "The cards",
            Icon: "🕷️", Tagline: "Two packs, ten columns: build runs from king to ace in one suit to clear them off the table",
            Variants: SpiderRules.Variants.Select(v => new GameVariant(v, SpiderRules.Size)).ToList(),
            Solo: true),
        new(GameType.FreeCell, "FreeCell", typeof(FreeCellRules), FreeCellRules.Size,
            FirstSide: "You", SecondSide: "The cards",
            Icon: "🂡", Tagline: "Every card face up and four free cells to park them in: nearly every deal can be won, so it's all skill",
            Solo: true),
        new(GameType.Lasca, "Lasca", typeof(LascaRules), LascaRules.Size,
            FirstSide: "White (moves first)", SecondSide: "Black", ShowsCaptures: false,
            Icon: "🗼", Tagline: "Emanuel Lasker's 1911 draughts game: captured men aren't removed but stack up as prisoners under the column that jumped them"),
        new(GameType.Camelot, "Camelot", typeof(CamelotRules), CamelotRules.Size,
            FirstSide: "White (moves first)", SecondSide: "Black", ShowsCaptures: true,
            Icon: "🏰", Tagline: "George Parker's knights and men on 160 squares: canter over your own, jump the enemy, and get two pieces into their castle"),
        new(GameType.Focus, "Focus", typeof(FocusRules), FocusRules.Size,
            FirstSide: "Red (moves first)", SecondSide: "Green", ShowsCaptures: false,
            Icon: "🥞", Tagline: "Sid Sackson's stacking game: move a stack as far as it is tall, land on top to take control, and anything over five high falls off the bottom"),
        new(GameType.Hedgerow, "Hedgerow", typeof(HedgerowRules), HedgerowRules.Size,
            FirstSide: "Red (from the bottom, moves first)", SecondSide: "Blue (from the top)",
            Icon: "🌳", Tagline: "Race your pawn across the garden, planting hedges to send the other the long way round. In the family of Blockade and Quoridor"),
        new(GameType.Fourfold, "Fourfold", typeof(FourfoldRules), FourfoldRules.Size,
            FirstSide: "Chooses first", SecondSide: "Places first",
            Icon: "🗿", Tagline: "Sixteen pieces, tall or short, light or dark, round or square, solid or hollow. Your opponent picks the one you place: make four in a row that share a trait. In the family of Quarto",
            Variants: FourfoldRules.Variants.Select(v => new GameVariant(v, FourfoldRules.Size)).ToList()),
        new(GameType.Sprouts, "Sprouts", typeof(SproutsRules), SproutsRules.Size,
            FirstSide: "Draws first", SecondSide: "Draws second",
            Icon: "🌱", Tagline: "Join spots with lines that never cross, sprouting a new spot on each; no spot may have more than three lines. Conway and Paterson's pencil-and-paper game",
            Variants: SproutsRules.Variants.Select(v => new GameVariant(v, SproutsRules.Size)).ToList()),
        new(GameType.Highstead, "Highstead", typeof(HighsteadRules), HighsteadRules.Size,
            FirstSide: "Blue (moves first)", SecondSide: "Red",
            Icon: "🏘️", Tagline: "Step, then build: raise a hilltop town storey by storey and be first to climb onto a third floor. In the family of Santorini"),
        new(GameType.Cornerstones, "Cornerstones", typeof(CornerstonesRules), CornerstonesRules.Size,
            Icon: "🧩", Tagline: "Fill the garden with 21 shapes that may touch their own colour only at the corners, and fence the others in. In the family of Blokus",
            PlayerCounts: CornerstonesRules.PlayerCounts,
            Variants: CornerstonesRules.Variants.Select(v => new GameVariant(v, CornerstonesRules.Size)).ToList()),
        new(GameType.UnderTheLog, "Under the Log", typeof(UnderTheLogRules), UnderTheLogRules.Size,
            Icon: "🐌", Tagline: "Beetles, crickets, spiders and ants, and no board: keep them all in one group and hem in the other snail. In the family of Hive",
            Variants: UnderTheLogRules.Variants.Select(v => new GameVariant(v, UnderTheLogRules.Size)).ToList()),
        new(GameType.Dameo, "Dameo", typeof(DameoRules), DameoRules.Size,
            FirstSide: "Blue (moves first)", SecondSide: "Red", ShowsCaptures: true,
            Icon: "⛀", Tagline: "Draughts on every square, where a whole line of men can step forward at once. Christian Freeling's modern classic"),
        new(GameType.Tumbleweed, "Tumbleweed", typeof(TumbleweedRules), 16,
            Icon: "🌵", Tagline: "Place a stack where yours can see, as high as the number that see it, and hold more of the desert. Mike Zapawa's modern classic",
            Variants: [new("Usual board (8 a side)", 16), new("Small board (6 a side)", 12), new("Large board (11 a side)", 22)]),
        new(GameType.Nim, "Nim", typeof(NimRules), NimRules.Size,
            FirstSide: "Take first", SecondSide: "Take second",
            Icon: "🪵", Tagline: "Take any number of matches from one heap; don't be the one left with the last. There's a formula to never lose",
            Variants: NimRules.Variants.Select(v => new GameVariant(v, NimRules.Size)).ToList()),
        new(GameType.Pegbridge, "Pegbridge", typeof(PegbridgeRules), PegbridgeRules.Size,
            FirstSide: "Red (moves first)", SecondSide: "Black",
            Icon: "📌", Tagline: "Pegs link up a knight's move apart: bridge your two edges, and don't let links cross"),
        new(GameType.Threeways, "Threeways", typeof(ThreewaysRules), ThreewaysRules.Size,
            FirstSide: "Amber (moves first)", SecondSide: "Jade",
            Icon: "💠", Tagline: "Win with a ring, a bridge between two corners, or a fork joining three sides"),
        new(GameType.Y, "Y", typeof(YRules), YRules.Side,
            FirstSide: "Black (moves first)", SecondSide: "White",
            Icon: "🔺", Tagline: "Join all three sides of a triangle of hexagons with one group"),
        new(GameType.Overboard, "Overboard", typeof(OverboardRules), OverboardRules.Size,
            FirstSide: "Copper (moves first)", SecondSide: "Steel", ShowsCaptures: true,
            Icon: "🔘", Tagline: "Shove lines of marbles across a hexagonal tray: push five of your opponent's over the edge"),
        new(GameType.LAttaque, "L'Attaque", typeof(LAttaqueRules), LAttaqueRules.Size,
            FirstSide: "Red (moves first)", SecondSide: "Blue",
            Icon: "🎖️", Tagline: "Hermance Edan's 1909 battle of hidden ranks, the game Stratego copied: find and take the enemy Flag"),
        new(GameType.Outbreak, "Outbreak", typeof(OutbreakRules), OutbreakRules.Size,
            FirstSide: "Green (moves first)", SecondSide: "Purple",
            Icon: "🦠", Tagline: "Grow or jump across a 7×7 dish, turning every enemy next to where you land: the arcade game of 1990, on a board"),
        new(GameType.Shatranj, "Shatranj", typeof(ShatranjRules), 8,
            FirstSide: "White (moves first)", SecondSide: "Black", ShowsCaptures: true,
            Icon: "♛", Tagline: "The chess of Baghdad and Persia: a weak ferz, leaping elephants, and a bare king loses"),
        new(GameType.Makruk, "Makruk", typeof(MakrukRules), 8,
            FirstSide: "White (moves first)", SecondSide: "Black", ShowsCaptures: true,
            Icon: "🐚", Tagline: "Thai chess, played at home more than chess itself, and its Cambodian sister Ouk Chatrang. Cowrie pawns, and a count that saves the loser",
            Variants: MakrukRules.Variants.Select(v => new GameVariant(v, 8)).ToList()),
        new(GameType.Senterej, "Senterej", typeof(SenterejRules), 8,
            FirstSide: "White (moves first)", SecondSide: "Black", ShowsCaptures: true,
            Icon: "🦁", Tagline: "Ethiopian chess with a flying start: both armies rush into place until the first capture"),
        new(GameType.Shatar, "Shatar", typeof(ShatarRules), 8,
            FirstSide: "White (moves first)", SecondSide: "Black", ShowsCaptures: true,
            Icon: "🐪", Tagline: "Mongolian chess: camels, carts and a snow leopard, and a mate only counts if you give the right kind of check"),
        new(GameType.Sittuyin, "Sittuyin", typeof(SittuyinRules), SittuyinRules.Size,
            FirstSide: "Red (moves first)", SecondSide: "Black", ShowsCaptures: true,
            Icon: "🐘", Tagline: "Burmese chess: only the pawns start on the board, and you place your own army behind them"),
        new(GameType.Shax, "Shax", typeof(ShaxRules), NineMensMorrisRules.BoardDimension,
            FirstSide: "Dark", SecondSide: "Light", ShowsCaptures: true,
            Icon: "🐫", Tagline: "The Somali morris: fill the board first, then whoever made the first line opens it"),
        new(GameType.Dara, "Dara", typeof(DaraRules), DaraRules.Size,
            FirstSide: "Nuts", SecondSide: "Sticks", ShowsCaptures: true,
            Icon: "🌴", Tagline: "Drop twelve pieces in the sand, then slide them into lines of exactly three"),
        new(GameType.Zamma, "Zamma", typeof(ZammaRules), ZammaRules.Size,
            FirstSide: "Black (moves first)", SecondSide: "White", ShowsCaptures: true,
            Icon: "🏜️", Tagline: "Forty pieces each and one empty point: the great draughts of the Mauritanian desert"),
        new(GameType.Sueca, "Sueca", typeof(SuecaRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Portugal's favourite trick game: the seven beats the king, and four games win the rubber",
            PlayerCounts: SuecaRules.PlayerCounts),
        new(GameType.Tarneeb, "Tarneeb", typeof(TarneebRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Bid how many tricks you'll take, name the trumps and make good: the card game of the Levant",
            PlayerCounts: TarneebRules.PlayerCounts,
            Variants: TarneebRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.Briscola, "Briscola", typeof(BriscolaRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Three cards in hand, no need to follow suit, and an ace worth eleven",
            PlayerCounts: BriscolaRules.PlayerCounts,
            Variants: BriscolaRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.Zole, "Zole", typeof(ZoleRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Latvia's national card game: queens and jacks are trumps, and one plays against two",
            PlayerCounts: ZoleRules.PlayerCounts,
            Variants: ZoleRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.Skat, "Skat", typeof(SkatRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Germany's national card game: bid what your hand is worth, then play one against two",
            PlayerCounts: SkatRules.PlayerCounts,
            Variants: SkatRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.Marias, "Mariáš", typeof(MariasRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Pick trumps from half a hand, show your king and over, and win the last trick with the seven",
            PlayerCounts: MariasRules.PlayerCounts,
            Variants: MariasRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.Jass, "Jass", typeof(JassRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "The Swiss national game: name trumps or push the choice to your partner, and mind the jack",
            PlayerCounts: JassRules.PlayerCounts,
            Variants: JassRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.FiveHundred, "Five Hundred", typeof(FiveHundredRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Australia's national card game: bid for the kitty, and beware the two jacks and the joker",
            PlayerCounts: FiveHundredRules.PlayerCounts),
        new(GameType.Tarok, "Tarok", typeof(TarokRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Slovenia's tarot game: 22 trumps, open talons, and a fool who fears nobody but the smallest",
            PlayerCounts: TarokRules.PlayerCounts,
            Variants: TarokRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
    ];

    private static readonly Dictionary<GameType, GameDescriptor> ByType = All.ToDictionary(g => g.Type);

    public static GameDescriptor Get(GameType game) =>
        ByType.TryGetValue(game, out var descriptor) ? descriptor : throw new ArgumentOutOfRangeException(nameof(game), game, "Not in the game catalog.");

    public static string DisplayName(GameType game) => ByType.TryGetValue(game, out var d) ? d.Name : game.ToString();

    /// <summary>Whether the status bar should show each side's captured pieces.</summary>
    public static bool ShowsCaptures(GameType game) => ByType.TryGetValue(game, out var d) && d.ShowsCaptures;

    /// <summary>A show run by a host against the clock, where anyone may act at any moment.</summary>
    public static bool IsHosted(GameType game) => ByType.TryGetValue(game, out var d) && typeof(IHostedPlay).IsAssignableFrom(d.RulesType);

    /// <summary>Whether the game is played alone (patience).</summary>
    public static bool IsSolo(GameType game) => ByType.TryGetValue(game, out var d) && d.Solo;

    public static bool IsOnlinePlayable(GameType game) => ByType.TryGetValue(game, out var d) && d.Online;

    /// <summary>
    /// The status bar's turn icon for <paramref name="side"/>: the game's own piece. <c>Tinted</c> icons
    /// are plain shapes drawn in the player's colour; the others carry their own colours.
    /// </summary>
    public static (string Glyph, bool Tinted) TurnIcon(GameType game, Player side)
    {
        if (CellLooks.For(game) is { } look) return look.TurnIcon(side);
        bool first = side != Player.O;
        return game switch
        {
            GameType.TicTacToe or GameType.UltimateTicTacToe => (first ? "✖️" : "⭕", false),
            GameType.Chess => (first ? "♔" : "♚", false),
            GameType.Breakthrough => (first ? "♙" : "♟", false),
            GameType.Draughts or GameType.Backgammon or GameType.Lasca => (first ? "⛀" : "⛂", true),
            GameType.Go or GameType.Gomoku => (first ? "⚫" : "⚪", false), // the default traditional stones
            GameType.TakeTheBrain => ("🧠", false),
            GameType.Battleship => ("🚢", false),
            GameType.CodeBreaker => (first ? "🔑" : "🔐", false),
            GameType.Mancala => ("🫘", false),
            GameType.ToguzKorgool => ("🪨", false),
            GameType.MakYek => (first ? "⚪" : "⚫", false),
            GameType.Kolowis => (first ? "🔴" : "⚫", false),
            GameType.Outbreak => (first ? "🟢" : "🟣", false),
            GameType.LAttaque => (first ? "🟥" : "🟦", false),
            GameType.Overboard => (first ? "🟠" : "⚪", false),
            GameType.Y => (first ? "⚫" : "⚪", false), // the default traditional stones, as Go
            GameType.Threeways => (first ? "🟠" : "🟢", false),
            GameType.Pegbridge => (first ? "🔴" : "⚫", false),
            GameType.Klondike or GameType.FreeCell or GameType.Spider or GameType.Pyramid or GameType.Golf or GameType.CrazyEights or GameType.GinRummy or GameType.Cribbage or GameType.Hearts or GameType.Whist or GameType.Spades or GameType.Baloot or GameType.Belot or GameType.Goofspiel or GameType.Concentration => ("🃏", false),
            GameType.Mahjong or GameType.MahjongSolitaire => ("🀄", false),
            GameType.Yacht or GameType.ShutTheBox or GameType.Farkle or GameType.LiarsDice => ("🎲", false),
            GameType.Carrom => (first ? "⚪" : "⚫", false),
            GameType.PegSolitaire => ("📍", false),
            GameType.Minesweeper => ("💣", false),
            GameType.Nonogram => ("🖼️", false),
            GameType.LetterMaze => ("🔤", false),
            GameType.Shires => ("🗺️", false),
            GameType.SixFeathers => ("🦉", false),
            GameType.SwingsAndRoundabouts => ("🚗", false),
            GameType.KnowYourOnions => ("🎤", false),
            GameType.Nim or GameType.Timberstack => ("🪵", false),
            GameType.TurnToStone => ("🐍", false),
            GameType.Sprouts => (first ? "✏️" : "🖊️", false),
            GameType.Morabaraba => (first ? "🐂" : "🐄", false),
            GameType.Chamgonu => (first ? "⚫" : "⚪", false),
            GameType.Fourfold => (first ? "🟧" : "🟦", false),
            GameType.Hedgerow => (first ? "🔴" : "🔵", false),
            GameType.Focus => (first ? "🔴" : "🟢", false),
            GameType.Hnefatafl => (first ? "⚔️" : "🛡", false),
            GameType.Xiangqi or GameType.Janggi => (PalaceChess.Glyph(game, PieceType.King, side), true),
            GameType.Hex => ("⬢", true),
            GameType.DotsAndBoxes => ("▦", true),
            GameType.SnakesAndLadders or GameType.Ludo or GameType.Pachisi or GameType.RainbowTrail or GameType.Knockabout or GameType.Ur or GameType.Senet or GameType.Goose or GameType.Patolli or GameType.Puluc or GameType.LandlordsGame => ("●", true),
            GameType.Shatranj => (first ? "♔" : "♚", false),
            GameType.Makruk => (first ? "♔" : "♚", false),
            GameType.Senterej => (first ? "♔" : "♚", false),
            GameType.Shatar => (first ? "♔" : "♚", false),
            GameType.Sittuyin => (first ? "🔴" : "⚫", false),
            GameType.Shax => (first ? "⚫" : "⚪", false),
            _ => ("●", true), // Connect Four, Reversi, Nine Men's Morris, Chinese Checkers
        };
    }

    /// <summary>Browser tab title for the game page.</summary>
    public static string PageTitle(GameType game) => $"{DisplayName(game)} · Board Games";

    /// <summary>The "play as" label for a side.</summary>
    public static string SideLabel(GameType game, Player side) =>
        side == Player.O ? Get(game).SecondSide : Get(game).FirstSide;

    private static readonly HashSet<string> NotSideNames = new(StringComparer.OrdinalIgnoreCase) { "You", "Dealer", "Non-dealer", "Attack" };

    /// <summary>
    /// What the game calls a side, where it names its sides by colour or role ("White" and "Black" in Chess,
    /// "Red" in Xiangqi, "Goats" in Bagh-Chal): the "play as" label without "Play " or its note in brackets.
    /// Null where the labels only give an order ("Play first", "Roll second", "First dealer").
    /// </summary>
    public static string? SideName(GameType game, Player side)
    {
        if (side is not (Player.X or Player.O)) return null;
        // Both sides need a name, or the pair reads oddly ("Fox" against "Player O").
        return LabelWord(game, Player.X) is not null && LabelWord(game, Player.O) is not null ? LabelWord(game, side) : null;
    }

    /// <summary>The side's "play as" label as a one-word name ("Play White (first)" → "White"), or null.</summary>
    private static string? LabelWord(GameType game, Player side)
    {
        var label = SideLabel(game, side).Trim();
        if (label.StartsWith("Play ", StringComparison.Ordinal)) label = label[5..];
        int bracket = label.IndexOf(" (", StringComparison.Ordinal);
        if (bracket > 0) label = label[..bracket];
        label = label.Trim();
        bool word = label.Length > 1 && char.IsUpper(label[0]) && label.All(c => char.IsLetter(c) || c == '-');
        return word && !NotSideNames.Contains(label) ? label : null;
    }
}
