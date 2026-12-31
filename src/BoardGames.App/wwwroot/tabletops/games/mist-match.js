import { Machine } from '../machine.js';
import { CYAN, RED, AMBER, GREEN, BLUE, digitPlaces, number } from '../glow.js';

// Greenhouse duel: spray cyan mist clouds upward to push back swarming amber bees
// while trading lanes with the red rival sprayer overhead.
const LANES = 7;
const ROWS = 5;
const MAX_FANS = 2;
const GRACE = 1200;

class MistMatch extends Machine {
    constructor(options) {
        super(options);
        this.wave = 0;
        this.restart();
    }

    restart() {
        this.x = 2;
        this.rivalX = 4;
        this.bees = []; // { x, y }
        this.mists = []; // { x, y }
        this.fans = MAX_FANS;
        this.fanTime = 0;
        this.bursts = [];
        this.grace = GRACE;
        this.reload = 0;
        this.spawnGap = 0;
        this.cleared = 0;
    }

    beatMs() {
        const base = this.mode === 'b' ? 420 : 510;
        return Math.max(200, base / (1 + this.wave * 0.12));
    }

    passing(ms) {
        this.grace = Math.max(0, this.grace - ms);
        this.fanTime = Math.max(0, this.fanTime - ms);
        this.reload = Math.max(0, this.reload - ms);
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        if (this.firing) this.spray();
        if (this.stick.dx) {
            this.every('move', 110, ms, () => this.steer());
        }
        this.every('mist', 75, ms, () => this.moveMist());
    }

    steer() {
        if (this.stick.dx) {
            this.x = Math.max(0, Math.min(LANES - 1, this.x + this.stick.dx));
        }
    }

    button(b) {
        if (b === 'fire') this.spray();
        else if (b === 'drop') this.useFan();
    }

    spray() {
        if (this.reload > 0 || this.mists.length >= 3 || this.hold > 0) return;
        this.reload = 170;
        this.mists.push({ x: this.x, y: ROWS - 2 });
        this.sounds.push('shot');
    }

    useFan() {
        if (this.fans <= 0 || this.hold > 0) return;
        this.fans--;
        this.fanTime = 300;
        this.sounds.push('stage');
        const gone = this.bees.length;
        for (const b of this.bees) this.bursts.push({ x: b.x, y: b.y, left: 220 });
        this.bees = [];
        if (gone > 0) this.point(gone * 80, 'home');
    }

    moveMist() {
        if (this.hold > 0) return;
        const keep = [];
        for (const m of this.mists) {
            m.y--;
            if (m.y < 0) continue;
            const hit = this.bees.find((b) => b.x === m.x && b.y === m.y);
            if (hit) {
                this.bees = this.bees.filter((b) => b !== hit);
                this.bursts.push({ x: hit.x, y: hit.y, left: 220 });
                this.point(100, 'home');
                this.cleared++;
                if (this.cleared >= 12) {
                    this.cleared = 0;
                    this.wave++;
                    this.fans = Math.min(MAX_FANS, this.fans + 1);
                    this.point(280, 'fanfare');
                }
                continue;
            }
            if (m.y === 0 && m.x === this.rivalX) {
                this.bursts.push({ x: m.x, y: 0, left: 240 });
                this.point(160, 'home');
                continue;
            }
            keep.push(m);
        }
        this.mists = keep;
    }

    beat() {
        if (this.hold > 0) return;
        this.rivalX = Math.max(0, Math.min(LANES - 1, this.rivalX + (this.rng() < 0.5 ? -1 : 1)));
        const keep = [];
        for (const b of this.bees) {
            b.y++;
            if (b.y >= ROWS - 1 && this.grace <= 0) {
                this.bursts.push({ x: b.x, y: ROWS - 1, left: 360 });
                this.miss([`burst-${b.x}-${ROWS - 1}`]);
                return;
            }
            if (b.y < ROWS - 1) keep.push(b);
        }
        this.bees = keep;
        if (this.spawnGap-- <= 0 && this.bees.length < (this.mode === 'b' ? 5 : 4)) {
            this.bees.push({ x: this.rivalX, y: 1 });
            this.spawnGap = this.mode === 'b' ? 1 : (this.rng() < 0.55 ? 1 : 2);
        }
    }

    lit() {
        const blink = this.grace > 0 && Math.floor(this.grace / 120) % 2 === 1;
        const ids = [
            'bench',
            ...Array.from({ length: this.fans }, (_, i) => `can-${i}`),
            ...Array.from({ length: Math.max(0, this.lives - 1) }, (_, i) => `life-${i}`),
            `rival-${this.rivalX}`,
            ...this.bees.map((b) => `bee-${b.x}-${b.y}`),
            ...this.mists.map((m) => `mist-${m.x}-${m.y}`),
            ...this.bursts.map((b) => `burst-${b.x}-${b.y}`),
            ...(this.fanTime > 0 ? ['fan-0', 'fan-1'] : []),
        ];
        if (!blink && this.hold <= 0) ids.push(`sprayer-${this.x}`);
        return ids;
    }

    advise() {
        const low = this.bees.filter((b) => b.y >= 2);
        if (low.length >= 3 && this.fans > 0) return { dx: 0, dy: 0, drop: true };
        const urgent = [...this.bees].sort((a, b) => b.y - a.y || Math.abs(a.x - this.x) - Math.abs(b.x - this.x))[0];
        if (urgent) return { dx: Math.sign(urgent.x - this.x), dy: 0, drop: false };
        return { dx: Math.sign(this.rivalX - this.x), dy: 0, drop: false };
    }
}

const LANE_X = (x) => 72 + x * 56;
const ROW_Y = (y) => 80 + y * 58;

function places() {
    const all = {};
    all.bench = { colour: BLUE, d: 'M-205-5H205V5H-205Z', x: 240, y: 340 };
    for (let i = 0; i < 2; i++) {
        all[`fan-${i}`] = { colour: CYAN, d: 'M-185-5H185V5H-185Z', x: 240, y: 150 + i * 88 };
    }
    for (let x = 0; x < LANES; x++) {
        const px = LANE_X(x);
        all[`rival-${x}`] = { colour: RED, d: 'M-16-10H16L10 14H-10Z', x: px, y: ROW_Y(0) };
        all[`sprayer-${x}`] = { colour: CYAN, d: 'M-12-8H12L16 14H-16ZM-4-20H4V-8H-4Z', x: px, y: ROW_Y(ROWS - 1) };
        for (let y = 0; y < ROWS; y++) {
            const py = ROW_Y(y);
            all[`bee-${x}-${y}`] = { colour: AMBER, d: 'M-12 0L0-10 12 0 0 10ZM-18-6L-10-4-12 4ZM18-6L10-4 12 4Z', x: px, y: py };
            all[`mist-${x}-${y}`] = { colour: GREEN, d: 'M-10-6H10V6H-10Z', x: px, y: py };
            all[`burst-${x}-${y}`] = { colour: AMBER, d: 'M0-18L5-6 17-9 10 0 17 9 5 6 0 18-5 6-17 9-10 0-17-9-5-6Z', x: px, y: py };
        }
    }
    for (let i = 0; i < MAX_FANS; i++) {
        all[`can-${i}`] = { colour: CYAN, d: 'M-8-10H8V10H-8Z', x: 226 + i * 28, y: 24 };
    }
    for (let i = 0; i < 3; i++) {
        all[`life-${i}`] = { colour: CYAN, d: 'M-8-8H8V8H-8Z', x: 438 - i * 32, y: 24 };
    }
    Object.assign(all, digitPlaces(24, 8, 5, GREEN));
    return all;
}

class MistMatchDuel extends Machine {
    constructor(options) {
        super(options);
        this.points = [0, 0];
        this.held = new Set();
        this.resetRound();
    }

    resetRound() {
        this.pos = [2, 4];
        this.shots = [];
        this.reload = [0, 0];
        this.bursts = [];
        this.rest = 0;
        this.tie = false;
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
        else { this.move(i); this.timers['step' + i] = 0; }
    }

    move(i) {
        const dx = Number(this.held.has('right' + (i + 1))) - Number(this.held.has('left' + (i + 1)));
        this.pos[i] = Math.max(0, Math.min(LANES - 1, this.pos[i] + dx));
    }

    fire(i) {
        if (this.reload[i] > 0) return;
        this.reload[i] = 440;
        this.shots.push({ i, x: this.pos[i], y: i ? 0 : ROWS - 1, age: 0 });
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
            if (this.held.has('fire' + (i + 1))) this.fire(i);
        }
        const hits = new Set();
        this.shots = this.shots.filter((s) => {
            s.age += ms;
            const steps = Math.floor(s.age / 90);
            s.y = s.i ? steps : ROWS - 1 - steps;
            if (steps < ROWS - 1) return true;
            if (this.pos[1 - s.i] === s.x) hits.add(s.i);
            return false;
        });
        if (!hits.size) return;
        this.tie = hits.size === 2;
        if (!this.tie) for (const i of hits) this.points[i]++;
        this.rest = 800;
        this.over = this.points.includes(3);
        this.sounds.push(this.over ? 'over' : 'home');
    }

    lit() {
        return [
            'bench',
            `sprayer-${this.pos[0]}`,
            `rival-${this.pos[1]}`,
            ...this.shots.map((s) => `${s.i ? 'bee' : 'mist'}-${s.x}-${s.y}`),
            ...this.bursts.map((b) => `burst-${b.x}-${b.y}`),
        ];
    }
}

export default {
    id: 'mist-match',
    name: 'Mist Match',
    tagline: 'Spray back the greenhouse bees and out-duel the rival across the canopy.',
    like: { name: 'Donkey Kong 3', year: 1984 },
    how: [
        'Duel is for two players on one device. Blue uses the arrows and Space; Gold uses A, D and F. First to three hits wins. Simultaneous hits draw the round.',
        'Use the joystick left and right to line up your cyan sprayer below incoming amber bees.',
        'Press Fire to send green mist clouds up to clear bees and tag the red rival sprayer.',
        'Don’t let a bee reach the bottom bench.',
        'Press Fan to blow every bee off the greenhouse screen. Two charges each round.',
        'Three lives, plus an extra at 1,000 points.',
    ],
    drops: ['Fan', 'clears every bee on screen'],
    scores: 'Bee cleared 100. Rival hit 160. Fan clear 80 each. Wave bonus 280. Extra life at 1,000.',
    games: { a: 'Skill 1', b: 'Skill 2', duel: 'Duel' },
    digits: 5,
    number: (n) => number(n, 5),
    still: [
        'bench', 'sprayer-2', 'rival-4',
        'bee-2-1', 'bee-4-2', 'bee-5-1', 'mist-2-2',
        'can-0', 'can-1', 'life-0', 'life-1',
    ],
    create: (options) => options.mode === 'duel' ? new MistMatchDuel(options) : new MistMatch(options),
    places,
};
