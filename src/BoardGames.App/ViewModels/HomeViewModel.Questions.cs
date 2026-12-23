using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Quiz;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── Quiz questions this browser has been shown, kept between games ──

    private readonly Dictionary<GameType, QuestionMemory> _questionsShown = [];

    /// <summary>What was asked in the game when last saved, so other moves don't write to the browser again.</summary>
    private (GameType Game, int Asked, int Last) _lastSaved;

    // The bg_ prefix puts it in the progress file (ProgressBackup).
    private static string QuestionsKey(GameType game) => $"bg_questions_{game}";

    /// <summary>Reads what has been shown in each quiz, and gives it to this page's rules.</summary>
    private async Task LoadQuestionsAsync()
    {
        foreach (var game in GameCatalog.All.Where(g => typeof(IRemembersQuestions).IsAssignableFrom(g.RulesType)))
            _questionsShown[game.Type] = new QuestionMemory(await _storage.GetJsonAsync<List<int>>(QuestionsKey(game.Type)));
        UseQuestionMemory();
    }

    /// <summary>Has this page's own game avoid the questions shown here. In a room, the room pools everyone's.</summary>
    private void UseQuestionMemory()
    {
        if (_localEngine.Rules is IRemembersQuestions quiz && _questionsShown.TryGetValue(quiz.Type, out var shown)) quiz.QuestionsShown = shown;
        if (Room is { } room && Seat != Player.None && _questionsShown.TryGetValue(room.Engine.GameType, out var mine)) room.AddQuestionsShown(mine.Seen);
    }

    /// <summary>Remembers the questions asked in the game on screen, and keeps the list in the browser when it grows.</summary>
    private async Task NoteQuestionsAsync()
    {
        UseQuestionMemory(); // the game may just have changed
        if (_engine.Rules is not IRemembersQuestions quiz || SharedView is not null || ShowLobby && !IsWatchingTv) return;
        // All of them, not just the last move's: a page can fall behind an online game.
        var asked = quiz.QuestionsIn(_engine.MoveHistory);
        if (asked.Count == 0 || !_questionsShown.TryGetValue(quiz.Type, out var shown)) return;
        var now = (quiz.Type, asked.Count, asked[^1]);
        if (now == _lastSaved) return;
        _lastSaved = now;

        foreach (int q in asked) shown.Add(q);
        // Another tab may have shown some since this one looked.
        if (await _storage.GetJsonAsync<List<int>>(QuestionsKey(quiz.Type)) is { } stored)
        {
            shown.Merge(stored);
            foreach (int q in asked) shown.Add(q);
        }
        await _storage.WriteJsonAsync(QuestionsKey(quiz.Type), shown.Seen);
    }
}
