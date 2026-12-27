// Grumpy Donkey: a beach donkey and a heap of seaside things. The cells must match GrumpyDonkeyRules.
import { swapPieces, plate, speckle } from './kit.js';
import { shapes, tag, fly, nearest, underPointer, swell } from './toys.js';
import { ease } from '../tween.js';

const N = 16, THINGS = 12, BACK = N, PLATES = 3 * N, OUT = 4 * N, PATIENCE = 5 * N, THING = PATIENCE + 1, PLACE = PATIENCE + 2, BUCKS = PATIENCE + 3;
const WEIGHTS = [0, 1, 1, 2, 2, 3, 3, 3, 4, 4, 5, 5, 6], COAT = '#9a8878', DARK = '#6b5c50', MUZZLE = '#e6ddd0';
const SHELF = 1.55; // the height of the racks at its sides
const isBack = i => i >= BACK && i < PLATES && i % N < 9;
// The donkey stands side on, its head to the right: tail to neck is left to right, and its right side is the near one.
const backAt = i => {
    const p = i % N, level = Math.floor(i / N) - 1, side = p % 3 - 1, end = Math.floor(p / 3) - 1;
    return side === 0 ? [end * 0.92, 2.36 + level * 0.46, 0] : [end * 0.92, SHELF + 0.05 + level * 0.44, -side * 1.38];
};
const sandAt = k => [(k % 6 - 2.5) * 1.35, 0.03, -2.35 - Math.floor(k / 6) * 1.05];

/** How cross it is, 0 dozing to 1 about to blow: the rules' sum of load and balance. */
function temper(s) {
    let load = 0, side = 0, end = 0;
    for (let i = BACK; i < PLATES; i++) if (isBack(i) && s.counts[i]) { const w = WEIGHTS[s.counts[i]], p = i % N; load += w; side += w * (p % 3 - 1); end += w * (Math.floor(p / 3) - 1); }
    return Math.min(1, (load * 1.5 + (Math.abs(side) + Math.abs(end)) * 5) / (s.counts[PATIENCE] || 70));
}

function pose(b, t) {
    b.head.rotation.z = 0.12 - 0.42 * t;           // the head goes down
    for (const [ear, x] of b.ears) { ear.rotation.z = 0.15 + 1.15 * t; ear.rotation.x = x * (0.28 + 0.2 * t); } // and the ears go back
    for (const lid of b.lids) lid.scaling.y = 0.25 + 0.75 * (t < 0.3 ? 1 - t * 1.5 : 0.35 + t * 0.35);
}

function build(B, scene, mats, s) {
    const root = new B.TransformNode('board', scene), cells = new Map(), kit = shapes({ B, scene, mats }, root);
    const quiet = m => { m.isPickable = false; m.receiveShadows = true; return m; };
    quiet(kit.box(8.8, 0.2, 6.9, mats.wood('donkey-tray', '#c9a26c', '#a57f4c', 19, 0.2), [0, -0.12, -0.95]));
    quiet(kit.flat(8.4, 6.5, mats.canvas('donkey-sand', 900, 600, (ctx, w, h) => {
        speckle(ctx, w, h, '#ecd49b', 'rgba(150,110,50,0.16)', 'rgba(255,255,255,0.28)', 16000);
        ctx.fillStyle = 'rgba(120,90,40,0.13)'; ctx.beginPath(); ctx.ellipse(w / 2, h * 0.36, 190, 78, 0, 0, 7); ctx.fill();
    }, { gloss: 0.05 }), [0, -0.01, -0.95]));
    // The donkey turns about its front feet when it bucks.
    const donkey = new B.TransformNode('donkey', scene), coat = mats.plastic(COAT, { gloss: 0.12 }), dark = mats.plastic(DARK, { gloss: 0.12 }), pale = mats.plastic(MUZZLE, { gloss: 0.12 });
    donkey.parent = root; donkey.position.set(1.0, 0, 0);
    const d = shapes({ B, scene, mats }, donkey), X = -1.0;
    quiet(d.ball(1, coat, [X, 1.55, 0], [3.1, 1.42, 1.3]));
    quiet(d.ball(1, pale, [X, 1.35, 0], [2.6, 1.16, 1.12]));
    for (const [x, z] of [[-1.0, -0.36], [-1.0, 0.36], [0.95, -0.36], [0.95, 0.36]]) { quiet(d.rod(0.15, 1.2, coat, [X + x, 0.68, z], [0, 0, 0], 0.2)); quiet(d.rod(0.18, 0.16, '#3a322c', [X + x, 0.1, z])); }
    quiet(d.tube([[X - 1.45, 1.8, 0], [X - 1.75, 1.6, 0], [X - 1.82, 1.15, 0]], 0.06, coat)); quiet(d.ball(0.26, dark, [X - 1.82, 1.05, 0], [0.8, 1.5, 0.8]));
    // A striped blanket under the saddle.
    const cloth = mats.canvas('donkey-blanket', 256, 256, ctx => { ['#c8372d', '#fff4dc', '#2f6fa8', '#fff4dc', '#c8372d', '#fff4dc', '#2f6fa8', '#fff4dc'].forEach((c, k) => { ctx.fillStyle = c; ctx.fillRect(k * 32, 0, 32, 256); }); }, { gloss: 0.05 });
    const blanket = B.MeshBuilder.CreateCylinder('blanket', { diameter: 1, height: 2.5, tessellation: 40, arc: 0.56, sideOrientation: B.Mesh.DOUBLESIDE }, scene);
    blanket.material = cloth; blanket.parent = donkey; blanket.rotation.set(-0.19 , 0, Math.PI / 2); blanket.scaling.set(1.44, 1, 1.36); blanket.position.set(X, 1.57, 0); quiet(blanket);
    // A rack on each side to carry things on.
    const plank = mats.wood('donkey-rack', '#b07a42', '#85572b', 7, 0.2);
    for (const z of [-1.38, 1.38]) {
        quiet(d.box(2.7, 0.07, 0.68, plank, [X, SHELF, z])); quiet(d.box(2.7, 0.16, 0.05, plank, [X, SHELF + 0.06, z * 1.25]));
        for (const x of [-1.1, 0, 1.1]) quiet(d.box(0.08, 0.06, 0.7, '#5a3a1c', [X + x, SHELF + 0.05, z * 0.6], [0, 0, 0]));
    }
    // Neck, head, mane and ears.
    quiet(d.rod(0.42, 1.25, coat, [X + 1.62, 2.12, 0], [0, 0, -0.62], 0.29));
    quiet(d.box(0.12, 1.15, 0.12, dark, [X + 1.36, 2.36, 0], [0, 0, -0.62]));
    const head = new B.TransformNode('donkey-head', scene); head.parent = donkey; head.position.set(X + 1.98, 2.62, 0);
    const h = shapes({ B, scene, mats }, head);
    quiet(h.ball(1, coat, [0.2, 0.05, 0], [0.86, 0.68, 0.6])); quiet(h.ball(1, pale, [0.66, -0.12, 0], [0.62, 0.5, 0.52]));
    for (const z of [-1, 1]) { quiet(h.ball(0.08, '#4a3a32', [0.93, -0.06, z * 0.12])); quiet(h.ball(0.24, '#fff', [0.38, 0.18, z * 0.22])); quiet(h.ball(0.12, '#15100c', [0.45, 0.17, z * 0.31])); }
    const lids = [-1, 1].map(z => quiet(h.ball(0.265, coat, [0.375, 0.22, z * 0.222], [1, 0.5, 1])));
    quiet(h.tube([[0.9, -0.24, -0.16], [0.95, -0.27, 0], [0.9, -0.24, 0.16]], 0.018, '#5a4038'));
    const ears = [-1, 1].map(z => {
        const ear = new B.TransformNode('ear', scene); ear.parent = head; ear.position.set(-0.05, 0.3, z * 0.17);
        const e = shapes({ B, scene, mats }, ear); quiet(e.ball(1, coat, [0, 0.4, 0], [0.2, 0.95, 0.24])); quiet(e.ball(1, '#d9a9a0', [0.05, 0.4, z * 0.03], [0.14, 0.75, 0.16]));
        return [ear, z];
    });

    for (let k = 0; k < THINGS; k++) cells.set(k, { pos: new B.Vector3(...sandAt(k)) });
    for (let i = BACK; i < PLATES; i++) {
        if (!isBack(i)) continue;
        const pos = new B.Vector3(...backAt(i)), pick = B.MeshBuilder.CreateBox(`donkey-pick-${i}`, { width: 0.86, height: 0.42, depth: 0.66 }, scene);
        pick.position.copyFrom(pos); pick.position.y += 0.15; pick.isVisible = false; pick.metadata = { cell: i }; pick.parent = root;
        cells.set(i, { pos, pick });
    }
    for (let p = 0; p < (s.players ?? 2); p++) cells.set(PLATES + p, { pos: new B.Vector3([-3.4, 3.4, -3.4, 3.4][p], 0.01, [-0.6, -0.6, 1.0, 1.0][p]) });
    const frame = kit.box(8.4, 3.3, 6.0, COAT, [0, 1.65, -0.95]);
    frame.isVisible = false; frame.isPickable = false;
    const board = { root, cells, donkey, head, ears, lids, vertical: false, camera: { alpha: -Math.PI / 2 + 0.12, beta: 0.56 }, markerLift: 0.02, hoverSize: 0.01 };
    pose(board, temper(s));
    return board;
}

/** The things, by number: hat, ball, rock, bucket, towel, net, radio, windbreak, ring, deckchair, hamper, crate. */
const THINGS3D = [null,
    k => { k.rod(0.36, 0.04, '#f0d58a', [0, 0.02, 0]); k.ball(0.4, '#f0d58a', [0, 0.06, 0], [1, 0.85, 1]); k.ring(0.4, 0.05, '#c8372d', [0, 0.08, 0]); },
    k => { k.ball(0.46, '#fff', [0, 0.23, 0]); for (const [c, a] of [['#d8372d', 0], ['#2f7fd6', 1.05], ['#f2b530', 2.1]]) k.ring(0.45, 0.05, c, [0, 0.23, 0], [Math.PI / 2, a, 0]); },
    k => { for (const [z, c] of [[-0.12, '#f284ae'], [0.06, '#8fd0e8']]) { k.rod(0.07, 0.6, c, [0, 0.08, z], [0, 0, Math.PI / 2]); for (const x of [-0.301, 0.301]) k.rod(0.055, 0.01, '#fff', [x, 0.08, z], [0, 0, Math.PI / 2]); } },
    k => { k.rod(0.15, 0.32, '#e2402f', [0, 0.17, 0], [0, 0, 0], 0.22); k.ring(0.38, 0.03, '#f7d23e', [0, 0.36, 0], [0.5, 0, 0]); k.rod(0.025, 0.4, '#f7d23e', [0.1, 0.45, 0], [0, 0, -0.35]); k.box(0.16, 0.2, 0.03, '#f7d23e', [0.02, 0.24, 0], [0, 0, -0.35]); },
    k => { k.rod(0.17, 0.62, '#3aa6a0', [0, 0.17, 0], [0, 0, Math.PI / 2]); for (const x of [-0.2, 0, 0.2]) k.rod(0.175, 0.07, '#fff', [x, 0.17, 0], [0, 0, Math.PI / 2]); },
    k => { k.rod(0.03, 0.8, '#b98a4e', [-0.1, 0.06, 0], [0, 0, Math.PI / 2]); k.ring(0.32, 0.035, '#8a5f2c', [0.42, 0.06, 0]); k.ball(0.28, '#7fc4a0', [0.42, 0.06, 0], [1, 0.35, 1]); },
    k => { k.box(0.56, 0.34, 0.2, '#c8553d', [0, 0.17, 0]); k.rod(0.11, 0.02, '#2a2016', [-0.14, 0.17, -0.105], [Math.PI / 2, 0, 0]); k.box(0.2, 0.08, 0.02, '#fbeec8', [0.13, 0.23, -0.105]); k.rod(0.012, 0.36, '#ccc', [0.22, 0.5, 0], [0, 0, -0.3]); },
    k => { ['#2f7fd6', '#fff', '#f2b530', '#fff', '#2f7fd6'].forEach((c, n) => k.box(0.15, 0.36, 0.05, c, [(n - 2) * 0.15, 0.24, 0])); for (const x of [-0.38, 0, 0.38]) k.rod(0.025, 0.5, '#9a6b3c', [x, 0.25, -0.03]); },
    k => { k.ring(0.52, 0.2, '#f59a2f', [0, 0.11, 0]); for (let a = 0; a < 4; a++) k.ball(0.225, '#fff', [Math.cos(a * Math.PI / 2) * 0.26, 0.11, Math.sin(a * Math.PI / 2) * 0.26], [0.7, 0.98, 0.7]); },
    k => { for (const z of [-0.22, 0.22]) { k.box(0.74, 0.05, 0.05, '#b98a4e', [0, 0.2, z], [0, 0, 0.5]); k.box(0.62, 0.05, 0.05, '#b98a4e', [0.03, 0.2, z], [0, 0, -0.55]); } ['#d8372d', '#fff', '#d8372d', '#fff', '#d8372d'].forEach((c, n) => k.box(0.66, 0.03, 0.08, c, [0, 0.21, (n - 2) * 0.08], [0, 0, 0.42])); },
    k => { k.box(0.66, 0.32, 0.42, '#c08a48', [0, 0.16, 0]); k.box(0.7, 0.07, 0.46, '#a06f35', [0, 0.35, 0]); k.box(0.1, 0.12, 0.02, '#5a3a1c', [0, 0.3, -0.24]); k.box(0.24, 0.02, 0.47, '#d8372d', [0.18, 0.39, 0]); },
    k => { k.box(0.68, 0.24, 0.46, '#7d5630', [0, 0.12, 0]); for (let n = 0; n < 6; n++) { const x = (n % 3 - 1) * 0.2, z = n < 3 ? -0.11 : 0.11, c = ['#c8372d', '#e8892b', '#4a9a4a'][n % 3]; k.rod(0.075, 0.3, c, [x, 0.25, z]); k.rod(0.03, 0.12, c, [x, 0.45, z]); k.rod(0.036, 0.03, '#eee', [x, 0.52, z]); } },
];

function piece(f, kind, owner, variant) {
    const [k, a, b] = variant.split('|'), n = +a;
    if (k === 'plate') return plate(f, owner, n === 0 ? '✕' : n === 2 ? '★' : '✓', n === 0 ? 'out' : n === 2 ? 'wins' : 'still in', { w: 1.5, d: 0.85 });
    const root = f.root(`thing-${variant}`), body = f.root('thing'), kit = shapes(f, body);
    body.parent = root; body.scaling.setAll(k === 'sand' ? 1.45 : 1.15);
    THINGS3D[n](kit, f);
    if (k === 'sand') tag(f, WEIGHTS[n], 1.0, root, 0.42);
    if (b === '1') kit.ring(0.95, 0.05, f.mats.plastic('#ff8a1f', { emissive: 0.8 }), [0, 0.03, 0]);
    return root;
}

function buck(r, b) {
    // Up goes the back end, twice.
    r.tweens.add({ owner: 'donkey', duration: 1100, easing: ease.linear, update: t => { if (!b.donkey.isDisposed()) b.donkey.rotation.z = -0.62 * Math.abs(Math.sin(Math.PI * 2 * t)) * (1 - t * 0.45); }, done: () => { if (!b.donkey.isDisposed()) b.donkey.rotation.z = 0; } });
}

export default {
    build, piece,
    variant(s, i) {
        const n = s.counts[i] ?? 0;
        if (i < THINGS) return `sand|${n}|${s.counts[THING] === n ? 1 : 0}|${s.counts[THING] === n ? s.counts[PLACE] ?? 0 : 0}`;
        return isBack(i) ? `back|${n}|0` : `plate|${n}`;
    },
    sync(r, s, next) {
        const V = r.B.Vector3, was = new Map(), b = r.board, isThing = v => !v.startsWith('plate'), id = v => +v.split('|')[1];
        for (const [i, e] of r.pieces) if (isThing(e.variant)) was.set(id(e.variant), { at: e.node.position.clone(), i });
        const bucks = s.counts[BUCKS] ?? 0, bucked = bucks > (r._donkeyBucks ?? 0);
        r._donkeyBucks = bucks;
        swapPieces(r, next);
        for (const [i, e] of r.pieces) {
            if (!isThing(e.variant)) continue;
            const from = was.get(id(e.variant)), end = r.cellPos(i), place = +(e.variant.split('|')[3] ?? 0);
            if (place > 0) {
                // The thing picked hangs over the place picked, waiting to be let down.
                const lower = BACK + place - 1, over = r.cellPos(s.counts[lower] ? lower + N : lower).add(new V(0, 0.95, 0));
                fly(r, e, from?.at ?? end, over, { height: 0.3, sound: null, done: () => { e.animating = true; } });
                continue;
            }
            if (!from || V.Distance(from.at, end) < 0.05) continue;
            fly(r, e, from.at, end, bucked && from.i >= BACK ? { height: 2.4, slow: 3, delay: 120 + (i % 5) * 50 } : { height: i >= BACK ? 0 : 0.5, slow: 1.3 });
        }
        r.tweens.cancelOwner('donkey', true);
        const start = b.temper ?? 0, to = temper(s);
        b.temper = to;
        r.tweens.add({ owner: 'donkey', delay: bucked ? 900 : 200, duration: 500, easing: ease.inOutCubic, update: t => { if (!b.head.isDisposed()) pose(b, start + (to - start) * t); } });
        if (bucked) { r.sfx('capture'); if (r.gfx.animations) buck(r, b); }
        return true;
    },
    /** A thing on the sand, or once one is picked the place on the donkey nearest the pointer. */
    pick(r) {
        const s = r.state, held = [...r.pieces.keys()].find(i => i < THINGS && s.counts[i] === s.counts[THING]) ?? -1, spots = [];
        const hit = underPointer(r, i => i >= 0 && i < THINGS && i !== held);
        if (hit >= 0) return hit;
        for (const i of r.pieces.keys()) if (i < THINGS && i !== held) { const p = r.cellPos(i).clone(), q = p.clone(); p.y += 0.2; q.y += 1.0; spots.push([i, [p, q]]); }
        if (s.counts[THING]) for (let p = 0; p < 9; p++) {
            const free = s.counts[BACK + p] ? BACK + N + p : BACK + p; // the upper place once the lower is taken
            if (!s.counts[free]) spots.push([free, [r.cellPos(free)], 12]);
        }
        return nearest(r, spots);
    },
    hover(r, c) {
        swell(r, c < THINGS ? c : -1);
        r._hotPlace?.dispose(false, false);
        r._hotPlace = null;
        if (!isBack(c) || !r.clickable.has(c)) return;
        const root = new r.B.TransformNode('donkey-hot', r.scene), disc = shapes({ B: r.B, scene: r.scene, mats: r.mats }, root).rod(0.4, 0.05, r.mats.plastic('#ffe14a', { emissive: 0.9 }), [0, 0.04, 0]);
        disc.isPickable = false;
        root.position.copyFrom(r.cellPos(c));
        r._hotPlace = root;
    },
    mark(r, i, s) {
        if (!isBack(i)) return;
        const picked = s.counts[PLACE] === i % N + 1;
        r.ring(i, r.colours.valid, picked ? 0.7 : 0.5, 0.05, true);
    },
};
