import { Machine } from '../machine.js';
import { CYAN, RED, AMBER, GREEN, BLUE, digitPlaces, number } from '../glow.js';

const COLUMNS = 11;
const ROWS = 7;
const LOW = 3;
const HIGH = 6;
const MAX_SHOTS = 2;
const MAX_PULSE = 2;
const SAFE_LEFT = 0;
const SAFE_RIGHT = 20;
const LOSE_LIMIT = 5;

class SentinelDrift extends Machine {
    constructor(options) {
        super(options);
        this.waves = 0;
        this.restart();
    }

    restart() {
        this.offset = 0;
        this.lost = 0;
        this.ship = { c: 5, r: 4 };
        this.shots = [];
        this.enemies = [];
        this.civilians = [2, 5, 8, 13, 18].map((c) => ({ c }));
        this.carry = null;
        this.bursts = [];
        this.pulse = MAX_PULSE;
        this.pulseGlow = 0;
        this.grace = 1300;
        this.reload = 0;
    }

    beatMs() {
        const base = this.mode === 'b' ? 330 : 390;
        return Math.max(130, base / (1 + 0.16 * this.waves));
    }

    passing(ms) {
        this.grace = Math.max(0, this.grace - ms);
        this.pulseGlow = Math.max(0, this.pulseGlow - ms);
        this.reload = Math.max(0, this.reload - ms);
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        if (this.firing) this.fire();
        if (this.stick.dx || this.stick.dy) this.every('steer', 120, ms, () => this.steer());
        this.every('shots', 44, ms, () => this.moveShots());
    }

    steer() {
        this.ship.c = Math.max(0, Math.min(SAFE_RIGHT, this.ship.c + this.stick.dx));
        this.offset = Math.max(this.ship.c - COLUMNS + 1, Math.min(this.offset, this.ship.c));
        this.ship.r = Math.max(LOW, Math.min(HIGH, this.ship.r + this.stick.dy));
        this.pickOrDrop();
        this.collide();
    }

    button(b) {
        if (b === 'fire') this.fire();
        if (b === 'drop') this.pulseBlast();
    }

    fire() {
        if (this.reload > 0 || this.shots.length >= MAX_SHOTS) return;
        this.reload = 190;
        this.shots.push({ c: this.ship.c, r: this.ship.r - 1 });
        this.sounds.push('shot');
    }

    pulseBlast() {
        if (this.pulse <= 0) return;
        this.pulse--;
        this.pulseGlow = 260;
        this.sounds.push('stage');
        const near = (e) => Math.abs(e.c - this.ship.c) <= 1 && Math.abs(e.r - this.ship.r) <= 1;
        const cleared = this.enemies.filter(near);
        this.enemies = this.enemies.filter((e) => !near(e));
        for (const e of cleared) {
            this.burst(e.c, e.r);
            this.point(e.carry ? 80 : 45);
            if (e.carry) this.civilians.push({ c: e.c });
        }
    }

    moveShots() {
        for (const s of this.shots) {
            s.r--;
            const hit = this.enemies.find((e) => e.c === s.c && e.r === s.r);
            if (!hit) continue;
            s.done = true;
            this.enemies = this.enemies.filter((e) => e !== hit);
            this.burst(hit.c, hit.r);
            this.point(hit.carry ? 70 : 40);
            if (hit.carry) this.civilians.push({ c: hit.c });
        }
        this.shots = this.shots.filter((s) => !s.done && s.r >= 0);
    }

    beat() {
        this.point(18, 'point');
        this.waves += 0.008;
        this.moveEnemies();
        this.spawn();
        this.pickOrDrop();
        this.collide();
    }

    moveEnemies() {
        for (const e of this.enemies) {
            if (!e.carry) {
                if (e.r < HIGH) e.r++;
                if (e.c < this.ship.c) e.c++;
                else if (e.c > this.ship.c) e.c--;
                const civ = this.civilians.find((x) => x.c === e.c && e.r === HIGH);
                if (civ) {
                    e.carry = true;
                    this.civilians = this.civilians.filter((x) => x !== civ);
                    this.sounds.push('drop');
                }
            } else {
                if (e.r > LOW) e.r--;
                e.c += e.c < SAFE_RIGHT / 2 ? -1 : 1;
                e.c = Math.max(0, Math.min(SAFE_RIGHT, e.c));
                if (e.r === LOW && (e.c === SAFE_LEFT || e.c === SAFE_RIGHT)) {
                    this.lost++;
                    e.done = true;
                }
            }
        }
        this.enemies = this.enemies.filter((e) => !e.done);
        if (this.lost >= LOSE_LIMIT) this.miss([`loss-${LOSE_LIMIT - 1}`]);
    }

    spawn() {
        const cap = Math.min(8, 3 + Math.floor(this.waves) + (this.mode === 'b' ? 1 : 0));
        while (this.enemies.length < cap && this.rng() < 0.68) {
            const c = Math.floor(this.rng() * (SAFE_RIGHT + 1));
            if (this.enemies.some((e) => e.c === c && e.r <= 1)) break;
            this.enemies.push({ c, r: 0, carry: false });
        }
        if (this.civilians.length < 2 && this.rng() < 0.4) {
            const c = 1 + Math.floor(this.rng() * (SAFE_RIGHT - 1));
            if (!this.civilians.some((x) => x.c === c)) this.civilians.push({ c });
        }
    }

    pickOrDrop() {
        if (!this.carry && this.ship.r === HIGH) {
            const civ = this.civilians.find((x) => x.c === this.ship.c);
            if (civ) {
                this.carry = { c: civ.c };
                this.civilians = this.civilians.filter((x) => x !== civ);
                this.point(12);
            }
        }
        if (!this.carry) return;
        if (this.ship.r === LOW && (this.ship.c === SAFE_LEFT || this.ship.c === SAFE_RIGHT)) {
            this.point(120, 'home');
            this.carry = null;
        }
    }

    collide() {
        if (this.grace > 0 || this.hold > 0) return;
        const hit = this.enemies.some((e) => e.c === this.ship.c && e.r === this.ship.r);
        if (!hit) return;
        this.miss([`burst-${this.ship.c - this.offset}-${this.ship.r}`]);
    }

    burst(c, r) { this.bursts.push({ c, r, left: 250 }); }

    lit() {
        const visible = ({ c }) => c >= this.offset && c < this.offset + COLUMNS;
        const flashing = this.grace > 0 && Math.floor(this.grace / 120) % 2 === 1;
        return [
            ...(this.offset === 0 ? ['west'] : []),
            ...(this.offset === SAFE_RIGHT - COLUMNS + 1 ? ['east'] : []),
            ...Array.from({ length: COLUMNS }, (_, c) => `horizon-${c}`),
            ...Array.from({ length: this.pulse }, (_, i) => `pulse-${i}`),
            ...Array.from({ length: Math.max(0, this.lives - 1) }, (_, i) => `life-${i}`),
            ...Array.from({ length: Math.min(this.lost, LOSE_LIMIT) }, (_, i) => `loss-${i}`),
            ...(this.pulseGlow > 0 ? Array.from({ length: COLUMNS }, (_, c) => `shieldflash-${c}`) : []),
            ...(flashing || this.hold > 0 ? [] : [`ship-${this.ship.c - this.offset}-${this.ship.r}`]),
            ...(this.carry ? [`carry-${this.ship.c - this.offset}-${Math.min(HIGH, this.ship.r + 1)}`] : []),
            ...this.civilians.filter(visible).map((x) => `civilian-${x.c - this.offset}-${HIGH}`),
            ...this.enemies.filter(visible).map((e) => `enemy-${e.c - this.offset}-${e.r}-${e.carry ? 'carry' : 'hunt'}`),
            ...this.shots.filter(visible).filter((s) => s.r >= 0).map((s) => `shot-${s.c - this.offset}-${s.r}`),
            ...this.bursts.filter(visible).map((b) => `burst-${b.c - this.offset}-${b.r}`),
        ];
    }

    advise() {
        const danger = this.enemies.filter((e) => Math.abs(e.c - this.ship.c) <= 1 && Math.abs(e.r - this.ship.r) <= 1).length;
        if (danger >= 3 && this.pulse > 0) return { dx: 0, dy: 0, drop: true };

        const target = this.carry
            ? { c: this.ship.c < SAFE_RIGHT / 2 ? SAFE_LEFT : SAFE_RIGHT, r: LOW }
            : this.civilians.reduce((best, c) => (!best || Math.abs(c.c - this.ship.c) < Math.abs(best.c - this.ship.c) ? { c: c.c, r: HIGH } : best), null);
        if (!target) return { dx: 0, dy: 0, drop: false };
        const dx = Math.sign(target.c - this.ship.c);
        const dy = dx === 0 ? Math.sign(target.r - this.ship.r) : 0;
        return { dx, dy, drop: false };
    }
}

function places() {
    const all = {
        west: { colour: GREEN, d: 'M0-14H6V14H0Z', x: 10, y: 62 + LOW * 42 },
        east: { colour: GREEN, d: 'M0-14H6V14H0Z', x: 472, y: 62 + LOW * 42 },
    };
    for (let c = 0; c < COLUMNS; c++) {
        for (let r = 0; r < ROWS; r++) {
            const x = 36 + c * 42;
            const y = 62 + r * 42;
            all[`ship-${c}-${r}`] = { colour: CYAN, d: 'M-17 10L-12 1-9-5-3-10H3L9-5 12 1 17 10 8 8 0 15-8 8ZM-3-3a2 2 0 1 0 4 0 2 2 0 1 0-4 0Z', x, y };
            all[`enemy-${c}-${r}-hunt`] = { colour: RED, d: 'M0-12L10-3 8 10-8 10-10-3Z', x, y };
            all[`enemy-${c}-${r}-carry`] = { colour: AMBER, d: 'M0-12L10-3 8 10-8 10-10-3ZM-3 12H3V18H-3Z', x, y };
            all[`shot-${c}-${r}`] = { colour: GREEN, d: 'M-2-8H2V8H-2Z', x, y };
            all[`burst-${c}-${r}`] = { colour: AMBER, d: 'M0-16L4-6 13-9 9 0 16 4 7 6 9 15 0 11-9 15-7 6-16 4-9 0-13-9-4-6Z', x, y };
            all[`civilian-${c}-${r}`] = { colour: GREEN, d: 'M-4-8H4V8H-4ZM-6 9H6V14H-6Z', x, y };
            all[`carry-${c}-${r}`] = { colour: GREEN, d: 'M-4-8H4V8H-4Z', x, y };
            if (r === 2) all[`horizon-${c}`] = { colour: BLUE, d: 'M-20-1H20V1H-20Z', x, y: y + 8 };
            all[`shieldflash-${c}`] = { colour: AMBER, d: 'M-18 0L-9-4 0 0 9-4 18 0 9 4 0 0-9 4Z', x, y: 205 };
        }
    }
    Object.assign(all, digitPlaces(24, 6, 5, GREEN));
    for (let i = 0; i < MAX_PULSE; i++) all[`pulse-${i}`] = { colour: AMBER, d: 'M0-11L3-3 11 0 3 3 0 11-3 3-11 0-3-3Z', x: 252 + i * 26, y: 22 };
    for (let i = 0; i < LOSE_LIMIT; i++) all[`loss-${i}`] = { colour: RED, d: 'M-6-3H6V3H-6Z', x: 150 + i * 18, y: 22 };
    for (let i = 0; i < 3; i++) all[`life-${i}`] = { colour: CYAN, d: 'M-17 10L-12 1-9-5-3-10H3L9-5 12 1 17 10 8 8 0 15-8 8ZM-3-3a2 2 0 1 0 4 0 2 2 0 1 0-4 0Z', x: 440 - i * 46, y: 22 };
    return all;
}

export default {
    id: 'sentinel-drift',
    name: 'Sentinel Drift',
    tagline: 'Patrol both ways, pick up stranded crew, and keep the raiders from carrying them off.',
    like: { name: 'Defender', year: 1982 },
    how: [
        'Steer with the joystick in all four directions across the patrol band.',
        'Hold Fire to shoot raiders. Raiders carrying civilians are worth more points.',
        'Touch a civilian on the lower lane to pick them up, then ferry them to a green beacon on the upper flight lane. Fly past the screen edge to scroll in either direction.',
        'Use Pulse to clear nearby raiders in emergencies. You get two each life.',
        'Lose five civilians in one life and you lose that life. You start with three lives, plus one extra at 1,000 points.',
    ],
    drops: ['Pulse', 'blasts nearby raiders'],
    scores: 'Survival 18 each beat. Raider 40 (45 with pulse). Raider carrying a civilian 70 (80 with pulse). Pickup 12. Rescue 120. Extra life at 1,000.',
    games: { a: 'Skill 1', b: 'Skill 2' },
    digits: 5,
    number: (n) => number(n, 5),
    still: ['ship-5-4', 'enemy-2-1-hunt', 'enemy-8-2-carry', 'civilian-5-6', 'carry-5-5', 'shot-5-3', 'burst-7-2',
        ...Array.from({ length: COLUMNS }, (_, c) => `horizon-${c}`), 'pulse-0', 'pulse-1', 'life-0', 'life-1'],
    create: (options) => new SentinelDrift(options),
    places,
};
