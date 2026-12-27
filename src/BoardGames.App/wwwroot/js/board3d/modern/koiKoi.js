// Koi-Koi: the 48 flower cards on a cloth, with each player's taken cards sorted by kind. The cells must match KoiKoiRules.
import { startBoard, speckle, slab, plate, swapPieces, flyIn, sideOf, roundRect, text } from './kit.js';
import { drawFlowerCard, drawFlowerBack, kindOf } from './flowerCards.js';

const N = 24, FIELD = 3 * N, STATE = 7 * N, PACK = 9 * N, W = 19, D = 14.2, RATIO = 1.6;
const NEAR = 1.86, FAR = 0.95, MID = 1.4, TAKEN = 0.92;
// How far up the cloth each row lies. The viewer's hand is large, to be read on a phone, so the middle isn't halfway.
const UP = 0.72, ROWS = { near: -5.86 + UP, nearTaken: -3.36 + UP, farTaken: 3.36 + UP, far: 4.98 + UP };

// Taken cards lie in one row by kind, overlapping, each always in the same place: a gap is a card still to be had.
const GROUPS = [['bright', 'Brights', 0.5], ['animal', 'Animals', 0.4], ['ribbon', 'Ribbons', 0.36], ['plain', 'Plains', 0.2]];
const ROW = [], HEADS = [];
{
    let x = -8.68;
    for (const [kind, name, step] of GROUPS) {
        const cards = Array.from({ length: 48 }, (_, k) => k + 1).filter(c => (['poetry', 'blue', 'red'].includes(kindOf(c)) ? 'ribbon' : kindOf(c)) === kind);
        // Ribbons of one colour side by side, since three of a colour make a set.
        if (kind === 'ribbon') cards.sort((a, b) => ['poetry', 'blue', 'red'].indexOf(kindOf(a)) - ['poetry', 'blue', 'red'].indexOf(kindOf(b)) || a - b);
        HEADS.push([name, x, x + step * (cards.length - 1) + TAKEN]);
        cards.forEach((c, k) => { ROW[c] = [x + TAKEN / 2 + k * step, k]; });
        x += step * (cards.length - 1) + TAKEN + 0.2;
    }
}

function where(i) {
    const row = Math.floor(i / N), c = i % N;
    if (row === 0 || row === 6) return c < 8 ? { kind: 'hand', seat: row ? 1 : 2, k: c } : null;
    if (row === 1 || row === 2) return { kind: 'taken', seat: 2, card: i - N + 1 };
    if (row === 4 || row === 5) return { kind: 'taken', seat: 1, card: i - 4 * N + 1 };
    if (row === 3) return c < 18 ? { kind: 'field', k: c } : null;
    if (i === PACK) return { kind: 'pack' };
    if (row !== 7) return null;
    return { 0: { kind: 'total', seat: 1 }, 1: { kind: 'total', seat: 2 }, 2: { kind: 'round' }, 5: { kind: 'turn' }, 11: { kind: 'koi', seat: 1 }, 12: { kind: 'koi', seat: 2 } }[c] ?? null;
}

function place(i, s) {
    const w = where(i);
    // The field fills from the middle outwards, so a small one doesn't lie to one side.
    if (w.kind === 'field') { const c = Math.floor(w.k / 2); return [0.35 + (c % 2 ? 1 : -1) * Math.ceil(c / 2) * (MID + 0.1), UP + (w.k % 2 ? -1.18 : 1.18)]; }
    if (w.kind === 'pack') return [-8.35, UP];
    if (w.kind === 'turn') return [-6.75, UP];
    if (w.kind === 'round') return [8.4, UP];
    const side = sideOf(w.seat, s), near = side === 0;
    if (w.kind === 'hand') return near ? [(w.k - 3.5) * (NEAR + 0.12), ROWS.near] : [(3.5 - w.k) * (FAR + 0.1), ROWS.far];
    // Read from the left by both, so the far row isn't mirrored.
    if (w.kind === 'taken') return [ROW[w.card][0], near ? ROWS.nearTaken : ROWS.farTaken];
    if (w.kind === 'total') return [8.4, UP + (near ? -1.3 : 1.3)];
    return [-8.35, UP + (near ? -1.72 : 1.72)];
}

function build(B, scene, mats, s) {
    const board = startBoard(B, scene, mats, {
        name: 'koikoi', w: W, d: D, res: 72, wood: ['#4a2c1c', '#24140c', 23], beta: 0.36,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, D * res, '#27404a', 'rgba(0,0,0,0.14)', 'rgba(190,230,240,0.05)', 18000);
            // Waves on the cloth, as on a summer kimono.
            ctx.strokeStyle = 'rgba(180,215,225,0.09)'; ctx.lineWidth = 3;
            for (let r = 0; r * 0.45 < D + 1; r++) for (let c = 0; c * 0.9 < W + 1; c++) {
                const [x, y] = px(-W / 2 + c * 0.9 + (r % 2 ? 0.45 : 0), D / 2 - r * 0.45);
                for (const q of [0.44, 0.3, 0.16]) { ctx.beginPath(); ctx.arc(x, y, q * res, Math.PI, 0); ctx.stroke(); }
            }
            ctx.strokeStyle = 'rgba(214,170,92,0.6)'; ctx.lineWidth = 4; roundRect(ctx, 14, 14, W * res - 28, D * res - 28, 22); ctx.stroke();
            for (const z of [ROWS.nearTaken, ROWS.farTaken]) for (const [name, x0, x1] of HEADS) {
                const [x, y] = px(x0 - 0.08, z + TAKEN * RATIO / 2 + 0.08), w = (x1 - x0 + 0.16) * res, h = (TAKEN * RATIO + 0.16) * res;
                ctx.fillStyle = 'rgba(0,0,0,0.2)'; roundRect(ctx, x, y, w, h, 9); ctx.fill();
                text(ctx, name, x + w / 2, y + h / 2, 0.36 * res, 'rgba(240,225,190,0.42)');
            }
        },
    });
    for (let i = 0; i <= PACK; i++) {
        const w = where(i);
        if (!w) continue;
        const near = w.seat && sideOf(w.seat, s) === 0, wide = { hand: near ? NEAR : FAR, taken: TAKEN, field: MID, pack: MID, turn: MID }[w.kind] ?? 1.5;
        board.spot(i, ...place(i, s), wide, w.kind === 'round' || w.kind === 'total' || w.kind === 'koi' ? 0.9 : wide * RATIO);
    }
    return board;
}

function piece(f, kind, owner, variant) {
    const [k, a, size, lift] = variant.split('|'), n = +a, w = +size, root = f.root('koi');
    let node;
    if (k === 'none') return root;
    if (k === 'total') node = plate(f, owner, n, n === 1 ? 'point' : 'points', { w: 1.4, d: 0.95 });
    else if (k === 'round') node = slab(f, `koi-round-${n}-${size}`, {
        w: 1.4, d: 0.95, h: 0.07, body: '#3a2a22', draw: (ctx, cw, ch) => {
            ctx.fillStyle = '#efe0bd'; ctx.fillRect(0, 0, cw, ch);
            text(ctx, 'Round', cw / 2, ch * 0.28, ch * 0.24, '#6a4a34'); text(ctx, `${n} of ${size}`, cw / 2, ch * 0.66, ch * 0.36);
        },
    });
    else if (k === 'koi') node = slab(f, 'koi-called', {
        w: 1.6, d: 0.8, h: 0.09, body: '#8c1f24', draw: (ctx, cw, ch) => {
            ctx.fillStyle = '#b3282d'; ctx.fillRect(0, 0, cw, ch);
            ctx.strokeStyle = '#f0cf86'; ctx.lineWidth = 6; ctx.strokeRect(10, 10, cw - 20, ch - 20);
            text(ctx, 'Koi-koi!', cw / 2, ch / 2, ch * 0.4, '#fff1cf');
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

const ROUNDS = [6, 3, 12, 6, 6, 6]; // KoiKoiRules.RoundCounts

export default {
    build, piece, seats: true,
    variant(s, i) {
        const w = where(i), n = s.counts[i] ?? 0;
        if (w.kind === 'total') return `total|${n}|0|0`;
        if (w.kind === 'round') return n ? `round|${n}|${ROUNDS[s.variant ?? 0]}|0` : 'none|0|0|0';
        if (w.kind === 'koi') return n ? 'koi|1|0|0' : 'none|0|0|0';
        if (w.kind === 'pack') { const left = s.counts[STATE + 6] ?? 0; return left ? `pack|${left}|${MID}|0` : 'none|0|0|0'; }
        if (w.kind === 'turn') return n ? `card|${n}|${MID}|0.05` : 'none|0|0|0';
        if (w.kind === 'taken') return `card|${n}|${TAKEN}|${(ROW[w.card][1] * 0.012).toFixed(3)}`;
        return `card|${n}|${w.kind === 'field' ? MID : sideOf(w.seat, s) === 0 ? NEAR : FAR}|0`;
    },
    sync(r, s, next) {
        const changed = swapPieces(r, next).filter(([i]) => ['hand', 'taken', 'field', 'turn'].includes(where(i)?.kind));
        flyIn(r, changed, v => v.split('|')[1], { drop: 0.5, height: 0.7 });
        return true;
    },
    mark(r, i) { r.ring(i, r.colours.valid, where(i)?.kind === 'hand' ? 1.6 : 1.4, 0.06); },
};
