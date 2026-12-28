import { Game } from '../rules.js';
import { ink, gap, path, ellipse, limb, LOWER } from '../lcd.js';

class HoseThere extends Game {
    constructor(options) {
        super(options);
        this.restart();
    }

    restart() {
        this.otter = 1;
        this.rung = this.away = this.leak = this.bulge = 0;
        this.water = 6;
        this.fires = [];
        this.nextFire = 1;
        this.nextLeak = this.mode === 'b' ? 6 : 9;
        this.lastLane = -1;
        this.patch = false;
        this.splash = -1;
    }

    beatMs() { return this.pace(390, this.mode === 'b' ? 275 : 295); }

    button(key) {
        if (key === 'left' || key === 'right') {
            this.otter = Math.max(0, Math.min(3, this.otter + (key === 'left' ? -1 : 1)));
        } else if (key === 'up' || key === 'down') {
            this.rung = Math.max(0, Math.min(3, this.rung + (key === 'up' ? 1 : -1)));
            this.patch = !!this.leak && this.leak === this.rung;
            if (this.patch) {
                this.leak = 0;
                this.sounds.push('home');
            }
            if (!this.rung) this.away = 0;
        }
    }

    pump() {
        if (this.rung) this.away++;
        if (this.water) this.water--;
        // The bulge stalls at a split. A drowsy pumper manages alternate strokes.
        if (!this.leak && (this.away < 4 || this.away === 5)) {
            if (++this.bulge === 4) {
                this.bulge = 0;
                this.water = 6;
            }
        }
        if (!this.leak && --this.nextLeak === 0) {
            this.leak = this.pick([1, 2, 3].filter(r => r !== this.rung && (r > 1 || this.mode === 'a')));
            this.nextLeak = (this.mode === 'b' ? 7 : 10) + this.pick([0, 1, 2, 3]);
            this.sounds.push('rattle');
        }
    }

    beat() {
        this.patch = false;
        this.splash = -1;
        // Give each window a full beat, including the last one below the roof.
        const hit = this.fires.find(f => f.lane === this.otter && f.age >= 3);
        if (hit && this.water) {
            this.fires.splice(this.fires.indexOf(hit), 1);
            this.splash = hit.lane;
            this.point();
        }
        for (const fire of this.fires) {
            if (++fire.age === 8) {
                this.miss(['flare' + fire.lane, 'ouch' + this.otter]);
                return;
            }
        }
        this.pump();
        if (--this.nextFire === 0) {
            const free = [0, 1, 2, 3].filter(i => i !== this.lastLane && !this.fires.some(f => f.lane === i));
            this.lastLane = this.pick(free);
            this.fires.push({ lane: this.lastLane, age: 0 });
            this.nextFire = (this.mode === 'b' ? 3 : 4) + this.pick([0, 1]);
            this.sounds.push('tick');
        }
    }

    advise() {
        if (this.hold || this.over) return null;
        const fire = this.fires[0];
        const aim = fire && fire.lane !== this.otter ? (fire.lane < this.otter ? 'left' : 'right') : null;
        if (aim && fire.age >= 5 && this.water) return aim;
        if (this.leak) return this.rung < this.leak ? 'up' : 'down';
        if (aim) return aim;
        return this.rung ? 'down' : null;
    }

    lit() {
        const ids = ['pig' + this.rung + (this.patch ? 'fix' : ''),
            this.away >= 6 ? 'sleep' : this.away >= 4 ? 'nod' : 'pump' + (this.beats % 2)];
        if (this.leak) ids.push('split' + this.leak);
        else ids.push('water' + this.bulge);
        if (!this.hold && !this.over) {
            ids.push('otter' + this.otter);
            if (this.water) ids.push('jet' + this.otter);
        }
        for (let j = 0; j < Math.ceil(this.water / 2); j++) ids.push('tank' + j);
        if (this.splash >= 0) ids.push('splash' + this.splash);
        for (const f of this.fires) if (f.age < 8) ids.push('fire' + f.lane + '-' + Math.floor(f.age / 3));
        return ids;
    }
}

export default {
    id: 'hose-there',
    name: 'Hose There?',
    tagline: 'The bakery is on fire. Can you keep the tortoise awake and the water running?',
    like: { name: 'Mickey & Donald', year: 1982 },
    screens: 2,
    pad: 'hose',
    plate: '#a23e32',
    missMark: '<g transform="translate(12 28) scale(.55)">' + flame() + '</g>',
    how: [
        'Line up the otter with a fire. Hold your place as it climbs into the top two rows of windows. The hose sprays by itself. Each fire you put out scores 1 point.',
        'Watch the bulge climb the hose. It fills the roof tank. A leak stops the flow, but you can still use the water in the tank.',
        'Climb to the leak to mend it. Hurry back to the foot of the ladder or the tortoise will slow down and fall asleep.',
        'A fire on the roof singes the otter and costs a miss. Three misses end the game.',
    ],
    games: { a: 'Fires start farther apart', b: 'Faster fires and more leaks high up' },
    still: ['otter2', 'jet2', 'fire0-2', 'fire3-0', 'tank0', 'tank1', 'pig2', 'water3', 'pump1'],
    create: options => new HoseThere(options),
    art,
};

function flame() {
    return ink('M-5 0Q-25-4-17-28Q-13-19-9-20C-16-33 5-37-2-50Q15-41 10-23L17-32Q27-5 6 0Z')
        + gap('M-4-4Q-13-9-9-17L-5-13Q1-18 0-28Q12-11 4-4Z');
}

const at = (x, y, body) => `<g transform="translate(${x} ${y})">${body}</g>`;

function otter(hot) {
    // Paddle tail, webbed feet and a broad whiskered muzzle under a fire helmet.
    const tail = ink('M-8-23C-31-13-45-19-57-32Q-54-4-12-6Z')
        + gap('M-49-21Q-36-11-19-14Q-38-8-49-21Z');
    const head = ink('M-16-48Q-23-55-14-57Q-8-67 7-61Q17-58 17-48Q30-47 24-38Q19-31 5-32Q-15-31-16-48Z')
        + gap('M-7-42Q-1-50 10-44Q18-48 22-41Q17-33 6-36Q-4-34-7-42Z')
        + ink('M8-45Q14-49 17-45L13-41ZM-13-42L4-41V-39L-14-39ZM-10-33L3-38L4-36L-8-31Z')
        + (hot ? gap('M0-55L9-51L0-47V-50L4-51L0-52Z') : gap('M2-52a3 3 0 1 0 6 0a3 3 0 1 0-6 0'))
        + ink('M-24-54L-17-59Q-12-75 4-71Q15-70 18-59L24-55Z')
        + gap('M-12-59Q-9-68 0-68L-5-59ZM5-67L12-65L10-59H5Z');
    return tail + ink('M-11-39Q-27-18-13-9L-21-3Q-23 2-4 0L-2-10H5L9 0H25Q26-6 15-7Q20-25 8-36Z')
        + gap('M-5-30Q-10-17 0-14L10-15L6-28ZM-15-12L-12-16L-8-13L-11-9Z')
        + (hot ? at(-4,-3,head) + limb([[-8,-28],[-27,-30],[-31,-49]],8)
            + limb([[9,-25],[26,-30],[29,-49]],8) + ink('M-42-52L-49-64L-43-65ZM31-55L37-68L42-63Z')
            : head + ink('M-32-5Q-30-30-4-26L24-24L30-29L36-12L21-8L20-16Q-24-25-25-5Z')
                + limb([[-9,-29],[-3,-16],[15,-23]],9)
                + gap('M-11-26Q-4-15 10-20Q-4-11-11-26ZM24-22L28-24L31-15L27-14Z'));
}

function hedgehog(rung, fix) {
    const body = ink('M-20-18L-36-27Q-46-25-44-34Q-41-39-36-33L-22-39L-13-55L-8-50L2-64L6-55L21-63L19-52L34-54L29-44L43-40L34-32L45-23L32-19L38-8L20-10Q2 1-20-18Z')
        + gap('M-33-30Q-18-34-14-45Q-7-40-1-44Q11-47 9-36Q5-31 0-34Q7-16-5-13Q-17-12-24-23Z')
        + ink('M-20-34a3 4 0 1 0 6 0a3 4 0 1 0-6 0M-28-25Q-20-24-16-28Q-18-20-26-22ZM2-39q5-6 4 2Z')
        + gap('M11-47L17-52L14-43ZM22-38L30-41L24-34ZM12-27L20-33L15-24ZM24-19L31-23L29-17Z');
    const feet = rung % 2 ? limb([[14,-14],[21,-2],[9,0]],9) + limb([[-7,-15],[-18,-20],[-24,-13]],8)
        : ink('M-13-16L-14-7Q-29-6-24 0H-5L-4-13ZM9-15L13 0H30Q32-7 21-7L19-19Z');
    if (!rung) return feet + '<g transform="scale(-1 1)">' + body
        + limb([[-6,-18],[-29,-12],[-45,-22]],8) + ink('M-51-23L-67-27L-65-33ZM-50-13L-65-8L-66-15Z') + '</g>';
    return feet + body + (fix ? limb([[-6,-18],[-36,-12],[-61,-29]],9)
        + ink('M-66-19L-80-35L-87-34L-95-45L-85-42L-82-47L-88-54L-75-50L-74-40L-59-26Z')
        : limb([[-6,-18],[-30,-9],[-29,rung % 2 ? -39 : -23]],8));
}

function tortoise(pose) {
    const sleep = pose === 'sleep', low = sleep || pose === 'pump1';
    const face = ink('M14-12Q-1-21-20-12Q-40-5-38 10Q-34 27-14 21L13 18Z')
        + gap('M-36 8Q-24 14-16 7Q-20 17-34 13Z')
        + (sleep || pose === 'nod' ? gap('M-29-3Q-23 2-16-4Q-19 6-29 0Z')
            : gap('M-27-3a5 6 0 1 0 10 0a5 6 0 1 0-10 0') + ink('M-25-3a2 3 0 1 0 4 0a2 3 0 1 0-4 0'));
    return ink('M-26-24Q-47-2-37 0H-16L-8-19L19-16Q16 2 28 0H45Q48-6 36-9L39-21L59-34L40-31Z')
        + at(-22,sleep ? -30 : pose === 'nod' ? -50 : low ? -64 : -73,face)
        + ink('M-43-26Q-38-74 1-72Q38-71 44-29Q56-16 32-16H-39Q-51-18-43-26Z')
        + gap('M-38-25Q0-18 41-26L37-21Q0-14-38-21ZM-12-48L-4-63L12-60L17-44L3-34L-10-38ZM-34-33L-26-53L-17-48L-16-33ZM21-40L26-54L36-33L24-31Z')
        + limb([[-30,-34],[-54,-27],[-71,low ? -33 : -70]],12)
        + ink(low ? 'M-143-58L-63-37L-65-28L-145-50Z' : 'M-145-57L-63-77L-62-68L-142-48Z')
        + (sleep ? ink('M-95-82H-72V-77L-86-62H-71V-56H-96V-61L-82-76H-95ZM-66-112H-34V-105L-55-85H-33V-78H-66V-85L-45-105H-66Z') : '');
}
function art() {
    const segments = {};
    const cream = '#fff0ce', red = '#ba5440', green = '#35756d', gold = '#e2a14f';
    const hose = d => path(d, 'none', green, 15) + path(d, 'none', '#82bcb0', 8);
    let print = path('M0 0H480V612H0Z', '#bfe1df')
        + path('M0 96Q24 58 48 78Q70 32 106 85H480V120H0Z', cream)
        + path('M70 119H475V300H70Z', '#eba77e')
        + path('M62 119H480V132H62Z', red)
        + path('M137 2H344V43H137Z', cream, green, 3)
        + hose('M50 300V109H392')
        + path('M10 103V46Q10 38 18 38H64Q72 38 72 46V103Z', cream, green, 4)
        + path('M5 35H77V43H5Z', green);
    for (let i = 0; i < 3; i++) segments['tank' + i] = at(17,94-16*i,ink('M0 0V-11Q10-15 24-11T48-11V0Z'));
    for (let i = 0; i < 4; i++) {
        const x = 120 + i * 100;
        segments['otter' + i] = at(x,118,otter(false));
        segments['ouch' + i] = at(x,118,otter(true));
        segments['flare' + i] = at(x+40,129,flame());
        segments['jet' + i] = at(x+29,108,ink('M-5 0Q-8 37-32 84Q-16 36-10 0ZM0 0Q1 43-13 105Q-6 42-5 0ZM4 0Q14 37 3 77Q8 37 1 0Z'));
        segments['splash' + i] = at(x,190,ink('M-4 0Q-43-23-31-29Q-24-32-4 0ZM2 0Q24-36 30-25Q33-18 2 0ZM-9 5Q-42 7-35-3Q-31-9-9 5Z'));
        for (let j = 0; j < 3; j++) {
            const y = 294 - j * 55;
            print += at(x,y,path('M-31 0V-25C-31-57 31-57 31-25V0Z', '#a6cdc9', cream, 5)
                + path('M0-45V0M-30-24H30','none',cream,3)
                + path('M-39-3H39V4H-39Z',red));
            segments['fire' + i + '-' + j] = at(x,y,flame());
        }
    }

    // The shop below has a striped valance and a gold pretzel over the door.
    print += at(0,LOWER,path('M0 0H480V300H0Z','#f1c99d')
        + path('M0 276H480V300H0Z','#969d93')
        + path('M205 73H462V274H205Z',cream,green,6)
        + path('M214 84H290V265H214ZM302 84H453V265H302Z','#c3d9cf')
        + path('M197 5H472L462 64H205Z',red)
        + Array.from({length: 7},(_,i) => at(205+i*38,5,path('M0 0H19V55Q9 73 0 55Z',cream))).join('')
        + at(372,122,path('M-24 27C-8 12 6 4 11-12C18-38 52-32 48-4C44 24 18 38 0 38C-18 38-44 24-48-4C-52-32-18-38-11-12C-6 4 8 12 24 27','none',gold,10))
        + path('M110 8V268M159 8V268','none','#966544',8)
        + Array.from({length: 8},(_,i) => at(110,24+i*34,path('M0 0H49','none','#966544',6))).join('')
        + hose('M50 0V229Q50 254 78 254H271')
        + path('M245 274V263H258V196Q270 182 282 196V263H295V274Z',red,green,4)
        + ellipse(270,221,10,10,gold));
    for (let r = 0; r <= 3; r++) {
        const y = 585 - 68*r;
        segments['pig' + r] = at(140,y,hedgehog(r,false));
        segments['water' + r] = at(50,y-36,ink('M-6-25C-6-14-25-5-6 24H6C24-5 6-14 6-25Z')
            + gap('M-8 0Q-7-10-2-12L-4 3Z'));
        if (!r) continue;
        segments['pig' + r + 'fix'] = at(140,y,hedgehog(r,true));
        segments['split' + r] = at(50,y-36,ink('M5 0Q-36-45-44-21Q-25-30 5 0Q-40-16-44 8Q-27-2 5 0Q-33 8-28 31Q-21 14 5 0ZM-9-9H9V7H-9Z'));
    }
    for (const pose of ['pump0','pump1','nod','sleep']) segments[pose] = at(414,586,tortoise(pose));
    return { print, segments, score: [151,7], misses: [255,8] };
}
