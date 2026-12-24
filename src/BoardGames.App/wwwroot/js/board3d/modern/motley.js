// Motley: dark tiles with bright shapes, laid out on a plain cloth. The cells must match MotleyRules.
import { startBoard, speckle, slab, plate, swapPieces, flyIn, sideOf, turned, facing, backPattern } from './kit.js';

const N = 30, AREA = 21, S = 0.52, HANDS = 21 * N, POINTS = 22 * N, HAND = 6, FRESH = 100;
const COLOURS = ['#e8392f', '#f58a1f', '#f7d02c', '#43b54a', '#3d8bf0', '#a052d8'];
const onTable = i => i < AREA * N && i % N < AREA, isHand = i => i >= HANDS && i < HANDS + 24;
const seatOf = i => Math.floor((i - HANDS) / HAND) + 1;

function place(i, state) {
    if (onTable(i)) return [(i % N - (AREA - 1) / 2) * S, ((AREA - 1) / 2 - Math.floor(i / N)) * S];
    if (isHand(i)) { const side = sideOf(seatOf(i), state); return turned(side, ((i - HANDS) % HAND - 2.5) * (side ? 0.72 : 1.05), side ? -6.35 : -6.5); }
    return turned(sideOf(i - POINTS + 1, state), 4.6, -6.45);
}

function build(B, scene, mats, state) {
    const W = 14.6, D = 14.6;
    const board = startBoard(B, scene, mats, {
        name: 'motley', w: W, d: D, res: 72, wood: ['#5b4634', '#33261a', 19], beta: 0.52,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, D * res, '#c9bfa8', 'rgba(80,60,30,0.08)', 'rgba(255,255,255,0.16)', 14000);
            const [x, y] = px(-AREA * S / 2, AREA * S / 2), w = AREA * S * res;
            ctx.fillStyle = 'rgba(255,255,255,0.22)'; ctx.fillRect(x, y, w, w);
            ctx.strokeStyle = 'rgba(90,75,50,0.13)'; ctx.lineWidth = 1.5;
            for (let k = 0; k <= AREA; k++) { const q = k * S * res; ctx.beginPath(); ctx.moveTo(x + q, y); ctx.lineTo(x + q, y + w); ctx.moveTo(x, y + q); ctx.lineTo(x + w, y + q); ctx.stroke(); }
        },
    });
    for (let i = 0; i < POINTS; i++) if (onTable(i)) board.spot(i, ...place(i, state), S * 0.95);
    for (let p = 1; p <= (state.players ?? 2); p++) {
        for (let k = 0; k < HAND; k++) { const i = HANDS + (p - 1) * HAND + k; board.spot(i, ...place(i, state), 0.95); }
        board.spot(POINTS + p - 1, ...place(POINTS + p - 1, state), 1.4);
    }
    return board;
}

/** A shape filling a box two units wide about the middle. */
export function drawShape(ctx, shape) {
    const poly = pts => { ctx.beginPath(); pts.forEach(([x, y]) => ctx.lineTo(x, y)); ctx.closePath(); ctx.fill(); };
    const ring = (n, a, b, turn = 0) => Array.from({ length: n * 2 }, (_, k) => { const r = k % 2 ? b : a, t = turn + k * Math.PI / n; return [Math.sin(t) * r, -Math.cos(t) * r]; });
    if (shape === 0) { ctx.beginPath(); ctx.arc(0, 0, 0.72, 0, 7); ctx.fill(); }
    else if (shape === 1) poly([[-0.64, -0.64], [0.64, -0.64], [0.64, 0.64], [-0.64, 0.64]]);
    else if (shape === 2) poly([[0, -0.92], [0.72, 0], [0, 0.92], [-0.72, 0]]);
    else if (shape === 3) poly(ring(5, 0.95, 0.4));
    else if (shape === 4) for (const [x, y] of [[0, -0.42], [0.42, 0], [0, 0.42], [-0.42, 0], [0, 0]]) { ctx.beginPath(); ctx.arc(x, y, 0.4, 0, 7); ctx.fill(); }
    else { ctx.save(); ctx.rotate(Math.PI / 4); ctx.fillRect(-0.25, -0.88, 0.5, 1.76); ctx.fillRect(-0.88, -0.25, 1.76, 0.5); ctx.restore(); }
}

function piece(f, kind, owner, variant) {
    const [k, a, b, c] = variant.split('|');
    if (k === 'p') return turnedRoot(f, plate(f, owner, a, 'points', { w: 1.5, d: 0.85 }), +b);
    const n = +a, size = +c, tile = n % FRESH;
    const root = f.root(`motley-${variant}`);
    const face = n === 0 ? (ctx, w, h) => backPattern(ctx, w, h, '#3a3f4a')
        : (ctx, w, h) => {
            ctx.fillStyle = '#23252b'; ctx.fillRect(0, 0, w, h);
            ctx.save(); ctx.translate(w / 2, h / 2); ctx.scale(w * 0.4, h * 0.4); ctx.fillStyle = COLOURS[Math.floor((tile - 1) / 6)]; drawShape(ctx, (tile - 1) % 6); ctx.restore();
        };
    slab(f, `motley-${n === 0 ? 'back' : tile}`, { w: size, d: size, h: size * 0.22, body: n > FRESH ? '#f4e7b0' : '#30333b', res: 128 / size, draw: face, gloss: 0.5 }).parent = root;
    root.rotation.y = 0;
    return turnedRoot(f, root, +b);
}

/** Wraps a piece so that it lies turned to its player. */
function turnedRoot(f, node, yaw) {
    if (!yaw) return node;
    const root = f.root('turned');
    node.parent = root; node.rotation.y = yaw;
    return root;
}

export default {
    build, piece, seats: true,
    variant(state, i) {
        const n = state.counts[i] ?? 0;
        if (onTable(i)) return `t|${n}|0|${S * 0.94}`;
        const side = sideOf(isHand(i) ? seatOf(i) : i - POINTS + 1, state), yaw = facing(side).toFixed(3);
        return isHand(i) ? `h|${n}|${yaw}|${side ? 0.64 : 0.92}` : `p|${n}|${side === 2 ? 0 : yaw}`;
    },
    sync(r, state, next) {
        const changed = swapPieces(r, next).filter(([, was, now]) => !(was && now));
        flyIn(r, changed, v => `${+v.split('|')[1] % FRESH}`, { drop: 0.6 });
        return true;
    },
    mark(r, i) { if (isHand(i)) r.ring(i, r.colours.valid, 1.15, 0.05); else r.dot(i, r.colours.valid, S * 0.36, 0.75); },
};
