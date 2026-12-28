import { Game } from '../rules.js';
import { ink, gap, path, ellipse } from '../lcd.js';

const wrap = x => (x + 7) % 7;
const step = key => key === 'left' ? -1 : key === 'right' ? 1 : 0;
const solid = () => Array(7).fill(2);
const height = 10;

class Belfry extends Game {
    constructor(options) {
        super(options);
        this.floor = 0;
        this.restart();
    }

    get forgivenAt() { return [300]; }
    beatMs() { return this.pace(640, 380); }

    boards() {
        const tiles = solid();
        const hole = this.pick([0,1,2,3,4,5,6]);
        tiles[hole] = 0;
        // The first ten floors are for finding your feet: no thorns, and no bat coming straight at you.
        return { tiles, thorn: this.score < 10 ? -1 : wrap(hole + this.pick([-1,1])) };
    }

    restart() {
        this.x = 3;
        this.prize = null;
        this.base = { tiles: solid(), thorn: -1 };
        this.above = this.boards();
        this.top = this.boards();
        this.arrive();
    }

    arrive() {
        this.key = null;
        this.pose = 'stand';
        this.hung = false;
        this.age = 0;
        this.slide = this.floor % 3 === 2;
        this.builder = wrap(this.x + 3);
        // A close swoop needs a sidestep before the first jump. Only offer
        // one on firm boards with a clear escape, never on a sliding row.
        const close = this.score >= 10 && !this.slide && (this.footing(-1) || this.footing(1))
            && this.rng() < (this.mode === 'b' ? .65 : .4);
        this.bat = wrap(this.x + (close ? -2 : 1));
    }

    button(key) { this.key ??= key; }

    // A press plays the next beat at once, so the ferret answers the button. Two quick presses still play two beats.
    passing() { if (this.key && this.sinceBeat >= 130) this.sinceBeat = this.beatMs(); }

    fall(...ids) {
        this.floor = Math.max(0, this.floor - 7);
        this.miss(ids);
    }

    climb() {
        this.point();
        this.floor++;
        this.base = this.above;
        this.above = this.top;
        this.top = this.boards();
        this.arrive();
        if (this.floor % height) return;
        this.prize = this.floor % (5 * height) ? 'rope' : 'horn';
        this.x = 3;
        this.tries = 2;
        this.sounds.push('stage');
    }

    bonus(key) {
        if (this.pose === 'grab' || this.pose === 'blow' || this.pose === 'lost') {
            this.restart();
            return;
        }
        this.pose = key === 'jump' ? 'reach' : 'stand';
        if (key === 'jump') {
            this.tries--;
            if (this.age % 7 === 3) {
                this.pose = this.prize === 'horn' ? 'blow' : 'grab';
                this.point(this.pose === 'blow' ? 30 : 20, 'fanfare');
                return;
            }
        }
        if (++this.age === 14 || !this.tries) {
            this.pose = 'lost';
            if (this.prize === 'horn') this.fall('asleep');
        }
    }

    beat() {
        const key = this.key;
        this.key = null;
        if (this.prize) return this.bonus(key);
        const dx = step(key);
        if (this.pose === 'rise') {
            // Hang on to the edge for a step before falling, so there is time to look for a landing.
            if (!dx && !this.safe(this.x) && !this.hung) { this.hung = true; return; }
            this.x = wrap(this.x + dx);
            if (!this.safe(this.x)) return this.fall('tumble' + this.x);
            return this.climb();
        }

        const jumping = key === 'jump';
        const old = this.x;
        this.age++;
        this.base.tiles[this.builder] = 2;
        this.builder = wrap(this.builder + 1);
        this.bat = wrap(this.bat + 2);
        if (this.slide && this.age % 2 === 0) {
            this.base.tiles.unshift(this.base.tiles.pop());
            if (this.base.thorn >= 0) this.base.thorn = wrap(this.base.thorn + 1);
            if (!jumping) this.x = wrap(this.x + 1);
        }
        this.x = wrap(this.x + dx);
        this.pose = jumping ? 'bump' : dx ? key : 'stand';
        if (this.x === this.bat) return this.fall('bat' + this.bat);
        if (!jumping && (this.x === this.builder || (dx < 0 && old === this.builder)))
            return this.fall('bug' + this.builder);
        if (jumping) {
            this.sounds.push('tick');
            const tiles = this.above.tiles;
            if (tiles[this.x]) tiles[this.x]--;
            if (!tiles[this.x]) {
                if (this.above.thorn === this.x) this.above.thorn = -1;
                this.pose = 'rise';
                return;
            }
        }
        if (!this.base.tiles[this.x] || this.base.thorn === this.x || this.age >= 8)
            this.fall('tumble' + this.x);
    }

    footing(dx) {
        const x = wrap(this.x + dx);
        return this.base.tiles[x] && x !== this.base.thorn;
    }

    safe(x) { return this.above.tiles[x] && this.above.thorn !== x; }

    advise() {
        if (this.key) return null;
        if (this.prize) return this.age % 7 === 3 && this.pose !== 'grab' && this.pose !== 'blow' ? 'jump' : null;
        if (this.pose === 'rise') {
            const left = wrap(this.x - 1);
            const right = wrap(this.x + 1);
            // Prefer a landing below the next opening.
            if (this.safe(right) && (!this.safe(left) || !this.top.tiles[right])) return 'right';
            return 'left';
        }
        if (wrap(this.bat + 2) === this.x) return this.footing(-1) ? 'left' : 'right';
        return 'jump';
    }

    lit() {
        if (this.prize) {
            const ids = [this.pose + '3', 'stage'];
            if (this.pose === 'blow') ids.push('blast');
            else if (this.pose !== 'lost') ids.push(this.prize + (this.age % 7));
            if (this.prize === 'horn') ids.push(this.pose === 'blow' ? 'awake' : 'asleep');
            for (let i = 0; i < this.tries; i++) ids.push('try' + i);
            return ids.filter(id => !this.missed.includes(id));
        }
        const ids = [this.pose + this.x, 'bug' + this.builder, 'bat' + this.bat];
        if (this.slide) ids.push('slide');
        if (this.age >= 6) ids.push('warning');
        for (const [r, row] of [this.base, this.above, this.top].entries()) {
            row.tiles.forEach((tile, i) => {
                if (tile) ids.push((tile === 1 ? 'split' : 'wood') + r + i);
            });
            if (row.thorn >= 0) ids.push('thorn' + r + row.thorn);
        }
        return ids.filter(id => !this.missed.includes(id));
    }
}

const at = (x,y,body,t = '') => `<g transform="translate(${x} ${y}) ${t}">${body}</g>`;
const wing = ink('M-4 0Q-13-19-32-16Q-22-11-26 1Q-16-5-14 7Q-6 3-5 14Z')
    + gap('M-8-1Q-12-9-24-13Q-13-6-12 0Z');
const bat = wing + at(0,0,wing,'scale(-1 1)')
    + ink('M-10-15L-4-9H4L10-15Q12 4 0 15Q-11 6-10-15Z')
    + gap('M-7-6L-1-3Q-6 2-7-6ZM7-6L1-3Q6 2 7-6ZM-4 3H4L2 8L0 5L-2 8Z');
const beetle = ink('M-20-9Q-23-28-6-31Q-4-42 4-39L1-31Q8-32 12-26Q18-36 22-29L15-24Q25-7 10-6L16-1H5L1-7H-6L-9-1H-21L-14-8Z')
    + gap('M-18-13Q-18-26-6-28L-4-12ZM-2-28Q4-29 5-12H0ZM8-23Q17-29 17-17Q10-9 8-23Z')
    + ink('M12-21Q16-24 16-18Q12-16 12-21ZM-27-31L-22-39L-13-35L-16-29L-5-18L-10-15L-21-27Z');
const bramble = ink('M-20 0L-27-21L-13-13L-11-29L-3-17L5-36L9-15L23-24L18-8L28-10L22 0Z')
    + gap('M-14-4L-18-12L-8-4ZM-2-5L4-21L4-5ZM10-5L17-14L14-5Z');

function ferret(pose) {
    const leap = ['rise','reach','grab','bump'].includes(pose);
    const run = pose === 'left' || pose === 'right';
    const face = ink('M-9-40Q-15-56-2-50Q8-55 14-44L21-41Q29-45 25-37Q22-29 4-30L-9-33L-13-40Z')
        + gap('M-7-47L-3-45L-7-43ZM-7-40Q-2-46 3-41Q9-46 13-40L21-37Q15-30 1-34Z')
        + ink('M6-40Q11-43 10-37Q6-35 6-40ZM12-34Q17-38 19-36Z');
    const tail = leap ? ink('M-7-17Q-29-20-22 1Q-18 11-8 6Q-21 1-5-9Z')
        : ink('M-7-19C-22-6-28-18-24-33C-42-12-22 3-5-10Z') + gap('M-27-21Q-28-10-19-10Q-26-13-27-21Z');
    const paws = leap ? ink('M-4-24Q-23-35-22-54L-18-50L-14-56Q-15-39 2-34ZM7-24Q26-27 26-53L21-49L18-54Q18-34 6-33Z')
        : pose === 'blow' ? ink('M2-23L27-41L32-36L11-16Z')
        : ink('M6-29Q14-19 22-27L26-22Q18-10 5-19Z');
    const feet = run || leap ? ink('M-11-15L-24-6L-20 0L-2-9ZM2-11L13 0L25-6Q24-11 15-8L11-17Z')
        : ink('M-12-14L-16 0H-1Q2-5-7-6L1-10L6 0H19Q21-5 12-6L9-17Z');
    return at(0,0,tail + feet + ink('M-7-37Q-11-22-16-14Q-12-4 8-8Q16-18 7-35Z')
        + gap('M4-31Q13-19 5-11Q-6-15 4-31Z') + paws
        + at(0,0,face,leap ? 'rotate(-19 0 -38)' : ''),
        pose === 'left' ? 'scale(-1 1)' : pose === 'lost' ? 'scale(1 .62)' : run ? 'skewX(-9)' : '');
}

function gargoyle(awake) {
    return ink('M-29-20Q-47-25-44-48Q-33-32-17-37Q1-43 16-36Q37-35 41-49Q46-24 27-18L35-6L30-8Q36 19 16 25L22 41H-26L-17 24Q-40 17-32-10L-39-7Z')
        + gap('M-23 10Q0 1 23 10L16 18L11 11L-9 11L-16 18Z')
        + (awake ? gap('M-26-21L-5-14L-6-8L-28-17ZM25-21L5-14L6-8L28-17ZM-25-10Q-15 12-5-4ZM25-10Q15 12 5-4Z') + ink('M-18-6H-13V0H-18ZM18-6H13V0H18ZM-55-21L-73-38L-58-39ZM-54-9L-76-13L-72-2Z')
            : gap('M-26-13Q-16-3-6-11Q-15 3-26-13ZM26-13Q16-3 6-11Q15 3 26-13Z') + ink('M-60-36H-39L-51-24H-39V-19H-62L-49-31H-60Z'));
}

function art() {
    let print = path('M0 0H480V300H0Z','#d1a78b');
    for (let y = 0; y < 300; y += 25)
        print += at(0,y,path('M0 0H480M30 0V25M140 0V25M230 0V25M330 0V25M440 0V25','none','#edc9a1',3));
    for (const x of [83,240,397]) {
        print += at(x,51,path('M-59 229V65Q-59 21 0 0Q59 21 59 65V229Z','#afcccf','#986252',8)
            + path('M-49 221V162L-23 115L-4 159L25 83L52 152V221Z','#8c9eac')
            + path('M0 9V226M-56 77H56','none','#efdbac',7)
            + path('M-5 31Q-6 18 0 19Q7 20 5 31Q22 32 20 49L28 60H-28L-20 49Q-21 32-5 31Z','#d99644','#ab703d',3)
            + ellipse(0,63,6,5,'#a47143'));
    }
    print += path('M0 0H480V43H0Z','#f9e4bb');
    const horn = ink('M-29-3H6L26-16V13L8 3H-3Q2 22-17 13Q-22 8-17 3H-29Z')
            + gap('M-12 3H-8Q-3 13-12 9Z');
    const segments = {
        blast: at(293,183,horn + ink('M32-9L49-22L43-8ZM33-3L58-2L34 3ZM31 6L50 12L46 18Z')),
        warning: ink('M212 10H222L219 25H215ZM214 29H220V35H214Z'),
        slide: ink('M227 19H262V10L281 23L262 36V27H227Z'),
        asleep: at(370,100,gargoyle(false)), awake: at(370,100,gargoyle(true)),
        stage: ink('M178 274H302L293 285H187Z'),
        try0: at(201,22,bat,'scale(.52)'), try1: at(244,22,bat,'scale(.52)'),
    };
    for (const pose of ['reach','lost','grab','blow'])
        segments[pose+'3'] = at(240,pose === 'lost' ? 274 : 221,ferret(pose));
    for (let i = 0; i < 7; i++) {
        const x = 42 + 66*i;
        segments['bug'+i] = at(x,274,beetle);
        segments['bat'+i] = at(x,217,bat);
        segments['tumble'+i] = at(x,259,ink('M-30-20L-14-12L-10-33L0-15L21-30L15-7L31 1L12 5L19 23L-4 10L-25 20L-16 0Z'));
        for (const pose of ['stand','left','right','bump','rise'])
            segments[pose+i] = at(x,pose === 'rise' ? 186 : pose === 'bump' ? 249 : 274,ferret(pose));
        segments['rope'+i] = at(x,169,ink('M-4-123H4V-23C32 9-32 9-4-23Z') + gap('M0-17Q-14-3 0-4Q14-3 0-17Z'));
        segments['horn'+i] = at(x,166,horn);
        for (let r = 0; r < 3; r++) {
            const y = 274 - 82*r;
            segments['wood'+r+i] = at(x,y,ink('M-32 0H32L30 10H-30Z') + gap('M-26 3H-22V7H-26ZM-14 4L21 3L14 6Z'));
            if (r !== 2) segments['split'+r+i] = at(x,y,ink('M-32 0H0L-7 5L-1 10H-30ZM7 0H32V10H6L1 5Z'));
            segments['thorn'+r+i] = at(x,y,bramble);
        }
    }
    return { print, segments, score: [12,6], misses: [387,10] };
}

export default {
    id: 'bats-in-the-belfry', name: 'Bats in the Belfry',
    tagline: 'Can a ferret climb the bell tower before the beetles finish the floors?',
    like: { name: 'Climber', year: 1988 }, pad: 'jump', plate: '#89474a',
    forgiven: 'At 300 points all misses are forgiven.',
    missMark: at(12,12,bat,'scale(.4)'),
    games: { a: 'Steady climb', b: 'Fast climb' },
    how: [
        'Everything takes a step when you do, and carries on without you if you wait. Jump through a gap, or jump twice to break a board. Walk off either edge to come back on the other side.',
        'Once above the floor, step left or right to land on a clear board. You can hang on for one step while you look. Each floor scores 1 point.',
        'Jump over the beetles as they lay boards. Bats swoop two places right each step. Step aside before they land. Avoid holes and thorns. An arrow means the floor slides right every other step.',
        'When the warning lights up, you have two steps to get clear. A fall or a touch costs a miss and drops you seven floors.',
        'Every ten floors you have two jumps to grab a passing bell rope for 20 points. Jump when it is overhead.',
        'Every fifth time, catch the trumpet instead. Wake the gargoyle for 30 points or take a miss.',
    ],
    still: new Belfry({ rng: () => .7 }).lit(),
    create: options => new Belfry(options), art,
};
