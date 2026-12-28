import { Game } from '../rules.js';
import { ink, gap, path, ellipse } from '../lcd.js';

const rows = [0, 1, 2, 3];
const steer = key => key === 'left' ? -1 : key === 'right' ? 1 : 0;

class Weasel extends Game {
    constructor(options) {
        super(options);
        this.phase = 1;
        this.restart();
    }

    beatMs() { return this.pace(620, 360); }
    get duel() { return this.phase % 8 === 0; }

    restart() {
        this.x = 1;
        this.y = 1;
        this.streak = this.passed = 0;
        this.key = this.pose = null;
        this.wave();
    }

    wave() {
        this.column = 6;
        this.wind = this.pick([-1, 1]);
        this.target = this.pick(rows);
        this.free = this.duel || this.mode === 'b' ? -1 : this.pick(rows.filter(y => y !== this.target));
        this.past = false;
        if (this.duel) this.sounds.push('shot');
    }

    button(key) { this.key ??= key; }

    // A press plays the next beat at once, so the weasel answers the button. Two quick presses still play two beats.
    passing() { if (this.key && this.sinceBeat >= 130) this.sinceBeat = this.beatMs(); }

    beat() {
        const key = this.key;
        this.key = null;
        const dx = steer(key);
        const wind = this.column === 5 ? this.wind : 0;
        const x = this.x + dx + wind;
        if (wind && (x < 0 || x > 2)) return this.miss([this.player(), 'wind' + wind]);
        this.pose = key;
        this.x = Math.min(2, Math.max(0, x));
        if (key === 'flap') {
            this.y = Math.min(3, this.y + 1);
            this.sounds.push('tick');
        } else if (!dx) {
            if (!this.y) return this.miss([this.player(), 'splash' + this.x]);
            this.y--;
        }

        // A step towards a moving thorn can cross it between two places.
        this.column--;
        if (this.column <= this.x && !this.past) {
            if (this.y !== this.target && this.y !== this.free)
                return this.miss([this.player(), 'thorn' + this.column + this.y]);
            this.past = true;
            if (!this.duel) {
                if (this.y === this.target) {
                    this.point(Math.min(4, 1 + Math.floor(this.streak / 20)));
                    this.streak++;
                } else this.streak = 0;
            }
        }
        if (this.column > 0) return;
        if (++this.passed === 5) {
            if (this.duel) this.point(50, 'fanfare');
            this.phase++;
            this.passed = 0;
        }
        this.wave();
    }

    advise() {
        if (this.key) return null;
        if (this.column === 5) return this.wind > 0 ? 'left' : 'right';
        if (this.column === 6 && this.x !== 1) return this.x ? 'left' : 'right';
        if (this.past) return this.x > 1 ? 'left' : 'right';
        if (this.y !== this.target) return this.y < this.target ? 'flap' : null;
        return 'right';
    }

    player() { return (this.pose ?? 'sink') + this.x + this.y; }

    lit() {
        const ids = [this.player(), 'wake' + this.column, 'flag' + (this.phase - 1) % 8];
        if (this.column >= 5) ids.push('wind' + this.wind);
        if (this.duel) ids.push(this.column >= 5 ? 'shoot' : 'aim');
        for (const y of rows) {
            if (y === this.target) {
                if (!this.duel && !this.past && this.column) ids.push('ball' + this.column + y);
            } else if (y !== this.free) ids.push('thorn' + this.column + y);
        }
        return ids.filter(id => !this.missed.includes(id));
    }
}

const at = (x, y, art, transform = '') => `<g transform="translate(${x} ${y}) ${transform}">${art}</g>`;
const balloon = ink('M0 12C-16 3-12-15 0-14C15-14 14 4 2 12L5 16H-4Z')
    + gap('M-8-2Q-9-11 0-11Q-5-8-5-3Z');
const burr = ink('M-5-9L-3-22L3-10L14-17L10-5L22-2L11 3L18 14L5 10L2 22L-4 10L-16 17L-11 4L-22 0L-11-5L-16-16Z')
    + gap('M-8-4Q-4-7 0-2Q4-7 8-4L4 2L0 0L-4 2ZM-5 7Q0 1 5 7L0 5Z');

function weasel(pose) {
    const up = pose === 'flap';
    const glide = pose === 'left' || pose === 'right';
    const coat = ink('M-6 4C-12 7-8 20-18 19Q-24 18-23 11C-33 24-17 31-9 23Q-5 29 4 25L11 29Q18 28 10 22Q12 13 6 8Z')
        + gap('M4 11Q10 16 6 22Q0 21 0 12ZM-25 19Q-20 26-14 21Q-22 28-25 19Z');
    const face = ink('M-8 8Q-16-5-7-5L-4-2Q3-6 9 1L14 3Q22 0 17 7Q15 14 3 14L-8 11L-12 7Z')
        + gap('M-8 3Q-6-1-2 4Q4 0 7 5L14 6Q9 14-1 10ZM-10-2L-6 0L-9 1Z')
        + ink('M2 5Q6 2 6 7Q3 10 2 5ZM7 10L13 8Q10 11 7 10Z');
    const arms = up ? ink('M-6 17Q-22 17-23 3L-18 6L-16 1Q-13 12-5 11ZM6 15Q17 14 21 4L24 8L28 6Q25 21 7 20Z')
        : glide ? ink('M5 14Q13 19 21 12L25 14L21 16Q25 21 6 19ZM-4 14L-22 10L-16 16L-20 17L-6 19Z')
        : ink('M-6 12Q-18 14-17 21L-11 18L-12 22L-4 17ZM7 15L16 23L20 22L17 18L20 17L8 12Z');
    return at(0, 0, ink('M-11-10L-4 7H-2L-9-11ZM10-10L-1 6H1L12-10Z')
        + at(-11,-18,balloon,'scale(.85)') + at(10,-19,balloon,'scale(.85)')
        + coat + arms + face, pose === 'left' ? 'scale(-1 1)' : '');
}

function magpie(shoot) {
    const head = ink('M-19-7Q-26-33-3-36L9-42L6-36L18-39Q10-31 14-14L9 1L-11 2L-31-10Z')
        + gap('M-18-26L-5-22Q-11-13-18-26ZM-17-6Q-5-9-3-14L3-2L-13-1Z');
    const pipe = ink('M-38-13H-12V-6H-38Z') + (shoot ? ink('M-40-14L-50-24L-41-20ZM-41-6L-52 2L-41-1Z') : '');
    return ink('M-10-6Q-24 24 7 29L21 61L22 43L29 52L20 15Q28-6 7-18Z')
        + gap('M-9 1Q-13 17 4 24Q-4 14 2 0ZM9-4Q25 1 17 23L14 9L12 17Z')
        + at(0,0,head + pipe, shoot ? '' : 'rotate(18)')
        + ink('M6 2Q-12 8-21-8L-24-3L-29-5Q-24 13 4 12Z');
}

function art() {
    let print = path('M0 0H480V300H0Z','#d3e8df') + ellipse(407,88,37,37,'#ffe6a6')
        + path('M0 199Q65 130 165 213Q310 142 480 194V270H0Z','#a9c597')
        + path('M0 235Q91 209 217 240Q365 186 480 229V300H0Z','#8bbab8')
        + path('M0 0H480V42H0Z','#f5eacb');
    for (const x of [23,196,342]) {
        print += at(x,220,path('M0 0V-38L46-89L94-38V0Z','#fff0cf')
            + path('M0-38L46-89L21-38V0H0ZM35-38L46-89L58-38V0H35ZM74-38L46-89L94-38V0H74ZM46-89V-108L70-101L46-96Z','#dc9987'));
    }
    for (const x of [228,284,412]) print += at(x,280,ellipse(2,4,29,3,'#e0efe0')
        + path('M-18-10Q-5-4 4-11Q1-27 12-24Q22-23 18-12Q24 6-5 2Z','#fff3d0')
        + path('M17-18L27-14L17-12Z','#c57639') + ellipse(13,-19,2,2,'#574f51'));
    const segments = { aim: at(446,143,magpie(false)), shoot: at(446,143,magpie(true)) };
    for (let i = 0; i < 8; i++) segments['flag' + i] = at(143+i*20,11,ink('M0 0H15L8 19Z'));
    for (const d of [-1,1]) segments['wind'+d] = at(338,20,ink('M-25-7Q-16-14-13-4H6V-13L25 0L6 13V5H-9Q-13 17-21 8L3 0L-24 1Z'),`scale(${d} 1)`);
    for (let i = 0; i <= 6; i++) {
        const x = 34 + 57*i;
        // A drifting water lily and its ripples run along the near bank.
        segments['wake'+i] = at(x,293,ink('M-26 0Q-17-4-5-3L2 0L0-4Q19-4 19 0Q12 6-26 2L-10 1ZM20-2L44-1L22 1ZM25 3L37 4H20Z')
            + ink('M-7-3Q-17-5-17-13L-9-9L-5-18L-1-9L7-13Q5-4-7-3Z') + gap('M-12-9L-5-5L1-9Q-4-1-12-9Z'));
        if (i < 3) segments['splash'+i] = at(x,275,ink('M-21 7L-30-9L-12-2Q-24-31-4-8L4-22L8-5L26-13L15 7Z'));
        for (const y of rows) {
            const cy = 243 - 56*y;
            segments['thorn'+i+y] = at(x,cy,burr);
            if (i) segments['ball'+i+y] = at(x,cy,balloon + ink('M0 15Q-7 21 1 25L4 24Q-4 21 3 15Z'),'scale(1.12)');
            if (i < 3) for (const pose of ['sink','flap','left','right']) {
                if ((pose === 'flap' && !y) || (pose === 'sink' && y === 3)) continue;
                segments[pose+i+y] = at(x,cy,weasel(pose),'scale(.91)');
            }
        }
    }
    return { print, segments, score: [14,6], misses: [387,9] };
}

export default {
    id: 'pop-goes-the-weasel', name: 'Pop Goes the Weasel',
    tagline: 'Help a weasel catch the runaway balloons above the duck pond.',
    like: { name: 'Balloon Fight', year: 1988 },
    pad: 'flap', plate: '#196f76',
    missMark: at(12,12,burr,'scale(.55)'),
    games: { a: 'Two ways through', b: 'One way through' },
    how: [
        'Everything takes a step when you do, and carries on without you if you wait. Flap to rise a step. Do nothing to sink. Steer left or right to stay level.',
        'Watch the arrow. On its second step the wind blows you one step. Steer against it to stay put.',
        'Catch the balloons. Each balloon scores 1 point. After 20 in a row each scores 2, after 40 each scores 3 and after 60 each scores 4. Let one go and you start again at 1.',
        'The flags count phases of five flights each. Every eighth phase, dodge five volleys from the magpie for 50 points.',
        'A thorn, a dip in the pond or a gust past the edge costs a miss. Start that phase again with a fresh streak.',
    ],
    still: ['flap11','wake4','ball42','thorn40','thorn43','flag0'],
    create: options => new Weasel(options), art,
};
