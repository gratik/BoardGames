import { cardTable } from './cards.js';
import { slab } from '../modern/kit.js';
import { bigHand, chalk, numbers, CHALK, GOLD, INK } from './slate.js';

// The Truco table: the shared card table, with your three cards laid out large, the trick on the right, and a slate
// on the left with both sides' scores, what the hand is worth, the Envido, and who took each trick.
const PROOF = 4, SLATE = 4, W = 4.6, D = 4.5, AT = -1.95;
const cards = cardTable({
    name: 'truco', pack: 'Latin', hand: 3, mirror: true, stock: [-5, 2.9], slots: 7,
    table(k, state, trick) {
        if (k >= PROOF) return [1.75 + (k - PROOF) * 1.15, -2.75]; // the cards that prove a winning Envido (two) or Flor (three)
        const [x, z, yaw] = trick(k, state);
        return [x * 1.05 + 2.95, z + 0.45, yaw];
    },
});
const hand = bigHand(cards, 3, { big: 1.5, gap: 1.78 });
const STAGE = 1, SCORE = 8, WORTH = 20, OFFER = 24, PAID = 30, PAYEE = 31, BEST = 32, TRICKS = 37, RESULTS = 38, HAND_SIDE = 41, VALUE = 45, FLOR_PAID = 50, FLOR_SIDE = 51, FLOR_SEAT = 52, FLOR_BEST = 53, FLOR_TOLD = 54;
const CALLS = ['Hand', 'Truco', 'Retruco', 'Vale cuatro'];

/** Everything on the slate. */
function slate(state) {
    const n = numbers(state), stage = n(STAGE), worth = n(WORTH), asked = stage === 2 ? 1 : 0;
    const told = n(FLOR_SEAT) && (n(FLOR_TOLD + n(FLOR_SEAT) - 1) > 0 || !stage); // a Flor nobody answered is shown at the end
    const envido = n(FLOR_PAID) ? [told ? `${n(FLOR_BEST)}` : '', `+${n(FLOR_PAID)}`, n(FLOR_SIDE) - 1, 0] : stage === 4 ? ['', '…', -1, 1]
        : n(PAID) > 0 ? [n(BEST) ? `${n(VALUE)}` : '', `+${n(PAID)}`, n(PAYEE) - 1, 0]
        : stage === 3 ? ['', `For ${n(OFFER)}?`, -1, 1] : ['', '', -1, 0];
    return { score: [n(SCORE), n(SCORE + 1)], partners: state.players === 4, colours: (state.colours ?? []).slice(0, 4),
        stake: [CALLS[Math.max(0, worth - 1 + asked)], !worth ? '' : asked ? `For ${worth + 1}?` : n(HAND_SIDE) ? `+${worth}` : `${worth}`, n(HAND_SIDE) - 1, asked],
        side: n(FLOR_PAID) || stage === 4 ? 'Flor' : 'Envido', envido, tricks: [0, 1, 2].map(k => k < n(TRICKS) ? n(RESULTS + k) : -1) };
}

function drawSlate(ctx, w, h, s) {
    const c = chalk(ctx, w, h, W, s.colours, s.partners);
    c.frame(); c.scores(s.score, 30);
    const row = (y, name, middle, note, side, live) => {
        const ink = live ? INK : note ? CHALK : 'rgba(255,251,234,0.5)';
        if (live) c.panel(0.3, y - 0.36, W - 0.6, 0.72, GOLD, 0.1);
        c.say(name, 0.4, y + 0.02, 0.44, ink, { align: 'left' });
        if (middle) c.say(middle, 2.42, y + 0.02, 0.46, GOLD);
        c.say(note, W - 0.4, y + 0.02, 0.44, ink, { align: 'right' });
        if (side >= 0) c.side(side, 3.2, y, 0.17);
    };
    const [stake, worth, winner, asked] = s.stake, [value, paid, payee, open] = s.envido;
    row(1.85, stake, '', worth, winner, asked);
    row(2.7, s.side, value, paid, payee, open);
    c.say('Tricks', 0.4, 3.77, 0.44, s.tricks[0] < 0 ? 'rgba(255,251,234,0.5)' : CHALK, { align: 'left' });
    s.tricks.forEach((side, k) => {
        const x = 2.3 + k * 0.82;
        c.panel(x - 0.37, 3.4, 0.74, 0.76, 'rgba(255,251,234,0.09)', 0.1);
        if (side > 0) c.side(side - 1, x, 3.78, s.partners ? 0.165 : 0.27);
        else if (side === 0) c.say('Tie', x, 3.8, 0.32, CHALK);
    });
}

export default {
    ...cards,
    build(B, scene, mats, state) {
        const board = cards.build(B, scene, mats, state);
        board.spot(SLATE, AT, 0.3, W, D);
        hand.spots(board, state);
        return board;
    },
    variant: (state, i, piece) => i === SLATE ? 'truco|' + JSON.stringify(slate(state)) : hand.variant(state, i, piece),
    piece(f, piece, owner, variant) {
        if (!variant.startsWith('truco|')) return hand.piece(f, piece, owner, variant);
        const s = JSON.parse(variant.slice(6));
        return slab(f, variant, { w: W, d: D, h: 0.08, body: '#5b3b1e', res: 150, gloss: 0.08, draw: (ctx, w, h) => drawSlate(ctx, w, h, s) });
    },
};
