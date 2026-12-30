using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;

namespace BoardGames.App.Core.Review;

/// <summary>
/// How the review weighs a position in one game, so it can spot mistakes short of a lost or missed win.
/// The computer players' own scores are tuned for choosing moves, not for explaining them, so most games
/// get a plain count here: pieces, boxes, seeds or steps, where the difference can be said in words.
/// </summary>
/// <param name="Score">The position from the given player's side: higher is better, zero-sum between the two.</param>
/// <param name="Margin">The smallest difference worth reporting.</param>
/// <param name="Words">Says a difference in words: "a rook", "2 seeds", "3 steps in the race".</param>
/// <param name="MaxDepth">How many moves past the one reviewed to look (captures are followed further).</param>
public sealed record ReviewScale(Func<IGameRules, Board, Player, int> Score, int Margin, Func<int, string> Words, int MaxDepth = 2)
{
    /// <summary>The score counts things won and lost, so captures are followed past the depth and a loss can be named.</summary>
    public bool Counts { get; init; } = true;

    /// <summary>
    /// Turns strictly alternate and captures are never compulsory, so a position can be cut off on its
    /// score before its moves are worked out (much faster).
    /// </summary>
    public bool Plain { get; init; }

    /// <summary>
    /// Won on a final count, so a win can take many moves to finish: finishing it later than possible is
    /// no mistake, and missed wins aren't looked for.
    /// </summary>
    public bool WonOnCount { get; init; }

    /// <summary>When set, only positions where this holds are weighed.</summary>
    public Func<IGameRules, Board, Player, bool>? When { get; init; }

    /// <summary>
    /// For solved games: 1, 0 or -1 as <c>me</c> wins, draws or loses with best play, <c>toMove</c> to move.
    /// Replaces the search.
    /// </summary>
    public Func<Board, Player, Player, int>? Solved { get; init; }

    private static Player Other(Player p) => p == Player.X ? Player.O : Player.X;

    // ── The scales ──────────────────────────────────────────────────

    /// <summary>The scale for <paramref name="game"/>; null when it can't be reviewed or has nothing to weigh.</summary>
    public static ReviewScale? For(GameType game) => Scales.GetValueOrDefault(game);

    private static readonly Dictionary<GameType, ReviewScale> Scales = new()
    {
        // Pieces of different worth, plus lightweight positional terms for review.
        [GameType.Chess] = new(ChessReviewScore, 90, v => v switch
        {
            >= 1050 => "more than a queen", >= 800 => "a queen", >= 450 => "a rook", >= 280 => "a knight or bishop",
            >= 180 => "two pawns", >= 130 => "a rook for a knight or bishop", >= 85 => "a pawn", _ => "positional edge",
        }) { Plain = true },
        // Chess's older relatives, at the worth their own engine gives each piece.
        [GameType.Shatranj] = ChessKin(queen: 180, elephant: 140, "a ferz", "an elephant"),
        [GameType.Senterej] = ChessKin(queen: 180, elephant: 140, "a ferz", "an elephant", "a horse"),
        [GameType.Makruk] = ChessKin(queen: 180, elephant: 270, "a met", "a khon"),
        [GameType.Shatar] = ChessKin(queen: 800, elephant: 0, "a bers", ""),
        [GameType.Sittuyin] = ChessKin(queen: 180, elephant: 270, "a general", "an elephant") with { When = (_, b, _) => !SittuyinRules.Placing(b) },
        [GameType.Xiangqi] = new(XiangqiReviewScore, 90, v => v switch
        {
            >= 1050 => "more than a chariot", >= 750 => "a chariot", >= 330 => "a horse or cannon", >= 180 => "an advisor or elephant", >= 85 => "a soldier", _ => "positional edge",
        }) { Plain = true },
        [GameType.Janggi] = new(JanggiReviewScore, 180, v => v switch
        {
            >= 1500 => "more than a chariot", >= 1000 => "a chariot", >= 600 => "a cannon", >= 400 => "a horse", >= 260 => "an elephant or guard", >= 150 => "a soldier", _ => "positional edge",
        }) { Plain = true },
        // Its own score is nearly all material, pieces in hand included; keep the margin above noise while surfacing positional swings too.
        [GameType.Shogi] = new((r, b, p) => r.HeuristicEvaluate(b, p), 260, v => v switch
        {
            >= 1100 => "a rook or bishop, or more", >= 700 => "a rook or bishop", >= 420 => "a gold or silver", >= 180 => "a knight or lance", _ => "positional edge",
        }),
        [GameType.TakeTheBrain] = new(Material(t => t switch { PieceType.Numskull => 100, PieceType.Ninny => 25, _ => 0 }), 25,
            v => v >= 85 ? Count(v, 100, "a numskull", "numskulls") : Count(v, 25, "a ninny", "ninnies")) { Plain = true },
        [GameType.Draughts] = new(DraughtsReviewScore, 90, v => v >= 230 ? "a king or more" : v >= 130 ? "a king" : v >= 85 ? "a man" : "positional edge", 3),
        [GameType.Dameo] = new(DameoReviewScore, 90, v => v >= 330 ? "a king or more" : v >= 230 && v < 270 ? "a king for a man" : v >= 85 ? Count(v, 100, "a man", "men") : "positional edge"),
        [GameType.Lasca] = new(LascaReviewScore, 90, v => v >= 350 ? "several pieces" : v >= 85 ? Count(v, 140, "a piece", "pieces") : "positional edge", 3),
        [GameType.Camelot] = new(CamelotReviewScore, 90, v => v is >= 130 and < 180 ? "a knight" : v >= 85 ? Count(v, 110, "a piece", "pieces") : "positional edge"),

        // The aim is to take the sides of the other snail; one more or less comes and goes, two is worth a word.
        [GameType.UnderTheLog] = new((_, b, p) => UnderTheLogRules.SidesTaken(b, Other(p)) - UnderTheLogRules.SidesTaken(b, p), 2, v => $"{v} sides of a snail") { Counts = false },

        // Pieces that are all alike.
        [GameType.Breakthrough] = Pieces(Material(_ => 100), "a pawn", "pawns") with { Plain = true },
        [GameType.Hnefatafl] = Pieces(Material(t => t == PieceType.King ? 0 : 100), "a piece", "pieces") with { Plain = true },
        [GameType.NineMensMorris] = Pieces(MorrisMen, "a man", "men"),
        [GameType.Morabaraba] = Pieces(MorrisMen, "a cow", "cows"),
        [GameType.Chamgonu] = Pieces(MorrisMen, "a man", "men"),
        [GameType.Shax] = Pieces(MorrisMen, "a man", "men"),
        [GameType.Dara] = Pieces((_, b, p) => 100 * (DaraRules.Total(b, p) - DaraRules.Total(b, Other(p))), "a piece", "pieces"),
        [GameType.Kharbga] = Pieces((_, b, p) => 100 * (KharbgaRules.Total(b, p) - KharbgaRules.Total(b, Other(p))), "a stone", "stones"),
        [GameType.Zamma] = new(ZammaReviewScore, 90, v => v is >= 330 and < 480 ? "a mullah" : v >= 85 ? Count(v, 100, "a man", "men") : "positional edge", 3),
        [GameType.FoxAndGeese] = Pieces((_, b, p) => FoxAndGeeseRules.GeeseLeft(b) * (p == FoxAndGeeseRules.Geese ? 100 : -100), "a goose", "geese"),
        [GameType.BaghChal] = Pieces(Goats, "a goat", "goats"),
        [GameType.AaduPuli] = Pieces(Goats, "a goat", "goats"),
        [GameType.Alquerque] = Pieces(Material(_ => 100), "a piece", "pieces", 3),
        [GameType.Kolowis] = Pieces(Material(_ => 100), "a piece", "pieces", 3),
        [GameType.Fanorona] = Pieces(Material(_ => 100), "a piece", "pieces"),
        [GameType.Surakarta] = Pieces((_, b, p) => 100 * (SurakartaRules.Pieces(b, p) - SurakartaRules.Pieces(b, Other(p))), "a piece", "pieces"),
        [GameType.Yote] = Pieces(YotePieces, "a piece", "pieces", 3),
        [GameType.HasamiShogi] = Pieces(SandwichMen, "a piece", "pieces"),
        [GameType.MakYek] = Pieces(SandwichMen, "a piece", "pieces"),
        [GameType.Overboard] = Pieces((_, b, p) => 100 * (OverboardRules.Lost(b, Other(p)) - OverboardRules.Lost(b, p)), "a marble", "marbles"),
        // Counters change hands by the handful every turn: only a big swing means anything.
        [GameType.Outbreak] = new((_, b, p) => 100 * (OutbreakRules.Count(b, p) - OutbreakRules.Count(b, Other(p))), 300, v => Count(v, 100, "a counter", "counters")) { Counts = false },

        // Won on a count.
        // Only a move that gives boxes away: leaving the last two of a chain on purpose is good play, not a slip.
        [GameType.DotsAndBoxes] = new((_, b, p) => 100 * (DotsAndBoxesRules.Score(b, p) - DotsAndBoxesRules.Score(b, Other(p))), 100, v => Count(v, 100, "a box", "boxes"), 0)
        {
            WonOnCount = true,
            When = (r, b, p) => !r.GetValidDestinations(b, -1, p).Any(l => ClosesABox(r, b, l, p)),
        },
        [GameType.Mancala] = new(SeedsBanked, 400, v => Count(v, 100, "a seed", "seeds"), 4) { Counts = false, WonOnCount = true },
        [GameType.ToguzKorgool] = new(SeedsBanked, 800, v => Count(v, 100, "a seed", "seeds"), 4) { Counts = false, WonOnCount = true },
        [GameType.Omweso] = new((_, b, p) => 100 * (OmwesoRules.Seeds(b, p == Player.X ? 0 : 1) - OmwesoRules.Seeds(b, p == Player.X ? 1 : 0)), 300, v => Count(v, 100, "a seed", "seeds"), 2) { Counts = false, When = (_, b, _) => OmwesoRules.CanLookAhead(b) },
        [GameType.Go] = new((r, b, p) => r.HeuristicEvaluate(b, p), 4, v => Count(v, 1, "a point", "points"), 0) { Counts = false, WonOnCount = true, When = (_, b, _) => b.Size == GoRules.Size },
        [GameType.Amazons] = new((r, b, p) => r.HeuristicEvaluate(b, p), 40, v => v >= 1000 ? "" : Count(v, 10, "a square of territory", "squares of territory"), 0) { Counts = false },
        [GameType.Bao] = new((r, b, p) => r.HeuristicEvaluate(b, p), 300, _ => "", 2) { Counts = false },
        [GameType.Highstead] = new((r, b, p) => r.HeuristicEvaluate(b, p), 120, _ => "", 2) { Counts = false, When = (_, b, _) => HighsteadRules.CanLookAhead(b) },

        // Races and connections: how much further one side has to go than the other.
        [GameType.Hedgerow] = new((r, b, p) => r.HeuristicEvaluate(b, p), 200, v => Count(v, 100, "a step in the race", "steps in the race")) { Counts = false },
        [GameType.Hex] = new((_, b, p) => Gap(HexRules.Distance(b, p), HexRules.Distance(b, Other(p))), 200, StonesBehind) { Counts = false },
        [GameType.Y] = new((_, b, p) => Gap(YRules.Distance(b, p), YRules.Distance(b, Other(p))), 200, StonesBehind) { Counts = false },
        [GameType.Pegbridge] = new((_, b, p) => Gap(PegbridgeRules.Distance(b, p), PegbridgeRules.Distance(b, Other(p))), 200, StonesBehind) { Counts = false },
        // The choice between ordinary steps isn't worth a word: a good chain of hops that was there is.
        [GameType.ChineseCheckers] = new((_, b, p) => 100 * (ChineseCheckersRules.StepsToGoal(b, Other(p)) - ChineseCheckersRules.StepsToGoal(b, p)), 300, v => Count(v, 100, "a step", "steps")) { Counts = false },

        // Position is all there is: the rules' own score, and only a clear difference.
        [GameType.Othello] = Position(50) with { WonOnCount = true },
        [GameType.Konane] = Position(30),
        [GameType.LinesOfAction] = Position(70),
        [GameType.Focus] = Position(50),
        [GameType.UltimateTicTacToe] = Position(800),

        // Solved: whether best play still wins is known exactly.
        [GameType.Nim] = Exact((b, me, toMove) => NimRules.WinningMove(NimRules.Heaps(b), NimRules.Misere(b)) is not null == (toMove == me) ? 1 : -1),
        [GameType.HareAndHounds] = Exact((b, me, _) => Math.Sign(HareAndHoundsRules.Value(b, me))),
        [GameType.MuTorere] = Exact((b, me, toMove) => (MuTorereRules.SolvedValue(b, toMove).Split(' ')[0] switch { "Win" => 1, "Loss" => -1, _ => 0 }) * (toMove == me ? 1 : -1)),

        // Nothing to count: only wins the other side could now force.
        [GameType.TicTacToe] = ForcedOnly(4),
        [GameType.ConnectFour] = ForcedOnly(6),
        [GameType.Gomoku] = ForcedOnly(4),
        [GameType.Fourfold] = ForcedOnly(4),
        [GameType.Threeways] = ForcedOnly(4),
        [GameType.Sprouts] = ForcedOnly(4),
    };

    /// <summary>Pieces on the board and in hand. After a jump the second piece counts as taken already: it can't be refused.</summary>
    private static int YotePieces(IGameRules rules, Board b, Player p) =>
        100 * (YoteRules.Total(b, p) - YoteRules.Total(b, Other(p)) + (YoteRules.Remover(b) < 0 ? 0 : YoteRules.ToMove(b) == p ? 1 : -1));

    private static ReviewScale Pieces(Func<IGameRules, Board, Player, int> score, string one, string many, int depth = 2) =>
        new(score, 100, v => Count(v, 100, one, many), depth);

    private static ReviewScale ChessKin(int queen, int elephant, string queenName, string elephantName, string knightName = "a knight")
    {
        // Names the piece nearest in worth to the difference, plus lightweight centralisation and advancement.
        List<(int Worth, string Name)> names = [(100, "a pawn"), (queen, queenName), (elephant, elephantName), (350, knightName), (600, "a rook")];
        return new((rules, board, me) =>
        {
            if (rules is not HeritageChessRules chess) return 0;
            int score = 0;
            for (int i = 0; i < board.CellCount; i++)
            {
                int sq = chess.Square(i);
                if (sq < 0) continue;
                var owner = board[i];
                if (owner == Player.None) continue;
                var piece = board.GetPiece(i);
                if (piece == PieceType.None) continue;

                int row = sq / 8, col = sq % 8;
                int rank = owner == Player.X ? 7 - row : row;
                int centerDist = Math.Abs(col * 2 - 7) + Math.Abs(row * 2 - 7);
                int centerBonus = (14 - centerDist) * 2 / 7;

                int value = piece switch
                {
                    PieceType.Pawn => 100 + rank * 3,
                    PieceType.Rook => 600 + (rank >= 6 ? 12 : 0),
                    PieceType.Knight => 360 + centerBonus * 4,
                    PieceType.Bishop => 340 + centerBonus * 2,
                    PieceType.Queen => queen + centerBonus * 2,
                    PieceType.Elephant => elephant + centerBonus,
                    _ => 0,
                };
                score += owner == me ? value : -value;
            }
            return score;
        }, 90, v => v < 85 ? "positional edge" : v >= 950 ? "several pieces" : names.Where(n => n.Name.Length > 0).MinBy(n => Math.Abs(n.Worth - v)).Name) { Plain = true };
    }

    private static ReviewScale Position(int margin) => new((r, b, p) => r.HeuristicEvaluate(b, p), margin, _ => "") { Counts = false };

    private static ReviewScale ForcedOnly(int depth) => new((_, _, _) => 0, 1, _ => "", depth) { Counts = false };

    private static ReviewScale Exact(Func<Board, Player, Player, int> solved) => new((_, _, _) => 0, 1, _ => "", 0) { Counts = false, Solved = solved };

    // ── Counting ────────────────────────────────────────────────────

    private static string Count(int value, int each, string one, string many) =>
        Math.Max(1, (int)Math.Round((double)value / each)) is var n && n == 1 ? one : $"{n} {many}";

    private static string StonesBehind(int v) => Count(v, 100, "a move in the race to connect", "moves in the race to connect");

    /// <summary>How many moves nearer you are than the other side; a side that is cut off counts as very far.</summary>
    private static int Gap(int mine, int theirs) => 100 * (Math.Min(theirs, 50) - Math.Min(mine, 50));

    private static Func<IGameRules, Board, Player, int> Material(Func<PieceType, int> worth) => (_, board, me) =>
    {
        int score = 0;
        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == Player.None || board.GetPiece(i) == PieceType.None) continue;
            int v = worth(board.GetPiece(i));
            score += board[i] == me ? v : -v;
        }
        return score;
    };

    private static int ChessReviewScore(IGameRules rules, Board board, Player me)
    {
        int score = 0;
        for (int i = 0; i < board.CellCount; i++)
        {
            var owner = board[i];
            if (owner == Player.None) continue;
            var piece = board.GetPiece(i);
            if (piece == PieceType.None) continue;

            int row = i / 8, col = i % 8;
            int rank = owner == Player.X ? 7 - row : row; // 0 on home rank, 7 on promotion rank
            int centerDist = Math.Abs(col - 3) + Math.Abs(col - 4) + Math.Abs(row - 3) + Math.Abs(row - 4); // 2 in the 4 central squares

            int value = piece switch
            {
                PieceType.Pawn => 100 + rank * 3 + (col is 3 or 4 && rank is 2 or 3 or 4 ? 12 : 0),
                PieceType.Knight => 320 + (12 - centerDist) * 2,
                PieceType.Bishop => 330 + (10 - centerDist),
                PieceType.Rook => 500 + (rank == 6 ? 12 : 0),
                PieceType.Queen => 900,
                PieceType.King => KingSafety(board, owner, row, col, rank),
                _ => 0,
            };
            score += owner == me ? value : -value;
        }
        return score;
    }

    private static int KingSafety(Board board, Player owner, int row, int col, int rank)
    {
        // Reward pawns sheltering a king on its back two ranks and penalise an exposed, wandered king.
        int shelter = 0;
        if (rank <= 1)
        {
            int aheadRow = owner == Player.X ? row - 1 : row + 1;
            if (aheadRow is >= 0 and < 8)
            {
                for (int dc = -1; dc <= 1; dc++)
                {
                    int c = col + dc;
                    if (c is >= 0 and < 8 && board[aheadRow * 8 + c] == owner && board.GetPiece(aheadRow * 8 + c) == PieceType.Pawn)
                        shelter += 8;
                }
            }
        }
        else if (rank >= 3)
        {
            shelter -= (rank - 2) * 10;
        }
        return shelter;
    }

    private static int XiangqiReviewScore(IGameRules rules, Board board, Player me) =>
        PalaceChessReviewScore(board, me, janggi: false);

    private static int JanggiReviewScore(IGameRules rules, Board board, Player me) =>
        PalaceChessReviewScore(board, me, janggi: true);

    private static int PalaceChessReviewScore(Board board, Player me, bool janggi)
    {
        int size = board.Size, score = 0;
        for (int i = 0; i < board.CellCount; i++)
        {
            var owner = board[i];
            if (owner == Player.None) continue;
            var piece = board.GetPiece(i);
            if (piece == PieceType.None) continue;

            int row = i / size, col = i % size;
            if (col >= 9) continue; // 9×10 board stored inside a 10×10 grid
            int rank = owner == Player.X ? 9 - row : row; // 0 on home back rank, 9 on far back rank
            int centerFileDist = Math.Abs(col - 4); // 0 on the central file

            int value = janggi
                ? piece switch
                {
                    PieceType.Rook => 1300 + (rank is >= 5 and <= 8 ? 20 : 0) + (4 - centerFileDist) * 3,
                    PieceType.Cannon => 700 + (4 - centerFileDist) * 4,
                    PieceType.Knight => 500 + (4 - centerFileDist) * 5 + (rank is >= 3 and <= 7 ? 12 : 0),
                    PieceType.Elephant => 300 + (4 - centerFileDist) * 3,
                    PieceType.Advisor => 300,
                    PieceType.Pawn => 200 + rank * 10 + (4 - centerFileDist) * 4,
                    _ => 0,
                }
                : piece switch
                {
                    PieceType.Rook => 900 + (rank is >= 6 and <= 8 ? 25 : 0) + (4 - centerFileDist) * 3,
                    PieceType.Cannon => 450 + (col == 4 ? 15 : 0),
                    PieceType.Knight => 400 + (4 - centerFileDist) * 6 + (rank >= 4 ? 12 : 0),
                    PieceType.Elephant or PieceType.Advisor => 200,
                    PieceType.Pawn => (rank >= 5 ? 160 : 100) + rank * 6 + (rank >= 5 ? (4 - centerFileDist) * 6 : 0),
                    _ => 0,
                };
            score += owner == me ? value : -value;
        }
        return score;
    }

    private static int DraughtsReviewScore(IGameRules rules, Board board, Player me)
    {
        int n = board.Size, score = 0;
        for (int i = 0; i < board.CellCount; i++)
        {
            var owner = board[i];
            // A piece already jumped stays on the board, marked, until the capture is finished.
            if (owner == Player.None || DraughtsRules.IsTaken(board, i)) continue;
            bool king = board.GetPiece(i) == PieceType.King;
            int r = i / n, c = i % n;
            int advance = owner == Player.X ? n - 1 - r : r;
            int value = king ? 250 : 100 + advance * 2 + (c == 0 || c == n - 1 ? 3 : 0) + (advance == 0 ? 5 : 0);
            score += owner == me ? value : -value;
        }
        return score;
    }

    private static int DameoReviewScore(IGameRules rules, Board board, Player me)
    {
        int score = 0;
        for (int i = 0; i < board.CellCount; i++)
        {
            if (!DameoRules.IsSquare(i)) continue;
            var owner = board[i];
            if (owner == Player.None) continue;
            var piece = board.GetPiece(i);
            if (piece == PieceType.None) continue;
            int r = i / DameoRules.Size, c = i % DameoRules.Size;
            int advance = owner == Player.X ? DameoRules.Side - 1 - r : r;
            int value = piece == PieceType.King ? 350 : 100 + advance * 2 + (c == 0 || c == DameoRules.Side - 1 ? 3 : 0) + (advance == 0 ? 5 : 0);
            score += owner == me ? value : -value;
        }
        return score;
    }

    private static int ZammaReviewScore(IGameRules rules, Board board, Player me)
    {
        int size = board.Size, n = size - 1, score = 0;
        for (int i = 0; i < board.CellCount; i++)
        {
            if (!ZammaRules.IsPoint(i, size)) continue;
            var owner = board[i];
            if (owner == Player.None) continue;
            var piece = board.GetPiece(i);
            if (piece == PieceType.None) continue;
            int r = i / size - 1, c = i % size;
            int advance = owner == Player.X ? n - 1 - r : r;
            int value = piece == PieceType.King ? 400 : 100 + advance * 2 + (c == 0 || c == n - 1 ? 2 : 0) + (advance == 0 ? 4 : 0);
            score += owner == me ? value : -value;
        }
        return score;
    }

    private static int CamelotReviewScore(IGameRules rules, Board board, Player me)
    {
        int score = 0;
        for (int i = 0; i < board.CellCount; i++)
        {
            if (!CamelotRules.IsSquare(i)) continue;
            var owner = board[i];
            if (owner == Player.None) continue;
            var piece = board.GetPiece(i);
            if (piece == PieceType.None) continue;
            int r = i / CamelotRules.Size, c = i % CamelotRules.Size;
            int advance = owner == Player.X ? CamelotRules.Ranks - 1 - r : r;
            int centerBonus = Math.Max(0, 6 - Math.Abs(c * 2 - (CamelotRules.Columns - 1)));
            int value = (piece == PieceType.Knight ? 150 : 100) + advance * 2 + centerBonus;
            score += owner == me ? value : -value;
        }
        return score;
    }

    private static int LascaReviewScore(IGameRules rules, Board board, Player me)
    {
        int n = board.Size, score = 0;
        for (int i = 0; i < board.CellCount; i += 2)
        {
            if (LascaRules.ColumnAt(board, i) is not { } col) continue;
            int r = i / n, c = i % n;
            int advance = col.Top == Player.X ? n - 1 - r : r;
            int posBonus = col.CommanderIsOfficer ? 0 : advance * 2 + (c == 0 || c == n - 1 ? 2 : 0);
            int v = 100 * col.Own + (col.CommanderIsOfficer ? 100 : 0) + 40 * col.Prisoners + posBonus; // prisoners are out of play, not gone
            score += col.Top == me ? v : -v;
        }
        return score;
    }

    // Men still to be placed count too; both sides start with the same number, so it drops out.
    private static int MorrisMen(IGameRules rules, Board board, Player me)
    {
        int Men(Player p) => NineMensMorrisRules.OnBoard(board, p) - NineMensMorrisRules.Placed(board, p);
        return 100 * (Men(me) - Men(Other(me)));
    }

    private static int Goats(IGameRules rules, Board board, Player me) =>
        TigersAndGoatsRules.Taken(board) * (me == TigersAndGoatsRules.Tigers ? 100 : -100);

    private static int SandwichMen(IGameRules rules, Board board, Player me) =>
        100 * (SandwichRules.Pieces(board, me) - SandwichRules.Pieces(board, Other(me)));

    private static int SeedsBanked(IGameRules rules, Board board, Player me) =>
        100 * (MancalaRules.Banked(board, me) - MancalaRules.Banked(board, Other(me)));

    private static bool ClosesABox(IGameRules rules, Board board, int line, Player p)
    {
        var after = board.Clone();
        rules.ExecuteMove(after, -1, line, p);
        return DotsAndBoxesRules.Score(after, p) > DotsAndBoxesRules.Score(board, p);
    }
}
