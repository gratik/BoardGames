using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Quiz;

namespace BoardGames.App.Core.Interfaces;

/// <summary>
/// Rules for a quiz that picks questions the players haven't been shown before. The rules only read the
/// memory. Whoever runs the game (the page, or the online room) fills it and adds each question as it is asked.
/// </summary>
public interface IRemembersQuestions : IGameRules
{
    /// <summary>The questions the players have been shown, in this game and earlier ones.</summary>
    QuestionMemory QuestionsShown { get; set; }

    /// <summary>The number of the question a move asks, or null if it doesn't ask one.</summary>
    int? QuestionAsked(int from);

    /// <summary>The questions asked by a game's moves, in order.</summary>
    IReadOnlyList<int> QuestionsIn(IEnumerable<int> moves) => moves.Select(m => QuestionAsked(m / 10000 - 1)).OfType<int>().ToList();
}
