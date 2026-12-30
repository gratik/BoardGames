import { Game, wayThrough } from '../rules.js';
import { ink, gap, ellipse, line, limb, path } from '../lcd.js';

// Our own version of a catch-and-dodge dockside game: a puffin moves along three pier posts to catch
// letters, parcels and bouquets tossed from a cliffside cottage balcony, while spring-loaded boxing
// gloves pop out of the side shutters to punch the outer posts.
const X = [120, 240, 360];
const FALL_Y = [92, 126, 160, 194];
const STEPS = FALL_Y.length;
const CATCH_FLASH = 220;

function advance({ at, items, gloves }) {
    let lost = null;
    let caught = 0;
    const nextGloves = [];
    for (const g of gloves) {
        if (g.step === 0) {
            if (at === g.side) lost = `ko-${g.side}`;
            nextGloves.push({ side: g.side, step: 1 });
        }
    }
    const nextItems = [];
    for (const it of items) {
        if (it.step + 1 < STEPS) {
            nextItems.push({ lane: it.lane, step: it.step + 1 });
        } else if (at === it.lane) {
            caught++;
        } else {
            lost ??= `splash-${it.lane}`;
        }
    }
    return { state: { at, items: nextItems, gloves: nextGloves }, lost, caught };
}

const LOOK = {
    moves: [0, -1, 1],
    step: (state, move) => {
        const at = state.at + move;
        if (at < 0 || at > 2) return null;
        const after = advance({ ...state, at });
        return after.lost ? null : after.state;
    },
    done: (state) => !state.items.length && !state.gloves.length,
};

class ParcelPier extends Game {
    constructor(options) {
        super(options);
        this.at = 1;
        this.restart();
    }

    restart() {
        this.items = [];
        this.gloves = [];
        this.rest = 1;
        this.gloveRest = 2;
        this.caughtFor = 0;
        this.caughtAt = 1;
    }

    get state() { return { at: this.at, items: this.items, gloves: this.gloves }; }

    beatMs() { return this.pace(520, 230); }

    passing(ms) {
        this.caughtFor = Math.max(0, this.caughtFor - ms);
    }

    beat() {
        const { state, lost, caught } = advance(this.state);
        if (lost) { this.miss([lost]); return; }
        this.items = state.items;
        this.gloves = state.gloves;
        if (caught) {
            this.caughtAt = this.at;
            this.caughtFor = CATCH_FLASH;
            this.point(caught);
        } else if (this.items.length || this.gloves.length) {
            this.sounds.push('tick');
        }
        this.spawn();
    }

    spawn() {
        const most = this.crowd(1, 3);
        if (this.rest-- <= 0 && this.items.length < most) {
            const lane = this.pick([0, 1, 2]);
            const candidate = { ...this.state, items: [...this.items, { lane, step: 0 }] };
            if (wayThrough(candidate, LOOK) !== undefined) {
                this.items.push({ lane, step: 0 });
                this.rest = this.rng() < 0.35 ? 1 : 2;
            }
        }
        if (this.gloveRest-- <= 0 && this.gloves.length === 0) {
            const side = this.pick([0, 2]);
            const candidate = { ...this.state, gloves: [{ side, step: 0 }] };
            if (wayThrough(candidate, LOOK) !== undefined) {
                this.gloves.push({ side, step: 0 });
                this.gloveRest = this.mode === 'b' ? 3 : 4;
            }
        }
    }

    button(b) {
        this.at = Math.max(0, Math.min(2, this.at + (b === 'left' ? -1 : 1)));
    }

    lit() {
        const knocked = this.hold > 0 && this.missed[0]?.startsWith('ko-');
        const showingCatch = !knocked && this.caughtFor > 0 && this.caughtAt === this.at;
        const player = knocked ? [] : [showingCatch ? `catch-${this.at}` : `puffin-${this.at}`];
        const items = this.items.map((it) => `item-${it.lane}-${it.step}`);
        const gloves = this.gloves.map((g) => `${g.step === 0 ? 'wind' : 'punch'}-${g.side}`);
        return ['tosser', ...player, ...items, ...gloves];
    }

    advise() {
        if (!this.items.length && !this.gloves.length) return this.at === 1 ? null : this.at > 1 ? 'left' : 'right';
        const now = `${this.beats} ${this.at} ${this.misses} ${this.items.length} ${this.gloves.length}`;
        if (this.thought?.now !== now) {
            this.thought = { now, move: wayThrough(this.state, LOOK) };
        }
        return { '-1': 'left', 1: 'right' }[this.thought.move] ?? null;
    }
}

function letter(x, y) {
    return `<g transform="translate(${x} ${y})">`
        + ink('M-16-11H16V11H-16Z')
        + gap('M-13-8L0 2 13-8V-5L0 5-13-5Z')
        + '</g>';
}

function parcel(x, y) {
    return `<g transform="translate(${x} ${y})">`
        + ink('M-14-12H14V12H-14Z')
        + gap('M-2-12H2V12H-2ZM-14-2H14V2H-14Z')
        + ink('M-5-16C-2-19 0-16 0-12 0-16 2-19 5-16 7-14 4-11 0-12-4-11-7-14-5-16Z')
        + '</g>';
}

function bouquet(x, y) {
    return `<g transform="translate(${x} ${y})">`
        // Three blossoms on top of a wrapped cone
        + ink('M-9-6a5 5 0 1 0 10 0 5 5 0 1 0-10 0ZM-1-12a5 5 0 1 0 10 0 5 5 0 1 0-10 0ZM-1-4a5 5 0 1 0 10 0 5 5 0 1 0-10 0Z')
        + ink('M-11 0H11L3 14H-3Z')
        + gap('M-7 2H7V4.5H-7ZM-1.5-8.5a1.5 1.5 0 1 0 3 0 1.5 1.5 0 1 0-3 0ZM2.5-10.5a1.5 1.5 0 1 0 3 0 1.5 1.5 0 1 0-3 0ZM-5.5-4.5a1.5 1.5 0 1 0 3 0 1.5 1.5 0 1 0-3 0Z')
        + '</g>';
}

const drawItem = (lane, x, y) => [letter, parcel, bouquet][lane](x, y);

function puffin(x, catching = false) {
    const y = 216;
    const arm = catching
        ? limb([[x - 12, y + 6], [x - 24, y - 6], [x - 18, y - 16]], 7)
            + limb([[x + 12, y + 6], [x + 24, y - 6], [x + 18, y - 16]], 7)
            + ink(`M${x - 16} ${y - 20}h32v5h-32z`)
        : limb([[x - 12, y + 8], [x - 24, y + 10], [x - 20, y - 2]], 7)
            + limb([[x + 12, y + 8], [x + 24, y + 10], [x + 20, y - 2]], 7);
    return arm
        // Body and belly
        + ink(`M${x - 15} ${y + 2}C${x - 17} ${y + 18} ${x - 13} ${y + 26} ${x} ${y + 26}C${x + 13} ${y + 26} ${x + 17} ${y + 18} ${x + 15} ${y + 2}C${x + 14} ${y - 10} ${x - 14} ${y - 10} ${x - 15} ${y + 2}Z`)
        + gap(`M${x - 9} ${y + 4}C${x - 10} ${y + 16} ${x - 7} ${y + 22} ${x} ${y + 22}C${x + 7} ${y + 22} ${x + 10} ${y + 16} ${x + 9} ${y + 4}Z`)
        // Head and beak
        + ink(`M${x - 13} ${y - 6}C${x - 15} ${y - 23} ${x + 15} ${y - 23} ${x + 13} ${y - 6}Z`)
        + gap(`M${x - 8} ${y - 16}C${x - 8} ${y - 22} ${x + 8} ${y - 22} ${x + 8} ${y - 16}C${x + 8} ${y - 10} ${x - 8} ${y - 10} ${x - 8} ${y - 16}Z`)
        + ink(`M${x - 1} ${y - 17}h3v3h-3zM${x + 8} ${y - 15}l13 4-13 5Z`)
        // Feet
        + line([[x - 6, y + 26], [x - 11, y + 32]], 4)
        + line([[x + 6, y + 26], [x + 11, y + 32]], 4);
}

function knockedOut(x) {
    return `<g transform="translate(${x} 236) rotate(${x < 240 ? -65 : 65})">`
        + ink('M-14 -14C-16 8-12 18 0 18 12 18 16 8 14 -14Z')
        + gap('M-8 -8l3-3 3 3 3-3 2 2-3 3 3 3-2 2-3-3-3 3-2-2 3-3z')
        + '</g>'
        + [[-20, -34, -28, -44], [0, -38, 0, -50], [20, -34, 28, -44]]
            .map(([a, b, c, d]) => line([[x + a, 224 + b], [x + c, 224 + d]], 4)).join('');
}

function springGlove(side, extended) {
    const dir = side === 0 ? 1 : -1;
    const base = side === 0 ? 28 : 452;
    const tip = extended ? (side === 0 ? 108 : 372) : (side === 0 ? 58 : 422);
    const coils = extended ? 4 : 2;
    const pts = [[base, 214]];
    for (let i = 1; i < coils * 2; i++) {
        const px = base + ((tip - base) * i) / (coils * 2);
        const py = i % 2 ? 204 : 224;
        pts.push([px, py]);
    }
    pts.push([tip, 214]);
    const gx = tip + dir * 10;
    const cuff = side === 0 ? tip - 6 : tip - 2;
    return line(pts, 4)
        // Glove cuff, rounded fist, and thumb bump
        + ink(`M${cuff} 202h8v24h-8z`)
        + ink(`M${gx - dir * 8} 201C${gx + dir * 18} 197 ${gx + dir * 24} 228 ${gx - dir * 8} 227C${gx - dir * 12} 222 ${gx - dir * 12} 206 ${gx - dir * 8} 201Z`)
        + ink(`M${gx - dir * 2} 199C${gx + dir * 6} 191 ${gx + dir * 12} 195 ${gx + dir * 10} 203Z`)
        + gap(`M${gx - dir * 2} 205h${dir > 0 ? 10 : -10}v3h${dir > 0 ? -10 : 10}z`);
}

function splash(x) {
    return ink(`M${x - 24} 266C${x - 18} 252 ${x - 10} 258 ${x - 6} 244 ${x} 256 ${x + 6} 244 ${x + 10} 258Q${x + 18} 252 ${x + 24} 266Z`)
        + gap(`M${x - 10} 262h20v3h-20z`);
}

const tosser = '<g transform="translate(240 42)">'
    + ink('M-16 0C-16-20 16-20 16 0V20H-16Z')
    + gap('M-10-12a4 4 0 1 0 8 0 4 4 0 1 0-8 0ZM2-12a4 4 0 1 0 8 0 4 4 0 1 0-8 0ZM-7-2h14v3h-14z')
    + limb([[-16, 4], [-34, -2], [-44, 12]], 7)
    + limb([[16, 4], [34, -2], [44, 12]], 7)
    + '</g>';

function art() {
    const segments = { tosser };
    X.forEach((x, lane) => {
        segments[`puffin-${lane}`] = puffin(x, false);
        segments[`catch-${lane}`] = puffin(x, true);
        segments[`splash-${lane}`] = splash(x);
        FALL_Y.forEach((y, step) => {
            segments[`item-${lane}-${step}`] = drawItem(lane, x, y);
        });
    });
    for (const side of [0, 2]) {
        segments[`wind-${side}`] = springGlove(side, false);
        segments[`punch-${side}`] = springGlove(side, true);
        segments[`ko-${side}`] = knockedOut(X[side]);
    }

    const print = [
        // Sea sky & pier backdrop
        '<rect width="480" height="300" fill="#d9eadf"/>',
        ellipse(96, 62, 48, 16, '#c7dfd1'),
        ellipse(384, 54, 54, 18, '#c7dfd1'),
        // Cottage balcony across the top
        path('M186 0H294V62H186Z', '#c9d7ce', '#7c9286', 3),
        path('M174 60H306V74H174Z', '#9fb3a7', '#6c8075', 3),
        // Side shutters for spring gloves
        path('M0 176H30V250H0Z', '#9fb3a7', '#6c8075', 3),
        path('M450 176H480V250H450Z', '#9fb3a7', '#6c8075', 3),
        // Pier deck and posts
        path('M52 246H428V260H52Z', '#98a69d', '#627368', 2),
        path('M82 260H96V300H82ZM233 260H247V300H233ZM384 260H398V300H384Z', '#88998f'),
        // Water bands
        path('M0 268Q60 260 120 268T240 268T360 268T480 268V300H0Z', '#a9c5b8'),
        path('M0 282Q60 274 120 282T240 282T360 282T480 282V300H0Z', '#8fb0a2'),
    ].join('');

    return { print, segments, score: [368, 12], misses: [16, 16] };
}

export default {
    id: 'parcel-pier',
    name: 'Parcel Pier',
    tagline: 'A puffin catches letters from the cottage balcony—mind the spring-loaded glove!',
    like: { name: 'Popeye', year: 1981 },
    plate: '#2e6b62',
    games: { a: 'Steady drops', b: 'Busier balcony' },
    how: [
        'Use Left and Right to move the puffin between the three pier posts.',
        'Catch every letter, parcel and bouquet before it splashes into the sea. Each catch scores 1 point.',
        'Watch the side shutters: a coiled spring warns before the boxing glove punches the outer post. Step aside before it strikes.',
        'Three misses end the game. All misses are forgiven at 200 and 500 points.',
    ],
    missMark: ink('M-8-6H8V6H-8Z') + gap('M-6-4L0 1 6-4'),
    still: ['tosser', 'puffin-1', 'item-0-2', 'item-1-1', 'item-2-3', 'wind-0'],
    art,
    create: (options) => new ParcelPier(options),
};
