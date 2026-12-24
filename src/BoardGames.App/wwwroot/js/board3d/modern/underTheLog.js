// Under the Log: small creatures on six-sided tiles, on a forest floor with no board at all.
// The field, the hands and how piles are kept must match UnderTheLogRules.
import { startBoard, speckle, swapPieces, hop, flatText } from './kit.js';

const N = 15, FIELD = 13, S = 0.8, HANDS = 13, H = 0.2, KINDS = 8;
const isHex = i => i < N * HANDS && i % N < FIELD;
const place = i => {
    const r = Math.floor(i / N), c = i % N;
    if (isHex(i)) return [(c + (r % 2) / 2 - 6.25) * S, (6 - r) * S * 0.866];
    return [r === HANDS ? -6.5 : 6.5, 3.85 - c * 1.1]; // the tiles left: a column a side
};

function hexPath(ctx, x, y, r) {
    ctx.beginPath();
    for (let k = 0; k < 6; k++) { const a = Math.PI / 6 + k * Math.PI / 3; ctx.lineTo(x + Math.cos(a) * r, y + Math.sin(a) * r); }
    ctx.closePath();
}

function build(B, scene, mats) {
    const W = 14.6, D = 10;
    const board = startBoard(B, scene, mats, {
        name: 'under-the-log', w: W, d: D, res: 80, wood: ['#4b3a26', '#2b2014', 23], thick: 0.4, beta: 0.62,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, D * res, '#5d6b3c', 'rgba(30,24,10,0.16)', 'rgba(190,200,120,0.1)', 16000);
            const leaves = ['#8a6a34', '#7a5528', '#97803f', '#66743a', '#a0693a'];
            for (let k = 0; k < 190; k++) { // fallen leaves
                const x = (k * 7919) % (W * res), y = (k * 104729) % (D * res);
                ctx.save(); ctx.translate(x, y); ctx.rotate(k * 2.4); ctx.globalAlpha = 0.34;
                ctx.fillStyle = leaves[k % 5]; ctx.beginPath(); ctx.ellipse(0, 0, 22 + k % 9, 9 + k % 4, 0, 0, 7); ctx.fill();
                ctx.strokeStyle = 'rgba(50,30,10,0.6)'; ctx.lineWidth = 1.5; ctx.beginPath(); ctx.moveTo(-24, 0); ctx.lineTo(26, 0); ctx.stroke();
                ctx.restore();
            }
            ctx.globalAlpha = 1; ctx.strokeStyle = 'rgba(230, 235, 190, 0.13)'; ctx.lineWidth = 2;
            for (let i = 0; i < N * HANDS; i++) if (isHex(i)) { const [x, y] = px(...place(i)); hexPath(ctx, x, y, S * res / Math.sqrt(3)); ctx.stroke(); }
            for (const x of [-6.5, 6.5]) { // the logs the waiting tiles lie on
                const [a, b] = px(x - 0.62, 4.6);
                ctx.fillStyle = '#6d5030'; ctx.fillRect(a, b, 1.24 * res, 9.2 * res);
                ctx.strokeStyle = 'rgba(35,20,8,0.35)'; ctx.lineWidth = 2;
                for (let q = 1; q < 9; q++) { ctx.beginPath(); for (let t = 0; t <= 20; t++) ctx.lineTo(a + q * 0.14 * res + Math.sin(t * 0.9 + q) * 3, b + t * 0.46 * res); ctx.stroke(); }
            }
        },
    });
    for (let i = 0; i < N * HANDS; i++) if (isHex(i)) board.spot(i, ...place(i), S * 0.84);
    for (let s = 0; s < 2; s++) for (let k = 0; k < KINDS; k++) { const i = (HANDS + s) * N + k; board.spot(i, ...place(i), 1); }
    return board;
}

// ── The creatures, drawn about the middle in a box two units wide ──

function legs(ctx, n, reach, bend) {
    for (let k = 0; k < n; k++) for (const side of [-1, 1]) {
        const y = (k - (n - 1) / 2) * 0.24, out = y * bend;
        ctx.beginPath(); ctx.moveTo(0, y); ctx.lineTo(side * reach * 0.6, y + out * 0.4 - 0.08); ctx.lineTo(side * reach, y + out); ctx.stroke();
    }
}
const blob = (ctx, x, y, rx, ry, fill) => { ctx.fillStyle = fill; ctx.beginPath(); ctx.ellipse(x, y, rx, ry, 0, 0, 7); ctx.fill(); };
const feelers = (ctx, y, w, h) => { for (const s of [-1, 1]) { ctx.beginPath(); ctx.moveTo(s * 0.06, y); ctx.quadraticCurveTo(s * w * 0.4, y - h, s * w, y - h); ctx.stroke(); } };

const CREATURES = [
    ctx => { // snail
        ctx.fillStyle = '#b98d4f'; ctx.beginPath(); ctx.moveTo(-0.66, 0.42); ctx.quadraticCurveTo(0.2, 0.2, 0.44, -0.12); ctx.quadraticCurveTo(0.62, -0.3, 0.72, -0.06); ctx.quadraticCurveTo(0.74, 0.44, 0.3, 0.46); ctx.closePath(); ctx.fill();
        ctx.strokeStyle = '#b98d4f'; ctx.lineWidth = 0.06; ctx.beginPath(); ctx.moveTo(0.52, -0.14); ctx.lineTo(0.48, -0.44); ctx.moveTo(0.64, -0.14); ctx.lineTo(0.74, -0.42); ctx.stroke();
        blob(ctx, -0.1, -0.06, 0.48, 0.46, '#8d3f2b');
        ctx.strokeStyle = '#f3d9a8'; ctx.lineWidth = 0.07; ctx.beginPath();
        for (let t = 0; t < 15; t += 0.3) ctx.lineTo(-0.1 + Math.cos(t) * (0.4 - t * 0.026), -0.06 + Math.sin(t) * (0.38 - t * 0.025));
        ctx.stroke();
    },
    ctx => { // beetle
        ctx.strokeStyle = '#33264a'; ctx.lineWidth = 0.075; legs(ctx, 3, 0.66, 1.6); feelers(ctx, -0.5, 0.36, 0.26);
        blob(ctx, 0, -0.42, 0.24, 0.2, '#33264a'); blob(ctx, 0, 0.1, 0.42, 0.52, '#6b4fa0');
        ctx.strokeStyle = '#33264a'; ctx.lineWidth = 0.05; ctx.beginPath(); ctx.moveTo(0, -0.4); ctx.lineTo(0, 0.62); ctx.stroke();
        blob(ctx, -0.18, -0.1, 0.07, 0.14, 'rgba(255,255,255,0.4)');
    },
    ctx => { // cricket
        ctx.strokeStyle = '#2c6330'; ctx.lineWidth = 0.075; feelers(ctx, -0.5, 0.42, 0.3); legs(ctx, 2, 0.44, 1.4);
        ctx.lineWidth = 0.11; for (const s of [-1, 1]) { ctx.beginPath(); ctx.moveTo(s * 0.12, 0.16); ctx.lineTo(s * 0.52, -0.22); ctx.lineTo(s * 0.62, 0.62); ctx.stroke(); }
        blob(ctx, 0, 0.14, 0.2, 0.56, '#4f9a45'); blob(ctx, 0, -0.42, 0.18, 0.18, '#2c6330');
    },
    ctx => { // spider
        ctx.strokeStyle = '#4a2a16'; ctx.lineWidth = 0.065; legs(ctx, 4, 0.74, 1.7);
        blob(ctx, 0, 0.24, 0.32, 0.36, '#7c4623'); blob(ctx, 0, -0.2, 0.2, 0.2, '#4a2a16');
        ctx.strokeStyle = '#f0d5a5'; ctx.lineWidth = 0.05; ctx.beginPath(); ctx.moveTo(0, 0.04); ctx.lineTo(0, 0.42); ctx.moveTo(-0.13, 0.18); ctx.lineTo(0.13, 0.18); ctx.stroke();
    },
    ctx => { // ant
        ctx.strokeStyle = '#1d4a72'; ctx.lineWidth = 0.065; legs(ctx, 3, 0.6, 1.9); feelers(ctx, -0.52, 0.34, 0.22);
        blob(ctx, 0, -0.44, 0.19, 0.18, '#1d4a72'); blob(ctx, 0, -0.08, 0.14, 0.2, '#2f73ad'); blob(ctx, 0, 0.4, 0.24, 0.32, '#1d4a72');
    },
    ctx => { // ladybird
        ctx.strokeStyle = '#1c1a1a'; ctx.lineWidth = 0.07; legs(ctx, 3, 0.6, 1.6); feelers(ctx, -0.46, 0.28, 0.2);
        blob(ctx, 0, -0.38, 0.26, 0.2, '#1c1a1a'); blob(ctx, 0, 0.1, 0.48, 0.5, '#d8342a');
        ctx.lineWidth = 0.05; ctx.beginPath(); ctx.moveTo(0, -0.38); ctx.lineTo(0, 0.6); ctx.stroke();
        for (const [x, y] of [[0.22, -0.08], [0.28, 0.24], [0.14, 0.42]]) { blob(ctx, x, y, 0.08, 0.08, '#1c1a1a'); blob(ctx, -x, y, 0.08, 0.08, '#1c1a1a'); }
    },
    ctx => { // gnat
        ctx.strokeStyle = '#555b60'; ctx.lineWidth = 0.05; legs(ctx, 3, 0.72, 2.2);
        blob(ctx, -0.32, 0.16, 0.28, 0.13, 'rgba(120,150,170,0.6)'); blob(ctx, 0.32, 0.16, 0.28, 0.13, 'rgba(120,150,170,0.6)');
        blob(ctx, 0, 0.18, 0.11, 0.42, '#7c858b'); blob(ctx, 0, -0.32, 0.15, 0.15, '#3f4549');
        ctx.beginPath(); ctx.moveTo(0, -0.4); ctx.lineTo(0, -0.76); ctx.stroke();
    },
    ctx => { // pillbug
        ctx.strokeStyle = '#3f4a52'; ctx.lineWidth = 0.055; legs(ctx, 6, 0.56, 1.1); feelers(ctx, -0.54, 0.34, 0.2);
        blob(ctx, 0, 0, 0.42, 0.66, '#6f8391');
        ctx.strokeStyle = '#3f4a52'; ctx.lineWidth = 0.05;
        for (let k = -3; k <= 3; k++) { const y = k * 0.17, w = 0.42 * Math.sqrt(Math.max(0, 1 - (y / 0.66) ** 2)); ctx.beginPath(); ctx.moveTo(-w, y); ctx.quadraticCurveTo(0, y + 0.1, w, y); ctx.stroke(); }
        blob(ctx, -0.14, -0.2, 0.07, 0.2, 'rgba(255,255,255,0.35)');
    },
];

/** The most a tile's code can be for the first side; the second side's have RED added. */
const RED = 16;

/** One tile: a hexagon in its side's colour with a pale face and its creature. */
function tile(f, parent, code, y, size = S) {
    const B = f.B, kind = (code & 15) - 1, hex = f.ownerHex(code > RED ? 2 : 1), d = size * 1.1;
    const body = B.MeshBuilder.CreateCylinder('hex-tile', { diameter: d, height: H, tessellation: 6 }, f.scene);
    body.rotation.y = Math.PI / 6; body.position.y = y + H / 2; body.material = f.mats.plastic(hex, { gloss: 0.6 }); body.parent = parent;
    const face = B.MeshBuilder.CreateGround('hex-face', { width: d, height: d }, f.scene);
    face.position.y = y + H + 0.004; face.parent = parent;
    face.material = f.mats.canvas(`creature-${kind}`, 192, 192, (ctx, w) => {
        ctx.clearRect(0, 0, w, w);
        hexPath(ctx, w / 2, w / 2, w * 0.42); ctx.fillStyle = '#f6efdc'; ctx.fill();
        ctx.save(); ctx.translate(w / 2, w / 2); ctx.scale(w * 0.36, w * 0.36); ctx.lineCap = 'round'; ctx.lineJoin = 'round';
        CREATURES[kind](ctx);
        ctx.restore();
    }, { alpha: true, gloss: 0.3 });
}

/** A pile's tiles from the bottom, as kind + 1 (+ RED). On the board a pillbug is 8, and bit 28 says it is the second side's. */
const layers = pile => {
    const out = [], red = pile & (1 << 28);
    for (let p = pile & 0xfffffff; p; p >>>= 4) { const t = p & 15; out.push(t === 8 ? 8 + (red ? RED : 0) : (t & 7) + (t & 8 ? RED : 0)); }
    return out;
};

function piece(f, kind, owner, variant) {
    const [k, a, b] = variant.split('|');
    const root = f.root(`creature-${variant}`);
    if (k === 'f') { layers(+a).forEach((t, n) => tile(f, root, t, n * (H + 0.012))); return root; }
    for (let n = 0; n < +b; n++) tile(f, root, +a, n * (H * 0.62), S * 0.95);
    if (+b > 1) { const t = flatText(f, `left-${b}`, `×${b}`, { w: 0.7, d: 0.44, size: 0.36, colour: '#fff1cf' }); t.parent = root; t.position.set(+a > RED ? -0.84 : 0.84, 0.01, 0); }
    return root;
}

/** A creature hops to its new place, from the log or from where it was. */
function sync(r, state, next) {
    const changed = swapPieces(r, next).filter(([i]) => isHex(i));
    const grew = changed.filter(([i, was, now]) => now && layers(+now.variant.split('|')[1]).length > (was ? layers(+was.variant.split('|')[1]).length : 0));
    if (grew.length !== 1) return true; // a new game, a step back, or the group moved to the middle
    const [to, was, now] = grew[0], tiles = now.node.getChildMeshes(true), top = tiles.slice(-2);
    const code = layers(+now.variant.split('|')[1]).at(-1);
    const left = changed.find(([i, before]) => i !== to && before);
    const start = left ? r.cellPos(left[0]) : r.cellPos((HANDS + (code > RED ? 1 : 0)) * N + (code & 15) - 1);
    const mover = new r.B.TransformNode('hopper', r.scene);
    mover.parent = now.node;
    for (const m of top) m.parent = mover;
    const lift = left ? 0 : 0.2;
    hop(r, mover, start.subtract(r.cellPos(to)).add(new r.B.Vector3(0, lift, 0)), r.B.Vector3.Zero(), { height: was ? 0.9 : 0.6 });
    return true;
}

export default {
    build, piece, sync,
    variant: (state, i) => isHex(i) ? `f|${state.counts[i] ?? 0}` : `h|${(i % N) + 1 + (i >= (HANDS + 1) * N ? RED : 0)}|${state.counts[i] ?? 0}`,
    mark(r, i, state) {
        if (!isHex(i)) { r.ring(i, r.colours.valid, 1.02, 0.05); return; }
        r.dot(i, r.colours.valid, 0.24, 0.85).position.y += layers(state.counts[i] ?? 0).length * (H + 0.012);
    },
};
