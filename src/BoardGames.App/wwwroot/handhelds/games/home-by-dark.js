import { Game, wayThrough } from '../rules.js';
import { ink, gap, ellipse, line, path, LOWER } from '../lcd.js';

// A wood of six clearings, three across and two down. The upper screen is the map, the lower one the clearing the
// hedgehog is in. She finds her three hoglets and brings them to the nest. A fox comes after her in any clearing where
// she stays too long. Leaves hide her, and a conker frightens the fox away once.
const [WIDE, HIGH] = [5, 3];
const ROOMS = 6;
const HOGLETS = 3;
const MOVES = [null, 'up', 'down', 'left', 'right'];
const WAY = { up: [0, -1], down: [0, 1], left: [-1, 0], right: [1, 0] };
const DOOR = { left: [0, 1], right: [WIDE - 1, 1], up: [2, 0], down: [2, HIGH - 1] };
const CORNERS = ['0-0', '4-0', '0-2', '4-2'];
const BUSHES = ['1-0', '3-0', '1-2', '3-2', '2-1'];
const EYES = 2;
const cell = (c, r) => `${c}-${r}`;

/** Whether every cell without a bush can be walked to from the left edge. */
function joined(bushes) {
    const seen = new Set(['0-1']);
    for (const id of seen) {
        const [c, r] = id.split('-').map(Number);
        for (const [dc, dr] of Object.values(WAY)) {
            const [x, y] = [c + dc, r + dr];
            if (x >= 0 && x < WIDE && y >= 0 && y < HIGH && !bushes.includes(cell(x, y))) seen.add(cell(x, y));
        }
    }
    return seen.size === WIDE * HIGH - bushes.length;
}

function beyond(room, way) {
    const [x, y] = [room % 3 + WAY[way][0], Math.floor(room / 3) + WAY[way][1]];
    return x < 0 || x > 2 || y < 0 || y > 1 ? null : y * 3 + x;
}

class HomeByDark extends Game {
    constructor(options) {
        super(options);
        this.room = 0;
        this.at = [2, 1];
        this.grow();
    }

    beatMs() { return this.pace(700, 330); }

    /** A new wood round the hedgehog. */
    grow() {
        const [c, r] = this.at;
        this.wood = Array.from({ length: ROOMS }, (_, room) => {
            let bushes;
            do {
                bushes = BUSHES.filter(() => this.rng() < 0.5);
            } while (!joined(bushes) || (room === this.room && bushes.includes(cell(c, r))));
            const [leaves, thing] = this.shuffled(CORNERS);
            return { bushes, leaves, thing, what: null };
        });
        const rooms = this.shuffled([...Array(ROOMS).keys()].filter((room) => room !== this.room));
        ['hoglet', 'hoglet', 'hoglet', 'nest', 'conker'].forEach((what, i) => { this.wood[rooms[i]].what = what; });
        this.found = 0;
        this.conker = false;
        this.restart();
    }

    shuffled(list) {
        const left = [...list];
        return list.map(() => left.splice(Math.floor(this.rng() * left.length), 1)[0]);
    }

    restart() {
        this.fox = null;
        this.wait();
    }

    /** How long before a fox comes: longer after one that has lost her. */
    wait(more = 0) { this.rest = more + Math.max(2, 4 - Math.floor(this.score / 150) - (this.mode === 'b' ? 1 : 0)) + Math.floor(this.rng() * 3); }

    get clearing() { return this.wood[this.room]; }

    hidden([c, r]) { return this.clearing.leaves === cell(c, r); }

    /** Whether a cell of this clearing can be walked on. */
    free(c, r) { return c >= 0 && c < WIDE && r >= 0 && r < HIGH && !this.clearing.bushes.includes(cell(c, r)); }

    /** Where the hedgehog comes to with a move: a cell, or a way out of the clearing, or null. */
    to([c, r], move) {
        if (move === null) return { at: [c, r] };
        if (cell(...DOOR[move]) === cell(c, r) && beyond(this.room, move) !== null) return { out: move };
        const at = [c + WAY[move][0], r + WAY[move][1]];
        return this.free(...at) ? { at } : null;
    }

    /** The next cell on the shortest way between two cells round the bushes. */
    toward(from, goal) {
        const key = `${from} ${goal}`;
        this.ways ??= new Map();
        if (this.waysOf !== this.clearing) { this.waysOf = this.clearing; this.ways.clear(); }
        if (!this.ways.has(key)) {
            const back = new Map([[cell(...goal), null]]);
            const queue = [goal];
            for (const [c, r] of queue) {
                for (const [dc, dr] of Object.values(WAY)) {
                    if (!this.free(c + dc, r + dr) || back.has(cell(c + dc, r + dr))) continue;
                    back.set(cell(c + dc, r + dr), [c, r]);
                    queue.push([c + dc, r + dr]);
                }
            }
            this.ways.set(key, back.get(cell(...from)) ?? null);
        }
        return this.ways.get(key);
    }

    /** The fox a beat later: nearer to what it sees, or on its way out when it sees nothing. Null when gone. */
    prowl(fox, at) {
        if (!fox) return null;
        if (fox.eyes > 0) return { ...fox, eyes: fox.eyes - 1 };
        // It stops to sniff every second beat at first, and less often later on and in Game B.
        const sniff = (fox.sniff + 1) % (2 + (this.mode === 'b' ? 1 : 0) + (this.score >= 150 ? 1 : 0) + (this.score >= 400 ? 2 : 0));
        if (sniff === 0) return { ...fox, sniff };
        const goal = this.hidden(at) ? DOOR[fox.door] : at;
        const next = this.toward(fox.at, goal);
        return next ? { ...fox, at: next, sniff } : this.hidden(at) ? null : { ...fox, sniff };
    }

    caught(at, fox) { return fox !== null && fox.eyes === 0 && cell(...fox.at) === cell(...at) && !this.hidden(at); }

    /** One move and then a beat, for looking ahead. A way out ends the search. */
    step(s, move) {
        if (s.out) return null;
        const to = this.to(s.at, move);
        if (!to) return null;
        if (to.out) return { ...s, out: to.out };
        if (this.caught(to.at, s.fox)) return null;
        const fox = this.prowl(s.fox, to.at);
        return this.caught(to.at, fox) ? null : { at: to.at, fox };
    }

    search(state, done) { return wayThrough(state, { moves: MOVES, step: (s, move) => this.step(s, move), done, limit: 30 }); }

    /** The first move of a way out of the fox's sight, or undefined. */
    escape(state) { return this.search(state, (s) => Boolean(s.out) || s.fox === null || this.hidden(s.at)); }

    beat() {
        this.sounds.push('tick');
        if (this.fox) {
            this.fox = this.prowl(this.fox, this.at);
            if (!this.fox) this.wait(4);
            this.look();
        } else if (--this.rest <= 0) this.arrive();
    }

    /** A fox, first as eyes in the way in that is furthest off, if she can get away from it. */
    arrive() {
        const [c, r] = this.at;
        const far = (door) => Math.abs(DOOR[door][0] - c) + Math.abs(DOOR[door][1] - r);
        const doors = Object.keys(DOOR).filter((d) => beyond(this.room, d) !== null && far(d) > 1).sort((a, b) => far(b) - far(a));
        const door = doors.find((d) => this.escape({ at: this.at, fox: { at: DOOR[d], door: d, eyes: EYES, sniff: 0 } }) !== undefined);
        if (door) this.fox = { at: DOOR[door], door, eyes: EYES, sniff: 0 };
    }

    look() {
        if (!this.caught(this.at, this.fox)) return;
        if (this.conker) {
            this.conker = false;
            this.fox = null;
            this.wait();
            this.point(3);
            return;
        }
        this.miss([`hog-${cell(...this.at)}`, `fox-${cell(...this.at)}`]);
    }

    button(b) {
        const to = this.to(this.at, b);
        if (!to) return;
        if (to.out) {
            this.room = beyond(this.room, to.out);
            const [dc, dr] = WAY[to.out];
            this.at = [dc ? 2 - 2 * dc : 2, dr ? 1 - dr : 1];
            this.restart();
        } else this.at = to.at;
        this.look();
        if (this.hold > 0) return;
        const { thing, what } = this.clearing;
        if (thing !== cell(...this.at)) return;
        if (what === 'nest') {
            if (this.found < HOGLETS) return;
            this.point(6, 'home');
            this.grow();
        } else if (what) {
            this.clearing.what = null;
            if (what === 'conker') this.conker = true;
            else this.found++;
            this.point(2);
        }
    }

    lit() {
        const { bushes, leaves, thing, what } = this.clearing;
        const map = this.wood.flatMap((w, i) => (w.what === 'nest' ? [`map-nest-${i}`] : w.what === 'hoglet' && this.mode === 'a' ? [`map-hoglet-${i}`] : []));
        const hedges = Object.keys(DOOR).filter((d) => beyond(this.room, d) === null).map((d) => `hedge-${d}`);
        const blink = this.sinceBeat < this.beatMs() / 2;
        const fox = !this.fox ? [] : this.fox.eyes > 0 ? (blink ? [`eyes-${this.fox.door}`] : []) : [`fox-${cell(...this.fox.at)}`];
        return [`map-hog-${this.room}`, ...map, ...hedges, ...bushes.map((b) => `bush-${b}`), `leaves-${leaves}`,
            ...(what ? [`${what}-${thing}`] : []), ...fox, `hog-${cell(...this.at)}`,
            ...Array.from({ length: this.found }, (_, i) => `found-${i}`), ...(this.conker ? ['held'] : [])];
    }

    /** Which way out leads to the nearest clearing with something she wants. */
    wayOut() {
        const wanted = (room) => (this.found < HOGLETS ? this.wood[room].what === 'hoglet' : this.wood[room].what === 'nest');
        const queue = Object.keys(DOOR).filter((d) => beyond(this.room, d) !== null).map((d) => [beyond(this.room, d), d]);
        const seen = new Set([this.room]);
        for (const [room, first] of queue) {
            if (wanted(room)) return first;
            seen.add(room);
            for (const d of Object.keys(DOOR)) {
                const next = beyond(room, d);
                if (next !== null && !seen.has(next)) queue.push([next, first]);
            }
        }
        return undefined;
    }

    advise() {
        const now = JSON.stringify([this.at, this.fox, this.room, this.found, this.beats, this.misses]);
        if (this.thought?.now !== now) this.thought = { now, move: this.think() };
        return this.thought.move ?? null;
    }

    think() {
        const { thing, what } = this.clearing;
        const here = what && (what !== 'nest' || this.found === HOGLETS);
        const state = { at: this.at, fox: this.fox };
        const out = here ? null : this.wayOut();
        const goal = this.search(state, here
            ? (s) => !s.out && cell(...s.at) === thing && (what === 'nest' || !s.fox || this.escape(s) !== undefined)
            : (s) => s.out === out);
        return goal === undefined ? this.escape(state) : goal;
    }
}

const at = (x, y, body) => `<g transform="translate(${x} ${y})">${body}</g>`;
const scaled = (x, y, n, body) => `<g transform="translate(${x} ${y}) scale(${n})">${body}</g>`;
/** The hedgehog in a headscarf, feet on 0, looking right. */
const hog = ink('M-28-6L-34-12-28-15-34-22-26-24-29-32-20-32-20-41-12-38-8-46-2-40C6-44 14-40 16-32 24-30 31-22 34-15 32-10 24-8 18-7L16 0H8L7-5H-10L-12 0H-20L-21-5Z')
    + gap('M15-26h4v4h-4zM0-36C10-36 12-24 6-12H3C8-22 6-30-2-33ZM-18-26L-12-22-14-19-20-23ZM-10-32L-6-27-9-25-13-30ZM-16-14L-9-12-10-9-17-11Z') + ink('M32-17a3 3 0 1 0 6 0 3 3 0 1 0-6 0Z');
const hoglet = ink('M-16-3L-20-9-15-11-17-18-10-18-8-25-2-21C6-24 11-18 12-14L20-8C18-4 14-4 10-3L9 0H4L3-3H-6L-7 0H-12Z') + gap('M9-14h3v3h-3zM-8-14L-4-11-6-9-10-12Z');
const fox = ink('M-14-34L-10-50 0-38H8L18-50 20-34C24-28 20-20 14-18L10-14C18-10 18-4 18 0H-10C-14-8-12-14-6-16-14-20-18-28-14-34Z') + '<path class="stroke" stroke-width="8" d="M-10-4C-28-2-34-14-28-26"/>'
    + gap('M-7-32h5v4h-5zM9-32h5v4h-5zM-4-24C0-20 6-20 11-24L4-16ZM-30-26H-25L-28-33Z') + ink('M1-22H6L3.500-18Z');
const bush = ink('M-34 0C-42-12-34-24-26-24-28-38-12-46-4-38 4-50 24-44 22-30 34-32 42-14 34 0Z') + gap('M-20-14a4 4 0 1 0 8 0 4 4 0 1 0-8 0ZM-4-28a4 4 0 1 0 8 0 4 4 0 1 0-8 0ZM12-14a4 4 0 1 0 8 0 4 4 0 1 0-8 0Z');
const leaves = ink('M-34 4C-32-6-22-6-18-10-12-16-6-10 0-14 8-18 12-10 18-10 28-10 34-4 34 4Z') + gap('M-22 0L-14-6-12-4-20 2ZM-2-1L8-7 10-5 0 1ZM16 1L24-4 26-2 18 3Z');
const nest = ink('M-36 0C-38-14-28-18-22-18L-26-26-16-20-12-30-4-21 4-32 9-21 20-28 20-18C32-18 38-12 36 0Z') + gap('M-14 0C-14-14 14-14 14 0ZM-30-6L-18-11-17-9-29-4ZM18-10L31-7 30-4 17-8Z');
const conker = ink('M-13-13a13 12 0 1 0 26 0 13 12 0 1 0-26 0Z') + gap('M-6-18C-2-23 6-22 8-17 4-15-2-15-6-18Z') + ink('M-1-30H2V-24H-1Z');
const eyes = ink('M-14-20L-2-14-3-8C-10-7-14-12-14-20ZM14-20L2-14 3-8C10-7 14-12 14-20Z') + gap('M-8-14h3v3h-3zM5-14h3v3h-3z');

const X = [76, 158, 240, 322, 404];
const Y = [LOWER + 88, LOWER + 176, LOWER + 264];
const MAP = [0, 1, 2, 3, 4, 5].map((i) => [16 + (i % 3) * 152, 52 + Math.floor(i / 3) * 122]);

function art() {
    const segments = {};
    for (let r = 0; r < HIGH; r++) {
        for (let c = 0; c < WIDE; c++) {
            const [x, y, id] = [X[c], Y[r], cell(c, r)];
            segments[`hog-${id}`] = at(x, y, hog);
            segments[`fox-${id}`] = at(x, y, fox);
            if (BUSHES.includes(id)) segments[`bush-${id}`] = at(x, y, bush);
            if (!CORNERS.includes(id)) continue;
            segments[`leaves-${id}`] = at(x, y + 6, leaves);
            segments[`hoglet-${id}`] = at(x, y, hoglet);
            segments[`conker-${id}`] = at(x, y, conker);
            segments[`nest-${id}`] = at(x, y + 4, nest);
        }
    }
    MAP.forEach(([x, y], i) => {
        segments[`map-hog-${i}`] = scaled(x + 40, y + 60, 0.9, hog);
        segments[`map-hoglet-${i}`] = scaled(x + 104, y + 52, 1.1, hoglet);
        segments[`map-nest-${i}`] = scaled(x + 98, y + 98, 0.9, nest);
    });
    const upright = (x, y) => scaled(x, y, 0.62, bush);
    segments['hedge-left'] = upright(18, Y[1] + 4) + upright(18, Y[1] - 24);
    segments['hedge-right'] = upright(462, Y[1] + 4) + upright(462, Y[1] - 24);
    segments['hedge-up'] = upright(218, LOWER + 32) + upright(262, LOWER + 32);
    segments['hedge-down'] = upright(218, LOWER + 298) + upright(262, LOWER + 298);
    segments['eyes-left'] = scaled(20, Y[1] - 6, 0.9, eyes);
    segments['eyes-right'] = scaled(460, Y[1] - 6, 0.9, eyes);
    segments['eyes-up'] = scaled(240, LOWER + 32, 0.9, eyes);
    segments['eyes-down'] = scaled(240, LOWER + 298, 0.9, eyes);
    for (let i = 0; i < HOGLETS; i++) segments[`found-${i}`] = scaled(166 + i * 42, 36, 0.9, hoglet);
    segments.held = scaled(306, 36, 0.8, conker);

    const [grass, dark, earth] = ['#dfe3bf', '#a9bd86', '#c9a877'];
    const print = `
        <rect width="480" height="612" fill="${grass}"/>
        <rect y="44" width="480" height="256" fill="#d3c296"/>
        ${MAP.map(([x, y], i) => path(`M${x} ${y}h144v112h-144z`, '#ebe2c2', '#a98a58', 3)
            + (i % 3 < 2 ? path(`M${x + 142} ${y + 44}h12v24h-12z`, '#ebe2c2') : '') + (i < 3 ? path(`M${x + 60} ${y + 110}h24v14h-24z`, '#ebe2c2') : '')).join('')}
        ${path(`M0 312H480V346H0ZM0 ${LOWER + 272}H480V612H0ZM0 312H34V612H0ZM446 312H480V612H446Z`, dark)}
        ${path(`M0 ${Y[1] - 44}H480V${Y[1] + 10}H0ZM196 312H284V612H196Z`, earth)}
        ${path(`M44 ${LOWER + 40}H436V${LOWER + 268}H44Z`, grass)}
        ${ellipse(240, LOWER + 156, 150, 74, '#e9e3c0')}`;
    return { print, segments, score: [26, 7], misses: [366, 7] };
}

export default {
    id: 'home-by-dark',
    name: 'Home by Dark',
    tagline: 'A hedgehog, three lost hoglets, six clearings and a fox.',
    screens: 2,
    pad: 'arrows',
    plate: '#4f7042',
    missMark: `<g transform="translate(14 27) scale(0.58)">${hog}</g>`,
    how: [
        'The top screen is a map of the wood, and the bottom one the clearing you are in. Walk off through a gap in the edge to reach the next clearing.',
        'Find the three hoglets, for 2 each, then bring them all to the nest for 6. A new wood grows round you.',
        'Eyes at the edge mean a fox is coming. It follows you until you leave the clearing or hide in the leaves. If it catches you, it’s a miss.',
        'The conker scores 2, and frightens the fox away once, for 3 more. Three misses end the game.',
    ],
    games: { a: 'The map shows the hoglets', b: 'The map doesn’t, and the fox comes sooner' },
    still: ['map-hog-4', 'map-hoglet-0', 'map-hoglet-2', 'map-nest-3', 'found-0', 'hog-1-1', 'fox-3-1', 'leaves-0-0', 'hoglet-4-2', 'bush-3-0', 'bush-1-2', 'hedge-down'],
    create: (options) => new HomeByDark(options),
    art,
};
