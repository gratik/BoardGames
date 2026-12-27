// Clatter: marbles in a glass tube, held up by sticks. The cells must match ClatterRules.
import { swapPieces, text } from './kit.js';
import { shapes, fly, drop, extra, nearest } from './toys.js';
import { TUBE, fall, touches } from './clatterTube.js';

// U is a marble's width on the table; END is how far a stick reaches from the middle of the tube.
const N = 25, MARBLES = 24, STICKS = 3 * N, TRAYS = 5 * N, PICKED = TRAYS + 10, U = 0.62, FLOOR = 0.95, END = 2.65;
const LAYERS = ['#e5533d', '#f2b530', '#3f9d58', '#3a7fc4', '#a457b8', '#f08a3c'], GLASS = ['#d8413f', '#2f7fd6', '#38a05a', '#f0b429', '#8e4fc0', '#e97a2b', '#2bb3b0', '#e05a94'];
const isTube = i => i < MARBLES, isStick = i => i >= STICKS && i < TRAYS && i % N < 15;
const stickOf = i => (Math.floor(i / N) - 3) * 15 + i % N;
const across = stick => Math.floor(stick / TUBE.lines) % 2 === 0; // even layers run from left to right
const levelY = l => FLOOR + l * U;
/** Where marble i lies, in the rules' lengths, and on the table. */
const placeOf = (s, i) => [i, N + i, 2 * N + i].map(c => ((s.counts[c] ?? 0) - TUBE.zero) / TUBE.scale);
const onTable = (B, [x, y, z]) => new B.Vector3(x * U, levelY(y), z * U);
const trayAt = (p, n) => (n === 2 ? [[-2.75, -1.75], [2.75, -1.75]] : [[-3.5, -1.6], [3.5, -1.6], [-2.75, 1.75], [2.75, 1.75]])[p];

function build(B, scene, mats, s) {
    const root = new B.TransformNode('board', scene), cells = new Map(), kit = shapes({ B, scene, mats }, root), n = s.players ?? 2;
    const fixed = m => { m.isPickable = false; m.receiveShadows = true; return m; };
    fixed(kit.box(8, 0.16, 5.8, mats.wood('clatter-table', '#8a5a34', '#5a3618', 12, 0.35), [0, -0.09, 0]));
    // The stand, the glass and its two collars.
    const wide = TUBE.glass * U + 0.03, top = levelY(s.variant % 2 === 1 ? 6.4 : 8), low = levelY(-0.75);
    fixed(kit.rod(wide + 0.35, 0.2, '#27476b', [0, 0.1, 0])); fixed(kit.rod(wide + 0.12, low - 0.1, '#2f5682', [0, low / 2 + 0.1, 0], [0, 0, 0], wide));
    const glass = kit.rod(wide, top - low, mats.plastic('#d8ecf7', { gloss: 1, alpha: 0.13 }), [0, (top + low) / 2, 0]);
    glass.isPickable = false; glass.material.backFaceCulling = true;
    for (const y of [low, top]) fixed(kit.ring(wide * 2, 0.11, '#27476b', [0, y, 0]));
    for (let i = 0; i < MARBLES; i++) cells.set(i, { pos: onTable(B, placeOf(s, i)) });
    for (let st = 0; st < (s.variant % 2 === 1 ? 20 : 30); st++) {
        const i = STICKS + Math.floor(st / 15) * N + st % 15, off = (st % 5 - 2) * U, along = across(st);
        cells.set(i, { pos: new B.Vector3(along ? 0 : off, levelY(Math.floor(st / 5)), along ? off : 0) });
    }
    for (let p = 0; p < n; p++) { const [x, z] = trayAt(p, n); cells.set(TRAYS + p, { pos: new B.Vector3(x, 0, z) }); }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2 + 0.5, beta: 1.12 }, markerLift: 0.02, hoverSize: 0.01 };
}

const ball = (kit, f, m, at, size = U * 0.985) => kit.ball(size, f.mats.marbled(GLASS[m % GLASS.length], 3 + m % 4), at);

function piece(f, kind, owner, variant) {
    const [k, a, b] = variant.split('|'), root = f.root(`clatter-${variant}`), kit = shapes(f, root);
    if (k === 'marble') {
        ball(kit, f, +a, [0, 0, 0]);
        if (b === '1') kit.ring(U * 1.02, 0.045, f.mats.plastic('#fff6c8', { emissive: 0.9 }));
        root.metadata = { passClicks: true };
        return root;
    }
    if (k === 'stick') {
        const st = +a, along = across(st), out = b === '1' ? 0.7 : 0, turn = along ? [0, 0, Math.PI / 2] : [Math.PI / 2, 0, 0], shift = v => along ? [-v, 0, 0] : [0, 0, -v];
        const mat = b === '1' ? f.mats.plastic('#fff3b0', { emissive: 0.55 }) : LAYERS[Math.floor(st / 5)];
        kit.rod(TUBE.stick * U, END * 2, mat, shift(out), turn);
        for (const e of [-END, END]) kit.ball(0.27, mat, shift(out + e));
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

/** Whether a marble lies on the stick picked, or leans on it. */
function restsOnPicked(s, i) {
    const p = (s.counts[PICKED] ?? 0) - 1;
    return p >= 0 && touches(placeOf(s, i), stickOf(p));
}

/** Shows a fall worked out beforehand: the marbles still in end up where the rules say, the others go out at the bottom. */
function show(r, { ids, frames }, nodeOf, endOf) {
    // Falling is shown as fast as it is, but slow rolling isn't worth waiting for: only frames where something has got somewhere.
    const B = r.B, far = (a, b) => a.some((p, k) => !p !== !b[k] || (p && Math.hypot(p[0] - b[k][0], p[1] - b[k][1], p[2] - b[k][2]) > 0.07));
    frames = frames.reduce((kept, f, k) => { if (!kept.length || k === frames.length - 1 || far(f, kept[kept.length - 1])) kept.push(f); return kept; }, []);
    const long = frames.length / 60 * 1000 + 120, out = new Set();
    for (const m of ids) { const e = nodeOf(m); if (e?.node) e.animating = true; }
    const at = t => {
        const f = Math.min(frames.length - 1, Math.floor(t * frames.length));
        ids.forEach((m, k) => {
            const e = nodeOf(m), p = frames[f][k];
            if (!e || out.has(m)) return;
            const end = endOf(m), near = Math.max(0, (t - 0.8) / 0.2);
            if (p) (e.node ?? e).position.copyFrom(end ? B.Vector3.Lerp(onTable(B, p), end, near) : onTable(B, p));
            else { out.add(m); (e.node ?? e).setEnabled(false); r.sfx('capture'); }
        });
    };
    at(0);
    // A marble that hits something hard clicks.
    let clicked = 0;
    r.tweens.add({
        owner: 'fall', delay: r.pace * 0.6, duration: Math.min(3500, long), update: t => {
            at(t);
            const f = Math.floor(t * (frames.length - 1));
            if (f - clicked > 7 && f > 2 && frames[f].some((p, k) => p && frames[f - 2][k] && Math.abs(p[1] - 2 * (frames[f - 1][k]?.[1] ?? p[1]) + frames[f - 2][k][1]) > 0.03)) { clicked = f; r.sfx('seed'); }
        },
        done: () => { for (const m of ids) { const e = nodeOf(m), end = endOf(m); if (!end) e?.dispose(false, false); else if (e) { e.node.position.copyFrom(end); e.animating = false; } } },
    });
}

export default {
    build, piece,
    variant(s, i) {
        if (isTube(i)) return `marble|${i + 1}|${restsOnPicked(s, i) ? 1 : 0}`;
        return isStick(i) ? `stick|${stickOf(i)}|${s.counts[PICKED] === i + 1 ? 1 : 0}` : `tray|${s.counts[i] ?? 0}`;
    },
    sync(r, s, next) {
        const V = r.B.Vector3, animate = r.gfx.animations, before = r._tube, was = new Map();
        for (const [i, e] of r.pieces) if (isTube(i)) was.set(i, { place: before?.get(i), variant: e.variant });
        const sticks = [...r.pieces].filter(([i]) => isStick(i) && !next.has(i)), left = new Set([...next.keys()].filter(isStick).map(stickOf));
        r._tube = new Map();
        for (let i = 0; i < MARBLES; i++) if (next.has(i)) { r._tube.set(i, placeOf(s, i)); r.board.cells.get(i).pos = onTable(r.B, placeOf(s, i)); }
        for (const [i, e] of sticks) {
            // The stick slides right out of the tube.
            const node = animate && extra(r, 'Rook', 0, e.variant, r.cellPos(i));
            if (node) fly(r, node, r.cellPos(i), r.cellPos(i).add(across(stickOf(i)) ? new V(-5.5, 0, 0) : new V(0, 0, -5.5)), { height: 0, slow: 1.1, sound: 'land', done: () => node.dispose(false, false) });
        }
        const moved = [...was].some(([i, w]) => w.place && (!r._tube.has(i) || Math.hypot(...r._tube.get(i).map((v, k) => v - w.place[k])) > 0.01));
        // A fall goes on while the next player thinks, but not into the next fall.
        if (moved || was.size !== r._tube.size) r.tweens.cancelOwner('fall', true);
        const falling = [...r.tweens.active].some(t => t.owner === 'fall');
        swapPieces(r, next);
        if (falling) return true;
        const marbles = [...r.pieces].filter(([i]) => isTube(i));
        for (const [i, e] of marbles) e.node.position.copyFrom(r.cellPos(i));
        if (!animate) return true;
        if (!was.size) {
            // The tube is filled from the top.
            marbles.forEach(([i, e], k) => { const end = r.cellPos(i); drop(r, e, end.add(new V(0, 4 + k * 0.12, 0)), end, { delay: k * 25, time: 480, sound: 'seed' }); });
            return true;
        }
        if (!sticks.length || !moved || [...was.values()].some(w => !w.place)) return true;
        const gone = new Map([...was.keys()].filter(i => !r._tube.has(i)).map(i => [i, extra(r, 'Pawn', 0, `marble|${i + 1}|0`, onTable(r.B, was.get(i).place))]));
        show(r, fall(new Map([...was].map(([i, w]) => [i, w.place])), left), m => r.pieces.get(m) ?? gone.get(m), m => (r._tube.has(m) ? r.cellPos(m) : null));
        return true;
    },
    pick(r) {
        const V = r.B.Vector3, spots = [];
        for (const [i] of r.pieces) {
            if (!isStick(i)) continue;
            const p = r.cellPos(i), way = across(stickOf(i)) ? new V(END, 0, 0) : new V(0, 0, END), a = p.subtract(way), b = p.add(way);
            // The knobs count as nearer than the sticks that cross behind them.
            spots.push([i, [a, b]], [i, [a], 9], [i, [b], 9]);
        }
        return nearest(r, spots);
    },
    /** The stick under the pointer lights up. */
    hover(r, c) {
        r._hotStick?.dispose(false, false);
        r._hotStick = null;
        if (c < 0 || !isStick(c) || !r.clickable.has(c) || !r.pieces.has(c)) return;
        const root = new r.B.TransformNode('clatter-hot', r.scene), kit = shapes({ B: r.B, scene: r.scene, mats: r.mats }, root), st = stickOf(c);
        const mat = r.mats.plastic('#ffffff', { emissive: 0.7 });
        kit.rod(0.085, END * 2, mat, [0, 0, 0], across(st) ? [0, 0, Math.PI / 2] : [Math.PI / 2, 0, 0]);
        for (const e of [-END, END]) kit.ball(0.36, mat, across(st) ? [e, 0, 0] : [0, 0, e]);
        root.getChildMeshes().forEach(m => { m.isPickable = false; });
        root.position.copyFrom(r.cellPos(c));
        r._hotStick = root;
    },
    mark() { },
};
