// The 48 flower cards (hanafuda), painted on a canvas: a flower for each month, and on some of them a bright,
// an animal or a ribbon. Card 1 to 48, four to a month, in the order of KoiKoiRules.CardTable. Our own drawings.
import { roundRect, text } from './kit.js';

const BRIGHT = [1, 9, 29, 41, 45], ANIMAL = [5, 13, 17, 21, 25, 30, 33, 37, 42], POETRY = [2, 6, 10], BLUE = [22, 34, 38], RED = [14, 18, 26, 43];
export const kindOf = c => BRIGHT.includes(c) ? 'bright' : ANIMAL.includes(c) ? 'animal' : POETRY.includes(c) ? 'poetry' : BLUE.includes(c) ? 'blue' : RED.includes(c) ? 'red' : 'plain';

const INK = '#22201f', LEAF = '#2f6b45', DEEP = '#1f4a35', CRIMSON = '#c0282d', GOLD = '#e0a92e';

// ── Brushes: everything is drawn on a card 100 wide and 160 high ────

const disc = (g, x, y, r, c) => { g.fillStyle = c; g.beginPath(); g.arc(x, y, r, 0, 7); g.fill(); };
const oval = (g, x, y, a, b, turn, c) => { g.fillStyle = c; g.beginPath(); g.ellipse(x, y, a, b, turn, 0, 7); g.fill(); };
const shape = (g, c, pts) => { g.fillStyle = c; g.beginPath(); pts.forEach(p => p.length === 2 ? g.lineTo(...p) : g.quadraticCurveTo(...p)); g.closePath(); g.fill(); };
const line = (g, c, w, pts) => { g.strokeStyle = c; g.lineWidth = w; g.lineCap = 'round'; g.lineJoin = 'round'; g.beginPath(); pts.forEach((p, k) => !k ? g.moveTo(...p) : p.length === 2 ? g.lineTo(...p) : g.quadraticCurveTo(...p)); g.stroke(); };

function blossom(g, x, y, r, petal, heart, notch = false) {
    for (let k = 0; k < 5; k++) {
        const a = k * Math.PI * 0.4 - Math.PI / 2, px = x + Math.cos(a) * r * 0.58, py = y + Math.sin(a) * r * 0.58;
        disc(g, px, py, r * 0.48, petal);
        if (notch) disc(g, x + Math.cos(a) * r * 1.1, y + Math.sin(a) * r * 1.1, r * 0.13, '#f4ead3');
    }
    for (let k = 0; k < 5; k++) { const a = k * Math.PI * 0.4 - Math.PI / 2 + 0.6; line(g, heart, r * 0.07, [[x, y], [x + Math.cos(a) * r * 0.42, y + Math.sin(a) * r * 0.42]]); }
    disc(g, x, y, r * 0.17, heart);
}

function leaf(g, x, y, len, turn, c, wide = 0.34) {
    g.save(); g.translate(x, y); g.rotate(turn);
    shape(g, c, [[0, 0], [len * 0.5, -len * wide, len, 0], [len * 0.5, len * wide, 0, 0]]);
    line(g, 'rgba(255,255,255,0.35)', len * 0.03, [[len * 0.1, 0], [len * 0.85, 0]]);
    g.restore();
}

function maple(g, x, y, r, c, turn = 0) {
    g.save(); g.translate(x, y); g.rotate(turn);
    const pts = [];
    for (let k = 0; k < 7; k++) { const a = -Math.PI / 2 + (k - 3) * 0.72, q = r * [0.55, 0.85, 1, 1.12, 1, 0.85, 0.55][k]; pts.push([Math.cos(a) * q, Math.sin(a) * q], [Math.cos(a + 0.36) * r * 0.42, Math.sin(a + 0.36) * r * 0.42]); }
    shape(g, c, pts); line(g, c, r * 0.09, [[0, 0], [0, r * 0.95]]);
    g.restore();
}

function mum(g, x, y, r, c, heart) {
    for (let k = 0; k < 16; k++) { const a = k * Math.PI / 8; oval(g, x + Math.cos(a) * r * 0.62, y + Math.sin(a) * r * 0.62, r * 0.4, r * 0.135, a, c); }
    disc(g, x, y, r * 0.42, c);
    g.strokeStyle = 'rgba(120,60,0,0.45)'; g.lineWidth = r * 0.05; g.beginPath(); g.arc(x, y, r * 0.42, 0, 7); g.stroke();
    disc(g, x, y, r * 0.22, heart);
}

/** A small bird facing left (flip = -1 for right). */
function bird(g, x, y, s, body, wing, flip = 1) {
    g.save(); g.translate(x, y); g.scale(s * flip, s);
    shape(g, body, [[-13, -4], [-8, -13, 0, -9], [12, -6, 22, 3], [30, 8], [20, 9], [8, 14, -4, 8], [-12, 5, -13, -4]]);
    shape(g, wing, [[-2, -5], [10, -6, 22, 5], [8, 8, -2, -5]]);
    shape(g, GOLD, [[-13, -5], [-20, -3], [-12, -1]]);
    disc(g, -8, -6, 1.5, INK);
    g.restore();
}

// ── The flowers. n is the card's place in its month, 0 to 3, so the four differ a little ────

const flower = [null,
    (g, n) => { // pine: dark clouds of needles
        line(g, '#6b4a35', 5, [[78, 160], [70, 130, 52, 118], [36, 108, 30, 84]]);
        for (const [x, y, r] of [[[30, 82, 21], [68, 104, 24], [28, 128, 19]], [[70, 82, 20], [30, 106, 23], [70, 134, 20]], [[34, 66, 20], [70, 96, 23], [30, 124, 22]], [[66, 62, 21], [30, 92, 22], [68, 128, 22]]][n]) {
            g.save(); g.beginPath(); g.ellipse(x, y, r * 1.2, r * 0.8, 0, Math.PI, 0); g.fillStyle = DEEP; g.fill();
            for (let k = 0; k <= 14; k++) { const a = Math.PI + k * Math.PI / 14; line(g, k % 2 ? '#3d7d56' : '#0f3324', 1.4, [[x, y], [x + Math.cos(a) * r * 1.28, y + Math.sin(a) * r * 0.92]]); }
            disc(g, x, y - 1, 3, CRIMSON); g.restore();
        }
    },
    (g, n) => { // plum: a crooked branch of red blossom
        line(g, '#4a3a34', 6, [[10, 160], [22, 122, 46, 112], [70, 102, 66, 70], [64, 52, 82, 40]]); line(g, '#4a3a34', 4, [[44, 113], [30, 96, 28, 70]]); line(g, '#4a3a34', 3, [[66, 86], [84, 84, 90, 72]]);
        for (const [x, y, r] of [[28, 72, 13], [68, 66, 14], [46, 108, 15], [86, 78, 9], [20, 130, 11], [80, 42, 10]].slice(0, n < 2 ? 5 : 6)) blossom(g, x, y, r, n === 3 ? '#e9f0ee' : '#cf2f45', n === 3 ? CRIMSON : '#ffe08a');
        for (const [x, y] of [[56, 92], [30, 94], [74, 54]]) disc(g, x, y, 3.4, '#8e1c30');
    },
    (g, n) => { // cherry: clouds of pale pink
        line(g, '#6b4336', 5, [[94, 160], [82, 126, 50, 118], [26, 110, 12, 88]]);
        const at = [[24, 86, 15], [54, 76, 17], [80, 92, 15], [38, 112, 17], [70, 122, 17], [16, 124, 13], [46, 142, 15], [86, 146, 12]];
        at.forEach(([x, y, r], k) => blossom(g, x, n > 1 ? y - 6 + (k % 2) * 6 : y, r, k % 3 ? '#f3a5ba' : '#f9c9d6', '#b23358', true));
        for (const [x, y] of [[10, 104], [62, 100], [92, 112]]) leaf(g, x, y, 13, 0.7, '#8a5a3a');
    },
    (g, n) => { // wisteria: hanging clusters
        line(g, '#5a4638', 4, [[0, 14], [40, 4, 100, 18]]);
        for (const [x, len] of [[[20, 9], [46, 12], [74, 8]], [[18, 11], [48, 8], [78, 12]], [[24, 13], [54, 9], [80, 11]], [[16, 8], [44, 11], [76, 13]]][n]) {
            line(g, '#5a7d4a', 2, [[x, 12], [x, 22 + len * 9]]);
            for (let k = 0; k < len; k++) { const w = 11 * (1 - k / (len + 2)), y = 26 + k * 9.4; for (const q of [-1, 0, 1]) disc(g, x + q * w * 0.8, y + Math.abs(q) * -2, w * 0.5, ['#7b5bb0', '#9a7fc8', '#5f4596'][(k + q + 3) % 3]); }
        }
        for (const [x, a] of [[8, 0.7], [34, 1], [62, 0.6], [88, 1.2]]) for (const q of [-0.5, 0, 0.5]) leaf(g, x, 14, 17, a + q, LEAF, 0.28);
    },
    (g, n) => { // iris: blades and purple flowers standing in water
        for (let k = 0; k < 9; k++) { const x = 8 + k * 10.5, top = 66 + (k * 37 + n * 23) % 40; shape(g, k % 2 ? LEAF : '#3f8558', [[x - 4, 160], [x - 3, 110, x + (k % 3 - 1) * 6, top], [x + 4, 118, x + 4, 160]]); }
        for (const [x, y] of [[[30, 74], [72, 92]], [[70, 72], [28, 98]], [[34, 62], [74, 84]], [[64, 64], [26, 88]]][n]) {
            line(g, '#3f7a4c', 3, [[x, y], [x, 156]]);
            for (const [a, r] of [[0.5, 17], [Math.PI - 0.5, 17], [Math.PI / 2, 15]]) leaf(g, x, y, r, a, '#6a3fa0', 0.5);
            leaf(g, x, y, 17, -Math.PI / 2, '#8a5fc0', 0.45); leaf(g, x, y, 14, -Math.PI / 2 - 0.7, '#7a4fb0', 0.4); leaf(g, x, y, 14, -Math.PI / 2 + 0.7, '#7a4fb0', 0.4);
            oval(g, x, y + 5, 2.2, 5, 0, '#f4d24a');
        }
        g.fillStyle = '#7fb0c4'; g.fillRect(0, 150, 100, 10);
    },
    (g, n) => { // peony: big ruffled heads
        for (const [x, y, a] of [[20, 118, 2.4], [84, 116, 0.6], [50, 148, 1.6], [16, 82, 3.3], [88, 82, -0.3]]) for (const q of [-0.45, 0.45]) leaf(g, 50 + (x - 50) * 0.5, 100 + (y - 100) * 0.5, 40, a + q, q > 0 ? LEAF : '#3f8558', 0.3);
        for (const [x, y, r] of [[[50, 96, 27]], [[50, 92, 26]], [[34, 82, 20], [66, 122, 22]], [[66, 80, 21], [34, 120, 21]]][n]) {
            for (let k = 0; k < 9; k++) { const a = k * 0.698; disc(g, x + Math.cos(a) * r * 0.72, y + Math.sin(a) * r * 0.72, r * 0.4, k % 2 ? '#c5263f' : '#d9405a'); }
            for (let k = 0; k < 6; k++) { const a = k * 1.047 + 0.4; disc(g, x + Math.cos(a) * r * 0.36, y + Math.sin(a) * r * 0.36, r * 0.33, k % 2 ? '#e4637a' : '#d03350'); }
            disc(g, x, y, r * 0.2, '#f7cf5a');
        }
    },
    (g, n) => { // bush clover: long arching sprays of small leaves
        for (const [x0, x1, y1] of [[[10, 88, 44], [30, 96, 88], [50, 12, 62]], [[90, 10, 50], [66, 6, 96], [50, 92, 74]], [[20, 90, 58], [60, 10, 44], [40, 94, 108]], [[80, 12, 58], [40, 92, 46], [60, 6, 108]]][n]) {
            line(g, '#6b5a3a', 1.8, [[x0, 160], [x0 + (x1 - x0) * 0.2, y1, x1, y1]]);
            for (let k = 2; k < 11; k++) { const t = k / 10, x = (1 - t) ** 2 * x0 + 2 * t * (1 - t) * (x0 + (x1 - x0) * 0.2) + t * t * x1, y = (1 - t) ** 2 * 160 + 2 * t * (1 - t) * y1 + t * t * y1; for (const q of [-1, 1]) oval(g, x + q * 5, y + q * 3, 5, 3.2, q * 0.6, k % 3 ? (q > 0 ? '#4c8a55' : LEAF) : '#c23a68'); }
        }
    },
    (g, n) => { // pampas grass: a bare hill
        shape(g, '#2b2a2c', [[0, 118], [50, 74 + n * 3, 100, 112], [100, 160], [0, 160]]);
        for (let k = 0; k < 17; k++) { const x = k * 6.2, y = 116 - Math.sin(x / 100 * Math.PI) * 20 + n; line(g, '#ece2c8', 1.1, [[x, y + 6], [x + 2, y - 4, x + 7, y - 9]]); }
        for (let k = 0; k < 12; k++) line(g, 'rgba(236,226,200,0.35)', 0.9, [[k * 9, 152], [k * 9 + 3, 140, k * 9 + 8, 134]]);
    },
    (g, n) => { // chrysanthemum
        for (const [x, y, a] of [[50, 120, 0.5], [50, 122, 2.6], [44, 100, 3.6], [58, 98, -0.4], [50, 134, 1.6]]) leaf(g, x, y, 36, a, LEAF, 0.4);
        const at = [[[34, 92, 22], [68, 120, 22]], [[66, 88, 22], [34, 122, 21]], [[34, 78, 20], [68, 104, 21], [34, 136, 17]], [[66, 76, 20], [32, 106, 21], [68, 136, 17]]][n];
        at.forEach(([x, y, r], k) => mum(g, x, y, r, k % 2 ? '#d8432f' : '#f2bd2c', k % 2 ? '#f6cf55' : '#b5641a'));
    },
    (g, n) => { // maple
        line(g, '#5a4034', 3, [[100, 40], [66, 70, 50, 104], [40, 130, 12, 150]]);
        [[26, 74, 17], [62, 64, 18], [82, 96, 16], [42, 106, 19], [76, 134, 17], [20, 136, 15]].forEach(([x, y, r], k) => maple(g, x, y + (n > 1 ? 4 : 0), r, ['#d8432f', '#e8842c', '#b5282a', '#f0a637'][(k + n) % 4], (k * 1.3 + n) % 2 - 1));
    },
    (g, n) => { // willow: long strands from above
        for (let k = 0; k < 7; k++) {
            const x = 6 + k * 15, len = 84 + (k * 41 + n * 17) % 60, bend = (k % 2 ? 7 : -7);
            line(g, '#4a6b3a', 1.6, [[x, 0], [x + bend, len / 2, x, len]]);
            for (let y = 10; y < len; y += 11) for (const q of [-1, 1]) leaf(g, x + bend * 2 * (y / len) * (1 - y / len), y, 10, Math.PI / 2 + q * 0.6, k % 2 ? '#5d8a48' : '#3f6f3c', 0.24);
        }
    },
    (g, n) => { // paulownia: broad leaves with upright flowers
        for (const [x, y, a, len] of [[50, 128, 2.7, 44], [50, 128, 0.44, 44], [50, 126, 1.57, 34]]) leaf(g, x, y, len, a, n === 1 ? '#c9982c' : DEEP, 0.55);
        for (const [x, top] of [[28, 86], [50, 62], [72, 86]]) { line(g, '#4a6b3a', 2.4, [[x, 128], [x, top]]); for (let k = 0; k < (x === 50 ? 6 : 4); k++) for (const q of [-1, 1]) oval(g, x + q * 5.5, top + 5 + k * 8.5, 5, 3.6, q * 0.5, k % 2 ? '#8a5fc0' : '#6a3fa0'); disc(g, x, top, 4, '#a887d8'); }
    },
];

// ── What some cards also show ───────────────────────────────────────

const extra = {
    1: g => { // the crane before the sun
        disc(g, 68, 38, 21, CRIMSON);
        shape(g, '#f8f6ee', [[20, 98], [30, 76, 52, 78], [72, 80, 84, 98], [66, 104, 52, 108], [30, 112, 20, 98]]);
        shape(g, INK, [[70, 88], [90, 92, 94, 108], [80, 108, 66, 102]]);
        line(g, '#f8f6ee', 6, [[30, 90], [16, 70, 28, 52], [32, 46, 36, 46]]); line(g, INK, 2.4, [[27, 80], [20, 66, 27, 56]]);
        disc(g, 35, 45, 5, '#f8f6ee'); disc(g, 35, 41.5, 3, CRIMSON); disc(g, 37, 45, 0.9, INK); shape(g, '#6b6a5a', [[39, 43], [52, 47], [39, 48]]);
        line(g, INK, 2, [[48, 106], [46, 134]]); line(g, INK, 2, [[56, 106], [58, 134]]);
    },
    5: g => bird(g, 52, 40, 1.15, '#7d9a3f', '#54702a'),
    9: g => { // the curtain round the picnic
        for (let k = 0; k < 6; k++) { g.fillStyle = k % 2 ? '#f6f1e4' : CRIMSON; g.beginPath(); g.moveTo(k * 17, 112 + Math.sin(k) * 3); g.lineTo(k * 17 + 17, 112 + Math.sin(k + 1) * 3); g.lineTo(k * 17 + 17, 160); g.lineTo(k * 17, 160); g.fill(); }
        line(g, '#5a3f88', 5, [[0, 112], [50, 119, 100, 111]]); for (const x of [20, 50, 80]) { disc(g, x, 134, 7.5, '#5a3f88'); blossom(g, x, 134, 6, '#f6f1e4', '#5a3f88'); }
    },
    13: g => { disc(g, 72, 118, 15, CRIMSON); disc(g, 66, 113, 14, '#f4ead3'); bird(g, 40, 128, 1.1, '#6d6a58', '#3b3a34', -1); shape(g, '#4d4a40', [[34, 124], [30, 104, 14, 98], [24, 118, 44, 130]]); },
    17: g => { for (const [x, y] of [[-4, 140], [30, 128], [62, 140]]) { g.save(); g.translate(x, y); g.rotate(x === 30 ? 0.24 : -0.2); g.fillStyle = '#b07a3c'; g.fillRect(0, 0, 42, 11); line(g, '#6b4522', 1.4, [[0, 5.5], [42, 5.5]]); g.restore(); } for (const x of [14, 50, 86]) line(g, '#6b4522', 4, [[x, 134], [x, 160]]); },
    21: g => { for (const [x, y, s, c, t] of [[34, 42, 1.05, GOLD, -0.35], [70, 58, 0.85, '#e8842c', 0.4]]) { g.save(); g.translate(x, y); g.rotate(t); g.scale(s, s); for (const q of [-1, 1]) { oval(g, q * 10, -6, 11, 8, q * -0.6, c); oval(g, q * 8, 7, 7, 6, q * 0.5, '#d8432f'); disc(g, q * 12, -7, 2.8, '#6a3fa0'); } oval(g, 0, 0, 2, 10, 0, INK); line(g, INK, 1, [[0, -9], [-4, -17]]); line(g, INK, 1, [[0, -9], [4, -17]]); g.restore(); } },
    25: g => { // the boar
        shape(g, '#6d4a34', [[14, 130], [20, 108, 46, 106], [76, 102, 88, 122], [92, 138, 82, 146], [30, 148], [18, 146, 14, 130]]);
        for (let k = 0; k < 9; k++) line(g, '#3a261a', 1.8, [[34 + k * 6, 107 - (k % 2)], [36 + k * 6, 98]]);
        shape(g, '#f4ead3', [[16, 136], [10, 128], [20, 131]]); disc(g, 27, 124, 1.8, INK); shape(g, '#4a3022', [[34, 112], [38, 102], [44, 112]]); for (const x of [32, 44, 68, 78]) line(g, '#3a261a', 5, [[x, 144], [x, 153]]);
    },
    29: g => { g.fillStyle = CRIMSON; g.fillRect(0, 0, 100, 82); disc(g, 54, 46, 31, '#fbf6e6'); flower[8](g, 0); },
    30: g => { for (const [x, y, s] of [[30, 34, 0.85], [62, 48, 0.95], [34, 64, 0.8]]) { g.save(); g.translate(x, y); g.scale(s, s); shape(g, '#3b3a40', [[-16, 2], [-2, -4, 16, 2], [0, 8, -16, 2]]); shape(g, '#56555e', [[-4, 0], [4, -18, 16, -18], [10, -6, 6, 2]]); line(g, '#3b3a40', 3, [[-14, 2], [-24, -2]]); shape(g, GOLD, [[-24, -4], [-31, -1], [-24, 1]]); g.restore(); } },
    33: g => { // the cup, with its good wish in gold
        shape(g, CRIMSON, [[14, 30], [50, 36, 86, 30], [80, 58, 58, 62], [58, 70], [42, 70], [42, 62], [20, 58, 14, 30]]);
        oval(g, 50, 30, 36, 8, 0, '#8e1c22'); oval(g, 50, 31, 30, 5.5, 0, '#f3d98f'); for (const x of [36, 50, 64]) blossom(g, x, 48, 5.5, GOLD, CRIMSON);
    },
    37: g => { // the deer, looking back
        shape(g, '#a8683a', [[24, 126], [26, 106, 48, 106], [70, 104, 78, 116], [80, 128, 72, 134], [34, 136]]); line(g, '#a8683a', 10, [[70, 114], [80, 100, 74, 86]]); oval(g, 68, 83, 10, 6.5, 0.15, '#a8683a');
        for (const x of [32, 42, 64, 72]) line(g, '#7d4a26', 4, [[x, 130], [x, 154]]); for (const [x, y] of [[40, 114], [50, 111], [60, 115], [46, 122], [57, 124]]) disc(g, x, y, 2, '#f4e2c4');
        line(g, '#5a3a22', 2.2, [[74, 78], [80, 66, 76, 54]]); line(g, '#5a3a22', 2.2, [[70, 78], [66, 66, 72, 56]]); line(g, '#5a3a22', 1.8, [[78, 66], [86, 60]]); disc(g, 64, 82, 1.2, INK);
    },
    41: g => { // the man in the rain, a stream and a frog
        shape(g, '#5b9ac0', [[100, 60], [76, 90, 92, 118], [98, 140, 74, 160], [100, 160]]);
        shape(g, '#4a4f7a', [[34, 160], [32, 118, 44, 108], [58, 108], [70, 120, 68, 160]]); shape(g, '#7b83b8', [[44, 108], [50, 130], [58, 108]]); disc(g, 51, 99, 8.5, '#f0cfa8'); shape(g, INK, [[43, 97], [44, 87, 52, 88], [61, 90, 59, 99], [52, 92]]);
        shape(g, '#d9a53a', [[14, 86], [30, 56, 52, 56], [74, 56, 88, 86], [70, 80, 52, 84], [32, 80]]); for (const x of [32, 52, 71]) line(g, '#8a5f1c', 1.4, [[52, 57], [x, 82]]); line(g, '#5a3f22', 2.4, [[52, 56], [56, 122]]);
        oval(g, 20, 148, 8, 6, 0, '#5d8a48'); disc(g, 15, 142, 2.6, '#5d8a48'); disc(g, 23, 142, 2.6, '#5d8a48');
    },
    42: g => { shape(g, '#2b3350', [[18, 92], [34, 78, 52, 92], [70, 96, 92, 84], [74, 102], [90, 112], [62, 108], [42, 116, 18, 92]]); shape(g, '#2b3350', [[44, 92], [50, 66, 72, 58], [66, 80, 62, 98]]); shape(g, '#f2bd2c', [[24, 96], [38, 108, 54, 104], [44, 96, 24, 96]]); disc(g, 24, 89, 1.5, '#fff'); shape(g, CRIMSON, [[18, 92], [10, 95], [20, 96]]); },
    44: g => { // the storm
        g.fillStyle = '#7e1f26'; g.fillRect(0, 0, 100, 160); for (let k = 0; k < 4; k++) disc(g, 14 + k * 24, 16 + (k % 2) * 8, 20, '#2b2a30');
        shape(g, '#f2bd2c', [[58, 34], [32, 86], [50, 84], [38, 132], [74, 72], [55, 74], [74, 36]]); line(g, 'rgba(200,215,230,0.5)', 1.5, [[14, 60], [8, 90]]); line(g, 'rgba(200,215,230,0.5)', 1.5, [[86, 70], [80, 100]]); line(g, 'rgba(200,215,230,0.5)', 1.5, [[22, 110], [16, 140]]); line(g, 'rgba(200,215,230,0.5)', 1.5, [[88, 118], [82, 148]]);
    },
    45: g => { // the phoenix
        for (const [x, y, c] of [[92, 20, '#d8432f'], [96, 40, GOLD], [90, 58, '#4c8a55']]) line(g, c, 5, [[50, 46], [72, 24, x, y]]);
        shape(g, GOLD, [[18, 38], [26, 24, 42, 34], [62, 40, 58, 56], [42, 64, 32, 54], [24, 48, 18, 38]]); shape(g, '#d8432f', [[34, 40], [50, 20, 66, 18], [62, 40, 48, 54]]); shape(g, '#e8842c', [[36, 44], [50, 32, 60, 32], [54, 46, 46, 54]]);
        disc(g, 23, 34, 6, GOLD); shape(g, '#8a5f1c', [[18, 33], [8, 38], [19, 39]]); disc(g, 21, 33, 1.4, INK); line(g, CRIMSON, 2.4, [[24, 28], [26, 18, 34, 18]]);
    },
};

function ribbon(g, kind) {
    g.save(); g.translate(50, 62); g.rotate(-0.13);
    const c = kind === 'blue' ? '#4b4fa6' : '#cc2b33';
    g.fillStyle = 'rgba(0,0,0,0.25)'; g.fillRect(-10, -47, 24, 100); g.fillStyle = c; g.fillRect(-12, -50, 24, 100);
    g.strokeStyle = 'rgba(255,240,210,0.55)'; g.lineWidth = 1.2; g.strokeRect(-9.5, -47.5, 19, 95);
    // Brush strokes for the poem, or a crest on the blue ones: kinds differ by more than colour.
    if (kind === 'poetry') for (const [y, q] of [[-36, 3], [-20, -3], [-4, 3], [12, -2], [28, 3]]) { line(g, '#1c1414', 2.6, [[-q, y - 5], [q * 1.8, y, -q * 0.6, y + 6]]); line(g, '#1c1414', 1.9, [[-5, y], [4, y + 1]]); }
    else if (kind === 'blue') for (const y of [-28, 0, 28]) { g.strokeStyle = '#f3e3bf'; g.lineWidth = 1.8; g.beginPath(); g.arc(0, y, 6.5, 0, 7); g.stroke(); disc(g, 0, y, 2.6, '#f3e3bf'); }
    g.restore();
}

export function drawFlowerCard(ctx, card, w, h) {
    const month = Math.floor((card - 1) / 4) + 1, n = (card - 1) % 4, kind = kindOf(card);
    ctx.fillStyle = '#2a1a18'; ctx.fillRect(0, 0, w, h);
    ctx.save(); ctx.beginPath(); ctx.rect(w * 0.045, w * 0.045, w * 0.91, h - w * 0.09); ctx.clip();
    ctx.translate(w * 0.045, w * 0.045); ctx.scale(w * 0.0091, (h - w * 0.09) / 160);
    ctx.fillStyle = '#f4ead3'; ctx.fillRect(0, 0, 100, 160);
    flower[month](ctx, n);
    if (kind === 'poetry' || kind === 'blue' || kind === 'red') ribbon(ctx, kind);
    extra[card]?.(ctx);
    // The month, so that anyone can match the flowers at a glance; gold on the brights.
    disc(ctx, 14, 14, 13, 'rgba(0,0,0,0.3)'); disc(ctx, 13, 13, 12, kind === 'bright' ? GOLD : '#fffaf0');
    text(ctx, `${month}`, 13, 13.8, month > 9 ? 14 : 16, INK, { weight: 800 });
    ctx.restore();
}

/** A plain dark red back, as real flower cards have; how many are left, if it is the pack. */
export function drawFlowerBack(ctx, w, h, left) {
    ctx.fillStyle = '#7d1f22'; ctx.fillRect(0, 0, w, h);
    ctx.strokeStyle = 'rgba(0,0,0,0.25)'; ctx.lineWidth = w * 0.05; ctx.strokeRect(0, 0, w, h);
    if (left === null) return;
    ctx.fillStyle = 'rgba(40,8,10,0.55)'; roundRect(ctx, w * 0.2, h * 0.36, w * 0.6, h * 0.28, w * 0.08); ctx.fill();
    text(ctx, `${left}`, w / 2, h * 0.505, w * 0.36, '#ffe9b0');
}
