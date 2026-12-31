import { Machine } from '../machine.js';
import { CYAN, RED, AMBER, GREEN, BLUE, digitPlaces, number } from '../glow.js';

// Circus balancing tabletop: roll left and right on the ball catching falling amber fruit
// while dodging red torches. Press Spin to clear nearby torches and grab fruit cleanly.
const LANES = 7;
const ROWS = 5;
const MAX_SPINS = 2;
const GRACE = 1200;

class JuggleRing extends Machine {
    constructor(options) {
        super(options);
        this.wave = 0;
        this.restart();
    }

    restart() {
        this.x = 3;
        this.items = []; // { x, y, kind: 'fruit' | 'torch' }
        this.spins = MAX_SPINS;
        this.spinTime = 0;
        this.bursts = [];
        this.grace = GRACE;
        this.spawnGap = 0;
        this.caught = 0;
    }

    beatMs() {
        const base = this.mode === 'b' ? 430 : 520;
        return Math.max(200, base / (1 + this.wave * 0.12));
    }

    passing(ms) {
        this.grace = Math.max(0, this.grace - ms);
        this.spinTime = Math.max(0, this.spinTime - ms);
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        if (this.stick.dx) {
            this.every('move', 110, ms, () => this.steer());
        }
        if (this.firing) {
            this.every('fire', 180, ms, () => this.juggle());
        }
    }

    steer() {
        if (this.stick.dx) {
            this.x = Math.max(0, Math.min(LANES - 1, this.x + this.stick.dx));
        }
        this.checkRow();
    }

    button(b) {
        if (b === 'fire') this.juggle();
        else if (b === 'drop') this.useSpin();
    }

    juggle() {
        if (this.hold > 0) return;
        const grab = this.items.filter((it) => it.kind === 'fruit' && it.y === ROWS - 2 && Math.abs(it.x - this.x) <= 1);
        if (!grab.length) return;
        this.items = this.items.filter((it) => !grab.includes(it));
        for (const it of grab) {
            this.bursts.push({ x: it.x, y: it.y, left: 200 });
            this.point(130, 'home');
            this.caught++;
        }
        this.checkWave();
    }

    useSpin() {
        if (this.spins <= 0 || this.hold > 0) return;
        this.spins--;
        this.spinTime = 300;
        this.sounds.push('stage');
        const torches = this.items.filter((it) => it.kind === 'torch');
        this.items = this.items.filter((it) => it.kind !== 'torch');
        for (const t of torches) {
            this.bursts.push({ x: t.x, y: t.y, left: 220 });
            this.point(70, 'home');
        }
    }

    checkWave() {
        if (this.caught < 12) return;
        this.caught = 0;
        this.wave++;
        this.spins = Math.min(MAX_SPINS, this.spins + 1);
        this.point(280, 'fanfare');
    }

    checkRow() {
        if (this.hold > 0) return;
        const kept = [];
        for (const it of this.items) {
            if (it.y === ROWS - 1 && it.x === this.x) {
                if (it.kind === 'fruit') {
                    this.bursts.push({ x: it.x, y: it.y, left: 200 });
                    this.point(100, 'home');
                    this.caught++;
                    this.checkWave();
                    continue;
                }
                if (this.grace <= 0 && this.spinTime <= 0) {
                    this.bursts.push({ x: this.x, y: ROWS - 1, left: 360 });
                    this.miss([`burst-${this.x}-${ROWS - 1}`]);
                    return;
                }
                continue;
            }
            kept.push(it);
        }
        this.items = kept;
    }

    beat() {
        if (this.hold > 0) return;
        const keep = [];
        for (const it of this.items) {
            it.y++;
            if (it.y === ROWS - 1 && it.x === this.x) {
                if (it.kind === 'fruit') {
                    this.bursts.push({ x: it.x, y: it.y, left: 200 });
                    this.point(100, 'home');
                    this.caught++;
                    this.checkWave();
                    continue;
                }
                if (this.grace <= 0 && this.spinTime <= 0) {
                    this.bursts.push({ x: this.x, y: ROWS - 1, left: 360 });
                    this.miss([`burst-${this.x}-${ROWS - 1}`]);
                    return;
                }
                continue;
            }
            if (it.y >= ROWS) {
                if (it.kind === 'fruit') {
                    this.bursts.push({ x: it.x, y: ROWS - 1, left: 320 });
                    this.miss([`burst-${it.x}-${ROWS - 1}`]);
                    return;
                }
                continue;
            }
            keep.push(it);
        }
        this.items = keep;
        this.spawn();
    }

    spawn() {
        if (this.spawnGap-- > 0) return;
        const max = Math.min(5, 2 + Math.floor(this.wave / 2) + (this.mode === 'b' ? 1 : 0));
        if (this.items.length >= max) return;
        const x = Math.floor(this.rng() * LANES);
        const kind = this.rng() < 0.34 ? 'torch' : 'fruit';
        if (kind === 'fruit' && this.items.some((it) => it.kind === 'fruit' && it.y === 0 && Math.abs(it.x - x) > 3)) return;
        this.items.push({ x, y: 0, kind });
        this.spawnGap = this.mode === 'b' ? 1 : (this.rng() < 0.55 ? 1 : 2);
    }

    lit() {
        const blink = this.grace > 0 && Math.floor(this.grace / 120) % 2 === 1;
        const ids = [
            'floor',
            ...Array.from({ length: this.spins }, (_, i) => `ring-${i}`),
            ...Array.from({ length: Math.max(0, this.lives - 1) }, (_, i) => `life-${i}`),
            ...this.items.map((it) => `${it.kind}-${it.x}-${it.y}`),
            ...this.bursts.map((b) => `burst-${b.x}-${b.y}`),
            ...(this.spinTime > 0 ? ['spin-0', 'spin-1'] : []),
        ];
        if (!blink && this.hold <= 0) {
            ids.push(`juggler-${this.x}`);
            ids.push(`ball-${this.x}`);
        }
        return ids;
    }

    advise() {
        const torchAt = (x) => this.items.some((it) => it.kind === 'torch' && it.x === x && it.y >= ROWS - 2);
        if (torchAt(this.x) && this.spins > 0) return { dx: 0, dy: 0, drop: true };
        const fruits = this.items.filter((it) => it.kind === 'fruit').sort((a, b) => b.y - a.y || Math.abs(a.x - this.x) - Math.abs(b.x - this.x));
        if (fruits.length) {
            const target = fruits[0];
            const dx = Math.sign(target.x - this.x);
            if (dx && !torchAt(this.x + dx)) return { dx, dy: 0, drop: false };
            if (!torchAt(this.x)) return { dx: 0, dy: 0, drop: false };
        }
        if (torchAt(this.x)) {
            for (const dx of [-1, 1]) {
                const nx = this.x + dx;
                if (nx >= 0 && nx < LANES && !torchAt(nx)) return { dx, dy: 0, drop: false };
            }
        }
        return { dx: 0, dy: 0, drop: false };
    }
}

const LANE_X = (x) => 72 + x * 56;
const ROW_Y = (y) => 76 + y * 58;

function places() {
    const all = {};
    all.floor = { colour: BLUE, d: 'M-205-6H205V6H-205Z', x: 240, y: 344 };
    for (let i = 0; i < 2; i++) {
        all[`spin-${i}`] = { colour: CYAN, d: 'M-185-4H185V4H-185Z', x: 240, y: 140 + i * 100 };
    }
    for (let y = 0; y < ROWS; y++) {
        for (let x = 0; x < LANES; x++) {
            const px = LANE_X(x);
            const py = ROW_Y(y);
            all[`fruit-${x}-${y}`] = {
                colour: AMBER,
                d: 'M-10-8H10L13 4 0 13-13 4ZM-4-16H4V-8H-4Z',
                x: px, y: py,
            };
            all[`torch-${x}-${y}`] = {
                colour: RED,
                d: 'M-4-2H4V14H-4ZM0-16L9-2 0 4-9-2Z',
                x: px, y: py,
            };
            all[`burst-${x}-${y}`] = {
                colour: AMBER,
                d: 'M0-18L5-6 17-9 10 0 17 9 5 6 0 18-5 6-17 9-10 0-17-9-5-6Z',
                x: px, y: py,
            };
        }
    }
    for (let x = 0; x < LANES; x++) {
        const px = LANE_X(x);
        all[`juggler-${x}`] = {
            colour: CYAN,
            d: 'M-7-24A7 7 0 1 1 7-24A7 7 0 1 1-7-24ZM-12-12H12L14 6H-14Z',
            x: px, y: 298,
        };
        all[`ball-${x}`] = {
            colour: BLUE,
            d: 'M-14 0A14 14 0 1 0 14 0A14 14 0 1 0-14 0Z',
            x: px, y: 322,
        };
    }
    for (let i = 0; i < MAX_SPINS; i++) {
        all[`ring-${i}`] = { colour: AMBER, d: 'M-10 0A10 10 0 1 0 10 0A10 10 0 1 0-10 0ZM-5 0A5 5 0 1 1 5 0A5 5 0 1 1-5 0Z', x: 226 + i * 28, y: 24 };
    }
    for (let i = 0; i < 3; i++) {
        all[`life-${i}`] = { colour: CYAN, d: 'M-8 0A8 8 0 1 0 8 0A8 8 0 1 0-8 0Z', x: 438 - i * 32, y: 24 };
    }
    Object.assign(all, digitPlaces(24, 8, 5, GREEN));
    return all;
}

export default {
    id: 'juggle-ring',
    name: 'Juggle Ring',
    tagline: 'Balance on the rolling ball, catch falling fruit, and dodge the red torches.',
    like: { name: 'Mickey Mouse', year: 1984 },
    how: [
        'Use the joystick left and right to roll the ball across the seven ring lanes.',
        'Catch every amber fruit (or press Fire to snag fruit one lane wider). Dodge every red torch.',
        'Dropping a fruit or hitting a torch costs a life.',
        'Press Spin to wipe every torch off the screen. Two spins each round.',
        'Three lives, plus an extra at 1,000 points.',
    ],
    drops: ['Spin', 'clears every red torch'],
    scores: 'Fruit caught 100 (130 with Fire). Torch cleared 70. Wave bonus 280. Extra life at 1,000.',
    games: { a: 'Skill 1', b: 'Skill 2' },
    digits: 5,
    number: (n) => number(n, 5),
    still: [
        'floor', 'juggler-3', 'ball-3',
        'fruit-1-1', 'fruit-3-2', 'fruit-5-1', 'torch-2-2', 'torch-6-0',
        'ring-0', 'ring-1', 'life-0', 'life-1',
    ],
    create: (options) => new JuggleRing(options),
    places,
};
