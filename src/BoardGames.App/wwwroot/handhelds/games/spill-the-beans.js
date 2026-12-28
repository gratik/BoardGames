import { Game } from '../rules.js';
import { ink, gap, path, ellipse, limb } from '../lcd.js';

// Columns run from the left handles through the up and down shafts to the right handles.
// Floor zero is the landing under the down lift. Platforms are two floors apart.
const platform = (phase, floor) => Math.floor(phase / 3) === floor % 2;
const handle = (x, y) => x === 0 ? 2 - y : x === 3 ? 4 - y : -1;

function walk(x, y, phase, key) {
    const to = x + (key === 'left' ? -1 : 1);
    if (to < 0 || to > 3 || (!y && (to === 0 || to === 3))) return x;
    if ((to === 1 || to === 2 && y) && !platform(phase, y)) return -1;
    return to;
}

function ride(x, y, phase) {
    if (phase % 3 !== 2) return y;
    return x === 1 ? y + 1 : x === 2 && y ? y - 1 : y;
}

// A route ends with a pull at each requested handle. Include the ride after each
// press, so even the last step off a rising lift has to be in time.
const routes = new Map();
function route(x, y, phase, jobs) {
    const key = [x, y, phase, ...jobs].join();
    if (routes.has(key)) return routes.get(key);
    const queue = [{ x, y, phase, job: 0, steps: [] }];
    const seen = new Set();
    for (const s of queue) {
        const id = ((s.job * 6 + s.phase) * 3 + s.y) * 4 + s.x;
        if (seen.has(id)) continue;
        seen.add(id);
        if (handle(s.x, s.y) === jobs[s.job]) {
            const steps = [...s.steps, 'pull'];
            if (s.job + 1 === jobs.length) {
                routes.set(key, steps);
                return steps;
            }
            queue.push({ ...s, job: s.job + 1, phase: (s.phase + 1) % 6, steps });
            continue;
        }
        for (const move of ['left', 'right', null]) {
            const col = move ? walk(s.x, s.y, s.phase, move) : s.x;
            if (col < 0 || (move && col === s.x)) continue;
            const floor = ride(col, s.y, s.phase);
            if (floor <= 2) queue.push({ x: col, y: floor, phase: (s.phase + 1) % 6,
                job: s.job, steps: [...s.steps, move] });
        }
    }
    throw new Error('No route to the handle');
}

class Roastery extends Game {
    constructor(options) {
        super(options);
        this.bins = [1, 0, 1, 0];
        this.phase = 0;
        this.x = 0;
        this.y = 2;
        this.pair = [];
        this.launch();
    }

    beatMs() { return this.pace(360, this.mode === 'a' ? 205 : 180); }

    toHandle(i) { return route(this.x, this.y, this.phase, [i])[0]; }

    plan() {
        const top = this.side * 2;
        return route(this.x, this.y, this.phase, this.bins[top + 1] === 3 ? [top + 1, top] : [top]);
    }

    launch() {
        if (!this.pair.length) this.pair = this.pick([[0, 1], [1, 0]]);
        this.side = this.pair.pop();
        // Only one scoop travels at a time. Slow the belt if the
        // route needs more time. Keep a spare beat for the first reaction.
        this.duration = Math.max(6, this.bins[2 * this.side] === 3 ? this.plan().length + 1 : 0);
        this.left = this.duration;
        this.warn();
    }

    warn() {
        if (this.bins[this.side * 2] === 3) this.sounds.push('rattle');
    }

    restart() {
        if (this.x === 1 || this.x === 2) {
            this.x = 2;
            this.y = 0;
        }
        this.acted = false;
        this.grace = 0;
        this.pulled = 0;
        if (!this.left) this.launch();
        else if (this.bins[2 * this.side] === 3) this.grace = Math.max(0, this.plan().length + 1 - this.left);
    }

    spill(side) {
        this.miss(['awake-' + side, 'spill-' + side]);
    }

    beat() {
        this.acted = false;
        const floor = ride(this.x, this.y, this.phase);
        if (floor > 2) return this.miss(['flat']);
        this.y = floor;
        this.phase = (this.phase + 1) % 6;
        if (this.phase % 3 === 0) this.sounds.push('tick');
        if (this.grace) { this.grace--; if (this.beats % 4 === 0) this.warn(); return; }
        if (--this.left) {
            if (this.beats % 4 === 0) this.warn();
            return;
        }
        const top = 2 * this.side;
        if (this.bins[top] === 3) return this.spill(this.side);
        this.bins[top]++;
        this.launch();
    }

    passing(ms) { if (this.pulled) this.pulled = Math.max(0, this.pulled - ms); }

    button(key) {
        this.acted = true;
        if (key !== 'pull') {
            const to = walk(this.x, this.y, this.phase, key);
            if (to < 0) return this.miss(['fall-' + (this.x + (key === 'left' ? -1 : 1)) + '-' + this.y]);
            this.x = to;
            this.pulled = 0;
            return;
        }
        const i = handle(this.x, this.y);
        if (i < 0 || !this.bins[i]) return;
        this.bins[i]--;
        this.pulled = 180;
        if (this.y === 2) {
            if (this.bins[i + 1] === 3) return this.spill(i / 2);
            this.bins[i + 1]++;
            this.point();
        } else this.point(2, 'home');
    }

    advise() {
        if (this.acted || this.hold || this.over) return null;
        if (this.bins[2 * this.side] === 3) return this.plan()[0];
        const here = handle(this.x, this.y);
        const ready = i => this.bins[i] && (i % 2 || this.bins[i + 1] < 3);
        if (ready(here)) return 'pull';
        const choices = [0, 1, 2, 3].filter(ready);
        // Finish a trip even if the belt changes sides.
        if (!choices.includes(this.goal)) {
            this.goal = choices.sort((a, b) => this.bins[b] - this.bins[a])[0] ?? this.side * 2;
        }
        return this.toHandle(this.goal);
    }

    lit() {
        const ids = [];
        for (let y = 0; y <= 2; y++) if (platform(this.phase, y)) ids.push('lift-' + y);
        if (!this.missed.length || this.missed[0].startsWith('awake')) {
            ids.push(this.pulled ? 'pull-' + handle(this.x, this.y) : 'mole-' + this.x + '-' + this.y);
        }
        for (const side of [0, 1]) {
            if (!this.missed.includes('awake-' + side)) ids.push('nap-' + side);
        }
        if (this.left) ids.push('belt-' + this.side + '-' + Math.floor(6 * (this.left - 1) / this.duration));
        this.bins.forEach((count, i) => {
            for (let j = 0; j < count; j++) ids.push('beans-' + i + '-' + j);
            if (this.left && count === 3 && i === 2 * this.side && this.beats % 2) ids.push('alarm-' + this.side);
        });
        return ids;
    }
}

export default {
    id: 'spill-the-beans',
    name: 'Spill the Beans',
    tagline: 'A mole runs the roastery. Can you fill the sacks without waking the walruses?',
    like: { name: "Mario's Cement Factory", year: 1983 },
    pad: 'pull',
    plate: '#8c4938',
    missMark: ink('M2 16C0 3 19-4 23 7C29 19 6 29 2 16Z') + gap('M5 17C17 17 8 7 20 5C12 11 21 17 5 17Z'),
    games: { a: 'Steady lifts', b: 'Faster lifts and belts' },
    how: [
        'Step onto a platform. The left lift goes up and the right one goes down. Wait safely at the bottom until a platform comes.',
        'Pull beside an upper hopper to drop one scoop into the hopper below for 1 point. Pull at a lower hopper to fill a sack for 2 points.',
        'Each hopper holds three scoops. A flashing rim and a rattle mean a full hopper has another scoop on the way.',
        'Beans on a walrus, a step into a gap or a ride into the roof is a miss. Three misses end the game.',
    ],
    still: ['nap-0', 'nap-1', 'lift-1', 'pull-0', 'beans-0-0', 'beans-1-0', 'beans-2-0', 'beans-2-1', 'beans-3-0', 'belt-1-2'],
    create: options => new Roastery(options),
    art,
};


const group = (transform, body) => '<g transform="' + transform + '">' + body + '</g>';
const at = (x, y, body) => group('translate(' + x + ' ' + y + ')', body);
const bean = ink('M-6 1C-6-6 6-7 6-1C6 6-6 7-6 1Z') + gap('M-4 2Q0 2-1 0Q-1-3 4-3Q1-2 1 0Q2 3-4 2Z');

function mole(pose) {
    const pull = pose === 'pull', falling = pose === 'fall', riding = pose === 'ride';
    // A turned-up nose, tiny spectacles and a knotted headscarf.
    const head = ink('M-15-39Q-15-56 1-56Q14-57 16-42L23-38Q32-44 30-35Q29-31 24-32Q9-19-9-28L-17-32L-13-33L-19-38Z')
        + gap('M-12-45Q-3-54 13-47L14-43Q0-49-12-41ZM0-38a6 6 0 1 0 12 0a6 6 0 1 0-12 0M9-28Q17-35 22-34Q16-28 9-28Z')
        + ink('M6-39a2.5 3 0 1 0 5 0a2.5 3 0 1 0-5 0M-11-46Q-24-59-23-44L-15-45Q-28-43-22-36Z');
    const body = ink('M-9-34Q-24-27-19-9Q-7 0 16-7Q22-19 10-30ZM-16-18Q-31-22-22-11L-17-14L-23-6L-13-10Z')
        + gap('M0-29L10-28L16-10Q5-6-9-10L-6-18L-17-19V-22L-4-21Z')
        + ink('M0-17H11Q7-7 0-17Z');
    const feet = falling || pull
        ? ink('M-14-13L-24-5Q-26 1-12-1L-5-10ZM5-9L12 0H25Q26-6 16-6L14-13Z')
        : ink('M-15-11L-16 0H-2Q0-5-8-6L-5-10ZM3-10L5 0H19Q21-5 12-6L13-12Z');
    const paw = ink('M-5 1Q-6-9 1-5L5-8L5-4L10-5L8-1L12 1Q1 9-5 1Z');
    const [x, y] = pull ? [27, -14] : falling ? [22, -49] : riding ? [18, -33] : [17, -21];
    const arms = limb([[-9,-24],[3,pull ? -9 : -15],[x,y]], 8) + at(x,y,paw)
        + (falling ? limb([[-11,-22],[-31,-24],[-28,-43]],8) + at(-28,-44,paw) : '');
    return feet + body + group(pull ? 'translate(-4 5) rotate(-9)' : riding ? 'rotate(-10)' : 'rotate(0)', head) + arms;
}

function walrus(awake) {
    const flipper = ink('M9 14Q-2 2-18 11L-24 19L-18 18L-19 22L-12 20L-12 24Q1 25 9 14Z')
        + gap('M-15 16L0 11L-10 16ZM-9 20L1 14L-4 19Z');
    const face = ink('M-22 3Q-25-28-5-30Q14-34 20-12Q31 3 16 12L14 27Q8 23 8 13H-6Q-8 25-14 28L-15 11Z')
        + gap('M-17 2Q-15-10 1-5Q19-11 20 3Q18 10 4 6L1 3Q-6 11-17 2ZM-13 9L-9 10L-13 21ZM11 10L15 9L13 20Z')
        + ink('M-5-5Q1-10 7-5Q1 4-5-5ZM-12-1h3v3h-3ZM-6 1h2v2h-2ZM10-2h3v3h-3ZM6 1h2v2h-2Z')
        + (awake ? gap('M-15-14a5 6 0 1 0 10 0a5 6 0 1 0-10 0M5-14a5 6 0 1 0 10 0a5 6 0 1 0-10 0')
            + ink('M-11-16h4v5h-4ZM7-16h4v5H7ZM-22-25L-30-37L-23-38ZM17-29L21-43L27-40Z')
            : gap('M-17-16Q-11-10-5-16Q-10-5-17-16ZM5-16Q11-10 16-16Q11-5 5-16Z'));
    return at(34,251, ink('M-28 20Q-30-10-8-14Q22-13 30 19Z')
        + group(awake ? 'translate(0 -7)' : 'rotate(15)', face)
        + group(awake ? 'translate(-8 -18) rotate(55)' : 'translate(-5 1)', flipper)
        + (awake ? '' : ink('M-26-40H-13L-20-31H-13V-28H-27L-20-37H-26ZM-16-56H0L-9-45H0V-41H-17L-8-52H-16Z')));
}

function art() {
    const segments = {};
    const copper = '#ae5c39', brass = '#ebaf57', teal = '#477e77', cream = '#fff2cf';
    let print = path('M0 0H480V300H0Z', '#f6e4be') + path('M0 281H480V300H0Z', '#bc916a')
        + path('M128 0H352V43H128Z', '#d5e6d9') + path('M128 45H352', 'none', teal, 5)
        + path('M200 68L211 54L222 68H215V77H207V68ZM258 63L269 77L280 63H273V54H265V63Z', copper)
        + path('M245 284H296V293H245Z', teal);
    for (const side of [0,1]) {
        const wrap = body => side ? group('translate(480 0) scale(-1 1)', body) : body;
        // Arched windows, coffee branches, a brass belt and a sack on a wooden trolley.
        print += wrap(path('M0 177V72Q19 38 40 72V177Z', '#a8cfc6', teal, 4)
            + path('M20 58V176M0 95H40M0 137H40', 'none', cream, 4)
            + path('M0 169Q23 149 15 110Q-3 103 1 81Q20 87 17 110L20 128Q22 105 37 104Q38 126 20 131Q22 162 2 176Z', teal)
            + ellipse(11,132,6,6,copper) + ellipse(8,145,5,5,copper)
            + path('M0 31H69Q82 36 69 42H0Z', teal)
            + [9,28,47,66].map(x => ellipse(x,36,3,3,cream)).join('')
            + path('M62 232Q88 227 110 232L104 242Q124 254 113 272H63Q53 257 69 242Z', brass,copper,3)
            + ellipse(86,233,22,4,copper) + path('M74 257Q83 240 98 250Q94 266 74 257Z',copper)
            + path('M6 272H125L119 282H10Z',teal)
            + [25,104].map(x => ellipse(x,286,10,10,'#80563f') + ellipse(x,286,4,4,brass)).join(''));
        segments['nap-' + side] = wrap(walrus(false));
        segments['awake-' + side] = wrap(walrus(true));
        segments['spill-' + side] = wrap(at(44,187,bean) + at(33,199,bean) + at(50,208,bean)
            + ink('M31 181Q18 188 21 206Q12 188 31 181ZM57 191L53 177L60 183Z'));
        for (let j = 0; j < 6; j++) {
            segments['belt-' + side + '-' + j] = wrap(at(99 - j * 17, j ? 22 : 28,
                group(j ? 'rotate(0)' : 'rotate(55)', ink('M-13-4H14Q12 11-6 8Z') + gap('M-8-2H9L7 1H-6Z')
                    + at(-5,-8,bean) + at(6,-9,bean))) + (j ? '' : at(85,45,bean)));
        }
        for (const row of [0,1]) {
            const i = 2 * side + row, y = 120 + 82 * row;
            print += wrap(at(0,y,path('M47-65H117L111-24L92-12V-5H74V-12L53-24Z',brass,copper,3)
                + path('M53-61H111L106-23H58Z',cream)
                + path('M119 0H181V7H130L119 16Z',teal)
                + path('M112-23L128-33', 'none', copper,5) + ellipse(128,-33,6,6,copper)));
            for (let j = 0; j < 3; j++) segments['beans-' + i + '-' + j] = wrap(at(82,y-30-j*12,
                [-18,-6,6,18].map((x,k) => at(x,0,group('rotate(' + (k%2 ? 18 : -14) + ')',bean))).join('')));
            segments['pull-' + i] = wrap(at(154,y,group('scale(-1 1)',mole('pull')))
                + at(0,y,ink('M110-26L130-17L127-11L109-21Z') + at(80,0,bean) + at(88,10,bean)));
            segments['mole-' + side*3 + '-' + (2-row)] = wrap(at(154,y,group('scale(-1 1)',mole('stand'))));
        }
        segments['alarm-' + side] = wrap(ink('M44 51H120V59H44ZM52 47L43 34L51 32L57 46ZM115 46L121 32L127 36L120 48Z'));
    }
    for (let y = 0; y <= 2; y++) {
        const base = 284 - 82 * y;
        const board = ink('M-26 0H26L22 10H-22Z');
        const chevron = gap('M-10 7L0 1L10 7H4L0 5L-4 7Z');
        segments['lift-' + y] = at(211,base,board + chevron) + (y ? at(269,base,board + group('translate(0 10) scale(1 -1)',chevron)) : '');
        for (const x of [1,2]) {
            const cx = x === 1 ? 211 : 269;
            segments['mole-' + x + '-' + y] = at(cx,base,group(x === 1 ? 'scale(-1 1)' : 'scale(1)',mole('ride')));
            if (y || x === 1) segments['fall-' + x + '-' + y] = at(cx,base,group('rotate(18 0 -30)',mole('fall')));
        }
    }
    segments.flat = at(211,75,group('scale(1 .47)',mole('fall')) + ink('M-32-12L-43-21L-33-22ZM34-13L43-23L43-15Z'));
    return { print, segments, score: [139, 6], misses: [259, 10] };
}
