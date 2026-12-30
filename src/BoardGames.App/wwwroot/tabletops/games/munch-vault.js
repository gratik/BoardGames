import { Machine } from '../machine.js';
import { CYAN, RED, AMBER, GREEN, BLUE, digitPlaces, number } from '../glow.js';

const W = 7;
const H = 5;
const WALLS = new Set(['1,1', '3,1', '5,1', '1,3', '3,3', '5,3']);
const BERRIES = ['0,0', '6,0', '0,4', '6,4'];
const START = { x: 3, y: 4 };
const HOMES = [{ x: 3, y: 2 }, { x: 2, y: 2 }, { x: 4, y: 2 }];
const DIRS = [{ dx: 1, dy: 0 }, { dx: -1, dy: 0 }, { dx: 0, dy: -1 }, { dx: 0, dy: 1 }];
const GRACE = 1200;
const FREEZE_MS = 2800;

const key = (x, y) => `${x},${y}`;
const isWall = (x, y) => WALLS.has(key(x, y));

function stepPos(x, y, dx, dy) {
    let nx = x + dx;
    const ny = y + dy;
    if (ny === 2) {
        if (nx < 0) nx = W - 1;
        else if (nx >= W) nx = 0;
    }
    if (nx < 0 || nx >= W || ny < 0 || ny >= H || isWall(nx, ny)) return null;
    return { x: nx, y: ny };
}

function manhattan(a, b) {
    const dx = Math.abs(a.x - b.x);
    return Math.min(dx, W - dx) + Math.abs(a.y - b.y);
}

class MunchVault extends Machine {
    constructor(options) {
        super(options);
        this.round = 0;
        this.restart();
    }

    restart() {
        this.player = { ...START };
        this.facing = 0; // 0 right, 1 left, 2 up, 3 down
        this.mouth = true;
        this.pellets = new Set();
        this.berries = new Set(BERRIES);
        for (let y = 0; y < H; y++) {
            for (let x = 0; x < W; x++) {
                const k = key(x, y);
                if (WALLS.has(k) || this.berries.has(k)) continue;
                if (x === START.x && y === START.y) continue;
                if (x === 3 && y === 2) continue;
                this.pellets.add(k);
            }
        }
        this.resetEntities();
        this.pulses = 2;
        this.bursts = [];
    }

    resetEntities() {
        this.player = { ...START };
        this.facing = 0;
        this.power = 0;
        this.freeze = 0;
        this.grace = GRACE;
        const count = Math.min(3, (this.mode === 'b' ? 3 : 2) + (this.round >= 2 ? 1 : 0));
        this.chasers = Array.from({ length: count }, (_, i) => ({
            x: HOMES[i].x,
            y: HOMES[i].y,
            wait: i * 2,
        }));
    }

    beatMs() {
        const base = this.mode === 'b' ? 360 : 440;
        return Math.max(170, base / (1 + this.round * 0.14));
    }

    powerMs() {
        return Math.max(2500, (this.mode === 'b' ? 4500 : 5800) - this.round * 350);
    }

    passing(ms) {
        this.grace = Math.max(0, this.grace - ms);
        this.power = Math.max(0, this.power - ms);
        this.freeze = Math.max(0, this.freeze - ms);
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        if (this.stick.dx || this.stick.dy) {
            this.every('move', 115, ms, () => this.steer());
        }
    }

    steer() {
        const { dx, dy } = this.stick;
        // Choose cardinal direction cleanly when joystick leans diagonally.
        let moved = null;
        if (dx !== 0) moved = stepPos(this.player.x, this.player.y, dx, 0);
        if (moved) {
            this.facing = dx > 0 ? 0 : 1;
        } else if (dy !== 0) {
            moved = stepPos(this.player.x, this.player.y, 0, dy);
            if (moved) this.facing = dy < 0 ? 2 : 3;
        }
        if (!moved) return;
        this.player = moved;
        this.mouth = !this.mouth;
        this.eatAtPlayer();
        this.checkCollide();
    }

    eatAtPlayer() {
        const k = key(this.player.x, this.player.y);
        if (this.pellets.delete(k)) {
            this.point(50);
        } else if (this.berries.delete(k)) {
            this.power = this.powerMs();
            this.point(150, 'home');
        }
        if (this.pellets.size === 0 && this.berries.size === 0) {
            this.round++;
            this.point(400 + this.round * 100, 'fanfare');
            this.restart();
        }
    }

    button(b) {
        if (b === 'drop') this.usePulse();
    }

    usePulse() {
        if (this.pulses <= 0 || this.freeze > 0) return;
        this.pulses--;
        this.freeze = FREEZE_MS;
        this.sounds.push('stage');
    }

    beat() {
        if (this.hold > 0) return;
        this.mouth = !this.mouth;
        if (this.freeze > 0) return;
        const scared = this.power > 0;
        if (scared && this.beats % 2 === 0) return;

        for (const c of this.chasers) {
            if (c.wait > 0) { c.wait--; continue; }
            const options = DIRS.map((d) => stepPos(c.x, c.y, d.dx, d.dy)).filter(Boolean);
            if (!options.length) continue;
            let pick;
            if (scared) {
                pick = options.reduce((best, o) => manhattan(o, this.player) > manhattan(best, this.player) ? o : best);
            } else if (this.rng() < 0.72) {
                const bestDist = Math.min(...options.map((o) => manhattan(o, this.player)));
                const best = options.filter((o) => manhattan(o, this.player) === bestDist);
                pick = best[Math.floor(this.rng() * best.length)];
            } else {
                pick = options[Math.floor(this.rng() * options.length)];
            }
            c.x = pick.x;
            c.y = pick.y;
        }
        this.checkCollide();
    }

    checkCollide() {
        if (this.hold > 0) return;
        for (let i = 0; i < this.chasers.length; i++) {
            const c = this.chasers[i];
            if (c.wait > 0 || c.x !== this.player.x || c.y !== this.player.y) continue;
            if (this.power > 0) {
                this.bursts.push({ x: c.x, y: c.y, left: 260 });
                this.point(250, 'home');
                const home = HOMES[i % HOMES.length];
                c.x = home.x;
                c.y = home.y;
                c.wait = 4;
            } else if (this.grace <= 0) {
                this.bursts.push({ x: this.player.x, y: this.player.y, left: 400 });
                this.miss([`burst-${this.player.x}-${this.player.y}`]);
                return;
            }
        }
    }

    lit() {
        const blink = this.grace > 0 && Math.floor(this.grace / 120) % 2 === 1;
        const powerBlink = this.power > 0 && this.power < 1400 && Math.floor(this.power / 120) % 2 === 1;
        const scared = (this.power > 0 && !powerBlink) || this.freeze > 0;
        const berryBlink = Math.floor(this.beats) % 2 === 0;
        const ids = [
            ...Array.from(WALLS).map((w) => `wall-${w}`),
            ...Array.from(this.pellets).map((p) => `dot-${p}`),
            ...(berryBlink ? Array.from(this.berries).map((b) => `berry-${b}`) : []),
            ...Array.from({ length: this.pulses }, (_, i) => `pulse-${i}`),
            ...Array.from({ length: Math.max(0, this.lives - 1) }, (_, i) => `life-${i}`),
            ...this.bursts.map((b) => `burst-${b.x}-${b.y}`),
        ];
        if (!blink && this.hold <= 0) {
            ids.push(`p-${this.player.x}-${this.player.y}-${this.mouth ? this.facing : 'c'}`);
        }
        for (const c of this.chasers) {
            if (c.wait > 0 && Math.floor(this.beats) % 2 === 0) continue;
            ids.push(`${scared ? 'scared' : 'chaser'}-${c.x}-${c.y}`);
        }
        return ids;
    }

    advise() {
        const active = this.chasers.filter((c) => c.wait === 0);
        const dangerNear = this.power <= 0 && this.freeze <= 0 && active.some((c) => manhattan(c, this.player) <= 1);
        if (dangerNear && this.pulses > 0) return { dx: 0, dy: 0, drop: true };

        // BFS from player, preferring safe routes toward a scared chaser or the nearest berry/pellet.
        const isDanger = (p) => this.power <= 0 && this.freeze <= 0 && active.some((c) => manhattan(c, p) === 0);
        const isGoal = (p) => {
            if (this.power > 0 && active.some((c) => c.x === p.x && c.y === p.y)) return true;
            const k = key(p.x, p.y);
            if (dangerNear && this.berries.has(k)) return true;
            return this.pellets.has(k) || this.berries.has(k);
        };

        const queue = [{ x: this.player.x, y: this.player.y, first: null }];
        const seen = new Set([key(this.player.x, this.player.y)]);
        let fallback = null;
        while (queue.length) {
            const cur = queue.shift();
            for (const d of DIRS) {
                const next = stepPos(cur.x, cur.y, d.dx, d.dy);
                if (!next) continue;
                const k = key(next.x, next.y);
                if (seen.has(k) || isDanger(next)) continue;
                seen.add(k);
                const first = cur.first ?? d;
                fallback ??= first;
                if (isGoal(next)) return { dx: first.dx, dy: first.dy, drop: false };
                queue.push({ x: next.x, y: next.y, first });
            }
        }
        return fallback ? { dx: fallback.dx, dy: fallback.dy, drop: false } : { dx: 0, dy: 0, drop: false };
    }
}

const CELL_X = (x) => 72 + x * 56;
const CELL_Y = (y) => 76 + y * 58;

const MUNCH_PATHS = {
    0: 'M0 0L14-9A16 16 0 1 0 14 9Z', // right
    1: 'M0 0L-14 9A16 16 0 1 0-14-9Z', // left
    2: 'M0 0L-9-14A16 16 0 1 0 9-14Z', // up
    3: 'M0 0L9 14A16 16 0 1 0-9 14Z', // down
    c: 'M-16 0A16 16 0 1 0 16 0A16 16 0 1 0-16 0Z', // closed
};

const CHASER_PATH = 'M-14 14V-2A14 14 0 0 1 14-2V14L8 8 3 14-3 8-8 14Z';

function places() {
    const all = {};
    for (let y = 0; y < H; y++) {
        for (let x = 0; x < W; x++) {
            const px = CELL_X(x);
            const py = CELL_Y(y);
            const k = key(x, y);
            if (WALLS.has(k)) {
                all[`wall-${k}`] = { colour: BLUE, d: 'M-22-22H22V22H-22Z', x: px, y: py };
                continue;
            }
            all[`dot-${k}`] = { colour: GREEN, d: 'M0-5L5 0 0 5-5 0Z', x: px, y: py };
            all[`berry-${k}`] = { colour: AMBER, d: 'M0-11L3-3 11 0 3 3 0 11-3 3-11 0-3-3Z', x: px, y: py };
            for (const [dir, d] of Object.entries(MUNCH_PATHS)) {
                all[`p-${x}-${y}-${dir}`] = { colour: AMBER, d, x: px, y: py };
            }
            all[`chaser-${x}-${y}`] = { colour: RED, d: CHASER_PATH, x: px, y: py };
            all[`scared-${x}-${y}`] = { colour: CYAN, d: CHASER_PATH, x: px, y: py };
            all[`burst-${x}-${y}`] = { colour: AMBER, d: 'M0-18L5-6 17-9 10 0 17 9 5 6 0 18-5 6-17 9-10 0-17-9-5-6Z', x: px, y: py };
        }
    }
    for (let i = 0; i < 2; i++) {
        all[`pulse-${i}`] = { colour: CYAN, d: 'M0-11L3-3 11 0 3 3 0 11-3 3-11 0-3-3Z', x: 230 + i * 28, y: 24 };
    }
    for (let i = 0; i < 3; i++) {
        all[`life-${i}`] = { colour: AMBER, d: 'M0 0L10-6A11 11 0 1 0 10 6Z', x: 438 - i * 36, y: 24 };
    }
    Object.assign(all, digitPlaces(24, 8, 5, GREEN));
    return all;
}

export default {
    id: 'munch-vault',
    name: 'Munch Vault',
    tagline: 'Sweep the glowing maze, gulp the pellets, and flip the chasers before they corner you.',
    like: { name: 'Puck Monster', year: 1982 },
    how: [
        'Use the joystick to steer through the maze and wrap between the left and right tunnel on the middle row.',
        'Gulp every green pellet and pulsing amber berry to clear the maze and start a faster round.',
        'A berry turns the red chasers cyan so you can gobble them for bonus points before they recover.',
        'Press Pulse to freeze the chasers briefly when they close in. You get two pulses each round.',
        'Three lives, plus one extra at 1,000 points.',
    ],
    drops: ['Pulse', 'freezes the chasers briefly'],
    scores: 'Pellet 50. Berry 150. Chaser 250. Maze cleared 400 plus 100 more each round. Extra life at 1,000.',
    games: { a: 'Skill 1', b: 'Skill 2' },
    digits: 5,
    number: (n) => number(n, 5),
    still: [
        ...Array.from(WALLS).map((w) => `wall-${w}`),
        'dot-1,0', 'dot-2,0', 'dot-4,0', 'dot-5,0', 'dot-1,2', 'dot-5,2', 'dot-2,4', 'dot-4,4',
        'berry-0,0', 'berry-6,4',
        'p-3-4-0',
        'chaser-1-2', 'chaser-5-2', 'scared-3-0',
        'pulse-0', 'pulse-1', 'life-0', 'life-1',
    ],
    create: (options) => new MunchVault(options),
    places,
};
