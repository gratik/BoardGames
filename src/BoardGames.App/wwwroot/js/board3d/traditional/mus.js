import { cardTable } from './cards.js';
import { slab, text } from '../modern/kit.js';

const cards = cardTable({ name: 'mus', pack: 'Latin', hand: 4, mirror: true, stock: [-5, 2.9] });
const rounds = ['Grande', 'Chica', 'Pares', 'Juego', 'Punto'];
const teams = ['1+3', '2+4'];

// The spare fifth plate is a public scoreboard. CardTable folds signed
// numbers into non-negative counts starting at cell 375.
function lines(state) {
    const n = i => {
        const v = state.counts[375 + i] ?? 0;
        return v % 2 ? -(v + 1) / 2 : v / 2;
    };
    const stage = n(1), mano = (n(2) + 1) % 4 + 1;
    const score = teams.map((team, i) => team + '  ' + n(8 + i)).join('     ·     ');
    if (!stage) return [score, ...rounds.flatMap((r, i) => n(45 + i)
        ? [r + '   ' + teams[n(45 + i) - 1] + '   +' + n(40 + i)] : [])];
    const title = stage === 1 ? 'Mus' : stage === 2 ? 'Discard' : rounds[n(20)];
    const stake = n(21) < 0 ? 'Órdago' : 'Stake ' + n(21);
    return [score, title + '   ·   ' + stake, 'Mano ' + mano + '   ·   Turn ' + (n(0) + 1)];
}

export default {
    ...cards,
    build(...args) {
        const board = cards.build(...args);
        board.spot(4, 0, 0, 6.8, 4.5);
        return board;
    },
    variant(state, i, piece) {
        return i === 4 ? 'mus|' + lines(state).join('|') : cards.variant(state, i, piece);
    },
    piece(f, piece, owner, variant) {
        if (!variant.startsWith('mus|')) return cards.piece(f, piece, owner, variant);
        const rows = variant.split('|').slice(1);
        return slab(f, variant, { w: 6.8, d: 4.5, body: '#102d28', draw(ctx, w, h) {
            ctx.fillStyle = '#102d28';
            ctx.fillRect(0, 0, w, h);
            const gap = (h - 36) / rows.length;
            rows.forEach((line, i) => text(ctx, line, w / 2, 18 + gap * (i + 0.5),
                Math.min(gap * 0.76, 85, 1470 / line.length), i ? '#fffbea' : '#ffda87', { font: 'sans-serif' }));
        } });
    },
};
