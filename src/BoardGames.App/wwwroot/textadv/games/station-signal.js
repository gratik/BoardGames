// Station Signal — original homage to 1985–1987 noir atmospheric thriller adventures (B-579).
import { createTextAdventure } from '../parser.js';

export function createStationSignal() {
    return createTextAdventure({
        start: 'platform',
        intro: '02:15 AM. Sea fog wraps Platform 2 at a silent coastal rail terminus. Restore the green signal lamp before the mail train misses its switch!',
        map: [
            null, { id: 'signalbox', label: 'Signal Box' }, null,
            { id: 'office', label: 'Office' }, { id: 'platform', label: 'Platform' },
        ],
        rooms: {
            platform: {
                title: 'Fogbound Platform',
                desc: 'Wet slate glistens beneath a single amber canopy bulb. Doors open west to the ticket office and stairs climb north to the signal box.',
                exits: { west: 'office', north: 'signalbox' },
            },
            office: {
                title: 'Ticket Office',
                desc: 'A ticking wall clock keeps lonely watch over an old brass fuse box drawer.',
                visitScore: 20,
                exits: { east: 'platform' },
            },
            signalbox: {
                title: 'Signal Box',
                desc: ({ flags }) => flags.has('greenLamp')
                    ? 'The emerald track indicator glows steady — the 02:20 mail express glides cleanly along Platform 2!'
                    : 'Rows of steel levers face the misty tracks. The main fuse holder sits cold and empty.',
                visitScore: 25,
                exits: { south: 'platform' },
            },
        },
        items: {
            fuse: { id: 'fuse', name: 'glass fuse', aliases: ['cartridge'], at: 'office', takeScore: 25, examine: 'A clean 15-amp coastal rail signal fuse.' },
            slip: { id: 'slip', name: 'telegraph slip', aliases: ['ticket'], at: 'platform', takeScore: 10, examine: '"02:20 MAIL — LINE 2 CLEAR ONCE LAMP GREEN."' },
        },
        onAction({ verb, noun, roomId, inv, addScore }) {
            if (['use', 'flip', 'pull', 'push', 'turn'].includes(verb) && (noun.includes('fuse') || noun.includes('lever') || noun.includes('signal') || noun.includes('lamp'))) {
                if (roomId !== 'signalbox') return 'The signal levers stand upstairs in the Signal Box north.';
                if (!inv.has('fuse')) return 'Nothing moves — the main fuse socket is empty!';
                addScore(100, 'greenLamp');
                return 'CLUNK! You slot the glass fuse home and throw the iron lever. Emerald light pierces the harbour fog just as the horn sounds!';
            }
            return null;
        },
        quickFor({ roomId, inv, flags }) {
            return roomId === 'signalbox' && inv.has('fuse') && !flags.has('greenLamp') ? ['pull lever'] : [];
        },
        hint({ roomId, inv, flags }) {
            if (!inv.has('fuse')) return 'Go west into the Ticket Office and take the glass fuse.';
            if (roomId !== 'signalbox') return 'Climb north to the Signal Box.';
            if (!flags.has('greenLamp')) return 'Type PULL LEVER to restore the green signal lamp!';
            return 'Signal restored!';
        },
        checkWin({ flags }) { return flags.has('greenLamp'); },
        winText: '★ SIGNAL GREEN! Warm brass coaches glide cleanly through the coastal mist — night shift saved!',
    });
}

export const GAME = {
    id: 'station-signal',
    name: 'Station Signal',
    eraYear: '1985–1987',
    eraLabel: 'Noir Atmospheric Era',
    tagline: 'Homage to moody 1985–87 noir thriller interactive fiction: restore the fogbound harbour rail signal.',
    platforms: ['Apple II', 'C64', 'Amstrad CPC', 'Atari ST', 'Amiga', 'MS-DOS'],
    history: 'By the mid-1980s, interactive fiction matured into atmospheric noir thrillers and espionage tales across 8-bit and emerging 16-bit platforms (Atari ST, Amiga, MS-DOS), using moody sensory prose, clocks, and tense countdown stakes.',
    parserNote: 'Atmospheric sensory cues, timestamped tension, and crisp single-location puzzle focus.',
    games: { a: 'Night Shift', b: 'Night Shift' },
    how: [
        'Inspect the telegraph slip on the fogbound platform.',
        'Collect the 15-amp glass fuse from the ticket office west.',
        'Climb north to the signal box and pull the lever to light the tracks green.',
    ],
    controls: 'Type commands (`PULL LEVER`, `WEST`, `TAKE FUSE`) or click quick chips.',
    about: '100% original homage celebrating 1985–1987 noir interactive fiction thrillers.',
    bannerSvg: `<svg viewBox="0 0 600 110"><rect width="600" height="110" fill="none"/><line x1="60" y1="68" x2="540" y2="68" stroke="currentColor" stroke-width="2" opacity="0.4"/><circle cx="300" cy="40" r="10" fill="currentColor" opacity="0.8"/><rect x="296" y="50" width="8" height="22" fill="currentColor" opacity="0.4"/><text x="300" y="96" text-anchor="middle" fill="currentColor" font-family="ui-monospace,monospace" font-size="13" letter-spacing="3">STATION SIGNAL · 1985–87 NOIR HOMAGE</text></svg>`,
    create: createStationSignal,
};
