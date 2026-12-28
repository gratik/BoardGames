import { Game } from '../rules.js';
import { ink, gap, ellipse, line, limb, path } from '../lcd.js';

const HOLES = [62, 151, 240, 329, 418];
const GROUND = 232;
// A mole is a stirring of earth, then a head, then right out of its hole; a beat later it has a cabbage.
const HEAD = 2;
const OUT = 3;
const SWING = 170;
const BONK = 260;

class CabbagePatrol extends Game {
    constructor(options) {
        super(options);
        /** The scarecrow stands between holes `at` and `at + 1`, and its brooms reach both. */
        this.at = 1;
        this.restart();
    }

    restart() {
        this.moles = [];
        this.rest = 1;
        this.swinging = 0;
        this.bonks = [];
    }

    beatMs() { return this.pace(560, 235); }

    passing(ms) {
        this.swinging = Math.max(0, this.swinging - ms);
        this.bonks = this.bonks.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
    }

    beat() {
        const thief = this.moles.find((m) => m.height === OUT);
        if (thief) { this.miss([`thief-${thief.hole}`]); return; }
        for (const m of this.moles) m.height++;
        if (this.moles.length) this.sounds.push('tick');
        this.dig();
    }

    dig() {
        if (this.rest-- > 0 || this.moles.length >= this.crowd(1, 4)) return;
        // Holes far from a mole due at about the same time are left alone: there must be time to get across.
        const free = [0, 1, 2, 3, 4].filter((hole) => this.moles.every((m) => {
            const far = Math.abs(m.hole - hole);
            return far > 0 && m.height - 1 >= (far >= 3 ? 3 : far - 1);
        }));
        if (free.length === 0) return;
        this.moles.push({ hole: this.pick(free), height: 1 });
        this.rest = Math.floor(this.rng() * 3);
    }

    button(b) {
        this.at = Math.max(0, Math.min(3, this.at + (b === 'left' ? -1 : 1)));
        this.swinging = SWING;
        const hit = this.moles.filter((m) => m.height >= HEAD && (m.hole === this.at || m.hole === this.at + 1));
        this.moles = this.moles.filter((m) => !hit.includes(m));
        for (const m of hit) {
            this.bonks.push({ hole: m.hole, left: BONK });
            this.point();
        }
    }

    lit() {
        const stolen = this.missed[0] && +this.missed[0].slice(-1);
        const moles = this.moles.filter((m) => !(this.hold > 0 && m.hole === stolen)).map((m) => `mole-${m.hole}-${m.height}`);
        return [`guy-${this.at}`, `${this.swinging > 0 ? 'down' : 'up'}-${this.at}`, ...moles, ...this.bonks.map((b) => `bonk-${b.hole}`)];
    }

    advise() {
        const next = [...this.moles].sort((a, b) => b.height - a.height)[0];
        if (!next) return null;
        // Every press is a step and a swing, so wait beside a hole until there is a head to hit.
        const beside = next.hole === this.at || next.hole === this.at + 1;
        if (beside && next.height < HEAD) return null;
        return next.hole <= this.at ? 'left' : 'right';
    }
}

function mole(x, height) {
    if (height === 1) {
        return ink(`M${x - 20} ${GROUND + 6}C${x - 16} ${GROUND - 4} ${x - 8} ${GROUND - 1} ${x - 4} ${GROUND - 8}C${x + 2} ${GROUND - 12} ${x + 8} ${GROUND - 4} ${x + 14} ${GROUND - 4}L${x + 20} ${GROUND + 6}Z`)
            + line([[x - 12, GROUND - 12], [x - 16, GROUND - 19]], 3) + line([[x + 12, GROUND - 12], [x + 16, GROUND - 19]], 3);
    }
    const y = height === 2 ? GROUND - 8 : GROUND - 34;
    const body = height === 2 ? '' : ink(`M${x - 17} ${y + 8}H${x + 17}C${x + 21} ${y + 24} ${x + 20} ${y + 34} ${x + 18} ${GROUND + 6}H${x - 18}C${x - 20} ${y + 34} ${x - 21} ${y + 24} ${x - 17} ${y + 8}Z`)
        + limb([[x - 16, y + 22], [x - 26, y + 24], [x - 28, y + 14]], 7) + limb([[x + 16, y + 22], [x + 26, y + 24], [x + 28, y + 14]], 7)
        + gap(`M${x - 9} ${y + 22}C${x - 5} ${y + 18} ${x + 5} ${y + 18} ${x + 9} ${y + 22}L${x + 8} ${y + 36}H${x - 8}Z`);
    return body + ink(`M${x - 18} ${y + 14}C${x - 20} ${y - 6} ${x - 10} ${y - 14} ${x} ${y - 14}C${x + 10} ${y - 14} ${x + 20} ${y - 6} ${x + 18} ${y + 14}Z`)
        + gap(`M${x - 11} ${y - 5}h7v7h-7zM${x + 4} ${y - 5}h7v7h-7zM${x - 6} ${y + 4}h12v5h-12z`)
        + ink(`M${x - 9} ${y - 2}h3v3h-3zM${x + 6} ${y - 2}h3v3h-3zM${x - 3} ${y + 3}h6v4h-6z`);
}

const cabbage = (x, y) => ink(`M${x - 15} ${y + 4}C${x - 19} ${y - 8} ${x - 8} ${y - 15} ${x} ${y - 11}C${x + 8} ${y - 15} ${x + 19} ${y - 8} ${x + 15} ${y + 4}C${x + 10} ${y + 13} ${x - 10} ${y + 13} ${x - 15} ${y + 4}Z`)
    + gap(`M${x - 1.5} ${y - 8}h3l1 17h-5zM${x - 10} ${y - 6}l7 8-1 3-9-9zM${x + 10} ${y - 6}l-7 8 1 3 9-9z`);

function art() {
    const segments = {};
    HOLES.forEach((x, hole) => {
        for (const height of [1, 2, 3]) segments[`mole-${hole}-${height}`] = mole(x, height);
        segments[`thief-${hole}`] = mole(x, 3) + cabbage(x, GROUND - 66);
        segments[`bonk-${hole}`] = [[-24, -22, -32, -28], [-10, -30, -14, -40], [10, -30, 14, -40], [24, -22, 32, -28]]
            .map(([a, b, c, d]) => line([[x + a, GROUND + b], [x + c, GROUND + d]], 4)).join('')
            + ink(`M${x - 16} ${GROUND + 6}C${x - 14} ${GROUND - 10} ${x + 14} ${GROUND - 10} ${x + 16} ${GROUND + 6}Z`)
            + gap(`M${x - 8} ${GROUND - 3}l2-2 2 2 2-2 1 1-2 2 2 2-1 1-2-2-2 2-1-1 2-2zM${x + 3} ${GROUND - 3}l2-2 2 2 2-2 1 1-2 2 2 2-1 1-2-2-2 2-1-1 2-2z`);
    });
    for (let at = 0; at < 4; at++) {
        const x = (HOLES[at] + HOLES[at + 1]) / 2;
        segments[`guy-${at}`] = `<g transform="translate(${x} 0)">`
            + ink('M-24 84C-12 88 12 88 24 84L15 77 11 58C4 54-4 54-11 58L-15 77Z')
            + ink('M-13 88H13C15 104 8 114 0 114-8 114-15 104-13 88Z')
            + gap('M-8 93l2-2 2 2 2-2 1 1-2 2 2 2-1 1-2-2-2 2-1-1 2-2zM3 93l2-2 2 2 2-2 1 1-2 2 2 2-1 1-2-2-2 2-1-1 2-2zM-6 104H6V106H-6Z')
            + ink('M-16 118H16L20 176 12 170 7 180 0 172-7 180-12 170-20 176Z')
            + gap('M-8 132h9v9h-9zM5 150h7v7H5zM-1.5 120h3v5h-3z') + ink('M-3.5 176h7V240h-7z') + '</g>';
        // Brooms: over the shoulders, or down on the two holes.
        const broom = (hx, hy, bx, by, turn) => line([[hx, hy], [bx, by]], 5) + `<g transform="translate(${bx} ${by}) rotate(${turn})">`
            + ink('M-7 0H7L13 26H8L6 20 3 27H-3L-6 20-8 27H-13Z') + '</g>';
        segments[`up-${at}`] = [-1, 1].map((s) => limb([[x + s * 13, 124], [x + s * 26, 134], [x + s * 30, 118]], 8)
            + broom(x + s * 27, 136, x + s * 40, 84, s * -166)).join('');
        segments[`down-${at}`] = [-1, 1].map((s) => limb([[x + s * 13, 124], [x + s * 24, 128], [x + s * 27, 142]], 8)
            + broom(x + s * 20, 124, x + s * 36, 178, s * -22)).join('');
    }

    const print = `
        <rect width="480" height="300" fill="#f4e7c6"/>
        ${ellipse(76, 300, 210, 190, '#e7d8a4')}${ellipse(390, 300, 220, 170, '#dfd09a')}
        ${path('M0 150H480M0 176H480', 'none', '#c9a26b', 6)}${[18, 106, 194, 282, 370, 458].map((x) => path(`M${x} 134V206`, 'none', '#b98f58', 8)).join('')}
        <rect y="204" width="480" height="96" fill="#b98a5a"/>
        ${path('M0 204C60 198 120 208 180 203 260 197 330 209 480 202V214H0Z', '#93ad62')}
        ${HOLES.map((x) => ellipse(x, GROUND + 6, 31, 9, '#6f4c2c')).join('')}
        ${[18, 62, 106, 151, 196, 240, 284, 329, 374, 418, 462].map((x) => ellipse(x, 276, 17, 14, '#7fa65a') + path(`M${x - 11} 272Q${x} 264 ${x + 11} 272M${x} 266V286M${x - 9} 282Q${x - 4} 276 ${x} 280Q${x + 4} 276 ${x + 9} 282`, 'none', '#bcd68f', 2.5)).join('')}`;
    return { print, segments, score: [18, 14], misses: [372, 14] };
}

export default {
    id: 'cabbage-patrol',
    name: 'Cabbage Patrol',
    tagline: 'A scarecrow with two brooms against five holes full of moles.',
    like: { name: 'Vermin', year: 1980 },
    plate: '#6d7f34',
    missMark: `<g transform="translate(12 18) scale(0.8)">${cabbage(0, 0)}</g>`,
    how: [
        'Every step left or right swings both brooms, at the hole on each side of you.',
        'The earth stirs, a head comes up, then the whole mole. Bop it once you can see its head. Each one scores 1.',
        'Standing beside a hole isn’t enough: you have to step to swing. At the end of the row, push the same way to swing on the spot.',
        'Leave a mole too long and it’s off with a cabbage. Three cabbages end the game.',
    ],
    games: { a: 'One or two moles', b: 'The whole family' },
    still: ['guy-1', 'down-1', 'bonk-2', 'mole-0-2', 'mole-3-1', 'mole-4-3'],
    create: (options) => new CabbagePatrol(options),
    art,
};
