namespace BoardGames.App.Core.Handhelds;

/// <summary>Single authoritative metadata record for each standalone arcade/museum shelf.</summary>
public sealed record ShelfDescriptor(
    string Key,
    string ChipLabel,
    string BadgeLabel,
    string KindLabel,
    string Wing,
    bool HasShell3D,
    int Hue,
    string SearchKeywords,
    Func<IReadOnlyList<Handheld>> ItemsSelector)
{
    public IReadOnlyList<Handheld> Items => ItemsSelector();
}

/// <summary>
/// Consolidated registry for all 27 standalone shelves (eliminates duplicated switches across
/// <see cref="HandheldCatalog"/>, <c>GameLobby.razor</c>, and <c>ArcadeCabinet.razor</c>).
/// </summary>
public static class ShelfCatalog
{
    public static IReadOnlyList<ShelfDescriptor> All { get; } =
    [
        new("handhelds", "Handhelds", "LCD", "Handheld", "hardware", true, 38,
            "handheld lcd pocket arcade", () => HandheldCatalog.All),
        new("tabletops", "Tabletops", "VFD", "Tabletop", "hardware", true, 215,
            "tabletop vfd arcade", () => HandheldCatalog.Tabletops),
        new("vectrex", "Vector console", "Vector", "Vector console", "hardware", true, 150,
            "vectrex vector console arcade", () => HandheldCatalog.Vectrex),
        new("electromech", "Electromech", "EM", "Electromechanical", "cabinets", false, 28,
            "electromechanical coin-op cabinet pinball brass arcade", () => HandheldCatalog.Electromech),
        new("logic", "Word & logic", "Logic", "Word & logic", "puzzles", false, 185,
            "word logic crossword solitaire puzzle desk", () => HandheldCatalog.Logic),
        new("parlour", "Parlour & pub", "Pub", "Parlour dexterity", "cabinets", false, 44,
            "parlour pub table dexterity flick slide toss", () => HandheldCatalog.Parlour),
        new("paper", "Pen & paper", "Paper", "Pen & paper", "puzzles", false, 205,
            "paper pen graph roll write sheet puzzle sketch", () => HandheldCatalog.Paper),
        new("synth", "Synth & rhythm", "Synth", "Synth & rhythm", "arcade", false, 315,
            "synth rhythm music drum morse memory chord metronome beat audio", () => HandheldCatalog.Synth),
        new("classics", "World classics", "World", "World classic", "labs", false, 18,
            "world classic classics abstract santorini tafl brandubh congkak mancala boule petanque slide ring", () => HandheldCatalog.Classics),
        new("sports", "Mini-sports", "Sport", "Mini-sport", "cabinets", false, 128,
            "sport sports mini golf darts bowling skittles ring toss derby horse race", () => HandheldCatalog.Sports),
        new("puzzles", "Brainteasers", "Brain", "Brainteaser", "puzzles", false, 262,
            "brain brainteaser puzzle lights out slide 15 peg solitaire hanoi tower nonogram picross", () => HandheldCatalog.Puzzles),
        new("micro", "8-bit micro", "8-Bit", "8-bit micro", "puzzles", false, 110,
            "8-bit micro computer crt breakout brick wall snake serpent tetris block drop 2048 pong paddle", () => HandheldCatalog.Micro),
        new("reflex", "Reflex", "Rfx", "Reflex & timing", "arcade", false, 290,
            "reflex timing reaction f1 lights cyclone stop stack tower pattern recall stroop hue clash", () => HandheldCatalog.Reflex),
        new("cipher", "Maths & cipher", "Lab", "Maths & cipher", "labs", false, 142,
            "math maths cipher lab caesar binary bit switch speed sums calculator prime factor roman numeral", () => HandheldCatalog.Cipher),
        new("science", "Science", "Sci", "Science & nature", "labs", false, 202,
            "science nature orbit gravity sling prism laser mirror periodic element chemistry oscilloscope wave constellation star", () => HandheldCatalog.Science),
        new("carnival", "Carnival", "Fair", "Boardwalk carnival", "arcade", false, 350,
            "carnival boardwalk midway fair duck pond balloon dart high striker shell shuffle coin plate toss", () => HandheldCatalog.Carnival),
        new("nav", "Nav & flight", "Nav", "Nautical & aviation", "labs", false, 196,
            "nav nautical aviation compass rose signal flags sonar radar tide clock horizon attitude cockpit maritime", () => HandheldCatalog.Nav),
        new("terminal", "Terminal", "Term", "Retro terminal", "labs", false, 34,
            "terminal typing teletype vt100 word fall key chord unix shell command hex stream crt amber", () => HandheldCatalog.Terminal),
        new("studio", "Art studio", "Art", "Art & optical studio", "labs", false, 280,
            "studio art pixel mosaic lite brite pegs spirograph gear symmetry tile color colour mix rgb bauhaus optical", () => HandheldCatalog.Studio),
        new("atlas", "World atlas", "Map", "World atlas", "labs", false, 194,
            "atlas world map geography flag capital time zone utc meridian globe latitude continent", () => HandheldCatalog.Atlas),
        new("theory", "Music theory", "Ear", "Music theory", "labs", false, 36,
            "music theory ear training interval scale piano keyboard chord triad clef staff treble metronome bpm tempo", () => HandheldCatalog.Theory),
        new("clocks", "Clocks", "Clk", "Clocks & timers", "labs", false, 40,
            "clock clocks watch timer sundial shadow gnomon stopwatch chronograph chess clock metronome bpm roman dial", () => HandheldCatalog.Clocks),
        new("craft", "Craft", "Geo", "Geometric craft", "puzzles", false, 168,
            "craft tangram pentomino polyomino fold mirror paper symmetry mosaic hex tile quilt patch geometry", () => HandheldCatalog.Craft),
        new("scripts", "Scripts", "Ink", "Ancient writing", "labs", false, 16,
            "script writing code cuneiform tablet clay morse telegraph braille dots semaphore flags rune futhark ancient", () => HandheldCatalog.Scripts),
        new("sky", "Sky", "Sky", "Sky observatory", "labs", false, 236,
            "sky astronomy observatory orrery planets solar system moon phase lunar equinox tilt meteor shower gravity scale newton", () => HandheldCatalog.Sky),
        new("micro8", "8-Bit Museum", "M8", "8-bit museum", "hardware", true, 140,
            "bbc micro acorn oric atmos zx spectrum sinclair atari 800xl commodore c64 breadbin amstrad cpc 464 8-bit computer museum retro", () => HandheldCatalog.Micro8),
        new("textadv", "Text Adventures", "Txt", "Text adventure", "labs", false, 146,
            "text adventure interactive fiction parser z-machine pdp-10 cave mystery comedy noir british terminal story lantern hollow brass postbox", () => HandheldCatalog.TextAdv),
    ];

    private static readonly Dictionary<string, ShelfDescriptor> ByKey =
        All.ToDictionary(s => s.Key, StringComparer.OrdinalIgnoreCase);

    public static ShelfDescriptor For(string folder) =>
        ByKey.TryGetValue(folder, out var shelf) ? shelf : All[0];

    public static IReadOnlyList<Handheld> ItemsFor(string folder) => For(folder).Items;
}
