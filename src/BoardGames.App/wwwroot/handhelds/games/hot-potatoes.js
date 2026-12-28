import { Game } from '../rules.js';
import { ink, gap, ellipse, line, limb, path } from '../lcd.js';

// Three arcs, outside to inside. The two hands move together: at place p the left hand is under arc p and
// the right hand under arc 2 - p, so every catch on one side decides where the other hand is.
const ARCS = [
    { rx: 134, ry: 172, steps: 12 },
    { rx: 98, ry: 138, steps: 10 },
    { rx: 63, ry: 106, steps: 8 },
];
const [CX, HANDS] = [240, 200];

function spot(arc, step) {
    const { rx, ry, steps } = ARCS[arc];
    const turn = Math.PI * step / (steps - 1);
    return [CX - rx * Math.cos(turn), HANDS - ry * Math.sin(turn)];
}

class HotPotatoes extends Game {
    constructor(options) {
        super(options);
        this.hands = 1;
        this.restart();
    }

    restart() {
        const arcs = this.mode === 'b' ? [0, 1, 2] : [0, 2];
        this.potatoes = arcs.map((arc, i) => ({ arc, step: 3 + i, way: i % 2 ? -1 : 1, caught: false }));
    }

    // One potato moves each beat, so they never all jump together.
    beatMs() { return this.pace(470, 250) / this.potatoes.length; }

    landing(p) { return p.step === 0 || p.step === ARCS[p.arc].steps - 1; }
    needs(p) { return p.step === 0 ? p.arc : 2 - p.arc; }

    beat() {
        const p = this.potatoes[this.beats % this.potatoes.length];
        if (this.landing(p) && !p.caught) {
            this.miss([`splat-${p.step === 0 ? 'l' : 'r'}${p.arc}`]);
            return;
        }
        p.caught = false;
        if (this.atTop(p) && this.clash(p)) return; // it hangs in the air a moment longer
        p.step += p.way;
        this.sounds.push('tick');
        this.catch();
    }

    atTop(p) { return p.step === Math.floor(ARCS[p.arc].steps / 2); }

    /** Beats until a potato comes down, and where the hands must be for it. */
    coming(p) {
        const end = p.way > 0 ? ARCS[p.arc].steps - 1 : 0;
        const turn = (this.potatoes.indexOf(p) - this.beats % this.potatoes.length + this.potatoes.length) % this.potatoes.length;
        return { at: turn + Math.abs(end - p.step) * this.potatoes.length, needs: end === 0 ? p.arc : 2 - p.arc };
    }

    /** Whether it would land while the hands are still wanted elsewhere, for one already on its way down. */
    clash(p) {
        const mine = this.coming(p);
        const half = (q) => (q.way > 0 ? q.step > ARCS[q.arc].steps / 2 : q.step < Math.floor(ARCS[q.arc].steps / 2));
        return this.potatoes.some((q) => {
            if (q === p || q.caught || !half(q)) return false;
            const theirs = this.coming(q);
            return theirs.needs !== mine.needs && Math.abs(theirs.at - mine.at) < this.potatoes.length + 1;
        });
    }

    catch() {
        for (const p of this.potatoes) {
            if (p.caught || !this.landing(p) || this.needs(p) !== this.hands) continue;
            p.caught = true;
            p.way = p.step === 0 ? 1 : -1;
            this.point();
        }
    }

    button(b) {
        this.hands = Math.max(0, Math.min(2, this.hands + (b === 'left' ? -1 : 1)));
        this.catch();
    }

    lit() {
        const falling = this.hold > 0 ? [] : this.potatoes.map((p) => `potato-${p.arc}-${p.step}`);
        return ['cook', `arms-${this.hands}`, ...falling];
    }

    advise() {
        const due = this.potatoes.filter((p) => !p.caught).map((p) => {
            const end = p.way > 0 ? ARCS[p.arc].steps - 1 : 0;
            return { left: Math.abs(end - p.step), needs: end === 0 ? p.arc : 2 - p.arc };
        }).sort((a, b) => a.left - b.left)[0];
        if (!due || due.left > 3 || due.needs === this.hands) return null;
        return due.needs < this.hands ? 'left' : 'right';
    }
}

function potato([x, y], turn) {
    return `<g transform="translate(${x.toFixed(1)} ${y.toFixed(1)}) rotate(${turn})">`
        + ink('M-13 1C-14-8-5-11 2-10 10-10 15-4 13 3 11 10 3 11-4 10-10 9-13 6-13 1Z')
        + gap('M-6-4h3v2h-3zM3-5h3v2h-3zM-1 3h3v2h-3z') + '</g>';
}

function art() {
    const segments = {};
    ARCS.forEach((arc, a) => {
        for (let s = 0; s < arc.steps; s++) segments[`potato-${a}-${s}`] = potato(spot(a, s), s * 40);
        for (const [side, sign] of [['l', -1], ['r', 1]]) {
            const x = CX + sign * arc.rx;
            segments[`splat-${side}${a}`] = `<g transform="translate(${x} 262)">`
                + ink('M-18 4C-20-4-12-6-9-3-7-10 1-9 2-4 7-9 14-7 12-1 19-2 20 4 16 5Z')
                + line([[-14, -10], [-19, -17]], 3) + line([[0, -13], [0, -22]], 3) + line([[14, -10], [19, -17]], 3) + '</g>';
        }
    });
    // The cook: scarf, hat and apron. The arms are three poses of their own.
    segments.cook = ink('M218 141C216 128 226 122 240 122 254 122 264 128 262 141 262 156 253 164 240 164 227 164 218 156 218 141Z')
        + ink('M208 134C214 128 224 128 226 120 228 110 252 110 254 120 256 128 266 128 272 134 262 139 218 139 208 134Z')
        + gap('M229 143h6v7h-6zM245 143h6v7h-6z') + gap('M231 155C236 160 244 160 249 155L247 153C243 156 237 156 233 153Z')
        + ink('M222 168C230 172 250 172 258 168L266 228C252 234 228 234 214 228Z')
        + gap('M229 184h22l4 36h-30z') + ink('M235 198h10v9h-10z')
        + ink('M222 232h14v20h-22c0-6 3-8 8-9zM244 232h14v11c5 1 8 3 8 9h-22z');
    for (let p = 0; p < 3; p++) {
        const l = CX - ARCS[p].rx, r = CX + ARCS[2 - p].rx;
        const mitt = (x, flip) => `<g transform="translate(${x} 217) scale(${flip} 1)">`
            + ink('M-17-6C-17 6-10 11 0 11 10 11 17 6 17-6L12-7C10 1 6 3 0 3-6 3-10 1-12-7Z') + '</g>';
        segments[`arms-${p}`] = limb([[224, 178], [(224 + l) / 2 + 4, 224], [l + 6, 226]], 9) + mitt(l, 1)
            + limb([[256, 178], [(256 + r) / 2 - 4, 224], [r - 6, 226]], 9) + mitt(r, -1);
    }

    const print = `
        <rect width="480" height="300" fill="#f6d9b4"/>
        ${ellipse(240, 330, 330, 190, '#f2c892')}
        ${ellipse(396, 66, 24, 24, '#fbeed0')}
        ${path('M0 214L70 150 128 208 180 176 226 214Z', '#d8b58a')}
        ${path('M270 214L330 164 372 200 420 148 480 206V214Z', '#d8b58a')}
        <rect y="212" width="480" height="88" fill="#b9c48a"/>
        ${path('M20 226L62 160 104 226Z', '#d9775a')}${path('M62 160L74 226H50Z', '#a94f3b')}
        ${path('M388 226L424 172 460 226Z', '#6f9fa8')}${path('M424 172L434 226H414Z', '#4c7780')}
        ${path('M0 252C80 240 400 240 480 252V300H0Z', '#a3b073')}
        <g stroke="#8a5a3a" stroke-width="7" stroke-linecap="round"><path d="M222 284L262 270M260 284L220 270"/></g>
        ${path('M241 246C250 256 259 262 254 273 249 281 232 281 227 273 223 264 236 260 241 246Z', '#e8843c')}
        ${path('M241 260C246 266 249 270 246 275 243 279 238 279 235 275 233 270 239 267 241 260Z', '#f8cf5c')}`;
    return { print, segments, score: [18, 16], misses: [366, 16] };
}

export default {
    id: 'hot-potatoes',
    name: 'Hot Potatoes',
    tagline: 'Keep the campfire potatoes in the air, one hand to the next.',
    like: { name: 'Ball', year: 1980 },
    plate: '#b9573a',
    missMark: potato([12, 15], 20),
    how: [
        'Move your hands left and right. They move together: reach out on one side and you pull in on the other.',
        'Be under each potato when it comes down and it is tossed straight back. Every catch scores 1.',
        'Drop one and that is a miss. Three misses end the game.',
    ],
    games: { a: 'Two potatoes', b: 'Three potatoes' },
    still: ['cook', 'arms-0', 'potato-0-3', 'potato-1-6', 'potato-2-7'],
    create: (options) => new HotPotatoes(options),
    art,
};
