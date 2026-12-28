import { Game } from '../rules.js';
import { ink, gap, path, ellipse } from '../lcd.js';

const lanes = [0, 1, 2, 3, 4];
const towards = (x, goal) => x === goal ? null : x < goal ? 'right' : 'left';

class Whale extends Game {
    constructor(options) {
        super(options);
        this.level = 0;
        this.rack();
        this.restart();
    }

    get forgivenAt() { return [300]; }
    beatMs() { return this.pace(225, this.mode === 'b' ? 145 : 165); }

    rack() {
        this.level++;
        this.time = 360;
        this.clean = true;
        this.wall = this.level < 3 ? -1 : this.pick(lanes);
        this.lamps = [
            lanes.map(x => x === this.wall ? 0 : 2),
            lanes.map(x => x === this.wall ? 0 : this.level > 1 && (x + this.level) % 2 ? 2 : 1),
            lanes.map(() => 1),
        ];
    }

    restart() {
        this.x = this.ball = this.goal = 2;
        this.y = 3;
        this.aim = this.dry = 0;
        this.fall();
    }

    fall() {
        this.rising = false;
        this.land = this.pick(lanes.filter(x => x !== this.ball));
    }

    button(key) {
        const step = key === 'left' ? -1 : 1;
        const field = this.aim ? 'goal' : 'x';
        this[field] = Math.max(0, Math.min(4, this[field] + step));
    }

    get bar() { return Math.ceil(this.time / 30); }
    visible(beat) { return this.mode === 'a' || this.dry === 3 || beat % 7 !== 6; }

    strike(y, x) {
        this.dry = 0;
        const left = --this.lamps[y][x];
        if (!left) this.point(3 - y);
        else this.sounds.push('low');
        if (this.lamps.slice(1).some(row => row.some(Boolean))) {
            if (!y) this.clean = false;
            return;
        }
        const top = this.lamps[0].filter((_, i) => i !== this.wall);
        if (this.clean && !y && left && top.every(n => n === 1)) this.point(30, 'home');
        if (!top.some(Boolean)) {
            this.point(5 * this.bar, 'stage');
            this.rack();
        }
    }

    beat() {
        if (this.time) this.time--;
        if (this.aim) {
            if (--this.aim) return;
            this.rising = true;
            this.sounds.push('shot');
        }
        if (this.rising) {
            this.ball += Math.sign(this.goal - this.ball);
            const row = --this.y;
            if (row > 2) return;
            // Contact uses the glass as it looked during the beat just finished.
            const hit = this.visible(this.beats - 1) && this.lamps[row][this.ball];
            if (row === 1 && this.ball === this.wall) this.y++; // Rebound below the plate.
            else if (!hit && row) return;
            if (hit) this.strike(row, this.ball);
            else if (++this.dry === 4) return this.miss(['splash' + this.x]);
            this.fall();
        } else if (this.y < 7) {
            this.y++;
            if (this.y >= 3) this.ball += Math.sign(this.land - this.ball);
        } else if (this.x !== this.ball) {
            this.miss(['splash' + this.ball]);
        } else {
            this.aim = 3;
            this.sounds.push('tick');
        }
    }

    advise() {
        if (!this.aim) return this.rising ? null : towards(this.x, this.land);
        for (const row of [...this.lamps].reverse()) {
            const n = Math.max(...row);
            if (n) return towards(this.goal, row.indexOf(n));
        }
        return null;
    }

    lit() {
        const ids = [(this.aim ? 'blow' : 'swim') + this.x];
        if (!this.hold) ids.push('ball' + this.ball + this.y);
        if (this.aim) ids.push('aim' + this.goal);
        else if (!this.rising) ids.push('land' + this.land);
        if (this.wall >= 0) ids.push('wall' + this.wall);
        for (let i = 0; i < this.bar; i++) ids.push('bar' + i);
        for (let i = 0; i < Math.min(3, this.dry); i++) ids.push('foam' + i);
        if (this.visible(this.beats)) this.lamps.forEach((row, y) => row.forEach((n, x) => {
            if (this.ball === x && this.y === y && !this.hold) return;
            if (n) ids.push('lamp' + x + y);
            if (n === 2 && y) ids.push('band' + x);
            if (n === 1 && !y && this.beats % 2) ids.push('flash' + x);
        }));
        return ids;
    }
}

const at = (x, y, body, turn = '') => `<g transform="translate(${x} ${y}) ${turn}">${body}</g>`;
const ball = ink('M-11 0a11 11 0 1 0 22 0a11 11 0 1 0-22 0')
    + gap('M-8 0Q-6-9 3-8Q-4-4-4 2Z');

function whale(blow) {
    const tail = blow ? 'M-12 8Q-26 4-24-11Q-32-9-32-21Q-23-20-21-15Q-18-22-11-21Q-11-11-19-11Q-17-2-8-4Z'
        : 'M-9 9Q-24 9-25-3Q-33 1-34-9Q-28-10-24-7Q-23-14-15-15Q-14-6-21-4Q-16 2-9-4Z';
    return ink(tail) + ink('M-19 3Q-15-16 3-16C24-18 30 3 20 11Q7 22-15 10Z')
        + gap('M-13 7Q4 14 21 3Q15 20-13 7ZM-8-10Q-1-15 7-12L3-10Z')
        + ink('M-8 4Q-6 22-17 16L-14 5ZM5 10L8 15L6 15ZM12 8L15 13L13 14Z')
        + gap(blow ? 'M7-2Q11-10 16-3Q11-5 7-2Z' : 'M8-4a4 5 0 1 0 8 0a4 5 0 1 0-8 0')
        + (blow ? ink('M-3-15Q-6-32-19-30Q-14-42 0-25Q9-45 19-32Q5-30 3-15ZM-21-25Q-25-17-17-20ZM17-29Q12-19 22-23Z')
            : ink('M11-4a2 3 0 1 0 4 0a2 3 0 1 0-4 0'));
}

function art() {
    const segments = {};
    const teal = '#387779', cream = '#fff1cf';
    let print = path('M0 0H300V480H0Z', '#bbdfdf')
        + path('M0 0H300V60H0Z', cream)
        + path('M0 41H300V60H0Z', '#95bab4')
        + path('M3 32L13 10L23 32ZM263 14Q275 2 287 14Q274 10 275 23Z', teal);
    ['#f4aba1','#ffd789','#c8dfa4'].forEach((colour, y) => {
        print += at(0,60 + y*48,path('M0 0H300V48H0Z',colour)
            + path('M0 3Q150 12 300 3','none','#a27352',2)
            + `<text x="6" y="32" fill="#70442f" font-size="21" font-weight="bold">${3-y}</text>`);
    });
    // A striped beacon on the breakwater and a little fleet under sail.
    print += ellipse(228,265,35,35,cream)
        + path('M0 349Q60 316 100 345T200 337T300 326V480H0Z','#83baba')
        + path('M0 371L18 339L44 323L78 349L102 371Z',teal)
        + path('M26 339L34 262H53L62 339ZM31 255V236H56V255Z',cream)
        + path('M24 237L43 218L63 237ZM25 254H62V262H25ZM32 279L55 267L57 283L30 295ZM28 312L59 296L61 312L27 328Z','#c96550')
        + path('M164 340L197 285V340ZM202 340V298Q228 314 227 340Z',cream)
        + path('M157 345H236L223 356H172Z',teal)
        + path('M0 375Q30 361 60 375T120 375T180 375T240 375T300 375V480H0Z','#92ced3')
        + path('M0 453Q25 440 50 453T100 453T150 453T200 453T250 453T300 453V480H0Z','#569ca9');
    for (let i = 0; i < 12; i++) segments['bar'+i] = at(28+i*20,45,ink('M0 0H16L13 11H-3Z'));
    for (let i = 0; i < 3; i++) segments['foam'+i] = at(122+i*22,25,ink('M0 0L6-13L12 0Z'));
    for (const i of lanes) {
        const x = 46+i*52;
        for (let y = 0; y <= 7; y++) {
            const cy = 84+y*44 + Math.min(y,2)*4;
            segments['ball'+i+y] = at(x,cy,ball);
            if (y > 2) continue;
            segments['lamp'+i+y] = at(x,cy,ink('M-3-18H3V-14L14-10L11-7Q18 2 10 11L14 16H-14L-10 11Q-18 2-11-7L-14-10L-3-14Z')
                + gap('M-7-7H7Q13 2 6 9H-6Q-13 2-7-7Z') + ink('M0 7Q-6 4 1-5Q0 0 4 2Q5 7 0 7Z'));
        }
        segments['wall'+i] = at(x,132,ink('M-20-12H20V12H-20Z') + gap('M-16 6L-8-7H-3L-11 6ZM0 6L8-7H13L5 6Z'));
        segments['band'+i] = at(x,132,ink('M-18-3H18V3H-18Z'));
        segments['flash'+i] = at(x,84,ink('M-16 0L-24-5V5ZM16 0L24-5V5ZM-15-10L-22-13L-19-17ZM15-10L22-13L19-17Z'));
        segments['aim'+i] = at(x,219,ink('M-12 6L0-7L12 6L0 1Z'));
        segments['land'+i] = at(x,372,ink('M-12-6L0 7L12-6L0-1Z'));
        segments['splash'+i] = at(x,457,ink('M-21 4L-26-13L-9-3L0-21L7-3L23-13L18 5Z'));
        for (const pose of ['swim','blow']) segments[pose+i] = at(x,432,whale(pose === 'blow'),i > 2 ? 'scale(-1 1)' : '');
    }
    return { print, segments, score: [26,5], misses: [183,7] };
}

export default {
    id: 'thar-she-blows', name: 'Thar She Blows',
    tagline: 'Can a little whale put out every lantern in the harbour?',
    like: { name: 'Spitball Sparky', year: 1984 },
    tall: true, plate: '#296f81', demoLimit: 200,
    games: { a: 'Steady lanterns', b: 'Faster play in patches of fog' },
    forgiven: 'At 300 points all misses are forgiven.',
    missMark: at(12,13,ball),
    how: [
        'Swim under the down arrow to catch the ball. While the whale blows, tap left or right to aim the up arrow. It remembers your last shot.',
        'Break lanterns for 1, 2 or 3 points from bottom to top. The top row and barred lanterns take two hits. Striped plates never break.',
        'For 30 extra points, clear the lower rows before touching the top row. Then hit each top lantern once so they all flash together. Clear the rack for 5 points per bar left.',
        'In Game B the ball passes through hidden lanterns. After three empty shots the fog lifts.',
        'A dropped ball or four empty shots in a row cost a miss. Count empty shots by the triangles. Three misses end the game.',
    ],
    still: ['swim2','ball43','land1','lamp00','flash0','lamp10','lamp20','lamp30','lamp40','lamp01','lamp21','lamp31','lamp12','lamp32','lamp42',...lanes.map(i => 'bar'+i)],
    create: options => new Whale(options), art,
};
