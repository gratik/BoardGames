// Brass Postbox — original homage to 1977–1980 Z-machine subterranean treasury adventures (B-575).
import { createTextAdventure } from '../parser.js';

export function createBrassPostbox() {
    return createTextAdventure({
        start: 'lawn',
        intro: 'A quiet timber cottage overlooks a cedar postbox on a dew-bright lawn. Unlock the cellar and gather the three clockwork seals.',
        map: [
            null, { id: 'loft', label: 'Loft' }, null,
            { id: 'cottage', label: 'Cottage' }, { id: 'lawn', label: 'Lawn' }, { id: 'orchard', label: 'Orchard' },
            null, { id: 'cellar', label: 'Cellar' }, null,
        ],
        rooms: {
            lawn: {
                title: 'West Lawn',
                desc: ({ flags }) => flags.has('boxOpen')
                    ? 'The cedar postbox stands open on the grass. Paths lead west into the cottage and east to an orchard.'
                    : 'A freshly painted cedar postbox stands locked beside the gravel path leading west into a cottage and east to an orchard.',
                exits: { west: 'cottage', east: 'orchard' },
            },
            cottage: {
                title: 'Pine Cottage',
                desc: 'Inside sits a stout rug beside a trapdoor descending into a cool cellar, plus narrow timber steps climbing up to a sunlit loft.',
                visitScore: 10,
                exits: { east: 'lawn', up: 'loft', down: { to: 'cellar', check: ({ flags }) => flags.has('boxOpen'), blocked: 'A brass latch holds the trapdoor shut until the cedar postbox key turns it.' } },
            },
            orchard: {
                title: 'Apple Orchard',
                desc: 'Fallen russet apples perfume the grass beneath gnarled boughs.',
                visitScore: 10,
                exits: { west: 'lawn' },
            },
            loft: {
                title: 'Drafting Loft',
                desc: 'Dust motes float across old clockwork blueprints pinned beneath a dormer window.',
                visitScore: 15,
                exits: { down: 'cottage' },
            },
            cellar: {
                title: 'Vault Cellar',
                desc: 'Cool brick arches guard the workbench housing the master display tray.',
                visitScore: 20,
                exits: { up: 'cottage' },
            },
        },
        items: {
            leaflet: { id: 'leaflet', name: 'folded leaflet', aliases: ['note'], at: 'lawn', takeScore: 5, examine: 'Welcome, wanderer! Seek the three brass clockwork seals (Sun, Star, and Gear) and bring them to the Vault Cellar.' },
            sunseal: { id: 'sunseal', name: 'sun seal', aliases: ['sun'], at: 'orchard', takeScore: 20, examine: 'A gleaming embossed brass sun medallion.' },
            starseal: { id: 'starseal', name: 'star seal', aliases: ['star'], at: 'loft', takeScore: 20, examine: 'An eight-pointed astronomer’s clockwork seal.' },
            gearseal: { id: 'gearseal', name: 'gear seal', aliases: ['gear'], at: 'cellar', takeScore: 20, examine: 'A finely milled brass escapement gear seal.' },
        },
        onAction({ verb, noun, addScore }) {
            if (['open', 'unlock', 'use'].includes(verb) && (noun.includes('box') || noun.includes('postbox') || noun.includes('latch'))) {
                addScore(20, 'boxOpen');
                return 'With a crisp click, the cedar postbox opens! A miniature brass spring inside releases the cottage trapdoor latch too.';
            }
            return null;
        },
        quickFor({ roomId, flags }) {
            return roomId === 'lawn' && !flags.has('boxOpen') ? ['open box'] : [];
        },
        hint({ inv, flags }) {
            if (!flags.has('boxOpen')) return 'Open the cedar postbox on the West Lawn (`OPEN BOX`).';
            if (!inv.has('sunseal')) return 'Go east to the Apple Orchard and take the sun seal.';
            if (!inv.has('starseal')) return 'Enter the cottage west, climb up to the loft, and take the star seal.';
            if (!inv.has('gearseal')) return 'Go down into the Vault Cellar and take the gear seal!';
            return 'All three seals gathered!';
        },
        checkWin({ inv, addScore }) {
            if (inv.has('sunseal') && inv.has('starseal') && inv.has('gearseal')) { addScore(100, 'win'); return true; }
            return false;
        },
        winText: '★ VICTORY! All three clockwork seals hum in harmony inside your satchel — the underground treasury salutes you!',
    });
}

export const GAME = {
    id: 'brass-postbox',
    name: 'Brass Postbox',
    eraYear: '1977–1980',
    eraLabel: 'Z-Machine Subterranean Era',
    tagline: 'Homage to the golden Cambridge Z-machine era: open the postbox, unlock the trapdoor, gather three seals.',
    platforms: ['PDP-10', 'Apple II', 'C64', 'Atari 800XL', 'ZX Spectrum', 'IBM PC / DOS'],
    history: 'Between 1977 and 1980, MIT students built the portable Z-machine virtual machine so rich multi-sentence interactive stories could run identically on tiny 48 KB–64 KB home computers—from Apple II and Commodore 64 to ZX Spectrum and IBM PC—spawning the commercial golden age of boxed interactive fiction with tactile "feelies".',
    parserNote: 'Richer prose, multi-object puzzles, score tracking, and cross-platform portability powered by compact bytecode.',
    games: { a: 'Treasury Run', b: 'Treasury Run' },
    how: [
        'Start on the West Lawn and open the locked cedar postbox.',
        'Search the Apple Orchard, Drafting Loft, and Vault Cellar.',
        'Gather all three clockwork seals (Sun, Star, Gear) to complete the story.',
    ],
    controls: 'Type commands or click the quick-command chips below the terminal.',
    about: '100% original homage celebrating the 1977–1980 cross-platform Z-machine treasure-hunt era.',
    bannerSvg: `<svg viewBox="0 0 600 110"><rect width="600" height="110" fill="none"/><rect x="255" y="18" width="90" height="52" rx="6" stroke="currentColor" stroke-width="2" fill="currentColor" opacity="0.12"/><line x1="255" y1="36" x2="345" y2="36" stroke="currentColor" stroke-width="2"/><text x="300" y="96" text-anchor="middle" fill="currentColor" font-family="ui-monospace,monospace" font-size="13" letter-spacing="3">BRASS POSTBOX · 1977–80 Z-MACHINE HOMAGE</text></svg>`,
    create: createBrassPostbox,
};
