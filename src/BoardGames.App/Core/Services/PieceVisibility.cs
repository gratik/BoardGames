using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Decides whether a piece may be shown to the viewer (hidden information such as
/// Battleship fleets and the Code Breaker secret). Shared by the DOM cell and the 3D renderer.
/// </summary>
public static class PieceVisibility
{
    /// <summary>Index where the Code Breaker secret code starts (hidden from the breaker until game over).</summary>
    public const int CodeBreakerSecretStart = CodeBreakerRules.SecretCodeStart;

    /// <summary>
    /// Games where a player holds something the other mustn't see. Their moves give it away, so a game
    /// in progress isn't shared or saved, and a spectator online sees none of it.
    /// </summary>
    public static bool HidesInformation(GameType game) =>
        CellLooks.For(game) is { HidesInformation: true } || game is GameType.Battleship or GameType.CodeBreaker or GameType.Dominoes or GameType.CrazyEights or GameType.GinRummy or GameType.Cribbage or GameType.Hearts or GameType.Whist or GameType.Spades or GameType.Baloot or GameType.Belot or GameType.Mahjong or GameType.LAttaque or GameType.LiarsDice or GameType.Goofspiel or GameType.Concentration or GameType.Shires or GameType.Timberstack or GameType.SixFeathers or GameType.KnowYourOnions;

    /// <summary>The same for a rule set: some have secret hands where the game's others have none.</summary>
    public static bool HidesInformation(GameType game, int variant) => HidesInformation(game) || game.KeepsHandsPrivate(variant);

    /// <summary>
    /// Whether some players may see what others may not (a hand, a fleet), so that sharing one screen means
    /// passing it without looking. The games left out only hide what nobody may see yet: a bag, a deck, an answer.
    /// </summary>
    public static bool HasPrivateInformation(GameType game) => HidesInformation(game)
        && game is not (GameType.Concentration or GameType.Shires or GameType.Timberstack or GameType.SixFeathers
            or GameType.KnowYourOnions or GameType.Firebreak or GameType.Tilewright or GameType.Smallholding or GameType.LastMarble or GameType.TrenteEtQuarante);

    /// <summary>
    /// The same for a position: before anyone holds a card there is nothing to look away from, so the screen needn't be
    /// passed. Only games that say which cells are private can tell.
    /// </summary>
    public static bool HasPrivateInformation(GameType game, IGameRules rules, Board board) => KnockaboutRules.HasHands(game, board) || HasPrivateInformation(game)
        && (rules is IConcealing || CellLooks.For(game) is not { } look
            || Enumerable.Range(0, board.CellCount).Any(i => board.GetPiece(i) is var piece && piece != PieceType.None && look.IsPrivate(i, piece)));

    /// <summary>
    /// The board to show: the real one, or without what a side has done out of the other's sight
    /// (<see cref="IConcealing"/>). Computer games and finished games hide nothing.
    /// </summary>
    public static Board SeenBoard(IGameRules rules, Board board, GameResult result, GameMode mode, Player currentPlayer, Player humanSide) =>
        rules is HomeworldsRules && HomeworldsRules.SecretGame(board) ? HomeworldsRules.PublicBoard(board) :
        rules is OrchardEchoRules orchard ? orchard.SeenBy(board, mode switch
        {
            GameMode.PvP when result == GameResult.InProgress => currentPlayer,
            GameMode.PvC or GameMode.Online => humanSide,
            _ => Player.None
        }) :
        rules is IConcealing hides && result == GameResult.InProgress && mode != GameMode.CvC
            ? hides.SeenBy(board, Viewer(mode, currentPlayer, humanSide)) : board;

    /// <param name="humanSide">The human's side in PvC, or the viewer's seat online (<see cref="Player.None"/>
    /// for a spectator, who sees nothing hidden); ignored in hot-seat PvP and CvC.</param>
    public static bool IsVisible(
        GameType game,
        int index,
        Player owner,
        PieceType piece,
        GameResult result,
        GameMode mode,
        Player currentPlayer,
        Player humanSide = Player.X,
        int variant = 0)
    {
        if (game == GameType.Picnic && index is >= PicnicRules.Offer and < PicnicRules.Offer + 4)
            return owner != Player.None && mode != GameMode.CvC && owner == Viewer(mode, currentPlayer, humanSide)
                && (mode != GameMode.PvP || result == GameResult.InProgress);
        if (owner == Player.None) return true;
        if (game == GameType.Knockabout && variant == KnockaboutRules.IslandVariant)
            return KnockaboutRules.IsIslandHand(index)
                ? mode != GameMode.CvC && (mode != GameMode.PvP || result == GameResult.InProgress) && owner == Viewer(mode, currentPlayer, humanSide)
                : !KnockaboutRules.IsIslandSecret(index);
        // A refused bet can end Mus without a showdown. Only exposed hands
        // (Queens) are public, even in a replay of a finished game.
        if (game.KeepsHandsPrivate() && Cards.CardTable.IsHandCell(index))
        {
            if (piece == PieceType.Queen) return true;
            // Partners who may look at each other's cards (Truco) see both hands.
            if (piece == PieceType.Rook && owner != Player.None && Math.Abs(owner - (mode == GameMode.PvP ? currentPlayer : humanSide)) == 2)
                return mode != GameMode.CvC && result == GameResult.InProgress && (mode == GameMode.PvP ? currentPlayer : humanSide) != Player.None;
            return mode switch
            {
                GameMode.PvP => result == GameResult.InProgress && owner == currentPlayer,
                GameMode.CvC => false,
                _ => owner == humanSide
            };
        }
        if (result != GameResult.InProgress) return true;

        if (CellLooks.For(game) is { } look)
            return !look.IsPrivate(index, piece) || mode == GameMode.CvC || owner == Viewer(mode, currentPlayer, humanSide)
                || look.IsSharedWith(owner, piece, Viewer(mode, currentPlayer, humanSide));

        if (game == GameType.CrazyEights)
        {
            // Cards in a hand: the holder's own, all of them for spectators of a computer game. The piles are public.
            if (!CrazyEightsRules.IsHandCell(index) || mode == GameMode.CvC) return true;
            return owner == Viewer(mode, currentPlayer, humanSide);
        }

        if (game is GameType.Whist or GameType.Spades or GameType.Baloot or GameType.Belot)
        {
            // Even your partner's hand is hidden. (Spades keeps its hands in the same cells.)
            if (!WhistRules.IsHandCell(index) || mode == GameMode.CvC) return true;
            if (game == GameType.Spades && piece == PieceType.King) return false; // not looked at yet, by anyone: a blind nil is still open
            return owner == Viewer(mode, currentPlayer, humanSide);
        }

        if (game == GameType.Mahjong)
        {
            // Only the concealed hands are private (a winning hand is laid open: its tiles belong to no one).
            if (!MahjongRules.IsHandCell(index) || mode == GameMode.CvC) return true;
            return owner == Viewer(mode, currentPlayer, humanSide);
        }

        if (game == GameType.Hearts)
        {
            if (!HeartsRules.IsHandCell(index) || mode == GameMode.CvC) return true;
            return owner == Viewer(mode, currentPlayer, humanSide);
        }

        if (game == GameType.Cribbage)
        {
            // Only the cards in hand are private: played cards, the starter and the shown crib are face up.
            if (!CribbageRules.IsHandCell(index) || mode == GameMode.CvC) return true;
            return owner == Viewer(mode, currentPlayer, humanSide);
        }

        if (game == GameType.GinRummy)
        {
            if (!GinRummyRules.IsHandCell(index) || mode == GameMode.CvC) return true;
            return owner == Viewer(mode, currentPlayer, humanSide);
        }

        if (game == GameType.Goofspiel)
        {
            // Only a bid not yet turned over is private: the hands are known to everyone.
            if (!GoofspielRules.IsBidCell(index) || mode == GameMode.CvC) return true;
            return owner == Viewer(mode, currentPlayer, humanSide);
        }

        if (game == GameType.LetterMaze)
        {
            // In a timed round the dice belong to the player whose round it is, face down until they start.
            if (!LetterMazeRules.IsDieCell(index)) return true;
            return piece != PieceType.King && (mode == GameMode.CvC || owner == Viewer(mode, currentPlayer, humanSide));
        }

        if (game == GameType.LiarsDice)
        {
            // The dice under a cup: the holder's own, until the cups are lifted.
            if (!LiarsDiceRules.IsDieCell(index) || piece == PieceType.Revealed || mode == GameMode.CvC) return true;
            return owner == Viewer(mode, currentPlayer, humanSide);
        }

        if (game == GameType.Dominoes)
        {
            // Tiles in a hand: the holder's own, all of them for spectators. Tiles on the line are public.
            if (!DominoesRules.IsHandCell(index) || mode == GameMode.CvC) return true;
            return owner == Viewer(mode, currentPlayer, humanSide);
        }

        var viewer = Viewer(mode, currentPlayer, humanSide);

        if (game == GameType.LAttaque)
        {
            // Everyone sees where every piece stands; a rank only its owner, until a battle shows it.
            if (piece == PieceType.Revealed || mode == GameMode.CvC) return true;
            return owner == viewer;
        }

        if (game == GameType.CodeBreaker)
        {
            if (index < CodeBreakerSecretStart) return true;
            // The secret belongs to the code maker (O): visible to them, hidden from the breaker
            // and from CvC spectators until the game ends.
            return mode != GameMode.CvC && viewer == Player.O;
        }

        if (game != GameType.Battleship) return true;
        if (piece == PieceType.Hit || piece == PieceType.Miss) return true;
        if (mode == GameMode.CvC) return true;
        return owner == viewer;
    }

    /// <summary>
    /// Whose eyes are on the screen: against the computer, the human's side; online, the viewer's seat, or no
    /// one for a spectator (a second tab mustn't show a player the other side's secrets); in hot-seat PvP,
    /// whoever is to move.
    /// </summary>
    public static Player Viewer(GameMode mode, Player currentPlayer, Player humanSide) => mode switch
    {
        GameMode.Online => humanSide,
        GameMode.PvC => humanSide == Player.None ? Player.X : humanSide,
        _ => currentPlayer,
    };
}
