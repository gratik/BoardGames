import { Machine } from '../machine.js';
import { CYAN, RED, AMBER, GREEN, BLUE, digitPlaces, number } from '../glow.js';

// Guard-the-nest tabletop game: patrol around the glowing nest, bonk approaching dinosaurs with your club,
// and flare your torch to clear the screen when they swarm.
const W = 5;
const H = 4;
const NEST = { x: 2, y: 2 };
const MAX_EGGS = 3;
const MAX_FLARES = 2;
const GRACE = 1200;
const DIRS = [{ dx: 1, dy: 0 }, { dx: -1, dy: 0 }, { dx: 0, dy: -1 }, { dx: 0, dy: 1 }];

const manhattan = (a, b) => Math.abs(a.x - b.x) + Math.abs(a.y - b.y);

class EggGuard extends Machine {
    constructor(options) {
        super(options);
        this.round = 0;
        this.restart();
    }

    restart() {
        this.player = { x: 2, y: 3 };
        this.eggs = MAX_EGGS;
        this.dinos = [];
        this.flares = MAX_FLARES;
        this.flareTime = 0;
        this.swingTime = 0;
        this.bursts = [];
        this.grace = GRACE;
        this.spawnWait = 1;
        this.clears = 0;
    }

    beatMs() {
        const base = this.mode === 'b' ? 480 : 580;
        return Math.max(220, base / (1 + this.round * 0.14));
    }

    passing(ms) {
        this.grace = Math.max(0, this.grace - ms);
        this.flareTime = Math.max(0, this.flareTime - ms);
        this.swingTime = Math.max(0, this.swingTime - ms);
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        if (this.stick.dx || this.stick.dy) {
            this.every('move', 115, ms, () => this.steer());
        }
        if (this.firing) {
            this.every('fire', 180, ms, () => this.swing());
        }
    }

    steer() {
        const nx = Math.max(0, Math.min(W - 1, this.player.x + this.stick.dx));
        const ny = nx !== this.player.x ? this.player.y : Math.max(0, Math.min(H - 1, this.player.y + this.stick.dy));
        this.player = { x: nx, y: ny };
        this.checkCollide();
    }

    button(b) {
        if (b === 'fire') this.swing();
        else if (b === 'drop') this.useFlare();
    }

    swing() {
        if (this.hold > 0) return;
        this.swingTime = 160;
        const hit = this.dinos.filter((d) => manhattan(d, this.player) <= 1);
        if (!hit.length) return;
        this.dinos = this.dinos.filter((d) => !hit.includes(d));
        for (const d of hit) {
            this.bursts.push({ x: d.x, y: d.y, left: 260 });
            this.point(120, 'home');
            this.clears++;
        }
        if (this.clears >= 12) {
            this.clears = 0;
            this.round++;
            this.flares = Math.min(MAX_FLARES, this.flares + 1);
            this.point(300, 'fanfare');
        }
    }

    useFlare() {
        if (this.flares <= 0 || this.hold > 0) return;
        this.flares--;
        this.flareTime = 360;
        this.sounds.push('stage');
        const gone = this.dinos.length;
        for (const d of this.dinos) {
            this.bursts.push({ x: d.x, y: d.y, left: 260 });
        }
        this.dinos = [];
        if (gone > 0) this.point(gone * 80, 'home');
    }

    beat() {
        if (this.hold > 0) return;

        // Move dinosaurs toward the nest (or toward player if closer when adjacent).
        const nextDinos = [];
        for (const d of this.dinos) {
            const target = manhattan(d, this.player) <= 1 ? this.player : NEST;
            const opts = DIRS
                .map((s) => ({ x: d.x + s.dx, y: d.y + s.dy }))
                .filter((p) => p.x >= 0 && p.x < W && p.y >= 0 && p.y < H);
            const bestDist = Math.min(...opts.map((p) => manhattan(p, target)));
            const best = opts.filter((p) => manhattan(p, target) === bestDist);
            const move = best[Math.floor(this.rng() * best.length)];
            d.x = move.x;
            d.y = move.y;

            if (d.x === NEST.x && d.y === NEST.y) {
                this.eggs--;
                this.bursts.push({ x: NEST.x, y: NEST.y, left: 320 });
                this.sounds.push('miss');
                if (this.eggs <= 0) {
                    this.miss([`burst-${NEST.x}-${NEST.y}`]);
                    return;
                }
                continue;
            }
            nextDinos.push(d);
        }
        this.dinos = nextDinos;
        this.spawn();
        this.checkCollide();
    }

    spawn() {
        if (this.spawnWait-- > 0) return;
        const maxDinos = Math.min(5, 2 + Math.floor(this.round / 2) + (this.mode === 'b' ? 1 : 0));
        if (this.dinos.length >= maxDinos) return;
        const edges = [
            { x: 0, y: 0 }, { x: 4, y: 0 },
            { x: 0, y: 1 }, { x: 4, y: 1 },
            { x: 0, y: 2 }, { x: 4, y: 2 },
        ];
        const safe = edges.filter((e) => manhattan(e, this.player) >= 2 && !this.dinos.some((d) => d.x === e.x && d.y === e.y));
        const pool = safe.length ? safe : edges;
        const pick = pool[Math.floor(this.rng() * pool.length)];
        this.dinos.push({ x: pick.x, y: pick.y, kind: this.rng() < 0.3 ? 'bird' : 'dino' });
        this.spawnWait = this.mode === 'b' ? 1 : (this.rng() < 0.5 ? 1 : 2);
    }

    checkCollide() {
        if (this.grace > 0 || this.hold > 0) return;
        const hit = this.dinos.some((d) => d.x === this.player.x && d.y === this.player.y);
        if (!hit) return;
        this.bursts.push({ x: this.player.x, y: this.player.y, left: 400 });
        this.miss([`burst-${this.player.x}-${this.player.y}`]);
    }

    lit() {
        const blink = this.grace > 0 && Math.floor(this.grace / 120) % 2 === 1;
        const ids = [
            'nest',
            ...Array.from({ length: Math.max(0, this.eggs) }, (_, i) => `egg-${i}`),
            ...Array.from({ length: this.flares }, (_, i) => `torch-${i}`),
            ...Array.from({ length: Math.max(0, this.lives - 1) }, (_, i) => `life-${i}`),
            ...this.dinos.map((d) => `${d.kind}-${d.x}-${d.y}`),
            ...this.bursts.map((b) => `burst-${b.x}-${b.y}`),
            ...(this.flareTime > 0 ? ['flare-0', 'flare-1', 'flare-2', 'flare-3'] : []),
        ];
        if (!blink && this.hold <= 0) {
            ids.push(`keeper-${this.player.x}-${this.player.y}`);
            if (this.swingTime > 0) ids.push(`club-${this.player.x}-${this.player.y}`);
        }
        return ids;
    }

    advise() {
        if (this.dinos.length >= 3 && this.flares > 0) return { dx: 0, dy: 0, drop: true };
        if (!this.dinos.length) {
            return { dx: Math.sign(NEST.x - this.player.x), dy: Math.sign(3 - this.player.y), drop: false };
        }
        const closest = this.dinos.reduce((a, b) => manhattan(a, NEST) <= manhattan(b, NEST) ? a : b);
        const dist = manhattan(closest, this.player);
        if (dist <= 1) return { dx: 0, dy: 0, drop: false };
        return {
            dx: Math.sign(closest.x - this.player.x),
            dy: Math.sign(closest.y - this.player.y),
            drop: false,
        };
    }
}

const CELL_X = (x) => 80 + x * 80;
const CELL_Y = (y) => 92 + y * 74;

function places() {
    const all = {};
    // Nest (blue cradle) and 3 glowing amber eggs in the middle.
    all.nest = { colour: BLUE, d: 'M-30 8H30L22 24H-22ZM-22 12L-14 19H14L22 12Z', x: CELL_X(NEST.x), y: CELL_Y(NEST.y) };
    const eggOffsets = [[-14, 0], [0, -4], [14, 0]];
    eggOffsets.forEach(([ox, oy], i) => {
        all[`egg-${i}`] = { colour: AMBER, d: 'M0-11C6-11 9-3 9 3 9 9 5 11 0 11-5 11-9 9-9 3-9-3-6-11 0-11Z', x: CELL_X(NEST.x) + ox, y: CELL_Y(NEST.y) + oy };
    });

    // Torch flare ring around the nest.
    const flarePts = [[1, 2], [3, 2], [2, 1], [2, 3]];
    flarePts.forEach(([fx, fy], i) => {
        all[`flare-${i}`] = { colour: AMBER, d: 'M0-18L6-6 18 0 6 6 0 18-6 6-18 0-6-6Z', x: CELL_X(fx), y: CELL_Y(fy) };
    });

    for (let y = 0; y < H; y++) {
        for (let x = 0; x < W; x++) {
            const px = CELL_X(x);
            const py = CELL_Y(y);
            all[`keeper-${x}-${y}`] = {
                colour: CYAN,
                d: 'M-7-18A7 7 0 1 1 7-18A7 7 0 1 1-7-18ZM-11-6H11L14 10H6V20H-6V10H-14Z',
                x: px, y: py,
            };
            all[`club-${x}-${y}`] = {
                colour: GREEN,
                d: 'M-22-10L-12-18 0-6-10 2ZM22-10L12-18 0-6 10 2Z',
                x: px, y: py,
            };
            all[`dino-${x}-${y}`] = {
                colour: RED,
                d: 'M-16 14V-6L-4-16H12L18-8H8V4H14V14H6V8H-6V14Z',
                x: px, y: py,
            };
            all[`bird-${x}-${y}`] = {
                colour: AMBER,
                d: 'M0-8L18-16 10 0 18 10 0 4-18 10-10 0-18-16Z',
                x: px, y: py,
            };
            all[`burst-${x}-${y}`] = {
                colour: AMBER,
                d: 'M0-18L5-6 17-9 10 0 17 9 5 6 0 18-5 6-17 9-10 0-17-9-5-6Z',
                x: px, y: py,
            };
        }
    }

    for (let i = 0; i < MAX_FLARES; i++) {
        all[`torch-${i}`] = { colour: AMBER, d: 'M0-12L6-2 4 10H-4L-6-2Z', x: 234 + i * 26, y: 24 };
    }
    for (let i = 0; i < 3; i++) {
        all[`life-${i}`] = { colour: CYAN, d: 'M0-11C5-11 8-3 8 3 8 9 4 11 0 11-4 11-8 9-8 3-8-3-5-11 0-11Z', x: 438 - i * 30, y: 24 };
    }
    Object.assign(all, digitPlaces(24, 8, 5, GREEN));
    return all;
}

export default {
    id: 'egg-guard',
    name: 'Egg Guard',
    tagline: 'Keep sneaky dinosaurs off the glowing nest and bonk them before they steal the last egg.',
    like: { name: 'Caveman', year: 1982 },
    how: [
        'Use the joystick to patrol around the glowing blue nest.',
        'Press Fire to swing your club and knock back any dinosaur or bird right beside you.',
        'If a dinosaur reaches the nest it steals one of your three amber eggs. Lose all three eggs or touch a dinosaur to lose a life.',
        'Press Flare to light a ring around the nest and clear every dinosaur on screen. You start with two flares.',
        'Three lives, plus an extra at 1,000 points.',
    ],
    drops: ['Flare', 'clears every dinosaur on screen'],
    scores: 'Dinosaur bonked 120. Flare clear 80 each. Round cleared 300. Extra life at 1,000.',
    games: { a: 'Skill 1', b: 'Skill 2' },
    digits: 5,
    number: (n) => number(n, 5),
    still: [
        'nest', 'egg-0', 'egg-1', 'egg-2',
        'keeper-2-3', 'club-2-3',
        'dino-0-1', 'dino-4-2', 'bird-1-0',
        'torch-0', 'torch-1', 'life-0', 'life-1',
    ],
    create: (options) => new EggGuard(options),
    places,
};
