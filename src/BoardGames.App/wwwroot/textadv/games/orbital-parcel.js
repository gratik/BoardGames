// Orbital Parcel — original homage to 1984 absurd sci-fi comedy parser adventures (B-577).
import { createTextAdventure } from '../parser.js';

export function createOrbitalParcel() {
    return createTextAdventure({
        start: 'bunk',
        intro: 'You wake inside a mildly wobbling space tugboat. A bureaucrat demands a signed parcel receipt before jettisoning your bunk!',
        map: [
            null, { id: 'bridge', label: 'Bridge' }, null,
            { id: 'galley', label: 'Galley' }, { id: 'bunk', label: 'Bunk' }, { id: 'chute', label: 'Chute' },
        ],
        rooms: {
            bunk: {
                title: 'Wobbling Bunk',
                desc: 'A cheerful yellow sticky-note reads "DO NOT PANIC — CHECK THE GALLEY." Exits lead west to the galley, east to the parcel chute, and north to the bridge.',
                exits: { west: 'galley', east: 'chute', north: 'bridge' },
            },
            galley: {
                title: 'Lukewarm Galley',
                desc: 'The drinks dispenser hums nervously while dispensing almost-but-not-quite-entirely tea.',
                visitScore: 15,
                exits: { east: 'bunk' },
            },
            bridge: {
                title: 'Navigation Bridge',
                desc: 'Blinking plastic buttons spell out something mildly encouraging.',
                visitScore: 15,
                exits: { south: 'bunk' },
            },
            chute: {
                title: 'Bureaucratic Chute',
                desc: 'A chrome pneumatic mail chute waits for both a dry towel and a warm mug of proper beverage.',
                visitScore: 20,
                exits: { west: 'bunk' },
            },
        },
        items: {
            towel: { id: 'towel', name: 'striped towel', aliases: ['cloth'], at: 'bunk', takeScore: 20, examine: 'Immaculately sensible, softly woven, and astonishingly reassuring.' },
            tea: { id: 'tea', name: 'mug of tea', aliases: ['mug', 'cup'], at: 'galley', takeScore: 20, examine: 'Steaming amber comfort brewed at precisely 84.2°C.' },
            stamp: { id: 'stamp', name: 'rubber stamp', aliases: ['receipt'], at: 'bridge', takeScore: 20, examine: 'Reads: APPROVED IN TRIPLICATE (MOSTLY).' },
        },
        onAction({ verb, noun, roomId, inv, addScore }) {
            if (['use', 'push', 'open', 'give'].includes(verb) && (noun.includes('chute') || noun.includes('stamp') || noun.includes('parcel'))) {
                if (roomId !== 'chute') return 'The pneumatic parcel chute sits east of your bunk.';
                if (!inv.has('towel') || !inv.has('tea') || !inv.has('stamp')) {
                    return 'A polite slot chimes: "Missing required Towel, Tea, and Stamp in triplicate!"';
                }
                addScore(100, 'launched');
                return 'THOOMP! Your stamped parcel zips neatly toward the orbital post office. The tugboat stops wobbling instantly!';
            }
            return null;
        },
        quickFor({ roomId, inv }) {
            return roomId === 'chute' && inv.has('towel') && inv.has('tea') && inv.has('stamp') ? ['use chute'] : [];
        },
        hint({ roomId, inv }) {
            if (!inv.has('towel')) return 'Grab the striped towel right here in your bunk!';
            if (!inv.has('tea')) return 'Head west to the Galley and grab the mug of tea.';
            if (!inv.has('stamp')) return 'Go north to the Bridge and grab the rubber stamp.';
            if (roomId !== 'chute') return 'Head east to the Bureaucratic Chute.';
            return 'Type USE CHUTE to post your parcel!';
        },
        checkWin({ flags }) { return flags.has('launched'); },
        winText: '★ PARCEL ACCEPTED! You outwitted cosmic bureaucracy with a towel, tea, and impeccable paperwork!',
    });
}

export const GAME = {
    id: 'orbital-parcel',
    name: 'Orbital Parcel',
    eraYear: '1984',
    eraLabel: 'Sci-Fi Comedy Parser Era',
    tagline: 'Homage to witty 1984 cosmic comedy text adventures: grab a towel, find tea, stamp the chute.',
    platforms: ['C64', 'Apple II', 'Amiga', 'Atari ST', 'IBM PC / DOS', 'ZX Spectrum'],
    history: 'In 1984, collaborative sci-fi comedy text adventures demonstrated that sharp wit, deadpan narrator replies, and absurd everyday-item puzzles (towels, mugs, forms) could become runaway bestsellers across every 8-bit and early 16-bit computer.',
    parserNote: 'Celebrates playful narrator voice, sarcastic rejection lines, and unlikely item combos.',
    games: { a: 'Comedy Run', b: 'Comedy Run' },
    how: [
        'Start in the wobbling bunk and take the indispensable striped towel.',
        'Gather lukewarm tea from the galley and the rubber stamp from the bridge.',
        'Deliver everything to the pneumatic chute east to appease bureaucracy.',
    ],
    controls: 'Type commands or click quick chips below the CRT terminal.',
    about: '100% original homage celebrating the witty 1984 sci-fi comedy parser tradition.',
    bannerSvg: `<svg viewBox="0 0 600 110"><rect width="600" height="110" fill="none"/><ellipse cx="300" cy="48" rx="48" ry="16" stroke="currentColor" stroke-width="2" fill="currentColor" opacity="0.14"/><circle cx="300" cy="40" r="14" stroke="currentColor" stroke-width="2" fill="none"/><text x="300" y="96" text-anchor="middle" fill="currentColor" font-family="ui-monospace,monospace" font-size="13" letter-spacing="3">ORBITAL PARCEL · 1984 COMEDY SCI-FI HOMAGE</text></svg>`,
    create: createOrbitalParcel,
};
