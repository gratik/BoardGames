// Muddle: glazed counters on a slate board, with the bag's rack behind it. The cells must match MuddleRules.
import { startBoard, speckle, plate, slab, swapPieces, flyIn, roundRect, text } from './kit.js';

const N = 13, LEFT = 7 * N, HAND = 8 * N, ROUND = HAND + 1, SCORE = HAND + 2, WORTH = HAND + 4;
export const COLOURS = ['#d8352b', '#ef8420', '#f3c823', '#3aa655', '#2f7fe0', '#8f4bc9', '#f4f1e8'];
const PALE = new Set([3, 7]); // colours whose symbol is drawn dark
const across = s => s.variant === 1 ? 5 : 7;

const SHIFT = 0.27; // the rack behind is deeper than the cards in front, so the squares sit a little forward
function place(i, s) { const at = spotOf(i, s); return at && [at[0], at[1] - SHIFT]; }

function spotOf(i, s) {
    const n = across(s), row = Math.floor(i / N), c = i % N;
    if (row < n && c < n) return [c - (n - 1) / 2, (n - 1) / 2 - row];
    if (row === 7 && c < n) return [c - (n - 1) / 2, n / 2 + 1.12];
    const z = -n / 2 - 1.2, out = n / 2 - 0.35;
    if (i === SCORE) return [-out, z];
    if (i === SCORE + 1) return [out, z];
    if (i === HAND) return [-0.72, z];
    if (i === WORTH) return [0.72, z];
    if (i === ROUND) return [0, n / 2 + 2.02];
    return null;
}

function build(B, scene, mats, s) {
    const n = across(s), W = n + 1.5, D = n + 4.3;
    const board = startBoard(B, scene, mats, {
        name: `muddle-${n}`, w: W, d: D, res: 96, wood: ['#7b5836', '#432c18', 23], beta: 0.5,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, D * res, '#d9ccb0', 'rgba(90,65,30,0.08)', 'rgba(255,255,255,0.16)', 14000);
            const [x, y] = px(-n / 2, n / 2 - SHIFT);
            ctx.fillStyle = '#2f3a42'; roundRect(ctx, x - 14, y - 14, n * res + 28, n * res + 28, 20); ctx.fill();
            // Shallow round dishes, so a gap in a line is plain to see.
            for (let r = 0; r < n; r++) for (let c = 0; c < n; c++) {
                const cx = x + (c + 0.5) * res, cy = y + (r + 0.5) * res;
                ctx.fillStyle = (r + c) % 2 ? '#3b4852' : '#43515c'; ctx.fillRect(x + c * res, y + r * res, res, res);
                ctx.fillStyle = 'rgba(0,0,0,0.2)'; ctx.beginPath(); ctx.arc(cx, cy, res * 0.41, 0, 7); ctx.fill();
                ctx.strokeStyle = 'rgba(255,255,255,0.1)'; ctx.lineWidth = 2; ctx.beginPath(); ctx.arc(cx, cy + 1, res * 0.41, 0.2, Math.PI - 0.2); ctx.stroke();
            }
            const [rx, ry] = px(-n / 2, n / 2 + 1.62 - SHIFT);
            ctx.fillStyle = 'rgba(80,55,25,0.2)'; roundRect(ctx, rx, ry, n * res, res, 16); ctx.fill();
        },
    });
    for (let i = 0; i < 9 * N; i++) {
        const at = place(i, s);
        if (!at) continue;
        if (Math.floor(i / N) < n) board.spot(i, ...at); else board.cells.set(i, { pos: new B.Vector3(at[0], 0, at[1]) });
    }
    return board;
}

/** Each colour's own mark, filling a box two units wide: circle, triangle, star, diamond, square, cross, ring. */
function mark(ctx, k) {
    const poly = pts => { ctx.beginPath(); pts.forEach(p => ctx.lineTo(...p)); ctx.closePath(); ctx.fill(); };
    if (k === 1) { ctx.beginPath(); ctx.arc(0, 0, 0.62, 0, 7); ctx.fill(); }
    else if (k === 2) poly([[0, -0.8], [0.78, 0.55], [-0.78, 0.55]]);
    else if (k === 3) poly(Array.from({ length: 10 }, (_, j) => { const r = j % 2 ? 0.38 : 0.9, t = j * Math.PI / 5; return [Math.sin(t) * r, -Math.cos(t) * r]; }));
    else if (k === 4) poly([[0, -0.88], [0.68, 0], [0, 0.88], [-0.68, 0]]);
    else if (k === 5) ctx.fillRect(-0.58, -0.58, 1.16, 1.16);
    else if (k === 6) { ctx.fillRect(-0.24, -0.78, 0.48, 1.56); ctx.fillRect(-0.78, -0.24, 1.56, 0.48); }
    else { ctx.lineWidth = 0.26; ctx.beginPath(); ctx.arc(0, 0, 0.58, 0, 7); ctx.stroke(); }
}

function counter(f, k, size) {
    const root = f.root(`muddle-${k}-${size}`), hex = COLOURS[k - 1], u = size;
    f.lathe(`muddle-counter-${size}`, [[0, 0], [0.37, 0], [0.4, 0.03], [0.4, 0.13], [0.37, 0.17], [0.3, 0.18], [0, 0.18]].map(([r, y]) => [r * u, y * u]), f.mats.plastic(hex, { gloss: 0.85 }), root);
    const top = f.B.MeshBuilder.CreateGround('muddle-mark', { width: 0.56 * u, height: 0.56 * u }, f.scene);
    top.position.y = 0.184 * u;
    top.material = f.mats.canvas(`muddle-mark-${k}`, 128, 128, ctx => {
        ctx.clearRect(0, 0, 128, 128); ctx.save(); ctx.translate(64, 64); ctx.scale(56, 56);
        ctx.fillStyle = ctx.strokeStyle = PALE.has(k) ? '#33302a' : '#ffffff'; mark(ctx, k); ctx.restore();
    }, { alpha: true, gloss: 0.3, emissive: 0.15 });
    top.parent = root;
    return root;
}

/** A pale card with a small word over whatever stands on it. */
function card(f, key, word, big, w = 1.3) {
    return slab(f, `muddle-card-${key}-${big}-${w}`, { w, d: 1.05, h: 0.05, body: '#efe4c9', draw: (ctx, cw, ch) => {
        ctx.fillStyle = '#f7eed8'; ctx.fillRect(0, 0, cw, ch);
        if (word) text(ctx, word, cw / 2, ch * 0.14, ch * 0.19, '#6a5a3c');
        if (big !== '') text(ctx, `${big}`, cw / 2, ch * 0.62, ch * 0.5);
    } });
}

function piece(f, kind, owner, variant) {
    const [k, a, b] = variant.split('|'), n = +a;
    if (k === 'c') return n >= 1 && n <= 7 ? counter(f, n, 1) : null;
    if (k === 's') return plate(f, owner, n, b, { w: 1.45, d: 1.05 });
    if (k === 'w') return card(f, 'worth', 'worth now', n);
    if (k === 'r') return slab(f, `muddle-round-${n}`, { w: 2.6, d: 0.5, h: 0.04, body: '#efe4c9', draw: (ctx, cw, ch) => { ctx.fillStyle = '#f7eed8'; ctx.fillRect(0, 0, cw, ch); text(ctx, `Round ${n} of 2`, cw / 2, ch * 0.54, ch * 0.62); } });
    if (k === 'h') {
        const root = f.root('muddle-hand');
        card(f, 'hand', 'next', n ? '' : '–').parent = root;
        if (n) { const c = counter(f, n, 0.84); c.position.set(0, 0.055, -0.13); c.parent = root; }
        return root;
    }
    // The rack: one counter of the colour, and how many are still in the bag. An empty colour is greyed out.
    const root = f.root(`muddle-left-${a}-${b}`), c = counter(f, +b, 0.62);
    c.position.z = 0.17; c.parent = root;
    if (!n) c.scaling.y = 0.25;
    const tag = slab(f, `muddle-tag-${n}`, { w: 0.52, d: 0.34, h: 0.03, body: '#efe4c9', draw: (ctx, cw, ch) => { ctx.fillStyle = n ? '#f7eed8' : '#cfc4aa'; ctx.fillRect(0, 0, cw, ch); text(ctx, `${n}`, cw / 2, ch * 0.54, ch * 0.86, n ? '#2a2016' : '#7a6f5a'); } });
    tag.position.z = -0.3; tag.parent = root;
    return root;
}

const inPlay = i => i < 7 * N;

export default {
    build, piece,
    variant(state, i) {
        const n = state.counts[i] ?? 0, round = state.counts[ROUND] || 1;
        if (inPlay(i)) return `c|${n}`;
        if (i === HAND) return `h|${n}`;
        if (i === ROUND) return `r|${round}`;
        if (i === WORTH) return `w|${n}`;
        if (i === SCORE || i === SCORE + 1) return `s|${n}|${(i - SCORE === 0) === (round === 1) ? 'Muddler' : 'Tidier'}`;
        return `l|${n}|${i - LEFT + 1}`;
    },
    sync(r, state, next) {
        const changed = swapPieces(r, next).filter(([i]) => inPlay(i));
        // The board being cleared for round two just empties; a single change is a counter put down or slid.
        flyIn(r, changed, v => v, { height: 0.12, drop: 1.1 });
        return true;
    },
    mark(r, i, state) { if (state.pieces[i]) r.ring(i, r.colours.valid, 0.9, 0.04); else r.dot(i, r.colours.valid, 0.17, 0.7); },
    lastMove: 'tile',
};
