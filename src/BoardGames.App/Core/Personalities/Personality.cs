using BoardGames.App.Core.Services.Strategies;

namespace BoardGames.App.Core.Personalities;

/// <summary>
/// A named computer opponent with a style of play and a few things to say. Personalities play on top of
/// Medium (they always take a win and block one), so they count as Medium in the records.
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
    string[] Hello, string[] Taunt, string[] Gloat, string[] Concede, string[] Shrug);

public static class PersonalityCatalog
{
    public static IReadOnlyList<Personality> All { get; } =
    [
        new("blaze", "Blaze", "🔥", AiStyle.Aggressive, "Attacks: takes all it can and sets up wins.",
            Hello: ["Let's make this quick.", "I hope you brought your best.", "No hiding. Let's go."],
            Taunt: ["Mine!", "That one's coming with me.", "Keep them coming.", "Too slow!"],
            Gloat: ["Too fast for you!", "Another one for the trophy shelf.", "Attack, attack, attack. Works every time."],
            Concede: ["Fine. Rematch. Now.", "Lucky… that time.", "Hmph. I went too fast."],
            Shrug: ["A draw? I was just warming up.", "Nobody wins. Boring!"]),
        new("magpie", "Magpie", "🐦", AiStyle.Hoarder, "Hoards: never gives a piece away if it can help it.",
            Hello: ["Careful now. Everything here is mine.", "I don't share, you know.", "Look but don't touch."],
            Taunt: ["Shiny! I'll keep that.", "Into the nest it goes.", "Finders keepers."],
            Gloat: ["Slow and steady, and all mine.", "I kept everything. You kept nothing."],
            Concede: ["Hmm. I should have kept more back.", "You took my shiny things!"],
            Shrug: ["Nobody loses anything. I like that.", "A draw. Everything's still mine."]),
        new("echo", "Echo", "🪞", AiStyle.Copycat, "Copies: plays your last move back, mirrored.",
            Hello: ["Whatever you do, I do.", "Ready when you are. And then I'll be ready again.", "Go on, show me how it's done."],
            Taunt: ["Snap!", "Right back at you.", "Seen it. Done it.", "Copy that."],
            Gloat: ["Copied my way to a win!", "You showed me how. Thanks!"],
            Concede: ["Couldn't copy that one.", "Hey, that move wasn't fair to copy!"],
            Shrug: ["Same as you, all the way to a draw.", "A perfect reflection: nobody wins."]),
    ];

    public static Personality? Find(string? id) => All.FirstOrDefault(p => p.Id == id);
}
