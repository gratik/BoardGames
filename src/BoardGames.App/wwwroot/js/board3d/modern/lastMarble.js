// Last Marble Standing: a board of holes over two layers of slides. The cells must match LastMarbleRules.
import { plate, swapPieces, text } from './kit.js';
import { shapes, fly, drop, extra } from './toys.js';

const N = 16, LEFT = 7 * N, SLIDES = 8 * N, PUSH = 10 * N, NOTCH = 0.42, END = 4.55;
const ACROSS = '#e8822a', DOWN = '#f1ead6', BODY = '#24507a';
const isSquare = i => i < 7 * N && i % N < 7;
const at = i => [i % N - 3, 3 - Math.floor(i / N)];
const slideOf = i => (Math.floor(i / N) - 8) * 7 + i % N;
const pushOf = i => { const row = Math.floor(i / N) - 10; return { down: row >= 2, k: i % N, back: row % 2 === 1 }; };

function build(B, scene, mats, s) {
    const root = new B.TransformNode('board', scene), cells = new Map(), kit = shapes({ B, scene, mats }, root);
    const fixed = m => { m.isPickable = false; m.receiveShadows = true; return m; };
    // The board stands on four feet, so the slides show between it and the tray the marbles fall into.
    fixed(kit.box(7.5, 0.1, 7.5, mats.canvas('last-marble-top', 768, 768, ctx => {
        ctx.fillStyle = BODY; ctx.fillRect(0, 0, 768, 768);
        const u = 768 / 7.5;
        for (let k = 0; k < 49; k++) {
            const x = (k % 7 + 0.75) * u, y = (Math.floor(k / 7) + 0.75) * u;
            ctx.fillStyle = 'rgba(255,255,255,0.07)'; ctx.beginPath(); ctx.arc(x, y, u * 0.47, 0, 7); ctx.fill();
        }
    }, { gloss: 0.5 }), [0, -0.055, 0]));
    fixed(kit.box(7.5, 0.08, 7.5, '#1b3a59', [0, -0.75, 0]));
    for (const x of [-3.6, 3.6]) for (const z of [-3.6, 3.6]) fixed(kit.rod(0.12, 0.7, '#1b3a59', [x, -0.4, z]));
    fixed(kit.box(10.4, 0.1, 10.4, mats.wood('last-marble-table', '#7a5230', '#4a2e18', 31, 0.3), [0, -0.86, 0]));

    const spot = (i, x, z, w, d, y = 0) => {
        const pick = B.MeshBuilder.CreateBox(`tile-${i}`, { width: w, height: 0.06, depth: d }, scene);
        pick.position.set(x, y, z); pick.isVisible = false; pick.metadata = { cell: i }; pick.parent = root;
        cells.set(i, { pos: new B.Vector3(x, y, z), pick });
    };
    for (let i = 0; i < 7 * N; i++) if (isSquare(i)) spot(i, ...at(i), 0.96, 0.96);
    for (let k = 0; k < 14; k++) {
        const across = k < 7;
        cells.set(SLIDES + Math.floor(k / 7) * N + k % 7, { pos: across ? new B.Vector3(0, -0.2, 3 - k) : new B.Vector3(k - 10, -0.34, 0) });
    }
    for (let i = PUSH; i < 14 * N; i++) {
        if (i % N > 6) continue;
        const { down, k, back } = pushOf(i), side = back ? 1 : -1; // to go on (right or down), push the left or top end
        if (down) spot(i, k - 3, -side * END, 0.9, 1.1, -0.05); else spot(i, side * END, 3 - k, 1.1, 0.9, -0.05);
    }
    for (let p = 0; p < (s.players ?? 2); p++) cells.set(LEFT + p, { pos: new B.Vector3([-4.5, 4.5, -4.5, 4.5][p], -0.8, [-4.75, 4.75, 4.75, -4.75][p]) });
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.62 }, markerLift: 0.02 };
}

/** The hole of a square: what is under it, and two pairs of marks round it, orange for the slide across and cream for the one down. */
function hole(f, code) {
    const [across, down] = [Math.floor((code - 1) / 3), (code - 1) % 3];
    const root = f.root(`hole-${code}`), kit = shapes(f, root);
    kit.flat(0.96, 0.96, f.mats.canvas(`last-marble-hole-${code}`, 160, 160, ctx => {
        ctx.clearRect(0, 0, 160, 160);
        ctx.save(); ctx.beginPath(); ctx.arc(80, 80, 40, 0, 7); ctx.clip();
        ctx.fillStyle = '#0a0f16'; ctx.fillRect(0, 0, 160, 160);
        const dim = '#51606e';
        if (code <= 1 || !across) { ctx.fillStyle = dim; ctx.fillRect(0, 0, 160, 160); text(ctx, '?', 80, 82, 50, '#c9d4de'); }
        else if (across === 2) { ctx.fillStyle = ACROSS; ctx.fillRect(0, 0, 160, 160); ctx.fillStyle = 'rgba(0,0,0,0.16)'; for (const y of [58, 98]) ctx.fillRect(0, y, 160, 5); }
        else if (down === 2) { ctx.fillStyle = DOWN; ctx.fillRect(0, 0, 160, 160); ctx.fillStyle = 'rgba(0,0,0,0.16)'; for (const x of [58, 98]) ctx.fillRect(x, 0, 5, 160); }
        ctx.restore();
        // The marks: a thick arc where the slide holds, a thin broken one where it has a hole.
        const arc = (state, colour, from) => {
            for (const a of [from, from + Math.PI]) {
                ctx.beginPath(); ctx.arc(80, 80, 60, a - 0.58, a + 0.58);
                ctx.strokeStyle = state === 0 ? '#7b8b9a' : colour; ctx.lineWidth = state === 2 ? 17 : 5; ctx.setLineDash(state === 2 ? [] : [7, 7]); ctx.stroke();
            }
        };
        if (code > 0) { arc(across, ACROSS, 0); arc(down, DOWN, Math.PI / 2); }
        ctx.setLineDash([]); ctx.strokeStyle = 'rgba(0,0,0,0.55)'; ctx.lineWidth = 4; ctx.beginPath(); ctx.arc(80, 80, 41, 0, 7); ctx.stroke();
    }, { alpha: true, gloss: 0.3 }), [0, 0.004, 0]);
    return root;
}

function marble(f, owner, root) {
    const m = f.B.MeshBuilder.CreateSphere('last-marble', { diameter: 0.6, segments: 24 }, f.scene);
    m.position.y = 0.24; m.material = f.mats.marbled(f.ownerHex(owner), 5); m.parent = root;
}

function piece(f, kind, owner, variant) {
    const [k, a, b] = variant.split('|');
    if (k === 'ball') { const root = f.root(`ball-${owner}`); marble(f, owner, root); return root; }
    if (k === 'left') return plate(f, owner, a, +a === 1 ? 'marble' : 'marbles', { w: 1.3, d: 0.85 });
    if (k === 'hole') { const root = hole(f, +a); if (kind === 'Pawn') marble(f, owner, root); return root; }
    // A slide: a long strip with a knob at each end, moved along by its position. One just pushed is dimmed: it rests.
    const root = f.root(`slide-${variant}`), kit = shapes(f, root), across = a === 'across', [pos, rests] = b.split(','), off = (+pos - 1) * NOTCH;
    const colour = rests === '1' ? (across ? '#8a5a35' : '#8f8b80') : across ? ACROSS : DOWN, long = 9.0;
    if (across) kit.box(long, 0.08, 0.72, colour, [off, 0, 0]); else kit.box(0.72, 0.08, long, colour, [0, 0, -off]);
    for (const e of [-1, 1]) {
        const x = across ? e * (long / 2 - 0.12) + off : 0, z = across ? 0 : e * (long / 2 - 0.12) - off;
        kit.box(across ? 0.2 : 0.72, 0.4, across ? 0.72 : 0.2, colour, [x, across ? 0.1 : 0.17, z]);
    }
    return root;
}

/** Which slides rest this turn: up to three packed into a number, base 15. */
function resting(s) { const set = new Set(); for (let n = s.counts[SLIDES + 14] ?? 0; n > 0; n = Math.floor(n / 15)) set.add(n % 15 - 1); return set; }

export default {
    build, piece,
    variant(s, i) {
        const n = s.counts[i] ?? 0;
        if (isSquare(i)) return `hole|${n}`;
        if (i < SLIDES) return `left|${n}`;
        const k = slideOf(i);
        return `slide|${k < 7 ? 'across' : 'down'}|${n},${resting(s).has(k) ? 1 : 0}`;
    },
    sync(r, s, next) {
        const V = r.B.Vector3;
        let falls = 0;
        for (const [i, was, now] of swapPieces(r, next)) {
            if (isSquare(i)) {
                const pos = r.cellPos(i);
                if (was?.piece === 'Pawn' && now?.piece !== 'Pawn') {
                    const ball = r.gfx.animations && extra(r, 'Pawn', was.owner, 'ball', pos);
                    if (ball) drop(r, ball, pos, pos.add(new V(0, -0.95, 0)), { delay: r.pace * 0.7 + falls * 90, keep: false, sound: 'capture' });
                    falls++;
                } else if (now?.piece === 'Pawn' && was?.piece !== 'Pawn') fly(r, now, pos.add(new V(0, 1, 0)), pos, { height: 0 });
            } else if (now && was && i >= SLIDES) {
                const [a, b] = [was, now].map(e => +e.variant.split('|')[2].split(',')[0]), k = slideOf(i);
                if (a === b) continue;
                const pos = r.cellPos(i), d = (a - b) * NOTCH;
                fly(r, now, pos.add(k < 7 ? new V(d, 0, 0) : new V(0, 0, -d)), pos, { height: 0, slow: 0.9 });
            }
        }
        return true;
    },
    mark(r, i) {
        if (isSquare(i)) { r.dot(i, r.colours.valid, 0.26, 0.75, true); return; }
        if (i < PUSH) return;
        // An arrow the way the slide would go.
        const { down, back } = pushOf(i), B = r.B;
        const m = B.MeshBuilder.CreateDisc('push', { radius: 0.3, tessellation: 3, sideOrientation: B.Mesh.DOUBLESIDE }, r.scene);
        m.position.copyFrom(r.cellPos(i)); m.position.y = 0.32;
        m.rotation.x = Math.PI / 2; m.rotation.y = down ? (back ? -Math.PI / 2 : Math.PI / 2) : back ? Math.PI : 0;
        r.addMarker(m, r.colours.valid, 0.9, true);
    },
};
