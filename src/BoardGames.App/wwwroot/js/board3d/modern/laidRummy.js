// Okey 101 and Remi etalat: sets on a felt, a row of discards, and the viewer's rack in front. The cells must match LaidRummyRules.
import { startBoard, speckle, slab, plate, swapPieces, flyIn, sideOf, roundRect, backPattern, text } from './kit.js';
import { numberTile } from './tileRummy.js';

const N = 32, ROWS = 8, COLS = 26, RACKS = 9 * N, RACK = 45, PLATES = 15 * N, TURNED = PLATES + 6, WALL = PLATES + 7, DISCARDS = 20 * N, DISCARD_CELLS = 3 * N, BOOKS = 31 * N, DRAWN = BOOKS, PICKS = BOOKS + 4;
const SX = 0.52, SZ = 0.76, MIDZ = 1.55, W = 14.6, D = 13, LINE = 26, TILES = 105;
const onTable = i => i < ROWS * N && i % N < COLS, isRack = i => i >= RACKS && i < RACKS + 4 * RACK, seatOf = i => Math.floor((i - RACKS) / RACK) + 1;
const isPicked = (s, k) => ((s.counts[PICKS + Math.floor(k / 24)] ?? 0) >> k % 24 & 1) === 1;
/** The number the wild tiles have in Okey 101: the next after the tile turned up, in its colour. */
const okeyOf = s => { const t = s.counts[TURNED] ?? 0; return s.game === 'Okey101' && t ? Math.floor((t - 1) / 26) * 26 + ((t - 1) % 13 + 1) % 13 + 1 : 0; };

function farPlace(seat, s) {
    const n = (s.players ?? 2) - 1, side = sideOf(seat, s), k = n === 1 ? 0 : n === 2 ? (side === 1 ? 0 : 1) : side - 1;
    return { x: (k - (n - 1) / 2) * (W / n), room: Math.min(W / n - 2, 6) };
}
const near = (seat, s) => sideOf(seat, s) === 0;

function place(i, s) {
    if (onTable(i)) return [(i % N - (COLS - 1) / 2) * SX, MIDZ + ((ROWS - 1) / 2 - Math.floor(i / N)) * SZ];
    if (isRack(i)) {
        const seat = seatOf(i), k = (i - RACKS) % RACK;
        if (near(seat, s)) return [(k % 23 - 11) * 0.6, k < 23 ? -4.75 : -5.6];
        const f = farPlace(seat, s);
        return [f.x - f.room / 2 - 0.3 + (k % 23) * (f.room / 23), k < 23 ? 5.95 : 5.5];
    }
    if (i === TURNED) return [5.35, -2.5];
    if (i === WALL) return [6.5, -2.5];
    if (i < DISCARDS) { const seat = i - PLATES + 1; if (near(seat, s)) return [5.95, -3.4]; const f = farPlace(seat, s); return [f.x + f.room / 2 + 0.35, 5.75]; }
    const k = i - DISCARDS;
    return [-6.75 + (k % LINE) * 0.42, -2.35 - Math.floor(k / LINE) * 0.56];
}

function build(B, scene, mats, s) {
    const board = startBoard(B, scene, mats, {
        name: `laid-rummy-${s.players ?? 2}-${s.game}`, w: W, d: D, res: 76, wood: ['#6b4226', '#3d2413', 29], beta: 0.4,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, D * res, s.game === 'Okey101' ? '#2d5a3d' : '#3d4a72', 'rgba(0,10,20,0.14)', 'rgba(255,255,255,0.05)', 18000);
            const box = (x, z, w, d, fill, r = 16) => { const [a, b] = px(x - w / 2, z + d / 2); ctx.fillStyle = fill; roundRect(ctx, a, b, w * res, d * res, r); ctx.fill(); };
            box(0, MIDZ, COLS * SX + 0.3, ROWS * SZ + 0.2, 'rgba(255,255,255,0.07)');
            box(-1.5, -2.9, 11.1, 1.85, 'rgba(0,0,0,0.16)');
            text(ctx, 'discards', ...px(3.35, -3.72), 0.2 * res, 'rgba(255,255,255,0.6)');
            text(ctx, 'turned up', ...px(5.35, -2.97), 0.17 * res, 'rgba(255,255,255,0.7)');
            box(0, -5.18, 14.1, 1.78, '#7d5230'); box(0, -5.18, 13.9, 1.64, '#96673f');
            for (let p = 1; p <= (s.players ?? 2); p++) if (!near(p, s)) { const f = farPlace(p, s); box(f.x - 0.25, 5.75, f.room + 0.5, 1.05, '#7d5230', 10); }
        },
    });
    for (let i = 0; i < ROWS * N; i++) if (onTable(i)) board.spot(i, ...place(i, s), SX, SZ);
    for (let p = 1; p <= (s.players ?? 2); p++) {
        for (let k = 0; k < RACK; k++) { const i = RACKS + (p - 1) * RACK + k; board.spot(i, ...place(i, s), near(p, s) ? 0.58 : 0.2, near(p, s) ? 0.8 : 0.4); }
        board.spot(PLATES + p - 1, ...place(PLATES + p - 1, s), 1);
    }
    board.spot(TURNED, ...place(TURNED, s), 0.6, 0.8);
    for (let k = 0; k < DISCARD_CELLS; k++) board.spot(DISCARDS + k, ...place(DISCARDS + k, s), 0.4, 0.54);
    return board;
}

function piece(f, kind, owner, variant) {
    const [k, a, where, picked, okey, wall] = variant.split('|'), n = +a, wild = +okey;
    if (k === 'none') return null;
    if (k === 'p') return plate(f, owner, a, 'tiles', { w: 1, d: 0.62 });
    if (n === 0) return slab(f, 'rummy-back', { w: where === 'near' ? 0.54 : 0.24, d: where === 'near' ? 0.74 : 0.42, h: 0.1, body: '#efe6d0', draw: (ctx, w, h) => backPattern(ctx, w, h, '#a9793f') });
    const [w, d] = where === 'near' || where === 'up' ? [0.56, 0.75] : where === 'row' ? [0.4, 0.53] : [SX * 0.97, 0.7];
    const tile = numberTile(f, n, w, d, where, { okey: wild, blank: wild > 0 && n < 105 && Math.floor((n - 1) / 26) === Math.floor((wild - 1) / 26) && (n - 1) % 13 === (wild - 1) % 13 && where !== 'up', lift: picked === '1' ? 0.16 : 0 });
    if (picked === '1') {
        const glow = f.B.MeshBuilder.CreateBox('laid-picked', { width: w + 0.07, height: 0.05, depth: d + 0.1 }, f.scene);
        glow.position.y = 0.12; glow.material = f.mats.plastic('#ffd84a', { emissive: 0.5 }); glow.parent = tile;
    }
    if (where === 'up') { // the wall beside the tile turned up, with how many are left in it
        const pile = slab(f, `laid-wall-${wall}`, { w: 0.95, d: 0.75, h: 0.34, body: '#efe6d0', draw: (ctx, cw, ch) => { backPattern(ctx, cw, ch, '#a9793f'); ctx.fillStyle = 'rgba(60,35,12,0.85)'; roundRect(ctx, cw * 0.2, ch * 0.2, cw * 0.6, ch * 0.6, 12); ctx.fill(); text(ctx, wall, cw / 2, ch * 0.52, ch * 0.42, '#fff'); } });
        pile.parent = tile; pile.position.x = 1.15;
    }
    return tile;
}

export default {
    build, piece, seats: true,
    variant(s, i, kind) {
        const n = s.counts[i] ?? 0, okey = okeyOf(s);
        if (i >= PLATES && i < PLATES + 4) return `p|${n}`;
        if (i === TURNED) return `t|${n}|up|0|0|${TILES - (s.counts[DRAWN] ?? 0)}`;
        if (i >= DISCARDS) return kind === 'Miss' ? 'none' : `t|${n}|row|0|${okey}`;
        if (onTable(i)) return `t|${n}|table|0|${okey}`;
        const own = near(seatOf(i), s);
        // Whose turn it is decides whose picks these are.
        return `t|${n}|${own ? 'near' : 'far'}|${own && n && s.currentPlayer === seatOf(i) && isPicked(s, (i - RACKS) % RACK) ? 1 : 0}|${okey}`;
    },
    sync(r, s, next) {
        const changed = swapPieces(r, next).filter(([i, was, now]) => (i < PLATES || i >= DISCARDS) && now?.variant !== 'none' && !(was && now && was.variant.split('|')[1] === now.variant.split('|')[1]));
        flyIn(r, changed, v => v.split('|')[1], { height: 0.5, drop: 0.5, skip: (i, now) => now.variant.startsWith('t|0|') });
        return true;
    },
    mark(r, i) { if (isRack(i)) return; r.ring(i, r.colours.valid, i >= DISCARDS ? 0.42 : 0.5, 0.035); },
};
