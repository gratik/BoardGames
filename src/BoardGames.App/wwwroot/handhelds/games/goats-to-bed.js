import { Game } from '../rules.js';
import { ink, gap, ellipse, line, limb, path } from '../lcd.js';

// Three bunks with no walls at the ends, and goats who climb from one to another. A goose on the left and a pig on
// the right hold a pillow in the way. A goat's whole walk, false starts and all, is made when it sets off, so there
// is always time to be there.
const EDGE = 4;
const MIDDLE = 2;
const FLOOR = [282, 200, 118]; // the lowest bunk first
const COLUMN = [122, 181, 240, 299, 358];

const end = (goat) => goat.path.at(-1);
const sideOf = (goat) => (end(goat).c === 0 ? 'l' : 'r');

class GoatsToBed extends Game {
    constructor(options) {
        super(options);
        this.l = 0;
        this.r = 0;
        this.restart();
    }

    restart() {
        this.goats = [];
        for (const r of this.mode === 'b' ? [0, 1, 2] : [0, 2]) {
            const goat = { path: [{ r, c: MIDDLE }], safe: false };
            this.goats.push(goat);
            this.setOff(goat);
        }
    }

    // Three goats are slower than two.
    beatMs() { return this.mode === 'b' ? this.pace(600, 190) : this.pace(470, 150); }

    beat() {
        const loose = this.goats.find((g) => g.path.length === 1 && !g.safe);
        if (loose) {
            this.goats = this.goats.filter((g) => g !== loose);
            this.miss([`out-${sideOf(loose)}-${end(loose).r}`]);
            return;
        }
        for (const g of this.goats) {
            if (g.safe) this.setOff(g);
            g.path.shift();
        }
        this.sounds.push('tick');
        this.turnBack();
    }

    /** Finds a goat a walk to an edge. The more tries it takes, the longer the goat stands about first. */
    setOff(goat) {
        goat.safe = false;
        const others = this.goats.filter((g) => g !== goat);
        const inTime = (path) => others.every((g) => g.safe || sideOf(g) !== sideOf({ path })
            || Math.abs(g.path.length - path.length) > Math.abs(end(g).r - path.at(-1).r));
        const clear = (path) => others.every((g) => path.every((p, k) => !g.path[k] || p.r !== g.path[k].r || p.c !== g.path[k].c));
        for (let tries = 0; ; tries++) {
            const path = this.walk(goat.path[0], Math.floor(tries / 10));
            if (!inTime(path) || (tries < 200 && !clear(path))) continue;
            goat.path = path;
            return;
        }
    }

    /** By way of the middle, where it may climb a bunk up or down, perhaps with a false start, and out to an edge. */
    walk({ r, c }, wait) {
        const path = [{ r, c }];
        const go = (to) => { while (path.at(-1).c !== to) path.push({ r, c: path.at(-1).c + Math.sign(to - path.at(-1).c) }); };
        go(MIDDLE);
        for (let k = 0; k < wait; k++) path.push({ r, c: MIDDLE });
        while (this.rng() < (this.mode === 'b' ? 0.5 : 0.25)) {
            go(this.pick([1, EDGE - 1]));
            go(MIDDLE);
        }
        const way = this.pick([-1, 0, 1]);
        if (way !== 0 && r + way >= 0 && r + way < FLOOR.length) {
            r += way;
            path.push({ r, c: MIDDLE });
        }
        go(this.pick([0, EDGE]));
        return path;
    }

    /** A goat at the edge turns round once there is a pillow in front of it. */
    turnBack() {
        for (const g of this.goats) {
            if (g.safe || g.path.length > 1 || this[sideOf(g)] !== end(g).r) continue;
            g.safe = true;
            this.point(2);
        }
    }

    button(b) {
        this[b[1]] = Math.max(0, Math.min(2, this[b[1]] + (b[0] === 'u' ? 1 : -1)));
        this.turnBack();
    }

    lit() {
        const heads = this.goats.map((g) => {
            const { r, c } = g.path[0];
            const next = g.path.find((p) => p.c !== c)?.c ?? (c === 0 ? -1 : EDGE + 1);
            return `head-${r}-${c}-${(next > c) !== g.safe ? 'r' : 'l'}`;
        });
        return [`goose-${this.l}`, `pig-${this.r}`, ...this.goats.map((g) => `goat-${g.path[0].r}-${g.path[0].c}`), ...heads];
    }

    advise() {
        const wanted = this.goats.filter((g) => !g.safe).sort((a, b) => a.path.length - b.path.length);
        const go = ['l', 'r'].map((side) => ({ side, goat: wanted.find((g) => sideOf(g) === side) }))
            .filter(({ side, goat }) => goat && end(goat).r !== this[side])
            .sort((a, b) => a.goat.path.length - b.goat.path.length)[0];
        return go ? (end(go.goat).r > this[go.side] ? 'u' : 'l') + go.side : null;
    }
}

const at = (x, y, body, flip = 1) => `<g transform="translate(${x} ${y}) scale(${flip} 1)">${body}</g>`;

/** A goat's body and legs, the same from either side, feet at the origin. */
const body = ink('M-17-30C-16-37-8-37 0-36 8-37 16-37 17-30L16-19C10-15-10-15-16-19Z') + gap('M-8-30C-3-32 4-32 8-29L6-26C2-28-3-28-7-26Z')
    + line([[-12, -20], [-13, -3]], 4) + line([[-5, -18], [-4, -3]], 4) + line([[5, -18], [4, -3]], 4) + line([[12, -20], [13, -3]], 4)
    + ink('M-17-4H-10V0H-17ZM-7-4H0V0H-7ZM1-4H8V0H1ZM10-4H17V0H10Z');
/** Its head and neck, looking right. */
const head = ink('M8-33L14-48 24-42 19-28Z') + ink('M12-50C16-56 24-55 27-50L34-44C35-40 32-38 28-38L18-39C12-41 11-46 12-50Z') + gap('M21-49h3.500v3.500H21z')
    + limb([[16, -52], [14, -60], [6, -61]], 3.5) + ink('M12-49L3-46 11-43Z') + ink('M26-39L31-38 27-30Z');
/** A goat over the edge and off. */
const loose = `<g transform="rotate(-16)">${body}${head}</g>`;

const pillow = ink('M20-50C25-46 33-46 38-50 41-49 42-46 40-43 38-32 38-22 40-12 42-9 41-6 38-5 33-9 25-9 20-5 17-6 16-9 18-12 20-22 20-32 18-43 16-46 17-49 20-50Z')
    + gap('M24-41h2.500V-15H24zM31-41h2.500V-15H31z');
const nightcap = ink('M-12-56C-10-68 2-72 10-66 2-68-8-70-17-60a4 4 0 1 1-4 1C-18-68-8-76 4-72 11-69 13-62 12-56Z') + gap('M-10-59.500H10V-57H-10Z');
/** The goose, with a pillow held out to the right. */
const goose = ink('M-16-26C-22-30-24-26-27-30-26-20-22-9-10-7H6C15-10 17-22 9-29 3-33-10-32-16-26Z') + gap('M-14-21C-8-27 2-26 6-21 2-15-8-14-14-21Z')
    + ink('M-4-28C-3-38-8-44-8-50-8-58 10-59 11-50 11-43 7-40 9-28Z') + gap('M2-51.500h3.500v3.500H2z') + ink('M10-52L22-47 10-44Z')
    + nightcap + line([[-5, -8], [-6, -2]], 3.5) + line([[4, -8], [4, -2]], 3.5) + ink('M-11-2H0V0H-11ZM1-2H12V0H1Z') + limb([[0, -24], [12, -18], [20, -24]], 5) + pillow;
/** The pig, also looking right. */
const pig = ink('M-15-10C-18-24-12-33 0-33 12-33 15-22 12-10 10-3-13-3-15-10Z') + gap('M-3-12C-6-20 0-27 6-26 10-22 9-14 6-10Z')
    + ink('M-13-44C-13-54-6-58 1-58 10-58 15-52 14-43 13-34 5-31-1-31-9-32-13-37-13-44Z') + ink('M-11-52L-16-61-4-57Z') + gap('M-2-49h3.500v3.500H-2zM8-49h3.500v3.500H8z')
    + gap('M2-43C3-46 14-46 15-42 14-37 3-37 2-43Z') + ink('M5-43h2.500v3.500H5zM10-43h2.500v3.500H10z')
    + nightcap + ink('M-13-7H-2V0H-13ZM2-7H12V0H2Z') + limb([[0, -26], [11, -18], [20, -24]], 5) + line([[-14, -16], [-19, -19], [-17, -23]], 2.5) + pillow;

function art() {
    const segments = {};
    FLOOR.forEach((y, row) => {
        COLUMN.forEach((x, c) => {
            segments[`goat-${row}-${c}`] = at(x, y, body);
            segments[`head-${row}-${c}-r`] = at(x, y, head);
            segments[`head-${row}-${c}-l`] = at(x, y, head, -1);
        });
        segments[`goose-${row}`] = at(44, y, goose);
        segments[`pig-${row}`] = at(436, y, pig, -1);
        segments[`out-l-${row}`] = at(48, y - 6, loose, -1);
        segments[`out-r-${row}`] = at(432, y - 6, loose);
    });
    const bunk = (y, quilt) => path(`M96 ${y}H384V${y + 9}H96Z`, '#a8764c') + path(`M150 ${y}H330V${y + 5}H150Z`, quilt)
        + path(`M0 ${y}H78V${y + 6}H0ZM402 ${y}H480V${y + 6}H402Z`, '#c29a6c');
    const stars = [[150, 30], [186, 20], [296, 24], [330, 38]].map(([x, y]) => path(`M${x} ${y - 5}l1.500 3.500 3.500 1.500-3.500 1.500-1.500 3.500-1.500-3.500-3.500-1.500 3.500-1.500z`, '#fff3c4')).join('');
    const print = `
        <rect width="480" height="300" fill="#e6e1f2"/>
        ${path('M96 300V52Q240-26 384 52V300Z', '#f5ecd8')}
        ${path('M206 40q34-34 68 0z', '#a9b7dd')}${ellipse(240, 32, 8, 8, '#fff3c4')}
        ${stars}
        ${path('M92 46H100V300H92ZM380 46H388V300H380Z', '#a8764c')}
        ${bunk(FLOOR[0], '#d98b7a')}${bunk(FLOOR[1], '#86b3a0')}${bunk(FLOOR[2], '#d9b45f')}`;
    return { print, segments, score: [18, 12], misses: [390, 12] };
}

export default {
    id: 'goats-to-bed',
    name: 'Goats to Bed',
    tagline: 'Three bunks, goats who aren’t tired, and two pillows to stop them.',
    like: { name: 'Lion', year: 1981 },
    pad: 'lifts',
    plate: '#5c5f9e',
    missMark: `<g transform="translate(2 34) scale(0.62)">${head}</g>`,
    how: [
        'The goose looks after the left end of the bunks and the pig the right. Each goes up and down.',
        'Hold a pillow in front of a goat at the end of a bunk, and it turns round. That scores 2.',
        'Goats climb from bunk to bunk in the middle, and some only pretend to run for it.',
        'No pillow, and the goat is off into the night. Three goats out end the game.',
    ],
    games: { a: 'Two quick goats', b: 'Three slower goats who like to pretend' },
    still: ['goose-1', 'pig-2', 'goat-1-0', 'head-1-0-l', 'goat-2-3', 'head-2-3-r', 'goat-0-2', 'head-0-2-r'],
    create: (options) => new GoatsToBed(options),
    art,
};
