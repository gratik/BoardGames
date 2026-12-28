import { Game } from '../rules.js';
import { ink, gap, ellipse, line, limb, path } from '../lcd.js';

// A treehouse full of jam. Squirrels come along the two branches and bear cubs up the two ladders.
const LAST = { u: 3, l: 4 };
const CORNERS = ['ul', 'ur', 'll', 'lr'];
const WATER = 3;
const SPRAY_MS = 260;
// Where a raider on the left stands at each step; the right side is the mirror image.
const PLACES = { u: [[17, 112], [56, 112], [95, 112], [134, 112]], l: [[10, 290], [41, 274], [72, 258], [103, 242], [134, 226]] };

const last = (corner) => LAST[corner[0]];

class JamRaid extends Game {
    constructor(options) {
        super(options);
        this.corner = 'll';
        this.wet = 0;
        this.restart();
    }

    restart() {
        this.raiders = [];
        this.water = WATER;
        this.rest = 1;
    }

    beatMs() { return this.pace(840, 240); }

    passing(ms) { this.wet = Math.max(0, this.wet - ms); }

    beat() {
        const thief = this.raiders.find((r) => r.step === last(r.corner));
        if (thief) {
            this.raiders = this.raiders.filter((r) => r !== thief);
            this.miss([`raider-${thief.corner}-${thief.step}`, `jar-${thief.corner}`]);
            return;
        }
        this.water = Math.min(WATER, this.water + 1);
        for (const r of this.raiders) r.step++;
        if (this.raiders.length) this.sounds.push('tick');
        this.arrive();
    }

    /** Whether someone may be `at` beats from the jam in this corner, next to the others on their way. */
    room(corner, at, others = this.raiders) {
        const apart = this.mode === 'b' || this.score >= 200 ? 1 : 2;
        return others.every((r) => Math.abs(last(r.corner) - r.step - at) >= (r.corner === corner ? 2 : apart));
    }

    arrive() {
        if (this.rest-- > 0 || this.raiders.length >= this.crowd(2, 4)) return;
        const free = CORNERS.filter((c) => this.room(c, last(c)));
        if (free.length === 0) return;
        this.raiders.push({ corner: this.pick(free), step: 0 });
        this.rest = 1 + Math.floor(this.rng() * 3);
    }

    button(corner) {
        this.corner = corner;
        if (this.water === 0) { this.sounds.push('tick'); return; }
        this.water--;
        this.wet = SPRAY_MS;
        const end = last(corner);
        for (const r of this.raiders.filter((x) => x.corner === corner && x.step >= end - 1)) {
            const others = this.raiders.filter((x) => x !== r);
            // Too early in Game B: it slides back down and comes again, when there is room for it.
            const back = r.step === end || this.mode === 'a' ? undefined
                : [2, 3, 1].find((n) => r.step >= n && this.room(corner, end - r.step + n, others));
            if (back) { r.step -= back; continue; }
            this.raiders = others;
            this.point(r.step === end ? 2 : 1);
        }
    }

    lit() {
        return [`rabbit-${this.corner}`, ...(this.wet > 0 ? [`spray-${this.corner}`] : []),
            ...Array.from({ length: this.water }, (_, i) => `water-${i}`),
            ...this.raiders.map((r) => `raider-${r.corner}-${r.step}`)];
    }

    advise() {
        return this.water > 0 ? this.raiders.find((r) => r.step === last(r.corner))?.corner ?? null : null;
    }
}

const at = (x, y, body, flip = 1) => `<g transform="translate(${x} ${y}) scale(${flip} 1)">${body}</g>`;

/** A squirrel running right, feet at the origin. */
const squirrel = (stride) => ink('M-10-8C-22-6-30-16-28-28-27-37-17-40-13-33-10-27-16-25-15-19-14-14-10-14-7-16Z')
    + gap('M-23-28C-22-34-17-34-17-31-20-28-20-22-18-17-22-20-24-24-23-28Z')
    + ink('M-11-9C-12-18-3-23 5-21L14-18C15-11 10-5 2-4H-7C-10-4-11-6-11-9Z')
    + ink('M4-22C4-30 10-33 16-32L18-38 21-31C26-29 29-25 29-22 27-18 17-16 10-18Z') + gap('M18-28h3.500v3.500h-3.500z')
    + (stride ? line([[-6, -6], [-12, -1]], 4) + line([[8, -8], [16, -2]], 4) : line([[-5, -6], [-1, -1]], 4) + line([[8, -8], [6, -1]], 4));

/** A bear cub climbing up and to the right. */
const cub = (stride) => ink('M-14-6C-18-20-10-32 2-32 13-31 17-20 13-9 9 0-10 2-14-6Z') + gap('M-3-8C-6-16-1-24 5-23 11-21 11-13 7-7Z')
    + ink('M-7-37a5 5 0 1 1 7-6C4-45 9-45 12-43a5 5 0 1 1 6 7C22-26 14-20 5-21-4-22-9-29-7-37Z')
    + gap('M2-37h3.500v3.500H2zM11-37h3.500v3.500H11zM5-29C6-32 13-32 14-29 13-25 6-25 5-29Z') + ink('M7.500-30.500h4l-2 2.500z')
    + (stride ? limb([[11, -20], [21, -22], [22, -31]], 5.5) + limb([[-11, -20], [-19, -18], [-19, -10]], 5.5) + limb([[-8, -4], [-12, 0], [-9, 4]], 6) + limb([[8, -5], [15, -5], [15, -1]], 6)
        : limb([[11, -20], [20, -18], [22, -13]], 5.5) + limb([[-11, -20], [-19, -23], [-17, -32]], 5.5) + limb([[-8, -4], [-15, -5], [-14, -1]], 6) + limb([[8, -5], [11, 0], [8, 4]], 6));

/** The rabbit, with the watering can held out to the left. */
const rabbit = ink('M-6-44C-12-56-12-70-6-72 0-70 1-58 1-46ZM4-46C5-58 10-70 15-69 20-65 16-52 10-43Z') + gap('M-6-52C-8-60-7-66-6-67-4-64-3-56-3-51ZM8-51C9-58 12-64 14-64 14-59 11-52 9-49Z')
    + ink('M-9-37C-9-46 0-49 6-47 14-45 16-37 13-32 9-26-2-26-7-31Z') + gap('M-4-41h3.500v4H-4zM4-41h3.500v4H4z') + ink('M-1-35h4l-2 3z')
    + ink('M-6-29H10C17-22 18-10 14-2H-9C-13-12-12-22-6-29Z') + gap('M-3-23H6C9-16 8-9 6-6H-4C-7-12-6-18-3-23Z')
    + ink('M-14-3H0V1H-14ZM4-3H18V1H4Z') + ink('M15-14a5.500 5.500 0 1 1 3 8Z')
    + limb([[-5, -25], [-13, -25], [-18, -29]], 5) + limb([[9, -25], [2, -16], [-14, -20]], 5)
    + ink('M-34-32H-17V-15H-34Z') + gap('M-31-27H-20V-24.500H-31Z') + line([[-33, -20], [-43, -31]], 4) + ink('M-48-33L-41-38-39-30Z') + limb([[-31, -32], [-25, -42], [-19, -32]], 3);

const spray = line([[-52, -34], [-58, -32]], 3) + line([[-51, -39], [-58, -42]], 3) + line([[-52, -28], [-57, -23]], 3) + line([[-62, -37], [-68, -36]], 3) + line([[-62, -26], [-66, -20]], 3);

/** A jar of jam with a cloth lid. */
const jar = (x, y) => at(x, y, ink('M-9-15H9V-2C9 0 7 1 5 1H-5C-7 1-9 0-9-2Z') + gap('M-6-11H6V-4H-6Z') + ink('M-11-17C-8-22 8-22 11-17L9-14H-9Z'));
const printedJar = (x, y, jam) => path(`M${x - 7} ${y - 14}h14v12q0 2-2 2h-10q-2 0-2-2z`, jam) + path(`M${x - 9} ${y - 14}q9-7 18 0z`, '#f3ead0') + path(`M${x - 5} ${y - 9}h10v5h-10z`, '#fff6e0');

function art() {
    const segments = {};
    for (const row of ['u', 'l']) {
        PLACES[row].forEach(([x, y], step) => {
            const body = (row === 'u' ? squirrel : cub)(step % 2 === 0);
            segments[`raider-${row}l-${step}`] = at(x, y, body);
            segments[`raider-${row}r-${step}`] = at(480 - x, y, body, -1);
        });
        const deck = row === 'u' ? 126 : 226;
        const [x, y] = PLACES[row].at(-1);
        for (const [side, flip] of [['l', 1], ['r', -1]]) {
            const mirror = (n) => (flip === 1 ? n : 480 - n);
            segments[`rabbit-${row}${side}`] = at(mirror(228), deck, rabbit, flip);
            segments[`spray-${row}${side}`] = at(mirror(228), deck, spray, flip);
            segments[`jar-${row}${side}`] = jar(mirror(x + 2), y - (row === 'u' ? 42 : 50));
        }
    }
    for (let i = 0; i < WATER; i++) segments[`water-${i}`] = at(218 + i * 22, 40, ink('M0-16C5-8 8-4 8 1 8 6 4 9 0 9-4 9-8 6-8 1-8-4-5-8 0-16Z') + gap('M-4 0h2.500v5H-4z'));

    const ladder = (m) => {
        const f = (x) => (m ? 480 - x : x);
        return path(`M${f(-4)} 300L${f(178)} 206M${f(26)} 304L${f(182)} 224`, 'none', '#a77a4d', 5)
            + [[18, 290, 30, 301], [54, 271, 64, 284], [90, 252, 99, 266], [126, 233, 135, 247], [156, 218, 164, 232]].map(([a, b, c, d]) => path(`M${f(a)} ${b}L${f(c)} ${d}`, 'none', '#a77a4d', 4)).join('');
    };
    const leaves = [[52, 66, 60, 26], [150, 58, 70, 30], [330, 58, 70, 30], [428, 66, 60, 26], [240, 30, 90, 34]].map(([x, y, a, b]) => ellipse(x, y, a, b, '#b9d79b')).join('');
    const shelf = ['#cf5a56', '#8a5aa0', '#e0963f', '#cf5a56'].map((c, i) => printedJar(204 + i * 24, 156, c)).join('');
    const print = `
        <rect width="480" height="300" fill="#e4f1e3"/>
        ${path('M0 252C90 236 170 246 240 244 330 242 410 236 480 252V300H0Z', '#c3deaa')}
        ${path('M222 226C226 254 220 280 204 300H276C262 280 254 254 258 226Z', '#a9825c')}
        ${leaves}
        ${path('M0 112C60 116 120 110 184 118M480 112C420 116 360 110 296 118', 'none', '#9a744f', 6)}
        ${path('M184 126H296V226H184Z', '#f0dcb4')}${path('M178 126H302V133H178ZM170 226H310V234H170Z', '#9a6b40')}
        ${path('M196 157H284V161H196Z', '#9a6b40')}${shelf}
        ${ladder(false)}${ladder(true)}`;
    return { print, segments, score: [18, 14], misses: [390, 14] };
}

export default {
    id: 'jam-raid',
    name: 'Jam Raid',
    tagline: 'A treehouse full of jam, four ways in, and a rabbit with a watering can.',
    like: { name: 'Fire Attack', year: 1982 },
    pad: 'corners',
    plate: '#8c3f52',
    missMark: jar(12, 24),
    how: [
        'Squirrels run along the branches and bear cubs climb the ladders. They all want jam.',
        'Press a corner and the rabbit turns there and waters whoever is close.',
        'Wait until a raider is on the last step for 2 points. One step sooner scores 1.',
        'The can holds three splashes, and one runs back in on every beat. A jar gone is a miss, and three end the game.',
    ],
    games: { a: 'One wet raider is one less', b: 'Splash too soon and it comes back' },
    still: ['rabbit-ll', 'spray-ll', 'water-0', 'water-1', 'raider-ll-4', 'raider-ul-1', 'raider-ur-2', 'raider-lr-1'],
    create: (options) => new JamRaid(options),
    art,
};
