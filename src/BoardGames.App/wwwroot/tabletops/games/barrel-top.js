import { Machine } from '../machine.js';
import { CYAN, RED, AMBER, GREEN, BLUE, digitPlaces, number } from '../glow.js';

// Big-top barrel balancing: shift across five barrel spots catching green melons
// while dodging red fireballs rolling in from both spotlights.
const LANES = 5;
const ROWS = 5;
const MAX_ROARS = 2;
const GRACE = 1200;

class BarrelTop extends Machine {
    constructor(options) {
        super(options);
        this.round = 0;
        this.restart();
    }

    restart() {
        this.x = 2;
        this.melons = [];
        this.embers = []; // { x, y, dx }
        this.roars = MAX_ROARS;
        this.roarTime = 0;
        this.bursts = [];
        this.grace = GRACE;
        this.spawnGap = 0;
        this.caught = 0;
    }

    beatMs() {
        const base = this.mode === 'b' ? 400 : 490;
        return Math.max(190, base / (1 + this.round * 0.14));
    }

    passing(ms) {
        this.grace = Math.max(0, this.grace - ms);
        this.roarTime = Math.max(0, this.roarTime - ms);
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        if (this.stick.dx) {
            this.every('move', 110, ms, () => this.steer());
        }
        if (this.firing) {
            this.every('fire', 200, ms, () => this.stomp());
        }
    }

    steer() {
        if (this.stick.dx) {
            this.x = Math.max(0, Math.min(LANES - 1, this.x + this.stick.dx));
        }
        this.checkRow();
    }

    button(b) {
        if (b === 'fire') this.stomp();
        else if (b === 'drop') this.useRoar();
    }

    stomp() {
        if (this.hold > 0) return;
        const near = this.embers.filter((e) => Math.abs(e.x - this.x) <= 1 && e.y >= ROWS - 2);
        if (!near.length) return;
        this.embers = this.embers.filter((e) => !near.includes(e));
        for (const e of near) {
            this.bursts.push({ x: e.x, y: e.y, left: 200 });
            this.point(90, 'home');
        }
    }

    useRoar() {
        if (this.roars <= 0 || this.hold > 0) return;
        this.roars--;
        this.roarTime = 300;
        this.sounds.push('stage');
        const gone = this.embers.length;
        for (const e of this.embers) this.bursts.push({ x: e.x, y: e.y, left: 220 });
        this.embers = [];
        if (gone > 0) this.point(gone * 80, 'home');
    }

    checkRow() {
        if (this.hold > 0) return;
        const got = this.melons.filter((m) => m.y === ROWS - 1 && m.x === this.x);
        if (got.length) {
            this.melons = this.melons.filter((m) => !got.includes(m));
            for (const m of got) {
                this.bursts.push({ x: m.x, y: m.y, left: 200 });
                this.point(110, 'home');
                this.caught++;
            }
            if (this.caught >= 10) {
                this.caught = 0;
                this.round++;
                this.roars = Math.min(MAX_ROARS, this.roars + 1);
                this.point(300, 'fanfare');
            }
        }
        const hit = this.embers.some((e) => e.y === ROWS - 1 && e.x === this.x);
        if (hit && this.grace <= 0 && this.roarTime <= 0) {
            this.bursts.push({ x: this.x, y: ROWS - 1, left: 360 });
            this.miss([`burst-${this.x}-${ROWS - 1}`]);
        }
    }

    beat() {
        if (this.hold > 0) return;
        const keepM = [];
        for (const m of this.melons) {
            m.y++;
            if (m.y === ROWS - 1 && m.x === this.x) {
                this.bursts.push({ x: m.x, y: m.y, left: 200 });
                this.point(110, 'home');
                this.caught++;
                if (this.caught >= 10) {
                    this.caught = 0;
                    this.round++;
                    this.roars = Math.min(MAX_ROARS, this.roars + 1);
                    this.point(300, 'fanfare');
                }
                continue;
            }
            if (m.y >= ROWS) {
                this.bursts.push({ x: m.x, y: ROWS - 1, left: 320 });
                this.miss([`burst-${m.x}-${ROWS - 1}`]);
                return;
            }
            keepM.push(m);
        }
        this.melons = keepM;

        const keepE = [];
        for (const e of this.embers) {
            e.y++;
            if (e.y === ROWS - 1 && e.x === this.x && this.grace <= 0 && this.roarTime <= 0) {
                this.bursts.push({ x: this.x, y: ROWS - 1, left: 360 });
                this.miss([`burst-${this.x}-${ROWS - 1}`]);
                return;
            }
            if (e.y < ROWS) keepE.push(e);
        }
        this.embers = keepE;

        if (this.spawnGap-- <= 0) {
            if (this.melons.length < 2 + (this.mode === 'b' ? 1 : 0)) {
                this.melons.push({ x: Math.floor(this.rng() * LANES), y: 0 });
            }
            if (this.embers.length < 2 + Math.floor(this.round / 2) && this.rng() < (this.mode === 'b' ? 0.65 : 0.45)) {
                const ex = this.rng() < 0.5 ? 0 : LANES - 1;
                const alt = this.melons.some((m) => m.x === ex && m.y === 0) ? Math.floor(this.rng() * LANES) : ex;
                this.embers.push({ x: alt, y: 0 });
            }
            this.spawnGap = this.mode === 'b' ? 1 : 2;
        }
    }

    lit() {
        const blink = this.grace > 0 && Math.floor(this.grace / 120) % 2 === 1;
        const ids = [
            'barrel',
            ...Array.from({ length: this.roars }, (_, i) => `roarpip-${i}`),
            ...Array.from({ length: Math.max(0, this.lives - 1) }, (_, i) => `life-${i}`),
            ...this.melons.map((m) => `melon-${m.x}-${m.y}`),
            ...this.embers.map((e) => `ember-${e.x}-${e.y}`),
            ...this.bursts.map((b) => `burst-${b.x}-${b.y}`),
            ...(this.roarTime > 0 ? ['roar-0', 'roar-1'] : []),
        ];
        if (!blink && this.hold <= 0) {
            ids.push(`ape-${this.x}`);
        }
        return ids;
    }

    advise() {
        const danger = (x) => this.embers.some((e) => e.x === x && e.y >= ROWS - 2);
        if (danger(this.x) && this.roars > 0) return { dx: 0, dy: 0, drop: true };
        const urgent = [...this.melons].sort((a, b) => b.y - a.y || Math.abs(a.x - this.x) - Math.abs(b.x - this.x))[0];
        if (urgent) {
            const dx = Math.sign(urgent.x - this.x);
            if (dx && !danger(this.x + dx)) return { dx, dy: 0, drop: false };
            if (!danger(this.x)) return { dx: 0, dy: 0, drop: false };
        }
        if (danger(this.x)) {
            for (const dx of [-1, 1]) {
                const nx = this.x + dx;
                if (nx >= 0 && nx < LANES && !danger(nx)) return { dx, dy: 0, drop: false };
            }
        }
        return { dx: 0, dy: 0, drop: false };
    }
}

const LANE_X = (x) => 96 + x * 72;
const ROW_Y = (y) => 76 + y * 58;

function places() {
    const all = {};
    all.barrel = { colour: BLUE, d: 'M-180-14H180L192 0 180 14H-180L-192 0ZM-120-8H-60V8H-120ZM60-8H120V8H60Z', x: 240, y: 342 };
    for (let i = 0; i < 2; i++) {
        all[`roar-${i}`] = { colour: AMBER, d: 'M-180-5H180V5H-180Z', x: 240, y: 150 + i * 96 };
    }
    for (let y = 0; y < ROWS; y++) {
        for (let x = 0; x < LANES; x++) {
            const px = LANE_X(x);
            const py = ROW_Y(y);
            all[`melon-${x}-${y}`] = {
                colour: GREEN,
                d: 'M-13 0A13 11 0 1 0 13 0A13 11 0 1 0-13 0ZM-4-5H4V5H-4Z',
                x: px, y: py,
            };
            all[`ember-${x}-${y}`] = {
                colour: RED,
                d: 'M0-14L12-4 8 12H-8L-12-4Z',
                x: px, y: py,
            };
            all[`burst-${x}-${y}`] = {
                colour: AMBER,
                d: 'M0-18L5-6 17-9 10 0 17 9 5 6 0 18-5 6-17 9-10 0-17-9-5-6Z',
                x: px, y: py,
            };
        }
    }
    for (let x = 0; x < LANES; x++) {
        all[`ape-${x}`] = {
            colour: CYAN,
            d: 'M-18-10H18L15 16H7V22H-7V16H-15ZM-10-22A10 10 0 1 1 10-22A10 10 0 1 1-10-22Z',
            x: LANE_X(x), y: 304,
        };
    }
    for (let i = 0; i < MAX_ROARS; i++) {
        all[`roarpip-${i}`] = { colour: AMBER, d: 'M-10-8L10-12V12L-10 8Z', x: 226 + i * 28, y: 24 };
    }
    for (let i = 0; i < 3; i++) {
        all[`life-${i}`] = { colour: CYAN, d: 'M-9-7H9V7H-9Z', x: 438 - i * 32, y: 24 };
    }
    Object.assign(all, digitPlaces(24, 8, 5, GREEN));
    return all;
}

export default {
    id: 'barrel-top',
    name: 'Barrel Top',
    tagline: 'Hold your balance on the rolling barrel, catch green melons, and stomp red fireballs.',
    like: { name: 'Donkey Kong Circus', year: 1984 },
    how: [
        'Use the joystick left and right to step across the five spots on the rolling barrel.',
        'Catch every falling green melon and press Fire to stomp nearby red fireballs.',
        'Dropping a melon or touching an ember costs a life.',
        'Press Roar to clear every fireball off the big top. Two roars each round.',
        'Three lives, plus an extra at 1,000 points.',
    ],
    drops: ['Roar', 'clears every fireball'],
    scores: 'Melon caught 110. Fireball stomped 90. Roar clear 80 each. Round bonus 300. Extra life at 1,000.',
    games: { a: 'Skill 1', b: 'Skill 2' },
    digits: 5,
    number: (n) => number(n, 5),
    still: [
        'barrel', 'ape-2',
        'melon-1-1', 'melon-3-2', 'ember-0-2', 'ember-4-1',
        'roarpip-0', 'roarpip-1', 'life-0', 'life-1',
    ],
    create: (options) => new BarrelTop(options),
    places,
};
