import { Machine } from '../machine.js';
import { CYAN, RED, AMBER, GREEN, BLUE, digitPlaces, number } from '../glow.js';

const COLUMNS = 9;
const ROWS = 7;
const LOW = 2;
const HIGH = 6;
const MAX_SHOTS = 2;
const MAX_PULSES = 2;
const SHIELD_MS = 1400;

class SkyRaid extends Machine {
    constructor(options) {
        super(options);
        this.waves = 0;
        this.restart();
    }

    restart() {
        this.ship = { c: 2, r: 4 };
        this.structures = [];
        this.enemies = [];
        this.mines = [];
        this.shots = [];
        this.bursts = [];
        this.pulses = MAX_PULSES;
        this.pulseGlow = 0;
        this.bankMark = false;
        this.grace = SHIELD_MS;
        this.reload = 0;
    }

    beatMs() {
        const slow = this.mode === 'b' ? 320 : 390;
        return Math.max(130, slow / (1 + 0.16 * this.waves));
    }

    passing(ms) {
        this.grace = Math.max(0, this.grace - ms);
        this.pulseGlow = Math.max(0, this.pulseGlow - ms);
        this.reload = Math.max(0, this.reload - ms);
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        if (this.firing) this.fire();
        if (this.stick.dx || this.stick.dy) this.every('steer', 120, ms, () => this.steer());
        this.every('shots', 44, ms, () => this.moveShots());
        this.every('mines', 76, ms, () => this.moveMines());
    }

    button(b) {
        if (b === 'fire') this.fire();
        if (b === 'drop') this.pulse();
    }

    steer() {
        if (this.stick.dx > 0) this.bankMark = true;
        this.ship.c = Math.max(0, Math.min(COLUMNS - 1, this.ship.c + this.stick.dx));
        this.ship.r = Math.max(LOW, Math.min(HIGH, this.ship.r + this.stick.dy));
        this.collide();
    }

    fire() {
        if (this.reload > 0 || this.shots.length >= MAX_SHOTS) return;
        this.reload = 170;
        this.shots.push({ c: this.ship.c, r: this.ship.r });
        this.sounds.push('shot');
    }

    pulse() {
        if (this.pulses <= 0) return;
        this.pulses--;
        this.pulseGlow = 260;
        this.sounds.push('stage');
        const near = (t) => Math.abs(t.c - this.ship.c) <= 2 && Math.abs(t.r - this.ship.r) <= 2;
        const clearedEnemies = this.enemies.filter(near);
        const clearedMines = this.mines.filter(near);
        this.enemies = this.enemies.filter((t) => !near(t));
        this.mines = this.mines.filter((t) => !near(t));
        for (const t of [...clearedEnemies, ...clearedMines]) {
            this.burst(t.c, t.r);
            this.point(t.kind === 'ace' ? 70 : 50);
        }
    }

    moveShots() {
        for (const s of this.shots) {
            s.c++;
            const hitEnemy = this.enemies.find((e) => e.c === s.c && e.r === s.r);
            if (hitEnemy) {
                s.done = true;
                this.enemies = this.enemies.filter((e) => e !== hitEnemy);
                this.burst(hitEnemy.c, hitEnemy.r);
                this.point(hitEnemy.kind === 'ace' ? 70 : 50);
                continue;
            }
            const hitBlock = this.structures.find((o) => o.c === s.c && s.r >= o.top && s.r <= o.bottom);
            if (hitBlock) s.done = true;
        }
        this.shots = this.shots.filter((s) => !s.done && s.c < COLUMNS);
    }

    moveMines() {
        for (const m of this.mines) m.c--;
        this.mines = this.mines.filter((m) => m.c >= 0);
        this.collide();
    }

    beat() {
        this.waves += 0.01;
        this.point(40, 'point');
        for (const o of this.structures) o.c--;
        for (const e of this.enemies) {
            e.c--;
            if (e.kind === 'ace' && this.rng() < 0.45) {
                if (e.r < this.ship.r) e.r++;
                else if (e.r > this.ship.r) e.r--;
            }
        }
        this.structures = this.structures.filter((o) => o.c >= 0);
        this.enemies = this.enemies.filter((e) => e.c >= 0);
        for (const e of this.enemies) {
            if (e.c >= 2 && e.c <= COLUMNS - 2 && this.rng() < (e.kind === 'ace' ? 0.34 : 0.2)) {
                this.mines.push({ kind: 'mine', c: e.c - 1, r: e.r });
            }
        }
        this.spawnStructure();
        this.spawnEnemy();
        this.collide();
    }

    spawnStructure() {
        const dense = this.mode === 'b' ? 0.52 : 0.42;
        if (this.rng() > dense) return;
        const top = LOW + Math.floor(this.rng() * 3);
        const height = 1 + (this.rng() < 0.45 ? 1 : 0);
        const bottom = Math.min(HIGH, top + height);
        this.structures.push({ c: COLUMNS - 1, top, bottom });
    }

    spawnEnemy() {
        const limit = Math.min(7, 3 + Math.floor(this.waves) + (this.mode === 'b' ? 1 : 0));
        if (this.enemies.length >= limit || this.rng() > 0.68) return;
        const kind = this.rng() < (0.12 + Math.min(0.2, this.waves * 0.03)) ? 'ace' : 'drone';
        const r = LOW + Math.floor(this.rng() * (HIGH - LOW + 1));
        this.enemies.push({ kind, c: COLUMNS - 1, r });
    }

    collide() {
        if (this.grace > 0 || this.hold > 0) return;
        const hitStructure = this.structures.some((o) => o.c === this.ship.c && this.ship.r >= o.top && this.ship.r <= o.bottom);
        const hitEnemy = this.enemies.some((e) => e.c === this.ship.c && e.r === this.ship.r);
        const hitMine = this.mines.some((m) => m.c === this.ship.c && m.r === this.ship.r);
        if (!(hitStructure || hitEnemy || hitMine)) return;
        this.miss([`burst-${this.ship.c}-${this.ship.r}`]);
    }

    burst(c, r) { this.bursts.push({ c, r, left: 250 }); }

    lit() {
        const flashing = this.grace > 0 && Math.floor(this.grace / 120) % 2 === 1;
        return [
            ...Array.from({ length: COLUMNS }, (_, c) => `lane-${c}`),
            ...(this.pulseGlow > 0 ? Array.from({ length: COLUMNS }, (_, c) => `pulse-${c}`) : []),
            ...(this.bankMark ? ['bankmark-0'] : []),
            ...Array.from({ length: this.pulses }, (_, i) => `pulse-charge-${i}`),
            ...Array.from({ length: Math.max(0, this.lives - 1) }, (_, i) => `life-${i}`),
            ...(flashing || this.hold > 0 ? [] : [`ship-${this.ship.c}-${this.ship.r}`]),
            ...this.structures.flatMap((o) => Array.from({ length: o.bottom - o.top + 1 }, (_, i) => `block-${o.c}-${o.top + i}`)),
            ...this.enemies.map((e) => `${e.kind}-${e.c}-${e.r}`),
            ...this.mines.map((m) => `${m.kind}-${m.c}-${m.r}`),
            ...this.shots.map((s) => `shot-${s.c}-${s.r}`),
            ...this.bursts.map((b) => `burst-${b.c}-${b.r}`),
        ];
    }

    advise() {
        const risk = (c, r) => {
            let score = 0;
            for (const o of this.structures) {
                if (o.c === c && r >= o.top && r <= o.bottom) score += 240;
                if (o.c >= c && o.c <= c + 2 && r >= o.top && r <= o.bottom) score += 20 / (1 + o.c - c);
            }
            for (const e of this.enemies) {
                const dc = e.c - c;
                const dr = Math.abs(e.r - r);
                if (dc === 0 && dr === 0) score += 220;
                if (dc >= 0 && dc <= 2 && dr <= 1) score += 25 / (1 + dc + dr);
            }
            for (const m of this.mines) {
                const dc = m.c - c;
                const dr = Math.abs(m.r - r);
                if (dc === 0 && dr === 0) score += 200;
                if (dc >= 0 && dc <= 2 && dr <= 1) score += 22 / (1 + dc + dr);
            }
            return score;
        };
        const choices = [];
        for (const dx of [-1, 0, 1]) for (const dy of [-1, 0, 1]) {
            const c = Math.max(0, Math.min(COLUMNS - 1, this.ship.c + dx));
            const r = Math.max(LOW, Math.min(HIGH, this.ship.r + dy));
            choices.push({ dx, dy, c, r, risk: risk(c, r) });
        }
        choices.sort((a, b) => a.risk - b.risk);
        const best = choices[0];
        const pressure = this.enemies.filter((e) => e.c <= this.ship.c + 2 && Math.abs(e.r - this.ship.r) <= 1).length
            + this.mines.filter((m) => m.c <= this.ship.c + 2 && Math.abs(m.r - this.ship.r) <= 1).length;
        return { dx: best.dx, dy: best.dy, drop: this.pulses > 0 && pressure >= 4 };
    }
}

const SHAPES = {
    ship: [CYAN, 'M-16 8L-11 0-8-6-2-11H2L8-6 11 0 16 8 7 6 0 12-7 6ZM-3-3a2 2 0 1 0 4 0 2 2 0 1 0-4 0Z'],
    drone: [AMBER, 'M-13 3C-9-7 9-7 13 3L7 9H-7ZM-5 3a1.500 1.500 0 1 0 3 0 1.500 1.500 0 1 0-3 0ZM2 3a1.500 1.500 0 1 0 3 0 1.500 1.500 0 1 0-3 0Z'],
    ace: [RED, 'M0-14L7-6 15-5 10 2 13 11 4 8-4 8-13 11-10 2-15-5-7-6Z'],
    mine: [RED, 'M0-10L4-4 10 0 4 4 0 10-4 4-10 0-4-4ZM0-15V-10M15 0H10M0 15V10M-15 0H-10'],
    shot: [GREEN, 'M-2-8H2V8H-2Z'],
    burst: [AMBER, 'M0-16L4-6 13-9 9 0 16 4 7 6 9 15 0 11-9 15-7 6-16 4-9 0-13-9-4-6Z'],
};

function places() {
    const all = {};
    for (let c = 0; c < COLUMNS; c++) {
        for (let r = 0; r < ROWS; r++) {
            const x = 48 + c * 48;
            const y = 62 + r * 41;
            all[`ship-${c}-${r}`] = { colour: SHAPES.ship[0], d: SHAPES.ship[1], x, y };
            all[`drone-${c}-${r}`] = { colour: SHAPES.drone[0], d: SHAPES.drone[1], x, y };
            all[`ace-${c}-${r}`] = { colour: SHAPES.ace[0], d: SHAPES.ace[1], x, y };
            all[`mine-${c}-${r}`] = { colour: SHAPES.mine[0], d: SHAPES.mine[1], x, y };
            all[`shot-${c}-${r}`] = { colour: SHAPES.shot[0], d: SHAPES.shot[1], x, y };
            all[`block-${c}-${r}`] = { colour: BLUE, d: 'M-18-11H18V11H-18Z', x, y };
            all[`burst-${c}-${r}`] = { colour: SHAPES.burst[0], d: SHAPES.burst[1], x, y };
            if (r === 1) all[`lane-${c}`] = { colour: BLUE, d: 'M-20 0L-8-4 8-4 20 0 8 4-8 4Z', x, y: y + 6 };
            all[`pulse-${c}`] = { colour: AMBER, d: 'M-20 0L-10-4 0 0 10-4 20 0 10 4 0 0-10 4Z', x, y: 205 };
        }
    }
    Object.assign(all, digitPlaces(24, 6, 5, GREEN));
    for (let i = 0; i < MAX_PULSES; i++) all[`pulse-charge-${i}`] = { colour: AMBER, d: 'M0-11L3-3 11 0 3 3 0 11-3 3-11 0-3-3Z', x: 252 + i * 26, y: 22 };
    all['bankmark-0'] = { colour: GREEN, d: 'M-10-10H10V10H-10Z', x: 24, y: 24 };
    for (let i = 0; i < 3; i++) all[`life-${i}`] = { colour: CYAN, d: SHAPES.ship[1], x: 440 - i * 46, y: 22 };
    return all;
}

export default {
    id: 'sky-raid',
    name: 'Sky Raid',
    tagline: 'A slanted skyline, stacked towers, and nowhere safe for long.',
    like: { name: 'Zaxxon', year: 1983 },
    how: [
        'Steer with the joystick in all directions to bank and change height.',
        'Hold Fire for rapid shots. Drones score 40 and ace fighters score 60.',
        'Pulse is your emergency clear: it wipes nearby enemies, mines and fire lanes.',
        'Towers slide in as the city scrolls. Hit one, an enemy, or a mine and you lose a life.',
        'You start with three lives, plus one extra at 1,000 points.',
    ],
    drops: ['Pulse', 'fires a short-range pulse'],
    scores: 'Survival 40 each beat. Drone 50. Ace fighter 70. Extra life at 1,000.',
    games: { a: 'Skill 1', b: 'Skill 2' },
    digits: 5,
    number: (n) => number(n, 5),
    still: ['ship-2-4', 'drone-5-3', 'ace-7-4', 'mine-6-5', 'block-4-3', 'block-4-4', 'shot-3-4',
        ...Array.from({ length: COLUMNS }, (_, c) => `lane-${c}`),
        ...Array.from({ length: MAX_PULSES }, (_, i) => `pulse-charge-${i}`), 'life-0', 'life-1'],
    create: (options) => new SkyRaid(options),
    places,
};
