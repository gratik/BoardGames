import { Game } from '../rules.js';
import { ink, gap, ellipse, line, limb, path } from '../lcd.js';

// Place 0 is the mouse hole and 6 the fridge. A cat walks the shelf over places 1 to 5 and pushes things off,
// at most one a beat and all as fast, so there is always a place beside you that is clear.
const PLACES = [30, 110, 175, 240, 305, 370, 440];
const FRIDGE = 6;
const ROWS = [130, 164, 198, 232];
const TOO_LONG = 4000;
const SAFE_MS = 700;

class MindTheCat extends Game {
    constructor(options) {
        super(options);
        this.cat = 3;
        this.open = true;
        this.door = 6;
        this.landed = 0;
        this.restart();
    }

    restart() {
        this.mouse = 0;
        this.idle = 0;
        this.safe = 0;
        this.things = [];
        this.broken = 0;
        this.target = 0;
        this.rest = 1;
    }

    beatMs() { return this.mode === 'b' ? this.pace(440, 170) : this.pace(490, 200); }

    passing(ms) {
        if (this.safe > 0) {
            this.safe -= ms;
            if (this.safe <= 0) this.mouse = 0; // the next mouse
            return;
        }
        this.idle = this.mouse === 0 ? this.idle + ms : 0;
        if (this.idle > TOO_LONG && !this.danger(1)) this.button('right'); // the others push
    }

    /** Whether something lands here on the next beat. */
    danger(place) { return this.things.some((t) => t.place === place && t.row === ROWS.length - 1); }

    beat() {
        this.broken = 0;
        for (const t of this.things) t.row++;
        const landing = this.things.find((t) => t.row === ROWS.length);
        this.things = this.things.filter((t) => t !== landing);
        if (landing?.place === this.mouse) { this.miss([`hit-${this.mouse}`]); return; }
        if (landing) {
            this.broken = landing.place;
            if (++this.landed % 3 === 0) this.point();
        }
        if (this.things.length) this.sounds.push('tick');
        this.swing();
        this.prowl();
    }

    /** The fridge door swings to and fro, and stays shut for longer in Game B. */
    swing() {
        if (--this.door > 0 || this.mouse === FRIDGE) return;
        this.open = !this.open;
        const [least, more] = this.open ? [4, 4] : this.mode === 'b' ? [6, 7] : [3, 4];
        this.door = least + Math.floor(this.rng() * more);
    }

    prowl() {
        if (this.target === this.cat) {
            this.things.push({ place: this.cat, row: 0 });
            this.target = 0;
            this.rest = Math.floor(this.rng() * (this.score < 60 ? 3 : this.score < 250 ? 2 : 1));
            return;
        }
        if (this.target === 0) {
            if (this.rest-- > 0) return;
            const near = [1, 2, 3, 4, 5].filter((p) => Math.abs(p - this.cat) <= 2);
            this.target = near.includes(this.mouse) && this.rng() < 0.4 ? this.mouse : this.pick(near);
        }
        this.cat += Math.sign(this.target - this.cat);
    }

    button(b) {
        const to = this.mouse + (b === 'left' ? -1 : 1);
        if (this.safe > 0 || to < 1 || (to === FRIDGE && !this.open)) return;
        this.mouse = to;
        if (to < FRIDGE) return;
        this.safe = SAFE_MS;
        this.point(5, 'home');
    }

    lit() {
        return [this.target === this.cat ? `paw-${this.cat}` : `cat-${this.cat}`, ...(this.open ? ['open'] : []),
            ...(this.missed.length ? [] : [`mouse-${this.mouse}`]), ...(this.safe > 0 ? ['cheese'] : []),
            ...this.things.map((t) => `thing-${t.place}-${t.row}`), ...(this.broken ? [`crash-${this.broken}`] : [])];
    }

    advise() {
        if (this.safe > 0) return null;
        const on = this.mouse + 1;
        if (!this.danger(on) && (on < FRIDGE || this.open)) return 'right';
        return this.danger(this.mouse) && this.mouse > 1 && !this.danger(this.mouse - 1) ? 'left' : null;
    }
}

const at = (x, y, body, flip = 1) => `<g transform="translate(${x} ${y}) scale(${flip} 1)">${body}</g>`;

/** The mouse running right, feet at the origin. */
const mouse = (stride) => limb([[-12, -8], [-26, -4], [-27, -16]], 2.5) + ink('M-14-6C-15-18-4-24 6-22L16-14C14-5 6-2-4-2-10-2-14-3-14-6Z')
    + ink('M2-20C2-28 8-32 14-31L28-21C27-16 20-13 12-13 6-13 2-15 2-20Z') + ink('M-3-30a7 7 0 1 1 13 0 7 7 0 1 1-13 0Z') + gap('M0-30a3.500 3.500 0 1 1 7 0 3.500 3.500 0 1 1-7 0Z') + gap('M15-26h3.500v3.500H15z')
    + (stride ? line([[-7, -4], [-13, 0]], 4) + line([[8, -5], [15, 0]], 4) : line([[-6, -4], [-3, 0]], 4) + line([[7, -5], [5, 0]], 4));
const cheese = ink('M-30-22L-8-38-3-20Z') + gap('M-19-25a2.200 2.200 0 1 1 4.400 0 2.200 2.200 0 1 1-4.400 0ZM-11-29a2 2 0 1 1 4 0 2 2 0 1 1-4 0Z');
const hit = ink('M-20-3C-18-12-6-14 2-13 14-13 22-9 22-3L18 0H-18Z') + gap('M9-9l5 5M14-9l-5 5') + line([[-18, -20], [-24, -28]], 3) + line([[0, -20], [0, -32]], 3) + line([[18, -20], [24, -28]], 3)
    + ink('M-10-14a6 6 0 1 1 11 0ZM4-14a6 6 0 1 1 11 0Z');

/** The cat, sitting on the shelf and facing us. */
const sitting = ink('M-14 0C-18-14-12-26 0-26 12-26 18-14 14 0Z') + ink('M-14-36L-13-52-4-46H4L13-52 14-36C14-27 7-23 0-23-7-23-14-27-14-36Z')
    + gap('M-9-38C-8-42-3-41-3-37-5-35-8-35-9-38ZM9-38C8-42 3-41 3-37 5-35 8-35 9-38Z') + gap('M-2.500-32h5l-2.500 3z') + line([[-9, -31], [-20, -33]], 1.8) + line([[-9, -29], [-19, -27]], 1.8) + line([[9, -31], [20, -33]], 1.8) + line([[9, -29], [19, -27]], 1.8);
const cat = sitting + limb([[12, -4], [28, -2], [25, -20]], 5) + gap('M-6-15C-3-20 3-20 6-15L5 0H1V-9H-1V0H-5Z');
const paw = sitting + limb([[12, -4], [30, -12], [22, -28]], 5) + limb([[-8, -16], [-20, -6], [-13, 14]], 6.5) + ink('M-19 10H-8V18H-19Z') + gap('M-3-15C0-19 4-19 7-15L6 0H-2Z');

// One thing for each place on the shelf: a cup, the frying pan, a book, the iron and a jug.
const THINGS = [
    ink('M-11-9H9V2C9 8 4 11-1 11-7 11-11 8-11 2Z') + limb([[8, -5], [18, -3], [8, 5]], 3.5) + gap('M-7-5H5V-2.500H-7Z'),
    ink('M-15-4a11 9 0 1 1 22 0 11 9 0 1 1-22 0Z') + gap('M-11-5a7 5 0 1 1 14 0 7 5 0 1 1-14 0Z') + line([[6, -1], [20, 8]], 5),
    ink('M-14-8L11-12 14 6-11 10Z') + gap('M-10-5L9-8 9.500-5.500-9.500-2.500ZM-8.500 5L11 2 11.500 4-8 7Z'),
    ink('M-16 9C-14-3-4-7 13-7L16 9Z') + limb([[-6, -5], [0, -16], [12, -8]], 4) + gap('M-11 4C-8 0-3-2 11-2V0C0 0-5 2-8 5Z'),
    ink('M-6-12H8L6-6C13 0 11 11 5 12H-5C-12 10-12 0-5-6Z') + limb([[6, -8], [18, -6], [9, 5]], 3) + gap('M-6 1C-2-2 3-2 7 1V4C3 2-2 2-6 4Z'),
];
const crash = ink('M-22 0L-14-9-10-1ZM-7-1L-3-13 4-3ZM8 0L15-10 21-1Z') + line([[-15, -15], [-19, -21]], 2.5) + line([[2, -18], [3, -25]], 2.5) + line([[16, -16], [21, -21]], 2.5);

function art() {
    const segments = {};
    PLACES.forEach((x, p) => {
        segments[`mouse-${p}`] = at(x, p === FRIDGE ? 262 : 286, mouse(p % 2 === 1));
        if (p === 0 || p === FRIDGE) return;
        segments[`cat-${p}`] = at(x, 102, cat);
        segments[`paw-${p}`] = at(x, 102, paw);
        ROWS.forEach((y, row) => { segments[`thing-${p}-${row}`] = `<g transform="translate(${x} ${y}) rotate(${(row * 24 + p * 7) % 40 - 18})">${THINGS[p - 1]}</g>`; });
        segments[`crash-${p}`] = at(x, 288, crash);
        segments[`hit-${p}`] = at(x, 287, hit);
    });
    segments.cheese = at(PLACES[FRIDGE], 262, cheese);
    segments.open = line([[414, 200], [414, 268], [470, 268], [470, 200], [414, 200]], 4) + line([[414, 200], [398, 192], [398, 277], [414, 268]], 4) + line([[403, 226], [403, 242]], 3);
    const tiles = [150, 190, 230].map((y) => path(`M0 ${y}H480`, 'none', '#d9e6e2', 2)).join('') + [60, 120, 180, 240, 300, 360].map((x) => path(`M${x} 112V270`, 'none', '#d9e6e2', 2)).join('');
    const print = `
        <rect width="480" height="300" fill="#eef4ef"/>${tiles}
        <rect width="480" height="112" fill="#f6dfb8"/>
        ${path('M76 102H404V112H76Z', '#a9744a')}${path('M92 112H102L92 126ZM388 112H378L388 126Z', '#8a5c39')}
        ${path('M0 270H480V300H0Z', '#d9a878')}${path('M0 268H480V273H0Z', '#b98555')}
        ${path('M6 288V262Q30 232 54 262V288Z', '#8a5c39')}
        ${path('M404 110H480V288H404Z', '#b9d3e0')}${path('M404 186H480V190H404Z', '#8fb1c2')}${path('M412 132h5v36h-5z', '#7698aa')}${path('M414 200H470V268H414Z', '#dcebf2')}
        ${path('M14 112V60H54V112Z', '#cfe3ea')}${path('M34 60V112M14 86H54', 'none', '#fff', 3)}`;
    return { print, segments, score: [18, 12], misses: [390, 14] };
}

export default {
    id: 'mind-the-cat',
    name: 'Mind the Cat',
    tagline: 'A mouse, a fridge full of cheese, and a cat on the shelf who pushes things off.',
    like: { name: 'Helmet', year: 1981 },
    plate: '#4f7d86',
    missMark: `<g transform="translate(13 24) scale(0.5)">${mouse(false)}</g>`,
    how: [
        'Run from the mouse hole to the fridge. Every mouse that gets in scores 5, and the next one sets off.',
        'The cat walks along the shelf. Where it puts its paw out, something is about to fall.',
        'Step aside, to the left or the right. Every third thing that breaks on the floor scores 1.',
        'You can only get in while the fridge is open, and there’s no way back into the hole. Three bumps on the head end the game.',
    ],
    games: { a: 'The fridge is open half the time', b: 'Things fall faster and the fridge stays shut for longer' },
    still: ['paw-3', 'thing-4-1', 'thing-2-3', 'crash-5', 'mouse-3', 'open'],
    create: (options) => new MindTheCat(options),
    art,
};
