// Wordweave: wooden letters woven across a cloth. The cells must match WordweaveRules.
import { startBoard, speckle, slab, plate, swapPieces, flyIn, sideOf, turned, facing, backPattern, roundRect, text } from './kit.js';

const N = 30, G = 15, S = 0.68, HANDS = 15 * N, HAND = 7, POINTS = 16 * N, FRESH = 100, BLANK = 27, SIZE = 13.6;
const VALUES = [1, 4, 3, 2, 1, 4, 2, 3, 1, 9, 6, 1, 3, 1, 1, 3, 10, 1, 1, 1, 2, 6, 4, 8, 4, 9];
const onBoard = i => i < G * N && i % N < G, isHand = i => i >= HANDS && i < HANDS + 4 * HAND, seatOf = i => Math.floor((i - HANDS) / HAND) + 1;

function premium(r, c) {
    const a = Math.abs(r - 7), b = Math.abs(c - 7), k = `${Math.max(a, b)},${Math.min(a, b)}`;
    return k === '7,4' ? 'W3' : ['0,0', '4,0', '6,6', '3,3'].includes(k) ? 'W2' : ['5,1', '4,4'].includes(k) ? 'L3' : ['7,0', '2,1', '6,3', '7,7'].includes(k) ? 'L2' : null;
}
const PAINT = { W3: ['#c8553d', '3× word'], W2: ['#e2a04a', '2× word'], L3: ['#3f7f93', '3× letter'], L2: ['#9cc3c4', '2× letter'] };

function place(i, s) {
    if (onBoard(i)) return [(i % N - 7) * S, (7 - Math.floor(i / N)) * S];
    if (isHand(i)) { const side = sideOf(seatOf(i), s); return turned(side, ((i - HANDS) % HAND - 3) * (side ? 0.6 : 0.95), side ? -5.75 : -6.0); }
    return turned(sideOf(i - POINTS + 1, s), 4.8, -6);
}

function build(B, scene, mats, s) {
    const board = startBoard(B, scene, mats, {
        name: 'wordweave', w: SIZE, d: SIZE, res: 84, wood: ['#4d3a2b', '#2f2118', 37], beta: 0.42,
        draw: (ctx, px, res) => {
            speckle(ctx, SIZE * res, SIZE * res, '#7a8f7c', 'rgba(20,40,20,0.12)', 'rgba(255,255,255,0.07)', 16000);
            for (let r = 0; r < G; r++) for (let c = 0; c < G; c++) {
                const [x, y] = px((c - 7) * S - S / 2, (7 - r) * S + S / 2), q = S * res, p = premium(r, c);
                ctx.fillStyle = p ? PAINT[p][0] : '#e9e0cb'; roundRect(ctx, x + 2, y + 2, q - 4, q - 4, 6); ctx.fill();
                if (r === 7 && c === 7) { ctx.fillStyle = 'rgba(255,255,255,0.9)'; ctx.beginPath(); for (let k = 0; k < 16; k++) { const a = k * Math.PI / 8, d = k % 2 ? 9 : 20; ctx.lineTo(x + q / 2 + Math.sin(a) * d, y + q / 2 - Math.cos(a) * d); } ctx.fill(); }
                else if (p) { const [n, w] = PAINT[p][1].split(' '), ink = p === 'L2' ? '#234' : '#fff'; text(ctx, n, x + q / 2, y + q * 0.38, q * 0.36, ink); text(ctx, w, x + q / 2, y + q * 0.72, q * 0.22, ink, { weight: 600 }); }
            }
        },
    });
    for (let i = 0; i < G * N; i++) if (onBoard(i)) board.spot(i, ...place(i, s), S * 0.96);
    for (let p = 1; p <= (s.players ?? 2); p++) {
        for (let k = 0; k < HAND; k++) { const i = HANDS + (p - 1) * HAND + k; board.spot(i, ...place(i, s), 0.88); }
        board.spot(POINTS + p - 1, ...place(POINTS + p - 1, s), 1.3);
    }
    return board;
}

function piece(f, kind, owner, variant) {
    const [k, a, b, c] = variant.split('|'), n = +a, size = +c, root = f.root('letter');
    let node;
    if (k === 'p') node = plate(f, owner, a, 'points', { w: 1.35, d: 0.8 });
    else {
        const tile = n % FRESH, wild = tile >= BLANK, letter = tile === BLANK ? '' : String.fromCharCode(64 + tile % 50);
        node = slab(f, `letter-${n === 0 ? 'back' : tile}-${size}`, {
            w: size, d: size, h: size * 0.2, body: n > FRESH ? '#f6e3a4' : '#cfa873', res: 110 / size, gloss: 0.35,
            draw: n === 0 ? (ctx, w, h) => backPattern(ctx, w, h, '#a57c4c') : (ctx, w, h) => {
                ctx.fillStyle = '#ecd2a2'; ctx.fillRect(0, 0, w, h);
                ctx.strokeStyle = 'rgba(140,95,45,0.22)'; ctx.lineWidth = 2;
                for (let y = 6; y < h; y += 11) { ctx.beginPath(); ctx.moveTo(0, y); ctx.bezierCurveTo(w / 3, y + 5, w * 2 / 3, y - 5, w, y + 2); ctx.stroke(); }
                if (tile === BLANK) { text(ctx, '✦', w / 2, h / 2, h * 0.5, 'rgba(120,80,35,0.6)'); return; }
                text(ctx, letter, w * 0.46, h * 0.48, h * 0.68, wild ? '#a03a2a' : '#2c1d10');
                if (!wild) text(ctx, `${VALUES[tile - 1]}`, w * 0.82, h * 0.82, h * 0.25, '#2c1d10');
            },
        });
    }
    node.parent = root; node.rotation.y = +b;
    return root;
}

export default {
    build, piece, seats: true,
    variant(s, i) {
        const n = s.counts[i] ?? 0;
        if (onBoard(i)) return `t|${n}|0|${S * 0.94}`;
        const side = sideOf(isHand(i) ? seatOf(i) : i - POINTS + 1, s), yaw = facing(side).toFixed(3);
        return isHand(i) ? `t|${n}|${yaw}|${side ? 0.56 : 0.88}` : `p|${n}|${side === 2 ? 0 : yaw}|0`;
    },
    sync(r, s, next) {
        const changed = swapPieces(r, next).filter(([i, was, now]) => i < POINTS && !(was && now));
        flyIn(r, changed, v => `${+v.split('|')[1] % FRESH}`, { drop: 0.5 });
        return true;
    },
    mark(r, i) { if (onBoard(i)) r.dot(i, r.colours.valid, S * 0.4, 0.8); else r.ring(i, r.colours.valid, 1, 0.04); },
};
