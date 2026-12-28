import { Game } from '../rules.js';
import { ink, gap, ellipse, limb, line, path } from '../lcd.js';

const COLUMNS = [132, 222, 312, 402];
// From the pan up to the highest a thing can fly.
const HEIGHTS = [202, 172, 144, 116, 88, 62];
/** The only height the heron can reach. */
const BEAK = 4;

class ShortOrder extends Game {
    constructor(options) {
        super(options);
        this.last = this.mode === 'b' ? 3 : 2;
        this.pan = 1;
        this.restart();
    }

    restart() {
        // On their way up from different heights, so the first of them come down well apart.
        this.things = [1, 3, 2, 1].slice(0, this.last + 1).map((height, column) => ({ column, height, peak: 3 + column % 3, way: 1, held: 0, caught: false }));
    }

    // Four things are a handful, so Game B starts on longer beats.
    beatMs() { return this.pace(this.mode === 'b' ? 660 : 500, 200); }

    beat() {
        const dropped = this.things.find((t) => t.height === 0 && !t.caught);
        if (dropped) { this.miss([`spill-${dropped.column}`]); return; }
        const turning = [];
        for (const t of this.things) {
            if (t.caught) { t.caught = false; t.way = 1; t.height = 1; t.peak = this.pick([3, 4, 5]); }
            else if (t.way < 0) t.height--;
            else if (t.height < t.peak) this.climb(t);
            else if (t.held > 1) t.held--;
            else turning.push(t);
        }
        for (const t of turning) if (this.clear(t)) { t.way = -1; t.held = 0; t.height--; }
        this.sounds.push('tick');
        this.catch();
    }

    climb(t) {
        t.height++;
        if (t.column === 0 && t.peak === BEAK && t.height === BEAK && this.rng() < 0.3) t.held = 3 + Math.floor(this.rng() * 6);
    }

    /** Whether a thing can start down now and leave time to get to it from all the others coming down. If not, it hangs in the air. */
    clear(t) {
        return this.things.every((o) => o === t || o.way > 0 || Math.abs(o.height - (t.height - 1)) >= Math.abs(o.column - t.column));
    }

    catch() {
        for (const t of this.things) {
            if (t.height > 0 || t.caught || t.column !== this.pan) continue;
            t.caught = true;
            this.point();
        }
    }

    button(b) {
        this.pan = Math.max(0, Math.min(this.last, this.pan + (b === 'left' ? -1 : 1)));
        this.catch();
    }

    lit() {
        const flying = this.hold > 0 ? [] : this.things.map((t) => `food-${t.column}-${t.height}`);
        return [`cook-${this.pan}`, this.hold <= 0 && this.things[0].held ? 'heron-out' : 'heron-in', ...flying];
    }

    advise() {
        const next = this.things.filter((t) => t.way < 0 && !t.caught).sort((a, b) => a.height - b.height)[0];
        if (!next || next.column === this.pan) return null;
        return next.column < this.pan ? 'left' : 'right';
    }
}

// Breakfast, one kind to a column.
const FOOD = [
    // a fried egg
    ink('M-18 3C-20-4-12-6-9-9-3-13 3-9 8-9 16-9 20-2 17 4 13 10 6 7 0 9-7 11-16 9-18 3Z') + gap('M-7-1a6.5 5 0 1 1 13 0 6.5 5 0 1 1-13 0Z') + ink('M-4-1a3.5 2.5 0 1 1 7 0 3.5 2.5 0 1 1-7 0Z'),
    // a pancake with butter
    ink('M-20 1C-20-5-10-8 0-8 10-8 20-5 20 1 20 7 10 10 0 10-10 10-20 7-20 1Z') + gap('M-17 3C-10 7 10 7 17 3L16 5C9 9-9 9-16 5ZM-5-5L4-6 6-1-3 0Z'),
    // a tomato
    ink('M-14 1C-14-7-7-9 0-7 7-9 14-7 14 1 14 9 7 12 0 12-7 12-14 9-14 1Z') + ink('M0-6L-8-10-2-10 0-14 2-10 8-10Z') + gap('M-10 0C-10-4-7-5-5-5-7-3-8 0-8 3Z'),
    // a kipper
    ink('M-20 0C-14-9 2-10 10-2L20-9 18 0 20 9 10 3C2 11-14 9-20 0Z') + gap('M-15-1a1.8 1.8 0 1 1 3.6 0 1.8 1.8 0 1 1-3.6 0ZM-6-5l2 0 0 10-2 0ZM-1-5l2 0 0 10-2 0Z'),
];
const food = (column, x, y, turn = 0) => `<g transform="translate(${x} ${y}) rotate(${turn})">${FOOD[column]}</g>`;

/** A raccoon in a chef's hat, holding the pan out under column x. */
function cook(x) {
    return `<g transform="translate(${x - 46} 0)">`
        + ink('M-11 186C-18 184-17 174-9 175-7 168 7 168 9 175 17 174 18 184 11 186L10 192H-10Z') + gap('M-10 187.500H10V189.500H-10Z')
        + ink('M-17 192L-9 194H9L17 192 18 203C17 214 8 219 0 219-8 219-17 214-18 203Z')
        // Pale brows and muzzle round a dark mask.
        + gap('M-16 200C-13 195-7 195-3 199L-4 201C-8 198-12 199-15 203ZM16 200C13 195 7 195 3 199L4 201C8 198 12 199 15 203Z')
        + gap('M-9.5 204a2.2 2.2 0 1 1 4.4 0 2.2 2.2 0 1 1-4.4 0ZM5.1 204a2.2 2.2 0 1 1 4.4 0 2.2 2.2 0 1 1-4.4 0Z')
        + gap('M-9 213C-7 208-3 207 0 207 3 207 7 208 9 213 6 218-6 218-9 213Z') + ink('M-3 209H3L0 212.5Z')
        // The ringed tail.
        + ink('M-10 240C-18 252-30 250-29 238-28 232-22 233-22 238-21 243-17 240-13 234Z') + gap('M-29 241L-22 240-21 243-28 245ZM-24 249L-20 243-17 243-20 250Z')
        + ink('M-13 221C-5 224 5 224 13 221L16 250C6 254-6 254-16 250Z') + gap('M-8 228H8L10 246H-10Z')
        + ink('M-13 252H-3V263H-17C-17 258-15 256-13 256ZM3 252H13V256C15 256 17 258 17 263H3Z')
        + limb([[12, 226], [22, 236], [27, 222]], 6) + limb([[-12, 226], [-22, 232], [-15, 240]], 6)
        + line([[25, 221], [40, 219]], 4) + ink('M27 214H65C64 221 60 224 54 224H38C32 224 28 221 27 214Z') + '</g>';
}

/** The heron at the window; its neck is drawn back, or out as far as the first column. */
function heron(out) {
    const eye = (x, y) => gap(`M${x} ${y}a2 2 0 1 1 4 0 2 2 0 1 1-4 0Z`);
    return ink('M8 168C4 146 14 130 28 130 40 132 44 146 38 168Z') + gap('M14 150C20 144 28 146 32 156 26 160 18 160 14 150Z')
        + (out ? limb([[28, 136], [52, 122], [62, 96]], 7) + ink('M54 90C56 82 68 82 72 88L112 87 73 94C68 100 56 98 54 90Z') + eye(62, 89) + ink('M58 85L42 80 56 90Z')
            : limb([[28, 136], [46, 118], [24, 104]], 7) + ink('M16 96C18 88 30 88 34 94L64 104 32 101C26 106 16 104 16 96Z') + eye(23, 95) + ink('M20 91L6 88 17 97Z'));
}

/** What fell, and the mouse who has been waiting for it. */
function spill(column) {
    const x = COLUMNS[column];
    return food(column, x - 16, 281, 8) + line([[x - 38, 274], [x - 43, 268]], 2.5) + `<g transform="translate(${x + 24} 284)">`
        + ink('M-14 5C-12-3-4-8 4-7 13-6 16 2 13 7H-10Z') + ink('M-6-6a4.5 4.5 0 1 1 9 0 4.5 4.5 0 1 1-9 0Z') + gap('M-8 0a1.5 1.5 0 1 1 3 0 1.5 1.5 0 1 1-3 0Z')
        + limb([[12, 5], [24, 8], [24, -4]], 2) + '</g>';
}

function art() {
    const segments = { 'heron-in': heron(false), 'heron-out': heron(true) };
    COLUMNS.forEach((x, c) => {
        HEIGHTS.forEach((y, h) => { segments[`food-${c}-${h}`] = food(c, x, y, h === 0 ? 0 : (h % 2 ? 14 : -14)); });
        segments[`cook-${c}`] = cook(x);
        segments[`spill-${c}`] = spill(c);
    });
    const tiles = [80, 124, 168].map((y) => `M84 ${y}H480`).join('') + [130, 200, 270, 340, 410].map((x) => `M${x} 50V212`).join('');
    const print = `
        <rect width="480" height="300" fill="#f7e6c4"/>
        ${path(tiles, 'none', '#f0d9ae', 2)}
        ${path('M0 58H76V174H0Z', '#c8e3ea')}${path('M0 152C24 146 52 154 72 170V174H0Z', '#b7d4a4')}
        ${path('M0 58H78V174', 'none', '#b98a5a', 7)}${path('M0 174H88', 'none', '#a67849', 9)}
        ${path('M66 56C74 82 68 104 78 118V56Z', '#e38f7c')}
        ${path('M150 50H356', 'none', '#b98a5a', 6)}
        ${path('M168 47V30H190V47ZM200 47V24H216V47Z', '#a9c3a0')}${path('M168 30H190M200 24H216', 'none', '#7f9f7b', 5)}
        ${path('M232 47C228 34 262 34 258 47Z', '#dba75f')}${path('M276 47V34H300V47Z', '#d98a6e')}${path('M300 37C310 36 310 45 300 44', 'none', '#d98a6e', 3)}
        ${path('M320 47L326 22 332 47Z', '#c3a3c0')}
        <rect y="212" width="480" height="54" fill="#d9b483"/>
        ${path('M0 212H480', 'none', '#b98a5a', 5)}
        ${path('M100 226H186V262H100ZM196 226H282V262H196ZM292 226H378V262H292ZM388 226H474V262H388Z', '#e3c397')}
        <rect y="264" width="480" height="36" fill="#c98f6b"/>
        ${path('M60 266L40 300M150 266L140 300M240 266V300M330 266L340 300M420 266L440 300', 'none', '#bb7f5b', 2)}`;
    return { print, segments, score: [18, 12], misses: [386, 12] };
}

export default {
    id: 'short-order',
    name: 'Short Order',
    tagline: 'One frying pan, breakfast in the air and a heron at the window.',
    like: { name: 'Chef', year: 1981 },
    plate: '#7a5a8c',
    missMark: `<g transform="translate(13 16) scale(0.66)">${FOOD[0]}</g>`,
    how: [
        'Run the frying pan left and right to flip breakfast back into the air. Every flip scores 1.',
        'Watch the egg: the heron at the window likes to hold it up, and lets go when it pleases.',
        'Drop something and the mouse has it. Three misses end the game.',
    ],
    games: { a: 'An egg, a pancake and a tomato', b: 'A kipper as well' },
    still: ['heron-in', 'food-0-3', 'food-1-0', 'food-2-4', 'cook-1'],
    create: (options) => new ShortOrder(options),
    art,
};
