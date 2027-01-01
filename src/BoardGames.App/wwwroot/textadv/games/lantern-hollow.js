// Lantern Hollow — original homage to the 1976 mainframe cave-crawl era (B-574).
import { createTextAdventure } from '../parser.js';

export function createLanternHollow() {
    return createTextAdventure({
        start: 'ravine',
        intro: 'Cold limestone mist curls above a rusted survey shack. Recover the lost brass barometer and return to the ravine.',
        map: [
            null, { id: 'shack', label: 'Shack' }, null,
            { id: 'sluice', label: 'Sluice' }, { id: 'ravine', label: 'Ravine' }, { id: 'spring', label: 'Spring' },
            null, { id: 'grotto', label: 'Grotto' }, null,
        ],
        rooms: {
            ravine: {
                title: 'Misty Ravine',
                desc: 'Wet fern ledges pinch around a footpath heading north to a weathered shack, east to a clear spring, and west to an iron sluice gate.',
                exits: {
                    north: 'shack',
                    east: 'spring',
                    west: { to: 'sluice', check: ({ flags }) => flags.has('lit'), blocked: 'Pitch dark limestone shadows swallow the tunnel. Light a lantern first!' },
                },
            },
            shack: {
                title: 'Survey Shack',
                desc: 'Drafty pine boards smell of lamp oil and pencil shavings. A dusty wooden workbench holds old contour maps.',
                visitScore: 10,
                exits: { south: 'ravine' },
            },
            spring: {
                title: 'Chalk Spring',
                desc: 'Mineral water bubbles from a mossy crack beside a weathered bronze turn-key.',
                visitScore: 10,
                exits: { west: 'ravine' },
            },
            sluice: {
                title: 'Iron Sluice',
                desc: ({ flags }) => flags.has('gateOpen')
                    ? 'The heavy sluice wheel stands wide open, letting water drain toward a vaulted grotto south.'
                    : 'A rusted iron sluice wheel bars the channel south toward the cavern grotto.',
                visitScore: 20,
                exits: {
                    east: 'ravine',
                    south: { to: 'grotto', check: ({ flags }) => flags.has('gateOpen'), blocked: 'The rusted sluice gate is bolted shut. Turn it with a key or wrench!' },
                },
            },
            grotto: {
                title: 'Echo Grotto',
                desc: 'Stalactites chime like glass organ pipes above a dry gravel shelf where a survey case rests.',
                visitScore: 20,
                exits: { north: 'sluice' },
            },
        },
        items: {
            lantern: { id: 'lantern', name: 'oil lantern', aliases: ['lamp'], at: 'shack', takeScore: 10, examine: 'A brass miner’s lantern brimming with lamp oil.' },
            key: { id: 'key', name: 'bronze key', aliases: ['turn-key', 'wrench'], at: 'spring', takeScore: 10, examine: 'A heavy bronze valve key shaped to fit an iron sluice.' },
            barometer: { id: 'barometer', name: 'brass barometer', aliases: ['instrument'], at: 'grotto', takeScore: 20, examine: 'The expedition’s prized Victorian aneroid barometer, still ticking accurately!' },
        },
        onAction({ verb, noun, roomId, inv, flags, addScore }) {
            if (['light', 'use'].includes(verb) && noun.includes('lantern')) {
                if (!inv.has('lantern')) return 'You aren’t holding a lantern.';
                addScore(10, 'lit');
                return 'With a soft match-flare, the oil lantern throws a warm golden halo across the damp rock.';
            }
            if (['open', 'unlock', 'turn', 'use'].includes(verb) && (noun.includes('gate') || noun.includes('sluice') || noun.includes('key'))) {
                if (roomId !== 'sluice') return 'There is no sluice gate here.';
                if (!inv.has('key')) return 'The wheel is jammed tight — you need a bronze key.';
                addScore(15, 'gateOpen');
                return 'The bronze key bites into the iron collar. With a thunderous splash, the sluice gate swings open south!';
            }
            return null;
        },
        quickFor({ roomId, inv, flags }) {
            const q = [];
            if (inv.has('lantern') && !flags.has('lit')) q.push('light lantern');
            if (roomId === 'sluice' && inv.has('key') && !flags.has('gateOpen')) q.push('open gate');
            return q;
        },
        hint({ roomId, inv, flags }) {
            if (!inv.has('lantern')) return 'Head north to the Survey Shack and take the oil lantern.';
            if (!flags.has('lit')) return 'Type LIGHT LANTERN to illuminate the western cave.';
            if (!inv.has('key')) return 'Head east to the Chalk Spring and take the bronze key.';
            if (!flags.has('gateOpen')) return 'Go west to the Iron Sluice and OPEN GATE.';
            if (!inv.has('barometer')) return 'Go south into the Echo Grotto and take the brass barometer.';
            return 'Carry the brass barometer north then east back to the Misty Ravine!';
        },
        checkWin({ roomId, inv, addScore }) {
            if (roomId === 'ravine' && inv.has('barometer')) { addScore(100, 'win'); return true; }
            return false;
        },
        winText: '★ VICTORY! You emerge into the daylight ravine carrying the intact brass barometer — a classic cave-crawl complete!',
    });
}

export const GAME = {
    id: 'lantern-hollow',
    name: 'Lantern Hollow',
    eraYear: '1976',
    eraLabel: 'Mainframe Cave-Crawl Era',
    tagline: 'Homage to the pioneering 1976 cave-exploration text adventures: light your lantern, open the sluice, recover the barometer.',
    platforms: ['PDP-10', 'DEC VAX', 'CP/M', 'Apple II', 'C64', 'BBC Micro'],
    history: 'In 1976, mainframe programmer Will Crowther crafted a cavern exploration program on a PDP-10 to share Kentucky cave passages with his daughters; Don Woods expanded it in 1977 with puzzles and scoring. It spread across universities and later home computers worldwide, inventing the interactive fiction genre.',
    parserNote: 'Clean two-word verb-noun commands (`GO NORTH`, `TAKE LANTERN`, `LIGHT LANTERN`) paired with room exits and dark-room survival.',
    games: { a: 'Classic Cave', b: 'Classic Cave' },
    how: [
        'Explore the five limestone chambers around the Misty Ravine.',
        'Find and light the oil lantern before entering the dark western sluice.',
        'Recover the bronze key, open the gate, claim the barometer, and return to the ravine.',
    ],
    controls: 'Type commands or click the quick-command chips below the terminal.',
    about: '100% original homage celebrating the 1976 mainframe cave-crawl tradition (zero copied prose or characters).',
    bannerSvg: `<svg viewBox="0 0 600 110"><rect width="600" height="110" fill="none"/><path d="M0,110 L90,28 L175,92 L280,18 L390,85 L495,30 L600,110 Z" fill="currentColor" opacity="0.14"/><circle cx="300" cy="48" r="14" fill="currentColor" opacity="0.65"/><text x="300" y="96" text-anchor="middle" fill="currentColor" font-family="ui-monospace,monospace" font-size="13" letter-spacing="3">LANTERN HOLLOW · c. 1976 CAVE-CRAWL HOMAGE</text></svg>`,
    create: createLanternHollow,
};
