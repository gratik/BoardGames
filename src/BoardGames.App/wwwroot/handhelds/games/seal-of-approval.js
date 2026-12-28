import { Game, wayThrough } from '../rules.js';
import { ink, gap, ellipse, line, path, LOWER } from '../lcd.js';

// Gulls drop fish and old boots on a plank that a seal balances on its nose. Everything on the plank slides one
// place a beat towards the lower end: fish should go off the left, to the pup, and boots off the right.
const PLACES = 5;
const DROPS = [1, 2, 3];
const X = [112, 176, 240, 304, 368];
const FALL = [104, 146, 188, 230, 268, LOWER + 34, LOWER + 72];
const LANDS = FALL.length;
const SLOPE = 9;

/** One beat: what is on the plank slides, what is in the air falls. `lost` says what went wrong, if anything did. */
function slide({ tilt, plank, air }) {
    let lost = null;
    let home = 0;
    const next = [];
    for (const t of plank) {
        const at = t.at + tilt;
        if (at >= 0 && at < PLACES) { next.push({ ...t, at }); continue; }
        if ((at < 0) === (t.kind === 'fish')) home++;
        else lost = `wrong-${t.kind}`;
    }
    const falling = [];
    for (const t of air) {
        if (t.step + 1 < LANDS) { falling.push({ ...t, step: t.step + 1 }); continue; }
        if (next.some((n) => n.at === t.at)) lost = `bump-${t.at}`;
        else next.push({ kind: t.kind, at: t.at });
    }
    return { state: { tilt, plank: next, air: falling }, lost, home };
}

const LOOK = {
    moves: [0, -1, 1],
    step: (state, move) => {
        const tilt = state.tilt + move;
        if (Math.abs(tilt) > 1) return null;
        const after = slide({ ...state, tilt });
        return after.lost ? null : after.state;
    },
    done: (state) => !state.plank.length && !state.air.length,
};

class SealOfApproval extends Game {
    constructor(options) {
        super(options);
        this.restart();
    }

    restart() {
        this.tilt = 0;
        this.plank = [];
        this.air = [];
        this.rest = 1;
        this.gull = null;
        this.idle = 0;
    }

    get state() { return { tilt: this.tilt, plank: this.plank, air: this.air }; }

    beatMs() { return this.pace(470, 235); }

    beat() {
        const { state, lost, home } = slide(this.state);
        if (lost) { this.miss([lost]); return; }
        const landed = state.plank.length + home > this.plank.length;
        this.plank = state.plank;
        this.air = state.air;
        if (home) this.point(home);
        else if (landed || this.air.length) this.sounds.push('tick');
        this.drop();
    }

    drop() {
        this.gull = null;
        // The gulls don't wait for ever on a plank that is left level with something on it.
        this.idle = this.tilt === 0 && this.plank.length ? this.idle + 1 : 0;
        const most = this.crowd(1, 4) + Math.floor(this.idle / 8);
        if (this.rest-- > 0 || this.air.length + this.plank.length >= most) return;
        const thing = { kind: this.rng() < 0.55 ? 'fish' : 'boot', at: this.pick(DROPS), step: 0 };
        // Only what can still be sorted out from here, without having to touch the plank twice in a beat. If the
        // plank is past sorting out as it is, down it comes.
        const hopeless = (state) => wayThrough(state, LOOK) === undefined;
        if (hopeless({ ...this.state, air: [...this.air, thing] }) && !(this.plank.length && hopeless(this.state))) return;
        this.air.push(thing);
        this.gull = thing.at;
        this.rest = 1 + Math.floor(this.rng() * 3);
    }

    button(b) {
        this.tilt = Math.max(-1, Math.min(1, this.tilt + (b === 'left' ? -1 : 1)));
    }

    lit() {
        return [`plank-${this.tilt + 1}`, ...(this.gull ? [`gull-${this.gull}`] : []), 'pup',
            ...(this.hold > 0 ? [] : this.air.map((t) => `${t.kind}-fall-${t.at}-${t.step}`)),
            ...this.plank.map((t) => `${t.kind}-on-${t.at}-${this.tilt + 1}`)];
    }

    advise() {
        const now = `${this.beats} ${this.tilt} ${this.misses}`;
        if (this.thought?.now !== now) this.thought = { now, move: this.plank.length || this.air.length ? wayThrough(this.state, LOOK) : -this.tilt };
        return { '-1': 'left', 1: 'right' }[this.thought.move] ?? null;
    }
}

const fish = ink('M-24 0C-16-13 4-14 14-3L25-12C23-4 23 4 25 12L14 3C4 14-16 13-24 0Z')
    + gap('M-15-3a3 3 0 1 0 6 0 3 3 0 1 0-6 0ZM-4-7C0-3 0 3-4 7L-6 6C-3 2-3-2-6-6ZM3-5C6-2 6 2 3 5L1 4C3 1 3-1 1-4Z');
const boot = ink('M-13-17H7V0C16 1 23 5 23 13H-13Z') + ink('M-15 14H24V18H-15Z') + gap('M-9-12H3V-9.500H-9ZM7 4L10 1 12 2.500 9 6ZM12 5.500L15 3 17 4.500 14 8ZM-9 3H-4V8H-9Z');

const gull = (x) => `<g transform="translate(${x} 78)">`
    + ink('M-26 2C-18-6 4-10 14-8 20-13 30-10 31-4L42-1 31 2C26 9 10 11-6 9L-24 10Z')
    + ink('M-6-4C-12-18-26-26-42-24-32-20-26-10-16 0ZM6-6C10-18 4-28-6-32-2-24-6-14-8-6Z')
    + gap('M22-6h4v4h-4zM-14 3C-6 6 6 6 14 3L13 1C6 3-6 3-13 1Z') + line([[2, 10], [0, 17]], 3) + line([[9, 9], [8, 17]], 3) + '</g>';

const pivot = LOWER + 128;
const turned = (tilt, body) => `<g transform="translate(240 ${pivot}) rotate(${(tilt - 1) * SLOPE})">${body}</g>`;

function art() {
    const segments = {};
    for (const c of DROPS) {
        segments[`gull-${c}`] = gull(X[c]);
        FALL.forEach((y, step) => {
            segments[`fish-fall-${c}-${step}`] = `<g transform="translate(${X[c]} ${y}) rotate(-70) scale(0.8)">${fish}</g>`;
            segments[`boot-fall-${c}-${step}`] = `<g transform="translate(${X[c]} ${y}) rotate(18) scale(0.8)">${boot}</g>`;
        });
    }
    for (const tilt of [0, 1, 2]) {
        segments[`plank-${tilt}`] = turned(tilt, ink('M-166 0H166V9H-166Z') + gap('M-150 3.500h90v2h-90zM60 3.500h90v2h-90z'));
        X.forEach((x, at) => {
            segments[`fish-on-${at}-${tilt}`] = turned(tilt, `<g transform="translate(${x - 240} -14)">${fish}</g>`);
            segments[`boot-on-${at}-${tilt}`] = turned(tilt, `<g transform="translate(${x - 240} -19)">${boot}</g>`);
        });
    }
    X.forEach((x, at) => {
        if (DROPS.includes(at)) segments[`bump-${at}`] = `<g transform="translate(${x} ${LOWER + 92})">${ink('M0-26L6-10 20-20 14-5 28 0 14 6 20 20 6 11 0 27-6 11-20 20-14 6-28 0-14-5-20-20-6-10Z') + gap('M-7 0a7 7 0 1 0 14 0 7 7 0 1 0-14 0Z')}</g>`;
    });
    const y = LOWER + 262;
    segments.pup = `<g transform="translate(46 ${y})">` + ink('M-22 0C-32-22-24-46-6-46 12-46 18-30 16-20 26-14 34-8 38 0Z')
        + gap('M-1-36a3 3 0 1 0 6 0 3 3 0 1 0-6 0ZM8-29h7v3H8z') + line([[14, -26], [27, -30]], 2) + line([[14, -24], [27, -22]], 2) + '</g>';
    // A boot for the pup's supper, and a fish in the bin.
    segments['wrong-boot'] = `<g transform="translate(66 ${LOWER + 186})">${boot}</g>` + line([[36, LOWER + 176], [28, LOWER + 164]], 4) + line([[96, LOWER + 176], [104, LOWER + 164]], 4);
    segments['wrong-fish'] = `<g transform="translate(424 ${LOWER + 176}) rotate(70)">${fish}</g>` + line([[396, LOWER + 176], [388, LOWER + 164]], 4) + line([[450, LOWER + 176], [458, LOWER + 164]], 4);

    const g = LOWER;
    const print = `
        <rect width="480" height="300" fill="#cfe4ea"/>
        ${ellipse(388, 150, 28, 28, '#f6e3a6')}${ellipse(70, 170, 46, 15, '#eef6f6')}${ellipse(104, 160, 34, 17, '#eef6f6')}${ellipse(404, 222, 44, 12, '#eef6f6')}
        ${path('M0 270C60 256 120 262 170 270S300 280 360 266 450 262 480 268V300H0Z', '#9cc6d2')}
        <rect y="${g}" width="480" height="300" fill="#9cc6d2"/>
        ${[40, 96].map((y) => path(`M20 ${g + y}q15-9 30 0t30 0M330 ${g + y + 18}q15-9 30 0t30 0`, 'none', '#bcdbe3', 4)).join('')}
        ${path(`M0 ${g + 262}C80 ${g + 248} 150 ${g + 252} 200 ${g + 244}H290C340 ${g + 252} 420 ${g + 250} 480 ${g + 262}V${g + 300}H0Z`, '#e9f3f4')}
        ${path(`M0 ${g + 284}C120 ${g + 272} 330 ${g + 276} 480 ${g + 284}V${g + 300}H0Z`, '#c9e0e6')}
        ${path(`M240 ${g + 140}C258 ${g + 146} 262 ${g + 160} 262 ${g + 176} 266 ${g + 210} 300 ${g + 232} 322 ${g + 246} 334 ${g + 236} 350 ${g + 236} 352 ${g + 244} 346 ${g + 258} 320 ${g + 262} 296 ${g + 260}H206C186 ${g + 262} 178 ${g + 254} 184 ${g + 248 }L208 ${g + 242}C202 ${g + 216} 208 ${g + 190} 214 ${g + 170} 214 ${g + 154} 226 ${g + 142} 240 ${g + 140}Z`, '#5f7388')}
        ${path(`M222 ${g + 184}C214 ${g + 210} 216 ${g + 232} 228 ${g + 246}H250C240 ${g + 226} 238 ${g + 200} 244 ${g + 182}Z`, '#8fa3b4')}
        ${ellipse(240, g + 143, 7, 6, '#2d3947')}${ellipse(228, g + 158, 3.5, 4, '#2d3947')}${ellipse(251, g + 158, 3.5, 4, '#2d3947')}
        ${path(`M226 ${g + 168}H208M227 ${g + 172}L210 ${g + 177}M253 ${g + 168}H271M252 ${g + 172}L269 ${g + 177}`, 'none', '#dfe8ec', 2)}
        ${path(`M394 ${g + 206}H456L450 ${g + 268}H400Z`, '#c7694f')}${path(`M388 ${g + 200}H462V${g + 211}H388Z`, '#a9523b')}
        ${[408, 425, 442].map((x) => path(`M${x} ${g + 220}V${g + 260}`, 'none', '#a9523b', 4)).join('')}`;
    return { print, segments, score: [26, 10], misses: [366, 11] };
}

export default {
    id: 'seal-of-approval',
    name: 'Seal of Approval',
    tagline: 'A plank on a nose, fish for the pup, and gulls who also drop boots.',
    screens: 2,
    plate: '#3f7f8f',
    missMark: `<g transform="translate(12 16) scale(0.5)">${boot}</g>`,
    how: [
        'The seal balances a plank. Left tips it one step to the left and right one step to the right, so it can also lie level.',
        'Everything on the plank slides towards the lower end, one place at a time. On a level plank it stays put.',
        'Fish go off the left, to the pup. Boots go off the right, into the bin. Each scores 1.',
        'A boot for the pup, a fish in the bin or one thing landing on another is a miss. Three misses end the game.',
    ],
    games: { a: 'One at a time to begin with', b: 'Faster, and more in the air' },
    still: ['gull-3', 'plank-0', 'fish-on-1-0', 'boot-on-3-0', 'boot-fall-3-1', 'fish-fall-2-3', 'fish-fall-1-5', 'pup'],
    create: (options) => new SealOfApproval(options),
    art,
};
