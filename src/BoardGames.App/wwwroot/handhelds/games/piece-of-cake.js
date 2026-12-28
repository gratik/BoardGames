import { Game } from '../rules.js';
import { ink, gap, ellipse, line, limb, path, LOWER } from '../lcd.js';

// Five belts, one above another, that run left and right by turns. A cake gains a layer on each. The baker
// on the right takes it from the oven and off belts 1 and 3; the one on the left off belts 0, 2 and 4.
const BELTS = [592, 502, 408, 288, 198];
const ALONG = [356, 298, 240, 182, 124];
const ACROSS = ALONG.length;
const OVEN = 1;
const FEET = { l: [598, 414, 204], r: [598, 508, 294] };
const BAKER = { l: 52, r: 412 };
const VAN_HOLDS = 6;
const VAN_AWAY = 1300;

// Step 0 is the oven opening and step 1 the cake in its mouth; then five steps along each belt.
const LAST = OVEN + BELTS.length * ACROSS;
const HANDS = [{ step: OVEN, side: 'r', height: 0 }];
BELTS.forEach((_, belt) => HANDS.push({
    step: OVEN + (belt + 1) * ACROSS,
    side: belt % 2 === 0 ? 'l' : 'r',
    height: belt % 2 === 0 ? belt / 2 : (belt + 1) / 2,
}));

class PieceOfCake extends Game {
    constructor(options) {
        super(options);
        this.l = 0;
        this.r = 0;
        this.van = 0;
        this.away = 0;
        this.restart();
    }

    restart() {
        this.cakes = [];
        this.rest = 1;
    }

    beatMs() { return this.pace(500, 250); }

    passing(ms) {
        if (this.away <= 0) return;
        this.away -= ms;
        if (this.away <= 0) this.van = 0;
    }

    hand(step) { return HANDS.find((h) => h.step === step); }

    beat() {
        const fallen = this.cakes.find((c) => this.hand(c.step) && !c.held);
        if (fallen) {
            const { side, height } = this.hand(fallen.step);
            this.miss([`splat-${side}${height}`]);
            return;
        }
        for (const c of this.cakes) { c.step++; c.held = false; }
        if (this.cakes.length) this.sounds.push('tick');
        if (this.cakes.some((c) => c.step > LAST)) this.load();
        this.bake();
        this.lift();
    }

    load() {
        this.cakes = this.cakes.filter((c) => c.step <= LAST);
        this.van++;
        if (this.van < VAN_HOLDS) return;
        this.point(10, 'home');
        this.away = VAN_AWAY;
        this.sinceBeat = -VAN_AWAY; // full for a moment, then away: everyone stops to wave it off
    }

    /** Whether each baker can get to every cake in time if another sets off now. */
    room() {
        return HANDS.every((mine) => this.cakes.every((c) => HANDS.every((theirs) => {
            if (theirs.step < c.step || theirs.side !== mine.side) return true;
            const apart = Math.abs((theirs.step - c.step) - mine.step);
            const climb = Math.abs(theirs.height - mine.height);
            return apart >= (climb === 0 ? 1 : climb + 1);
        })));
    }

    bake() {
        if (this.rest-- > 0 || this.cakes.length >= this.crowd(2, 6) || !this.room()) return;
        this.cakes.push({ step: 0, held: false });
        this.rest = 2 + Math.floor(this.rng() * 5);
    }

    lift() {
        for (const c of this.cakes) {
            const h = this.hand(c.step);
            if (!h || c.held || this[h.side] !== h.height) continue;
            c.held = true;
            this.point();
        }
    }

    button(b) {
        const side = b[1];
        this[side] = Math.max(0, Math.min(2, this[side] + (b[0] === 'u' ? 1 : -1)));
        this.lift();
    }

    lit() {
        const fell = this.missed[0]?.slice(-2);
        const cakes = this.cakes.filter((c) => {
            const h = this.hand(c.step);
            return !(fell && h && h.side + h.height === fell);
        });
        return [`left-${this.l}`, `right-${this.r}`, ...cakes.map((c) => `cake-${c.step}`),
            ...(this.away > 0 && this.away < VAN_AWAY * 0.65 ? [] : ['van', ...Array.from({ length: this.van }, (_, i) => `box-${i}`)])];
    }

    advise() {
        const wanted = this.cakes.flatMap((c) => HANDS.filter((h) => h.step >= c.step && !(h.step === c.step && c.held))
            .map((h) => ({ ...h, at: h.step - c.step }))).sort((a, b) => a.at - b.at);
        for (const side of ['l', 'r']) {
            const next = wanted.find((w) => w.side === side);
            if (next) next.move = Math.sign(next.height - this[side]);
        }
        const go = wanted.find((w) => w.move);
        return go ? (go.move > 0 ? 'u' : 'l') + go.side : null;
    }
}

/** A cake standing at y with so many layers; the fifth brings a cherry. */
function cake(x, y, layers) {
    let body = ink(`M${x - 23} ${y - 4}H${x + 23}V${y}H${x - 23}Z`);
    for (let n = 0; n < layers; n++) {
        const half = 19 - n * 2.6;
        const top = y - 5 - (n + 1) * 10;
        body += ink(`M${x - half} ${top}H${x + half}V${top + 9}H${x - half}Z`)
            + gap(`M${x - half + 3} ${top + 3}h${half * 2 - 6}v2.500h-${half * 2 - 6}z`);
    }
    if (layers === BELTS.length) body += ink(`M${x - 5} ${y - 60}a5 5 0 1 0 10 0 5 5 0 1 0-10 0Z`) + line([[x, y - 64], [x + 5, y - 71]], 2.5);
    return body;
}

/** A baker facing right with arms out, feet at the origin. Ears tell the two apart. */
function baker(x, y, flip, ears) {
    return `<g transform="translate(${x} ${y}) scale(${flip} 1)">`
        + ink('M-14-60C-22-62-22-76-11-76-8-84 8-84 11-76 22-76 22-62 14-60V-54H-14Z') + gap('M-13-58.500H13V-56H-13Z')
        + ink(ears === 'cat' ? 'M-16-52L-22-62-8-56ZM16-52L22-62 8-56Z' : 'M-14-54C-26-58-30-46-24-40-18-42-14-46-12-50ZM14-54C26-58 30-46 24-40 18-42 14-46 12-50Z')
        + ink('M-15-46C-15-57 15-57 15-46 15-36 8-32 0-32-8-32-15-36-15-46Z') + gap('M-6-48h5v5h-5zM5-48h5v5H5z')
        + ink('M0-41h7l-3.500 4Z')
        + ink('M-12-33H12L16-8H-16Z') + gap('M-3-29H10L13-12H-3Z') + ink('M1-23h8v5H1z')
        + limb([[8, -28], [20, -20], [34, -28]], 7) + limb([[-6, -26], [12, -14], [32, -18]], 7)
        + ink('M-14-9H-2V0H-18C-18-4-17-6-14-7ZM2-9H14V-6C18-5 20-3 20 0H2Z') + '</g>';
}

function art() {
    const segments = {};
    const layersAt = (step) => Math.max(1, Math.ceil((step - OVEN) / ACROSS));
    segments['cake-0'] = ink('M446 540H480V547H446Z') + line([[452, 530], [456, 522], [452, 514]], 3) + line([[466, 530], [470, 522], [466, 514]], 3);
    segments['cake-1'] = cake(456, 584, 1);
    for (let step = OVEN + 1; step <= LAST; step++) {
        const belt = Math.floor((step - OVEN - 1) / ACROSS);
        const along = (step - OVEN - 1) % ACROSS;
        segments[`cake-${step}`] = cake(belt % 2 === 0 ? ALONG[along] : ALONG[ACROSS - 1 - along], BELTS[belt] - 6, layersAt(step));
    }
    const splat = (x, y) => ink(`M${x - 30} ${y}C${x - 32} ${y - 10} ${x - 18} ${y - 8} ${x - 14} ${y - 14} ${x - 6} ${y - 22} ${x + 4} ${y - 10} ${x + 10} ${y - 16} ${x + 18} ${y - 14} ${x + 30} ${y - 10} ${x + 30} ${y}Z`)
        + ink(`M${x - 8} ${y - 26}a5 5 0 1 0 10 0 5 5 0 1 0-10 0Z`) + line([[x - 24, y - 18], [x - 31, y - 27]], 3) + line([[x + 22, y - 20], [x + 29, y - 29]], 3);
    for (let h = 0; h < 3; h++) {
        segments[`left-${h}`] = baker(BAKER.l, FEET.l[h], 1, 'cat');
        segments[`right-${h}`] = baker(BAKER.r, FEET.r[h], -1, 'dog');
        segments[`splat-l${h}`] = splat(BAKER.l + 42, FEET.l[h] - 2);
        segments[`splat-r${h}`] = splat(h === 0 ? BAKER.r + 44 : BAKER.r - 36, FEET.r[h] - 2);
    }
    // The van waits on the road over the top belt, with a window for each cake aboard.
    segments.van = ink('M92 40H232C238 40 240 44 240 48V94H88V46C88 42 89 40 92 40ZM242 56H262L280 74V94H242Z')
        + gap('M96 48H230V80H96ZM248 62H259L270 74H248Z')
        + ink('M104 96a12 12 0 1 0 24 0 12 12 0 1 0-24 0ZM236 96a12 12 0 1 0 24 0 12 12 0 1 0-24 0Z')
        + gap('M112 96a4 4 0 1 0 8 0 4 4 0 1 0-8 0ZM244 96a4 4 0 1 0 8 0 4 4 0 1 0-8 0Z');
    for (let i = 0; i < VAN_HOLDS; i++) {
        const x = 108 + i * 22;
        segments[`box-${i}`] = ink(`M${x - 9} 71H${x + 9}V77H${x - 9}ZM${x - 7} 63H${x + 7}V69H${x - 7}ZM${x - 5} 55H${x + 5}V61H${x - 5}Z`);
    }

    const belt = (y) => path(`M100 ${y - 6}H380A8 8 0 0 1 380 ${y + 10}H100A8 8 0 0 1 100 ${y - 6}Z`, '#8fa3ad')
        + path(`M104 ${y - 2}H376A4 4 0 0 1 376 ${y + 6}H104A4 4 0 0 1 104 ${y - 2}Z`, '#c4d0d6')
        + [120, 168, 216, 264, 312, 360].map((x) => ellipse(x, y + 2, 4, 4, '#8fa3ad')).join('');
    const shelf = (x, y) => path(`M${x - 34} ${y}H${x + 34}V${y + 6}H${x - 34}Z`, '#b78660');
    const print = `
        <rect width="480" height="612" fill="#f7e3dc"/>
        ${path('M0 0H480V108H0Z', '#cfe3ea')}${path('M0 108H300V116H0Z', '#9d9a96')}${path('M300 0H480V116H300Z', '#f2d3c8')}
        ${path('M0 70C30 50 60 60 84 74V108H0Z', '#a9c99a')}
        ${[0, 1, 2, 3, 4, 5, 6, 7].map((i) => path(`M${i * 60} ${LOWER + 288}h30v12h-30z`, '#ecc9bd')).join('')}
        ${[150, 240, 330].map((x) => path(`M${x} 116V590`, 'none', '#edd0c5', 14)).join('')}
        ${BELTS.map(belt).join('')}
        ${FEET.l.map((y) => shelf(BAKER.l, y)).join('')}${FEET.r.map((y) => shelf(BAKER.r, y)).join('')}
        ${path('M438 482H480V540H446V596H480V612H430V490C430 486 434 482 438 482Z', '#b5543f')}${path('M446 546H480V590H446Z', '#f3b65e')}
        ${ellipse(464, 508, 9, 9, '#f7e3dc')}`;
    return { print, segments, score: [330, 14], misses: [334, 62] };
}

export default {
    id: 'piece-of-cake',
    name: 'Piece of Cake',
    tagline: 'A cat, a dog, five belts, and cakes that grow a layer on every one.',
    like: { name: 'Mario Bros.', year: 1983 },
    screens: 2,
    pad: 'lifts',
    plate: '#a2536f',
    missMark: `<g transform="translate(12 30) scale(0.52)">${cake(0, 0, 3)}</g>`,
    how: [
        'You are both bakers. The left buttons send the cat up and down, the right buttons the dog.',
        'The dog takes each cake out of the oven, and then they pass it from belt to belt, all the way up. Every lift scores 1.',
        'Be level with a cake when it reaches the end of its belt. You don’t need to press anything more.',
        'Six cakes fill the van, for 10 more and a moment’s rest. Three dropped cakes end the game.',
    ],
    games: { a: 'Two or three cakes', b: 'A busy Saturday' },
    still: ['left-1', 'right-2', 'cake-1', 'cake-5', 'cake-10', 'cake-15', 'cake-20', 'cake-24', 'van', 'box-0', 'box-1', 'box-2'],
    create: (options) => new PieceOfCake(options),
    art,
};
