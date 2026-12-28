import { Game, reachable } from '../rules.js';
import { ink, gap, ellipse, line, limb, path, LOWER } from '../lcd.js';

const LEAKS = [140, 240, 340];
const FALL = [84, 116, 148, 180, 206];
const LANDS = FALL.length - 1;
const HOLDS = 3;
const TIPPED = [0, 1, 2, 5]; // points for tipping out that many drips
const TUBS = [64, 182, 300, 418];
const LINGER = 3;
const TIPPING = 420;
/** Beats a full bucket is left in peace: longer than the duck takes to visit both ends of the street. */
const PEACE = 15;

class DripDripDuck extends Game {
    constructor(options) {
        super(options);
        this.mouse = 1;
        this.duck = 0;
        this.way = 1;
        this.lingers = LINGER;
        this.restart();
    }

    restart() {
        this.drips = [];
        this.bucket = 0;
        this.fullFor = 0;
        this.rest = 1;
        this.tipping = null;
        this.tipLeft = 0;
    }

    beatMs() { return this.pace(430, 185); }

    passing(ms) {
        this.tipLeft -= ms;
        if (this.tipLeft <= 0) this.tipping = null;
    }

    beat() {
        const lost = this.drips.find((d) => d.step === LANDS);
        if (lost) { this.miss([`puddle-${lost.leak}`]); return; }
        for (const d of this.drips) d.step++;
        if (this.drips.length) this.sounds.push('tick');
        this.fullFor = this.bucket === HOLDS ? this.fullFor + 1 : 0;
        this.stroll();
        this.leak();
        this.catch();
    }

    stroll() {
        if (this.lingers > 0) { this.lingers--; return; }
        this.duck += this.way;
        if (this.duck === 0 || this.duck === TUBS.length - 1) {
            this.way = -this.way;
            this.lingers = LINGER;
        }
    }

    leak() {
        if (this.rest-- > 0 || this.drips.length >= this.crowd(1, 3)) return;
        // No more than the bucket can take, unless it has been left full for too long.
        if (this.bucket + this.drips.length >= HOLDS && (this.fullFor < PEACE || this.drips.length > 0)) return;
        const leak = Math.floor(this.rng() * LEAKS.length);
        const coming = this.drips.map((d) => ({ at: LANDS - d.step, place: d.leak }));
        if (!reachable(coming, [{ at: LANDS, place: leak }], 2)) return;
        this.drips.push({ leak, step: 0 });
        this.rest = 1 + Math.floor(this.rng() * 4);
    }

    catch() {
        const caught = this.drips.find((d) => d.step === LANDS && d.leak === this.mouse);
        if (!caught || this.bucket === HOLDS) return;
        this.drips = this.drips.filter((d) => d !== caught);
        this.bucket++;
        this.point();
    }

    button(b) {
        const way = b === 'left' ? -1 : 1;
        const to = this.mouse + way;
        this.tipping = null;
        if (to >= 0 && to < LEAKS.length) {
            this.mouse = to;
        } else if (this.bucket > 0) {
            const side = way < 0 ? 'l' : 'r';
            const under = way < 0 ? 0 : TUBS.length - 1;
            const tipped = this.bucket;
            this.tipping = side;
            this.tipLeft = TIPPING;
            this.bucket = 0;
            if (this.duck !== under) { this.miss([`soaked-${side}`]); return; }
            this.point(TIPPED[tipped], 'home');
        }
        this.catch();
    }

    lit() {
        const mouse = this.tipping ? [`tip-${this.tipping}`, `pour-${this.tipping}`]
            : [`mouse-${this.mouse}`, ...Array.from({ length: this.bucket }, (_, n) => `level-${this.mouse}-${n}`)];
        const falling = this.drips.filter((d) => !this.missed.includes(`puddle-${d.leak}`) || d.step !== LANDS);
        return [...mouse, `duck-${this.duck}`, ...falling.map((d) => `drip-${d.leak}-${d.step}`)];
    }

    advise() {
        const next = [...this.drips].sort((a, b) => b.step - a.step)[0];
        const wait = next ? LANDS - next.step : 99;
        const aim = (to) => (to === this.mouse ? null : to < this.mouse ? 'left' : 'right');
        if (next && this.bucket < HOLDS && (wait <= 3 || this.bucket === 0)) return aim(next.leak);
        if (this.bucket === 0) return null;
        const last = TUBS.length - 1;
        const side = this.duck === 0 || (this.duck < last && this.way < 0) ? 0 : LEAKS.length - 1;
        if (this.mouse !== side) return aim(side);
        const there = this.duck === (side === 0 ? 0 : last);
        return there ? (side === 0 ? 'left' : 'right') : null;
    }
}

const drop = (x, y) => ink(`M${x} ${y - 13}C${x + 5} ${y - 4} ${x + 9} ${y} ${x + 9} ${y + 5}A9 9 0 0 1 ${x - 9} ${y + 5}C${x - 9} ${y} ${x - 5} ${y - 4} ${x} ${y - 13}Z`)
    + gap(`M${x - 5} ${y + 3}h3c0 3 1 4 3 5l-1 2c-4-1-5-4-5-7Z`);

const bucket = ink('M-24-16H24L19 18H-19Z') + gap('M-18-11H18L14.500 13H-14.500Z');

/** The mouse: big ears, long tail, arms up to whatever it holds. */
const mouseBody = ink('M-24-22a11 11 0 1 1 18 8ZM24-22a11 11 0 1 0-18 8Z') + gap('M-18-24a5 5 0 1 1 9 2ZM18-24a5 5 0 1 0-9 2Z')
    + ink('M-14-8C-14-20 14-20 14-8 14 0 4 8 0 8-4 8-14 0-14-8Z') + gap('M-8-9h5v5h-5zM3-9h5v5H3z') + ink('M-2.500 3h5L0 7Z')
    + ink('M-10 6H10C15 16 15 24 12 30H-12C-15 24-15 16-10 6Z') + gap('M-5 13H5C7 18 7 22 5 26H-5C-7 22-7 18-5 13Z')
    + ink('M-14 30H-2V36H-18C-18 33-16 30-14 30ZM14 30H2V36H18C18 33 16 30 14 30Z')
    + '<path class="stroke" stroke-width="3" d="M11 27C22 28 26 20 23 12"/>';

function duckInTub(x) {
    const y = LOWER + 226;
    return `<g transform="translate(${x} ${y})">`
        + ink('M-18-34a15 15 0 1 1 27 9C13-18 14-10 12-2H-16C-18-12-14-18-15-25Z') + gap('M-9-38h5v5h-5z')
        + ink('M-17-34L-34-31C-35-27-31-25-27-25L-15-26Z') + gap('M-30-29.500L-17-31V-29L-29-27.500Z')
        + ink('M-46-4H46V3H42C41 20 34 28 26 28H-26C-34 28-41 20-42 3H-46Z') + gap('M-32 9H32V12H-32ZM-29 17H18V20H-27Z')
        + ink('M-26 26h9l-3 9h-8zM26 26h-9l3 9h8z') + ink('M-30 40a8 8 0 1 0 16 0 8 8 0 1 0-16 0ZM14 40a8 8 0 1 0 16 0 8 8 0 1 0-16 0Z')
        + gap('M-25 40a3 3 0 1 0 6 0 3 3 0 1 0-6 0ZM19 40a3 3 0 1 0 6 0 3 3 0 1 0-6 0Z')
        + ink('M20-8a6 6 0 1 1 9-2 5 5 0 1 1 6 5H20Z') + '</g>';
}

function art() {
    const segments = {};
    LEAKS.forEach((x, p) => {
        FALL.forEach((y, step) => { segments[`drip-${p}-${step}`] = drop(x, y); });
        segments[`mouse-${p}`] = `<g transform="translate(${x} 248)">${limb([[-9, 10], [-28, 8], [-24, -10]], 6)}${limb([[9, 10], [28, 8], [24, -10]], 6)}${mouseBody}</g>`
            + `<g transform="translate(${x} 222)"><g transform="translate(0 -2)">${bucket}</g></g>`;
        for (let n = 0; n < HOLDS; n++) segments[`level-${p}-${n}`] = ink(`M${x - 13 - n * 0.8} ${225 - n * 8}h${26 + n * 1.6}v6h-${26 + n * 1.6}z`);
        segments[`puddle-${p}`] = ink(`M${x - 34} 290C${x - 30} 281 ${x - 12} 284 ${x} 281 ${x + 14} 283 ${x + 32} 281 ${x + 35} 290 ${x + 20} 297 ${x - 20} 297 ${x - 34} 290Z`)
            + line([[x - 22, 274], [x - 28, 264]], 4) + line([[x, 272], [x, 260]], 4) + line([[x + 22, 274], [x + 28, 264]], 4);
    });
    TUBS.forEach((x, i) => { segments[`duck-${i}`] = duckInTub(x); });
    const flip = (body) => `<g transform="translate(480 0) scale(-1 1)">${body}</g>`;
    const tip = `<g transform="translate(84 248) rotate(-10)">${limb([[-9, 8], [-24, 2], [-34, -8]], 6)}${limb([[9, 8], [-4, -2], [-26, -18]], 6)}${mouseBody}</g>`
        + `<g transform="translate(42 224) rotate(-112)">${bucket}</g>`;
    const pour = ink(`M20 240C12 256 12 280 14 299H34C32 280 32 262 34 250ZM14 ${LOWER + 1}C10 ${LOWER + 50} 22 ${LOWER + 90} 14 ${LOWER + 150}H22L28 ${LOWER + 162} 32 ${LOWER + 150}H42C36 ${LOWER + 90} 40 ${LOWER + 50} 34 ${LOWER + 1}Z`)
        + gap(`M21 ${LOWER + 14}h3v44h-3zM27 ${LOWER + 40}h3v60h-3zM21 ${LOWER + 84}h3v40h-3z`);
    const y = LOWER + 270;
    const soaked = ink(`M44 ${y - 62}L48 ${y - 78} 58 ${y - 68}H72L82 ${y - 78} 86 ${y - 62}C90 ${y - 46} 82 ${y - 38} 78 ${y - 36} 88 ${y - 24} 88 ${y - 10} 86 ${y}H44C42 ${y - 10} 42 ${y - 24} 52 ${y - 36} 46 ${y - 40} 40 ${y - 48} 44 ${y - 62}Z`)
        + gap(`M52 ${y - 57}h9v3h-9zM69 ${y - 57}h9v3h-9zM57 ${y - 44}C61 ${y - 49} 69 ${y - 49} 73 ${y - 44}L71 ${y - 42}C67 ${y - 46} 63 ${y - 46} 59 ${y - 42}Z`)
        + ink(`M26 ${y}C30 ${y - 8} 100 ${y - 8} 106 ${y} 96 ${y + 9} 36 ${y + 9} 26 ${y}Z`)
        + line([[34, y - 60], [26, y - 66]], 4) + line([[96, y - 60], [104, y - 66]], 4) + line([[36, y - 36], [27, y - 36]], 4) + line([[94, y - 36], [103, y - 36]], 4);
    for (const [name, body] of [['tip', tip], ['pour', pour], ['soaked', soaked]]) {
        segments[`${name}-l`] = body;
        segments[`${name}-r`] = flip(body);
    }

    const g = LOWER;
    const print = `
        <rect width="480" height="300" fill="#ead9bd"/>
        ${path('M0 0H480V64H0Z', '#8d6b52')}${path('M0 48H480V58H0Z', '#74543e')}
        ${[60, 180, 300, 420].map((x) => path(`M${x} 0V48`, 'none', '#7d5c46', 4)).join('')}
        ${path('M144 3H242V43H144Z', '#ead9bd')}${path('M254 3H346V43H254Z', '#ead9bd')}
        ${LEAKS.map((x) => path(`M${x - 16} 48L${x - 5} 40 ${x + 4} 46 ${x + 16} 39 ${x + 12} 58 ${x + 2} 63 ${x - 9} 58Z`, '#4c372b')).join('')}
        ${path('M96 100V262M384 100V262', 'none', '#dcc7a5', 6)}
        ${path('M168 128H212V170H168ZM270 118H312V166H270Z', '#d6bd97')}${path('M174 134H206V164H174Z', '#a9c3b4')}${path('M276 124H306V160H276Z', '#c98f78')}
        <rect y="284" width="480" height="16" fill="#a9825f"/>
        ${[0, 442].map((x) => path(`M${x} 130H${x + 38}V252H${x}Z`, '#bcd7e2') + path(`M${x} 191H${x + 38}`, 'none', '#f4ead6', 5)).join('')}
        ${path('M38 124V256M442 124V256', 'none', '#f4ead6', 7)}
        <rect y="${g}" width="480" height="300" fill="#c9dde3"/>
        ${path(`M66 ${g}H414V${g + 252}H66Z`, '#d99f7e')}${path(`M66 ${g}H414V${g + 14}H66Z`, '#b97d5d')}
        ${[104, 208, 312].map((x) => path(`M${x} ${g + 44}H${x + 62}V${g + 118}H${x}Z`, '#f4ead6') + path(`M${x + 6} ${g + 50}H${x + 56}V${g + 112}H${x + 6}Z`, '#97b9c4') + path(`M${x - 6} ${g + 118}H${x + 68}V${g + 128}H${x - 6}Z`, '#7fa65a')).join('')}
        ${path(`M0 ${g + 30}H66M414 ${g + 30}H480`, 'none', '#b7d0d8', 8)}
        <rect y="${g + 252}" width="480" height="48" fill="#a7a5a0"/><rect y="${g + 252}" width="480" height="8" fill="#c9c6bf"/>`;
    return { print, segments, score: [152, 8], misses: [262, 9] };
}

export default {
    id: 'drip-drip-duck',
    name: 'Drip Drip Duck',
    tagline: 'The roof leaks, the bucket is small, and a duck in the street wants a bath.',
    like: { name: 'Oil Panic', year: 1982 },
    screens: 2,
    plate: '#4d6f9c',
    missMark: `<g transform="translate(12 16)">${drop(0, 0)}</g>`,
    how: [
        'Upstairs, run the mouse under the drips. Each one caught scores 1, and the bucket holds three.',
        'At either end, press outwards again to tip the bucket out of the window.',
        'Only tip it when the duck’s bath is right below: 1 point for one drip, 2 for two and 5 for a full bucket.',
        'A drip on the floor is a miss, and so is a soaked cat. A full bucket can’t catch any more. Three misses end the game.',
    ],
    games: { a: 'A drip at a time to begin with', b: 'Faster, and more leaks' },
    still: ['mouse-2', 'level-2-0', 'level-2-1', 'drip-0-1', 'drip-1-3', 'duck-1'],
    create: (options) => new DripDripDuck(options),
    art,
};
