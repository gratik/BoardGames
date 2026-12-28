import { Game } from '../rules.js';
import { ink, gap, ellipse, limb, line, path } from '../lcd.js';

// Two floors of a barn. Rats run left along the lower one and right along the upper one, and bats fly over the lower
// one at the height of a chick in the air. Everything on the lower floor keeps three places apart, so there is always
// time to come down between a rat and a bat.
const [LOWER, UPPER] = [0, 1];
const [ROPES, END] = [[1, 3], 5];
const KEY_SWING = [2, 1, 0, 1];
const APPLE_AT = 2;
const HOOKED = 4;
const APART = 3;
const HANG_MS = 3000;
const TOO_LONG = 5000;
/** A key scores 20 up to the first of these times and 5 from the second. */
const [QUICK, SLOW] = [8000, 30000];

class FreeRange extends Game {
    constructor(options) {
        super(options);
        this.open = 0;
        this.henMs = 0;
        this.swing = 0;
        this.restart();
    }

    /** After a miss. The locks that are open stay open. */
    restart() {
        this.chance = 0;
        this.rats = [];
        this.bats = [];
        this.next = [2, 1];
        this.batIn = 6;
        this.newChick();
    }

    newChick() {
        this.floor = LOWER;
        this.place = 0;
        this.up = null; // or 'air', 'rope' for the long one between the floors, or 'key'
        this.upMs = 0;
        this.here = 0;
        this.took = 0;
        this.apple = HOOKED;
        this.rats = this.rats.filter((r) => r.floor === UPPER || r.place > 2);
    }

    get forgivenAt() { return [300]; }
    get chanceMs() { return 3_600_000; }

    beatMs() { return this.pace(800, 330); }

    point(n = 1, sound = 'point') { super.point(this.chance > 0 ? 2 * n : n, sound); }

    ratAt(place, floor = this.floor) { return this.rats.some((r) => r.floor === floor && r.place === place); }

    passing(ms) {
        this.here += ms;
        this.took += ms;
        if (this.henMs > 0) {
            this.henMs -= ms;
            if (this.henMs <= 0) this.open = 0;
        }
        if (!this.up) return;
        this.upMs -= ms;
        if (this.upMs > 0) return;
        if (this.up === 'key') this.newChick();
        else if (!this.ratAt(this.place)) this.up = null; // never down onto a rat
    }

    beat() {
        this.swing = (this.swing + 1) % KEY_SWING.length;
        for (const r of this.rats) r.place += r.floor === LOWER ? -1 : 1;
        this.rats = this.rats.filter((r) => r.place >= 0 && r.place <= END);
        this.bats = this.bats.map((p) => p - 1).filter((p) => p >= 0);
        this.sounds.push('tick');
        this.knock();
        if (this.apple > 0 && this.apple < HOOKED) { this.apple--; this.knock(); }
        if (this.up !== 'key') {
            if (this.up === 'air' && this.ratAt(this.place)) this.point();
            this.meet();
        }
        if (this.hold === 0) this.arrive();
    }

    /** The apple takes out what it falls past: a rat on the upper floor, a bat, or a rat on the lower floor. */
    knock() {
        const rats = this.rats.length, bats = this.bats.length;
        if (this.apple === 3) this.rats = this.rats.filter((r) => r.floor !== UPPER || r.place !== APPLE_AT);
        if (this.apple === 2) this.bats = this.bats.filter((p) => p !== APPLE_AT);
        if (this.apple === 1) this.rats = this.rats.filter((r) => r.floor !== LOWER || r.place !== APPLE_AT);
        if (this.rats.length < rats) this.point(this.apple === 3 ? 3 : 9, 'home');
        if (this.bats.length < bats) this.point(6, 'home');
    }

    /** Whether the chick has run into something, or been run into. */
    meet() {
        const floor = this.floor === LOWER ? 'l' : 'u';
        if (!this.up && this.ratAt(this.place)) this.miss([`chick-${floor}-${this.place}`, `rat-${floor}-${this.place}`]);
        else if (this.up === 'air' && this.floor === LOWER && this.bats.includes(this.place)) this.miss([`chick-j-${this.place}`, `bat-${this.place}`]);
    }

    arrive() {
        const below = [...this.rats.filter((r) => r.floor === LOWER).map((r) => r.place), ...this.bats];
        const above = this.rats.filter((r) => r.floor === UPPER).map((r) => r.place);
        for (const [floor, door, others] of [[LOWER, END, below], [UPPER, 0, above]]) {
            if (this.next[floor]-- > 0 || others.some((p) => Math.abs(p - door) < APART)) continue;
            // Not on top of the chick, unless it has been standing in the doorway for too long.
            if (this.up !== 'key' && this.floor === floor && this.place === door && this.here < TOO_LONG) continue;
            this.rats.push({ floor, place: door });
            this.next[floor] = this.crowd(0, 3) > this.rng() * 4 ? APART - 1 : APART + Math.floor(this.rng() * 4);
            this.meet();
            if (floor === LOWER) return;
        }
        if (this.batIn-- > 0 || below.some((p) => p > END - 1 - APART) || this.ratAt(END, LOWER)) return;
        this.bats.push(END - 1);
        this.batIn = (this.mode === 'b' ? 3 : 6) + Math.floor(this.rng() * 6);
        this.meet();
    }

    button(b) {
        if (this.up === 'key') return;
        if (this.up === 'rope') {
            if (b !== 'up' && b !== 'down') return;
            this.floor = b === 'up' ? UPPER : LOWER;
        } else if (b === 'up') {
            if (this.up) return;
            if (this.floor === UPPER && this.place === 0) { this.leap(); return; }
            const climbs = this.floor === LOWER && this.place === END;
            this.up = climbs ? 'rope' : 'air';
            this.upMs = climbs || (this.floor === LOWER && ROPES.includes(this.place)) ? HANG_MS : 1.25 * this.beatMs();
            if (this.floor === UPPER && this.place === APPLE_AT && this.apple === HOOKED) { this.apple = 3; this.knock(); }
            this.meet();
            return;
        } else if (b === 'down') {
            if (!this.up) return;
        } else {
            const to = this.place + (b === 'left' ? -1 : 1);
            if (to > END || (to < 0 && this.floor === LOWER)) return;
            if (to < 0) { this.miss(['splat']); return; }
            this.place = to;
        }
        this.up = null;
        this.here = 0;
        this.meet();
    }

    /** From the end of the upper floor to the key, or past it. */
    leap() {
        if (KEY_SWING[this.swing] !== 0) { this.miss(['splat']); return; }
        const late = Math.max(0, Math.min(1, (this.took - QUICK) / (SLOW - QUICK)));
        this.up = 'key';
        this.upMs = 800;
        this.open++;
        this.point(20 - Math.round(15 * late), 'home');
        if (this.open < 4) return;
        this.point(20, 'home');
        this.henMs = 2000;
    }

    chick() {
        if (this.up === 'key') return 'chick-k';
        if (this.up === 'rope') return 'chick-r';
        return `chick-${this.floor === LOWER ? (this.up ? 'j' : 'l') : this.up ? 'v' : 'u'}-${this.place}`;
    }

    lit() {
        return [...(this.missed.length ? [] : [this.chick()]), this.henMs > 0 ? 'hen-out' : 'hen-in',
            ...(this.up === 'key' ? [] : [`key-${KEY_SWING[this.swing]}`]), ...(this.apple > 0 ? [`apple-${this.apple}`] : []),
            ...[0, 1, 2, 3].filter((i) => i >= this.open).map((i) => `lock-${i}`),
            ...this.rats.map((r) => `rat-${r.floor === LOWER ? 'l' : 'u'}-${r.place}`), ...this.bats.map((p) => `bat-${p}`)];
    }

    advise() {
        if (this.up === 'key') return null;
        if (this.up === 'rope') return this.ratAt(END, UPPER) || this.ratAt(END - 1, UPPER) ? null : 'up';
        const [on, way] = this.floor === LOWER ? ['right', 1] : ['left', -1];
        const under = this.ratAt(this.place), close = this.ratAt(this.place + way);
        if (this.up) return close && !under ? null : on;
        if (close) return 'up';
        if (this.floor === LOWER && this.place === END) return 'up';
        if (this.floor === UPPER && this.place === 0) return KEY_SWING[this.swing] === 0 ? 'up' : null;
        return this.ratAt(this.place + 2 * way) ? null : on;
    }
}

// Where the places are on the screen. The apple hangs just right of place 2 on both floors.
const LOWER_X = [60, 132, 204, 276, 348, 420];
const UPPER_X = [114, 158, 204, 276, 348, 420];
const [LOWER_Y, AIR_Y, UPPER_Y] = [276, 236, 160];
const APPLE_X = 232;
const KEYS = [[82, 116], [56, 124], [30, 116]];

const at = (x, y, body, flip = 1) => `<g transform="translate(${x} ${y})${flip < 0 ? ' scale(-1 1)' : ''}">${body}</g>`;

/** The chick, facing right with its feet at 0, 0: `wings` and `legs` are drawn around the same body. */
const chick = (wings, legs) => legs + ink('M-14-15C-13-22-6-24 0-23 8-24 14-19 13-13 12-6 6-4 0-4-7-4-11-6-13-11L-20-17Z')
    + ink('M-4-27C-4-35 3-38 9-36 14-34 15-29 14-25 12-20 0-19-3-22Z') + ink('M13-31L22-27 13-24Z') + line([[4, -36], [1, -41]], 2.5) + line([[6, -36], [7, -42]], 2.5)
    + gap('M5.500-30a2 2 0 1 1 4 0 2 2 0 1 1-4 0Z') + wings;
const standing = chick(gap('M-9-16C-4-11 3-12 5-17 5-7-6-6-9-16Z'), line([[-3, -5], [-3, 0], [2, 0]], 2.5) + line([[4, -5], [4, 0], [9, 0]], 2.5));
const flying = chick(limb([[-7, -18], [-20, -24], [-17, -40]], 5) + limb([[4, -17], [22, -14], [23, -34]], 5), line([[-4, -5], [-9, -1]], 2.5) + line([[3, -5], [0, 0]], 2.5));

/** A rat on the run, facing right. */
const rat = ink('M-16-3C-19-13-8-18 2-15 8-19 17-14 24-6 22-2 14-2 8-2Z') + ink('M4-14a4.500 4.500 0 1 1 9 0 4.500 4.500 0 1 1-9 0Z') + gap('M13-10h3v3h-3z')
    + limb([[-15, -5], [-24, -3], [-26, -13]], 2.5) + line([[-10, -4], [-14, 0]], 3) + line([[8, -4], [12, 0]], 3) + line([[18, -5], [23, -2]], 1.2);
/** A bat, wings out, coming from the right. */
const bat = ink('M0-7C6-7 8-3 8 1 14-6 22-8 28-5 24-3 23 2 24 6 19 3 15 5 13 9 9 6 6 8 0 11-6 8-9 6-13 9-15 5-19 3-24 6-23 2-24-3-28-5-22-8-14-6-8 1-8-3-6-7 0-7Z')
    + ink('M-7-4L-6-13-1-7ZM7-4L6-13 1-7Z') + gap('M-5-2h3.500v3H-5zM1.500-2H5v3H1.500z') + gap('M-3 4H3L1.500 7 0 4-1.500 7Z');
const apple = ink('M0-7C6-12 13-7 11 1 9 9 4 11 0 9-4 11-9 9-11 1-13-7-6-12 0-7Z') + limb([[0, -7], [0, -12], [3, -14]], 2.5) + ink('M3-12C7-16 12-15 13-13 9-10 5-10 3-12Z') + gap('M-7-1C-7-5-4-6-2-6-4-4-5-2-5 1Z');
const key = ink('M0-14C9-14 9 0 0 0-9 0-9-14 0-14Z') + gap('M0-10.500C4-10.500 4-3.500 0-3.500-4-3.500-4-10.500 0-10.500Z') + ink('M-2-1H2V18H-2ZM2 9H8V12H2ZM2 14H10V18H2Z');
const lock = limb([[-4, -2], [0, -15], [4, -2]], 2.5) + ink('M-7-3H7V9H-7Z') + gap('M-1.500 0h3v5h-3z');
/** The mother, looking out between the bars. */
const hen = (wings) => ink('M-19 2C-24-8-15-17-5-14 2-14 5-19 5-25 5-33 17-34 19-25 19-14 21-6 17 4 12 15-13 16-19 2Z') + ink('M-19-2L-29-14-24 6Z') + ink('M7-31C5-38 10-38 11-34 12-40 17-38 16-33Z')
    + ink('M18-25L26-21 18-19Z') + ink('M17-18C21-17 21-11 18-10Z') + gap('M11-26a2 2 0 1 1 4 0 2 2 0 1 1-4 0Z') + wings;
const inside = hen(gap('M-12-5C-6 1 3 0 7-6 7 6-8 8-12-5Z'));
const free = hen(limb([[-8, -8], [-26, -14], [-22, -34]], 6) + limb([[13, -8], [30, -4], [34, -22]], 6) + line([[-4, 11], [-6, 20]], 3) + line([[7, 11], [9, 20]], 3));
const feathers = [[-14, -4, -50], [0, -20, 10], [14, -2, 60], [2, 2, 95]].map(([x, y, turn]) => `<g transform="translate(${x} ${y}) rotate(${turn})">${ink('M0-9C5-6 5 5 0 9-5 5-5-6 0-9Z')}${gap('M-.6-5h1.200V9h-1.200z')}</g>`).join('');

function art() {
    const segments = {
        'chick-r': at(420, 222, flying), 'chick-k': at(94, 150, flying, -1), splat: at(26, 268, feathers),
        'hen-in': at(44, 58, inside), 'hen-out': at(160, 54, free),
    };
    LOWER_X.forEach((x, p) => {
        segments[`chick-l-${p}`] = at(x, LOWER_Y, standing);
        segments[`rat-l-${p}`] = at(x, LOWER_Y, rat, -1);
        if (p === 5) return;
        segments[`chick-j-${p}`] = at(x, AIR_Y, flying);
        segments[`bat-${p}`] = at(x, AIR_Y - 22, bat);
    });
    UPPER_X.forEach((x, p) => {
        segments[`chick-u-${p}`] = at(x, UPPER_Y, standing, -1);
        segments[`rat-u-${p}`] = at(x, UPPER_Y, rat);
        if (p > 0) segments[`chick-v-${p}`] = at(x, UPPER_Y - 32, flying, -1);
    });
    [264, 208, 144, 90].forEach((y, i) => { segments[`apple-${i + 1}`] = at(APPLE_X, y, apple); });
    KEYS.forEach(([x, y], i) => { segments[`key-${i}`] = line([[56, 82], [x, y - 14]], 1.5) + at(x, y, key); });
    [0, 1, 2, 3].forEach((i) => { segments[`lock-${i}`] = at(i % 2 ? 106 : 86, i < 2 ? 36 : 62, lock); });

    const rope = (x, from, to) => path(`M${x} ${from}V${to}`, 'none', '#c9a15f', 5) + path(`M${x} ${to - 7}V${to}`, 'none', '#a77f42', 8);
    const beam = (x, w) => `<rect x="${x}" y="${UPPER_Y + 1}" width="${w}" height="8" fill="#9c6b43"/>`;
    const planks = [80, 160, 240, 320, 400].map((x) => path(`M${x} 0V277`, 'none', '#e9cfa2', 2)).join('');
    const print = `
        <rect width="480" height="300" fill="#f3dfb8"/>${planks}
        ${path('M280 118V84C280 60 340 60 340 84V118Z', '#bfe0ea')}${ellipse(322, 88, 9, 9, '#fff3c4')}${path('M280 118V84C280 60 340 60 340 84V118ZM310 66V118M280 94H340', 'none', '#c39a66', 4)}
        ${path('M0 6H124V80H0Z', '#f8ecce')}${path('M0 6H124M0 80H124M124 6V80M72 6V80', 'none', '#9c6b43', 5)}
        ${path('M12 8V78M28 8V78M44 8V78M60 8V78', 'none', '#dcbf8c', 2.5)}
        ${path('M126 76H196', 'none', '#9c6b43', 5)}
        ${path(`M${APPLE_X} 62V74`, 'none', '#a77f42', 3)}${path('M206 60H258', 'none', '#9c6b43', 5)}
        ${rope(132, 168, 200)}${rope(276, 168, 200)}${rope(420, 122, 268)}
        ${beam(96, 122)}${beam(246, 162)}${beam(432, 48)}
        <rect y="277" width="480" height="23" fill="#b98a55"/>${path('M0 278H480', 'none', '#9c6b43', 3)}
        ${path('M440 277C442 246 480 244 480 246V277Z', '#e6bf5e')}${path('M452 262L470 254M456 272L476 266M448 274L458 256', 'none', '#cf9f3e', 2)}`;
    return { print, segments, score: [270, 12], misses: [386, 12] };
}

export default {
    id: 'free-range',
    name: 'Free Range',
    tagline: 'A barn, a hen behind four locks, and a chick who can climb.',
    like: { name: 'Donkey Kong Jr.', year: 1982 },
    pad: 'arrows',
    plate: '#a4552f',
    missMark: at(12, 27, `<g transform="scale(.62)">${standing}</g>`),
    how: [
        'Run right, climb the long rope, and run left along the top floor. Then leap for the key when it swings close.',
        'Jump over rats, or hang from a short rope while they pass, for 1 point each. Come down when a bat comes.',
        'Jump under the apple to drop it. Rats on the top floor score 3, bats 6 and rats on the ground 9.',
        'A key scores from 5 to 20, and quicker is more. The fourth lock frees the hen for 20 more. Three misses end the game.',
    ],
    games: { a: 'A few bats', b: 'Twice the bats, and faster' },
    forgiven: 'All your misses are forgiven at 300 points. If you have none, every point counts double until you miss.',
    still: ['chick-j-1', 'rat-l-1', 'rat-l-4', 'rat-u-3', 'apple-4', 'key-0', 'hen-in', 'lock-1', 'lock-2', 'lock-3'],
    create: (options) => new FreeRange(options),
    art,
};
