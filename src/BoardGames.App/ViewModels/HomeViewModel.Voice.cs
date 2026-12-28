using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Voice;
using BoardGames.App.Infrastructure;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── Voice moves: say the move ──

    /// <summary>Whether this browser can listen (checked once the page is up).</summary>
    public bool VoiceSupported { get; private set; }

    /// <summary>Listening for a move now.</summary>
    public bool IsListening { get; private set; }

    /// <summary>What was heard and what came of it, shown under the board.</summary>
    public string? VoiceFeedback { get; private set; }

    /// <summary>Whether a spoken move can be played now: your turn, in a live game.</summary>
    public bool CanSpeakMove => Show is null && _engine.Result == GameResult.InProgress && Mode != GameMode.CvC && !IsAiTurn && !InputLocked && !IsReplaying;

    /// <summary>Asks the browser whether it can listen.</summary>
    public async Task DetectVoiceAsync()
    {
        try { VoiceSupported = await _js.InvokeAsync<bool>("bgVoice.supported"); }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException) { VoiceSupported = false; }
        NotifyStateChanged();
    }

    /// <summary>The 🎤 button: listens for one phrase and plays the move it describes.</summary>
    public async Task ListenForMoveAsync()
    {
        if (IsListening || !CanSpeakMove) return;
        IsListening = true;
        VoiceFeedback = "Listening… say a move, like “e4”, “knight to f3” or “column four”.";
        NotifyStateChanged();
        string[] heard;
        try { heard = await _js.InvokeAsync<string[]>("bgVoice.listen"); }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
        {
            _logger.LogDebug(ex, "Listening failed.");
            heard = [];
        }
        finally { IsListening = false; }
        await HandleSpokenAsync(heard);
    }

    /// <summary>Plays the move the first guess that fits describes, or says why it couldn't.</summary>
    internal async Task HandleSpokenAsync(IReadOnlyList<string> guesses)
    {
        if (guesses.Count == 0)
        {
            VoiceFeedback = "Didn't catch that. Press 🎤 and try again (the browser may need permission to use the microphone).";
            Announcement = VoiceFeedback;
            NotifyStateChanged();
            return;
        }
        if (!CanSpeakMove) { VoiceFeedback = null; NotifyStateChanged(); return; }

        var candidates = SpeakableMoves();
        VoiceMatch? choices = null;
        foreach (var guess in guesses)
        {
            var match = VoiceMoves.Match(guess, candidates);
            if (match.Move is { } move)
            {
                VoiceFeedback = $"Heard “{guess.Trim()}”: {move.Notation}.";
                NotifyStateChanged();
                SelectedSourceIndex = null;
                await PlayMoveAsync(move.From, move.To);
                return;
            }
            if (match.Choices.Count > 1 && choices is null) choices = match;
        }
        VoiceFeedback = choices is { } c
            ? $"Heard “{guesses[0].Trim()}”: which one? {string.Join(", ", c.Choices.Take(6).Select(x => x.Notation))}{(c.Choices.Count > 6 ? "…" : "")}. Say the starting square too."
            : $"Heard “{guesses[0].Trim()}”, but that isn't a move here.";
        Announcement = VoiceFeedback;
        NotifyStateChanged();
    }

    /// <summary>Every legal move for the side to move, with its squares and notation.</summary>
    private List<VoiceCandidate> SpeakableMoves()
    {
        var board = _engine.Board;
        var rules = _engine.Rules;
        var side = _engine.CurrentPlayer;
        var list = new List<VoiceCandidate>();
        if (SecretHomeworlds) return list;
        foreach (var from in rules.GetAvailableMoves(board, side))
            foreach (var to in rules.GetValidDestinations(board, from, side))
            {
                if (rules is FirebreakRules && from != -1) continue;
                var after = board.Clone();
                string notation;
                try
                {
                    rules.ExecuteMove(after, from, to, side);
                    notation = MoveNotation.Describe(rules, board, after, from, to, side);
                }
                catch (Exception ex) when (ex is not OutOfMemoryException) { continue; }
                bool onBoard = to >= 0 && to < board.CellCount;
                if (!onBoard) continue;
                string? fromSquare = from >= 0 && from < board.CellCount ? MoveNotation.Square(board, from) : null;
                list.Add(new VoiceCandidate(from, to, fromSquare, MoveNotation.Square(board, to), notation));
            }
        return list;
    }
}
