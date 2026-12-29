import { Machine } from '../machine.js';
import { CYAN, RED, AMBER, GREEN, BLUE, digitPlaces, number } from '../glow.js';

const SIZE = 5;
const MAX_ZAPS = 2;
const ZAP_MS = 260;
const GRACE = 1200;

const ROUTE = [
    { x: 0, y: 4 }, { x: 1, y: 4 }, { x: 2, y: 4 }, { x: 3, y: 4 }, { x: 4, y: 4 },
    { x: 4, y: 3 }, { x: 3, y: 3 }, { x: 2, y: 3 }, { x: 1, y: 3 }, { x: 0, y: 3 },
    { x: 0, y: 2 }, { x: 1, y: 2 }, { x: 2, y: 2 }, { x: 3, y: 2 }, { x: 4, y: 2 },
    { x: 4, y: 1 }, { x: 3, y: 1 }, { x: 2, y: 1 }, { x: 1, y: 1 }, { x: 0, y: 1 },
    { x: 0, y: 0 }, { x: 1, y: 0 }, { x: 2, y: 0 }, { x: 3, y: 0 }, { x: 4, y: 0 },
];

const PERIMETER = [
    { x: 0, y: 0 }, { x: 1, y: 0 }, { x: 2, y: 0 }, { x: 3, y: 0 }, { x: 4, y: 0 },
    { x: 4, y: 1 }, { x: 4, y: 2 }, { x: 4, y: 3 }, { x: 4, y: 4 },
    { x: 3, y: 4 }, { x: 2, y: 4 }, { x: 1, y: 4 }, { x: 0, y: 4 },
    { x: 0, y: 3 }, { x: 0, y: 2 }, { x: 0, y: 1 },
];

function edgeId(a, b) {
    const [p, q] = (a.x < b.x || (a.x === b.x && a.y <= b.y)) ? [a, b] : [b, a];
    return `edge-${p.x}-${p.y}-${q.x}-${q.y}`;
}

class CircuitTrace extends Machine {
    constructor(options) {
        super(options);
        this.round = 0;
        this.restart();
    }

    restart() {
        this.player = { x: 2, y: 4 };
        this.claimed = new Set();
        this.boxes = new Set();
        this.enemies = [
            { i: 0, dir: 1 },
            { i: 8, dir: -1 },
        ];
        this.zaps = MAX_ZAPS;
        this.zapGlow = 0;
        this.rightMark = false;
        this.bursts = [];
        this.grace = GRACE;
    }

    beatMs() {
        const base = this.mode === 'b' ? 330 : 390;
        return Math.max(130, base / (1 + this.round * 0.15));
    }

    passing(ms) {
        this.grace = Math.max(0, this.grace - ms);
        this.zapGlow = Math.max(0, this.zapGlow - ms);
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        if (this.stick.dx || this.stick.dy) this.every('steer', 110, ms, () => this.steer());
    }

    steer() {
        if (this.stick.dx > 0) this.rightMark = true;
        const nx = Math.max(0, Math.min(SIZE - 1, this.player.x + this.stick.dx));
        const ny = Math.max(0, Math.min(SIZE - 1, this.player.y + this.stick.dy));
        if (nx === this.player.x && ny === this.player.y) return;
        const from = { ...this.player };
        this.player = { x: nx, y: ny };
        const id = edgeId(from, this.player);
        if (!this.claimed.has(id)) {
            this.claimed.add(id);
            this.point(20);
            this.completeBoxesAround(from, this.player);
        }
        this.collide();
    }

    completeBoxesAround(a, b) {
        const xs = [Math.min(a.x, b.x) - 1, Math.min(a.x, b.x)];
        const ys = [Math.min(a.y, b.y) - 1, Math.min(a.y, b.y)];
        for (const x of xs) for (const y of ys) {
            if (x < 0 || y < 0 || x >= SIZE - 1 || y >= SIZE - 1) continue;
            const box = `box-${x}-${y}`;
            if (this.boxes.has(box)) continue;
            const top = edgeId({ x, y }, { x: x + 1, y });
            const right = edgeId({ x: x + 1, y }, { x: x + 1, y: y + 1 });
            const bottom = edgeId({ x, y: y + 1 }, { x: x + 1, y: y + 1 });
            const left = edgeId({ x, y }, { x, y: y + 1 });
            if ([top, right, bottom, left].every((e) => this.claimed.has(e))) {
                this.boxes.add(box);
                this.point(180, 'home');
            }
        }
    }

    button(b) {
        if (b === 'drop') this.zap();
    }

    zap() {
        if (this.zaps <= 0) return;
        this.zaps--;
        this.zapGlow = ZAP_MS;
        this.sounds.push('stage');
        const near = (e) => {
            const p = PERIMETER[e.i];
            return Math.abs(p.x - this.player.x) + Math.abs(p.y - this.player.y) <= 1;
        };
        const caught = this.enemies.filter(near);
        this.enemies = this.enemies.filter((e) => !near(e));
        for (const e of caught) {
            const p = PERIMETER[e.i];
            this.burst(p.x, p.y);
            this.point(80);
        }
    }

    beat() {
        this.point(80, 'point');
        for (const e of this.enemies) {
            e.i = (e.i + e.dir + PERIMETER.length) % PERIMETER.length;
            if (this.rng() < 0.15) e.dir *= -1;
        }
        const target = Math.min(7, 2 + this.round + (this.mode === 'b' ? 1 : 0));
        while (this.enemies.length < target && this.rng() < 0.45) {
            this.enemies.push({ i: Math.floor(this.rng() * PERIMETER.length), dir: this.rng() < 0.5 ? 1 : -1 });
        }
        if (this.boxes.size >= (SIZE - 1) * (SIZE - 1)) {
            this.round++;
            this.point(320 + this.round * 30, 'fanfare');
            this.claimed.clear();
            this.boxes.clear();
            this.zaps = MAX_ZAPS;
            this.grace = Math.max(this.grace, 700);
        }
        this.collide();
    }

    collide() {
        if (this.grace > 0 || this.hold > 0) return;
        const hit = this.enemies.some((e) => {
            const p = PERIMETER[e.i];
            return p.x === this.player.x && p.y === this.player.y;
        });
        if (!hit) return;
        this.miss([`burst-${this.player.x}-${this.player.y}`]);
    }

    burst(x, y) {
        this.bursts.push({ x, y, left: 250 });
    }

    lit() {
        const flashing = this.grace > 0 && Math.floor(this.grace / 120) % 2 === 1;
        return [
            ...Array.from({ length: SIZE }, (_, x) => Array.from({ length: SIZE }, (_, y) => `grid-${x}-${y}`)).flat(),
            ...Array.from(this.claimed).map((e) => e),
            ...Array.from(this.boxes).map((b) => b),
            ...Array.from({ length: this.zaps }, (_, i) => `zap-${i}`),
            ...Array.from({ length: Math.max(0, this.lives - 1) }, (_, i) => `life-${i}`),
            ...(this.zapGlow > 0 ? Array.from({ length: SIZE }, (_, i) => `zapflash-${i}`) : []),
            ...(this.rightMark ? ['rightmark-0'] : []),
            ...(flashing || this.hold > 0 ? [] : [`player-${this.player.x}-${this.player.y}`]),
            ...this.enemies.map((e) => {
                const p = PERIMETER[e.i];
                return `enemy-${p.x}-${p.y}`;
            }),
            ...this.bursts.map((b) => `burst-${b.x}-${b.y}`),
        ];
    }

    advise() {
        const danger = this.enemies.filter((e) => {
            const p = PERIMETER[e.i];
            return Math.abs(p.x - this.player.x) + Math.abs(p.y - this.player.y) <= 1;
        }).length;
        if (danger >= 3 && this.zaps > 0) return { dx: 0, dy: 0, drop: true };

        const i = ROUTE.findIndex((p) => p.x === this.player.x && p.y === this.player.y);
        const next = ROUTE[(i + 1 + ROUTE.length) % ROUTE.length];
        if (!next) return { dx: 0, dy: 0, drop: false };
        if (next.x !== this.player.x) return { dx: Math.sign(next.x - this.player.x), dy: 0, drop: false };
        if (next.y !== this.player.y) return { dx: 0, dy: Math.sign(next.y - this.player.y), drop: false };
        return { dx: 0, dy: 0, drop: false };
    }
}

function places() {
    const all = {};
    for (let x = 0; x < SIZE; x++) {
        for (let y = 0; y < SIZE; y++) {
            const px = 84 + x * 84;
            const py = 60 + y * 72;
            all[`player-${x}-${y}`] = { colour: CYAN, d: 'M-14 10L0-12 14 10 5 10 5 16-5 16-5 10Z', x: px, y: py };
            all[`enemy-${x}-${y}`] = { colour: RED, d: 'M0-12L10 0 0 12-10 0Z', x: px, y: py };
            all[`burst-${x}-${y}`] = { colour: AMBER, d: 'M0-16L4-6 13-9 9 0 16 4 7 6 9 15 0 11-9 15-7 6-16 4-9 0-13-9-4-6Z', x: px, y: py };
            all[`grid-${x}-${y}`] = { colour: BLUE, d: 'M-2-2H2V2H-2Z', x: px, y: py };
            if (x < SIZE - 1) {
                all[`edge-${x}-${y}-${x + 1}-${y}`] = { colour: GREEN, d: 'M-38 0H38', x: px + 42, y: py };
            }
            if (y < SIZE - 1) {
                all[`edge-${x}-${y}-${x}-${y + 1}`] = { colour: GREEN, d: 'M0-30V30', x: px, y: py + 36 };
            }
            if (x < SIZE - 1 && y < SIZE - 1) {
                all[`box-${x}-${y}`] = { colour: AMBER, d: 'M-32-24H32V24H-32Z', x: px + 42, y: py + 36 };
            }
        }
    }
    for (let i = 0; i < MAX_ZAPS; i++) all[`zap-${i}`] = { colour: AMBER, d: 'M0-11L3-3 11 0 3 3 0 11-3 3-11 0-3-3Z', x: 252 + i * 26, y: 22 };
    for (let i = 0; i < SIZE; i++) all[`zapflash-${i}`] = { colour: AMBER, d: 'M-32 0L-16-5 0 0 16-5 32 0 16 5 0 0-16 5Z', x: 84 + i * 84, y: 200 };
    all['rightmark-0'] = { colour: GREEN, d: 'M-10-10H10V10H-10Z', x: 24, y: 24 };
    for (let i = 0; i < 3; i++) all[`life-${i}`] = { colour: CYAN, d: 'M-14 10L0-12 14 10 5 10 5 16-5 16-5 10Z', x: 440 - i * 46, y: 22 };
    Object.assign(all, digitPlaces(24, 6, 5, GREEN));
    return all;
}

export default {
    id: 'circuit-trace',
    name: 'Circuit Trace',
    tagline: 'Paint the whole grid while the sentries sweep the wires.',
    like: { name: 'Amidar', year: 1982 },
    how: [
        'Use the joystick to move along the grid and claim each wire you cross.',
        'Every wire segment scores. Closing all four sides of a square lights it for a bonus.',
        'Sentries patrol the perimeter. Don’t let them touch your marker.',
        'Press Zap to clear nearby sentries. You get two each life.',
        'Fill every square to clear the board and start a faster round. You start with three lives, plus one extra at 1,000 points.',
    ],
    drops: ['Zap', 'clears nearby sentries'],
    scores: 'Survival 80 each beat. New wire 20. Closed square 180. Zap clear 80. Full grid 320 plus 30 more each round. Extra life at 1,000.',
    games: { a: 'Skill 1', b: 'Skill 2' },
    digits: 5,
    number: (n) => number(n, 5),
    still: ['player-2-4', 'enemy-0-0', 'enemy-4-4', 'edge-2-4-3-4', 'box-1-2', 'burst-3-1',
        ...Array.from({ length: SIZE }, (_, x) => Array.from({ length: SIZE }, (_, y) => `grid-${x}-${y}`)).flat(),
        'zap-0', 'zap-1', 'life-0', 'life-1'],
    create: (options) => new CircuitTrace(options),
    places,
};
