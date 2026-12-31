import { Machine } from '../machine.js';
import { CYAN, RED, AMBER, GREEN, BLUE, digitPlaces, number } from '../glow.js';

// Harbour-quay boxing match: shift left and right across the pier, weave past telegraphed haymakers,
// jab when the brute closes in, and trigger a Flurry when you want power punches.
const LANES = 5;
const MAX_FLURRIES = 2;
const GRACE = 1200;

class QuayBout extends Machine {
    constructor(options) {
        super(options);
        this.round = 0;
        this.restart();
    }

    restart() {
        this.x = 2;
        this.bruteX = 2;
        this.bruteMaxHp = 5 + Math.min(4, this.round);
        this.bruteHp = this.bruteMaxHp;
        this.wind = false;
        this.jab = false;
        this.jabAt = -1;
        this.punchTime = 0;
        this.flurry = MAX_FLURRIES;
        this.flurryTime = 0;
        this.bursts = [];
        this.grace = GRACE;
        this.reload = 0;
    }

    beatMs() {
        const base = this.mode === 'b' ? 390 : 480;
        return Math.max(190, base / (1 + this.round * 0.14));
    }

    passing(ms) {
        this.grace = Math.max(0, this.grace - ms);
        this.punchTime = Math.max(0, this.punchTime - ms);
        this.flurryTime = Math.max(0, this.flurryTime - ms);
        this.reload = Math.max(0, this.reload - ms);
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        if (this.stick.dx) {
            this.every('move', 110, ms, () => this.steer());
        }
        if (this.firing) {
            this.every('fire', 200, ms, () => this.punch());
        }
    }

    steer() {
        if (this.stick.dx) {
            this.x = Math.max(0, Math.min(LANES - 1, this.x + this.stick.dx));
        }
    }

    button(b) {
        if (b === 'fire') this.punch();
        else if (b === 'drop') this.useFlurry();
    }

    punch() {
        if (this.reload > 0 || this.hold > 0) return;
        this.reload = 210;
        this.punchTime = 170;
        const reach = Math.abs(this.bruteX - this.x) <= (this.flurryTime > 0 ? 1 : 0);
        if (!reach) return;
        const dmg = this.flurryTime > 0 ? 2 : (this.wind ? 2 : 1);
        this.bruteHp -= dmg;
        this.bursts.push({ x: this.bruteX, y: 1, left: 220 });
        this.point(this.wind ? 200 : 120, 'home');
        if (this.wind) this.wind = false;
        if (this.bruteHp <= 0) {
            this.round++;
            this.point(400 + this.round * 60, 'fanfare');
            this.bruteMaxHp = 5 + Math.min(4, this.round);
            this.bruteHp = this.bruteMaxHp;
            this.flurry = Math.min(MAX_FLURRIES, this.flurry + 1);
            this.grace = Math.max(this.grace, 700);
        }
    }

    useFlurry() {
        if (this.flurry <= 0 || this.flurryTime > 0 || this.hold > 0) return;
        this.flurry--;
        this.flurryTime = 2400;
        this.sounds.push('stage');
    }

    beat() {
        if (this.hold > 0) return;
        if (this.jab) {
            this.jab = false;
            this.jabAt = -1;
            return;
        }
        if (this.wind) {
            this.wind = false;
            this.jab = true;
            this.jabAt = this.bruteX;
            if (this.x === this.jabAt && this.grace <= 0 && this.flurryTime <= 0) {
                this.bursts.push({ x: this.x, y: 2, left: 360 });
                this.miss([`burst-${this.x}-2`]);
                return;
            }
            return;
        }
        // Stalk toward the player and telegraph a haymaker when lined up.
        const dist = this.x - this.bruteX;
        if (dist !== 0 && this.rng() < 0.72) {
            this.bruteX += Math.sign(dist);
        } else if (this.rng() < 0.35) {
            this.bruteX = Math.max(0, Math.min(LANES - 1, this.bruteX + (this.rng() < 0.5 ? -1 : 1)));
        }
        if (this.bruteX === this.x || this.rng() < (this.mode === 'b' ? 0.55 : 0.42)) {
            this.wind = true;
        }
    }

    lit() {
        const blink = this.grace > 0 && Math.floor(this.grace / 120) % 2 === 1;
        const ids = [
            'quay',
            ...Array.from({ length: Math.max(0, Math.min(9, this.bruteHp)) }, (_, i) => `hp-${i}`),
            ...Array.from({ length: this.flurry }, (_, i) => `can-${i}`),
            ...Array.from({ length: Math.max(0, this.lives - 1) }, (_, i) => `life-${i}`),
            `brute-${this.bruteX}`,
            ...(this.wind ? [`wind-${this.bruteX}`] : []),
            ...(this.jab && this.jabAt >= 0 ? [`jab-${this.jabAt}`] : []),
            ...this.bursts.map((b) => `burst-${b.x}-${b.y}`),
        ];
        if (!blink && this.hold <= 0) {
            ids.push(`boxer-${this.x}`);
            if (this.punchTime > 0) ids.push(`punch-${this.x}`);
            if (this.flurryTime > 0) ids.push(`flurry-${this.x}`);
        }
        return ids;
    }

    advise() {
        if ((this.wind || this.jab) && this.bruteX === this.x && this.flurryTime <= 0) {
            const dx = this.x > 0 ? -1 : 1;
            return { dx, dy: 0, drop: this.flurry > 0 && this.bruteHp <= 2 };
        }
        return { dx: Math.sign(this.bruteX - this.x), dy: 0, drop: false };
    }
}

const LANE_X = (x) => 96 + x * 72;

function places() {
    const all = {};
    all.quay = { colour: BLUE, d: 'M-205-8H205V8H-205Z', x: 240, y: 316 };
    // Brute HP pips along the top-left below score.
    for (let i = 0; i < 9; i++) {
        all[`hp-${i}`] = { colour: RED, d: 'M-8-5H8V5H-8Z', x: 40 + i * 22, y: 54 };
    }
    for (let i = 0; i < MAX_FLURRIES; i++) {
        all[`can-${i}`] = { colour: AMBER, d: 'M-8-10H8V10H-8Z', x: 226 + i * 28, y: 24 };
    }
    for (let i = 0; i < 3; i++) {
        all[`life-${i}`] = { colour: CYAN, d: 'M0-11C8-11 11 0 11 6H-11C-11 0-8-11 0-11Z', x: 438 - i * 32, y: 24 };
    }
    for (let x = 0; x < LANES; x++) {
        const px = LANE_X(x);
        all[`brute-${x}`] = {
            colour: RED,
            d: 'M-24-22H24L20 18H8V28H-8V18H-20ZM-12-12H-4V-4H-12ZM4-12H12V-4H4Z',
            x: px, y: 128,
        };
        all[`wind-${x}`] = {
            colour: AMBER,
            d: 'M-30-16L-18-26-10-12-22-2ZM30-16L18-26 10-12 22-2Z',
            x: px, y: 128,
        };
        all[`jab-${x}`] = {
            colour: RED,
            d: 'M-18-24H18V22L0 36-18 22Z',
            x: px, y: 204,
        };
        all[`boxer-${x}`] = {
            colour: CYAN,
            d: 'M-14-14H14L18 14H8V24H-8V14H-18ZM-8-26A8 8 0 1 1 8-26A8 8 0 1 1-8-26Z',
            x: px, y: 274,
        };
        all[`punch-${x}`] = {
            colour: GREEN,
            d: 'M-10-20H10V16H-10Z',
            x: px, y: 214,
        };
        all[`flurry-${x}`] = {
            colour: AMBER,
            d: 'M-26-34H26V34H-26ZM-21-29V29H21V-29Z',
            x: px, y: 266,
        };
        all[`burst-${x}-1`] = {
            colour: AMBER,
            d: 'M0-20L6-6 20-10 12 0 20 10 6 6 0 20-6 6-20 10-12 0-20-10-6-6Z',
            x: px, y: 132,
        };
        all[`burst-${x}-2`] = {
            colour: AMBER,
            d: 'M0-20L6-6 20-10 12 0 20 10 6 6 0 20-6 6-20 10-12 0-20-10-6-6Z',
            x: px, y: 266,
        };
    }
    Object.assign(all, digitPlaces(24, 8, 5, GREEN));
    return all;
}

export default {
    id: 'quay-bout',
    name: 'Quay Bout',
    tagline: 'Trade punches on the glowing harbour pier, weave past haymakers, and land the knockout flurry.',
    like: { name: 'Popeye', year: 1983 },
    how: [
        'Use the joystick left and right to footwork across the five pier posts.',
        'Watch for the amber windup before the red haymaker swings down, and step aside.',
        'Press Fire to jab straight ahead. Landing a counter during a windup deals double damage.',
        'Press Flurry for a brief amber shield with wider, double-strength punches. Two charges per bout.',
        'Three lives, plus an extra at 1,000 points.',
    ],
    drops: ['Flurry', 'power shield and double punches'],
    scores: 'Jab 120. Counter 200. Knockout 400+. Extra life at 1,000.',
    games: { a: 'Skill 1', b: 'Skill 2' },
    digits: 5,
    number: (n) => number(n, 5),
    still: [
        'quay', 'brute-2', 'wind-2', 'boxer-2', 'punch-2',
        'hp-0', 'hp-1', 'hp-2', 'hp-3', 'hp-4',
        'can-0', 'can-1', 'life-0', 'life-1',
    ],
    create: (options) => new QuayBout(options),
    places,
};
