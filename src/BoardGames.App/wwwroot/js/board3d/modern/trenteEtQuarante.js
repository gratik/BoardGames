// Trente et quarante: a casino's green cloth, with a row of cards for Black and one for Red at the top, the four
// chances in the middle and everybody's counters along the near edge. The cells must match TrenteEtQuaranteRules.
import { startBoard, speckle, slab, plate, swapPieces, hop, roundRect, text } from './kit.js';
import { cardMesh } from '../traditional/cards.js';

const N = 30, W = 21, D = 14.6, AREA = 2 * N, TOTALS = 8 * N, CARD = 1.1;
const CHANCES = [['Rouge', "Red's row wins"], ['Noir', "Black's row wins"], ['Couleur', "the first card's colour wins"], ['Inverse', 'the other colour wins']];
const areaX = a => (a - 1.5) * 5.05, AREA_Z = -1.35, ROW_Z = [5.35, 2.95];

function where(i) {
    const row = Math.floor(i / N), c = i % N;
    if (row < 2) return { kind: 'card', row, k: c };
    if (row === 2) return c < 4 ? { kind: 'area', k: c } : null;
    if (row < 7) return c === 0 ? { kind: 'purse', seat: row - 2 } : c < 5 ? { kind: 'bet', seat: row - 2, k: c - 1 } : c < 9 ? { kind: 'barred', seat: row - 2, k: c - 5 } : null;
    return row === 8 && c < 2 ? { kind: 'total', k: c } : null;
}

function place(i, s) {
    const w = where(i), n = s.players ?? 2;
    // Fourteen cards lie clear of each other; the few after that, in a row of many aces, close up.
    if (w.kind === 'card') return [-7.5 + Math.min(w.k, 13) * 1.17 + Math.max(0, w.k - 13) * 0.12, ROW_Z[w.row], w.k * 0.013];
    if (w.kind === 'area') return [areaX(w.k), AREA_Z - 0.42, 0];
    if (w.kind === 'total') return [-9.17, ROW_Z[w.k], 0];
    if (w.kind === 'purse') return [(w.seat - (n + 1) / 2) * 4.9, -5.75, 0];
    return [areaX(w.k) + (w.seat - (n + 1) / 2) * 1.15, AREA_Z + (w.kind === 'bet' ? -0.35 : -1.42), 0];
}

function build(B, scene, mats, s) {
    const n = s.players ?? 2;
    const board = startBoard(B, scene, mats, {
        name: `trente-${n}`, w: W, d: D, res: 64, wood: ['#5a2f18', '#2c140a', 1870], beta: 0.42, gloss: 0.08,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, D * res, '#14523a', 'rgba(0,0,0,0.08)', 'rgba(255,255,230,0.045)', 22000);
            const gold = '#e2c275';
            ctx.strokeStyle = gold; ctx.globalAlpha = 0.75; ctx.lineWidth = 5; ctx.strokeRect(20, 20, W * res - 40, D * res - 40); ctx.lineWidth = 2; ctx.strokeRect(31, 31, W * res - 62, D * res - 62); ctx.globalAlpha = 1;
            for (const r of [0, 1]) {
                const [x, y] = px(-8.25, ROW_Z[r] + 1.02);
                ctx.fillStyle = 'rgba(0,0,0,0.16)'; roundRect(ctx, x, y, 18 * res, 2.04 * res, 16); ctx.fill();
                const [lx, ly] = px(-9.17, ROW_Z[r] + 0.76);
                text(ctx, r ? 'ROUGE' : 'NOIR', lx, ly, 0.31 * res, r ? '#f08a80' : '#e9e2d0');
            }
            CHANCES.forEach(([name, means], a) => {
                const [x, y] = px(areaX(a) - 2.4, AREA_Z + 2.15), w = 4.8 * res, h = 4.3 * res, cx = x + w / 2;
                ctx.fillStyle = 'rgba(0,0,0,0.13)'; roundRect(ctx, x, y, w, h, 20); ctx.fill();
                ctx.strokeStyle = gold; ctx.lineWidth = 4; ctx.stroke();
                // Rouge and Noir have their diamond; Couleur a chevron of one colour, Inverse of two.
                const my = y + 0.98 * res, u = 0.44 * res;
                const shape = (pts, fill) => { ctx.beginPath(); pts.forEach(([p, q], k) => k ? ctx.lineTo(cx + p * u, my + q * u) : ctx.moveTo(cx + p * u, my + q * u)); ctx.closePath(); ctx.fillStyle = fill; ctx.fill(); ctx.strokeStyle = gold; ctx.lineWidth = 3; ctx.stroke(); };
                if (a < 2) shape([[-2, 0], [0, -1.15], [2, 0], [0, 1.15]], a ? '#17171a' : '#b3202a');
                else for (const side of [-1, 1]) shape([[side * 0.12, -1.05], [side * 2, -1.05], [side * 1.1, 0], [side * 2, 1.05], [side * 0.12, 1.05]], (a === 2 ? side > 0 : side < 0) ? '#b3202a' : a === 2 ? '#b3202a' : '#17171a');
                text(ctx, name, cx, y + 0.27 * res, 0.36 * res, '#fbefcf');
                text(ctx, means, cx, y + 1.72 * res, 0.235 * res, 'rgba(251,239,207,0.85)', { weight: 500 });
                ctx.setLineDash([10, 8]); ctx.strokeStyle = 'rgba(226,194,117,0.6)'; ctx.lineWidth = 2; ctx.beginPath(); ctx.moveTo(x + 16, y + 3.02 * res); ctx.lineTo(x + w - 16, y + 3.02 * res); ctx.stroke(); ctx.setLineDash([]);
                text(ctx, 'barred', x + w - 0.55 * res, y + 4.12 * res, 0.2 * res, 'rgba(251,239,207,0.6)', { weight: 500 });
            });
        },
    });
    const sizes = { card: [1.15, 1.6], area: [4.7, 4.2], total: [1.5, 0.95], purse: [1.9, 1], bet: [0.95, 0.95], barred: [0.95, 0.95] };
    // The areas go last: the counters on them are not for clicking.
    const cells = [...Array(9 * N).keys()].filter(i => { const w = where(i); return w && (w.seat ?? 1) <= n; });
    for (const i of cells) { const [x, z, y] = place(i, s); board.spot(i, x, z, ...sizes[where(i).kind], y); }
    return board;
}

/** A pile of round counters in the player's colour, taller for more, with how many on top. */
function counters(f, owner, n, barred) {
    const root = f.root('counters'), hex = f.ownerHex(owner), many = n >= 200 ? 6 : n >= 100 ? 5 : n >= 50 ? 4 : n >= 30 ? 3 : n >= 20 ? 2 : 1;
    for (let k = 0; k < many; k++) {
        const chip = f.B.MeshBuilder.CreateCylinder('counter', { diameter: 0.86, height: 0.085, tessellation: 40 }, f.scene);
        chip.position.set(Math.sin(k * 2.4) * 0.018, 0.045 + k * 0.092, Math.cos(k * 2.4) * 0.018); chip.material = f.mats.plastic(k % 2 ? '#f3ead4' : hex, { gloss: 0.35 }); chip.parent = root;
    }
    const face = f.B.MeshBuilder.CreateGround('counter-face', { width: 0.84, height: 0.84 }, f.scene);
    face.position.y = many * 0.092 + 0.004; face.parent = root;
    face.material = f.mats.canvas(`counter-${hex}-${n}-${barred}`, 160, 160, ctx => {
        ctx.clearRect(0, 0, 160, 160); ctx.fillStyle = hex; ctx.beginPath(); ctx.arc(80, 80, 79, 0, 7); ctx.fill();
        ctx.strokeStyle = '#f3ead4'; ctx.lineWidth = 18; ctx.setLineDash([26, 26]); ctx.beginPath(); ctx.arc(80, 80, 69, 0, 7); ctx.stroke(); ctx.setLineDash([]);
        ctx.fillStyle = barred ? '#4a4038' : '#fbf5e6'; ctx.beginPath(); ctx.arc(80, 80, 52, 0, 7); ctx.fill();
        text(ctx, `${n}`, 80, 83, n > 99 ? 46 : 56, barred ? '#ffd98a' : '#2a2016');
    }, { alpha: true, gloss: 0.3 });
    return root;
}

function piece(f, kind, owner, variant) {
    const [k, a] = variant.split('|'), n = +a, root = f.root('trente');
    if (k === 'none') return root;
    if (k === 'card') { const holder = f.root('trente-card'); holder.parent = root; holder.scaling.setAll(CARD); cardMesh(f, 'French', n - 1, holder); return root; }
    const node = k === 'purse' ? plate(f, owner, n, n === 1 ? 'counter' : 'counters', { w: 1.9, d: 1 })
        : k === 'total' ? slab(f, `trente-total-${a}`, { w: 1.5, d: 0.95, h: 0.07, body: '#efe3c4', draw: (ctx, cw, ch) => { ctx.fillStyle = '#fbf3df'; ctx.fillRect(0, 0, cw, ch); text(ctx, a, cw / 2, ch * 0.54, ch * 0.66, '#2a2016'); } })
        : counters(f, owner, n, k === 'barred');
    node.parent = root;
    if (k === 'total') node.position.z = -0.22;
    return root;
}

export default {
    build, piece, seats: true,
    variant(s, i) { const w = where(i), n = s.counts[i] ?? 0; return !w || w.kind === 'area' || !n && w.kind !== 'purse' ? 'none|0' : `${w.kind}|${n}`; },
    sync(r, s, next) {
        const changed = swapPieces(r, next).filter(([, , now]) => now && !now.variant.startsWith('none'));
        // The dealer lays Black's row, then Red's, a card at a time; the totals come when their row is done.
        const cards = changed.filter(([i]) => where(i).kind === 'card').sort((a, b) => a[0] - b[0]);
        const shoe = new r.B.Vector3(9.6, 0.5, 6.4), step = Math.min(170, 2200 / Math.max(1, cards.length));
        cards.forEach(([i, , now], k) => hop(r, now.node, shoe, r.cellPos(i).clone(), { height: 0.35, delay: k * step, sound: k % 2 ? null : 'land', slow: 0.9 }));
        for (const [i, was, now] of changed) {
            const w = where(i);
            if (w.kind === 'bet' && (!was || was.variant !== now.variant)) { const end = r.cellPos(i).clone(); hop(r, now.node, was ? end.add(new r.B.Vector3(0, 0.6, 0)) : r.cellPos((w.seat + 2) * N).clone(), end, { height: was ? 0 : 0.8, sound: 'land' }); }
        }
        return true;
    },
    mark(r, i) { r.ring(i, r.colours.valid, where(i)?.kind === 'area' ? 1.05 : 0.8, 0.07); },
};
