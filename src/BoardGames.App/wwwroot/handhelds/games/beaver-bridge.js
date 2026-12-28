import { Game, reachable } from '../rules.js';
import { ink, gap, ellipse, line, limb, path } from '../lcd.js';

// Two footbridges with two gaps in each. Sheep cross the upper one to the right and the lower one to the left.
const DECK = { u: 122, l: 230 };
const GAPS = { l: 160, r: 320 };
const LAST = 10;
const GAP_AT = [3, 7];

const placeOf = (row, step) => row + ((step === GAP_AT[0]) === (row === 'u') ? 'l' : 'r');

class BeaverBridge extends Game {
    constructor(options) {
        super(options);
        this.corner = 'ul';
        this.restart();
    }

    restart() {
        this.sheep = [];
        this.rest = 1;
    }

    beatMs() { return this.pace(420, 130); }

    needs(row, step) {
        return GAP_AT.filter((g) => g >= step).map((g) => ({ at: g - step, place: placeOf(row, g) }));
    }

    beat() {
        const fallen = this.sheep.find((s) => GAP_AT.includes(s.step) && !s.safe);
        if (fallen) {
            this.miss([`splash-${placeOf(fallen.row, fallen.step)}`]);
            return;
        }
        for (const s of this.sheep) { s.step++; s.safe = false; }
        if (this.sheep.length) this.sounds.push('tick');
        this.sheep = this.sheep.filter((s) => s.step <= LAST);
        this.arrive();
        this.support();
    }

    arrive() {
        if (this.rest-- > 0 || this.sheep.length >= this.crowd(2, 6)) return;
        const coming = this.sheep.flatMap((s) => this.needs(s.row, s.step));
        const rows = ['u', 'l'].filter((row) => !this.sheep.some((s) => s.row === row && s.step < 2)
            && reachable(coming, this.needs(row, 0), 2));
        if (rows.length === 0) return;
        this.sheep.push({ row: this.pick(rows), step: 0, safe: false });
        this.rest = 1 + Math.floor(this.rng() * 4);
    }

    /** A sheep over the gap is safe once the plank has been under it. */
    support() {
        for (const s of this.sheep) {
            if (s.safe || !GAP_AT.includes(s.step) || placeOf(s.row, s.step) !== this.corner) continue;
            s.safe = true;
            this.point();
        }
    }

    button(b) {
        this.corner = b;
        this.support();
    }

    lit() {
        const fell = this.missed[0]?.slice(-2);
        const crossing = this.sheep.filter((s) => !(fell && GAP_AT.includes(s.step) && placeOf(s.row, s.step) === fell));
        return [`beaver-${this.corner}`, ...crossing.map((s) => `sheep-${s.row}-${s.step}`)];
    }

    advise() {
        const next = this.sheep.flatMap((s) => this.needs(s.row, s.safe ? s.step + 1 : s.step)).sort((a, b) => a.at - b.at)[0];
        return !next || next.place === this.corner ? null : next.place;
    }
}

/** A sheep walking right, its feet at y; flip -1 walks left. */
function sheep(x, y, flip, stride) {
    const legs = stride
        ? line([[-8, -12], [-12, -2]], 4) + line([[-3, -12], [-1, -2]], 4) + line([[6, -12], [4, -2]], 4) + line([[9, -12], [13, -2]], 4)
        : line([[-8, -12], [-7, -2]], 4) + line([[-3, -12], [-6, -2]], 4) + line([[6, -12], [8, -2]], 4) + line([[10, -12], [7, -2]], 4);
    return `<g transform="translate(${x} ${y}) scale(${flip} 1)">` + legs
        + ink('M-15-16C-20-22-14-30-9-29-7-36 2-36 4-31 10-35 16-29 13-24 17-18 12-11 6-13 2-8-6-8-8-12-13-10-17-12-15-16Z')
        + gap('M-9-22C-6-26-2-24-3-20L-5-20C-5-22-7-22-8-20ZM1-20C4-24 8-22 7-18L5-18C5-20 3-20 2-18Z')
        + ink('M10-34C16-38 23-34 23-29 25-26 23-22 19-22 13-22 9-28 10-34Z') + ink('M12-34L5-35 9-30Z') + gap('M16-31h3v3h-3z') + '</g>';
}

function beaver(x, deck) {
    return `<g transform="translate(${x} ${deck})">`
        + ink('M-26-1H26V6H-26Z') + gap('M-20 1h14v1.5h-14zM2 2.5h16v1.5H2z')
        + limb([[-12, 34], [-22, 24], [-19, 8]], 6) + limb([[12, 34], [22, 24], [19, 8]], 6)
        + ink('M-13 22C-13 12-7 9 0 9 7 9 13 12 13 22 13 30 17 40 15 50H-15C-17 40-13 30-13 22Z')
        + ink('M-14 13a4 4 0 1 1 6-3ZM14 13a4 4 0 1 0-6-3Z')
        + gap('M-8 17h4v4h-4zM4 17h4v4H4zM-4 27h3.5v6H-4zM0.5 27H4v6H0.5z') + ink('M-4 22H4L0 26Z')
        + gap('M-8 38C-4 36 4 36 8 38L9 47H-9Z')
        + ink('M14 48C24 36 36 38 38 46 34 52 22 54 14 52Z') + '</g>';
}

function art() {
    const segments = {};
    for (const row of ['u', 'l']) {
        for (let step = 0; step <= LAST; step++) {
            const x = 40 + step * 40;
            segments[`sheep-${row}-${step}`] = sheep(row === 'u' ? x : 480 - x, DECK[row], row === 'u' ? 1 : -1, step % 2 === 0);
        }
        for (const side of ['l', 'r']) {
            const [x, y] = [GAPS[side], DECK[row]];
            segments[`beaver-${row}${side}`] = beaver(x, y);
            segments[`splash-${row}${side}`] = `<g transform="translate(${x} ${y + 34}) rotate(180)">`
                + line([[-8, -2], [-12, 10]], 4) + line([[-2, -2], [-1, 11]], 4) + line([[5, -2], [8, 10]], 4)
                + ink('M-15-4C-17-12-8-16 0-15 10-16 17-10 14-3 8 3-10 3-15-4Z') + '</g>'
                + ink(`M${x - 30} ${y + 54}C${x - 24} ${y + 42} ${x - 20} ${y + 42} ${x - 16} ${y + 52}C${x - 8} ${y + 58} ${x + 8} ${y + 58} ${x + 16} ${y + 52}C${x + 20} ${y + 42} ${x + 24} ${y + 42} ${x + 30} ${y + 54}C${x + 12} ${y + 64} ${x - 12} ${y + 64} ${x - 30} ${y + 54}Z`);
        }
    }
    const planks = (y) => [[0, 134], [186, 294], [346, 480]].map(([a, b]) => path(`M${a} ${y}H${b}V${y + 8}H${a}Z`, '#a9774a')
        + path(`M${a} ${y + 8}H${b}V${y + 11}H${a}Z`, '#7d5433')).join('')
        + [128, 192, 288, 352].map((x) => path(`M${x - 4} ${y + 11}H${x + 4}V${y + 58}H${x - 4}Z`, '#8a5f3c')).join('');
    const water = (y, h) => `<rect y="${y}" width="480" height="${h}" fill="#7fb4c9"/>`
        + [30, 104, 230, 262, 392, 446].map((x) => path(`M${x - 14} ${y + 12}q7-6 14 0t14 0`, 'none', '#a9d2df', 3)).join('');
    const print = `
        <rect width="480" height="300" fill="#dcecd6"/>
        ${path('M0 108C80 62 150 84 230 74 320 60 400 88 480 66V122H0Z', '#b5d3a2')}
        ${ellipse(424, 26, 20, 20, '#f6e6a2')}
        ${water(162, 26)}${path('M0 186C120 178 360 194 480 184V232H0Z', '#a3c78d')}${water(270, 30)}
        ${planks(DECK.u)}${planks(DECK.l)}`;
    return { print, segments, score: [18, 14], misses: [196, 14] };
}

export default {
    id: 'beaver-bridge',
    name: 'Beaver Bridge',
    tagline: 'Four gaps, one plank, and sheep that never look down.',
    like: { name: 'Manhole', year: 1981 },
    pad: 'corners',
    plate: '#3d7a94',
    missMark: `<g transform="translate(12 28) scale(0.6)">${sheep(0, 0, 1, true)}</g>`,
    how: [
        'Four buttons, four gaps. Press one and the beaver holds the plank up there.',
        'Have it in place while a sheep is over the gap and the sheep walks on. Every crossing scores 1.',
        'Sheep go right along the top bridge and left along the bottom one, and each has two gaps to cross.',
        'No plank, and it’s a wet sheep. Three wet sheep end the game.',
    ],
    games: { a: 'A few sheep', b: 'The whole flock, in a hurry' },
    still: ['beaver-ur', 'sheep-u-7', 'sheep-u-2', 'sheep-l-1', 'sheep-l-5', 'sheep-l-9'],
    create: (options) => new BeaverBridge(options),
    art,
};
