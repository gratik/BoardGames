import { Game, wayThrough } from '../rules.js';
import { ink, gap, ellipse, limb, path, LOWER } from '../lcd.js';

// Popcorn jumps out of a pan above the cinema. A hamster on the balcony and one in the stalls each have a bowl
// that holds three, and empty it at their own aisle: the left one upstairs, the right one downstairs. Places 0 to
// 4 are the five columns, and the aisle is one step past the end.
const X = [120, 180, 240, 300, 360];
const HOLDS = 3;
const FALL = [104, 138, 172, 210, LOWER + 26, LOWER + 62, LOWER + 98, LOWER + 134, LOWER + 176];
const WHO = {
    up: { row: 3, aisle: -1, low: -1, high: 4 },
    down: { row: 8, aisle: 5, low: 0, high: 5 },
};

/** The way ahead for one hamster. `corn` has the steps and columns still to come; `mine` must be caught. */
const look = (who) => {
    const { row, aisle, low, high } = WHO[who];
    const settle = (state) => {
        if (state.at === aisle) state.bowl = 0;
        const i = state.corn.findIndex((c) => c.step === row && c.at === state.at);
        if (i >= 0 && state.bowl < HOLDS) { state.corn.splice(i, 1); state.bowl++; }
        return state;
    };
    return {
        moves: [0, -1, 1],
        step: ({ at, bowl, corn }, move) => {
            if (at + move < low || at + move > high) return null;
            const now = settle({ at: at + move, bowl, corn: [...corn] });
            if (now.corn.some((c) => c.step === row && c.mine)) return null;
            now.corn = now.corn.filter((c) => c.step < row).map((c) => ({ ...c, step: c.step + 1 }));
            return settle(now);
        },
        done: ({ corn }) => !corn.some((c) => c.mine),
    };
};
const LOOK = { up: look('up'), down: look('down') };

class PopcornNight extends Game {
    constructor(options) {
        super(options);
        this.up = { at: 1, bowl: 0 };
        this.down = { at: 3, bowl: 0 };
        this.restart();
    }

    restart() {
        this.corn = [];
        this.rest = 1;
        this.happy = null;
    }

    beatMs() { return this.pace(500, 290); }

    /** What one hamster has to think about, with perhaps one more piece coming. */
    ahead(who, extra = []) {
        const corn = [...this.corn, ...extra].filter((c) => c.step <= WHO[who].row && (who === 'up' || c.for === 'down'))
            .map((c) => ({ at: c.at, step: c.step, mine: c.for === who }));
        return { ...this[who], corn };
    }

    beat() {
        this.happy = null;
        const last = FALL.length - 1;
        const lost = this.corn.find((c) => c.step === last);
        if (lost) { this.corn = this.corn.filter((c) => c !== lost); this.miss([`spilt-${lost.at}`]); return; }
        for (const c of this.corn) {
            c.step++;
            // Past the balcony it is up to the stalls, whoever it was meant for.
            if (c.step > WHO.up.row) c.for = 'down';
        }
        if (this.corn.length) this.sounds.push('tick');
        this.settle('up');
        this.settle('down');
        this.pop();
    }

    pop() {
        if (this.rest-- > 0 || this.corn.length >= this.crowd(1, 4)) return;
        const at = Math.floor(this.rng() * X.length);
        const order = this.rng() < 0.5 ? ['up', 'down'] : ['down', 'up'];
        // Each piece is one hamster's to catch, and only sets off if that hamster can get to it as well as the rest.
        const who = order.find((w) => {
            const piece = { at, step: 0, for: w };
            return ['up', 'down'].every((h) => wayThrough(this.ahead(h, [piece]), LOOK[h]) !== undefined || (h !== w && !this.corn.some((c) => c.for === h)));
        });
        if (!who) return;
        this.corn.push({ at, step: 0, for: who });
        this.rest = 1 + Math.floor(this.rng() * 3);
    }

    /** Catches what has come down to a hamster, and tips the bowl out at the aisle. */
    settle(who) {
        const hamster = this[who];
        const { row, aisle } = WHO[who];
        if (hamster.at === aisle && hamster.bowl > 0) {
            if (hamster.bowl === HOLDS) this.point(3, 'home');
            hamster.bowl = 0;
            this.happy = who;
        }
        const caught = this.corn.find((c) => c.step === row && c.at === hamster.at);
        if (!caught || hamster.bowl === HOLDS) return;
        this.corn = this.corn.filter((c) => c !== caught);
        hamster.bowl++;
        this.point();
    }

    button(b) {
        const who = b[0] === 'u' ? 'up' : 'down';
        const { low, high } = WHO[who];
        this[who].at = Math.max(low, Math.min(high, this[who].at + (b[1] === 'l' ? -1 : 1)));
        this.settle(who);
    }

    lit() {
        return [...['up', 'down'].flatMap((who) => [`${who}-${this[who].at + 1}`, ...Array.from({ length: this[who].bowl }, (_, n) => `${who}-bowl-${this[who].at + 1}-${n}`)]),
            ...this.corn.map((c) => `corn-${c.at}-${c.step}`), ...(this.happy ? [`cheer-${this.happy}`] : [])];
    }

    advise() {
        const now = `${this.beats} ${this.misses} ${this.up.at} ${this.up.bowl} ${this.down.at} ${this.down.bowl} ${this.corn.length}`;
        if (this.thought?.now === now) return this.thought.button;
        const wanted = ['up', 'down'].map((who) => {
            const mine = this.corn.filter((c) => c.for === who);
            let move = mine.length ? wayThrough(this.ahead(who), LOOK[who]) : 0;
            if (!mine.length && this[who].bowl > 1) move = Math.sign(WHO[who].aisle - this[who].at);
            return { move, wait: Math.min(99, ...mine.map((c) => WHO[who].row - c.step)), button: (who === 'up' ? 'u' : 'l') + (move < 0 ? 'l' : 'r') };
        }).filter((w) => w.move).sort((a, b) => a.wait - b.wait);
        this.thought = { now, button: wanted[0]?.button ?? null };
        return this.thought.button;
    }
}

const at = (x, y, body) => `<g transform="translate(${x} ${y})">${body}</g>`;
const corn = ink('M-9 3C-15-1-11-10-4-8-4-15 7-15 7-8 14-9 15 1 9 4 9 11-1 13-3 7-7 9-10 7-9 3Z') + gap('M-3-3C0-6 4-4 3 0L1 0C1-2-1-2-2-1Z');
const hamster = (hat) => ink('M-19 0C-25-20-16-34 0-34S25-20 19 0Z') + gap('M-10-4C-13-16-8-24 0-24S13-16 10-4Z')
    + ink('M-19-40C-19-54-10-60 0-60S19-54 19-40C19-32-19-32-19-40Z') + ink('M-19-52a6 6 0 1 1 9-6ZM19-52a6 6 0 1 0-9-6Z')
    + gap('M-9-50h4v4h-4zM5-50h4v4H5zM-15-42a5 4 0 1 0 10 0 5 4 0 1 0-10 0ZM5-42a5 4 0 1 0 10 0 5 4 0 1 0-10 0Z') + ink('M-15 0H-3V4H-16ZM15 0H3V4H16Z') + hat
    + limb([[-16, -26], [-27, -44], [-22, -66]], 5) + limb([[16, -26], [27, -44], [22, -66]], 5) + ink('M-25-80H25L18-64H-18Z') + gap('M-18-77H18L14-68H-14Z');
const bow = gap('M-8-32L0-28 8-32V-24L0-27-8-24Z');
const tie = gap('M-3-32H3L4-16 0-12-4-16Z');

function art() {
    const segments = {};
    const floor = { up: 292, down: LOWER + 262 };
    for (const who of ['up', 'down']) {
        for (let p = WHO[who].low; p <= WHO[who].high; p++) {
            const x = p < 0 ? 52 : p > 4 ? 428 : X[p];
            segments[`${who}-${p + 1}`] = at(x, floor[who], hamster(who === 'up' ? bow : tie));
            if (p === WHO[who].aisle) continue;
            for (let n = 0; n < HOLDS; n++) segments[`${who}-bowl-${p + 1}-${n}`] = at(x - 13 + n * 13, floor[who] - 84, `<g transform="scale(0.62)">${corn}</g>`);
        }
    }
    X.forEach((x, c) => {
        FALL.forEach((y, step) => { segments[`corn-${c}-${step}`] = at(x, y - (step === 3 || step === 8 ? 14 : 0), corn); });
        segments[`spilt-${c}`] = at(x, LOWER + 280, `<g transform="translate(-14 0) scale(0.7)">${corn}</g><g transform="translate(6 5) scale(0.8)">${corn}</g><g transform="translate(20 -3) scale(0.55)">${corn}</g>`);
    });
    const cheer = ink('M-16-8L-24-20-19-22-11-12ZM16-8L24-20 19-22 11-12ZM-3-12V-26H3V-12Z');
    segments['cheer-up'] = at(28, 196, cheer);
    segments['cheer-down'] = at(452, LOWER + 164, cheer);

    const g = LOWER;
    const seat = (x, y, colour) => path(`M${x - 18} ${y}V${y - 26}C${x - 18} ${y - 38} ${x + 18} ${y - 38} ${x + 18} ${y - 26}V${y}Z`, colour);
    const print = `
        <rect width="480" height="300" fill="#a994c0"/>${path('M0 0H480V50H0Z', '#efe3cf')}${path('M0 50H480V56H0Z', '#c8a24e')}
        ${path('M150 62H330L318 88H162Z', '#9aa3ab')}${path('M150 58H330V66H150Z', '#c3cad0')}${path('M330 68H392V75H330Z', '#5b4334')}
        ${path('M0 56H34C30 130 40 190 26 300H0ZM480 56H446C450 130 440 190 454 300H480Z', '#a63f4d')}
        ${path('M88 96C80 150 90 200 84 262H396C390 200 400 150 392 96Z', '#efe9f3')}
        ${path('M0 292H480V300H0Z', '#c8a24e')}
        <rect y="${g}" width="480" height="300" fill="#b7a3cb"/>${path(`M0 ${g}H480V${g + 12}H0Z`, '#c8a24e')}
        ${path(`M84 ${g + 24}H396V${g + 190}H84Z`, '#efe9f3')}
        ${[60, 420].map((x) => path(`M${x - 16} ${g + 40}h32v58h-32z`, '#8b6fa3')).join('')}
        ${path(`M0 ${g + 262}H480V${g + 300}H0Z`, '#3b2d4b')}
        ${[36, 78, 120, 162, 204, 246, 288, 330, 372, 414, 456].map((x) => seat(x, g + 304, '#a63f4d')).join('')}`;
    return { print, segments, score: [26, 10], misses: [366, 11] };
}

export default {
    id: 'popcorn-night',
    name: 'Popcorn Night',
    tagline: 'The pan has no lid, the film has started, and two hamsters have a bowl each.',
    screens: 2,
    pad: 'rows',
    plate: '#8c3a4a',
    missMark: `<g transform="translate(12 16)">${corn}</g>`,
    how: [
        'The upper buttons move the hamster on the balcony, the lower ones the hamster in the stalls.',
        'Catch the popcorn in either bowl for 1 point. What the balcony lets by can still be caught downstairs.',
        'A bowl holds three. Empty it at the hamster’s own aisle: far left upstairs, far right downstairs. A full bowl is worth 3 more.',
        'Popcorn on the floor is a miss, and a full bowl can’t catch any. Three misses end the game.',
    ],
    games: { a: 'A quiet matinée', b: 'Opening night' },
    still: ['up-2', 'up-bowl-2-0', 'up-bowl-2-1', 'down-4', 'down-bowl-4-0', 'corn-2-1', 'corn-4-2', 'corn-0-0', 'corn-1-5', 'corn-3-6'],
    create: (options) => new PopcornNight(options),
    art,
};
