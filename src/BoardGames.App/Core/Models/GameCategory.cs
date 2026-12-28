using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Models;

/// <summary>The kinds of game the start screen and Help filter by. Every game has exactly one.</summary>
public enum GameCategory
{
    ChessAndDraughts,
    Capture,
    LinesAndConnections,
    Territory,
    Hunts,
    RaceAndDice,
    Sowing,
    CardsAndTiles,
    Deduction,
    Skill,
    Puzzles,
    Quiz,
}

/// <summary>Which kind each game is, and what each kind is called.</summary>
public static class GameCategories
{
    private static readonly Dictionary<GameType, GameCategory> Of = new()
    {
        [GameType.Chess] = GameCategory.ChessAndDraughts,
        [GameType.Xiangqi] = GameCategory.ChessAndDraughts,
        [GameType.Janggi] = GameCategory.ChessAndDraughts,
        [GameType.Shogi] = GameCategory.ChessAndDraughts,
        [GameType.Draughts] = GameCategory.ChessAndDraughts,
        [GameType.Lasca] = GameCategory.ChessAndDraughts,
        [GameType.Focus] = GameCategory.Capture,
        [GameType.Hedgerow] = GameCategory.RaceAndDice,
        [GameType.Camelot] = GameCategory.ChessAndDraughts,
        [GameType.TakeTheBrain] = GameCategory.ChessAndDraughts,
        [GameType.Breakthrough] = GameCategory.ChessAndDraughts,
        [GameType.LAttaque] = GameCategory.ChessAndDraughts,
        [GameType.Hnefatafl] = GameCategory.ChessAndDraughts,

        [GameType.Alquerque] = GameCategory.Capture,
        [GameType.Fanorona] = GameCategory.Capture,
        [GameType.Konane] = GameCategory.Capture,
        [GameType.Surakarta] = GameCategory.Capture,
        [GameType.HasamiShogi] = GameCategory.Capture,
        [GameType.MakYek] = GameCategory.Capture,
        [GameType.Kolowis] = GameCategory.Capture,
        [GameType.Yote] = GameCategory.Capture,
        [GameType.NineMensMorris] = GameCategory.Capture,
        [GameType.Morabaraba] = GameCategory.Capture,
        [GameType.Chamgonu] = GameCategory.Capture,
        [GameType.Overboard] = GameCategory.Capture,
        [GameType.PegSolitaire] = GameCategory.Capture,

        [GameType.TicTacToe] = GameCategory.LinesAndConnections,
        [GameType.UltimateTicTacToe] = GameCategory.LinesAndConnections,
        [GameType.ConnectFour] = GameCategory.LinesAndConnections,
        [GameType.Gomoku] = GameCategory.LinesAndConnections,
        [GameType.Hex] = GameCategory.LinesAndConnections,
        [GameType.Y] = GameCategory.LinesAndConnections,
        [GameType.Threeways] = GameCategory.LinesAndConnections,
        [GameType.Pegbridge] = GameCategory.LinesAndConnections,
        [GameType.LinesOfAction] = GameCategory.LinesAndConnections,
        [GameType.Fourfold] = GameCategory.LinesAndConnections,

        [GameType.Go] = GameCategory.Territory,
        [GameType.Shires] = GameCategory.Territory,
        [GameType.Othello] = GameCategory.Territory,
        [GameType.Amazons] = GameCategory.Territory,
        [GameType.DotsAndBoxes] = GameCategory.Territory,
        [GameType.Nim] = GameCategory.Territory,
        [GameType.Sprouts] = GameCategory.Territory,
        [GameType.MuTorere] = GameCategory.Territory,
        [GameType.Outbreak] = GameCategory.Territory,

        [GameType.FoxAndGeese] = GameCategory.Hunts,
        [GameType.BaghChal] = GameCategory.Hunts,
        [GameType.AaduPuli] = GameCategory.Hunts,
        [GameType.HareAndHounds] = GameCategory.Hunts,
        [GameType.TurnToStone] = GameCategory.Hunts,

        [GameType.Backgammon] = GameCategory.RaceAndDice,
        [GameType.Ludo] = GameCategory.RaceAndDice,
        [GameType.Pachisi] = GameCategory.RaceAndDice,
        [GameType.SnakesAndLadders] = GameCategory.RaceAndDice,
        [GameType.Ur] = GameCategory.RaceAndDice,
        [GameType.Senet] = GameCategory.RaceAndDice,
        [GameType.Goose] = GameCategory.RaceAndDice,
        [GameType.Patolli] = GameCategory.RaceAndDice,
        [GameType.Puluc] = GameCategory.RaceAndDice,
        [GameType.RainbowTrail] = GameCategory.RaceAndDice,
        [GameType.Knockabout] = GameCategory.RaceAndDice,
        [GameType.ChineseCheckers] = GameCategory.RaceAndDice,
        [GameType.LandlordsGame] = GameCategory.RaceAndDice,
        [GameType.SwingsAndRoundabouts] = GameCategory.RaceAndDice,
        [GameType.Yacht] = GameCategory.RaceAndDice,
        [GameType.Farkle] = GameCategory.RaceAndDice,
        [GameType.ShutTheBox] = GameCategory.RaceAndDice,

        [GameType.Mancala] = GameCategory.Sowing,
        [GameType.ToguzKorgool] = GameCategory.Sowing,
        [GameType.Bao] = GameCategory.Sowing,
        [GameType.Omweso] = GameCategory.Sowing,

        [GameType.Dominoes] = GameCategory.CardsAndTiles,
        [GameType.Klondike] = GameCategory.CardsAndTiles,
        [GameType.FreeCell] = GameCategory.CardsAndTiles,
        [GameType.Spider] = GameCategory.CardsAndTiles,
        [GameType.Pyramid] = GameCategory.CardsAndTiles,
        [GameType.Golf] = GameCategory.CardsAndTiles,
        [GameType.CrazyEights] = GameCategory.CardsAndTiles,
        [GameType.GinRummy] = GameCategory.CardsAndTiles,
        [GameType.Cribbage] = GameCategory.CardsAndTiles,
        [GameType.Hearts] = GameCategory.CardsAndTiles,
        [GameType.Whist] = GameCategory.CardsAndTiles,
        [GameType.Spades] = GameCategory.CardsAndTiles,
        [GameType.Baloot] = GameCategory.CardsAndTiles,
        [GameType.Belot] = GameCategory.CardsAndTiles,
        [GameType.Mahjong] = GameCategory.CardsAndTiles,
        [GameType.MahjongSolitaire] = GameCategory.CardsAndTiles,
        [GameType.Concentration] = GameCategory.CardsAndTiles,

        [GameType.Battleship] = GameCategory.Deduction,
        [GameType.CodeBreaker] = GameCategory.Deduction,
        [GameType.LiarsDice] = GameCategory.Deduction,
        [GameType.Goofspiel] = GameCategory.Deduction,

        [GameType.Carrom] = GameCategory.Skill,
        [GameType.Kalik] = GameCategory.Skill,
        [GameType.Tika] = GameCategory.Skill,
        [GameType.Lafo] = GameCategory.Skill,
        [GameType.Timberstack] = GameCategory.Skill,

        [GameType.Minesweeper] = GameCategory.Puzzles,
        [GameType.EchoCave] = GameCategory.Puzzles,
        [GameType.Nonogram] = GameCategory.Puzzles,
        [GameType.LetterMaze] = GameCategory.Puzzles,

        [GameType.SixFeathers] = GameCategory.Quiz,
        [GameType.KnowYourOnions] = GameCategory.Quiz,
        [GameType.Shatranj] = GameCategory.ChessAndDraughts,
        [GameType.Makruk] = GameCategory.ChessAndDraughts,
        [GameType.Senterej] = GameCategory.ChessAndDraughts,
        [GameType.Shatar] = GameCategory.ChessAndDraughts,
        [GameType.Sittuyin] = GameCategory.ChessAndDraughts,
        [GameType.Highstead] = GameCategory.Territory,
        [GameType.Cornerstones] = GameCategory.Territory,
        [GameType.Shax] = GameCategory.Capture,
        [GameType.Dara] = GameCategory.Capture,
        [GameType.Kharbga] = GameCategory.Capture,
        [GameType.Zamma] = GameCategory.ChessAndDraughts,
        [GameType.Sueca] = GameCategory.CardsAndTiles,
        [GameType.Konter] = GameCategory.CardsAndTiles,
        [GameType.Botifarra] = GameCategory.CardsAndTiles,
        [GameType.Kwin] = GameCategory.CardsAndTiles,
        [GameType.Tarneeb] = GameCategory.CardsAndTiles,
        [GameType.Mus] = GameCategory.CardsAndTiles,
        [GameType.Truco] = GameCategory.CardsAndTiles,
        [GameType.Briscola] = GameCategory.CardsAndTiles,
        [GameType.UnderTheLog] = GameCategory.Territory,
        [GameType.Dameo] = GameCategory.ChessAndDraughts,
        [GameType.Tumbleweed] = GameCategory.Territory,
        [GameType.Zole] = GameCategory.CardsAndTiles,
        [GameType.Skat] = GameCategory.CardsAndTiles,
        [GameType.Marias] = GameCategory.CardsAndTiles,
        [GameType.Jass] = GameCategory.CardsAndTiles,
        [GameType.FiveHundred] = GameCategory.CardsAndTiles,
        [GameType.Tarok] = GameCategory.CardsAndTiles,
        [GameType.Scopa] = GameCategory.CardsAndTiles,
        [GameType.Chkobba] = GameCategory.CardsAndTiles,
        [GameType.Casino] = GameCategory.CardsAndTiles,
        [GameType.PiDeng] = GameCategory.CardsAndTiles,
        [GameType.TrenteEtQuarante] = GameCategory.CardsAndTiles,
        [GameType.Durak] = GameCategory.CardsAndTiles,
        [GameType.Zsir] = GameCategory.CardsAndTiles,
        [GameType.Murlan] = GameCategory.CardsAndTiles,
        [GameType.TienLen] = GameCategory.CardsAndTiles,
        [GameType.DouDizhu] = GameCategory.CardsAndTiles,
        [GameType.Arimaa] = GameCategory.ChessAndDraughts,
        [GameType.Homeworlds] = GameCategory.Territory,
        [GameType.Motley] = GameCategory.CardsAndTiles,
        [GameType.Smallholding] = GameCategory.Territory,
        [GameType.Tilewright] = GameCategory.CardsAndTiles,
        [GameType.TileRummy] = GameCategory.CardsAndTiles,
        [GameType.Wordweave] = GameCategory.CardsAndTiles,
        [GameType.Whispers] = GameCategory.Deduction,
        [GameType.KoiKoi] = GameCategory.CardsAndTiles,
        [GameType.Hanahuda] = GameCategory.CardsAndTiles,
        [GameType.SneezingDragons] = GameCategory.CardsAndTiles,
        [GameType.Picnic] = GameCategory.CardsAndTiles,
        [GameType.Lapidary] = GameCategory.CardsAndTiles,
        [GameType.YutNori] = GameCategory.RaceAndDice,
        [GameType.Sho] = GameCategory.RaceAndDice,
        [GameType.Tab] = GameCategory.RaceAndDice,
        [GameType.Okey] = GameCategory.CardsAndTiles,
        [GameType.Remi] = GameCategory.CardsAndTiles,
        [GameType.Okey101] = GameCategory.CardsAndTiles,
        [GameType.RemiEtalat] = GameCategory.CardsAndTiles,
        [GameType.LastMarble] = GameCategory.Capture,
        [GameType.PennyDrops] = GameCategory.RaceAndDice,
        [GameType.FaceFacts] = GameCategory.Deduction,
        [GameType.Clatter] = GameCategory.Skill,
        [GameType.MindTheTeeth] = GameCategory.Skill,
        [GameType.GrumpyDonkey] = GameCategory.Skill,
        [GameType.Rattletrap] = GameCategory.Skill,
        [GameType.MarketTown] = GameCategory.CardsAndTiles,
        [GameType.BranchLines] = GameCategory.LinesAndConnections,
        [GameType.Firebreak] = GameCategory.Territory,
        [GameType.Landfall] = GameCategory.Territory,
        [GameType.Continents] = GameCategory.Capture,
        [GameType.OrchardEcho] = GameCategory.Deduction,
        [GameType.BlackthornManor] = GameCategory.Deduction,
        [GameType.Muddle] = GameCategory.CardsAndTiles,
    };

    /// <summary>The kinds in the order the filters show them.</summary>
    public static IReadOnlyList<GameCategory> All { get; } = System.Enum.GetValues<GameCategory>();

    /// <summary>The game's kind (Capture for a game added without one, which a test catches).</summary>
    public static GameCategory For(GameType game) => Of.GetValueOrDefault(game, GameCategory.Capture);

    /// <summary>Whether <paramref name="game"/> has been given a kind.</summary>
    public static bool IsAssigned(GameType game) => Of.ContainsKey(game);

    public static string Name(GameCategory category) => category switch
    {
        GameCategory.ChessAndDraughts => "Chess & draughts",
        GameCategory.Capture => "Capture",
        GameCategory.LinesAndConnections => "Lines & connections",
        GameCategory.Territory => "Territory",
        GameCategory.Hunts => "Hunts",
        GameCategory.RaceAndDice => "Race & dice",
        GameCategory.Sowing => "Sowing",
        GameCategory.CardsAndTiles => "Cards & tiles",
        GameCategory.Deduction => "Bluff & deduce",
        GameCategory.Skill => "Aim & skill",
        GameCategory.Puzzles => "Puzzles & words",
        GameCategory.Quiz => "Quiz",
        _ => category.ToString(),
    };

    /// <summary>
    /// Whether <paramref name="game"/> matches a search: every word of <paramref name="query"/> is
    /// found in its name, tagline or kind (case and accents ignored, so "konane" finds Kōnane).
    /// </summary>
    public static bool Matches(GameDescriptor game, string? query)
    {
        if (string.IsNullOrWhiteSpace(query)) return true;
        var haystack = Fold($"{game.Name} {game.Tagline} {Name(For(game.Type))}");
        return query.Split(' ', System.StringSplitOptions.RemoveEmptyEntries).All(word => haystack.Contains(Fold(word)));
    }

    private static string Fold(string text)
    {
        var decomposed = text.Normalize(System.Text.NormalizationForm.FormD);
        var kept = decomposed.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark);
        return new string(kept.ToArray()).ToLowerInvariant();
    }
}
