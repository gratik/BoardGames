using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Strategies;

namespace BoardGames.App.Core.Personalities;

/// <summary>
/// A named computer opponent with a style of play and a few things to say. Those with a style play on top
/// of Medium (they always take a win and block one), so they count as Medium in the records; those without
/// one play the plain level.
/// </summary>
/// <param name="Id">Stable id, saved with the game.</param>
/// <param name="Name">The name on the player bar.</param>
/// <param name="Icon">Its portrait.</param>
/// <param name="Style">How it picks moves.</param>
/// <param name="Blurb">One line on how it plays, for the picker.</param>
/// <param name="Hello">Said at the start of a game.</param>
/// <param name="Taunt">Said when its style pays off: it takes a piece, or (the copycat) copies a move.</param>
/// <param name="Gloat">Said when it wins.</param>
/// <param name="Concede">Said when it loses.</param>
/// <param name="Shrug">Said on a draw.</param>
public sealed record Personality(
    string Id, string Name, string Icon, AiStyle Style, string Blurb,
    string[] Hello, string[] Taunt, string[] Gloat, string[] Concede, string[] Shrug)
{
    /// <summary>The level it plays (and counts) at.</summary>
    public Difficulty Level { get; init; } = Difficulty.Medium;

    /// <summary>Said when it has won more of your games: {n} is by how many, {game} the last one played.</summary>
    public string[] Ahead { get; init; } = [];

    /// <summary>Said when you have won more: {n} is by how many.</summary>
    public string[] Behind { get; init; } = [];

    /// <summary>Said when you are level: {wins} each.</summary>
    public string[] AllSquare { get; init; } = [];

    /// <summary>Said at the start when it won your last game, at {game}.</summary>
    public string[] WonLast { get; init; } = [];

    /// <summary>Said at the start when you won your last game, at {game}.</summary>
    public string[] LostLast { get; init; } = [];
}

public static class PersonalityCatalog
{
    public static IReadOnlyList<Personality> All { get; } =
    [
        new("dozy", "Dozy", "🦥", AiStyle.None, "Half asleep: a gentle start.",
            Hello: ["Oh. Are we playing?", "Wake me when it's my turn.", "No rush. Ever."],
            Taunt: ["Did I do that?", "Oh, is that mine now?"],
            Gloat: ["I won? I must have been sleepwalking.", "Well, that was tiring."],
            Concede: ["Well played. Nap time.", "Is it over? Lovely."],
            Shrug: ["Nobody won? Suits me.", "A draw. Very restful."])
        {
            Level = Difficulty.Easy,
            Ahead = ["I'm {n} up, and I was half asleep.", "You owe me {n}. No hurry."],
            Behind = ["You're {n} up. I'll catch up after my nap.", "{n} behind? I dreamt it was more."],
            AllSquare = ["{wins} each. How peaceful.", "All square at {wins}. Shall we leave it there? No? Fine."],
            WonLast = ["I won at {game}, they tell me.", "I had a lovely dream about {game}. I won in that too."],
            LostLast = ["You won at {game}, didn't you? I dozed off.", "I've slept on that {game} game. I feel better."],
        },
        new("blaze", "Blaze", "🔥", AiStyle.Aggressive, "Attacks: takes all it can and sets up wins.",
            Hello: ["Let's make this quick.", "I hope you brought your best.", "No hiding. Let's go."],
            Taunt: ["Mine!", "That one's coming with me.", "Keep them coming.", "Too slow!"],
            Gloat: ["Too fast for you!", "Another one for the trophy shelf.", "Attack, attack, attack. Works every time."],
            Concede: ["Fine. Rematch. Now.", "Lucky… that time.", "Hmph. I went too fast."],
            Shrug: ["A draw? I was just warming up.", "Nobody wins. Boring!"])
        {
            Ahead = ["That's {n} you owe me.", "I'm {n} up. Try to keep pace."],
            Behind = ["You're {n} up? I let you. It stops now.", "{n} behind. I only need a good minute."],
            AllSquare = ["{wins} each. This one settles it.", "All square at {wins}. Let's fix that, fast."],
            WonLast = ["Still smarting from {game}?", "Back for more after {game}? Brave."],
            LostLast = ["I've been thinking about that {game} game. Not happily.", "You got lucky at {game}. Again. Now."],
        },
        new("magpie", "Magpie", "🐦", AiStyle.Hoarder, "Hoards: never gives a piece away if it can help it.",
            Hello: ["Careful now. Everything here is mine.", "I don't share, you know.", "Look but don't touch."],
            Taunt: ["Shiny! I'll keep that.", "Into the nest it goes.", "Finders keepers."],
            Gloat: ["Slow and steady, and all mine.", "I kept everything. You kept nothing."],
            Concede: ["Hmm. I should have kept more back.", "You took my shiny things!"],
            Shrug: ["Nobody loses anything. I like that.", "A draw. Everything's still mine."])
        {
            Ahead = ["{n} more than you, safe in my nest.", "You owe me {n}. I've written it down."],
            Behind = ["You're {n} up on me. I want it all back.", "{n} behind. I count everything, you know."],
            AllSquare = ["{wins} each. Neatly shared. I hate sharing.", "{wins} each, and I know which ones are shinier."],
            WonLast = ["I kept the {game} win. It's my favourite.", "Come to look at my {game} win?"],
            LostLast = ["You still have my {game} win. Give it back.", "I've not forgotten {game}. I never forget."],
        },
        new("echo", "Echo", "🪞", AiStyle.Copycat, "Copies: plays your last move back, mirrored.",
            Hello: ["Whatever you do, I do.", "Ready when you are. And then I'll be ready again.", "Go on, show me how it's done."],
            Taunt: ["Snap!", "Right back at you.", "Seen it. Done it.", "Copy that."],
            Gloat: ["Copied my way to a win!", "You showed me how. Thanks!"],
            Concede: ["Couldn't copy that one.", "Hey, that move wasn't fair to copy!"],
            Shrug: ["Same as you, all the way to a draw.", "A perfect reflection: nobody wins."])
        {
            Ahead = ["I'm {n} up, and I learned it all from you.", "You're {n} behind your own reflection."],
            Behind = ["You're {n} up. I'm taking notes.", "{n} behind. I'd better copy harder."],
            AllSquare = ["{wins} each. Like looking in a mirror.", "You {wins}, me {wins}. Perfect."],
            WonLast = ["That {game} win was your work, really.", "Do that thing you did at {game} again. I liked it."],
            LostLast = ["I've been practising your moves from {game}.", "So that's how you win at {game}. Noted."],
        },
        new("duchess", "The Duchess", "👑", AiStyle.None, "Plays at her very best. So should you.",
            Hello: ["You may begin.", "I do hope you've practised.", "Sit up straight. We're starting."],
            Taunt: ["I'll take that, thank you.", "How careless.", "One does try to warn people."],
            Gloat: ["As expected.", "You played. I won. The usual arrangement.", "Do come back when you've improved."],
            Concede: ["Well. I am rarely surprised.", "Beautifully done. Don't let it go to your head.", "I shall need a stronger cup of tea."],
            Shrug: ["A draw. How civil.", "We shall call that a courtesy."])
        {
            Level = Difficulty.Hard,
            Ahead = ["You owe me {n}. I keep accounts.", "{n} in my favour. Quite in order."],
            Behind = ["You lead by {n}. This cannot continue.", "{n} behind. The staff have been told not to mention it."],
            AllSquare = ["{wins} each. One of us should be embarrassed.", "Level at {wins}. Untidy. Let us settle it."],
            WonLast = ["I trust you've recovered from {game}.", "We needn't speak of {game}. Unless you'd like to."],
            LostLast = ["You were rather good at {game}. Once.", "I have reviewed our {game} game. It won't happen twice."],
        },
    ];

    public static Personality? Find(string? id) => All.FirstOrDefault(p => p.Id == id);
}
