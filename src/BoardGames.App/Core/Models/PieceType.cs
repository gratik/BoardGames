namespace BoardGames.App.Core.Models;

/// <summary>Defines the type of piece on a board cell.</summary>
public enum PieceType
{
    None,
    /// <summary>Standard mark (X or O) for Tic-Tac-Toe.</summary>
    Mark,
    /// <summary>Standard piece for Draughts.</summary>
    Pawn,
    /// <summary>Promoted piece for Draughts.</summary>
    King,
    /// <summary>The target piece in 'Take the Brain'.</summary>
    Brain,
    /// <summary>High-value piece in 'Take the Brain'.</summary>
    Numskull,
    /// <summary>Standard piece in 'Take the Brain'.</summary>
    Ninny,
    /// <summary>Chess Queen.</summary>
    Queen,
    /// <summary>Chess Rook.</summary>
    Rook,
    /// <summary>Chess Bishop.</summary>
    Bishop,
    /// <summary>Chess Knight.</summary>
    Knight,
    /// <summary>Battleship Carrier (5).</summary>
    Carrier,
    /// <summary>Battleship (4).</summary>
    Battleship,
    /// <summary>Battleship Cruiser (3).</summary>
    Cruiser,
    /// <summary>Battleship Submarine (3).</summary>
    Submarine,
    /// <summary>Battleship Destroyer (2).</summary>
    Destroyer,
    /// <summary>A hit mark.</summary>
    Hit,
    /// <summary>A miss mark.</summary>
    Miss,
    /// <summary>Mastermind Black Peg.</summary>
    BlackPeg,
    /// <summary>Mastermind White Peg.</summary>
    WhitePeg,
    /// <summary>Xiangqi advisor / Janggi guard: stays in the palace.</summary>
    Advisor,
    /// <summary>Xiangqi / Janggi elephant.</summary>
    Elephant,
    /// <summary>Xiangqi / Janggi cannon: captures by jumping a screen.</summary>
    Cannon,
    Lance,
    Silver,
    Gold,
    /// <summary>Game of the Amazons: an arrow that blocks its square for the rest of the game.</summary>
    Arrow,
    /// <summary>L'Attaque: a piece whose rank only its owner knows (the rank is in the cell's count).</summary>
    Concealed,
    /// <summary>L'Attaque: a piece whose rank both sides have seen in a battle.</summary>
    Revealed,
    /// <summary>Turn to Stone: a petrified thief or a fallen pillar, which belongs to nobody.</summary>
    Statue
}
