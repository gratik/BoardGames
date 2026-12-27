// Tile Rummy: numbered tiles on a felt, the viewer's rack in front. The cells must match TileRummyRules.
import { startBoard, speckle, slab, plate, swapPieces, flyIn, sideOf, roundRect, backPattern, text } from './kit.js';

const N = 30, ROWS = 9, COLS = 26, RACKS = 9 * N, RACK = 45, PLATES = 15 * N, SX = 0.52, SZ = 0.76, MIDZ = 0.75, W = 14.6, D = 11;
const COLOURS = ['#23262e', '#d02a2a', '#2459c4', '#e07a12'];
const onTable = i => i < ROWS * N && i % N < COLS, seatOf = i => Math.floor((i - RACKS) / RACK) + 1;

/** The other players' racks stand along the far edge, side by side. */
function farPlace(seat, s) {
    const n = (s.players ?? 2) - 1, side = sideOf(seat, s), k = n === 1 ? 0 : n === 2 ? (side === 1 ? 0 : 1) : side - 1;
    return { x: (k - (n - 1) / 2) * (W / n), room: Math.min(W / n - 2, 6) };
}
const near = (seat, s) => sideOf(seat, s) === 0;

function place(i, s) {
    if (onTable(i)) return [(i % N - (COLS - 1) / 2) * SX, MIDZ + ((ROWS - 1) / 2 - Math.floor(i / N)) * SZ];
    if (i >= PLATES) { const seat = i - PLATES + 1; if (near(seat, s)) return [6.4, -3.45]; const f = farPlace(seat, s); return [f.x + f.room / 2 + 0.35, 4.9]; }
    const seat = seatOf(i), k = (i - RACKS) % RACK;
    if (near(seat, s)) return [(k % 23 - 11) * 0.6, k < 23 ? -4.15 : -4.95];
    const f = farPlace(seat, s);
    return [f.x - f.room / 2 - 0.3 + (k % 23) * (f.room / 23), k < 23 ? 5.05 : 4.6];
}

function build(B, scene, mats, s) {
    const board = startBoard(B, scene, mats, {
        name: `tile-rummy-${s.players ?? 2}`, w: W, d: D, res: 76, wood: ['#6b4226', '#3d2413', 29], beta: 0.42,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, D * res, '#2f6b63', 'rgba(0,20,20,0.14)', 'rgba(255,255,255,0.05)', 18000);
            const box = (x, z, w, d, fill, r = 16) => { const [a, b] = px(x - w / 2, z + d / 2); ctx.fillStyle = fill; roundRect(ctx, a, b, w * res, d * res, r); ctx.fill(); };
            box(0, MIDZ, COLS * SX + 0.3, ROWS * SZ + 0.2, 'rgba(255,255,255,0.07)');
            ctx.fillStyle = 'rgba(255,255,255,0.12)';
            for (let r = 0; r <= ROWS; r++) { const [a, b] = px(-COLS * SX / 2, MIDZ + (ROWS / 2 - r) * SZ); ctx.fillRect(a, b - 1, COLS * SX * res, 2); }
            box(0, -4.55, 14.1, 1.7, '#7d5230'); box(0, -4.55, 13.9, 1.56, '#96673f');
            for (let p = 1; p <= (s.players ?? 2); p++) if (!near(p, s)) { const f = farPlace(p, s); box(f.x - 0.25, 4.85, f.room + 0.5, 1.05, '#7d5230', 10); }
        },
    });
    for (let i = 0; i < ROWS * N; i++) if (onTable(i)) board.spot(i, ...place(i, s), SX, SZ);
    for (let p = 1; p <= (s.players ?? 2); p++) {
        for (let k = 0; k < RACK; k++) { const i = RACKS + (p - 1) * RACK + k; board.spot(i, ...place(i, s), near(p, s) ? 0.58 : 0.2, near(p, s) ? 0.78 : 0.4); }
        board.spot(PLATES + p - 1, ...place(PLATES + p - 1, s), 1);
    }
    return board;
}

function piece(f, kind, owner, variant) {
    const [k, a, b] = variant.split('|'), n = +a;
    if (k === 'p') return plate(f, owner, a, 'tiles', { w: 1, d: 0.62 });
    if (n === 0) return slab(f, 'rummy-back', { w: b === 'near' ? 0.54 : 0.24, d: b === 'near' ? 0.74 : 0.42, h: 0.1, body: '#efe6d0', draw: (ctx, w, h) => backPattern(ctx, w, h, '#a9793f') });
    const [w, d] = b === 'near' ? [0.56, 0.75] : [SX * 0.97, 0.7];
    return numberTile(f, n, w, d, b);
}

/** One numbered tile. okey: the number a wild tile really is, for Okey; blank: the tile without a number that stands for it. */
export function numberTile(f, n, w, d, size, { okey = 0, blank = false, lift = 0 } = {}) {
    const joker = n > 104, is = joker && okey ? okey : n, colour = COLOURS[Math.floor((is - 1) / 26)], num = (is - 1) % 13 + 1;
    return slab(f, `rummy-${joker ? 'joker' : ''}${okey || !joker ? `${colour}-${num}` : ''}${blank ? '-blank' : ''}-${size}`, {
        w, d, h: 0.12, y: lift, body: '#f5edda', res: 190, gloss: 0.55, draw: (ctx, cw, ch) => {
            ctx.fillStyle = '#fbf5e6'; ctx.fillRect(0, 0, cw, ch);
            ctx.strokeStyle = 'rgba(120,90,40,0.35)'; ctx.lineWidth = 3; roundRect(ctx, 4, 4, cw - 8, ch - 8, 10); ctx.stroke();
            if (joker && !okey) {
                ctx.save(); ctx.translate(cw / 2, ch * 0.45); ctx.fillStyle = '#8b3fc0'; ctx.beginPath();
                for (let q = 0; q < 10; q++) { const r = q % 2 ? 14 : 34; ctx.lineTo(Math.sin(q * Math.PI / 5) * r, -Math.cos(q * Math.PI / 5) * r); }
                ctx.fill(); ctx.restore();
                text(ctx, 'any', cw / 2, ch * 0.84, ch * 0.16, '#8b3fc0');
                return;
            }
            if (joker) { ctx.fillStyle = '#ffd95e'; roundRect(ctx, 7, 7, cw - 14, ch - 14, 9); ctx.fill(); }
            if (blank) { ctx.strokeStyle = colour; ctx.lineWidth = ch * 0.035; ctx.beginPath(); ctx.arc(cw / 2, ch * 0.42, ch * 0.27, 0, 7); ctx.stroke(); }
            text(ctx, `${num}`, cw / 2, ch * 0.42, ch * (blank ? 0.32 : 0.56), colour, { font: 'Arial, sans-serif', weight: 800 });
            // A shape for each colour, so that nobody needs to tell colours apart.
            ctx.fillStyle = colour; const x = cw / 2, y = ch * 0.84, r = ch * 0.075, c = Math.floor((is - 1) / 26);
            ctx.beginPath();
            if (c === 0) ctx.rect(x - r, y - r, r * 2, r * 2); else if (c === 1) ctx.arc(x, y, r * 1.1, 0, 7);
            else if (c === 2) { ctx.moveTo(x, y - r * 1.2); ctx.lineTo(x + r * 1.2, y + r); ctx.lineTo(x - r * 1.2, y + r); } else { ctx.moveTo(x, y - r * 1.4); ctx.lineTo(x + r * 1.3, y); ctx.lineTo(x, y + r * 1.4); ctx.lineTo(x - r * 1.3, y); }
            ctx.fill();
        },
    });
}

export default {
    build, piece, seats: true,
    variant(s, i) {
        const n = s.counts[i] ?? 0;
        if (i >= PLATES) return `p|${n}`;
        return `t|${n}|${onTable(i) ? 'table' : near(seatOf(i), s) ? 'near' : 'far'}`;
    },
    sync(r, s, next) {
        const changed = swapPieces(r, next).filter(([i]) => i < PLATES);
        // Tiles only shuffling along a rack slide without a sound; the backs on other racks don't move at all.
        flyIn(r, changed, v => v.split('|')[1], { height: 0.5, drop: 0.5, skip: (i, now) => now.variant.startsWith('t|0|') });
        return true;
    },
    mark(r, i) { if (onTable(i)) r.dot(i, r.colours.valid, 0.3, 0.8); else r.ring(i, r.colours.valid, 0.62, 0.03); },
};
