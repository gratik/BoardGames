using BoardGames.App.Core.Services;

namespace BoardGames.App.Core.Models;

/// <summary>
/// Boards are stored as square grids; a few games play on fewer columns than the grid has.
/// Take the Brain's printed board is 7 squares by 8, kept in an 8×8 grid whose last column is unused;
/// Xiangqi and Janggi are 9 points by 10, kept in a 10×10 grid.
/// </summary>
public static class BoardShape
{
    /// <summary>How many columns of a <paramref name="size"/>-wide grid are in play.</summary>
    public static int Columns(GameType game, int size) => CellLooks.For(game)?.Columns(size) ?? game switch
    {
        GameType.TakeTheBrain when size == 8 => TakeTheBrainRules.Columns,
        GameType.Xiangqi or GameType.Janggi when size == PalaceChess.GridSize => PalaceChess.Cols, // 9 points by 10
        GameType.Ur when size == UrRules.BoardDimension => UrRules.Columns, // the board runs down 3 columns of 8
        GameType.Senet when size == SenetRules.BoardDimension => SenetRules.Columns, // 3 rows of 10, plus the borne-off piles
        GameType.BaghChal when size == BaghChalRules.BoardDimension => BaghChalRules.Columns, // a row that keeps count, then the 5×5 board
        GameType.Alquerque when size == AlquerqueRules.BoardDimension => AlquerqueRules.Columns, // likewise
        GameType.Konane => size - 1, // a row that keeps the turn, then the N×N board
        GameType.LinesOfAction when size == LinesOfActionRules.Size => LinesOfActionRules.Columns, // likewise, 8×8
        GameType.Surakarta when size == SurakartaRules.Size => SurakartaRules.Columns, // likewise, 6×6
        GameType.Amazons when size == AmazonsRules.Size => AmazonsRules.Columns, // likewise, 10×10
        GameType.HasamiShogi when size == HasamiShogiRules.Size => HasamiShogiRules.Columns, // likewise, 9×9
        GameType.Sittuyin when size == SittuyinRules.Size => SittuyinRules.Columns, // the board in rows 1–8, the pieces still to place above and below it
        GameType.MakYek when size == MakYekRules.Size => MakYekRules.Columns, // likewise, 8×8
        GameType.Overboard when size == OverboardRules.Size => OverboardRules.Columns, // a row that keeps count, then the hexagon's 9 rows
        GameType.LAttaque when size == LAttaqueRules.Size => LAttaqueRules.Columns, // files a–i; the column beyond keeps the state
        GameType.Outbreak when size == OutbreakRules.Size => OutbreakRules.Columns, // a row that keeps count, then the 7×7 dish
        GameType.Camelot when size == CamelotRules.Size => CamelotRules.Columns, // files A–L; the four columns beyond keep the move's state
        GameType.Klondike when size == KlondikeRules.Size => KlondikeRules.Columns, // the 7 columns of cards; the rest keep the piles and state
        GameType.Pyramid when size == PyramidRules.Size => PyramidRules.Columns, // the pyramid's 13 half-card columns
        GameType.Golf when size == GolfRules.Size => GolfRules.Columns,
        GameType.Fourfold when size == FourfoldRules.Size => FourfoldRules.Size, // the board, then the pieces waiting; row 4 the piece in hand
        GameType.Minesweeper when MinesweeperRules.Sizes.Contains(size) => MinesweeperRules.Cols(size), // the field; the columns beyond are spare
        GameType.Nonogram when NonogramRules.Sizes.Contains(size) => NonogramRules.Shown(size), // the row clues, then the picture
        GameType.Farkle when size == FarkleRules.Size => FarkleRules.Size, // row 0 the dice, cup and turn; then a row a player
        GameType.Nim when size == NimRules.Size => NimRules.Size - 1, // up to 7 matches a heap; the last cell remembers who took last
        GameType.ShutTheBox when size is 10 or 13 => size - 1, // the tiles; row 1 the dice and turn, row 2 the scores
        GameType.Yacht when size is YachtRules.ClassicSize or YachtRules.ModernSize => YachtRules.Columns, // the names, then a column a player; row 0 the dice and cup
        GameType.MahjongSolitaire when size == MahjongSolitaireRules.Size => MahjongSolitaireRules.Columns, // the bottom layer, then the upper layers' squares; the rest keeps the deal
        GameType.Spider when size == SpiderRules.Size => SpiderRules.Columns, // the 10 columns of cards; the rest keep the stock and state
        GameType.FreeCell when size == FreeCellRules.Size => FreeCellRules.Columns, // the 8 columns of cards; the rest keep the state
        GameType.Goose when size == GooseRules.BoardDimension => GooseRules.Columns, // the 8×8 spiral, and a row that keeps the turn
        _ => size,
    };

    /// <summary>How many rows of a <paramref name="size"/>-high grid the flat board shows (the rest keep hidden state).</summary>
    public static int Rows(GameType game, int size) => CellLooks.For(game)?.Rows(size) ?? game switch
    {
        GameType.Pyramid when size == PyramidRules.Size => PyramidRules.Rows,
        GameType.Golf when size == GolfRules.Size => GolfRules.Rows,
        GameType.ShutTheBox when size is 10 or 13 => ShutTheBoxRules.Rows,
        GameType.Farkle when size == FarkleRules.Size => 5, // the last-farkle and target cells below stay hidden
        GameType.Nim when size == NimRules.Size => 4,
        GameType.Shires when size == ShiresRules.Size => ShiresRules.StackRow, // the map, the turn, points and wardens; the stack stays hidden
        GameType.LetterMaze when size == LetterMazeRules.Size => LetterMazeRules.TurnsRow, // the dice, the state, the last word and the points; turns and words played stay off the grid
        GameType.Concentration when size == ConcentrationRules.Size => ConcentrationRules.PairsRow + 1, // the cards, the turn and the pairs; the deal below stays hidden
        GameType.Minesweeper when MinesweeperRules.Sizes.Contains(size) => MinesweeperRules.Rows(size), // the state and the mines below stay hidden
        GameType.Nonogram when NonogramRules.Sizes.Contains(size) => NonogramRules.Shown(size),
        GameType.Goofspiel when size == GoofspielRules.Size => 6, // the order of the prizes, below, stays hidden
        GameType.Fourfold when size == FourfoldRules.Size => FourfoldRules.Rows, // a row a heap
        GameType.MahjongSolitaire when size == MahjongSolitaireRules.Size => MahjongSolitaireRules.Rows,
        GameType.SwingsAndRoundabouts when size == SwingsAndRoundaboutsRules.Size => SwingsAndRoundaboutsRules.TrackRows, // the road; the panel shows the players
        GameType.SixFeathers when size == SixFeathersRules.Size => 4, // the spaces; the panel shows the question, the die and the feathers
        GameType.KnowYourOnions when size == KnowYourOnionsRules.Size => 1, // the podiums; the panel shows the show
        GameType.TurnToStone when size == TurnToStoneRules.Size => TurnToStoneRules.Rings + 1, // the four rings, then the sisters and the state
        GameType.Timberstack when size == TimberstackRules.Size => 10, // the tower and the state; the blocks' grips below stay hidden
        _ => size,
    };
}
