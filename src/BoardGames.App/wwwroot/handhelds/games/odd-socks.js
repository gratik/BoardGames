import { Game, wayThrough } from '../rules.js';
import { ink, gap, ellipse, line, path, LOWER } from '../lcd.js';

// Four washing lines on pulleys, one above the other, that carry the washing left or right. A gecko rides on it,
// finds the two odd socks and takes them up to the balcony before the rain comes.
const LINES = 4;
const BALCONY = LINES + 1;
const PLACES = 6;
const ROUND = 9;
const CLOUDS = 6;
const CLOUD = 9;
const BOTH = 3;
const MOVES = [null, 'up', 'left', 'right', 'down'];
const mod = (n, m) => ((n % m) + m) % m;

class OddSocks extends Game {
    constructor(options) {
        super(options);
        this.t = 0;
        this.climbs = 0;
        this.hang();
    }

    beatMs() { return this.pace(680, 330); }

    /** Fresh washing, with a way up by way of both socks. */
    hang() {
        const bare = Math.min(4, 2 + Math.floor(this.climbs / 4) + (this.mode === 'b' ? 1 : 0));
        do {
            this.lines = Array.from({ length: LINES }, (_, i) => {
                const clothes = Array(ROUND).fill(true);
                for (let n = 0; n < bare;) {
                    const k = Math.floor(this.rng() * ROUND);
                    if (clothes[k]) { clothes[k] = false; n++; }
                }
                return { way: i % 2 ? -1 : 1, every: this.rng() < 0.5 ? 2 : 1, clothes };
            });
            const [first, second] = this.rng() < 0.5 ? [1, 3] : [2, 4];
            this.socks = [first, second].map((l) => ({ line: l, k: this.pick([...Array(ROUND).keys()].filter((k) => this.lines[l - 1].clothes[k])) }));
            this.restart();
        } while (!wayThrough({ line: 0, place: 2, t: this.t, got: 0 }, this.route(26)));
    }

    /** Down to the ground again. Any socks go back on the line. */
    restart() {
        this.line = 0;
        this.place = 2;
        this.got = 0;
        this.best = 0;
        this.left = CLOUDS * CLOUD;
        this.home = 0;
    }

    /** Which piece of washing is at a place on a line; the pulleys pull every beat, or every second one. */
    piece(l, place, t = this.t) {
        const { way, every } = this.lines[l - 1];
        return mod(place - way * Math.floor(t / every), ROUND);
    }

    holds(l, place, t) { return l === 0 || l === BALCONY || this.lines[l - 1].clothes[this.piece(l, place, t)]; }

    /** How far the washing under the gecko moves in the beat after a time. */
    carry(l, t) {
        if (l === 0 || l === BALCONY) return 0;
        const { way, every } = this.lines[l - 1];
        return (t + 1) % every === 0 ? way : 0;
    }

    to(l, place, move, got) {
        if (move === 'left') return place > 0 ? [l, place - 1] : null;
        if (move === 'right') return place < PLACES - 1 ? [l, place + 1] : null;
        if (move === 'down') return l > 0 ? [l - 1, place] : null;
        if (move === 'up') return l < LINES || got === BOTH ? [l + 1, place] : null;
        return [l, place];
    }

    grab(l, place, t, got) {
        return this.socks.reduce((has, s, i) => (s.line === l && s.k === this.piece(l, place, t) ? has | (1 << i) : has), got);
    }

    route(limit = 40) {
        const round = ROUND * 2;
        return {
            moves: MOVES,
            step: ({ line: l, place, t, got }, move) => {
                const to = this.to(l, place, move, got);
                if (!to || !this.holds(...to, t)) return null;
                const has = to[0] > 0 && to[0] < BALCONY ? this.grab(...to, t, got) : got;
                const next = to[1] + this.carry(to[0], t);
                return next < 0 || next >= PLACES ? null : { line: to[0], place: next, t: (t + 1) % round, got: has };
            },
            done: ({ line: l }) => l === BALCONY,
            limit,
        };
    }

    beat() {
        const next = this.place + this.carry(this.line, this.t);
        this.t = (this.t + 1) % (ROUND * 2);
        this.sounds.push('tick');
        if (next < 0 || next >= PLACES) { this.miss(['fallen']); return; }
        this.place = next;
        if (--this.left <= 0) this.miss(['rain']);
    }

    passing(ms) {
        if (this.line !== BALCONY) return;
        this.home -= ms;
        if (this.home > 0) return;
        this.climbs++;
        this.hang();
    }

    button(b) {
        if (this.line === BALCONY) return;
        const to = this.to(this.line, this.place, b, this.got);
        if (!to) return;
        [this.line, this.place] = to;
        if (this.line === BALCONY) {
            this.home = 600;
            this.left = Math.max(this.left, 3);
            this.point(5, 'home');
            return;
        }
        if (!this.holds(this.line, this.place)) { this.miss(['fallen']); return; }
        const got = this.line > 0 ? this.grab(this.line, this.place, this.t, this.got) : this.got;
        const socks = got === this.got ? 0 : 2;
        const higher = this.line > this.best ? 1 : 0;
        this.best = Math.max(this.best, this.line);
        this.got = got;
        if (socks + higher) this.point(socks + higher);
    }

    lit() {
        const places = Array.from({ length: PLACES }, (_, p) => p);
        const washing = this.lines.flatMap((_, i) => places.filter((p) => this.holds(i + 1, p)).map((p) => `washing-${i + 1}-${p}`));
        const socks = this.socks.flatMap((s, i) => (this.got & (1 << i) ? [`held-${i}`] : places.filter((p) => this.piece(s.line, p) === s.k).map((p) => `sock-${s.line}-${p}`)));
        const clouds = Array.from({ length: CLOUDS - Math.ceil(this.left / CLOUD) + 1 }, (_, i) => `cloud-${i}`);
        const gecko = this.missed.includes('fallen') ? [] : [`gecko-${this.line}-${this.place}`];
        return [...washing, ...socks, ...clouds, ...gecko, ...(this.got === BOTH ? ['way-up'] : [])];
    }

    advise() {
        if (this.line === BALCONY) return null;
        const now = `${this.t} ${this.line} ${this.place} ${this.got} ${this.climbs} ${this.misses}`;
        if (this.thought?.now !== now) this.thought = { now, move: wayThrough({ line: this.line, place: this.place, t: this.t, got: this.got }, this.route()) };
        return this.thought.move ?? null;
    }
}

const at = (x, y, body) => `<g transform="translate(${x} ${y})">${body}</g>`;
/** The gecko, sitting up on 0 with its tail curled round. */
const gecko = '<path class="stroke" stroke-width="5" d="M-8-5C-24 2-32-10-22-18-16-22-12-14-18-12"/>'
    + ink('M-12 0C-14-14-6-22 0-26-6-34 0-44 11-43 24-42 28-34 25-30 20-25 14-26 12-22 13-14 12-6 14 0Z') + gap('M9-39a4 4 0 1 0 8 0 4 4 0 1 0-8 0ZM15-32H24V-30H15Z') + ink('M12-40h3v3h-3z')
    + line([[8, -16], [18, -14], [20, -20]], 4) + ink('M-14-4H2V0H-16ZM8-4H20V0H8Z') + gap('M-4-16h4v4h-4zM-7-9h4v4h-4zM1-10h4v4h-4z');
const clothes = [
    ink('M-14 0H-6C-4 5 4 5 6 0H14L28 10 21 19 14 14V36H-14V14L-21 19-28 10Z') + gap('M-10 18H10V21H-10ZM-10 26H10V29H-10Z'), // jersey
    ink('M-15 0H15L18 38H5L0 14-5 38H-18Z') + gap('M-12 4H12V7H-12Z'), // trousers
    ink('M-28 0H28V34L21 38 14 34 7 38 0 34-7 38-14 34-21 38-28 34Z') + gap('M-18 10h6v6h-6zM-3 18h6v6h-6zM12 10h6v6h-6z'), // blanket
    ink('M-9 0H-4L0 6 4 0H9L8 14 22 38H-22L-8 14Z') + gap('M-14 30H14L15 33H-15Z'), // dress
];
const sock = ink('M-6-40H8V-18L20-10C24-4 18 0 12-1L-4-9C-7-11-6-14-6-18Z') + gap('M-4-35H6V-32H-4ZM-4-28H6V-25H-4Z');
const cloud = ink('M-16 8C-26 8-25-3-16-3-15-13-1-14 3-6 12-10 20-3 17 1 24 3 22 8 16 8Z');

const X = Array.from({ length: PLACES }, (_, p) => 66 + p * 70);
const Y = [LOWER + 262, LOWER + 164, LOWER + 72, 256, 166, 98];

function art() {
    const segments = {};
    for (let l = 0; l <= BALCONY; l++) {
        for (let p = 0; p < PLACES; p++) {
            segments[`gecko-${l}-${p}`] = at(X[p], Y[l] - 1, l === BALCONY ? `<g transform="scale(0.8)">${gecko}</g>` : gecko);
            if (l === 0 || l === BALCONY) continue;
            segments[`washing-${l}-${p}`] = at(X[p], Y[l] + 3, clothes[l - 1]);
            segments[`sock-${l}-${p}`] = at(X[p], Y[l] - 2, sock);
        }
    }
    for (let i = 0; i < CLOUDS; i++) segments[`cloud-${i}`] = at(142 + i * 40, 24, cloud);
    [0, 1].forEach((i) => { segments[`held-${i}`] = at(26 + i * 30, LOWER + 298, `<g transform="scale(0.72)">${sock}</g>`); });
    segments['way-up'] = at(456, 122, ink('M0-20L14-4H6V14H-6V-4H-14Z'));
    segments.fallen = at(400, LOWER + 246, `<g transform="rotate(180)">${gecko}</g>`) + line([[362, LOWER + 232], [350, LOWER + 222]], 4) + line([[436, LOWER + 232], [448, LOWER + 222]], 4);
    segments.rain = [40, 110, 180, 250, 320, 390, 446].map((x, i) => line([[x + 6, LOWER + 6 + (i % 2) * 8], [x, LOWER + 22 + (i % 2) * 8]], 4)).join('');

    const g = LOWER;
    const brick = '#c98d6b';
    const pulley = (x, y) => ellipse(x, y, 9, 9, '#7d8c94') + ellipse(x, y, 4, 4, '#dfe7e6');
    const print = `
        <rect width="480" height="612" fill="#dcebee"/>
        ${path('M0 0H22V612H0ZM458 0H480V612H458Z', brick)}
        ${path('M22 98H458V106H22Z', '#7a5a4a')}${[...Array(15).keys()].map((i) => path(`M${40 + i * 28} 98V74`, 'none', '#7a5a4a', 3)).join('')}${path('M22 72H458', 'none', '#7a5a4a', 4)}
        ${Y.slice(1, 5).map((y) => path(`M22 ${y}H458`, 'none', '#7d8c94', 3) + pulley(22, y) + pulley(458, y)).join('')}
        ${path(`M0 ${g + 262}H480V${g + 300}H0Z`, '#9db98a')}${path(`M0 ${g + 262}H480V${g + 267}H0Z`, '#7e9c6c')}
        ${path(`M352 ${g + 246}H448L438 ${g + 284}H362Z`, '#d3a45c')}${path(`M356 ${g + 258}H444M360 ${g + 270}H440`, 'none', '#a87b3e', 3)}
        ${path(`M8 ${g + 268}H76V${g + 298}H8Z`, '#dcebee')}`;
    return { print, segments, score: [26, 6], misses: [382, 7] };
}

export default {
    id: 'odd-socks',
    name: 'Odd Socks',
    tagline: 'A gecko, four moving washing lines, and rain on the way.',
    screens: 2,
    pad: 'arrows',
    plate: '#2f7f86',
    missMark: `<g transform="translate(12 27) scale(0.6)">${gecko}</g>`,
    how: [
        'Hop from washing to washing, up, down or along. The lines keep moving and carry you with them.',
        'Find both odd socks, for 2 each. Every line you reach for the first time scores 1.',
        'With both socks an arrow lights at the top. Hop up from the highest line to the balcony for 5, and fresh washing goes out.',
        'Hop where nothing hangs, or ride off the end, and it’s a miss. So is being out when the last cloud arrives. The socks go back on the lines after a miss, and three misses end the game.',
    ],
    games: { a: 'Plenty of washing', b: 'Quicker, with more gaps' },
    still: ['gecko-1-1', 'sock-2-4', 'sock-4-1', 'cloud-0', 'cloud-1',
        ...[1, 2, 3, 4].flatMap((l) => [0, 1, 2, 3, 4, 5].filter((p) => p !== [4, 2, 3, 5][l - 1]).map((p) => `washing-${l}-${p}`))],
    create: (options) => new OddSocks(options),
    art,
};
