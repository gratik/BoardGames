namespace BoardGames.App.Core.Handhelds;

/// <summary>One of the electronic games, as its card on the start screen shows it.</summary>
/// <param name="Id">The name of its script in <c>wwwroot/{Folder}/games</c> and of its picture.</param>
/// <param name="Folder">Which kind of machine it is, and so which page plays it: <c>handhelds</c>, <c>tabletops</c> or <c>vectrex</c>.</param>
public sealed record Handheld(string Id, string Name, string Tagline, string Folder = "handhelds")
{
    /// <summary>Its page. A plain page of its own, outside Blazor, so it plays on when the connection drops.</summary>
    public string Url => $"{Folder}/index.html?game={Id}";

    public string Picture => $"images/previews/handhelds/{Id}.webp";

    /// <summary>Whether two people can play locally in Duel mode.</summary>
    public bool SupportsTwoPlayers => HandheldCatalog.DuelIds.Contains(Id);

    /// <summary>Whether this standalone title renders a full-3D Babylon.js WebGL scene.</summary>
    public bool IsFull3D => HandheldCatalog.Full3DIds.Contains(Id);

    /// <summary>Whether this console title includes the rotatable 3D shell showcase viewer.</summary>
    public bool HasShell3D => Folder is "handhelds" or "tabletops" or "vectrex" or "micro8";

    /// <summary>Curated museum wing key used on the Wing-First homepage.</summary>
    public string Wing => Folder switch
    {
        "handhelds" or "tabletops" or "vectrex" or "micro8" => "hardware",
        "electromech" or "parlour" or "sports" => "cabinets",
        "logic" or "paper" or "puzzles" or "micro" or "craft" => "puzzles",
        "carnival" or "reflex" or "synth" => "arcade",
        _ => "labs",
    };

    /// <summary>Short badge shown on cards in the unified lobby.</summary>
    public string BadgeLabel => Folder switch
    {
        "tabletops" => "VFD",
        "vectrex" => "Vector",
        "electromech" => "EM",
        "logic" => "Logic",
        "parlour" => "Pub",
        "paper" => "Paper",
        "synth" => "Synth",
        "classics" => "World",
        "sports" => "Sport",
        "puzzles" => "Brain",
        "micro" => "8-Bit",
        "reflex" => "Rfx",
        "cipher" => "Lab",
        "science" => "Sci",
        "carnival" => "Fair",
        "nav" => "Nav",
        "terminal" => "Term",
        "studio" => "Art",
        "atlas" => "Map",
        "theory" => "Ear",
        "clocks" => "Clk",
        "craft" => "Geo",
        "scripts" => "Ink",
        "sky" => "Sky",
        "micro8" => "M8",
        "textadv" => "Txt",
        _ => "LCD",
    };

    /// <summary>Human-readable machine family label.</summary>
    public string KindLabel => Folder switch
    {
        "tabletops" => "Tabletop",
        "vectrex" => "Vector console",
        "electromech" => "Electromechanical",
        "logic" => "Word & logic",
        "parlour" => "Parlour dexterity",
        "paper" => "Pen & paper",
        "synth" => "Synth & rhythm",
        "classics" => "World classic",
        "sports" => "Mini-sport",
        "puzzles" => "Brainteaser",
        "micro" => "8-bit micro",
        "reflex" => "Reflex & timing",
        "cipher" => "Maths & cipher",
        "science" => "Science & nature",
        "carnival" => "Boardwalk carnival",
        "nav" => "Nautical & aviation",
        "terminal" => "Retro terminal",
        "studio" => "Art & optical studio",
        "atlas" => "World atlas",
        "theory" => "Music theory",
        "clocks" => "Clocks & timers",
        "craft" => "Geometric craft",
        "scripts" => "Ancient writing",
        "sky" => "Sky observatory",
        "micro8" => "8-bit museum",
        "textadv" => "Text adventure",
        _ => "Handheld",
    };

    /// <summary>Search across name, tagline, machine family, and helpful keywords (case/accent insensitive).</summary>
    public bool Matches(string? query)
    {
        if (string.IsNullOrWhiteSpace(query)) return true;
        string extra = SupportsTwoPlayers ? "2 player duel versus" : "solo";
        string keywords = Folder switch
        {
            "tabletops" => "tabletop vfd arcade",
            "vectrex" => "vectrex vector console arcade",
            "electromech" => "electromechanical coin-op cabinet pinball brass arcade",
            "logic" => "word logic solitaire puzzle desk",
            "parlour" => "parlour pub table dexterity flick slide toss",
            "paper" => "paper pen graph roll write sheet puzzle sketch",
            "synth" => "synth rhythm music drum morse memory chord metronome beat audio",
            "classics" => "world classic classics abstract santorini tafl brandubh congkak mancala boule petanque slide ring",
            "sports" => "sport sports mini golf darts bowling skittles ring toss derby horse race",
            "puzzles" => "brain brainteaser puzzle lights out slide 15 peg solitaire hanoi tower nonogram picross",
            "micro" => "8-bit micro computer crt breakout brick wall snake serpent tetris block drop 2048 pong paddle",
            "reflex" => "reflex timing reaction f1 lights cyclone stop stack tower pattern recall stroop hue clash",
            "cipher" => "math maths cipher lab caesar binary bit switch speed sums calculator prime factor roman numeral",
            "science" => "science nature orbit gravity sling prism laser mirror periodic element chemistry oscilloscope wave constellation star",
            "carnival" => "carnival boardwalk midway fair duck pond balloon dart high striker shell shuffle coin plate toss",
            "nav" => "nav nautical aviation compass rose signal flags sonar radar tide clock horizon attitude cockpit maritime",
            "terminal" => "terminal typing teletype vt100 word fall key chord unix shell command hex stream crt amber",
            "studio" => "studio art pixel mosaic lite brite pegs spirograph gear symmetry tile color colour mix rgb bauhaus optical",
            "atlas" => "atlas world map geography flag capital time zone utc meridian globe latitude continent",
            "theory" => "music theory ear training interval scale piano keyboard chord triad clef staff treble metronome bpm tempo",
            "clocks" => "clock clocks watch timer sundial shadow gnomon stopwatch chronograph chess clock metronome bpm roman dial",
            "craft" => "craft tangram pentomino polyomino fold mirror paper symmetry mosaic hex tile quilt patch geometry",
            "scripts" => "script writing code cuneiform tablet clay morse telegraph braille dots semaphore flags rune futhark ancient",
            "sky" => "sky astronomy observatory orrery planets solar system moon phase lunar equinox tilt meteor shower gravity scale newton",
            "micro8" => "bbc micro acorn oric atmos zx spectrum sinclair atari 800xl commodore c64 breadbin amstrad cpc 464 8-bit computer museum retro",
            "textadv" => "text adventure interactive fiction parser z-machine pdp-10 cave mystery comedy noir british terminal story lantern hollow brass postbox",
            _ => "handheld lcd pocket arcade",
        };
        string haystack = Fold($"{Name} {Tagline} {KindLabel} {BadgeLabel} {keywords} {extra}");
        return query.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .All(word => haystack.Contains(Fold(word), StringComparison.Ordinal));
    }

    private static string Fold(string text)
    {
        var decomposed = text.Normalize(System.Text.NormalizationForm.FormD);
        var kept = decomposed.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark);
        return new string(kept.ToArray()).ToLowerInvariant();
    }
}

/// <summary>
/// The handheld games. They run wholly in the browser, so they are not
/// in <see cref="Models.GameCatalog"/>: they have no board or turns.
/// </summary>
public static class HandheldCatalog
{
    /// <summary>Electronic games that include a local two-player Duel mode.</summary>
    public static IReadOnlySet<string> DuelIds { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "pie-noon",
        "high-noon-lane",
        "corner-clash",
        "mist-match",
        "rink-rivals",
        "air-track",
        "crokinole",
        "table-shuffleboard",
        "paper-soccer",
        "whitewash-towers",
        "brandubh",
        "congkak",
        "boule-alley",
        "slide-ring",
        "paddle-pong",
    };

    public static IReadOnlyList<Handheld> All { get; } =
    [
        new("flying-lessons", "Flying Lessons", "Two badgers, one blanket and a nest full of owlets who can’t fly yet."),
        new("hot-potatoes", "Hot Potatoes", "Keep the campfire potatoes in the air, one hand to the next."),
        new("windfall", "Windfall", "Apples roll down four gutters. One hedgehog, one basket."),
        new("honey-heist", "Honey Heist", "Tiptoe under the bees, fill your sack at the hive, and get back to the cave."),
        new("beaver-bridge", "Beaver Bridge", "Four gaps, one plank, and sheep that never look down."),
        new("cabbage-patrol", "Cabbage Patrol", "A scarecrow with two brooms against five holes full of moles."),
        new("drip-drip-duck", "Drip Drip Duck", "The roof leaks, the bucket is small, and a duck in the street wants a bath."),
        new("piece-of-cake", "Piece of Cake", "A cat, a dog, five belts, and cakes that grow a layer on every one."),
        new("forty-winks", "Forty Winks", "Four sleeping cats, two sliding shelves and a very leaky roof."),
        new("low-tide", "Low Tide", "Every wave leaves a shell. Be somewhere else, then be there first."),
        new("seal-of-approval", "Seal of Approval", "A plank on a nose, fish for the pup, and gulls who also drop boots."),
        new("rainbows-end", "Rainbow’s End", "One sun, one cloud and five flowers with opinions about the weather."),
        new("dandelion-drop", "Dandelion Drop", "Mice under dandelion clocks, a frog in a walnut shell and a pond with a pike in it."),
        new("short-order", "Short Order", "One frying pan, breakfast in the air and a heron at the window."),
        new("hippo-post", "Hippo Post", "Parcels over the river, and five hippos to step on."),
        new("flea-circus", "Flea Circus", "Leaping fleas, two patient dogs and a mouse with a cushion."),
        new("jam-raid", "Jam Raid", "A treehouse full of jam, four ways in, and a rabbit with a watering can."),
        new("goats-to-bed", "Goats to Bed", "Three bunks, goats who aren’t tired, and two pillows to stop them."),
        new("kettles-on", "Kettle’s On", "Four kettles, two floors, one butler, and nobody likes it when they whistle."),
        new("popcorn-night", "Popcorn Night", "The pan has no lid, the film has started, and two hamsters have a bowl each."),
        new("cheese-oclock", "Cheese O’Clock", "A vole, a tall clock, and cogs that won’t stay still."),
        new("mind-the-cat", "Mind the Cat", "A mouse, a fridge full of cheese, and a cat on the shelf who pushes things off."),
        new("snow-business", "Snow Business", "Three seals, no end of snowballs, and a penguin with a bat."),
        new("free-range", "Free Range", "A barn, a hen behind four locks, and a chick who can climb."),
        new("cups-and-sorcery", "Cups and Sorcery", "A newt, a pointed hat, and three things that mustn’t be dropped."),
        new("octopus-ahoy", "Octopus Ahoy", "The harbour master has eight arms. Can you keep up with four of them?"),
        new("pie-noon", "Pie Noon", "Two raccoons face off on Bakery Street. Who gets a face full of custard?"),
        new("spill-the-beans", "Spill the Beans", "A mole runs the roastery. Can you fill the sacks without waking the walruses?"),
        new("acorn-alley", "Acorn Alley", "A squirrel’s pinball: two paddles, three toadstools and five acorns to light."),
        new("exact-change", "Exact Change", "Coins on a belt, a queue at the till, and nobody has all day."),
        new("magpies-table", "The Magpie’s Table", "Blackjack for buttons, against a dealer who likes shiny things."),
        new("hose-there", "Hose There?", "The bakery is on fire. Can you keep the tortoise awake and the water running?"),
        new("bill-collector", "Bill Collector", "Can a pelican keep a fox with fireworks out of the fish bank?"),
        new("let-sleeping-bears-lie", "Let Sleeping Bears Lie", "A magpie drops alarm clocks down the burrow. Can a mouse save the bears’ sleep?"),
        new("shelf-life", "Shelf Life", "A hungry bookworm, shelves that slide, and librarians with lanterns."),
        new("odd-socks", "Odd Socks", "A gecko, four moving washing lines, and rain on the way."),
        new("thar-she-blows", "Thar She Blows", "Can a little whale put out every lantern in the harbour?"),
        new("wild-goose-chase", "Wild Goose Chase", "Help a badger sweep the geese away from the lettuces."),
        new("hush-the-bells", "Hush the Bells", "A sleepy dormouse, four loud bells and a basket of mittens."),
        new("home-by-dark", "Home by Dark", "A hedgehog, three lost hoglets, six clearings and a fox."),
        new("bats-in-the-belfry", "Bats in the Belfry", "Can a ferret climb the bell tower before the beetles finish the floors?"),
        new("pop-goes-the-weasel", "Pop Goes the Weasel", "Help a weasel catch the runaway balloons above the duck pond."),
        new("parcel-pier", "Parcel Pier", "A puffin catches letters from the cottage balcony—mind the spring-loaded glove!"),
    ];

    /// <summary>The tabletop machines, with joysticks and glowing displays.</summary>
    public static IReadOnlyList<Handheld> Tabletops { get; } =
    [
        new("lantern-deep", "Lantern Deep", "A little submarine, a long way down, and everything down there glows.", "tabletops"),
        new("frost-watch", "Frost Watch", "One fox, nine chimneys and a long, cold night.", "tabletops"),
        new("firefox-f7", "Firefox F-7", "A cockpit full of warning lights and a sky full of trouble.", "tabletops"),
        new("sky-raid", "Sky Raid", "A slanted skyline, stacked towers, and nowhere safe for long.", "tabletops"),
        new("rivet-run", "Rivet Run", "Climb the girders, dodge the barrels, ring the beacon, and start again faster.", "tabletops"),
        new("sentinel-drift", "Sentinel Drift", "Patrol both ways, pick up stranded crew, and keep the raiders from carrying them off.", "tabletops"),
        new("circuit-trace", "Circuit Trace", "Paint the whole grid while the sentries sweep the wires.", "tabletops"),
        new("high-noon-lane", "High Noon Lane", "Sidestep, fire first, and outlast the saloon-line shootout.", "tabletops"),
        new("munch-vault", "Munch Vault", "Sweep the glowing maze, gulp the pellets, and flip the chasers before they corner you.", "tabletops"),
        new("redline-run", "Redline Run", "Weave through the midnight traffic, scoop fuel cells, and pop your bumper shield.", "tabletops"),
        new("egg-guard", "Egg Guard", "Keep sneaky dinosaurs off the glowing nest and bonk them before they steal the last egg.", "tabletops"),
        new("grid-trio", "Grid Trio", "Three glowing trials in one machine: light trails, roaming tanks, and the rotating core.", "tabletops"),
        new("treble-trouble", "Treble Trouble", "Keep the sheet music calm by swatting runaway notes before they tumble off the staff.", "tabletops"),
        new("quay-bout", "Quay Bout", "Trade punches on the glowing harbour pier, weave past haymakers, and land the knockout flurry.", "tabletops"),
        new("fuse-sprint", "Fuse Sprint", "Carry glowing crates past falling sparks from the green depot to the amber chute.", "tabletops"),
        new("juggle-ring", "Juggle Ring", "Balance on the rolling ball, catch falling fruit, and dodge the red torches.", "tabletops"),
        new("barrel-top", "Barrel Top", "Hold your balance on the rolling barrel, catch green melons, and stomp red fireballs.", "tabletops"),
        new("corner-clash", "Corner Clash", "Slip past rival punches, guard the counter, and claim the glowing ring.", "tabletops"),
        new("mist-match", "Mist Match", "Spray back the greenhouse bees and out-duel the rival across the canopy.", "tabletops"),
        new("rink-rivals", "Rink Rivals", "Guard the glowing blue crease, angle slap shots, and beat the red goalie.", "tabletops"),
        new("pipe-leap", "Pipe Leap", "Run, leap over pipes and red shells, scoop amber coins, and trigger your Dash.", "tabletops"),
    ];

    /// <summary>The tall-screen vector games, with an analogue stick and four buttons in a row.</summary>
    public static IReadOnlyList<Handheld> Vectrex { get; } =
    [
        new("star-sapper", "Star Sapper", "One survey ship, four iron stars, and a lane that will not clear itself.", "vectrex"),
        new("tread-watch", "Tread Watch", "Outflank raiding jeeps and gunships between glowing town blocks.", "vectrex"),
        new("maze-guard", "Maze Guard", "Outshoot patrol robots inside electrified rooms and evade the bouncing sentry orb.", "vectrex"),
        new("iron-yard", "Iron Yard", "Weave past rushing tacklers and break through for a hundred-yard touchdown.", "vectrex"),
        new("vault-sweeper", "Vault Sweeper", "Vacuum coins off the vault floor and bank them before the thieves close in.", "vectrex"),
        new("reactor-core", "Reactor Core", "Fight into the core chamber, arm the charge, and escape before detonation.", "vectrex"),
        new("apex-vector", "Apex Vector", "Race down a glowing vector highway and weave through oncoming traffic.", "vectrex"),
        new("fuel-convoy", "Fuel Convoy", "Guard six center fuel canisters before towing raiders drag them away.", "vectrex"),
        new("canyon-run", "Canyon Run", "Skim the glowing cavern, bomb fuel depots, and blast launching rockets.", "vectrex"),
        new("sun-drift", "Sun Drift", "Orbit a glowing star, rescue stranded pods, and clear hostile fighters.", "vectrex"),
        new("gravity-well", "Gravity Well", "Orbit the central star and outshoot a rival fighter across shifting gravity.", "vectrex"),
        new("sector-command", "Sector Command", "Lock the bridge reticle onto closing raiders and defend every sector.", "vectrex"),
        new("trench-hawk", "Trench Hawk", "Fly deep into the canyon trench and pick off incoming wing-fighters.", "vectrex"),
        new("prism-core", "Prism Core", "Defend the central prism against geometric waves converging from every angle.", "vectrex"),
        new("citadel-climb", "Citadel Climb", "Ricochet bolts up the citadel walls and topple the summit keeper.", "vectrex"),
        new("pitch-keeper", "Pitch Keeper", "Outrun defenders and drive shots past the keeper on a glowing pitch.", "vectrex"),
        new("ice-sub", "Ice Sub", "Navigate drifting pack ice, ping stranded divers, and torpedo mines.", "vectrex"),
        new("circuit-gt", "Circuit GT", "Hold curving apexes, shift into high gear, and pass rival racers.", "vectrex"),
        new("echo-tower", "Echo Tower", "Climb glowing bridge tiers, leap past sentries, and free your friend.", "vectrex"),
        new("neon-table", "Neon Table", "Work twin glowing flippers, chain bumper hits, and hold the ball aloft.", "vectrex"),
        new("ring-siege", "Ring Siege", "Blast gaps through three spinning shield rings and shatter the fortress core.", "vectrex"),
        new("grid-weave", "Grid Weave", "Race across a glowing wire-mesh web, blasting weavers and harvesting pods.", "vectrex"),
        new("light-sketch", "Light Sketch", "Trace glowing vector lines and stamp geometric stars across the phosphor glass.", "vectrex"),
        new("frame-reel", "Frame Reel", "Sketch four phosphor key-frames and flip them into a looping vector animation.", "vectrex"),
        new("tone-staff", "Tone Staff", "Place glowing notes across a five-line staff and play back your phosphor loop.", "vectrex"),
        new("depth-mines", "Depth Mines", "Track stereo wire-mines plunging out of deep space before impact.", "vectrex"),
        new("rail-rush", "Rail Rush", "Bank down twin stereo coaster rails and duck beneath overhead steel beams.", "vectrex"),
        new("trench-escape", "Trench Escape", "Thread a spinning hexagonal shaft and shatter closing bulkhead gates.", "vectrex"),
    ];

    /// <summary>Electromechanical &amp; coin-op cabinets (1950s–1970s walnut, brass, chimes and mechanical reels).</summary>
    public static IReadOnlyList<Handheld> Electromech { get; } =
    [
        new("skee-roll", "Skee-Roll", "Roll wooden balls up the curved alley into concentric brass rings and corner 100 cups.", "electromech"),
        new("pachinko", "Pachinko", "Dial the spring tension and fire steel marbles through a forest of brass pins into the tulip jackpot.", "electromech"),
        new("bumper-table", "Bumper Table", "Work twin electromechanical flippers, light pop bumpers, drop targets, and ring the brass chime reels.", "electromech"),
        new("claw-crane", "Claw Crane", "True 3D glass crane cabinet: steer X & Y rails, drop the articulated claw, and win 3D plush prizes!", "electromech"),
        new("mole-patrol", "Mole Patrol", "Whack brass-collar moles as the cam speeds up—bonk golden moles and dodge red bobbers!", "electromech"),
        new("penny-pusher", "Penny Pusher", "Two-tier British 2p falls: beat the cash target before your starting bag runs out.", "electromech"),
        new("bagatelle-brass", "Bagatelle Brass", "Pull the spring plunger and bank glass marbles around the arch into numbered brass scoring cups.", "electromech"),
        new("fortune-wheel", "Fortune Wheel", "Spin the weighted brass-peg wheel past the leather flapper and build your jackpot multiplier.", "electromech"),
        new("gallery-shot", "Gallery Shot", "Track moving tin ducks, spinning bullseyes, and the hinged brass bell across the 1950s gallery.", "electromech"),
        new("air-track", "Air Track", "Slide your brass mallet across the cushion table, bank shots past the AI or a friend, first to 7.", "electromech"),
    ];

    /// <summary>Word &amp; logic desk solitaires (Hangman, Anagrams, Sudoku, Kakuro, Pipe Circuit).</summary>
    public static IReadOnlyList<Handheld> Logic { get; } =
    [
        new("hangman", "Hangman", "Guess the hidden word before the chalk figure completes across five curated topic packs.", "logic"),
        new("anagrams", "Anagrams & Jumble", "Unscramble brass letter tiles to solve quick word clues and build your streak.", "logic"),
        new("sudoku", "Sudoku", "Fill every row, column, and sub-box with unique digits — choose 6×6 Quick or 9×9 Classic.", "logic"),
        new("kakuro", "Kakuro", "Fill every row and column using digits 1–9 with no repeats to hit every amber sum clue.", "logic"),
        new("pipe-circuit", "Pipe Circuit", "Rotate phosphor copper segments until every terminal lights up from the central power core.", "logic"),
    ];

    /// <summary>Parlour dexterity &amp; pub tables (Crokinole, Shove Ha’penny, Tabletop Shuffleboard, Kubb Table, Tiddlywinks).</summary>
    public static IReadOnlyList<Handheld> Parlour { get; } =
    [
        new("crokinole", "Crokinole", "Flick waxed wooden discs past eight brass pegs into the center 20-point hole.", "parlour"),
        new("shove-hapenny", "Shove Ha’penny", "Slide gleaming brass ha’pennies cleanly inside incised pub slate beds — fill all nine to win.", "parlour"),
        new("table-shuffleboard", "Tabletop Shuffleboard", "Slide weighted chrome pucks along the waxed maple alley into the 1–2–3–4 hanger zone.", "parlour"),
        new("kubb-table", "Kubb Table", "Toss birch batons to topple all five baseline kubbs, then fell the red-crowned King.", "parlour"),
        new("tiddlywinks", "Tiddlywinks", "Flick coloured winks across green baize into the central ivory cup with your squidger.", "parlour"),
    ];

    /// <summary>Pen-and-paper &amp; roll-and-write sheets (Paper Soccer, Bridges/Hashi, Slitherlink, Star Grid, Creek Crossing).</summary>
    public static IReadOnlyList<Handheld> Paper { get; } =
    [
        new("paper-soccer", "Paper Soccer", "Draw ball passes across graph paper — rebound off walls and lines to keep your turn!", "paper"),
        new("bridges", "Bridges (Hashi)", "Link numbered islands with single or double bridges until every island matches in one network.", "paper"),
        new("slitherlink", "Loop (Slitherlink)", "Click grid segments to trace one closed ink loop satisfying every cell number.", "paper"),
        new("star-grid", "Star Grid", "Place one star in every row, column, and shaded region — no two stars may touch.", "paper"),
        new("creek-crossing", "Creek Crossing", "Roll wooden dice each round to sketch bridge planks and stepping stones across the creek.", "paper"),
    ];

    /// <summary>Retro pocket tech &amp; rhythm toys (Chime Memory, Pocket Drum, Morse Keyer, Chord Pad, Beat Tap).</summary>
    public static IReadOnlyList<Handheld> Synth { get; } =
    [
        new("chime-memory", "Chime Memory", "Repeat growing four-pad colour and chime sequences as the tempo climbs.", "synth"),
        new("pocket-drum", "Pocket Drum", "Program crisp 8-step kick, snare, hat, and clap loops on a glowing amber drum machine.", "synth"),
        new("morse-keyer", "Morse Keyer", "Tap dots and dashes on a vintage brass key to transmit classic Morse letters and words.", "synth"),
        new("chord-pad", "Chord Pad", "Play warm 1980s chords and melodies on an eight-key pocket synthesizer.", "synth"),
        new("beat-tap", "Beat Tap", "Lock onto the glowing pulse ring and tap in tight sync to rack up BPM streaks.", "synth"),
    ];

    /// <summary>World classics &amp; abstracts (Whitewash Towers, Brandubh, Congkak, Boule Alley, Slide Ring).</summary>
    public static IReadOnlyList<Handheld> Classics { get; } =
    [
        new("whitewash-towers", "Whitewash Towers", "Move your cliffside builders, stack whitewashed stories, and climb onto level 3 before your rival.", "classics"),
        new("brandubh", "Brandubh", "Escort the Irish King from the central throne to any corner square past eight perimeter raiders.", "classics"),
        new("congkak", "Congkak", "Sow cowrie shells along a carved teak boat with continuous relay laps into your store.", "classics"),
        new("boule-alley", "Boule Alley", "Roll gleaming steel boules down sunlit Provençal gravel to finish closest to the wooden jack.", "classics"),
        new("slide-ring", "Slide Ring", "Slide rows of marbles one step across the carved ring to shove your rival off the edge!", "classics"),
    ];

    /// <summary>Pub &amp; boardwalk mini-sports (Table Golf, Pub Darts, Diner Skittles, Ring Toss, Derby Hooves).</summary>
    public static IReadOnlyList<Handheld> Sports { get; } =
    [
        new("table-golf", "Table Golf", "Bank putts around oak rails and spinning windmill slats across three felt holes.", "sports"),
        new("pub-darts", "Pub Darts", "Aim steady across the sisal bristle board for triple-20s and double bullseyes!", "sports"),
        new("diner-skittles", "Diner Skittles", "Roll a glossy bowling ball up the maple lane to shatter ten wooden pins for strikes!", "sports"),
        new("ring-toss", "Ring Toss", "Arc braided rope rings onto numbered carnival pegs — land the rear 250 peg!", "sports"),
        new("derby-hooves", "Derby Hooves", "Tap briskly in rhythm to drive your mechanical tin racer past three rivals to the brass bell!", "sports"),
    ];

    /// <summary>Brainteasers &amp; spatial puzzles (Lights Out, Slide 15, Peg Solitaire, Tower of Hanoi, Picross / Nonogram).</summary>
    public static IReadOnlyList<Handheld> Puzzles { get; } =
    [
        new("lights-out", "Lights Out", "Click glowing amber tiles to flip each cross until the entire grid goes dark!", "puzzles"),
        new("fifteen-puzzle", "Slide 15", "Slide numbered brass tiles into order from 1 to 15 using a single open space.", "puzzles"),
        new("peg-solitaire", "Peg Solitaire", "Jump golden pegs orthogonally over neighbors until only one remains in the center.", "puzzles"),
        new("tower-of-hanoi", "Tower of Hanoi", "Transfer the entire stack of lacquered discs to the right peg without placing large on small.", "puzzles"),
        new("nonogram", "Picross (Nonogram)", "Fill grid squares from numeric row and column clues to reveal hidden retro pixel icons.", "puzzles"),
    ];

    /// <summary>8-bit micro computer classics (Brick Wall, Serpent Grid, Block Drop, Doubles 2048, Twin Paddle).</summary>
    public static IReadOnlyList<Handheld> Micro { get; } =
    [
        new("brick-wall", "Brick Wall", "Deflect the glowing phosphor ball off your paddle to shatter every coloured brick row.", "micro"),
        new("serpent-grid", "Serpent Grid", "Guide the glowing green serpent to apples without striking the walls or your own tail.", "micro"),
        new("block-drop", "Block Drop", "Rotate and slot falling phosphor blocks to clear solid horizontal rows.", "micro"),
        new("merge-tiles", "Doubles 2048", "Slide matching numbered tiles together to double up toward the gleaming 2048 block.", "micro"),
        new("paddle-pong", "Twin Paddle", "Deflect the glowing blip past your rival paddle in a pure 1972 CRT tennis showdown.", "micro"),
    ];

    /// <summary>Reflex &amp; timing arcade bench (Reaction Lab, Cyclone Stop, Stack Tower, Pattern Recall, Hue Clash).</summary>
    public static IReadOnlyList<Handheld> Reflex { get; } =
    [
        new("reaction-lab", "Reaction Lab", "Wait for all five red gantry lights to switch green, then slam the trigger in record milliseconds!", "reflex"),
        new("whirl-stop", "Cyclone Stop", "Stop the spinning amber LED dead-center inside the glowing green jackpot bulb!", "reflex"),
        new("stack-tower", "Stack Tower", "Drop sliding neon tiers squarely over the previous block — overhangs get sliced off!", "reflex"),
        new("echo-grid", "Pattern Recall", "Memorize the glowing cyan tiles before they fade, then tap every single one back!", "reflex"),
        new("color-clash", "Hue Clash", "Tap the button matching the INK colour — ignore what the word says!", "reflex"),
    ];

    /// <summary>Desk maths &amp; cipher lab (Caesar Crack, Bit Switch, Speed Sums, Factor Grid, Roman Dial).</summary>
    public static IReadOnlyList<Handheld> Cipher { get; } =
    [
        new("caesar-crack", "Caesar Crack", "Dial the brass shift wheel until the scrambled quote clicks into crisp English!", "cipher"),
        new("binary-flip", "Bit Switch", "Flip eight glowing brass binary switches to match the target decimal or hex byte!", "cipher"),
        new("number-sprint", "Speed Sums", "Solve crisp mental-math equations straight on a green-phosphor calculator terminal.", "cipher"),
        new("prime-hunt", "Factor Grid", "Spot and highlight every hidden prime number across the phosphor 4×4 matrix!", "cipher"),
        new("roman-dial", "Roman Dial", "Decode carved Roman numeral dates from iconic historic milestones!", "cipher"),
    ];

    /// <summary>Science &amp; nature toybox (Orbit Sling, Prism Ray, Element Quiz, Scope Tuner, Constellation).</summary>
    public static IReadOnlyList<Handheld> Science { get; } =
    [
        new("orbit-sling", "Orbit Sling", "Slingshot a gleaming probe around the golden star to dock at the ringed target planet!", "science"),
        new("prism-ray", "Prism Ray", "Rotate angled glass mirrors to bounce the phosphor laser straight into the emerald sensor!", "science"),
        new("periodic-match", "Element Quiz", "Match iconic chemical symbols and atomic numbers across Mendeleev’s glowing card deck!", "science"),
        new("wave-tune", "Scope Tuner", "Tune Frequency and Amplitude dials until your green trace locks onto the target wave!", "science"),
        new("star-finder", "Constellation", "Connect numbered stars across the velvet observatory sky to reveal classic constellations!", "science"),
    ];

    /// <summary>Retro boardwalk carnival booths (Lucky Duck Pond, Balloon Wall, High Striker, Three Shells, Plate Toss).</summary>
    public static IReadOnlyList<Handheld> Carnival { get; } =
    [
        new("duck-pond", "Lucky Duck Pond", "Pluck bobbing rubber ducks from the swirling boardwalk tub to uncover hidden ★ prize tickets!", "carnival"),
        new("balloon-dart", "Balloon Wall", "Throw sharp midway darts at shimmering balloons across the wooden pegboard wall!", "carnival"),
        new("high-striker", "High Striker", "Slam the wooden mallet when the surge bar peaks to launch the puck into the brass bell!", "carnival"),
        new("shell-shuffle", "Three Shells", "Keep your eyes locked on the glowing golden pearl beneath three wooden shells!", "carnival"),
        new("coin-toss", "Plate Toss", "Pitch shiny silver quarters onto glazed carnival saucers — stick cleanly inside the rim!", "carnival"),
    ];

    /// <summary>Nautical &amp; aviation instruments (Compass Rose, Signal Flags, Sonar Ping, Tide Clock, Horizon Gauge).</summary>
    public static IReadOnlyList<Handheld> Nav { get; } =
    [
        new("compass-rose", "Compass Rose", "Steer the antique brass binnacle needle onto each ordered magnetic heading!", "nav"),
        new("signal-flags", "Signal Flags", "Identify historic maritime ICS signal pennants hoisted across the ship’s yardarm!", "nav"),
        new("sonar-ping", "Sonar Ping", "Watch the rotating green phosphor sweep light up hidden contacts and ping every blip!", "nav"),
        new("tide-clock", "Tide Clock", "Release the ferry exactly at High Water slack as the brass lunar hand sweeps 12 o’clock!", "nav"),
        new("horizon-gauge", "Horizon Gauge", "Bank left and right to keep the brass cockpit wings locked on the glowing horizon!", "nav"),
    ];

    /// <summary>Retro typing &amp; terminal desk (Teletype Race, Word Fall, Key Chord, Command Quiz, Hex Stream).</summary>
    public static IReadOnlyList<Handheld> Terminal { get; } =
    [
        new("teletype-race", "Teletype Race", "Type crisp vintage computing lines straight into the amber phosphor teletype prompt!", "terminal"),
        new("word-fall", "Word Fall", "Intercept descending amber CRT words before they crash onto the mainframe floor!", "terminal"),
        new("key-chord", "Key Chord", "Tap the glowing amber home-row key in rapid streaks to sharpen your typing rhythm!", "terminal"),
        new("command-quiz", "Command Quiz", "Match concise sysadmin tasks to the iconic classic UNIX shell command!", "terminal"),
        new("hex-stream", "Hex Stream", "Decode the decimal value of glowing 2-digit hexadecimal bytes off the amber monitor tape!", "terminal"),
    ];

    /// <summary>Retro art &amp; optical studio (Pixel Mosaic, Lite Pegs, Spiro Gear, Sym Tile, Colour Mix).</summary>
    public static IReadOnlyList<Handheld> Studio { get; } =
    [
        new("pixel-mosaic", "Pixel Mosaic", "Recreate the glowing 5×5 sprite swatch tile by tile across the backlit studio grid!", "studio"),
        new("lite-pegs", "Lite Pegs", "Press translucent glowing pegs into the dark velvet light-box to paint retro neon art!", "studio"),
        new("spiro-gear", "Spiro Gear", "Tune inner and outer gear teeth to spin luminous hypotrochoid ribbons across the slate!", "studio"),
        new("sym-tile", "Sym Tile", "Mirror the glowing left-half pattern across the center axis to complete each Bauhaus tile!", "studio"),
        new("color-mix", "Colour Mix", "Dial Red, Green, and Blue phosphor channels until your swatch melts into the target hue!", "studio"),
    ];

    /// <summary>World atlas cartography desk (Flag Match, Capital Dash, Time Zones, Meridian Hop, Latitude Dial).</summary>
    public static IReadOnlyList<Handheld> Atlas { get; } =
    [
        new("flag-match", "Flag Match", "Identify iconic national flags and discover the year each design was first adopted!", "atlas"),
        new("capital-dash", "Capital Dash", "Name the true capital city of iconic nations across all six inhabited continents!", "atlas"),
        new("time-zones", "Time Zones", "Match major world cities around Greenwich to their standard UTC meridian offset!", "atlas"),
        new("meridian-hop", "Meridian Hop", "Trace iconic ancient games and classics straight back to their homeland continent!", "atlas"),
        new("latitude-dial", "Latitude Dial", "Slide the brass pointer along our rotatable 3D globe to place each world city near its true latitude!", "atlas"),
    ];

    /// <summary>Music theory &amp; ear-training studio (Interval Ear, Scale Builder, Chord Spell, Clef Reader, Tempo Match).</summary>
    public static IReadOnlyList<Handheld> Theory { get; } =
    [
        new("interval-ear", "Interval Ear", "Listen closely to two synthesized tones from C4 and identify the exact musical interval!", "theory"),
        new("scale-builder", "Scale Builder", "Light up the matching ebony-and-ivory keys on a rotatable 3D piano to spell classic scales & triads!", "theory"),
        new("chord-spell", "Chord Spell", "Audition glowing three- and four-note synth chords and identify their harmonic colour!", "theory"),
        new("clef-reader", "Clef Reader", "Sight-read glowing ink notes across a crisp parchment five-line treble staff!", "theory"),
        new("tempo-match", "Tempo Match", "Listen to the steady brass metronome tick and slide the BPM dial right onto its true tempo!", "theory"),
    ];

    /// <summary>Vintage clocks &amp; precision timers (Analog Dial Quiz, Sundial Shadow, Stopwatch Split, Chess Clock Duel, Metronome Polyrhythm).</summary>
    public static IReadOnlyList<Handheld> Clocks { get; } =
    [
        new("analog-read", "Analog Dial Quiz", "Read brushed-brass hour and minute hands across Arabic and Roman clock faces.", "clocks"),
        new("sundial-arc", "Sundial Shadow", "Read the moving gnomon shadow across a rotatable 3D brass horizontal sundial.", "clocks"),
        new("stop-split", "Stopwatch Split", "Trigger the mechanical flyback needle on exact tenths-of-a-second splits.", "clocks"),
        new("chess-tempo", "Chess Clock Duel", "Alternate twin mechanical brass levers before either side’s red flag falls.", "clocks"),
        new("metronome-beat", "Metronome Polyrhythm", "Match the swinging pyramid pendulum weight across 4/4 march and 3/4 waltz meters.", "clocks"),
    ];

    /// <summary>Geometric craft &amp; tangram desk (Tangram Silhouette, Pentomino Tray, Paper Fold Mirror, Hex Mosaic, Quilt Patch).</summary>
    public static IReadOnlyList<Handheld> Craft { get; } =
    [
        new("tangram-fit", "Tangram Silhouette", "Rotate and lock all seven classic tan polygons to complete traditional silhouettes.", "craft"),
        new("pentomino-pack", "Pentomino Tray", "Match classic 5-square polyominoes inside a birch peg tray.", "craft"),
        new("fold-mirror", "Paper Fold Mirror", "Count how many symmetrical cutouts appear when a folded square unfolds.", "craft"),
        new("hex-mosaic", "Hex Mosaic", "Align encaustic hexagonal tiles into a seamless Victorian rosette ring.", "craft"),
        new("quilt-block", "Quilt Patch", "Rotate amber-and-teal half-square triangles into classic Pinwheel and Star blocks.", "craft"),
    ];

    /// <summary>Ancient writing &amp; codes desk (Cuneiform Tablet, Telegraph Morse, Braille Cell, Semaphore Flags, Rune Stone).</summary>
    public static IReadOnlyList<Handheld> Scripts { get; } =
    [
        new("cuneiform-clay", "Cuneiform Tablet", "Orbit a rotatable 3D Sumerian clay tablet and translate ancient wedge logograms.", "scripts"),
        new("morse-key", "Telegraph Morse", "Decode glowing dot-dash patterns and synthesized straight-key telegraph audio.", "scripts"),
        new("braille-cell", "Braille Cell", "Decode classic six-dot raised tactile Braille letter cells.", "scripts"),
        new("semaphore-arms", "Semaphore Flags", "Read classic twin-arm maritime optical telegraph flag angles.", "scripts"),
        new("rune-stone", "Rune Stone", "Decode carved straight-stroke Elder Futhark runes etched in Nordic granite.", "scripts"),
    ];

    /// <summary>Astronomy &amp; sky observatory (Brass Orrery, Lunar Phase Dial, Equinox Tilt, Meteor Calendar, Gravity Scale).</summary>
    public static IReadOnlyList<Handheld> Sky { get; } =
    [
        new("orrery-planets", "Brass Orrery", "Orbit a rotatable 3D mechanical solar system and name each highlighted planet.", "sky"),
        new("moon-phase", "Lunar Phase Dial", "Name waxing, full, quarter, and crescent phases across the 29.5-day lunar month.", "sky"),
        new("equinox-tilt", "Equinox Tilt", "Match Earth’s 23.4° axial tilt to the four annual solstices and equinoxes.", "sky"),
        new("meteor-shower", "Meteor Calendar", "Match iconic annual meteor showers and parent comets to their peak month.", "sky"),
        new("planet-weight", "Gravity Scale", "Slide the brass balance pointer to weigh Earth samples under alien surface gravity.", "sky"),
    ];

    /// <summary>8-bit home microcomputer history museum (BBC Micro, Oric Atmos, ZX Spectrum, Atari 800XL, Commodore 64, Amstrad CPC 464).</summary>
    public static IReadOnlyList<Handheld> Micro8 { get; } =
    [
        new("star-courier", "Star Courier", "BBC Micro style: dodge wireframe polygonal boulders along a deep-space courier corridor.", "micro8"),
        new("canyon-glider", "Canyon Glider", "Oric Atmos style: pulse through crimson stalactite gates on crisp serial-colour terrain.", "micro8"),
        new("lamp-runner", "Lamp Runner", "ZX Spectrum style: collect bright yellow lamps inside bold 8-colour attribute caverns.", "micro8"),
        new("ore-burrow", "Ore Burrow", "Atari 800XL style: dig amber soil tunnels and harvest gems beneath tumbling boulders.", "micro8"),
        new("sky-bastion", "Sky Bastion", "Commodore 64 style: defend the indigo raster horizon with sprite turret fire.", "micro8"),
        new("chalk-trail", "Chalk Trail", "Amstrad CPC 464 style: paint every Mode-1 green phosphor grid cell while evading chasers.", "micro8"),
        new("teletext-quiz", "Teletext Quiz", "BBC Micro Mode-7 style: blocky primary-colour teletext trivia speed round.", "micro8"),
        new("atmos-echo", "Atmos Echo", "Oric Atmos style: repeat bright AY-3-8912 three-channel chord sequences.", "micro8"),
        new("chalk-knight", "Chalk Knight", "ZX Spectrum style: leap in L-shaped knight hops to light every bright attribute square.", "micro8"),
        new("mesa-rescue", "Mesa Rescue", "Atari 800XL style: feather your retro thrusters onto a golden sunset canyon pad.", "micro8"),
        new("synth-bounce", "Synth Bounce", "Commodore 64 style: paddle-bounce an arpeggio orb through indigo raster blocks.", "micro8"),
        new("crate-lift", "Crate Lift", "Amstrad CPC 464 style: slide yellow warehouse crates onto GT65 green phosphor goal pads.", "micro8"),
        new("acorn-chasm", "Acorn Chasm", "BBC Micro style: skim through the crimson chasm collecting golden fuel pods.", "micro8"),
        new("owl-cipher", "Owl Cipher", "BBC Micro style: trace classic BBC BASIC FOR/NEXT loops to solve the output.", "micro8"),
        new("vectra-pod", "Vectra Pod", "BBC Micro style: maneuver a wireframe thruster pod across low-gravity beacons.", "micro8"),
        new("redline-drift", "Redline Drift", "Oric Atmos style: sweep through glowing amber checkpoints on a crimson top-down circuit.", "micro8"),
        new("lantern-vault", "Lantern Vault", "Oric Atmos style: flip all four torch switches to open the crimson castle gate.", "micro8"),
        new("spire-jump", "Spire Jump", "Oric Atmos style: alternate crisp left/right hops up a glowing amber spire.", "micro8"),
        new("jet-packyard", "Jet Packyard", "ZX Spectrum style: jet around the bright border yard assembling fuel cells on the launchpad.", "micro8"),
        new("clash-match", "Clash Match", "ZX Spectrum style: reveal and pair matching bright 8-colour attribute room tiles.", "micro8"),
        new("byte-maze", "Byte Maze", "ZX Spectrum style: snag yellow data bytes inside the cyan corridor while dodging red bugs.", "micro8"),
        new("canyon-wing", "Canyon Wing", "Atari 800XL style: bank down a scrolling sunset canyon river rescuing beacons.", "micro8"),
        new("star-ridge", "Star Ridge", "Atari 800XL style: thread glowing horizon gates down a tilting amber trench.", "micro8"),
        new("pokey-drop", "Pokey Drop", "Atari 800XL style: catch falling four-channel POKEY synthesizer notes.", "micro8"),
        new("sid-runner", "Sid Runner", "Commodore 64 style: hop four indigo raster lanes to thread shimmering bars.", "micro8"),
        new("reef-patrol", "Reef Patrol", "Commodore 64 style: track a patrolling submarine and drop depth charges.", "micro8"),
        new("breadbin-maze", "Breadbin Maze", "Commodore 64 style: explore flip-screen treasure mansion rooms for gems and keys.", "micro8"),
        new("tape-sprint", "Tape Sprint", "Amstrad CPC 464 style: lock the sweeping tape head across bright green sync blocks.", "micro8"),
        new("harbour-dash", "Harbour Dash", "Amstrad CPC 464 style: drop gantry cargo crates squarely onto the Mode-1 barge.", "micro8"),
        new("green-phosphor", "Green Phosphor", "Amstrad CPC 464 style: lock onto sonar contacts across the GT65 radar screen.", "micro8"),
    ];

    /// <summary>All 70 standalone games with dedicated full-3D Babylon.js WebGL scenes.</summary>
    public static IReadOnlySet<string> Full3DIds { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        // Electromech (10)
        "skee-roll", "pachinko", "bumper-table", "claw-crane", "mole-patrol",
        "penny-pusher", "bagatelle-brass", "fortune-wheel", "gallery-shot", "air-track",
        // Parlour (5)
        "crokinole", "shove-hapenny", "table-shuffleboard", "kubb-table", "tiddlywinks",
        // Sports (5)
        "table-golf", "pub-darts", "diner-skittles", "ring-toss", "derby-hooves",
        // Carnival (5)
        "duck-pond", "balloon-dart", "high-striker", "shell-shuffle", "coin-toss",
        // Science (4)
        "orbit-sling", "prism-ray", "wave-tune", "star-finder",
        // Nav (4)
        "compass-rose", "sonar-ping", "tide-clock", "horizon-gauge",
        // Reflex (2)
        "whirl-stop", "stack-tower",
        // Featured 3D labs (5)
        "latitude-dial", "scale-builder", "sundial-arc", "cuneiform-clay", "orrery-planets",
        // 8-Bit Computer History Museum 3D hardware models (30)
        "star-courier", "canyon-glider", "lamp-runner", "ore-burrow", "sky-bastion", "chalk-trail",
        "teletext-quiz", "atmos-echo", "chalk-knight", "mesa-rescue", "synth-bounce", "crate-lift",
        "acorn-chasm", "owl-cipher", "vectra-pod",
        "redline-drift", "lantern-vault", "spire-jump",
        "jet-packyard", "clash-match", "byte-maze",
        "canyon-wing", "star-ridge", "pokey-drop",
        "sid-runner", "reef-patrol", "breadbin-maze",
        "tape-sprint", "harbour-dash", "green-phosphor",
    };

    /// <summary>Interactive fiction &amp; text adventure archive (Lantern Hollow, Brass Postbox, Abbey of Bells, Orbital Parcel, Glass Bog, Station Signal).</summary>
    public static IReadOnlyList<Handheld> TextAdv { get; } =
    [
        new("lantern-hollow", "Lantern Hollow", "Homage to the pioneering 1976 cave-exploration text adventures: light your lantern, open the sluice, recover the barometer.", "textadv"),
        new("brass-postbox", "Brass Postbox", "Homage to the golden Cambridge Z-machine era: open the postbox, unlock the trapdoor, gather three seals.", "textadv"),
        new("abbey-bells", "Abbey of Bells", "Homage to 1982 detective interactive fiction: question witnesses, inspect the ledger, ring the silent bell.", "textadv"),
        new("orbital-parcel", "Orbital Parcel", "Homage to witty 1984 cosmic comedy text adventures: grab a towel, find tea, stamp the chute.", "textadv"),
        new("glass-bog", "Glass Bog", "Homage to atmospheric 1982–84 British illustrated text adventures across moor, cairn, and ferry.", "textadv"),
        new("station-signal", "Station Signal", "Homage to moody 1985–87 noir thriller interactive fiction: restore the fogbound harbour rail signal.", "textadv"),
    ];

    /// <summary>All electronic games across all 27 standalone shelves.</summary>
    public static IReadOnlyList<Handheld> Every { get; } =
        [.. All, .. Tabletops, .. Vectrex, .. Electromech, .. Logic, .. Parlour, .. Paper, .. Synth, .. Classics, .. Sports, .. Puzzles, .. Micro, .. Reflex, .. Cipher, .. Science, .. Carnival, .. Nav, .. Terminal, .. Studio, .. Atlas, .. Theory, .. Clocks, .. Craft, .. Scripts, .. Sky, .. Micro8, .. TextAdv];
}
