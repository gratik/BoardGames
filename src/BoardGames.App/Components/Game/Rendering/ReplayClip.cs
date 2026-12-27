using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.App.Components.Game.Rendering;

/// <summary>
/// The frames of a replay clip: the board after each move of the game, as renderer JSON, with a
/// caption, for <c>wwwroot/js/board3d/clip.js</c> to play through and record.
/// </summary>
public static class ReplayClip
{
    /// <summary>The most moves a clip shows: past this it keeps the last ones (a long game would run for minutes).</summary>
    public const int MaxMoves = 300;

    /// <summary>One picture of the clip and the line under it.</summary>
    public sealed record Frame(string Json, string Caption);

    public static IReadOnlyList<Frame> Frames(IGameEngine engine, BoardSceneState.ViewOptions view, Player? viewer, string title, string? ending = null)
    {
        int total = engine.MoveHistory.Count;
        int first = Math.Max(0, total - MaxMoves);
        var notations = engine.MoveNotations;
        var frames = new List<Frame>(total - first + 1);
        for (int moves = first; moves <= total; moves++)
        {
            var (board, toMove) = engine.GetPositionAfter(moves);
            bool last = moves == total;
            int[]? winLine = last && engine.Result != GameResult.InProgress ? engine.Rules.GetWinningLine(board) : null;
            var json = BoardSceneState.Build(engine, view, [], winLine, board, toMove, viewer, moves).ToJson();
            string caption = moves == 0 ? title
                : last && engine.Result != GameResult.InProgress ? $"{title} · {ending ?? ResultLine(engine)}"
                : $"{title} · {moves}. {(moves - 1 < notations.Count ? notations[moves - 1] : string.Empty)}";
            frames.Add(new Frame(json, caption));
        }
        return frames;
    }

    /// <summary>How long each move stays on screen: quick for long games, never too quick to follow.</summary>
    public static int DelayMs(int frames) => Math.Clamp(40_000 / Math.Max(1, frames), 380, 900);

    private static string ResultLine(IGameEngine engine) => engine.Result switch
    {
        GameResult.SharedWin => "Everyone wins!",
        GameResult.SharedLoss => "Everyone loses.",
        GameResult.Draw => "Draw",
        _ when engine.ResultReason is { Length: > 0 } reason => reason,
        _ => "Game over",
    };
}
