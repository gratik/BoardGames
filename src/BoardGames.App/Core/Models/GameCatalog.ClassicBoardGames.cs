using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Cards;

namespace BoardGames.App.Core.Models;

public static partial class GameCatalog
{
    private static IReadOnlyList<GameDescriptor> ClassicBoardGames() =>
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
            Icon: "🔴", Tagline: "Drop discs, line up four",
            Variants: [new("Square 7×7", 7), new("Classic 7×6", 7)]),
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
            Icon: "🫘", Tagline: "Sow seeds and bank the most: Kalah, Oware, Congkak, Songo, Ohvalhu or Anywoli",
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
    ];
}
