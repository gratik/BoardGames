import { Game, reachable } from '../rules.js';
import { ink, gap, ellipse, limb, line, path } from '../lcd.js';

const BLANKETS = [150, 250, 346];
const FLOOR = 214;

// Where an owlet is at each beat, from the nest to the far tree. `bounce` marks the three landings.
const FLIGHT = [
    { x: 108, y: 62 }, { x: 128, y: 92 }, { x: 140, y: 130 }, { x: 147, y: 172 },
    { x: 150, y: FLOOR, bounce: 0 },
    { x: 163, y: 174 }, { x: 175, y: 135 }, { x: 193, y: 100 }, { x: 219, y: 92 }, { x: 236, y: 128 }, { x: 245, y: 170 },
    { x: 250, y: FLOOR, bounce: 1 },
    { x: 263, y: 174 }, { x: 278, y: 140 }, { x: 304, y: 122 }, { x: 328, y: 142 }, { x: 341, y: 176 },
    { x: 346, y: FLOOR, bounce: 2 },
    { x: 359, y: 174 }, { x: 376, y: 138 }, { x: 402, y: 112 },
];
const LANDINGS = FLIGHT.flatMap((f, step) => f.bounce === undefined ? [] : [{ step, place: f.bounce }]);

class FlyingLessons extends Game {
    constructor(options) {
        super(options);
        this.blanket = 0; // under the first owlet, so the first bounce comes for nothing
        this.restart();
    }

    restart() {
        this.owls = [];
        this.rest = 2;
        this.home = 0;
    }

    beatMs() { return this.pace(400, 140); }

    /** The beats at which an owlet at `step` comes down. */
    landings(step) {
        return LANDINGS.filter((l) => l.step >= step).map((l) => ({ at: l.step - step, place: l.place }));
    }

    beat() {
        for (const owl of this.owls) {
            const f = FLIGHT[owl.step];
            if (f.bounce !== undefined && !owl.caught) { this.miss([`dizzy-${f.bounce}`]); return; }
        }
        for (const owl of this.owls) { owl.step++; owl.caught = false; }
        const home = this.owls.filter((o) => o.step >= FLIGHT.length).length;
        this.owls = this.owls.filter((o) => o.step < FLIGHT.length);
        this.home = home ? 2 : Math.max(0, this.home - 1);
        this.sounds.push(home ? 'home' : 'tick');
        this.jump();
        this.catch();
    }

    jump() {
        if (this.rest-- > 0 || this.owls.length >= this.crowd(1, 5)) return;
        const coming = this.owls.flatMap((o) => this.landings(o.step));
        if (!reachable(coming, this.landings(0), 3) && !(this.score >= 100 && reachable(coming, this.landings(0), 2))) return;
        this.owls.push({ step: 0, caught: false });
        this.rest = 2 + Math.floor(this.rng() * 5);
    }

    catch() {
        for (const owl of this.owls) {
            if (owl.caught || FLIGHT[owl.step].bounce !== this.blanket) continue;
            owl.caught = true;
            this.point();
        }
    }

    button(b) {
        this.blanket = Math.max(0, Math.min(2, this.blanket + (b === 'left' ? -1 : 1)));
        this.catch();
    }

    lit() {
        const flying = this.hold > 0 ? [] : this.owls.map((o) => `owl-${o.step}`);
        // A head over the edge of the nest warns that another is about to jump.
        return [`blanket-${this.blanket}`, ...flying, ...(this.rest <= 1 ? ['peek'] : []), ...(this.home ? ['home'] : [])];
    }

    advise() {
        const next = this.owls.flatMap((o) => this.landings(o.caught ? o.step + 1 : o.step)).sort((a, b) => a.at - b.at)[0];
        if (!next || next.place === this.blanket) return null;
        return next.place < this.blanket ? 'left' : 'right';
    }
}

/** An owlet tumbling: round body, two ear tufts, wings up or down. */
function owlet(x, y, turn, up, size = 0.86) {
    const wings = up
        ? ink('M-11-2C-20-6-24-14-22-20-15-18-9-12-8-7ZM11-2C20-6 24-14 22-20 15-18 9-12 8-7Z')
        : ink('M-11 0C-20 2-25 9-24 15-16 14-10 9-8 5ZM11 0C20 2 25 9 24 15 16 14 10 9 8 5Z');
    return `<g transform="translate(${x} ${y}) rotate(${turn}) scale(${size})">` + wings
        + ink('M-12-15L-6-12C-2-14 2-14 6-12L12-15C14-8 14 0 12 6 9 14-9 14-12 6-14 0-14-8-12-15Z')
        + gap('M-9-5a4 4 0 1 0 8 0 4 4 0 1 0-8 0ZM1-5a4 4 0 1 0 8 0 4 4 0 1 0-8 0Z')
        + ink('M-6-5a1.6 1.6 0 1 0 3.2 0 1.6 1.6 0 1 0-3.2 0ZM2.8-5a1.6 1.6 0 1 0 3.2 0 1.6 1.6 0 1 0-3.2 0Z')
        + gap('M-2 0h4L0 4Z') + '</g>';
}

/** A badger holding one end of the blanket, facing right (flip -1 faces left). */
function badger(x, flip) {
    return `<g transform="translate(${x} 0) scale(${flip} 1)">`
        + ink('M-12 224C-14 212-4 206 4 208 12 210 20 218 20 224 14 230-2 234-12 224Z')
        + ink('M-12 210a4 4 0 1 1 8-2 4 4 0 1 1-8 2Z')
        + gap('M-6 214C2 211 12 217 18 222L16 224C8 219 0 217-6 218Z')
        + ink('M-14 230C-6 234 4 234 10 230L12 256C4 261-10 261-15 256Z')
        + limb([[4, 236], [15, 238], [24, 230]], 6)
        + ink('M-13 256h9v10h-13c0-5 1-7 4-8zM2 256h9c4 2 5 5 5 10H2z') + '</g>';
}

function art() {
    const segments = { peek: owlet(70, 58, -8, false, 0.7), home: owlet(442, 116, 0, false, 0.62) };
    FLIGHT.forEach((f, i) => { segments[`owl-${i}`] = owlet(f.x, f.y, f.bounce === undefined ? (i * 50) % 360 - 40 : 0, i % 2 === 0); });
    BLANKETS.forEach((x, i) => {
        segments[`blanket-${i}`] = badger(x - 50, 1) + badger(x + 50, -1)
            + ink(`M${x - 30} 228C${x - 16} 240 ${x + 16} 240 ${x + 30} 228L${x + 28} 237C${x + 14} 248 ${x - 14} 248 ${x - 28} 237Z`);
        segments[`dizzy-${i}`] = owlet(x, 262, 0, false)
            + line([[x - 24, 240], [x - 30, 233]], 3) + line([[x, 238], [x, 229]], 3) + line([[x + 24, 240], [x + 30, 233]], 3);
    });
    const leaf = (x, y, r, c) => ellipse(x, y, r, r * 0.82, c);
    const print = `
        <rect width="480" height="300" fill="#cfe6ea"/>
        ${ellipse(130, 300, 190, 90, '#b8d6b0')}${ellipse(380, 300, 210, 80, '#abcda4')}
        <rect y="262" width="480" height="38" fill="#8fb583"/>
        ${path('M14 300C24 230 22 140 16 70H56C52 140 56 230 70 300Z', '#a5805c')}
        ${path('M44 92C60 92 74 84 92 82L92 90C74 92 60 104 46 106Z', '#a5805c')}
        ${leaf(8, 40, 46, '#7fae72')}${leaf(52, 22, 40, '#8dbb7f')}${leaf(20, 84, 26, '#72a166')}
        ${path('M52 74C52 92 88 92 88 74Z', '#c79a5b')}${path('M50 72H90V77H50Z', '#a87b41')}
        ${path('M414 300C426 236 424 160 420 80H466C462 160 470 236 480 300Z', '#a5805c')}
        ${leaf(476, 44, 48, '#7fae72')}${leaf(428, 30, 40, '#8dbb7f')}${leaf(470, 92, 26, '#72a166')}
        ${ellipse(442, 122, 15, 19, '#5b4028')}${path('M420 130C420 146 464 146 464 130Z', '#c79a5b')}`;
    return { print, segments, score: [150, 14], misses: [290, 14] };
}

export default {
    id: 'flying-lessons',
    name: 'Flying Lessons',
    tagline: 'Two badgers, one blanket and a nest full of owlets who can’t fly yet.',
    like: { name: 'Fire', year: 1980 },
    plate: '#3f7f6b',
    missMark: owlet(12, 15, 0, false, 0.56),
    how: [
        'Run the blanket left and right under the owlets as they tumble out of the nest.',
        'Each owlet needs three bounces to reach the far tree. Every bounce scores 1.',
        'Miss one and it lands with a bump. Three misses end the game.',
    ],
    games: { a: 'One at a time to begin with', b: 'Faster, and more at once' },
    still: ['peek', 'owl-2', 'blanket-1', 'owl-8', 'owl-15'],
    create: (options) => new FlyingLessons(options),
    art,
};
