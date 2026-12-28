import { Game, wayThrough } from '../rules.js';
import { ink, gap, ellipse, line, limb, path, LOWER } from '../lcd.js';

// Waves roll down five strips of beach. Where one has washed over the sand it leaves a shell behind. The crab
// must be out of the way of the water and there for the shell before the gull is.
const X = [64, 152, 240, 328, 416];
const ROLL = [92, 140, 190, 242, LOWER + 40, LOWER + 96];
const WASH = ROLL.length;
const LASTS = 6;

/** One beat. A wave has `step`; a shell has `left`, the beats before the gull takes it. */
function ebb({ crab, waves, shells }) {
    const rolled = waves.map((w) => ({ ...w, step: w.step + 1 }));
    const washed = rolled.find((w) => w.step === WASH && w.at === crab);
    const older = shells.map((s) => ({ ...s, left: s.left - 1 }));
    const stolen = older.find((s) => s.left < 0);
    const fresh = rolled.filter((w) => w.step > WASH).map((w) => ({ at: w.at, star: w.star, left: LASTS }));
    const all = [...older, ...fresh];
    return {
        state: { crab, waves: rolled.filter((w) => w.step <= WASH), shells: all.filter((s) => s.at !== crab) },
        found: all.filter((s) => s.at === crab),
        lost: washed ? `washed-${crab}` : stolen ? `gull-${stolen.at}` : null,
    };
}

const LOOK = {
    moves: [0, -1, 1],
    step: (state, move) => {
        const crab = state.crab + move;
        if (crab < 0 || crab >= X.length || state.waves.some((w) => w.step === WASH && w.at === crab)) return null;
        const after = ebb({ ...state, crab, shells: state.shells.filter((s) => s.at !== crab) });
        return after.lost ? null : after.state;
    },
    done: (state) => !state.waves.length && !state.shells.length,
};

class LowTide extends Game {
    constructor(options) {
        super(options);
        this.crab = 1;
        this.restart();
    }

    restart() {
        this.waves = [];
        this.shells = [];
        this.rest = 1;
    }

    get state() { return { crab: this.crab, waves: this.waves, shells: this.shells }; }

    beatMs() { return this.pace(460, 200); }

    beat() {
        const { state, found, lost } = ebb(this.state);
        if (lost) {
            if (lost.startsWith('washed')) this.waves = this.waves.filter((w) => w.at !== this.crab);
            this.miss([lost]);
            return;
        }
        this.waves = state.waves;
        this.shells = state.shells;
        if (this.waves.length) this.sounds.push('tick');
        this.keep(found);
        this.roll();
    }

    keep(found) { for (const s of found) this.point(s.star ? 5 : 1, s.star ? 'home' : 'point'); }

    roll() {
        if (this.rest-- > 0 || this.waves.length + this.shells.length >= this.crowd(1, 5)) return;
        const free = X.map((_, i) => i).filter((i) => ![...this.waves, ...this.shells].some((t) => t.at === i));
        if (!free.length) return;
        const wave = { at: this.pick(free), step: 0, star: this.rng() < 0.1 };
        // Only a wave that leaves the crab time for everything, a step a beat.
        if (wayThrough({ ...this.state, waves: [...this.waves, wave] }, LOOK) === undefined) return;
        this.waves.push(wave);
        this.rest = 1 + Math.floor(this.rng() * 3);
    }

    button(b) {
        const to = this.crab + (b === 'left' ? -1 : 1);
        if (to < 0 || to >= X.length) return;
        this.crab = to;
        const wave = this.waves.find((w) => w.step === WASH && w.at === to);
        if (wave) {
            this.waves = this.waves.filter((w) => w !== wave);
            this.miss([`washed-${to}`]);
            return;
        }
        this.keep(this.shells.filter((s) => s.at === to));
        this.shells = this.shells.filter((s) => s.at !== to);
    }

    lit() {
        const washed = this.missed.some((m) => m.startsWith('washed'));
        return [...(washed ? [] : [`crab-${this.crab}`]),
            ...this.waves.map((w) => (w.step === WASH ? `wash-${w.at}` : `wave-${w.at}-${w.step}`)),
            // A shell the gull has its eye on blinks for its last beats.
            ...this.shells.filter((s) => s.left > 2 || this.sinceBeat < this.beatMs() / 2).map((s) => `${s.star ? 'star' : 'shell'}-${s.at}`)];
    }

    advise() {
        const now = `${this.beats} ${this.crab} ${this.misses}`;
        if (this.thought?.now !== now) this.thought = { now, move: this.waves.length || this.shells.length ? wayThrough(this.state, LOOK) : 0 };
        return { '-1': 'left', 1: 'right' }[this.thought.move] ?? null;
    }
}

/** A breaker, wider the nearer it is. */
const wave = (x, y, size) => `<g transform="translate(${x} ${y}) scale(${size})">`
    + ink('M-40 14C-38-6-22-20-4-18 10-17 16-6 10 2 7 6 1 5 1 1-6 2-6 11 4 13 16 15 24 4 40 14L36 20H-36Z')
    + gap('M-30 12C-26 0-18-8-8-10L-7-7C-16-5-22 2-25 12ZM14 14C20 11 26 12 31 15L29 17H15Z') + '</g>';

const wash = (x, y) => ink(`M${x - 40} ${y - 74}H${x + 40}C${x + 36} ${y - 50} ${x + 42} ${y - 24} ${x + 36} ${y + 4} ${x + 30} ${y + 16} ${x + 20} ${y + 6} ${x + 12} ${y + 12} ${x + 4} ${y + 20} ${x - 6} ${y + 8} ${x - 14} ${y + 13} ${x - 24} ${y + 19} ${x - 32} ${y + 14} ${x - 36} ${y + 4} ${x - 42} ${y - 24} ${x - 36} ${y - 50} ${x - 40} ${y - 74}Z`)
    + gap(`M${x - 26} ${y - 60}h4v36h-4zM${x - 8} ${y - 46}h4v40h-4zM${x + 10} ${y - 62}h4v34h-4zM${x + 24} ${y - 40}h4v34h-4zM${x - 28} ${y - 10}a4 4 0 1 0 8 0 4 4 0 1 0-8 0ZM${x + 4} ${y - 6}a3 3 0 1 0 6 0 3 3 0 1 0-6 0Z`);

const crab = (x, y) => `<g transform="translate(${x} ${y})">`
    + limb([[-18, 2], [-34, 0], [-32, -16]], 5) + limb([[18, 2], [34, 0], [32, -16]], 5)
    + ink('M-40-18C-42-32-28-36-24-28L-32-24-23-20C-26-10-38-10-40-18ZM40-18C42-32 28-36 24-28L32-24 23-20C26-10 38-10 40-18Z')
    + ink('M-25 6C-25-10 25-10 25 6 25 17 12 21 0 21S-25 17-25 6Z') + line([[-8, -4], [-9, -14]], 4) + line([[8, -4], [9, -14]], 4)
    + ink('M-14-17a5 5 0 1 0 10 0 5 5 0 1 0-10 0ZM4-17a5 5 0 1 0 10 0 5 5 0 1 0-10 0Z') + gap('M-10-18h3v3h-3zM7-18h3v3H7zM-9 8C-4 13 4 13 9 8L10 10C5 16-5 16-10 10Z')
    + limb([[-18, 15], [-28, 18], [-30, 27]], 4) + limb([[18, 15], [28, 18], [30, 27]], 4) + limb([[-10, 19], [-16, 23], [-17, 30]], 4) + limb([[10, 19], [16, 23], [17, 30]], 4) + '</g>';

function art() {
    const segments = {};
    const y = LOWER + 206;
    X.forEach((x, i) => {
        ROLL.forEach((at, step) => { segments[`wave-${i}-${step}`] = wave(x, at, 0.62 + step * 0.075); });
        segments[`wash-${i}`] = wash(x, y);
        segments[`crab-${i}`] = crab(x, y);
        segments[`washed-${i}`] = wash(x, y - 14) + `<g transform="rotate(180 ${x} ${y + 34})">${crab(x, y + 34)}</g>`;
        segments[`shell-${i}`] = `<g transform="translate(${x} ${LOWER + 262})">${ink('M-16 4C-18-10-8-18 0-18S18-10 16 4L5 12H-5Z') + gap('M-1.200-13h2.400V7H-1.200ZM-9-10L-7-11-3 6-5 7ZM9-10L7-11 3 6 5 7Z')}</g>`;
        segments[`star-${i}`] = `<g transform="translate(${x} ${LOWER + 260})">${ink('M0-20L6-7 20-6 9 3 13 17 0 9-13 17-9 3-20-6-6-7Z') + gap('M-2-8h4v4h-4zM-9-3h4v3h-4zM5-3h4v3H5zM-2 2h4v4h-4z')}</g>`;
        segments[`gull-${i}`] = `<g transform="translate(${x} ${LOWER + 236})">`
            + ink('M-30 0C-34-12-20-22-4-18 0-32 18-34 20-20L32-15 20-12C20 4 8 14-6 14-16 14-26 8-40 10Z') + gap('M9-24h4v4H9zM-20-8C-12-12-4-10 2-4L0-2C-6-7-12-8-19-5Z')
            + line([[-6, 13], [-6, 32]], 3) + line([[4, 12], [4, 32]], 3) + line([[-12, 32], [-2, 32]], 3) + line([[0, 32], [10, 32]], 3) + '</g>';
    });
    const g = LOWER;
    const print = `
        <rect width="480" height="300" fill="#8fc4cf"/>
        ${path('M0 0H480V58H0Z', '#f3dfc0')}${path('M0 58H480V72H0Z', '#5d9fb0')}
        ${path('M196 58L240 20 262 40 280 30 312 58Z', '#b9a98e')}${path('M236 22L240 20 262 40 254 46Z', '#cfc0a4')}
        ${[118, 172, 228].map((y, i) => path(`M${20 + i * 14} ${y}q20-9 40 0t40 0 40 0M${270 - i * 16} ${y + 18}q20-9 40 0t40 0 40 0`, 'none', '#a9d3db', 4)).join('')}
        <rect y="${g}" width="480" height="300" fill="#eed6a4"/>
        ${path(`M0 ${g}H480V${g + 112}C440 ${g + 126} 420 ${g + 104} 372 ${g + 116}S284 ${g + 128} 240 ${g + 114} 152 ${g + 106} 108 ${g + 118} 40 ${g + 124} 0 ${g + 112}Z`, '#a9d3db')}
        ${path(`M0 ${g + 112}C40 ${g + 124} 60 ${g + 130} 108 ${g + 118}S196 ${g + 100} 240 ${g + 114} 324 ${g + 128} 372 ${g + 116} 440 ${g + 126} 480 ${g + 112}V${g + 122}C440 ${g + 136} 420 ${g + 114} 372 ${g + 126}S284 ${g + 138} 240 ${g + 124} 152 ${g + 116} 108 ${g + 128} 40 ${g + 134} 0 ${g + 122}Z`, '#fbf4e2')}
        ${[[26, 160], [108, 274], [196, 156], [284, 280], [374, 158], [456, 270], [196, 288]].map(([x, y]) => ellipse(x, g + y, 3, 2, '#cdb27c')).join('')}`;
    return { print, segments, score: [26, 12], misses: [366, 13] };
}

export default {
    id: 'low-tide',
    name: 'Low Tide',
    tagline: 'Every wave leaves a shell. Be somewhere else, then be there first.',
    screens: 2,
    plate: '#c98a3c',
    missMark: `<g transform="translate(12 18) scale(0.42)">${crab(0, 0)}</g>`,
    how: [
        'Move the crab along the beach, left and right.',
        'Waves roll in from the upper screen. Don’t be under one when it washes over the sand, and don’t walk into one.',
        'When the water draws back it leaves a shell: 1 point. Now and then it’s a starfish: 5 points.',
        'A shell left lying starts to blink, and then a gull takes it. That’s a miss, and so is a wet crab. Three misses end the game.',
    ],
    games: { a: 'A gentle swell', b: 'Choppy' },
    still: ['crab-1', 'wave-0-1', 'wave-3-3', 'wash-2', 'wave-4-5', 'shell-0', 'star-3'],
    create: (options) => new LowTide(options),
    art,
};
