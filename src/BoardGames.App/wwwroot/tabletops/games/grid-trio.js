import { Machine } from '../machine.js';
import { CYAN, RED, AMBER, GREEN, BLUE, digitPlaces, number } from '../glow.js';

// Three short glowing arcade contests in one tabletop:
// Stage 0: Light Cycles (dodge red trails and survive 12 beats)
// Stage 1: Grid Tanks (blast 4 roaming tanks across the upper floor)
// Stage 2: Rotating Core (pierce the cycling blue shield to hit the amber core 3 times)
const W = 7;
const H = 5;
const MAX_EMP = 2;
const GRACE = 1200;

class GridTrio extends Machine {
    constructor(options) {
        super(options);
        this.round = 0;
        this.stage = 0;
        this.restart();
    }

    restart() {
        this.player = { x: 2, y: H - 1 };
        this.shots = [];
        this.enemyShots = [];
        this.bursts = [];
        this.trails = new Set();
        this.tanks = [];
        this.rival = { x: 5, y: 0, dx: -1, dy: 0 };
        this.coreHp = 3;
        this.shieldGap = 3;
        this.stageTicks = 0;
        this.kills = 0;
        this.emp = MAX_EMP;
        this.empGlow = 0;
        this.reload = 0;
        this.grace = GRACE;
        this.setupStage();
    }

    setupStage() {
        this.shots = [];
        this.enemyShots = [];
        this.trails.clear();
        this.tanks = [];
        this.stageTicks = 0;
        this.kills = 0;
        if (this.stage === 0) {
            this.rival = { x: 5, y: 0, dx: -1, dy: 0 };
        } else if (this.stage === 1) {
            this.tanks = [
                { x: 1, y: 0, dx: 1 },
                { x: 5, y: 1, dx: -1 },
            ];
        } else {
            this.coreHp = 3;
            this.shieldGap = 3;
        }
    }

    advanceStage() {
        this.point(400 + this.round * 80, 'fanfare');
        this.stage = (this.stage + 1) % 3;
        if (this.stage === 0) {
            this.round++;
            this.emp = MAX_EMP;
        }
        this.grace = Math.max(this.grace, 800);
        this.setupStage();
    }

    beatMs() {
        const base = this.mode === 'b' ? 370 : 450;
        return Math.max(165, base / (1 + this.round * 0.14));
    }

    passing(ms) {
        this.grace = Math.max(0, this.grace - ms);
        this.empGlow = Math.max(0, this.empGlow - ms);
        this.reload = Math.max(0, this.reload - ms);
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        if (this.firing) this.fire();
        if (this.stick.dx || this.stick.dy) {
            this.every('move', 110, ms, () => this.steer());
        }
        this.every('shots', 65, ms, () => this.moveShots());
        this.every('eshots', 140, ms, () => this.moveEnemyShots());
    }

    steer() {
        if (this.stick.dx) {
            this.player.x = Math.max(0, Math.min(W - 1, this.player.x + this.stick.dx));
        } else if (this.stage === 0 && this.stick.dy) {
            this.player.y = Math.max(1, Math.min(H - 1, this.player.y + this.stick.dy));
        }
        this.checkCollide();
    }

    button(b) {
        if (b === 'fire') this.fire();
        else if (b === 'drop') this.useEmp();
    }

    fire() {
        if (this.reload > 0 || this.shots.length >= 2 || this.hold > 0) return;
        this.reload = 180;
        this.shots.push({ x: this.player.x, y: this.player.y - 1 });
        this.sounds.push('shot');
    }

    useEmp() {
        if (this.emp <= 0 || this.hold > 0) return;
        this.emp--;
        this.empGlow = 280;
        this.sounds.push('stage');
        const cleared = this.enemyShots.length + Math.min(2, this.trails.size);
        this.enemyShots = [];
        const trailArr = Array.from(this.trails);
        for (const k of trailArr.slice(0, 4)) this.trails.delete(k);
        if (this.stage === 1 && this.tanks.length) {
            const t = this.tanks.pop();
            this.bursts.push({ x: t.x, y: t.y, left: 240 });
            this.kills++;
            this.point(120, 'home');
            if (this.kills >= 4) this.advanceStage();
            return;
        }
        if (cleared > 0) this.point(cleared * 50, 'home');
    }

    moveShots() {
        if (this.hold > 0) return;
        const keep = [];
        for (const s of this.shots) {
            s.y--;
            if (s.y < 0) continue;

            if (this.stage === 0) {
                const tk = `${s.x},${s.y}`;
                if (this.trails.delete(tk)) {
                    this.bursts.push({ x: s.x, y: s.y, left: 200 });
                    this.point(60);
                    continue;
                }
                if (s.x === this.rival.x && s.y === this.rival.y) {
                    this.bursts.push({ x: s.x, y: s.y, left: 240 });
                    this.point(120, 'home');
                    this.stageTicks += 3;
                    if (this.stageTicks >= 12) this.advanceStage();
                    continue;
                }
            } else if (this.stage === 1) {
                const hit = this.tanks.find((t) => t.x === s.x && t.y === s.y);
                if (hit) {
                    this.tanks = this.tanks.filter((t) => t !== hit);
                    this.bursts.push({ x: hit.x, y: hit.y, left: 240 });
                    this.kills++;
                    this.point(120, 'home');
                    if (this.kills >= 4) this.advanceStage();
                    continue;
                }
            } else if (this.stage === 2) {
                if (s.y === 1 && s.x !== this.shieldGap) {
                    this.bursts.push({ x: s.x, y: s.y, left: 160 });
                    continue;
                }
                if (s.y === 0 && s.x >= 2 && s.x <= 4) {
                    this.coreHp--;
                    this.bursts.push({ x: s.x, y: 0, left: 260 });
                    this.point(150, 'home');
                    if (this.coreHp <= 0) this.advanceStage();
                    continue;
                }
            }
            keep.push(s);
        }
        this.shots = keep;
    }

    moveEnemyShots() {
        if (this.hold > 0) return;
        this.enemyShots = this.enemyShots.map((s) => ({ ...s, y: s.y + 1 })).filter((s) => s.y < H);
        this.checkCollide();
    }

    beat() {
        if (this.hold > 0) return;
        this.stageTicks++;

        if (this.stage === 0) {
            this.trails.add(`${this.rival.x},${this.rival.y}`);
            if (this.trails.size > 6) {
                const first = this.trails.values().next().value;
                this.trails.delete(first);
            }
            // Rival patrols upper area and drops an occasional spark down.
            let nx = this.rival.x + this.rival.dx;
            if (nx < 0 || nx >= W) { this.rival.dx *= -1; nx = this.rival.x + this.rival.dx; }
            this.rival.x = nx;
            if (this.beats % 2 === 0) {
                this.rival.y = Math.max(0, Math.min(2, this.rival.y + (this.rng() < 0.5 ? 1 : -1)));
            }
            if (this.rng() < (this.mode === 'b' ? 0.5 : 0.35)) {
                this.enemyShots.push({ x: this.rival.x, y: this.rival.y + 1 });
            }
            this.point(40);
            if (this.stageTicks >= 12) this.advanceStage();
        } else if (this.stage === 1) {
            for (const t of this.tanks) {
                t.x += t.dx;
                if (t.x < 0 || t.x >= W) { t.dx *= -1; t.x += t.dx; }
                if (this.rng() < (this.mode === 'b' ? 0.45 : 0.3)) {
                    this.enemyShots.push({ x: t.x, y: t.y + 1 });
                }
            }
            if (this.tanks.length < 2) {
                const y = this.tanks.some((t) => t.y === 0) ? 1 : 0;
                this.tanks.push({ x: this.rng() < 0.5 ? 0 : W - 1, y, dx: this.rng() < 0.5 ? 1 : -1 });
            }
        } else {
            this.shieldGap = (this.shieldGap + 1) % W;
            if (this.rng() < (this.mode === 'b' ? 0.6 : 0.45)) {
                const sx = 2 + Math.floor(this.rng() * 3);
                this.enemyShots.push({ x: sx, y: 2 });
            }
        }
        this.checkCollide();
    }

    checkCollide() {
        if (this.grace > 0 || this.hold > 0) return;
        const hitShot = this.enemyShots.some((s) => s.x === this.player.x && s.y === this.player.y);
        const hitTrail = this.stage === 0 && this.trails.has(`${this.player.x},${this.player.y}`);
        const hitTank = this.stage === 1 && this.tanks.some((t) => t.x === this.player.x && t.y === this.player.y);
        if (!hitShot && !hitTrail && !hitTank) return;
        this.bursts.push({ x: this.player.x, y: this.player.y, left: 400 });
        this.miss([`burst-${this.player.x}-${this.player.y}`]);
    }

    lit() {
        const blink = this.grace > 0 && Math.floor(this.grace / 120) % 2 === 1;
        const ids = [
            `stage-${this.stage}`,
            ...Array.from({ length: this.emp }, (_, i) => `cell-${i}`),
            ...Array.from({ length: Math.max(0, this.lives - 1) }, (_, i) => `life-${i}`),
            ...this.shots.map((s) => `shot-${s.x}-${s.y}`),
            ...this.enemyShots.map((s) => `eshot-${s.x}-${s.y}`),
            ...this.bursts.map((b) => `burst-${b.x}-${b.y}`),
            ...(this.empGlow > 0 ? ['emp-0', 'emp-1', 'emp-2'] : []),
        ];
        if (!blink && this.hold <= 0) {
            ids.push(`hero-${this.player.x}-${this.player.y}`);
        }
        if (this.stage === 0) {
            ids.push(`rival-${this.rival.x}-${this.rival.y}`);
            for (const tk of this.trails) ids.push(`trail-${tk}`);
        } else if (this.stage === 1) {
            for (const t of this.tanks) ids.push(`tank-${t.x}-${t.y}`);
        } else {
            for (let i = 0; i < this.coreHp; i++) ids.push(`core-${i}`);
            for (let x = 0; x < W; x++) if (x !== this.shieldGap) ids.push(`wall-${x}`);
        }
        return ids;
    }

    advise() {
        const danger = (x) => this.enemyShots.some((s) => s.x === x && s.y >= this.player.y - 2)
            || (this.stage === 0 && this.trails.has(`${x},${this.player.y}`));
        if (danger(this.player.x)) {
            if (this.emp > 0 && this.enemyShots.length >= 2) return { dx: 0, dy: 0, drop: true };
            for (const dx of [-1, 1]) {
                const nx = this.player.x + dx;
                if (nx >= 0 && nx < W && !danger(nx)) return { dx, dy: 0, drop: false };
            }
        }
        let targetX = this.player.x;
        if (this.stage === 0) targetX = this.rival.x;
        else if (this.stage === 1 && this.tanks.length) targetX = this.tanks[0].x;
        else if (this.stage === 2) targetX = this.shieldGap;
        const dx = Math.sign(targetX - this.player.x);
        const nx = this.player.x + dx;
        return { dx: dx && !danger(nx) ? dx : 0, dy: 0, drop: false };
    }
}

const CELL_X = (x) => 72 + x * 56;
const CELL_Y = (y) => 78 + y * 58;

function places() {
    const all = {};
    // Stage pips across the top center.
    for (let s = 0; s < 3; s++) {
        all[`stage-${s}`] = { colour: BLUE, d: 'M-10-5H10V5H-10Z', x: 212 + s * 28, y: 18 };
    }
    for (let i = 0; i < MAX_EMP; i++) {
        all[`cell-${i}`] = { colour: AMBER, d: 'M0-8L8 0 0 8-8 0Z', x: 226 + i * 28, y: 38 };
    }
    for (let i = 0; i < 3; i++) {
        all[`emp-${i}`] = { colour: AMBER, d: 'M-180-3H180V3H-180Z', x: 240, y: 120 + i * 80 };
    }
    for (let i = 0; i < 3; i++) {
        all[`core-${i}`] = { colour: AMBER, d: 'M-16-14H16V14H-16ZM-8-6H8V6H-8Z', x: CELL_X(2 + i), y: CELL_Y(0) };
    }
    for (let x = 0; x < W; x++) {
        all[`wall-${x}`] = { colour: BLUE, d: 'M-22-8H22V8H-22Z', x: CELL_X(x), y: CELL_Y(1) };
    }

    for (let y = 0; y < H; y++) {
        for (let x = 0; x < W; x++) {
            const px = CELL_X(x);
            const py = CELL_Y(y);
            all[`hero-${x}-${y}`] = {
                colour: CYAN,
                d: 'M0-16L14 10 5 10 5 16-5 16-5 10-14 10Z',
                x: px, y: py,
            };
            all[`rival-${x}-${y}`] = {
                colour: RED,
                d: 'M-14-10H14L8 12H-8Z',
                x: px, y: py,
            };
            all[`trail-${x},${y}`] = {
                colour: RED,
                d: 'M-16-4H16V4H-16Z',
                x: px, y: py,
            };
            all[`tank-${x}-${y}`] = {
                colour: RED,
                d: 'M-16-12H16V10H-16ZM-4-18H4V-12H-4Z',
                x: px, y: py,
            };
            all[`shot-${x}-${y}`] = {
                colour: GREEN,
                d: 'M-3-12H3V12H-3Z',
                x: px, y: py,
            };
            all[`eshot-${x}-${y}`] = {
                colour: AMBER,
                d: 'M0-10L6 0 0 10-6 0Z',
                x: px, y: py,
            };
            all[`burst-${x}-${y}`] = {
                colour: AMBER,
                d: 'M0-18L5-6 17-9 10 0 17 9 5 6 0 18-5 6-17 9-10 0-17-9-5-6Z',
                x: px, y: py,
            };
        }
    }
    for (let i = 0; i < 3; i++) {
        all[`life-${i}`] = { colour: CYAN, d: 'M0-11L9 9H-9Z', x: 438 - i * 32, y: 24 };
    }
    Object.assign(all, digitPlaces(24, 8, 5, GREEN));
    return all;
}

export default {
    id: 'grid-trio',
    name: 'Grid Trio',
    tagline: 'Three glowing trials in one machine: light trails, roaming tanks, and the rotating core.',
    like: { name: 'Tron', year: 1982 },
    how: [
        'Use the joystick to steer across the grid and Fire to shoot cyan discs upward.',
        'Stage 1 (Cycles): dodge the red trails and sparks for 12 beats to advance.',
        'Stage 2 (Tanks): destroy 4 patrolling red tanks.',
        'Stage 3 (Core): fire through the moving gap in the blue shield to hit the amber core 3 times.',
        'Press EMP to wipe enemy sparks, trim trails, or blast a tank. Two charges per loop; extra life at 1,000 points.',
    ],
    drops: ['EMP', 'clears sparks and trims trails'],
    scores: 'Trail/spark cleared 50–60. Tank or cycle hit 120. Core hit 150. Stage cleared 400+. Extra life at 1,000.',
    games: { a: 'Skill 1', b: 'Skill 2' },
    digits: 5,
    number: (n) => number(n, 5),
    still: [
        'stage-0', 'cell-0', 'cell-1', 'life-0', 'life-1',
        'hero-2-4', 'rival-5-0', 'trail-4,0', 'trail-3,0', 'shot-2-2', 'eshot-5-2',
        'core-0', 'core-1', 'core-2',
    ],
    create: (options) => new GridTrio(options),
    places,
};
