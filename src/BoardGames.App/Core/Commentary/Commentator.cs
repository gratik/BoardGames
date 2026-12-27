using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Commentary;

/// <summary>What happened on one move, worked out from the board: the commentator's raw material.</summary>
/// <param name="Mover">Who moved.</param>
/// <param name="Opponent">Who moves next (or the other side, once it's over).</param>
/// <param name="Notation">The move, as the move list writes it.</param>
/// <param name="MoveNumber">1 for the first move of the game.</param>
/// <param name="Taken">Opponent pieces the move took off the board.</param>
/// <param name="Check">The move gives check.</param>
/// <param name="Threatens">After the move, the mover could win next turn.</param>
/// <param name="LeavesWin">After the move, the opponent can win straight away.</param>
/// <param name="Result">The game's result after the move.</param>
/// <param name="Winner">The winner's name, if someone won.</param>
/// <param name="Reason">Why the game ended, if the rules say ("checkmate").</param>
public sealed record MoveFacts(
    string Mover, string Opponent, string Notation, int MoveNumber,
    int Taken = 0, bool Check = false, bool Threatens = false, bool LeavesWin = false,
    GameResult Result = GameResult.InProgress, string? Winner = null, string? Reason = null);

/// <summary>
/// Turns a move's facts into a line of commentary, from templates: the most interesting fact wins
/// (the result, a blunder, check, a threat, a capture, the opening), with a few wordings of each.
/// </summary>
public static class Commentator
{
    public static string Describe(MoveFacts f, Random random)
    {
        string Pick(params string[] lines) => lines[random.Next(lines.Length)];
        string m = f.Mover, o = f.Opponent, n = f.Notation;

        if (f.Result == GameResult.SharedWin) return $"{n}. The crew wins together!";
        if (f.Result == GameResult.SharedLoss) return $"{n}. The crew loses together.";
        if (f.Result == GameResult.Draw)
            return Pick($"{n}, and it's all square: a draw.", $"{m} plays {n}. Nobody can win it now: a draw.");
        if (f.Result != GameResult.InProgress && f.Winner is { } w)
        {
            string why = f.Reason is { } r ? $" by {r}" : "";
            return w == m
                ? Pick($"{n}! {m} wins it{why}. What a finish!", $"And that's the game: {m} plays {n} and wins{why}.", $"{m} seals it with {n}{why}!")
                : $"{m} plays {n}, and {w} wins{why}.";
        }
        if (f.LeavesWin)
            return Pick($"{n}? That leaves {o} a winning move…", $"Uh-oh. After {n}, {o} can win right now.", $"{m} plays {n}, but has missed something. Can {o} see the win?");
        if (f.Check)
            return Pick($"{n}: check! {o} has to deal with that.", $"{m} gives check with {n}.", $"Check! {n} puts {o}'s king on the spot.");
        if (f.Threatens)
            return f.Taken > 0
                ? $"{m} takes {Pieces(f.Taken)} with {n}, and threatens to win. {o} must answer!"
                : Pick($"{m} plays {n} and threatens to win. {o} must block!", $"{n}! Now {m} has a win waiting. Over to {o}.", $"Danger for {o}: after {n}, {m} is one move from winning.");
        if (f.Taken > 1)
            return Pick($"{m} takes {Pieces(f.Taken)} with {n}! A big swing.", $"{n}: {Pieces(f.Taken)} gone in one move. Ouch for {o}.");
        if (f.Taken == 1)
            return Pick($"{m} takes a piece with {n}.", $"{n}, and {o} loses a piece.", $"{m} captures with {n}.");
        if (Deeds.Any(d => n.StartsWith(d, StringComparison.Ordinal)))
            return $"{m} {char.ToLowerInvariant(n[0]) + n[1..]}."; // a decision written as a deed: "Bought Lot 6 for $60"
        if (n.StartsWith("Threw ", StringComparison.Ordinal) || n.StartsWith("Rolled ", StringComparison.Ordinal))
        {
            // A throw of the dice, beans or kernels, which the move list writes "Threw 3" or "Rolled 3-1".
            string t = char.ToLowerInvariant(n[0]) + n[1..];
            return f.MoveNumber == 1
                ? Pick($"And we're off: {m} {t}.", $"{m} {t} to start.")
                : Pick($"{m} {t}.", $"{m} {t}. Let's see what comes of it.", $"The throw: {m} {t}.");
        }
        if (f.MoveNumber == 1)
            return Pick($"{m} opens with {n}.", $"And we're off: {m} plays {n}.", $"{m} starts with {n}.");
        return Pick($"{m} plays {n}.", $"{m}: {n}.", $"{n} from {m}.", $"{m} goes {n}. Your move, {o}.");
    }

    /// <summary>Moves the move list writes as a deed done (The Landlord's Game), worded "X bought…", not "X plays Bought…".</summary>
    private static readonly string[] Deeds = ["Bought ", "Rented ", "Paid ", "Repaid ", "Passed up "];

    private static string Pieces(int n) => n == 1 ? "a piece" : $"{n} pieces";
}
