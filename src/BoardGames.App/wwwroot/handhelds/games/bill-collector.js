import { Game } from '../rules.js';
import { ink, gap, path, ellipse, limb } from '../lcd.js';

const heights = [181, 229, 277, 345, 395, 445];
const last = heights.length - 1;
const towards = (x, goal) => x === goal ? null : x < goal ? 'right' : 'left';

class Bill extends Game {
    constructor(options) {
        super(options);
        this.fuse = 0;
        this.restart();
    }

    restart() {
        this.x = this.fox = 3;
        this.air = [];
        this.wait = this.load = this.tip = this.fire = this.run = 0;
        this.goal = this.drain = null;
        this.lid = 0;
    }

    beatMs() { return this.pace(405, 250); }
    get open() { return this.mode === 'a' || this.lid < 16; }

    passing(ms) {
        for (const key of ['tip', 'fire', 'run']) this[key] = Math.max(0, this[key] - ms);
    }

    beat() {
        if (this.air[0]?.step === last) return this.miss(['burst-' + this.air[0].x, 'open']);
        this.lid = (this.lid + 1) % 26;
        this.empty();
        for (const f of this.air) f.step++;
        if (this.goal !== null) this.fox += Math.sign(this.goal - this.fox);
        if (this.wait === 0) {
            this.air.push({ x: this.fox, step: 0 });
            const near = [0,2,1,0,5,4][this.fox];
            this.goal = near && this.rng() < 0.6 ? near : this.pick([1,2,3,4,5].filter(x => x !== this.fox));
            // A pair near a drain can come in quick succession. Allow 160 ms
            // per step via the right drain if the lid could shut on the way.
            const sum = this.fox + this.goal;
            const left = this.mode === 'a' || (this.lid + last) % 26 < 12;
            const steps = left ? Math.min(sum, 12 - sum) : 12 - sum;
            this.wait = Math.max(2, Math.abs(this.goal - this.fox), Math.ceil(steps * 160 / 250));
            this.sounds.push('shot');
        } else {
            this.sounds.push('tick');
        }
        this.wait--;
        this.catch();
    }

    catch() {
        const f = this.air[0];
        if (f?.step !== last || this.x !== f.x) return;
        if (this.load === 3) return this.miss(['burst-' + this.x]);
        this.air.shift();
        this.load++;
        this.point();
        const next = this.air[0]?.x ?? this.goal;
        const left = this.mode === 'a' || this.lid < 12;
        this.drain = left && this.x + next <= 6 ? 0 : this.load === 3 ? 6 : null;
    }

    empty() {
        if (!this.load || !(this.x === 6 || this.x === 0 && this.open)) return;
        if (!this.x) {
            this.fuse += this.load;
            if (this.fuse >= 6) {
                this.fuse -= 6;
                this.fire = 950;
                this.point(20, 'fanfare');
            }
        }
        this.sounds.push('drop');
        this.load = 0;
        this.tip = 300;
        this.drain = null;
    }

    button(key) {
        this.x = Math.max(0, Math.min(6, this.x + (key === 'left' ? -1 : 1)));
        this.run = 170;
        this.tip = 0;
        this.empty();
        this.catch();
    }

    advise() {
        if (this.hold) return null;
        return towards(this.x, this.drain ?? this.air[0]?.x ?? this.fox);
    }

    lit() {
        const ids = ['fox-' + this.fox, !this.open ? 'down' : this.mode === 'b' && this.lid >= 13 ? 'closing' : 'up'];
        if (this.air.at(-1)?.step === 0) ids.push('throw-' + this.fox);
        for (const f of this.air) ids.push('fall-' + f.x + '-' + f.step);
        if (this.tip) ids.push('tip-' + this.x);
        else {
            ids.push('bird-' + this.x, (this.run ? 'stride-' : 'feet-') + this.x, 'bill-' + this.x + '-' + this.load);
        }
        for (let i = 0; i < this.fuse; i++) ids.push('spark-' + i);
        if (this.fire) ids.push('fire');
        return ids;
    }
}

const at = (x, y, body, transform = '') => `<g transform="translate(${x} ${y}) ${transform}">${body}</g>`;
const rocket = ink('M-9-6H9V10H13L0 21-13 10H-9ZM-2-5Q5-12-3-15L0-18Q9-12 2-4ZM-6-13L-16-10-10-17-16-22-7-21-4-29-2-21 6-23 0-17Z')
    + gap('M-6-2H5L-6 5ZM6 2V8H-4Z');
const fox = ink('M-13-18C-39-10-27-51-63-39C-48-33-64 13-16 0L-32 13-43 12Q-47 22-27 20L-9 10Q4 2 11 17L28 17Q29 8 18 9L10-11Q19-17 18-25L39-35L23-40L27-63L10-51L-12-61L-8-39L-18-33L-10-30Z')
    + gap('M-57-38Q-43-42-36-32L-43-33-40-26-49-27ZM-8-54L2-48-5-43ZM21-55L20-44 14-26Q-2-31 4-26L-1-32Q9-28 31-35L12-23Q0-11-8-20L0-19Z')
    + gap('M7-41a4 5 0 1 0 8 0a4 5 0 1 0-8 0M-11-7Q-4-2 6-9Q1 3-11-7Z')
    + ink('M11-42h3v5h-3ZM32-39Q44-41 37-32Z');
const pelican = ink('M-28 18C-28 44-7 44 10 35L36 24L30 37L42 36Q24 70-9 66C-47 63-42 34-41 13Q-58 1-42-16L-52-20-38-23-44-30Q-18-32-15-9L-14 12Z')
    + gap('M-36-12a8 9 0 1 0 16 0a8 9 0 1 0-16 0M-36 18Q-40 52-14 51Q-35 45-33 18ZM-6 43Q6 49 27 37L14 49L23 47Q4 64-12 53Z')
    + ink('M-28-14a3 5 0 1 0 6 0a3 5 0 1 0-6 0M-48-25L-45-36Q-28-45-17-34L-9-30-23-26Z')
    + gap('M-42-32L-22-33-24-30-42-29Z');
const feet = ink('M-13 61L-8 62-9 77Q7 78 5 84H-17ZM8 61H13V75Q29 77 27 83H7Z');
const stride = ink('M-15 61L-9 64-29 79-38 65Q-35 59-29 69ZM7 62L12 59 27 73Q36 62 40 69L28 84Z');
function bill(n) {
    const sag = 13 + 8 * n;
    return ink(`M-33-2L33 0Q42 3 31 12L31 7Q8 ${sag+9}-17 ${sag-4}Q-30 ${sag-7}-33-2Z`)
        + gap(`M-26 4H28Q-6 ${sag+10}-26 4Z`)
        + Array.from({ length: n }, (_, i) => at(-14 + i*13, 11, rocket, 'scale(.37)')).join('');
}

function art() {
    const segments = {
        up: ink('M8 589L12 540H20L17 589Z'),
        closing: ink('M8 586L56 547 62 555 15 591Z'),
        down: ink('M8 582H79V591H8Z'),
        fire: ink('M13 221C-6 189 26 181 16 157Q32 161 33 184C51 163 36 139 54 121C48 157 94 174 63 222Z')
            + gap('M26 216Q16 199 35 189L34 204Q48 197 49 178Q70 202 51 216Z'),
        open: ink('M166 476L124 448V560L166 579ZM314 476L356 448V560L314 579Z')
            + gap('M132 462L159 480V566L132 554ZM323 480L348 462V554L323 566Z'),
    };
    let print = path('M0 0H480V300H0Z','#c2deda') + ellipse(407,95,43,43,'#f4d992')
        + path('M0 132V83H50V113H98V93H139V127H325V97H359V121H437V77H480V150H0Z','#92bfbd')
        + path('M0 136H480V612H0Z','#edcfaa') + path('M0 136H480V151H0ZM0 590H480V612H0Z','#ad604b')
        + path('M78 154H402V300H78ZM78 312H402V590H78Z','#f7e5be')
        + path('M165 580V478A75 66 0 0 1 315 478V580Z','#99b6ae','#527b80',7)
        + ellipse(240,506,51,51,'#688f95') + ellipse(240,506,43,43,'#b9d1c4')
        + path('M203 506Q231 477 260 502L277 489V523L260 511Q231 535 203 506Z','#578189')
        + ellipse(218,504,4,4,'#f6dfb8')
        + path('M7 226V189H68V226ZM7 589H78V612H7ZM402 589H473V612H402Z','#774936')
        + path('M9 190L65 224M65 190L9 224','none','#c58b54',6)
        + '<text x="240" y="33" text-anchor="middle" font-size="21" font-weight="bold" fill="#356474">FISH BANK</text>'
        + '<text x="38" y="253" text-anchor="middle" font-size="22" fill="#973d33">+20</text>';
    for (let i = 0; i < 6; i++) {
        print += ellipse(37,266+i*5,24,2,'#d99d70');
        if (i < 5) segments['spark-' + i] = at(15+i*11,280,rocket,'scale(.35)');
    }
    for (let i = 0; i <= 6; i++) {
        const x = 45 + 65*i;
        const face = i > 3 ? 'scale(-1 1)' : '';
        const bird = body => at(x,495,body,face + (i === 0 || i === 6 ? ' scale(.84 1)' : ''));
        segments['bird-' + i] = bird(pelican);
        segments['feet-' + i] = bird(feet);
        segments['stride-' + i] = bird(stride);
        for (let n = 0; n <= (i === 6 ? 0 : 3); n++) segments['bill-' + i + '-' + n] = bird(bill(n));
        if (!i || i === 6) {
            segments['tip-' + i] = at(x,495,feet + pelican + at(-18,0,at(18,0,bill(0)),'rotate(52)') + at(15,70,rocket,'scale(.5)'), i ? 'scale(.84 1)' : 'scale(-.84 1)');
            continue;
        }
        segments['fox-' + i] = at(x,115,fox,face);
        segments['throw-' + i] = at(x,115,limb([[0,-18],[26,-5],[7,25]],9),face);
        heights.forEach((y,j) => segments['fall-' + i + '-' + j] = at(x,y,rocket,'scale(.88)'));
        segments['burst-' + i] = at(x,486,ink('M-48 0L-20-9-36-39-6-21 5-53 14-20 43-31 25-6 51 7 18 15 29 40 0 25-28 42-18 14Z')
            + gap('M-19-4L-7-7 0-22 6-8 24 0 7 6 1 20-6 8Z'));
    }
    return { print, segments, score: [15,9], misses: [383,10] };
}

export default {
    id: 'bill-collector',
    name: 'Bill Collector',
    tagline: 'Can a pelican keep a fox with fireworks out of the fish bank?',
    like: { name: 'Safebuster', year: 1988 },
    screens: 2, pad: 'sides', plate: '#276675', freshFrame: true,
    missMark: at(12,15,rocket,'scale(.57)'),
    games: { a: 'Both drains stay open', b: 'The left drain has a lid' },
    how: [
        'Move under each firework to catch it for 1 point. Your bill holds three.',
        'Run to either end to tip them out. On the left, each batch of six sets fire to the fox’s store for 20 points. Count the little rockets below the crate.',
        'In Game B the lid shuts for a few seconds at a time. It tilts before it shuts. Wait for it to lift or run to the right.',
        'A fourth firework in your bill or one that hits the vault costs a miss. Three misses end the game.',
    ],
    still: ['fox-4','throw-4','fall-4-0','fall-2-4','bird-2','bill-2-3','feet-2','up','spark-0','spark-1','spark-2'],
    create: options => new Bill(options),
    art,
};
