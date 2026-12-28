import { Game } from '../rules.js';
import { ink, gap, ellipse, line, path, LOWER } from '../lcd.js';

// Pinball for two buttons. A chestnut rolls along a paddle for three beats, and when it is knocked back up
// decides which of five lanes it takes: at once goes right across, and leaving it late goes up the middle.
const LANES = [72, 156, 240, 324, 408];
const HEIGHTS = [LOWER + 130, LOWER + 44, 236, 176, 120];
const TOP = HEIGHTS.length - 1;
const REACH = { l: [4, 3, 2], r: [0, 1, 2] };
const STOOLS = [[114, 204], [240, 262], [366, 204]];
const ALL_LIT = 10;

class AcornAlley extends Game {
    constructor(options) {
        super(options);
        this.shining = new Set();
        this.restart();
    }

    restart() {
        this.nuts = [];
        this.rest = 0;
        this.up = { l: 0, r: 0 };
        this.bumped = null;
    }

    beatMs() { return this.pace(430, 200); }

    passing(ms) { for (const side of ['l', 'r']) this.up[side] = Math.max(0, this.up[side] - ms); }

    beat() {
        this.bumped = null;
        for (const nut of this.nuts) this.roll(nut);
        const lost = this.nuts.find((n) => n.at === 'gone');
        if (lost) {
            this.nuts = this.nuts.filter((n) => n !== lost);
            this.miss([`gone-${lost.side}`]);
            return;
        }
        if (this.nuts.length) this.sounds.push('tick');
        if (this.rest-- <= 0 && this.nuts.length < this.crowd(1, 3)) {
            this.nuts.push({ at: 'up', lane: Math.floor(this.rng() * LANES.length), h: 0 });
            this.rest = 5;
        }
    }

    roll(nut) {
        if (nut.at === 'up') {
            nut.h++;
            if (nut.h < TOP) return;
            this.ring(nut.lane);
            nut.at = 'top';
            nut.bumps = Math.floor(this.rng() * 3);
        } else if (nut.at === 'top' || nut.at === 'stool') {
            if (nut.bumps-- > 0) {
                const others = [0, 1, 2].filter((s) => s !== nut.stool);
                nut.at = 'stool';
                nut.stool = this.pick(others);
                this.bumped = nut.stool;
                this.point();
                return;
            }
            Object.assign(nut, { at: 'down', lane: Math.floor(this.rng() * LANES.length), h: nut.at === 'top' ? TOP - 1 : 2, stool: undefined });
        } else if (nut.at === 'down') {
            if (nut.h > 0) { nut.h--; return; }
            nut.side = nut.lane < 2 ? 'l' : nut.lane > 2 ? 'r' : this.pick(['l', 'r']);
            nut.at = 'paddle';
            nut.spot = 0;
        } else if (nut.at === 'paddle') {
            nut.spot++;
            if (nut.spot === REACH.l.length) nut.at = 'gone';
        }
    }

    /** The acorn at the top of a lane. All five together are worth ten more, and then they go out. */
    ring(lane) {
        this.point(this.shining.has(lane) ? 1 : 2);
        this.shining.add(lane);
        if (this.shining.size < LANES.length) return;
        this.shining.clear();
        this.point(ALL_LIT, 'home');
    }

    /** A paddle takes a beat to come down again, and starts over if it is pressed meanwhile. */
    button(b) {
        const side = b[0];
        const ready = this.up[side] <= 0;
        this.up[side] = this.beatMs() * 0.9;
        if (!ready) return;
        for (const nut of this.nuts) {
            if (nut.at !== 'paddle' || nut.side !== side) continue;
            Object.assign(nut, { at: 'up', lane: REACH[side][nut.spot], h: 0 });
            this.sounds.push('tick');
        }
    }

    lit() {
        const places = this.nuts.flatMap((n) => {
            if (n.at === 'up' || n.at === 'down') return [`nut-${n.lane}-${n.h}`];
            if (n.at === 'top') return [`nut-${n.lane}-${TOP}`];
            if (n.at === 'stool') return [`hop-${n.stool}`];
            return n.at === 'paddle' ? [`roll-${n.side}-${n.spot}`] : [];
        });
        return [...['l', 'r'].map((s) => `paddle-${s}-${this.up[s] > 0 ? 'up' : 'down'}`), ...[...this.shining].map((l) => `acorn-${l}`),
            ...(this.bumped === null ? [] : [`ping-${this.bumped}`]), ...places];
    }

    advise() {
        for (const [side, button] of [['l', 'left'], ['r', 'right']]) {
            if (this.up[side] > 0) continue;
            const nut = this.nuts.filter((n) => n.at === 'paddle' && n.side === side).sort((a, b) => b.spot - a.spot)[0];
            if (!nut) continue;
            const dark = (spot) => !this.shining.has(REACH[side][spot]);
            const later = [0, 1, 2].some((spot) => spot > nut.spot && dark(spot));
            if (nut.spot === 2 || dark(nut.spot) || !later) return button;
        }
        return null;
    }
}

const at = (x, y, body) => `<g transform="translate(${x} ${y})">${body}</g>`;
const nut = ink('M-12 0a12 12 0 1 0 24 0 12 12 0 1 0-24 0Z') + gap('M-7-1C-7-6-3-8 0-8L1-6C-3-6-4-4-4-1ZM-6 5C-2 8 3 8 7 5L8 7C4 11-4 11-8 7Z');
const acorn = ink('M-13-4C-13-16 13-16 13-4ZM-2-13V-20H3V-13ZM-11-1H11C11 10 4 16 0 19-4 16-11 10-11-1Z') + gap('M-6 2C-6 7-4 10-2 12L0 10C-2 8-3 6-3 2Z');
const flip = (side, body) => (side === 'l' ? body : `<g transform="translate(480 0) scale(-1 1)">${body}</g>`);
const paddle = ink('M-8-9C-20-9-20 9-8 9L84 6C90 6 90-6 84-6Z') + gap('M-11 0a5 5 0 1 0 10 0 5 5 0 1 0-10 0ZM12-3L74-2V2L12 3Z');
const PIVOT = [118, LOWER + 206];
const swing = (side, angle) => flip(side, `<g transform="translate(${PIVOT[0]} ${PIVOT[1]}) rotate(${angle})">${paddle}</g>`);
const mirrored = (side, x) => (side === 'l' ? x : 480 - x);

function art() {
    const segments = {};
    LANES.forEach((x, lane) => {
        segments[`acorn-${lane}`] = at(x, 88, acorn);
        HEIGHTS.forEach((y, h) => { segments[`nut-${lane}-${h}`] = at(x, y, nut); });
    });
    for (const side of ['l', 'r']) {
        segments[`paddle-${side}-down`] = swing(side, 20);
        segments[`paddle-${side}-up`] = swing(side, -24);
        [[128, 190], [158, 201], [188, 212]].forEach(([x, y], spot) => { segments[`roll-${side}-${spot}`] = at(mirrored(side, x), LOWER + y, nut); });
        const x = mirrored(side, 222);
        segments[`gone-${side}`] = at(x, LOWER + 272, nut) + line([[x - 18, LOWER + 262], [x - 26, LOWER + 252]], 4) + line([[x + 18, LOWER + 262], [x + 26, LOWER + 252]], 4);
    }
    STOOLS.forEach(([x, y], s) => {
        segments[`hop-${s}`] = at(x + (s === 1 ? 34 : 0), y - (s === 1 ? 22 : 44), nut);
        segments[`ping-${s}`] = [[-38, -8, -50, -14], [38, -8, 50, -14], [-26, -30, -34, -40], [26, -30, 34, -40]].map(([a, b, c, d]) => line([[x + a, y + b], [x + c, y + d]], 4)).join('');
    });

    const g = LOWER;
    const stool = ([x, y]) => path(`M${x - 9} ${y}H${x + 9}L${x + 12} ${y + 22}H${x - 12}Z`, '#f2e6cf') + path(`M${x - 30} ${y + 2}C${x - 30} ${y - 34} ${x + 30} ${y - 34} ${x + 30} ${y + 2}Z`, '#cf5b45') + ellipse(x - 13, y - 9, 5, 4, '#f7ecd8') + ellipse(x + 6, y - 15, 6, 4, '#f7ecd8') + ellipse(x + 17, y - 4, 4, 3, '#f7ecd8');
    const print = `
        <rect width="480" height="612" fill="#d6e2bd"/>
        ${path('M0 0H480V52H0Z', '#f0e4c8')}${path('M0 52H480V58H0Z', '#8c6a45')}
        ${path(`M0 58H26V${g + 160}L96 ${g + 206}V${g + 222}L0 ${g + 190}ZM480 58H454V${g + 160}L384 ${g + 206}V${g + 222}L480 ${g + 190}Z`, '#8c6a45')}
        ${[114, 198, 282, 366].map((x) => path(`M${x - 5} 66H${x + 5}V112H${x - 5}Z`, '#a5825a')).join('')}
        ${LANES.map((x) => ellipse(x, 88, 21, 24, '#c5d4a5')).join('')}
        ${[[56, 270], [424, 262], [330, 280], [160, 276]].map(([x, y]) => path(`M${x} ${y}q-12-16 0-28q12 12 0 28Z`, '#b3c78f')).join('')}
        ${STOOLS.map(stool).join('')}
        ${[[60, 60], [420, 66], [240, 96], [126, 112], [352, 108]].map(([x, y]) => path(`M${x} ${g + y}q-14-18 0-32q14 14 0 32Z`, '#b3c78f')).join('')}
        ${path(`M0 ${g + 190}L96 ${g + 222} 170 ${g + 300}H0ZM480 ${g + 190}L384 ${g + 222} 310 ${g + 300}H480Z`, '#a5825a')}
        ${path(`M196 ${g + 300}C200 ${g + 270} 280 ${g + 270} 284 ${g + 300}Z`, '#6d5236')}`;
    return { print, segments, score: [26, 10], misses: [366, 11] };
}

export default {
    id: 'acorn-alley',
    name: 'Acorn Alley',
    tagline: 'A squirrel’s pinball: two paddles, three toadstools and five acorns to light.',
    screens: 2,
    plate: '#5d7a3c',
    missMark: `<g transform="translate(12 16)">${nut}</g>`,
    how: [
        'Each button swings the paddle on its side. The chestnut rolls along a paddle for three beats before it drops.',
        'Hit it early and it flies right across. Hit it late and it goes up nearer the middle. That is how you aim at the five acorns.',
        'An acorn lit is 2 points, or 1 if it was lit already, and all five together 10 more. Toadstools score 1 a bounce.',
        'A paddle needs a beat to come down, so don’t just hammer it. Later there are two chestnuts, then three. One lost is a miss, and three misses end the game.',
    ],
    games: { a: 'One chestnut to begin with', b: 'Two from the start' },
    still: ['paddle-l-up', 'paddle-r-down', 'roll-r-1', 'acorn-0', 'acorn-3', 'nut-2-2', 'hop-0', 'ping-0'],
    create: (options) => new AcornAlley(options),
    art,
};
