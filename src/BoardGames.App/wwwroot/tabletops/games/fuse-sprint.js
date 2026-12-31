import { Machine } from '../machine.js';
import { CYAN, RED, AMBER, GREEN, BLUE, digitPlaces, number } from '../glow.js';

// Carry glowing crates from the left depot to the right chute while dodging dripping sparks
// between the upper and lower boardwalk lanes.
const COLS = 7;
const MAX_DOUSE = 2;
const GRACE = 1200;

class FuseSprint extends Machine {
    constructor(options) {
        super(options);
        this.round = 0;
        this.restart();
    }

    restart() {
        this.x = 1;
        this.y = 3; // 2 upper lane, 3 lower lane
        this.carrying = true;
        this.high = false;
        this.sparks = [];
        this.douses = MAX_DOUSE;
        this.douseTime = 0;
        this.bursts = [];
        this.grace = GRACE;
        this.spawnGap = 1;
        this.delivered = 0;
    }

    beatMs() {
        const base = this.mode === 'b' ? 430 : 530;
        return Math.max(200, base / (1 + this.round * 0.14));
    }

    passing(ms) {
        this.grace = Math.max(0, this.grace - ms);
        this.douseTime = Math.max(0, this.douseTime - ms);
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        if (this.stick.dx || this.stick.dy) {
            this.every('move', 110, ms, () => this.steer());
        }
    }

    steer() {
        if (this.stick.dx) {
            this.x = Math.max(0, Math.min(COLS - 1, this.x + this.stick.dx));
        } else if (this.stick.dy) {
            this.y = this.stick.dy < 0 ? 2 : 3;
        }
        this.checkDelivery();
        this.checkCollide();
    }

    button(b) {
        if (b === 'fire') {
            this.high = !this.high;
            this.y = this.high ? 2 : 3;
            this.checkCollide();
        } else if (b === 'drop') {
            this.useDouse();
        }
    }

    useDouse() {
        if (this.douses <= 0 || this.hold > 0) return;
        this.douses--;
        this.douseTime = 300;
        this.sounds.push('stage');
        const gone = this.sparks.length;
        for (const s of this.sparks) this.bursts.push({ x: s.x, y: s.y, left: 220 });
        this.sparks = [];
        if (gone > 0) this.point(gone * 60, 'home');
    }

    checkDelivery() {
        if (this.carrying && this.x === COLS - 1) {
            this.carrying = false;
            this.delivered++;
            this.point(180, 'home');
            if (this.delivered >= 5) {
                this.delivered = 0;
                this.round++;
                this.douses = Math.min(MAX_DOUSE, this.douses + 1);
                this.point(320, 'fanfare');
            }
        } else if (!this.carrying && this.x === 0) {
            this.carrying = true;
            this.point(80);
        }
    }

    beat() {
        if (this.hold > 0) return;
        this.sparks = this.sparks.map((s) => ({ ...s, y: s.y + 1 })).filter((s) => s.y <= 3);
        if (this.spawnGap-- <= 0 && this.sparks.length < (this.mode === 'b' ? 5 : 4)) {
            const x = 1 + Math.floor(this.rng() * (COLS - 2));
            this.sparks.push({ x, y: 0 });
            this.spawnGap = this.mode === 'b' ? 1 : (this.rng() < 0.55 ? 1 : 2);
        }
        this.checkCollide();
    }

    checkCollide() {
        if (this.grace > 0 || this.hold > 0) return;
        const hit = this.sparks.some((s) => s.x === this.x && s.y === this.y);
        if (!hit) return;
        this.bursts.push({ x: this.x, y: this.y, left: 360 });
        this.miss([`burst-${this.x}-${this.y}`]);
    }

    lit() {
        const blink = this.grace > 0 && Math.floor(this.grace / 120) % 2 === 1;
        const ids = [
            'depot', 'chute', 'deck-upper', 'deck-lower',
            ...Array.from({ length: this.douses }, (_, i) => `drop-${i}`),
            ...Array.from({ length: Math.max(0, this.lives - 1) }, (_, i) => `life-${i}`),
            ...this.sparks.map((s) => `spark-${s.x}-${s.y}`),
            ...this.bursts.map((b) => `burst-${b.x}-${b.y}`),
            ...(this.douseTime > 0 ? ['douse-0', 'douse-1', 'douse-2'] : []),
        ];
        if (!blink && this.hold <= 0) {
            ids.push(`runner-${this.x}-${this.y}`);
            if (this.carrying) ids.push(`crate-${this.x}-${this.y}`);
        }
        return ids;
    }

    advise() {
        const hot = (x, y) => this.sparks.some((s) => s.x === x && (s.y === y || s.y === y - 1));
        if (hot(this.x, this.y)) {
            if (this.douses > 0 && this.sparks.length >= 3) return { dx: 0, dy: 0, drop: true };
            const altY = this.y === 3 ? 2 : 3;
            if (!hot(this.x, altY)) return { dx: 0, dy: altY - this.y, drop: false };
            for (const dx of [-1, 1]) {
                const nx = this.x + dx;
                if (nx >= 0 && nx < COLS && !hot(nx, this.y)) return { dx, dy: 0, drop: false };
            }
        }
        const goalX = this.carrying ? COLS - 1 : 0;
        const dx = Math.sign(goalX - this.x);
        const nx = this.x + dx;
        if (dx && !hot(nx, this.y)) return { dx, dy: 0, drop: false };
        return { dx: 0, dy: 0, drop: false };
    }
}

const LANE_X = (x) => 72 + x * 56;
const ROW_Y = (y) => 94 + y * 68;

function places() {
    const all = {};
    all.depot = { colour: GREEN, d: 'M-20-34H20V34H-20Z', x: LANE_X(0), y: 274 };
    all.chute = { colour: AMBER, d: 'M-20-34H20V34H-20ZM-10-20H10V16H-10Z', x: LANE_X(COLS - 1), y: 274 };
    all['deck-upper'] = { colour: BLUE, d: 'M-196-3H196V3H-196Z', x: 240, y: ROW_Y(2) + 22 };
    all['deck-lower'] = { colour: BLUE, d: 'M-196-3H196V3H-196Z', x: 240, y: ROW_Y(3) + 22 };
    for (let i = 0; i < 3; i++) {
        all[`douse-${i}`] = { colour: CYAN, d: 'M-185-4H185V4H-185Z', x: 240, y: 120 + i * 74 };
    }
    for (let y = 0; y < 4; y++) {
        for (let x = 0; x < COLS; x++) {
            const px = LANE_X(x);
            const py = ROW_Y(y);
            all[`spark-${x}-${y}`] = {
                colour: RED,
                d: 'M0-14L9-2 6 12H-6L-9-2Z',
                x: px, y: py,
            };
            all[`burst-${x}-${y}`] = {
                colour: AMBER,
                d: 'M0-18L5-6 17-9 10 0 17 9 5 6 0 18-5 6-17 9-10 0-17-9-5-6Z',
                x: px, y: py,
            };
            if (y >= 2) {
                all[`runner-${x}-${y}`] = {
                    colour: CYAN,
                    d: 'M-7-20A7 7 0 1 1 7-20A7 7 0 1 1-7-20ZM-11-8H11L13 10H6V20H-6V10H-13Z',
                    x: px, y: py,
                };
                all[`crate-${x}-${y}`] = {
                    colour: AMBER,
                    d: 'M-9-9H9V9H-9ZM-4-4H4V4H-4Z',
                    x: px, y: py - 18,
                };
            }
        }
    }
    for (let i = 0; i < MAX_DOUSE; i++) {
        all[`drop-${i}`] = { colour: CYAN, d: 'M0-12L8 4A8 8 0 1 1-8 4Z', x: 226 + i * 28, y: 24 };
    }
    for (let i = 0; i < 3; i++) {
        all[`life-${i}`] = { colour: CYAN, d: 'M-8-8H8V8H-8Z', x: 438 - i * 32, y: 24 };
    }
    Object.assign(all, digitPlaces(24, 8, 5, GREEN));
    return all;
}

export default {
    id: 'fuse-sprint',
    name: 'Fuse Sprint',
    tagline: 'Carry glowing crates past falling sparks from the green depot to the amber chute.',
    like: { name: "Mario's Bombs Away", year: 1983 },
    how: [
        'Use the joystick to run between the left depot and right delivery chute, and up/down (or Fire) to switch between the two boardwalk levels.',
        'Dodging falling red sparks keeps your crate safe until delivery.',
        'Deliver a crate on the right for 180 points, then head back left to pick up the next one for 80 points.',
        'Press Douse to splash away every falling spark on screen. Two charges each round.',
        'Three lives, plus an extra at 1,000 points.',
    ],
    drops: ['Douse', 'splashes away falling sparks'],
    scores: 'Crate delivered 180. Pickup 80. Douse clear 60 each. Round bonus 320. Extra life at 1,000.',
    games: { a: 'Skill 1', b: 'Skill 2' },
    digits: 5,
    number: (n) => number(n, 5),
    still: [
        'depot', 'chute', 'deck-upper', 'deck-lower',
        'runner-1-3', 'crate-1-3',
        'spark-2-1', 'spark-4-2', 'spark-5-0',
        'drop-0', 'drop-1', 'life-0', 'life-1',
    ],
    create: (options) => new FuseSprint(options),
    places,
};
