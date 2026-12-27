// Mind the Teeth: a shark with a mouthful of junk. The cells must match MindTheTeethRules.
import { swapPieces, plate, speckle } from './kit.js';
import { shapes, tag, fly, nearest, underPointer, swell } from './toys.js';
import { ease } from '../tween.js';

const N = 16, PIECES = 13, LANDED = N, SCORES = 5 * N, SPRING = 7 * N, PICKED = SPRING + 1, SNAPS = SPRING + 2;
const WEIGHTS = [0, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 5, 5, 6], ALL = 41;
const SKIN = '#5d7f96', BELLY = '#e4e9e6', GUM = '#b8434a', HINGE = [0, 0.95, 1.75];
const TAG = 0.78; // how high the number stands over a piece
const BIG = 2.0, AWAY = 0.8; // the shark and what is in its mouth are drawn this much larger, and this far back
// Two rows of three at the bottom, two of two on them, and three on top.
const PLACES = [[-1.05, 0.42, -0.95], [0, 0.42, -1.2], [1.05, 0.42, -0.95], [-1.1, 0.42, 0.45], [0, 0.42, 0.45], [1.1, 0.42, 0.45],
    [-0.56, 0.82, -0.72], [0.56, 0.82, -0.72], [-0.56, 0.82, 0.42], [0.56, 0.82, 0.42], [-0.95, 1.18, -0.15], [0, 1.18, -0.15], [0.95, 1.18, -0.15]];
const corner = p => [p % 2 ? 1 : -1, p < 2 ? -1 : 1];
// The near two players' catch lies in a row before the shark, the far two's in a column beside it.
const landedAt = (p, k) => { const [x, z] = corner(p); return z < 0 ? [x * (5.35 - k * 0.78), 0.05, -3.95] : [x * 5.3, 0.05, 2.3 - k * 0.8]; };

/** How wide the jaw stands: from all but shut to wide open, by the weight there is to spare. */
function openness(s) {
    let held = 0;
    for (let k = 0; k < PIECES; k++) held += WEIGHTS[s.counts[k] ?? 0];
    const spring = s.counts[SPRING] || 15;
    return 0.62 + 0.5 * Math.max(0, Math.min(1, (held - spring) / (ALL - spring)));
}

function build(B, scene, mats, s) {
    const root = new B.TransformNode('board', scene), cells = new Map(), table = shapes({ B, scene, mats }, root);
    const shark = new B.TransformNode('shark', scene);
    shark.parent = root; shark.scaling.setAll(BIG); shark.position.z = AWAY;
    const kit = shapes({ B, scene, mats }, shark);
    const quiet = m => { m.isPickable = false; m.receiveShadows = true; return m; };
    quiet(table.box(12.4, 0.2, 16, mats.wood('teeth-deck', '#9a7a55', '#6d5236', 44, 0.25), [0, -0.12, 3.3])).unframed = true;
    quiet(table.flat(11.9, 15.5, mats.canvas('teeth-sea', 900, 915, (ctx, w, h) => {
        speckle(ctx, w, h, '#1f6f9c', 'rgba(0,30,60,0.10)', 'rgba(255,255,255,0.07)', 7000);
        ctx.strokeStyle = 'rgba(255,255,255,0.22)'; ctx.lineWidth = 3;
        for (let y = 26; y < h; y += 44) { ctx.beginPath(); for (let x = 0; x <= w; x += 10) ctx.lineTo(x, y + Math.sin(x / 34 + y) * 6); ctx.stroke(); }
    }, { gloss: 0.6 }), [0, -0.01, 3.3])).unframed = true;
    const skin = mats.plastic(SKIN, { gloss: 0.55 }), belly = mats.plastic(BELLY, { gloss: 0.3 }), gum = mats.plastic(GUM, { gloss: 0.4 }), tooth = mats.plastic('#fffdf2', { gloss: 0.8 });
    // The body behind, with its fins and tail.
    quiet(kit.ball(1, skin, [0, 0.75, 3.0], [3.5, 1.9, 3.6]));
    quiet(kit.rod(0.75, 1.3, skin, [0, 2.0, 3.1], [0.45, 0, 0], 0.05)).scaling.x = 0.22;
    for (const x of [-1, 1]) { const fin = quiet(kit.rod(0.6, 1.7, skin, [x * 2.1, 0.35, 2.5], [0, 0, -x * 1.75], 0.05)); fin.scaling.z = 0.35; }
    // The lower jaw: a dish with a red lining and a row of teeth.
    quiet(kit.ball(1, belly, [0, 0.18, 0.1], [3.9, 0.5, 3.9]));
    quiet(kit.rod(1.72, 0.06, gum, [0, 0.42, 0]));
    quiet(kit.ring(3.55, 0.22, belly, [0, 0.45, 0]));
    const teeth = (parent, y, up) => {
        const k = shapes({ B, scene, mats }, parent);
        for (let a = 0; a < 15; a++) {
            const t = Math.PI * (1.02 + a / 14 * 0.96), x = Math.cos(t) * 1.74, z = Math.sin(t) * 1.74;
            quiet(k.rod(up ? 0.13 : 0, 0.36, tooth, [x, y, z - (parent === shark ? 0 : HINGE[2])], [0, 0, 0], up ? 0 : 0.13));
        }
    };
    teeth(shark, 0.68, true);
    // The upper jaw swings on a hinge at the back.
    const jaw = new B.TransformNode('teeth-jaw', scene);
    jaw.parent = shark; jaw.position.set(...HINGE);
    const j = shapes({ B, scene, mats }, jaw), z0 = -HINGE[2];
    const head = B.MeshBuilder.CreateSphere('teeth-head', { diameter: 1, segments: 28, slice: 0.5 }, scene);
    head.scaling.set(3.9, 2.3, 4.0); head.position.set(0, 0, z0 + 0.05); head.material = skin; head.parent = jaw; quiet(head);
    quiet(j.rod(1.9, 0.05, gum, [0, -0.01, z0 + 0.05]));
    quiet(j.ring(3.7, 0.16, belly, [0, 0, z0 + 0.03]));
    teeth(jaw, -0.2, false);
    for (const x of [-1, 1]) {
        quiet(j.ball(0.46, '#ffffff', [x * 1.18, 0.72, z0 - 0.95])); quiet(j.ball(0.24, '#101418', [x * 1.25, 0.78, z0 - 1.13]));
        quiet(j.box(0.62, 0.11, 0.2, skin, [x * 1.16, 1.0, z0 - 1.02], [0.2, 0, x * 0.42]));
        quiet(j.ball(0.1, '#33485a', [x * 0.32, 0.55, z0 - 1.72]));
    }
    jaw.rotation.x = openness(s);
    for (const m of shark.getChildMeshes()) m.unframed = true;

    PLACES.forEach((p, i) => cells.set(i, { pos: new B.Vector3(p[0] * BIG, p[1] * BIG, p[2] * BIG + AWAY) }));
    for (let p = 0; p < (s.players ?? 2); p++) {
        const [x, z] = corner(p);
        cells.set(SCORES + p, { pos: new B.Vector3(x * 5.0, 0.02, z < 0 ? -3.0 : 3.3) });
        for (let k = 0; k < 5; k++) cells.set(LANDED + p * N + k, { pos: new B.Vector3(...landedAt(p, k)) });
    }
    const frame = table.box(11, 3.4, 7.8, SKIN, [0, 1.7, -0.3]);
    frame.isVisible = false; frame.isPickable = false;
    return { root, cells, jaw, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.86 }, markerLift: 0.02, hoverSize: 0.01 };
}

/** The junk, by number: fish bone, boot, mug, camera, bottle, bat, lantern, horseshoe, tyre, teapot, cartwheel, toolbox, anchor. */
const JUNK = [null,
    k => { k.rod(0.03, 0.6, '#f5f0e0', [0, 0.1, 0], [0, 0, Math.PI / 2]); k.ball(0.2, '#f5f0e0', [0.33, 0.1, 0], [1, 0.8, 0.6]); for (const x of [-0.2, -0.07, 0.06, 0.18]) k.rod(0.02, 0.28, '#f5f0e0', [x, 0.1, 0], [Math.PI / 2, 0, 0]); k.box(0.05, 0.05, 0.24, '#f5f0e0', [-0.31, 0.1, 0]); },
    k => { k.rod(0.14, 0.4, '#5a3a22', [-0.08, 0.3, 0]); k.ball(0.28, '#5a3a22', [0.1, 0.12, 0], [1.5, 0.85, 1]); k.box(0.52, 0.05, 0.26, '#2a1a10', [0.04, 0.03, 0]); k.ring(0.3, 0.05, '#7a5233', [-0.08, 0.5, 0]); },
    k => { k.rod(0.19, 0.38, '#3f8fb8', [0, 0.2, 0]); k.rod(0.16, 0.02, '#123', [0, 0.395, 0]); k.ring(0.24, 0.045, '#3f8fb8', [0.22, 0.2, 0], [Math.PI / 2, 0, 0]); },
    k => { k.box(0.56, 0.36, 0.24, '#22252b', [0, 0.18, 0]); k.rod(0.13, 0.16, '#555b66', [0, 0.18, -0.18], [Math.PI / 2, 0, 0]); k.rod(0.1, 0.02, '#8ecbf0', [0, 0.18, -0.265], [Math.PI / 2, 0, 0]); k.box(0.18, 0.08, 0.16, '#c9ced6', [0.12, 0.4, 0]); },
    (k, f) => { const g = f.mats.glass('#3f9d58'); k.rod(0.14, 0.4, g, [-0.08, 0.15, 0], [0, 0, Math.PI / 2]); k.rod(0.06, 0.22, g, [0.22, 0.15, 0], [0, 0, Math.PI / 2]); k.rod(0.055, 0.07, '#a87b4a', [0.35, 0.15, 0], [0, 0, Math.PI / 2]); },
    k => { k.box(0.52, 0.09, 0.2, '#e2c48d', [0.1, 0.1, 0]); k.rod(0.045, 0.3, '#b03a2e', [-0.3, 0.1, 0], [0, 0, Math.PI / 2]); },
    (k, f) => { k.rod(0.18, 0.06, '#8a2f28', [0, 0.03, 0]); k.rod(0.14, 0.3, f.mats.plastic('#ffd76a', { emissive: 0.5 }), [0, 0.21, 0]); k.rod(0.17, 0.12, '#8a2f28', [0, 0.41, 0], [0, 0, 0], 0.06); k.ring(0.22, 0.025, '#444', [0, 0.5, 0], [Math.PI / 2, 0, 0]); },
    (k, f) => { const pts = []; for (let a = -0.25; a <= Math.PI + 0.25; a += 0.24) pts.push([Math.cos(a) * 0.23, 0.08, Math.sin(a) * 0.27]); k.tube(pts, 0.06, f.mats.metal('#9aa3ad')); },
    k => { k.ring(0.5, 0.2, '#23252a', [0, 0.12, 0]); k.ring(0.3, 0.05, '#aab2bb', [0, 0.14, 0]); },
    k => { k.ball(0.44, '#c9583f', [0, 0.23, 0], [1, 0.9, 1]); k.ball(0.09, '#c9583f', [0, 0.47, 0]); k.rod(0.06, 0.3, '#c9583f', [0.27, 0.27, 0], [0, 0, -0.9], 0.04); k.ring(0.25, 0.05, '#c9583f', [-0.25, 0.25, 0], [Math.PI / 2, 0, 0]); },
    k => { k.ring(0.62, 0.08, '#9a6b3c', [0, 0.06, 0]); k.rod(0.09, 0.14, '#6d4826', [0, 0.07, 0]); for (let a = 0; a < 4; a++) k.rod(0.025, 0.6, '#9a6b3c', [0, 0.06, 0], [Math.PI / 2, a * Math.PI / 4, 0]); },
    k => { k.box(0.62, 0.26, 0.3, '#c2342c', [0, 0.13, 0]); k.box(0.64, 0.05, 0.32, '#8e221c', [0, 0.27, 0]); k.tube([[-0.15, 0.28, 0], [-0.13, 0.4, 0], [0.13, 0.4, 0], [0.15, 0.28, 0]], 0.025, '#d8dde3'); },
    (k, f) => { const m = f.mats.metal('#6d7986'); k.rod(0.05, 0.62, m, [0, 0.1, 0], [Math.PI / 2, 0, 0]); k.box(0.42, 0.07, 0.07, m, [0, 0.1, 0.2]); k.ring(0.16, 0.045, m, [0, 0.1, 0.36]); const pts = []; for (let a = Math.PI * 1.08; a <= Math.PI * 1.93; a += 0.2) pts.push([Math.cos(a) * 0.32, 0.1, -0.02 + Math.sin(a) * 0.3]); k.tube(pts, 0.055, m); },
];

function piece(f, kind, owner, variant) {
    const [k, a, b] = variant.split('|'), n = +a;
    if (k === 'score') return plate(f, owner, n, n === 1 ? 'piece' : 'pieces', { w: 1.5, d: 0.8 });
    if (k === 'out') return plate(f, owner, '✕', 'out', { w: 1.5, d: 0.8 });
    const root = f.root(`junk-${variant}`), body = f.root('junk'), kit = shapes(f, body);
    body.parent = root; body.rotation.y = k === 'junk' ? (n * 1.3) % 1.4 - 0.7 : 0;
    JUNK[n](kit, f);
    if (k !== 'junk') return root;
    body.scaling.setAll(BIG);
    tag(f, WEIGHTS[n], TAG, root, 0.5);
    if (b === '1') {
        // The hook is on it.
        body.position.y = 0.15;
        const hook = f.root('hook'), h = shapes(f, hook), metal = f.mats.metal('#d5dbe2');
        hook.parent = root; hook.scaling.setAll(BIG);
        h.rod(0.03, 2.2, metal, [0, 1.75, -0.5], [-0.42, 0, 0]); h.ring(0.26, 0.05, metal, [0, 0.66, -0.02], [0, 0, Math.PI / 2]); h.rod(0.07, 0.5, '#b5482e', [0, 2.75, -0.94], [-0.42, 0, 0]);
        h.ring(0.8, 0.05, f.mats.plastic('#ffd84a', { emissive: 0.8 }), [0, 0.06, 0]);
    }
    return root;
}

function swing(r, to, { delay = 0, time = 500, easing = ease.inOutCubic, sound } = {}) {
    const jaw = r.board.jaw;
    let from = null;
    r.tweens.add({ owner: 'jaw', delay, duration: r.gfx.animations ? time : 1, easing, update: t => { if (jaw.isDisposed()) return; from ??= jaw.rotation.x; jaw.rotation.x = from + (to - from) * t; }, done: () => { if (sound) r.sfx(sound); } });
}

export default {
    build, piece,
    variant(s, i) {
        const n = s.counts[i] ?? 0;
        if (i < PIECES) return `junk|${n}|${s.counts[PICKED] === i + 1 ? 1 : 0}`;
        return i >= SCORES ? (s.counts[6 * N + i - SCORES] ? 'out|0' : `score|${n}`) : `landed|${n}`;
    },
    sync(r, s, next) {
        const V = r.B.Vector3, was = new Map(), junk = v => +v.split('|')[1], isJunk = v => v.startsWith('junk') || v.startsWith('landed');
        for (const [i, e] of r.pieces) if (isJunk(e.variant)) was.set(junk(e.variant), i);
        const snaps = s.counts[SNAPS] ?? 0, snapped = snaps > (r._teethSnaps ?? 0);
        r._teethSnaps = snaps;
        swapPieces(r, next);
        for (const [i, e] of r.pieces) {
            if (!isJunk(e.variant)) continue;
            const from = was.get(junk(e.variant));
            if (from === undefined || from === i) continue;
            const a = r.cellPos(from), b = r.cellPos(i);
            fly(r, e, a, b, { height: from < PIECES && i < PIECES ? 0.3 : 1.6, slow: 2.2, delay: snapped ? 500 : 0 });
        }
        r.tweens.cancelOwner('jaw');
        if (snapped) {
            swing(r, 0.16, { time: 110, easing: ease.inCubic, sound: 'capture' });
            if (s.result === 'InProgress') swing(r, openness(s), { delay: 1300, time: 700 });
        } else swing(r, openness(s), { time: 450 });
        return true;
    },
    /** The number on a piece first, as it shows through what lies on top, then the piece itself, then whatever is near. */
    pick(r) {
        const inMouth = [...r.pieces.keys()].filter(i => i < PIECES), at = (i, y) => { const p = r.cellPos(i).clone(); p.y += y; return p; };
        const tagged = nearest(r, inMouth.map(i => [i, [at(i, TAG)]]), 15);
        if (tagged >= 0) return tagged;
        const hit = underPointer(r, i => i >= 0 && i < PIECES);
        return hit >= 0 ? hit : nearest(r, inMouth.map(i => [i, [at(i, 0.2), at(i, TAG)]]));
    },
    hover(r, c) { swell(r, c < PIECES ? c : -1); },
    mark() { },
};
