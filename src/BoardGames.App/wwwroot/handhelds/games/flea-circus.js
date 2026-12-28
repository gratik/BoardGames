import { Game, reachable } from '../rules.js';
import { ink, gap, ellipse, limb, line, path } from '../lcd.js';

const PLACES = [130, 240, 350];
const GROUND = 206;
// The spots of a leap, as shares of its width and heights on the screen: a low one is quick, a high one slow.
const LEAPS = {
    low: [[0.33, 164], [0.67, 164]],
    high: [[0.14, 126], [0.37, 90], [0.65, 90], [0.87, 126]],
};
// The four gaps to leap, with a dog at each end. The dogs' backs are places -1 and 3.
const GAPS = [[40, 130], [130, 240], [240, 350], [350, 440]];

class FleaCircus extends Game {
    constructor(options) {
        super(options);
        this.cushion = 1;
        this.restart();
    }

    restart() {
        this.fleas = [];
        this.rest = 2;
        this.home = 0;
        this.from = this.side();
    }

    beatMs() { return this.pace(490, 150); }

    side() { return this.mode === 'b' && this.rng() < 0.5 ? 3 : -1; }

    /** Every spot from one dog to the other, or back to the same one after a turn or two. */
    route(from) {
        const path = [];
        let turns = this.mode === 'b' ? this.pick([0, 0, 1, 2]) : 0;
        let at = from, way = from < 0 ? 1 : -1;
        do {
            const leap = this.pick(['low', 'high']);
            const spots = LEAPS[leap].map((_, i) => `flea-${way > 0 ? at + 1 : at}-${leap}-${i}`);
            path.push(...(way > 0 ? spots : spots.reverse()).map((id) => ({ id })));
            at += way;
            if (at < 0 || at > 2) break;
            path.push({ id: `land-${at}`, place: at });
            if (turns > 0 && this.rng() < 0.5) { turns--; way = -way; }
        } while (true);
        return path;
    }

    landings(path, step) {
        return path.flatMap((s, i) => (s.place === undefined || i < step ? [] : [{ at: i - step, place: s.place }]));
    }

    beat() {
        const lost = this.fleas.find((f) => f.path[f.step].place !== undefined && !f.caught);
        if (lost) { this.miss([`itch-${lost.path[lost.step].place}`]); return; }
        for (const f of this.fleas) { f.step++; f.caught = false; }
        const home = this.fleas.filter((f) => f.step >= f.path.length);
        this.fleas = this.fleas.filter((f) => f.step < f.path.length);
        this.home = Math.max(0, this.home - 1);
        if (home.length) { this.home = 2; this.point(2 * home.length, 'home'); } else this.sounds.push('tick');
        this.leap();
        this.catch();
    }

    leap() {
        if (this.rest-- > 0 || this.fleas.length >= this.crowd(1, 4)) return;
        const coming = this.fleas.flatMap((f) => this.landings(f.path, f.step));
        for (let tries = 0; tries < 4; tries++) {
            const path = this.route(this.from);
            if (!reachable(coming, this.landings(path, 0), this.score < 100 ? 3 : 2)) continue;
            this.fleas.push({ path, step: 0, caught: false });
            this.rest = 2 + Math.floor(this.rng() * 5);
            this.from = this.side();
            return;
        }
    }

    catch() {
        for (const f of this.fleas) {
            if (f.caught || f.path[f.step].place !== this.cushion) continue;
            f.caught = true;
            this.point();
        }
    }

    button(b) {
        this.cushion = Math.max(0, Math.min(2, this.cushion + (b === 'left' ? -1 : 1)));
        this.catch();
    }

    lit() {
        const leaping = this.hold > 0 ? [] : this.fleas.map((f) => f.path[f.step].id);
        return [`mouse-${this.cushion}`, ...leaping, ...(this.rest <= 1 ? [`ready-${this.from < 0 ? 'l' : 'r'}`] : []), ...(this.home ? ['cheer'] : [])];
    }

    advise() {
        const next = this.fleas.flatMap((f) => this.landings(f.path, f.caught ? f.step + 1 : f.step)).sort((a, b) => a.at - b.at)[0];
        if (!next || next.place === this.cushion) return null;
        return next.place < this.cushion ? 'left' : 'right';
    }
}

/** A flea in a ruff, legs tucked in or stretched out. */
function flea(x, y, turn, stretched, size = 0.8) {
    const legs = stretched
        ? limb([[-4, 5], [-10, 10], [-16, 6]], 2) + limb([[4, 6], [2, 13], [-5, 15]], 2) + limb([[7, 4], [12, 9], [17, 6]], 2)
        : limb([[-5, 5], [-13, 3], [-9, 12]], 2) + limb([[1, 7], [-3, 12], [2, 14]], 2) + limb([[6, 5], [11, 9], [8, 13]], 2);
    return `<g transform="translate(${x} ${y}) rotate(${turn}) scale(${size})">` + legs
        + ink('M-12-1C-12-9-4-12 3-10 7-9 9-5 9 0 9 6 3 9-3 8-9 8-12 5-12-1Z') + gap('M-7-7L-5-8C-3-3-3 2-5 6L-7 5C-5 2-5-3-7-7ZM-1-9L1-9C3-4 3 3 1 7L-1 7C1 3 1-4-1-9Z')
        + ink('M8-9C14-12 20-8 19-2 18 3 12 4 8 2Z') + gap('M12.5-5a2 2 0 1 1 4 0 2 2 0 1 1-4 0Z') + limb([[15, -9], [17, -15], [22, -15]], 1.6) + '</g>';
}

/** The ringmaster, a mouse in a top hat, with the cushion over its head. */
function mouse(x) {
    return `<g transform="translate(${x} 0)">`
        + ink('M-24 217C-26 212 26 212 24 217 27 224 24 227 20 226H-20C-24 227-27 224-24 217Z') + gap('M-20 218.500h40v1.600h-40z') + ink('M-29 214a3 3 0 1 1 6 0 3 3 0 1 1-6 0ZM23 214a3 3 0 1 1 6 0 3 3 0 1 1-6 0Z')
        + limb([[-7, 256], [-22, 250], [-17, 227]], 4) + limb([[7, 256], [22, 250], [17, 227]], 4)
        + ink('M-6 230H6V239H10V241H-10V239H-6Z') + gap('M-6 235.500H6V237H-6Z')
        + ink('M-15 241a5 5 0 1 1 10 0 5 5 0 1 1-10 0ZM5 241a5 5 0 1 1 10 0 5 5 0 1 1-10 0Z') + ink('M-8 241H8C9 248 5 253 0 254-5 253-9 248-8 241Z')
        + gap('M-5 245a1.7 1.7 0 1 1 3.4 0 1.7 1.7 0 1 1-3.4 0ZM1.6 245a1.7 1.7 0 1 1 3.4 0 1.7 1.7 0 1 1-3.4 0ZM-1.5 249.500h3L0 251.500Z')
        + ink('M-7 254H7L10 268H-10Z') + gap('M-3 255L0 258 3 255 3 261 0 258-3 261Z') + ink('M-8 268h6v6h-9c0-3 1-5 3-6ZM2 268h6c2 1 3 3 3 6H2Z') + '</g>';
}

/** Someone in the front row with an itch. */
function itch(x) {
    return `<g transform="translate(${x} 0)">` + ink('M-17 300C-18 286-10 280 0 280 10 280 18 286 17 300Z') + ink('M-14 284L-17 274-6 280ZM14 284L17 274 6 280Z')
        + limb([[16, 299], [29, 292], [15, 283]], 4) + line([[21, 278], [25, 272]], 2.5) + line([[26, 283], [32, 279]], 2.5) + gap('M-9 288L-3 290.5-9 293ZM9 288L3 290.5 9 293Z') + '</g>' + flea(x - 27, 291, 0, false, 0.5);
}

function art() {
    const segments = {
        'ready-l': flea(34, 165, 0, false), 'ready-r': `<g transform="translate(480 0) scale(-1 1)">${flea(34, 165, 0, false)}</g>`,
        cheer: [186, 296].map((x) => line([[x - 12, 270], [x - 16, 260]], 3) + line([[x, 268], [x, 256]], 3) + line([[x + 12, 270], [x + 16, 260]], 3)).join(''),
    };
    GAPS.forEach(([a, b], g) => {
        for (const [leap, spots] of Object.entries(LEAPS)) {
            spots.forEach(([share, y], i) => { segments[`flea-${g}-${leap}-${i}`] = flea(Math.round(a + (b - a) * share), y, (share - 0.5) * 80, i % 2 === 0); });
        }
    });
    PLACES.forEach((x, p) => { segments[`land-${p}`] = flea(x, GROUND - 6, 0, false); segments[`mouse-${p}`] = mouse(x); segments[`itch-${p}`] = itch(x); });

    const stripes = [0, 1, 2, 3, 4, 5, 6, 7].map((i) => path(`M240-60L${i * 68 - 30} 176H${i * 68 + 4}Z`, i % 2 ? '#f6dcb6' : '#f0c9a6')).join('');
    const seat = (x, c) => ellipse(x, 300, 19, 19, c);
    const print = `
        <rect width="480" height="300" fill="#f9e8cb"/>
        ${stripes}
        ${path('M0 0H480V8C450 26 420 26 400 8 380 26 340 26 320 8 300 26 260 26 240 8 220 26 180 26 160 8 140 26 100 26 80 8 60 26 20 26 0 8Z', '#e6a08c')}
        ${ellipse(240, 262, 236, 40, '#ecc98f')}${ellipse(240, 262, 214, 32, '#f3d9a8')}
        ${path('M66 176h348', 'none', '#e6b98f', 2)}
        <rect y="282" width="480" height="18" fill="#a4584b"/>
        ${seat(76, '#8a4a40')}${seat(186, '#8a4a40')}${seat(296, '#8a4a40')}${seat(406, '#8a4a40')}
        ${path('M0 180C16 170 44 172 58 184 66 200 64 232 66 262H48L44 236H18L14 262H0Z', '#b9a48c')}
        ${path('M58 186C62 170 84 170 88 186 92 192 100 194 98 202 94 210 78 212 68 206 58 202 56 194 58 186Z', '#cdbba4')}${path('M62 180C54 184 54 200 60 206 66 202 68 188 62 180Z', '#8d7963')}
        ${ellipse(82, 188, 2, 2, '#4d4238')}${ellipse(98, 199, 3.5, 3, '#4d4238')}
        ${path('M480 180C464 170 436 172 424 184 416 200 418 232 416 262H432L436 236H462L466 262H480Z', '#f4eef0')}
        ${ellipse(406, 180, 15, 14, '#f4eef0')}${path('M414 188C408 200 392 204 382 200 382 194 392 188 398 182Z', '#f4eef0')}${ellipse(417, 194, 8, 12, '#ddccd2')}
        ${ellipse(400, 185, 2, 2, '#4d4238')}${ellipse(383, 198, 3, 2.5, '#4d4238')}
        ${ellipse(424, 262, 11, 7, '#f4eef0')}${ellipse(474, 262, 11, 7, '#f4eef0')}`;
    return { print, segments, score: [18, 32], misses: [386, 32] };
}

export default {
    id: 'flea-circus',
    name: 'Flea Circus',
    tagline: 'Leaping fleas, two patient dogs and a mouse with a cushion.',
    like: { name: 'Tropical Fish', year: 1985 },
    plate: '#a04a6a',
    missMark: flea(11, 13, 0, false, 0.75),
    how: [
        'Run the cushion under the fleas as they leap from dog to dog. Every bounce scores 1.',
        'Low leaps are quick and high ones are slow. A flea that reaches a dog scores 2.',
        'Miss one and somebody in the front row starts to itch. Three misses end the game.',
    ],
    games: { a: 'From the sheepdog to the poodle', b: 'Faster, from both dogs, and some turn back' },
    still: ['ready-l', 'flea-0-low-1', 'land-1', 'mouse-1', 'flea-2-high-2', 'flea-3-high-1'],
    create: (options) => new FleaCircus(options),
    art,
};
