import { Game, reachable } from '../rules.js';
import { ink, gap, ellipse, limb, line, path } from '../lcd.js';

const PLACES = [112, 220, 328];

// Where a mouse can hang, and the three ways down from the goose, one to each place of the shell.
const SPOTS = [
    [360, 96], [322, 82], [284, 92], [246, 80], [206, 90], [170, 112], [138, 138], [98, 166], [112, 212],
    [254, 124], [224, 152], [252, 180], [220, 212],
    [334, 128], [366, 151], [322, 170], [328, 212],
];
const LANES = [[0, 1, 2, 3, 4, 5, 6, 7, 8], [0, 1, 2, 9, 10, 11, 12], [0, 13, 14, 15, 16]];
/** The step of the right lane that is beside the willow. */
const WILLOW = 2;

class DandelionDrop extends Game {
    constructor(options) {
        super(options);
        this.shell = 1;
        this.restart();
    }

    restart() {
        this.mice = [];
        this.rest = 2;
    }

    beatMs() { return this.pace(440, 150); }

    landing(lane, step) { return { at: LANES[lane].length - 1 - step, place: lane }; }

    /** The landings to come, but for a mouse in the willow: it waits there for a gap. */
    coming() { return this.mice.filter((m) => !m.snag).map((m) => this.landing(m.lane, m.step)); }

    down(m) { return !m.snag && m.step === LANES[m.lane].length - 1; }

    beat() {
        const wet = this.mice.find((m) => this.down(m) && !m.caught);
        if (wet) { this.miss([`splash-${wet.lane}`]); return; }
        this.mice = this.mice.filter((m) => !m.caught);
        const hanging = this.mice.find((m) => m.snag);
        for (const m of this.mice) {
            if (m === hanging) continue;
            if (this.mode === 'b' && !hanging && m.lane === 2 && m.step === WILLOW && this.rng() < 1 / 3) m.snag = 4 + Math.floor(this.rng() * 6);
            else m.step++;
        }
        if (hanging?.snag > 1) hanging.snag--;
        else if (hanging && reachable(this.coming(), [this.landing(2, WILLOW + 1)], 2)) {
            hanging.snag = 0;
            hanging.step++;
        }
        this.sounds.push('tick');
        this.hop();
        this.catch();
    }

    hop() {
        if (this.rest-- > 0 || this.mice.length >= this.crowd(1, 6)) return;
        const coming = this.coming();
        const lanes = [0, 1, 2].filter((lane) => reachable(coming, [this.landing(lane, 0)], 2));
        if (!lanes.length) return;
        this.mice.push({ lane: this.pick(lanes), step: 0, snag: 0, caught: false });
        this.rest = 2 + Math.floor(this.rng() * 5);
    }

    catch() {
        for (const m of this.mice) {
            if (m.caught || !this.down(m) || m.lane !== this.shell) continue;
            m.caught = true;
            this.point();
        }
    }

    button(b) {
        this.shell = Math.max(0, Math.min(2, this.shell + (b === 'left' ? -1 : 1)));
        this.catch();
    }

    lit() {
        const falling = this.hold > 0 ? [] : this.mice.map((m) => (m.snag ? `snag-${this.beats % 2}` : `mouse-${LANES[m.lane][m.step]}`));
        // A head over the goose's back warns that another is about to hop.
        return [`shell-${this.shell}`, ...falling, ...(this.rest <= 1 ? ['ready'] : [])];
    }

    advise() {
        const next = this.mice.filter((m) => !m.snag && !m.caught).map((m) => this.landing(m.lane, m.step)).sort((a, b) => a.at - b.at)[0];
        if (!next || next.place === this.shell) return null;
        return next.place < this.shell ? 'left' : 'right';
    }
}

/** A mouse's head, looking left. */
const head = ink('M-13 3C-9-5-3-9 4-8 11-7 13 0 10 5 5 9-6 8-13 3Z') + ink('M0-9a6 6 0 1 1 12 0 6 6 0 1 1-12 0Z')
    + gap('M3.5-9a2.5 2.5 0 1 1 5 0 2.5 2.5 0 1 1-5 0Z') + gap('M-5-2a1.7 1.7 0 1 1 3.4 0 1.7 1.7 0 1 1-3.4 0Z');

/** A mouse holding on to the stalk of a dandelion clock. */
function flyer(x, y, turn) {
    const rays = [-75, -45, -15, 15, 45, 75].map((a) => {
        const [s, c] = [Math.sin(a * Math.PI / 180), -Math.cos(a * Math.PI / 180)];
        return line([[s * 4, -11 + c * 4], [s * 13, -11 + c * 11]], 2) + ink(`M${s * 14 - 2.2} ${-11 + c * 12}a2.2 2.2 0 1 1 4.4 0 2.2 2.2 0 1 1-4.4 0Z`);
    }).join('');
    return `<g transform="translate(${x} ${y}) rotate(${turn})">` + rays + ink('M-4-11a4 4 0 1 1 8 0 4 4 0 1 1-8 0Z') + line([[0, -9], [0, 8]], 2)
        + `<g transform="translate(3 5) scale(0.62)">${head}</g>`
        + ink('M-3 9C2 7 8 9 9 14 9 19 3 21-2 19-6 16-6 11-3 9Z') + limb([[8, 17], [15, 18], [15, 11]], 1.8) + '</g>';
}

/** The frog in half a walnut shell, arms up. */
function boat(x) {
    return `<g transform="translate(${x} 0)">`
        + ink('M-15 247C-17 240-15 234-9 235-7 237 7 237 9 235 15 234 17 240 15 247 11 254-11 254-15 247Z')
        + gap('M-11.5 240a2.8 2.8 0 1 1 5.6 0 2.8 2.8 0 1 1-5.6 0ZM5.9 240a2.8 2.8 0 1 1 5.6 0 2.8 2.8 0 1 1-5.6 0Z')
        + gap('M-9 246C-4 250 4 250 9 246L8 244.500C4 247.5-4 247.5-8 244.500Z')
        + limb([[-13, 255], [-25, 251], [-24, 238]], 4) + limb([[13, 255], [25, 251], [24, 238]], 4)
        + line([[-28, 234], [-24, 239], [-20, 234]], 2.5) + line([[28, 234], [24, 239], [20, 234]], 2.5)
        + ink('M-33 254C-20 258 20 258 33 254 33 268 20 275 0 275-20 275-33 268-33 254Z')
        + gap('M-24 262C-18 266-16 269-17 271L-20 270C-20 267-23 265-26 263ZM24 262C18 266 16 269 17 271L20 270C20 267 23 265 26 263ZM-1.5 262h3v10h-3z') + '</g>';
}

/** A wet mouse, and the pike having a look. */
function splash(x) {
    return `<g transform="translate(${x} 287)"><g transform="translate(-16 -1) scale(0.8)">${head}</g>`
        + line([[-34, 4], [-40, -3]], 2.5) + line([[-2, 2], [3, -5]], 2.5)
        + ink('M8 5C16-5 30-8 44-3L44 8H18L30 3 8 5Z') + gap('M28-2a2.2 2.2 0 1 1 4.4 0 2.2 2.2 0 1 1-4.4 0Z') + '</g>';
}

function art() {
    const segments = { ready: `<g transform="translate(424 62) scale(0.8)">${head}</g>` };
    SPOTS.forEach(([x, y], i) => { segments[`mouse-${i}`] = flyer(x, y, i % 2 ? 9 : -9); });
    segments['snag-0'] = flyer(394, 182, 16);
    segments['snag-1'] = flyer(434, 182, -16);
    PLACES.forEach((x, i) => { segments[`shell-${i}`] = boat(x); segments[`splash-${i}`] = splash(x); });

    const strands = [[392, 146, 160], [412, 140, 156], [450, 140, 226], [464, 146, 238], [476, 150, 222]];
    const reed = (x, top) => path(`M${x} 262V${top}`, 'none', '#7f9a5c', 3) + path(`M${x} ${top + 4}V${top + 24}`, 'none', '#8a6440', 7);
    const print = `
        <rect width="480" height="300" fill="#d5e8ee"/>
        ${ellipse(70, 92, 40, 11, '#eaf4f6')}${ellipse(96, 84, 26, 11, '#eaf4f6')}${ellipse(200, 44, 34, 9, '#eaf4f6')}
        ${ellipse(90, 262, 150, 50, '#bcd7a8')}${ellipse(300, 262, 190, 38, '#b0cf9c')}
        <rect y="258" width="480" height="42" fill="#86b9c6"/>
        ${path('M150 270h26M262 268h28M50 268h20M384 272h30', 'none', '#b9dbe2', 3)}
        ${reed(22, 188)}${reed(38, 204)}${reed(56, 220)}
        ${path('M0 262C16 252 40 252 66 264Z', '#94b47c')}
        ${path('M438 300C450 240 444 180 452 128H480V300Z', '#a08360')}
        ${path('M456 146C440 134 412 132 386 142', 'none', '#a08360', 6)}
        ${ellipse(462, 126, 34, 18, '#a9c487')}
        ${strands.map(([x, top, end]) => path(`M${x} ${top}C${x - 5} ${(top + end) / 2} ${x + 4} ${end - 12} ${x - 2} ${end}`, 'none', '#a9c487', 5)).join('')}
        ${path('M404 82C420 66 446 70 474 62 470 84 452 102 426 100 412 98 402 92 404 82Z', '#fbfaf4')}
        ${path('M410 88C398 84 396 74 388 68', 'none', '#fbfaf4', 10)}${ellipse(386, 66, 9, 7, '#fbfaf4')}
        ${path('M380 63L367 68 380 71Z', '#e8973c')}${ellipse(385, 64, 1.6, 1.6, '#4a4a42')}
        ${path('M422 84C434 76 452 80 462 90 448 98 430 98 422 84Z', '#d9dcd6')}`;
    return { print, segments, score: [18, 14], misses: [386, 12] };
}

export default {
    id: 'dandelion-drop',
    name: 'Dandelion Drop',
    tagline: 'Mice under dandelion clocks, a frog in a walnut shell and a pond with a pike in it.',
    like: { name: 'Parachute', year: 1981 },
    plate: '#5a7f9e',
    missMark: `<g transform="translate(12 17) scale(0.9)">${head}</g>`,
    how: [
        'Row the walnut shell left and right under the mice as they float down from the goose.',
        'Every mouse you catch scores 1.',
        'Miss one and it gets a ducking. Three misses end the game.',
    ],
    games: { a: 'One at a time to begin with', b: 'Faster, and the willow catches some on the way' },
    still: ['ready', 'mouse-2', 'mouse-6', 'mouse-11', 'mouse-14', 'shell-1'],
    create: (options) => new DandelionDrop(options),
    art,
};
