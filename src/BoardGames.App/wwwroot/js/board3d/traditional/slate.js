import { slab, text, roundRect } from '../modern/kit.js';
import { handCell } from './cards.js';

// What the betting card games share: a wooden-framed slate that keeps the score, and your own hand laid out large.
export const font = 'system-ui, sans-serif', INK = '#22302f', CHALK = '#fffbea', GOLD = '#ffda87';

/** Reads the table's numbers. CardTable folds signed numbers into the counts: evens are positive, odds negative. */
export const numbers = state => i => { const v = state.counts[375 + i] ?? 0; return v % 2 ? -(v + 1) / 2 : v / 2; };

/** A partner signal plate shared by Mus and Truco. */
export function signalPiece(f, piece, owner, variant) {
    if (!variant.startsWith('signal|')) return null;
    const [, label, call = ''] = variant.split('|');
    const caught = label.startsWith('Caught');
    const word = label.replace('Caught · ', '').replace(' kings', 'K').replace(' aces', 'A');
    return slab(f, variant + owner, { w: 1.76, d: 0.68, h: 0.06, body: INK, res: 160, draw(ctx, w, h) {
        ctx.fillStyle = caught ? GOLD : CHALK;
        ctx.fillRect(0, 0, w, h);
        ctx.fillStyle = f.ownerHex(owner);
        ctx.fillRect(0, 0, w * 0.09, h);
        const note = call === '31' ? 'Yes' : call === '32' ? 'No' : '';
        // A long sign goes over two lines.
        const cut = word.length > 10 ? word.lastIndexOf(' ', word.length * 0.6) : -1, lines = cut > 0 ? [word.slice(0, cut), word.slice(cut + 1)] : [word];
        const size = Math.min(h * (note ? 0.5 : lines[1] ? 0.46 : 0.8), w * (lines[1] ? 1.5 : 1.32) / Math.max(...lines.map(l => l.length)));
        lines.forEach((l, k) => text(ctx, l, w * 0.54, h * (note ? 0.32 : lines[1] ? 0.29 + k * 0.44 : 0.5), size, INK));
        if (note) text(ctx, note, w * 0.54, h * 0.78, h * 0.38, INK);
    } });
}

/** Drawing for a slate `W` units wide; `partners` puts both players' discs on a side. */
export function chalk(ctx, w, h, W, colours, partners) {
    const u = w / W;
    const dot = (seat, x, y, r) => {
        ctx.fillStyle = colours[seat] ?? '#888'; ctx.beginPath(); ctx.arc(x * u, y * u, r * u, 0, 7); ctx.fill();
        ctx.strokeStyle = CHALK; ctx.lineWidth = 0.035 * u; ctx.stroke();
        text(ctx, `${seat + 1}`, x * u, (y + 0.02) * u, r * 1.25 * u, '#ffffff', { font });
    };
    const side = (s, x, y, r) => {
        if (!partners) return dot(s, x, y, r);
        const count = partners === 3 ? 3 : 2;
        if (count === 3) r *= 0.78;
        for (let i = 0; i < count; i++) dot(s + 2 * i, x + (2 * i - count + 1) * r * 1.05, y, r);
    };
    const say = (words, x, y, size, ink, opts) => text(ctx, words, x * u, y * u, size * u, ink, { font, ...opts });
    const panel = (x, y, pw, ph, fill, r = 0.12) => { ctx.fillStyle = fill; roundRect(ctx, x * u, y * u, pw * u, ph * u, r * u); ctx.fill(); };
    const frame = () => {
        ctx.fillStyle = INK; ctx.fillRect(0, 0, w, h);
        ctx.strokeStyle = '#8a5f35'; ctx.lineWidth = 0.18 * u; ctx.strokeRect(0.09 * u, 0.09 * u, w - 0.18 * u, h - 0.18 * u);
    };
    /** Each side's score, with a bar filling up towards the target. */
    const scores = (points, target) => points.forEach((p, s) => {
        const pw = (W - 0.9) / 2, narrow = pw < 2.5, x = 0.35 + s * (pw + 0.2), y = 0.32;
        panel(x, y, pw, 0.98, 'rgba(255,251,234,0.09)');
        if (partners) side(s, x + (narrow ? 0.52 : 0.72), y + 0.42, narrow ? 0.21 : 0.29); else side(s, x + 0.5, y + 0.42, 0.29);
        if (narrow) say(`${p}`, x + pw - 0.16, y + 0.44, 0.62, GOLD, { align: 'right' });
        else if (String(p).length > 3) say(String(p), x + pw - 0.12, y + 0.44, 2.45 / String(p).length, GOLD, { align: 'right' });
        else say(`${p}`, x + 2.35, y + 0.44, 0.78, GOLD);
        ctx.fillStyle = 'rgba(255,251,234,0.18)'; ctx.fillRect((x + 0.14) * u, (y + 0.83) * u, (pw - 0.28) * u, 0.07 * u);
        ctx.fillStyle = GOLD; ctx.fillRect((x + 0.14) * u, (y + 0.83) * u, (pw - 0.28) * u * Math.min(1, p / target), 0.07 * u);
    });
    return { dot, side, say, panel, frame, scores };
}

const sizeOf = (size, state) => typeof size === 'function' ? size(state) : size;
const mine = (state, i, of) => { const size = sizeOf(of, state), k = i - handCell((state.viewer ?? 1) - 1, 0); return k >= 0 && k < size; };

/** Lays the near hand out large and side by side, so it can be read and tapped on a phone. centred: how many cards sit in the middle, if a hand is mostly smaller than its room. */
export function bigHand(cards, of, { big = 1.42, gap = 1.68, z = -4.6, centred = 0 } = {}) {
    return {
        spots(board, state) {
            const size = sizeOf(of, state);
            for (let k = 0; k < size; k++) {
                const i = handCell((state.viewer ?? 1) - 1, k);
                board.cells.get(i)?.pick.dispose();
                board.spot(i, (k - ((centred || size) - 1) / 2) * gap, z, gap - 0.08, 1.52 * big);
            }
        },
        variant: (state, i, piece) => cards.variant(state, i, piece) + (mine(state, i, of) ? '#mine' : ''),
        piece(f, piece, owner, variant) {
            const near = variant.endsWith('#mine'), node = cards.piece(f, piece, owner, near ? variant.slice(0, -5) : variant);
            if (!near || !node) return node;
            const root = f.root('big-hand');
            node.parent = root; node.scaling.setAll(big);
            return root;
        },
    };
}
