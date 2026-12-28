using BoardGames.App.Core.Models;
using BoardGames.App.Core.Personalities;
using BoardGames.App.Core.Progress;
using BoardGames.App.Infrastructure;
using Microsoft.JSInterop;
using BoardGames.App.Core.Services.Strategies;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── Computer personalities: named opponents with a style and a few lines ──

    private Random _banterRandom = new();
    private int _humanPieces;

    /// <summary>The personality playing against you (PvC), or null for the plain difficulty levels.</summary>
    public Personality? Personality { get; private set; }

    /// <summary>The personality playing now: only in PvC.</summary>
    public Personality? ActivePersonality => Mode == GameMode.PvC && !IsSolo && !GameCatalog.Cooperative(SelectedGame, Variant) ? Personality : null; // nobody to banter with at patience

    /// <summary>The personality whose tally this game counts towards: one against one only, so a win is over it alone.</summary>
    private Personality? PlayingRival => PlayerCount == 2 ? ActivePersonality : null;

    /// <summary>What the personality said last, for the speech bubble; null when there's nothing to say.</summary>
    public string? Banter { get; private set; }

    /// <summary>For tests: a seeded choice of lines.</summary>
    internal void SeedBanter(int seed) => _banterRandom = new Random(seed);

    /// <summary>The computer matches your level: easing off while ahead, pushing while behind.</summary>
    public bool MatchLevel { get; private set; }

    /// <summary>Whether the computer is matching your level in this game (only against you).</summary>
    public bool IsMatchingLevel => MatchLevel && Mode == GameMode.PvC && !GameCatalog.Cooperative(SelectedGame, Variant);

    /// <summary>Plays against a computer that matches your level: a new game, counted as Medium.</summary>
    public async Task SetMatchLevelAsync()
    {
        EndTutorial();
        EndPuzzle();
        Personality = null;
        MatchLevel = true;
        Difficulty = Difficulty.Medium;
        ApplyPersonality();
        await StartNewGameAsync();
    }

    /// <summary>Plays against a personality (or, with null, back to the plain levels): a new game at its level.</summary>
    public async Task SetPersonalityAsync(string? id)
    {
        EndTutorial();
        EndPuzzle();
        MatchLevel = false;
        Personality = PersonalityCatalog.Find(id);
        Difficulty = Personality?.Level ?? Difficulty.Medium;
        ApplyPersonality();
        await StartNewGameAsync();
    }

    // ── The ladder of rivals ──

    /// <summary>Whether the ladder is open.</summary>
    public bool ShowRivals { get; private set; }

    public void OpenRivals()
    {
        if (IsOnline) return;
        ShowRivals = true;
        NotifyStateChanged();
    }

    public void CloseRivals()
    {
        ShowRivals = false;
        NotifyStateChanged();
    }

    /// <summary>Starts a game against a rival from the ladder.</summary>
    public async Task PlayRivalAsync(string id, GameType game)
    {
        if (IsOnline || PersonalityCatalog.Find(id) is not { } rival || !RivalLadder.Plays(GameCatalog.Get(game))) return;
        ShowRivals = false;
        if (IsWatchingTv) await StopTvAsync();
        await NoteRecentAsync(game);
        SelectGame(game);
        PlayerCount = 2;
        if (HumanSide > Player.O) HumanSide = Player.X;
        MatchLevel = false;
        Personality = rival;
        Difficulty = rival.Level;
        ApplyPersonality();
        await HandleModeChangedAsync(GameMode.PvC);
        await _js.TryInvokeVoidAsync("scrollTo", 0, 0);
    }

    /// <summary>Tells the engine how the computer plays, and names it.</summary>
    private void ApplyPersonality()
    {
        _engine.Style = Personality?.Style ?? AiStyle.None;
        _engine.MatchLevel = MatchLevel;
        AssignAiNamesIfNeeded();
    }

    /// <summary>After each change to the game: what the personality has to say about it.</summary>
    private void UpdateBanter()
    {
        if (ActivePersonality is not { } p || Tutorial is not null || Puzzle is not null)
        {
            Banter = null;
            return;
        }
        var board = _engine.Board;
        var history = _engine.MoveHistory;
        int human = StyledMoves.PiecesOf(board, HumanSide);

        if (_engine.Result != GameResult.InProgress)
        {
            var lines = _engine.Result == GameResult.Draw ? p.Shrug
                : _engine.WonBy(HumanSide) ? p.Concede
                : p.Gloat;
            if (!_banterForResult)
            {
                // The game about to be counted is part of the tally; one counted before (taken back and finished again) isn't new.
                var outcome = _engine.Result == GameResult.Draw ? Outcome.Draw : _engine.WonBy(HumanSide) ? Outcome.Win : Outcome.Loss;
                string? tally = PlayingRival is null || _resultPersisted ? null
                    : RivalMemory.AfterGame(p, Progress.RivalFor(p.Id).With(SelectedGame, outcome), _banterRandom);
                Banter = tally is null ? Pick(lines) : $"{Pick(lines)} {tally}";
            }
            _banterForResult = true;
        }
        else if (history.Count == 0)
        {
            Banter = (PlayingRival is null ? null : RivalMemory.Greeting(p, Progress.RivalFor(p.Id), _banterRandom)) ?? Pick(p.Hello);
            _banterForResult = false;
        }
        else
        {
            _banterForResult = false;
            bool computerJustMoved = _engine.CurrentPlayer == HumanSide;
            bool copied = !SecretHomeworlds && p.Style == AiStyle.Copycat && history.Count >= 2 && StyledMoves.IsMirrorOf(board, history[^1], history[^2]);
            if (computerJustMoved && (human < _humanPieces || copied))
                Banter = Pick(p.Taunt);
        }
        _humanPieces = human;
    }

    private bool _banterForResult;

    private string Pick(string[] lines) => lines[_banterRandom.Next(lines.Length)];
}
