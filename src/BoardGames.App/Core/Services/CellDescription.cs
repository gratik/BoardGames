using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// What a screen reader says for a board cell: where it is and what is on it, in the game's own
/// terms ("e4, White knight", "Row 2, column 3, marked X", "c5, Black stone").
/// </summary>
public static class CellDescription
{
    // Boards read like a chessboard: columns a, b, c… and rows numbered from the bottom, matching Move History.
    private static readonly HashSet<GameType> CoordinateGames =
    [
        GameType.Chess, GameType.Draughts, GameType.Breakthrough, GameType.Hnefatafl,
        GameType.Gomoku, GameType.Othello, GameType.Hex, GameType.TakeTheBrain, GameType.Xiangqi, GameType.Janggi,
        GameType.FoxAndGeese, GameType.BaghChal, GameType.AaduPuli, GameType.HareAndHounds, GameType.Alquerque, GameType.Konane, GameType.Fanorona, GameType.LinesOfAction,
        GameType.Surakarta, GameType.Amazons, GameType.HasamiShogi, GameType.MakYek, GameType.Yote,
        GameType.Shatranj, GameType.Makruk, GameType.Senterej, GameType.Shatar,
    ];

    /// <summary>The colour or name a side's pieces go by in <paramref name="game"/>, or null to use "X"/"O".</summary>
    public static string? SideWord(GameType game, Player side) => (game, side) switch
    {
        (GameType.Chess, Player.X) => "White",
        (GameType.Chess, Player.O) => "Black",
        (GameType.Go or GameType.Gomoku or GameType.Othello, Player.X) => "Black",
        (GameType.Go or GameType.Gomoku or GameType.Othello, Player.O) => "White",
        (GameType.Patolli, Player.X) => "Blue",
        (GameType.Patolli, Player.O) => "Red",
        (GameType.Puluc, Player.X) => "Blue",
        (GameType.Puluc, Player.O) => "Red",
        (GameType.Xiangqi, Player.X) => "Red",
        (GameType.Xiangqi, Player.O) => "Black",
        (GameType.Janggi, Player.X) => "Cho",
        (GameType.Janggi, Player.O) => "Han",
        (GameType.FoxAndGeese, Player.X) => "Geese",
        (GameType.FoxAndGeese, Player.O) => "Fox",
        (GameType.BaghChal or GameType.AaduPuli, Player.X) => "Goats",
        (GameType.BaghChal or GameType.AaduPuli, Player.O) => "Tigers",
        (GameType.Konane, Player.X) => "Black",
        (GameType.Konane, Player.O) => "White",
        (GameType.Shogi or GameType.HasamiShogi, Player.X) => "Black",
        (GameType.Shogi or GameType.HasamiShogi, Player.O) => "White",
        (GameType.LinesOfAction, Player.X) => "Black",
        (GameType.LinesOfAction, Player.O) => "White",
        (GameType.Surakarta or GameType.Amazons or GameType.MuTorere or GameType.MakYek, Player.X) => "White",
        (GameType.Surakarta or GameType.Amazons or GameType.MuTorere or GameType.MakYek, Player.O) => "Black",
        (GameType.Pegbridge, Player.X) => "Red",
        (GameType.Pegbridge, Player.O) => "Black",
        (GameType.Threeways, Player.X) => "Amber",
        (GameType.Threeways, Player.O) => "Jade",
        (GameType.Y, Player.X) => "Black",
        (GameType.Y, Player.O) => "White",
        (GameType.Overboard, Player.X) => "Copper",
        (GameType.Overboard, Player.O) => "Steel",
        (GameType.LAttaque, Player.X) => "Red",
        (GameType.LAttaque, Player.O) => "Blue",
        (GameType.Outbreak, Player.X) => "Green",
        (GameType.Outbreak, Player.O) => "Purple",
        (GameType.Shatranj, Player.X) => "White",
        (GameType.Shatranj, Player.O) => "Black",
        (GameType.Makruk, Player.X) => "White",
        (GameType.Makruk, Player.O) => "Black",
        (GameType.Senterej, Player.X) => "White",
        (GameType.Senterej, Player.O) => "Black",
        (GameType.Shatar, Player.X) => "White",
        (GameType.Shatar, Player.O) => "Black",
        (GameType.Sittuyin, Player.X) => "Red",
        (GameType.Sittuyin, Player.O) => "Black",
        (GameType.Shax, Player.X) => "Dark",
        (GameType.Shax, Player.O) => "Light",
        (GameType.Chamgonu, Player.X) => "Black",
        (GameType.Chamgonu, Player.O) => "White",
        (GameType.Morabaraba, Player.X) => "Dark",
        (GameType.Morabaraba, Player.O) => "Light",
        (GameType.Focus or GameType.Hedgerow, Player.X) => "Red",
        (GameType.Hedgerow, Player.O) => "Blue",
        (GameType.Focus, Player.O) => "Green",
        (GameType.Lasca or GameType.Camelot, Player.X) => "White",
        (GameType.Lasca or GameType.Camelot, Player.O) => "Black",
        (GameType.Fanorona, Player.X) => "White",
        (GameType.Fanorona, Player.O) => "Black",
        (GameType.Yote, Player.X) => "Pebbles",
        (GameType.Yote, Player.O) => "Sticks",
        (GameType.HareAndHounds, Player.X) => "Hounds",
        (GameType.HareAndHounds, Player.O) => "Hare",
        _ => null,
    };

    /// <summary>Where cell <paramref name="index"/> is: "e4", or "Row 2, column 3" (with the layer on 3D boards).</summary>
    public static string Position(GameType game, int index, int size)
    {
        if (game == GameType.MuTorere && size == MuTorereRules.Size && index is >= 0 and < 9)
            return MuTorereRules.SpokenName(index) switch { var name => char.ToUpper(name[0]) + name[1..] };
        if (game == GameType.SnakesAndLadders && size == SnakesAndLaddersRules.BoardDimension && index < size * size)
        {
            int square = SnakesAndLaddersRules.SquareOf(index);
            return SnakesAndLaddersRules.Ladders.TryGetValue(square, out var top) ? $"Square {square}, ladder up to {top}"
                : SnakesAndLaddersRules.Snakes.TryGetValue(square, out var tail) ? $"Square {square}, snake down to {tail}"
                : $"Square {square}";
        }
        if (game == GameType.RainbowTrail && size == RainbowTrailRules.BoardDimension && index < size * size)
        {
            return index switch
            {
                RainbowTrailRules.StartCell => "Start",
                RainbowTrailRules.FinishCell => "Rainbow's End",
                RainbowTrailRules.PileCell => "Card pile",
                RainbowTrailRules.LastCardCell => "Card just drawn",
                <= RainbowTrailRules.Stones when RainbowTrailRules.Landmarks.TryGetValue(index, out var name) => $"Square {index}, the {name}",
                <= RainbowTrailRules.Stones when RainbowTrailRules.Shortcuts.TryGetValue(index, out var cut) =>
                    $"Square {index}, {RainbowTrailRules.Colours[RainbowTrailRules.ColourOf[index]]}, {cut.Name} to {cut.To}",
                <= RainbowTrailRules.Stones => $"Square {index}, {RainbowTrailRules.Colours[RainbowTrailRules.ColourOf[index]]}",
                >= RainbowTrailRules.DeckFirstCell and < RainbowTrailRules.DeckFirstCell + RainbowTrailRules.CardKinds =>
                    $"Deck, {RainbowTrailRules.CardName(index - RainbowTrailRules.DeckFirstCell)} cards",
                _ => "Off the trail",
            };
        }
        if (game == GameType.Pachisi && size == PachisiBoard.Size && index < size * size)
        {
            int r = index / size + 1, c = index % size + 1;
            return index == PachisiRules.ThrowCell ? "Charkoni, the cowries"
                : PachisiBoard.Castles.Contains(index) ? $"Row {r}, column {c}, castle"
                : $"Row {r}, column {c}";
        }
        if (game == GameType.Sittuyin && size == SittuyinRules.Size)
            return SittuyinRules.IsSquare(index) ? $"{(char)('a' + index % size)}{9 - index / size}"
                : index % size < SittuyinRules.Columns && index / size is 0 or 9 ? $"Waiting place {index % size + 1}" : "Off the board";
        if (game == GameType.Knockabout && size == LudoBoard.Size && index < size * size)
        {
            int r = index / size + 1, c = index % size + 1;
            int kind = KnockaboutRules.Deck.CountCells.ToList().IndexOf(index);
            return index switch
            {
                KnockaboutRules.PileCell => "Card pile",
                KnockaboutRules.HandCell => "Card in hand",
                KnockaboutRules.DrawerCell => "Next to draw",
                KnockaboutRules.SplitCell => "Split Seven in progress",
                _ when kind >= 0 => $"Deck, {KnockaboutRules.CardNames[kind]} cards",
                _ => $"Row {r}, column {c}",
            };
        }
        if (game == GameType.Ludo && size == LudoBoard.Size && index < size * size)
        {
            int r = index / size + 1, c = index % size + 1;
            return index == LudoRules.DiceCell ? "Centre, the die"
                : LudoBoard.SafeCells.Contains(index) ? $"Row {r}, column {c}, safe square"
                : $"Row {r}, column {c}";
        }
        if (game == GameType.Backgammon && size == BackgammonRules.BoardDimension && index < 24)
            return $"Point {index + 1}";
        if (game == GameType.Backgammon && size == BackgammonRules.BoardDimension)
        {
            switch (index)
            {
                case BackgammonRules.XBar: return "X's bar";
                case BackgammonRules.OBar: return "O's bar";
                case BackgammonRules.XOff: return "X's tray";
                case BackgammonRules.OOff: return "O's tray";
                case BackgammonRules.DiceCell: return "Dice";
                case BackgammonRules.CubeCell: return "Doubling cube";
            }
        }
        if (game == GameType.Bao && size == BaoRules.Size && index < size * size)
        {
            if (BaoRules.PitOf(index) is { } pit)
            {
                string side = pit.Player == 0 ? "South" : "North";
                string line = pit.K < 8 ? "inner" : "outer";
                string what = pit.K == BaoRules.Nyumba ? ", nyumba" : pit.K is 0 or 7 ? ", kichwa" : "";
                return $"{BaoRules.PitName(index)}, {side}'s {line} row{what}";
            }
            return index switch
            {
                BaoRules.HandX => "South's seeds in hand",
                BaoRules.HandO => "North's seeds in hand",
                _ => "Not a pit",
            };
        }
        if (game == GameType.Omweso && size >= OmwesoRules.Size && index < size * size)
        {
            if (index < 4 * size)
                return $"{OmwesoRules.PitName(index, size)}, {(index >= 2 * size ? "South" : "North")}'s {(index / size is 1 or 2 ? "inner" : "outer")} row";
            return "Not a pit";
        }
        if (game == GameType.Shogi && size == ShogiRules.Size && index < size * size)
        {
            if (ShogiRules.IsSquare(index)) return ShogiRules.SquareName(index);
            if (ShogiRules.HandOf(index) is { } hand)
                return $"{(hand.Owner == Player.X ? "Black" : "White")}'s hand, {ShogiPieceName(hand.Kind, false)}s";
            return index == ShogiRules.PendingCell ? "Promotion choice" : "Off the board";
        }
        // Go names points as Move History does: no I column, capital letters ("K10").
        if (game == GameType.Go && index < size * size) return GoRules.PointName(index, size);
        int layer = index / (size * size), rest = index % (size * size);
        int row = rest / size, col = rest % size;
        var pos = CoordinateGames.Contains(game) ? $"{(char)('a' + col)}{size - row}" : $"Row {row + 1}, column {col + 1}";
        return layer > 0 ? $"Layer {layer + 1}, {pos}" : pos;
    }

    /// <summary>What is on the cell: "empty", "hidden", "marked X", "White knight", "Black stone", "4 seeds"…</summary>
    public static string Contents(GameType game, Player owner, PieceType piece, int count = 0, bool visible = true)
    {
        if (game == GameType.RainbowTrail && piece == PieceType.Hit && count > 0) return RainbowTrailRules.CardName(count - 1) + " card";
        if (game == GameType.Knockabout && piece == PieceType.Hit && count is > 0 and <= KnockaboutRules.CardKinds)
            return $"{(visible ? KnockaboutRules.CardNames[count - 1] : "A card face down")}, held by {(owner == Player.X ? "X" : owner == Player.O ? "O" : $"player {(int)owner}")}";
        if (game == GameType.Knockabout && piece == PieceType.Mark && visible)
            return count >= 1000 ? $"{count / 1000} steps left" : count > 0 ? (count == 1 ? "1 card" : $"{count} cards")
                : owner == Player.X ? "X" : owner == Player.O ? "O" : $"player {(int)owner}";
        if (piece == PieceType.Hit) return "hit";
        if (piece == PieceType.Miss) return "miss";
        if (game == GameType.Pachisi && piece == PieceType.Pawn)
        {
            // The count holds each player's pieces as two base-5 digits: going out, and coming back.
            var parts = new List<string>();
            for (int i = 1, code = count; i <= 4; i++, code /= 25)
            {
                int n = code % 5 + code / 5 % 5;
                if (n == 0) continue;
                string who = ((Player)i) switch { Player.X => "X", Player.O => "O", var p => $"player {(int)p}" };
                parts.Add(n == 1 ? $"{who} piece" : $"{who} pieces ×{n}");
            }
            return parts.Count == 0 ? "empty" : string.Join(" and ", parts);
        }
        if (game is GameType.Ludo or GameType.Knockabout && piece == PieceType.Pawn)
        {
            // The count holds each player's tokens as one base-5 digit.
            var parts = new List<string>();
            for (int i = 1, code = count; i <= 4; i++, code /= 5)
            {
                int n = code % 5;
                if (n == 0) continue;
                string who = ((Player)i) switch { Player.X => "X", Player.O => "O", var p => $"player {(int)p}" };
                parts.Add(n == 1 ? $"{who} token" : $"{who} tokens ×{n}");
            }
            return parts.Count == 0 ? "empty" : string.Join(" and ", parts);
        }
        if (game == GameType.RainbowTrail && piece == PieceType.Mark) return count == 1 ? "1 card" : $"{count} cards";
        if (game is GameType.SnakesAndLadders or GameType.RainbowTrail && piece == PieceType.Pawn)
        {
            // The count is a bitmask of the players on the square.
            var here = Enumerable.Range(1, PlayerTurns.Max).Where(i => (count & (1 << (i - 1))) != 0)
                .Select(i => ((Player)i) switch { Player.X => "X", Player.O => "O", var p => $"player {(int)p}" }).ToList();
            if (here.Count == 0 && owner != Player.None) here.Add(owner == Player.X ? "X" : owner == Player.O ? "O" : $"player {(int)owner}");
            return here.Count == 0 ? "empty" : string.Join(" and ", here) + (here.Count == 1 ? " token" : " tokens");
        }
        // Only stacking games use the count; other rules keep their own bookkeeping in it (e.g. chess).
        bool counted = game is GameType.Mancala or GameType.ToguzKorgool or GameType.Backgammon or GameType.Bao or GameType.Omweso;
        if (game is GameType.Bao or GameType.Omweso) return count == 0 ? "empty" : count == 1 ? "1 seed" : $"{count} seeds";
        if (!counted) count = 0;
        if (owner == Player.None) return count > 0 ? (count == 1 ? "1 seed" : $"{count} seeds") : "empty";
        if (!visible) return "hidden";
        var side = SideWord(game, owner) ?? owner switch { Player.X => "X", Player.O => "O", _ => $"player {(int)owner}" };
        var what = piece switch
        {
            PieceType.Mark when game is GameType.Gomoku => "stone",
            PieceType.Mark => null,
            PieceType.None => null,
            PieceType.Pawn when game is GameType.Go or GameType.Gomoku or GameType.Othello or GameType.Hex or GameType.Y or GameType.Konane => "stone",
            PieceType.Pawn when game is GameType.ConnectFour => "disc",
            PieceType.Pawn when game is GameType.Draughts or GameType.Alquerque => "man",
            PieceType.Pawn when game is GameType.Fanorona or GameType.LinesOfAction or GameType.Surakarta or GameType.MuTorere or GameType.HasamiShogi or GameType.MakYek or GameType.Yote => "piece",
            PieceType.Pawn when game is GameType.Backgammon => "checker",
            _ when HeritageName(game, piece) is { } name => name,
            _ when PalaceChess.IsPalaceGame(game) => PalaceChess.PieceName(game, piece),
            _ when game is GameType.FoxAndGeese or GameType.BaghChal or GameType.AaduPuli or GameType.HareAndHounds => null,
            PieceType.BlackPeg => "black peg",
            PieceType.WhitePeg => "white peg",
            _ => piece.ToString().ToLowerInvariant(),
        };
        if (game is GameType.FoxAndGeese) return owner == Player.O ? "the fox" : "a goose";
        if (game is GameType.BaghChal or GameType.AaduPuli) return owner == Player.O ? "a tiger" : "a goat";
        if (game is GameType.HareAndHounds) return owner == Player.O ? "the hare" : "a hound";
        if (piece == PieceType.Arrow) return "an arrow (blocked)";
        var label = what is null ? $"marked {side}" : $"{side} {what}";
        return count > 1 ? $"{label} ×{count}" : label;
    }

    /// <summary>What chess's older relatives call their pieces, where it isn't the chess name.</summary>
    private static string? HeritageName(GameType game, PieceType piece) => (game, piece) switch
    {
        (GameType.Shatranj, PieceType.King) => "shah",
        (GameType.Shatranj or GameType.Senterej, PieceType.Queen) => "ferz",
        (GameType.Makruk, PieceType.Queen) => "met",
        (GameType.Makruk, PieceType.Elephant) => "khon",
        (GameType.Shatar, PieceType.Queen) => "bers",
        (GameType.Shatar, PieceType.Bishop) => "camel",
        (GameType.Shatar or GameType.Sittuyin, PieceType.Knight) => "horse",
        (GameType.Sittuyin, PieceType.Queen) => "general",
        (GameType.Sittuyin, PieceType.Rook) => "chariot",
        _ => null,
    };

    /// <summary>The full label, e.g. "e4, White knight".</summary>
    public static string Describe(GameType game, int index, int size, Player owner, PieceType piece, int count = 0, bool visible = true) =>
        CellLooks.For(game)?.Label(index, size, owner, piece, count, visible) ?? (game == GameType.TurnToStone && size == TurnToStoneRules.Size ? TurnToStoneCell(index, owner, piece, count) : null) ?? DominoesState(game, index, size, owner, piece, count, visible) ?? CrazyEightsState(game, index, size, owner, piece, count, visible) ?? GinRummyState(game, index, size, owner, piece, count, visible) ?? CribbageState(game, index, size, owner, piece, count, visible) ?? HeartsState(game, index, size, owner, piece, count, visible) ?? MahjongState(game, index, size, owner, piece, count, visible) ?? WhistState(game, index, size, owner, piece, count, visible) ?? LAttaqueState(game, index, size, owner, piece, count, visible) ?? (game == GameType.Shires && size == ShiresRules.Size ? ShiresCell(index, owner, piece, count) : null) ?? (game == GameType.LetterMaze && size == LetterMazeRules.Size ? LetterMazeCell(index, owner, piece, count) : null) ?? (game == GameType.Concentration && size == ConcentrationRules.Size ? ConcentrationCell(index, owner, piece, count) : null) ?? (game == GameType.Minesweeper && MinesweeperRules.Sizes.Contains(size) ? MinesweeperCell(index, size, piece, count) : null) ?? (game == GameType.Nonogram && NonogramRules.Sizes.Contains(size) ? NonogramCell(index, size, piece, count) : null) ?? (game == GameType.Goofspiel && size == GoofspielRules.Size ? GoofspielCell(index, owner, piece, visible ? count : 0) : null) ?? (game == GameType.LiarsDice && size == LiarsDiceRules.Size ? LiarsDiceCell(index, owner, piece, visible ? count : 0) : null) ?? BackgammonState(game, index, size, owner, count) ?? DiceState(game, index, size, owner, piece, count)
        ?? MarkerState(game, index, size, owner, piece, count) ?? ShogiState(game, index, size, owner, piece, count)
        ?? (game == GameType.Omweso && size >= OmwesoRules.Size && index < size * size && index >= 4 * size ? "Not a pit" : null)
        ?? (game == GameType.Bao && size == BaoRules.Size && index < size * size && BaoRules.PitOf(index) is null && index is not (BaoRules.HandX or BaoRules.HandO) ? "Not a pit" : null)
        ?? $"{Position(game, index, size)}, {Contents(game, owner, piece, count, visible)}";

    /// <summary>Turn to Stone: the thieves and statues by spoke and ring, the sisters and the gold brought home.</summary>
    private static string TurnToStoneCell(int index, Player owner, PieceType piece, int count)
    {
        static string Seat(Player p) => p switch { Player.X => "X", Player.O => "O", _ => PlayerTurns.DefaultName(p) };
        if (TurnToStoneRules.IsFloor(index))
        {
            string what = piece switch
            {
                PieceType.Pawn => $"{Seat(owner)} thief",
                PieceType.King => $"{Seat(owner)} thief with gold",
                PieceType.Statue => count == 0 ? "fallen pillar" : $"statue of {Seat((Player)count)}'s thief",
                _ => "empty",
            };
            return $"{TurnToStoneRules.SpokenName(index)}, {what}";
        }
        return index switch
        {
            TurnToStoneRules.SistersCell => count == 0 ? "The Gorgon sisters, asleep"
                : $"The Gorgon sisters, looking along {(char)('A' + count - 1)} and {(char)('A' + (count - 1 + TurnToStoneRules.Spokes / 2) % TurnToStoneRules.Spokes)}",
            TurnToStoneRules.AnticlockwiseCell => count == 0 ? "The sisters turn clockwise, towards later letters" : "The sisters turn anticlockwise, towards earlier letters",
            TurnToStoneRules.HomeCell => $"X's gold home: {count}",
            TurnToStoneRules.HomeCell + 1 => $"O's gold home: {count}",
            TurnToStoneRules.MoreHomeCell or TurnToStoneRules.MoreHomeCell + 1 => $"{Seat((Player)(index - TurnToStoneRules.MoreHomeCell + 3))}'s points: {count}",
            _ => "Outside the temple",
        };
    }

    /// <summary>Dominoes: the line of play, the hands (face down unless they're yours) and the boneyard.</summary>
    private static string? DominoesState(GameType game, int index, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (game != GameType.Dominoes || size != DominoesRules.Size || index >= size * size) return null;
        string Seat(Player p) => p switch { Player.X => "X", Player.O => "O", _ => $"player {(int)p}" };
        if (DominoesRules.IsChainCell(index))
            return count > 0 ? $"Line of play, {DominoesRules.Name(count)}, played by {Seat(owner)}" : "Line of play, empty";
        if (DominoesRules.IsHandCell(index))
        {
            var holder = DominoesRules.PlayerAt(DominoesRules.HandSeat(index));
            if (piece == PieceType.None) return $"{Seat(holder)}'s hand, empty place";
            return visible ? $"{Seat(holder)}'s hand, {DominoesRules.Name(count)}" : $"{Seat(holder)}'s hand, a tile face down";
        }
        return index switch
        {
            DominoesRules.BoneyardCell => count == 0 ? "Boneyard, empty" : count == 1 ? "Boneyard, 1 tile" : $"Boneyard, {count} tiles",
            _ => "Off the table",
        };
    }

    /// <summary>Crazy Eights: the stock, the top discard, the suit called, the suits to call, and the hands (face down unless they're yours).</summary>
    private static string? CrazyEightsState(GameType game, int index, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (game != GameType.CrazyEights || size != CrazyEightsRules.Size || index >= size * size) return null;
        string Seat(Player p) => p switch { Player.X => "X", Player.O => "O", _ => $"player {(int)p}" };
        if (CrazyEightsRules.IsHandCell(index))
        {
            var holder = CrazyEightsRules.PlayerAt(CrazyEightsRules.HandSeat(index));
            if (piece == PieceType.None) return $"{Seat(holder)}'s hand, empty place";
            return visible ? $"{Seat(holder)}'s hand, {Card.Words(count - 1)}" : $"{Seat(holder)}'s hand, a card face down";
        }
        if (CrazyEightsRules.IsSuitCell(index)) return $"Call {Card.SuitWords[index - CrazyEightsRules.SuitStart]}";
        return index switch
        {
            CrazyEightsRules.StockCell => count == 0 ? "Stock, empty" : count == 1 ? "Stock, 1 card" : $"Stock, {count} cards",
            CrazyEightsRules.DiscardCell => count == 0 ? "Discard pile, empty" : $"Discard pile, {Card.Words(count - 1)} on top",
            CrazyEightsRules.CalledCell => count == 0 ? "No suit called" : $"Suit called: {Card.SuitWords[count - 1]}",
            _ => "Off the table",
        };
    }

    /// <summary>Gin Rummy: the stock, the top discard, the knock spot, and the hands (face down unless they're yours).</summary>
    private static string? GinRummyState(GameType game, int index, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (game != GameType.GinRummy || size != GinRummyRules.Size || index >= size * size) return null;
        if (GinRummyRules.IsHandCell(index))
        {
            string holder = GinRummyRules.HandSeat(index) == 0 ? "X" : "O";
            if (piece == PieceType.None) return $"{holder}'s hand, empty place";
            return visible ? $"{holder}'s hand, {Card.Words(count - 1)}" : $"{holder}'s hand, a card face down";
        }
        return index switch
        {
            GinRummyRules.StockCell => count == 0 ? "Stock, empty" : count == 1 ? "Stock, 1 card" : $"Stock, {count} cards",
            GinRummyRules.DiscardCell => count == 0 ? "Discard pile, empty" : $"Discard pile, {Card.Words(count - 1)} on top",
            GinRummyRules.KnockCell => "Knock: discard here to end the hand",
            _ => "Off the table",
        };
    }

    /// <summary>Cribbage: the hands, the cards played, the stock, starter and crib, the count, and the pegs.</summary>
    private static string? CribbageState(GameType game, int index, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (game != GameType.Cribbage || size != CribbageRules.Size || index >= size * size) return null;
        if (CribbageRules.IsHandCell(index))
        {
            string holder = CribbageRules.HandSeat(index) == 0 ? "X" : "O";
            if (piece == PieceType.None) return $"{holder}'s hand, empty place";
            return visible ? $"{holder}'s hand, {Card.Words(count - 1)}" : $"{holder}'s hand, a card face down";
        }
        if (CribbageRules.IsPlayedCell(index))
        {
            string holder = (index - CribbageRules.PlayedStart) / CribbageRules.PlayedSlots == 0 ? "X" : "O";
            return piece == PieceType.None ? $"{holder}'s cards played, empty place" : $"{holder}'s cards played, {Card.Words(count - 1)}";
        }
        if (index >= CribbageRules.CribShowStart && index < CribbageRules.CribShowStart + 4)
            return piece == PieceType.None ? "Crib shown, empty place" : $"Crib shown, {Card.Words(count - 1)}";
        if (index >= CribbageRules.PegStart && index < CribbageRules.PegStart + 4)
        {
            int seat = (index - CribbageRules.PegStart) / 2;
            bool back = (index - CribbageRules.PegStart) % 2 == 1;
            return $"{(seat == 0 ? "X" : "O")}'s {(back ? "back" : "front")} peg, {count - 1}";
        }
        return index switch
        {
            CribbageRules.StockCell => count == 1 ? "Stock, 1 card" : $"Stock, {count} cards",
            CribbageRules.StarterCell => count == 0 ? "Starter, not cut yet" : $"Starter, {Card.Words(count - 1)}",
            CribbageRules.CribCell => count == 0 ? "Crib, empty" : count == 1 ? "Crib, 1 card face down" : $"Crib, {count} cards face down",
            CribbageRules.PlayCell => "Play a card here",
            _ => "Off the table",
        };
    }

    /// <summary>Whist and Spades: the hands (face down unless they're yours), the trick, the tricks won, and the trump card or the bids.</summary>
    private static string? WhistState(GameType game, int index, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (game is not (GameType.Whist or GameType.Spades or GameType.Baloot or GameType.Belot) || size != WhistRules.Size || index >= size * size) return null;
        string Seat(int s) => s switch { 0 => "X", 1 => "O", _ => $"player {s + 1}" };
        if (WhistRules.IsHandCell(index))
        {
            string holder = Seat(WhistRules.HandSeat(index));
            if (piece == PieceType.None) return $"{holder}'s hand, empty place";
            return visible ? $"{holder}'s hand, {Card.Words(count - 1)}" : $"{holder}'s hand, a card face down";
        }
        if (WhistRules.IsTrickCell(index))
        {
            string who = Seat(index - WhistRules.TrickStart);
            return piece == PieceType.None ? $"Trick, {who}'s place, empty" : $"Trick, {who} played {Card.Words(count - 1)}";
        }
        if (index >= WhistRules.WonStart && index < WhistRules.WonStart + 4)
            return $"{Seat(index - WhistRules.WonStart)}'s tricks won: {count}";
        if (game == GameType.Belot)
            return index >= BelotRules.BidStart && index < BelotRules.BidStart + 4 && piece != PieceType.None
                ? $"{Seat(index - BelotRules.BidStart)}: {BelotRules.BidWords(count - 1)}"
                : index == BelotRules.DealSpot ? "The deal" : "Off the table";
        if (game == GameType.Baloot)
            return index >= BalootRules.BidStart && index < BalootRules.BidStart + 4 && piece != PieceType.None
                ? $"{Seat(index - BalootRules.BidStart)}: {BalootRules.BidWords(count - 1)}"
                : index == BalootRules.UpCardCell && piece != PieceType.None ? $"Turned-up card, {Card.Words(count - 1)}"
                : index == BalootRules.DealSpot ? "The deal" : "Off the table";
        if (game == GameType.Spades)
            return index >= SpadesRules.BidStart && index < SpadesRules.BidStart + 4 && piece != PieceType.None
                ? $"{Seat(index - SpadesRules.BidStart)} bid {(count == 1 ? "nil" : $"{count - 1}")}"
                : index == SpadesRules.DealSpot ? "The deal" : "Off the table";
        return index == WhistRules.TrumpCardCell ? (piece == PieceType.None ? "Trump card, taken up" : $"Trump card, {Card.Words(count - 1)}") : "Off the table";
    }

    /// <summary>Mahjong: the hands (face down unless they're yours), the discards, the sets on the table, the flowers and the wall.</summary>
    private static string? MahjongState(GameType game, int index, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (game != GameType.Mahjong || size != MahjongRules.Size || index >= size * size) return null;
        string Seat(int s) => MahjongRules.SeatName(s);
        string Tile(int c) => MahjongTile.Name(c - 1);
        if (MahjongRules.IsHandCell(index))
        {
            string holder = Seat(MahjongRules.HandSeat(index));
            if (piece == PieceType.None) return $"{holder}'s hand, empty place";
            return visible ? $"{holder}'s hand, {Tile(count)}" : $"{holder}'s hand, a tile face down";
        }
        if (piece == PieceType.None) return index == MahjongRules.DiscardSpot ? "Discard here" : "Off the table";
        if (MahjongRules.IsDiscardCell(index))
            return $"{Seat((index - MahjongRules.DiscardStart) / MahjongRules.DiscardSlots)}'s discards, {Tile(count)}";
        if (MahjongRules.IsMeldCell(index))
            return $"{Seat((index - MahjongRules.MeldStart) / MahjongRules.MeldSlots)}'s sets on the table, {Tile(count)}";
        if (MahjongRules.IsFlowerCell(index))
            return $"{Seat((index - MahjongRules.FlowerStart) / MahjongRules.FlowerSlots)}'s flowers and seasons, {Tile(count)}";
        return index == MahjongRules.WallCell ? $"The wall: {Counted.Of(count, "tile")} left" : "Off the table";
    }

    /// <summary>Hearts: the hands (face down unless they're yours), the trick, the tricks won and the pass spot.</summary>
    private static string? HeartsState(GameType game, int index, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (game != GameType.Hearts || size != HeartsRules.Size || index >= size * size) return null;
        string Seat(int s) => s switch { 0 => "X", 1 => "O", _ => $"player {s + 1}" };
        if (HeartsRules.IsHandCell(index))
        {
            string holder = Seat(HeartsRules.HandSeat(index));
            if (piece == PieceType.None) return $"{holder}'s hand, empty place";
            return visible ? $"{holder}'s hand, {Card.Words(count - 1)}" : $"{holder}'s hand, a card face down";
        }
        if (HeartsRules.IsTrickCell(index))
        {
            string who = Seat(index - HeartsRules.TrickStart);
            return piece == PieceType.None ? $"Trick, {who}'s place, empty" : $"Trick, {who} played {Card.Words(count - 1)}";
        }
        if (index >= HeartsRules.WonStart && index < HeartsRules.WonStart + 4)
            return $"{Seat(index - HeartsRules.WonStart)}'s tricks won: {count}";
        return index == HeartsRules.PassCell ? (count == 0 ? "Pass cards here" : $"Cards passed: {count}") : "Off the table";
    }

    /// <summary>A Shogi piece's English name: "silver", "promoted silver", "dragon" (promoted rook), "horse" (promoted bishop).</summary>
    public static string ShogiPieceName(int kind, bool promoted) => (kind, promoted) switch
    {
        (ShogiRules.R, true) => "dragon",
        (ShogiRules.B, true) => "horse",
        (ShogiRules.P, true) => "tokin",
        _ => (promoted ? "promoted " : "") + ShogiRules.PieceOf(kind) switch
        {
            PieceType.Silver => "silver",
            PieceType.Gold => "gold",
            var p => p.ToString().ToLowerInvariant(),
        },
    };

    /// <summary>Shogi: squares with promoted pieces, the hands' counts, and the promotion waiting for a choice.</summary>
    private static string? ShogiState(GameType game, int index, int size, Player owner, PieceType piece, int count)
    {
        if (game != GameType.Shogi || size != ShogiRules.Size || index >= size * size) return null;
        string side = owner == Player.X ? "Black" : "White";
        if (ShogiRules.IsSquare(index))
        {
            if (owner == Player.None) return $"{ShogiRules.SquareName(index)}, empty";
            int kind = Array.IndexOf(new[] { PieceType.None, PieceType.Pawn, PieceType.Lance, PieceType.Knight, PieceType.Silver, PieceType.Gold, PieceType.Bishop, PieceType.Rook, PieceType.King }, piece);
            return $"{ShogiRules.SquareName(index)}, {side} {ShogiPieceName(kind, count == 1)}";
        }
        if (ShogiRules.HandOf(index) is { } hand)
        {
            string who = hand.Owner == Player.X ? "Black" : "White", name = ShogiPieceName(hand.Kind, false);
            return owner == Player.None || count == 0 ? $"{who}'s hand, no {name}s" : $"{who}'s hand, {count} {name}{(count == 1 ? "" : "s")}";
        }
        if (index == ShogiRules.PendingCell && count > 0) return $"Promotion choice waiting for the piece on {ShogiRules.SquareName(count - 1)}";
        return "Off the board";
    }

    private static HuntBoard TigerGame(GameType game) => game == GameType.BaghChal ? BaghChalRules.Layout : AaduPuliRules.Layout;

    /// <summary>
    /// Cells a game uses for its own bookkeeping (extra-turn markers, counters, locks) read as what
    /// they mean, and Mancala's pits and stores by name, instead of "hit", "marked X" or "seeds".
    /// </summary>
    private static string? MarkerState(GameType game, int index, int size, Player owner, PieceType piece, int count)
    {
        string who = SideWord(game, owner) ?? (owner == Player.O ? "O" : "X");
        static string Seeds(int n) => n == 0 ? "empty" : n == 1 ? "1 seed" : $"{n} seeds";
        switch (game)
        {
            case GameType.Ur when size == UrRules.BoardDimension:
                return UrCell(index, owner, count);
            case GameType.Puluc when size == PulucRules.Size:
                return PulucCell(index, owner, count);
            case GameType.Lasca when size == LascaRules.Size:
                return LascaCell(index, owner, count);
            case GameType.Camelot when size == CamelotRules.Size:
                return CamelotCell(index, owner, piece);
            case GameType.Klondike when size == KlondikeRules.Size:
                return KlondikeCell(index, owner, count);
            case GameType.FreeCell when size == FreeCellRules.Size:
                return FreeCellCell(index, owner, count);
            case GameType.Spider when size == SpiderRules.Size:
                return SpiderCell(index, owner, count);
            case GameType.Pyramid when size == PyramidRules.Size:
                return PyramidCell(index, owner, count);
            case GameType.Golf when size == GolfRules.Size:
                return GolfCell(index, owner, count);
            case GameType.MahjongSolitaire when size == MahjongSolitaireRules.Size:
                if (!MahjongSolitaireRules.IsSlot(index)) return "Empty space";
                return owner == Player.None || count <= 0
                    ? $"{MahjongSolitaireRules.PlaceName(index)}, taken"
                    : $"{MahjongSolitaireRules.PlaceName(index)}, {MahjongTile.Name(count - 1)}";
            case GameType.PegSolitaire when size == PegSolitaireRules.Size:
                if (!PegSolitaireRules.IsHole(1, index)) return "Not a hole";
                return $"{PegSolitaireRules.HoleName(index)}, {(owner == Player.None ? "empty" : "peg")}";
            case GameType.Pegbridge when size == PegbridgeRules.Size:
            {
                if (!PegbridgeRules.IsHole(index)) return "Not a hole";
                string name = PegbridgeRules.HoleName(index);
                if (owner == Player.None)
                {
                    string edge = !PegbridgeRules.MayUse(index, Player.O) ? ", Red's edge" : !PegbridgeRules.MayUse(index, Player.X) ? ", Black's edge" : "";
                    return $"{name}{edge}, empty";
                }
                int links = System.Numerics.BitOperations.PopCount((uint)count);
                return $"{name}, {who} peg{(links == 0 ? "" : links == 1 ? ", 1 link" : $", {links} links")}";
            }
            case GameType.Threeways when size == ThreewaysRules.Size:
                if (!ThreewaysRules.IsPoint(index)) return "Not a point";
                var place = ThreewaysRules.Corner(index) != 0 ? ", a corner" : ThreewaysRules.Edge(index) != 0 ? ", on a side" : "";
                return $"{ThreewaysRules.PointName(index)}{place}, {(owner == Player.None ? "empty" : who + " stone")}";
            case GameType.Y when size == YRules.Side:
                return !YRules.IsPoint(index) ? "Not a point"
                    : $"{YRules.PointName(index)}, {(owner == Player.None ? "empty" : who + " stone")}";
            case GameType.Overboard when size == OverboardRules.Size:
                return !OverboardRules.IsHole(index) ? "Not a hole"
                    : $"{OverboardRules.HoleName(index)}, {(owner == Player.None ? "empty" : who + " marble")}";
            case GameType.Outbreak when size == OutbreakRules.Size:
                return !OutbreakRules.IsSquare(index) ? "Not a square"
                    : $"{OutbreakRules.SquareName(index)}, {(owner == Player.None ? "empty" : who)}";
            case GameType.Patolli when size == PatolliRules.Size:
                return PatolliCell(index, owner, count);
            case GameType.Senet when size == SenetRules.BoardDimension:
                return SenetCell(index, owner, count);
            case GameType.Goose when size == GooseRules.BoardDimension:
                return GooseCell(index, owner, count);
            case GameType.LandlordsGame when size == LandlordsGameRules.Size:
                return LandlordCell(index, owner, count);
            case GameType.Fourfold when size == FourfoldRules.Size:
            {
                int traits = count - 1;
                if (index == FourfoldRules.HandCell) return traits < 0 ? "No piece in hand" : $"In hand, to place: {FourfoldRules.Describe(traits)}";
                if (index == FourfoldRules.GiverCell) return owner == Player.None ? "Nobody is choosing" : "Choosing a piece next";
                if (FourfoldRules.IsBoardSquare(index)) return traits < 0 ? $"{FourfoldRules.SquareName(index)}, empty" : $"{FourfoldRules.SquareName(index)}, {FourfoldRules.Describe(traits)}";
                return traits < 0 ? "Played" : $"Waiting: {FourfoldRules.Describe(traits)}";
            }
            case GameType.Hedgerow when size == HedgerowRules.Size:
                if (HedgerowRules.IsSquare(index))
                    return owner == Player.None ? HedgerowRules.SquareName(index) : $"{HedgerowRules.SquareName(index)}, {SideWord(GameType.Hedgerow, owner)}'s pawn";
                if (HedgerowRules.IsGap(index)) return owner == Player.None ? "Gap: plant a hedge here" : $"Hedge, planted by {SideWord(GameType.Hedgerow, owner)}";
                return owner == Player.None ? "Crossing" : $"Hedge, planted by {SideWord(GameType.Hedgerow, owner)}";
            case GameType.Focus when size == FocusRules.Size:
                return FocusCell(index, owner, count);
            case GameType.Sprouts when size == SproutsRules.Size:
                if (!SproutsRules.IsPaper(index)) return "";
                if (owner == Player.None) return "Paper";
                if (piece == PieceType.Pawn) { int lines = count % 4; return $"Spot {count / 4}, {lines} line{(lines == 1 ? "" : "s")}, {3 - lines} left"; }
                return piece == PieceType.Hit ? "The line being drawn" : $"A line drawn by {(owner == Player.X ? "the first player" : "the second player")}";
            case GameType.UltimateTicTacToe when size == UltimateTicTacToeRules.Size:
            {
                int b = UltimateTicTacToeRules.BoardOf(index), s = UltimateTicTacToeRules.SquareOf(index);
                var where = $"{UltimateTicTacToeRules.NameOfSquare(b)} board, {UltimateTicTacToeRules.NameOfSquare(s)} square";
                return owner == Player.None ? $"Empty, {where}" : $"{(owner == Player.X ? "X" : "O")}, {where}";
            }
            case GameType.SwingsAndRoundabouts when size == SwingsAndRoundaboutsRules.Size:
                return RoadCell(index, count);
            case GameType.SixFeathers when size == SixFeathersRules.Size:
                return SixFeathersCell(index, count);
            case GameType.KnowYourOnions when size == KnowYourOnionsRules.Size:
                return KnowYourOnionsRules.DescribeCell(index, owner, piece, count);
            case GameType.Timberstack when size == TimberstackRules.Size:
                if (TimberstackRules.IsTower(index))
                    return $"Level {TimberstackRules.LevelOf(index) + 1}, {TimberstackRules.PlaceName(index)} {(piece == PieceType.None ? "place, empty" : "block")}";
                if (index == TimberstackRules.HandCell) return piece == PieceType.None ? "" : "The pulled block, to lay on top";
                return index == TimberstackRules.StackCell ? "The table" : "";
            case GameType.Carrom when size == CarromRules.Size:
                return CarromCell(index, owner, piece, count);
            case GameType.Farkle when size == FarkleRules.Size:
                return FarkleCell(index, owner, piece, count);
            case GameType.Nim when size == NimRules.Size:
                if (index == NimRules.LastCell) return owner == Player.None ? "Nobody has taken yet" : $"{(owner == Player.X ? "X" : "O")} took last";
                return owner == Player.None ? "Empty" : $"Heap {index / NimRules.Size + 1}, match {index % NimRules.Size + 1}";
            case GameType.ShutTheBox when size is 10 or 13:
            {
                int tiles = size - 1;
                static string Who(Player p) => p switch { Player.X => "X", Player.O => "O", _ => $"player {(int)p}" };
                if (index < tiles) return $"Tile {index + 1}, {(count == ShutTheBoxRules.Shut ? "shut" : count == ShutTheBoxRules.Picked ? "picked" : "open")}";
                if (index == size || index == size + 1) return piece == PieceType.None ? $"Die {index - size + 1}, not rolled" : $"Die {index - size + 1}, showing {count}";
                if (index == size + 2) return owner == Player.None ? "The dice cup" : count >= ShutTheBoxRules.Choosing ? $"{Who(owner)} rolled {count % ShutTheBoxRules.Choosing}: shut tiles adding up to it" : $"{Who(owner)} to roll";
                if (index >= 2 * size && index < 2 * size + 4)
                    return piece == PieceType.King ? $"{Who(owner)}'s score: {count}" : $"Player {index - 2 * size + 1}'s score: not played yet";
                return "Empty space";
            }
            case GameType.Yacht when size is YachtRules.ClassicSize or YachtRules.ModernSize:
                return YachtCell(index, size, owner, piece, count);
            case GameType.Mancala when size is MancalaRules.BoardDimension or 5 or (>= MancalaRules.OhvalhuBoardDimension and <= MancalaRules.AnywoliBoardDimension):
            case GameType.ToguzKorgool when size == ToguzKorgoolRules.BoardDimension:
            {
                int pits = MancalaRules.PitsFor(size), ring = MancalaRules.RingFor(size);
                if (index < pits) return $"X's pit {index + 1}, {Seeds(count)}";
                if (index == pits) return $"X's store, {Seeds(count)}";
                if (index < 2 * pits + 1) return $"O's pit {index - pits}, {Seeds(count)}";
                if (index == 2 * pits + 1) return $"O's store, {Seeds(count)}";
                if (index == ring && owner != Player.None) return $"{who} goes again";
                if (game == GameType.ToguzKorgool && (index == ring + 1 || index == ring + 2) && count > 0)
                {
                    int pit = count - 1; // X's tuzdyk is on O's row, O's on X's
                    return index == ring + 1 ? $"X's tuzdyk: O's pit {pit - pits}" : $"O's tuzdyk: X's pit {pit + 1}";
                }
                return "Not in play";
            }
            case GameType.DotsAndBoxes when index == DotsAndBoxesRules.ExtraTurnCell && piece == PieceType.Hit:
                return $"{Position(game, index, size)}, {who} completed a box and goes again";
            case GameType.Chamgonu when size == NineMensMorrisRules.BoardDimension && !NineMensMorrisRules.Points.Contains(index):
                return index switch
                {
                    NineMensMorrisRules.XPlacedCell => $"Black has placed {count} of {MorabarabaRules.Cows} pieces",
                    NineMensMorrisRules.OPlacedCell => $"White has placed {count} of {MorabarabaRules.Cows} pieces",
                    NineMensMorrisRules.RemoveMarkerCell when owner != Player.None => $"{who} must take one of the other side's pieces",
                    NineMensMorrisRules.QuietMovesCell => count == 1 ? "1 move without a mill" : $"{count} moves without a mill",
                    _ => "Not a point",
                };
            case GameType.Morabaraba when size == NineMensMorrisRules.BoardDimension && !NineMensMorrisRules.Points.Contains(index):
                return index switch
                {
                    NineMensMorrisRules.XPlacedCell => $"Dark has placed {count} of {MorabarabaRules.Cows} cows",
                    NineMensMorrisRules.OPlacedCell => $"Light has placed {count} of {MorabarabaRules.Cows} cows",
                    NineMensMorrisRules.RemoveMarkerCell when owner != Player.None => $"{who} must shoot one of the other side's cows",
                    NineMensMorrisRules.QuietMovesCell => count == 1 ? "1 move without a mill" : $"{count} moves without a mill",
                    _ => "Not a point",
                };
            case GameType.Shax when size == NineMensMorrisRules.BoardDimension && !NineMensMorrisRules.Points.Contains(index):
                return index switch
                {
                    NineMensMorrisRules.XPlacedCell => $"Dark has placed {count} of {ShaxRules.MenEach} men",
                    NineMensMorrisRules.OPlacedCell => $"Light has placed {count} of {ShaxRules.MenEach} men",
                    NineMensMorrisRules.RemoveMarkerCell when owner != Player.None => $"{who} must take one of the other side's men",
                    NineMensMorrisRules.QuietMovesCell => count == 1 ? "1 move without a capture" : $"{count} moves without a capture",
                    ShaxRules.FirstLineCell when owner != Player.None => $"{who} made the first line of three",
                    _ => "Not a point",
                };
            case GameType.NineMensMorris when size == NineMensMorrisRules.BoardDimension && !NineMensMorrisRules.Points.Contains(index):
                return index switch
                {
                    NineMensMorrisRules.XPlacedCell => $"X has placed {count} of {NineMensMorrisRules.MenPerPlayer} men",
                    NineMensMorrisRules.OPlacedCell => $"O has placed {count} of {NineMensMorrisRules.MenPerPlayer} men",
                    NineMensMorrisRules.RemoveMarkerCell when owner != Player.None => $"{who} must remove one of the other side's men",
                    NineMensMorrisRules.QuietMovesCell => count == 1 ? "1 move without a mill" : $"{count} moves without a mill",
                    _ => "Not a point",
                };
            case GameType.FoxAndGeese when size == FoxAndGeeseRules.Size && !FoxAndGeeseRules.IsPoint(index):
                return index == FoxAndGeeseRules.ChainCell && count > 0 ? "The fox must keep jumping"
                    : index == FoxAndGeeseRules.QuietCell && count > 0 ? (count == 1 ? "1 move without a capture or a goose moving up" : $"{count} moves without a capture or a goose moving up")
                    : "Not a point";
            case GameType.BaghChal or GameType.AaduPuli when size == BaghChalRules.BoardDimension && !TigerGame(game).IsPoint(index):
            {
                int goats = game == GameType.BaghChal ? BaghChalRules.GoatCount : AaduPuliRules.GoatCount;
                return index switch
                {
                    BaghChalRules.PlacedCell => count >= goats ? $"All {goats} goats placed" : $"Goats still to place: {goats - count}",
                    BaghChalRules.TakenCell => count == 0 ? "No goats taken" : count == 1 ? "1 goat taken" : $"{count} goats taken",
                    BaghChalRules.QuietCell when count > 0 => count == 1 ? "1 move without a capture" : $"{count} moves without a capture",
                    BaghChalRules.TurnCell => count == 1 ? "Tigers to move" : "Goats to move",
                    _ => "Not a point",
                };
            }
            case GameType.HareAndHounds when size == HareAndHoundsRules.Size && !HareAndHoundsRules.IsPoint(index):
                return index switch
                {
                    HareAndHoundsRules.TurnCell => count == 1 ? "Hare to move" : "Hounds to move",
                    HareAndHoundsRules.StallCell when count > 0 => count == 1
                        ? "Hounds: 1 move straight up or down"
                        : $"Hounds: {Counted.Of(count, "move")} in a row straight up or down ({HareAndHoundsRules.StallLimit} lets the hare win)",
                    _ => "Not a point",
                };
            case GameType.Surakarta when size == SurakartaRules.Size && !SurakartaRules.IsPoint(index):
                return index switch
                {
                    SurakartaRules.TurnCell => count == 1 ? "Black to move" : "White to move",
                    SurakartaRules.QuietCell when count > 0 => count == 1 ? "1 move without a capture" : $"{count} moves without a capture",
                    _ => "Not a point",
                };
            case GameType.Yote when size == YoteRules.Size && !YoteRules.IsSquare(index):
                return index switch
                {
                    YoteRules.TurnCell => count == 1 ? "Sticks to move" : "Pebbles to move",
                    YoteRules.QuietCell when count > 0 => count == 1 ? "1 move without a capture" : $"{count} moves without a capture",
                    YoteRules.RemoveCell when count > 0 => $"The piece on {Position(game, count - 1, size)} must take a second piece",
                    YoteRules.HandX => count == 1 ? "Pebbles' hand: 1 pebble" : $"Pebbles' hand: {count} pebbles",
                    YoteRules.HandO => count == 1 ? "Sticks' hand: 1 stick" : $"Sticks' hand: {count} sticks",
                    _ => "Off the board",
                };
            case GameType.HasamiShogi when size == HasamiShogiRules.Size && !HasamiShogiRules.IsSquare(index):
                return index switch
                {
                    HasamiShogiRules.TurnCell => count == 1 ? "White to move" : "Black to move",
                    HasamiShogiRules.QuietCell when count > 0 => count == 1 ? "1 move without a capture" : $"{count} moves without a capture",
                    _ => "Not a square",
                };
            case GameType.MakYek when size == MakYekRules.Size && !MakYekRules.IsSquare(index):
                return index switch
                {
                    SandwichRules.TurnCell => count == 1 ? "Black to move" : "White to move",
                    SandwichRules.QuietCell when count > 0 => count == 1 ? "1 move without a capture" : $"{count} moves without a capture",
                    _ => "Not a square",
                };
            case GameType.Amazons when size == AmazonsRules.Size && !AmazonsRules.IsSquare(index):
                return index switch
                {
                    AmazonsRules.TurnCell => count == 1 ? "Black to move" : "White to move",
                    AmazonsRules.ArrowCell when count > 0 => $"The queen on {Position(game, count - 1, size)} must fire an arrow",
                    _ => "Not a square",
                };
            case GameType.LinesOfAction when size == LinesOfActionRules.Size && !LinesOfActionRules.IsSquare(index):
                return index switch
                {
                    LinesOfActionRules.TurnCell => count == 1 ? "White to move" : "Black to move",
                    LinesOfActionRules.QuietCell when count > 0 => count == 1 ? "1 move without a capture" : $"{count} moves without a capture",
                    _ => "Not a square",
                };
            case GameType.Fanorona when size == FanoronaRules.Size && !FanoronaRules.Grid.IsPoint(index):
                return index switch
                {
                    FanoronaRules.ChainCell when count > 0 => $"The piece on {Position(game, count - 1, size)} may capture again",
                    FanoronaRules.ChoiceCell when count > 0 => "Pick approach or withdrawal",
                    FanoronaRules.TurnCell => count == 1 ? "Black to move" : "White to move",
                    FanoronaRules.QuietCell when count > 0 => count == 1 ? "1 move without a capture" : $"{count} moves without a capture",
                    _ => "Not a point",
                };
            case GameType.Konane when !KonaneRules.IsPoint(index, size):
                return index == KonaneRules.TurnCell ? (count == 1 ? "White to move" : "Black to move") : "Not a point";
            case GameType.Kolowis when size == KolowisRules.BoardDimension:
                if (KolowisRules.Grid.IsPoint(index))
                    return $"{KolowisRules.PointName(index)}, {(owner == Player.None ? "empty" : owner == Player.X ? "X piece" : "O piece")}";
                return index switch
                {
                    JumpChainRules.ChainCell when count > 0 => $"The piece on {KolowisRules.PointName(count - 1)} must keep jumping",
                    JumpChainRules.QuietCell when count > 0 => count == 1 ? "1 move without a capture" : $"{count} moves without a capture",
                    JumpChainRules.TurnCell => count == 1 ? "O to move" : "X to move",
                    _ => "Not a point",
                };
            case GameType.Alquerque when size == AlquerqueRules.BoardDimension && !AlquerqueRules.Grid.IsPoint(index):
                return index switch
                {
                    AlquerqueRules.ChainCell when count > 0 => $"The piece on {Position(game, count - 1, size)} must keep jumping",
                    AlquerqueRules.QuietCell when count > 0 => count == 1 ? "1 move without a capture" : $"{count} moves without a capture",
                    AlquerqueRules.TurnCell => count == 1 ? "O to move" : "X to move",
                    _ => "Not a point",
                };
            case GameType.CodeBreaker when piece == PieceType.Hit:
                if (index == CodeBreakerRules.LockCell) return "Secret code locked";
                if (index % CodeBreakerRules.RowSize == CodeBreakerRules.SubmittedMarkerColumn && index < CodeBreakerRules.SecretCodeStart)
                    return $"Row {index / CodeBreakerRules.RowSize + 1}, guess scored";
                return null;
            default:
                return null;
        }
    }

    /// <summary>
    /// The Landlord's Game: each space by name with its price or cost, who holds it and who stands on it
    /// ("Lot 6, $60, rent $6, X's, O here"); the dice, whose turn, the treasury and each player's purse.
    /// The cells keeping rounds, notes, tickets and jail are read through the purse.
    /// </summary>
    private static string CarromCell(int index, Player owner, PieceType piece, int count)
    {
        int row = index / CarromRules.Size, col = index % CarromRules.Size;
        string Mm(double v) => $"{Math.Round(v / 10.0, 1)} cm";
        if (col == 25 && row < CarromRules.Coins)
        {
            string what = row == CarromRules.Queen ? "The queen" : row < CarromRules.PerSide ? $"White coin {row + 1}" : $"Black coin {row - CarromRules.PerSide + 1}";
            if (piece == PieceType.None || count >= CarromRules.Pocketed) return $"{what}, pocketed";
            var (x, y) = CarromRules.DecodePos(count);
            return $"{what}, {Mm(x)} across and {Mm(y)} up from the centre";
        }
        if (index == CarromRules.StrikerCell)
            return owner == Player.None ? "The striker" : $"The striker, on {(owner == Player.X ? "White" : "Black")}'s baseline at {Mm(CarromRules.DecodePos(count).X)}";
        if (row is 25 or 26 && col < CarromRules.BaselineSpots) return $"{(row == 25 ? "White" : "Black")}'s baseline, spot {col + 1}";
        if (row < CarromRules.AimGrid && col < CarromRules.AimGrid)
        {
            var (x, y) = CarromRules.AimPoint(row, col);
            return $"Aim at {Mm(x)} across, {Mm(y)} up";
        }
        return "Empty space";
    }

    private static string ShiresCell(int index, Player owner, PieceType piece, int count)
    {
        static string Name(Player p) => p switch { Player.X => "X", Player.O => "O", _ => $"player {(int)p}" };
        int row = index / ShiresRules.Size, col = index % ShiresRules.Size;
        if (row < ShiresRules.Area && col < ShiresRules.Area)
        {
            if (count == 0) return $"Map {row + 1}-{col + 1}, empty";
            int type = (count % 1000 - 1) / 4, turn = (count % 1000 - 1) % 4, warden = count / 1000 - 1;
            string text = $"Map {row + 1}-{col + 1}: {ShiresRules.Tiles[type].Name}";
            return warden >= 0 ? $"{text}, {Name(owner)}'s {(warden < ShiresRules.Tiles[type].Segments.Length ? "warden on" : "farmer in")} {ShiresRules.SegmentName(type, turn, warden)}" : text;
        }
        if (index == ShiresRules.HandCell) return count > 0 ? $"Tile in hand: {ShiresRules.Tiles[count - 1].Name}" : "No tile in hand";
        if (row == ShiresRules.PointsRow && owner != Player.None) return $"{Name(owner)}: {count} {(count == 1 ? "point" : "points")}";
        if (row == ShiresRules.WardensRow && owner != Player.None) return $"{Name(owner)}: {count} {(count == 1 ? "warden" : "wardens")} left";
        return "Empty";
    }

    private static string LetterMazeCell(int index, Player owner, PieceType piece, int count)
    {
        static string Name(Player p) => p switch { Player.X => "X", Player.O => "O", _ => $"player {(int)p}" };
        int row = index / LetterMazeRules.Size, col = index % LetterMazeRules.Size;
        if (row < LetterMazeRules.StateRow)
            return piece switch
            {
                PieceType.Pawn => $"Letter {row + 1}-{col + 1}: {LetterMazeRules.Face(count % 100)}",
                PieceType.Hit => $"Letter {row + 1}-{col + 1}: {LetterMazeRules.Face(count % 100)}, letter {count / 100} of the word",
                _ => "Empty",
            };
        if (row == LetterMazeRules.WordRow && count > 0) return $"A letter of the last word: {LetterMazeRules.Face(count)}";
        if (row == LetterMazeRules.PointsRow && owner != Player.None) return $"{Name(owner)}: {count} {(count == 1 ? "point" : "points")}";
        if (index == LetterMazeRules.LastCell && piece == PieceType.Mark) return $"{Name(owner)} scored {count - 1}";
        if (index == LetterMazeRules.LastCell && piece == PieceType.Hit) return $"{Name(owner)}'s word wasn't in the list";
        return "Empty";
    }

    private static string ConcentrationCell(int index, Player owner, PieceType piece, int count)
    {
        static string Name(Player p) => p switch { Player.X => "X", Player.O => "O", _ => $"player {(int)p}" };
        int row = index / ConcentrationRules.Size, col = index % ConcentrationRules.Size;
        if (row < ConcentrationRules.StateRow)
            return piece switch
            {
                PieceType.Revealed => $"Card {row + 1}-{col + 1}: the {Card.Words(count - 1)}",
                PieceType.Pawn => $"Card {row + 1}-{col + 1}, face down, not yet seen",
                PieceType.Hit => $"Card {row + 1}-{col + 1}, face down, seen before",
                _ => "Empty",
            };
        if (row == ConcentrationRules.PairsRow && owner != Player.None) return $"{Name(owner)}: {count} {(count == 1 ? "pair" : "pairs")}";
        if (index == ConcentrationRules.LastPairCell && piece != PieceType.None) return $"{Name(owner)} took the {Card.Name(count / 100)} and {Card.Name(count % 100 - 1)}";
        return "Empty";
    }

    private static string MinesweeperCell(int index, int size, PieceType piece, int count)
    {
        if (!MinesweeperRules.InField(index, size)) return "Off the field";
        string at = $"{(char)('A' + index % size % 26)}{(index % size >= 26 ? "'" : "")}{index / size + 1}";
        return piece switch
        {
            PieceType.Pawn => count == 0 ? $"{at}, clear" : $"{at}, {count}",
            PieceType.Mark => $"{at}, flagged",
            PieceType.Hit => count == 1 ? $"{at}, the mine that went off" : $"{at}, a mine",
            PieceType.Miss => $"{at}, flagged wrongly",
            _ => $"{at}, covered",
        };
    }

    private static string NonogramCell(int index, int size, PieceType piece, int count)
    {
        int k = NonogramRules.ClueSpace(size), r = index / size, c = index % size;
        if (NonogramRules.IsClue(index, size))
        {
            if (piece == PieceType.None) return "Empty";
            string line = r < k ? $"Column {c - k + 1}" : $"Row {r - k + 1}";
            return $"{line} clue: {count % NonogramRules.Done}{(count >= NonogramRules.Done ? ", matched" : "")}";
        }
        if (!NonogramRules.IsSquare(index, size)) return "Empty";
        string at = $"Row {r - k + 1}, column {c - k + 1}";
        return piece switch { PieceType.Pawn => $"{at}, filled", PieceType.Miss => $"{at}, crossed", _ => $"{at}, blank" };
    }

    private static string GoofspielCell(int index, Player owner, PieceType piece, int count)
    {
        static string Name(Player p) => p switch { Player.X => "X", Player.O => "O", _ => $"player {(int)p}" };
        string Card(int v) => GoofspielRules.CardName(v);
        if (GoofspielRules.IsHandCell(index))
            return piece == PieceType.None ? "Played" : $"{Name(owner)}'s {Card(count)}";
        if (GoofspielRules.IsBidCell(index))
            return piece == PieceType.None ? "No bid yet" : count == 0 ? $"{Name(owner)}'s bid, face down" : $"{Name(owner)}'s bid: the {Card(count)}";
        int row = index / GoofspielRules.Size, col = index % GoofspielRules.Size;
        if (row is >= 1 and <= 3 && col == GoofspielRules.ScoreCol && owner != Player.None) return $"{Name(owner)}'s score: {count}";
        if (row == GoofspielRules.LastRow && col < 3 && piece != PieceType.None) return $"{Name(owner)} bid the {Card(count)} last round";
        if (index == GoofspielRules.LastPrizeCell && piece != PieceType.None) return owner == Player.None ? $"Last round's prize, {count}: tied" : $"Last round's prize, {count}: taken by {Name(owner)}";
        if (index == GoofspielRules.PrizeCell) return piece == PieceType.None ? "No prize showing" : $"The prize: the {Card(count)} of diamonds, worth {count}";
        if (index == GoofspielRules.PotCell && count > 0) return $"Carried over: {count}";
        if (index == GoofspielRules.RoundCell && count > 0) return $"Round {count} of 13";
        return "Empty space";
    }

    /// <summary>"The nest of Places, space 1, with the owl of player 2".</summary>
    private static string RoadCell(int index, int cars)
    {
        if (index >= SwingsAndRoundaboutsRules.Spaces) return "";
        var space = SwingsAndRoundaboutsRules.Track[index];
        string text = $"Space {index}, {space.Text}" + (space.Amount != 0 ? $", {SwingsAndRoundaboutsRules.Money(space.Amount)}{(space.Kind == SwingsAndRoundaboutsRules.Kind.School ? " a child" : "")}" : "");
        var here = Enumerable.Range(0, 6).Where(k => (cars >> k & 1) == 1).Select(k => k + 1).ToList();
        return here.Count == 0 ? text : $"{text}. {(here.Count == 1 ? "Car" : "Cars")} {string.Join(", ", here)} here";
    }

    private static string SixFeathersCell(int index, int owls)
    {
        if (index >= SixFeathersRules.Spaces) return "";
        var space = SixFeathersRules.SpaceName(index);
        space = char.ToUpperInvariant(space[0]) + space[1..];
        var here = Enumerable.Range(0, 6).Where(k => (owls >> k & 1) == 1).Select(k => $"player {k + 1}").ToList();
        return here.Count == 0 ? $"{space}, space {index + 1}" : $"{space}, space {index + 1}, with the owl of {string.Join(" and ", here)}";
    }

    private static string LiarsDiceCell(int index, Player owner, PieceType piece, int count)
    {
        static string Name(Player p) => p switch { Player.X => "X", Player.O => "O", _ => $"player {(int)p}" };
        if (LiarsDiceRules.IsDieCell(index))
            return piece == PieceType.None ? "No die" : count == 0 ? $"One of {Name(owner)}'s dice, under the cup" : $"{Name(owner)}'s die, showing {count}";
        if (LiarsDiceRules.IsPadCell(index))
            return count == 0 ? $"Bid pad, {LiarsDiceRules.PadFace(index)}s: can't bid here" : $"Bid {LiarsDiceRules.Words(count, LiarsDiceRules.PadFace(index))}";
        int row = index / LiarsDiceRules.Size, col = index % LiarsDiceRules.Size;
        if (row is >= 1 and <= 6 && col == LiarsDiceRules.CupCol) return owner == Player.None ? "Empty seat" : $"{Name(owner)}'s cup: {count} {(count == 1 ? "die" : "dice")} left";
        if (row is >= 1 and <= 6 && col == LiarsDiceRules.LastBidCol && count > 0) return $"{Name(owner)} bid {LiarsDiceRules.Words(count / 10, count % 10)}";
        if (index == LiarsDiceRules.BidCell && owner != Player.None) return $"The bid: {LiarsDiceRules.Words(count / 10, count % 10)}, by {Name(owner)}";
        if (index == LiarsDiceRules.CallCell && owner != Player.None) return $"{Name(owner)} called liar: there were {count}";
        if (index == LiarsDiceRules.LoserCell && owner != Player.None) return $"{Name(owner)} lost the round";
        return "Empty space";
    }

    private static string FarkleCell(int index, Player owner, PieceType piece, int count)
    {
        static string Name(Player p) => p switch { Player.X => "X", Player.O => "O", _ => $"player {(int)p}" };
        if (index < FarkleRules.Dice)
        {
            if (piece == PieceType.None) return $"Die {index + 1}, in the cup";
            int face = count % FarkleRules.PickedFlag;
            return $"Die {index + 1}, showing {face}{(count >= FarkleRules.AsideFlag ? ", set aside" : count >= FarkleRules.PickedFlag ? ", picked" : "")}";
        }
        if (index == FarkleRules.CupCell) return owner == Player.None ? "The cup" : $"The cup: {Name(owner)} to {(count == 1 ? "set aside dice, then roll or bank" : "roll")}";
        if (index == FarkleRules.TurnCell) return owner == Player.None ? "No turn points" : $"{Name(owner)}'s turn so far: {count}";
        if (index % FarkleRules.Size == 0 && index / FarkleRules.Size is >= 1 and <= 4 && owner != Player.None) return $"{Name(owner)}'s score: {count}";
        return "Empty space";
    }

    private static string YachtCell(int index, int size, Player owner, PieceType piece, int count)
    {
        static string Name(Player p) => p switch { Player.X => "X", Player.O => "O", _ => $"player {(int)p}" };
        if (YachtRules.IsDie(index))
            return piece == PieceType.None ? $"Die {index + 1}, in the cup" : $"Die {index + 1}, showing {count % YachtRules.HeldFlag}{(count >= YachtRules.HeldFlag ? ", kept" : "")}";
        if (index == YachtRules.CupCell)
            return owner == Player.None ? "The cup" : $"The cup: {Name(owner)} to roll, {count} of {YachtRules.Rolls} rolls used";
        if (YachtRules.LineAt(size, index) is not { } box) return "Empty space";
        var column = YachtRules.OwnerOfColumn(size, index);
        if (column == Player.None) return YachtRules.Name(box);
        return piece switch
        {
            PieceType.King => $"{Name(column)}'s {YachtRules.Name(box)}, scored {count}",
            PieceType.Miss => $"{Name(column)}'s {YachtRules.Name(box)}, open: would score {count}",
            PieceType.Queen => $"{Name(column)}'s {YachtRules.Name(box)}, {count}",
            _ when owner == Player.None && index % size <= 4 && piece == PieceType.None => $"{Name(column)}'s {YachtRules.Name(box)}, open",
            _ => "Empty space",
        };
    }

    private static string LandlordCell(int index, Player owner, int count)
    {
        static string Name(Player p) => p switch { Player.X => "X", Player.O => "O", _ => $"player {(int)p}" };
        if (index == LandlordsGameRules.DiceCell)
            return owner == Player.None ? "Dice, not rolled yet" : $"Dice, {Name(owner)} rolled {count / 10} and {count % 10}";
        if (index == LandlordsGameRules.TurnCell)
            return owner == Player.None ? "Everyone has finished" : count switch
            {
                (int)LandlordsGameRules.Phase.Buy => $"{Name(owner)} is deciding whether to buy",
                (int)LandlordsGameRules.Phase.Luxury => $"{Name(owner)} is deciding on a luxury",
                (int)LandlordsGameRules.Phase.Draw => $"{Name(owner)} draws the lot tickets",
                (int)LandlordsGameRules.Phase.Ticket => $"{Name(owner)} is deciding on a lot ticket",
                (int)LandlordsGameRules.Phase.Jump => $"{Name(owner)} may jump a railroad",
                (int)LandlordsGameRules.Phase.Loan => $"{Name(owner)} is asked for a loan",
                _ => $"{Name(owner)} rolls next",
            };
        if (index == LandlordsGameRules.TreasuryCell) return $"Public treasury, ${count} taken";
        foreach (var p in PlayerTurns.InPlay(4))
            if (index == LandlordsGameRules.PurseCell(p))
                return owner == Player.None ? "Not in play" : $"{Name(p)}'s purse, ${count}";
        int space = LandlordsGameRules.SpaceAt(index);
        if (space < 0) return "Centre of the board";
        var at = LandlordsGameRules.Track[space];
        string what = at.Kind switch
        {
            LandlordsGameRules.Kind.Lot => $"{at.Name}, ${at.Price}, rent ${at.Rent}",
            LandlordsGameRules.Kind.MotherEarth => "Mother Earth, wages $100",
            LandlordsGameRules.Kind.Necessity => $"{at.Name}, a necessity, $5",
            LandlordsGameRules.Kind.Railroad => "Railroad, fare $5",
            LandlordsGameRules.Kind.Franchise => $"{at.Name}, $5 to the holder",
            LandlordsGameRules.Kind.Luxury => "Luxury, $50",
            LandlordsGameRules.Kind.Legacy => "Legacy, $100",
            LandlordsGameRules.Kind.NoTrespassing => "No Trespassing, go to jail",
            LandlordsGameRules.Kind.Park => "Public Park and poorhouse",
            _ => at.Name,
        };
        if (owner != Player.None) what += at.Kind == LandlordsGameRules.Kind.Lot ? $", {Name(owner)}'s" : $", charter held by {Name(owner)}";
        var here = PlayerTurns.InPlay(4).Where(p => (count & (1 << ((int)p - 1))) != 0).Select(Name).ToList();
        if (here.Count > 0) what += $", {string.Join(" and ", here)} here";
        return what;
    }

    /// <summary>The Game of Goose's squares by number and picture ("Square 19, the inn, X and player 3"), and the turn row.</summary>
    private static string GooseCell(int index, Player owner, int count)
    {
        static string Name(Player p) => p switch { Player.X => "X", Player.O => "O", _ => $"player {(int)p}" };
        if (index == GooseRules.DiceCell)
            return owner == Player.None ? "Dice, not rolled yet" : $"Dice, {Name(owner)} rolled {count / 10} and {count % 10}";
        if (index == GooseRules.RollerCell) return owner == Player.None ? "Nobody to roll" : $"{Name(owner)} rolls next";
        if (index > GooseRules.RollerCell && index <= GooseRules.RollerCell + 6)
        {
            var p = (Player)(index - GooseRules.RollerCell);
            return owner == Player.None ? "Not in play"
                : count == 0 ? $"{Name(p)}: free to roll"
                : count == GooseRules.Waiting ? $"{Name(p)}: waiting to be freed"
                : $"{Name(p)}: misses {(count == 1 ? "a turn" : $"{count} turns")}";
        }
        int square = GooseRules.SquareAt(index);
        if (square < 0) return "Not in play";
        string what = square switch
        {
            0 => "Start",
            GooseRules.LastSquare => "Square 63, the garden of the goose (finish)",
            GooseRules.Bridge => "Square 6, the bridge to 12",
            GooseRules.Inn => "Square 19, the inn",
            GooseRules.Well => "Square 31, the well",
            GooseRules.Maze => "Square 42, the maze, back to 30",
            GooseRules.Prison => "Square 52, the prison",
            GooseRules.Death => "Square 58, death, back to the start",
            _ when GooseRules.Geese.Contains(square) => $"Square {square}, goose",
            _ => $"Square {square}",
        };
        var on = Enumerable.Range(1, 6).Where(k => (count & (1 << (k - 1))) != 0).Select(k => Name((Player)k)).ToList();
        return $"{what}, {(on.Count == 0 ? "empty" : string.Join(" and ", on))}";
    }

    /// <summary>Senet's squares by number and house ("Square 26, House of Beauty, X"), the borne-off piles and the sticks.</summary>
    private static string SenetCell(int index, Player owner, int count)
    {
        string who = owner == Player.O ? "O" : "X";
        if (index == SenetRules.SticksCell)
            return owner == Player.None ? "Throwing sticks, not thrown yet" : $"Throwing sticks, {who} threw {SenetRules.Score(count - 1)}";
        if (index == SenetRules.ThrowerCell) return owner == Player.None ? "Throw in hand" : $"{who} throws next";
        foreach (var side in new[] { Player.X, Player.O })
            if (index == SenetRules.OffCell(side))
                return $"{(side == Player.X ? "X" : "O")}'s pieces borne off, {(count == 0 ? "none yet" : count == 1 ? "1 piece" : $"{count} pieces")}";
        int square = SenetRules.SquareAt(index);
        if (square is < 1 or > SenetRules.Squares) return "Not in play";
        string house = square switch
        {
            SenetRules.Rebirth => ", House of Rebirth",
            SenetRules.Beauty => ", House of Beauty",
            SenetRules.Water => ", House of Water",
            28 => ", House of Three Truths",
            29 => ", House of Re-Atum",
            30 => ", House of Horus",
            _ => "",
        };
        return $"Square {square}{house}, {(owner == Player.None ? "empty" : who)}";
    }

    /// <summary>
    /// L'Attaque's squares ("c3, Red Captain"); a piece whose rank the listener mustn't know reads as
    /// "Blue piece, rank hidden". Lakes and the state column aren't squares.
    /// </summary>
    private static string? LAttaqueState(GameType game, int index, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (game != GameType.LAttaque || size != LAttaqueRules.Size) return null;
        if (LAttaqueRules.IsLake(index)) return $"{LAttaqueRules.SquareName(index)}, lake";
        if (!LAttaqueRules.IsSquare(index)) return "Not a square";
        string name = LAttaqueRules.SquareName(index);
        if (owner == Player.None) return $"{name}, empty";
        string side = SideWord(game, owner)!;
        if (!visible) return $"{name}, {side} piece, rank hidden";
        string rank = LAttaqueRules.RankName(count & 15);
        return $"{name}, {side} {rank}{(piece == PieceType.Revealed ? ", revealed" : "")}";
    }

    /// <summary>Camelot's squares by the Federation's names ("C6, White knight"), with the castles named.</summary>
    private static string CamelotCell(int index, Player owner, PieceType piece)
    {
        if (!CamelotRules.IsSquare(index)) return "Not a square";
        string name = CamelotRules.SquareName(index);
        if (CamelotRules.InCastleOf(index, Player.X)) name += ", White's castle";
        else if (CamelotRules.InCastleOf(index, Player.O)) name += ", Black's castle";
        if (owner == Player.None) return $"{name}, empty";
        return $"{name}, {SideWord(GameType.Camelot, owner)} {(piece == PieceType.Knight ? "knight" : "man")}";
    }

    /// <summary>
    /// <summary>Focus: "d4, stack of 3, Red on top (Red, Green, Red from the bottom)", the reserves and captures.</summary>
    private static string FocusCell(int index, Player owner, int count)
    {
        string Side(Player p) => SideWord(GameType.Focus, p)!;
        foreach (var p in new[] { Player.X, Player.O })
        {
            if (index == FocusRules.ReserveCell(p)) return count == 0 ? $"{Side(p)}'s reserve, empty" : $"{Side(p)}'s reserve, {count} piece{(count == 1 ? "" : "s")}";
            if (index == FocusRules.CapturedCell(p)) return count == 0 ? $"{Side(p)} has captured nothing" : $"{Side(p)} has captured {count}";
        }
        if (!FocusRules.IsSquare(index)) return "Off the board";
        string square = FocusRules.SquareName(index);
        if (owner == Player.None) return $"{square}, empty";
        int h = FocusRules.Height(count);
        if (h == 1) return $"{square}, {Side(owner)}";
        return $"{square}, stack of {h}, {Side(owner)} on top ({string.Join(", ", FocusRules.Pieces(count).Select(Side))} from the bottom)";
    }

    /// Lasca's squares by name, each column read from the top: "d4, White officer", or "c3, White
    /// column of 4: a soldier on top, 1 more White, 2 Black prisoners (1 an officer)".
    /// </summary>
    private static string LascaCell(int index, Player owner, int count)
    {
        if (!LascaRules.IsSquare(index))
            return index switch
            {
                LascaRules.ChainCell when count > 0 => $"The column on {LascaRules.SquareName(count - 1)} must keep jumping",
                LascaRules.QuietCell when count > 0 => count == 1 ? "1 move without a capture" : $"{count} moves without a capture",
                _ => "Not a square",
            };
        string square = LascaRules.SquareName(index);
        if (owner == Player.None) return $"{square}, empty";
        var c = LascaColumn.Decode(owner, count);
        string mine = SideWord(GameType.Lasca, c.Top)!, theirs = SideWord(GameType.Lasca, c.Top == Player.X ? Player.O : Player.X)!;
        if (c.Height == 1) return $"{square}, {mine} {(c.CommanderIsOfficer ? "officer" : "soldier")}";
        static int Bits(int n) => System.Numerics.BitOperations.PopCount((uint)n);
        static string Officers(int n, int all) => n == 0 ? "" : n == all ? (all == 1 ? " (an officer)" : " (all officers)") : $" ({n} officer{(n == 1 ? "" : "s")})";
        var parts = new List<string> { $"a{(c.CommanderIsOfficer ? "n officer" : " soldier")} on top" };
        if (c.Own > 1) parts.Add($"{c.Own - 1} more {mine}{Officers(Bits(c.OwnOfficers >> 1), c.Own - 1)}");
        if (c.Prisoners > 0) parts.Add($"{c.Prisoners} {theirs} prisoner{(c.Prisoners == 1 ? "" : "s")}{Officers(Bits(c.PrisonerOfficers), c.Prisoners)}");
        return $"{square}, {mine} column of {c.Height}: {string.Join(", ", parts)}";
    }

    /// <summary>Puluc's nine spaces numbered from Yellow's end, with the stacks on them, the ends and the kernels.</summary>
    private static string PulucCell(int index, Player owner, int count)
    {
        string? who = SideWord(GameType.Puluc, owner);
        static string Warriors(int n) => n == 1 ? "1 warrior" : $"{n} warriors";
        if (index == PulucRules.KernelsCell)
            return owner == Player.None ? "Kernels, not thrown yet" : $"Kernels, {who} threw {PulucRules.Score(count - 1)}";
        if (index == PulucRules.ThrowerCell) return owner == Player.None ? "Throw in hand" : $"{who} throws next";
        foreach (var side in new[] { Player.X, Player.O })
            if (index == PulucRules.HomeCell(side))
                return $"{SideWord(GameType.Puluc, side)}'s end, {(count < 8 ? "no warriors waiting" : Warriors(count / 8) + " waiting")}";
        if (!PulucRules.IsTrack(index)) return "Not in play";
        string text = $"Space {PulucRules.StepOf(Player.X, index)}";
        if (owner == Player.None) return text + ", empty";
        text += $", {who} stack of {Warriors(count / 8)}";
        return count % 8 == 0 ? text : text + $" holding {count % 8} {(count % 8 == 1 ? "prisoner" : "prisoners")}";
    }

    /// <summary>Patolli's squares numbered by Blue's route ("square 14, arm's end, Red stone"), the piles, the beans and the turn.</summary>
    private static string PatolliCell(int index, Player owner, int count)
    {
        string? who = SideWord(GameType.Patolli, owner);
        static string Stones(int n) => n == 1 ? "1 stone" : $"{n} stones";
        if (index == PatolliRules.BeansCell)
            return owner == Player.None ? "Beans, not thrown yet" : $"Beans, {who} threw {PatolliRules.Score(count - 1)}";
        if (index == PatolliRules.ThrowerCell) return owner == Player.None ? "Throw in hand" : $"{who} throws next";
        if (index == PatolliRules.PenaltyCell) return count == 0 ? "No throws lost" : "A throw lost to a triangle";
        foreach (var side in new[] { Player.X, Player.O })
        {
            string name = SideWord(GameType.Patolli, side)!;
            if (index == PatolliRules.WaitingCell(side)) return $"{name}'s stones waiting, {(count == 0 ? "none" : Stones(count))}";
            if (index == PatolliRules.HomeCell(side)) return $"{name}'s stones home, {(count == 0 ? "none yet" : Stones(count))}";
        }
        if (!PatolliRules.IsSquare(index)) return "Not in play";
        string text = $"Square {PatolliRules.StepOf(Player.X, index) + 1}";
        if (index == PatolliRules.CellAt(Player.X, 0)) text += ", Blue's start";
        if (index == PatolliRules.CellAt(Player.O, 0)) text += ", Red's start";
        if (PatolliRules.IsCentre(index)) text += ", centre";
        if (PatolliRules.IsArmEnd(index)) text += ", arm's end";
        if (PatolliRules.IsTriangle(index)) text += ", triangle";
        return text + (owner == Player.None ? ", empty" : $", {who} stone");
    }

    /// <summary>Ur's squares by each side's route ("X's square 4, rosette, X"), its start and finish piles, and the dice.</summary>
    private static string UrCell(int index, Player owner, int count)
    {
        string who = owner == Player.O ? "O" : "X";
        static string Pieces(int n) => n == 1 ? "1 piece" : $"{n} pieces";
        if (index == UrRules.DiceCell)
            return owner == Player.None ? "Dice, not thrown yet" : $"Dice, {who} threw {UrRules.Score(count - 1)}";
        if (index == UrRules.ThrowerCell) return owner == Player.None ? "Throw in hand" : $"{who} throws next";
        foreach (var side in new[] { Player.X, Player.O })
        {
            string name = side == Player.X ? "X" : "O";
            if (index == UrRules.StartCell(side)) return $"{name}'s start, {(count == 0 ? "no pieces" : Pieces(count))} waiting";
            if (index == UrRules.OffCell(side)) return $"{name}'s finished pieces, {(count == 0 ? "none yet" : Pieces(count))}";
        }
        if (!UrRules.IsSquare(index)) return "Not in play";
        string where = UrRules.IsShared(index)
            ? $"Middle row, square {UrRules.StepOf(Player.X, index)}"
            : UrRules.StepOf(Player.X, index) is var x and > 0 ? $"X's square {x}" : $"O's square {UrRules.StepOf(Player.O, index)}";
        if (UrRules.IsRosette(index)) where += ", rosette";
        return $"{where}, {(owner == Player.None ? "empty" : who)}";
    }

    /// <summary>Pachisi's and Ludo's throw and next-thrower cells read as what they hold, not as "hit".</summary>
    private static string? DiceState(GameType game, int index, int size, Player owner, PieceType piece, int count)
    {
        if (owner == Player.None) return null;
        string who = owner switch { Player.X => "X", Player.O => "O", var p => $"player {(int)p}" };
        if (game == GameType.Pachisi && size == PachisiBoard.Size)
        {
            if (index == PachisiRules.ThrowerCell) return $"{who} throws next";
            if (index != PachisiRules.ThrowCell) return null;
            if (piece == PieceType.Hit && count > 0) return $"Charkoni, {who} threw {PachisiRules.ThrowName(count - 1)}";
            if (piece != PieceType.Miss) return null;
            var amounts = new List<int>();
            for (int n = count / 3; n > 0; n /= 21) amounts.Add(n % 21);
            var dice = amounts.Where(a => a <= 6).Order().ToList();
            var bonus = amounts.Where(a => a > 6).Order().ToList();
            var parts = new List<string>();
            if (dice.Count > 0) parts.Add(string.Join(" and ", dice));
            if (bonus.Count > 0) parts.Add($"a bonus of {string.Join(" and ", bonus)}");
            return $"Dice, {who} to use {string.Join(", and ", parts)}";
        }
        if (game == GameType.Ludo && size == LudoBoard.Size)
        {
            if (index == LudoRules.RollerCell) return $"{who} rolls next";
            if (index == LudoRules.DiceCell && count > 0) return $"Centre, {who} rolled {count}";
        }
        return null;
    }

    /// <summary>Backgammon's bookkeeping cells (dice, next roller, Nard's head allowance) read as what they mean.</summary>
    private static string? BackgammonState(GameType game, int index, int size, Player owner, int count)
    {
        if (game != GameType.Backgammon || size != BackgammonRules.BoardDimension) return null;
        if (index == BackgammonRules.CubeCell && count > 0)
            return owner == Player.None ? "Doubling cube, in the middle" : $"Doubling cube at {count}, held by {(owner == Player.X ? "X" : "O")}";
        if (owner == Player.None) return null;
        string who = owner == Player.X ? "X" : "O";
        switch (index)
        {
            case BackgammonRules.DiceCell:
                var dice = new List<int>();
                for (int n = count; n > 0; n /= 7) dice.Add(n % 7);
                return $"Dice, {who} to use {string.Join(" and ", dice.Order())}";
            case BackgammonRules.RollerCell:
                return $"{who} rolls next";
            case BackgammonRules.HeadCell:
                return count == 1 ? $"{who} may take 1 more checker from the head this turn"
                    : $"{who} may take {Counted.Of(count, "more checker")} from the head this turn";
            default:
                return null;
        }
    }
    /// <summary>"Column 3, card 4, seven of hearts", "Stock, 24 cards", "Hearts foundation, up to the three".</summary>
    private static string KlondikeCell(int index, Player owner, int count)
    {
        if (index == KlondikeRules.StockCell)
            return owner == Player.None ? "Stock, empty" : $"Stock, {count - KlondikeRules.FaceDown} {(count - KlondikeRules.FaceDown == 1 ? "card" : "cards")}";
        if (index == KlondikeRules.WasteCell)
        {
            if (owner == Player.None) return "Waste, empty";
            var fan = KlondikeRules.FanOf(count);
            return fan.Length == 1 ? $"Waste, {Card.Words(fan[0])}" : $"Waste, {Card.Words(fan[0])} on top of {string.Join(" and ", fan.Skip(1).Select(Card.Words))}";
        }
        if (KlondikeRules.IsFoundation(index))
        {
            string suit = Card.SuitWords[index - KlondikeRules.Foundation(0)];
            string title = char.ToUpperInvariant(suit[0]) + suit[1..];
            return owner == Player.None ? $"{title} foundation, empty" : $"{title} foundation, up to the {Card.Words(count - 1).Split(' ')[0]}";
        }
        if (!KlondikeRules.IsTableau(index)) return "Empty space";
        int col = KlondikeRules.ColumnOf(index) + 1, depth = KlondikeRules.DepthOf(index) + 1;
        if (owner == Player.None) return depth == 1 ? $"Column {col}, empty" : $"Column {col}, card {depth}, empty";
        return count >= KlondikeRules.FaceDown
            ? $"Column {col}, card {depth}, face down"
            : $"Column {col}, card {depth}, {Card.Words(count - 1)}";
    }
    /// <summary>"Column 3, card 4, seven of hearts", "Free cell 2, empty", "Hearts foundation, up to the three".</summary>
    private static string FreeCellCell(int index, Player owner, int count)
    {
        if (index == FreeCellRules.PackCell && count >= FreeCellRules.FaceDown) return $"The pack, {Counted.Of(count - FreeCellRules.FaceDown, "card")} face down";
        if (FreeCellRules.IsFreeCell(index))
            return $"Free cell {index + 1}, {(owner == Player.None ? "empty" : Card.Words(count - 1))}";
        if (FreeCellRules.IsFoundation(index))
        {
            string suit = Card.SuitWords[index - FreeCellRules.Foundation(0)];
            string title = char.ToUpperInvariant(suit[0]) + suit[1..];
            return owner == Player.None ? $"{title} foundation, empty" : $"{title} foundation, up to the {Card.Words(count - 1).Split(' ')[0]}";
        }
        if (!FreeCellRules.IsTableau(index)) return "Empty space";
        int col = FreeCellRules.ColumnOf(index) + 1, depth = FreeCellRules.DepthOf(index) + 1;
        if (owner == Player.None) return depth == 1 ? $"Column {col}, empty" : $"Column {col}, card {depth}, empty";
        return $"Column {col}, card {depth}, {Card.Words(count - 1)}";
    }
    /// <summary>"Stock, 5 rows to deal", "Run 1 cleared: spades", "Column 3, card 4, face down".</summary>
    private static string SpiderCell(int index, Player owner, int count)
    {
        if (index == SpiderRules.StockCell)
        {
            int n = Math.Max(0, count - SpiderRules.FaceDown);
            return n == 104 ? "The pack, 104 cards face down" : n == 0 ? "Stock, empty" : $"Stock, {n / SpiderRules.Columns} rows to deal";
        }
        if (SpiderRules.IsCleared(index))
            return owner == Player.None ? $"Run {index - 1}, not yet cleared" : $"Run {index - 1} cleared: {Card.SuitWords[Card.Suit(count - 1)]}";
        if (!SpiderRules.IsTableau(index)) return "Empty space";
        int col = SpiderRules.ColumnOf(index) + 1, depth = SpiderRules.DepthOf(index) + 1;
        if (owner == Player.None) return depth == 1 ? $"Column {col}, empty" : $"Column {col}, card {depth}, empty";
        return count >= SpiderRules.FaceDown ? $"Column {col}, card {depth}, face down" : $"Column {col}, card {depth}, {Card.Words(count - 1)}";
    }
    /// <summary>"Pyramid row 3, card 2, seven of hearts", "Stock, 24 cards", "Waste, nine of clubs".</summary>
    private static string PyramidCell(int index, Player owner, int count)
    {
        if (index == PyramidRules.StockCell)
        {
            int n = Math.Max(0, count - PyramidRules.FaceDown);
            return n == Card.Count ? "The pack, 52 cards face down" : $"Stock, {Counted.Of(n, "card")}";
        }
        string what = owner == Player.None ? "empty" : Card.Words(count - 1);
        if (index == PyramidRules.WasteCell) return $"Waste, {what}";
        if (index == PyramidRules.DiscardCell) return owner == Player.None ? "Cards taken, none yet" : $"Cards taken, last the {Card.Words(count - 1)}";
        int at = Array.IndexOf(PyramidRules.PyramidCells, index);
        if (at < 0) return "Empty space";
        int row = index / PyramidRules.Size, card = at - row * (row + 1) / 2;
        return owner == Player.None ? $"Pyramid row {row + 1}, card {card + 1}, taken" : $"Pyramid row {row + 1}, card {card + 1}, {what}";
    }

    /// <summary>"Column 3, card 4, seven of hearts", "Foundation, nine of clubs", "Stock, 16 cards".</summary>
    private static string GolfCell(int index, Player owner, int count)
    {
        if (index == GolfRules.StockCell)
        {
            int n = Math.Max(0, count - GolfRules.FaceDown);
            return n == Card.Count ? "The pack, 52 cards face down" : $"Stock, {Counted.Of(n, "card")}";
        }
        if (index == GolfRules.FoundationCell) return owner == Player.None ? "Foundation, empty" : $"Foundation, {Card.Words(count - 1)}";
        if (!GolfRules.IsTableau(index)) return "Empty space";
        int col = GolfRules.ColumnOf(index) + 1, depth = index / GolfRules.Size;
        return owner == Player.None ? $"Column {col}, card {depth}, empty" : $"Column {col}, card {depth}, {Card.Words(count - 1)}";
    }
}
