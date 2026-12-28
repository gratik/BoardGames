import { Game } from '../rules.js';
import { ink, gap, ellipse, line, path, LOWER } from '../lcd.js';

// Two shelves, one on each screen, that slide between three places. Each has two sleeping cats, two columns
// apart, so with the shelf at `s` the cats are under columns s and s + 2.
const COLUMNS = [72, 156, 240, 324, 408];
const DRY = COLUMNS.map((_, c) => [0, 1, 2].filter((s) => c !== s && c !== s + 2));
// A drip falls four places, reaches the upper cats, falls four more and reaches the lower ones.
const FALLS = [86, 118, 150, 182, 216, LOWER + 40, LOWER + 80, LOWER + 120, LOWER + 160, LOWER + 204];
const UPPER = 4;
const LOWEST = 9;

class FortyWinks extends Game {
    constructor(options) {
        super(options);
        this.shelf = { u: 1, l: 1 };
        this.restart();
    }

    restart() {
        this.drips = [];
        this.rest = 1;
        this.since = 9;
    }

    beatMs() { return this.pace(430, 185); }

    row(step) { return step === UPPER ? 'u' : step === LOWEST ? 'l' : null; }
    wet(d) {
        const row = this.row(d.step);
        return !!row && !DRY[d.column].includes(this.shelf[row]);
    }

    beat() {
        const hit = this.drips.find((d) => this.wet(d));
        if (hit) {
            this.miss([`awake-${this.row(hit.step)}-${hit.column}`]);
            return;
        }
        for (const d of this.drips) {
            if (this.row(d.step)) this.point();
            d.step++;
        }
        if (this.drips.length) this.sounds.push('tick');
        this.drips = this.drips.filter((d) => d.step <= LOWEST);
        this.drip();
    }

    drip() {
        this.since++;
        // Every drip falls at one speed, so two beats between them is two beats at each shelf.
        if (this.rest-- > 0 || this.since < 2 || this.drips.length >= this.crowd(1, 5)) return;
        this.drips.push({ column: Math.floor(this.rng() * COLUMNS.length), step: 0 });
        this.since = 0;
        this.rest = Math.floor(this.rng() * 5);
    }

    button(b) {
        const row = b[0];
        this.shelf[row] = Math.max(0, Math.min(2, this.shelf[row] + (b[1] === 'l' ? -1 : 1)));
    }

    lit() {
        const [, wetRow, wetColumn] = this.missed[0]?.split('-') ?? [];
        const cats = ['u', 'l'].flatMap((row) => [`shelf-${row}-${this.shelf[row]}`,
            ...[this.shelf[row], this.shelf[row] + 2].filter((c) => !(row === wetRow && c === +wetColumn)).map((c) => `cat-${row}-${c}`)]);
        return [...cats, ...(this.hold > 0 ? [] : this.drips.map((d) => `drip-${d.column}-${d.step}`))];
    }

    advise() {
        const needs = ['u', 'l'].map((row) => {
            const at = row === 'u' ? UPPER : LOWEST;
            const next = this.drips.filter((d) => d.step <= at).sort((a, b) => b.step - a.step)[0];
            if (!next || DRY[next.column].includes(this.shelf[row])) return null;
            const to = [...DRY[next.column]].sort((a, b) => Math.abs(a - this.shelf[row]) - Math.abs(b - this.shelf[row]))[0];
            return { wait: at - next.step, button: row + (to < this.shelf[row] ? 'l' : 'r') };
        }).filter(Boolean).sort((a, b) => a.wait - b.wait);
        return needs[0]?.button ?? null;
    }
}

const drop = (x, y) => ink(`M${x} ${y - 14}C${x + 5} ${y - 5} ${x + 9} ${y - 1} ${x + 9} ${y + 4}A9 9 0 0 1 ${x - 9} ${y + 4}C${x - 9} ${y - 1} ${x - 5} ${y - 5} ${x} ${y - 14}Z`)
    + gap(`M${x - 5} ${y + 2}h3c0 3 1 4 3 5l-1 2c-4-1-5-4-5-7Z`);

/** A cat curled up asleep, lying on y. */
const asleep = (x, y) => `<g transform="translate(${x} ${y})">`
    + ink('M-36 0C-42-16-30-30-10-30 4-30 12-28 18-24L20-32 27-26 35-30 36-20C40-14 38-2 30 0Z')
    + gap('M17-15C19-12 22-12 24-15L25-14C23-10 18-10 16-14ZM28-15C30-12 33-12 35-15L36-14C34-10 29-10 27-14Z')
    + ink('M24-9h4l-2 2.500Z') + gap('M-30-6C-20-10-4-10 8-4L7-2C-4-7-19-7-29-3.500Z')
    + gap('M-20-28L-16-19-13-19-16-29ZM-9-29.500L-6-20-3-20-5-30Z') + '</g>';

/** The same cat, bolt upright and wet. */
const awake = (x, y) => `<g transform="translate(${x} ${y})">`
    + ink('M-20 0C-26-20-14-34-12-40-18-46-20-56-16-64L-18-76-7-69H7L18-76 16-64C20-56 18-46 12-40 14-34 26-20 20 0Z')
    + gap('M-12-61a5 5 0 1 0 10 0 5 5 0 1 0-10 0ZM2-61a5 5 0 1 0 10 0 5 5 0 1 0-10 0Z')
    + ink('M-9-61a2 2 0 1 0 4 0 2 2 0 1 0-4 0ZM5-61a2 2 0 1 0 4 0 2 2 0 1 0-4 0Z') + gap('M-5-51H5L3-44H-3Z')
    + line([[-22, -28], [-32, -34]], 4) + line([[22, -28], [32, -34]], 4) + line([[-24, -12], [-35, -13]], 4) + line([[24, -12], [35, -13]], 4)
    + line([[-26, -64], [-34, -72]], 3) + line([[26, -64], [34, -72]], 3) + '</g>';

function art() {
    const segments = {};
    const floors = { u: 252, l: LOWER + 240 };
    for (const [row, y] of Object.entries(floors)) {
        COLUMNS.forEach((x, c) => {
            segments[`cat-${row}-${c}`] = asleep(x, y);
            segments[`awake-${row}-${c}`] = awake(x, y);
        });
        for (let s = 0; s < 3; s++) {
            const [from, to] = [COLUMNS[s] - 44, COLUMNS[s + 2] + 44];
            segments[`shelf-${row}-${s}`] = ink(`M${from} ${y + 1}H${to}V${y + 8}H${from}Z`) + gap(`M${from + 8} ${y + 3.5}h60v2h-60zM${to - 68} ${y + 3.5}h60v2h-60z`);
        }
    }
    COLUMNS.forEach((x, c) => FALLS.forEach((y, step) => { segments[`drip-${c}-${step}`] = drop(x, y); }));

    const g = LOWER;
    const rail = (y) => path(`M18 ${y + 13}H462`, 'none', '#8a6a4c', 6) + [30, 450].map((x) => path(`M${x} ${y + 13}V${y + 40}`, 'none', '#8a6a4c', 8)).join('');
    const print = `
        <rect width="480" height="612" fill="#d9d3ea"/>
        ${path('M0 0H480V58H0Z', '#6b6288')}${path('M0 48H480V58H0Z', '#564e70')}
        ${path('M18 3H116V43H18Z', '#d9d3ea')}${path('M360 3H452V43H360Z', '#d9d3ea')}
        ${COLUMNS.map((x) => path(`M${x - 18} 48L${x - 6} 41 ${x + 5} 47 ${x + 17} 40 ${x + 12} 58 ${x} 64 ${x - 10} 58Z`, '#3f3955')).join('')}
        ${path('M178 92H302V176H178Z', '#f3efe3')}${path('M186 100H294V168H186Z', '#4f5f92')}${ellipse(266, 124, 13, 13, '#f3e7a8')}${ellipse(260, 121, 12, 12, '#4f5f92')}
        ${path('M240 100V168M186 134H294', 'none', '#f3efe3', 4)}
        ${rail(252)}${path('M0 288H480V300H0Z', '#a88f78')}
        ${path(`M44 ${g + 60}H128V${g + 160}H44Z`, '#c5bddc')}${path(`M54 ${g + 70}H118V${g + 150}H54Z`, '#e3a7a0')}
        ${path(`M360 ${g + 48}H430V${g + 130}H360Z`, '#c5bddc')}${path(`M368 ${g + 56}H422V${g + 122}H368Z`, '#9cc0b0')}
        ${rail(g + 240)}${path(`M0 ${g + 278}H480V${g + 300}H0Z`, '#a88f78')}`;
    return { print, segments, score: [26, 8], misses: [366, 9] };
}

export default {
    id: 'forty-winks',
    name: 'Forty Winks',
    tagline: 'Four sleeping cats, two sliding shelves and a very leaky roof.',
    like: { name: 'Rain Shower', year: 1983 },
    screens: 2,
    pad: 'rows',
    plate: '#6a5b9a',
    missMark: `<g transform="translate(12 28) scale(0.36)">${awake(0, 0)}</g>`,
    how: [
        'The upper buttons slide the upper shelf left and right, the lower buttons the lower one.',
        'Let every drip fall past the cats. It has to miss the upper pair and then the lower pair, and scores 1 each time.',
        'A drip in the middle only gets past when the shelf is in the middle too.',
        'Wake a wet cat and that’s a miss. Three misses end the game.',
    ],
    games: { a: 'A light shower', b: 'A downpour' },
    still: ['shelf-u-2', 'cat-u-2', 'cat-u-4', 'shelf-l-1', 'cat-l-1', 'cat-l-3', 'drip-3-4', 'drip-1-2', 'drip-2-6'],
    create: (options) => new FortyWinks(options),
    art,
};
