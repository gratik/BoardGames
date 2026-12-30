import { Machine } from '../machine.js';
import { CYAN, RED, AMBER, GREEN, BLUE, digitPlaces, number } from '../glow.js';

const COLUMNS = 9;
const ROWS = 7;
const LOW = 3;
const HIGH = 6;
const MAX_SHOTS = 2;
const MAX_BOOST = 2;
const FUEL_MAX = 36;
const FUEL_WARN = 7;
const SHIELD_MS = 1400;

class FirefoxF7 extends Machine {
    constructor(options) {
        super(options);
        this.sorties = 0;
        this.restart();
    }

    restart() {
        this.ship = { c: 4, r: 5 };
        this.enemies = [];
        this.shots = [];
        this.missiles = [];
        this.bursts = [];
        this.boost = MAX_BOOST;
        this.boostGlow = 0;
        this.fuel = FUEL_MAX;
        this.grace = SHIELD_MS;
        this.reload = 0;
    }

    beatMs() {
        const slow = this.mode === 'b' ? 350 : 430;
        return Math.max(130, slow / (1 + 0.18 * this.sorties));
    }

    passing(ms) {
        this.grace = Math.max(0, this.grace - ms);
        this.boostGlow = Math.max(0, this.boostGlow - ms);
        this.reload = Math.max(0, this.reload - ms);
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        if (this.firing) this.fire();
        if (this.stick.dx || this.stick.dy) this.every('steer', 120, ms, () => this.steer());
        this.every('shots', 42, ms, () => this.moveShots());
        this.every('missiles', 72, ms, () => this.moveMissiles());
        this.every('fuel', 1000, ms, () => this.burnFuel());
    }

    button(b) {
        if (b === 'fire') this.fire();
        if (b === 'drop') this.afterburn();
    }

    steer() {
        this.ship.c = Math.max(0, Math.min(COLUMNS - 1, this.ship.c + this.stick.dx));
        this.ship.r = Math.max(LOW, Math.min(HIGH, this.ship.r + this.stick.dy));
        this.collide();
    }

    fire() {
        if (this.reload > 0 || this.shots.length >= MAX_SHOTS) return;
        this.reload = 180;
        this.shots.push({ c: this.ship.c, r: this.ship.r - 1 });
        this.sounds.push('shot');
    }

    afterburn() {
        if (this.boost <= 0) return;
        this.boost--;
        this.boostGlow = 260;
        this.sounds.push('stage');
        const near = (t) => t.r >= this.ship.r - 2 && Math.abs(t.c - this.ship.c) <= 2;
        const caught = this.enemies.filter(near);
        this.enemies = this.enemies.filter((t) => !near(t));
        this.missiles = this.missiles.filter((m) => !near(m));
        for (const t of caught) {
            this.burst(t.c, t.r);
            this.point(t.kind === 'ace' ? 60 : 40);
        }
    }

    burnFuel() {
        this.fuel--;
        if (this.fuel <= 0) {
            this.miss([`burst-${this.ship.c}-${this.ship.r}`]);
            this.fuel = FUEL_MAX;
            return;
        }
        if (this.fuel <= FUEL_WARN) this.sounds.push('low');
    }

    moveShots() {
        for (const s of this.shots) {
            s.r--;
            const hit = this.enemies.find((e) => e.c === s.c && e.r === s.r);
            if (!hit) continue;
            s.done = true;
            this.enemies = this.enemies.filter((e) => e !== hit);
            this.burst(hit.c, hit.r);
            this.point(hit.kind === 'ace' ? 60 : 40);
        }
        this.shots = this.shots.filter((s) => !s.done && s.r >= 0);
    }

    moveMissiles() {
        for (const m of this.missiles) m.r++;
        this.missiles = this.missiles.filter((m) => m.r <= HIGH);
        this.collide();
    }

    beat() {
        this.sorties += 0.01;
        this.point(20, 'point');
        for (const e of this.enemies) {
            e.r++;
            if (e.kind === 'ace' && this.rng() < 0.4) {
                if (e.c < this.ship.c) e.c++;
                else if (e.c > this.ship.c) e.c--;
            } else if (this.rng() < 0.22) {
                e.c = Math.max(0, Math.min(COLUMNS - 1, e.c + (this.rng() < 0.5 ? -1 : 1)));
            }
        }
        this.enemies = this.enemies.filter((e) => e.r <= HIGH);
        for (const e of this.enemies) {
            if (e.r >= 1 && e.r <= HIGH - 1 && this.rng() < (e.kind === 'ace' ? 0.32 : 0.2)) {
                this.missiles.push({ c: e.c, r: e.r + 1 });
            }
        }
        this.spawn();
        this.collide();
    }

    spawn() {
        const wanted = Math.min(7, 3 + Math.floor(this.sorties) + (this.mode === 'b' ? 1 : 0));
        while (this.enemies.length < wanted && this.rng() < 0.72) {
            const kind = this.rng() < (0.12 + Math.min(0.2, this.sorties * 0.02)) ? 'ace' : 'drone';
            const c = Math.floor(this.rng() * COLUMNS);
            if (this.enemies.some((e) => e.c === c && e.r <= 1)) break;
            this.enemies.push({ c, r: 0, kind });
        }
    }

    collide() {
        if (this.grace > 0 || this.hold > 0) return;
        const hit = this.enemies.some((e) => e.c === this.ship.c && e.r === this.ship.r)
            || this.missiles.some((m) => m.c === this.ship.c && m.r === this.ship.r);
        if (!hit) return;
        this.miss([`burst-${this.ship.c}-${this.ship.r}`]);
    }

    burst(c, r) { this.bursts.push({ c, r, left: 250 }); }

    lit() {
        const flashing = this.grace > 0 && Math.floor(this.grace / 120) % 2 === 1;
        return [
            ...Array.from({ length: COLUMNS }, (_, c) => `horizon-${c}`),
            ...Array.from({ length: Math.ceil(this.fuel / FUEL_MAX * 10) }, (_, i) => `fuel-${i}`),
            ...(this.boostGlow > 0 ? Array.from({ length: COLUMNS }, (_, c) => `boostflash-${c}`) : []),
            ...Array.from({ length: this.boost }, (_, i) => `boost-${i}`),
            ...Array.from({ length: Math.max(0, this.lives - 1) }, (_, i) => `life-${i}`),
            ...(flashing || this.hold > 0 ? [] : [`ship-${this.ship.c}-${this.ship.r}`]),
            ...this.enemies.map((e) => `${e.kind}-${e.c}-${e.r}`),
            ...this.shots.map((s) => `shot-${s.c}-${s.r}`),
            ...this.missiles.map((m) => `missile-${m.c}-${m.r}`),
            ...this.bursts.map((b) => `burst-${b.c}-${b.r}`),
        ];
    }

    advise() {
        const risk = (c, r) => {
            let score = 0;
            for (const e of this.enemies) {
                const dc = Math.abs(e.c - c);
                const dr = e.r - r;
                if (dc === 0 && dr === 0) score += 200;
                if (dc <= 1 && dr >= -1 && dr <= 2) score += 28 / (1 + dc + Math.abs(dr));
                if (e.kind === 'ace' && dr <= 1 && dr >= -2) score += 10;
            }
            for (const m of this.missiles) {
                const dc = Math.abs(m.c - c);
                const dr = m.r - r;
                if (dc === 0 && dr === 0) score += 180;
                if (dc <= 1 && dr >= -1 && dr <= 2) score += 22 / (1 + dc + Math.abs(dr));
            }
            if (this.fuel <= FUEL_WARN && r > LOW) score += 6;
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
        const near = this.enemies.filter((e) => e.r >= this.ship.r - 2 && Math.abs(e.c - this.ship.c) <= 2).length
            + this.missiles.filter((m) => m.r >= this.ship.r - 1 && Math.abs(m.c - this.ship.c) <= 2).length;
        return { dx: best.dx, dy: best.dy, drop: this.boost > 0 && near >= 4 };
    }
}

const SHAPES = {
    ship: [CYAN, 'M-17 10L-12 1-9-5-3-10H3L9-5 12 1 17 10 8 8 0 15-8 8ZM-3-3a2 2 0 1 0 4 0 2 2 0 1 0-4 0Z'],
    drone: [AMBER, 'M-13 3C-9-7 9-7 13 3L7 9H-7ZM-5 3a1.500 1.500 0 1 0 3 0 1.500 1.500 0 1 0-3 0ZM2 3a1.500 1.500 0 1 0 3 0 1.500 1.500 0 1 0-3 0Z'],
    ace: [RED, 'M0-14L7-6 15-5 10 2 13 11 4 8-4 8-13 11-10 2-15-5-7-6Z'],
    shot: [GREEN, 'M-2-8H2V8H-2Z'],
    missile: [RED, 'M-4-7H4L2 7H-2Z'],
    burst: [AMBER, 'M0-16L4-6 13-9 9 0 16 4 7 6 9 15 0 11-9 15-7 6-16 4-9 0-13-9-4-6Z'],
    horizon: [BLUE, 'M-24-1H24V1H-24Z'],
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
            all[`shot-${c}-${r}`] = { colour: SHAPES.shot[0], d: SHAPES.shot[1], x, y };
            all[`missile-${c}-${r}`] = { colour: SHAPES.missile[0], d: SHAPES.missile[1], x, y };
            all[`burst-${c}-${r}`] = { colour: SHAPES.burst[0], d: SHAPES.burst[1], x, y };
            if (r === 2) all[`horizon-${c}`] = { colour: SHAPES.horizon[0], d: SHAPES.horizon[1], x, y: y + 8 };
            all[`boostflash-${c}`] = { colour: AMBER, d: 'M-20 0L-10-4 0 0 10-4 20 0 10 4 0 0-10 4Z', x, y: 205 };
        }
    }
    Object.assign(all, digitPlaces(24, 6, 5, GREEN));
    for (let i = 0; i < 10; i++) all[`fuel-${i}`] = { colour: i < 2 ? RED : GREEN, d: 'M-18-4H18V4H-18Z', x: 48 + i * 43, y: 354 };
    for (let i = 0; i < MAX_BOOST; i++) all[`boost-${i}`] = { colour: AMBER, d: 'M0-11L3-3 11 0 3 3 0 11-3 3-11 0-3-3Z', x: 252 + i * 26, y: 22 };
    for (let i = 0; i < 3; i++) all[`life-${i}`] = { colour: CYAN, d: SHAPES.ship[1], x: 440 - i * 46, y: 22 };
    return all;
}

export default {
    id: 'firefox-f7',
    name: 'Firefox F-7',
    tagline: 'A cockpit full of warning lights and a sky full of trouble.',
    like: { name: 'Firefox F-7', year: 1983 },
    how: [
        'Steer with the joystick. You can climb and dive as well as bank left and right.',
        'Hold Fire to keep shooting. Ace fighters are worth more than drones.',
        'Use Boost to burn out nearby targets and missiles in a pinch. You only get two each life.',
        'Your fuel bar drains steadily. Running dry costs a life, then the tank refills.',
        'You start with three lives, plus one extra at 1,000 points.',
    ],
    drops: ['Boost', 'fires the afterburner'],
    scores: 'Survival 20 each beat. Drone 40. Ace fighter 60. Extra life at 1,000.',
    games: { a: 'Skill 1', b: 'Skill 2' },
    digits: 5,
    number: (n) => number(n, 5),
    still: ['ship-4-5', 'drone-2-1', 'drone-6-2', 'ace-4-1', 'shot-4-3', 'missile-6-4', 'burst-2-2',
        ...Array.from({ length: COLUMNS }, (_, c) => `horizon-${c}`),
        ...Array.from({ length: 8 }, (_, i) => `fuel-${i}`), 'boost-0', 'boost-1', 'life-0', 'life-1'],
    create: (options) => new FirefoxF7(options),
    places,
};
