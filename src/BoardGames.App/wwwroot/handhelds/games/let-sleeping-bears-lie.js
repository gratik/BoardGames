import { Game } from '../rules.js';
import { ink, gap, path, ellipse, BARS, DIGITS } from '../lcd.js';

const steps = { up: -8, down: 8, left: -1, right: 1 };
function neighbour(p, d) {
    const q = p + d;
    return q >= 0 && q < 40 && Math.abs(q % 8 - p % 8) <= 1 ? q : -1;
}

export function walk(board, mouse, logs, key) {
    const d = steps[key];
    const to = neighbour(mouse, d);
    const blocked = p => p < 0 || board.rocks.includes(p) || p % 8 < board.front;
    if (blocked(to)) return null;
    if (!logs.includes(to)) return { mouse: to, logs };
    const beyond = neighbour(to, d);
    if (blocked(beyond) || logs.includes(beyond) || beyond === board.clock) return null;
    return { mouse: to, logs: logs.map(p => p === to ? beyond : p) };
}

// Search again after a push. Walking without pushing is always reversible.
export function solve(board, push = true) {
    const queue = [{ mouse: board.mouse, logs: board.logs, route: '' }];
    const seen = new Set();
    for (const { mouse, logs, route } of queue) {
        if (mouse === board.clock) return route;
        const id = [mouse, ...logs].join();
        if (seen.has(id)) continue;
        seen.add(id);
        for (const key of Object.keys(steps)) {
            const next = walk(board, mouse, logs, key);
            if (next && (push || logs === next.logs)) queue.push({ ...next, route: route + key[0] });
        }
    }
    return null;
}

const dens = [
    '.#o#.#.. #m..##.. .#....c. .#.#...# .o#####.',
    '..##.##. .#.#o.c# ##.#.... om....#. #...###.',
    '..##..#. .#.o..co .m.#.... .#..#.## .###.###',
    '#..#...# #.o#..c# ##.#.#.# #...o... m.#.##..',
    'o#...#.. ####.#.c ....#.o# #m#....# .#.##...',
    '##.##..# .###.#c. m###.o.. .o...#.. ..#...#.',
    '##..#.c. .#.##.## ....#.#o o#....#. m#.##...',
    'o###..#. ...o..#. ##.##..# m...#..# .#.##.c.',
    '...##.#c m..###.. #..#.#.. o#...o.# ###.#...',
    '##..##.. .o..o.c. m#..###. ##..#... ###...#.',
    '..###... #.##.o.. .....#.c ..#...## mo#..##.', // the one that closes in
    // Found by a search: each needs a push or more, and 9 to 15 steps.
    '......#. ###.#..# #.#..##. c.o..om# .o..#...',
    '.#m#.c#. ##o#.o.# ...#.#.. #...#... .....o.#',
    '#.....## ..#..o.c ..##.o.. o.##.#.. m##..#.#',
    '.o...#.# m#..o..c ..###.o. .####.## #.#.##..',
    '##.#.o.# ###...c. ..m#..#. ...##o.# ##..o..#',
    '...#...# .....### o##...o. ..####oc ...m#...',
    '.#..#.#. .#...#.. ##....oo #c.#.o#m ..#.#..#',
    '#.#...#. ..oo..#. #o#.#.m. .....#.# c.###...',
    '#....... #.#....# .oo.#c## ..o.#.## #.m#..#.',
    '#...#.## ..###.## #...#.#. .oo..o.m ..c#...#',
    '#.##..#. ..##..o. .....##o ...#.##m c.#.##.o',
    '..#.c... .m.####. .o.##... #.o.o... ##..#..#',
    '#..#..m# .#...#.# .#oo...# ...o#.#. ##c.#.#.',
    '....##m. ....#..# c....#.# #..o.oo# #.##...#',
    '....o.## ....#.## ..o...o. ##.#.#.. ..c#.##m',
    '....o.#. .##o#.m. .#o..### .c#..#.. .....###',
    '##.#..c# #.##..#. #m..oo.. #...#.#. ..o....#',
    '#c....## ..#...#. .#..o##. ..#oo.#. .##..m#.',
    '.#.#...# #####.#. m...#o.# .#o..o.c ##...#..',
    '...o..## ..o.#.#. ...#..om #c.##.#. ###...#.',
    '.....##. ..#..#.. .o.#...# #mo#o.#. #.#..c##',
    '#.o..#.c mo....o. #.....#. .##..##. ##.##.##',
    '.c.#..#m #.o#..oo ......#. ..#.#### #..#.#.#',
    '#..c...# #..##### #.#..... #o#.#..m .....o..',
    '.....### ..#.#... #m#.o..# ...#.o.c ##.#.#.#',
    '#.#m...# .#.#.o#. c.#.#... ...#..#. #..o...#',
    '.#.##.#. mo..o... #..###.# #.#o#... #.##c.#.',
    '...o...# ...o#.## #.#.#... mo#...c# ..##.###',
    '##.#..#. ..o..oc# ##..#..# m.o.#.#. ..#.####',
    '.###.### .c#...#. ..oo#..m ...o..#. #...##..',
    'c.####.# #.....o. ...#..o. .#..###o ...#...m',
    '....#### .#oo...# #.m#.o.. ...##... ##.#...c',
    '#o##.c#. m#....## ..oo###. #......# #...#...',
    '#.##..#. #...oo.. ...#.#.. .m..o.#. ##.#.#.c',
    '.c##mo.. ...##..# ....##.# o....o.# .#.#####',
    '..#..... m#####.# o......# .###.oo. ...##..c',
    'm#...#.. ..o.#### ..o..o.. ...##..# .###c..#',
    '.c.###.. .....#mo .#....o. #.##.##. #.##....',
    '####.m.. .#c#.##o ..o.##.. ..#..#.. .###...#',
    '....o..# ....#.o# o..#.#.# .c##m..# ###.##..',
];
export const DENS = dens.length;

export function maze(index, flip) {
    const rows = dens[index].split(' ');
    if (flip & 1) rows.reverse();
    const cells = rows.flatMap(row => flip & 2 && index !== 10 ? [...row].reverse() : [...row]);
    const find = c => cells.flatMap((v, i) => v === c ? [i] : []);
    return { mouse: find('m')[0], clock: find('c')[0], rocks: find('#'), logs: find('o'), front: 0 };
}

class Bears extends Game {
    constructor(options) {
        super(options);
        this.round = 0;
        this.next();
    }

    get forgivenAt() { return []; }
    get progress() { return Math.floor(this.score / 100); }
    beatMs() { return 1000; }

    next() {
        const n = this.round % (this.mode === 'a' ? 11 : 10);
        this.index = this.round < 10 || n === 10 ? n : this.another();
        this.flip = this.pick([0,1,2,3]);
        this.restart();
    }

    /** Any den but the first easy ones, the one that closes in and the one just played. */
    another() {
        const last = this.index;
        return this.pick([...dens.keys()].filter(i => i > 3 && i !== 10 && i !== last));
    }

    restart() {
        this.seconds = this.mode === 'a' ? 40 : Math.max(7, 40 - this.round);
        this.sinceBeat = 0;
        this.restore();
    }

    restore() {
        Object.assign(this, maze(this.index, this.flip));
        this.age = this.push = this.failed = 0;
        this.route = null;
    }

    passing(ms) {
        this.age += ms;
        this.push = Math.max(0, this.push - ms);
    }

    beat() {
        if (--this.seconds === 0) return this.miss(['awake']);
        if (this.seconds <= 5) this.sounds.push('low');
        if (this.index !== 10 || this.seconds % 3 !== 1) return;
        this.sounds.push('rattle');
        if (this.mouse % 8 === this.front) {
            const next = walk(this, this.mouse, this.logs, 'right');
            if (!next) return this.miss(['awake', 'crush']);
            this.move(next);
            if (this.index !== 10) return;
        }
        this.front++;
        this.route = null;
    }

    button(key) {
        const next = walk(this, this.mouse, this.logs, key);
        if (next) return this.move(next);
        if (++this.failed < 3) return;
        this.seconds = Math.max(0, this.seconds - 3);
        if (!this.seconds) return this.miss(['awake']);
        this.restore();
        this.sounds.push('drop');
    }

    move(next) {
        this.failed = 0;
        this.route = null;
        this.push = this.logs === next.logs ? 0 : 180;
        Object.assign(this, next);
        if (this.mouse === this.clock) {
            this.point(100 + this.seconds, 'home');
            this.round++;
            this.next();
        } else this.sounds.push(this.push ? 'rattle' : 'tick');
    }

    advise() {
        if (this.hold || this.age < 800) return null;
        this.route ??= solve(this) ?? '';
        return Object.keys(steps).find(k => k[0] === this.route[0]) ?? null;
    }

    lit() {
        const ids = [(this.push ? 'heave-' : 'mouse-') + this.mouse, 'alarm-' + this.clock];

        for (const p of this.rocks) if (p % 8 >= this.front) ids.push('rock-' + p);
        for (const p of this.logs) if (p % 8 >= this.front) ids.push('log-' + p);
        for (let i = 0; i < this.front; i++) ids.push('slide-' + i);
        if (this.index === 10) ids.push('warning');
        if (!this.hold && !this.over) ids.push(this.beats % 2 ? 'snore' : 'sleep');
        if (this.age < 1200) ids.push('bird-' + Math.floor(this.age / 300));
        for (const [i, n] of [...String(this.seconds).padStart(2, '0')].entries())
            for (const b of DIGITS[n]) ids.push('time-' + i + b);
        return ids;
    }
}

const at = (x,y,body,transform = '') => `<g transform="translate(${x} ${y}) ${transform}">${body}</g>`;
const alarm = ink('M-15-11A19 19 0 0 1 15-11Q25 4 13 15L18 21 13 23 8 18Q0 21-8 18L-13 23-18 21-13 15Q-25 4-15-11ZM-23-12Q-21-26-7-21ZM23-12Q21-26 7-21ZM-3-22H3V-16H-3Z')
    + gap('M-14 1a14 14 0 1 0 28 0a14 14 0 1 0-28 0')
    + ink('M-2-10H2V0L10 4 8 8-2 3Z');
const mouse = ink('M-13 13C-32 15-29-5-21-3Q-15-2-20 3Q-25-1-23 6Q-22 10-15 9Q-18-5-7-9C-19-24 5-30 6-14Q16-22 16-9L23 0Q30 2 23 6L13 8Q10 15 4 15Q14 20 4 21H-13Q-19 18-13 13Z')
    + gap('M-8-15a5 5 0 1 0 10 0a5 5 0 1 0-10 0M9-6a3 3 0 1 0 6 0a3 3 0 1 0-6 0M-11 14Q-9 1 0 7Q-7 6-8 15ZM3 4Q6 9 16 5Q8 14 3 4Z');
const pushing = ink('M-12 15C-30 13-31-9-21-6Q-16-4-21 0Q-26-3-23 4Q-21 9-15 9C-12 0-15-4-6-8C-18-22 5-29 6-14Q17-22 16-9L24-1Q28 4 20 5L9 7L25 8V15L4 14L8 21H-19Z')
    + gap('M-8-14a5 5 0 1 0 10 0a5 5 0 1 0-10 0M7-7L16-3 7-2 11-4ZM-9 14Q-8 2 2 7Q-4 7-6 15ZM3 8L21 11 6 12Z')
    + ink('M-25-21L-13-11-26-15ZM-23-26L-10-16-16-26Z');
const rock = ink('M-26 21L-27-6-16-23 12-26 26-10 25 20 15 25-17 25Z')
    + gap('M-22-6L-13-19 10-21-6-16ZM4-15L18-9 10 5 12-7ZM-18 17L20 13 13 20Z');
const log = ink('M-24-19Q-28-23-18-24H18Q25-24 25-16V16Q25 24 18 24H-18Q-26 24-24 16Z')
    + gap('M-20-17H20V17H-20Z')
    + ink('M-17 0L-9-8V-3H-3V-9H-8L0-15 8-9H3V-3H9V-8L17 0 9 8V3H3V9H8L0 15-8 9H-3V3H-9V8Z');
function bear(awake) {
    return ink('M-76 23C-91-11-59-56-17-40L7-34C-1-56 27-64 30-42Q47-45 56-34C70-50 88-30 72-20L76-2Q96 6 79 23Q61 34 39 27Q25 40 3 30Q-33 42-52 31Q-69 39-76 23Z')
        + gap('M14-39Q10-52 23-43ZM63-30Q76-37 70-25ZM36 6Q55-17 77 4Q88 21 61 23Q43 22 36 6ZM-65 20Q-57-3-32 7Q-53 6-57 23L-22 26Q-59 34-65 20ZM-4 22Q-1 4 22 13Q3 12 3 25L27 24Q8 33-4 22Z')
        + ink('M51 3Q57-4 68 2Q68 9 61 11V16H57V11Q49 8 51 3Z')
        + (awake ? gap('M24-17a9 10 0 1 0 18 0a9 10 0 1 0-18 0M52-16a7 9 0 1 0 14 0a7 9 0 1 0-14 0')
            + ink('M31-22h6v10h-6ZM56-21h5v9h-5ZM32-55L24-76 36-78ZM46-52L52-73 61-68Z')
            : gap('M19-17Q29-7 42-18Q31 1 19-17ZM51-17Q60-9 67-18Q61-2 51-17Z'));
}

function art() {
    const segments = {};
    let print = path('M0 0H480V300H0Z','#bdd9e5') + ellipse(131,90,37,37,'#f9f1c7');
    for (const x of [5,52,107,365,418,469])
        print += at(x,156,path('M-9 4V-44H9V4Z','#78645b') + path('M0-111L-29-60H-17L-43-22H42L19-60H30Z','#58807b')
            + path('M0-114L-25-72-7-79 2-70 11-78 23-73ZM-17-58L-34-34-17-43 1-36 24-45 34-34 18-59Z','#eff5eb'));
    print += path('M0 130Q112 113 202 147H279Q384 112 480 132V300H0Z','#fcfcf1')
        + path('M0 152Q118 130 210 166H270Q390 129 480 154V300H0Z','#a47763')
        + path('M9 300Q-4 127 199 187L221 211V154H259V209Q455 115 471 300Z','#e9c697')
        + ellipse(240,149,39,10,'#654b45') + path('M0 312H480V612H0Z','#9e7057');
    for (let p = 0; p < 40; p++) {
        const x = 37 + p%8*58, y = 346 + Math.floor(p/8)*58;
        print += at(x,y,path('M-28-28H28V28H-28Z',p%2 === Math.floor(p/8)%2 ? '#fae8c4' : '#efd6ac'));
        segments['mouse-' + p] = at(x,y,mouse);
        if (p >= 8 && p < 32) segments['heave-' + p] = at(x,y,pushing);
        segments['log-' + p] = at(x,y,log);
        segments['rock-' + p] = at(x,y,rock);
    }
    for (let i = 0; i < dens.length; i++) for (let f = 0; f < 4; f++) {
        const p = maze(i,f).clock;
        segments['alarm-' + p] = at(37+p%8*58,346+Math.floor(p/8)*58,alarm);
    }
    for (let i = 0; i < 7; i++)
        segments['slide-' + i] = at(8+i*58,317,ink('M0 0H45L56 28 45 56 56 85 45 114 56 143 45 172 56 201 45 230 56 259 45 290H0Z')
            + gap('M8 5H15V285H8ZM20 123L43 145 20 167V154L29 145 20 136Z'));
    segments.warning = ink('M199 226L216 241 199 256V247H185V235H199ZM281 226L298 241 281 256V247H267V235H281Z');
    for (const pose of ['sleep','snore','awake']) {
        const body = bear(pose === 'awake');
        segments[pose] = at(93,257,body,'scale(.94)') + at(389,258,body,'scale(-.88 .88)')
            + (pose === 'awake' ? '' : at(pose === 'sleep' ? 175 : 194,pose === 'sleep' ? 210 : 187,ink('M0 0H21L10 15H21V20H0L12 5H0Z')));
    }
    const pie = ink('M-19-4L-86 15-65 15-81 24-21 10Q9 24 19 3L43-2 20-8Q10-32-8-13Z')
        + gap('M8-12a3 3 0 1 0 6 0a3 3 0 1 0-6 0M-21 6Q0 7 14-4Q10 18-21 6Z');
    for (let i = 0; i < 4; i++) {
        const wing = i%2 ? ink('M-5-6Q-38-46-66-34L-50-26-62-26Q-31 1-5 2Z')
            : ink('M-7-8Q-30-13-55 29L-41 23-46 33Q-18 23-7-8Z');
        segments['bird-' + i] = at([230,239,320,424][i],i === 3 ? 94 : 79,pie + wing + gap('M-14-5L-32-12-26-4-34 1Z'))
            + (i < 3 ? at(240,104+i*25,alarm,'scale(.65)') : '');
    }
    for (const i of [0,1]) for (const [bar,d] of Object.entries(BARS))
        segments['time-' + i + bar] = at(219+i*23,259,ink(d));
    segments.crush = ink('M198 218L240 235 282 218 258 242 282 255 240 248 198 255 221 242Z');
    return { print, segments, score: [12,8], misses: [383,8] };
}

export default {
    id: 'let-sleeping-bears-lie',
    name: 'Let Sleeping Bears Lie',
    tagline: 'A magpie drops alarm clocks down the burrow. Can a mouse save the bears’ sleep?',
    like: { name: 'Bomb Sweeper', year: 1987 },
    screens: 2, pad: 'arrows', plate: '#754561', freshFrame: true, demoLimit: 1500, idleMs: 125000,
    forgiven: 'Misses are never forgiven.',
    missMark: at(12,15,alarm,'scale(.5)'),
    games: { a: 'The walls move after every ten mazes', b: 'The time falls from 40 seconds to 7' },
    how: [
        'Reach the clock for 100 points plus the seconds left. The time is between the bears.',
        'Walk round rocks. Push a marked block in any direction if the next space is empty.',
        'Stuck? Bump into a wall three times in a row to start the maze again. It costs three seconds.',
        'In Game A you have 40 seconds. Every eleventh maze closes from the left. Keep ahead of the wall.',
        'If the clock rings or the wall squashes you, you miss and try again. Three misses end the game.',
    ],
    still: (() => { const game = new Bears({ rng: () => 0 }); game.index = 4; game.restart(); return game.lit(); })(),
    create: options => new Bears(options),
    art,
};
