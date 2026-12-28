import { Game } from '../rules.js';
import { ink, gap, ellipse, line, limb, path } from '../lcd.js';

// Place 0 is the cave, 4 is under the hive. A swarm hangs over each of places 1 to 4 and grows and shrinks
// a bee at a time; at its full length it stings whoever is under it.
const PLACES = [70, 146, 216, 286, 356];
const REACH = [3, 4, 5, 4];
const SACK_HOLDS = 6;
const REACHING = 330;
/** A swarm never drops on a bear that has only just stepped under it. */
const TIME_TO_LOOK = 260;
const TOO_LONG_AT_HOME = 5000;

class HoneyHeist extends Game {
    constructor(options) {
        super(options);
        this.restart();
    }

    restart() {
        this.bear = 0;
        this.pots = 0;
        this.grabbing = 0;
        this.atHome = 0;
        this.here = 0;
        this.swarms = REACH.map((reach, i) => ({ reach, bees: 1 + (i % 2), way: 1, wait: 0 }));
        this.moved = -1;
    }

    beatMs() { return this.pace(300, 155); }

    passing(ms) {
        this.grabbing = Math.max(0, this.grabbing - ms);
        this.here += ms;
        this.atHome = this.bear === 0 ? this.atHome + ms : 0;
        if (this.atHome > TOO_LONG_AT_HOME && !this.full(1)) this.step(1); // hunger gets the better of the bear
    }

    full(place) {
        const s = this.swarms[place - 1];
        return !!s && s.bees === s.reach;
    }

    beat() {
        // One swarm moves each beat, never the same one twice running, so its last step can be seen coming.
        const choices = [0, 1, 2, 3].filter((i) => i !== this.moved);
        this.moved = this.pick(choices);
        this.stir(this.moved);
        this.sounds.push('tick');
        this.sting();
    }

    stir(i) {
        const s = this.swarms[i];
        if (s.wait > 0) { s.wait--; return; }
        if (s.way > 0 && s.bees === s.reach - 1) {
            if (this.bear === i + 1 && this.here < TIME_TO_LOOK) return;
            if (this.traps(i + 1)) s.way = -1;
        }
        s.bees += s.way;
        if (s.bees >= s.reach) { s.way = -1; s.wait = this.mode === 'b' ? 1 : 0; }
        else if (s.bees <= 0) { s.way = 1; s.wait = this.rng() < 0.4 ? 1 : 0; }
        else if (this.rng() < 0.15) s.way = -s.way;
    }

    /** Whether the bear would have nowhere to go if the swarm over `place` came all the way down. */
    traps(place) {
        const about = [this.bear - 1, this.bear + 1].filter((p) => p >= 0 && p <= 4 && !this.full(p));
        if (place === this.bear) return about.length === 0;
        const under = this.swarms[this.bear - 1];
        return !!under && under.bees >= under.reach - 1 && about.every((p) => p === place);
    }

    sting() {
        if (this.full(this.bear)) this.miss([`stung-${this.bear}`]);
    }

    button(b) { this.step(b === 'left' ? -1 : 1); }

    step(way) {
        if (this.grabbing > 0 && way > 0) return;
        this.grabbing = 0; // it can always let go and run
        if (way > 0 && this.bear === 4) {
            if (this.pots >= SACK_HOLDS) return;
            this.pots++;
            this.grabbing = REACHING;
            this.point();
            return;
        }
        this.bear = Math.max(0, this.bear + way);
        this.here = 0;
        if (this.bear === 0 && this.pots > 0) {
            this.pots = 0;
            this.point(3, 'home');
        }
        this.sting();
    }

    lit() {
        const bees = this.swarms.flatMap((s, i) => Array.from({ length: s.bees }, (_, k) => `bee-${i}-${k}`));
        const sack = this.pots === 0 ? [] : [this.pots >= SACK_HOLDS ? `full-${this.bear}` : `sack-${this.bear}`];
        return [...bees, `bear-${this.bear}`, ...sack, ...(this.grabbing > 0 ? ['reach'] : [])];
    }

    advise() {
        const risky = (p) => {
            const s = this.swarms[p - 1];
            return !!s && s.bees >= s.reach - 1;
        };
        if (risky(this.bear)) {
            const out = [this.bear - 1, this.bear + 1].filter((p) => p <= 4 && !this.full(p));
            const best = out.find((p) => !risky(p)) ?? out[0];
            return best === undefined ? null : best < this.bear ? 'left' : 'right';
        }
        const home = this.bear === 4 ? this.pots >= SACK_HOLDS : this.pots > 0;
        const next = this.bear + (home ? -1 : 1);
        if (next <= 4 && risky(next)) return null;
        if (home) return 'left';
        return this.grabbing > 0 ? null : 'right';
    }
}

function bee(x, y, flip) {
    return `<g transform="translate(${x} ${y}) scale(${flip} 1)">`
        + ink('M-13 1C-13-6-5-9 2-8 9-7 13-3 13 1 13 6 7 9 0 9-7 9-13 7-13 1Z')
        + gap('M-6-7h3.5l1 15h-3.5zM1-8h3.5l1 15H2zM9-2h2.5v2.5H9z')
        + ink('M-4-8C-12-13-10-20-4-20 1-19 1-13 0-8ZM3-8C2-15 6-20 11-18 15-14 10-10 6-8Z')
        + gap('M-5-11C-9-14-7-17-5-17-2-17-2-13-3-11Z') + ink('M-13 0L-18 2-13 4Z') + '</g>';
}

/** The bear on tiptoe, facing the hive. */
function bear(x) {
    return `<g transform="translate(${x} 0)">`
        + ink('M-22 246C-24 226-10 216 4 218 18 218 24 230 21 246 18 256-18 258-22 246Z')
        + ink('M-2 216C-4 202 6 194 18 196 26 197 31 203 33 208L42 211C44 214 42 218 38 219L26 222C14 226 0 226-2 216Z')
        + ink('M-1 203a6 6 0 1 1 11-5 6 6 0 1 1-11 5Z') + ink('M39 209a3 3 0 1 0 6 0 3 3 0 1 0-6 0Z')
        + gap('M20 203h4v4.5h-4zM28 215l10-1v2l-10 1z') + gap('M2 199a2.5 2.5 0 1 1 5-1 2.5 2.5 0 1 1-5 1Z')
        + ink('M-20 246H-6L-9 262H-1V268H-20C-21 260-22 252-20 246ZM4 246H18L16 262H25V268H5Z')
        + limb([[14, 230], [24, 238], [32, 232]], 8) + ink('M-24 238a4 4 0 1 0 5-6Z') + '</g>';
}

function pot(x, y) {
    return ink(`M${x - 8} ${y - 9}H${x + 8}V${y - 5}H${x - 8}ZM${x - 9} ${y - 4}H${x + 9}C${x + 13} ${y + 3} ${x + 11} ${y + 12} ${x + 7} ${y + 12}H${x - 7}C${x - 11} ${y + 12} ${x - 13} ${y + 3} ${x - 9} ${y - 4}Z`)
        + gap(`M${x - 6} ${y}H${x + 6}V${y + 7}H${x - 6}Z`);
}

function art() {
    const segments = {};
    PLACES.forEach((x, p) => {
        segments[`bear-${p}`] = bear(x);
        if (p === 0) return; // the sack is emptied at the cave
        segments[`sack-${p}`] = ink(`M${x - 24} 240C${x - 42} 238 ${x - 44} 220 ${x - 32} 214L${x - 34} 207H${x - 22}L${x - 24} 214C${x - 16} 218 ${x - 16} 228 ${x - 24} 240Z`);
        segments[`full-${p}`] = ink(`M${x - 22} 246C${x - 50} 246 ${x - 52} 216 ${x - 36} 208L${x - 39} 199H${x - 21}L${x - 24} 208C${x - 12} 214 ${x - 10} 232 ${x - 22} 246Z`)
            + gap(`M${x - 38} 222h10v3h-10zM${x - 38} 230h10v3h-10z`);
        for (let k = 0; k < REACH[p - 1]; k++) {
            const last = REACH[p - 1] - 1;
            segments[`bee-${p - 1}-${k}`] = bee(x + (k % 2 ? 7 : -7) + 4, 184 - (last - k) * 31, k % 2 ? 1 : -1);
        }
        segments[`stung-${p}`] = [[-34, 206], [-30, 226], [46, 196], [44, 232], [4, 176]]
            .map(([dx, y]) => line([[x + dx - 5, y - 5], [x + dx + 5, y + 5]], 3) + line([[x + dx + 5, y - 5], [x + dx - 5, y + 5]], 3)).join('');
    });
    segments.reach = limb([[372, 226], [392, 222], [404, 206]], 8) + pot(410, 192);

    const print = `
        <rect width="480" height="300" fill="#f3e3b3"/>
        ${ellipse(240, 300, 330, 120, '#d8d79a')}
        <rect y="266" width="480" height="34" fill="#a9b873"/>
        ${path('M0 128C40 118 96 140 108 190 116 222 112 250 112 268H0Z', '#85817c')}
        ${path('M20 268C16 210 36 176 66 178 96 180 104 220 100 268Z', '#b3aca3')}
        ${path('M10 150C24 140 40 140 50 144M84 164C92 170 98 178 100 186', 'none', '#a9a6a0', 4)}
        ${path('M480 0H404C410 80 400 200 388 268H480Z', '#a5805c')}
        ${path('M412 40C340 62 220 26 116 66L114 58C200 12 340 40 414 18Z', '#a5805c')}
        ${ellipse(150, 44, 34, 15, '#93ad62')}${ellipse(214, 28, 42, 17, '#84a056')}${ellipse(290, 30, 46, 17, '#93ad62')}${ellipse(360, 26, 44, 18, '#84a056')}
        ${ellipse(452, 12, 60, 34, '#84a056')}
        ${path('M404 176C404 150 420 138 440 138 460 138 474 150 474 176 474 216 460 236 440 236 418 236 404 216 404 176Z', '#e0a63a')}
        ${path('M407 164C424 170 456 170 472 164M404 186C424 193 456 193 474 186M409 208C424 214 456 214 470 208', 'none', '#b97f22', 4)}
        ${ellipse(432, 196, 11, 13, '#5b3b14')}
        ${path('M130 266l4-10 4 10zM244 266l4-10 4 10zM320 266l4-10 4 10z', '#8a9c58')}`;
    return { print, segments, score: [14, 16], misses: [14, 60] };
}

export default {
    id: 'honey-heist',
    name: 'Honey Heist',
    tagline: 'Tiptoe under the bees, fill your sack at the hive, and get back to the cave.',
    like: { name: 'Octopus', year: 1981 },
    plate: '#c08a1e',
    missMark: `<g transform="translate(12 18) scale(0.8)">${bee(0, 0, 1)}</g>`,
    how: [
        'Go right to creep from the cave to the hive. The swarms above grow and shrink a bee at a time.',
        'At the hive, press right again to take a pot of honey. Each pot scores 1, and the sack holds six.',
        'Bring the honey home to the cave for 3 more. The bear won’t stay in there for long.',
        'Under a swarm when it comes all the way down, you’re stung, and the honey is lost. Three stings end the game.',
    ],
    games: { a: 'Drowsy bees', b: 'Faster, and they linger' },
    still: ['bear-3', 'sack-3', 'bee-0-0', 'bee-0-1', 'bee-0-2', 'bee-1-0', 'bee-1-1', 'bee-2-0', 'bee-2-1', 'bee-2-2', 'bee-3-0'],
    create: (options) => new HoneyHeist(options),
    art,
};
