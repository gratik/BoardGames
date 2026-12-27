import { cardTable, handCell } from './cards.js';
import { slab, text } from '../modern/kit.js';

// Two proof slots below the trick. Keep the left half free for the score.
const cards = cardTable({
    name: 'truco', pack: 'Latin', hand: 3, mirror: true, stock: [-5, 2.9], slots: 6,
    table(k, state, trick) {
        if (k >= 4) return [1.35 + (k - 4) * 1.15, -2.85];
        const [x, z, yaw] = trick(k, state);
        return [x * 1.38 + 1.9, z + 0.45, yaw];
    }
});

function lines(state) {
    const n = i => {
        const v = state.counts[375 + i] ?? 0;
        return v % 2 ? -(v + 1) / 2 : v / 2;
    };
    const side = i => state.players === 4 ? i + '&' + (i + 2) : String(i);
    const winner = n(32);
    const envido = n(30) ? (winner ? 'P' + winner + ' · ' + n(45) : 'Refused') +
        '  +' + n(30) + ' to ' + side(n(31)) : n(1) === 3 ? 'For ' + n(24) : '—';
    return [side(1) + '   ' + n(8) + ' – ' + n(9) + '   ' + side(2),
        'Hand · ' + n(20) + (n(41) ? ' to ' + side(n(41)) : ''),
        'Envido', envido, 'Tricks',
        [0, 1, 2].map(k => k >= n(37) ? '—' : n(38 + k) ? side(n(38 + k)) : 'Tie').join('   ')];
}

export default {
    ...cards,
    build(B, scene, mats, state) {
        const board = cards.build(B, scene, mats, state);
        board.spot(4, -2.25, 0.2, 4, 4.8);
        for (let k = 0; k < 3; k++) {
            const i = handCell((state.viewer ?? 1) - 1, k);
            board.cells.get(i)?.pick.dispose();
            board.spot(i, (k - 1) * 1.8, -4.7, 1.7, 2.1);
        }
        return board;
    },
    variant(state, i, piece) {
        if (i === 4) return 'truco|' + JSON.stringify(lines(state));
        const first = handCell((state.viewer ?? 1) - 1, 0);
        return cards.variant(state, i, piece) + (i >= first && i < first + 3 ? '#mine' : '');
    },
    piece(f, piece, owner, variant) {
        if (variant.endsWith('#mine')) {
            const card = cards.piece(f, piece, owner, variant.slice(0, -5));
            if (!card) return card;
            const root = f.root('truco-mine');
            card.parent = root;
            card.scaling.setAll(1.4);
            return root;
        }
        if (!variant.startsWith('truco|')) return cards.piece(f, piece, owner, variant);
        return slab(f, variant, {
            w: 4, d: 4.8, h: 0.08, body: '#503720', res: 150,
            draw(ctx, w, h) {
                ctx.fillStyle = '#183031';
                ctx.fillRect(0, 0, w, h);
                JSON.parse(variant.slice(6)).forEach((line, i) =>
                    text(ctx, line, w / 2, (i + 0.55) * h / 6, w * (i === 0 ? 0.133 : 0.102),
                        i % 2 ? '#fff' : '#ffdc88', { font: 'system-ui, sans-serif' }));
            }
        });
    }
};
