import { Machine } from '../machine.js';
import { CYAN, RED, AMBER, GREEN, BLUE, digitPlaces, number } from '../glow.js';

// Musical stave tabletop: notes drift down across five lanes from the piano bar overhead.
// Move beneath them to swat them back with Fire, or ring a Chord to sweep the whole staff clear.
const LANES = 7;
const ROWS = 5; // 0 top .. 4 bottom (player row = 3, floor = 4)
const PLAYER_ROW = 3;
const MAX_CHORDS = 2;
const GRACE = 1200;

class TrebleTrouble extends Machine {
    constructor(options) {
        super(options);
        this.wave = 0;
        this.restart();
    }

    restart() {
        this.x = 2;
        this.notes = [];
        this.chords = MAX_CHORDS;
        this.chimeTime = 0;
        this.batTime = 0;
        this.bursts = [];
        this.grace = GRACE;
        this.spawnGap = 0;
        this.caught = 0;
    }

    beatMs() {
        const base = this.mode === 'b' ? 460 : 560;
        return Math.max(220, base / (1 + this.wave * 0.12));
    }

    passing(ms) {
        this.grace = Math.max(0, this.grace - ms);
        this.chimeTime = Math.max(0, this.chimeTime - ms);
        this.batTime = Math.max(0, this.batTime - ms);
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        if (this.stick.dx) {
            this.every('move', 110, ms, () => this.steer());
        }
        if (this.firing) {
            this.every('fire', 180, ms, () => this.swat());
        }
    }

    steer() {
        if (this.stick.dx) {
            this.x = Math.max(0, Math.min(LANES - 1, this.x + this.stick.dx));
        }
        this.checkHit(false);
    }

    button(b) {
        if (b === 'fire') this.swat();
        else if (b === 'drop') this.useChord();
    }

    swat() {
        if (this.hold > 0) return;
        this.batTime = 160;
        this.checkHit(true);
    }

    checkHit(swinging) {
        if (this.hold > 0) return;
        const reach = (n) => n.y === PLAYER_ROW && (swinging ? Math.abs(n.x - this.x) <= 1 : n.x === this.x);
        const hits = this.notes.filter((n) => n.kind !== 'rest' && reach(n));
        if (!hits.length) return;
        this.notes = this.notes.filter((n) => !hits.includes(n));
        for (const n of hits) {
            this.bursts.push({ x: n.x, y: n.y, left: 220 });
            this.point(n.kind === 'sharp' ? 140 : 90, 'home');
            this.caught++;
        }
        if (this.caught >= 14) {
            this.caught = 0;
            this.wave++;
            this.chords = Math.min(MAX_CHORDS, this.chords + 1);
            this.point(260, 'fanfare');
        }
    }

    useChord() {
        if (this.chords <= 0 || this.hold > 0) return;
        this.chords--;
        this.chimeTime = 320;
        this.sounds.push('stage');
        const cleared = this.notes.filter((n) => n.y >= 1);
        this.notes = this.notes.filter((n) => n.y < 1);
        for (const n of cleared) {
            this.bursts.push({ x: n.x, y: n.y, left: 220 });
            this.point(80, 'home');
        }
    }

    beat() {
        if (this.hold > 0) return;
        const keep = [];
        for (const n of this.notes) {
            n.y++;
            if (n.y === PLAYER_ROW && n.x === this.x) {
                this.bursts.push({ x: n.x, y: n.y, left: 220 });
                this.point(n.kind === 'sharp' ? 140 : 90, 'home');
                this.caught++;
                continue;
            }
            if (n.y >= ROWS) {
                this.bursts.push({ x: n.x, y: ROWS - 1, left: 320 });
                this.miss([`burst-${n.x}-${ROWS - 1}`]);
                return;
            }
            keep.push(n);
        }
        this.notes = keep;
        this.spawn();
    }

    spawn() {
        if (this.spawnGap-- > 0) return;
        const max = Math.min(5, 2 + Math.floor(this.wave / 2) + (this.mode === 'b' ? 1 : 0));
        if (this.notes.length >= max) return;
        const lane = Math.floor(this.rng() * LANES);
        // Avoid impossible back-to-back drops on opposite edges.
        const soon = this.notes.filter((n) => n.y === 0);
        if (soon.some((n) => Math.abs(n.x - lane) > 3)) return;
        this.notes.push({ x: lane, y: 0, kind: this.rng() < 0.25 ? 'sharp' : 'note' });
        this.spawnGap = this.mode === 'b' ? 1 : (this.rng() < 0.55 ? 1 : 2);
    }

    lit() {
        const blink = this.grace > 0 && Math.floor(this.grace / 120) % 2 === 1;
        const ids = [
            ...Array.from({ length: 4 }, (_, r) => `stave-${r}`),
            ...Array.from({ length: this.chords }, (_, i) => `chord-${i}`),
            ...Array.from({ length: Math.max(0, this.lives - 1) }, (_, i) => `life-${i}`),
            ...this.notes.map((n) => `${n.kind}-${n.x}-${n.y}`),
            ...this.bursts.map((b) => `burst-${b.x}-${b.y}`),
            ...(this.chimeTime > 0 ? ['chime-0', 'chime-1', 'chime-2'] : []),
        ];
        if (!blink && this.hold <= 0) {
            ids.push(`hound-${this.x}-${PLAYER_ROW}`);
            if (this.batTime > 0) ids.push(`bat-${this.x}-${PLAYER_ROW}`);
        }
        return ids;
    }

    advise() {
        if (!this.notes.length) return { dx: 0, dy: 0, drop: false };
        const low = this.notes.filter((n) => n.y >= 2);
        if (low.length >= 3 && this.chords > 0) return { dx: 0, dy: 0, drop: true };
        const urgent = [...this.notes].sort((a, b) => b.y - a.y || Math.abs(a.x - this.x) - Math.abs(b.x - this.x))[0];
        return { dx: Math.sign(urgent.x - this.x), dy: 0, drop: false };
    }
}

const LANE_X = (x) => 72 + x * 56;
const ROW_Y = (y) => 78 + y * 58;

function places() {
    const all = {};
    // Four horizontal blue stave lines behind the falling notes.
    for (let r = 0; r < 4; r++) {
        all[`stave-${r}`] = { colour: BLUE, d: 'M-196-2H196V2H-196Z', x: 240, y: ROW_Y(r) };
    }
    for (let i = 0; i < 3; i++) {
        all[`chime-${i}`] = { colour: AMBER, d: 'M-185-4H185V4H-185Z', x: 240, y: 140 + i * 64 };
    }
    for (let y = 0; y < ROWS; y++) {
        for (let x = 0; x < LANES; x++) {
            const px = LANE_X(x);
            const py = ROW_Y(y);
            all[`note-${x}-${y}`] = {
                colour: RED,
                d: 'M-8 10A6 5 0 1 1-2 5V-14H12V-9H2V5A6 5 0 0 1-8 10Z',
                x: px, y: py,
            };
            all[`sharp-${x}-${y}`] = {
                colour: AMBER,
                d: 'M-10-4H-6V-12H-2V-4H2V-12H6V-4H10V0H6V4H10V8H6V14H2V8H-2V14H-6V8H-10V4H-6V0H-10Z',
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
        const py = ROW_Y(PLAYER_ROW);
        all[`hound-${x}-${PLAYER_ROW}`] = {
            colour: CYAN,
            d: 'M-12-12H12V10H6V16H-6V10H-12ZM-18-6L-12-12V2ZM18-6L12-12V2Z',
            x: px, y: py,
        };
        all[`bat-${x}-${PLAYER_ROW}`] = {
            colour: GREEN,
            d: 'M-24-8H24V-2H-24Z',
            x: px, y: py - 14,
        };
    }
    for (let i = 0; i < MAX_CHORDS; i++) {
        all[`chord-${i}`] = { colour: AMBER, d: 'M0-11L6 0 0 11-6 0Z', x: 226 + i * 28, y: 24 };
    }
    for (let i = 0; i < 3; i++) {
        all[`life-${i}`] = { colour: CYAN, d: 'M-8-8H8V8H-8Z', x: 438 - i * 32, y: 24 };
    }
    Object.assign(all, digitPlaces(24, 8, 5, GREEN));
    return all;
}

export default {
    id: 'treble-trouble',
    name: 'Treble Trouble',
    tagline: 'Keep the sheet music calm by swatting runaway notes before they tumble off the staff.',
    like: { name: 'Snoopy', year: 1983 },
    how: [
        'Use the joystick left and right to slide along the musical staff.',
        'Stand under falling red notes and amber sharps, or press Fire to bat a wide arc above you.',
        'Any note that drops past the bottom line costs a life.',
        'Press Chord to sweep every falling note clear when the staff gets busy. Two chords per round.',
        'Three lives, plus an extra at 1,000 points.',
    ],
    drops: ['Chord', 'sweeps falling notes clear'],
    scores: 'Note batted 90. Sharp 140. Chord clear 80 each. Wave bonus 260. Extra life at 1,000.',
    games: { a: 'Skill 1', b: 'Skill 2' },
    digits: 5,
    number: (n) => number(n, 5),
    still: [
        'stave-0', 'stave-1', 'stave-2', 'stave-3',
        'hound-2-3', 'bat-2-3',
        'note-1-1', 'note-4-2', 'sharp-6-0', 'note-0-2',
        'chord-0', 'chord-1', 'life-0', 'life-1',
    ],
    create: (options) => new TrebleTrouble(options),
    places,
};
