import { Game, wayThrough } from '../rules.js';
import { ink, gap, ellipse, line, limb, path, LOWER } from '../lcd.js';

// A library at night. Between each floor and the next is a row of books with two gaps that slide to and fro. A
// bookworm squeezes through them to eat the four loose pages, then sleeps in the big dictionary. Librarians with
// lanterns walk along the floors, straight across, and are seen in the doorway before they start.
const FLOORS = 6;
const PLACES = 6;
const HALF = PLACES / 2;
const SWAY = [0, 1, 2, 1];
const PAGES = 4;
const DOORWAY = 2;
const MOVES = [null, 'left', 'right', 'up', 'down'];
const key = (floor, place) => `${floor}-${place}`;

/** Where a librarian is at a time: -1 or 6 in the doorway, null when gone. */
function walking(lamp, t) {
    const steps = Math.max(0, t - lamp.from);
    if (steps > PLACES) return null;
    return lamp.way > 0 ? steps - 1 : PLACES - steps;
}

class ShelfLife extends Game {
    constructor(options) {
        super(options);
        this.floor = 0;
        this.place = 2;
        this.phases = Array.from({ length: FLOORS - 1 }, () => Math.floor(this.rng() * 8));
        this.restart();
        this.scatter();
    }

    restart() {
        this.lamps = [];
        this.rest = 3;
    }

    /** Four loose pages, none on the worm's own floor. */
    scatter() {
        this.pages = [];
        while (this.pages.length < PAGES) {
            const at = key(Math.floor(this.rng() * FLOORS), Math.floor(this.rng() * PLACES));
            if (!this.pages.includes(at) && +at[0] !== this.floor && at !== this.bed) this.pages.push(at);
        }
    }

    get bed() { return key(FLOORS - 1, PLACES - 1); }

    beatMs() { return this.pace(640, 300); }

    /** Whether the books above a floor have a gap at a place. They slide every second beat, or every beat in Game B. */
    open(floor, place, t = this.beats) {
        const slides = this.mode === 'b' ? t : Math.floor(t / 2);
        return SWAY[(slides + this.phases[floor]) % SWAY.length] === place % HALF;
    }

    caught(floor, place, t, lamps = this.lamps) { return lamps.some((l) => l.floor === floor && walking(l, t) === place); }

    /** Where a move leads at a time, or null if the way is shut. */
    to(floor, place, move, t) {
        if (move === 'left') return place > 0 ? [floor, place - 1] : null;
        if (move === 'right') return place < PLACES - 1 ? [floor, place + 1] : null;
        if (move === 'up') return floor < FLOORS - 1 && this.open(floor, place, t) ? [floor + 1, place] : null;
        if (move === 'down') return floor > 0 && this.open(floor - 1, place, t) ? [floor - 1, place] : null;
        return [floor, place];
    }

    /** Whether a worm making one move a beat can keep out of every light until the librarians have gone. */
    safety(lamps) {
        const end = Math.max(this.beats, ...lamps.map((l) => l.from + PLACES + 1));
        const known = new Map();
        const safe = (floor, place, t) => {
            if (this.caught(floor, place, t, lamps)) return false;
            if (t >= end) return true;
            const id = t * 100 + floor * 10 + place;
            if (!known.has(id)) {
                known.set(id, MOVES.some((move) => {
                    const to = this.to(floor, place, move, t);
                    return to !== null && !this.caught(...to, t, lamps) && safe(...to, t + 1);
                }));
            }
            return known.get(id);
        };
        return safe;
    }

    beat() {
        this.lamps = this.lamps.filter((l) => walking(l, this.beats) !== null);
        this.sounds.push('tick');
        if (this.look()) return;
        if (--this.rest <= 0 && this.lamps.length < this.crowd(1, 3)) this.arrive();
    }

    /** A librarian, for the worm's own floor more often than not, but only if there is a way to keep clear. */
    arrive() {
        const others = Array.from({ length: FLOORS }, (_, f) => f).filter((f) => f !== this.floor);
        const floors = this.rng() < 0.65 ? [this.floor, this.pick(others)] : [this.pick(others), this.floor];
        const way = this.rng() < 0.5 ? 1 : -1;
        for (const floor of floors) {
            if (this.lamps.some((l) => l.floor === floor)) continue;
            for (const w of [way, -way]) {
                const lamp = { floor, way: w, from: this.beats + DOORWAY };
                if (!this.safety([...this.lamps, lamp])(this.floor, this.place, this.beats)) continue;
                this.lamps.push(lamp);
                this.rest = 2 + Math.floor(this.rng() * 3);
                return;
            }
        }
    }

    look() {
        if (!this.caught(this.floor, this.place, this.beats)) return false;
        this.miss([`worm-${key(this.floor, this.place)}`, `lamp-${key(this.floor, this.place)}`]);
        return true;
    }

    button(b) {
        const to = this.to(this.floor, this.place, b, this.beats);
        if (!to) return;
        [this.floor, this.place] = to;
        if (this.look()) return;
        const here = key(...to);
        if (this.pages.includes(here)) {
            this.pages = this.pages.filter((p) => p !== here);
            this.point(2);
        } else if (this.pages.length === 0 && here === this.bed) {
            this.point(5, 'home');
            this.scatter();
        }
    }

    lit() {
        const { floor, place } = this;
        const books = this.phases.flatMap((_, f) => Array.from({ length: PLACES }, (_, p) => p).filter((p) => !this.open(f, p)).map((p) => `books-${key(f, p)}`));
        const blink = this.sinceBeat < this.beatMs() / 2;
        const lamps = this.lamps.flatMap((l) => {
            const at = walking(l, this.beats);
            if (at === null) return [];
            if (at < 0 || at >= PLACES) return blink ? [`door-${l.floor}-${l.way > 0 ? 'l' : 'r'}`] : [];
            return [`lamp-${key(l.floor, at)}`];
        });
        return [...books, ...lamps, ...this.pages.map((p) => `page-${p}`), ...(this.pages.length ? [] : ['bed']), `worm-${key(floor, place)}`];
    }

    advise() {
        const now = `${this.beats} ${this.floor} ${this.place} ${this.pages} ${this.lamps.length} ${this.misses}`;
        if (this.thought?.now !== now) this.thought = { now, move: this.think() };
        return this.thought.move ?? null;
    }

    think() {
        const safe = this.safety(this.lamps);
        const goals = this.pages.length ? this.pages : [this.bed];
        return wayThrough({ floor: this.floor, place: this.place, t: this.beats, got: false }, {
            moves: MOVES,
            step: ({ floor, place, t, got }, move) => {
                const to = this.to(floor, place, move, t);
                if (!to || this.caught(...to, t) || !safe(...to, t + 1)) return null;
                return { floor: to[0], place: to[1], t: t + 1, got: got || goals.includes(key(...to)) };
            },
            done: ({ got }) => got,
            limit: 40,
        });
    }
}

const at = (x, y, body) => `<g transform="translate(${x} ${y})">${body}</g>`;
/** The worm, in spectacles, standing on 0. */
const worm = ink('M-26 0C-30-8-24-14-17-12-10-10-8-6-3-7 2-8 0-16-1-22-3-36 5-44 14-43 24-42 27-32 23-26 20-21 14-21 13-17 13-8 10 0-1 0Z')
    + gap('M8-35a4 4 0 1 0 8 0 4 4 0 1 0-8 0ZM18-35a3.500 4 0 1 0 7 0 3.500 4 0 1 0-7 0ZM-19-9L-17-2H-14L-16-9ZM-9-6L-8-1H-5L-6-6ZM0-14H11V-11H0Z') + ink('M11-36h3v3h-3zM20-36h3v3h-3z');
/** A lantern on a pole with the librarian's slippers behind it. */
const lamp = line([[-14, -4], [-14, -46], [6, -46]], 4) + ink('M0-42H12L18-34V-14H-6V-34ZM-2-11H14V-7H-2ZM-26 0V-6C-20-9-12-8-8 0Z') + gap('M-1-32H13V-17H-1Z') + ink('M6-30C12-24 10-18 6-18 2-18 1-24 6-30Z');
const page = ink('M-13-40H8L15-33V-8H-13Z') + gap('M-8-34H5V-31H-8ZM-8-27H10V-24H-8ZM-8-20H10V-17H-8Z');
const row = [ink('M-32 0H-22V26H-32ZM-20 4H-12V26H-20ZM-10 1H0V26H-10ZM2 6H9V26H2ZM11 0H20V26H11ZM22 3H32V26H22Z'), gap('M-30 5H-24V8H-30ZM-8 6H-2V9H-8ZM13 18H18V21H13ZM24 8H30V11H24Z')].join('');
const doorLight = ink('M0-40L8-34V-14L0-8Z') + line([[13, -32], [20, -37]], 3) + line([[13, -24], [22, -24]], 3) + line([[13, -16], [20, -11]], 3);

const X = Array.from({ length: PLACES }, (_, p) => 60 + p * 72);
const Y = [LOWER + 262, LOWER + 176, LOWER + 90, 282, 196, 110];

function art() {
    const segments = {};
    for (let f = 0; f < FLOORS; f++) {
        for (let p = 0; p < PLACES; p++) {
            if (f < FLOORS - 1) segments[`books-${key(f, p)}`] = at(X[p], Y[f] - 80, row);
            segments[`page-${key(f, p)}`] = at(X[p], Y[f] - 2, page);
            segments[`lamp-${key(f, p)}`] = at(X[p], Y[f] - 1, lamp);
            segments[`worm-${key(f, p)}`] = at(X[p], Y[f] - 1, worm);
        }
        segments[`door-${f}-l`] = at(2, Y[f], doorLight);
        segments[`door-${f}-r`] = `<g transform="translate(478 ${Y[f]}) scale(-1 1)">${doorLight}</g>`;
    }
    delete segments[`page-${FLOORS - 1}-${PLACES - 1}`];
    segments.bed = at(X[PLACES - 1], Y[FLOORS - 1] - 2, ink('M-27-6C-18-12-6-10 0-4 6-10 18-12 27-6V0H-27ZM-8-50H8V-46L-1-36H8V-32H-8V-36L1-46H-8ZM12-34H22V-31L17-25H22V-22H12V-25L17-31H12Z'));

    const wood = '#7a4f3a';
    const floors = Y.map((y) => path(`M0 ${y}H480V${y + 5}H0Z`, wood)).join('');
    const doors = Y.map((y) => path(`M0 ${y}V${y - 46}H22V${y}ZM480 ${y}V${y - 46}H458V${y}Z`, '#a7b9a4')).join('');
    const print = `
        <rect width="480" height="612" fill="#ecdfc6"/>
        ${Y.slice(0, -1).map((y) => path(`M24 ${y - 81}H456V${y - 52}H24Z`, '#d9bf95')).join('')}
        ${doors}${floors}
        ${path('M392 106C400 98 414 100 420 106 426 100 440 98 448 106V110H392Z', '#b7564c')}
        ${path(`M0 ${LOWER + 267}H480V${LOWER + 300}H0Z`, '#b7564c')}${path(`M0 ${LOWER + 278}H480V${LOWER + 282}H0Z`, '#e3b55d')}
        ${ellipse(240, 24, 26, 14, '#e3b55d')}${path('M240 0V12', 'none', wood, 4)}`;
    return { print, segments, score: [26, 6], misses: [366, 7] };
}

export default {
    id: 'shelf-life',
    name: 'Shelf Life',
    tagline: 'A hungry bookworm, shelves that slide, and librarians with lanterns.',
    screens: 2,
    pad: 'arrows',
    plate: '#7d4a5c',
    missMark: `<g transform="translate(12 27) scale(0.6)">${worm}</g>`,
    how: [
        'Four loose pages lie about the library. Crawl along the floors to eat them, for 2 each.',
        'To change floors, squeeze up or down through a gap in the books. The books slide, so the gaps keep moving.',
        'With all four eaten, the big dictionary at the top right opens. Sleep in it for 5 more, and four new pages come out.',
        'A light in a doorway means a librarian is coming, straight across that floor. Get off it, or it’s a miss. Three misses end the game.',
    ],
    games: { a: 'Books slide every second beat', b: 'Books slide every beat' },
    still: ['worm-1-1', 'lamp-1-4', 'door-3-l', 'page-2-4', 'page-4-1', 'page-3-5', 'page-0-3',
        ...[0, 1, 2, 3, 4].flatMap((f) => [0, 1, 2, 3, 4, 5].filter((p) => p % 3 !== [1, 0, 2, 1, 0][f]).map((p) => `books-${f}-${p}`))],
    create: (options) => new ShelfLife(options),
    art,
};
