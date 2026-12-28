import { Game } from '../../handhelds/rules.js';
import { CYAN, RED, AMBER, GREEN, BLUE, digitPlaces, number } from '../glow.js';

// The sea is 9 columns by 7 rows, row 0 at the top. It scrolls left a column at a time under the submarine,
// which can use the first four columns.
const COLUMNS = 9;
const ROWS = 7;
const REACH = 3;

const AIR = 40;
const BREATH = 12;
const LANTERN = 3; // how many columns ahead the lantern reaches in the dark
const SHOTS = 2;
const CHARGES = 2;
const LIVES = 3;
const EXTRA_AT = 1000;
const GRACE = 1800;

/** The dive, in stages; after the clam it starts again, faster. `long` is in columns. */
export const STAGES = [
    { name: 'The slopes', long: 42 },
    { name: 'The shoal', long: 38 },
    { name: 'The dark', long: 44 },
    { name: 'The clam', long: Infinity },
];

class LanternDeep extends Game {
    constructor(options) {
        super(options);
        this.stick = { dx: 0, dy: 0 };
        this.firing = false;
        this.stage = 0;
        this.dives = 0;
        this.gone = 0;
        this.air = AIR;
        this.extra = false;
        this.timers = {};
        this.sea = Array.from({ length: COLUMNS }, () => ({ floor: 1, roof: 0 }));
        this.sinceBubble = 0;
        this.restart();
    }

    get lives() { return LIVES + (this.extra ? 1 : 0) - this.misses; }

    /** After a sub is lost: the same water, with room to start again. */
    restart() {
        this.sub = { c: 1, r: 2 };
        this.things = [];
        this.shots = [];
        this.charges = [];
        this.bursts = [];
        this.grace = GRACE;
        this.air = Math.max(this.air, AIR / 2);
        this.sea.forEach((s, c) => { if (c <= REACH + 1) { s.floor = Math.min(s.floor, 1); s.roof = 0; } });
    }

    // The base class ends a game at three misses; an extra sub moves that on.
    miss(places) {
        super.miss(places);
        if (this.extra && !this.spent && this.misses >= 3) { this.spent = true; this.extra = false; this.misses = 2; }
    }

    point(n, sound = 'point') {
        const before = this.score;
        this.score += n;
        this.sounds.push(sound);
        if (before < EXTRA_AT && this.score >= EXTRA_AT) { this.extra = true; this.sounds.push('forgiven'); }
    }

    // A beat is one column of sea.
    beatMs() {
        const slow = this.mode === 'b' ? 440 : 560;
        return Math.max(210, slow / (1 + 0.22 * this.dives + 0.05 * this.stage));
    }

    every(name, period, ms, act) {
        this.timers[name] = (this.timers[name] ?? 0) + ms;
        while (this.timers[name] >= period && this.hold <= 0) {
            this.timers[name] -= period;
            act();
        }
    }

    passing(ms) {
        this.grace = Math.max(0, this.grace - ms);
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        this.reload = Math.max(0, (this.reload ?? 0) - ms);
        if (this.firing) this.fire();
        if (this.stick.dx || this.stick.dy) this.every('steer', 145, ms, () => this.steer());
        this.every('shots', 50, ms, () => this.moveShots());
        this.every('charges', 115, ms, () => this.moveCharges());
        this.every('rise', this.beatMs() * 0.8, ms, () => this.rise());
        this.every('swim', this.beatMs() * 0.68, ms, () => this.swim());
        this.every('breathe', 1000, ms, () => this.breathe());
    }

    /** The joystick, as it is held: each of dx and dy is -1, 0 or 1. */
    lean(dx, dy) {
        if (dx === this.stick.dx && dy === this.stick.dy) return;
        this.stick = { dx, dy };
        this.timers.steer = 0;
        if (this.over || this.hold > 0) return;
        if (dx || dy) this.steer(); // answers at once, then again while held
    }

    button(b) {
        if (b === 'fire') this.fire();
        if (b === 'drop') this.drop();
    }

    steer() {
        this.sub.c = Math.max(0, Math.min(REACH, this.sub.c + this.stick.dx));
        this.sub.r = Math.max(0, Math.min(ROWS - 1, this.sub.r + this.stick.dy));
        this.crash();
    }

    fire() {
        if (this.reload > 0 || this.shots.length >= SHOTS) return;
        this.reload = 230;
        this.shots.push({ c: this.sub.c, r: this.sub.r });
        this.sounds.push('shot');
        this.moveShots();
    }

    drop() {
        if (this.charges.length >= CHARGES || this.sub.r === ROWS - 1) return;
        this.charges.push({ c: this.sub.c, r: this.sub.r });
        this.sounds.push('drop');
        this.timers.charges = 0;
        this.moveCharges();
    }

    rock(c, r) {
        const s = this.sea[c];
        return !!s && (r >= ROWS - s.floor || r < s.roof);
    }

    moveShots() {
        for (const s of this.shots) if (!s.done) { s.c++; this.strike(s, false); }
        this.shots = this.shots.filter((s) => !s.done && s.c < COLUMNS);
    }

    moveCharges() {
        for (const s of this.charges) if (!s.done) { s.r++; this.strike(s, true); }
        this.charges = this.charges.filter((s) => !s.done && s.r < ROWS);
    }

    /** Whether a shot or a charge has hit something where it is now. */
    strike(s, heavy) {
        const hit = this.things.find((t) => t.kind !== 'bubble' && t.c === s.c && t.r === s.r);
        if (hit) {
            s.done = true;
            // The clam's shell is proof against torpedoes: only a charge from above will do.
            if (hit.kind === 'clam' && !heavy) { this.sounds.push('tick'); return; }
            this.things = this.things.filter((t) => t !== hit);
            this.burst(hit);
            if (hit.kind === 'clam') this.surface();
            else this.point(hit.kind === 'angler' ? 10 : hit.rising ? 8 : 5);
        } else if (this.rock(s.c, s.r)) {
            s.done = true;
        }
    }

    burst({ c, r }) { this.bursts.push({ c, r, left: 260 }); }

    /** The pearl is yours: up for air, and down again, faster. */
    surface() {
        this.point(100, 'fanfare');
        this.dives++;
        this.stage = 0;
        this.gone = 0;
        this.air = AIR;
    }

    rise() {
        for (const t of this.things) {
            if (t.kind !== 'jelly') continue;
            const ahead = t.c - this.sub.c;
            if (!t.rising && ahead >= 2 && ahead <= 4 && this.rng() < 0.25) t.rising = true;
            else if (t.rising) t.r--;
        }
        this.things = this.things.filter((t) => t.r >= 0 && !(t.rising && t.r < (this.sea[t.c]?.roof ?? 0)));
        this.crash();
    }

    swim() {
        for (const t of this.things) {
            if (t.kind !== 'angler') continue;
            t.c--;
            // They weave, until they are too close for it to be fair.
            if (t.c > this.sub.c + 2 && this.rng() < 0.3) t.r = Math.max(0, Math.min(ROWS - 3, t.r + (this.rng() < 0.5 ? -1 : 1)));
        }
        this.things = this.things.filter((t) => t.c >= 0);
        this.crash();
    }

    breathe() {
        this.air--;
        if (this.air <= 0) { this.lose(); return; }
        if (this.air <= 8) this.sounds.push('low');
    }

    // Scrolling.
    beat() {
        this.gone++;
        if (this.gone >= STAGES[this.stage].long) { this.stage++; this.gone = 0; this.sounds.push('stage'); }
        for (const t of this.things) {
            if (t.kind !== 'angler') t.c--;
            // Bubbles float up as they come, a row every other column.
            if (t.kind === 'bubble' && t.c <= 6 && t.c % 2 === 0) t.r--;
        }
        this.sea.shift();
        this.sea.push(this.next());
        this.things = this.things.filter((t) => t.c >= 0 && t.r >= 0 && !(t.kind === 'bubble' && this.rock(t.c, t.r)));
        this.crash();
    }

    /** The next column of sea, and what lives in it. */
    next() {
        const last = this.sea[this.sea.length - 1];
        const wander = (n, low, high) => {
            const to = n + (this.rng() < 0.5 ? 0 : this.rng() < 0.5 ? -1 : 1);
            return n < low ? n + 1 : n > high ? n - 1 : Math.max(low, Math.min(high, to));
        };
        const c = COLUMNS - 1;
        this.sinceBubble++;
        let floor;
        let roof = Math.max(0, last.roof - 1);
        if (this.stage === 2) {
            // The lantern's stretch. The gap is never under three rows, and floor and roof don't both close in at once.
            floor = wander(last.floor, 1, 3);
            const room = ROWS - 3 - floor;
            roof = floor > last.floor ? Math.min(last.roof, room) : Math.min(room, wander(last.roof, 1, 3));
        } else {
            floor = this.stage === 0 ? wander(last.floor, 1, 3) : wander(last.floor, 1, 2);
        }
        const on = { c, r: ROWS - 1 - floor };
        const clear = !this.things.some((t) => t.c === c && t.r === on.r);
        if (clear && this.stage === 3 && this.gone % 9 === 6) this.things.push({ kind: 'clam', ...on });
        else if (clear && this.sinceBubble >= 7 && this.rng() < 0.4) { this.things.push({ kind: 'bubble', ...on }); this.sinceBubble = 0; }
        else if (clear && this.stage !== 2 && this.rng() < [0.24, 0.08, 0, 0.18][this.stage] + 0.04 * Math.min(this.dives, 3)) this.things.push({ kind: 'jelly', ...on });
        if (this.stage === 1 && this.gone > 3 && this.things.filter((t) => t.kind === 'angler').length < 1 + Math.min(this.dives + (this.gone > 18 ? 1 : 0), 3) && this.rng() < 0.4) {
            this.things.push({ kind: 'angler', c, r: Math.floor(this.rng() * 5) });
        }
        return { floor, roof };
    }

    crash() {
        if (this.hold > 0) return;
        const { c, r } = this.sub;
        const bubble = this.things.find((t) => t.kind === 'bubble' && t.c === c && t.r === r);
        if (bubble) {
            this.things = this.things.filter((t) => t !== bubble);
            this.air = Math.min(AIR, this.air + BREATH);
            this.point(10, 'home');
        }
        if (this.grace > 0) return;
        if (this.rock(c, r) || this.things.some((t) => t.c === c && t.r === r)) this.lose();
    }

    lose() {
        this.miss([`burst-${this.sub.c}-${this.sub.r}`]);
        if (this.air <= 0) this.air = AIR;
    }

    /** In the dark, rock shows only by the light of the lantern, a torpedo or a blast. */
    seen(c) {
        return this.stage !== 2 || c <= this.sub.c + LANTERN || [...this.shots, ...this.bursts].some((s) => Math.abs(s.c - c) <= 1);
    }

    lit() {
        const at = (kind, { c, r }) => `${kind}-${c}-${r}`;
        const lost = this.hold > 0 || this.over;
        const blink = this.grace > 0 && Math.floor(this.grace / 120) % 2 === 1;
        const rocks = this.sea.flatMap((_, c) => !this.seen(c) ? [] : Array.from({ length: ROWS }, (__, r) => r).filter((r) => this.rock(c, r)).map((r) => `rock-${c}-${r}`));
        return [
            ...rocks,
            ...(lost || blink ? [] : [at('sub', this.sub)]),
            ...this.things.filter((t) => t.c < COLUMNS).map((t) => at(t.kind, t)),
            ...this.shots.map((s) => at('shot', s)),
            ...this.charges.map((s) => at('charge', s)),
            ...this.bursts.map((b) => at('burst', b)),
            ...Array.from({ length: Math.ceil(this.air / AIR * 10) }, (_, i) => `air-${i}`),
            ...Array.from({ length: Math.max(0, this.lives - 1) }, (_, i) => `life-${i}`),
            `stage-${this.stage}`,
        ];
    }

    /** What a good player would do now: { dx, dy, drop }, firing all the while. For the demo and the tests. */
    advise() {
        const { c, r } = this.sub;
        const danger = (cc, rr) => {
            if (rr < 0 || rr >= ROWS || this.rock(cc, rr)) return 100;
            let risk = 0;
            for (let ahead = 1; ahead <= 3; ahead++) if (this.rock(cc + ahead, rr)) risk += 24 / ahead / ahead;
            for (const t of this.things) {
                const gap = t.c - cc;
                if (t.kind === 'bubble') {
                    if (gap >= 0 && gap <= 2 && this.air < 32) risk += Math.abs(t.r - rr) * 3 + gap - 9;
                    continue;
                }
                if (gap === 0 && t.r === rr) risk += 100;
                if (t.kind === 'angler' && t.r === rr && gap > 0 && gap <= 2) risk += 30 / gap;
                if (t.kind === 'angler' && Math.abs(t.r - rr) === 1 && gap >= 0 && gap <= 1) risk += 5;
                if (t.kind === 'jelly' && gap >= 0 && gap <= 2 && t.r > rr && t.r - rr <= 3) risk += (t.rising ? 16 : 5) / (gap + 1);
                if (t.kind === 'jelly' && gap === 1 && t.r === rr) risk += 30;
                if (t.kind === 'clam' && t.r === rr && gap > 0 && gap <= 2) risk += 25;
                if (t.kind !== 'clam' && t.r === rr && gap > 2) risk -= 2; // something to shoot at
            }
            return risk + Math.abs(rr - 2) * 0.6 + Math.abs(cc - 1) * 0.8;
        };
        const moves = [[0, 0], [0, -1], [0, 1], [-1, 0], [1, 0]].filter(([dx]) => c + dx >= 0 && c + dx <= REACH);
        const [dx, dy] = moves.map((m) => ({ m, risk: danger(c + m[0], r + m[1]) })).sort((a, b) => a.risk - b.risk)[0].m;
        // A charge takes a little under a third of a column to fall a row.
        const below = this.things.find((t) => {
            const drift = Math.round((t.r - r - 1) * 115 / this.beatMs());
            return t.kind !== 'bubble' && t.r > r && !t.rising && t.c - c === drift;
        });
        return { dx, dy, drop: !!below && this.charges.length === 0 };
    }
}

// Each shape sits in a cell 48 by 41, drawn around the middle.
const SHAPES = {
    sub: [CYAN, 'M-17 3C-17-5-8-7 4-7 15-7 21-3 21 2 21 7 14 10 2 10-9 10-17 9-17 3ZM-5-8.500V-15H-1V-18H1V-15H7V-8.500ZM7 1.500a4 4 0 1 0 8 0 4 4 0 1 0-8 0ZM-6 1.500a2.500 2.500 0 1 0 5 0 2.500 2.500 0 1 0-5 0ZM-22-5H-19V10H-22Z'],
    jelly: [RED, 'M-14 1C-14-11-8-16 0-16 8-16 14-11 14 1L9-1 5 1 0-1-5 1-9-1ZM-7-8a2.500 2.500 0 1 0 5 0 2.500 2.500 0 1 0-5 0ZM2-8a2.500 2.500 0 1 0 5 0 2.500 2.500 0 1 0-5 0ZM-11 3H-8L-9 9-7 16H-10L-12 9ZM-4 3H-1L-2 9 0 17H-3L-5 9ZM3 3H6L5 9 7 17H4L2 9ZM9 3H12L12 9 13 15H10L9 9Z'],
    angler: [AMBER, 'M-18 4C-14-8-4-12 6-9L12-6 21-13 19 0 21 12 12 6C4 14-10 14-18 4ZM-9-3a3 3 0 1 0 6 0 3 3 0 1 0-6 0ZM-15 5L-12 2-10 6-7 2-5 6-2 3-1 6C-5 9-11 9-15 5ZM0-11C-4-18-12-19-15-15L-17-16C-13-22-3-21 2-12ZM-21-13a3 3 0 1 0 6 0 3 3 0 1 0-6 0Z'],
    bubble: [GREEN, 'M-12-2a12 12 0 1 0 24 0 12 12 0 1 0-24 0ZM-8.500-2a8.500 8.500 0 1 0 17 0 8.500 8.500 0 1 0-17 0ZM-6-4A6 6 0 0 1-1-8.500L0-6A4 4 0 0 0-3.500-3ZM12 11a3 3 0 1 0 6 0 3 3 0 1 0-6 0ZM-18-13a2.500 2.500 0 1 0 5 0 2.500 2.500 0 1 0-5 0ZM-13 14a2 2 0 1 0 4 0 2 2 0 1 0-4 0Z'],
    clam: [CYAN, 'M-20 2C-18-14-8-19 0-19 8-19 18-14 20 2L14-2 7 2 0-2-7 2-14-2ZM-20 7L-14 10-7 7 0 10 7 7 14 10 20 7C18 16 8 18 0 18-8 18-18 16-20 7Z'],
    shot: [AMBER, 'M-14-2H10L15 0.500 10 3H-14Z'],
    charge: [AMBER, 'M-5-2C-5-7 5-7 5-2V5C5 10-5 10-5 5ZM-6-12L0-8 6-12V-8L0-5-6-8Z'],
    burst: [RED, 'M0-19L4-8 13-15 9-4 21-1 10 4 15 14 4 9 0 19-4 9-15 14-10 4-21-1-9-4-13-15-4-8ZM-4 0a4 4 0 1 0 8 0 4 4 0 1 0-8 0Z'],
    rock: [BLUE, 'M-22-13L-13-18 1-15 12-19 22-14 23 2 20 17 6 19-8 17-20 19-23 5ZM-18-10L-12-14 0-11 11-15 18-11 19 2 17 13 5 15-8 13-17 15-19 4ZM-10-3L-3-6 1-1-4 3-10 1ZM5 5L11 3 13 8 7 10Z'],
};

function places() {
    const all = {};
    for (let c = 0; c < COLUMNS; c++) {
        for (let r = 0; r < ROWS; r++) {
            for (const [kind, [colour, d]] of Object.entries(SHAPES)) {
                if (kind === 'sub' && c > REACH) continue;
                if (kind === 'clam') { if (r < 3 || r > 5) continue; }
                if (kind === 'angler' && r > 4) continue;
                if ((kind === 'jelly' || kind === 'bubble') && r > 5) continue;
                if (kind === 'charge' && (c > REACH || r === 0)) continue;
                if (kind === 'shot' && c === 0) continue;
                all[`${kind}-${c}-${r}`] = { colour, d, x: 48 + c * 48, y: 68 + r * 41 };
            }
        }
    }
    Object.assign(all, digitPlaces(24, 9, 5, GREEN));
    for (let i = 0; i < 3; i++) all[`life-${i}`] = { colour: CYAN, d: SHAPES.sub[1], x: 436 - i * 50, y: 27 };
    for (let i = 0; i < 4; i++) all[`stage-${i}`] = { colour: RED, d: 'M-8-3H8V3H-8Z', x: 186 + i * 22, y: 26 };
    for (let i = 0; i < 10; i++) all[`air-${i}`] = { colour: i < 2 ? RED : GREEN, d: 'M-18-4H18V4H-18Z', x: 48 + i * 43, y: 361 };
    return all;
}

export default {
    id: 'lantern-deep',
    name: 'Lantern Deep',
    tagline: 'A little submarine, a long way down, and everything down there glows.',
    like: { name: 'Scramble', year: 1982 },
    how: [
        'Steer with the joystick. Your torpedoes go straight ahead and your charges drop straight down.',
        'The green bar along the bottom is your air. Bubbles float up from the sea bed: steer into one for a fresh breath.',
        'Jellyfish sit on the sea bed and rise as you come near. Anglerfish swim straight at you. Rock is rock.',
        'The four red lights show how far down you are: the slopes, the shoal, the dark and, at the bottom, the clam.',
        'In the dark you see rock only by your lantern. A torpedo lights up the way ahead as it goes.',
        'Only a charge from above opens the clam. Take its pearl for 100 points and dive again, faster.',
    ],
    scores: 'Jellyfish 5, or 8 on the way up. Anglerfish 10. Bubble 10. The pearl 100. An extra submarine at 1,000.',
    games: { a: 'Skill 1', b: 'Skill 2' },
    digits: 5,
    number: (n) => number(n, 5),
    still: ['sub-1-2', 'shot-3-2', 'charge-1-4', 'angler-6-2', 'angler-7-0', 'jelly-5-3', 'jelly-3-5', 'bubble-4-4',
        ...[0, 1, 2, 3, 4, 5, 6, 7, 8].map((c) => `rock-${c}-6`), 'rock-4-5', 'rock-5-5', 'rock-5-4', 'rock-6-5',
        ...[0, 1, 2, 3, 4, 5, 6].map((i) => `air-${i}`), 'life-0', 'life-1', 'stage-1'],
    create: (options) => new LanternDeep(options),
    places,
};
