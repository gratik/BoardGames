// Encyclopedia of Games & Play — 10 scholarly, cited genre monographs with SVG diagrams,
// verified chronological milestones, real playable links, and live screenshot galleries (B-581..B-590).

export const GENRES = [
    {
        id: 'ancient-board',
        title: 'Ancient & Classical Board Games',
        span: 'c. 3100 BCE – 1500 CE',
        region: 'Egypt · Mesopotamia · India · China · Africa · Northern Europe',
        lead: 'Long before electricity, carved stone, ivory, and timber boards codified astronomy, warfare, chance, and law across five continents.',
        paragraphs: [
            'The oldest surviving game equipment comes from Predynastic Egypt and southern Mesopotamia: painted senet boards buried with pharaohs around 3100 BCE and the inlaid shell-and-lapis Royal Game of Ur excavated from the Royal Cemetery of Ur (c. 2600 BCE). Rather than idle pastimes, race games doubled as cosmological maps of fate and the afterlife.',
            'Across Asia and Europe, pure-information strategy evolved independently: Go (Weiqi) arose in China over 2,500 years ago around territory encirclement, while Indian Chaturanga (c. 6th century CE) introduced differentiated cavalry, elephants, and infantry that spread west as Persian Shatranj, European Chess, Japanese Shogi, and Korean Janggi.',
        ],
        lore: 'In 2007, British Museum curator Irving Finkel deciphered a Babylonian cuneiform tablet (c. 177 BCE) inscribed by scribe Itti-Marduk-balāṭu—preserving the oldest known complete rulebook for the Royal Game of Ur!',
        diagramCaption: 'Lineage of major classical board-game families across continents.',
        diagramSvg: `<svg viewBox="0 0 680 175" xmlns="http://www.w3.org/2000/svg">
            <g fill="none" stroke="currentColor" stroke-width="2" opacity="0.65">
                <path d="M135,45 H225 M135,120 H225 M355,45 H445 M355,120 H445"/>
            </g>
            <g font-family="system-ui,sans-serif" font-size="11" font-weight="700" text-anchor="middle">
                <rect x="15" y="25" width="120" height="40" rx="8" fill="#b8421b" opacity="0.2" stroke="#b8421b"/><text x="75" y="42" fill="currentColor">Senet / Ur</text><text x="75" y="57" fill="currentColor" opacity="0.7" font-size="9">3100–2600 BCE</text>
                <rect x="225" y="25" width="130" height="40" rx="8" fill="#b8421b" opacity="0.2" stroke="#b8421b"/><text x="290" y="42" fill="currentColor">Tables / Nard</text><text x="290" y="57" fill="currentColor" opacity="0.7" font-size="9">c. 500 CE</text>
                <rect x="445" y="25" width="130" height="40" rx="8" fill="#b8421b" opacity="0.2" stroke="#b8421b"/><text x="510" y="42" fill="currentColor">Backgammon</text><text x="510" y="57" fill="currentColor" opacity="0.7" font-size="9">1645 CE</text>
                <rect x="15" y="100" width="120" height="40" rx="8" fill="#2563eb" opacity="0.18" stroke="#2563eb"/><text x="75" y="117" fill="currentColor">Chaturanga</text><text x="75" y="132" fill="currentColor" opacity="0.7" font-size="9">c. 550 CE (India)</text>
                <rect x="225" y="100" width="130" height="40" rx="8" fill="#2563eb" opacity="0.18" stroke="#2563eb"/><text x="290" y="117" fill="currentColor">Shatranj</text><text x="290" y="132" fill="currentColor" opacity="0.7" font-size="9">Persia · 600–900</text>
                <rect x="445" y="100" width="180" height="40" rx="8" fill="#2563eb" opacity="0.18" stroke="#2563eb"/><text x="535" y="117" fill="currentColor">Chess · Shogi · Xiangqi</text><text x="535" y="132" fill="currentColor" opacity="0.7" font-size="9">Regional Masters</text>
            </g>
        </svg>`,
        timeline: [
            { year: '3100 BCE', text: 'Earliest Senet boards placed in Egyptian First Dynasty tombs.' },
            { year: '2600 BCE', text: 'Inlaid Royal Game of Ur crafted in Sumerian Mesopotamia.' },
            { year: '548 BCE', text: 'Earliest surviving literary reference to Go (Weiqi) in the Zuo Zhuan.' },
            { year: '177 BCE', text: 'Babylonian tablet records complete rules for the Game of Twenty Squares.' },
            { year: 'c. 600 CE', text: 'Chaturanga spreads across Persia and Central Asia as Shatranj.' },
            { year: '1475 CE', text: 'Modern powerful Queen and Bishop rules crystallize in Valencia, Spain.' },
        ],
        games: [
            { name: 'Chess', meta: 'Strategy · 3D PBR', href: '/?game=Chess', img: '/images/previews/Chess.webp' },
            { name: 'Royal Game of Ur', meta: '2600 BCE Race', href: '/?game=Ur', img: '/images/previews/Ur.webp' },
            { name: 'Senet', meta: '3100 BCE Egypt', href: '/?game=Senet', img: '/images/previews/Senet.webp' },
            { name: 'Brandubh', meta: 'Irish Tafl Classic', href: '/?arcade=brandubh', img: '/images/previews/handhelds/brandubh.webp' },
            { name: 'Congkak', meta: 'Mancala Relay', href: '/?arcade=congkak', img: '/images/previews/handhelds/congkak.webp' },
        ],
        sources: [
            'Murray, H. J. R. (1913). <strong>A History of Chess</strong>. Oxford University Press.',
            'Murray, H. J. R. (1952). <strong>A History of Board-Games Other Than Chess</strong>. Clarendon Press.',
            'Bell, R. C. (1960). <strong>Board and Table Games from Many Civilizations</strong>. Oxford University Press.',
            'Finkel, I. L. (2007). "On the Rules for the Royal Game of Ur." In <strong>Ancient Board Games in Perspective</strong>. British Museum Press.',
        ],
    },
    {
        id: 'cards-and-trick',
        title: 'Playing Cards & Trick-Taking',
        span: 'c. 900 CE – Present',
        region: 'China · Mamluk Egypt · Italy · Spain · France · Britain',
        lead: 'Paper printing turned small portable decks into humanity’s most adaptable game engine—birthing trick-taking, rummy, patience, and casino math.',
        paragraphs: [
            'Woodblock-printed "leaf games" circulated in Tang-dynasty China before travelling along Silk Road trade routes to Mamluk Egypt, where four suits—Cups, Coins, Swords, and Polo Sticks—emerged by the fourteenth century. Entering Italy and Spain around 1370, those suits evolved into Italian/Spanish pips, German Bells/Hearts/Leaves/Acorns, and eventually the cheap stencil-friendly French Spades, Hearts, Diamonds, and Clubs.',
            'By the seventeenth century, regional parlours invented rich trump hierarchies (Ombre, Quadrille, Briscola, Tarok, Skat) and partnership bidding (Whist, Contract Bridge, Spades), while lone players devised tableau Patience/Solitaire layouts during the nineteenth century.',
        ],
        lore: 'Early French cardmakers flattened suits into simple single-colour silhouettes (♠ ♥ ♦ ♣) around 1480 purely to slash woodblock engraving and hand-stencilling costs.',
        diagramCaption: 'Evolution of the four playing-card suit systems from Mamluk Egypt to modern decks.',
        diagramSvg: `<svg viewBox="0 0 680 120" xmlns="http://www.w3.org/2000/svg">
            <g fill="none" stroke="currentColor" stroke-width="2" opacity="0.65"><path d="M165,60 H210 M375,60 H420 M525,60 H555"/></g>
            <g font-family="system-ui,sans-serif" font-size="11" font-weight="700" text-anchor="middle">
                <rect x="15" y="25" width="150" height="70" rx="10" fill="#b8421b" opacity="0.16" stroke="#b8421b"/><text x="90" y="52" fill="currentColor">Mamluk Deck</text><text x="90" y="70" fill="currentColor" opacity="0.72" font-size="9">Cups · Coins · Swords · Polo</text>
                <rect x="210" y="25" width="165" height="70" rx="10" fill="#d97706" opacity="0.16" stroke="#d97706"/><text x="292" y="52" fill="currentColor">Latin Suits (c.1370)</text><text x="292" y="70" fill="currentColor" opacity="0.72" font-size="9">Italy &amp; Spain · Batons replace Polo</text>
                <rect x="420" y="25" width="105" height="70" rx="10" fill="#2563eb" opacity="0.16" stroke="#2563eb"/><text x="472" y="52" fill="currentColor">German</text><text x="472" y="70" fill="currentColor" opacity="0.72" font-size="9">Bells · Acorns</text>
                <rect x="555" y="25" width="110" height="70" rx="10" fill="#16a34a" opacity="0.16" stroke="#16a34a"/><text x="610" y="52" fill="currentColor">French (1480)</text><text x="610" y="70" fill="currentColor" opacity="0.72" font-size="11">♠ ♥ ♦ ♣</text>
            </g>
        </svg>`,
        timeline: [
            { year: 'c. 900 CE', text: 'Earliest woodblock paper playing cards recorded in Tang-dynasty China.' },
            { year: 'c. 1370', text: 'Four-suited Mamluk decks appear in Italian civic bans and chronicles.' },
            { year: 'c. 1480', text: 'French stencil suits (Spades, Hearts, Diamonds, Clubs) standardize printing.' },
            { year: 'c. 1630', text: 'Sir John Suckling invents Cribbage with its wooden pegging track.' },
            { year: '1742', text: 'Edmond Hoyle publishes his landmark Whist treatise in London.' },
            { year: '1925', text: 'Harold Stirling Vanderbilt codifies Contract Bridge scoring.' },
        ],
        games: [
            { name: 'Cribbage', meta: 'c. 1630 · Peg Board', href: '/?game=Cribbage', img: '/images/previews/Cribbage.webp' },
            { name: 'Briscola', meta: 'Italian Trick-Taking', href: '/?game=Briscola', img: '/images/previews/Briscola.webp' },
            { name: 'Skat', meta: 'German 3-Player', href: '/?game=Skat', img: '/images/previews/Skat.webp' },
            { name: 'Spades', meta: 'Partnership Tricks', href: '/?game=Spades', img: '/images/previews/Spades.webp' },
        ],
        sources: [
            'Parlett, D. (1990). <strong>The Oxford Guide to Card Games</strong>. Oxford University Press.',
            'Dummett, M. (1980). <strong>The Game of Tarot</strong>. Duckworth.',
            'Hoyle, E. (1742). <strong>A Short Treatise on the Game of Whist</strong>. London.',
        ],
    },
    {
        id: 'parlour-dexterity',
        title: 'Parlour, Pub & Dexterity Tables',
        span: 'c. 1600 – 1950',
        region: 'England · Canada · South Asia · France · Scandinavia',
        lead: 'Precision woodworking, waxed maple alleys, slate beds, and flicked brass discs turned tabletops into physical arenas of touch and spin.',
        paragraphs: [
            'Long before joysticks, pub and parlour games tested muscle memory directly across polished wood and slate. British tavern regulars slid smooth worn coins into scored beds of Shove Ha’penny by the seventeenth century; French salon players adapted billiard tables into nail-studded Bagatelle by the 1770s.',
            'In 1876 Ontario cabinetmaker Eckhardt Wettlaufer built the earliest dated octagonal Crokinole board, while South Asian Carrom adapted striking discs across talc-dusted plywood courts. Today every one of these tactile tables runs in full interactive 3D Babylon.js WebGL on our Parlour shelf.',
        ],
        lore: 'Early Shove Ha’penny players hammered out the raised ridges of real British halfpenny coins until they slid like glass across chalked slate beds.',
        diagramCaption: 'Shared anatomy of precision tabletop dexterity courts.',
        diagramSvg: `<svg viewBox="0 0 680 140" xmlns="http://www.w3.org/2000/svg">
            <circle cx="140" cy="70" r="54" fill="#d97706" opacity="0.16" stroke="#d97706" stroke-width="2"/>
            <circle cx="140" cy="70" r="26" fill="none" stroke="#d97706" stroke-width="1.5" stroke-dasharray="4 3"/>
            <circle cx="140" cy="70" r="6" fill="#d97706"/>
            <text x="140" y="135" font-family="system-ui" font-size="10" font-weight="700" text-anchor="middle" fill="currentColor">Crokinole (1876 · 20-Hole)</text>
            <rect x="260" y="28" width="160" height="84" rx="6" fill="#334155" opacity="0.2" stroke="currentColor" stroke-width="2"/>
            <line x1="260" y1="52" x2="420" y2="52" stroke="currentColor" stroke-width="1.5"/>
            <line x1="260" y1="76" x2="420" y2="76" stroke="currentColor" stroke-width="1.5"/>
            <line x1="260" y1="100" x2="420" y2="100" stroke="currentColor" stroke-width="1.5"/>
            <text x="340" y="135" font-family="system-ui" font-size="10" font-weight="700" text-anchor="middle" fill="currentColor">Shove Ha’penny (Slate Beds)</text>
            <rect x="485" y="42" width="175" height="56" rx="6" fill="#b8421b" opacity="0.16" stroke="#b8421b" stroke-width="2"/>
            <line x1="600" y1="42" x2="600" y2="98" stroke="#b8421b" stroke-width="1.5"/>
            <line x1="628" y1="42" x2="628" y2="98" stroke="#b8421b" stroke-width="1.5"/>
            <text x="572" y="135" font-family="system-ui" font-size="10" font-weight="700" text-anchor="middle" fill="currentColor">Shuffleboard (Hanger Zone)</text>
        </svg>`,
        timeline: [
            { year: 'c. 1600s', text: 'Shove Ha’penny recorded in English tavern inventories and literature.' },
            { year: '1777', text: 'Château de Bagatelle hosts the nail-studded table game that inspired pinball.' },
            { year: '1876', text: 'Eckhardt Wettlaufer signs the earliest surviving Crokinole board in Ontario.' },
            { year: '1930s', text: 'Tabletop shuffleboard alleys popularize waxed-maple puck sliding.' },
        ],
        games: [
            { name: 'Crokinole', meta: '3D · 1876 Canada', href: '/?arcade=crokinole', img: '/images/previews/handhelds/crokinole.webp' },
            { name: 'Shove Ha’penny', meta: '3D · Pub Slate', href: '/?arcade=shove-hapenny', img: '/images/previews/handhelds/shove-hapenny.webp' },
            { name: 'Tabletop Shuffleboard', meta: '3D · Maple Alley', href: '/?arcade=table-shuffleboard', img: '/images/previews/handhelds/table-shuffleboard.webp' },
            { name: 'Kubb Table', meta: '3D · Birch Batons', href: '/?arcade=kubb-table', img: '/images/previews/handhelds/kubb-table.webp' },
        ],
        sources: [
            'Masters, J. (2004). <strong>The Online Guide to Traditional Games</strong> — Shove Ha’penny &amp; Bagatelle archives.',
            'Bell, R. C. (1960). <strong>Board and Table Games from Many Civilizations</strong>. Oxford University Press.',
            'Crokinole Museum / Waterloo Region Museum historical board catalog (1876 Wettlaufer board).',
        ],
    },
    {
        id: 'electromechanical',
        title: 'Electromechanical & Coin-Op Arcades',
        span: '1931 – 1978',
        region: 'Chicago · Japan · Seaside Piers (UK)',
        lead: 'Before microprocessors, brass relays, solenoid flippers, score reels, and chime bars delivered physical arcade magic you could feel through the cabinet glass.',
        paragraphs: [
            'During the Great Depression, coin-operated countertop bagatelles exploded across Chicago (Ballyhoo, 1931). Electrified bumpers arrived in 1933, and Gottlieb’s 1947 Humpty Dumpty introduced player-controlled electromechanical flippers—transforming games of luck into fast kinetic skill machines.',
            'Alongside pinball grew a whole arcade ecosystem: Skee-Ball alleys (1909), Nagoya spring-fired Pachinko parlours, seaside penny pushers with cascading two-tier beds, and glass-walled claw cranes driven by twin gantry rails. All 10 cabinets on our Electromech shelf render in full rotatable 3D WebGL.',
        ],
        lore: 'Classic electromechanical pinball machines literally rang tuned xylophone chime bars mounted inside the wooden cabinet bottom whenever a steel ball struck a bumper!',
        diagramCaption: 'Signal flow inside a classic 1960s electromechanical coin-op cabinet.',
        diagramSvg: `<svg viewBox="0 0 680 120" xmlns="http://www.w3.org/2000/svg">
            <g fill="none" stroke="currentColor" stroke-width="2" opacity="0.7"><path d="M140,60 H185 M315,60 H360 M495,60 H540"/></g>
            <g font-family="system-ui" font-size="11" font-weight="700" text-anchor="middle">
                <rect x="15" y="30" width="125" height="60" rx="8" fill="#d97706" opacity="0.2" stroke="#d97706"/><text x="77" y="57" fill="currentColor">Leaf Switch</text><text x="77" y="73" fill="currentColor" opacity="0.72" font-size="9">Bumper / Target</text>
                <rect x="185" y="30" width="130" height="60" rx="8" fill="#b8421b" opacity="0.2" stroke="#b8421b"/><text x="250" y="57" fill="currentColor">Relay Matrix</text><text x="250" y="73" fill="currentColor" opacity="0.72" font-size="9">24V AC Logic</text>
                <rect x="360" y="30" width="135" height="60" rx="8" fill="#2563eb" opacity="0.2" stroke="#2563eb"/><text x="427" y="57" fill="currentColor">Solenoid Coil</text><text x="427" y="73" fill="currentColor" opacity="0.72" font-size="9">Kicks Ball / Reel</text>
                <rect x="540" y="30" width="125" height="60" rx="8" fill="#16a34a" opacity="0.2" stroke="#16a34a"/><text x="602" y="57" fill="currentColor">Chime &amp; Reel</text><text x="602" y="73" fill="currentColor" opacity="0.72" font-size="9">Score + Brass Bell</text>
            </g>
        </svg>`,
        timeline: [
            { year: '1909', text: 'Joseph Fourestier Simpson patents the Skee-Ball rolling alley.' },
            { year: '1931', text: 'Countertop Ballyhoo triggers Chicago’s coin-op pinball boom.' },
            { year: '1947', text: 'Gottlieb adds electromechanical player flippers to Humpty Dumpty.' },
            { year: '1960s', text: 'Multi-tier coin pushers and electric gantry cranes fill seaside piers.' },
            { year: '1970s', text: 'Solid-state ROM boards gradually retire relay matrices.' },
        ],
        games: [
            { name: 'Claw Crane', meta: '3D · Glass Gantry', href: '/?arcade=claw-crane', img: '/images/previews/handhelds/claw-crane.webp' },
            { name: 'Penny Pusher', meta: '3D · Two-Tier Bed', href: '/?arcade=penny-pusher', img: '/images/previews/handhelds/penny-pusher.webp' },
            { name: 'Skee-Roll', meta: '3D · Curved Alley', href: '/?arcade=skee-roll', img: '/images/previews/handhelds/skee-roll.webp' },
            { name: 'Bumper Table', meta: '3D · Flipper Chimes', href: '/?arcade=bumper-table', img: '/images/previews/handhelds/bumper-table.webp' },
        ],
        sources: [
            'DeMaria, R. &amp; Wilson, J. L. (2002). <strong>High Score!: The Illustrated History of Electronic Games</strong>. McGraw-Hill.',
            'Flower, G. &amp; Kurtz, B. (1988). <strong>Pinball: The Lure of the Silver Ball</strong>. Chartwell Books.',
            'Kent, S. L. (2001). <strong>The Ultimate History of Video Games</strong>. Three Rivers Press.',
        ],
    },
    {
        id: 'lcd-handhelds',
        title: 'Pocket LCD & VFD Tabletop Electronics',
        span: '1976 – 1991',
        region: 'Japan · USA · Worldwide',
        lead: 'Fixed-segment liquid crystal screens and glowing vacuum fluorescent tubes brought personal arcades into coat pockets and kitchen tables.',
        paragraphs: [
            'Gunpei Yokoi famously observed a bored commuter tapping his pocket LCD calculator on the Shinkansen—inspiring Nintendo’s Game & Watch series (1980–1991). Because fixed-segment LCD masks only had to switch pre-drawn black silhouettes on and off, a tiny silver-oxide watch battery powered a pocket game for months while doubling as a desk clock.',
            'Simultaneously, miniature tabletop arcade cabinets used bright multi-coloured Vacuum Fluorescent Displays (VFDs)—glowing cyan, amber, and magenta phosphor segments inside miniature smoked-acrylic hoods—giving bedroom tables genuine glowing arcade energy years before backlit colour handhelds.',
        ],
        lore: 'Every single one of our 43 LCD handhelds and 21 VFD tabletops includes a rotatable 3D Babylon.js shell viewer (<code>🧊 3D Shell</code>) mirroring live game preview artwork inside its console faceplate.',
        diagramCaption: 'LCD reflective sandwich vs self-luminous VFD tube construction.',
        diagramSvg: `<svg viewBox="0 0 680 140" xmlns="http://www.w3.org/2000/svg">
            <g font-family="system-ui" font-size="10" font-weight="700">
                <rect x="30" y="22" width="260" height="16" rx="3" fill="#64748b" opacity="0.35"/><text x="160" y="34" text-anchor="middle" fill="currentColor">Front Polarizer + Printed Backdrop</text>
                <rect x="30" y="46" width="260" height="18" rx="3" fill="#22c55e" opacity="0.25" stroke="#22c55e"/><text x="160" y="59" text-anchor="middle" fill="currentColor">Liquid Crystal Fixed Segments</text>
                <rect x="30" y="72" width="260" height="16" rx="3" fill="#94a3b8" opacity="0.4"/><text x="160" y="84" text-anchor="middle" fill="currentColor">Silver Reflector (Zero Backlight!)</text>
                <text x="160" y="114" text-anchor="middle" font-size="11" fill="currentColor">LCD Handheld (1980 · Months per cell)</text>
                <rect x="380" y="22" width="260" height="16" rx="3" fill="#0ea5e9" opacity="0.25" stroke="#0ea5e9"/><text x="510" y="34" text-anchor="middle" fill="currentColor">Smoked Acrylic Glare Hood</text>
                <rect x="380" y="46" width="260" height="18" rx="3" fill="#38bdf8" opacity="0.35" stroke="#38bdf8"/><text x="510" y="59" text-anchor="middle" fill="currentColor">Glowing Phosphor Anode Glass Tube</text>
                <rect x="380" y="72" width="260" height="16" rx="3" fill="#f59e0b" opacity="0.3"/><text x="510" y="84" text-anchor="middle" fill="currentColor">Heated Cathode Filament</text>
                <text x="510" y="114" text-anchor="middle" font-size="11" fill="currentColor">VFD Tabletop (1978–83 · Self-Lit Glow)</text>
            </g>
        </svg>`,
        timeline: [
            { year: '1976', text: 'Mattel Auto Race pioneers dedicated LED handheld electronics.' },
            { year: '1978–80', text: 'VFD tabletop mini-arcades arrive with glowing multi-colour tubes.' },
            { year: '1980', text: 'Nintendo debuts Game & Watch (Ball), introducing affordable LCD gaming.' },
            { year: '1982', text: 'Dual-screen clamshell multiscreens introduce the cross D-pad.' },
        ],
        games: [
            { name: 'Flying Lessons', meta: 'LCD · 3D Shell', href: '/?arcade=flying-lessons', img: '/images/previews/handhelds/flying-lessons.webp' },
            { name: 'Lantern Deep', meta: 'VFD · 3D Shell', href: '/?arcade=lantern-deep', img: '/images/previews/handhelds/lantern-deep.webp' },
            { name: 'Frost Watch', meta: 'VFD · 3D Shell', href: '/?arcade=frost-watch', img: '/images/previews/handhelds/frost-watch.webp' },
            { name: 'Pie Noon', meta: 'LCD · 2P Duel', href: '/?arcade=pie-noon', img: '/images/previews/handhelds/pie-noon.webp' },
        ],
        sources: [
            'Gorges, F. (2010). <strong>The History of Nintendo: 1980–1991 Game &amp; Watch</strong>. Pix’n Love Publishing.',
            'DeMaria, R. &amp; Wilson, J. L. (2002). <strong>High Score!</strong> McGraw-Hill.',
        ],
    },
    {
        id: 'vector-crt',
        title: 'Vector CRT Consoles & Phosphor Graphics',
        span: '1979 – 1984',
        region: 'USA · Worldwide Arcades & Homes',
        lead: 'Instead of scanning rows of blocky pixels, analog vector monitors steered an electron beam point-to-point—drawing razor-sharp glowing geometry.',
        paragraphs: [
            'Vector arcade cabinets such as Asteroids (1979) and Tempest (1981) produced razor-crisp glowing lines free of stair-step aliasing by steering electromagnetic deflection coils directly along (x, y) coordinates. In 1982, General Consumer Electronics (GCE) brought that exact technology into living rooms with the self-contained vertical <strong>Vectrex</strong> cabinet.',
            'Because the Vectrex tube was monochrome white phosphor, every cartridge shipped with a translucent tinted plastic screen overlay sliding directly over the curved bezel—turning pure white vector beams into green, amber, cyan, and crimson worlds.',
        ],
        lore: 'All 28 vector titles on our Vectrex shelf feature a rotatable 3D GCE Vectrex console model (<code>🧊 3D Shell</code>) complete with gold header pinstripe, glowing red power LED, and docked 4-button controller pod!',
        diagramCaption: 'Raster scanline grid vs direct point-to-point vector beam deflection.',
        diagramSvg: `<svg viewBox="0 0 680 140" xmlns="http://www.w3.org/2000/svg">
            <rect x="65" y="18" width="190" height="90" rx="8" fill="none" stroke="currentColor" stroke-width="2" opacity="0.5"/>
            <path d="M80,32 H240 M80,46 H240 M80,60 H240 M80,74 H240 M80,88 H240" stroke="currentColor" stroke-width="1.5" stroke-dasharray="4 3" opacity="0.55"/>
            <text x="160" y="128" font-family="system-ui" font-size="11" font-weight="700" text-anchor="middle" fill="currentColor">Raster Scan (fixed pixel rows)</text>
            <rect x="425" y="18" width="190" height="90" rx="8" fill="none" stroke="#22c55e" stroke-width="2"/>
            <polygon points="520,30 568,88 520,76 472,88" fill="none" stroke="#22c55e" stroke-width="2.5"/>
            <text x="520" y="128" font-family="system-ui" font-size="11" font-weight="700" text-anchor="middle" fill="currentColor">Vector Beam (direct X/Y glow)</text>
        </svg>`,
        timeline: [
            { year: '1979', text: 'Vector monitors dominate arcades with crisp rotating wireframe ships.' },
            { year: '1982', text: 'GCE launches the Vectrex home console with built-in vertical 9″ vector CRT.' },
            { year: '1983', text: 'Milton Bradley acquires GCE and brings tinted overlays worldwide.' },
            { year: '1984', text: 'Rising cheap DRAM prices let raster graphics overtake vector hardware.' },
        ],
        games: [
            { name: 'Star Sapper', meta: 'Vectrex · 3D Shell', href: '/?arcade=star-sapper', img: '/images/previews/handhelds/star-sapper.webp' },
            { name: 'Apex Vector', meta: 'Vectrex · 3D Shell', href: '/?arcade=apex-vector', img: '/images/previews/handhelds/apex-vector.webp' },
            { name: 'High Noon Lane', meta: 'Vectrex · 2P Duel', href: '/?arcade=high-noon-lane', img: '/images/previews/handhelds/high-noon-lane.webp' },
            { name: 'Trench Hawk', meta: 'Vectrex · 3D Shell', href: '/?arcade=trench-hawk', img: '/images/previews/handhelds/trench-hawk.webp' },
        ],
        sources: [
            'Kent, S. L. (2001). <strong>The Ultimate History of Video Games</strong>. Three Rivers Press.',
            'Computer History Museum — Vectrex Vector Display Hardware Archive (1982).',
        ],
    },
    {
        id: 'micro-8bit',
        title: 'The 8-Bit Home Computer Revolution',
        span: '1977 – 1990',
        region: 'UK · USA · Europe · Japan',
        lead: 'Affordable 32 KB–64 KB keyboards plugged straight into family TVs taught millions how to code, compose chiptune music, and build bedroom studios.',
        paragraphs: [
            'From Cambridge’s BBC Micro (1981) and rubber-keyed ZX Spectrum (1982) to America’s powerhouse Atari 800XL (1983) and best-selling Commodore 64 (1982), plus the striking crimson Oric Atmos and cassette-integrated Amstrad CPC 464 (1984), every machine carried its own unmistakable hardware personality—colour clashes, warm analog SID filters, Mode 7 teletext, POKEY arpeggios, and four-colour Mode 1 sharpness.',
        ],
        lore: 'Explore every single one of those six machines as a <strong>rotatable 3D Babylon.js PBR hardware model</strong> with verified technical specs and original open-source games inside <a href="/micro8/" style="color:var(--en-accent);font-weight:700;">/micro8/</a>!',
        table: {
            headers: ['System', 'Year', 'CPU', 'RAM', 'Audio Chip'],
            rows: [
                ['BBC Micro Model B', '1981', '6502A @ 2.0 MHz', '32 KB', 'TI SN76489'],
                ['ZX Spectrum 48K', '1982', 'Z80A @ 3.5 MHz', '48 KB', '1-bit beeper'],
                ['Commodore 64', '1982', '6510 @ 1.02 MHz', '64 KB', 'MOS 6581 SID'],
                ['Atari 800XL', '1983', '6502C @ 1.79 MHz', '64 KB', 'POKEY (4 ch)'],
                ['Oric Atmos', '1984', '6502A @ 1.0 MHz', '48 KB', 'GI AY-3-8912'],
                ['Amstrad CPC 464', '1984', 'Z80A @ 4.0 MHz', '64 KB', 'GI AY-3-8912'],
            ],
        },
        diagramCaption: 'Visit /micro8/ to rotate every real hardware chassis in full 3D WebGL.',
        diagramSvg: `<svg viewBox="0 0 680 95" xmlns="http://www.w3.org/2000/svg">
            <g font-family="ui-monospace,monospace" font-size="11" font-weight="700" text-anchor="middle">
                <rect x="10" y="20" width="102" height="55" rx="8" fill="#dc2626" opacity="0.2" stroke="#dc2626"/><text x="61" y="45" fill="currentColor">BBC Micro</text><text x="61" y="61" fill="currentColor" opacity="0.7" font-size="9">1981 · UK</text>
                <rect x="122" y="20" width="102" height="55" rx="8" fill="#06b6d4" opacity="0.2" stroke="#06b6d4"/><text x="173" y="45" fill="currentColor">Spectrum</text><text x="173" y="61" fill="currentColor" opacity="0.7" font-size="9">1982 · UK</text>
                <rect x="234" y="20" width="102" height="55" rx="8" fill="#6366f1" opacity="0.2" stroke="#6366f1"/><text x="285" y="45" fill="currentColor">C64</text><text x="285" y="61" fill="currentColor" opacity="0.7" font-size="9">1982 · USA</text>
                <rect x="346" y="20" width="102" height="55" rx="8" fill="#d97706" opacity="0.2" stroke="#d97706"/><text x="397" y="45" fill="currentColor">800XL</text><text x="397" y="61" fill="currentColor" opacity="0.7" font-size="9">1983 · USA</text>
                <rect x="458" y="20" width="102" height="55" rx="8" fill="#e11d48" opacity="0.2" stroke="#e11d48"/><text x="509" y="45" fill="currentColor">Oric Atmos</text><text x="509" y="61" fill="currentColor" opacity="0.7" font-size="9">1984 · UK</text>
                <rect x="570" y="20" width="100" height="55" rx="8" fill="#22c55e" opacity="0.2" stroke="#22c55e"/><text x="620" y="45" fill="currentColor">CPC 464</text><text x="620" y="61" fill="currentColor" opacity="0.7" font-size="9">1984 · UK</text>
            </g>
        </svg>`,
        timeline: [
            { year: '1981', text: 'BBC Micro Model B launches for the BBC Computer Literacy Project.' },
            { year: '1982', text: 'ZX Spectrum 48K and Commodore 64 ignite home gaming & coding worldwide.' },
            { year: '1983', text: 'Atari 800XL unifies 64 KB RAM, ANTIC/GTIA, and POKEY in one wedge.' },
            { year: '1984', text: 'Oric Atmos and Amstrad CPC 464 launch with AY-3-8912 audio chips.' },
        ],
        games: [
            { name: 'Star Courier', meta: '3D BBC Micro', href: '/?arcade=star-courier', img: '/images/previews/handhelds/star-courier.webp' },
            { name: 'Lamp Runner', meta: '3D ZX Spectrum', href: '/?arcade=lamp-runner', img: '/images/previews/handhelds/lamp-runner.webp' },
            { name: 'Sky Bastion', meta: '3D Commodore 64', href: '/?arcade=sky-bastion', img: '/images/previews/handhelds/sky-bastion.webp' },
            { name: 'Chalk Trail', meta: '3D Amstrad CPC', href: '/?arcade=chalk-trail', img: '/images/previews/handhelds/chalk-trail.webp' },
        ],
        sources: [
            'Gazzard, A. (2016). <strong>Now the Chips Are Down: The BBC Micro</strong>. MIT Press.',
            'Bagnall, B. (2005). <strong>On the Edge: The Spectacular Rise and Fall of Commodore</strong>. Variant Press.',
            'Stanton, R. (2015). <strong>A Brief History of Video Games</strong>. Robinson.',
        ],
    },
    {
        id: 'text-adventures',
        title: 'Interactive Fiction & Text Parsers',
        span: '1976 – 1987',
        region: 'Mainframes (MIT / BBN) → Global Home Computers',
        lead: 'Pure prose, wit, and clever verb-noun parsers turned 80-column phosphor terminals into the richest imaginary worlds early computers could hold.',
        paragraphs: [
            'Starting with Will Crowther and Don Woods’s 1976–77 PDP-10 cave exploration, interactive fiction flourished because words took almost no memory compared to bitmap graphics. By designing the portable Z-machine virtual computer, late-1970s Cambridge teams shipped literary novels across Apple II, C64, Atari 800XL, BBC Micro, ZX Spectrum, Amstrad CPC, and MS-DOS from one single story file.',
            'Across a remarkable decade, the genre blossomed into detective mysteries with witnesses, razor-sharp sci-fi satire, British illustrated cassette adventures, and moody late-night noir thrillers—each honoured as an original winnable homage in <a href="/textadv/" style="color:var(--en-accent);font-weight:700;">/textadv/</a>.',
        ],
        lore: 'The Z-machine invented in 1979 pioneered "write once, run everywhere" bytecode—sixteen years before the Java Virtual Machine brought the exact same pattern to the web!',
        diagramCaption: 'How a classic interactive fiction verb-noun parser turn resolves.',
        diagramSvg: `<svg viewBox="0 0 680 100" xmlns="http://www.w3.org/2000/svg">
            <g fill="none" stroke="currentColor" stroke-width="2" opacity="0.7"><path d="M145,50 H185 M315,50 H355 M490,50 H530"/></g>
            <g font-family="ui-monospace,monospace" font-size="10.5" font-weight="700" text-anchor="middle">
                <rect x="15" y="24" width="130" height="52" rx="8" fill="#22c55e" opacity="0.18" stroke="#22c55e"/><text x="80" y="47" fill="currentColor">&gt; LIGHT LANTERN</text><text x="80" y="63" fill="currentColor" opacity="0.7" font-size="9">Player Input</text>
                <rect x="185" y="24" width="130" height="52" rx="8" fill="#2563eb" opacity="0.18" stroke="#2563eb"/><text x="250" y="47" fill="currentColor">Tokenize + Alias</text><text x="250" y="63" fill="currentColor" opacity="0.7" font-size="9">verb="light" obj="lamp"</text>
                <rect x="355" y="24" width="135" height="52" rx="8" fill="#d97706" opacity="0.18" stroke="#d97706"/><text x="422" y="47" fill="currentColor">World State Rule</text><text x="422" y="63" fill="currentColor" opacity="0.7" font-size="9">flags.add('lit')</text>
                <rect x="530" y="24" width="135" height="52" rx="8" fill="#b8421b" opacity="0.18" stroke="#b8421b"/><text x="597" y="47" fill="currentColor">Room Prose + Map</text><text x="597" y="63" fill="currentColor" opacity="0.7" font-size="9">Score + Auto-Map</text>
            </g>
        </svg>`,
        timeline: [
            { year: '1976', text: 'First PDP-10 cave-crawl text adventure circulates across ARPANET.' },
            { year: '1979', text: 'Portable Z-machine virtual machine enables multi-platform commercial releases.' },
            { year: '1982', text: 'Detective mystery & British illustrated cassette adventures thrive.' },
            { year: '1984', text: 'Sci-fi comedy interactive fiction becomes a mainstream bestseller.' },
        ],
        games: [
            { name: 'Lantern Hollow', meta: '1976 Cave Homage', href: '/?arcade=lantern-hollow', img: '/images/previews/handhelds/lantern-hollow.webp' },
            { name: 'Brass Postbox', meta: 'Z-Machine Homage', href: '/?arcade=brass-postbox', img: '/images/previews/handhelds/brass-postbox.webp' },
            { name: 'Orbital Parcel', meta: '1984 Comedy Homage', href: '/?arcade=orbital-parcel', img: '/images/previews/handhelds/orbital-parcel.webp' },
            { name: 'Station Signal', meta: '1986 Noir Homage', href: '/?arcade=station-signal', img: '/images/previews/handhelds/station-signal.webp' },
        ],
        sources: [
            'Montfort, N. (2003). <strong>Twisty Little Passages: An Approach to Interactive Fiction</strong>. MIT Press.',
            'Maher, J. (2012). <strong>The Future Was Here: The Commodore Amiga</strong> &amp; <strong>The Digital Antiquarian</strong> archive.',
        ],
    },
    {
        id: 'scientific-toys',
        title: 'Horology, Astronomy & Scientific Instruments',
        span: '1500 BCE – 1900 CE',
        region: 'Egypt · Greece · Renaissance Europe · Vienna · London',
        lead: 'Sundials, brass orreries, mechanical chronographs, metronomes, and maritime signal flags blurred the line between precision instruments and table-top wonder.',
        paragraphs: [
            'Scientific demonstration toys turned complex physics and timekeeping into hands-on play: Egyptian shadow clocks (c. 1500 BCE), George Graham’s geared 1713 London brass orrery, Johann Mälzel’s 1815 mahogany pyramid metronome, Nicolas Rieussec’s 1821 ink chronograph, and Thomas Bright Wilson’s 1883 tumbling chess clock.',
            'Our Discovery Labs unite these tactile historical instruments inside interactive rotatable 3D Babylon.js plinths alongside audio ear-training and ancient writing decoders.',
        ],
        lore: 'The word <em>orrery</em> comes directly from Charles Boyle, 4th Earl of Orrery, who commissioned London clockmaker George Graham’s famous brass planetarium around 1713.',
        diagramCaption: 'Progression from solar shadow reading to mechanical precision instruments.',
        diagramSvg: `<svg viewBox="0 0 680 100" xmlns="http://www.w3.org/2000/svg">
            <g fill="none" stroke="currentColor" stroke-width="2" opacity="0.65"><path d="M135,50 H175 M305,50 H345 M475,50 H515"/></g>
            <g font-family="system-ui" font-size="10.5" font-weight="700" text-anchor="middle">
                <rect x="15" y="24" width="120" height="52" rx="8" fill="#d97706" opacity="0.2" stroke="#d97706"/><text x="75" y="47" fill="currentColor">Sundial</text><text x="75" y="63" fill="currentColor" opacity="0.7" font-size="9">c. 1500 BCE</text>
                <rect x="175" y="24" width="130" height="52" rx="8" fill="#6366f1" opacity="0.2" stroke="#6366f1"/><text x="240" y="47" fill="currentColor">Brass Orrery</text><text x="240" y="63" fill="currentColor" opacity="0.7" font-size="9">1713 CE</text>
                <rect x="345" y="24" width="130" height="52" rx="8" fill="#b8421b" opacity="0.2" stroke="#b8421b"/><text x="410" y="47" fill="currentColor">Chronograph</text><text x="410" y="63" fill="currentColor" opacity="0.7" font-size="9">1821 CE</text>
                <rect x="515" y="24" width="150" height="52" rx="8" fill="#0ea5e9" opacity="0.2" stroke="#0ea5e9"/><text x="590" y="47" fill="currentColor">Chess Clock</text><text x="590" y="63" fill="currentColor" opacity="0.7" font-size="9">1883 CE</text>
            </g>
        </svg>`,
        timeline: [
            { year: '1500 BCE', text: 'Surviving Egyptian L-shaped shadow clocks track solar hours.' },
            { year: '1687', text: 'Isaac Newton publishes <em>Principia</em>, unifying gravity and planetary orbits.' },
            { year: '1713', text: 'George Graham builds the brass solar system orrery in London.' },
            { year: '1815', text: 'Johann Mälzel patents the spring-wound pyramid metronome.' },
            { year: '1821', text: 'Nicolas Rieussec patents the ink-disc chronograph.' },
        ],
        games: [
            { name: 'Brass Orrery', meta: '3D · 1713', href: '/?arcade=orrery-planets', img: '/images/previews/handhelds/orrery-planets.webp' },
            { name: 'Sundial Shadow', meta: '3D · 1500 BCE', href: '/?arcade=sundial-arc', img: '/images/previews/handhelds/sundial-arc.webp' },
            { name: 'Scale Builder', meta: '3D · 1700 Piano', href: '/?arcade=scale-builder', img: '/images/previews/handhelds/scale-builder.webp' },
            { name: 'Cuneiform Tablet', meta: '3D · 3200 BCE', href: '/?arcade=cuneiform-clay', img: '/images/previews/handhelds/cuneiform-clay.webp' },
        ],
        sources: [
            'Newton, I. (1687). <strong>Philosophiæ Naturalis Principia Mathematica</strong>. Royal Society, London.',
            'Rameau, J.-P. (1722). <strong>Traité de l’harmonie</strong>. Paris.',
            'Science Museum Group Collection — Horology &amp; Orrery Object Archives, London.',
        ],
    },
    {
        id: 'paper-and-logic',
        title: 'Paper, Dissection & Mathematical Puzzles',
        span: '1796 – Present',
        region: 'China · Germany · Japan · USA · Global',
        lead: 'From seven wooden tangram polygons to Victorian mosaics, pentominoes, and grid deductions, pure geometry needs nothing more than curiosity.',
        paragraphs: [
            'Late-eighteenth-century Qing pattern books sparked a global craze for the seven-piece Tangram dissection puzzle. In the 1850s, kindergarten founder Friedrich Froebel turned folded paper symmetry into tactile learning, while American quiltmakers turned two-colour half-square triangles into Pinwheel and Star geometry.',
            'In 1953 mathematician Solomon Golomb named pentominoes (all twelve 5-square shapes), and late-twentieth-century Japanese magazines popularized grid logic puzzles—Sudoku, Hashi bridges, Slitherlink loops, and Nonograms.',
        ],
        lore: 'Every single classic Tangram silhouette uses the exact same area cut from one single square: 2 large triangles, 1 medium triangle, 2 small triangles, 1 square, and 1 parallelogram.',
        diagramCaption: 'Seven-piece Tangram square dissection proportions.',
        diagramSvg: `<svg viewBox="0 0 680 120" xmlns="http://www.w3.org/2000/svg">
            <g transform="translate(290 10)" stroke="currentColor" stroke-width="2">
                <polygon points="0,0 100,0 50,50" fill="#f59e0b" opacity="0.45"/>
                <polygon points="0,0 0,100 50,50" fill="#ef4444" opacity="0.42"/>
                <polygon points="100,0 100,50 75,25" fill="#22c55e" opacity="0.45"/>
                <polygon points="75,25 100,50 75,75 50,50" fill="#3b82f6" opacity="0.45"/>
                <polygon points="50,50 75,75 25,75" fill="#ec4899" opacity="0.45"/>
                <polygon points="25,75 75,75 50,100 0,100" fill="#a855f7" opacity="0.42"/>
                <polygon points="100,50 100,100 50,100" fill="#14b8a6" opacity="0.45"/>
            </g>
        </svg>`,
        timeline: [
            { year: 'c. 1796', text: 'Printed Tangram dissection books sweep China and Europe.' },
            { year: 'c. 1850', text: 'Froebel paper-folding gifts & geometric quilt samplers flourish.' },
            { year: '1953', text: 'Solomon Golomb introduces pentomino packing puzzles at Harvard.' },
            { year: '1984–89', text: 'Japanese magazines popularize Sudoku, Slitherlink & Nonograms.' },
        ],
        games: [
            { name: 'Tangram Silhouette', meta: 'c. 1796 · 7 Tans', href: '/?arcade=tangram-fit', img: '/images/previews/handhelds/tangram-fit.webp' },
            { name: 'Pentomino Tray', meta: '1953 · Golomb', href: '/?arcade=pentomino-pack', img: '/images/previews/handhelds/pentomino-pack.webp' },
            { name: 'Quilt Patch', meta: '1850s Geometry', href: '/?arcade=quilt-block', img: '/images/previews/handhelds/quilt-block.webp' },
            { name: 'Hex Mosaic', meta: 'c. 1890 Tiles', href: '/?arcade=hex-mosaic', img: '/images/previews/handhelds/hex-mosaic.webp' },
        ],
        sources: [
            'Golomb, S. W. (1994). <strong>Polyominoes: Puzzles, Patterns, Problems, and Packings</strong>. Princeton University Press.',
            'Slocum, J. (2003). <strong>The Tangram Book</strong>. Sterling Publishing.',
            'Gardner, M. (1959). <strong>Mathematical Games</strong> columns, <em>Scientific American</em>.',
        ],
    },
];
