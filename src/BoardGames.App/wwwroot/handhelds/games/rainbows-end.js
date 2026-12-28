import { Game } from '../rules.js';
import { ink, gap, ellipse, line, limb, path, LOWER } from '../lcd.js';

// The upper buttons slide the sun, the lower ones a cloud, over five flower pots. A flower asks for sun, for rain
// or for both at once, which makes a rainbow. It must have it at the end of a beat before it has quite wilted.
const X = [64, 152, 240, 328, 416];
const PATIENCE = 8;
const BOTH = 5;
const NEEDS = { sun: ['sun'], rain: ['cloud'], both: ['sun', 'cloud'] };

class RainbowsEnd extends Game {
    constructor(options) {
        super(options);
        this.sun = 1;
        this.cloud = 3;
        this.restart();
    }

    restart() {
        this.wishes = [];
        this.blooms = [];
        this.rest = 1;
    }

    beatMs() { return this.pace(460, 215); }

    has(wish) { return NEEDS[wish.want].every((who) => this[who] === wish.at); }

    beat() {
        this.blooms = [];
        for (const wish of this.wishes) {
            wish.left--;
            if (!this.has(wish)) continue;
            wish.done = true;
            this.blooms.push(wish.at);
            this.point(wish.want === 'both' ? BOTH : 1, wish.want === 'both' ? 'home' : 'point');
        }
        this.wishes = this.wishes.filter((w) => !w.done);
        const dead = this.wishes.find((w) => w.left <= 0);
        if (dead) {
            this.wishes = this.wishes.filter((w) => w !== dead);
            this.miss([`dead-${dead.at}`]);
            return;
        }
        if (this.wishes.length && !this.blooms.length) this.sounds.push('tick');
        this.wish();
    }

    wish() {
        if (this.rest-- > 0 || this.wishes.length >= this.crowd(1, 5)) return;
        const free = X.map((_, i) => i).filter((i) => !this.blooms.includes(i) && !this.wishes.some((w) => w.at === i));
        if (!free.length) return;
        const roll = this.rng();
        const wish = { at: this.pick(free), want: roll < 0.42 ? 'sun' : roll < 0.84 ? 'rain' : 'both', left: PATIENCE };
        // The sun and the cloud each need time to get from any one flower to the next.
        const clash = this.wishes.some((w) => NEEDS[w.want].some((who) => NEEDS[wish.want].includes(who))
            && Math.abs(w.left - wish.left) < Math.abs(w.at - wish.at) + 1);
        if (clash) return;
        this.wishes.push(wish);
        this.rest = 1 + Math.floor(this.rng() * 3);
    }

    button(b) {
        const who = b[0] === 'u' ? 'sun' : 'cloud';
        this[who] = Math.max(0, Math.min(X.length - 1, this[who] + (b[1] === 'l' ? -1 : 1)));
    }

    lit() {
        const asking = new Map(this.wishes.map((w) => [w.at, w]));
        const flowers = X.flatMap((_, i) => {
            const wish = asking.get(i);
            if (this.missed.includes(`dead-${i}`)) return [];
            if (this.blooms.includes(i)) return [`bloom-${i}`];
            if (!wish) return [`flower-${i}`];
            const wants = NEEDS[wish.want].map((who) => `want-${who}-${i}`);
            return [wish.left > 3 ? `flower-${i}` : `droop-${i}`, ...wants];
        });
        return [`sun-${this.sun}`, `cloud-${this.cloud}`, this.sun === this.cloud ? `bow-${this.sun}` : `rain-${this.cloud}`, ...flowers];
    }

    advise() {
        const jobs = [['sun', 'u'], ['cloud', 'l']].map(([who, row]) => {
            const next = this.wishes.filter((w) => NEEDS[w.want].includes(who)).sort((a, b) => a.left - b.left)[0];
            if (!next || next.at === this[who]) return null;
            return { spare: next.left - Math.abs(next.at - this[who]), button: row + (next.at < this[who] ? 'l' : 'r') };
        }).filter(Boolean).sort((a, b) => a.spare - b.spare);
        return jobs[0]?.button ?? null;
    }
}

const rays = Array.from({ length: 8 }, (_, i) => `<path class="ink" transform="rotate(${i * 45})" d="M-5-36H5L0-52Z"/>`).join('');
const sun = `${rays}${ink('M-29 0a29 29 0 1 0 58 0 29 29 0 1 0-58 0Z')}${gap('M-14-8a4 4 0 1 0 8 0 4 4 0 1 0-8 0ZM6-8a4 4 0 1 0 8 0 4 4 0 1 0-8 0ZM-14 6C-8 16 8 16 14 6L17 8C10 21-10 21-17 8Z')}`;
const cloud = ink('M-30 16C-46 14-44-6-28-6-28-22-8-26-2-14 8-24 28-18 26-4 42-6 44 14 30 16Z') + gap('M-14-1h5v5h-5zM5-1h5v5H5zM-7 8H5V10.500H-7Z');
const drop = 'M0-8C3-3 5-1 5 2A5 5 0 0 1-5 2C-5-1-3-3 0-8Z';
const tiny = {
    sun: ink('M-6 0a6 6 0 1 0 12 0 6 6 0 1 0-12 0Z') + [0, 60, 120, 180, 240, 300].map((a) => `<path class="ink" transform="rotate(${a})" d="M-1.500-12h3v4h-3z"/>`).join(''),
    cloud: `<g transform="scale(1.300)">${ink(drop)}</g>`,
};

const pot = LOWER + 246;
const at = (x, y, body) => `<g transform="translate(${x} ${y})">${body}</g>`;
const petals = (n, size) => Array.from({ length: n }, (_, i) => `<path class="ink" transform="rotate(${i * 360 / n})" d="M-5-7C-${size}-${size * 2} ${size}-${size * 2} 5-7Z"/>`).join('');
const face = ink('M-8 0a8 8 0 1 0 16 0 8 8 0 1 0-16 0Z') + gap('M-4-3h3v3h-3zM1-3h3v3H1zM-4 2.500H4V4.500H-4Z');

function art() {
    const segments = {};
    X.forEach((x, i) => {
        segments[`sun-${i}`] = at(x, 156, sun);
        segments[`cloud-${i}`] = at(x, LOWER + 34, cloud);
        segments[`rain-${i}`] = [[-20, 62], [0, 68], [20, 62], [-10, 84], [12, 86]].map(([dx, y]) => at(x + dx, LOWER + y, ink(drop))).join('');
        segments[`bow-${i}`] = [34, 24, 14].map((r) => `<path class="stroke" stroke-width="5" d="M${x - r} ${LOWER + 92}A${r} ${r} 0 0 1 ${x + r} ${LOWER + 92}"/>`).join('');
        segments[`flower-${i}`] = line([[x, pot], [x, pot - 52]], 5) + limb([[x, pot - 12], [x + 14, pot - 14], [x + 18, pot - 28]], 5) + at(x, pot - 62, petals(6, 8) + face);
        segments[`droop-${i}`] = limb([[x, pot], [x - 4, pot - 56], [x - 24, pot - 34]], 5) + limb([[x, pot - 12], [x + 12, pot - 14], [x + 20, pot - 4]], 5) + at(x - 26, pot - 22, petals(5, 6) + face);
        segments[`dead-${i}`] = limb([[x, pot], [x - 10, pot - 30], [x - 30, pot + 2]], 4) + at(x - 32, pot + 12, face) + line([[x + 8, pot - 24], [x + 16, pot - 34]], 4) + line([[x + 16, pot - 24], [x + 8, pot - 34]], 4);
        segments[`bloom-${i}`] = line([[x, pot], [x, pot - 56]], 6) + limb([[x, pot - 12], [x + 16, pot - 12], [x + 22, pot - 30]], 6) + limb([[x, pot - 12], [x - 16, pot - 12], [x - 22, pot - 30]], 6) + at(x, pot - 66, petals(8, 11) + petals(8, 7) + face);
        segments[`want-sun-${i}`] = at(x - 24, pot - 94, `<g transform="scale(1.350)">${tiny.sun}</g>`);
        segments[`want-cloud-${i}`] = at(x + 24, pot - 94, `<g transform="scale(1.350)">${tiny.cloud}</g>`);
    });
    const g = LOWER;
    const print = `
        <rect width="480" height="300" fill="#cfe6f3"/>
        ${path('M0 0H480V54H0Z', '#e6f1f6')}
        ${path('M0 300C50 236 110 232 160 262 200 214 280 206 330 252 380 226 440 236 480 268V300Z', '#a8cfa0')}
        ${path('M0 300C70 268 130 270 190 288 260 262 360 268 480 292V300Z', '#8fbe88')}
        ${path('M356 246V222L372 208 388 222V246Z', '#f4ead6')}${path('M350 224L372 204 394 224Z', '#c46f55')}
        <rect y="${g}" width="480" height="300" fill="#d9ecd2"/>
        ${path(`M0 ${g + 214}H480V${g + 300}H0Z`, '#bcd9ae')}
        ${Array.from({ length: 12 }, (_, i) => path(`M${8 + i * 40} ${g + 214}V${g + 178}L${20 + i * 40} ${g + 168} ${32 + i * 40} ${g + 178}V${g + 214}Z`, '#f3f1e2')).join('')}${path(`M0 ${g + 190}H480V${g + 198}H0Z`, '#f3f1e2')}
        ${X.map((x) => path(`M${x - 24} ${g + 252}H${x + 24}L${x + 18} ${g + 288}H${x - 18}Z`, '#c9714c') + path(`M${x - 28} ${g + 244}H${x + 28}V${g + 255}H${x - 28}Z`, '#b35d3b')).join('')}`;
    return { print, segments, score: [26, 12], misses: [366, 13] };
}

export default {
    id: 'rainbows-end',
    name: 'Rainbow’s End',
    tagline: 'One sun, one cloud and five flowers with opinions about the weather.',
    screens: 2,
    pad: 'rows',
    plate: '#5b9a5f',
    missMark: `<g transform="translate(12 16)">${petals(5, 6) + face}</g>`,
    how: [
        'The upper buttons slide the sun, the lower buttons slide the cloud.',
        'A flower shows what it wants: a little sun, a raindrop or both. Hold the right one over it for a moment and it blooms for 1 point.',
        'When it wants both, bring the sun and the cloud together over it. That makes a rainbow, worth 5.',
        'A flower that has waited too long droops, and then it wilts. That’s a miss, and three misses end the game.',
    ],
    games: { a: 'A calm morning', b: 'April' },
    still: ['sun-3', 'cloud-3', 'bow-3', 'bloom-3', 'flower-0', 'want-sun-0', 'droop-1', 'want-cloud-1', 'flower-2', 'flower-4', 'want-sun-4', 'want-cloud-4'],
    create: (options) => new RainbowsEnd(options),
    art,
};
