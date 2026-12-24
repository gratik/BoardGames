// Lapidary: a jeweller's counter with cards, gems and patrons. The cells must match LapidaryRules, and the cards GemShop.
import { startBoard, speckle, slab, plate, swapPieces, flyIn, backPattern, roundRect, text } from './kit.js';

const N = 20, CHOSEN = 10 * N, W = 21, D = 13.8;
const HEX = ['#b3202e', '#1f8f4d', '#2456b8', '#efe9dc', '#2b2b33', '#e0b030'], DEEP = ['#6d0f1a', '#0f5a2e', '#12306f', '#a9a08c', '#0c0c10', '#8a6410'];
const LEVELS = [
    [[0, [1, 1, 1, 1, 0]], [0, [2, 1, 1, 1, 0]], [0, [0, 2, 2, 1, 0]], [0, [1, 0, 0, 3, 1]], [0, [0, 2, 0, 1, 0]], [0, [2, 0, 2, 0, 0]], [0, [0, 0, 3, 0, 0]], [1, [0, 0, 0, 4, 0]]],
    [[1, [3, 2, 2, 0, 0]], [1, [0, 3, 0, 3, 2]], [2, [0, 1, 4, 2, 0]], [2, [5, 0, 0, 3, 0]], [2, [0, 5, 0, 0, 0]], [3, [0, 0, 0, 0, 6]]],
    [[3, [3, 3, 5, 3, 0]], [4, [0, 0, 0, 7, 0]], [4, [3, 0, 0, 6, 3]], [5, [0, 0, 0, 7, 3]]],
];
const CARDS = LEVELS.flatMap((level, l) => [0, 1, 2, 3, 4].flatMap(gem => level.map(([points, price]) => { const cost = []; price.forEach((n, k) => { cost[(gem + 1 + k) % 5] = n; }); return { level: l, gem, points, cost }; })));
const BACKS = ['#4f6b4a', '#7a5a22', '#3b3f78'], ART = ['💍', '📿', '👑'], FACES = ['👸', '🤴', '🧕', '👳', '🎩', '🧛', '💃', '🕵️', '🧙', '🦹'];

function where(i) {
    const row = Math.floor(i / N), c = i % N;
    if (row === 0) return c < 5 ? { kind: 'patron', k: c } : null;
    if (row === 1) return c < 6 ? { kind: 'bank', k: c } : null;
    if (row < 5) return c === 0 ? { kind: 'pack', level: 4 - row } : c < 5 ? { kind: 'card', level: 4 - row, k: c - 1 } : null;
    if (row === 9) return c < 5 ? { kind: 'picked', k: c } : null;
    if (row > 9 || c > 14) return null;
    return { seat: row - 4, ...(c < 6 ? { kind: 'held', k: c } : c < 11 ? { kind: 'made', k: c - 6 } : c === 11 ? { kind: 'points' } : { kind: 'reserved', k: c - 12 }) };
}

const across = (seat, s) => { const n = s.players ?? 2; return (seat - (s.viewer ?? 1) + n) % n; }; // 0 is the viewer, then the others from top to bottom

function place(i, s) {
    const w = where(i), k = w.k ?? 0;
    if (w.kind === 'patron') return [-9.3, 5.65 - k * 1.42];
    if (w.kind === 'bank') return [2.85, 5.95 - k * 1.17];
    if (w.kind === 'pack') return [-7, 1 + w.level * 2.3];
    if (w.kind === 'card') return [-5 + k * 1.8, 1 + w.level * 2.3];
    if (w.kind === 'picked') return [-8.6 + k * 1.75, -5.55];
    const r = across(w.seat, s);
    if (r === 0) return { held: [-8.6 + k * 1.75, -3.95], made: [-8.6 + k * 1.75, -2.3], points: [2.85, -2.35], reserved: [5.2 + k * 1.9, -3.2] }[w.kind];
    const z = 5.4 - (r - 1) * 2.4;
    return { held: [5.75 + k * 0.72, z - 0.55], made: [5.75 + k * 0.72, z + 0.45], points: [4.55, z + 0.45], reserved: [10, z + 0.72 - k * 0.72] }[w.kind];
}

function build(B, scene, mats, s) {
    const n = s.players ?? 2;
    const board = startBoard(B, scene, mats, {
        name: `lapidary-${n}`, w: W, d: D, res: 64, wood: ['#4a2f22', '#28160e', 67], beta: 0.4,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, D * res, '#2d3550', 'rgba(0,0,0,0.18)', 'rgba(200,215,255,0.05)', 18000);
            ctx.strokeStyle = 'rgba(226,190,110,0.5)'; ctx.lineWidth = 4; roundRect(ctx, 14, 14, W * res - 28, D * res - 28, 24); ctx.stroke();
            const box = (x, z, w, d, fill) => { const [a, b] = px(x - w / 2, z + d / 2); ctx.fillStyle = fill; roundRect(ctx, a, b, w * res, d * res, 14); ctx.fill(); };
            for (let r = 1; r < n; r++) box(7.05, 5.4 - (r - 1) * 2.4, 6.5, 2.28, 'rgba(255,255,255,0.09)');
            box(-3.25, -3.9, 13.2, 4.7, 'rgba(255,255,255,0.09)'); box(7.05, -3.2, 5.9, 2.5, 'rgba(0,0,0,0.2)');
            const say = (t, x, z, size = 0.27) => text(ctx, t, ...px(x, z), size * res, 'rgba(255,240,205,0.8)', { weight: 600 });
            say('jewellery you own: makes cards cheaper', -5.1, -1.58); say('your gems', -8.85, -3.13); say('picked', -9.2, -4.85); say('reserved, up to three', 7.05, -1.73);
            say('patrons', -9.3, 6.55); say('3 points', -9.3, -0.9, 0.24);
        },
    });
    for (let i = 0; i < 10 * N; i++) {
        const w = where(i);
        if (!w || (w.seat ?? 1) > n) continue;
        const near = !w.seat || across(w.seat, s) === 0;
        const [a, b] = { patron: [1.3, 1.3], bank: [1.05, 1.05], pack: [1.6, 2.1], card: [1.6, 2.1], picked: [0.9, 0.9], held: near ? [1.05, 1.05] : [0.6, 0.6], made: near ? [1.4, 1.1] : [0.6, 0.6], points: near ? [1.8, 1] : [1.2, 0.8], reserved: near ? [1.6, 2.1] : [0.5, 0.65] }[w.kind];
        board.spot(i, ...place(i, s), a, b);
    }
    return board;
}

/** A cut gem. Each has a shape of its own, so that nobody needs to tell the colours apart. */
function gem(ctx, g, x, y, r) {
    const shape = [[8, 0.39], [4, Math.PI / 4], [6, 0], [40, 0], [4, 0], [5, -Math.PI / 2]][g], pts = (q, sx = 1) => Array.from({ length: shape[0] }, (_, k) => { const a = shape[1] + k * 2 * Math.PI / shape[0]; return [x + Math.cos(a) * q * sx, y + Math.sin(a) * q]; });
    const path = p => { ctx.beginPath(); p.forEach(q => ctx.lineTo(...q)); ctx.closePath(); }, wide = g === 4 ? 0.8 : g === 1 ? 1.1 : 1;
    ctx.fillStyle = DEEP[g]; path(pts(r, wide)); ctx.fill();
    ctx.fillStyle = HEX[g]; path(pts(r * 0.86, wide)); ctx.fill();
    ctx.strokeStyle = 'rgba(255,255,255,0.35)'; ctx.lineWidth = Math.max(1, r * 0.06);
    if (g !== 3) { path(pts(r * 0.5, wide)); ctx.fillStyle = 'rgba(255,255,255,0.18)'; ctx.fill(); ctx.stroke(); }
    ctx.fillStyle = 'rgba(255,255,255,0.6)'; ctx.beginPath(); ctx.ellipse(x - r * 0.32, y - r * 0.36, r * 0.2, r * 0.12, -0.6, 0, 7); ctx.fill();
}

const inkOn = g => g === 3 || g === 5 ? '#2a2016' : '#fff';

function drawCard(ctx, id, w, h) {
    const c = CARDS[id], u = w / 100;
    ctx.fillStyle = '#fbf4e2'; ctx.fillRect(0, 0, w, h);
    const g = ctx.createLinearGradient(0, 0, w, h); g.addColorStop(0, HEX[c.gem]); g.addColorStop(1, DEEP[c.gem]);
    ctx.fillStyle = g; roundRect(ctx, 4 * u, 4 * u, w - 8 * u, h - 8 * u, 7 * u); ctx.fill();
    ctx.fillStyle = 'rgba(255,255,255,0.72)'; roundRect(ctx, 4 * u, 4 * u, w - 8 * u, 32 * u, 7 * u); ctx.fill();
    if (c.points) text(ctx, `${c.points}`, 18 * u, 21 * u, 30 * u, '#2a2016');
    gem(ctx, c.gem, 80 * u, 20 * u, 13 * u);
    ctx.fillStyle = '#000'; ctx.globalAlpha = 0.9; ctx.font = `${40 * u}px sans-serif`; ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText(ART[c.level], 66 * u, 76 * u); ctx.globalAlpha = 1;
    // The price, up the left side.
    let y = h - 18 * u;
    c.cost.forEach((n, k) => {
        if (!n) return;
        ctx.fillStyle = '#fbf4e2'; ctx.beginPath(); ctx.arc(20 * u, y, 13.2 * u, 0, 7); ctx.fill();
        gem(ctx, k, 20 * u, y, 12 * u);
        text(ctx, `${n}`, 20 * u, y + u, 18 * u, inkOn(k));
        y -= 23 * u;
    });
}

function drawPatron(ctx, id, w, h) {
    const u = w / 100, k = Math.floor(id / 2), wants = id % 2 ? [[k, 3], [(k + 1) % 5, 3], [(k + 2) % 5, 3]] : [[k, 4], [(k + 1) % 5, 4]];
    ctx.fillStyle = '#f7ecd0'; ctx.fillRect(0, 0, w, h); ctx.strokeStyle = '#b48a3a'; ctx.lineWidth = 4 * u; ctx.strokeRect(4 * u, 4 * u, w - 8 * u, h - 8 * u);
    ctx.fillStyle = '#000'; ctx.font = `${52 * u}px sans-serif`; ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText(FACES[id], 66 * u, 54 * u);
    wants.forEach(([g, n], j) => { const y = (wants.length === 2 ? 32 + j * 36 : 21 + j * 29) * u; gem(ctx, g, 21 * u, y, 13.5 * u); text(ctx, `${n}`, 21 * u, y + u, 18 * u, inkOn(g)); });
}

/** A pile of gem chips with the number on top. */
function pile(f, g, n, r) {
    const root = f.root('gem-pile'), h = n ? 0.06 + n * r * 0.1 : 0.02;
    const body = f.B.MeshBuilder.CreateCylinder('gem-pile-body', { diameter: r * 2, height: h, tessellation: 28 }, f.scene);
    body.position.y = h / 2; body.material = f.mats.plastic(n ? DEEP[g] : '#555b70', { gloss: 0.5 }); body.parent = root;
    const top = f.B.MeshBuilder.CreateGround('gem-pile-top', { width: r * 1.9, height: r * 1.9 }, f.scene);
    top.position.y = h + 0.004;
    top.material = f.mats.canvas(`gem-pile-${g}-${n}`, 128, 128, (ctx, w) => { ctx.clearRect(0, 0, w, w); if (n) gem(ctx, g, w / 2, w / 2, w * 0.46); text(ctx, `${n}`, w / 2, w * 0.53, w * 0.46, n ? inkOn(g) : '#aab'); }, { alpha: true, gloss: 0.5 });
    top.parent = root;
    return root;
}

function piece(f, kind, owner, variant) {
    const [k, a, b, lift] = variant.split('|'), n = +a, size = +b, root = f.root('lapidary');
    let node;
    if (k === 'none') return root;
    if (k.startsWith('gems')) node = pile(f, +k.slice(4), n, size);
    else if (k.startsWith('made')) {
        const g = +k.slice(4);
        node = slab(f, `made-${g}-${n}-${size}`, { w: size, d: size * 0.8, h: 0.05 + n * 0.03, body: '#efe4c8', res: 130 / size, draw: (ctx, w, h) => { ctx.fillStyle = HEX[g]; ctx.fillRect(0, 0, w, h); ctx.strokeStyle = DEEP[g]; ctx.lineWidth = w * 0.06; ctx.strokeRect(0, 0, w, h); text(ctx, `${n}`, w / 2, h * 0.53, h * 0.7, inkOn(g)); } });
    } else if (k === 'points') node = plate(f, owner, n, n === 1 ? 'point' : 'points', { w: size, d: size * 0.55 });
    else if (k === 'patron') node = slab(f, `patron-${n}`, { w: 1.3, d: 1.3, h: 0.08, body: '#d9bd7a', res: 150, draw: (ctx, w, h) => drawPatron(ctx, n - 1, w, h) });
    else {
        const back = k.startsWith('back'), level = +k.slice(4);
        node = slab(f, `lapidary-${k}-${n}-${size}`, {
            w: size, d: size * 1.31, h: back && n ? 0.05 + n * 0.014 : 0.05, body: '#f0e6cc', res: 200 / size, gloss: 0.4,
            draw: back ? (ctx, w, h) => { backPattern(ctx, w, h, BACKS[level] ?? '#4a4a5a', 'rgba(255,235,180,0.35)'); if (n) { ctx.fillStyle = 'rgba(20,16,10,0.75)'; ctx.beginPath(); ctx.arc(w / 2, h / 2, w * 0.27, 0, 7); ctx.fill(); text(ctx, `${n}`, w / 2, h / 2, w * 0.3, '#ffe9b0'); } }
                : (ctx, w, h) => drawCard(ctx, n - 1, w, h),
        });
    }
    node.parent = root; node.position.y = +lift;
    return root;
}

export default {
    build, piece, seats: true,
    variant(s, i) {
        const w = where(i), n = s.counts[i] ?? 0, lift = s.counts[CHOSEN] === i && i ? 0.45 : 0;
        if (!w) return 'none|0|0|0';
        const near = !w.seat || across(w.seat, s) === 0;
        switch (w.kind) {
            case 'patron': return `patron|${n}|0|0`;
            case 'bank': return `gems${w.k}|${n}|0.5|0`;
            case 'picked': return n ? `gems${w.k}|${n}|0.44|0` : 'none|0|0|0';
            case 'held': return n ? `gems${w.k}|${n}|${near ? 0.5 : 0.31}|0` : 'none|0|0|0';
            case 'made': return n ? `made${w.k}|${n}|${near ? 1.35 : 0.62}|0` : 'none|0|0|0';
            case 'points': return `points|${n}|${near ? 1.8 : 1.35}|0`;
            case 'pack': return `back${w.level}|${n}|1.6|${lift}`;
            case 'card': return `card|${n}|1.6|${lift}`;
            default: return n ? `card|${n}|${near ? 1.6 : 0.5}|${lift}` : `back9|0|${near ? 1.6 : 0.5}|0`;
        }
    },
    sync(r, s, next) {
        const kinds = ['card', 'reserved'], moved = swapPieces(r, next).filter(([i, was, now]) => kinds.includes(where(i)?.kind) && now && was?.variant.split('|')[1] !== now.variant.split('|')[1]);
        flyIn(r, moved, v => v.split('|').slice(0, 2).join(), { drop: 0.5, height: 0.7 });
        return true;
    },
    mark(r, i) { const w = where(i); r.ring(i, r.colours.valid, { bank: 1.25, held: 1.25, card: 1.5, pack: 1.5, reserved: 1.5 }[w.kind] ?? 1, 0.06); },
};
