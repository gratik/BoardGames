import { Game, wayThrough } from '../rules.js';
import { ink, gap, ellipse, line, limb, path, LOWER } from '../lcd.js';

// Inside a tall clock. Cogs slide out of the walls and back in again, one on the left and one on the right of
// each of six storeys, and a vole hops up them to the cheese before the clock strikes.
const STOREYS = 6;
const TOP = STOREYS + 1;
const ROUND = 7;
const HOURS = 8;
const HOUR = 3;
const SIDES = ['l', 'r'];

/** Whether a cog is out at a time. */
const out = (cog, t) => (t + cog.phase) % ROUND < cog.out;

const look = (tower) => ({
    moves: [0, 'l', 'r'],
    step: ({ floor, side, t }, move) => {
        const to = move ? { floor: floor + 1, side: move } : { floor, side };
        if (to.floor === TOP) return { floor: TOP, side: 'l', t: 0 };
        const stands = (time) => to.floor === 0 || out(tower[to.floor - 1][to.side], time);
        return stands(t) && stands(t + 1) ? { ...to, t: (t + 1) % ROUND } : null;
    },
    done: ({ floor }) => floor === TOP,
    limit: 18,
});

class CheeseOClock extends Game {
    constructor(options) {
        super(options);
        this.t = 0;
        this.climbs = 0;
        this.build();
    }

    beatMs() { return this.pace(620, 330); }

    /** A new set of cogs that can be climbed from any moment. */
    build() {
        const stay = () => (this.rng() < Math.min(0.7, 0.15 + 0.08 * this.climbs + (this.mode === 'b' ? 0.2 : 0)) ? 4 : 5);
        do {
            this.tower = Array.from({ length: STOREYS }, () => Object.fromEntries(SIDES.map((s) => [s, { phase: Math.floor(this.rng() * ROUND), out: stay() }])));
        } while (Array.from({ length: ROUND }, (_, t) => wayThrough({ floor: 0, side: 'l', t }, look(this.tower))).includes(undefined));
        this.restart();
    }

    restart() {
        this.floor = 0;
        this.side = 'l';
        this.best = 0;
        this.left = HOURS * HOUR;
        this.eaten = false;
    }

    get cog() { return this.floor === 0 ? null : this.tower[this.floor - 1][this.side]; }

    beat() {
        this.t = (this.t + 1) % ROUND;
        this.eaten = false;
        this.left--;
        if (this.cog && !out(this.cog, this.t)) { this.miss(['fallen']); return; }
        if (this.left <= 0) { this.miss(['cuckoo']); return; }
        this.sounds.push('tick');
    }

    button(b) {
        this.floor++;
        this.side = b[0];
        if (this.floor === TOP) {
            this.point(5, 'home');
            this.climbs++;
            this.build();
            this.eaten = true;
            return;
        }
        if (!out(this.cog, this.t)) { this.miss(['fallen']); return; }
        this.point();
    }

    lit() {
        const blink = this.sinceBeat < this.beatMs() / 2;
        const cogs = this.tower.flatMap((storey, f) => SIDES.filter((s) => out(storey[s], this.t) && (out(storey[s], this.t + 1) || blink)).map((s) => `cog-${f + 1}-${s}`));
        const vole = this.missed.includes('fallen') ? [] : [this.floor === 0 ? 'vole-0' : `vole-${this.floor}-${this.side}`];
        return [...cogs, ...vole, this.eaten ? 'crumbs' : 'cheese', ...Array.from({ length: Math.ceil(this.left / HOUR) }, (_, i) => `hour-${i}`)];
    }

    advise() {
        const now = `${this.t} ${this.floor} ${this.side} ${this.climbs} ${this.misses}`;
        if (this.thought?.now !== now) this.thought = { now, move: wayThrough({ floor: this.floor, side: this.side, t: this.t }, look(this.tower)) };
        return { l: 'left', r: 'right' }[this.thought.move] ?? null;
    }
}

const at = (x, y, body) => `<g transform="translate(${x} ${y})">${body}</g>`;
/** The vole, feet on 0, looking right. */
const vole = ink('M-17 0C-24-14-16-28-3-29-2-40 8-44 16-38 26-34 28-27 25-24 18-20 13-20 11-19 15-10 13-4 12 0Z') + ink('M-3-34a7 7 0 1 1 12-6Z')
    + gap('M12-34h4v4h-4zM-8-4C-12-12-8-18-1-19-4-14-3-8 0-4Z') + ink('M23-29a3 3 0 1 0 6 0 3 3 0 1 0-6 0Z') + limb([[8, -16], [16, -14], [19, -19]], 4)
    + '<path class="stroke" stroke-width="3" d="M-15-3C-30 2-32-10-26-16"/>' + ink('M-14 0H0V3H-15ZM3 0H15V3H3Z');
const mirrored = (x, y, body) => `<g transform="translate(${x} ${y}) scale(-1 1)">${body}</g>`;
/** Half a cog wheel, flat side up, sticking out of the left wall. */
const cog = ink('M-62 0H36L38 8 30 10 31 18 22 17 19 25 11 21 4 28-2 22-12 27-16 20-26 22-28 14H-62Z') + gap('M-56 5H-30V9H-56ZM-10 4a8 8 0 1 0 16 0L3 4a5 5 0 1 1-10 0Z');
const cheese = ink('M-34 12V-4L20-24C30-20 34-10 34-4V12Z') + gap('M-28 0H28V6H-28ZM8-13a5 4 0 1 0 10 0 5 4 0 1 0-10 0ZM-8-8a3 2.500 0 1 0 6 0 3 2.500 0 1 0-6 0Z');

const FLOORS = [LOWER + 262, LOWER + 206, LOWER + 146, LOWER + 86, 262, 202, 142];
const SIDE_X = { l: 166, r: 314 };

function art() {
    const segments = { 'vole-0': at(240, FLOORS[0], vole), cheese: at(240, 84, cheese) };
    segments.crumbs = at(240, 84, ink('M-22 10a3 3 0 1 0 6 0 3 3 0 1 0-6 0ZM-6 8a4 4 0 1 0 8 0 4 4 0 1 0-8 0ZM12 10a3 3 0 1 0 6 0 3 3 0 1 0-6 0ZM2-2L8-12 12-10 7-1ZM-14-2L-22-10-18-13-10-4Z'));
    for (let f = 1; f <= STOREYS; f++) {
        for (const s of SIDES) {
            const put = s === 'l' ? at : mirrored;
            segments[`cog-${f}-${s}`] = put(SIDE_X[s], FLOORS[f] + 2, cog);
            segments[`vole-${f}-${s}`] = put(SIDE_X[s], FLOORS[f], vole);
        }
    }
    segments.fallen = `<g transform="translate(240 ${LOWER + 236}) rotate(180)">${vole}</g>` + line([[204, LOWER + 246], [192, LOWER + 236]], 4) + line([[276, LOWER + 246], [288, LOWER + 236]], 4) + line([[202, LOWER + 262], [188, LOWER + 262]], 4) + line([[278, LOWER + 262], [292, LOWER + 262]], 4);
    segments.cuckoo = at(408, 108, ink('M-20 10C-24-12-8-22 6-18 14-22 24-16 24-8L38-4 24 0C22 14 6 20-6 18L-30 26Z') + gap('M10-12h5v5h-5zM-10 2C-4 8 6 8 12 2L10 0C5 4-3 4-8 0Z')) + line([[446, 84], [458, 74]], 4) + line([[450, 104], [464, 104]], 4) + line([[446, 124], [458, 134]], 4);
    for (let i = 0; i < HOURS; i++) segments[`hour-${i}`] = `<g transform="translate(64 116) rotate(${-i * 45})">${ink('M-4-34H4L3-20H-3Z')}</g>`;

    const g = LOWER;
    const wood = '#8d5f43';
    const print = `
        <rect width="480" height="612" fill="#efe0c4"/>
        ${path(`M96 54H384V${g + 300}H96Z`, '#d8b98d')}${path(`M96 54H110V${g + 300}H96ZM370 54H384V${g + 300}H370Z`, wood)}
        ${path('M76 54L240 34 404 54V64H76Z', wood)}
        ${path('M196 98H284V108H196Z', wood)}
        ${ellipse(64, 116, 46, 46, wood)}${ellipse(64, 116, 39, 39, '#fbf3df')}${ellipse(64, 116, 5, 5, wood)}
        ${path('M376 74H456V146H376Z', wood)}${path('M384 82H448V138H384Z', '#5e3d2b')}
        ${path(`M240 122V${g + 116}`, 'none', '#c9a26e', 6)}${ellipse(240, g + 136, 26, 26, '#c08a3e')}${ellipse(240, g + 136, 17, 17, '#d9a857')}
        ${path(`M0 ${g + 264}H480V${g + 300}H0Z`, '#a9785a')}${path(`M0 ${g + 264}H480V${g + 270}H0Z`, wood)}
        ${path(`M14 ${g + 264}V${g + 176}H70V${g + 264}Z`, '#7f9a8c')}${path(`M20 ${g + 184}H64V${g + 214}H20ZM20 ${g + 222}H64V${g + 256}H20Z`, '#92ad9f')}
        ${path(`M416 ${g + 264}L424 ${g + 226}H452L460 ${g + 264}Z`, '#b9604a')}${path(`M438 ${g + 226}C424 ${g + 190} 414 ${g + 190} 410 ${g + 170}M438 ${g + 226}C440 ${g + 190} 438 ${g + 170} 442 ${g + 152}M438 ${g + 226}C452 ${g + 196} 460 ${g + 192} 466 ${g + 172}`, 'none', '#6f9366', 7)}`;
    return { print, segments, score: [26, 6], misses: [366, 7] };
}

export default {
    id: 'cheese-oclock',
    name: 'Cheese O’Clock',
    tagline: 'A vole, a tall clock, and cogs that won’t stay still.',
    screens: 2,
    plate: '#a5642f',
    missMark: `<g transform="translate(10 26) scale(0.62)">${vole}</g>`,
    how: [
        'Each press hops the vole up a storey, onto the left cog or the right one. There is no way back down.',
        'Cogs slide out of the walls and back in again. One that is about to go blinks.',
        'Each storey scores 1. From the sixth, hop either way to the cheese for 5 more, and a new set of cogs.',
        'Hop where there is no cog, or stay on one too long, and it’s a miss. So is being there when the dial runs out and the clock strikes. Three misses end the game.',
    ],
    games: { a: 'Slow and steady', b: 'Running fast' },
    still: ['vole-3-l', 'cog-3-l', 'cog-1-r', 'cog-2-l', 'cog-4-r', 'cog-5-l', 'cog-5-r', 'cog-6-r', 'cheese', 'hour-0', 'hour-1', 'hour-2', 'hour-3', 'hour-4'],
    create: (options) => new CheeseOClock(options),
    art,
};
