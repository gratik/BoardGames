// Tilewright: glazed tiles on trays, and each player's rows and wall. The cells must match TilewrightRules.
import { startBoard, speckle, slab, plate, swapPieces, flyIn, sideOf, roundRect, text } from './kit.js';

const N = 30, U = 0.56, CENTRE = 20 * N, FIRST = 6, MID = 6.1, FW = 6.6, FH = 4.75;
const COLOURS = ['#2f6fd0', '#f0b52e', '#cf3b32', '#2f9a6a', '#f3f1ea'], INKS = ['#cfe2ff', '#a65f10', '#ffd9c7', '#c9f3d9', '#4a6fae'];
const COST = [1, 1, 2, 2, 2, 3, 3];
const wallColour = (r, c) => ((c - 2 * r) % 5 + 5) % 5;

function part(i) {
    let r = Math.floor(i / N), c = i % N;
    if (r >= 17 || r === 8 || c === 12 || c >= 25) return null;
    const seat = Math.floor(r / 9) * 2 + Math.floor(c / 13) + 1;
    r %= 9; c %= 13;
    if (r < 5 && c < 5) return c >= 4 - r ? { seat, kind: 'r', r, c } : null;
    if (r < 5 && c >= 6 && c < 11) return { seat, kind: 'w', r, c: c - 6 };
    if (r === 6 && c < 7) return { seat, kind: 'f', r, c };
    return r === 7 && c === 0 ? { seat, kind: 'p', r, c } : null;
}
const trayOf = i => { const r = Math.floor(i / N), c = i % N; return r === 18 && c < 24 && c % 5 < 4 ? Math.floor(c / 5) : r === 19 && c < 19 && c % 5 < 4 ? 5 + Math.floor(c / 5) : -1; };

/** The middle of a seat's board: the viewer near left, then round the table. */
function centre(seat, s) {
    const side = sideOf(seat, s), x = MID / 2 + FW / 2;
    if ((s.players ?? 2) === 2) return [side ? x : -x, 0];
    return [side < 2 ? -x : x, side === 0 || side === 3 ? -FH / 2 - 0.05 : FH / 2 + 0.05];
}
const inBoard = (kind, r, c) => kind === 'r' ? [-2.95 + c * U, 1.95 - r * U] : kind === 'w' ? [0.4 + c * U, 1.95 - r * U] : kind === 'f' ? [-2.95 + c * U * 0.98, -1.55] : [2.2, -1.55];
const tray = (t, n) => { const a = Math.PI / 2 - t * 2 * Math.PI / n; return [Math.cos(a) * 2.3, Math.sin(a) * 2.3]; };

function place(i, s) {
    const p = part(i);
    if (p) { const [x, z] = centre(p.seat, s), [a, b] = inBoard(p.kind, p.r, p.c); return [x + a, z + b]; }
    if (i >= CENTRE) { const k = i - CENTRE; return [(k % 6 - 2.5) * 0.45, (1 - Math.floor(k / 6) * 0.45)]; }
    const [x, z] = tray(trayOf(i), 2 * (s.players ?? 2) + 1), k = i % N % 5;
    return [x + (k % 2 - 0.5) * 0.47, z + (0.5 - Math.floor(k / 2)) * 0.47];
}

/** Paints one tile's pattern on a square 100 across. */
function drawTile(ctx, t, w, h, faint) {
    ctx.save(); ctx.scale(w / 100, h / 100);
    if (faint) ctx.globalAlpha = 0.28;
    ctx.fillStyle = COLOURS[t]; ctx.fillRect(0, 0, 100, 100);
    ctx.fillStyle = ctx.strokeStyle = INKS[t]; ctx.lineWidth = 6;
    const disc = (x, y, r) => { ctx.beginPath(); ctx.arc(x, y, r, 0, 7); ctx.fill(); };
    if (t === 0) { for (let k = 0; k < 8; k++) { ctx.save(); ctx.translate(50, 50); ctx.rotate(k * Math.PI / 4); ctx.beginPath(); ctx.ellipse(0, -25, 7, 17, 0, 0, 7); ctx.fill(); ctx.restore(); } disc(50, 50, 7); }
    else if (t === 1) { ctx.save(); ctx.translate(50, 50); ctx.rotate(Math.PI / 4); for (const r of [44, 27, 10]) ctx.strokeRect(-r, -r, r * 2, r * 2); ctx.restore(); }
    else if (t === 2) { for (const [x, y] of [[0, 0], [100, 0], [0, 100], [100, 100]]) for (const r of [24, 42]) { ctx.beginPath(); ctx.arc(x, y, r, 0, 7); ctx.stroke(); } disc(50, 50, 11); }
    else if (t === 3) { for (const [x, y, a] of [[30, 30, 0], [70, 30, 1], [70, 70, 2], [30, 70, 3]]) { ctx.save(); ctx.translate(x, y); ctx.rotate(Math.PI / 4 + a * Math.PI / 2); ctx.beginPath(); ctx.ellipse(0, 0, 21, 9, 0, 0, 7); ctx.fill(); ctx.restore(); } }
    else { ctx.beginPath(); ctx.moveTo(50, 8); ctx.lineTo(50, 92); ctx.moveTo(8, 50); ctx.lineTo(92, 50); ctx.stroke(); for (const [x, y] of [[27, 27], [73, 27], [27, 73], [73, 73]]) disc(x, y, 10); }
    ctx.strokeStyle = 'rgba(0,0,0,0.35)'; ctx.lineWidth = 5; ctx.strokeRect(2, 2, 96, 96);
    ctx.restore();
}

function build(B, scene, mats, s) {
    const n = s.players ?? 2, W = MID + FW * 2 + 0.2, D = n > 2 ? FH * 2 + 0.3 : 6;
    const board = startBoard(B, scene, mats, {
        name: `tilewright-${n}${s.variant === 1 ? '-open' : ''}`, w: W, d: D, res: 80, wood: ['#4a5a66', '#2c3842', 17], beta: 0.45,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, D * res, '#d8c9ac', 'rgba(90,70,40,0.1)', 'rgba(255,255,255,0.14)', 16000);
            const box = (x, z, w, d, fill, r = 14) => { const [a, b] = px(x - w / 2, z + d / 2); ctx.fillStyle = fill; roundRect(ctx, a, b, w * res, d * res, r); ctx.fill(); };
            for (let p = 1; p <= n; p++) {
                const [x, z] = centre(p, s);
                box(x, z, FW - 0.15, FH - 0.1, '#f2e8d3', 22);
                for (let r = 0; r < 5; r++) {
                    for (let c = 4 - r; c < 5; c++) { const [a, b] = inBoard('r', r, c); box(x + a, z + b, U * 0.92, U * 0.92, 'rgba(110,80,40,0.28)', 6); }
                    for (let c = 0; c < 5; c++) {
                        const [a, b] = inBoard('w', r, c), [q, t] = px(x + a - U * 0.46, z + b + U * 0.46);
                        if (s.variant === 1) { box(x + a, z + b, U * 0.92, U * 0.92, 'rgba(90,100,110,0.3)', 6); continue; } // the open wall: any colour anywhere
                        ctx.save(); ctx.translate(q, t); drawTile(ctx, wallColour(r, c), U * 0.92 * res, U * 0.92 * res, true); ctx.restore();
                    }
                    const [q, t] = px(x - 0.28, z + 1.95 - r * U); text(ctx, '▸', q, t, 20, 'rgba(110,80,40,0.8)');
                }
                for (let c = 0; c < 7; c++) { const [a, b] = inBoard('f', 0, c); box(x + a, z + b, U * 0.9, U * 0.9, 'rgba(150,50,30,0.25)', 6); const [q, t] = px(x + a, z + b + 0.42); text(ctx, `−${COST[c]}`, q, t, 17, '#8c3522'); }
            }
            for (let t = 0; t < 2 * n + 1; t++) { const [x, z] = tray(t, 2 * n + 1), [a, b] = px(x, z); ctx.fillStyle = 'rgba(60,45,30,0.25)'; ctx.beginPath(); ctx.arc(a + 3, b + 4, 0.68 * res, 0, 7); ctx.fill(); ctx.fillStyle = '#b98a5c'; ctx.beginPath(); ctx.arc(a, b, 0.66 * res, 0, 7); ctx.fill(); ctx.strokeStyle = '#8d623a'; ctx.lineWidth = 5; ctx.stroke(); }
        },
    });
    for (let i = 0; i < CENTRE + N; i++) {
        const p = part(i), t = trayOf(i);
        if (p ? p.seat <= n : i >= CENTRE || t >= 0 && t < 2 * n + 1) board.spot(i, ...place(i, s), p?.kind === 'p' ? 1.3 : p ? U * 0.96 : 0.44);
    }
    return board;
}

function piece(f, kind, owner, variant) {
    const [k, a, b] = variant.split('|');
    if (k === 'p') return plate(f, owner, a, 'points', { w: 1.4, d: 0.8 });
    const t = +a, size = +b;
    if (t === FIRST) return slab(f, `tilewright-first-${size}`, { w: size, d: size, h: 0.12, body: '#e8dcc0', res: 220, draw: (ctx, w, h) => { ctx.fillStyle = '#2b2620'; ctx.fillRect(0, 0, w, h); text(ctx, '1st', w / 2, h / 2, h * 0.5, '#ffe9b0'); } });
    return slab(f, `tilewright-${t}-${size}`, { w: size, d: size, h: 0.14, body: COLOURS[t - 1], res: 220, gloss: 0.9, draw: (ctx, w, h) => drawTile(ctx, t - 1, w, h) });
}

export default {
    build, piece, seats: true,
    variant(s, i) { const p = part(i), n = s.counts[i] ?? 0; return p?.kind === 'p' ? `p|${n}` : `t|${n}|${p ? U * 0.9 : 0.42}`; },
    sync(r, s, next) {
        const changed = swapPieces(r, next).filter(([i]) => part(i)?.kind !== 'p');
        flyIn(r, changed, v => v.split('|')[1], { height: 0.7, drop: 0.5 });
        return true;
    },
    mark(r, i) { if (part(i)) r.dot(i, r.colours.valid, U * 0.32, 0.75); else r.ring(i, r.colours.valid, 0.5, 0.03); },
};
