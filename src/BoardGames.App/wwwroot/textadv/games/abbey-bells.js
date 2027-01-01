// Abbey of Bells — original homage to the 1982 literary mystery & NPC interactive fiction era (B-576).
import { createTextAdventure } from '../parser.js';

export function createAbbeyBells() {
    return createTextAdventure({
        start: 'cloister',
        intro: 'Rain taps softly along the Abbey stone cloister. Somebody silenced the midnight bell striker — find the culprit before dawn!',
        map: [
            null, { id: 'belfry', label: 'Belfry' }, null,
            { id: 'library', label: 'Library' }, { id: 'cloister', label: 'Cloister' }, { id: 'gatehouse', label: 'Gatehouse' },
        ],
        rooms: {
            cloister: {
                title: 'Rainy Cloister',
                desc: 'Arched stone walks frame the abbey garden. Steps climb north to the belfry, west to the library, and east to the gatehouse.',
                exits: { north: 'belfry', west: 'library', east: 'gatehouse' },
            },
            library: {
                title: 'Candlelit Library',
                desc: 'Oak shelves hold bound bell-ringing ledgers smelling of beeswax.',
                visitScore: 15,
                exits: { east: 'cloister' },
            },
            gatehouse: {
                title: 'Watchman’s Gatehouse',
                desc: 'The abbey watchman warms his mittens by a kettle beside a brass ring-bolt.',
                visitScore: 15,
                exits: { west: 'cloister' },
            },
            belfry: {
                title: 'Upper Belfry',
                desc: 'Cool drafts sweep past the great bronze bell and its silent wooden frame.',
                visitScore: 20,
                exits: { south: 'cloister' },
            },
        },
        items: {
            ledger: { id: 'ledger', name: 'bell ledger', aliases: ['book', 'log'], at: 'library', takeScore: 15, examine: 'Entry 23:40 — "Brother Aldous asked to grease the belfry striker before midnight." A loose brass pin lies tucked inside the ribbon!' },
            pin: { id: 'pin', name: 'brass pin', aliases: ['bolt'], at: 'gatehouse', takeScore: 20, examine: 'The missing clevis pin matching the silent striker mechanism.' },
        },
        onTalk({ roomId, addScore }) {
            if (roomId === 'gatehouse') {
                addScore(20, 'talked');
                return 'The watchman nods: "I dropped a spare brass pin right here after spotting someone scurrying down from the belfry."';
            }
            return 'Only the damp arches echo back your voice.';
        },
        onAction({ verb, noun, roomId, inv, addScore }) {
            if (['use', 'open', 'turn', 'ring'].includes(verb) && (noun.includes('bell') || noun.includes('pin') || noun.includes('striker'))) {
                if (roomId !== 'belfry') return 'The great bronze bell hangs upstairs in the belfry.';
                if (!inv.has('pin')) return 'The striker slips loose without its brass clevis pin.';
                addScore(100, 'rung');
                return 'You seat the brass pin firmly and pull the braided rope — a glorious clear chime rings out across the abbey!';
            }
            return null;
        },
        quickFor({ roomId, inv, flags }) {
            const q = [];
            if (roomId === 'gatehouse' && !flags.has('talked')) q.push('talk watchman');
            if (roomId === 'belfry' && inv.has('pin')) q.push('ring bell');
            return q;
        },
        hint({ roomId, inv, flags }) {
            if (!inv.has('ledger')) return 'Visit the Library west to inspect the bell ledger.';
            if (!flags.has('talked')) return 'Speak with the watchman in the Gatehouse east (`TALK WATCHMAN`).';
            if (!inv.has('pin')) return 'Pick up the brass pin in the Gatehouse.';
            if (roomId !== 'belfry') return 'Climb north to the Upper Belfry.';
            return 'Type RING BELL to restore the midnight chime!';
        },
        checkWin({ flags }) { return flags.has('rung'); },
        winText: '★ CASE SOLVED! The midnight bell tolls clear across the hills — the abbey rests safe until morning!',
    });
}

export const GAME = {
    id: 'abbey-bells',
    name: 'Abbey of Bells',
    eraYear: '1982',
    eraLabel: 'Literary Mystery & NPC Era',
    tagline: 'Homage to 1982 detective interactive fiction: question witnesses, inspect the ledger, ring the silent bell.',
    platforms: ['Apple II', 'C64', 'Atari 800XL', 'BBC Micro', 'Amstrad CPC', 'IBM PC / DOS'],
    history: 'By 1982, text adventures stepped far past dungeon loot into tight detective mysteries featuring believable suspects, clues, timetables, and dialogue trees — proving interactive fiction could rival classic Agatha Christie whodunits on home screens.',
    parserNote: 'Introduces `TALK` witness questioning, clue ledgers, and deduction-driven puzzle chains.',
    games: { a: 'Mystery Run', b: 'Mystery Run' },
    how: [
        'Read the bell ledger in the candlelit library to spot the clue.',
        'Question the watchman in the gatehouse and gather the missing brass pin.',
        'Climb north to the belfry and ring the midnight bell.',
    ],
    controls: 'Type commands (`TALK WATCHMAN`, `EXAMINE LEDGER`, `RING BELL`) or click quick chips.',
    about: '100% original homage celebrating 1982 literary mystery & detective interactive fiction.',
    bannerSvg: `<svg viewBox="0 0 600 110"><rect width="600" height="110" fill="none"/><path d="M270,68 L280,26 Q300,14 320,26 L330,68 Z" stroke="currentColor" stroke-width="2" fill="currentColor" opacity="0.14"/><circle cx="300" cy="70" r="5" fill="currentColor"/><text x="300" y="96" text-anchor="middle" fill="currentColor" font-family="ui-monospace,monospace" font-size="13" letter-spacing="3">ABBEY OF BELLS · 1982 MYSTERY HOMAGE</text></svg>`,
    create: createAbbeyBells,
};
