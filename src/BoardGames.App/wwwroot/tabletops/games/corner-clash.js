import { Machine } from '../machine.js';
import { CYAN, RED, AMBER, GREEN, BLUE, digitPlaces, number } from '../glow.js';

// Split-ring boxing duel: circle the canvas, slip incoming red punches, raise a guard shield,
// and counter the rival boxer into a knockout.
const LANES = 5;
const MAX_GUARDS = 2;
const GRACE = 1200;

class CornerClash extends Machine {
    constructor(options) {
        super(options);
        this.round = 0;
        this.restart();
    }

    restart() {
        this.x = 2;
        this.foeX = 2;
        this.foeHp = 5 + Math.min(4, this.round);
        this.foeWind = false;
        this.foeJab = false;
        this.foeJabAt = -1;
        this.punchTime = 0;
        this.guards = MAX_GUARDS;
        this.guardTime = 0;
        this.bursts = [];
        this.grace = GRACE;
        this.reload = 0;
    }

    beatMs() {
        const base = this.mode === 'b' ? 370 : 460;
        return Math.max(185, base / (1 + this.round * 0.14));
    }

    passing(ms) {
        this.grace = Math.max(0, this.grace - ms);
        this.punchTime = Math.max(0, this.punchTime - ms);
        this.guardTime = Math.max(0, this.guardTime - ms);
        this.reload = Math.max(0, this.reload - ms);
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        if (this.stick.dx) {
            this.every('move', 110, ms, () => this.steer());
        }
        if (this.firing) {
            this.every('fire', 190, ms, () => this.jab());
        }
    }

    steer() {
        if (this.stick.dx) {
            this.x = Math.max(0, Math.min(LANES - 1, this.x + this.stick.dx));
        }
    }

    button(b) {
        if (b === 'fire') this.jab();
        else if (b === 'drop') this.useGuard();
    }

    jab() {
        if (this.reload > 0 || this.hold > 0) return;
        this.reload = 190;
        this.punchTime = 160;
        if (Math.abs(this.foeX - this.x) > (this.guardTime > 0 ? 1 : 0)) return;
        const dmg = this.foeWind ? 2 : 1;
        this.foeHp -= dmg;
        this.bursts.push({ x: this.foeX, y: 0, left: 220 });
        this.point(this.foeWind ? 210 : 120, 'home');
        if (this.foeWind) this.foeWind = false;
        if (this.foeHp <= 0) {
            this.round++;
            this.point(420 + this.round * 60, 'fanfare');
            this.foeHp = 5 + Math.min(4, this.round);
            this.guards = Math.min(MAX_GUARDS, this.guards + 1);
            this.grace = Math.max(this.grace, 700);
        }
    }

    useGuard() {
        if (this.guards <= 0 || this.guardTime > 0 || this.hold > 0) return;
        this.guards--;
        this.guardTime = 2200;
        this.sounds.push('stage');
    }

    beat() {
        if (this.hold > 0) return;
        if (this.foeJab) {
            this.foeJab = false;
            this.foeJabAt = -1;
            return;
        }
        if (this.foeWind) {
            this.foeWind = false;
            this.foeJab = true;
            this.foeJabAt = this.foeX;
            if (this.x === this.foeJabAt && this.grace <= 0 && this.guardTime <= 0) {
                this.bursts.push({ x: this.x, y: 1, left: 360 });
                this.miss([`burst-${this.x}-1`]);
                return;
            }
            return;
        }
        const d = this.x - this.foeX;
        if (d !== 0 && this.rng() < 0.72) this.foeX += Math.sign(d);
        else if (this.rng() < 0.35) this.foeX = Math.max(0, Math.min(LANES - 1, this.foeX + (this.rng() < 0.5 ? -1 : 1)));
        if (this.foeX === this.x || this.rng() < (this.mode === 'b' ? 0.55 : 0.4)) {
            this.foeWind = true;
        }
    }

    lit() {
        const blink = this.grace > 0 && Math.floor(this.grace / 120) % 2 === 1;
        const ids = [
            'ring',
            ...Array.from({ length: Math.max(0, Math.min(9, this.foeHp)) }, (_, i) => `hp-${i}`),
            ...Array.from({ length: this.guards }, (_, i) => `shieldpip-${i}`),
            ...Array.from({ length: Math.max(0, this.lives - 1) }, (_, i) => `life-${i}`),
            `p2-${this.foeX}`,
            ...(this.foeWind ? [`warn-${this.foeX}`] : []),
            ...(this.foeJab && this.foeJabAt >= 0 ? [`swing-${this.foeJabAt}`] : []),
            ...this.bursts.map((b) => `burst-${b.x}-${b.y}`),
        ];
        if (!blink && this.hold <= 0) {
            ids.push(`p1-${this.x}`);
            if (this.punchTime > 0) ids.push(`hit-${this.x}`);
            if (this.guardTime > 0) ids.push(`guard-${this.x}`);
        }
        return ids;
    }

    advise() {
        if ((this.foeWind || this.foeJab) && this.foeX === this.x && this.guardTime <= 0) {
            return { dx: this.x > 0 ? -1 : 1, dy: 0, drop: this.guards > 0 && this.foeHp <= 2 };
        }
        return { dx: Math.sign(this.foeX - this.x), dy: 0, drop: false };
    }
}

const LANE_X = (x) => 96 + x * 72;

function places() {
    const all = {};
    all.ring = { colour: BLUE, d: 'M-210-6H210V6H-210Z', x: 240, y: 318 };
    for (let i = 0; i < 9; i++) {
        all[`hp-${i}`] = { colour: RED, d: 'M-8-5H8V5H-8Z', x: 40 + i * 22, y: 54 };
    }
    for (let i = 0; i < MAX_GUARDS; i++) {
        all[`shieldpip-${i}`] = { colour: AMBER, d: 'M0-11L10-5V4L0 11-10 4V-5Z', x: 226 + i * 28, y: 24 };
    }
    for (let i = 0; i < 3; i++) {
        all[`life-${i}`] = { colour: CYAN, d: 'M-8-8H8V8H-8Z', x: 438 - i * 32, y: 24 };
    }
    for (let x = 0; x < LANES; x++) {
        const px = LANE_X(x);
        all[`p2-${x}`] = { colour: RED, d: 'M-18-16H18L14 18H-14ZM-8-26A8 8 0 1 1 8-26A8 8 0 1 1-8-26Z', x: px, y: 126 };
        all[`warn-${x}`] = { colour: AMBER, d: 'M-28-14L-18-24-10-12-20-2ZM28-14L18-24 10-12 20-2Z', x: px, y: 122 };
        all[`swing-${x}`] = { colour: RED, d: 'M-14-20H14V26L0 38-14 26Z', x: px, y: 204 };
        all[`p1-${x}`] = { colour: CYAN, d: 'M-16-14H16L18 16H-18ZM-8-26A8 8 0 1 1 8-26A8 8 0 1 1-8-26Z', x: px, y: 274 };
        all[`hit-${x}`] = { colour: GREEN, d: 'M-12-20H12V14H-12Z', x: px, y: 212 };
        all[`guard-${x}`] = { colour: AMBER, d: 'M-26-34H26V34H-26ZM-21-29V29H21V-29Z', x: px, y: 266 };
        all[`burst-${x}-0`] = { colour: AMBER, d: 'M0-20L6-6 20-10 12 0 20 10 6 6 0 20-6 6-20 10-12 0-20-10-6-6Z', x: px, y: 132 };
        all[`burst-${x}-1`] = { colour: AMBER, d: 'M0-20L6-6 20-10 12 0 20 10 6 6 0 20-6 6-20 10-12 0-20-10-6-6Z', x: px, y: 266 };
    }
    Object.assign(all, digitPlaces(24, 8, 5, GREEN));
    return all;
}

class CornerClashDuel extends Machine {
    constructor(options) {
        super(options);
        this.points = [0, 0];
        this.held = new Set();
        this.resetRound();
    }

    resetRound() {
        this.pos = [1, 3];
        this.reload = [0, 0];
        this.strike = [0, 0];
        this.bursts = [];
        this.rest = 0;
        this.tie = false;
        this.timers = {};
    }

    get message() {
        const [a, b] = this.points;
        return 'Blue ' + a + ' / Gold ' + b + (this.over
            ? (a > b ? ' — Blue wins!' : ' — Gold wins!')
            : this.rest && this.tie ? ' — Double hit, replay the round.' : ' — First to 3');
    }

    control(action, down) {
        if (!down) return this.held.delete(action);
        if (this.held.has(action) || this.over) return;
        this.held.add(action);
        if (this.rest) return;
        const i = Number(action.at(-1)) - 1;
        if (action.startsWith('fire')) this.swing(i);
        else { this.move(i); this.timers['step' + i] = 0; }
    }

    move(i) {
        const dx = Number(this.held.has('right' + (i + 1))) - Number(this.held.has('left' + (i + 1)));
        this.pos[i] = Math.max(0, Math.min(LANES - 1, this.pos[i] + dx));
    }

    swing(i) {
        if (this.reload[i] > 0) return;
        this.reload[i] = 420;
        this.strike[i] = 170;
        this.sounds.push('shot');
    }

    update(ms) {
        if (this.over) return;
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        if (this.rest) {
            this.rest -= ms;
            if (this.rest <= 0) this.resetRound();
            return;
        }
        for (const i of [0, 1]) {
            this.every('step' + i, 130, ms, () => this.move(i));
            this.reload[i] = Math.max(0, this.reload[i] - ms);
            this.strike[i] = Math.max(0, this.strike[i] - ms);
            if (this.held.has('fire' + (i + 1))) this.swing(i);
        }
        const hits = new Set();
        if (this.strike[0] > 0 && this.pos[0] === this.pos[1]) hits.add(0);
        if (this.strike[1] > 0 && this.pos[1] === this.pos[0]) hits.add(1);
        if (!hits.size) return;
        this.tie = hits.size === 2;
        if (!this.tie) for (const i of hits) this.points[i]++;
        this.bursts.push({ x: this.pos[hits.has(0) ? 1 : 0], y: hits.has(0) ? 0 : 1, left: 450 });
        this.rest = 800;
        this.over = this.points.includes(3);
        this.sounds.push(this.over ? 'over' : 'home');
    }

    lit() {
        return [
            'ring',
            `p1-${this.pos[0]}`,
            `p2-${this.pos[1]}`,
            ...(this.strike[0] > 0 ? [`hit-${this.pos[0]}`] : []),
            ...(this.strike[1] > 0 ? [`swing-${this.pos[1]}`] : []),
            ...this.bursts.map((b) => `burst-${b.x}-${b.y}`),
        ];
    }
}

export default {
    id: 'corner-clash',
    name: 'Corner Clash',
    tagline: 'Slip past rival punches, guard the counter, and claim the glowing ring.',
    like: { name: 'Boxing', year: 1984 },
    how: [
        'Duel is for two players on one device. Blue uses the arrows and Space; Gold uses A, D and F. First to three hits wins. Simultaneous hits draw the round.',
        'Use the joystick left and right to circle the ring.',
        'Step aside from the amber windup before the red punch lands.',
        'Press Fire to throw a fast green jab; landing it during a windup scores a double-damage counter.',
        'Press Guard for an amber shield with wider reach. Two charges each round.',
        'Three lives, plus an extra at 1,000 points.',
    ],
    drops: ['Guard', 'shields against punches'],
    scores: 'Jab 120. Counter 210. Knockout 420+. Extra life at 1,000.',
    games: { a: 'Skill 1', b: 'Skill 2', duel: 'Duel' },
    digits: 5,
    number: (n) => number(n, 5),
    still: [
        'ring', 'p2-2', 'warn-2', 'p1-2', 'hit-2',
        'hp-0', 'hp-1', 'hp-2', 'hp-3', 'hp-4',
        'shieldpip-0', 'shieldpip-1', 'life-0', 'life-1',
    ],
    create: (options) => options.mode === 'duel' ? new CornerClashDuel(options) : new CornerClash(options),
    places,
};
