import { Machine } from '../machine.js';
import { CYAN, RED, AMBER, GREEN, BLUE, digitPlaces, number } from '../glow.js';

const COLUMNS = 9;
const ROWS = 5;
const FLOOR = 4;
const MAX_SHOTS = 2;
const MAX_ROLLS = 2;
const SHIELD_MS = 1200;

class HighNoonLane extends Machine {
    constructor(options) {
        super(options);
        this.rounds = 0;
        this.restart();
    }

    restart() {
        this.gunslinger = { c: 1, r: FLOOR };
        this.outlaws = [];
        this.shots = [];
        this.enemyShots = [];
        this.bursts = [];
        this.rolls = MAX_ROLLS;
        this.rollGlow = 0;
        this.grace = SHIELD_MS;
        this.reload = 0;
    }

    beatMs() {
        const base = this.mode === 'b' ? 320 : 380;
        return Math.max(130, base / (1 + 0.16 * this.rounds));
    }

    passing(ms) {
        this.grace = Math.max(0, this.grace - ms);
        this.rollGlow = Math.max(0, this.rollGlow - ms);
        this.reload = Math.max(0, this.reload - ms);
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        if (this.firing) this.fire();
        if (this.stick.dx || this.stick.dy) this.every('steer', 120, ms, () => this.steer());
        this.every('shots', 44, ms, () => this.moveShots());
        this.every('enemy', 56, ms, () => this.moveEnemyShots());
    }

    steer() {
        this.gunslinger.c = Math.max(0, Math.min(COLUMNS - 1, this.gunslinger.c + this.stick.dx));
        this.collide();
    }

    button(b) {
        if (b === 'fire') this.fire();
        if (b === 'drop') this.roll();
    }

    fire() {
        if (this.reload > 0 || this.shots.length >= MAX_SHOTS) return;
        this.reload = 170;
        this.shots.push({ c: this.gunslinger.c, r: this.gunslinger.r - 1 });
        this.sounds.push('shot');
    }

    roll() {
        if (this.rolls <= 0) return;
        this.rolls--;
        this.rollGlow = 260;
        this.sounds.push('stage');
        this.gunslinger.c = Math.min(COLUMNS - 1, this.gunslinger.c + 1);
        const near = (x) => Math.abs(x.c - this.gunslinger.c) <= 1 && Math.abs(x.r - this.gunslinger.r) <= 1;
        const cleared = this.enemyShots.filter(near);
        this.enemyShots = this.enemyShots.filter((x) => !near(x));
        for (const x of cleared) {
            this.burst(x.c, x.r);
            this.point(45);
        }
    }

    moveShots() {
        for (const s of this.shots) {
            s.r--;
            const hit = this.outlaws.find((o) => o.c === s.c && o.r === s.r);
            if (!hit) continue;
            s.done = true;
            this.outlaws = this.outlaws.filter((o) => o !== hit);
            this.burst(hit.c, hit.r);
            this.point(hit.kind === 'sharpshooter' ? 90 : 60);
        }
        this.shots = this.shots.filter((s) => !s.done && s.r >= 0);
    }

    moveEnemyShots() {
        for (const s of this.enemyShots) s.r++;
        this.enemyShots = this.enemyShots.filter((s) => s.r <= FLOOR);
        this.collide();
    }

    beat() {
        this.rounds += 0.01;
        this.point(90, 'point');
        for (const o of this.outlaws) {
            o.r++;
            if (o.kind === 'sharpshooter' && this.rng() < 0.35) {
                if (o.c < this.gunslinger.c) o.c++;
                else if (o.c > this.gunslinger.c) o.c--;
            }
        }
        this.outlaws = this.outlaws.filter((o) => o.r <= FLOOR);
        for (const o of this.outlaws) {
            if (o.r <= FLOOR - 1 && this.rng() < (o.kind === 'sharpshooter' ? 0.35 : 0.22)) {
                this.enemyShots.push({ c: o.c, r: o.r + 1 });
            }
            if (o.r === FLOOR && Math.abs(o.c - this.gunslinger.c) <= 1) {
                this.miss([`burst-${this.gunslinger.c}-${this.gunslinger.r}`]);
                return;
            }
        }
        this.spawn();
        this.collide();
    }

    spawn() {
        const cap = Math.min(7, 3 + Math.floor(this.rounds) + (this.mode === 'b' ? 1 : 0));
        while (this.outlaws.length < cap && this.rng() < 0.7) {
            const kind = this.rng() < (0.18 + Math.min(0.2, this.rounds * 0.02)) ? 'sharpshooter' : 'bandit';
            const c = Math.floor(this.rng() * COLUMNS);
            if (this.outlaws.some((o) => o.c === c && o.r <= 1)) break;
            this.outlaws.push({ c, r: 0, kind });
        }
    }

    collide() {
        if (this.grace > 0 || this.hold > 0) return;
        const hit = this.outlaws.some((o) => o.c === this.gunslinger.c && o.r === this.gunslinger.r)
            || this.enemyShots.some((s) => s.c === this.gunslinger.c && s.r === this.gunslinger.r);
        if (!hit) return;
        this.miss([`burst-${this.gunslinger.c}-${this.gunslinger.r}`]);
    }

    burst(c, r) { this.bursts.push({ c, r, left: 250 }); }

    lit() {
        const flashing = this.grace > 0 && Math.floor(this.grace / 120) % 2 === 1;
        return [
            ...Array.from({ length: COLUMNS }, (_, c) => `lane-${c}`),
            ...(this.rollGlow > 0 ? Array.from({ length: COLUMNS }, (_, c) => `rollflash-${c}`) : []),
            ...Array.from({ length: this.rolls }, (_, i) => `roll-${i}`),
            ...Array.from({ length: Math.max(0, this.lives - 1) }, (_, i) => `life-${i}`),
            ...(flashing || this.hold > 0 ? [] : [`gunslinger-${this.gunslinger.c}-${this.gunslinger.r}`]),
            ...this.outlaws.map((o) => `${o.kind}-${o.c}-${o.r}`),
            ...this.shots.map((s) => `shot-${s.c}-${s.r}`),
            ...this.enemyShots.map((s) => `enemyshot-${s.c}-${s.r}`),
            ...this.bursts.map((b) => `burst-${b.c}-${b.r}`),
        ];
    }

    advise() {
        const risk = (c) => {
            let score = 0;
            for (const o of this.outlaws) {
                const dc = Math.abs(o.c - c);
                if (o.r >= FLOOR - 1 && dc <= 1) score += 40;
                if (o.r >= FLOOR - 2 && dc <= 1) score += 16;
            }
            for (const s of this.enemyShots) {
                const dc = Math.abs(s.c - c);
                if (s.r >= FLOOR - 1 && dc === 0) score += 50;
                if (s.r >= FLOOR - 2 && dc <= 1) score += 14;
            }
            return score;
        };
        const moves = [-1, 0, 1].map((dx) => {
            const c = Math.max(0, Math.min(COLUMNS - 1, this.gunslinger.c + dx));
            return { dx, c, risk: risk(c) };
        }).sort((a, b) => a.risk - b.risk);
        const best = moves[0];
        const danger = this.enemyShots.filter((s) => Math.abs(s.c - this.gunslinger.c) <= 1 && s.r >= FLOOR - 1).length;
        return { dx: best.dx, dy: 0, drop: this.rolls > 0 && danger >= 2 };
    }
}

function places() {
    const all = {};
    for (let c = 0; c < COLUMNS; c++) {
        for (let r = 0; r < ROWS; r++) {
            const x = 48 + c * 48;
            const y = 62 + r * 52;
            all[`gunslinger-${c}-${r}`] = { colour: CYAN, d: 'M-12 12H-6V2H-10V-8H-3V-2H3V-8H10V2H6V12H12V16H-12ZM-3-12a3 3 0 1 0 6 0 3 3 0 1 0-6 0Z', x, y };
            all[`bandit-${c}-${r}`] = { colour: AMBER, d: 'M-12-3L-6-12H6L12-3V8H-12Z', x, y };
            all[`sharpshooter-${c}-${r}`] = { colour: RED, d: 'M-12-3L-6-12H6L12-3V8H-12ZM-14 2H14V5H-14Z', x, y };
            all[`shot-${c}-${r}`] = { colour: GREEN, d: 'M-2-8H2V8H-2Z', x, y };
            all[`enemyshot-${c}-${r}`] = { colour: RED, d: 'M-2-8H2V8H-2Z', x, y };
            all[`burst-${c}-${r}`] = { colour: AMBER, d: 'M0-16L4-6 13-9 9 0 16 4 7 6 9 15 0 11-9 15-7 6-16 4-9 0-13-9-4-6Z', x, y };
            if (r === FLOOR - 1) all[`lane-${c}`] = { colour: BLUE, d: 'M-20-1H20V1H-20Z', x, y: y + 22 };
            all[`rollflash-${c}`] = { colour: AMBER, d: 'M-20 0L-10-4 0 0 10-4 20 0 10 4 0 0-10 4Z', x, y: 205 };
        }
    }
    Object.assign(all, digitPlaces(24, 6, 5, GREEN));
    for (let i = 0; i < MAX_ROLLS; i++) all[`roll-${i}`] = { colour: AMBER, d: 'M0-11L3-3 11 0 3 3 0 11-3 3-11 0-3-3Z', x: 252 + i * 26, y: 22 };
    for (let i = 0; i < 3; i++) all[`life-${i}`] = { colour: CYAN, d: 'M-12 12H-6V2H-10V-8H-3V-2H3V-8H10V2H6V12H12V16H-12ZM-3-12a3 3 0 1 0 6 0 3 3 0 1 0-6 0Z', x: 440 - i * 46, y: 22 };
    return all;
}

class Duel extends Machine {
    constructor(options) {
        super(options);
        this.points = [0, 0];
        this.held = new Set();
        this.resetRound();
    }

    resetRound() {
        this.columns = [1, 7];
        this.shots = [];
        this.reload = [0, 0];
        this.rest = 0;
        this.timers = {};
    }

    get message() {
        const [a, b] = this.points;
        return 'Blue ' + a + ' / Gold ' + b + (this.over
            ? (a > b ? ' — Blue wins!' : ' — Gold wins!')
            : this.rest && this.tie ? ' — Draw, replay the round.' : ' — First to 3');
    }

    control(action, down) {
        if (!down) return this.held.delete(action);
        if (this.held.has(action) || this.over) return;
        this.held.add(action);
        if (this.rest) return;
        const i = Number(action.at(-1)) - 1;
        if (action.startsWith('fire')) this.fire(i);
        else {
            this.move(i);
            this.timers['step' + i] = 0;
        }
    }

    move(i) {
        const dx = Number(this.held.has('right' + (i + 1))) - Number(this.held.has('left' + (i + 1)));
        this.columns[i] = Math.max(0, Math.min(COLUMNS - 1, this.columns[i] + dx));
    }

    fire(i) {
        if (this.reload[i]) return;
        this.reload[i] = 480;
        this.shots.push({ i, c: this.columns[i], r: i ? 0 : FLOOR, age: 0 });
        this.sounds.push('shot');
    }

    update(ms) {
        if (this.over) return;
        if (this.rest) {
            this.rest -= ms;
            if (this.rest <= 0) this.resetRound();
            return;
        }
        for (const i of [0, 1]) {
            this.every('step' + i, 140, ms, () => this.move(i));
            this.reload[i] = Math.max(0, this.reload[i] - ms);
            if (this.held.has('fire' + (i + 1))) this.fire(i);
        }
        // Resolve both lanes together so simultaneous hits never favour the first player.
        const hits = new Set();
        this.shots = this.shots.filter(s => {
            s.age += ms;
            const steps = Math.floor(s.age / 90);
            s.r = s.i ? steps : FLOOR - steps;
            if (steps < FLOOR) return true;
            if (this.columns[1 - s.i] === s.c) hits.add(s.i);
            return false;
        });
        if (!hits.size) return;
        this.tie = hits.size === 2;
        if (!this.tie) for (const i of hits) this.points[i]++;
        this.rest = 800;
        this.over = this.points.includes(3);
        this.sounds.push(this.over ? 'over' : 'point');
    }

    lit() {
        return [`gunslinger-${this.columns[0]}-${FLOOR}`, `bandit-${this.columns[1]}-0`,
            ...this.shots.map(s => `${s.i ? 'enemyshot' : 'shot'}-${s.c}-${s.r}`)];
    }
}

export default {
    id: 'high-noon-lane',
    name: 'High Noon Lane',
    tagline: 'Sidestep, fire first, and outlast the saloon-line shootout.',
    like: { name: 'Gunfighter', year: 1980 },
    how: [
        'Duel is for two players on one device. Blue uses the arrows and Space, Gold uses A, D and F. First to three hits wins. Simultaneous hits draw the round.',
        'Move left and right with the joystick across the street.',
        'Hold Fire to shoot up the lane. Sharpshooters are worth more than bandits.',
        'Press Roll for a quick dodge that clears nearby incoming shots. You get two each life.',
        'Outlaws and bullets both cost a life on contact. Survive and keep scoring as the pace climbs.',
        'You start with three lives, plus one extra at 1,000 points.',
    ],
    drops: ['Roll', 'dodges and clears nearby shots'],
    scores: 'Survival 90 each beat. Bandit 60. Sharpshooter 90. Roll clear 45. Extra life at 1,000.',
    games: { a: 'Skill 1', b: 'Skill 2', duel: 'Duel' },
    digits: 5,
    number: (n) => number(n, 5),
    still: ['gunslinger-1-4', 'bandit-3-1', 'sharpshooter-6-1', 'shot-1-3', 'enemyshot-5-3', 'burst-4-2',
        ...Array.from({ length: COLUMNS }, (_, c) => `lane-${c}`), 'roll-0', 'roll-1', 'life-0', 'life-1'],
    create: (options) => options.mode === 'duel' ? new Duel(options) : new HighNoonLane(options),
    places,
};
