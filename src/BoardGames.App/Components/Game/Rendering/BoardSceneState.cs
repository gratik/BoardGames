using System.Text.Json;
using BoardGames.App.Core.Services.Cards;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.App.Components.Game.Rendering;

/// <summary>
/// Snapshot of everything the Babylon.js board renderer needs to draw a frame.
/// Hidden pieces are already stripped, so the browser never sees secret information.
/// </summary>
public sealed record BoardSceneState
{
    public required string Game { get; init; }
    public required int Size { get; init; }
    /// <summary>Columns in play when fewer than <see cref="Size"/> (Take the Brain); 0 means all.</summary>
    public int Columns { get; init; }
    public required int Depth { get; init; }
    public required string Result { get; init; }
    public required int CurrentPlayer { get; init; }
    public required string XColor { get; init; }
    public required string OColor { get; init; }

    /// <summary>How many players take part.</summary>
    public int Players { get; init; } = 2;
    /// <summary>The rules variant (Peg Solitaire draws its English or European board from it).</summary>
    public int Variant { get; init; }
    /// <summary>The seat whose view this is (against the computer or online); 1 (X) otherwise. Dominoes seats it nearest the camera.</summary>
    public int Viewer { get; init; } = 1;

    /// <summary>Games that draw only the near seat's cards, or everyone else's too small to use: a board that is passed round turns to whoever is to act.</summary>
    private static readonly HashSet<GameType> TurnsToMover =
    [
        GameType.Picnic, GameType.Landfall, GameType.BranchLines, GameType.BlackthornManor, GameType.SneezingDragons, GameType.Continents, GameType.MarketTown,
        GameType.Whispers, GameType.FaceFacts, GameType.Hanahuda, GameType.Lapidary, GameType.TileRummy, GameType.Okey101, GameType.RemiEtalat
    ];

    /// <summary>Each player's colour, X first (index = owner − 1).</summary>
    public string[] Colours { get; init; } = [];

    /// <summary>Kalik only: each player's name, X first, for the labels beside the beans.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string[]? BeanNames { get; init; }

    /// <summary>Owner per cell (0 = none, 1 = X, 2 = O, 3–6 = players 3–6) after visibility rules.</summary>
    public required int[] Owners { get; init; }

    /// <summary><see cref="PieceType"/> name per cell, or empty string when nothing is shown.</summary>
    public required string[] Pieces { get; init; }

    /// <summary>Only the signal labels visible to this viewer, indexed by sender.</summary>
    public string[]? Signals { get; init; }
    public string?[]? OrchardWords { get; init; }
    /// <summary>Per-cell quantities (Mancala seeds), otherwise empty.</summary>
    public int[] Counts { get; init; } = [];

    /// <summary>Direction pointer bit-masks per cell (Take the Brain only, otherwise empty).</summary>
    public required int[] Pointers { get; init; }

    public required int[] Clickable { get; init; }
    public required int[] ValidDestinations { get; init; }
    public required int[] WinLine { get; init; }
    public required int[] Fork { get; init; }
    public required int[] Block { get; init; }
    public required int[] Draw { get; init; }
    /// <summary>Cells a tutorial step points at.</summary>
    public int[] Spotlight { get; init; } = [];
    public int? Selected { get; init; }
    public int? Hint { get; init; }
    public required HeatCell[] Heat { get; init; }

    /// <summary>Translucent preview of what the hovered move would place (e.g. a Battleship hull).</summary>
    public GhostCell[] Ghost { get; init; } = [];

    /// <summary>Owner of each empty point once a Go game is over (0 = neutral), for the territory display.</summary>
    public int[] Territory { get; init; } = [];

    /// <summary>The cells the last move touched (from, then to), for the last-move highlight; in a replay, the last move shown.</summary>
    public int[] LastMove { get; init; } = [];

    /// <summary>Pieces each side has lost so far (games with captures), for the trays beside the board.</summary>
    public CapturedPiece[] Captured { get; init; } = [];

    /// <summary>3D quality switches chosen by the user.</summary>
    public GraphicsSettings Graphics { get; init; } = new();

    public required bool Perspective { get; init; }
    public required int RotationX { get; init; }
    public required int RotationZ { get; init; }
    public required int Spacing { get; init; }
    public required bool ResetAnim { get; init; }

    /// <summary>AI evaluation overlay for one cell; <c>T</c> is the score normalised to 0..1.</summary>
    public sealed record HeatCell(int Index, double? T, int? Score, string? Label);

    public sealed record GhostCell(int Index, int Owner, string Piece, int Count = 0);

    /// <summary>One lost piece: <c>Owner</c> is the side it belonged to.</summary>
    public sealed record CapturedPiece(int Owner, string Piece);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    /// <summary>Inputs from <see cref="GameBoard"/> parameters that are not on the engine.</summary>
    public sealed record ViewOptions
    {
        public string XColor { get; init; } = "#1976d2";
        public string OColor { get; init; } = "#d32f2f";
        public string[]? BeanNames { get; init; }
        /// <summary>Colours of players 3–6, in order, for games with more than two.</summary>
        public IReadOnlyList<string>? ExtraColours { get; init; }
        public int? Selected { get; init; }
        public int? Hint { get; init; }
        public IReadOnlyList<int>? ValidDestinations { get; init; }
        public IReadOnlyList<int>? HoveredValidDestinations { get; init; }
        public IReadOnlyList<int>? Fork { get; init; }
        public IReadOnlyList<int>? Block { get; init; }
        public IReadOnlyList<int>? Draw { get; init; }
        public IReadOnlyList<int>? Spotlight { get; init; }
        public IReadOnlyList<AiMoveEvaluation>? AiEvaluations { get; init; }
        public string VisualizationMode { get; init; } = "Heatmap";
        public int StepIndex { get; init; }
        public bool Perspective { get; init; }
        public int RotationX { get; init; } = 45;
        public int RotationZ { get; init; } = -35;
        public int Spacing { get; init; } = -140;
        public bool ResetAnim { get; init; }
        public int? HoveredIndex { get; init; }
        public GraphicsSettings Graphics { get; init; } = new();
    }

    /// <param name="board">Position to draw; defaults to the live board (a replay passes its own).</param>
    /// <param name="toMove">Side to move in that position; defaults to the engine's current player.</param>
    /// <param name="movesPlayed">In a replay, how many moves led to <paramref name="board"/> (for the last move and captures).</param>
    public static BoardSceneState Build(IGameEngine engine, ViewOptions view, IReadOnlyList<int> clickable, int[]? winLine,
        Board? board = null, Player? toMove = null, Player? viewer = null, int? movesPlayed = null)
    {
        bool live = board is null || ReferenceEquals(board, engine.Board);
        board ??= engine.Board;
        var mover = toMove ?? engine.CurrentPlayer;
        var real = board;
        board = PieceVisibility.SeenBoard(engine.Rules, board, engine.Result, engine.Mode, mover, viewer ?? engine.HumanSide);
        bool concealed = !ReferenceEquals(real, board);
        int count = board.CellCount;
        var owners = new int[count];
        var pieces = new string[count];
        var secret = new HashSet<int>(); // cells whose counts would give hidden pieces away
        bool hasPointers = engine.GameType == GameType.TakeTheBrain;
        var pointers = hasPointers ? new int[count] : [];

        var look = CellLooks.For(engine.GameType);
        var activeSeat = engine.GameType.KeepsHandsPrivate(board.Variant) && (!live || engine.GameType.WaitingForDeal(board))
            ? Player.None : mover;
        for (int i = 0; i < count; i++)
        {
            var owner = board[i];
            var piece = board.GetPiece(i);
            bool visible = PieceVisibility.IsVisible(engine.GameType, i, owner, piece, engine.Result, engine.Mode,
                activeSeat, viewer ?? engine.HumanSide, board.Variant);
            bool shown = visible && piece != PieceType.None;
            // A domino in someone else's hand shows its back: its owner and place, never its pips. So does a
            // hidden L'Attaque piece: where it stands, never its rank.
            bool back = !visible && piece != PieceType.None && look is not null || !visible && engine.GameType is GameType.Dominoes or GameType.CrazyEights or GameType.GinRummy or GameType.Cribbage or GameType.Hearts or GameType.Whist or GameType.Spades or GameType.Baloot or GameType.Belot or GameType.Mahjong or GameType.LAttaque or GameType.Goofspiel && piece != PieceType.None
                || !visible && engine.GameType == GameType.Knockabout && KnockaboutRules.IsIslandHand(i);
            owners[i] = shown || back ? (int)owner : 0;
            pieces[i] = back && look is not null && engine.GameType.KeepsHandsPrivate(board.Variant) ? nameof(PieceType.Pawn) : shown || back ? piece.ToString() : string.Empty;
            if (!visible || look?.IsSecret(i) == true || (engine.GameType == GameType.Dominoes && DominoesRules.IsSecret(i)) || (engine.GameType == GameType.CrazyEights && CrazyEightsRules.IsSecret(i)) || (engine.GameType == GameType.GinRummy && GinRummyRules.IsSecret(i)) || (engine.GameType == GameType.Cribbage && CribbageRules.IsSecret(i)) || (engine.GameType == GameType.Hearts && HeartsRules.IsSecret(i)) || (engine.GameType == GameType.Spades && SpadesRules.IsSecret(i)) || (engine.GameType == GameType.Mahjong && MahjongRules.IsSecret(i)) || (engine.GameType == GameType.Goofspiel && GoofspielRules.IsSecret(i)) || (engine.GameType == GameType.Minesweeper && MinesweeperRules.IsSecret(i, board.Size)) || (engine.GameType == GameType.Concentration && ConcentrationRules.IsSecret(i)) || (engine.GameType == GameType.Shires && ShiresRules.IsSecret(i)) || (engine.GameType == GameType.Timberstack && TimberstackRules.IsSecret(i)) || (engine.GameType == GameType.SixFeathers && SixFeathersRules.IsSecret(i)) || (engine.GameType == GameType.KnowYourOnions && KnowYourOnionsRules.IsSecret(i))) secret.Add(i);
            if (hasPointers) pointers[i] = engine.Rules.GetPointers(i);
        }

        var signals = PartnerSignals.Plates(engine.GameType, board, engine.Mode, toMove.HasValue ? Player.None : activeSeat, viewer ?? engine.HumanSide);
        if (signals != null)
            for (int s = 0; s < signals.Length; s++)
                if (signals[s].Length != 0)
                {
                    owners[s] = s + 1;
                    pieces[s] = nameof(PieceType.Mark);
                }

        bool roles = engine.GameType == GameType.Homeworlds && HomeworldsRules.SecretGame(board);
        // A shopping list marks which of four cards are playable, which is for the chooser alone.
        bool picnic = engine.GameType == GameType.Picnic;
        bool privateTurn = picnic && (engine.Mode is GameMode.Online or GameMode.PvC && (viewer ?? engine.HumanSide) != mover
            || engine.Mode == GameMode.CvC || !live);
        // A button's move is a number beyond the board, and for a deal it holds the seed that decides every hidden card:
        // only cells of the board may reach the browser.
        int[] OnBoard(IEnumerable<int>? cells) => [.. (cells ?? []).Where(i => i >= 0 && i < count)];
        clickable = privateTurn ? [] : OnBoard(clickable);
        var destinations = new SortedSet<int>(OnBoard(view.ValidDestinations));
        destinations.UnionWith(OnBoard(view.HoveredValidDestinations));

        if (privateTurn) destinations.Clear();
        return new BoardSceneState
        {
            Game = engine.GameType.ToString(),
            Size = board.Size,
            Columns = BoardShape.Columns(engine.GameType, board.Size),
            Depth = board.Depth,
            Result = engine.Result.ToString(),
            CurrentPlayer = (int)mover,
            XColor = view.XColor,
            OColor = view.OColor,
            Players = board.Players,
            Variant = board.Variant,
            Viewer = TurnsToMover.Contains(engine.GameType) && engine.Mode == GameMode.PvP ? (int)mover
                : engine.Mode is GameMode.PvC or GameMode.Online && (viewer ?? engine.HumanSide) is var seat && seat != Player.None ? (int)seat : (int)Player.X,
            BeanNames = view.BeanNames,
            Colours = [view.XColor, view.OColor, .. (view.ExtraColours ?? []).Take(Math.Max(0, board.Players - 2))],
            Owners = owners,
            Pieces = pieces,
            Pointers = pointers,
            Signals = signals,
            OrchardWords = engine.GameType == GameType.OrchardEcho && TableGame.StageOf(board) != TableGame.Stage.Undealt
                ? Enumerable.Range(0,count).Select(i => OrchardEchoRules.Tiles.Contains(i) ? OrchardEchoRules.Word(board,i)
                    : i == OrchardEchoRules.ClueCell ? OrchardEchoRules.ClueInPlay(board) : null).ToArray()
                : null,
            Counts = SendsCounts(engine.GameType)
                ? Enumerable.Range(0, count).Select(i => secret.Contains(i) ? 0 : board.GetCount(i)).ToArray()
                : [],
            Clickable = [.. clickable],
            ValidDestinations = [.. destinations],
            WinLine = winLine ?? [],
            Fork = [.. view.Fork ?? []],
            Block = [.. view.Block ?? []],
            Draw = [.. view.Draw ?? []],
            Spotlight = privateTurn ? [] : OnBoard(view.Spotlight),
            Selected = privateTurn ? null : view.Selected,
            Hint = privateTurn || view.Hint >= count ? null : view.Hint,
            Heat = roles ? [] : BuildHeat(view, board),
            Perspective = view.Perspective,
            RotationX = view.RotationX,
            RotationZ = view.RotationZ,
            Spacing = view.Spacing,
            ResetAnim = view.ResetAnim,
            Ghost = live ? BuildGhost(engine, view, clickable) : [],
            Graphics = view.Graphics,
            LastMove = concealed ? [] : OnBoard(live ? LastMoveCells(engine, engine.MoveHistory?.Count ?? 0)
                : movesPlayed is int played ? LastMoveCells(engine, played) : []),
            Captured = live ? BuildCaptured(CapturedPieces.Of(engine))
                : movesPlayed is not null ? BuildCaptured(CapturedPieces.At(engine, real)) : [],
            Territory = engine.GameType == GameType.Go && engine.Result != GameResult.InProgress
                ? GoRules.Territory(board).Select(p => (int)p).ToArray()
                : [],
        };
    }

    /// <summary>
    /// A game's opening position, for the start screen's board previews: built from a fresh rules
    /// instance (so live games are untouched) with default colours and light graphics settings.
    /// </summary>
    public static BoardSceneState Preview(GameDescriptor game, int players = 2)
    {
        var rules = (IGameRules)Activator.CreateInstance(game.RulesType)!;
        var board = new Board(new BoardConfiguration(game.BoardSize, game.WinLength ?? game.BoardSize, game.Depth) { Players = players });
        rules.InitializeBoard(board);
        int count = board.CellCount;
        var owners = new int[count];
        var pieces = new string[count];
        for (int i = 0; i < count; i++)
        {
            bool shown = board.GetPiece(i) != PieceType.None && board[i] != Player.None;
            owners[i] = shown ? (int)board[i] : 0;
            pieces[i] = shown ? board.GetPiece(i).ToString() : string.Empty;
        }
        return new BoardSceneState
        {
            Game = game.Type.ToString(),
            Size = board.Size,
            Columns = BoardShape.Columns(game.Type, board.Size),
            Depth = board.Depth,
            Result = GameResult.InProgress.ToString(),
            CurrentPlayer = (int)Player.X,
            XColor = "#1976d2",
            OColor = "#d32f2f",
            Owners = owners,
            Pieces = pieces,
            Pointers = game.Type == GameType.TakeTheBrain ? Enumerable.Range(0, count).Select(rules.GetPointers).ToArray() : [],
            Counts = SendsCounts(game.Type)
                ? Enumerable.Range(0, count).Select(board.GetCount).ToArray()
                : [],
            Clickable = [],
            ValidDestinations = [],
            WinLine = [],
            Fork = [],
            Block = [],
            Draw = [],
            Heat = [],
            Perspective = false,
            RotationX = 45,
            RotationZ = -35,
            Spacing = -140,
            ResetAnim = false,
            Graphics = new GraphicsSettings(Backgrounds: true, Shadows: true, Effects: false, Animations: false),
        };
    }

    /// <summary>Decodes the engine's last move ((from + 1) * 10000 + to; from is -1 for placements).</summary>
    private static int[] LastMoveCells(IGameEngine engine, int movesPlayed)
    {
        var history = engine.MoveHistory;
        if (history is null || movesPlayed <= 0 || movesPlayed > history.Count) return [];
        if (engine.GameType.KeepsHandsPrivate()) return []; // Seed, picked slot or discard mask
        int move = history[movesPlayed - 1];
        int from = move / 10000 - 1, to = move % 10000;
        // A Weis kept quiet travels with the card played, and must look like any other card.
        if (engine.GameType == GameType.Jass && CardTable.IsHandCell(from - JassRules.SilentFrom)) from -= JassRules.SilentFrom;
        // The deal seed, picked slot and copy target are private.
        if (engine.GameType == GameType.Picnic) return [];
        // Firebreak button sources encode actions, including the secret shuffle seed.
        if (engine.GameType == GameType.Hanahuda && from >= HanahudaRules.EndFrom) return [];
        if (engine.GameType == GameType.Firebreak && from != -1) return [];
        // So does the deal of Knockabout's island partners.
        if (engine.GameType == GameType.Knockabout && from is >= KnockaboutRules.DealFrom and < KnockaboutRules.DrawFrom) return [];
        return from >= 0 && from != to ? [from, to] : [to];
    }

    private static CapturedPiece[] BuildCaptured(CapturedPieces.Losses losses)
    {
        return [.. Expand(losses.X, Player.X), .. Expand(losses.O, Player.O)];

        static IEnumerable<CapturedPiece> Expand(IReadOnlyList<(PieceType Type, int Count)> lost, Player owner) =>
            lost.SelectMany(l => Enumerable.Repeat(new CapturedPiece((int)owner, l.Type.ToString()), l.Count));
    }

    /// <summary>
    /// Battleship placement preview: simulate the hovered click on a copy of the board and
    /// show the ship squares it would add. Only the mover's own pieces are previewed.
    /// </summary>
    private static GhostCell[] BuildGhost(IGameEngine engine, ViewOptions view, IReadOnlyList<int> clickable)
    {
        if (engine.GameType != GameType.Battleship && CellLooks.For(engine.GameType) is not { ShowsGhost: true } || view.HoveredIndex is not int hovered || !clickable.Contains(hovered))
            return [];
        var player = engine.CurrentPlayer;
        var before = engine.Board;
        var after = before.Clone();
        try { engine.Rules.ExecuteMove(after, -1, hovered, player); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return []; }

        var ghost = new List<GhostCell>();
        for (int i = 0; i < after.CellCount; i++)
        {
            var piece = after.GetPiece(i);
            if (after[i] != player || piece == before.GetPiece(i) || engine.GameType != GameType.Battleship && before.GetPiece(i) != PieceType.None || piece is PieceType.Hit or PieceType.Miss) continue;
            ghost.Add(new GhostCell(i, (int)player, piece.ToString(), after.GetCount(i)));
        }
        return [.. ghost];
    }

    private static HeatCell[] BuildHeat(ViewOptions view, Board board)
    {
        var evals = view.AiEvaluations;
        if (evals is null || evals.Count == 0) return [];

        IEnumerable<AiMoveEvaluation> shown = view.VisualizationMode switch
        {
            "Heatmap" => evals,
            "Step" when view.StepIndex >= 0 && view.StepIndex < evals.Count => [evals[view.StepIndex]],
            _ => [],
        };

        // Normalise over cells that can actually be drawn (empty ones), so stale scores don't skew colours.
        var scored = evals
            .Where(e => e.Score is not null && e.Index >= 0 && e.Index < board.CellCount && board[e.Index] == Player.None)
            .Select(e => e.Score!.Value)
            .ToList();
        int min = scored.Count > 0 ? scored.Min() : 0;
        int max = scored.Count > 0 ? scored.Max() : 0;
        bool showColour = view.VisualizationMode == "Heatmap";

        return shown
            .Where(e => e.Index >= 0 && e.Index < board.CellCount && board[e.Index] == Player.None)
            .Select(e => new HeatCell(
                e.Index,
                showColour && e.Score is int s ? (max == min ? 1.0 : (s - min) / (double)(max - min)) : null,
                e.Score,
                e.Label))
            .ToArray();
    }

    /// <summary>Games whose 3D view reads the cells' counts (seeds, stacks, dice, promotions, pieces in hand).</summary>
    private static bool SendsCounts(GameType game) => CellLooks.For(game) is not null || game is GameType.TurnToStone or GameType.Shax or GameType.SwingsAndRoundabouts or GameType.SixFeathers or GameType.KnowYourOnions or GameType.LAttaque or GameType.Klondike or GameType.FreeCell or GameType.Spider or GameType.Pyramid or GameType.Golf or GameType.Pegbridge or GameType.Mancala or GameType.ToguzKorgool or GameType.NineMensMorris or GameType.Morabaraba or GameType.Sprouts or GameType.Chamgonu or GameType.Backgammon or GameType.SnakesAndLadders or GameType.Ludo or GameType.Pachisi or GameType.RainbowTrail or GameType.Knockabout or GameType.Ur or GameType.Senet or GameType.Goose or GameType.BaghChal or GameType.AaduPuli or GameType.Shogi or GameType.Bao or GameType.Omweso or GameType.Patolli or GameType.Puluc or GameType.Lasca or GameType.Focus or GameType.Hedgerow or GameType.Fourfold or GameType.Yote or GameType.Dominoes or GameType.CrazyEights or GameType.GinRummy or GameType.Cribbage or GameType.Hearts or GameType.Whist or GameType.Mahjong or GameType.MahjongSolitaire or GameType.LandlordsGame or GameType.Yacht or GameType.ShutTheBox or GameType.Farkle or GameType.Carrom or GameType.LiarsDice or GameType.Goofspiel or GameType.Minesweeper or GameType.Nonogram or GameType.Concentration or GameType.LetterMaze or GameType.Spades or GameType.Baloot or GameType.Belot or GameType.Shires or GameType.Timberstack;
}
