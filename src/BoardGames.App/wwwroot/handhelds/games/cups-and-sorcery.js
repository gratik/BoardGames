import { Game } from '../rules.js';
import { ink, gap, ellipse, limb, line, path } from '../lcd.js';

// Three arcs, outside to inside. The two hands move together: at place p the left hand is under arc p and
// the right hand under arc 2 - p.
const ARCS = [{ rx: 134, ry: 168, steps: 12 }, { rx: 98, ry: 132, steps: 10 }, { rx: 63, ry: 96, steps: 8 }];
const [CX, HANDS] = [240, 202];

function spot(arc, step) {
    const { rx, ry, steps } = ARCS[arc];
    const turn = Math.PI * step / (steps - 1);
    return [CX - rx * Math.cos(turn), HANDS - ry * Math.sin(turn)];
}

/** Catches after which another thing joins in, on which arc, and the last one in Game B only. */
const JOINS = [{ after: 0, arc: 0 }, { after: 5, arc: 1 }, { after: 15, arc: 2 }, { after: 25, arc: 0, only: 'b' }];
const NAMES = ['cup', 'ball', 'book'];

class CupsAndSorcery extends Game {
    constructor(options) {
        super(options);
        this.hands = 1;
        this.restart();
    }

    restart() {
        this.things = [];
        this.turn = 0;
        /** The cup that the raven or the cat has hold of. */
        this.held = null;
        this.join();
    }

    get forgivenAt() { return this.mode === 'b' ? [3000] : [300]; }

    /** How many have been caught. */
    get progress() { return this.mode === 'b' ? this.score / 10 : this.score; }

    // One thing moves each beat, so they never all jump together.
    beatMs() { return this.pace(470, 230) / this.things.length; }

    /** Another one joins at the top of its arc, and stays there until its fall suits the rest. */
    join() {
        const next = JOINS[this.things.length];
        if (!next || this.progress < next.after || (next.only && next.only !== this.mode)) return;
        this.things.push({ arc: next.arc, step: this.top(next), way: this.rng() < 0.5 ? -1 : 1, caught: false });
    }

    top({ arc }) { return Math.floor(ARCS[arc].steps / 2); }
    end({ arc, way }) { return way > 0 ? ARCS[arc].steps - 1 : 0; }
    landing(t) { return t.step === 0 || t.step === ARCS[t.arc].steps - 1; }
    /** Where the hands must be for the end it is flying to. */
    needs(t) { return t.way > 0 ? 2 - t.arc : t.arc; }

    beat() {
        this.turn = (this.turn + 1) % this.things.length;
        const t = this.things[this.turn];
        if (t === this.held?.cup) { this.letGo(); return; }
        if (this.landing(t) && !t.caught) {
            this.miss([`crash-${t.step === 0 ? 'l' : 'r'}${t.arc}`]);
            return;
        }
        t.caught = false;
        if (t.step === this.top(t) && this.clash(t)) return; // it hangs in the air a moment longer
        t.step += t.way;
        this.sounds.push('tick');
        this.grab(t);
        this.catch();
        this.join();
    }

    /** In Game B, the raven on the left and the cat on the right now and then catch a cup on its way down. */
    grab(t) {
        const by = t.way < 0 ? 'raven' : 'cat';
        const near = t.way < 0 ? 3 : ARCS[0].steps - 4;
        if (this.mode === 'a' || this.held || t.arc !== 0 || t.step !== near || this.rng() < 0.65) return;
        this.held = { by, cup: t, turns: 2 + Math.floor(this.rng() * 5) };
        this.sounds.push('home');
    }

    letGo() {
        if (--this.held.turns > 0 || this.clash(this.held.cup)) return;
        this.held = null;
    }

    /** Beats until a thing comes down, on its own turns. */
    due(t) {
        const n = this.things.length;
        const turn = (this.things.indexOf(t) - this.turn - 1 + n) % n;
        return turn + (Math.abs(this.end(t) - t.step) - 1) * n;
    }

    /** Whether it would land with another that is on its way down: one the hands can't reach too, or one just like it. */
    clash(t) {
        const down = (u) => (u.way > 0 ? u.step > this.top(u) : u.step < this.top(u));
        return this.things.some((u) => u !== t && u !== this.held?.cup && !u.caught && down(u)
            && (this.needs(u) !== this.needs(t) || this.end(u) === this.end(t))
            && Math.abs(this.due(u) - this.due(t)) < this.things.length + 1);
    }

    catch() {
        for (const t of this.things) {
            if (t.caught || !this.landing(t) || this.needs(t) !== this.hands) continue;
            t.caught = true;
            t.way = -t.way;
            this.point(this.mode === 'b' ? 10 : 1);
        }
    }

    button(b) {
        this.hands = Math.max(0, Math.min(2, this.hands + (b === 'left' ? -1 : 1)));
        this.catch();
    }

    lit() {
        const flying = this.missed.length ? [] : this.things.filter((t) => t !== this.held?.cup).map((t) => `${NAMES[t.arc]}-${t.step}`);
        return ['newt', `hands-${this.hands}`, ...(this.mode === 'b' ? ['raven', 'cat'] : []), ...(this.held ? [`${this.held.by}-cup`] : []), ...flying];
    }

    advise() {
        const next = this.things.filter((t) => !t.caught && t !== this.held?.cup && Math.abs(this.end(t) - t.step) <= 3)
            .sort((a, b) => this.due(a) - this.due(b))[0];
        if (!next || this.needs(next) === this.hands) return null;
        return this.needs(next) < this.hands ? 'left' : 'right';
    }
}

const at = ([x, y], body, turn = 0) => `<g transform="translate(${x.toFixed(1)} ${y.toFixed(1)}) rotate(${turn})">${body}</g>`;
const cup = ink('M-13-11H10C11-3 9 6 5 9H-8C-12 6-14-3-13-11Z') + limb([[9, -7], [19, -4], [7, 5]], 3) + ink('M-12 11H9V14H-12Z') + gap('M-9-7H6V-5H-9Z') + gap('M-5 0L-2-3 1 0-2 4Z');
const ball = ink('M-12-2a12 12 0 1 1 24 0 12 12 0 1 1-24 0Z') + ink('M-9 11H9L11 15H-11Z') + gap('M-8-3C-8-8-4-10-1-10-4-8-6-6-6-2Z') + gap('M2 0L4-4 6 0 10 1 6 3 4 7 2 3-2 1Z');
const book = ink('M-14-11H12V11H-14Z') + gap('M-10-11H-8.500V11H-10Z') + gap('M-4-5H8V-3H-4ZM-4 0H5V2H-4Z') + gap('M-12 7.500H12V9H-12Z');
const crash = ink('M-15 3L-9-5-4 3ZM-3 4L3-8 8 4ZM9 4L15-3 19 4Z') + line([[-12, -11], [-17, -18]], 3) + line([[2, -14], [2, -23]], 3) + line([[15, -10], [20, -17]], 3);

/** The newt: a pointed hat with a star, a wide smile, a robe and a tail. */
const newt = ink('M206 130C216 124 226 124 229 118L236 84C240 78 250 80 256 88 250 88 249 91 250 95L255 118C258 124 266 125 274 130 262 137 218 137 206 130Z') + gap('M239 102L242 96 245 102 251 104 245 107 242 113 239 107 233 104Z') + gap('M226 121C234 125 248 125 257 121L257 124C248 128 234 128 226 124Z')
    + ink('M212 144C212 134 224 134 240 134 256 134 268 134 268 144 268 158 256 166 240 166 224 166 212 158 212 144Z') + gap('M220 141a4 4 0 1 1 8 0 4 4 0 1 1-8 0ZM252 141a4 4 0 1 1 8 0 4 4 0 1 1-8 0Z') + ink('M223 141a1.500 1.500 0 1 1 3 0 1.500 1.500 0 1 1-3 0ZM254 141a1.500 1.500 0 1 1 3 0 1.500 1.500 0 1 1-3 0Z')
    + gap('M221 151C232 159 248 159 259 151L258 154C248 162 232 162 222 154Z')
    + ink('M224 168C232 171 248 171 256 168L270 236H210Z') + gap('M238 172H242V232H238Z') + gap('M222 206L224 202 226 206 230 208 226 210 224 214 222 210 218 208ZM254 190L256 186 258 190 262 192 258 194 256 198 254 194 250 192Z')
    + ink('M216 238H234V246H208C208 241 211 239 216 238ZM246 238H264C269 239 272 241 272 246H246Z') + limb([[264, 228], [296, 244], [302, 222]], 7);

/** The raven on its perch, and the cat on the shelf, each with a place to hold a cup. */
const raven = ink('M20 126C14 108 20 92 34 86 36 74 50 72 55 82L72 88 55 92C58 108 50 122 38 126L22 142Z') + gap('M43 82a2.500 2.500 0 1 1 5 0 2.500 2.500 0 1 1-5 0Z') + gap('M26 116C28 104 34 98 42 98 42 110 36 118 26 116Z') + line([[36, 125], [36, 133], [44, 133]], 2.5);
const cat = ink('M418 133C414 116 420 106 428 102 420 98 418 90 420 84L417 70 428 77H438L449 70 446 86C447 94 444 99 440 102 456 106 460 122 456 133Z') + limb([[454, 130], [474, 130], [468, 108]], 6) + gap('M424 85h4v5h-4zM436 85h4v5h-4z') + gap('M430 93H435L432.500 96Z') + gap('M430 110C434 116 438 120 436 128 432 122 428 118 430 110Z');

function art() {
    const segments = { newt: `<g transform="translate(67 69) scale(.72)">${newt}</g>`, raven, cat, 'raven-cup': at([88, 96], cup, -14), 'cat-cup': limb([[422, 112], [410, 114], [402, 106]], 6) + at([394, 92], cup, 12) };
    ARCS.forEach(({ rx, steps }, a) => {
        for (let s = 0; s < steps; s++) segments[`${NAMES[a]}-${s}`] = at(spot(a, s), [cup, ball, book][a], s === 0 || s === steps - 1 ? 0 : [s * 36, s * 12 - 50, s * 45][a]);
        for (const [side, sign] of [['l', -1], ['r', 1]]) segments[`crash-${side}${a}`] = at([CX + sign * rx, 270], crash);
    });
    for (let p = 0; p < 3; p++) {
        const hand = (x, way) => limb([[CX + way * 13, 199], [(CX + x) / 2, 236], [x - way * 4, 226]], 7)
            + ink(`M${x - 17} 215C${x - 14} 230 ${x + 14} 230 ${x + 17} 215L${x + 10} 220 ${x + 4} 217 ${x} 221 ${x - 4} 217 ${x - 10} 220Z`);
        segments[`hands-${p}`] = hand(CX - ARCS[p].rx, -1) + hand(CX + ARCS[2 - p].rx, 1);
    }

    const bottle = (x, y, c) => path(`M${x - 3} ${y - 22}H${x + 3}V${y - 14}C${x + 12} ${y - 10} ${x + 11} ${y} ${x + 8} ${y}H${x - 8}C${x - 11} ${y} ${x - 12} ${y - 10} ${x - 3} ${y - 14}Z`, c);
    const print = `
        <rect width="480" height="300" fill="#e4dcf0"/>
        ${path('M196 210V90C196 40 284 40 284 90V210Z', '#c3cdea')}${ellipse(262, 84, 11, 11, '#fbf3cf')}${ellipse(257, 81, 10, 10, '#c3cdea')}
        ${path('M196 210V90C196 40 284 40 284 90V210ZM240 53V210M196 130H284', 'none', '#cbbfe0', 6)}
        ${path('M8 135H84M400 135H472', 'none', '#a58a6c', 6)}${path('M20 138V150M462 138V150', 'none', '#a58a6c', 5)}
        ${path('M4 206H92M388 206H476', 'none', '#a58a6c', 6)}
        ${bottle(20, 203, '#e3a6b4')}${bottle(48, 203, '#a9d1b4')}${bottle(74, 203, '#efcf8d')}
        ${path('M396 203V172H408V203ZM411 203V178H420V203ZM423 203V168H436V203ZM440 203L452 174 462 178 450 203Z', '#b99ec7')}
        <rect y="252" width="480" height="48" fill="#b79f86"/>${path('M0 253H480', 'none', '#a58a6c', 3)}
        ${ellipse(240, 276, 210, 18, '#9f86bd')}${ellipse(240, 276, 190, 13, '#b199cc')}`;
    return { print, segments, score: [18, 14], misses: [386, 14] };
}

export default {
    id: 'cups-and-sorcery',
    name: 'Cups and Sorcery',
    tagline: 'A newt, a pointed hat, and three things that mustn’t be dropped.',
    like: { name: 'Mario the Juggler', year: 1991 },
    plate: '#6b5296',
    missMark: `<g transform="translate(14 13) scale(.8)">${cup}</g>`,
    how: [
        'Move your hands left and right. They move together: reach out on one side and you pull in on the other.',
        'It starts with a cup. A crystal ball joins after 5 catches and a spell book after 15.',
        'In Game B the raven and the cat catch a cup now and then, and let it go when it suits them.',
        'Drop one and that is a miss. Three misses end the game.',
    ],
    games: { a: 'Three things, 1 point a catch', b: 'Four things and two helpers, 10 points a catch' },
    forgiven: 'All your misses are forgiven at 300 points in Game A, and at 3,000 in Game B.',
    still: ['newt', 'hands-0', 'cup-3', 'ball-6', 'book-0', 'raven', 'cat', 'cat-cup'],
    create: (options) => new CupsAndSorcery(options),
    art,
};
