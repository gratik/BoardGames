// Tumbleweed: stacks of discs on a hexagon of desert hexes, tinted for whoever holds the ground.
// The board's shape must match TumbleweedRules: hexes n a side on a 2n × 2n grid of slanted rows.
import { startBoard, speckle, swapPieces, hop, flatText } from './kit.js';

const WIDTH = 9.6, SQ = Math.sqrt(3) / 2;
const shape = size => ({ m: size / 2 - 1, s: WIDTH / (size - 1) });
const inside = (i, size) => { const { m } = shape(size), q = i % size - m, r = Math.floor(i / size) - m; return Math.abs(q) <= m && Math.abs(r) <= m && Math.abs(q + r) <= m; };
const place = (i, size) => { const { m, s } = shape(size), q = i % size - m, r = Math.floor(i / size) - m; return [(q + r / 2) * s, -r * SQ * s]; };

function hexPath(ctx, x, y, r) {
    ctx.beginPath();
    for (let k = 0; k < 6; k++) { const a = Math.PI / 6 + k * Math.PI / 3; ctx.lineTo(x + Math.cos(a) * r, y + Math.sin(a) * r); }
    ctx.closePath();
}

function build(B, scene, mats, state) {
    const size = state.size, { s } = shape(size), W = 10.6, D = 9.4;
    const board = startBoard(B, scene, mats, {
        name: `tumbleweed-${size}`, w: W, d: D, res: 100, wood: ['#7a4a2a', '#43260f', 11], beta: 0.62,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, D * res, '#c98d55', 'rgba(90,45,15,0.14)', 'rgba(255,225,170,0.12)', 14000);
            for (let i = 0; i < size * size; i++) {
                if (!inside(i, size)) continue;
                const [x, y] = px(...place(i, size));
                hexPath(ctx, x, y, s * res / Math.sqrt(3) * 0.95);
                ctx.fillStyle = ['#ecd2a0', '#e6c892', '#f0d9ab'][((i % size) + 2 * Math.floor(i / size)) % 3]; ctx.fill();
                ctx.strokeStyle = 'rgba(120,70,30,0.45)'; ctx.lineWidth = 2; ctx.stroke();
            }
        },
    });
    board.markScale = s;
    for (let i = 0; i < size * size; i++) if (inside(i, size)) board.spot(i, ...place(i, size), s * 0.84);
    return board;
}

function piece(f, kind, owner, variant) {
    const [n, s] = variant.split('|').map(Number), root = f.root(`stack-${owner}-${variant}`);
    const hex = owner ? f.ownerHex(owner) : '#8f8a80', mat = f.mats.plastic(hex, { gloss: 0.6 }), h = s * 0.15;
    for (let k = 0; k < n; k++) f.lathe('disc', [[0, 0], [0.38, 0], [0.4, 0.02], [0.4, 0.12], [0.38, 0.14], [0, 0.14]].map(([r, y]) => [r * s, y * s]), mat, root).position.y = k * h;
    const label = flatText(f, `height-${n}-${s}`, `${n}`, { w: s * 0.7, d: s * 0.7, size: s * 0.5, colour: '#ffffff', res: 160 });
    label.position.y = n * h + 0.002; label.parent = root;
    return root;
}

function sync(r, state, next) {
    const placed = swapPieces(r, next).filter(([, , now]) => now);
    if (placed.length === 1) {
        const [i, , now] = placed[0], end = r.cellPos(i);
        hop(r, now.node, end.add(new r.B.Vector3(0, 0.8, 0)), end, { height: 0 });
    }
    return true;
}

export default {
    build, piece, sync,
    variant: (state, i) => `${state.counts[i] ?? 0}|${shape(state.size).s.toFixed(4)}`,
    mark(r, i, state) {
        const s = r.board.markScale, n = state.counts[i] ?? 0;
        if (n) r.ring(i, r.colours.valid, s * 0.86, 0.04).position.y += 0.02;
        else r.dot(i, r.colours.valid, s * 0.2, 0.55);
    },
    lastMove: 'ring',
};
