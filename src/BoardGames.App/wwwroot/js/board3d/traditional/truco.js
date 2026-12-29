import { cardTable } from './cards.js';
import { slab } from '../modern/kit.js';
import { bigHand, chalk, numbers, CHALK, GOLD, INK, signalPiece } from './slate.js';

// The Truco table: the shared card table, with your three cards laid out large, the trick on the right, and a slate
// on the left with both sides' scores, what the hand is worth, the Envido, and who took each trick.
const W = 4.6, D = 4.5, AT = -1.95;
// With six players the trick needs slots 4 and 5, and every plate is a seat's: the proof and the slate move up.
const six = state => state.players === 6, proofAt = state => six(state) ? 6 : 4, slateCell = proofAt;
// With three, the player who is alone gets a fourth card and puts one back.
const three = state => state.players === 3, held = state => three(state) ? 4 : 3;
const cards = cardTable({
    name: 'truco', pack: 'Latin', hand: held, mirror: true, middle: true, stock: [-5, 2.9], turned: [1.45, -1.95], slots: state => proofAt(state) + 3,
    table(k, state, trick) {
        const p = proofAt(state);
        // The cards that prove a winning Envido (two) or Flor (three), in Uruguay's game clear of the turned-up card.
        if (k >= p) return [(state.variant === 8 ? 2.6 : 1.75) + (k - p) * 1.15, -2.75];
        const [x, z, yaw] = trick(k, state);
        return six(state) && z > 1 ? [x * 0.4 + 2.95, 1.85, yaw] : [x * 1.05 + 2.95, z + 0.45, yaw]; // three share the far side
    },
});
const hand = bigHand(cards, held, { big: 1.5, gap: 1.78, centred: 3 });
const STOCK = 12, TURNED = 13; // their cells on the shared card table
const STAGE = 1, DEALER = 2, SCORE = 8, WORTH = 20, OFFER = 24, PAID = 30, PAYEE = 31, BEST = 32, TRICKS = 37, RESULTS = 38, HAND_SIDE = 41, VALUE = 45, FLOR_PAID = 50, FLOR_SIDE = 51, FLOR_SEAT = 52, FLOR_BEST = 53, FLOR_TOLD = 54, FLOR_TOLD_MORE = 59;
const FACE_DOWN = 100; // a card played face down
const CALLS = ['Hand', 'Truco', 'Retruco', 'Vale cuatro'];
// Brazil's calls are worth more. In Truco Paulista a card is turned up, and the next rank is trumps.
const BRAZIL = ['Hand', 'Truco', 'Seis', 'Nove', 'Doze'];
const PAULISTA_STAKES = [1, 3, 6, 9, 12], MINEIRO_STAKES = [2, 4, 8, 10, 12];
const TRUMPS = { 4: 'fives', 5: 'sixes', 6: 'sevens', 7: 'horses', 12: 'pages', 11: 'kings', 13: 'aces', 1: 'twos', 2: 'threes', 3: 'fours' };

/** Everything on the slate. */
function slate(state) {
    const n = numbers(state), stage = n(STAGE), worth = n(WORTH), asked = stage === 2 ? 1 : 0;
    const florSeat = n(FLOR_SEAT) - 1, more = n(FLOR_TOLD_MORE); // seats 4 and 5 share a number, where 99 is "good"
    const said = florSeat < 4 ? n(FLOR_TOLD + florSeat) : (florSeat === 4 ? more % 100 : Math.floor(more / 100)) % 99;
    const told = florSeat >= 0 && (said > 0 || !stage); // a Flor nobody answered is shown at the end
    const envido = n(FLOR_PAID) ? [told ? `${n(FLOR_BEST)}` : '', `+${n(FLOR_PAID)}`, n(FLOR_SIDE) - 1, 0] : stage === 4 ? ['', '…', -1, 1]
        : n(PAID) > 0 ? [n(BEST) ? `${n(VALUE)}` : '', `+${n(PAID)}`, n(PAYEE) - 1, 0]
        : stage === 3 ? ['', `For ${n(OFFER)}?`, -1, 1] : ['', '', -1, 0];
    const old = state.variant === 9, mineiro = state.variant === 7, brazil = old || mineiro || state.variant === 6, up = state.counts[TURNED] ?? 0, calls = brazil ? BRAZIL : CALLS;
    const points = k => (brazil ? (mineiro ? MINEIRO_STAKES : PAULISTA_STAKES)[k - 1] : k);
    return { brazil, target: { 2: 20, 6: 12, 7: 12, 8: 40, 9: 12 }[state.variant] ?? 30, onTrick: old && worth > 1 && !n(HAND_SIDE) && Math.max(n(SCORE), n(SCORE + 1)) < 11, trumps: mineiro || old ? 'fixed' : up ? TRUMPS[(up - 1) % 13 + 1] : '', score: (three(state) ? [0, 1, 2] : [0, 1]).map(k => n(SCORE + k)), alone: three(state) ? (n(DEALER) + 1) % 3 : -1, partners: six(state) ? 3 : state.players === 4, colours: (state.colours ?? []).slice(0, state.players ?? 4),
        stake: [calls[Math.max(0, worth - 1 + asked)], !worth ? '' : asked ? `For ${points(worth + 1)}?` : n(HAND_SIDE) ? `+${points(worth)}` : `${points(worth)}`, n(HAND_SIDE) - 1, asked],
        side: n(FLOR_PAID) || stage === 4 ? 'Flor' : 'Envido', envido, tricks: [0, 1, 2].map(k => k < n(TRICKS) ? n(RESULTS + k) : -1) };
}

/** Three scores side by side: first the player who is alone, on gold, then the pair. */
function threeScores(c, s) {
    [0, 1, 2].forEach(k => {
        const seat = (s.alone + k) % 3, x = [0.25, 1.77, 3.1][k], w = 1.27, ink = k ? GOLD : INK;
        c.panel(x, 0.32, w, 0.98, k ? 'rgba(255,251,234,0.09)' : GOLD);
        c.dot(seat, x + 0.25, 0.81, 0.18);
        c.say(`${s.score[seat]}`, x + w - 0.1, 0.84, 0.5, ink, { align: 'right' });
    });
    c.say('v', 1.645, 0.82, 0.26, CHALK);
}

function drawSlate(ctx, w, h, s) {
    const c = chalk(ctx, w, h, W, s.colours, s.partners);
    c.frame();
    if (s.alone < 0) c.scores(s.score, s.target); else threeScores(c, s);
    // With three, side 0 is whoever is alone and side 1 the other two.
    const mark = (side, x, y, r) => s.alone < 0 ? c.side(side, x, y, r) : side === 0 ? c.dot(s.alone, x, y, r * 1.2)
        : [1, 2].forEach(k => c.dot((s.alone + k) % 3, x + (2 * k - 3) * r * 1.05, y, r));
    const row = (y, name, middle, note, side, live) => {
        const ink = live ? INK : note ? CHALK : 'rgba(255,251,234,0.5)';
        if (live) c.panel(0.3, y - 0.36, W - 0.6, 0.72, GOLD, 0.1);
        c.say(name, 0.4, y + 0.02, 0.44, ink, { align: 'left' });
        if (middle) c.say(middle, 2.42, y + 0.02, 0.46, GOLD);
        c.say(note, W - 0.4, y + 0.02, 0.44, ink, { align: 'right' });
        if (side >= 0) mark(side, 3.2, y, s.partners === 3 ? 0.145 : 0.17);
    };
    const [stake, worth, winner, asked] = s.stake, [value, paid, payee, open] = s.envido;
    row(1.85, stake, '', worth, winner, asked);
    if (s.brazil) row(2.7, s.onTrick ? 'Bet on' : 'Trumps', '', s.onTrick ? 'this trick' : s.trumps, -1, s.onTrick);
    else row(2.7, s.side, value, paid, payee, open);
    c.say('Tricks', 0.4, 3.77, 0.44, s.tricks[0] < 0 ? 'rgba(255,251,234,0.5)' : CHALK, { align: 'left' });
    s.tricks.forEach((side, k) => {
        const x = 2.3 + k * 0.82;
        c.panel(x - 0.37, 3.4, 0.74, 0.76, 'rgba(255,251,234,0.09)', 0.1);
        if (side > 0) mark(side - 1, x, 3.78, s.partners === 3 ? 0.145 : s.partners || s.alone >= 0 ? 0.165 : 0.27);
        else if (side === 0) c.say('Tie', x, 3.8, 0.32, CHALK);
    });
}

export default {
    ...cards,
    build(B, scene, mats, state) {
        const board = cards.build(B, scene, mats, state);
        board.cells.get(slateCell(state))?.pick.dispose();
        board.spot(slateCell(state), AT, 0.3, W, D);
        if (six(state)) { // the pack would cover the sign of the player at the far left
            board.cells.get(STOCK).pick.dispose();
            board.spot(STOCK, -4.1, -3.1, 1, 1.4);
        }
        // A side player's sign lies by their hand, clear of the slate and the trick.
        for (let seat = 0; seat < state.players; seat++) {
            const { x, z } = board.cells.get(seat).pos;
            if (Math.abs(z) > 0.1) continue;
            board.cells.get(seat).pick.dispose();
            board.spot(seat, Math.sign(x) * 6.1, -2, 1.7, 0.6);
        }
        hand.spots(board, state);
        return board;
    },
    /** At 11 all in Truco Paulista, or 10 all in Mineiro, only one card can be played, whatever it is: a gold edge shows which. */
    invite(r, i, state) {
        const n = numbers(state);
        const last = { 6: 11, 7: 10, 9: 11 }[state.variant];
        if (!last || n(SCORE) !== last || n(SCORE + 1) !== last || i < TURNED + 1) return;
        const edge = r.B.MeshBuilder.CreateGround('truco-only-card', { width: 1.78, height: 2.5 }, r.scene);
        edge.position.copyFrom(r.cellPos(i));
        edge.position.y += 0.01;
        r.addMarker(edge, GOLD, 0.95, true);
    },
    variant: (state, i, piece) => {
        if (state.counts[i] === FACE_DOWN) state = { ...state, counts: { ...state.counts, [i]: 0 } }; // a back
        const label = state.signals?.[i];
        if (label) return 'signal|' + label + '|' + (state.counts[i] || 0);
        return i === slateCell(state) ? 'truco|' + JSON.stringify(slate(state)) : hand.variant(state, i, piece);
    },
    piece(f, piece, owner, variant) {
        const signal = signalPiece(f, piece, owner, variant);
        if (signal) return signal;
        if (!variant.startsWith('truco|')) return hand.piece(f, piece, owner, variant);
        const s = JSON.parse(variant.slice(6));
        return slab(f, variant, { w: W, d: D, h: 0.08, body: '#5b3b1e', res: 150, gloss: 0.08, draw: (ctx, w, h) => drawSlate(ctx, w, h, s) });
    },
};
