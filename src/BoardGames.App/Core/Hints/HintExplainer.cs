using System.Diagnostics;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Review;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Strategies;

namespace BoardGames.App.Core.Hints;

/// <summary>A suggested move in words: what to play and why.</summary>
/// <param name="Move">The move ("e2 to e4", "press Pass"), or null when saying it could give something hidden away.</param>
/// <param name="Reason">What the move does, as a sentence.</param>
public sealed record HintText(string? Move, string Reason);

/// <summary>
/// Says why a hinted move is good, from facts that hold on the board one move and one reply ahead: it wins,
/// stops a win, takes something, saves something, gives check, sets up a win. When nothing of the kind is
/// true it says so rather than inventing a reason. Games with dice, cards or hidden pieces get no reason
/// (looking ahead could give away what is face down), only the move to look at.
/// </summary>
public sealed class HintExplainer(IGameRules rules)
{
    /// <summary>The honest fallback: a move the computer would make, with no single reason to point at.</summary>
    public const string NothingForcing = "There's nothing to win or lose straight away; this is the move the computer would make.";

    /// <summary>The fallback where the position can't be looked into, or not in the time allowed.</summary>
    public const string ComputersChoice = "This is the move the computer would make.";

    /// <summary>How long the look ahead may take: it runs while the player waits for the hint.</summary>
    public TimeSpan TimeLimit { get; init; } = TimeSpan.FromMilliseconds(400);

    private readonly ReviewScale? _scale = ReviewScale.For(rules.Type);
    private long _started;

    /// <summary>Explains <paramref name="player"/>'s move <paramref name="from"/> → <paramref name="to"/>.</summary>
    /// <param name="inCheck">Whether a side is in check, in games that have it.</param>
    public HintText Explain(Board board, Player player, int from, int to, Func<Board, Player, bool>? inCheck = null)
    {
        _started = Stopwatch.GetTimestamp();
        string? button = Button(board, player, from, to);
        if (rules is TikaRules)
        {
            string tikaButton = from >= TableGame.DealFrom ? "Share the reeds" :
                from < TikaRules.Point ? $"{board.GetCount(from - TikaRules.Pick)} knots" :
                from < TikaRules.Throw ? TikaRules.Directions[from - TikaRules.Point] : TikaRules.ThrowName(board, from / 100 - 3);
            return new($"Press {tikaButton}.", "Light reeds fly farther. Aim into the wind and release over the mark.");
        }
        if (rules is KalikRules)
        {
            if (KalikRules.Targets(board))
                return from >= TableGame.DealFrom ? new("Draw the line.", "A draw chooses who starts.") :
                    new($"Press {KalikRules.ShotName(board, from)}.", board.Variant == 3
                        ? "Send the front bean into the next one." : "Your shooting bean must finish outside the square.");
            if (from >= TableGame.DealFrom) return new("Draw the line.", "The first throws decide the order.");
            bool hole = from == -1 ? to == KalikRules.Hole : from < KalikRules.Hard;
            string moveText = from == -1 ? hole ? "Tap the hole." : $"Tap player {to / KalikRules.Size - 1}'s bean."
                : TableGame.StageOf(board) == TableGame.Stage.Playing && board.GetCount(KalikRules.Pending) != 0
                    ? "Press Throw." : hole ? "Press Shoot." : "Press Shoot hard.";
            return new(moveText, board.GetCount(KalikRules.Pending) != 0 ? "The nearest bean starts." :
                KalikRules.PointsOf(board, player) == 0 ? "You need a point in the hole before you can shoot at others." :
                hole ? "Release over the mark to shoot straight." : "Leave at least a foot between the beans.");
        }
        if (rules is FirebreakRules crew && from == -1)
            return new HintText(crew.Describe(board, board, from, to, player), "Move towards the next crew task.");
        if (rules is FaceFactsRules && board.Variant == FaceFactsRules.Typed && FaceFactsQuestion.IsCode(from - FaceFactsRules.TypeFrom))
            return new($"type \"{FaceFactsQuestion.FromCode(from - FaceFactsRules.TypeFrom).Words}\"", ComputersChoice);
        if (!GameReviewer.Supports(rules.Type))
            return new HintText(button is null ? null : $"press {button}", ComputersChoice);

        var after = board.Clone();
        rules.ExecuteMove(after, from, to, player);
        string move = button is null ? MoveNotation.Describe(rules, board, after, from, to, player) : $"press {button}";
        var them = player == Player.X ? Player.O : Player.X;
        // Part of a turn (Senterej's opening rush, Highstead's step before it builds, a sowing that stops for a choice, Kharbga's exchange before the step): only what this move takes or ends is certain.
        bool part = rules is SenterejRules senterej && senterej.InWerera(after)
            || rules is HighsteadRules && (HighsteadRules.MidTurn(after) || !HighsteadRules.CanLookAhead(board))
            || rules is BaoRules && BaoRules.MidTurn(after)
            || rules is KharbgaRules && KharbgaRules.Exchanging(after)
            || rules is OmwesoRules && (OmwesoRules.AskNow(after) != OmwesoRules.Ask.None || !OmwesoRules.CanLookAhead(board));
        if (part && rules.CheckResult(after, them) == GameResult.InProgress)
            return new HintText(move, ComputersChoice);
        try
        {
            // Some rules only give moves to the side whose turn it is: what the other side threatened can't be seen then.
            return new HintText(move, Reason(board, after, player, inCheck)
                ?? (Moves(board, them).Count == 0 ? ComputersChoice : NothingForcing));
        }
        catch (OutOfTime)
        {
            return new HintText(move, ComputersChoice);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return new HintText(move, ComputersChoice); // a game whose rules don't look ahead out of turn
        }
    }

    /// <summary>The button that plays the move, if it is one. A shuffle or a throw carries a new seed each time, so it only matches by its place.</summary>
    private string? Button(Board board, Player player, int from, int to)
    {
        if (rules is not IGameActions actions) return null;
        var open = actions.GetActions(board, player);
        return (open.FirstOrDefault(a => a.From == from && a.To == to)
            ?? (from >= board.CellCount && open.Count(a => a.To == to) == 1 ? open.First(a => a.To == to) : null))?.Label;
    }

    private string? Reason(Board board, Board after, Player me, Func<Board, Player, bool>? inCheck)
    {
        if (rules is ChineseCheckersRules && board.Players != 2) return ComputersChoice;
        var them = me == Player.X ? Player.O : Player.X;
        var result = rules.CheckResult(after, them);
        if (result == WinFor(me)) return "This wins the game.";
        if (result == GameResult.Draw) return "This ends the game in a draw.";
        if (result != GameResult.InProgress) return null;

        bool escapes = inCheck?.Invoke(board, me) == true;
        bool again = Moves(after, them).Count == 0; // the turn goes on: nothing for them to do yet
        if (!escapes && !again && Wins(board, them) && !Wins(after, them)) return "This stops the other side winning next move.";

        string check = inCheck?.Invoke(after, them) == true ? " It also gives check." : "";
        if (Gain(board, after, me, them) is { } gain) return gain + check;
        if (escapes) return "This gets you out of check.";
        if (!again && Saves(board, after, me, them) is { } saves) return saves + check;
        if (check.Length > 0) return "This gives check.";
        if (again) return "This gives you another turn straight away.";
        if (Wins(after, me)) return "This threatens to win next turn.";
        return null;
    }

    /// <summary>What the move itself is worth on the game's scale, in words.</summary>
    private string? Gain(Board board, Board after, Player me, Player them)
    {
        if (_scale is null || _scale.Solved is not null) return null;
        int gained = Score(after, me) - Score(board, me);
        if (_scale.Counts)
        {
            if (gained < _scale.Margin) return null;
            bool takes = StyledMoves.PiecesOf(after, them) < StyledMoves.PiecesOf(board, them);
            return $"This {(takes ? "takes" : "gains")} {_scale.Words(gained)}.";
        }
        // Seeds and steps are counted in hundreds; a difference smaller than a mistake is still a gain.
        string words = gained >= 100 ? _scale.Words(gained) : "";
        return words.Length > 0 ? $"This gains {words}." : null;
    }

    /// <summary>Something the other side could take now, and can't after the move.</summary>
    private string? Saves(Board board, Board after, Player me, Player them)
    {
        if (_scale is not { Counts: true, Solved: null }) return null;
        int risk = Threatened(board, me, them);
        return risk >= _scale.Margin && Threatened(after, me, them) < _scale.Margin ? $"This keeps {_scale.Words(risk)} from being taken." : null;
    }

    /// <summary>The most the other side could gain with one move, were it theirs.</summary>
    private int Threatened(Board board, Player me, Player them)
    {
        int now = Score(board, me);
        return Moves(board, them).Select(m => now - Score(Play(board, m, them), me)).DefaultIfEmpty(0).Max();
    }

    private int Score(Board board, Player me) => _scale!.Score(rules, board, me);

    private bool Wins(Board board, Player side) =>
        Moves(board, side).Any(m => rules.CheckResult(Play(board, m, side), side == Player.X ? Player.O : Player.X) == WinFor(side));

    private List<(int From, int To)> Moves(Board board, Player side) =>
        [.. rules.GetAvailableMoves(board, side).SelectMany(f => rules.GetValidDestinations(board, f, side).Select(t => (f, t)))];

    private Board Play(Board board, (int From, int To) move, Player side)
    {
        if (Stopwatch.GetElapsedTime(_started) > TimeLimit) throw new OutOfTime();
        var copy = board.Clone();
        rules.ExecuteMove(copy, move.From, move.To, side);
        return copy;
    }

    private static GameResult WinFor(Player p) => p == Player.X ? GameResult.XWins : GameResult.OWins;

    private sealed class OutOfTime : Exception;
}
