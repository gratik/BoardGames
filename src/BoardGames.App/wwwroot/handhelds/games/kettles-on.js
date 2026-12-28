import { Game, wayThrough } from '../rules.js';
import { ink, gap, ellipse, line, limb, path, LOWER } from '../lcd.js';

// A butler, four kettles on two floors, and a staircase between the floors. Places 0 to 2 are upstairs, 3 to 5
// downstairs; the middle ones are the stairs, and the others have a kettle.
const KETTLES = [0, 2, 3, 5];
const CORNER = { ul: 0, ur: 2, ll: 3, lr: 5 };
const STEAMS = 7;
const BOILS = 11;
const WHISTLES = 14;

/** One step from a place towards another. */
function towards(from, to) {
    if (from === to) return from;
    const [floor, side] = [Math.floor(from / 3), from % 3];
    if (Math.floor(to / 3) === floor) return from + Math.sign(to - from);
    return side === 1 ? (1 - floor) * 3 + 1 : floor * 3 + 1;
}

const LOOK = {
    moves: [null, 'ul', 'ur', 'll', 'lr'],
    step: ({ butler, hot }, move) => {
        const to = move ? towards(butler, CORNER[move]) : butler;
        const lift = (list) => list.filter((k) => k.at !== to || k.heat < STEAMS);
        const next = lift(lift(hot).map((k) => ({ ...k, heat: k.heat + 1 })));
        return next.some((k) => k.heat >= WHISTLES) ? null : { butler: to, hot: next };
    },
    done: ({ hot }) => !hot.length,
};

class KettlesOn extends Game {
    constructor(options) {
        super(options);
        this.butler = 4;
        this.restart();
    }

    restart() {
        this.hot = [];
        this.rest = 1;
        this.served = null;
    }

    beatMs() { return this.pace(400, 185); }

    beat() {
        this.served = null;
        for (const k of this.hot) k.heat++;
        const whistling = this.hot.find((k) => k.heat >= WHISTLES);
        this.lift();
        if (whistling && this.hot.includes(whistling)) { this.miss([`whistle-${whistling.at}`]); return; }
        if (this.hot.length) this.sounds.push('tick');
        this.light();
    }

    light() {
        if (this.rest-- > 0 || this.hot.length >= this.crowd(1, 4)) return;
        const cold = KETTLES.filter((at) => at !== this.butler && !this.hot.some((k) => k.at === at));
        if (!cold.length) return;
        const kettle = { at: this.pick(cold), heat: 0 };
        // Only when the butler can still get round them all in time.
        if (wayThrough({ butler: this.butler, hot: [...this.hot, kettle] }, LOOK) === undefined) return;
        this.hot.push(kettle);
        this.rest = 1 + Math.floor(this.rng() * 4);
    }

    /** Takes the kettle off where the butler stands, if it is steaming. On the boil it makes better tea. */
    lift() {
        const kettle = this.hot.find((k) => k.at === this.butler && k.heat >= STEAMS);
        if (!kettle) return;
        this.hot = this.hot.filter((k) => k !== kettle);
        this.served = kettle.at;
        const good = kettle.heat >= BOILS;
        this.point(good ? 3 : 1, good ? 'home' : 'point');
    }

    button(b) {
        this.butler = towards(this.butler, CORNER[b]);
        this.lift();
    }

    lit() {
        const blink = this.sinceBeat < this.beatMs() / 2;
        return [`butler-${this.butler}`, ...(this.served === null ? [] : [`cup-${this.served}`]),
            ...this.hot.flatMap(({ at, heat }) => [`flame-${at}`,
                ...(heat >= 3 ? [`warm-${at}`] : []), ...(heat >= STEAMS ? [`steam-${at}`] : []),
                ...(heat >= BOILS && (blink || heat === BOILS) ? [`boil-${at}`] : [])])];
    }

    advise() {
        const now = `${this.beats} ${this.butler} ${this.misses} ${this.hot.length}`;
        if (this.thought?.now !== now) this.thought = { now, move: this.hot.length ? wayThrough({ butler: this.butler, hot: this.hot }, LOOK) : null };
        return this.thought.move ?? null;
    }
}

const at = (x, y, body) => `<g transform="translate(${x} ${y})">${body}</g>`;
/** A badly dressed mole with a tray, feet on 0. */
const butler = ink('M-20 0C-26-22-20-42 0-44 20-42 26-22 20 0Z') + gap('M-7-30L0-22 7-30 9-6H-9Z') + ink('M-6-25L0-22 6-25V-18L0-21-6-18Z')
    + ink('M-17-46C-19-66-10-74 0-74S19-66 17-46C12-38-12-38-17-46Z') + gap('M-10-62h5v5h-5zM5-62h5v5H5zM-7-51a7 5 0 1 0 14 0 7 5 0 1 0-14 0Z') + ink('M-3-53a3 3 0 1 0 6 0 3 3 0 1 0-6 0Z')
    + ink('M-9-74V-84H9V-74H14V-71H-14V-74Z') + ink('M-16 0H-2V5H-18ZM16 0H2V5H18Z')
    + limb([[16, -34], [30, -36], [32, -46]], 6) + ink('M18-52H46V-48H18Z') + limb([[-16, -34], [-28, -26], [-22, -16]], 6);
const kettle = path('M-24 0C-30-18-20-32 0-32S30-18 24 0Z', '#d9dee2') + path('M22-22L38-32 41-26 27-8Z', '#d9dee2') + path('M-18-30C-18-52 18-52 18-30', 'none', '#7d8b95', 5) + path('M-5-34h10v-5H-5Z', '#7d8b95') + path('M-24 0H24V-4H-25Z', '#aab5bc');
const flame = ink('M-20 0C-24-8-16-10-16-17-10-13-9-8-8-5-6-11-2-13 0-20 3-13 7-11 8-5 9-8 11-13 16-17 16-10 24-8 20 0Z');
const steam = ink('M44-38C38-46 52-50 46-60L50-61C58-50 44-46 49-39ZM54-36C50-44 62-48 57-56L61-57C68-46 55-44 59-37Z');
const boil = ink('M-14-52C-20-60-8-66-14-76L-10-77C-3-66-15-60-9-53ZM0-54C-6-62 6-68 0-78L4-79C11-68-1-62 5-55ZM14-52C8-60 20-66 14-76L18-77C25-66 13-60 19-53Z');
const whistle = ink('M44-46L74-62 70-50 82-46 70-40 74-28Z') + line([[-34, -44], [-46, -54]], 4) + line([[-36, -30], [-50, -32]], 4) + line([[-20, -58], [-26, -70]], 4) + line([[20, -58], [26, -70]], 4);
const cup = ink('M-13-12H13C13-4 8 2 5 2H-5C-8 2-13-4-13-12ZM13-9C22-10 21 0 9-1L10-4C16-4 17-7 12-6Z') + ink('M-15 3H15V6H-15Z') + ink('M-5-16C-9-21-1-23-5-29L-2-30C3-23-5-21-2-16ZM4-16C0-21 8-23 4-29L7-30C12-23 4-21 7-16Z');

const FEET = { 0: [150, 272], 1: [240, 272], 2: [330, 272], 3: [150, LOWER + 266], 4: [240, LOWER + 266], 5: [330, LOWER + 266] };
const HOBS = { 0: [58, 216], 2: [422, 216], 3: [58, LOWER + 210], 5: [422, LOWER + 210] };

function art() {
    const segments = {};
    for (const [p, [x, y]] of Object.entries(FEET)) segments[`butler-${p}`] = at(x, y, butler);
    let print = `
        <rect width="480" height="300" fill="#e8dcc6"/>${path('M0 0H480V56H0Z', '#b9c7b4')}${path('M0 56H480V62H0Z', '#8fa38c')}
        <rect y="${LOWER}" width="480" height="300" fill="#cfd9d6"/>
        ${path(`M0 276H200V300H0ZM280 276H480V300H280Z`, '#9b7a5b')}${path(`M0 ${LOWER + 270}H480V${LOWER + 300}H0Z`, '#8a8f8c')}
        ${path(`M200 276H280V300H200Z`, '#6d5540')}${path(`M206 ${LOWER}H274V${LOWER + 270}H206Z`, '#b7c4c0')}
        ${Array.from({ length: 9 }, (_, i) => path(`M206 ${LOWER + 24 + i * 28}H274`, 'none', '#8d9c97', 5)).join('')}${path(`M206 ${LOWER}V${LOWER + 270}M274 ${LOWER}V${LOWER + 270}`, 'none', '#7c8b86', 6)}
        ${path('M190 84H290V176H190Z', '#8a6a4c')}${path('M198 92H282V168H198Z', '#f4ecd6')}${ellipse(240, 124, 15, 17, '#6d7f8c')}${path('M214 168C216 146 264 146 266 168Z', '#6d7f8c')}
        ${[116, 340].map((x) => path(`M${x} ${LOWER + 60}H${x + 62}V${LOWER + 66}H${x}Z`, '#8d9c97') + [10, 28, 46].map((dx) => path(`M${x + dx} ${LOWER + 40}h12v20h-12z`, '#d9a066')).join('')).join('')}`;
    for (const [p, [x, y]] of Object.entries(HOBS)) {
        // The right-hand ones pour the other way, or the spout would be off the screen.
        const facing = (px, py, body) => `<g transform="translate(${px} ${py}) scale(${x < 240 ? 1 : -1} 1)">${body}</g>`;
        const floor = y > 300 ? LOWER + 270 : 276;
        print += path(`M${x - 46} ${y + 20}H${x + 46}V${floor}H${x - 46}Z`, '#5d666b') + path(`M${x - 34} ${y + 32}H${x + 34}V${floor - 8}H${x - 34}Z`, '#737d83') + path(`M${x - 28} ${y + 2}H${x + 28}`, 'none', '#3d4448', 4) + path(`M${x - 24} ${y + 2}V${y + 20}M${x + 24} ${y + 2}V${y + 20}`, 'none', '#3d4448', 4) + facing(x, y, kettle);
        segments[`flame-${p}`] = at(x, y + 19, `<g transform="scale(0.9 0.8)">${flame}</g>`);
        segments[`warm-${p}`] = at(x, y, ink('M-14-14C-10-18-6-10-2-14S6-10 10-14L12-11C8-6 4-12 0-9S-8-6-12-10Z'));
        segments[`steam-${p}`] = facing(x, y, steam);
        segments[`boil-${p}`] = facing(x, y, boil);
        segments[`whistle-${p}`] = facing(x, y, whistle);
        segments[`cup-${p}`] = at(x < 240 ? 104 : 376, y + 12, cup);
    }
    return { print, segments, score: [26, 12], misses: [366, 13] };
}

export default {
    id: 'kettles-on',
    name: 'Kettle’s On',
    tagline: 'Four kettles, two floors, one butler, and nobody likes it when they whistle.',
    screens: 2,
    pad: 'corners',
    plate: '#7a5a78',
    missMark: `<g transform="translate(9 24) scale(0.42)">${ink('M-24 0C-30-18-20-32 0-32S30-18 24 0ZM22-22L38-32 41-26 27-8Z') + '<path class="stroke" stroke-width="6" d="M-18-28C-18-52 18-52 18-28"/>'}</g>`,
    how: [
        'Each button sends the butler one step towards the kettle in that corner. The stairs in the middle join the two floors.',
        'Get to a kettle once it steams and the butler takes it off: 1 point.',
        'Leave it until the lid rattles and the tea is better: 3 points. But it whistles soon after.',
        'A whistling kettle is a miss. Three misses end the game.',
    ],
    games: { a: 'Tea for one', b: 'The whole village is coming' },
    still: ['butler-1', 'flame-0', 'warm-0', 'steam-0', 'boil-0', 'flame-5', 'warm-5', 'steam-5', 'flame-3', 'cup-2'],
    create: (options) => new KettlesOn(options),
    art,
};
