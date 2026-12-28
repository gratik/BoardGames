import { Game } from '../rules.js';
import { ink, gap, path, ellipse } from '../lcd.js';

const daylight = 25;
const paths = [0, 1, 2, 3];

class Garden extends Game {
    constructor(options) {
        super(options);
        this.round();
    }

    get forgivenAt() { return [300]; }
    beatMs() { return this.pace(390, this.mode === 'b' ? 245 : 275); }

    round() {
        this.paths = paths.map(() => ({ ribbon: true }));
        this.restart();
    }

    restart() {
        this.x = 1;
        this.y = this.age = this.sweep = 0;
        const order = [...paths];
        for (const p of this.paths) {
            const slot = order.splice(Math.floor(this.rng() * order.length), 1)[0];
            p.head = p.ribbon ? 3 + Math.floor(this.rng() * 3) : 5;
            p.count = p.ribbon && p.head < 5 ? 2 : 1;
            p.wait = 7 + slot * 3;
        }
    }

    button(key) {
        if (this.sweep) return;
        const p = this.paths[this.x];
        if (key === 'down' && p.head === this.y + 1) {
            this.point(p.count * (this.age <= 18 ? 2 : 1), 'shot');
            p.ribbon = false;
            p.head = 6;
            p.count = 0;
            p.wait = this.mode === 'a' ? 5 : 10;
            this.sweep = 2;
            return;
        }
        const x = this.x + (key === 'left' ? -1 : key === 'right' ? 1 : 0);
        const y = this.y + (key === 'up' ? -1 : key === 'down' ? 1 : 0);
        if (this.paths[x] && y >= 0 && y < 5 && y < this.paths[x].head) {
            this.x = x;
            this.y = y;
        }
    }

    beat() {
        if (this.sweep && !--this.sweep && this.paths.every(p => !p.ribbon)) {
            this.sounds.push('stage');
            this.round();
            return;
        }
        if (++this.age >= daylight && this.paths.some(p => p.ribbon)) {
            this.miss(['quick']);
            return;
        }
        for (const [x, p] of this.paths.entries()) {
            if (--p.wait === 0) {
                p.wait = this.mode === 'a' ? 7 : 5;
                if (p.head === 6) p.count = 1;
                else if (this.mode === 'a') p.count = 2;
                p.head--;
                if (p.head === 1 || (x === this.x && p.head === this.y)) {
                    this.miss(['nip' + x + p.head]);
                    return;
                }
            }
            if (this.mode === 'b' && this.age % 3 === 0 && p.head + p.count < 6) p.count++;
        }
    }

    advise() {
        if (this.sweep) return null;
        const due = p => p.wait + (p.head - 2) * (this.mode === 'a' ? 7 : 5);
        const next = paths.filter(x => this.paths[x].ribbon).sort((a,b) =>
            due(this.paths[a]) - due(this.paths[b]))[0];
        if (next === this.x) {
            const p = this.paths[next];
            return p.wait === 1 && this.y === p.head - 2 ? null : 'down';
        }
        if (this.y) return 'up';
        return next < this.x ? 'left' : 'right';
    }

    lit() {
        const ids = [];
        if (!this.hold) ids.push((this.sweep ? 'brush' : 'walk') + this.x + this.y);
        if (this.age <= 18) ids.push('quick');
        for (let i = 0; i < daylight - this.age; i++) ids.push('sand' + i);
        this.paths.forEach((p,x) => {
            if (p.ribbon) ids.push('flag' + x);
            for (let i = 0; i < p.count; i++) {
                const y = p.head + i;
                if (y > 1 && !(this.hold && y === this.y && x === this.x))
                    ids.push((i === 0 && p.wait <= 2 ? 'honk' : 'bird') + x + y);
            }
        });
        return ids;
    }
}

const at = (x,y,body,extra = '') => `<g transform="translate(${x} ${y}) ${extra}">${body}</g>`;
const feather = ink('M-10 12L-4 3Q-10-12 11-13Q13-6 8-3L5-3L8-1Q6 5-2 5L-7 13Z')
    + gap('M-4 4Q-2-5 8-10Z');

function goose(warn) {
    const body = ink('M-12-2Q2-11 14 0L27-7L24 2L28 0Q22 18 2 17Q-18 17-19 5Z')
        + gap('M-6 3Q3-6 17 5L12 6L18 8Q1 20-6 3Z')
        + ink('M-1 5Q6 10 12 8Q5 14-1 5ZM-9 14L-9 20L-17 25L-5 24L-4 14ZM6 15L9 22L5 26L17 24L11 14Z');
    const neck = warn ? 'M-18 8Q-24-2-20-19L-10-18Q-15-4-6 3Z'
        : 'M-18 9C-29-2-4-7-14-12L-5-16C6-3-14-1-6 4Z';
    const head = ink('M-7 6L-18 3L-9-1Q-10-10 0-10Q11-10 10 1Q7 10-7 6Z')
        + gap('M-5-4a3 3 0 1 0 6 0a3 3 0 1 0-6 0M-12 3L-6 1L-7 4Z');
    return body + ink(neck) + at(warn ? -15 : -10,warn ? -20 : -12,head)
        + (warn ? ink('M-3-17L7-28L10-23ZM-1-12L15-16L14-11Z') : '');
}

function badger(sweep) {
    const coat = ink('M-14-5Q-25 4-19 17L-26 22Q-21 27-10 23L-8 17H1L4 25H16Q19 20 11 18Q18 4 6-7ZM-18 14Q-33 16-31 2L-26 5L-28-1Q-20 0-16 9Z')
        + gap('M-9 9Q-2 12 4 9Q5 15-2 16Q-9 15-9 9ZM-23 11L-29 7L-24 14Z');
    // Black bands over the eyes on a white face: nothing says badger faster.
    const face = ink('M-18-18Q-20-28-11-27Q0-33 11-27Q20-28 18-18Q17-5 5 3Q0 6-5 3Q-17-5-18-18Z')
        + gap('M-3-27Q0-29 3-27L4-11Q6-3 0-2Q-6-3-4-11ZM-15-17Q-13-6-6-1Q-10-10-11-20ZM15-17Q13-6 6-1Q10-10 11-20Z')
        + gap('M-9.5-14a2.2 2.2 0 1 0 4.4 0a2.2 2.2 0 1 0-4.4 0M5.1-14a2.2 2.2 0 1 0 4.4 0a2.2 2.2 0 1 0-4.4 0')
        + ink('M-4-3Q0-6 4-3Q3 2 0 2Q-3 2-4-3Z');
    const broom = ink('M-2-21H2V9L11 23Q2 28-11 23L-3 9Z')
        + gap('M-5 12H5V15H-5ZM-6 23L-2 17L-3 24ZM2 24L2 17L5 23Z');
    return coat + at(-2,sweep ? 2 : -2,face,sweep ? 'rotate(18)' : '')
        + at(sweep ? 17 : 22,sweep ? 7 : 0,broom,sweep ? 'rotate(23)' : 'rotate(-12)')
        + ink(sweep ? 'M1 6Q6 17 18 13Q25 5 16 6L8 3Z' : 'M0 5Q13 14 24 4Q25-3 18 0L8 2Z');
}

function art() {
    const segments = { quick: at(147,23,ink('M-13-14H14V-9L5 0L14 10V14H-13V10L-5 0L-13-9Z')
        + gap('M-8-9H9L0-2ZM-7 10L0 4L8 10Z')) };
    for (let i = 0; i < daylight; i++) segments['sand'+i] = at(25+i*10,43,ink('M0 0H8V6H0Z'));
    const green = '#47714b';
    let print = path('M0 0H300V480H0Z','#faf0cf');
    const signs = ['M0-11L11 0L0 11L-11 0Z','M-11 9L0-11L11 9Z','M0-10A10 10 0 1 1-1-10Z','M-4-11H4V-4H11V4H4V11H-4V4H-11V-4H-4Z'];
    for (const i of paths) {
        const x = 38+75*i;
        print += at(x,42,path('M-38 0H37V438H-38Z',['#ffc7a5','#d4e597','#b0dedb','#e6c7db'][i])
            + path('M-38 0H37V34H-38ZM-38 411H37V438H-38Z','#94bd75')
            + at(0,110,path('M-27 31Q-42 17-28 15Q-28 4-16 11Q-6 5-6 20Q-3 33-27 31Z',green)
                + path('M-29 18Q-20 19-17 28Q-17 16-10 16Q-18 12-20 21Z','#d9eb91'))
            + at(12,20,path(signs[i],green))
            + at(-16,19,path('M-14 15V-5L-9-10L-4-5V15ZM0 15V-5L5-10L10-5V15Z','#f6e4b2')
                + path('M-19 6H15','none','#ba8550',4))
            + at(0,424,path(signs[i],green)));
        segments['flag'+i] = at(x+29,63,ink('M-4-13H4V13L0 9L-4 13Z'));
        for (let j = 0; j < 6; j++) {
            const y = 108+62*j;
            print += at(x,y,path('M-36-30V23M-36 25L-32 18','none','#94a276',2)
                + ellipse(0,27,23,3,'#aeac814f')
                + path('M29 24Q18 14 27 15L30 21Q33 8 35 17Z','#719760'));
            if (j > 1) for (const warn of [false,true])
                segments[(warn ? 'honk' : 'bird')+i+j] = at(x,y,goose(warn),i < 2 ? 'scale(-1 1)' : '');
            if (j === 5) continue;
            segments['walk'+i+j] = at(x,y,badger(false), (i+j)%2 ? 'scale(-1 1)' : '');
            if (!j) continue;
            segments['brush'+i+j] = at(x,y,badger(true));
            segments['nip'+i+j] = at(x,y,ink('M-28-15L-14-11L-8-29L3-15L21-23L18-6L31 1L15 10L18 25L0 17L-18 27L-15 11L-31 4L-19-3Z')
                + gap('M-5-12H5L3 5H-3ZM-3 8H3V14H-3Z'));
        }
    }
    return { print, segments, score: [20,6], misses: [190,9] };
}

export default {
    id: 'wild-goose-chase', name: 'Wild Goose Chase',
    tagline: 'Help a badger sweep the geese away from the lettuces.',
    like: { name: 'Crab Grab', year: 1984 },
    tall: true, pad: 'arrows', plate: '#517853',
    games: { a: 'The geese soon come back', b: 'More geese join the chase' },
    forgiven: 'At 300 points all misses are forgiven.',
    missMark: at(11,12,feather),
    how: [
        'Walk to the spot just above a goose. Press Down to sweep the whole path clear. Sweep all four ribbons away to start a new garden.',
        'Each goose scores 2 points while the hourglass shows and 1 after that. Clear the ribbons before the bar runs out or take a miss.',
        'A goose stretches its neck before it steps. Sweep it away or step aside. Guard the lettuces below the top walk. A nip or a lost lettuce costs a miss. Three misses end the game.',
        'In Game A the geese soon return and walk slowly. In Game B they stay away longer but new geese join the queues.',
    ],
    still: [...Array.from({length: 20}, (_,i) => 'sand'+i),'walk11','bird02','bird03','honk12','bird13','bird14','bird33','bird32','flag0','flag1','flag3','quick'],
    create: options => new Garden(options), art,
};
