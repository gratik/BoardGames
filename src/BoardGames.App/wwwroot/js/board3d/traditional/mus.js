import { cardTable } from './cards.js';
import { slab, text } from '../modern/kit.js';
import { bigHand, chalk, numbers, CHALK, GOLD, INK, signalPiece } from './slate.js';

// The Mus table: the shared card table, with your four cards laid out large, and a slate in the middle with both
// sides' scores and a line for each contest: what was bet, who it went to and for how much.
const fiveCards = state => state.variant === 13 || state.variant === 15;
const cards = cardTable({ name: 'mus', pack: 'Latin', hand: state => fiveCards(state) ? 5 : 4, mirror: true, middle: true, stock: [-5, -2.85] });
const four = bigHand(cards, 4), five = bigHand(cards, 5, { big: 1.42, gap: 1.52 });
const hand = state => fiveCards(state) ? five : four;
const slateCell = state => state.variant >= 12 ? 5 : state.players === 6 ? 6 : 4, W = 7.4, D = 4.7;
const STAGE = 1, DEALER = 2, SCORE = 8, ROUND = 20, STAKE = 21, BETTOR = 27, ACCEPTED = 30, PAID = 40, WON = 45;
const NAMES = ['Grande', 'Chica', 'Pares', 'Juego', 'Punto'];

/** Everything on the slate. */
function slate(state) {
    const n = numbers(state), stage = n(STAGE), round = n(ROUND), dealt = stage > 0, contests = dealt && stage > 2;
    if (state.variant >= 12) {
        const pots = NAMES.map((_, i) => (state.counts[70 + i] ?? 0) / 2);
        const seats = Array.from({ length: state.players }, (_, i) => n(SCORE + i));
        const start = (n(DEALER) + 1) % seats.length;
        const mano = seats.map((_, i) => (start + i) % seats.length).find(i => seats[i]);
        // In a session a digit for each seat counts the games it has lost.
        const lost = state.variant >= 14 ? seats.map((_, i) => Math.floor(n(SCORE + 5) / 10 ** (i + 1)) % 10) : null;
        return { seats, lost, pots, mano, colours: state.colours, rows: [0, 1, 2, round === 4 ? 4 : 3].map(r => {
            const live = contests && round === r;
            const note = live ? stage === 3 ? 'Have it?' : n(STAKE) ? 'Bet ' + n(STAKE) : 'Open'
                : n(WON + r) ? 'Best' : pots[r] ? 'Pot ' + pots[r] : n(35 + r) ? 'Folded' : contests && r < round ? 'No bet' : '';
            return [NAMES[r], note, live && n(STAKE) ? n(BETTOR) : n(WON + r) - 1, live];
        }), dealt, title: stage === 1 ? 'New cards?' : stage === 2 ? 'Discarding' : '' };
    }
    const bet = v => v < 0 ? 'Órdago' : `Bet ${v}`;
    const row = r => {
        const live = contests && r === round;
        if (n(WON + r)) return [NAMES[r], `+${n(PAID + r)}`, n(WON + r) - 1, 0];
        if (live && stage !== 5) return [NAMES[r], stage === 3 ? 'Have it?' : n(29) === 2 ? 'Seen ' + n(STAKE) : n(STAKE) ? bet(n(STAKE)) : 'Open', n(STAKE) ? (n(BETTOR) + (n(29) === 2 ? 1 : 0)) % 2 : -1, 1];
        if (n(ACCEPTED + r)) return [NAMES[r], bet(n(ACCEPTED + r)), -1, 0];
        return [NAMES[r], contests && r < round ? 'No bet' : '', -1, 0];
    };
    const punto = round === 4 || n(WON + 4) ? 4 : 3;
    return { games: (state.variant & 1) ? [n(10), n(11)] : null, score: [n(SCORE), n(SCORE + 1)], rows: [0, 1, 2, punto].map(row), mano: (n(DEALER) + 1) % (state.players ?? 4),
        title: stage === 1 ? 'New cards?' : stage === 2 ? 'Discarding' : '', colours: (state.colours ?? []).slice(0, state.players ?? 4), dealt };
}

function drawSlate(ctx, w, h, s) {
    const c = chalk(ctx, w, h, W, s.colours ?? [], s.seats ? false : s.colours.length === 6 ? 3 : true);
    c.frame();
    if (s.seats) {
        c.say(s.lost ? 'Lost' : 'Stones', 0.55, 0.8, 0.48, CHALK, { align: 'left' });
        const many = s.lost && s.seats.length > 3, step = many ? 0.69 : 0.72; // room for the pot beside five seats
        s.lost?.forEach((games, i) => {
            c.dot(i, 1.86 + i * step, 0.79, 0.15);
            c.say(String(games), 2.2 + i * step, 0.81, many ? 0.42 : 0.46, games === Math.max(...s.lost) && games ? GOLD : CHALK);
        });
        c.say('Pot ' + s.pots.reduce((a, b) => a + b, 0), W - 0.55, 0.8, many ? 0.5 : 0.65, GOLD, { align: 'right' });
    } else c.scores(s.score, 40);
    s.rows.forEach(([name, note, side, live], r) => {
        const y = 1.72 + r * 0.6, ink = live ? INK : note ? CHALK : 'rgba(255,251,234,0.5)';
        if (live) c.panel(0.35, y - 0.29, W - 0.7, 0.58, GOLD, 0.1);
        c.say(name, 0.6, y + 0.02, 0.46, ink, { align: 'left' });
        c.say(note, W - 0.6, y + 0.02, Math.min(0.46, 3.15 / note.length), ink, { align: 'right' });
        if (side >= 0) c.side(side, 4.15, y, 0.21);
    });
    if (!s.dealt && !s.rows.some(r => r[1])) return;
    c.say('Speaks first', 0.6, 4.18, 0.36, '#cfd8c8', { align: 'left', weight: 600 });
    c.dot(s.mano, 3.05, 4.17, 0.2);
    if (s.games) c.say(`Games ${s.games.join('–')}`, W - 0.6, 4.18, 0.4, GOLD, { align: 'right' });
    else if (s.title) c.say(s.title, W - 0.6, 4.18, 0.42, GOLD, { align: 'right' });
}

export default {
    ...cards,
    build(B, scene, mats, state) {
        const board = cards.build(B, scene, mats, state);
        const cell = slateCell(state);
        board.cells.get(cell)?.pick.dispose();
        board.spot(cell, 0, 0.25, W, D);
        for (let seat = 0; seat < (state.players ?? 4); seat++) { // the side players' calls, clear of the slate
            const c = board.cells.get(seat); if (Math.abs(c.pos.x) > 4) c.pos.x = Math.sign(c.pos.x) * 4.66;
        }
        hand(state).spots(board, state);
        return board;
    },
    variant(state, i, piece) {
        const label = state.signals?.[i];
        if (label) return 'signal|' + label + '|' + (state.counts[i] || 0);
        return i === slateCell(state) ? 'mus|' + JSON.stringify(slate(state)) : hand(state).variant(state, i, piece);
    },
    piece(f, piece, owner, variant) {
        const signal = signalPiece(f, piece, owner, variant);
        if (signal) return signal;
        if (!variant.startsWith('mus|')) return four.piece(f, piece, owner, variant);
        const s = JSON.parse(variant.slice(4));
        return slab(f, variant, { w: W, d: D, h: 0.08, body: '#5b3b1e', res: 150, gloss: 0.08, draw: (ctx, w, h) => drawSlate(ctx, w, h, s) });
    },
};
