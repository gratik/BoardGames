// Landfall: the island on the left, the bank, everyone's plates and your own cards on the right. The cells must match
// LandfallRules, and the numbering of corners and edges Island: both work them out in the same order.
import { startBoard, speckle, slab, plate, swapPieces, flyIn, backPattern, roundRect, text } from './kit.js';

const S = 1.4, TOP = 0.16, OPEN = 100000; // from OPEN up, a trade's amounts are one digit a good
const GOODS = ['timber', 'clay', 'wool', 'grain', 'ore'], ICON = ['🌲', '🧱', '🐑', '🌾', '⛰️'], HEX = ['#2f6b3a', '#a34a28', '#79a83f', '#cf9f2a', '#80848f', '#6f7d6a'];
const CARDS = [['🔦', 'Watchman', 'move the smuggler'], ['🧺', 'Good harvest', 'take any two goods'], ['📜', 'Levy', 'all of one good'], ['⛏️', 'Road gang', 'two free roads'], ['🗿', 'Landmark', 'one point']];

/** An island's lands, corners, edges and harbours: top is its first row, left and right say where a row starts and ends. */
function shape(top, left, right, along) {
    const lands = [], corners = [], ends = [], around = [], times = [];
    for (let r = top; r <= -top; r++) for (let q = left(r); q <= right(r); q++) lands.push([Math.sqrt(3) * (q + r / 2), 1.5 * r]);
    lands.forEach(([lx, ly], l) => {
        around[l] = [0, 1, 2, 3, 4, 5].map(k => {
            const x = lx + Math.sin(k * Math.PI / 3), y = ly - Math.cos(k * Math.PI / 3);
            const at = corners.findIndex(c => Math.abs(c[0] - x) + Math.abs(c[1] - y) < 0.01);
            return at < 0 ? corners.push([x, y]) - 1 : at;
        });
        for (let k = 0; k < 6; k++) {
            const a = around[l][k], b = around[l][(k + 1) % 6], at = ends.findIndex(e => e[0] === a && e[1] === b || e[0] === b && e[1] === a);
            if (at < 0) { ends.push([a, b]); times.push(1); } else times[at]++;
        }
    });
    const middle = e => [(corners[ends[e][0]][0] + corners[ends[e][1]][0]) / 2, (corners[ends[e][0]][1] + corners[ends[e][1]][1]) / 2];
    const turn = e => { const [x, y] = middle(e); return Math.atan2(2 * x, -2 * y); };
    const coast = ends.map((_, e) => e).filter(e => times[e] === 1).sort((a, b) => turn(a) - turn(b));
    const cx = lands.reduce((sum, [x]) => sum + x, 0) / lands.length; // the larger island lies a little to the left
    return { lands, corners, ends, middle, cx, harbours: along.map(k => coast[k]) };
}

// The two layouts: LandfallRules.Layout has the same cells. s is the size of a land, mx the middle of the island, and
// x and z how much further out the panel's things lie than on the small board.
const layout = (n, map, cells, look) => ({ N: n, map, ...cells, ...look, PACK: cells.BANK + 5, HARBOUR: cells.BANK + 8, SMUGGLER: cells.STATE + 3, LONGEST: cells.STATE + 6, WATCH: cells.STATE + 7, GIVING: cells.STATE + 15, WANTING: cells.STATE + 16 });
const SMALL = layout(20, shape(-2, r => Math.max(-2, -2 - r), r => Math.min(2, 2 - r), [0, 3, 7, 10, 13, 17, 20, 23, 27]),
    { EDGE: 60, LAND: 140, BANK: 160, SEATS: 180, STATE: 260 }, { w: 22.4, d: 14.6, s: 1.4, mx: -4.65, x: 0, z: 0 });
const LARGE = layout(24, shape(-3, r => Math.max(-3, -3 - r), r => Math.min(2, 2 - r), [0, 3, 7, 10, 14, 17, 21, 24, 28, 31, 35]),
    { EDGE: 96, LAND: 216, BANK: 336, SEATS: 360, STATE: 504 }, { w: 24.8, d: 16.8, s: 1.24, mx: -4.6, x: 1.2, z: 1.1 });
const of = s => s.counts.length > 400 ? LARGE : SMALL;
const at = (L, [x, y]) => [L.mx + (x - L.map.cx) * L.s, -y * L.s];

function where(i, L) {
    const { map, EDGE, LAND, BANK, SEATS } = L, c = i % L.N;
    if (i < map.corners.length) return { kind: 'corner', k: i };
    if (i >= EDGE && i < EDGE + map.ends.length) return { kind: 'edge', k: i - EDGE };
    if (i >= LAND && i < LAND + map.lands.length) return { kind: 'land', k: i - LAND };
    if (i >= BANK && i < BANK + L.N) return c < 5 ? { kind: 'bank', k: c } : c === 5 ? { kind: 'pack' } : c < 8 ? { kind: 'die', k: c - 6 } : c < 8 + map.harbours.length ? { kind: 'harbour', k: c - 8 } : null;
    if (i < SEATS || i >= L.STATE || c > 17) return null;
    return { seat: Math.floor((i - SEATS) / L.N) + 1, ...(c < 5 ? { kind: 'good', k: c } : c < 13 ? { kind: ['cards', 'points', 'roads', 'camps', 'towns', 'watch', 'longest', 'fortunes'][c - 5] } : { kind: 'fortune', k: c - 13 }) };
}

const across = (seat, s) => { const n = s.players ?? 2; return (seat - (s.viewer ?? 1) + n) % n; }; // 0 is the viewer, then the others from top to bottom
const PLATES = ['points', 'cards', 'fortunes', 'watch', 'longest'], LEFT = ['roads', 'camps', 'towns'];

function place(i, s) {
    const L = of(s), { map, x: X, z: Z } = L, w = where(i, L), k = w.k ?? 0;
    switch (w.kind) {
        case 'corner': return at(L, map.corners[k]);
        case 'edge': return at(L, map.middle(k));
        case 'land': return at(L, map.lands[k]);
        case 'harbour': { const [x, y] = map.middle(map.harbours[k]), d = Math.hypot(x - map.cx, y); return at(L, [x + (x - map.cx) * 0.62 / d, y * (1 + 0.62 / d)]); }
        case 'bank': return [2.95 + X + k * 1.28, 6.2 + Z];
        case 'pack': return [9.35 + X, 6.2 + Z];
        case 'die': return [10.35 + X, 6.55 + Z - k * 0.72];
    }
    const r = across(w.seat, s);
    if (PLATES.includes(w.kind)) return [3.05 + X + PLATES.indexOf(w.kind) * 1.72, r ? 4.55 + Z - (r - 1) * (Z ? 0.98 : 1.02) : 0.85 - Z];
    if (r) return [10, -11];
    if (LEFT.includes(w.kind)) return [3.05 + X + LEFT.indexOf(w.kind) * 1.72, -0.2 - Z];
    return w.kind === 'good' ? [3.1 + X + k * 1.72, -2.05 - Z] : [3.1 + X + k * 1.72, -4.75 - Z];
}

function build(B, scene, mats, s) {
    const n = s.players ?? 2, L = of(s), { map, x: X, z: Z } = L;
    const board = startBoard(B, scene, mats, {
        name: `landfall-${n}`, w: L.w, d: L.d, res: 74, wood: ['#4a3524', '#2a1c12', 73], beta: 0.42,
        draw: (ctx, px, res) => {
            speckle(ctx, L.w * res, L.d * res, '#3f86a6', 'rgba(10,50,80,0.10)', 'rgba(255,255,255,0.10)', 16000);
            const hex = (grow, fill) => { ctx.fillStyle = fill; map.lands.forEach(([x, y]) => { ctx.beginPath(); for (let k = 0; k < 6; k++) ctx.lineTo(...px(...at(L, [x + Math.sin(k * Math.PI / 3) * grow, y - Math.cos(k * Math.PI / 3) * grow]))); ctx.closePath(); ctx.fill(); }); };
            hex(1.42, 'rgba(255,255,255,0.18)'); hex(1.27, 'rgba(255,255,255,0.25)'); hex(1.15, '#ecd9a5');
            map.harbours.forEach((e, k) => { const [hx, hz] = place(L.HARBOUR + k, s); map.ends[e].forEach(c => { ctx.strokeStyle = '#6b4a2a'; ctx.lineWidth = 0.13 * res; ctx.setLineDash([7, 4]); ctx.beginPath(); ctx.moveTo(...px(hx, hz)); ctx.lineTo(...px(...at(L, map.corners[c]))); ctx.stroke(); ctx.setLineDash([]); }); });
            const [x0, y0] = px(2.05 + X, 7.1 + Z); ctx.fillStyle = 'rgba(30,38,46,0.93)'; roundRect(ctx, x0, y0, 9 * res, (14.2 + 2 * Z) * res, 18); ctx.fill();
            const say = (t, x, z) => text(ctx, t, ...px(x, z), 0.26 * res, 'rgba(255,240,205,0.8)', { weight: 600 });
            say('the bank', 2.95 + X, 5.38 + Z); say('fortune', 9.35 + X, 5.38 + Z); say('your goods', 3.1 + X, -0.95 - Z); say('your fortune cards', 3.4 + X, -3.45 - Z);
            // What things cost, along the foot.
            ['⛺ 🌲🧱🐑🌾', '🏠 🌾🌾⛰️⛰️⛰️', '🛤️ 🌲🧱', '🎴 🐑🌾⛰️'].forEach((t, k) => text(ctx, t, ...px(3.25 + X + [0, 2.45, 4.75, 6.55][k], -6.45 - Z), 0.31 * res, '#fff', { font: 'sans-serif' }));
        },
    });
    for (let i = 0; i < L.STATE; i++) {
        const w = where(i, L);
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
    const [k, a, b, size, slope] = variant.split('|'), n = +a, w = +b, root = f.root('landfall'), B = f.B;
    if (size) root.scaling.setAll(+size); // what stands on the larger island is as much smaller as its lands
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
    if (k === 'road') { const bar = add(box(S * 0.62, 0.15, 0.2), 0, TOP + 0.08, 0, own); bar.rotation.y = +slope; return root; }
    if (k === 'harbour') {
        node = slab(f, `harbour-${n}`, { w: 0.92, d: 0.72, h: 0.1, body: '#7a5530', res: 140, draw: (ctx, cw, ch) => { ctx.fillStyle = '#f4e6c4'; ctx.fillRect(0, 0, cw, ch); text(ctx, n === 6 ? '⛵' : ICON[n - 1], cw / 2, ch * 0.36, ch * 0.5, '#000', { font: 'sans-serif' }); text(ctx, n === 6 ? '3 for 1' : '2 for 1', cw / 2, ch * 0.8, ch * 0.28); } });
    } else if (k === 'die') {
        node = slab(f, `die-${n}`, { w: 0.58, d: 0.58, h: 0.4, body: '#f4f0e6', res: 130, draw: (ctx, cw, ch) => { ctx.fillStyle = '#f4f0e6'; ctx.fillRect(0, 0, cw, ch); ctx.fillStyle = '#a3211b'; (PIPS[n] ?? []).forEach(([x, z]) => { ctx.beginPath(); ctx.arc(cw / 2 + x * cw * 0.25, ch / 2 + z * ch * 0.25, cw * 0.1, 0, 7); ctx.fill(); }); } });
    } else if (k === 'good' || k === 'bank') {
        const c = n % 10, many = Math.floor(n / 10), [offer, big] = [w % 10, k === 'good'];
        node = slab(f, `good-${k}-${n}-${b}`, { w: big ? 1.35 : 1.1, d: big ? 1.75 : 1.4, h: big ? 0.05 : 0.04 + many * 0.01, body: '#f2e7cb', res: 110, draw: (ctx, cw, ch) => { good(ctx, c, cw, ch, GOODS[c]); badge(ctx, many, cw, ch); if (offer) { ctx.fillStyle = '#fff'; roundRect(ctx, cw * 0.05, ch * 0.04, cw * 0.55, ch * 0.2, 8); ctx.fill(); text(ctx, big ? `give ${offer}` : offer > 1 ? `want ${offer}` : 'want', cw * 0.325, ch * 0.145, ch * 0.13, '#a3211b'); } } });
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
        const L = of(s), w = where(i, L), n = s.counts[i] ?? 0, size = L.s / S;
        // How many of a good have been clicked for a trade, to give or to ask for.
        const picked = (cell, one) => { const v = s.counts[cell] ?? 0; return v >= OPEN ? Math.floor((v - OPEN) / 10 ** w.k) % 10 : one(v); };
        if (!w) return 'none|0|0';
        switch (w.kind) {
            case 'corner': return `${piece === 'King' ? 'town' : 'camp'}|0|0|${size}`;
            case 'edge': { const [p, q] = L.map.ends[w.k].map(c => at(L, L.map.corners[c])); return `road|0|0|${size}|${-Math.atan2(q[1] - p[1], q[0] - p[0])}`; }
            case 'land': return n ? `land|${n - 1}|${s.counts[L.SMUGGLER] === w.k + 1 ? 1 : 0}|${size}` : 'none|0|0';
            case 'harbour': return `harbour|${n}|0|${size}`;
            case 'die': return n ? `die|${n}|0` : 'none|0|0';
            case 'pack': return `pack|${n}|0`;
            case 'bank': return `bank|${n * 10 + w.k}|${picked(L.WANTING, v => v === w.k + 1 ? 1 : 0)}`;
        }
        const near = across(w.seat, s) === 0;
        if (w.kind === 'good') return near && n ? `good|${n * 10 + w.k}|${s.currentPlayer === w.seat ? picked(L.GIVING, v => Math.floor(v / 10) === w.k + 1 ? v % 10 : 0) : 0}` : 'none|0|0';
        if (w.kind === 'fortune') return near && n ? `fortune|${n * 10 + w.k}|0` : 'none|0|0';
        if (LEFT.includes(w.kind) && !near) return 'none|0|0';
        return `${w.kind}|${n}|${w.kind === 'watch' && s.counts[L.WATCH] === w.seat || w.kind === 'longest' && s.counts[L.LONGEST] === w.seat ? 1 : 0}`;
    },
    sync(r, s, next) {
        const L = of(s), kind = i => where(i, L)?.kind;
        const moved = swapPieces(r, next).filter(([i, was, now]) => now && !was && ['corner', 'edge'].includes(kind(i)) || now && kind(i) === 'die' || now && was && kind(i) === 'corner');
        flyIn(r, moved, v => v, { drop: 0.7, height: 0.5 });
        return true;
    },
    mark(r, i, s) { const w = where(i, of(s)); r.ring(i, r.colours.valid, { corner: 0.5, edge: 0.32, land: 1.15, good: 1.2, bank: 0.95, fortune: 1.3 }[w.kind] ?? 0.9, 0.06); },
};
