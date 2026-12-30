import { Machine } from '../machine.js';
import { CYAN, RED, AMBER, GREEN, BLUE, digitPlaces, number } from '../glow.js';

const COLUMNS = 9;
const ROWS = 7;
const PLATFORM_ROWS = [6, 4, 2, 0];
const MAX_WRENCHES = 2;
const CHARGES = 2;
const GRACE = 1200;

const LADDERS = [
    { c: 1, from: 6, to: 4 },
    { c: 7, from: 4, to: 2 },
    { c: 4, from: 2, to: 0 },
];

const LADDER_AT = new Map(LADDERS.map((l) => [`${l.c}:${l.from}`, l]));
const LADDER_DOWN = new Map(LADDERS.map((l) => [`${l.c}:${l.to}`, l]));

class RivetRun extends Machine {
    constructor(options) {
        super(options);
        this.round = 0;
        this.restart();
    }

    restart() {
        this.climber = { c: 4, r: 6 };
        this.barrels = [];
        this.wrenches = [];
        this.bursts = [];
        this.grace = GRACE;
        this.jump = 0;
        this.upHeld = false;
        this.alarmGlow = 0;
        this.reload = 0;
        this.charges = CHARGES;
    }

    beatMs() {
        const base = this.mode === 'b' ? 320 : 380;
        return Math.max(130, base - this.round * 10);
    }

    lean(dx, dy) {
        if (dy >= 0) this.upHeld = false;
        super.lean(dx, dy);
    }

    passing(ms) {
        if (this.jump > 0) {
            this.jump = Math.max(0, this.jump - ms);
            if (!this.jump) this.collide();
            if (this.hold) return;
        }
        this.grace = Math.max(0, this.grace - ms);
        this.alarmGlow = Math.max(0, this.alarmGlow - ms);
        this.reload = Math.max(0, this.reload - ms);
        this.idleMs = this.stick.dx === 0 && this.stick.dy === 0 ? (this.idleMs ?? 0) + ms : 0;
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        if (this.idleMs >= 12000 && this.grace <= 0 && this.hold <= 0) {
            this.idleMs = 0;
            this.miss([`burst-${this.climber.c}-${this.climber.r}`]);
            return;
        }
        if (this.firing) this.fire();
        if (this.stick.dx || this.stick.dy) this.every('steer', 120, ms, () => this.steer());
        this.every('wrench', 55, ms, () => this.moveWrenches());
    }

    steer() {
        if (this.stick.dx) this.climber.c = Math.max(0, Math.min(COLUMNS - 1, this.climber.c + this.stick.dx));
        if (this.jump) return;
        if (this.stick.dy < 0 && !this.upHeld) {
            this.upHeld = true;
            this.climbUp();
        }
        if (this.stick.dy > 0) this.climbDown();
        this.collide();
    }

    climbUp() {
        const ladder = LADDER_AT.get(`${this.climber.c}:${this.climber.r}`);
        if (ladder) this.climber.r = ladder.to;
        else if (this.climber.r > 0) this.jump = 420;
    }

    climbDown() {
        const ladder = LADDER_DOWN.get(`${this.climber.c}:${this.climber.r}`);
        if (ladder) this.climber.r = ladder.from;
    }

    fire() {
        if (this.reload > 0 || this.wrenches.length >= MAX_WRENCHES) return;
        this.reload = 220;
        this.wrenches.push({ c: this.climber.c, r: this.climber.r - 1 });
        this.sounds.push('shot');
    }

    button(b) {
        if (b === 'fire') this.fire();
        if (b === 'drop') this.alarm();
    }

    alarm() {
        if (this.charges <= 0) return;
        this.charges--;
        this.alarmGlow = 280;
        this.sounds.push('stage');
        const near = (x) => Math.abs(x.c - this.climber.c) <= 1 && Math.abs(x.r - this.climber.r) <= 1;
        const caught = this.barrels.filter(near);
        this.barrels = this.barrels.filter((x) => !near(x));
        for (const b of caught) {
            this.burst(b.c, b.r);
            this.point(40);
        }
    }

    moveWrenches() {
        for (const w of this.wrenches) {
            w.r--;
            const hit = this.barrels.find((b) => b.c === w.c && b.r === w.r);
            if (!hit) continue;
            w.done = true;
            this.barrels = this.barrels.filter((b) => b !== hit);
            this.burst(hit.c, hit.r);
            this.point(30);
        }
        this.wrenches = this.wrenches.filter((w) => !w.done && w.r >= 0);
    }

    beat() {
        this.point(16, 'point');
        this.moveBarrels();
        this.spawn();
        this.finishRound();
        this.collide();
    }

    moveBarrels() {
        for (const b of this.barrels) {
            if (this.rng() < 0.35) {
                const down = LADDER_DOWN.get(`${b.c}:${b.r}`);
                if (down) {
                    b.r = down.from;
                    b.dir *= -1;
                    continue;
                }
            }
            b.c += b.dir;
            if (b.c <= 0 || b.c >= COLUMNS - 1) b.dir *= -1;
            b.c = Math.max(0, Math.min(COLUMNS - 1, b.c));
        }
    }

    spawn() {
        const cap = Math.min(9, 3 + this.round + (this.mode === 'b' ? 1 : 0));
        if (this.barrels.length >= cap) return;
        if (this.rng() < 0.72) this.barrels.push({ c: this.rng() < 0.5 ? 0 : COLUMNS - 1, r: 0, dir: this.rng() < 0.5 ? 1 : -1 });
        if (this.rng() < 0.25 + 0.04 * Math.min(this.round, 6)) this.barrels.push({ c: this.rng() < 0.5 ? 0 : COLUMNS - 1, r: 6, dir: this.rng() < 0.5 ? 1 : -1 });
        if (this.stick.dx === 0 && this.stick.dy === 0 && this.rng() < 0.35) {
            const fromLeft = this.climber.c >= 4;
            this.barrels.push({ c: fromLeft ? 0 : COLUMNS - 1, r: 6, dir: fromLeft ? 1 : -1 });
        }
    }

    finishRound() {
        if (this.climber.r !== 0 || this.climber.c !== 4) return;
        this.round++;
        this.point(260 + this.round * 20, 'stage');
        this.barrels = this.barrels.filter((b) => b.r > 0);
        this.climber = { c: 4, r: 6 };
        this.charges = CHARGES;
        this.grace = Math.max(this.grace, 700);
    }

    collide() {
        if (this.jump || this.grace > 0 || this.hold > 0) return;
        if (!this.barrels.some((b) => b.c === this.climber.c && b.r === this.climber.r)) return;
        this.miss([`burst-${this.climber.c}-${this.climber.r}`]);
    }

    burst(c, r) {
        this.bursts.push({ c, r, left: 250 });
    }

    lit() {
        const flashing = this.grace > 0 && Math.floor(this.grace / 120) % 2 === 1;
        return [
            ...PLATFORM_ROWS.flatMap((r) => Array.from({ length: COLUMNS }, (_, c) => `girder-${c}-${r}`)),
            ...LADDERS.flatMap((l) => [`ladder-${l.c}-${l.from}`, `ladder-${l.c}-${l.to}`]),
            ...(this.alarmGlow > 0 ? Array.from({ length: COLUMNS }, (_, c) => `alarmflash-${c}`) : []),
            ...Array.from({ length: this.charges }, (_, i) => `charge-${i}`),
            ...Array.from({ length: Math.max(0, this.lives - 1) }, (_, i) => `life-${i}`),
            ...(flashing || this.hold > 0 ? [] : [`climber-${this.climber.c}-${this.climber.r - (this.jump ? 1 : 0)}`]),
            ...this.barrels.map((b) => `barrel-${b.c}-${b.r}`),
            ...this.wrenches.filter((w) => w.r >= 0).map((w) => `wrench-${w.c}-${w.r}`),
            ...this.bursts.map((b) => `burst-${b.c}-${b.r}`),
        ];
    }

    advise() {
        const risk = (c, r) => this.barrels.reduce((n, b) => n + (Math.abs(b.c - c) <= 1 && b.r === r ? 20 : 0), 0);
        const hereRisk = risk(this.climber.c, this.climber.r);
        if (hereRisk > 30) {
            const left = this.climber.c > 0 ? risk(this.climber.c - 1, this.climber.r) : 1e9;
            const right = this.climber.c < COLUMNS - 1 ? risk(this.climber.c + 1, this.climber.r) : 1e9;
            return { dx: right < left ? 1 : -1, dy: 0, drop: this.charges > 0 && this.barrels.length >= 4 };
        }

        const route = this.climber.r === 6 ? 1 : this.climber.r === 4 ? 7 : this.climber.r === 2 ? 4 : 4;
        if (this.climber.c !== route) return { dx: Math.sign(route - this.climber.c), dy: 0, drop: false };
        if (this.climber.r === 0 && this.climber.c === 4) return { dx: 0, dy: 0, drop: false };
        return { dx: 0, dy: -1, drop: this.charges > 0 && this.barrels.filter((b) => Math.abs(b.c - this.climber.c) <= 1 && Math.abs(b.r - this.climber.r) <= 1).length >= 3 };
    }
}

function places() {
    const all = {};
    for (let c = 0; c < COLUMNS; c++) {
        for (let r = 0; r < ROWS; r++) {
            const x = 48 + c * 48;
            const y = 52 + r * 42;
            all[`climber-${c}-${r}`] = { colour: CYAN, d: 'M-13 12H-7V-2H-11V-12H-3V-4H3V-12H11V-2H7V12H13V16H-13ZM-4-16a4 4 0 1 0 8 0 4 4 0 1 0-8 0Z', x, y };
            all[`barrel-${c}-${r}`] = { colour: RED, d: 'M0-12C8-12 12-6 12 0S8 12 0 12-12 6-12 0-8-12 0-12ZM-4 0a2.500 2.500 0 1 0 5 0 2.500 2.500 0 1 0-5 0Z', x, y };
            all[`wrench-${c}-${r}`] = { colour: GREEN, d: 'M-3-10H3V10H-3Z', x, y };
            all[`burst-${c}-${r}`] = { colour: AMBER, d: 'M0-16L4-6 13-9 9 0 16 4 7 6 9 15 0 11-9 15-7 6-16 4-9 0-13-9-4-6Z', x, y };
            all[`girder-${c}-${r}`] = { colour: BLUE, d: 'M-22-2H22V2H-22Z', x, y: y + 16 };
            all[`alarmflash-${c}`] = { colour: AMBER, d: 'M-18 0L-9-4 0 0 9-4 18 0 9 4 0 0-9 4Z', x, y: 198 };
        }
    }
    for (const l of LADDERS) {
        const x = 48 + l.c * 48;
        for (const r of [l.from, l.to]) {
            const y = 52 + r * 42;
            all[`ladder-${l.c}-${r}`] = { colour: GREEN, d: 'M-10-20H10V20H-10ZM-7-20H7V-12H-7ZM-7-8H7V-2H-7ZM-7 2H7V8H-7ZM-7 12H7V20H-7Z', x, y: y - 20 };
        }
    }
    Object.assign(all, digitPlaces(24, 6, 5, GREEN));
    for (let i = 0; i < CHARGES; i++) all[`charge-${i}`] = { colour: AMBER, d: 'M0-11L3-3 11 0 3 3 0 11-3 3-11 0-3-3Z', x: 252 + i * 26, y: 22 };
    for (let i = 0; i < 3; i++) all[`life-${i}`] = {
        colour: CYAN,
        d: 'M-13 12H-7V-2H-11V-12H-3V-4H3V-12H11V-2H7V12H13V16H-13ZM-4-16a4 4 0 1 0 8 0 4 4 0 1 0-8 0Z',
        x: 440 - i * 46,
        y: 22,
    };
    return all;
}

export default {
    id: 'rivet-run',
    name: 'Rivet Run',
    tagline: 'Climb the girders, dodge the barrels, ring the beacon, and start again faster.',
    like: { name: 'Crazy Kong', year: 1982 },
    how: [
        'Use the joystick to move along girders. Push up or down on marked ladders to climb between levels. Tap up away from a ladder on the lower girders to jump over barrels.',
        'Hold Fire to throw wrenches up the screen. A hit knocks out a barrel.',
        'Press Alarm to clear nearby danger. You get two alarms each life.',
        'Reach the top beacon to score a stage bonus and reset for a faster round.',
        'You start with three lives, plus one extra at 1,000 points.',
    ],
    drops: ['Alarm', 'blasts nearby barrels'],
    scores: 'Survival 16 each beat. Barrel 30. Alarm clear 40. Beacon 260 plus 20 more each round. Extra life at 1,000.',
    games: { a: 'Skill 1', b: 'Skill 2' },
    digits: 5,
    number: (n) => number(n, 5),
    still: ['climber-4-6', 'barrel-0-0', 'barrel-8-2', 'wrench-4-5', 'burst-7-4',
        ...PLATFORM_ROWS.flatMap((r) => Array.from({ length: COLUMNS }, (_, c) => `girder-${c}-${r}`)),
        ...LADDERS.flatMap((l) => [`ladder-${l.c}-${l.from}`, `ladder-${l.c}-${l.to}`]),
        'charge-0', 'charge-1', 'life-0', 'life-1'],
    create: (options) => new RivetRun(options),
    places,
};
