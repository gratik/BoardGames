// Clatter: marbles in a glass tube, held up by sticks. The cells must match ClatterRules.
import { swapPieces, text } from './kit.js';
import { shapes, fly, drop, extra } from './toys.js';

const N = 25, HIGH = 10, STICKS = 10 * N, TRAYS = 12 * N, PICKED = TRAYS + 10, U = 0.52, FLOOR = 0.75;
const LAYERS = ['#e5533d', '#f2b530', '#3f9d58', '#3a7fc4', '#a457b8', '#f08a3c'], GLASS = ['#d8413f', '#2f7fd6', '#38a05a', '#f0b429', '#8e4fc0', '#e97a2b', '#2bb3b0', '#e05a94'];
const isTube = i => i < STICKS, isStick = i => i >= STICKS && i < TRAYS && i % N < 15;
const stickOf = i => (Math.floor(i / N) - 10) * 15 + i % N;
const across = stick => Math.floor(stick / 5) % 2 === 0; // even layers run from left to right
const levelY = l => FLOOR + 0.3 + l * U;
const marbleAt = i => { const c = i % N; return [(c % 5 - 2) * U, levelY(HIGH - 1 - Math.floor(i / N)), (Math.floor(c / 5) - 2) * U]; };
const trayAt = (p, n) => (n === 2 ? [[-2.9, -1.7], [2.9, -1.7]] : [[-2.9, -1.7], [2.9, -1.7], [-2.9, 1.7], [2.9, 1.7]])[p];

function build(B, scene, mats, s) {
    const root = new B.TransformNode('board', scene), cells = new Map(), kit = shapes({ B, scene, mats }, root), n = s.players ?? 2;
    const fixed = m => { m.isPickable = false; m.receiveShadows = true; return m; };
    fixed(kit.box(8.4, 0.16, 5.6, mats.wood('clatter-table', '#8a5a34', '#5a3618', 12, 0.35), [0, -0.09, 0]));
    // The stand, the glass and its two collars.
    fixed(kit.rod(1.85, 0.2, '#27476b', [0, 0.1, 0])); fixed(kit.rod(1.62, 0.5, '#2f5682', [0, 0.4, 0], [0, 0, 0], 1.5));
    const top = levelY(HIGH - 1) + 0.35, glass = kit.rod(1.5, top - 0.6, mats.plastic('#d8ecf7', { gloss: 1, alpha: 0.16 }), [0, (top + 0.6) / 2, 0]);
    glass.isPickable = false; glass.material.backFaceCulling = true;
    for (const [y, d] of [[0.68, 3.05], [levelY((s.variant === 1 ? 4 : 6)) - 0.18, 3.02], [top, 3.02]]) fixed(kit.ring(d, 0.11, '#27476b', [0, y, 0]));
    for (let i = 0; i < STICKS; i++) cells.set(i, { pos: new B.Vector3(...marbleAt(i)) });
    for (let st = 0; st < (s.variant === 1 ? 20 : 30); st++) {
        const i = STICKS + Math.floor(st / 15) * N + st % 15, layer = Math.floor(st / 5), off = (st % 5 - 2) * U, along = across(st);
        const pos = new B.Vector3(along ? 0 : off, levelY(layer) - U / 2 - 0.02, along ? off : 0);
        const pick = B.MeshBuilder.CreateBox(`clatter-pick-${i}`, { width: along ? 4.6 : 0.2, height: 0.22, depth: along ? 0.2 : 4.6 }, scene);
        pick.position.copyFrom(pos); pick.isVisible = false; pick.metadata = { cell: i }; pick.parent = root;
        cells.set(i, { pos, pick });
    }
    for (let p = 0; p < n; p++) { const [x, z] = trayAt(p, n); cells.set(TRAYS + p, { pos: new B.Vector3(x, 0, z) }); }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2 + 0.42, beta: 1.14 }, markerLift: 0.02, hoverSize: 0.01 };
}

const ball = (kit, f, m, at, size = U * 0.97) => kit.ball(size, f.mats.marbled(GLASS[m % GLASS.length], 3 + m % 4), at);

function piece(f, kind, owner, variant) {
    const [k, a, b] = variant.split('|'), root = f.root(`clatter-${variant}`), kit = shapes(f, root);
    if (k === 'marble') {
        ball(kit, f, +a, [0, 0, 0]);
        if (b === '1') kit.ring(U * 1.02, 0.045, f.mats.plastic('#fff6c8', { emissive: 0.9 }));
        root.metadata = { passClicks: true };
        return root;
    }
    if (k === 'stick') {
        const st = +a, along = across(st), out = b === '1' ? 0.55 : 0, turn = along ? [0, 0, Math.PI / 2] : [Math.PI / 2, 0, 0], shift = v => along ? [-v, 0, 0] : [0, 0, -v];
        const mat = b === '1' ? f.mats.plastic('#fff3b0', { emissive: 0.55 }) : LAYERS[Math.floor(st / 5)];
        kit.rod(0.055, 4.2, mat, shift(out), turn);
        for (const e of [-2.1, 2.1]) kit.ball(0.17, mat, shift(out + e));
        return root;
    }
    // A tray in the player's colour with what they have caught in it.
    const n = +a, hex = f.ownerHex(owner);
    kit.box(1.9, 0.06, 1.7, hex, [0, 0.03, 0]);
    for (const x of [-0.95, 0.95]) kit.box(0.08, 0.3, 1.7, hex, [x, 0.15, 0]);
    for (const z of [-0.85, 0.85]) kit.box(1.9, 0.3, 0.08, hex, [0, 0.15, z]);
    for (let m = 0; m < n; m++) ball(kit, f, m * 5 + owner, [(m % 6 - 2.5) * 0.29, 0.2 + Math.floor(m / 24) * 0.26, 0.58 - Math.floor(m / 6) % 4 * 0.29], 0.28);
    kit.flat(1.2, 0.5, f.mats.canvas(`clatter-tray-${n}-${hex}`, 240, 100, ctx => { ctx.fillStyle = '#fffaf0'; ctx.fillRect(0, 0, 240, 100); text(ctx, `${n} caught`, 120, 54, 46, '#2a2016', { font: 'system-ui, sans-serif' }); }, { emissive: 0.15 }), [0, 0.22, -1.08], [-0.5, 0, 0]);
    return root;
}

/** Whether a marble lies straight on the stick picked. */
function restsOnPicked(s, i) {
    const p = (s.counts[PICKED] ?? 0) - 1;
    if (p < 0) return false;
    const st = stickOf(p), level = HIGH - 1 - Math.floor(i / N), c = i % N;
    return level === Math.floor(st / 5) && (across(st) ? Math.floor(c / 5) : c % 5) === st % 5;
}

export default {
    build, piece,
    variant(s, i) {
        if (isTube(i)) return `marble|${s.counts[i]}|${restsOnPicked(s, i) ? 1 : 0}`;
        return isStick(i) ? `stick|${stickOf(i)}|${s.counts[PICKED] === i + 1 ? 1 : 0}` : `tray|${s.counts[i] ?? 0}`;
    },
    sync(r, s, next) {
        const V = r.B.Vector3, id = v => +v.split('|')[1], was = new Map(), wait = r.pace * 0.7;
        for (const [i, e] of r.pieces) if (isTube(i)) was.set(id(e.variant), i);
        const filled = was.size === 0, sticks = [...r.pieces].filter(([i]) => isStick(i) && !next.has(i));
        const animate = r.gfx.animations;
        for (const [i, e] of sticks) {
            // The stick slides right out of the tube.
            const node = animate && extra(r, 'Rook', 0, e.variant, r.cellPos(i));
            if (node) fly(r, node, r.cellPos(i), r.cellPos(i).add(across(stickOf(i)) ? new V(-4.6, 0, 0) : new V(0, 0, -4.6)), { height: 0, slow: 1.1, sound: 'land', done: () => node.dispose(false, false) });
        }
        swapPieces(r, next);
        if (!animate) return true;
        const still = new Set();
        let k = 0;
        for (const [i, e] of r.pieces) {
            if (!isTube(i)) continue;
            const m = id(e.variant), from = was.get(m), end = r.cellPos(i);
            still.add(m);
            if (from === i) continue;
            const start = from === undefined ? end.add(new V(0, 4 + k * 0.12, 0)) : r.cellPos(from);
            drop(r, e, start, end, { delay: filled ? k++ * 25 : wait + Math.floor(from / N) * 18, time: 200 + 130 * Math.sqrt(start.y - end.y), sound: 'seed' });
        }
        if (filled) return true;
        // Whatever isn't in the tube any more came out at the bottom.
        for (const [m, i] of was) {
            if (still.has(m)) continue;
            const start = r.cellPos(i), node = extra(r, 'Pawn', 0, `marble|${m}|0`, start);
            if (node) drop(r, node, start, new V(start.x * 0.9, 0.5, start.z * 0.9), { delay: wait + k++ * 70, time: 240 + 140 * Math.sqrt(start.y), sound: 'capture', keep: false });
        }
        return true;
    },
    mark() { },
};
