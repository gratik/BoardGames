// Echo Cave: a dark cavern floor in a ring of rock, with an opening to call into at the end of every row and
// column. The cells must match EchoCaveRules.
import { startBoard, speckle, slab, swapPieces, flyIn, roundRect, text } from './kit.js';

const N = 12, ACROSS = 8, DEAL = 10 * N, COST = DEAL + 1, LIT = DEAL + 3, SWALLOWED = 1, ECHO = 2, FIRST = 10;
const EDGE = ACROSS + 1, HALF = EDGE / 2;
/** Colours for the numbered pairs. The number is what tells them apart; the colour only helps to find its twin. */
const PAIRS = ['#2f7fe0', '#e08a1e', '#2f9e5b', '#c2458f', '#7d5bd0', '#b8a11c', '#1f9aa8', '#c4532f'];

const row = i => Math.floor(i / N), col = i => i % N;
const inCave = i => row(i) >= 1 && row(i) <= ACROSS && col(i) >= 1 && col(i) <= ACROSS;
const isOpening = i => row(i) <= EDGE && col(i) <= EDGE && (row(i) % EDGE === 0) !== (col(i) % EDGE === 0);
const place = i => [col(i) - HALF, HALF - row(i)];

function build(B, scene, mats) {
    const W = 11, D = 12.6, shift = 0.75; // the plates in front need a strip of their own
    const board = startBoard(B, scene, mats, {
        name: 'echo-cave', w: W, d: D, res: 96, wood: ['#4a4038', '#241d18', 31], beta: 0.48, gloss: 0.06,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, D * res, '#6d6459', 'rgba(20,14,8,0.16)', 'rgba(255,240,215,0.1)', 26000);
            const [x, y] = px(-ACROSS / 2, ACROSS / 2 + shift), S = ACROSS * res;
            // The cave floor, darker towards the middle, with a worn joint round each square.
            const g = ctx.createRadialGradient(x + S / 2, y + S / 2, res, x + S / 2, y + S / 2, S * 0.72);
            g.addColorStop(0, '#1b2130'); g.addColorStop(1, '#2d3547');
            ctx.fillStyle = '#15171d'; roundRect(ctx, x - 10, y - 10, S + 20, S + 20, 16); ctx.fill();
            for (let r = 0; r < ACROSS; r++) for (let c = 0; c < ACROSS; c++) {
                ctx.fillStyle = g; roundRect(ctx, x + c * res + 3, y + r * res + 3, res - 6, res - 6, 9); ctx.fill();
                ctx.strokeStyle = 'rgba(170,190,230,0.13)'; ctx.lineWidth = 2; ctx.stroke();
            }
            // Letters below and numbers at the side, as the moves are written.
            for (let k = 0; k < ACROSS; k++) {
                const [a, b] = px(k - 3.5, -5.13 + shift), [c, d] = px(-5.13, k - 3.5 + shift);
                text(ctx, 'abcdefgh'[k], a, b, 24, '#e9dfcb'); text(ctx, `${k + 1}`, c, d, 24, '#e9dfcb');
            }
        },
    });
    // Each opening is a stone mouth: a ring of rock round a dark hole.
    const rock = mats.plastic('#857a6c', { gloss: 0.08 }), dark = mats.plastic('#0c0d11', { gloss: 0.02 });
    for (let i = 0; i < 10 * N; i++) {
        if (!inCave(i) && !isOpening(i)) continue;
        const [x, z] = place(i);
        board.spot(i, x, z + shift);
        if (!isOpening(i)) continue;
        const ring = B.MeshBuilder.CreateTorus(`echo-mouth-${i}`, { diameter: 0.68, thickness: 0.17, tessellation: 12 }, scene);
        ring.position.set(x, 0.02, z + shift); ring.rotation.y = i; ring.convertToFlatShadedMesh();
        ring.material = rock; ring.isPickable = false; ring.receiveShadows = true; ring.parent = board.root;
        const hole = B.MeshBuilder.CreateDisc(`echo-hole-${i}`, { radius: 0.32, tessellation: 24 }, scene);
        hole.rotation.x = Math.PI / 2; hole.position.set(x, 0.004, z + shift);
        hole.material = dark; hole.isPickable = false; hole.parent = board.root;
    }
    board.cells.set(DEAL, { pos: new B.Vector3(-1.9, 0, -5.45) });
    board.cells.set(COST, { pos: new B.Vector3(1.9, 0, -5.45) });
    return board;
}

/** A six-sided crystal with two smaller ones leaning beside it. */
function crystal(f, name, hex, { alpha = 1, glow = 0.35, lying = false } = {}) {
    const root = f.root(name), mat = f.mats.plastic(hex, { gloss: 0.95, emissive: glow, alpha });
    for (const [x, z, h, d, lean, turn] of [[0, 0.02, 0.85, 0.36, 0.1, 0], [0.2, -0.08, 0.56, 0.26, -0.5, 0.5], [-0.2, -0.1, 0.5, 0.25, 0.5, -0.4]]) {
        const shard = new f.B.TransformNode('shard', f.scene);
        const body = f.B.MeshBuilder.CreateCylinder('shard-body', { height: h * 0.72, diameterBottom: d * 0.82, diameterTop: d, tessellation: 6 }, f.scene);
        const tip = f.B.MeshBuilder.CreateCylinder('shard-tip', { height: h * 0.28, diameterBottom: d, diameterTop: 0, tessellation: 6 }, f.scene);
        body.position.y = h * 0.36; tip.position.y = h * 0.86;
        for (const m of [body, tip]) { m.convertToFlatShadedMesh(); m.material = mat; m.parent = shard; }
        shard.position.set(x, 0, z); shard.rotation.set(0, turn, lean); shard.parent = root;
    }
    if (lying) root.scaling.y = 0.45;
    return root;
}

/** A disc lying in the mouth of an opening, painted by draw on a face two units wide with its middle at 0, 0. */
function token(f, key, hex, draw) {
    const root = f.root(`echo-token-${key}`);
    f.lathe('echo-token', [[0, 0], [0.32, 0], [0.34, 0.03], [0.34, 0.09], [0.31, 0.12], [0, 0.12]], f.mats.plastic(hex, { gloss: 0.5, emissive: 0.12 }), root);
    const face = f.B.MeshBuilder.CreateGround('echo-token-face', { width: 0.6, height: 0.6 }, f.scene);
    face.position.y = 0.125; face.parent = root;
    face.material = f.mats.canvas(`echo-token-${key}`, 128, 128, ctx => {
        ctx.clearRect(0, 0, 128, 128); ctx.save(); ctx.translate(64, 64); ctx.scale(64, 64);
        ctx.strokeStyle = ctx.fillStyle = '#fff'; ctx.lineCap = 'round'; ctx.lineJoin = 'round'; draw(ctx); ctx.restore();
    }, { alpha: true, gloss: 0.2, emissive: 0.3 });
    return root;
}

function answer(f, n) {
    if (n === SWALLOWED) return token(f, 'swallowed', '#8f2f2a', ctx => {
        ctx.lineWidth = 0.2; ctx.beginPath(); ctx.moveTo(-0.42, -0.42); ctx.lineTo(0.42, 0.42); ctx.moveTo(0.42, -0.42); ctx.lineTo(-0.42, 0.42); ctx.stroke();
    });
    if (n === ECHO) return token(f, 'echo', '#54606f', ctx => {
        // An arrow that comes back.
        ctx.lineWidth = 0.16; ctx.beginPath(); ctx.moveTo(-0.45, 0.32); ctx.lineTo(0.12, 0.32); ctx.arc(0.12, 0, 0.32, Math.PI / 2, -Math.PI / 2, true); ctx.lineTo(-0.3, -0.32); ctx.stroke();
        ctx.beginPath(); ctx.moveTo(-0.62, -0.32); ctx.lineTo(-0.26, -0.6); ctx.lineTo(-0.26, -0.04); ctx.closePath(); ctx.fill();
    });
    const k = n - FIRST;
    return token(f, `pair-${k}`, PAIRS[(k - 1) % PAIRS.length], ctx => {
        ctx.font = '800 1.15px Georgia, serif'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText(`${k}`, 0, 0.06);
    });
}

const plaque = (f, word, big) => slab(f, `echo-${word}-${big}`, { w: 3.1, d: 1.02, h: 0.06, body: '#3a332c', draw: (ctx, w, h) => {
    ctx.fillStyle = '#efe4c9'; ctx.fillRect(0, 0, w, h);
    text(ctx, word, w * 0.3, h * 0.54, h * 0.3, '#6a5a3c'); text(ctx, big, w * 0.76, h * 0.54, h * (String(big).length > 4 ? 0.36 : 0.46));
} });

/** A cross on the floor, for a mark with no crystal under it. */
function cross(f) {
    const root = crystal(f, 'echo-wrong', '#9aa3b5', { alpha: 0.35, glow: 0.05, lying: true }), mat = f.mats.plastic('#e0463c', { gloss: 0.4, emissive: 0.45 });
    for (const turn of [1, -1]) {
        const bar = f.B.MeshBuilder.CreateBox('echo-cross', { width: 0.86, height: 0.06, depth: 0.13 }, f.scene);
        bar.position.y = 0.34; bar.rotation.y = turn * Math.PI / 4; bar.material = mat; bar.parent = root;
    }
    root.scaling.y = 1;
    return root;
}

/** A crystal nobody marked: it glows amber, in a ring. */
function missed(f) {
    const root = crystal(f, 'echo-missed', '#f0a63a', { glow: 0.55 });
    const ring = f.B.MeshBuilder.CreateTorus('echo-missed-ring', { diameter: 0.8, thickness: 0.05, tessellation: 32 }, f.scene);
    ring.position.y = 0.03; ring.material = f.mats.plastic('#f0a63a', { gloss: 0.4, emissive: 0.5 }); ring.parent = root;
    return root;
}

function piece(f, kind, owner, variant) {
    const [k, a] = variant.split('|'), n = +a;
    if (k === 'o') return n ? answer(f, n) : null;
    if (k === 'd') return plaque(f, 'Cave No.', `${n}`);
    if (k === 'c') return plaque(f, a[a.length - 1] === '!' ? 'Cost' : 'Cost so far', `${parseInt(a, 10)}`);
    return k === 'King' ? crystal(f, 'echo-right', '#35d6c2', { glow: 0.6 })
        : k === 'Miss' ? cross(f)
        : k === 'Hit' ? missed(f)
        : crystal(f, 'echo-mark', '#c9d6f2', { alpha: 0.72, glow: 0.18 });
}

export default {
    build, piece,
    variant(state, i) {
        const n = state.counts[i] ?? 0;
        return i === DEAL ? `d|${n}` : i === COST ? `c|${n}${state.counts[LIT] ? '!' : ''}` : isOpening(i) ? `o|${n}` : `${state.pieces[i]}|0`;
    },
    sync(r, state, next) {
        flyIn(r, swapPieces(r, next).filter(([i]) => i < DEAL), v => v, { height: 0, drop: 0.7 });
        return true;
    },
    mark(r, i) { r.dot(i, r.colours.valid, isOpening(i) ? 0.2 : 0.08, isOpening(i) ? 0.75 : 0.4); },
    lastMove: 'tile',
};
