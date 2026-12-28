import { Game } from '../rules.js';
import { ink, gap, ellipse, line, limb, path, numberSegments, numberLit, figure, LOWER } from '../lcd.js';

// Upstairs a customer names a price. Below, coins come along a belt: the left button takes the front one for the
// till, the right one rings the bell to say that will do.
const COINS = [1, 2, 5, 10];
const PLACES = 6;
const GRAB = 4; // from here on a coin is within reach
const MARKS = 8;
const PATIENCE = 40;
const SHORT = 2;
const CUSTOMERS = 3;

class ExactChange extends Game {
    constructor(options) {
        super(options);
        this.coins = [];
        this.customer = -1;
        this.mood = null;
        this.restart();
    }

    restart() {
        this.next();
        this.mood = null;
    }

    /** The next in the queue. What is on the belt stays there. */
    next() {
        this.customer = (this.customer + 1) % CUSTOMERS;
        const most = Math.min(39, 24 + Math.floor(this.score / 10));
        this.price = 6 + Math.floor(this.rng() * (most - 5));
        this.till = 0;
        this.patience = PATIENCE;
        this.asked = this.beats;
    }

    beatMs() { return this.pace(560, 250); }

    beat() {
        if (this.beats - this.asked > 2) this.mood = null;
        this.patience--;
        if (this.patience <= 0) { this.miss(['cross']); return; }
        for (const c of this.coins) c.at++;
        this.coins = this.coins.filter((c) => c.at < PLACES);
        this.sounds.push('tick');
        if (this.coins.some((c) => c.at < 1) || (this.coins.some((c) => c.at < 2) && this.rng() < 0.6)) return;
        this.coins.push({ at: 0, worth: this.mint() });
    }

    /** Any coin will do to begin with. As the customer grows restless, ones that help turn up. */
    mint() {
        const need = this.price - this.till;
        const coming = [...this.coins].sort((a, b) => b.at - a.at).reduce((sum, c) => (sum + c.worth <= need ? sum + c.worth : sum), 0);
        const useful = COINS.filter((c) => c <= Math.max(1, need - coming));
        if (this.patience < 20) return useful[useful.length - 1];
        return this.pick(this.rng() < 0.5 ? useful : COINS);
    }

    get front() { return this.coins.filter((c) => c.at >= GRAB).sort((a, b) => b.at - a.at)[0]; }

    button(b) {
        if (b === 'left') this.take(); else this.ring();
    }

    take() {
        const coin = this.front;
        if (!coin) return;
        this.coins = this.coins.filter((c) => c !== coin);
        this.till += coin.worth;
        if (this.till > this.price) { this.miss(['cross', 'over']); return; }
        this.sounds.push('drop');
    }

    /** Exactly right is worth 5; one or two short will pass for 1; anything else is an insult. */
    ring() {
        if (this.till === 0) return; // nobody is served for nothing
        const short = this.price - this.till;
        if (short > SHORT) { this.miss(['cross', 'under']); return; }
        this.point(short === 0 ? 5 : 1, short === 0 ? 'home' : 'point');
        this.mood = short === 0 ? 'happy' : 'so-so';
        this.next();
    }

    lit() {
        // In Game B the till keeps its sums to itself.
        const till = this.mode === 'a' || this.hold > 0 ? numberLit('till', this.till, 2) : [];
        return [`guest-${this.customer}`, ...numberLit('price', this.price, 2), ...till,
            ...this.coins.map((c) => `coin-${c.at}-${c.worth}`), this.front ? 'paw-up' : 'paw-down', ...(this.mood ? [this.mood] : []),
            ...Array.from({ length: Math.ceil(this.patience / PATIENCE * MARKS) }, (_, i) => `wait-${i}`)];
    }

    advise() {
        const short = this.price - this.till;
        if (short === 0 || (short <= SHORT && this.patience <= 6)) return 'right';
        return this.front && this.front.worth <= short ? 'left' : null;
    }
}

const at = (x, y, body) => `<g transform="translate(${x} ${y})">${body}</g>`;
const coin = (worth) => ink('M-23 0a23 23 0 1 0 46 0 23 23 0 1 0-46 0Z') + (worth === 10
    ? `<g transform="translate(-18 -12) scale(0.8)">${figure(1)}</g><g transform="translate(1 -12) scale(0.8)">${figure(0)}</g>`
    : `<g transform="translate(${worth === 1 ? -12 : -8} -15)">${figure(worth)}</g>`);

const eyes = (x, y) => gap(`M${x - 11} ${y}h6v6h-6zM${x + 5} ${y}h6v6h-6z`);
/** Three customers, leaning on the counter at 0: a hen, a ram and a tortoise. */
const GUESTS = [
    ink('M-46 0C-52-44-40-62-24-70-28-96-14-112 2-112 22-112 30-96 26-74 44-60 54-40 48 0Z') + ink('M-12-110C-20-122-8-128-4-120-2-132 10-130 8-120 18-126 24-116 14-108Z') + eyes(3, -98) + gap('M-6-86L3-90 12-86 3-74Z') + gap('M-24-36C-16-22 20-22 28-36L31-33C24-15-20-15-28-33Z'),
    ink('M-48 0C-52-34-44-50-26-56-30-82-20-104 2-104 24-104 34-82 28-56 48-50 56-34 50 0Z') + ink('M-16-92C-34-112-58-96-50-76-46-64-32-68-36-78-38-84-44-80-42-76-46-92-30-94-24-80ZM20-92C38-112 62-96 54-76 50-64 36-68 40-78 42-84 48-80 46-76 50-92 34-94 28-80Z') + eyes(2, -88) + gap('M-6-68H10L6-60H-2Z') + gap('M-20-40h6v6h-6zM0-30h6v6H0zM20-42h6v6h-6z'),
    ink('M-58 0C-60-44-30-64 2-64S62-44 60 0Z') + ink('M-20-52C-24-88-14-102 2-102S28-88 24-52Z') + eyes(2, -88) + gap('M-10-72C-4-66 8-66 14-72L16-69C9-61-5-61-12-69Z') + gap('M-40-14L-28-34H-14L-6-14ZM8-14L16-34H30L42-14Z'),
];

function art() {
    const segments = { ...numberSegments('price', 338, 112, 2), ...numberSegments('till', 57, LOWER + 82, 2) };
    for (const name of ['price', 'till']) delete segments[`${name}-0-f`]; // no sum gets to forty
    GUESTS.forEach((body, i) => { segments[`guest-${i}`] = at(180, 252, body); });
    const belt = LOWER + 206;
    const x = (p) => 446 - p * 56;
    for (let p = 0; p < PLACES; p++) for (const worth of COINS) segments[`coin-${p}-${worth}`] = at(x(p), belt - 25, coin(worth));
    segments['paw-up'] = limb([[196, LOWER + 58], [226, LOWER + 70], [204, LOWER + 118]], 13) + ink(`M188 ${LOWER + 112}H222L217 ${LOWER + 134}H193Z`) + gap(`M198 ${LOWER + 120}h3v14h-3zM208 ${LOWER + 120}h3v14h-3z`);
    segments['paw-down'] = limb([[196, LOWER + 58], [250, LOWER + 72], [276, LOWER + 44]], 13) + ink(`M264 ${LOWER + 46}L282 ${LOWER + 24} 298 ${LOWER + 36} 288 ${LOWER + 56}Z`);
    for (let i = 0; i < MARKS; i++) segments[`wait-${i}`] = ink(`M446 ${236 - i * 18}h16v12h-16z`);
    const puff = (y) => line([[108, y], [94, y - 10]], 4) + line([[106, y + 20], [90, y + 20]], 4) + line([[254, y], [268, y - 10]], 4) + line([[256, y + 20], [272, y + 20]], 4);
    segments.cross = puff(150) + ink('M282 70L306 74 300 82 312 94 288 90 294 82Z');
    segments.happy = [[84, 112], [286, 80], [70, 158]].map(([a, b]) => at(a, b, ink('M0 11C-18-2-10-14 0-5 10-14 18-2 0 11Z'))).join('');
    segments['so-so'] = ink('M270 78h26v6h-26zM270 90h26v6h-26z');
    segments.over = ink(`M66 ${LOWER + 66}L78 ${LOWER + 50} 90 ${LOWER + 66}Z`);
    segments.under = ink(`M66 ${LOWER + 122}L78 ${LOWER + 138} 90 ${LOWER + 122}Z`);

    const g = LOWER;
    const print = `
        <rect width="480" height="300" fill="#f1dfc9"/>${path('M0 0H480V50H0Z', '#d98c6a')}
        ${Array.from({ length: 12 }, (_, i) => path(`M${i * 40} 50h40c0 22-40 22-40 0Z`, i % 2 ? '#fbf1e2' : '#d98c6a')).join('')}
        ${path('M22 92H66V240H22Z', '#c59f7b')}${[104, 150, 196].map((y) => path(`M28 ${y}H60V${y + 34}H28Z`, '#e9cda9')).join('')}
        ${path('M318 92H400C410 92 414 98 414 106V150C414 158 410 164 400 164H336L306 184 318 160V106C318 98 318 92 318 92Z', '#fffaf0')}
        ${path('M440 98H468V252H440Z', '#dcc3a3')}
        ${path('M0 252H480V300H0Z', '#9a6b4c')}${path('M0 252H480V262H0Z', '#b98560')}
        <rect y="${g}" width="480" height="300" fill="#e3cfb4"/>
        ${path(`M28 ${g + 60}H124V${g + 132}H28Z`, '#6f8f8a')}${path(`M46 ${g + 74}H108V${g + 120}H46Z`, '#dfe9dc')}${path(`M18 ${g + 132}H134V${g + 246}H18Z`, '#55726e')}
        ${path(`M30 ${g + 146}H122V${g + 186}H30Z`, '#6f8f8a')}${ellipse(76, g + 166, 7, 7, '#e9cda9')}${path(`M30 ${g + 198}H122V${g + 234}H30Z`, '#6f8f8a')}${ellipse(76, g + 216, 7, 7, '#e9cda9')}
        ${path(`M138 ${g + 206}H480V${g + 224}H138Z`, '#7c7f86')}${[160, 210, 260, 310, 360, 410, 460].map((cx) => ellipse(cx, g + 215, 7, 7, '#b9bcc2')).join('')}
        ${path(`M150 ${g + 224}H164V${g + 270}H150ZM440 ${g + 224}H454V${g + 270}H440Z`, '#7c7f86')}
        ${path(`M150 ${g + 10}C150 ${g + 4} 210 ${g + 4} 214 ${g + 24}V${g + 78}C200 ${g + 90} 164 ${g + 90} 150 ${g + 78}Z`, '#8a5e86')}
        ${ellipse(396, g + 76, 30, 10, '#c59f7b')}${path(`M372 ${g + 70}C372 ${g + 34} 420 ${g + 34} 420 ${g + 70}Z`, '#e0ac4e')}${ellipse(396, g + 40, 5, 5, '#c08a3e')}
        ${path(`M0 ${g + 270}H480V${g + 300}H0Z`, '#b08d6c')}`;
    return { print, segments, score: [26, 10], misses: [366, 11] };
}

export default {
    id: 'exact-change',
    name: 'Exact Change',
    tagline: 'Coins on a belt, a queue at the till, and nobody has all day.',
    screens: 2,
    plate: '#b4573f',
    missMark: `<g transform="translate(12 16) scale(0.52)">${coin(5)}</g>`,
    how: [
        'The customer’s price is in the bubble. Coins of 1, 2, 5 and 10 come along the belt.',
        'Left takes the front coin for the till, once the paw is over it. Let the others go by.',
        'Right rings the bell. The exact price scores 5. One or two short will do, but it only scores 1.',
        'Going over, ringing when it’s more than two short, or keeping someone waiting until the bar runs out is a miss. Three misses end the game.',
        'In Game B the till doesn’t show what’s in it. Keep count.',
    ],
    games: { a: 'The till does the sums', b: 'You do the sums' },
    still: ['guest-0', 'price-0-b', 'price-0-c', 'price-1-a', 'price-1-b', 'price-1-c', 'till-0-b', 'till-0-c', 'till-1-a', 'till-1-b', 'till-1-g', 'till-1-e', 'till-1-d',
        'coin-5-5', 'coin-3-10', 'coin-1-2', 'coin-0-1', 'paw-up', 'wait-0', 'wait-1', 'wait-2', 'wait-3', 'wait-4'],
    create: (options) => new ExactChange(options),
    art,
};
