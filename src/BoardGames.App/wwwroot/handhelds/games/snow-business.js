import { Game } from '../rules.js';
import { ink, gap, ellipse, line, limb, path } from '../lcd.js';

// Three ledges of ice: seals on the right, a penguin with a bat on the left. Now and then a fox turns up beside a
// seal and bats what the penguin sends back, twice as fast. Two balls never arrive closer together than the penguin
// can climb and swing.
const FLOOR = [280, 200, 120]; // the lowest ledge first
const FLIGHT = [366, 322, 278, 234, 190, 146];
const LAST = FLIGHT.length - 1;
const SWING_MS = 180;
const RECOVER_MS = 420;

/** Beats until a ball is in front of the penguin. */
const due = (ball) => Math.ceil((LAST - ball.step) / ball.speed);

class SnowBusiness extends Game {
    constructor(options) {
        super(options);
        this.row = 1;
        this.swing = 0;
        this.missedIt = false;
        this.restart();
    }

    restart() {
        this.balls = [];
        this.back = [];
        this.rest = 1;
        this.fox = -1;
        this.foxFor = 8;
    }

    beatMs() { return this.pace(800, 250); }

    get chanceMs() { return 60000; }

    passing(ms) { this.swing = Math.max(0, this.swing - ms); }

    get swinging() { return this.swing > RECOVER_MS - SWING_MS; }

    beat() {
        const lost = this.balls.find((b) => b.step === LAST);
        if (lost) {
            this.balls = this.balls.filter((b) => b !== lost);
            this.miss([`splat-${lost.row}`]);
            return;
        }
        for (const b of this.balls) b.step += b.speed;
        for (const r of this.back) r.step -= 1;
        for (const r of this.back.filter((x) => x.step < 0 && x.row === this.fox && this.room(x.row, 3))) {
            this.balls.push({ row: r.row, step: LAST - 6, speed: 2, fox: true });
            this.sounds.push('tick');
        }
        this.back = this.back.filter((r) => r.step >= 0);
        if (this.balls.length) this.sounds.push('tick');
        this.comeAndGo();
        this.throw();
        this.hit();
    }

    comeAndGo() {
        if (--this.foxFor > 0) return;
        this.fox = this.fox >= 0 ? -1 : this.pick([0, 1, 2]);
        this.foxFor = 6 + Math.floor(this.rng() * 8);
    }

    /** Whether the penguin could also deal with a ball `beats` from now at this height. */
    room(row, beats) {
        return this.balls.every((b) => Math.abs(due(b) - beats) >= Math.max(this.score < 120 && this.mode === 'a' ? 3 : 2, Math.abs(b.row - row) + 1));
    }

    throw() {
        if (this.rest-- > 0 || this.balls.length >= this.crowd(2, 4)) return;
        const rows = [0, 1, 2].filter((row) => row !== this.fox && this.room(row, LAST));
        if (rows.length === 0) return;
        this.balls.push({ row: this.pick(rows), step: 0, speed: 1 });
        this.rest = Math.floor(this.rng() * 3);
    }

    /** The bat meets a ball in front of the penguin. Once it has, the penguin is free to move and swing again. */
    hit() {
        if (!this.swinging || !this.missedIt) return;
        const ball = this.balls.find((b) => b.step === LAST && b.row === this.row);
        if (!ball) return;
        this.balls = this.balls.filter((b) => b !== ball);
        this.back.push({ row: ball.row, step: LAST });
        this.missedIt = false;
        this.point((this.chance > 0 ? 5 : 2) + (ball.fox ? 1 : 0), ball.fox ? 'home' : 'point');
    }

    button(b) {
        if (this.swing > 0 && this.missedIt) return;
        if (b === 'hit') {
            this.swing = RECOVER_MS;
            this.missedIt = true;
            this.hit();
            return;
        }
        this.swing = 0;
        this.row = Math.max(0, Math.min(2, this.row + (b === 'up' ? 1 : -1)));
    }

    lit() {
        return [`penguin-${this.row}`, `${this.swinging ? 'swing' : 'ready'}-${this.row}`, ...(this.fox >= 0 ? [`fox-${this.fox}`] : []),
            ...[...this.balls, ...this.back].filter((b) => b.step >= 0).map((b) => `ball-${b.row}-${b.step}`)];
    }

    advise() {
        if (this.swing > 0 && this.missedIt) return null;
        const next = this.balls.reduce((a, b) => (a && due(a) <= due(b) ? a : b), null);
        if (!next) return null;
        if (next.row !== this.row) return next.row > this.row ? 'up' : 'down';
        return next.step === LAST ? 'hit' : null;
    }
}

const at = (x, y, body) => `<g transform="translate(${x} ${y})">${body}</g>`;

/** The penguin in a bobble hat, looking right. */
const head = ink('M-12-46C-13-58-5-63 2-63 11-63 15-56 14-47 13-39-11-38-12-46Z') + gap('M1-57C6-59 12-56 12-51 12-46 6-43 1-45-1-49-1-54 1-57Z') + ink('M5-53h3.500v3.500H5z') + ink('M12-51L23-47 11-44Z')
    + ink('M-13-58C-12-70 12-71 14-58Z') + gap('M-11-60H12V-58H-11Z') + ink('M-4-72a5 5 0 1 1 10 0 5 5 0 1 1-10 0Z');
const penguin = head + ink('M-15-8C-20-24-15-42-2-43 13-43 18-26 14-8 11-1-11-1-15-8Z') + gap('M2-36C10-34 12-20 9-9 5-4-3-5-5-9-8-20-6-33 2-36Z') + ink('M-12-5H0V0H-14ZM2-5H13L16 0H2Z');
const ready = limb([[-10, -34], [-22, -28], [-20, -40]], 6) + line([[-20, -40], [-30, -66]], 5) + line([[-25, -52], [-31, -68]], 8);
const swing = limb([[4, -30], [16, -24], [26, -32]], 6) + line([[24, -32], [42, -38]], 5) + line([[36, -36], [52, -41]], 8) + limb([[28, -60], [42, -62], [52, -54]], 2.5);
const ball = ink('M-10 0a10 10 0 1 1 20 0 10 10 0 1 1-20 0Z') + gap('M-6-2C-5-6-1-7 2-6-1-4-3-2-4 1Z');
const splat = ink('M-16-2C-22-10-14-13-13-18-10-27-3-20 2-26 7-31 10-20 16-20 25-18 17-9 20-3 24 6 12 4 9 11 4 18-1 9-6 12-14 15-10 4-16-2Z') + gap('M-7-6C-4-12 4-12 7-7 3-9-3-9-6-3Z');
/** The fox with its bat, looking left. */
const fox = ink('M14-2C26-4 30-18 22-30 20-20 14-18 9-12Z') + ink('M-8-3C-12-16-8-26 2-27 11-26 13-14 11-3 8 1-5 1-8-3Z') + gap('M-5-5C-7-13-4-20 1-20 4-16 3-9 1-5Z')
    + ink('M-22-34L-9-40-9-54 0-45H5L14-54 13-38C12-29 5-25-3-26Z') + gap('M-19-33.500L-8-37C-4-34-4-30-6-28.500Z') + gap('M-3-40h3.500v3.500H-3z')
    + ink('M-9-4H1V0H-9ZM3-4H13V0H3Z') + limb([[-3, -20], [-14, -14], [-18, -20]], 5) + line([[-17, -18], [-32, -26]], 7);

/** A seal, printed in colour, looking left. */
const seal = (x, y) => path(`M${x + 34} ${y}C${x + 42} ${y - 14} ${x + 46} ${y - 12} ${x + 48} ${y - 20}L${x + 40} ${y - 16}C${x + 30} ${y - 22} ${x + 18} ${y - 42} ${x + 4} ${y - 44}C${x - 8} ${y - 45} ${x - 12} ${y - 36} ${x - 10} ${y - 29}C${x - 6} ${y - 20} ${x - 8} ${y - 10} ${x - 6} ${y}Z`, '#8d9bb0')
    + path(`M${x - 2} ${y - 22}C${x + 4} ${y - 14} ${x + 4} ${y - 6} ${x + 2} ${y}H${x - 5}C${x - 7} ${y - 8} ${x - 6} ${y - 16} ${x - 2} ${y - 22}Z`, '#c5cfdc')
    + path(`M${x + 10} ${y - 12}L${x - 2} ${y}H${x + 16}Z`, '#74839a') + ellipse(x - 2, y - 37, 2.2, 2.2, '#2b3442') + ellipse(x - 11, y - 33, 2.6, 2.2, '#2b3442');

function art() {
    const segments = {};
    FLOOR.forEach((y, row) => {
        segments[`penguin-${row}`] = at(78, y, penguin);
        segments[`ready-${row}`] = at(78, y, ready);
        segments[`swing-${row}`] = at(78, y, swing);
        FLIGHT.forEach((x, step) => { segments[`ball-${row}-${step}`] = at(x + (step === 0 ? 16 : 0), y - (step === 0 ? 54 : 38 + 7 * Math.sin((step / LAST) * Math.PI)), ball); });
        segments[`splat-${row}`] = at(30, y - 26, splat);
        segments[`fox-${row}`] = at(412, y, fox);
    });
    const ledge = (y) => path(`M44 ${y}H122L112 ${y + 13}H52ZM392 ${y}H480V${y + 13}H404Z`, '#a9cfe0') + path(`M44 ${y}H122V${y + 4}H44ZM392 ${y}H480V${y + 4}H392Z`, '#f8fcff');
    const flakes = [[150, 58], [212, 26], [270, 70], [330, 40], [182, 128], [300, 150], [236, 208], [340, 216], [160, 246], [262, 284]].map(([x, y]) => ellipse(x, y, 2.6, 2.6, '#fff')).join('');
    const print = `
        <rect width="480" height="300" fill="#d3e5f1"/>
        ${path('M100 300L190 120 236 196 292 92 400 300Z', '#bfd6e6')}${path('M190 120L172 156 188 150 200 160 206 146ZM292 92L270 133 288 126 302 138 313 131Z', '#f8fcff')}
        ${path('M0 40H34C44 120 38 220 44 300H0Z', '#c4dfeb')}
        ${path('M0 296H480V300H0Z', '#f8fcff')}${flakes}
        ${FLOOR.map(ledge).join('')}${FLOOR.map((y) => seal(426, y)).join('')}`;
    return { print, segments, score: [18, 8], misses: [390, 8] };
}

export default {
    id: 'snow-business',
    name: 'Snow Business',
    tagline: 'Three seals, no end of snowballs, and a penguin with a bat.',
    like: { name: 'Snoopy Tennis', year: 1982 },
    pad: 'bat',
    plate: '#4a6fa5',
    missMark: at(12, 14, ball),
    how: [
        'Climb up and down the ice, and swing when a snowball is right in front of you. Each one sent back scores 2.',
        'If a fox is standing where you send it, it comes back twice as fast. Hit that one for 3.',
        'Swing at nothing and you can’t move until the bat is back.',
        'Get to 200 or 500 without a miss and for a minute they score 5 and 6. Three snowballs past you end the game.',
    ],
    games: { a: 'A few snowballs', b: 'More of them, and faster' },
    still: ['penguin-1', 'swing-1', 'ball-1-3', 'ball-1-1', 'ball-2-2', 'ball-0-0', 'fox-2'],
    create: (options) => new SnowBusiness(options),
    art,
};
