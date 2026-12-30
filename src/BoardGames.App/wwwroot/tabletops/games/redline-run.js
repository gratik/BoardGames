import { Machine } from '../machine.js';
import { CYAN, RED, AMBER, GREEN, BLUE, digitPlaces, number } from '../glow.js';

// Night-highway tabletop racer: weave across five lanes past scrolling traffic, grab green fuel cells,
// and fire a short shield burst when boxed in.
const LANES = 5;
const ROWS = 6; // 0 top (horizon) .. 5 bottom (player row)
const MAX_FUEL = 14;
const GRACE = 1200;
const SHIELD_MS = 1600;
const MAX_SHIELDS = 2;

class RedlineRun extends Machine {
    constructor(options) {
        super(options);
        this.restart();
    }

    restart() {
        this.lane = 2;
        this.cars = [];
        this.fuelCells = [];
        this.stripe = 0;
        this.fuel = MAX_FUEL;
        this.shields = MAX_SHIELDS;
        this.shieldTime = 0;
        this.bursts = [];
        this.grace = GRACE;
        this.speed = 0; // 0 normal, 1 fast
        this.spawnGap = 0;
    }

    beatMs() {
        const level = Math.min(8, Math.floor(this.score / 1200));
        const base = this.mode === 'b' ? 360 : 450;
        const speedMult = this.speed ? 0.78 : 1;
        return Math.max(150, (base / (1 + level * 0.14)) * speedMult);
    }

    passing(ms) {
        this.grace = Math.max(0, this.grace - ms);
        this.shieldTime = Math.max(0, this.shieldTime - ms);
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        if (this.stick.dx) {
            this.every('lane', 110, ms, () => this.steer());
        }
    }

    steer() {
        if (this.stick.dx) {
            this.lane = Math.max(0, Math.min(LANES - 1, this.lane + this.stick.dx));
        }
        this.speed = this.stick.dy < 0 ? 1 : 0;
        this.checkCollide();
    }

    button(b) {
        if (b === 'drop') this.triggerShield();
    }

    triggerShield() {
        if (this.shields <= 0 || this.shieldTime > 0) return;
        this.shields--;
        this.shieldTime = SHIELD_MS;
        this.sounds.push('stage');
    }

    beat() {
        if (this.hold > 0) return;
        this.stripe = (this.stripe + 1) % 2;

        // Advance traffic and fuel cells toward the player.
        const nextCars = [];
        let passed = 0;
        for (const c of this.cars) {
            c.row++;
            if (c.row < ROWS) nextCars.push(c);
            else passed++;
        }
        this.cars = nextCars;

        const nextFuel = [];
        for (const f of this.fuelCells) {
            f.row++;
            if (f.row < ROWS) nextFuel.push(f);
        }
        this.fuelCells = nextFuel;

        if (passed > 0) {
            this.point(passed * (this.speed ? 45 : 30));
        }

        // Gentle fuel burn so grabbing fuel cells matters (and standing still runs out even if lucky).
        if (this.beats % 4 === 0) {
            this.fuel--;
            if (this.fuel <= 0) {
                this.crash();
                return;
            }
        }

        this.spawn();
        this.checkCollide();
    }

    spawn() {
        if (this.spawnGap > 0) { this.spawnGap--; return; }
        const maxPerWave = Math.min(LANES - 2, 1 + Math.floor(this.score / 1500) + (this.mode === 'b' ? 1 : 0));
        const lanes = Array.from({ length: LANES }, (_, i) => i);
        // Always guarantee at least 2 open lanes per row so the highway is always fair.
        const count = 1 + Math.floor(this.rng() * maxPerWave);
        for (let i = 0; i < count && lanes.length > 2; i++) {
            const pick = Math.floor(this.rng() * lanes.length);
            const lane = lanes.splice(pick, 1)[0];
            const kind = this.rng() < 0.35 ? 'truck' : 'car';
            this.cars.push({ lane, row: 0, kind });
        }
        // Spawn a green fuel cell in an open lane periodically.
        if (this.fuel <= MAX_FUEL - 3 || this.beats % 6 === 0) {
            if (lanes.length > 0 && this.rng() < (this.fuel <= 7 ? 0.9 : 0.7)) {
                const lane = lanes[Math.floor(this.rng() * lanes.length)];
                this.fuelCells.push({ lane, row: 0 });
            }
        }
        this.spawnGap = this.mode === 'b' ? 1 : (this.rng() < 0.45 ? 1 : 2);
    }

    checkCollide() {
        if (this.hold > 0) return;

        // Pick up fuel cells.
        const picked = this.fuelCells.filter((f) => f.row === ROWS - 1 && f.lane === this.lane);
        if (picked.length > 0) {
            this.fuelCells = this.fuelCells.filter((f) => !(f.row === ROWS - 1 && f.lane === this.lane));
            this.fuel = Math.min(MAX_FUEL, this.fuel + 6);
            this.point(100, 'home');
        }

        // Check cars on the player's row.
        const hit = this.cars.find((c) => c.row === ROWS - 1 && c.lane === this.lane);
        if (!hit) return;
        if (this.shieldTime > 0) {
            this.cars = this.cars.filter((c) => c !== hit);
            this.bursts.push({ lane: hit.lane, row: hit.row, left: 260 });
            this.point(80, 'home');
            return;
        }
        if (this.grace > 0) return;
        this.crash();
    }

    crash() {
        this.bursts.push({ lane: this.lane, row: ROWS - 1, left: 420 });
        this.miss([`burst-${this.lane}-${ROWS - 1}`]);
    }

    lit() {
        const blink = this.grace > 0 && Math.floor(this.grace / 120) % 2 === 1;
        const ids = [
            ...Array.from({ length: LANES - 1 }, (_, d) =>
                Array.from({ length: 3 }, (_, s) => `stripe-${d}-${s * 2 + this.stripe}`)).flat(),
            ...Array.from({ length: Math.max(0, Math.min(MAX_FUEL, this.fuel)) }, (_, i) => `fuelbar-${i}`),
            ...Array.from({ length: this.shields }, (_, i) => `shield-${i}`),
            ...Array.from({ length: Math.max(0, this.lives - 1) }, (_, i) => `life-${i}`),
            ...this.cars.map((c) => `${c.kind}-${c.lane}-${c.row}`),
            ...this.fuelCells.map((f) => `cell-${f.lane}-${f.row}`),
            ...this.bursts.map((b) => `burst-${b.lane}-${b.row}`),
        ];
        if (!blink && this.hold <= 0) {
            ids.push(`car-me-${this.lane}`);
            if (this.shieldTime > 0) ids.push(`aura-${this.lane}`);
        }
        return ids;
    }

    advise() {
        // Score each lane by safety on the next two rows, preferring fuel when low.
        const danger = (l) => {
            if (this.cars.some((c) => c.lane === l && c.row === ROWS - 1)) return 100;
            if (this.cars.some((c) => c.lane === l && c.row === ROWS - 2)) return 40;
            if (this.cars.some((c) => c.lane === l && c.row === ROWS - 3)) return 12;
            return 0;
        };
        const reward = (l) => {
            if (this.fuel <= MAX_FUEL - 2 && this.fuelCells.some((f) => f.lane === l && f.row >= ROWS - 4)) return 24;
            if (this.fuelCells.some((f) => f.lane === l && f.row === ROWS - 1)) return 14;
            return 0;
        };
        const curCost = danger(this.lane) - reward(this.lane);
        if (curCost >= 100 && this.shields > 0 && this.shieldTime <= 0) {
            return { dx: 0, dy: 0, drop: true };
        }
        let bestLane = this.lane;
        let bestScore = curCost;
        for (let l = 0; l < LANES; l++) {
            const dist = Math.abs(l - this.lane);
            const score = danger(l) - reward(l) + dist * 2;
            if (score < bestScore) { bestScore = score; bestLane = l; }
        }
        const dx = Math.sign(bestLane - this.lane);
        return { dx, dy: 0, drop: false };
    }
}

const LANE_X = (lane) => 96 + lane * 72;
const ROW_Y = (row) => 78 + row * 48;

function places() {
    const all = {};
    // Highway dashed lane dividers (blue).
    for (let d = 0; d < LANES - 1; d++) {
        const dx = 132 + d * 72;
        for (let r = 0; r < ROWS; r++) {
            all[`stripe-${d}-${r}`] = { colour: BLUE, d: 'M-2-12H2V12H-2Z', x: dx, y: ROW_Y(r) };
        }
    }
    // Traffic, fuel cells, bursts.
    for (let l = 0; l < LANES; l++) {
        const x = LANE_X(l);
        for (let r = 0; r < ROWS; r++) {
            const y = ROW_Y(r);
            all[`car-${l}-${r}`] = {
                colour: RED,
                d: 'M-14-14H14L18-2V14H-18V-2ZM-9-10L-11-2H11L9-10Z',
                x, y,
            };
            all[`truck-${l}-${r}`] = {
                colour: AMBER,
                d: 'M-16-18H16V16H-16ZM-10-12H10V4H-10Z',
                x, y,
            };
            all[`cell-${l}-${r}`] = {
                colour: GREEN,
                d: 'M-10-12H10V12H-10ZM-5-5H5V5H-5Z',
                x, y,
            };
            all[`burst-${l}-${r}`] = {
                colour: AMBER,
                d: 'M0-18L5-6 17-9 10 0 17 9 5 6 0 18-5 6-17 9-10 0-17-9-5-6Z',
                x, y,
            };
        }
        const py = ROW_Y(ROWS - 1);
        all[`car-me-${l}`] = {
            colour: CYAN,
            d: 'M0-20L15-4V16H-15V-4ZM-8-2L-10 7H10L8-2Z',
            x, y: py,
        };
        all[`aura-${l}`] = {
            colour: AMBER,
            d: 'M-24-24H24V24H-24ZM-19-19V19H19V-19Z',
            x, y: py,
        };
    }
    // Fuel bar along the left edge.
    for (let i = 0; i < MAX_FUEL; i++) {
        all[`fuelbar-${i}`] = { colour: i < 4 ? RED : GREEN, d: 'M-8-5H8V5H-8Z', x: 34, y: 340 - i * 18 };
    }
    // Shield charges and lives along the top.
    for (let i = 0; i < MAX_SHIELDS; i++) {
        all[`shield-${i}`] = { colour: AMBER, d: 'M0-11L10-5V4L0 11-10 4V-5Z', x: 230 + i * 28, y: 24 };
    }
    for (let i = 0; i < 3; i++) {
        all[`life-${i}`] = { colour: CYAN, d: 'M0-12L9-2V10H-9V-2Z', x: 438 - i * 32, y: 24 };
    }
    Object.assign(all, digitPlaces(24, 8, 5, GREEN));
    return all;
}

export default {
    id: 'redline-run',
    name: 'Redline Run',
    tagline: 'Weave through the midnight traffic, scoop fuel cells, and pop your bumper shield.',
    like: { name: 'Demon Driver', year: 1978 },
    how: [
        'Use the joystick left and right to change lanes and up to press the throttle for higher speed and bonus points.',
        'Dodge the red cars and amber trucks coming down the five glowing lanes.',
        'Scoop green fuel cells to top up the tank on the left before it runs dry.',
        'Press Shield when boxed in to ram straight through traffic for bonus points. Two charges each life.',
        'Three lives, plus an extra at 1,000 points.',
    ],
    drops: ['Shield', 'rams traffic briefly'],
    scores: 'Car passed 30 (45 at full throttle). Fuel cell 100. Shield ram 80. Extra life at 1,000.',
    games: { a: 'Skill 1', b: 'Skill 2' },
    digits: 5,
    number: (n) => number(n, 5),
    still: [
        'stripe-0-0', 'stripe-0-2', 'stripe-0-4', 'stripe-1-1', 'stripe-1-3', 'stripe-1-5',
        'stripe-2-0', 'stripe-2-2', 'stripe-2-4', 'stripe-3-1', 'stripe-3-3', 'stripe-3-5',
        'car-me-2', 'car-1-2', 'truck-3-1', 'car-4-3', 'cell-0-2',
        ...Array.from({ length: 10 }, (_, i) => `fuelbar-${i}`),
        'shield-0', 'shield-1', 'life-0', 'life-1',
    ],
    create: (options) => new RedlineRun(options),
    places,
};
