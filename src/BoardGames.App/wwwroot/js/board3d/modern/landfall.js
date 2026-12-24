// Landfall: the island on the left, the bank, everyone's plates and your own cards on the right. The cells must match
// LandfallRules, and the numbering of corners and edges Island: both work them out in the same order.
import { startBoard, speckle, slab, plate, swapPieces, flyIn, backPattern, roundRect, text } from './kit.js';

const N = 20, EDGE = 3 * N, LAND = 7 * N, BANK = 8 * N, PACK = BANK + 5, DICE = BANK + 6, HARBOUR = BANK + 8, SMUGGLER = 13 * N + 3, LONGEST = 13 * N + 6, WATCH = 13 * N + 7, GIVING = 13 * N + 15, WANTING = 13 * N + 16;
const W = 22.4, D = 14.6, S = 1.4, MX = -4.65, TOP = 0.16;
const GOODS = ['timber', 'clay', 'wool', 'grain', 'ore'], ICON = ['🌲', '🧱', '🐑', '🌾', '⛰️'], HEX = ['#2f6b3a', '#a34a28', '#79a83f', '#cf9f2a', '#80848f', '#6f7d6a'];
const CARDS = [['🔦', 'Watchman', 'move the smuggler'], ['🧺', 'Good harvest', 'take any two goods'], ['📜', 'Levy', 'all of one good'], ['⛏️', 'Road gang', 'two free roads'], ['🗿', 'Landmark', 'one point']];

const LANDS = [], CORNERS = [], ENDS = [], AROUND = [], TIMES = [];
for (let r = -2; r <= 2; r++) for (let q = Math.max(-2, -2 - r); q <= Math.min(2, 2 - r); q++) LANDS.push([Math.sqrt(3) * (q + r / 2), 1.5 * r]);
LANDS.forEach(([lx, ly], l) => {
    AROUND[l] = [0, 1, 2, 3, 4, 5].map(k => {
        const x = lx + Math.sin(k * Math.PI / 3), y = ly - Math.cos(k * Math.PI / 3);
        const at = CORNERS.findIndex(c => Math.abs(c[0] - x) + Math.abs(c[1] - y) < 0.01);
        return at < 0 ? CORNERS.push([x, y]) - 1 : at;
    });
    for (let k = 0; k < 6; k++) {
        const a = AROUND[l][k], b = AROUND[l][(k + 1) % 6], at = ENDS.findIndex(e => e[0] === a && e[1] === b || e[0] === b && e[1] === a);
        if (at < 0) { ENDS.push([a, b]); TIMES.push(1); } else TIMES[at]++;
    }
});
const middle = e => [(CORNERS[ENDS[e][0]][0] + CORNERS[ENDS[e][1]][0]) / 2, (CORNERS[ENDS[e][0]][1] + CORNERS[ENDS[e][1]][1]) / 2];
const COAST = ENDS.map((_, e) => e).filter(e => TIMES[e] === 1).sort((a, b) => { const t = e => { const [x, y] = middle(e); return Math.atan2(2 * x, -2 * y); }; return t(a) - t(b); });
const HARBOURS = [0, 3, 7, 10, 13, 17, 20, 23, 27].map(k => COAST[k]);
const at = ([x, y]) => [MX + x * S, -y * S];

function where(i) {
    const row = Math.floor(i / N), c = i % N;
    if (i < 54) return { kind: 'corner', k: i };
    if (i >= EDGE && i < EDGE + 72) return { kind: 'edge', k: i - EDGE };
    if (row === 7) return c < 19 ? { kind: 'land', k: c } : null;
    if (row === 8) return c < 5 ? { kind: 'bank', k: c } : c === 5 ? { kind: 'pack' } : c < 8 ? { kind: 'die', k: c - 6 } : c < 17 ? { kind: 'harbour', k: c - 8 } : null;
    if (row < 9 || row > 12 || c > 17) return null;
    return { seat: row - 8, ...(c < 5 ? { kind: 'good', k: c } : c < 13 ? { kind: ['cards', 'points', 'roads', 'camps', 'towns', 'watch', 'longest', 'fortunes'][c - 5] } : { kind: 'fortune', k: c - 13 }) };
}

const across = (seat, s) => { const n = s.players ?? 2; return (seat - (s.viewer ?? 1) + n) % n; }; // 0 is the viewer, then the others from top to bottom
const PLATES = ['points', 'cards', 'fortunes', 'watch', 'longest'], LEFT = ['roads', 'camps', 'towns'];

function place(i, s) {
    const w = where(i), k = w.k ?? 0;
    switch (w.kind) {
        case 'corner': return at(CORNERS[k]);
        case 'edge': return at(middle(k));
        case 'land': return at(LANDS[k]);
        case 'harbour': { const [x, y] = middle(HARBOURS[k]), d = Math.hypot(x, y); return at([x * (1 + 0.62 / d), y * (1 + 0.62 / d)]); }
        case 'bank': return [2.95 + k * 1.28, 6.2];
        case 'pack': return [9.35, 6.2];
        case 'die': return [10.35, 6.55 - k * 0.72];
    }
    const r = across(w.seat, s);
    if (PLATES.includes(w.kind)) return [3.05 + PLATES.indexOf(w.kind) * 1.72, r ? 4.55 - (r - 1) * 1.02 : 0.85];
    if (r) return [10, -9];
    if (LEFT.includes(w.kind)) return [3.05 + LEFT.indexOf(w.kind) * 1.72, -0.2];
    return w.kind === 'good' ? [3.1 + k * 1.72, -2.05] : [3.1 + k * 1.72, -4.75];
}

function build(B, scene, mats, s) {
    const n = s.players ?? 2;
    const board = startBoard(B, scene, mats, {
        name: `landfall-${n}`, w: W, d: D, res: 74, wood: ['#4a3524', '#2a1c12', 73], beta: 0.42,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, D * res, '#3f86a6', 'rgba(10,50,80,0.10)', 'rgba(255,255,255,0.10)', 16000);
            const hex = (grow, fill) => { ctx.fillStyle = fill; LANDS.forEach(([x, y]) => { ctx.beginPath(); for (let k = 0; k < 6; k++) ctx.lineTo(...px(...at([x + Math.sin(k * Math.PI / 3) * grow, y - Math.cos(k * Math.PI / 3) * grow]))); ctx.closePath(); ctx.fill(); }); };
            hex(1.42, 'rgba(255,255,255,0.18)'); hex(1.27, 'rgba(255,255,255,0.25)'); hex(1.15, '#ecd9a5');
            HARBOURS.forEach((e, k) => { const [hx, hz] = place(HARBOUR + k, s); ENDS[e].forEach(c => { ctx.strokeStyle = '#6b4a2a'; ctx.lineWidth = 0.13 * res; ctx.setLineDash([7, 4]); ctx.beginPath(); ctx.moveTo(...px(hx, hz)); ctx.lineTo(...px(...at(CORNERS[c]))); ctx.stroke(); ctx.setLineDash([]); }); });
            const [x0, y0] = px(2.05, 7.1); ctx.fillStyle = 'rgba(30,38,46,0.93)'; roundRect(ctx, x0, y0, 9 * res, 14.2 * res, 18); ctx.fill();
            const say = (t, x, z) => text(ctx, t, ...px(x, z), 0.26 * res, 'rgba(255,240,205,0.8)', { weight: 600 });
            say('the bank', 2.95, 5.38); say('fortune', 9.35, 5.38); say('your goods', 3.1, -0.95); say('your fortune cards', 3.4, -3.45);
            // What things cost, along the foot.
            ['⛺ 🌲🧱🐑🌾', '🏠 🌾🌾⛰️⛰️⛰️', '🛤️ 🌲🧱', '🎴 🐑🌾⛰️'].forEach((t, k) => text(ctx, t, ...px(3.25 + [0, 2.45, 4.75, 6.55][k], -6.45), 0.31 * res, '#fff', { font: 'sans-serif' }));
        },
    });
    for (let i = 0; i < 13 * N; i++) {
        const w = where(i);
        if (!w || (w.seat ?? 1) > n) continue;
        const far = w.seat && across(w.seat, s) > 0;
        const [a, b, y] = { corner: [0.62, 0.62, TOP + 0.12], edge: [0.55, 0.55, TOP + 0.1], land: [1.25, 1.25, TOP], bank: [1.2, 1.4], pack: [1, 1.4], die: [0.7, 0.65], harbour: [0.9, 0.9], good: far ? [0.1, 0.1] : [1.6, 1.9], fortune: far ? [0.1, 0.1] : [1.6, 2.2] }[w.kind] ?? (far && LEFT.includes(w.kind) ? [0.1, 0.1] : [1.6, 0.85]);
        board.spot(i, ...place(i, s), a, b, y ?? 0);
    }
    return board;
}

function good(ctx, k, w, h, foot) {
    ctx.fillStyle = '#f7efd9'; ctx.fillRect(0, 0, w, h); ctx.fillStyle = HEX[k]; roundRect(ctx, w * 0.06, w * 0.06, w * 0.88, h - w * 0.12, w * 0.08); ctx.fill();
    ctx.fillStyle = 'rgba(255,255,255,0.28)'; ctx.beginPath(); ctx.arc(w / 2, h * 0.4, w * 0.33, 0, 7); ctx.fill();
    text(ctx, ICON[k], w / 2, h * 0.41, w * 0.42, '#000', { font: 'sans-serif' });
    text(ctx, foot, w / 2, h * 0.84, w * 0.2, k === 2 || k === 3 ? '#2b2416' : '#fff');
}

function badge(ctx, n, w, h) { ctx.fillStyle = '#1d1a16'; ctx.beginPath(); ctx.arc(w * 0.8, w * 0.2, w * 0.17, 0, 7); ctx.fill(); text(ctx, `${n}`, w * 0.8, w * 0.21, w * 0.22, '#fff'); }

const PIPS = { 1: [[0, 0]], 2: [[-1, -1], [1, 1]], 3: [[-1, -1], [0, 0], [1, 1]], 4: [[-1, -1], [1, 1], [-1, 1], [1, -1]], 5: [[-1, -1], [1, 1], [-1, 1], [1, -1], [0, 0]], 6: [[-1, -1], [1, 1], [-1, 1], [1, -1], [-1, 0], [1, 0]] };

function piece(f, kind, owner, variant) {
    const [k, a, b] = variant.split('|'), n = +a, w = +b, root = f.root('landfall'), B = f.B;
    const add = (m, x, y, z, colour, gloss = 0.4) => { m.position.set(x, y, z); m.material = f.mats.plastic(colour, { gloss }); m.parent = root; return m; };
    const cyl = (d1, d0, h, t = 6) => B.MeshBuilder.CreateCylinder('part', { diameterTop: d1, diameterBottom: d0, height: h, tessellation: t }, f.scene);
    const box = (x, y, z) => B.MeshBuilder.CreateBox('part', { width: x, height: y, depth: z }, f.scene);
    let node;
    if (k === 'none') return root;
    if (k === 'land') {
        const terrain = Math.floor(n / 20), number = n % 20, tile = add(cyl(2 * S * 0.96, 2 * S * 0.985, TOP), 0, TOP / 2, 0, HEX[terrain], 0.1);
        tile.rotation.y = Math.PI / 6;
        const tree = (x, z, s2) => { add(cyl(0, 0.36 * s2, 0.55 * s2, 8), x, TOP + 0.3 * s2, z, '#1f5230', 0.1); };
        const spots = [[-0.62, 0.52], [0, 0.82], [0.62, 0.52], [-0.72, -0.35], [0.72, -0.35], [0, -0.85]];
        spots.forEach(([x, z], j) => {
            if (terrain === 0) { tree(x, z, 1); tree(x + 0.2, z - 0.16, 0.75); }
            if (terrain === 1) add(box(0.34, 0.14, 0.2), x, TOP + 0.07, z, '#8f3f20', 0.15).rotation.y = j;
            if (terrain === 2 && j % 2 === 0) { add(B.MeshBuilder.CreateSphere('part', { diameterX: 0.32, diameterY: 0.24, diameterZ: 0.22, segments: 8 }, f.scene), x, TOP + 0.16, z, '#f6f3ea', 0.05); add(B.MeshBuilder.CreateSphere('part', { diameter: 0.13, segments: 6 }, f.scene), x + 0.18, TOP + 0.2, z, '#3a332c', 0.05); }
            if (terrain === 3) for (let q = -1; q <= 1; q++) add(box(0.05, 0.2, 0.34), x + q * 0.12, TOP + 0.1, z, '#c08f1f', 0.1);
            if (terrain === 4) add(cyl(0.06, 0.5, 0.42 + (j % 3) * 0.1, 5), x, TOP + 0.2, z, j % 2 ? '#6d717c' : '#7f8490', 0.1).rotation.y = j;
            if (terrain === 5 && j % 2) for (let q = 0; q < 4; q++) add(box(0.03, 0.25, 0.03), x + Math.sin(q * 2) * 0.12, TOP + 0.12, z + Math.cos(q * 2) * 0.12, '#4c5a35', 0.1);
        });
        if (number) {
            const hot = number === 6 || number === 8, chip = add(cyl(0.86, 0.86, 0.06, 32), 0, TOP + 0.03, 0, '#f6ecd0', 0.2), face = B.MeshBuilder.CreateGround('chip', { width: 0.6, height: 0.6 }, f.scene);
            face.position.y = TOP + 0.066; face.parent = root;
            face.material = f.mats.canvas(`landfall-chip-${number}`, 128, 128, (ctx, cw, ch) => {
                ctx.fillStyle = '#f6ecd0'; ctx.fillRect(0, 0, cw, ch); text(ctx, `${number}`, cw / 2, ch * 0.42, ch * 0.66, hot ? '#b8231c' : '#2a2016');
                const pips = 6 - Math.abs(7 - number); ctx.fillStyle = hot ? '#b8231c' : '#2a2016';
                for (let p = 0; p < pips; p++) { ctx.beginPath(); ctx.arc(cw / 2 + (p - (pips - 1) / 2) * 17, ch * 0.86, 6, 0, 7); ctx.fill(); }
            }, { gloss: 0.1 });
        }
        if (b === '1') { // the smuggler: a dark cloak with a lantern
            add(cyl(0.16, 0.5, 0.75, 16), 0.42, TOP + 0.4, 0.1, '#23202b', 0.3); add(B.MeshBuilder.CreateSphere('part', { diameter: 0.3, segments: 10 }, f.scene), 0.42, TOP + 0.85, 0.1, '#23202b', 0.3);
            add(B.MeshBuilder.CreateSphere('part', { diameter: 0.15, segments: 8 }, f.scene), 0.68, TOP + 0.42, -0.02, '#ffcf4a', 0.9);
        }
        return root;
    }
    const own = owner ? f.ownerHex(owner) : '#888';
    if (k === 'camp') { const t = add(cyl(0.02, 0.62, 0.5, 4), 0, TOP + 0.25, 0, own); t.rotation.y = Math.PI / 4; add(box(0.12, 0.2, 0.03), 0, TOP + 0.1, -0.2, '#2a1d12'); return root; }
    if (k === 'town') {
        add(box(0.62, 0.34, 0.42), 0, TOP + 0.17, 0, own); const roof = add(cyl(0.44, 0.44, 0.64, 3), 0, TOP + 0.42, 0, '#f4ead0', 0.2); roof.rotation.z = Math.PI / 2; roof.rotation.x = Math.PI / 2;
        add(box(0.24, 0.72, 0.24), 0.3, TOP + 0.36, 0.06, own); add(cyl(0, 0.36, 0.26, 4), 0.3, TOP + 0.84, 0.06, '#f4ead0', 0.2).rotation.y = Math.PI / 4; return root;
    }
    if (k === 'road') { const [p, q] = ENDS[n].map(c => at(CORNERS[c])), bar = add(box(S * 0.62, 0.15, 0.2), 0, TOP + 0.08, 0, own); bar.rotation.y = -Math.atan2(q[1] - p[1], q[0] - p[0]); return root; }
    if (k === 'harbour') {
        node = slab(f, `harbour-${n}`, { w: 0.92, d: 0.72, h: 0.1, body: '#7a5530', res: 140, draw: (ctx, cw, ch) => { ctx.fillStyle = '#f4e6c4'; ctx.fillRect(0, 0, cw, ch); text(ctx, n === 6 ? '⛵' : ICON[n - 1], cw / 2, ch * 0.36, ch * 0.5, '#000', { font: 'sans-serif' }); text(ctx, n === 6 ? '3 for 1' : '2 for 1', cw / 2, ch * 0.8, ch * 0.28); } });
    } else if (k === 'die') {
        node = slab(f, `die-${n}`, { w: 0.58, d: 0.58, h: 0.4, body: '#f4f0e6', res: 130, draw: (ctx, cw, ch) => { ctx.fillStyle = '#f4f0e6'; ctx.fillRect(0, 0, cw, ch); ctx.fillStyle = '#a3211b'; (PIPS[n] ?? []).forEach(([x, z]) => { ctx.beginPath(); ctx.arc(cw / 2 + x * cw * 0.25, ch / 2 + z * ch * 0.25, cw * 0.1, 0, 7); ctx.fill(); }); } });
    } else if (k === 'good' || k === 'bank') {
        const c = n % 10, many = Math.floor(n / 10), [offer, big] = [w % 10, k === 'good'];
        node = slab(f, `good-${k}-${n}-${b}`, { w: big ? 1.35 : 1.1, d: big ? 1.75 : 1.4, h: big ? 0.05 : 0.04 + many * 0.01, body: '#f2e7cb', res: 110, draw: (ctx, cw, ch) => { good(ctx, c, cw, ch, GOODS[c]); badge(ctx, many, cw, ch); if (offer) { ctx.fillStyle = '#fff'; roundRect(ctx, cw * 0.05, ch * 0.04, cw * 0.55, ch * 0.2, 8); ctx.fill(); text(ctx, big ? `give ${offer}` : 'want', cw * 0.325, ch * 0.145, ch * 0.13, '#a3211b'); } } });
        node.position.y = offer ? 0.3 : 0;
    } else if (k === 'fortune') {
        const c = n % 10, many = Math.floor(n / 10);
        node = slab(f, `landfall-fortune-${n}`, { w: 1.5, d: 2.05, h: 0.05, body: '#efe3f2', res: 110, draw: (ctx, cw, ch) => { ctx.fillStyle = '#efe6d2'; ctx.fillRect(0, 0, cw, ch); ctx.strokeStyle = '#5b3a78'; ctx.lineWidth = 7; ctx.strokeRect(6, 6, cw - 12, ch - 12); text(ctx, CARDS[c][0], cw / 2, ch * 0.36, ch * 0.32, '#000', { font: 'sans-serif' }); text(ctx, CARDS[c][1], cw / 2, ch * 0.68, cw * 0.135); text(ctx, CARDS[c][2], cw / 2, ch * 0.84, cw * 0.1, '#4a4034', { weight: 500 }); if (many > 1) badge(ctx, many, cw, ch); } });
    } else if (k === 'pack') {
        node = slab(f, `landfall-pack-${n}`, { w: 0.95, d: 1.35, h: 0.05 + n * 0.012, body: '#e6dcef', res: 120, draw: (ctx, cw, ch) => { backPattern(ctx, cw, ch, '#5b3a78', 'rgba(255,230,170,0.4)'); ctx.fillStyle = 'rgba(20,16,10,0.75)'; ctx.beginPath(); ctx.arc(cw / 2, ch / 2, cw * 0.32, 0, 7); ctx.fill(); text(ctx, a, cw / 2, ch / 2, cw * 0.34, '#ffe9b0'); } });
    } else {
        node = plate(f, owner, n, { points: 'points', cards: 'cards', fortunes: 'fortune cards', watch: b === '1' ? 'watchmen +2' : 'watchmen', longest: b === '1' ? 'road +2' : 'road', roads: 'roads left', camps: 'camps left', towns: 'towns left' }[k], { w: 1.6, d: LEFT.includes(k) ? 0.75 : 0.85 });
    }
    node.parent = root;
    return root;
}

export default {
    build, piece, seats: true,
    variant(s, i, piece) {
        const w = where(i), n = s.counts[i] ?? 0;
        if (!w) return 'none|0|0';
        switch (w.kind) {
            case 'corner': return `${piece === 'King' ? 'town' : 'camp'}|0|0`;
            case 'edge': return `road|${w.k}|0`;
            case 'land': return n ? `land|${n - 1}|${s.counts[SMUGGLER] === w.k + 1 ? 1 : 0}` : 'none|0|0';
            case 'harbour': return `harbour|${n}|0`;
            case 'die': return n ? `die|${n}|0` : 'none|0|0';
            case 'pack': return `pack|${n}|0`;
            case 'bank': return `bank|${n * 10 + w.k}|${s.counts[WANTING] === w.k + 1 ? 1 : 0}`;
        }
        const near = across(w.seat, s) === 0, giving = s.counts[GIVING] ?? 0;
        if (w.kind === 'good') return near && n ? `good|${n * 10 + w.k}|${Math.floor(giving / 10) === w.k + 1 && s.currentPlayer === w.seat ? giving % 10 : 0}` : 'none|0|0';
        if (w.kind === 'fortune') return near && n ? `fortune|${n * 10 + w.k}|0` : 'none|0|0';
        if (LEFT.includes(w.kind) && !near) return 'none|0|0';
        return `${w.kind}|${n}|${w.kind === 'watch' && s.counts[WATCH] === w.seat || w.kind === 'longest' && s.counts[LONGEST] === w.seat ? 1 : 0}`;
    },
    sync(r, s, next) {
        const moved = swapPieces(r, next).filter(([i, was, now]) => now && !was && ['corner', 'edge'].includes(where(i)?.kind) || now && where(i)?.kind === 'die' || now && was && where(i)?.kind === 'corner');
        flyIn(r, moved, v => v, { drop: 0.7, height: 0.5 });
        return true;
    },
    mark(r, i) { const w = where(i); r.ring(i, r.colours.valid, { corner: 0.5, edge: 0.32, land: 1.15, good: 1.2, bank: 0.95, fortune: 1.3 }[w.kind] ?? 0.9, 0.06); },
};
