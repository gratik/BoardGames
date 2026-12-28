using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Models;

/// <summary>About how long one game takes at its default rules, for two people who know it.</summary>
public enum GameLength { Quick, Medium, Long }

/// <summary>How much there is to learn before a first game makes sense (not how hard it is to play well).</summary>
public enum GameEase { Easy, Some, Hard }

/// <summary>How long each game takes and how hard it is to learn: what the start screen's "help me choose" filters use.</summary>
public static class GameTraits
{
    private static readonly Dictionary<GameType, (GameLength Length, GameEase Ease)> Of = new()
    {
        [GameType.TicTacToe] = (GameLength.Quick, GameEase.Easy),
        [GameType.UltimateTicTacToe] = (GameLength.Medium, GameEase.Easy),
        [GameType.ConnectFour] = (GameLength.Quick, GameEase.Easy),
        [GameType.Gomoku] = (GameLength.Quick, GameEase.Easy),
        [GameType.Hex] = (GameLength.Medium, GameEase.Easy),
        [GameType.Y] = (GameLength.Medium, GameEase.Easy),
        [GameType.Threeways] = (GameLength.Medium, GameEase.Some),
        [GameType.Pegbridge] = (GameLength.Medium, GameEase.Some),
        [GameType.LinesOfAction] = (GameLength.Medium, GameEase.Some),
        [GameType.Fourfold] = (GameLength.Quick, GameEase.Some),

        [GameType.Chess] = (GameLength.Long, GameEase.Hard),
        [GameType.Xiangqi] = (GameLength.Long, GameEase.Hard),
        [GameType.Janggi] = (GameLength.Long, GameEase.Hard),
        [GameType.Shogi] = (GameLength.Long, GameEase.Hard),
        [GameType.Shatranj] = (GameLength.Long, GameEase.Hard),
        [GameType.Makruk] = (GameLength.Long, GameEase.Hard),
        [GameType.Senterej] = (GameLength.Long, GameEase.Hard),
        [GameType.Shatar] = (GameLength.Long, GameEase.Hard),
        [GameType.Sittuyin] = (GameLength.Long, GameEase.Hard),
        [GameType.Draughts] = (GameLength.Medium, GameEase.Easy),
        [GameType.Lasca] = (GameLength.Medium, GameEase.Some),
        [GameType.Camelot] = (GameLength.Medium, GameEase.Some),
        [GameType.TakeTheBrain] = (GameLength.Medium, GameEase.Some),
        [GameType.Breakthrough] = (GameLength.Quick, GameEase.Easy),
        [GameType.LAttaque] = (GameLength.Long, GameEase.Some),
        [GameType.Hnefatafl] = (GameLength.Medium, GameEase.Some),

        [GameType.Focus] = (GameLength.Medium, GameEase.Some),
        [GameType.Alquerque] = (GameLength.Medium, GameEase.Easy),
        [GameType.Fanorona] = (GameLength.Medium, GameEase.Some),
        [GameType.Konane] = (GameLength.Quick, GameEase.Easy),
        [GameType.Surakarta] = (GameLength.Medium, GameEase.Some),
        [GameType.HasamiShogi] = (GameLength.Medium, GameEase.Easy),
        [GameType.MakYek] = (GameLength.Medium, GameEase.Easy),
        [GameType.Kolowis] = (GameLength.Medium, GameEase.Easy),
        [GameType.Yote] = (GameLength.Medium, GameEase.Some),
        [GameType.NineMensMorris] = (GameLength.Medium, GameEase.Easy),
        [GameType.Morabaraba] = (GameLength.Medium, GameEase.Easy),
        [GameType.Chamgonu] = (GameLength.Medium, GameEase.Easy),
        [GameType.Overboard] = (GameLength.Medium, GameEase.Some),
        [GameType.PegSolitaire] = (GameLength.Quick, GameEase.Easy),
        [GameType.Shax] = (GameLength.Medium, GameEase.Easy),
        [GameType.Dara] = (GameLength.Medium, GameEase.Easy),
        [GameType.Kharbga] = (GameLength.Medium, GameEase.Easy),
        [GameType.Zamma] = (GameLength.Medium, GameEase.Easy),

        [GameType.Go] = (GameLength.Medium, GameEase.Hard),
        [GameType.Shires] = (GameLength.Long, GameEase.Some),
        [GameType.Othello] = (GameLength.Medium, GameEase.Easy),
        [GameType.Amazons] = (GameLength.Medium, GameEase.Some),
        [GameType.DotsAndBoxes] = (GameLength.Quick, GameEase.Easy),
        [GameType.Nim] = (GameLength.Quick, GameEase.Easy),
        [GameType.Sprouts] = (GameLength.Quick, GameEase.Easy),
        [GameType.MuTorere] = (GameLength.Quick, GameEase.Easy),
        [GameType.Outbreak] = (GameLength.Quick, GameEase.Easy),
        [GameType.Highstead] = (GameLength.Medium, GameEase.Easy),
        [GameType.Cornerstones] = (GameLength.Medium, GameEase.Easy),

        [GameType.FoxAndGeese] = (GameLength.Medium, GameEase.Easy),
        [GameType.BaghChal] = (GameLength.Medium, GameEase.Easy),
        [GameType.AaduPuli] = (GameLength.Medium, GameEase.Easy),
        [GameType.HareAndHounds] = (GameLength.Quick, GameEase.Easy),
        [GameType.TurnToStone] = (GameLength.Medium, GameEase.Some),

        [GameType.Backgammon] = (GameLength.Medium, GameEase.Some),
        [GameType.Ludo] = (GameLength.Long, GameEase.Easy),
        [GameType.Pachisi] = (GameLength.Long, GameEase.Some),
        [GameType.SnakesAndLadders] = (GameLength.Quick, GameEase.Easy),
        [GameType.Ur] = (GameLength.Medium, GameEase.Easy),
        [GameType.Senet] = (GameLength.Medium, GameEase.Some),
        [GameType.Goose] = (GameLength.Quick, GameEase.Easy),
        [GameType.Patolli] = (GameLength.Medium, GameEase.Some),
        [GameType.Puluc] = (GameLength.Medium, GameEase.Some),
        [GameType.RainbowTrail] = (GameLength.Quick, GameEase.Easy),
        [GameType.Knockabout] = (GameLength.Medium, GameEase.Easy),
        [GameType.ChineseCheckers] = (GameLength.Medium, GameEase.Easy),
        [GameType.LandlordsGame] = (GameLength.Long, GameEase.Some),
        [GameType.SwingsAndRoundabouts] = (GameLength.Medium, GameEase.Easy),
        [GameType.Yacht] = (GameLength.Medium, GameEase.Easy),
        [GameType.Farkle] = (GameLength.Medium, GameEase.Easy),
        [GameType.ShutTheBox] = (GameLength.Quick, GameEase.Easy),
        [GameType.Hedgerow] = (GameLength.Medium, GameEase.Easy),

        [GameType.Mancala] = (GameLength.Quick, GameEase.Easy),
        [GameType.ToguzKorgool] = (GameLength.Medium, GameEase.Some),
        [GameType.Bao] = (GameLength.Medium, GameEase.Hard),
        [GameType.Omweso] = (GameLength.Medium, GameEase.Some),

        [GameType.Dominoes] = (GameLength.Quick, GameEase.Easy),
        [GameType.Klondike] = (GameLength.Medium, GameEase.Easy),
        [GameType.FreeCell] = (GameLength.Medium, GameEase.Easy),
        [GameType.Spider] = (GameLength.Medium, GameEase.Some),
        [GameType.Pyramid] = (GameLength.Quick, GameEase.Easy),
        [GameType.Golf] = (GameLength.Quick, GameEase.Easy),
        [GameType.CrazyEights] = (GameLength.Quick, GameEase.Easy),
        [GameType.GinRummy] = (GameLength.Medium, GameEase.Some),
        [GameType.Cribbage] = (GameLength.Medium, GameEase.Hard),
        [GameType.Hearts] = (GameLength.Medium, GameEase.Some),
        [GameType.Whist] = (GameLength.Medium, GameEase.Some),
        [GameType.Spades] = (GameLength.Long, GameEase.Some),
        [GameType.Baloot] = (GameLength.Long, GameEase.Hard),
        [GameType.Belot] = (GameLength.Long, GameEase.Hard),
        [GameType.Mahjong] = (GameLength.Long, GameEase.Hard),
        [GameType.MahjongSolitaire] = (GameLength.Medium, GameEase.Easy),
        [GameType.Concentration] = (GameLength.Quick, GameEase.Easy),

        [GameType.Battleship] = (GameLength.Medium, GameEase.Easy),
        [GameType.CodeBreaker] = (GameLength.Quick, GameEase.Easy),
        [GameType.LiarsDice] = (GameLength.Medium, GameEase.Some),
        [GameType.Goofspiel] = (GameLength.Quick, GameEase.Easy),

        [GameType.Carrom] = (GameLength.Medium, GameEase.Easy),
        [GameType.Kalik] = (GameLength.Quick, GameEase.Easy),
        [GameType.Tika] = (GameLength.Quick, GameEase.Easy),
        [GameType.Lafo] = (GameLength.Quick, GameEase.Easy),
        [GameType.Timberstack] = (GameLength.Quick, GameEase.Easy),

        [GameType.Minesweeper] = (GameLength.Quick, GameEase.Easy),
        [GameType.EchoCave] = (GameLength.Quick, GameEase.Some),
        [GameType.Nonogram] = (GameLength.Medium, GameEase.Some),
        [GameType.LetterMaze] = (GameLength.Medium, GameEase.Easy),

        [GameType.SixFeathers] = (GameLength.Long, GameEase.Easy),
        [GameType.KnowYourOnions] = (GameLength.Medium, GameEase.Easy),

        [GameType.Sueca] = (GameLength.Medium, GameEase.Some),
        [GameType.Konter] = (GameLength.Medium, GameEase.Some),
        [GameType.Botifarra] = (GameLength.Medium, GameEase.Hard),
        [GameType.Kwin] = (GameLength.Medium, GameEase.Some),
        [GameType.Tarneeb] = (GameLength.Long, GameEase.Some),
        [GameType.Mus] = (GameLength.Long, GameEase.Some),
        [GameType.Truco] = (GameLength.Long, GameEase.Some),
        [GameType.Briscola] = (GameLength.Quick, GameEase.Some),
        [GameType.Zole] = (GameLength.Medium, GameEase.Hard),
        [GameType.Skat] = (GameLength.Medium, GameEase.Hard),
        [GameType.Marias] = (GameLength.Medium, GameEase.Hard),
        [GameType.Jass] = (GameLength.Long, GameEase.Hard),
        [GameType.FiveHundred] = (GameLength.Medium, GameEase.Hard),
        [GameType.Tarok] = (GameLength.Medium, GameEase.Hard),
        [GameType.Remi] = (GameLength.Medium, GameEase.Some),
        [GameType.Okey101] = (GameLength.Medium, GameEase.Some),
        [GameType.RemiEtalat] = (GameLength.Medium, GameEase.Some),
        [GameType.Okey] = (GameLength.Medium, GameEase.Some),
        [GameType.Tab] = (GameLength.Medium, GameEase.Some),
        [GameType.Sho] = (GameLength.Medium, GameEase.Easy),
        [GameType.YutNori] = (GameLength.Quick, GameEase.Easy),
        [GameType.DouDizhu] = (GameLength.Medium, GameEase.Some),
        [GameType.TienLen] = (GameLength.Medium, GameEase.Some),
        [GameType.Murlan] = (GameLength.Medium, GameEase.Some),
        [GameType.Zsir] = (GameLength.Quick, GameEase.Easy),
        [GameType.Durak] = (GameLength.Quick, GameEase.Some),
        [GameType.Casino] = (GameLength.Medium, GameEase.Some),
        [GameType.PiDeng] = (GameLength.Quick, GameEase.Some),
        [GameType.TrenteEtQuarante] = (GameLength.Quick, GameEase.Easy),
        [GameType.Chkobba] = (GameLength.Medium, GameEase.Some),
        [GameType.Scopa] = (GameLength.Medium, GameEase.Some),
        [GameType.UnderTheLog] = (GameLength.Medium, GameEase.Some),
        [GameType.Dameo] = (GameLength.Medium, GameEase.Some),
        [GameType.Tumbleweed] = (GameLength.Medium, GameEase.Some),
        [GameType.Arimaa] = (GameLength.Long, GameEase.Hard),
        [GameType.Motley] = (GameLength.Medium, GameEase.Easy),
        [GameType.Smallholding] = (GameLength.Quick, GameEase.Easy),
        [GameType.Tilewright] = (GameLength.Medium, GameEase.Some),
        [GameType.TileRummy] = (GameLength.Medium, GameEase.Some),
        [GameType.Wordweave] = (GameLength.Long, GameEase.Some),
        [GameType.Whispers] = (GameLength.Quick, GameEase.Easy),
        [GameType.KoiKoi] = (GameLength.Medium, GameEase.Some),
        [GameType.Hanahuda] = (GameLength.Medium, GameEase.Some),
        [GameType.SneezingDragons] = (GameLength.Quick, GameEase.Easy),
        [GameType.Picnic] = (GameLength.Quick, GameEase.Easy),
        [GameType.Lapidary] = (GameLength.Medium, GameEase.Some),
        [GameType.LastMarble] = (GameLength.Quick, GameEase.Easy),
        [GameType.PennyDrops] = (GameLength.Quick, GameEase.Easy),
        [GameType.FaceFacts] = (GameLength.Quick, GameEase.Easy),
        [GameType.Clatter] = (GameLength.Quick, GameEase.Easy),
        [GameType.MindTheTeeth] = (GameLength.Quick, GameEase.Easy),
        [GameType.GrumpyDonkey] = (GameLength.Quick, GameEase.Easy),
        [GameType.Rattletrap] = (GameLength.Medium, GameEase.Easy),
        [GameType.MarketTown] = (GameLength.Medium, GameEase.Some),
        [GameType.BranchLines] = (GameLength.Long, GameEase.Easy),
        [GameType.Firebreak] = (GameLength.Long, GameEase.Some),
        [GameType.Landfall] = (GameLength.Long, GameEase.Some),
        [GameType.Continents] = (GameLength.Long, GameEase.Some),
        [GameType.OrchardEcho] = (GameLength.Medium, GameEase.Easy),
        [GameType.BlackthornManor] = (GameLength.Medium, GameEase.Some),
        [GameType.Homeworlds] = (GameLength.Medium, GameEase.Hard),
        [GameType.Muddle] = (GameLength.Medium, GameEase.Some),
    };

    /// <summary>The game's length (Medium for a game added without one, which a test catches).</summary>
    public static GameLength Length(GameType game) => Of.TryGetValue(game, out var t) ? t.Length : GameLength.Medium;

    /// <summary>How hard the game is to learn (a few rules for a game added without one, which a test catches).</summary>
    public static GameEase Ease(GameType game) => Of.TryGetValue(game, out var t) ? t.Ease : GameEase.Some;

    /// <summary>Whether <paramref name="game"/> has been given a length and an ease.</summary>
    public static bool IsAssigned(GameType game) => Of.ContainsKey(game);

    public static string Name(GameLength length) => length switch
    {
        GameLength.Quick => "Under 10 minutes",
        GameLength.Medium => "10 to 30 minutes",
        _ => "Over 30 minutes",
    };

    public static string Name(GameEase ease) => ease switch
    {
        GameEase.Easy => "Easy to learn",
        GameEase.Some => "A few rules",
        _ => "Lots to learn",
    };

    /// <summary>The game's players in a few words: "1 player", "2 players", "2 to 4 players".</summary>
    public static string Players(GameDescriptor game)
    {
        if (game.Solo) return "1 player";
        if (game.Type == GameType.OrchardEcho) return "2 or 4 players";
        int min = game.SupportedPlayerCounts.Min(), max = Math.Max(game.SupportedPlayerCounts.Max(), game.Variants?.Max(v => v.Players?.Max() ?? 0) ?? 0);
        return min == max ? $"{min} players" : $"{min} to {max} players";
    }
}
