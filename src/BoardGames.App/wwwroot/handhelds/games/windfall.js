import { Game, reachable } from '../rules.js';
import { ink, gap, ellipse, limb, line, path } from '../lcd.js';

const CORNERS = ['ul', 'll', 'ur', 'lr'];
const ROLL = 5;

class Windfall extends Game {
    constructor(options) {
        super(options);
        this.corner = 'll';
        this.crow = 0;
        this.resting = this.mode === 'b' ? null : 'lr';
        this.restart();
    }

    restart() {
        this.apples = [];
        this.rest = 1;
        // In game A one gutter is always empty; which one changes after a miss.
        if (this.mode !== 'b' && this.misses > 0) this.resting = this.pick(CORNERS.filter((c) => c !== this.resting));
    }

    // The gutters take turns, so two apples never reach the end together.
    beatMs() { return this.pace(205, 54); }

    due(apple) {
        const turn = CORNERS.indexOf(apple.corner);
        const wait = ((turn - this.beats % 4) + 4) % 4 || 4;
        return wait + (ROLL - 1 - apple.step) * 4;
    }

    beat() {
        const corner = CORNERS[this.beats % 4];
        const last = this.apples.find((a) => a.corner === corner && a.step === ROLL);
        if (last) {
            const eaten = this.crow > 0;
            this.miss([`${eaten ? 'peck' : 'squash'}-${corner[1]}`, ...(eaten ? [] : ['bruise-' + corner[1]])], eaten ? 0.5 : 1);
            return;
        }
        let moved = false;
        for (const a of this.apples) if (a.corner === corner) { a.step++; moved = true; }
        if (moved) this.sounds.push('tick');
        if (this.crow > 0) this.crow--;
        else if (this.rng() < 0.012) this.crow = 28;
        this.drop();
        this.catch();
    }

    drop() {
        if (this.rest-- > 0 || this.apples.length >= this.crowd(1, 7)) return;
        const corner = this.pick(CORNERS.filter((c) => c !== this.resting));
        const apple = { corner, step: 0 };
        if (this.apples.some((a) => a.corner === corner && a.step === 0)) return;
        const coming = this.apples.map((a) => ({ at: this.due(a), place: a.corner }));
        if (!reachable(coming, [{ at: this.due(apple), place: corner }], 3)) return;
        this.apples.push(apple);
        this.rest = 2 + Math.floor(this.rng() * 5);
    }

    catch() {
        const before = this.apples.length;
        this.apples = this.apples.filter((a) => a.step < ROLL || a.corner !== this.corner);
        if (this.apples.length < before) this.point();
    }

    button(b) {
        this.corner = b;
        this.catch();
    }

    lit() {
        const rolling = this.hold > 0 ? [] : this.apples.map((a) => `apple-${a.corner}-${Math.min(a.step, ROLL)}`);
        const crow = this.crow > 0 && !this.missed.some((m) => m.startsWith('peck')) ? ['crow'] : [];
        return [`body-${this.corner[1]}`, `basket-${this.corner}`, ...rolling, ...crow];
    }

    advise() {
        const next = [...this.apples].sort((a, b) => this.due(a) - this.due(b))[0];
        return !next || next.corner === this.corner ? null : next.corner;
    }
}

const mirror = (body) => `<g transform="translate(480 0) scale(-1 1)">${body}</g>`;

function apple(x, y, turn) {
    return `<g transform="translate(${x} ${y}) rotate(${turn})">`
        + ink('M0-7C5-12 13-8 12 0 11 8 5 12 0 9-5 12-11 8-12 0-13-8-5-12 0-7Z')
        + ink('M-1-8C-1-12 1-15 4-16L6-14C3-13 2-11 2-8Z') + gap('M-8-3C-8-6-6-7-4-7L-4-5C-6-5-6-4-6-2Z') + '</g>';
}

function art() {
    const segments = {};
    // The left half is drawn and the right half mirrored.
    const y0 = { u: 72, l: 156 };
    for (const row of ['u', 'l']) {
        for (let s = 0; s <= ROLL; s++) {
            const [x, y] = s < ROLL ? [28 + s * 29, y0[row] + s * 10] : [172, y0[row] + 66];
            const a = apple(x, y, s * 70);
            segments[`apple-${row}l-${s}`] = a;
            segments[`apple-${row}r-${s}`] = mirror(a);
        }
        const by = y0[row] + 74;
        const basket = ink(`M150 ${by}H194L188 ${by + 26}H156Z`)
            + gap(`M157 ${by + 6}h31l-1 4h-29zM159 ${by + 15}h27l-1 4h-25z`)
            + limb([[214, 188], [204, row === 'u' ? 172 : 214], [192, by + 10]], 8);
        segments[`basket-${row}l`] = basket;
        segments[`basket-${row}r`] = mirror(basket);
    }
    // A hedgehog in wellingtons, seen from the side.
    const body = ink('M222 176C218 150 236 134 256 138L262 128 266 140 278 134 276 147 289 146 282 158 294 163 283 171 293 181 280 184 286 196 273 196 275 209 262 206C258 214 232 216 226 206 220 198 222 186 222 176Z')
        + gap('M226 178C224 162 234 150 246 150 250 158 248 170 240 180 236 184 230 184 226 178Z')
        + ink('M214 170a5 5 0 1 0 10 0 5 5 0 1 0-10 0Z') + ink('M233 163a3 3 0 1 0 6 0 3 3 0 1 0-6 0Z')
        + ink('M230 212h12v24h4v10h-24c0-7 3-9 8-10zM252 212h12v24h4v10h-24c0-7 3-9 8-10z');
    segments['body-l'] = body;
    segments['body-r'] = mirror(body);
    const squash = apple(122, 262, 160) + line([[100, 252], [92, 245]], 3) + line([[144, 252], [152, 245]], 3);
    segments['squash-l'] = squash;
    segments['squash-r'] = mirror(squash);
    const bruise = line([[122, 240], [122, 230]], 3) + line([[108, 243], [103, 235]], 3) + line([[136, 243], [141, 235]], 3);
    segments['bruise-l'] = bruise;
    segments['bruise-r'] = mirror(bruise);
    const bird = (x, y) => `<g transform="translate(${x} ${y})">`
        + ink('M-20 10C-14-2-6-8 4-8 4-16 10-20 17-19 23-18 26-14 26-10L36-6 25-4C23 6 12 13 0 13L-22 17Z')
        + gap('M15-13h4v4h-4z') + gap('M-8 2C0-1 6-1 11 0 6 6-2 8-8 6Z') + ink('M0 12h3v9h-3zM8 11h3v10h-3z') + '</g>';
    segments.crow = bird(236, 63);
    segments['peck-l'] = bird(76, 252) + apple(124, 262, 20);
    segments['peck-r'] = mirror(segments['peck-l']);

    const side = `
        ${path('M0 300V20C12 70 14 220 24 300Z', '#a5805c')}
        ${ellipse(0, 26, 62, 44, '#8dbb7f')}${ellipse(40, 58, 30, 18, '#7fae72')}${ellipse(6, 120, 28, 22, '#7fae72')}
        ${[[22, 22], [44, 40], [8, 50], [10, 118]].map(([x, y]) => ellipse(x, y, 5, 5, '#d2604f')).join('')}
        ${path('M12 84L152 132V139L12 91Z', '#8f98a3')}${path('M12 168L152 216V223L12 175Z', '#8f98a3')}
        ${path('M60 104V150M60 190V280', 'none', '#b7bec6', 5)}${path('M120 124V194M120 208V280', 'none', '#b7bec6', 5)}`;
    const print = `
        <rect width="480" height="300" fill="#e3ead0"/>
        ${ellipse(240, 250, 250, 70, '#d2deb6')}
        <rect y="272" width="480" height="28" fill="#a9c187"/>
        ${path('M150 86L240 26 330 86V90H150Z', '#c46a55')}${path('M168 90H312V272H168Z', '#e9c9a4')}
        ${path('M180 100V272M204 100V272M228 100V272M252 100V272M276 100V272M300 100V272', 'none', '#dbb78d', 2)}
        ${path('M208 54H272V88H208Z', '#f6ead0')}
        ${side}${mirror(side)}`;
    return { print, segments, score: [84, 14], misses: [312, 14] };
}

export default {
    id: 'windfall',
    name: 'Windfall',
    tagline: 'Apples roll down four gutters. One hedgehog, one basket.',
    like: { name: 'Egg', year: 1981 },
    pad: 'corners',
    plate: '#a8443a',
    missMark: `<g transform="scale(0.95)">${apple(12, 16, 0)}</g>`,
    how: [
        'Four buttons, four gutters. Press one and the basket goes straight there.',
        'Catch each apple as it drops off the end. Every apple scores 1.',
        'A dropped apple is a miss, but only half a miss if the crow is watching: it eats the evidence. Three misses end the game.',
    ],
    games: { a: 'Three gutters at a time', b: 'All four' },
    still: ['body-l', 'basket-ul', 'apple-ul-4', 'apple-ll-1', 'apple-ur-2', 'apple-lr-3', 'crow'],
    create: (options) => new Windfall(options),
    art,
};
