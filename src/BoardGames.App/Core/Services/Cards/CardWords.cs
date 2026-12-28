using System.Collections.Generic;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>The look of a pack: what its suits and court cards are called, and how its faces are drawn.</summary>
public enum Pack { French, Latin, German, Tarock, Flower, Tiles }

/// <summary>Cards and calls in words. The cards of every pack share <see cref="Card"/>'s numbering, so a Latin horseman is a queen here.</summary>
public static class CardWords
{
    /// <summary>The first of the 22 tarot trumps: I is 60, XXI is 80 and the Skeench (or Fool) 81.</summary>
    public const int FirstTarot = 60;
    public static bool IsTarot(int card) => card is >= FirstTarot and < FirstTarot + 22;
    /// <summary>The tarot pack's knights, one a suit, between the jack and the queen.</summary>
    public const int FirstKnight = 82;
    public static bool IsKnight(int card) => card is >= FirstKnight and < FirstKnight + 4;

    /// <summary>The 11s, 12s and red 13s of the pack for six at Five Hundred: 11 of spades is 86, 13 of diamonds 95.</summary>
    public const int FirstEleven = 86;
    public static bool IsExtra(int card) => card is >= FirstEleven and < FirstEleven + 10;
    public static int ExtraRank(int card) => 11 + (card - FirstEleven) / 4;
    public static int ExtraSuit(int card) => card >= FirstEleven + 8 ? card - FirstEleven - 7 : (card - FirstEleven) % 4;

    // ♠ ♥ ♦ ♣ in the other packs.
    private static readonly string[] LatinSuits = ["swords", "cups", "coins", "clubs"];
    private static readonly string[] GermanSuits = ["leaves", "hearts", "bells", "acorns"];
    private static readonly string[] LatinRanks = ["1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "Page", "Horse", "King"];
    private static readonly string[] GermanRanks = ["Ace", "2", "3", "4", "5", "6", "7", "8", "9", "10", "Unter", "Ober", "King"];
    private static readonly string[] TarotNames = ["I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI", "XII", "XIII", "XIV", "XV", "XVI", "XVII", "XVIII", "XIX", "XX", "XXI", "Fool"];

    public static string Suit(Pack pack, int suit) => pack switch { Pack.Latin => LatinSuits[suit], Pack.German => GermanSuits[suit], Pack.Tiles => TileColours[suit], _ => Card.SuitWords[suit] };

    private static readonly string[] TileColours = ["black", "red", "yellow", "blue"], TileMarks = ["⚫", "🔴", "🟡", "🔵"];

    /// <summary>A card by its short name: "7♥", "King of cups", "XXI".</summary>
    public static string Name(Pack pack, int card) => pack switch
    {
        Pack.Latin => $"{LatinRanks[Card.Rank(card) - 1]} of {LatinSuits[Card.Suit(card)]}",
        Pack.German => $"{GermanRanks[Card.Rank(card) - 1]} of {GermanSuits[Card.Suit(card)]}",
        Pack.Tiles => card >= 52 ? "joker" : $"{TileColours[Card.Suit(card)]} {Card.Rank(card)}",
        Pack.Tarock when IsTarot(card) => TarotNames[card - FirstTarot],
        Pack.Tarock when IsKnight(card) => $"Knight of {Card.SuitWords[card - FirstKnight]}",
        Pack.Tarock when Card.Rank(card) is var r and >= 11 => $"{(r == 11 ? "Jack" : r == 12 ? "Queen" : "King")} of {Card.SuitWords[Card.Suit(card)]}",
        _ when IsExtra(card) => $"{ExtraRank(card)}{Card.Suits[ExtraSuit(card)]}",
        _ => Card.Name(card),
    };

    /// <summary>The flat board's face for a card, and its class.</summary>
    public static (string Text, string Class) Face(Pack pack, int card)
    {
        if (pack is Pack.Tiles) return (card >= 52 ? "★" : $"{TileMarks[Card.Suit(card)]}{Card.Rank(card)}", "look-tile");
        if (pack is Pack.Tarock && IsTarot(card)) return (TarotNames[card - FirstTarot], "playing-card card-black");
        if (pack is Pack.Tarock && IsKnight(card)) return ($"C{Card.Suits[card - FirstKnight]}", card - FirstKnight is 1 or 2 ? "playing-card card-red" : "playing-card card-black");
        if (IsExtra(card)) return (Name(pack, card), ExtraSuit(card) is 1 or 2 ? "playing-card card-red" : "playing-card card-black");
        string[] marks = pack switch { Pack.Latin => ["⚔", "🏆", "🪙", "🌿"], Pack.German => ["🍃", "♥", "🔔", "🌰"], _ => Card.Suits };
        string rank = pack switch
        {
            Pack.Latin => Card.Rank(card) switch { 11 => "10", 12 => "11", 13 => "12", var r => $"{r}" },
            Pack.German => Card.Rank(card) switch { 1 => "A", 11 => "U", 12 => "O", 13 => "K", var r => $"{r}" },
            _ => "",
        };
        return (rank.Length > 0 ? rank + marks[Card.Suit(card)] : Card.Name(card), Card.IsRed(card) ? "playing-card card-red" : "playing-card card-black");
    }

    /// <summary>The words a plate can carry. The 3D board has the same list (<c>board3d/traditional/cards.js</c>): only add at the end.</summary>
    public static readonly IReadOnlyList<string> PlateWords =
    [
        "", "pass", "bid", "double", "redouble", "trumps", "no trumps", "alone", "attacks", "defends", "out", "takes", "tricks", "points", "landlord",
        "farmer", "koi-koi", "hold", "raise", "truco", "envido", "game", "misère", "solo", "null", "grand", "pairs", "play", "big", "small", "yes", "no", "ace", "king", "horse", "page", "calls", "Konter", "Matt", "Konter a Matt", "beat it", "don't beat it", "grease it", "don't grease it", "Contra", "Recontra", "Sant Vicenç", "two aces", "ace + king", "two kings", "pot", "fold",
    ];

    /// <summary>A plate that says a word, then a number and a suit (0 to 3, or 4 for no trumps) if given.</summary>
    public static int Plate(string word, int number = -1, int suit = -1)
    {
        int w = 0;
        while (PlateWords[w] != word) w++;
        return 1 + w + (number + 1) * 100 + (suit + 1) * 100_000;
    }

    public static string PlateText(int plate, Pack pack = Pack.French)
    {
        if (plate <= 0) return "";
        plate--;
        string word = PlateWords[plate % 100];
        int number = plate / 100 % 1000 - 1, suit = plate / 100_000 - 1;
        var parts = new List<string>();
        if (word.Length > 0) parts.Add(word);
        if (number >= 0) parts.Add($"{number}");
        if (suit >= 0) parts.Add(suit == 4 ? "no trumps" : pack == Pack.Latin ? Suit(pack, suit) : Card.Suits[suit]);
        return string.Join(' ', parts);
    }
}
