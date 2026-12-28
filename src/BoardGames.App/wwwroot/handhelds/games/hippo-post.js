import { Game } from '../rules.js';
import { ink, gap, ellipse, limb, line, path } from '../lcd.js';

// Places 0 and 6 are the banks, 1 to 5 the hippos.
const PLACES = [30, 100, 170, 240, 310, 380, 450];
const [FAR, MIDDLE] = [6, 3];
// What a hippo is up to: nothing, watching weed float up (0 to 2), gulping, or under the water.
const [IDLE, NEAR, GULP, UNDER] = [-1, 2, 3, 4];
/** A hippo never ducks under someone who has only just stepped on. */
const TIME_TO_LOOK = 260;
const TOO_LONG = 4000;
/** The walk back scores 12 up to the first of these times and 2 from the second. */
const [QUICK, SLOW] = [2000, 12000];

class HippoPost extends Game {
    constructor(options) {
        super(options);
        this.restart();
    }

    restart() {
        this.place = 0;
        this.hasParcel = true;
        this.here = 0;
        this.returnMs = 0;
        this.rest = 2;
        this.hippos = PLACES.map((_, p) => ({ place: p, at: p === 0 || p === FAR ? null : IDLE, stay: 0 }));
        this.friend = false;
        this.friendFor = 2500;
    }

    beatMs() { return this.pace(560, 180); }

    /** Whether there is time to stand here and go on: a bank, or a hippo with nothing close to its mouth. */
    safe(place) { return this.hippos[place].at === null || this.hippos[place].at < NEAR; }

    /** Whether you may go there at all: not back with a parcel, and not across with one while nobody is there to take it. */
    open(place) { return place >= 0 && place <= FAR && !(this.hasParcel && (place === 0 || (place === FAR && !this.friend))); }

    get chanceMs() { return 30000; }

    passing(ms) {
        this.here += ms;
        this.returnMs += ms;
        this.friendFor -= ms;
        if (this.friendFor <= 0) {
            this.friend = !this.friend;
            this.friendFor = (this.friend ? 4000 : 2000) + this.rng() * (this.friend ? 3000 : 1500);
        }
        if (this.here < TOO_LONG) return;
        const h = this.hippos[this.place];
        if (h.at === IDLE) h.at = 0; // nobody likes being stood on for ever
        const on = this.hasParcel ? 1 : -1;
        if (h.at === null && this.safe(this.place + on)) this.step(on); // the queue pushes
    }

    beat() {
        const under = this.hippos[this.place];
        const wayOut = [this.place - 1, this.place + 1].some((p) => this.open(p) && this.safe(p));
        for (const h of this.hippos) if (h !== under) this.eat(h, true);
        this.eat(under, this.here >= TIME_TO_LOOK && wayOut);
        this.sounds.push('tick');
        if (under.at === UNDER) { this.miss([`splash-${this.place}`]); return; }
        this.weed();
    }

    eat(h, mayDuck) {
        if (h.at === null || h.at === IDLE) return;
        if (h.at < GULP) h.at++;
        else if (h.at === GULP) { h.at = mayDuck ? UNDER : IDLE; h.stay = 2 + Math.floor(this.rng() * 3); }
        else if (--h.stay <= 0) h.at = IDLE;
    }

    /** In Game A the middle hippo is never hungry and the two beside it mostly are. In Game B it is the middle one. */
    weed() {
        if (this.chance > 0) return;
        const busy = this.hippos.filter((h) => h.at > IDLE && h.at !== null).length;
        if (this.rest-- > 0 || busy >= this.crowd(1, 3)) return;
        const easy = this.mode === 'a';
        const hungry = this.hippos.filter((h) => h.at === IDLE && !(easy && h.place === MIDDLE));
        const hungriest = hungry.filter((h) => Math.abs(h.place - MIDDLE) === (easy ? 1 : 0));
        if (!hungry.length) return;
        this.pick(hungriest.length && this.rng() < (easy ? 0.6 : 0.35) ? hungriest : hungry).at = 0;
        this.rest = easy ? 1 + Math.floor(this.rng() * 3) : Math.floor(this.rng() * 2);
    }

    button(b) { this.step(b === 'left' ? -1 : 1); }

    step(way) {
        const to = this.place + way;
        if (!this.open(to)) return;
        this.place = to;
        this.here = 0;
        if (this.hippos[to].at === UNDER) { this.miss([`splash-${to}`]); return; }
        if (to === FAR && this.hasParcel) {
            this.hasParcel = false;
            this.returnMs = 0;
            this.point(3, 'home');
        } else if (to === 0) {
            this.hasParcel = true;
            const late = Math.max(0, Math.min(1, (this.returnMs - QUICK) / (SLOW - QUICK)));
            this.point(12 - Math.round(10 * late), 'home');
        }
    }

    lit() {
        const river = this.hippos.slice(1, FAR).flatMap(({ place, at }) => [
            at === UNDER ? `under-${place}` : `hippo-${place}`,
            ...(at === GULP ? [`gulp-${place}`] : at >= 0 && at <= NEAR ? [`weed-${place}-${at}`] : []),
        ]);
        if (this.friend) river.push('friend');
        if (this.missed.length) return river;
        return [...river, `meerkat-${this.place}`, ...(this.hasParcel ? [`parcel-${this.place}`] : [])];
    }

    advise() {
        const way = this.hasParcel ? 1 : -1;
        const good = (place) => this.open(place) && this.safe(place);
        const go = good(this.place + way) ? way : !this.safe(this.place) && good(this.place - way) ? -way : 0;
        return go === 0 ? null : go > 0 ? 'right' : 'left';
    }
}

/** A hippo to stand on, looking right, up to its chin in the river. */
const hippo = ink('M-31 206C-32 192-22 185-8 186 2 186 8 189 12 190L13 184C14 181 18 181 19 185L20 189C27 190 31 196 30 202 30 207 26 210 20 210H-20C-26 210-30 209-31 206Z')
    + gap('M15 194a2.2 2.2 0 1 1 4.4 0 2.2 2.2 0 1 1-4.4 0ZM24 199a1.3 1.3 0 1 1 2.6 0 1.3 1.3 0 1 1-2.6 0ZM14 204C19 206 25 206 29 203L29 205C25 208 18 208 14 206Z');
/** The same hippo under water, cheeks full. */
const under = ink('M-33 250C-34 238-25 233-14 234-7 234-3 236 0 238 6 235 13 239 13 246 13 254 7 257 0 256H-24C-30 256-33 254-33 250Z')
    + ink('M-28 254h7v8h-7zM-10 254h7v8h-7z') + gap('M0 243L6 245 0 247ZM3 251h8v1.800h-8z');

function weed(y) {
    return line([[24, y + 9], [24, y - 2]], 2.5) + limb([[24, y + 6], [16, y + 3], [17, y - 5]], 2.5) + limb([[24, y + 4], [32, y + 1], [31, y - 7]], 2.5) + ink(`M21 ${y - 2}a3 4 0 1 1 6 0 3 4 0 1 1-6 0Z`);
}

const head = ink('M-8 131C-8 124 8 124 8 131L13 134H-9Z') + gap('M-6 129.5h12v1.8H-6z')
    + ink('M-9 135H9C11 143 7 150 0 151-7 150-11 143-9 135Z') + gap('M-6 140a2.2 2.2 0 1 1 4.4 0 2.2 2.2 0 1 1-4.4 0ZM1.6 140a2.2 2.2 0 1 1 4.4 0 2.2 2.2 0 1 1-4.4 0Z') + gap('M-1.8 146h3.6L0 148.5Z');
/** The meerkat in a postman's cap, paws up. */
const meerkat = head
    + ink('M-6 152H6C10 160 10 172 8 180H-8C-10 172-10 160-6 152Z') + gap('M-3.5 157H3.500C5 163 5 170 4 175H-4C-5 170-5 163-3.5 157Z')
    + ink('M-9 179H-1V185H-12C-12 182-11 180-9 179ZM1 179H9C11 180 12 182 12 185H1Z')
    + limb([[-6, 155], [-17, 150], [-14, 126]], 3.5) + limb([[6, 155], [17, 150], [14, 126]], 3.5) + limb([[7, 176], [17, 178], [19, 168]], 3);
const parcel = ink('M-15 106H15V123H-15Z') + gap('M-1.5 106h3v17h-3zM-15 113h30v2.500h-30z') + limb([[0, 106], [-7, 98], [-8, 105]], 2) + limb([[0, 106], [7, 98], [8, 105]], 2);
/** The friend, looking out of a burrow in the far bank and waving with both arms. */
const friend = limb([[-9, 19], [-17, 10], [-15, -2]], 4) + limb([[9, 19], [17, 10], [15, -2]], 4) + ink('M-10 25C-11 14-7 10 0 10 7 10 11 14 10 25Z')
    + ink('M-12-3a4 4 0 1 1 6-4C-3-9 3-9 6-7a4 4 0 1 1 6 4C13 6 7 14 0 14-7 14-13 6-12-3Z') + gap('M-7.500 0a2.500 2.500 0 1 1 5 0 2.500 2.500 0 1 1-5 0ZM2.500 0a2.500 2.500 0 1 1 5 0 2.500 2.500 0 1 1-5 0ZM-2.500 6h5L0 9.500Z');

const drop = (x, y) => ink(`M${x} ${y - 6}C${x + 4} ${y} ${x + 3} ${y + 4} ${x} ${y + 4} ${x - 3} ${y + 4} ${x - 4} ${y} ${x} ${y - 6}Z`);
const bubble = (x, y, r) => `<g>${ink(`M${x - r} ${y}a${r} ${r} 0 1 1 ${2 * r} 0 ${r} ${r} 0 1 1-${2 * r} 0Z`)}${gap(`M${x - r / 2} ${y}a${r / 2} ${r / 2} 0 1 1 ${r} 0 ${r / 2} ${r / 2} 0 1 1-${r} 0Z`)}</g>`;

function art() {
    const segments = {};
    PLACES.forEach((x, p) => {
        const here = (body) => `<g transform="translate(${x} 0)">${body}</g>`;
        segments[`meerkat-${p}`] = here(meerkat);
        if (p < 6) segments[`parcel-${p}`] = here(parcel);
        if (p === 0 || p === 6) return;
        segments[`hippo-${p}`] = here(hippo);
        segments[`under-${p}`] = here(under);
        segments[`gulp-${p}`] = here(bubble(-6, 218, 5) + bubble(6, 222, 3.5) + bubble(15, 217, 4));
        [286, 264, 242].forEach((y, i) => { segments[`weed-${p}-${i}`] = here(weed(y)); });
        segments[`splash-${p}`] = here(`<g transform="translate(0 62)">${head}</g>` + drop(-20, 202) + drop(-26, 188) + drop(20, 202) + drop(26, 188));
    });
    segments.friend = `<g transform="translate(456 240)">${friend}</g>`;
    const palm = (x, y, s) => `<g transform="translate(${x} ${y}) scale(${s} ${Math.abs(s)})">`
        + path('M0 0C6-24 6-48 0-70', 'none', '#b08a5c', 7) + path('M0-70C-16-86-34-82-42-68M0-70C-8-94-28-100-40-94M0-70C16-88 34-84 42-70M0-70C8-94 26-100 40-92M0-70C-12-66-22-56-24-46', 'none', '#8fb36c', 7) + '</g>';
    const print = `
        <rect width="480" height="300" fill="#fbe7c2"/>
        ${ellipse(246, 78, 26, 26, '#fff4d6')}
        ${path('M60 186C110 150 160 168 200 156 250 140 300 170 350 154 390 146 420 166 440 186Z', '#ecd3a0')}
        ${palm(118, 186, 0.8)}${palm(352, 186, -0.9)}
        <rect y="200" width="480" height="100" fill="#8cc3c4"/>
        <rect y="232" width="480" height="68" fill="#79b3b8"/>
        ${path('M70 214h18M136 220h14M204 214h16M272 220h16M342 214h16M404 220h12', 'none', '#bfe0dd', 3)}
        ${path('M0 186H52C62 190 60 206 54 222 46 250 58 276 50 300H0Z', '#c99b62')}${path('M0 186H54C58 188 60 192 60 196H0Z', '#a9b867')}
        ${path('M480 186H428C418 190 420 206 426 222 434 250 422 276 430 300H480Z', '#c99b62')}${path('M480 186H426C422 188 420 192 420 196H480Z', '#a9b867')}${path('M434 266C432 240 438 222 456 222 474 222 480 240 478 266Z', '#f3dcb4')}`;
    return { print, segments, score: [18, 12], misses: [386, 12] };
}

export default {
    id: 'hippo-post',
    name: 'Hippo Post',
    tagline: 'Parcels over the river, and five hippos to step on.',
    like: { name: 'Turtle Bridge', year: 1982 },
    plate: '#b06f2f',
    missMark: `<g transform="translate(12 -121)">${head}</g>`,
    how: [
        'Carry the parcel over the hippos and hand it to your friend in the far bank for 3 points.',
        'Your friend keeps popping back into the burrow. Wait on the hippos, as there’s no going back with a parcel.',
        'Then hurry home for the next one. The way back scores from 2 to 12, and quicker is more.',
        'Hippos love water weed. When some floats up to one, step off before it ducks under to eat. Three splashes end the game.',
    ],
    games: { a: 'The middle hippo only ducks if you stay too long', b: 'The middle hippo is the hungriest' },
    still: ['hippo-1', 'hippo-2', 'under-3', 'hippo-4', 'hippo-5', 'meerkat-2', 'parcel-2', 'weed-5-1', 'gulp-4', 'friend'],
    create: (options) => new HippoPost(options),
    art,
};
