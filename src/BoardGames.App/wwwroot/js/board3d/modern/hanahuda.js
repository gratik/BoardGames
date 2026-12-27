// Hanahuda: the flower cards on a cloth for two to four, with each side's taken cards in one row. The cells must match HanahudaRules.
import { startBoard, speckle, slab, plate, swapPieces, flyIn, sideOf, roundRect, text } from './kit.js';
import { drawFlowerCard, drawFlowerBack } from './flowerCards.js';

const N = 16, FIELD = 3 * N, TAKEN = 6 * N, STATE = 9 * N, W = 20.8, RATIO = 1.6;
const NEAR = 1.85, FAR = 0.82, MID = 1.3, WON = 0.92;
const FIFTIES = [1, 5, 9, 29, 41, 45], TENS = [13, 17, 21, 25, 30, 33, 37, 42, 46];
const RIBBONS = [2, 6, 10, 22, 34, 38, 14, 18, 26, 43]; // the threes that make a set, side by side

// Taken cards lie by kind, overlapping, each always in the same place: a gap is a card still to be had.
const PLACE = [], HEADS = [];
{
    const plains = Array.from({ length: 48 }, (_, k) => k + 1).filter(c => ![...FIFTIES, ...TENS, ...RIBBONS].includes(c));
    let x = -W / 2 + 0.45;
    for (const [name, cards, step] of [['Fifties', FIFTIES, 0.5], ['Ribbons', RIBBONS, 0.44], ['Tens', TENS, 0.44], ['Plains', plains, 0.175]]) {
        HEADS.push([name, x, x + step * (cards.length - 1) + WON]);
        cards.forEach((c, k) => { PLACE[c] = [x + WON / 2 + k * step, k * 0.012]; });
        x += step * (cards.length - 1) + WON + 0.2;
    }
}

const playersOf = s => s.players ?? 2, sidesOf = s => playersOf(s) === 4 ? 2 : playersOf(s);
const sideOfSeat = (seat, s) => playersOf(s) === 4 ? (seat - 1) % 2 : seat - 1;
/** Seats and sides counted from the viewer: 0 is the viewer, or the viewer's side. */
const seatFrom = (seat, s) => (seat - (s.viewer ?? 1) + playersOf(s)) % playersOf(s);
const sideFrom = (side, s) => (side - sideOfSeat(s.viewer ?? 1, s) + sidesOf(s)) % sidesOf(s);

/** How far up the cloth each row lies, from the viewer's hand at the bottom. */
function rows(s) {
    const others = sidesOf(s) - 1, won = WON * RATIO, heights = [NEAR * RATIO, won, 2 * MID * RATIO + 0.15, ...Array(others).fill(won), FAR * RATIO], gaps = [0.22, 0.32, 0.32, ...Array(others).fill(0.22)];
    const d = heights.reduce((a, b) => a + b, 0) + gaps.reduce((a, b) => a + b, 0) + 0.8, mid = [];
    let y = -d / 2 + 0.4;
    heights.forEach((h, k) => { mid.push(y + h / 2); y += h + (gaps[k] ?? 0); });
    return { d, near: mid[0], won: [mid[1], ...mid.slice(3, 3 + others)], field: mid[2], far: mid[mid.length - 1] };
}

function where(i, s) {
    if (i < 40) { const seat = Math.floor(i / 10) + 1; return seat <= playersOf(s) ? { kind: 'hand', seat, k: i % 10 } : null; }
    if (i >= FIELD && i < FIELD + 24) return { kind: 'field', k: i - FIELD };
    if (i >= TAKEN && i < STATE) return { kind: 'won', card: i - TAKEN + 1 };
    const c = i - STATE;
    if (c >= 0 && c < 4) return c < sidesOf(s) ? { kind: 'total', side: c } : null;
    if (c >= 9 && c < 13) return c - 9 < playersOf(s) ? { kind: 'held', seat: c - 8 } : null;
    return { 4: { kind: 'round' }, 5: { kind: 'turn' }, 6: { kind: 'pack' } }[c] ?? null;
}

function place(i, s) {
    const w = where(i, s), z = rows(s);
    // The field fills from the middle outwards, so a small one doesn't lie to one side.
    if (w.kind === 'field') { const c = Math.floor(w.k / 2); return [0.75 + (c % 2 ? 1 : -1) * Math.ceil(c / 2) * (MID + 0.1), z.field + (w.k % 2 ? -1 : 1) * (MID * RATIO / 2 + 0.075)]; }
    if (w.kind === 'pack') return [-W / 2 + 1.1, z.field];
    if (w.kind === 'turn') return [-W / 2 + 2.6, z.field];
    if (w.kind === 'round') return [W / 2 - 1.15, z.field];
    if (w.kind === 'won') return [PLACE[w.card][0], z.won[s.owners?.[i] ? sideFrom(sideOfSeat(s.owners[i], s), s) : 0]];
    if (w.kind === 'total') return [W / 2 - 1.15, z.won[sideFrom(w.side, s)]];
    const from = seatFrom(w.seat, s), dealt = 12 - playersOf(s);
    if (from === 0) return [(w.k - (dealt - 1) / 2) * (NEAR + 0.1), z.near];
    // The others' hands share the row at the top, from the left in the order they play.
    const wide = (W - 0.8) / (playersOf(s) - 1), x = -W / 2 + 0.4 + (from - 1) * wide + (wide - 1.5 - 0.58 * (dealt - 1) - FAR) / 2;
    return [w.kind === 'held' ? x + 0.65 : x + 1.5 + FAR / 2 + w.k * 0.58, z.far];
}

function build(B, scene, mats, s) {
    const z = rows(s), D = z.d;
    const board = startBoard(B, scene, mats, {
        name: `hanahuda-${sidesOf(s)}`, w: W, d: D, res: 72, wood: ['#5b3a20', '#2f1c0e', 57], beta: 0.36,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, D * res, '#1d5560', 'rgba(0,0,0,0.13)', 'rgba(190,240,235,0.05)', 18000);
            // Fish and triangles in bands, as painted on the gables of a bai.
            ctx.strokeStyle = 'rgba(240,215,150,0.12)'; ctx.fillStyle = 'rgba(240,215,150,0.07)'; ctx.lineWidth = 3;
            for (let r = 0; r * 1.1 < D; r++) for (let c = 0; c * 1.3 < W; c++) {
                const x = (c + (r % 2 ? 0.5 : 0)) * 1.3 * res, y = (r + 0.5) * 1.1 * res, u = 0.3 * res;
                ctx.beginPath(); ctx.ellipse(x, y, u, u * 0.42, 0, 0, 7); ctx.moveTo(x + u * 0.9, y); ctx.lineTo(x + u * 1.5, y - u * 0.45); ctx.lineTo(x + u * 1.5, y + u * 0.45); ctx.closePath(); ctx.fill(); ctx.stroke();
            }
            ctx.strokeStyle = 'rgba(232,196,110,0.6)'; ctx.lineWidth = 4; roundRect(ctx, 14, 14, W * res - 28, D * res - 28, 22); ctx.stroke();
            for (const row of z.won) for (const [name, x0, x1] of HEADS) {
                const [x, y] = px(x0 - 0.08, row + WON * RATIO / 2 + 0.08), w = (x1 - x0 + 0.16) * res, h = (WON * RATIO + 0.16) * res;
                ctx.fillStyle = 'rgba(6,30,36,0.55)'; roundRect(ctx, x, y, w, h, 9); ctx.fill();
                text(ctx, name, x + w / 2, y + h / 2, 0.36 * res, 'rgba(245,230,195,0.45)');
            }
        },
    });
    for (let i = 0; i < STATE + 13; i++) {
        const w = where(i, s);
        if (!w) continue;
        const wide = { hand: w.seat && seatFrom(w.seat, s) === 0 ? NEAR : FAR, won: WON, field: MID, pack: MID, turn: MID }[w.kind];
        if (w.kind === 'held' && seatFrom(w.seat, s) === 0) board.cells.set(i, { pos: new B.Vector3(0, 0, 0) });
        else board.spot(i, ...place(i, s), wide ?? 1.5, wide ? wide * RATIO : 0.9);
    }
    return board;
}

function piece(f, kind, owner, variant) {
    const [k, a, size, lift] = variant.split('|'), n = +a, w = +size, root = f.root('hanahuda');
    let node;
    if (k === 'none') return root;
    if (k === 'total') node = plate(f, owner, n.toLocaleString('en-GB'), n === 1 ? 'point' : 'points', { w: 1.7, d: 1.1 });
    else if (k === 'held') node = plate(f, owner, n, size, { w: 1.3, d: 0.95 });
    else if (k === 'round') node = slab(f, `hanahuda-round-${n}-${size}`, {
        w: 1.7, d: 1.1, h: 0.07, body: '#3a2a22', draw: (ctx, cw, ch) => {
            ctx.fillStyle = '#efe0bd'; ctx.fillRect(0, 0, cw, ch);
            text(ctx, `Round ${n}`, cw / 2, ch * 0.34, ch * 0.32); text(ctx, `first to ${(+size).toLocaleString('en-GB')}`, cw / 2, ch * 0.72, ch * 0.2, '#6a4a34');
        },
    });
    else {
        const back = n === 0 || k === 'pack', thick = k === 'pack' ? 0.05 + n * 0.022 : 0.045;
        node = slab(f, `flower-${back ? 'back' : n}-${w}${k === 'pack' ? `-${n}` : ''}`, {
            w, d: w * RATIO, h: thick, body: '#2a1a18', res: 200 / w, gloss: 0.35,
            draw: (ctx, cw, ch) => { if (!back) drawFlowerCard(ctx, n, cw, ch); else drawFlowerBack(ctx, cw, ch, k === 'pack' ? n : null); },
        });
        node.position.y = +lift;
    }
    node.parent = root;
    return root;
}

const TARGETS = [2000, 1000, 5000]; // HanahudaRules.Targets

export default {
    build, piece, seats: true,
    variant(s, i) {
        const w = where(i, s), n = s.counts[i] ?? 0;
        if (w.kind === 'total') return `total|${n}|0|0`;
        if (w.kind === 'round') return n ? `round|${n}|${TARGETS[s.variant ?? 0]}|0` : 'none|0|0|0';
        if (w.kind === 'pack') return n ? `pack|${n}|${MID}|0` : 'none|0|0|0';
        if (w.kind === 'turn') return n ? `card|${n}|${MID}|0.05` : 'none|0|0|0';
        if (w.kind === 'held') {
            if (seatFrom(w.seat, s) === 0) return 'none|0|0|0';
            const held = [...Array(10).keys()].filter(k => s.pieces[(w.seat - 1) * 10 + k]).length;
            return `held|${held}|${playersOf(s) === 4 && seatFrom(w.seat, s) === 2 ? 'partner' : held === 1 ? 'card' : 'cards'}|0`;
        }
        if (w.kind === 'won') return `card|${n}|${WON}|${PLACE[w.card][1].toFixed(3)}`;
        const near = w.seat && seatFrom(w.seat, s) === 0;
        return `card|${n}|${w.kind === 'field' ? MID : near ? NEAR : FAR}|${w.seat && !near ? (w.k * 0.012).toFixed(3) : 0}`;
    },
    sync(r, s, next) {
        // A taken card goes to the row of the side that took it.
        for (let c = 1; c <= 48; c++) if (s.pieces[TAKEN + c - 1]) { const [x, z] = place(TAKEN + c - 1, s); r.board.cells.get(TAKEN + c - 1).pos = new r.B.Vector3(x, 0, z); }
        const changed = swapPieces(r, next).filter(([i]) => ['hand', 'won', 'field', 'turn'].includes(where(i, s)?.kind));
        flyIn(r, changed, v => v.split('|')[1], { drop: 0.5, height: 0.7 });
        return true;
    },
    mark(r, i) { r.ring(i, r.colours.valid, i < 40 ? 1.6 : 1.4, 0.06); },
};
