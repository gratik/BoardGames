// Glass Bog — original homage to 1982–1984 illustrated British 8-bit adventures (B-578).
import { createTextAdventure } from '../parser.js';

export function createGlassBog() {
    return createTextAdventure({
        start: 'moor',
        intro: 'Heather mist hangs across the northern moor. Trade a silver button to the ferryman and recover the lost astronomer’s prism!',
        map: [
            null, { id: 'island', label: 'Island' }, null,
            { id: 'cairn', label: 'Cairn' }, { id: 'moor', label: 'Moor' }, { id: 'jetty', label: 'Jetty' },
        ],
        rooms: {
            moor: {
                title: 'Heather Moor',
                desc: 'Twisted birches frame a peat track leading west to an ancient cairn and east to the black-glass ferry jetty.',
                exits: { west: 'cairn', east: 'jetty' },
            },
            cairn: {
                title: 'Mossy Cairn',
                desc: 'Dry-stone rings shelter a shining pewter-and-silver coat button caught in bracken.',
                visitScore: 20,
                exits: { east: 'moor' },
            },
            jetty: {
                title: 'Ferry Jetty',
                desc: ({ flags }) => flags.has('paid')
                    ? 'The smiling ferryman holds his punt steady — the way north across the bog island is open!'
                    : 'A muffled ferryman leans on his oar beside a wooden punt leading north across the glass bog.',
                visitScore: 20,
                exits: {
                    west: 'moor',
                    north: { to: 'island', check: ({ flags }) => flags.has('paid'), blocked: 'The ferryman raises one eyebrow: "Fair crossing takes one bright button, friend."' },
                },
            },
            island: {
                title: 'Observatory Isle',
                desc: 'A crooked stone plinth cradles the refracting glass prism glowing faintly blue.',
                visitScore: 20,
                exits: { south: 'jetty' },
            },
        },
        items: {
            button: { id: 'button', name: 'silver button', aliases: ['coin', 'fare'], at: 'cairn', takeScore: 20, examine: 'Polished bright enough to pass for a moonlit coin.' },
            prism: { id: 'prism', name: 'glass prism', aliases: ['crystal'], at: 'island', takeScore: 30, examine: 'Splits lanternlight into crisp emerald and indigo bands.' },
        },
        onAction({ verb, noun, roomId, inv, addScore }) {
            if (['pay', 'give', 'use'].includes(verb) && (noun.includes('button') || noun.includes('ferry') || noun.includes('fare'))) {
                if (roomId !== 'jetty') return 'You need to stand on the Ferry Jetty east.';
                if (!inv.has('button')) return 'You have no fare for the ferryman yet.';
                addScore(20, 'paid');
                return 'The ferryman pockets the silver button with a grin and steadies the punt north to Observatory Isle!';
            }
            return null;
        },
        quickFor({ roomId, inv, flags }) {
            return roomId === 'jetty' && inv.has('button') && !flags.has('paid') ? ['pay ferryman'] : [];
        },
        hint({ roomId, inv, flags }) {
            if (!inv.has('button')) return 'Go west to the Mossy Cairn and take the silver button.';
            if (!flags.has('paid')) return 'Walk east to the Ferry Jetty and type PAY FERRYMAN.';
            if (!inv.has('prism')) return 'Cross north to Observatory Isle and take the glass prism!';
            return 'Prism recovered!';
        },
        checkWin({ inv, addScore }) {
            if (inv.has('prism')) { addScore(100, 'win'); return true; }
            return false;
        },
        winText: '★ VICTORY! The astronomer’s glass prism glitters safely inside your satchel — safe passage home across the heather moor!',
    });
}

export const GAME = {
    id: 'glass-bog',
    name: 'Glass Bog',
    eraYear: '1982–1984',
    eraLabel: 'Illustrated British 8-Bit Era',
    tagline: 'Homage to atmospheric 1982–84 British illustrated text adventures across moor, cairn, and ferry.',
    platforms: ['ZX Spectrum', 'BBC Micro', 'C64', 'Oric Atmos', 'Amstrad CPC', 'Electron'],
    history: 'British publishers pioneered pairing crisp vector-drawn room graphics above compact prose on 48 KB–64 KB cassettes — letting players explore atmospheric folklore, castles, and moorlands on ZX Spectrum, BBC Micro, Oric, Amstrad CPC, and C64.',
    parserNote: 'Compact evocative prose paired with crisp vector room art above the scrolling prompt.',
    games: { a: 'Moorland Run', b: 'Moorland Run' },
    how: [
        'Gather the silver button west at the Mossy Cairn.',
        'Pay the ferryman at the eastern Jetty to cross north.',
        'Recover the refracting glass prism on Observatory Isle.',
    ],
    controls: 'Type commands (`PAY FERRYMAN`, `NORTH`, `TAKE PRISM`) or click quick chips.',
    about: '100% original homage celebrating 1982–1984 illustrated British 8-bit cassette adventures.',
    bannerSvg: `<svg viewBox="0 0 600 110"><rect width="600" height="110" fill="none"/><path d="M0,78 Q150,58 300,76 T600,72 L600,110 L0,110 Z" fill="currentColor" opacity="0.16"/><polygon points="285,58 300,26 315,58" stroke="currentColor" stroke-width="2" fill="none"/><text x="300" y="96" text-anchor="middle" fill="currentColor" font-family="ui-monospace,monospace" font-size="13" letter-spacing="3">GLASS BOG · 1982–84 BRITISH 8-BIT HOMAGE</text></svg>`,
    create: createGlassBog,
};
