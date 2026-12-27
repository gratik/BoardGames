// Whispers at Court: sixteen cards, or twenty-one in the larger court, on a velvet table. The cells must match WhispersRules.
import { startBoard, speckle, slab, plate, swapPieces, flyIn, sideOf, turned, facing, backPattern, roundRect, text, wrap } from './kit.js';

const N = 20, PACK = 5 * N, ASIDE = PACK + 2, SHOWN = PACK + 4, COURT = 6 * N, SEEN = 7 * N, W = 18, D = 13.4;
const NAMES = ['', 'Page', 'Lady-in-waiting', 'Fencer', 'Friar', 'Steward', 'Envoy', 'Duchess', 'Heir', 'Eavesdropper', 'Counsellor'];
const DOES = ['', 'Name a card: if they hold it, they are out', 'Look at a hand', 'Compare hands: the lower is out', 'Safe until your next turn', 'Someone throws away their card and draws', 'Swap hands',
    'Must be played with the Steward or Envoy', 'Out if you play it', 'If only you have played one at the end: a point', 'See two more cards, keep one of the three'];
const COLOURS = ['', '#5f7f4f', '#b0688f', '#8c3b3b', '#7a6248', '#4c6a8a', '#3f8580', '#7b4fa0', '#b8892b', '#4a4f57', '#93602c'];
const COUNT = [0, 5, 2, 2, 2, 2, 1, 1, 1], COUNT_LARGE = [0, 6, 2, 2, 2, 2, 1, 1, 1, 2, 2];
const ORDER = [1, 2, 3, 4, 5, 6, 7, 8], ORDER_LARGE = [9, 1, 2, 3, 4, 5, 10, 6, 7, 8]; // the row of characters, by value
const large = s => s.variant === 2 || (s.players ?? 2) > 4, valueOf = (r, big) => r === 9 ? 0 : r === 10 ? 6 : big && r > 5 ? r + 1 : r;

function where(i) {
    const row = Math.floor(i / N), c = i % N;
    const seat = row === 11 ? 6 : row + 1;
    if (row < 5 || row === 11) return c < 3 ? { kind: 'hand', seat, k: c } : c < 16 ? { kind: 'played', seat, k: c - 3 } : c === 17 ? { kind: 'won', seat } : c === 18 ? { kind: 'state', seat } : null;
    if (i === PACK) return { kind: 'pack' };
    if (i === ASIDE) return { kind: 'aside' };
    if (i >= SHOWN && i < SHOWN + 3) return { kind: 'shown', k: i - SHOWN };
    if (row === 6 && c < 10) return { kind: 'court', k: c };
    return row >= 7 && row < 11 && c < 12 ? { kind: 'seen', by: row - 6 + (c > 5 ? 4 : 0), of: c % 6 + 1 } : null;
}

const crowd = s => (s.players ?? 2) > 4; // five or six: the others all sit across the table
const courtW = s => crowd(s) ? 1.36 : (s.players ?? 2) === 2 ? large(s) ? 1.55 : 1.95 : large(s) ? 1.09 : 1.38; // the row of characters is wider when nobody sits at the sides
/** Where a player across a crowded table sits, from left to right, and how much room there is. */
function across(seat, s) { const n = s.players, r = (seat - (s.viewer ?? 1) + n) % n; return { r, x: (r - n / 2) * (17.2 / (n - 1)) }; }
const out = side => side % 2 ? -7.85 : side ? -5.6 : -5.35;       // how far from the middle a player's hand lies
function place(i, s) {
    const w = where(i);
    if (w.kind === 'pack') return crowd(s) ? [-8.1, 0.8] : [-7.6, 5.55];
    if (w.kind === 'aside') return crowd(s) ? [-8.1, -0.9] : [-6.3, 5.55];
    if (w.kind === 'shown') return [5.6 + w.k * 1.05, 5.55];
    if (w.kind === 'court') { const row = large(s) ? ORDER_LARGE : ORDER; return [(row.indexOf(w.k + 1) - (row.length - 1) / 2) * (courtW(s) + 0.08) + (crowd(s) ? 0.35 : 0), 0]; }
    if (crowd(s)) {
        const { r, x } = across(w.seat ?? w.of, s), k = w.k ?? 0;
        if (r) return { hand: [x - 1.2 + k * 0.28, 5.55], won: [x + 0.2, 5.85], state: [x + 0.2, 5.05], seen: [x + 1.3, 5.55], played: [x + (k % 6 - 2.5) * 0.54, k < 6 ? 3.95 : 3] }[w.kind];
    }
    const side = crowd(s) ? 0 : sideOf(w.seat ?? w.of, s), z = out(side), one = side === 0 ? 1.62 : 1.1;
    if (w.kind === 'hand') return turned(side, (w.k === 2 ? -1.5 : w.k - 0.5) * one, z); // the third, for the counsellor, on the left
    if (w.kind === 'played') return turned(side, (w.k - 3) * 0.86, z + (side === 0 ? 2.25 : 1.75));
    if (w.kind === 'won') return turned(side, side === 0 ? 3 : 2.3, z);
    if (w.kind === 'state') return turned(side, side === 0 ? -2.75 : -2.1, z);
    return turned(side, side === 0 ? 4.4 : 3.5, z);
}

const isNear = (seat, s) => seat === (s.viewer ?? 1);

function build(B, scene, mats, s) {
    const n = s.players ?? 2;
    const board = startBoard(B, scene, mats, {
        name: `whispers-${n}-${large(s)}`, w: W, d: D, res: 72, wood: ['#5a3520', '#331c10', 41], beta: 0.4,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, D * res, '#4a2140', 'rgba(0,0,0,0.16)', 'rgba(255,200,240,0.05)', 18000);
            ctx.strokeStyle = 'rgba(226,190,110,0.55)'; ctx.lineWidth = 4;
            roundRect(ctx, 16, 16, W * res - 32, D * res - 32, 26); ctx.stroke();
            const cw = (courtW(s) + 0.08) * (large(s) ? 10 : 8) + 0.3, ch = courtW(s) * 1.4 + 0.3, [x, y] = px(-cw / 2 + (crowd(s) ? 0.35 : 0), ch / 2); ctx.fillStyle = 'rgba(0,0,0,0.22)'; roundRect(ctx, x, y, cw * res, ch * res, 18); ctx.fill();
        },
    });
    for (let i = 0; i < 12 * N; i++) {
        const w = where(i);
        if (!w || w.kind === 'court' && w.k > 7 && !large(s) || (w.seat ?? w.of ?? 1) > n || (w.by ?? 1) > n || w.kind === 'shown' && n > 2) continue;
        const near = w.seat && isNear(w.seat, s), big = { hand: near ? 1.55 : 1.05, court: courtW(s), won: 1.35 }[w.kind] ?? 0.8;
        board.spot(i, ...place(i, s), big, w.kind === 'won' ? 0.9 : big * 1.4);
    }
    return board;
}

/** A character: a bust in a frame, told apart by what is worn or carried. */
function drawCard(ctx, r, w, h, words, big) {
    const u = w / 100;
    ctx.fillStyle = '#f6ecd6'; ctx.fillRect(0, 0, w, h);
    ctx.fillStyle = COLOURS[r]; roundRect(ctx, 5 * u, 5 * u, w - 10 * u, h - 10 * u, 6 * u); ctx.fill();
    const top = 24 * u, tall = (words ? 62 : 84) * u;
    ctx.fillStyle = '#f3e3bf'; roundRect(ctx, 11 * u, top, w - 22 * u, tall, 5 * u); ctx.fill();
    ctx.save(); ctx.beginPath(); ctx.rect(11 * u, top, w - 22 * u, tall); ctx.clip();
    ctx.translate(50 * u, top + tall * 0.55); ctx.scale(u * tall / (62 * u), u * tall / (62 * u));
    const dark = '#3a2a22', gold = '#d9a93a', shape = (c, pts) => { ctx.fillStyle = c; ctx.beginPath(); pts.forEach(p => ctx.lineTo(...p)); ctx.fill(); }, disc = (c, x, y, q) => { ctx.fillStyle = c; ctx.beginPath(); ctx.arc(x, y, q, 0, 7); ctx.fill(); };
    if (r === 2 || r === 7) shape(r === 2 ? '#7c4a2c' : '#2f2430', [[-15, -12], [15, -12], [19, 16], [-19, 16]]);
    ctx.fillStyle = COLOURS[r]; ctx.beginPath(); ctx.ellipse(0, 36, 29, 24, 0, Math.PI, 0); ctx.fill();
    disc('#e8b990', 0, -3, 13);
    disc(dark, -4.5, -4, 1.5); disc(dark, 4.5, -4, 1.5);
    ctx.strokeStyle = dark; ctx.lineWidth = 1.4; ctx.beginPath(); ctx.arc(0, 0, 5, 0.3, Math.PI - 0.3); ctx.stroke();
    if (r === 1) { shape('#a33', [[-15, -9], [15, -9], [9, -21], [-11, -19]]); shape('#fff', [[8, -14], [22, -28], [14, -12]]); }
    else if (r === 2) { ctx.fillStyle = '#7c4a2c'; ctx.beginPath(); ctx.arc(0, -7, 14.5, Math.PI, 0); ctx.fill(); disc('#f7d5e4', 11, -14, 4.5); }
    else if (r === 3) { shape(dark, [[-22, -9], [22, -9], [10, -13], [8, -21], [-8, -21], [-10, -13]]); ctx.strokeStyle = '#8d939c'; ctx.lineWidth = 3; ctx.beginPath(); ctx.moveTo(20, 28); ctx.lineTo(32, -26); ctx.stroke(); ctx.strokeStyle = gold; ctx.beginPath(); ctx.moveTo(15, 15); ctx.lineTo(30, 18); ctx.stroke(); }
    else if (r === 4) { ctx.strokeStyle = '#5b4632'; ctx.lineWidth = 7; ctx.beginPath(); ctx.arc(0, -2, 15, Math.PI * 0.85, Math.PI * 0.15); ctx.stroke(); }
    else if (r === 5) { ctx.fillStyle = '#ddd'; ctx.beginPath(); ctx.arc(0, -7, 14.5, Math.PI, 0); ctx.fill(); ctx.strokeStyle = gold; ctx.lineWidth = 3; ctx.beginPath(); ctx.arc(24, 5, 5, 0, 7); ctx.moveTo(24, 10); ctx.lineTo(24, 26); ctx.lineTo(29, 26); ctx.moveTo(24, 21); ctx.lineTo(28, 21); ctx.stroke(); }
    else if (r === 6) { shape('#245', [[-16, -8], [16, -8], [0, -24]]); ctx.save(); ctx.translate(20, 14); ctx.rotate(0.4); ctx.fillStyle = '#fffbe8'; ctx.fillRect(-7, -11, 14, 22); disc('#b02a2a', 0, 7, 3); ctx.restore(); }
    else if (r === 7) shape('#e6e9f0', [[-13, -11], [-13, -17], [-6, -14], [0, -24], [6, -14], [13, -17], [13, -11]]);
    else if (r === 9) { shape('#2d3138', [[-19, 8], [-15, -14], [0, -24], [15, -14], [19, 8], [12, -2], [9, -12], [-9, -12], [-12, -2]]); ctx.fillStyle = '#2d3138'; ctx.fillRect(-13, -7.5, 26, 6.5); disc('#fff', -4.5, -4, 2.2); disc('#fff', 4.5, -4, 2.2); disc(dark, -4.5, -4, 1.1); disc(dark, 4.5, -4, 1.1); }
    else if (r === 10) { shape('#d9d5cc', [[-10, 3], [10, 3], [4, 20], [0, 25], [-4, 20]]); shape('#5a2f16', [[-15, -9], [15, -9], [11, -21], [-11, -21]]); ctx.fillStyle = gold; ctx.fillRect(-15, -12, 30, 3); ctx.fillStyle = '#fffbe8'; ctx.fillRect(16, 4, 8, 24); disc('#c9b98a', 20, 4, 4); disc('#c9b98a', 20, 28, 4); }
    else shape(gold, [[-15, -10], [-18, -25], [-8, -17], [0, -28], [8, -17], [18, -25], [15, -10]]);
    ctx.restore();
    ctx.fillStyle = '#fff'; ctx.beginPath(); ctx.arc(17 * u, 17 * u, 13 * u, 0, 7); ctx.fill();
    text(ctx, `${valueOf(r, big)}`, 17 * u, 18 * u, 19 * u, COLOURS[r]);
    text(ctx, NAMES[r], 62 * u, 15 * u, (NAMES[r].length > 9 ? 8.6 : 13) * u, '#fff');
    if (words) wrap(ctx, DOES[r], 50 * u, 96 * u, 82 * u, 9.6 * u, '#fff', { weight: 600 });
    else if (h > w) text(ctx, NAMES[r], 50 * u, h - 17 * u, (NAMES[r].length > 9 ? 9.5 : 14) * u, '#fff');
}

function piece(f, kind, owner, variant) {
    const [k, a, yaw, b, set] = variant.split('|'), big = set === 'L', n = +a, w = +b, root = f.root('whisper');
    let node;
    if (k === 'none') return root;
    if (k === 'won') node = plate(f, owner, a, n === 1 ? 'round' : 'rounds', { w: 1.3, d: 0.85 });
    else if (k === 'state') {
        const safe = n === 1, hex = safe ? '#d8b34a' : '#3b3036';
        node = slab(f, `whisper-state-${n}`, { w: 1, d: 0.6, h: 0.08, body: hex, draw: (ctx, cw, ch) => { ctx.fillStyle = hex; ctx.fillRect(0, 0, cw, ch); text(ctx, safe ? 'safe' : 'out', cw / 2, ch / 2, ch * 0.5, safe ? '#3a2a10' : '#cbb'); } });
    } else {
        const back = n === 0 || k === 'pack', words = k === 'court' || k === 'near', thick = k === 'pack' ? 0.05 + n * 0.035 : 0.05;
        node = slab(f, `whisper-${back ? 'back' : n}${big ? 'L' : ''}-${words}-${w}${k === 'pack' ? `-${n}` : ''}`, {
            w, d: w * 1.4, h: thick, body: '#efe4ca', res: 210 / w, gloss: 0.4,
            draw: back ? (ctx, cw, ch) => { backPattern(ctx, cw, ch, '#7a2f55', 'rgba(255,215,140,0.4)'); if (k === 'pack') { ctx.fillStyle = 'rgba(40,10,30,0.7)'; ctx.beginPath(); ctx.arc(cw / 2, ch / 2, cw * 0.27, 0, 7); ctx.fill(); text(ctx, `${n}`, cw / 2, ch / 2, cw * 0.34, '#ffe9b0'); } }
                : (ctx, cw, ch) => { drawCard(ctx, n, cw, ch, words, big); if (k === 'court') text(ctx, `×${(big ? COUNT_LARGE : COUNT)[n]}`, cw * 0.88, ch * 0.945, cw * 0.09, 'rgba(255,255,255,0.9)'); },
        });
    }
    node.parent = root; node.rotation.y = +yaw;
    return root;
}

export default {
    build, piece, seats: true,
    variant(s, i) {
        const w = where(i), n = s.counts[i] ?? 0, set = large(s) ? '|L' : '';
        if (w.kind === 'pack') return `pack|${n}|0|1.05`;
        if (w.kind === 'aside') return 'card|0|0|1.05';
        if (w.kind === 'shown') return `card|${n}|0|0.95${set}`;
        if (w.kind === 'court') return `court|${n}|0|${courtW(s)}${set}`;
        // What someone else has seen is not the viewer's business.
        if (w.kind === 'seen') return n === 0 ? 'none|0|0|0' : `card|${n}|${facing(0)}|0.8${set}`;
        if (crowd(s) && !isNear(w.seat, s)) return w.kind === 'hand' ? `card|${n}|0|0.85${set}` : w.kind === 'played' ? `card|${n}|0|0.62${set}` : `${w.kind}|${n}|0|0`;
        const side = crowd(s) ? 0 : sideOf(w.seat, s), yaw = (side === 2 ? 0 : facing(side)).toFixed(3);
        if (w.kind === 'hand') return side === 0 ? `near|${n}|0|1.5${set}` : `card|${n}|${yaw}|1${set}`;
        return w.kind === 'played' ? `card|${n}|${yaw}|0.8${set}` : `${w.kind}|${n}|${yaw}|0`;
    },
    sync(r, s, next) {
        const changed = swapPieces(r, next).filter(([i, was, now]) => ['hand', 'played'].includes(where(i).kind) && !(was && now));
        flyIn(r, changed, v => v.split('|')[1], { drop: 0.6, height: 0.6 });
        return true;
    },
    mark(r, i) { const w = where(i); r.ring(i, r.colours.valid, w.kind === 'court' ? 1.7 : w.kind === 'hand' ? 1.9 : 1.5, 0.05); },
};
