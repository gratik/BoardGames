import { Machine } from '../machine.js';
import { CYAN, RED, AMBER, GREEN, BLUE, digitPlaces, number } from '../glow.js';

// Nine chimneys along a roof, and a fox on the ridge above them with a spark gun. Rows 0 to 5 are sky and row 6
// is the ridge.
const COLUMNS = 9;
const RIDGE = 6;
const SPARKS = 2;
const FLARES = 2;
const TOO_COLD = 4;
const THAW = 900;
const GRACE = 1500;
const CLOUD_HITS = 4;

/** The night, in three watches; after the storm cloud comes the dawn, and then a longer, quicker night. */
const WATCHES = ['wisps', 'geese', 'cloud'];

class FrostWatch extends Machine {
    constructor(options) {
        super(options);
        this.nights = 0;
        this.ice = new Set();
        this.nightfall();
        this.restart();
    }

    nightfall() {
        this.watch = 0;
        this.toCome = 16 + 4 * Math.min(this.nights, 5);
        this.flares = FLARES;
        this.cloud = null;
        this.warm = 0;
    }

    restart() {
        this.fox = 4;
        this.wisps = [];
        this.geese = [];
        this.icicles = [];
        this.sparks = [];
        this.bursts = [];
        this.flare = 0;
        this.grace = GRACE;
        this.rest = 2;
        if (this.ice.size >= TOO_COLD) this.ice.clear();
    }

    beatMs() { return Math.max(120, (this.mode === 'b' ? 260 : 320) / (1 + 0.2 * this.nights)); }

    passing(ms) {
        this.grace = Math.max(0, this.grace - ms);
        this.flare = Math.max(0, this.flare - ms);
        this.reload = Math.max(0, (this.reload ?? 0) - ms);
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        if (this.firing) this.fire();
        if (this.stick.dx) this.every('steer', 120, ms, () => this.steer());
        this.every('sparks', 45, ms, () => this.climb());
        this.every('icicles', this.beatMs() * 0.6, ms, () => this.fall());
        this.thaw(ms);
    }

    steer() {
        const to = Math.max(0, Math.min(COLUMNS - 1, this.fox + this.stick.dx));
        if (to !== this.fox) this.warm = 0;
        this.fox = to;
        this.chill();
    }

    button(b) {
        if (b === 'fire') this.fire();
        if (b === 'drop' && this.flares > 0 && this.flare <= 0) this.light();
    }

    fire() {
        if (this.reload > 0 || this.sparks.length >= SPARKS) return;
        this.reload = 190;
        this.sparks.push({ c: this.fox, r: RIDGE });
        this.sounds.push('shot');
        this.climb();
    }

    /** A flare melts everything in the lower half of the sky. */
    light() {
        this.flares--;
        this.flare = 450;
        this.sounds.push('stage');
        const low = this.wisps.filter((w) => this.place(w).r >= 3);
        this.wisps = this.wisps.filter((w) => !low.includes(w));
        this.icicles = this.icicles.filter((i) => i.r < 3);
        for (const w of low) { this.burst(this.place(w)); this.point(5); }
    }

    burst({ c, r }) { if (c >= 0 && c < COLUMNS && r < RIDGE) this.bursts.push({ c, r, left: 230 }); }

    /** Standing over a frozen chimney thaws it. */
    thaw(ms) {
        if (!this.ice.has(this.fox)) { this.warm = 0; return; }
        this.warm += ms;
        if (this.warm < THAW) return;
        this.ice.delete(this.fox);
        this.warm = 0;
        this.point(5, 'home');
    }

    place(wisp) { return wisp.path[wisp.i]; }

    /** A wisp's way: in from one side, wandering about the upper sky, then down on a chimney. */
    way() {
        const left = this.rng() < 0.5;
        const target = Math.floor(this.rng() * COLUMNS);
        let c = left ? -1 : COLUMNS;
        let r = Math.floor(this.rng() * 3);
        const path = [{ c, r }];
        const over = left ? Math.max(1, target - 2) : Math.min(COLUMNS - 2, target + 2);
        while (c !== over) {
            c += Math.sign(over - c);
            if (this.rng() < 0.45) r = Math.max(0, Math.min(2, r + (this.rng() < 0.5 ? -1 : 1)));
            path.push({ c, r });
        }
        // A little loop before the dive, so there is time to see where it is going.
        for (const [dc, dr] of [[left ? 1 : -1, 0], [0, r > 0 ? -1 : 1], [left ? -1 : 1, 0]]) { c += dc; r += dr; path.push({ c, r }); }
        while (r < RIDGE) { r++; c += Math.sign(target - c); path.push({ c, r }); }
        return path;
    }

    beat() {
        for (const w of this.wisps) w.i++;
        for (const g of this.geese) g.c += g.way;
        this.geese = this.geese.filter((g) => g.c >= 0 && g.c < COLUMNS);
        for (const g of this.geese) if (this.rng() < 0.3) this.icicles.push({ c: g.c, r: g.r + 1 });
        this.meet();
        if (this.hold > 0) return;
        for (const w of this.wisps.filter((x) => x.i === x.path.length - 1)) {
            this.wisps = this.wisps.filter((x) => x !== w);
            this.ice.add(this.place(w).c);
            this.sounds.push('drop');
        }
        if (this.ice.size >= TOO_COLD) { this.miss([...this.ice].map((c) => `cold-${c}`)); return; }
        this.blow();
        this.send();
    }

    /** The storm cloud drifts about, and now and then opens its eye. */
    blow() {
        const { cloud } = this;
        if (!cloud) return;
        if (this.beats % 3 === 0) {
            if (cloud.c + cloud.way < 1 || cloud.c + cloud.way > COLUMNS - 2) cloud.way *= -1;
            cloud.c += cloud.way;
        }
        cloud.open = this.beats % 9 > 3;
        if (!cloud.open && this.rng() < 0.45) this.icicles.push({ c: cloud.c + Math.floor(this.rng() * 3) - 1, r: 2 });
    }

    send() {
        const busy = this.wisps.length + this.geese.length;
        if (this.rest-- > 0) return;
        const most = Math.min(7, 3 + this.nights) - (this.cloud ? 1 : 0);
        if (this.toCome <= 0 && !this.cloud) {
            if (busy) return;
            this.watch++;
            this.sounds.push('stage');
            if (WATCHES[this.watch] === 'cloud') this.cloud = { c: 4, way: 1, hits: 0, open: false };
            else this.toCome = 14 + 3 * Math.min(this.nights, 5);
            this.rest = 3;
            return;
        }
        if (busy >= most) return;
        if (WATCHES[this.watch] === 'geese' && this.rng() < 0.6) {
            const way = this.rng() < 0.5 ? 1 : -1;
            this.geese.push({ c: way > 0 ? 0 : COLUMNS - 1, r: Math.floor(this.rng() * 2), way });
        } else {
            this.wisps.push({ path: this.way(), i: 0 });
        }
        this.toCome--;
        this.rest = 1 + Math.floor(this.rng() * (this.nights > 1 ? 2 : 3));
    }

    climb() {
        for (const s of this.sparks) { s.r--; this.strike(s); }
        this.sparks = this.sparks.filter((s) => !s.done && s.r >= 0);
    }

    /** Whether a spark has hit something where it is now. */
    strike(s) {
        const here = (t) => t.c === s.c && t.r === s.r;
        const wisp = this.wisps.find((w) => here(this.place(w)));
        const goose = this.geese.find(here);
        const icicle = this.icicles.find(here);
        if (wisp) { this.wisps = this.wisps.filter((w) => w !== wisp); this.point(5); }
        else if (goose) { this.geese = this.geese.filter((g) => g !== goose); this.point(10); }
        else if (icicle) { this.icicles = this.icicles.filter((i) => i !== icicle); this.point(1, 'tick'); }
        else if (this.cloud && s.r === 1 && Math.abs(s.c - this.cloud.c) <= 1) { s.done = true; this.sting(s); return; }
        else return;
        s.done = true;
        this.burst(s);
    }

    /** Only a spark in the open eye bothers the cloud. */
    sting(s) {
        const { cloud } = this;
        if (!cloud.open || s.c !== cloud.c) { this.sounds.push('tick'); return; }
        this.burst(s);
        cloud.hits++;
        this.point(10);
        if (cloud.hits < CLOUD_HITS) return;
        // Dawn: every chimney still warm counts.
        this.point(50 + 5 * (COLUMNS - this.ice.size), 'fanfare');
        this.nights++;
        this.ice.clear();
        this.wisps = [];
        this.icicles = [];
        this.nightfall();
        this.rest = 4;
    }

    fall() {
        for (const i of this.icicles) i.r++;
        this.meet();
        this.icicles = this.icicles.filter((i) => i.r <= RIDGE);
    }

    /** A spark and what it meets can pass each other between moves; this looks after both have moved. */
    meet() {
        for (const s of this.sparks) this.strike(s);
        this.sparks = this.sparks.filter((s) => !s.done);
        this.chill();
    }

    chill() {
        if (this.grace > 0 || this.hold > 0) return;
        const hit = (t) => t.c === this.fox && t.r === RIDGE;
        if (this.icicles.some(hit) || this.wisps.some((w) => hit(this.place(w)))) this.miss([`frozen-${this.fox}`]);
    }

    lit() {
        const seen = (t) => t.c >= 0 && t.c < COLUMNS && t.r < RIDGE;
        const lost = this.missed.some((m) => m.startsWith('frozen'));
        const blink = this.grace > 0 && Math.floor(this.grace / 120) % 2 === 1;
        return [
            ...Array.from({ length: COLUMNS }, (_, c) => (this.ice.has(c) ? `ice-${c}` : `smoke-${c}`)),
            ...(lost || blink ? [] : [`fox-${this.fox}`]),
            ...this.wisps.map((w) => this.place(w)).filter(seen).map((t) => `wisp-${t.c}-${t.r}`),
            ...this.geese.map((g) => `goose-${g.c}-${g.r}-${g.way > 0 ? 'r' : 'l'}`),
            ...this.icicles.map((i) => `icicle-${i.c}-${i.r}`),
            ...this.sparks.filter((s) => s.r < RIDGE).map((s) => `spark-${s.c}-${s.r}`),
            ...this.bursts.map((b) => `burst-${b.c}-${b.r}`),
            ...(this.cloud ? [`cloud-${this.cloud.c}`, ...(this.cloud.open ? [`eye-${this.cloud.c}`] : [])] : []),
            ...(this.flare > 0 ? Array.from({ length: COLUMNS }, (_, c) => `glare-${c}`) : []),
            ...Array.from({ length: this.flares }, (_, i) => `flare-${i}`),
            ...Array.from({ length: Math.max(0, this.lives - 1) }, (_, i) => `life-${i}`),
            `watch-${this.watch}`,
        ];
    }

    /** What a good player would do now: { dx, dy, drop }, firing all the while. For the demo and the tests. */
    advise() {
        const risk = (c) => {
            let n = 0;
            for (const i of this.icicles) if (i.c === c) n += i.r >= RIDGE - 1 ? 100 : i.r >= RIDGE - 3 ? 12 : 0;
            for (const w of this.wisps) {
                const left = w.path.length - 1 - w.i;
                if (left <= 1 && w.path[w.path.length - 1].c === c) n += 100;
            }
            return n;
        };
        // Where each thing will be by the time a spark from the ridge gets up to it.
        const aims = this.wisps.map((w) => {
            const soon = w.path[Math.min(w.path.length - 1, w.i + 1)];
            return { c: soon.c, worth: 4 + 14 * w.i / w.path.length };
        });
        for (const g of this.geese) aims.push({ c: g.c + g.way, worth: 8 });
        for (const c of this.ice) aims.push({ c, worth: 3 + 4 * this.ice.size });
        if (this.cloud) aims.push({ c: this.cloud.c, worth: this.cloud.open ? 16 : 5 });
        const value = (c) => Math.max(0, ...aims.map((a) => a.worth - 2 * Math.abs(a.c - c))) - risk(c);
        const goal = aims.sort((a, b) => (b.worth - 2 * Math.abs(b.c - this.fox)) - (a.worth - 2 * Math.abs(a.c - this.fox)))[0];
        const dx = [0, -1, 1].filter((d) => this.fox + d >= 0 && this.fox + d < COLUMNS)
            .sort((a, b) => (value(this.fox + b) - (goal ? Math.abs(goal.c - this.fox - b) : 0)) - (value(this.fox + a) - (goal ? Math.abs(goal.c - this.fox - a) : 0)))[0];
        const near = this.wisps.filter((w) => this.place(w).r >= 3).length;
        return { dx, dy: 0, drop: this.flares > 0 && (near >= 3 || (near > 0 && this.ice.size === TOO_COLD - 1)) };
    }
}

// Each shape sits in a cell 48 by 41, drawn around the middle.
const SHAPES = {
    wisp: [CYAN, 'M-16-2C-16-14-6-18 2-16 12-14 18-6 14 4 12 10 4 14-2 12-6 10-7 5-3 3 1 2 4 5 7 2 10-3 6-9-1-9-7-9-9-4-9 0-9 8-4 14-12 17-18 14-17 5-16-2ZM-4-5a2 2 0 1 0 4 0 2 2 0 1 0-4 0ZM2-5a2 2 0 1 0 4 0 2 2 0 1 0-4 0Z'],
    icicle: [BLUE, 'M-7-15H7L4-3 1 15H-1L-4-3ZM-3-11L-1.500 0H0V-11Z'],
    spark: [AMBER, 'M0-14L4-4 9-1 4 3 0 14-4 3-9-1-4-4Z'],
    burst: [RED, 'M-2-18H2V-9H-2ZM-2 9H2V18H-2ZM-19-2H-10V2H-19ZM10-2H19V2H10ZM-14-12L-11-15-6-9-9-6ZM14-12L11-15 6-9 9-6ZM-14 12L-11 15-6 9-9 6ZM14 12L11 15 6 9 9 6Z'],
};
const GOOSE = 'M-20 2C-12-4-4-5 4-3 10-4 12-10 18-13L25-12 20-9C18-2 14 5 6 7-4 10-14 8-20 2ZM-8-6L-14-17-4-15 3-5ZM16-11h2v2h-2z';
const FOX = 'M-17 17C-15 6-9 3-9-3L-13-15-4-10H4L13-15 9-3C9 3 15 6 17 17ZM-5-4a2 2 0 1 0 4 0 2 2 0 1 0-4 0ZM1-4a2 2 0 1 0 4 0 2 2 0 1 0-4 0ZM-2 2H2L0 4ZM18 17C27 14 26 3 20 0 23 8 18 10 15 11Z';
const FROZEN = 'M-20-17H20V18H-20ZM-16-13V14H16V-13ZM-9 10C-8 2-5 1-5-2L-8-10-2-7H2L8-10 5-2C5 1 8 2 9 10ZM-3-3h2v2h-2zM1-3h2v2H1z';
const CLOUD = 'M-62 14C-76 0-60-14-46-10-42-26-18-26-10-16 2-28 28-24 32-12 50-18 72-2 60 14ZM-22 0a22 11 0 1 0 44 0 22 11 0 1 0-44 0Z';
const GOOSE_LEFT = 'M20 2C12-4 4-5-4-3-10-4-12-10-18-13L-25-12-20-9C-18-2-14 5-6 7 4 10 14 8 20 2ZM8-6L14-17 4-15-3-5ZM-18-11h2v2h-2z';

function places() {
    const all = {};
    const x = (c) => 48 + c * 48;
    const y = (r) => 66 + r * 40;
    for (let c = 0; c < COLUMNS; c++) {
        for (let r = 0; r < RIDGE; r++) {
            for (const [kind, [colour, d]] of Object.entries(SHAPES)) all[`${kind}-${c}-${r}`] = { colour, d, x: x(c), y: y(r) };
            if (r < 2) {
                all[`goose-${c}-${r}-r`] = { colour: GREEN, d: GOOSE, x: x(c), y: y(r) };
                all[`goose-${c}-${r}-l`] = { colour: GREEN, d: GOOSE_LEFT, x: x(c), y: y(r) };
            }
        }
        all[`icicle-${c}-${RIDGE}`] = { colour: BLUE, d: SHAPES.icicle[1], x: x(c), y: y(RIDGE) };
        all[`fox-${c}`] = { colour: AMBER, d: FOX, x: x(c), y: y(RIDGE) + 2 };
        all[`frozen-${c}`] = { colour: CYAN, d: FROZEN, x: x(c), y: y(RIDGE) + 2 };
        all[`smoke-${c}`] = { colour: RED, d: 'M-15-2H15V3H-15ZM-11 5H11V17H-11ZM-7 8V14H-1V8ZM2 8V14H7V8Z', x: x(c), y: 346 };
        const ice = 'M-20-4H20V4L17 16 14 5 9 12 5 5 1 19-3 5-8 14-12 5-17 17-20 5Z';
        all[`ice-${c}`] = { colour: CYAN, d: ice, x: x(c), y: 346 };
        all[`cold-${c}`] = { colour: CYAN, d: ice, x: x(c), y: 346 };
        all[`glare-${c}`] = { colour: AMBER, d: 'M-20 0L-10-4 0 0 10-4 20 0 10 4 0 0-10 4Z', x: x(c), y: y(3) - 20 };
        if (c >= 1 && c <= COLUMNS - 2) {
            all[`cloud-${c}`] = { colour: BLUE, d: CLOUD, x: x(c), y: y(1) };
            all[`eye-${c}`] = { colour: RED, d: 'M-15 0C-8-9 8-9 15 0 8 9-8 9-15 0ZM-4 0a4 4 0 1 0 8 0 4 4 0 1 0-8 0Z', x: x(c), y: y(1) };
        }
    }
    Object.assign(all, digitPlaces(24, 6, 5, GREEN));
    for (let i = 0; i < 3; i++) all[`life-${i}`] = { colour: AMBER, d: FOX, x: 440 - i * 46, y: 22 };
    for (let i = 0; i < 3; i++) all[`watch-${i}`] = { colour: GREEN, d: 'M5-10A10.500 10.500 0 1 0 5 10 13 13 0 0 1 5-10Z', x: 172 + i * 22, y: 22 };
    for (let i = 0; i < FLARES; i++) all[`flare-${i}`] = { colour: RED, d: 'M0-11L3-3 11 0 3 3 0 11-3 3-11 0-3-3Z', x: 252 + i * 26, y: 22 };
    return all;
}

export default {
    id: 'frost-watch',
    name: 'Frost Watch',
    tagline: 'One fox, nine chimneys and a long, cold night.',
    like: { name: 'Space Invaders', year: 1978 },
    how: [
        'Run along the ridge with the joystick, left and right. Fire shoots sparks straight up.',
        'Wisps of frost loop in from the sides and dive at a chimney. One that gets there freezes it.',
        'Stand over a frozen chimney for a moment to thaw it. Four frozen at once and the house goes cold: that costs a life, and so does being hit by a wisp or an icicle.',
        'The moons show the watch: first the wisps, then snow geese shedding icicles, then the storm cloud. A spark only hurts the cloud when its red eye is open.',
        'You have two flares a night. A flare melts everything in the lower half of the sky.',
    ],
    drops: ['Flare', 'lights a flare'],
    scores: 'Wisp 5. Goose 10. Icicle 1. Thawed chimney 5. The cloud’s eye 10 a hit. At dawn 50, and 5 for each warm chimney. An extra fox at 1,000.',
    games: { a: 'Skill 1', b: 'Skill 2' },
    digits: 5,
    number: (n) => number(n, 5),
    still: ['fox-3', 'spark-3-3', 'wisp-1-1', 'wisp-6-2', 'wisp-7-4', 'goose-4-0-r', 'icicle-5-3', 'burst-2-2', 'ice-6', ...[0, 1, 2, 3, 4, 5, 7, 8].map((c) => `smoke-${c}`),
        'life-0', 'life-1', 'watch-1', 'flare-0', 'flare-1'],
    create: (options) => new FrostWatch(options),
    places,
};
