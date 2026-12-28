import { Game } from '../rules.js';
import { ink, gap, ellipse, line, limb, path } from '../lcd.js';

// Three bunks, one goat in each, and no walls at the ends. A goose on the left and a pig on the right hold
// a pillow in the way. A goat's whole walk is made when it sets off, so there is always time to be there.
const EDGE = 4;
const MIDDLE = 2;
const FLOOR = [282, 200, 118]; // the lowest bunk first
const COLUMN = [122, 181, 240, 299, 358];
const NAP = 4;

const sideOf = (goat) => (goat.path.at(-1) === 0 ? 'l' : 'r');

class GoatsToBed extends Game {
    constructor(options) {
        super(options);
        this.l = 0;
        this.r = 0;
        this.naps = [];
        this.restart();
    }

    restart() {
        this.goats = [];
        this.rest = 0;
    }

    beatMs() { return this.pace(620, 240); }

    beat() {
        const loose = this.goats.find((g) => !g.bed && g.path.length === 1 && !g.safe);
        if (loose) {
            this.goats = this.goats.filter((g) => g !== loose);
            this.miss([`out-${sideOf(loose)}-${loose.row}`]);
            return;
        }
        this.naps = this.naps.map((n) => ({ ...n, left: n.left - 1 })).filter((n) => n.left > 0);
        for (const g of this.goats) if (g.path.length > 1) g.path.shift();
        for (const g of this.goats.filter((x) => x.safe)) this.setOff(g);
        const asleep = this.goats.filter((g) => g.bed && g.path.length === 1);
        for (const g of asleep) {
            this.naps.push({ row: g.row, left: NAP });
            this.point(5, 'home');
        }
        this.goats = this.goats.filter((g) => !asleep.includes(g));
        if (this.goats.length) this.sounds.push('tick');
        this.arrive();
        this.turnBack();
    }

    arrive() {
        if (this.rest-- > 0 || this.goats.length >= this.crowd(2, 3)) return;
        const free = [0, 1, 2].filter((row) => ![...this.goats, ...this.naps].some((g) => g.row === row));
        if (free.length === 0) return;
        const goat = { row: this.pick(free), path: [MIDDLE], turns: 3 + Math.floor(this.rng() * 4), safe: false };
        this.goats.push(goat);
        goat.path = this.walk(goat, MIDDLE, this.pick([0, EDGE]), true);
        this.rest = 2 + Math.floor(this.rng() * 3);
    }

    /** A goat that was turned back walks on, or to the middle to lie down. */
    setOff(goat) {
        const from = goat.path[0];
        goat.safe = false;
        if (--goat.turns <= 0) {
            goat.bed = true;
            goat.path = from === 0 ? [1, MIDDLE] : [EDGE - 1, MIDDLE];
            return;
        }
        const changesMind = this.mode === 'b' && this.rng() < 0.45;
        goat.path = changesMind ? this.walk(goat, from, from, false, this.pick([2, 3])) : this.walk(goat, from, EDGE - from, false);
    }

    /** The places from here to an edge, by way of a turn `out` steps off if it is the same edge. It dawdles until the pillow has time to get there. */
    walk(goat, from, to, standing, out = 0) {
        const way = Math.sign(to - from) || (from === 0 ? 1 : -1);
        const places = standing ? [from] : [];
        for (let k = 1; k <= out; k++) places.push(from + way * k);
        if (out > 0) for (let k = out - 1; k >= 0; k--) places.push(from + way * k);
        else for (let c = from + way; c !== to + way; c += way) places.push(c);
        const others = this.goats.filter((g) => g !== goat && !g.bed && !g.safe && g.path.at(-1) === to);
        while (!others.every((g) => Math.abs(g.path.length - places.length) > Math.abs(g.row - goat.row))) places.splice(1, 0, places[0]);
        return places;
    }

    /** A goat at the edge turns round once there is a pillow in front of it. */
    turnBack() {
        for (const g of this.goats) {
            if (g.bed || g.safe || g.path.length > 1 || this[sideOf(g)] !== g.row) continue;
            g.safe = true;
            this.point();
        }
    }

    button(b) {
        this[b[1]] = Math.max(0, Math.min(2, this[b[1]] + (b[0] === 'u' ? 1 : -1)));
        this.turnBack();
    }

    lit() {
        const heads = this.goats.map((g) => {
            const next = g.path.find((c) => c !== g.path[0]) ?? (g.path[0] === 0 ? -1 : EDGE + 1);
            const right = next > g.path[0] !== g.safe;
            return `head-${g.row}-${g.path[0]}-${right ? 'r' : 'l'}`;
        });
        const drowsy = [...this.goats.filter((g) => g.bed || g.turns === 1), ...this.naps];
        return [`goose-${this.l}`, `pig-${this.r}`, ...this.goats.map((g) => `goat-${g.row}-${g.path[0]}`), ...heads,
            ...this.naps.map((n) => `asleep-${n.row}`), ...drowsy.map((g) => `yawn-${g.row}`)];
    }

    advise() {
        const wanted = this.goats.filter((g) => !g.bed && !g.safe).sort((a, b) => a.path.length - b.path.length);
        const go = ['l', 'r'].map((side) => ({ side, goat: wanted.find((g) => sideOf(g) === side) }))
            .filter(({ side, goat }) => goat && goat.row !== this[side])
            .sort((a, b) => a.goat.path.length - b.goat.path.length)[0];
        return go ? (go.goat.row > this[go.side] ? 'u' : 'l') + go.side : null;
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
const asleep = ink('M-26-14C-24-24-8-26 4-24 18-23 26-14 24-4L20 0H-24C-29-4-28-10-26-14Z') + gap('M-14-17C-6-20 4-19 10-15L8-12C2-15-6-15-12-13Z')
    + ink('M14-16C18-24 28-24 32-18L40-10C41-5 37-2 32-2H20C13-4 11-10 14-16Z') + gap('M24-13q3.500 4 7 0v2.200q-3.500 4-7 0z') + limb([[19, -20], [16, -29], [8, -29]], 3.5) + ink('M17-15L9-10 17-7Z');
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

const zed = (x, y, s) => ink(`M${x} ${y}h${s}v${s * 0.25}l${-s * 0.6} ${s * 0.5}h${s * 0.6}v${s * 0.25}h${-s}v${-s * 0.25}l${s * 0.6} ${-s * 0.5}h${-s * 0.6}z`);

function art() {
    const segments = {};
    FLOOR.forEach((y, row) => {
        COLUMN.forEach((x, c) => {
            segments[`goat-${row}-${c}`] = at(x, y, body);
            segments[`head-${row}-${c}-r`] = at(x, y, head);
            segments[`head-${row}-${c}-l`] = at(x, y, head, -1);
        });
        segments[`asleep-${row}`] = at(240, y, asleep);
        segments[`yawn-${row}`] = zed(206, y - 64, 9) + zed(219, y - 71, 12);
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
    tagline: 'Three bunks, three goats who aren’t tired, and two pillows to stop them.',
    like: { name: 'Lion', year: 1981 },
    pad: 'lifts',
    plate: '#5c5f9e',
    missMark: `<g transform="translate(2 34) scale(0.62)">${head}</g>`,
    how: [
        'The goose looks after the left end of the bunks and the pig the right. Each goes up and down.',
        'Hold a pillow in front of a goat at the end of its bunk, and it turns round. That scores 1.',
        'Turn a goat back often enough and it yawns, lies down in the middle and falls asleep for 5 points.',
        'No pillow, and the goat is off into the night. Three goats out end the game.',
    ],
    games: { a: 'Goats walk from end to end', b: 'Goats change their minds halfway' },
    still: ['goose-1', 'pig-2', 'goat-1-0', 'head-1-0-l', 'goat-2-3', 'head-2-3-r', 'asleep-0', 'yawn-0'],
    create: (options) => new GoatsToBed(options),
    art,
};
