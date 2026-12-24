import { MODERN } from './modern/index.js';
import { backgammonCell, mancalaLayout, DOMINOES, LANDLORD, CRAZY, GIN, CRIB, HEARTS, WHIST, MAHJONG, FEATHERS, ROAD } from './boards.js';

/** Per-cell shape variant a piece needs beyond its type (ship hull ends, seed counts, line direction). */
export function variantFor(state, i, piece) {
    if (MODERN[state.game]) return MODERN[state.game].variant(state, i, piece);
    switch (state.game) {
        case 'Battleship': return shipVariant(state.pieces, state.owners, state.size, i);
        case 'Mancala':
        case 'ToguzKorgool': {
            const { xStore, oStore } = mancalaLayout(state.size);
            return `${state.counts[i]}${i === xStore || i === oStore ? 's' : ''}`;
        }
        case 'TurnToStone': return piece === 'Statue' ? `${state.counts[i] ?? 0}` : ''; // who the statue was (0: a pillar)
        case 'DotsAndBoxes': return piece === 'Mark' ? (Math.floor(i / state.size) % 2 === 0 ? 'h' : 'v') : '';
        case 'Backgammon': {
            if (i === 28) { // remaining dice, stored as base-7 digits
                const dice = [];
                for (let n = state.counts[28] ?? 0; n > 0; n = Math.floor(n / 7)) dice.push(n % 7);
                return dice.sort().join(',');
            }
            if (i === 33) return `cube|${state.counts[33] ?? 1}|${state.owners[33] ?? 0}|${(state.counts[34] ?? 0) % 10 === 1 ? 1 : 0}|${Math.floor((state.counts[34] ?? 0) / 10) === 1 ? 1 : 0}`; // value, holder, on offer, out of play (Crawford)
            const c = backgammonCell(i);
            const plakoto = state.variant === 5 || state.variant >= 7 && Math.floor((state.counts[34] ?? 0) / 10) === 1; // on its own, or the second game of tavli
            const pinned = plakoto && i < 24 && (state.counts[31] ?? 0) >> i & 1; // Plakoto: an enemy checker underneath
            return c ? `${state.counts[i] ?? 0}|${c.dir}|${c.kind}${pinned ? '|pin' : ''}` : '';
        }
        case 'SnakesAndLadders': return `${state.counts[i] ?? 0}`; // bitmask of the players on the square
        case 'Knockabout': return i === 14 ? `pile|${state.counts[i] ?? 0}` : `${state.counts[i] ?? 0}`; // cards left, card + 1, or tokens as base-5 digits
        case 'RainbowTrail': return `${state.counts[i] ?? 0}${i === 0 ? '|start' : ''}`; // players' bitmask, card + 1 or cards left
        case 'Goose': {
            const n = state.counts[i] ?? 0;
            return i === 72 ? `${Math.floor(n / 10)},${n % 10}` : `${n}`; // the two dice, or the players' bitmask
        }
        case 'LandlordsGame': {
            const n = state.counts[i] ?? 0;
            if (i === LANDLORD.dice) return `${Math.floor(n / 10)},${n % 10}`;
            if (i === LANDLORD.treasury) return `treasury|${n}`;
            const seat = LANDLORD.purses.indexOf(i);
            if (seat >= 0) {
                // The purse card also shows the seat's rounds, notes, luxury tickets and jail (cells as LandlordsGameRules).
                const c = k => state.counts[k] ?? 0;
                return `purse|${n}|${c(12 + seat)}|${c(108) || 5}|${c(16 + seat)}|${c(100 + seat)}|${c(104 + seat) ? 1 : 0}`;
            }
            return `${n}`; // a track space: the players on it as a bitmask
        }
        case 'LAttaque': return `${(state.counts[i] ?? 0) & 15}`; // the rank, or 0 where the viewer mustn't know it
        case 'Lasca': return `${state.counts[i] ?? 0}`; // the column, as LascaColumn.Encode
        case 'Pegbridge': return `${(state.counts[i] ?? 0) & 15}`; // the links running down the board from this peg
        case 'Puluc': return `${state.counts[i] ?? 0}`; // a stack (8 × own + prisoners), or the kernels' marks as a mask + 1
        case 'Patolli': return `${state.counts[i] ?? 0}`; // stones in a pile, or the beans' marks as a mask + 1
        case 'Omweso': return `${state.counts[i] ?? 0}`;
        case 'Bao': return `${state.counts[i] ?? 0}${i === 32 || i === 33 ? 's' : ''}`; // seeds in the pit, or in hand
        case 'Shogi': return (i >= 112 && i <= 118) || (i >= 2 && i <= 8) ? `h${state.counts[i] ?? 0}` : `${state.counts[i] ?? 0}`; // held, or 1 = promoted
        case 'Klondike': return i === 0 ? `s|${(state.counts[i] ?? 100) - 100}` : i === 1 ? `w|${state.counts[i] ?? 0}` : `${state.counts[i] ?? 0}`; // the stock's size, the waste's fan, or a card
        case 'FreeCell': return i === 0 && (state.counts[i] ?? 0) >= 100 ? `s|${state.counts[i] - 100}` : `${state.counts[i] ?? 0}`; // the undealt pack, or a card
        case 'Sprouts': {
            if (piece === 'Pawn') return `${(state.counts[i] ?? 0) % 4}`;
            const bits = state.counts[i] ?? 0;
            let spots = 0;
            for (const [bit, n] of [[1, i - 25], [2, i + 1], [4, i + 25], [8, i - 1]]) if (bits & bit && state.pieces[n] === 'Pawn') spots |= bit;
            return `${bits}|${spots}|${piece === 'Hit' ? 1 : 0}`; // the line's joins, which of them run into spots, and whether it's still being drawn
        }
        case 'Fourfold': return `${state.counts[i] ?? 0}`; // the piece's traits + 1
        case 'Hedgerow': { const r = Math.floor(i / 17), c = i % 17; return r % 2 && c % 2 ? ((state.counts[i] ?? 1) === 2 ? 'cd' : 'ca') : r % 2 ? 'a' : c % 2 ? 'd' : ''; } // a gap across or down, or the crossing
        case 'Focus': return [56, 57, 7, 6].includes(i) ? `pile|${state.counts[i] ?? 0}` : `${state.counts[i] ?? 0}`; // a tray's pile, or a stack as FocusRules.Code
        case 'Nim': return `${i % 8}`; // which match in its heap, for a slight turn
        case 'ShutTheBox': {
            const n = state.counts[i] ?? 0;
            return i < state.size - 1 ? `${i + 1}|${n}` : i === state.size + 2 ? `${n}` : `${n}`; // a tile and its state, a die, the turn, or a score
        }
        case 'KnowYourOnions': return i < 4 || i === 48 || i === 49 ? `${(state.counts[i] ?? 1e6) - 1e6}` : '';
        case 'SwingsAndRoundabouts': {
            if (i === ROAD.spinner) return `${state.counts[i] ?? 0}`;
            return i >= ROAD.cars ? `${state.counts[i + 5] === 1 ? 1 : 0}|${state.counts[i + 8] ?? 0}` : ''; // a partner aboard, and the children
        }
        case 'SixFeathers': {
            if (i === FEATHERS.die) return `${state.counts[i] ?? 0}`;
            const p = i - FEATHERS.owls;
            if (p < 0 || p >= 6) return '';
            // The feathers won, as a bitmask, and the space the owl is on.
            const won = [0, 1, 2, 3, 4, 5].reduce((m, k) => m | (state.pieces[FEATHERS.won + p * 16 + k] === 'King' ? 1 << k : 0), 0);
            return `${won}|${state.counts[i] ?? FEATHERS.roost}`;
        }
        case 'Timberstack': {
            // Along x or z | how the picked block feels (1 loose … 4 wedged, else 0) | a shade from its id | picked.
            const n = state.counts[i] ?? 0, picked = (state.counts[145] ?? 0) === i + 1;
            const t = (state.counts[152] ?? 0) / 1000, feel = !picked ? 0 : t < 0.3 ? 1 : t < 0.5 ? 2 : t < 0.7 ? 3 : 4;
            const alongX = i === 150 ? 0 : Math.floor(i / 3) % 2 === 0 ? 1 : 0;
            return `${alongX}|${feel}|${(n % 1000) % 6}|${picked ? 1 : 0}`;
        }
        case 'Carrom': return ''; // every disc is drawn where its cell has been moved to
        case 'Concentration': {
            const n = state.counts[i] ?? 0;
            if (Math.floor(i / 14) === 7) return `${n}`; // a player's pairs
            return `${n > 0 ? n : 100}|0`; // a card face up, or its back
        }
        case 'Shires': {
            const n = state.counts[i] ?? 0, row = Math.floor(i / 24), col = i % 24;
            if (row < 13 && col < 13) return n > 0 ? `t|${Math.floor((n % 1000 - 1) / 4)}|${(n % 1000 - 1) % 4}|${Math.floor(n / 1000) - 1}` : '';
            if (i === 17 * 24 + 5) return n > 0 ? `t|${n - 1}|${state.counts[17 * 24 + 3] ?? 0}|-1` : ''; // the tile in hand, as it is turned
            if (row === 18) return `p|${n}`;
            if (row === 19) return `w|${n}`;
            return '';
        }
        case 'LetterMaze': {
            const n = state.counts[i] ?? 0, row = Math.floor(i / 16);
            if (row < 6) return `d|${n % 100}|${Math.floor(n / 100)}`; // a die: its letter, and its place in the word being traced
            if (row === 7) return `w|${n}`; // a letter of the last word
            if (row === 8) return `p|${n}`; // a player's points
            return `l|${n}`; // what the last word scored
        }
        case 'Minesweeper': return `${state.counts[i] ?? 0}`; // a number, or which mine went off
        case 'Nonogram': return `${state.counts[i] ?? 0}`; // a clue (+100 once its line matches)
        case 'Goofspiel': {
            // A card: its id + 1 (100 for a back), turned to face its holder; a score; the pot.
            const n = state.counts[i] ?? 0, row = Math.floor(i / 14), col = i % 14;
            if (i === 2) return n > 0 ? `s|${Math.min(13, n)}` : 's|0';
            if (row >= 1 && row <= 3 && col === 13) return `${n}`;
            const owner = state.owners[i] ?? 0;
            const suit = i === 1 || i === 75 ? 2 : [0, 0, 1, 3][owner] ?? 0;
            return `${n > 0 ? suit * 13 + n : 100}|0`; // every hand is known to all, so they all face the viewer
        }
        case 'LiarsDice': {
            const n = state.counts[i] ?? 0, row = Math.floor(i / 10), col = i % 10;
            if (row >= 7) return `pad|${n}|${col + 1}`; // a bid on the pad: how many, of which face
            if (row === 0) return i === 1 ? `bid|${n}|big` : i === 2 ? `call|${n}` : ''; // the bid, or how many there were
            if (col < 5) return `${n}`; // a die's face
            if (col === 5) return `${n}|${[0, 1, 2, 3, 4].some(k => state.pieces[row * 10 + k]) ? 1 : 0}`; // dice left, and whether they show
            return `bid|${n}`; // the player's last bid
        }
        case 'Farkle': {
            const n = state.counts[i] ?? 0;
            if (i < 6) return `${n % 10}|${n >= 20 ? 2 : n >= 10 ? 1 : 0}`; // a die: its face, and picked or set aside
            if (i === 7) return `${n}|b`; // the turn's points, blank at 0
            return `${n}`; // the cup, or a score
        }
        case 'Yacht': {
            const n = state.counts[i] ?? 0;
            if (i < 5) return `${n % 10}|${n >= 10 ? 1 : 0}`; // a die: its face, and whether it is kept
            if (i === 5) return `${n}`; // the cup: rolls used
            const row = Math.floor(i / state.size), names = state.size === 17 ? [7, 15] : [];
            return `${n}${names.includes(row) ? '|b' : ''}`; // a score; bonus lines stay blank at 0
        }
        case 'MahjongSolitaire': return `${(state.counts[i] ?? 0) - 1}|flat|0`; // a tile face up, as MahjongTile
        case 'Pyramid': return i === 140 ? `s|${Math.max(0, (state.counts[i] ?? 100) - 100)}` : `${state.counts[i] ?? 0}`; // the stock, or a card
        case 'Golf': return i === 0 ? `s|${Math.max(0, (state.counts[i] ?? 100) - 100)}` : `${state.counts[i] ?? 0}`;
        case 'Spider': return i === 0 ? `s|${Math.max(0, (state.counts[i] ?? 100) - 100)}` : `${state.counts[i] ?? 0}`; // the stock, or a card (face down from 100)
        case 'Cribbage': {
            // Piles show their size; a peg, which seat and the score it marks; a card its face (or 100 for a back) and the way it lies.
            const n = state.counts[i] ?? 0;
            if (i === CRIB.stock || i === CRIB.crib) return `s|${n}`;
            if (i >= CRIB.pegStart && i < CRIB.pegStart + 4) return `peg|${Math.floor((i - CRIB.pegStart) / 2)}|${n - 1}`;
            if (CRIB.isHand(i)) return `${n > 0 ? n : 100}|${CRIB.handYaw(CRIB.seatOf(i), state).toFixed(3)}`;
            return `${n}|0`;
        }
        case 'Mahjong': {
            // The wall (tiles left, the dealer's place and the round's wind), or a tile: tile|pose|yaw, −1 for a back.
            const L = MAHJONG, n = state.counts[i] ?? 0;
            if (i === L.wall) return `wall|${n}|${L.place(state.counts[L.dealerCell] ?? 0, state)}|${(state.counts[L.roundCell] ?? 0) % 4}`;
            const seat = L.seatOf(i), place = L.place(seat, state), yaw = L.yaw(place).toFixed(3);
            if (L.isHand(i)) return `${n - 1}|${n === 0 ? 'stand' : place === 0 ? 'tilt' : 'flat'}|${yaw}`;
            if (L.isMeld(i)) {
                // A concealed kong shows its two middle tiles; the ends lie face down.
                const slot = (i - L.meldStart) % L.meldSlots, meld = Math.floor(slot / 4), k = slot % 4;
                const hidden = ((state.counts[L.concealedStart + seat] ?? 0) >> meld & 1) === 1 && (k === 0 || k === 3);
                return `${n - 1}|${hidden ? 'down' : 'flat'}|${yaw}`;
            }
            return `${n - 1}|flat|${yaw}`;
        }
        case 'Spades':
        case 'Baloot':
        case 'Belot':
            if (i >= 160 && i < 164) { // a bid (count = bid + 1); the Croatian game spells its doubles with a k
                const n = state.counts[i] ?? 0;
                return `bid|${state.game === 'Belot' && (state.variant ?? 0) >= 4 && n >= 8 ? n + 10 : n}`;
            }
            // falls through: the cards lie as in Whist
        case 'Hearts':
        case 'Whist': {
            // The pass pile and tricks won (backs), a card in a hand or the trick, turned to face its player.
            const L = state.game === 'Whist' || state.game === 'Spades' || state.game === 'Baloot' || state.game === 'Belot' ? WHIST : HEARTS, n = state.counts[i] ?? 0;
            if ((i === L.stock && state.game === 'Hearts') || (i >= L.wonStart && i < L.wonStart + 4)) return `s|${n}`;
            if (L.isHand(i)) return `${n > 0 ? n : 100}|${L.handYaw(L.seatOf(i), state).toFixed(3)}`;
            if (i >= L.trickStart && i < L.trickStart + 4) return `${n}|${L.handYaw(i - L.trickStart, state).toFixed(3)}`;
            return `${n}|0`;
        }
        case 'CrazyEights':
        case 'GinRummy': {
            // The stock (cards left), the suit called, or a card: its count, or 100 for a back, and the way it lies.
            const L = state.game === 'GinRummy' ? GIN : CRAZY;
            const n = state.counts[i] ?? 0;
            if (i === L.stock) return `s|${n}`;
            if (i === L.called) return `suit|${n}`;
            if (L.isHand(i)) return `${n > 0 ? n : 100}|${L.handYaw(L.seatOf(i), state).toFixed(3)}`;
            return `${n}|0`;
        }
        case 'Dominoes': {
            // The pile (tiles left), or a tile (its pips, 0 face down) and the way it lies.
            const n = state.counts[i] ?? 0;
            if (i === DOMINOES.boneyard) return `pile|${n}`;
            if (i >= DOMINOES.handStart) return `${n}|${DOMINOES.handYaw(Math.floor((i - DOMINOES.handStart) / DOMINOES.handSlots), state).toFixed(3)}`;
            const double = n > 0 && Math.floor((n - 1) / 7) === (n - 1) % 7;
            return `${n}|${(DOMINOES.chainYaw(i) + (double ? Math.PI / 2 : 0)).toFixed(3)}`; // doubles lie across the line
        }
        case 'Yote': return i === 3 || i === 4 ? `h${state.counts[i] ?? 0}` : ''; // pieces in hand, or one on the board
        case 'Senet': return `${state.counts[i] || 1}`; // borne-off pieces, or the sticks' mask + 1
        case 'Ur': return `${state.counts[i] ?? 0}`; // pieces on the square or in the pile, or the dice mask + 1
        case 'Ludo': return `${state.counts[i] ?? 0}`; // die value, or every player's tokens as base-5 digits
        case 'Pachisi': {
            // Western rules: the dice in hand (bonus moves aren't dice), from doubles + 3 × base-21 amounts.
            if (piece === 'Miss') {
                const dice = [];
                for (let n = Math.floor((state.counts[i] ?? 0) / 3); n > 0; n = Math.floor(n / 21)) if (n % 21 <= 6) dice.push(n % 21);
                return dice.sort().join(',');
            }
            return `${state.counts[i] ?? 0}`; // shells up + 1, or every player's pieces as base-5 digits
        }
        default: return '';
    }
}

/** Hull-segment shape for a Battleship cell: orientation plus which ends are bow/stern. */
export function shipVariant(pieces, owners, s, i) {
    const p = pieces[i], o = owners[i];
    if (p === 'Hit' || p === 'Miss') return '';
    const layerStart = Math.floor(i / (s * s)) * s * s;   // each player has their own 10×10 layer
    const local = i - layerStart, r = Math.floor(local / s), c = local % s;
    const at = (rr, cc) => layerStart + rr * s + cc;
    const same = (rr, cc) => rr >= 0 && rr < s && cc >= 0 && cc < s && pieces[at(rr, cc)] === p && owners[at(rr, cc)] === o;
    const horizontal = same(r, c - 1) || same(r, c + 1);
    const vertical = !horizontal && (same(r - 1, c) || same(r + 1, c));
    if (vertical) return `v${same(r - 1, c) ? 0 : 1}${same(r + 1, c) ? 0 : 1}`;
    return `h${same(r, c - 1) ? 0 : 1}${same(r, c + 1) ? 0 : 1}`;
}
