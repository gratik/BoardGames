// Smallholding: dominoes of land laid round a farmhouse. The cells must match SmallholdingRules.
import { startBoard, speckle, slab, plate, swapPieces, hop, sideOf, roundRect } from './kit.js';

const N = 30, SPAN = 13, OLD = 27 * N, NEW = OLD + 4, TURNED = OLD + 9, POINTS = OLD + 20, HOME = 100;
const LANDS = ['#e3bd4a', '#3f8f3d', '#3f8fd0', '#9ccf56', '#a4729f', '#8b8d94'];
const SET = ('BB BB OO OO OO PP PP GG HH BO BP BG BH OP OG PG GH PH B1O B1P B1G B1H B1Q O1B O1B O1B O1P O1G O1H P1B P1B P1B P1O P1O P1H G1B G1O G1P H1B Q1B '
    + 'G2B G2P H2B H2O H2G Q2B Q2O Q3B').split(' ').map(s => { const l = c => 'BOPGHQ'.indexOf(c); return s.length === 2 ? [1 + l(s[0]) * 4, 1 + l(s[1]) * 4] : [1 + l(s[0]) * 4 + +s[1], 1 + l(s[2]) * 4]; });

const holding = i => { const r = Math.floor(i / N), c = i % N; return r >= 27 || r === 13 || c === 13 || c >= 27 ? null : { seat: Math.floor(r / 14) * 2 + Math.floor(c / 14) + 1, r: r % 14, c: c % 14 }; };
const wide = s => s.variant === 2 && (s.players ?? 2) === 2;
const reach = s => wide(s) ? 6 : 4;            // squares a holding may stretch from its home
const unit = s => wide(s) ? 0.47 : 0.66;
const MID = 4.3;                                // the strip in the middle, for the lines
const field = s => (reach(s) * 2 + 1) * unit(s) + 0.3;

/** The middle of a seat's holding: the viewer near left, then round the table. */
function centre(seat, s) {
    const side = sideOf(seat, s), f = field(s), x = MID / 2 + f / 2;
    if ((s.players ?? 2) === 2) return [side ? x : -x, 0];
    return [side === 0 || side === 1 ? -x : x, side === 0 || side === 3 ? -f / 2 - 0.05 : f / 2 + 0.05];
}

function place(i, s) {
    const h = holding(i), u = unit(s);
    if (h) { const [x, z] = centre(h.seat, s); return [x + (h.c - 6) * u, z + (6 - h.r) * u]; }
    if (i < OLD + 8) return [i < NEW ? -1.05 : 1.05, 1.75 - (i % N % 4) * 1.05];
    const [x, z] = centre(i - POINTS + 1, s);
    return [x - field(s) / 2 + 0.75, z + field(s) / 2 - 0.42];
}

function build(B, scene, mats, s) {
    const f = field(s), four = (s.players ?? 2) > 2, W = MID + f * 2 + 0.2, D = Math.max(four ? f * 2 + 0.3 : f + 0.2, 5.6), u = unit(s), n = reach(s) * 2 + 1;
    const board = startBoard(B, scene, mats, {
        name: `smallholding-${s.players}-${n}`, w: W, d: D, res: 76, wood: ['#7a5a35', '#4a3219', 23], beta: 0.5,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, D * res, '#6f9a52', 'rgba(30,60,10,0.12)', 'rgba(255,255,200,0.08)', 16000);
            const box = (x, z, w, d, fill) => { const [a, b] = px(x - w / 2, z + d / 2); ctx.fillStyle = fill; roundRect(ctx, a, b, w * res, d * res, 14); ctx.fill(); };
            box(0, 0.15, MID - 0.25, 4.9, 'rgba(60,40,20,0.35)');
            for (let p = 1; p <= (s.players ?? 2); p++) {
                const [x, z] = centre(p, s);
                box(x, z, n * u + 0.1, n * u + 0.1, 'rgba(225,235,180,0.32)');
                ctx.strokeStyle = 'rgba(40,60,20,0.2)'; ctx.lineWidth = 1.5;
                const [a, b] = px(x - n * u / 2, z + n * u / 2), q = u * res;
                for (let k = 0; k <= n; k++) { ctx.beginPath(); ctx.moveTo(a + k * q, b); ctx.lineTo(a + k * q, b + n * q); ctx.moveTo(a, b + k * q); ctx.lineTo(a + n * q, b + k * q); ctx.stroke(); }
            }
            ctx.fillStyle = 'rgba(255,255,255,0.85)'; ctx.textAlign = 'center'; ctx.font = '700 21px Georgia, serif';
            for (const [t, x] of [['to lay', -1.05], ['to choose', 1.05]]) { const [a, b] = px(x, 2.38); ctx.fillText(t, a, b); }
        },
    });
    for (let p = 1; p <= (s.players ?? 2); p++) {
        const r0 = 6 - reach(s);
        for (let r = r0; r < r0 + n; r++) for (let c = r0; c < r0 + n; c++) {
            const i = (Math.floor((p - 1) / 2) * 14 + r) * N + (p - 1) % 2 * 14 + c;
            board.spot(i, ...place(i, s), u * 0.96);
        }
        board.spot(POINTS + p - 1, ...place(POINTS + p - 1, s), 1.2);
    }
    for (let i = OLD; i < OLD + 8; i++) board.spot(i, ...place(i, s), 1.8, 0.95);
    return board;
}

/** Paints one square of land, 100 units across. */
export function drawLand(ctx, square, w, h) {
    const land = Math.floor((square - 1) / 4), barns = (square - 1) % 4;
    ctx.save(); ctx.scale(w / 100, h / 100);
    ctx.fillStyle = LANDS[land]; ctx.fillRect(0, 0, 100, 100);
    const dots = [[18, 20], [52, 14], [82, 26], [32, 48], [70, 50], [16, 76], [50, 80], [84, 78]];
    if (land === 0) { ctx.strokeStyle = '#b98c1f'; ctx.lineWidth = 3; for (const [x, y] of dots) for (const d of [-5, 0, 5]) { ctx.beginPath(); ctx.moveTo(x, y + 10); ctx.lineTo(x + d, y - 8); ctx.stroke(); } }
    else if (land === 1) for (const [x, y] of dots) { ctx.fillStyle = '#27692a'; ctx.beginPath(); ctx.arc(x, y, 11, 0, 7); ctx.fill(); ctx.fillStyle = '#e2453a'; for (const [a, b] of [[-4, -3], [5, 1], [-1, 6]]) { ctx.beginPath(); ctx.arc(x + a, y + b, 2.4, 0, 7); ctx.fill(); } }
    else if (land === 2) { ctx.strokeStyle = 'rgba(255,255,255,0.6)'; ctx.lineWidth = 3.5; for (const [x, y] of dots) { ctx.beginPath(); ctx.arc(x - 6, y, 6, Math.PI, 0); ctx.arc(x + 6, y, 6, Math.PI, 0); ctx.stroke(); } }
    else if (land === 3) for (const [x, y] of dots.filter((_, k) => k % 2)) { ctx.fillStyle = '#fff'; ctx.beginPath(); ctx.ellipse(x, y, 10, 7, 0, 0, 7); ctx.fill(); ctx.fillStyle = '#333'; ctx.beginPath(); ctx.arc(x + 9, y - 2, 4, 0, 7); ctx.fill(); }
    else if (land === 4) for (const [x, y] of dots) for (const [a, b] of [[0, 0], [6, 5], [-6, 5], [0, 9]]) { ctx.fillStyle = b ? '#7f4b7c' : '#dba6d6'; ctx.beginPath(); ctx.arc(x + a, y + b, 4.5, 0, 7); ctx.fill(); }
    else for (const [x, y] of dots) { ctx.fillStyle = '#6a6c73'; ctx.beginPath(); ctx.moveTo(x - 12, y + 8); ctx.lineTo(x - 2, y - 10); ctx.lineTo(x + 11, y + 8); ctx.fill(); ctx.fillStyle = '#c3c5cb'; ctx.beginPath(); ctx.moveTo(x - 2, y - 10); ctx.lineTo(x + 3, y + 8); ctx.lineTo(x + 11, y + 8); ctx.fill(); }
    const big = barns === 1 ? 1 : 0.8;
    for (let k = 0; k < barns; k++) {
        ctx.save(); ctx.translate(barns === 1 ? 50 : barns === 2 ? 28 + k * 44 : [26, 74, 50][k], barns === 3 ? [30, 30, 72][k] : 50); ctx.scale(big, big);
        ctx.fillStyle = '#fff'; ctx.beginPath(); ctx.moveTo(-26, 26); ctx.lineTo(-26, -5); ctx.lineTo(0, -29); ctx.lineTo(26, -5); ctx.lineTo(26, 26); ctx.fill();
        ctx.fillStyle = '#c22f26'; ctx.beginPath(); ctx.moveTo(-21, 21); ctx.lineTo(-21, -3); ctx.lineTo(0, -22); ctx.lineTo(21, -3); ctx.lineTo(21, 21); ctx.fill();
        ctx.fillStyle = '#fff'; ctx.fillRect(-9, 1, 18, 20); ctx.fillStyle = '#7a1b15'; ctx.fillRect(-7, 3, 14, 18);
        ctx.restore();
    }
    ctx.strokeStyle = 'rgba(0,0,0,0.35)'; ctx.lineWidth = 3; ctx.strokeRect(1.5, 1.5, 97, 97);
    ctx.restore();
}

function farmhouse(f, owner, u) {
    const B = f.B, root = f.root('farmhouse'), hex = f.ownerHex(owner);
    const box = (w, h, d, y, mat) => { const m = B.MeshBuilder.CreateBox('farm', { width: w * u, height: h * u, depth: d * u }, f.scene); m.position.y = y * u; m.material = f.mats.plastic(mat, { gloss: 0.2 }); m.parent = root; return m; };
    box(0.94, 0.1, 0.94, 0.05, '#cbb98f');
    box(0.56, 0.36, 0.44, 0.28, '#f4ecdb');
    const roof = B.MeshBuilder.CreateCylinder('farm-roof', { diameter: 0.6 * u, height: 0.66 * u, tessellation: 3 }, f.scene);
    roof.rotation.set(0, 0, Math.PI / 2); roof.scaling.set(1, 1, 1); roof.position.y = 0.58 * u; roof.material = f.mats.plastic(hex, { gloss: 0.3 }); roof.parent = root;
    roof.rotation.x = Math.PI / 2;
    return root;
}

function piece(f, kind, owner, variant) {
    const [k, a, b, c] = variant.split('|'), u = +b;
    if (k === 'p') return plate(f, owner, a, 'points', { w: 1.2, d: 0.68 });
    if (k === 'h') return farmhouse(f, owner, u);
    if (k === 'l') return slab(f, `land-${a}`, { w: u * 0.97, d: u * 0.97, h: 0.09, body: '#e9dcc0', res: 110 / u, draw: (ctx, w, h) => drawLand(ctx, +a, w, h) });
    const [one, two] = SET[+a - 1], root = f.root(`domino-${a}`);
    const tile = slab(f, `domino-${a}`, { w: 1.5, d: 0.75, h: 0.1, body: '#e9dcc0', res: 130, draw: (ctx, w, h) => { drawLand(ctx, one, w / 2, h); ctx.translate(w / 2, 0); drawLand(ctx, two, w / 2, h); } });
    tile.parent = root; tile.rotation.y = +c * Math.PI / 2;
    if (owner) {
        // Whoever chose it stands a farmer on it.
        const B = f.B, mat = f.mats.plastic(f.ownerHex(owner), { gloss: 0.5 });
        const body = B.MeshBuilder.CreateCylinder('farmer', { diameterTop: 0.1, diameterBottom: 0.32, height: 0.42, tessellation: 24 }, f.scene);
        const head = B.MeshBuilder.CreateSphere('farmer-head', { diameter: 0.24, segments: 16 }, f.scene);
        body.position.y = 0.31; head.position.y = 0.58;
        for (const m of [body, head]) { m.material = mat; m.parent = root; }
    }
    return root;
}

export default {
    build, piece, seats: true,
    variant(s, i) {
        const n = s.counts[i] ?? 0;
        if (holding(i)) return n === HOME ? `h||${unit(s)}` : `l|${n}|${unit(s)}`;
        if (i >= POINTS) return `p|${n}`;
        const up = [0, 1, 2, 3].map(k => OLD + k).find(k => (s.counts[k] ?? 0) > 0);
        return `d|${n}|1|${i === up ? s.counts[TURNED] ?? 0 : 0}`;
    },
    sync(r, s, next) {
        const changed = swapPieces(r, next);
        const kind = v => v?.variant?.[0];
        const laid = changed.filter(([i, was, now]) => now && !was && kind(now) === 'l');
        const left = changed.find(([i, was, now]) => i < NEW && i >= OLD && was && !now);
        let first = true;
        for (const [i, was, now] of changed) {
            if (!now || was) continue;
            const end = r.cellPos(i).clone(), k = kind(now);
            let from = null;
            if (k === 'l' && laid.includes(changed.find(c => c[0] === i)) && left) from = r.cellPos(left[0]).clone();
            else if (k === 'd' && i < NEW) from = r.cellPos(i + 4).clone();
            else if (k === 'd') from = end.add(new r.B.Vector3(0, 0.9, 0));
            if (!from) continue;
            hop(r, now.node, from, end, { height: k === 'l' ? 0.9 : 0.15, sound: first ? 'land' : null });
            first = false;
        }
        return true;
    },
    mark(r, i, s) { if (holding(i)) r.dot(i, r.colours.valid, unit(s) * 0.34, 0.75); else r.ring(i, r.colours.valid, 1.75, 0.06); },
};
