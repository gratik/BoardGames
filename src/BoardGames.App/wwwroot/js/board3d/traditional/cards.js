// The table for the traditional card games: everyone's hand along their edge, the cards in play in the middle, a
// plate with what each player called, and their pile of cards won. The cells are those of C#'s CardTable.

import { startBoard, speckle, slab, text, flatText } from '../modern/kit.js';
import { faceOf } from './faces.js';

const SIZE = 25, COLUMNS = 20, PLATE = 0, PILE = 6, STOCK = 12, TURNED = 13, TABLE = 25, HAND = 75, HAND_END = 375;
const W = 1.1, D = 1.5, T = 0.012;

export const tableCell = slot => TABLE + Math.floor(slot / COLUMNS) * SIZE + slot % COLUMNS;
export const handCell = (seat, k) => HAND + seat * 2 * SIZE + Math.floor(k / COLUMNS) * SIZE + k % COLUMNS;
const isHand = i => i >= HAND && i < HAND_END;
const seatOfHand = i => Math.floor((i - HAND) / (2 * SIZE));
const isTable = i => i >= TABLE && i < TABLE + 2 * SIZE;
const slotOf = i => Math.floor((i - TABLE) / SIZE) * COLUMNS + (i - TABLE) % SIZE;

// CardWords.PlateWords, in the same order.
const WORDS = ['', 'pass', 'bid', 'double', 'redouble', 'trumps', 'no trumps', 'alone', 'attacks', 'defends', 'out', 'takes', 'tricks', 'points', 'landlord',
    'farmer', 'koi-koi', 'hold', 'raise', 'truco', 'envido', 'game', 'misère', 'solo', 'null', 'grand', 'pairs', 'play', 'big', 'small', 'yes', 'no', 'ace', 'king', 'horse', 'page', 'calls', 'Konter', 'Matt', 'Konter a Matt', 'beat it', "don't beat it", 'grease it', "don't grease it", 'Contra', 'Recontra', 'Sant Vicenç', 'two aces', 'ace + king', 'two kings', 'pot', 'fold'];
const FRENCH_SUITS = ['♠', '♥', '♦', '♣'], LATIN_SUITS = ['swords', 'cups', 'coins', 'clubs'];
function plateText(n, pack) {
    n--;
    const number = Math.floor(n / 100) % 1000 - 1, suit = Math.floor(n / 100000) - 1;
    return [WORDS[n % 100], number >= 0 ? `${number}` : '', suit >= 0 ? [...(pack === 'Latin' ? LATIN_SUITS : FRENCH_SUITS), 'no trumps'][suit] : ''].filter(Boolean).join(' ');
}

/** Where a seat sits, seen by the viewer: 0 near, 1 left, 2 far, 3 right; with five, two share the far edge, 4 on its left and 5 on its right; with six, all of 4, 2 and 5 do. */
function place(seat, state, mirror) {
    const n = state.players ?? 4, r = (seat - ((state.viewer ?? 1) - 1) + n) % n;
    const at = n === 2 ? r * 2 : n === 3 ? [0, 1, 3][r] : n === 5 ? [0, 1, 4, 5, 3][r] : n === 6 ? [0, 1, 4, 2, 5, 3][r] : r;
    return !mirror ? at : [0, 3, 2, 1, 5, 4][at];
}
const YAW = [0, Math.PI / 2, Math.PI, -Math.PI / 2, Math.PI, Math.PI];
const atSide = p => p === 1 || p === 3;
/** How far along the far edge its two players sit, and the outer two of three. */
const HALF = 3.1, THIRD = 4.45;
/** Turns a place worked out for the near seat round to another one; side seats sit further out along their edge. */
const turn = (p, x, z, n = 5) => p === 0 ? [x, z] : p === 2 ? [-x, -z] : p > 3 ? [-x + (p === 4 ? -1 : 1) * (n === 6 ? THIRD : HALF), -z] : p === 1 ? [z * 1.36, -x] : [-z * 1.36, x];

const TILE = { w: 0.74, h: 0.2, d: 1.04, inks: ['#1d1d20', '#c4262e', '#d18a12', '#1f5fb0'] };

/** A numbered rummy tile (a joker is a star), or a blank back for −1. */
function tileMesh(f, id, parent, y = 0) {
    const tile = slab(f, id < 0 ? 'tile-back' : `tile-${id}`, {
        w: TILE.w, d: TILE.d, h: TILE.h, body: '#f1e7cf', gloss: 0.6, res: 170, draw: (ctx, w, h) => {
            speckle(ctx, w, h, id < 0 ? '#e6d8b8' : '#f7efdc', 'rgba(120,90,40,0.06)', 'rgba(255,255,255,0.12)', 700);
            if (id < 0) { ctx.strokeStyle = 'rgba(120,90,40,0.25)'; ctx.lineWidth = 5; ctx.strokeRect(12, 12, w - 24, h - 24); return; }
            const ink = id >= 52 ? '#3a7d44' : TILE.inks[Math.floor(id / 13)];
            text(ctx, id >= 52 ? '★' : `${id % 13 + 1}`, w / 2, h * 0.36, h * 0.46, ink, { font: '"Segoe UI", system-ui, sans-serif', weight: 800 });
            if (id >= 52) return;
            ctx.strokeStyle = ink; ctx.lineWidth = 7; ctx.beginPath(); ctx.arc(w / 2, h * 0.76, w * 0.13, 0, Math.PI * 2); ctx.stroke();
        },
    });
    tile.parent = parent; tile.position.y = y;
}

/** The face-down stock of a tile game: a few stacks, fewer as it runs down, with how many are left. */
function tileStock(f, n) {
    const root = f.root(`tiles-${n}`), stacks = Math.min(3, Math.ceil(n / 25));
    for (let s = 0; s < stacks; s++) for (let k = 0; k < Math.min(4, Math.ceil((n - s * 25) / 6)); k++) {
        const at = f.root('stock-tile'); at.parent = root; at.position.set((s - 1) * (TILE.w + 0.05), k * (TILE.h + 0.01), 0);
        tileMesh(f, -1, at);
    }
    const label = flatText(f, `left-${n}`, `${n}`, { w: 0.9, d: 0.5, size: 0.4, colour: '#f3e6c4' });
    label.parent = root; label.position.set(0, 0.01, -0.85);
    return root;
}

/** A card id lying face up, or a back for −1. */
export function cardMesh(f, pack, id, parent, y = 0) {
    if (pack === 'Tiles') return tileMesh(f, id, parent, y);
    const box = f.B.MeshBuilder.CreateBox('card', { width: W, height: T, depth: D, faceUV: f.cardUV() }, f.scene);
    box.position.y = y + T / 2;
    box.material = id < 0 ? f.klondikeBack() : faceOf(f, pack, id);
    box.parent = parent;
}

/**
 * A card game's look. hand: how many cards a hand can hold and how many to a row (either can be a function of state), and backRow how many to a row in the other players' hands, if that differs; table: where slot k of the cards
 * in the middle lies, as (k, state, trickPlace) → [x, z, turn, lift]; slots: how many there are; cloth: the colours;
 * middle: the stock and the turned card lie side by side in the middle; mirror: play goes to the right; doubled: with two players, each also has a row of face-up cards, which are seats 3 and 4.
 */
export function cardTable({ name, pack = 'French', hand = 13, perRow = hand, backRow, slots = 4, table, mirror = false, cloth = '#1f5a3a', border = '#d6b260', pattern, doubled = false, wood = ['#5a3418', '#2a160a'], stock = [-2.65, 1.9], turned = [-1.47, 1.9], middle = false }) {
    const two = state => doubled && (state.players ?? 4) === 2;
    /** With two: whether a seat is the far player's, and whether it is a row on the table. */
    const twoSeat = (seat, state) => [seat % 2 !== ((state.viewer ?? 1) - 1) % 2, seat > 1];
    const twoTrick = (k, state) => { const [far, row] = twoSeat(k, state), x = row ? 0.65 : -0.65; return far ? [-x, 1, Math.PI] : [x, -1, 0]; };
    const trick = (k, state) => { if (two(state)) return twoTrick(k, state); const p = place(k, state, mirror); return [...turn(p, 0, -1.15, state.players === 6 ? 5 : 0).map((v, a) => a ? v * 0.95 : v * 0.82), YAW[p]]; };
    const spotOf = (k, state) => (table ?? trick)(k, state, trick, seat => place(seat, state, mirror));
    const of = (v, state) => typeof v === 'function' ? v(state) : v;
    const handAt = (seat, k, state) => {
        if (two(state) && seat > 1) {
            const [far] = twoSeat(seat, state), x = (k - 2) * 1.3, z = -2.9;
            return far ? [-x, -z, Math.PI, 0, 1.25] : [x, z, 0, 0, 1.25];
        }
        const p = place(seat, state, mirror), across = (p > 0 && of(backRow, state)) || of(perRow, state), step = Math.min(0.78, 10.4 / Math.max(1, across - 1));
        const row = Math.floor(k / across), c = k % across, near = p === 0;
        const s = near ? step : Math.min(step, (state.players === 6 && !atSide(p) ? 2.9 : p > 3 ? 4.2 : 7.4) / Math.max(1, across - 1));
        // The second row of the near hand lies behind the first, nearer the middle, so both show their corners.
        const [x, z] = turn(p, (c - (across - 1) / 2) * s, -4.75 + row * (near ? 1.15 : 0.5), state.players);
        return [x, z, YAW[p], c * 0.004 + (near ? (3 - row) * 0.05 : row * 0.09), s];
    };
    return {
        movement: true, seats: true,
        build(B, scene, mats, state) {
            const board = startBoard(B, scene, mats, {
                name: `cards-${name}`, w: 16.6, d: 12.6, wood: [...wood, 1931], thick: 0.32, beta: 0.55, gloss: 0.1, res: 84,
                draw: (ctx, px, res) => {
                    const w = 16.6 * res, h = 12.6 * res;
                    speckle(ctx, w, h, cloth, 'rgba(0,0,0,0.07)', 'rgba(255,255,230,0.04)', 16000);
                    ctx.strokeStyle = border; ctx.globalAlpha = 0.6; ctx.lineWidth = 6; ctx.strokeRect(34, 34, w - 68, h - 68); ctx.lineWidth = 2; ctx.strokeRect(46, 46, w - 92, h - 92); ctx.globalAlpha = 1;
                    pattern?.(ctx, px, res, w, h);
                    const g = ctx.createRadialGradient(w / 2, h / 2, h * 0.2, w / 2, h / 2, w * 0.62);
                    g.addColorStop(0, 'rgba(255,245,215,0.10)'); g.addColorStop(1, 'rgba(0,0,0,0.38)'); ctx.fillStyle = g; ctx.fillRect(0, 0, w, h);
                },
            });
            // With five or more, somebody's card in the trick lies where the stock would: it goes by the near player instead.
            const full = (state.players ?? 4) > 4 && !middle, pair = two(state);
            board.spot(STOCK, ...(pair ? [-4.3, 0] : full ? [-2.6, -2.95] : stock), W, D);
            board.spot(TURNED, ...(pair ? [4.3, 0] : full ? [-1.42, -2.95] : turned), W, D);
            for (let k = 0; k < Math.max(of(slots, state), state.players ?? 4); k++) {
                const [x, z, yaw = 0, lift = 0] = spotOf(k, state), across = Math.abs(Math.sin(yaw)) > 0.7;
                board.spot(tableCell(k), x, z, across ? D : W, across ? W : D, lift);
            }
            for (let seat = 0; seat < (pair ? 4 : state.players ?? 4); seat++) {
                if (pair) {
                    const [far, row] = twoSeat(seat, state), s = far ? -1 : 1;
                    if (!row) { board.spot(PLATE + seat, -4.4 * s, -2.9 * s, 1.7, 0.6); board.spot(PILE + seat, 4.3 * s, -2.9 * s, W, D); }
                    for (let k = 0; k < (row ? 5 : of(hand, state)); k++) { const [x, z, , lift, w] = handAt(seat, k, state); board.spot(handCell(seat, k), x, z, w, D, lift); }
                    continue;
                }
                const p = place(seat, state, mirror);
                if (name === 'doudizhu' && state.players === 4) {
                    board.spot(PLATE + seat, ...(atSide(p) ? [p === 1 ? -4.6 : 4.6, 0] : turn(p, 0, -2.28)), 1.7, 0.6);
                } else board.spot(PLATE + seat, ...(atSide(p) ? [p === 1 ? -4.45 : 4.45, 0] : turn(p, 0, -3.15, state.players)), 1.7, 0.6);
                board.spot(PILE + seat, ...(atSide(p) ? [p === 1 ? -4.4 : 4.4, p === 1 ? -2.0 : 2.0] : turn(p, p > 3 || p === 2 && state.players === 6 ? 1.4 : 4.1, -3.0, state.players)), atSide(p) ? D : W, atSide(p) ? W : D);
                for (let k = 0; k < of(hand, state); k++) {
                    const [x, z, , lift, s] = handAt(seat, k, state);
                    board.spot(handCell(seat, k), x, z, atSide(p) ? D : s, atSide(p) ? s : D, lift);
                }
            }
            return board;
        },
        variant(state, i, piece) {
            let n = state.counts[i] ?? 0;
            if (name === 'doudizhu' && state.players === 4 && n > 0 && (isHand(i) || isTable(i))) n = (n - 1) % 54 + 1;
            if (i < PILE) return `plate|${n}`;
            if (i < PILE + 6) return `back|${n}|${YAW[place(i - PILE, state, mirror)].toFixed(3)}`;
            if (i === STOCK) return `back|${n}|0`;
            if (i === TURNED) return `card|${n}|0`;
            if (isTable(i)) return `card|${n}|${(spotOf(slotOf(i), state)[2] ?? 0).toFixed(3)}`;
            if (isHand(i) && two(state) && seatOfHand(i) > 1) return `card|${n}|${handAt(seatOfHand(i), 0, state)[2].toFixed(3)}${piece === 'Bishop' ? '|under' : ''}`;
            if (isHand(i)) return `card|${n}|${YAW[place(seatOfHand(i), state, mirror)].toFixed(3)}${piece === 'King' && n > 0 ? '|up' : ''}`;
            return '';
        },
        piece(f, piece, owner, variant) {
            const [kind, count, yaw = '0', up] = variant.split('|'), n = parseInt(count, 10) || 0;
            if (kind === 'plate') {
                if (!n) return null;
                const word = plateText(n, pack), hex = f.ownerHex(owner), root = f.root(`plate-${owner}-${n}`), red = /[♥♦]/.test(word);
                slab(f, `call-${hex}-${word}`, { w: 1.6, d: 0.56, h: 0.05, body: hex, draw: (ctx, w, h) => {
                    ctx.fillStyle = '#fbf6e6'; ctx.fillRect(0, 0, w, h); ctx.strokeStyle = hex; ctx.lineWidth = 9; ctx.strokeRect(4, 4, w - 8, h - 8);
                    text(ctx, word, w / 2, h / 2 + 2, Math.min(40, 330 / Math.max(4, word.length)), red ? '#c0262d' : '#2a2016');
                } }).parent = root;
                return root;
            }
            if (kind === 'back') {
                if (pack === 'Tiles') return n > 0 ? tileStock(f, n) : null;
                const pile = f.klondikeCards(`s|${n}`);
                if (!pile) return null;
                const root = f.root(`pile-${n}-${yaw}`); pile.parent = root; pile.rotation.y = parseFloat(yaw);
                return root;
            }
            const root = f.root(`card-${pack}-${variant}`), inner = f.root('card-turned');
            inner.parent = root; inner.rotation.y = parseFloat(yaw);
            if (up === 'under') { // on a face-down card that shows at the edge
                const lower = f.root('card-under'); lower.parent = inner; lower.position.set(0.1, 0, 0.1);
                cardMesh(f, pack, -1, lower);
            }
            cardMesh(f, pack, n - 1, inner, up === 'under' ? T : 0);
            if (up === 'up') { inner.position.z = 0.42; inner.position.y = 0.06; }
            return root;
        },
    };
}
