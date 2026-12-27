import { cardTable, handCell } from './cards.js';
import { slab, text, roundRect } from '../modern/kit.js';

// The Mus table: the shared card table, with your four cards laid out large, and a slate in the middle with both
// sides' scores and a line for each contest: what was bet, who it went to and for how much.
const cards = cardTable({ name: 'mus', pack: 'Latin', hand: 4, mirror: true, stock: [-5, 2.9] });
const SLATE = 4, W = 7.4, D = 4.7, BIG = 1.42, font = 'system-ui, sans-serif';
const NUMBERS = 375, STAGE = 1, DEALER = 2, SCORE = 8, ROUND = 20, STAKE = 21, BETTOR = 27, ACCEPTED = 30, PAID = 40, WON = 45;
const NAMES = ['Grande', 'Chica', 'Pares', 'Juego', 'Punto'];
const HAND = 75, HAND_END = 275;

/** Everything on the slate. CardTable folds signed numbers into the counts: evens are positive, odds negative. */
function slate(state) {
    const n = i => { const v = state.counts[NUMBERS + i] ?? 0; return v % 2 ? -(v + 1) / 2 : v / 2; };
    const stage = n(STAGE), round = n(ROUND), dealt = stage > 0, contests = dealt && stage > 2;
    const bet = v => v < 0 ? 'Órdago' : `Bet ${v}`;
    const row = r => {
        const live = contests && r === round;
        if (n(WON + r)) return [NAMES[r], `+${n(PAID + r)}`, n(WON + r) - 1, 0];
        if (live) return [NAMES[r], stage === 3 ? 'Have it?' : n(STAKE) ? bet(n(STAKE)) : 'Open', n(STAKE) ? n(BETTOR) % 2 : -1, 1];
        if (n(ACCEPTED + r)) return [NAMES[r], bet(n(ACCEPTED + r)), -1, 0];
        return [NAMES[r], contests && r < round ? 'No bet' : '', -1, 0];
    };
    const punto = round === 4 || n(WON + 4) ? 4 : 3;
    return { score: [n(SCORE), n(SCORE + 1)], rows: [0, 1, 2, punto].map(row), mano: (n(DEALER) + 1) % 4,
        title: stage === 1 ? 'New cards?' : stage === 2 ? 'Discarding' : '', colours: (state.colours ?? []).slice(0, 4), dealt };
}

function drawSlate(ctx, w, h, s) {
    const u = w / W, dot = (seat, x, y, r) => {
        ctx.fillStyle = s.colours[seat] ?? '#888'; ctx.beginPath(); ctx.arc(x, y, r, 0, 7); ctx.fill();
        ctx.strokeStyle = '#fffbea'; ctx.lineWidth = 0.035 * u; ctx.stroke();
        text(ctx, `${seat + 1}`, x, y + 0.02 * u, r * 1.25, '#ffffff', { font });
    };
    const pair = (side, x, y, r) => { dot(side, x - r * 1.05, y, r); dot(side + 2, x + r * 1.05, y, r); };
    ctx.fillStyle = '#22302f'; ctx.fillRect(0, 0, w, h);
    ctx.strokeStyle = '#8a5f35'; ctx.lineWidth = 0.18 * u; ctx.strokeRect(0.09 * u, 0.09 * u, w - 0.18 * u, h - 0.18 * u);
    s.score.forEach((points, side) => { // each side's score, filling up towards 40
        const x = (0.35 + side * 3.45) * u, y = 0.32 * u, bw = 3.25 * u, bh = 0.98 * u;
        ctx.fillStyle = 'rgba(255,251,234,0.09)'; roundRect(ctx, x, y, bw, bh, 0.12 * u); ctx.fill();
        pair(side, x + 0.72 * u, y + 0.42 * u, 0.29 * u);
        text(ctx, `${points}`, x + 2.35 * u, y + 0.44 * u, 0.78 * u, '#ffda87', { font });
        ctx.fillStyle = 'rgba(255,251,234,0.18)'; ctx.fillRect(x + 0.14 * u, bh + y - 0.15 * u, bw - 0.28 * u, 0.07 * u);
        ctx.fillStyle = '#ffda87'; ctx.fillRect(x + 0.14 * u, bh + y - 0.15 * u, (bw - 0.28 * u) * Math.min(1, points / 40), 0.07 * u);
    });
    s.rows.forEach(([name, note, side, live], r) => {
        const y = (1.72 + r * 0.6) * u;
        if (live) { ctx.fillStyle = '#ffda87'; roundRect(ctx, 0.35 * u, y - 0.29 * u, w - 0.7 * u, 0.58 * u, 0.1 * u); ctx.fill(); }
        const ink = live ? '#22302f' : note ? '#fffbea' : 'rgba(255,251,234,0.5)';
        text(ctx, name, 0.6 * u, y + 0.02 * u, 0.46 * u, ink, { font, align: 'left' });
        text(ctx, note, w - 0.6 * u, y + 0.02 * u, 0.46 * u, ink, { font, align: 'right' });
        if (side >= 0) pair(side, 4.15 * u, y, 0.21 * u);
    });
    if (!s.dealt && !s.rows.some(r => r[1])) return;
    text(ctx, 'Speaks first', 0.6 * u, 4.18 * u, 0.36 * u, '#cfd8c8', { font, align: 'left', weight: 600 });
    dot(s.mano, 3.05 * u, 4.17 * u, 0.2 * u);
    if (s.title) text(ctx, s.title, w - 0.6 * u, 4.18 * u, 0.42 * u, '#ffda87', { font, align: 'right' });
}

const mine = (state, i) => i >= HAND && i < HAND_END && Math.floor((i - HAND) / 50) === (state.viewer ?? 1) - 1;

export default {
    ...cards,
    build(B, scene, mats, state) {
        const board = cards.build(B, scene, mats, state);
        board.spot(SLATE, 0, 0.25, W, D);
        for (const seat of [0, 1, 2, 3]) { // the side players' calls, clear of the slate
            const c = board.cells.get(seat); if (Math.abs(c.pos.x) > 4) c.pos.x = Math.sign(c.pos.x) * 4.66;
        }
        for (let k = 0; k < 4; k++) { // the near hand, large and side by side
            const i = handCell((state.viewer ?? 1) - 1, k);
            board.cells.get(i)?.pick.dispose();
            board.spot(i, (k - 1.5) * 1.68, -4.6, 1.6, 2.15);
        }
        return board;
    },
    variant(state, i, piece) {
        if (i === SLATE) return 'mus|' + JSON.stringify(slate(state));
        return cards.variant(state, i, piece) + (mine(state, i) ? '#mine' : '');
    },
    piece(f, piece, owner, variant) {
        if (variant.startsWith('mus|')) {
            const s = JSON.parse(variant.slice(4));
            return slab(f, variant, { w: W, d: D, h: 0.08, body: '#5b3b1e', res: 150, gloss: 0.08, draw: (ctx, w, h) => drawSlate(ctx, w, h, s) });
        }
        const near = variant.endsWith('#mine'), node = cards.piece(f, piece, owner, near ? variant.slice(0, -5) : variant);
        if (!near || !node) return node;
        const root = f.root('mus-mine');
        node.parent = root; node.scaling.setAll(BIG);
        return root;
    },
};
