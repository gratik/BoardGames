import { Game, keepsClear, wayThrough } from '../rules.js';
import { ink, gap, ellipse, line, path, LOWER } from '../lcd.js';

// A bell tower. The four ropes go up and down as the bells ring. A dormouse takes a mitten from the basket on the
// ground, rides a rope up to the loft and puts the mitten on a bell, and that bell's rope stops for good. The verger's
// broom sweeps the ground and an owl walks the loft; someone hanging on a rope is out of their way.
const PLACES = 5;
const BELLS = [1, 2, 3, 4];
const ALL = 0b11110;
const [GROUND, LOFT] = [0, 1];
/** Where a rope's end is, beat by beat. */
const RING = ['low', 'low', 'mid', 'high', 'high', 'mid'];
const DOORWAY = 2;
const MOVES = [null, 'up', 'down', 'left', 'right'];

/** Where the broom or the owl is at a time: -1 or 5 at the door, null when gone. */
function crossing(s, t) {
    const steps = Math.max(0, t - s.from);
    if (steps > PLACES) return null;
    return s.way > 0 ? steps - 1 : PLACES - steps;
}

class HushTheBells extends Game {
    constructor(options) {
        super(options);
        this.phases = BELLS.map(() => Math.floor(this.rng() * RING.length));
        this.hushed = 0;
        this.restart();
    }

    /** Back to the basket. Bells with a mitten on keep it. */
    restart() {
        this.floor = GROUND;
        this.place = 1;
        this.hangs = false;
        this.mitten = false;
        this.sweepers = [];
        this.rest = 3;
    }

    beatMs() { return this.pace(620, 300); }

    get here() {
        const { floor, place, hangs, mitten, hushed } = this;
        return { floor, place, hangs, mitten, hushed, t: this.beats };
    }

    set here({ floor, place, hangs, mitten, hushed }) { Object.assign(this, { floor, place, hangs, mitten, hushed }); }

    rope(place, t, hushed) {
        return hushed & (1 << place) ? 'low' : RING[(t + this.phases[place - 1]) % RING.length];
    }

    /** Where a button leads, or null if it does nothing. No beat passes. */
    to(s, move) {
        const rope = s.place > 0 ? this.rope(s.place, s.t, s.hushed) : null;
        const ringing = s.place > 0 && !(s.hushed & (1 << s.place));
        if (move === null) return s;
        if (s.hangs) {
            if (move === 'down' && rope === 'low') return { ...s, floor: GROUND, hangs: false };
            if (move === 'up' && rope === 'high') return this.land({ ...s, floor: LOFT, hangs: false });
            return null;
        }
        if (move === 'up') return s.floor === GROUND && ringing && rope === 'low' ? { ...s, hangs: true } : null;
        if (move === 'down') return s.floor === LOFT && ringing && rope === 'high' ? { ...s, hangs: true } : null;
        const place = s.place + (move === 'left' ? -1 : 1);
        return place < 0 || place >= PLACES ? null : this.land({ ...s, place });
    }

    /** What happens on arriving: a mitten from the basket, or a mitten onto a bell. */
    land(s) {
        if (s.floor === GROUND) return s.place === 0 ? { ...s, mitten: true } : s;
        if (!s.mitten || s.place === 0 || s.hushed & (1 << s.place)) return s;
        const hushed = s.hushed | (1 << s.place);
        return { ...s, mitten: false, hushed: hushed === ALL ? 0 : hushed };
    }

    caught(s, sweepers = this.sweepers) {
        return !s.hangs && sweepers.some((w) => w.floor === s.floor && crossing(w, s.t) === s.place);
    }

    /** One move and then a beat, for looking ahead. */
    step(s, move, sweepers) {
        const to = this.to(s, move);
        if (!to || this.caught(to, sweepers)) return null;
        const next = { ...to, t: to.t + 1 };
        return this.caught(next, sweepers) ? null : next;
    }

    safety(sweepers) {
        return keepsClear({
            moves: MOVES,
            step: (s, move) => this.step(s, move, sweepers),
            end: Math.max(this.beats, ...sweepers.map((w) => w.from + PLACES + 1)),
        });
    }

    beat() {
        this.sweepers = this.sweepers.filter((w) => crossing(w, this.beats) !== null);
        this.sounds.push('tick');
        if (this.look()) return;
        if (--this.rest <= 0 && this.sweepers.length < this.crowd(1, 2)) this.arrive();
    }

    /** The broom or the owl, more often where the dormouse is, and only if there is a way to keep clear. */
    arrive() {
        const near = this.hangs ? this.pick([GROUND, LOFT]) : this.floor;
        const way = this.rng() < 0.5 ? 1 : -1;
        for (const floor of this.rng() < 0.7 ? [near, 1 - near] : [1 - near, near]) {
            if (this.sweepers.some((w) => w.floor === floor)) continue;
            for (const w of [way, -way]) {
                const coming = [...this.sweepers, { floor, way: w, from: this.beats + DOORWAY }];
                if (!this.safety(coming)(this.here)) continue;
                this.sweepers = coming;
                this.rest = 2 + Math.floor(this.rng() * (this.mode === 'b' ? 3 : 6));
                return;
            }
        }
    }

    look() {
        if (!this.caught(this.here)) return false;
        this.miss([`mouse-${this.floor}-${this.place}`, `sweep-${this.floor}-${this.place}`]);
        return true;
    }

    button(b) {
        const from = this.here;
        const to = this.to(from, b);
        if (!to) return;
        this.here = to;
        if (this.look()) return;
        if (to.mitten && !from.mitten) this.point();
        if (from.mitten && !to.mitten) {
            const last = to.hushed === 0;
            this.point(last ? 8 : 3, last ? 'home' : 'point');
        }
    }

    lit() {
        const { floor, place, hangs, mitten, hushed } = this;
        const blink = this.sinceBeat < this.beatMs() / 2;
        const ropes = BELLS.flatMap((k) => {
            if (hushed & (1 << k)) return [`mitten-${k}`, `bell-${k}`];
            const rope = this.rope(k, this.beats, hushed);
            return [`rope-${rope}-${k}`, rope === 'high' ? `ding-${k}` : `bell-${k}`];
        });
        const sweepers = this.sweepers.flatMap((w) => {
            const x = crossing(w, this.beats);
            if (x === null) return [];
            return x < 0 || x >= PLACES ? (blink ? [`door-${w.floor}-${w.way > 0 ? 'l' : 'r'}`] : []) : [`sweep-${w.floor}-${x}`];
        });
        const mouse = hangs ? `hang-${this.rope(place, this.beats, hushed)}-${place}` : `mouse-${floor}-${place}`;
        return [...ropes, ...sweepers, mouse, ...(mitten ? ['carried'] : [])];
    }

    advise() {
        const now = JSON.stringify([this.here, this.sweepers.length, this.misses]);
        if (this.thought?.now !== now) this.thought = { now, move: this.think() };
        return this.thought.move ?? null;
    }

    think() {
        const safe = this.safety(this.sweepers);
        const wants = !this.mitten;
        return wayThrough(this.here, {
            moves: MOVES,
            step: (s, move) => {
                const to = this.step(s, move, this.sweepers);
                return to && safe(to) ? to : null;
            },
            done: (s) => s.mitten === wants,
            limit: 40,
        });
    }
}

const at = (x, y, body) => `<g transform="translate(${x} ${y})">${body}</g>`;
/** The dormouse on its hind legs, feet on 0. */
const mouse = '<path class="stroke" stroke-width="7" d="M-8-6C-24-4-30-16-24-28"/>'
    + ink('M-12 0C-16-14-10-26-2-30-12-32-14-44-4-46-2-50 6-50 8-45 18-44 24-36 26-32 24-28 18-26 13-26 16-16 14-6 12 0Z')
    + gap('M8-38h4v4h-4zM-6-42a4 4 0 1 0 8 0 4 4 0 1 0-8 0ZM2-20C8-18 9-8 6-3H-2C2-8 3-14 2-20Z') + ink('M23-34a3 3 0 1 0 6 0 3 3 0 1 0-6 0Z');
/** The dormouse holding on to something at 0 above its head. */
const hanging = '<path class="stroke" stroke-width="7" d="M-4 50C-20 54-26 66-18 74"/>' + line([[-6, 26], [-3, 2]], 5) + line([[8, 26], [4, 2]], 5)
    + ink('M-10 54C-14 40-8 32-4 30-14 26-14 16-6 14-2 10 6 12 8 16 18 16 24 22 25 27 22 32 16 33 12 33 16 42 12 50 10 54L8 62H2L0 55-4 62H-10Z') + gap('M8 21h4v4h-4zM-6 18a4 3.500 0 1 0 8 0 4 3.500 0 1 0-8 0Z');
const broom = line([[10, -54], [-4, -18]], 4) + ink('M-16-20L6-14 10 0H-26Z') + gap('M-14-10L-18-1H-15L-11-10ZM-6-9L-8-1H-5L-3-8ZM2-8V-1H5V-7Z') + ink('M14-6a4 4 0 1 0 8 0 4 4 0 1 0-8 0ZM24-14a3 3 0 1 0 6 0 3 3 0 1 0-6 0Z');
const owl = ink('M-16-6C-22-22-20-40-17-50L-8-44H8L17-50C20-40 22-22 16-6 10-1-10-1-16-6Z') + gap('M-13-34a6 6 0 1 0 12 0 6 6 0 1 0-12 0ZM1-34a6 6 0 1 0 12 0 6 6 0 1 0-12 0ZM-8-18L-4-14 0-18 4-14 8-18V-15L4-11 0-15-4-11-8-15Z')
    + ink('M-10-36h5v5h-5zM5-36h5v5h-5zM-3-29H3L0-23ZM-10-4H-3V0H-10ZM3-4H10V0H3Z');
const bell = ink('M-5-46H5V-40C16-38 18-24 19-14L24-6H-24L-19-14C-18-24-16-38-5-40Z') + gap('M-12-14H12V-11H-12Z') + ink('M-5-4H5A5 5 0 0 1-5-4Z');
const mitten = ink('M-12 20V6H10V20ZM-12 3C-16-14-10-24 0-24 9-24 11-16 10-8 16-14 22-8 18-2L10 3Z') + gap('M-9 9H7V12H-9ZM-6-8L-1-13 4-8-1-3Z');
const eyes = ink('M-9-26a6 7 0 1 0 12 0 6 7 0 1 0-12 0ZM6-26a6 7 0 1 0 12 0 6 7 0 1 0-12 0Z') + gap('M-5-27h4v4h-4zM10-27h4v4h-4z');

const X = [62, 151, 240, 329, 418];
const Y = [LOWER + 262, 252];
const END = { low: LOWER + 178, mid: LOWER + 60, high: 168 };

function art() {
    const segments = {};
    X.forEach((x, p) => {
        for (const floor of [GROUND, LOFT]) {
            segments[`mouse-${floor}-${p}`] = at(x, Y[floor] - 1, mouse);
            segments[`sweep-${floor}-${p}`] = at(x, Y[floor] - 1, floor === GROUND ? broom : owl);
        }
        if (p === 0) return;
        const swung = `<g transform="translate(${x} 112) rotate(24 0 -46)">${bell}</g>`;
        segments[`bell-${p}`] = at(x, 112, bell);
        segments[`ding-${p}`] = swung + line([[x + 24, 84], [x + 33, 80]], 4) + line([[x + 24, 100], [x + 34, 102]], 4);
        segments[`mitten-${p}`] = at(x, 148, mitten);
        for (const [name, y] of Object.entries(END)) {
            // The end of the rope, with its woolly grip.
            segments[`rope-${name}-${p}`] = at(x + 24, y, ink('M-2-26H2V-10H-2ZM-5-10H5V16H-5Z') + gap('M-5-4H5V-1H-5ZM-5 5H5V8H-5Z'));
            segments[`hang-${name}-${p}`] = at(x + 14, y + 2, `<g transform="scale(0.86)">${hanging}</g>`);
        }
    });
    for (const floor of [GROUND, LOFT]) {
        segments[`door-${floor}-l`] = at(12, Y[floor], `<g transform="scale(0.8)">${eyes}</g>`);
        segments[`door-${floor}-r`] = at(462, Y[floor], `<g transform="scale(0.8)">${eyes}</g>`);
    }
    segments.carried = at(240, 30, `<g transform="scale(0.62)">${mitten}</g>`);

    const g = LOWER;
    const [stone, wood] = ['#b9aeb4', '#7d5a48'];
    const print = `
        <rect width="480" height="612" fill="#e6e0e6"/>
        ${path('M0 56H480V66H0Z', wood)}${path('M0 252H480V262H0Z', wood)}
        ${path(`M0 262H480V300H0Z`, '#cfc5cc')}
        ${[60, 116, 172, 228].map((y, i) => path(`M${i % 2 ? 40 : 200} ${g + y - 30}h60v18h-60zM${i % 2 ? 300 : 380} ${g + y - 48}h60v18h-60z`, '#d6cdd4')).join('')}
        ${path('M0 252V196C0 188 24 188 24 196V252ZM456 252V196C456 188 480 188 480 196V252Z', '#6d6474')}
        ${path(`M0 ${g + 262}V${g + 206}C0 ${g + 198} 24 ${g + 198} 24 ${g + 206}V${g + 262}ZM456 ${g + 262}V${g + 206}C456 ${g + 198} 480 ${g + 198} 480 ${g + 206}V${g + 262}Z`, '#6d6474')}
        ${X.slice(1).map((x) => path(`M${x + 24} 66V252M${x + 24} 262V${g + 190}`, 'none', '#d7bd8c', 3)).join('')}
        ${path(`M0 ${g + 262}H480V${g + 300}H0Z`, stone)}${path(`M0 ${g + 262}H480V${g + 267}H0Z`, '#8f828c')}
        ${path(`M34 ${g + 270}H92L86 ${g + 296}H40Z`, '#c98a4b')}${path(`M42 ${g + 270}C44 ${g + 258} 56 ${g + 260} 58 ${g + 270}ZM62 ${g + 270}C64 ${g + 256} 80 ${g + 258} 82 ${g + 270}Z`, '#b4505e')}`;
    return { print, segments, score: [26, 12], misses: [366, 12] };
}

export default {
    id: 'hush-the-bells',
    name: 'Hush the Bells',
    tagline: 'A sleepy dormouse, four loud bells and a basket of mittens.',
    screens: 2,
    pad: 'arrows',
    plate: '#5b5480',
    missMark: `<g transform="translate(12 27) scale(0.56)">${mouse}</g>`,
    how: [
        'Fetch a mitten from the basket at the bottom left, for 1. The one you are carrying shows at the top.',
        'Press up under a rope when its end is low to catch hold. When it has pulled you to the top, press up again to step off into the loft.',
        'Walk to a ringing bell and the mitten goes on, for 3. That rope stops, so choose which to do first. To go down, press down by a rope whose end is high.',
        'With all four quiet you score 5 more, and they shake the mittens off. Eyes at a door mean the broom or the owl is coming: hang on a rope or change floors. Being swept up is a miss. Three misses end the game.',
    ],
    games: { a: 'Time to breathe', b: 'A busier broom and owl' },
    still: ['hang-mid-2', 'rope-mid-2', 'bell-2', 'bell-1', 'mitten-1', 'ding-3', 'rope-high-3', 'bell-4', 'rope-low-4', 'sweep-0-3', 'sweep-1-0', 'carried'],
    create: (options) => new HushTheBells(options),
    art,
};
