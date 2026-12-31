import { Machine } from '../machine.js';
import { CYAN, RED, AMBER, GREEN, BLUE, digitPlaces, number } from '../glow.js';

// Side-scrolling run-and-jump tabletop: leap over red shells and blue pipes while scooping
// floating amber coins. Trigger Dash for a brief invulnerable burst.
const LANES = 7;
const GROUND = 3;
const JUMP_ROW = 2;
const MAX_DASH = 2;
const GRACE = 1200;

class PipeLeap extends Machine {
    constructor(options) {
        super(options);
        this.world = 0;
        this.restart();
    }

    restart() {
        this.x = 1;
        this.y = GROUND;
        this.jumpTimer = 0;
        this.hazards = []; // { x, y, kind: 'pipe' | 'foe' }
        this.coins = []; // { x, y }
        this.dashes = MAX_DASH;
        this.dashTime = 0;
        this.bursts = [];
        this.grace = GRACE;
        this.spawnGap = 1;
        this.steps = 0;
    }

    beatMs() {
        const base = this.mode === 'b' ? 360 : 440;
        return Math.max(165, base / (1 + this.world * 0.14));
    }

    passing(ms) {
        this.grace = Math.max(0, this.grace - ms);
        this.dashTime = Math.max(0, this.dashTime - ms);
        if (this.jumpTimer > 0) {
            this.jumpTimer -= ms;
            if (this.jumpTimer <= 0) {
                this.jumpTimer = 0;
                this.y = GROUND;
            }
        }
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        if (this.stick.dx) {
            this.every('move', 110, ms, () => this.steer());
        }
        if (this.stick.dy < 0) this.jump();
    }

    steer() {
        if (this.stick.dx) {
            this.x = Math.max(0, Math.min(LANES - 1, this.x + this.stick.dx));
        }
        this.checkCoins();
        this.checkCollide();
    }

    button(b) {
        if (b === 'fire') this.jump();
        else if (b === 'drop') this.useDash();
    }

    jump() {
        if (this.hold > 0 || this.y === JUMP_ROW) return;
        this.y = JUMP_ROW;
        this.jumpTimer = this.beatMs() * 1.45;
        this.sounds.push('shot');
        this.checkCoins();
    }

    useDash() {
        if (this.dashes <= 0 || this.dashTime > 0 || this.hold > 0) return;
        this.dashes--;
        this.dashTime = 1800;
        this.sounds.push('stage');
    }

    checkCoins() {
        const got = this.coins.filter((c) => c.x === this.x && c.y === this.y);
        if (!got.length) return;
        this.coins = this.coins.filter((c) => !got.includes(c));
        for (const c of got) {
            this.bursts.push({ x: c.x, y: c.y, left: 180 });
            this.point(90, 'home');
        }
    }

    checkCollide() {
        if (this.hold > 0) return;
        const hit = this.hazards.find((h) => h.x === this.x && h.y === this.y);
        if (!hit) return;
        if (this.dashTime > 0) {
            this.hazards = this.hazards.filter((h) => h !== hit);
            this.bursts.push({ x: hit.x, y: hit.y, left: 220 });
            this.point(100, 'home');
            return;
        }
        if (this.grace > 0) return;
        this.bursts.push({ x: this.x, y: this.y, left: 360 });
        this.miss([`burst-${this.x}-${this.y}`]);
    }

    beat() {
        if (this.hold > 0) return;
        this.steps++;
        this.point(30);
        if (this.steps >= 24) {
            this.steps = 0;
            this.world++;
            this.dashes = Math.min(MAX_DASH, this.dashes + 1);
            this.point(300, 'fanfare');
        }
        this.hazards = this.hazards.map((h) => ({ ...h, x: h.x - 1 })).filter((h) => h.x >= 0);
        this.coins = this.coins.map((c) => ({ ...c, x: c.x - 1 })).filter((c) => c.x >= 0);

        if (this.spawnGap-- <= 0) {
            if (this.hazards.length < (this.mode === 'b' ? 3 : 2)) {
                const kind = this.rng() < 0.45 ? 'pipe' : 'foe';
                this.hazards.push({ x: LANES - 1, y: GROUND, kind });
                if (this.rng() < 0.65) {
                    this.coins.push({ x: LANES - 1, y: JUMP_ROW });
                }
            }
            this.spawnGap = this.mode === 'b' ? 2 : 3;
        } else if (this.rng() < 0.35) {
            this.coins.push({ x: LANES - 1, y: this.rng() < 0.5 ? GROUND : JUMP_ROW });
        }
        this.checkCoins();
        this.checkCollide();
    }

    lit() {
        const blink = this.grace > 0 && Math.floor(this.grace / 120) % 2 === 1;
        const ids = [
            'ground',
            ...Array.from({ length: this.dashes }, (_, i) => `dpip-${i}`),
            ...Array.from({ length: Math.max(0, this.lives - 1) }, (_, i) => `life-${i}`),
            ...this.hazards.map((h) => `${h.kind}-${h.x}`),
            ...this.coins.map((c) => `coin-${c.x}-${c.y}`),
            ...this.bursts.map((b) => `burst-${b.x}-${b.y}`),
        ];
        if (!blink && this.hold <= 0) {
            ids.push(`hero-${this.x}-${this.y}`);
            if (this.dashTime > 0) ids.push(`dash-${this.x}-${this.y}`);
        }
        return ids;
    }

    advise() {
        const hazardAhead = this.hazards.some((h) => h.y === GROUND && h.x >= this.x && h.x <= this.x + 1);
        if (hazardAhead && this.y === GROUND) {
            if (this.dashes > 0 && this.dashTime <= 0 && this.hazards.length >= 2) return { dx: 0, dy: 0, drop: true };
            return { dx: 0, dy: -1, drop: false };
        }
        return { dx: 0, dy: 0, drop: false };
    }
}

const LANE_X = (x) => 72 + x * 56;
const ROW_Y = (y) => 94 + y * 68;

function places() {
    const all = {};
    all.ground = { colour: GREEN, d: 'M-205-8H205V8H-205Z', x: 240, y: 332 };
    for (let x = 0; x < LANES; x++) {
        const px = LANE_X(x);
        all[`pipe-${x}`] = { colour: BLUE, d: 'M-16-14H16V-6H12V22H-12V-6H-16Z', x: px, y: ROW_Y(GROUND) + 2 };
        all[`foe-${x}`] = { colour: RED, d: 'M-14 14V2A14 12 0 0 1 14 2V14Z', x: px, y: ROW_Y(GROUND) + 6 };
        for (const y of [JUMP_ROW, GROUND]) {
            const py = ROW_Y(y);
            all[`hero-${x}-${y}`] = { colour: CYAN, d: 'M-7-20A7 7 0 1 1 7-20A7 7 0 1 1-7-20ZM-12-8H12L14 12H6V20H-6V12H-14Z', x: px, y: py };
            all[`dash-${x}-${y}`] = { colour: AMBER, d: 'M-22-26H22V24H-22ZM-17-21V19H17V-21Z', x: px, y: py };
            all[`coin-${x}-${y}`] = { colour: AMBER, d: 'M0-11L8 0 0 11-8 0Z', x: px, y: py };
            all[`burst-${x}-${y}`] = { colour: AMBER, d: 'M0-18L5-6 17-9 10 0 17 9 5 6 0 18-5 6-17 9-10 0-17-9-5-6Z', x: px, y: py };
        }
    }
    for (let i = 0; i < MAX_DASH; i++) {
        all[`dpip-${i}`] = { colour: AMBER, d: 'M0-10L10 0 0 10-10 0Z', x: 226 + i * 28, y: 24 };
    }
    for (let i = 0; i < 3; i++) {
        all[`life-${i}`] = { colour: CYAN, d: 'M-8-8H8V8H-8Z', x: 438 - i * 32, y: 24 };
    }
    Object.assign(all, digitPlaces(24, 8, 5, GREEN));
    return all;
}

export default {
    id: 'pipe-leap',
    name: 'Pipe Leap',
    tagline: 'Run, leap over pipes and red shells, scoop amber coins, and trigger your Dash.',
    like: { name: 'Super Mario Bros.', year: 1986 },
    how: [
        'Use the joystick left and right to run along the course and up (or Fire) to jump.',
        'Leap over scrolling blue pipes and red shells while grabbing floating amber coins.',
        'Press Dash for a short amber shield that smashes through hazards. Two charges each world.',
        'Three lives, plus an extra at 1,000 points.',
    ],
    drops: ['Dash', 'smashes hazards briefly'],
    scores: 'Distance 30 a step. Coin 90. Dash smash 100. World cleared 300. Extra life at 1,000.',
    games: { a: 'Skill 1', b: 'Skill 2' },
    digits: 5,
    number: (n) => number(n, 5),
    still: [
        'ground', 'hero-1-3', 'pipe-3', 'foe-5', 'coin-3-2', 'coin-6-2',
        'dpip-0', 'dpip-1', 'life-0', 'life-1',
    ],
    create: (options) => new PipeLeap(options),
    places,
};
