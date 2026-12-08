using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Rainbow Trail, a colour-card race for young children and 2 to 4 players. A winding garden path of
/// coloured stepping stones runs from the Start gate to the Rainbow's End. Each turn you draw a card
/// and move to the next stone of its colour (a double card: the second one). Landmark cards jump
/// straight to the Old Bridge, the Windmill or the Treehouse, forwards or back. Stopping on the
/// Hollow Log or the Stepping Stones carries you along a shortcut. If no stone of the colour is left
/// ahead, you reach the Rainbow's End and win. There are no choices to make: the cards decide.
///
/// Board cells (10×10): 0 is the Start, 1–72 the stones and landmarks, 73 the Rainbow's End; each
/// cell's count is a bitmask of the players on it (bit k = player k+1). Cells 80–94 hold the deck
/// (<see cref="CardDeck"/>), 95 the card just drawn (owner = who drew it, count = card + 1) and
/// 96 the pile. Drawing is a move <c>from = <see cref="DrawFrom"/> + card</c>, <c>to = the cell the
/// token ends on</c>; the rules keep no turn state, so the engine passes the turn round the table.
/// </summary>
public sealed class RainbowTrailRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.RainbowTrail;

    public const int BoardDimension = 10;
    public const int StartCell = 0, FinishCell = 73, Stones = 72;
    public const int DeckFirstCell = 80, LastCardCell = 95, PileCell = 96;
    public const int DrawFrom = 200_000;
    public static readonly int[] PlayerCounts = [2, 3, 4];

    public static readonly string[] Colours = ["red", "orange", "yellow", "green", "blue", "purple"];

    /// <summary>Landmark squares (no colour), in order along the path.</summary>
    public static readonly IReadOnlyDictionary<int, string> Landmarks = new Dictionary<int, string>
    {
        [10] = "Old Bridge", [31] = "Windmill", [55] = "Treehouse",
    };

    /// <summary>Shortcuts: stop on the first square and you are carried to the second.</summary>
    public static readonly IReadOnlyDictionary<int, (int To, string Name)> Shortcuts = new Dictionary<int, (int, string)>
    {
        [4] = (23, "Hollow Log"), [36] = (53, "Stepping Stones"),
    };

    /// <summary>Card kinds: 0–5 one colour, 6–11 double colour, 12–14 the landmarks in order.</summary>
    public const int DoubleOffset = 6, LandmarkOffset = 12, CardKinds = 15;
    public static readonly CardDeck Deck = new(DeckFirstCell, PileCell,
        [.. Enumerable.Repeat(6, 6), .. Enumerable.Repeat(2, 6), 1, 1, 1]);

    /// <summary>The colour of each square (index 0–5), or -1 for the Start, landmarks and the end.</summary>
    public static readonly int[] ColourOf = BuildColours();

    private static int[] BuildColours()
    {
        var colours = Enumerable.Repeat(-1, FinishCell + 1).ToArray();
        int next = 0;
        for (int sq = 1; sq <= Stones; sq++)
            if (!Landmarks.ContainsKey(sq)) colours[sq] = next++ % Colours.Length;
        return colours;
    }

    private readonly Random _random;

    public RainbowTrailRules() : this(new Random()) { }

    public RainbowTrailRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == BoardDimension && board.Depth == 1;
    private static int Players(Board board) => Math.Clamp(board.Players, 2, 4);
    private static bool InGame(Board board, Player p) => p != Player.None && (int)p <= Players(board);
    private static int Bit(Player p) => 1 << ((int)p - 1);

    public static string CardName(int card) => card switch
    {
        < DoubleOffset => Colours[card],
        < LandmarkOffset => $"double {Colours[card - DoubleOffset]}",
        _ => $"the {Landmarks.Values.ElementAt(card - LandmarkOffset)}",
    };

    // ── Tokens ──────────────────────────────────────────────────────

    /// <summary>Where <paramref name="p"/>'s token is (0 = Start … 73 = Rainbow's End).</summary>
    public static int SquareOf(Board board, Player p)
    {
        for (int sq = 0; sq <= FinishCell; sq++)
            if ((board.GetCount(sq) & Bit(p)) != 0) return sq;
        return StartCell;
    }

    public static IReadOnlyList<Player> PlayersOn(Board board, int sq) =>
        Enumerable.Range(1, 4).Where(i => (board.GetCount(sq) & (1 << (i - 1))) != 0).Select(i => (Player)i).ToList();

    private static void SetMask(Board board, int sq, int mask)
    {
        if (mask == 0) { board.UndoMove(sq); return; }
        int lowest = Enumerable.Range(1, 4).First(i => (mask & (1 << (i - 1))) != 0);
        board.MakeMove(sq, (Player)lowest, PieceType.Pawn);
        board.SetCount(sq, mask);
    }

    /// <summary>Where a token on <paramref name="from"/> lands after drawing <paramref name="card"/>, before any shortcut.</summary>
    public static int Landing(int from, int card)
    {
        if (card >= LandmarkOffset) return Landmarks.Keys.ElementAt(card - LandmarkOffset);
        int colour = card % DoubleOffset, times = card >= DoubleOffset ? 2 : 1;
        int sq = from;
        for (int k = 0; k < times; k++)
        {
            sq = Enumerable.Range(sq + 1, Math.Max(0, Stones - sq)).FirstOrDefault(s => ColourOf[s] == colour);
            if (sq == 0) return FinishCell; // none of that colour left ahead: on to the Rainbow's End
        }
        return sq;
    }

    /// <summary>Where the token ends: the landing square, or the far end of a shortcut.</summary>
    public static int Destination(int from, int card)
    {
        int sq = Landing(from, card);
        return Shortcuts.TryGetValue(sq, out var cut) ? cut.To : sq;
    }

    public static bool IsDraw(int from) => from >= DrawFrom && from < DrawFrom + CardKinds;

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        SetMask(board, StartCell, (1 << Players(board)) - 1);
        Deck.Fill(board);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        var home = PlayersOn(board, FinishCell);
        return home.Count > 0 ? home[0].WinFor() : GameResult.InProgress;
    }

    private bool CanDraw(Board board, Player p) =>
        IsValidBoard(board) && InGame(board, p) && CheckResult(board) == GameResult.InProgress;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => CanDraw(board, player) ? [-1] : [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!CanDraw(board, player)) return [];
        if (from == -1) return [PileCell];
        if (IsDraw(from) && Deck.CanDraw(board, from - DrawFrom)) return [Destination(SquareOf(board, player), from - DrawFrom)];
        return [];
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!IsDraw(from)) throw new ArgumentException("Draw a card with an encoded draw move.", nameof(from));
        if (!CanDraw(board, player)) throw new InvalidOperationException("This player can't draw now.");
        int card = from - DrawFrom;
        Deck.Draw(board, card);
        board.MakeMove(LastCardCell, player, PieceType.Hit);
        board.SetCount(LastCardCell, card + 1);

        int sq = SquareOf(board, player), end = Destination(sq, card);
        if (end == sq) return;
        SetMask(board, sq, board.GetCount(sq) & ~Bit(player));
        SetMask(board, end, board.GetCount(end) | Bit(player));
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        int best = PlayerTurns.InPlay(Players(board)).Where(p => p != maximizer).Select(p => SquareOf(board, p)).DefaultIfEmpty(0).Max();
        return SquareOf(board, maximizer) - best;
    }

    // ── Cards ───────────────────────────────────────────────────────

    /// <summary>A draw of the top card, encoded the way the engine stores moves.</summary>
    private int EncodeDraw(Board board, Player player, int card) =>
        (DrawFrom + card + 1) * 10000 + Destination(SquareOf(board, player), card);

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty) =>
        CanDraw(board, player) ? EncodeDraw(board, player, Deck.Pick(board, _random)) : null;

    /// <summary>Drawing is a button (or a click on the pile); the card is picked here and recorded with the move.</summary>
    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!CanDraw(board, player)) return [];
        int card = Deck.Pick(board, _random);
        return [new GameAction("🃏 Draw a card", DrawFrom + card, Destination(SquareOf(board, player), card), Primary: true, Cell: PileCell)];
    }

    public static string SquareName(int sq) =>
        sq == StartCell ? "the Start" : sq == FinishCell ? "the Rainbow's End"
        : Landmarks.TryGetValue(sq, out var name) ? $"the {name}" : $"{sq} ({Colours[ColourOf[sq]]})";

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!CanDraw(board, toMove)) return null;
        return $"You're on {SquareName(SquareOf(board, toMove))}. Draw a card.";
    }

    /// <summary>"Drew red: 3 → 9 (red)", "Drew the Windmill: 40 → the Windmill", "…, Hollow Log to 23 (…)".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsDraw(from)) return null;
        int card = from - DrawFrom, start = SquareOf(before, mover), landed = Landing(start, card), end = SquareOf(after, mover);
        string text = $"Drew {CardName(card)}: {(start == StartCell ? "Start" : start.ToString())} → {SquareName(landed)}";
        if (Shortcuts.TryGetValue(landed, out var cut) && end == cut.To) text += $", {cut.Name} to {SquareName(end)}";
        return text;
    }
}
