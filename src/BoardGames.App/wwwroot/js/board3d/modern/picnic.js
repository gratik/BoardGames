// Picnic: a blanket on the grass for each player, the viewer's hand in front. The cells must match PicnicRules.
import { startBoard, speckle, slab, plate, flatText, swapPieces, flyIn, backPattern, roundRect, text, wrap } from './kit.js';

const N = 24, MENU = 3 * N + 23, ZERO = 100, W = 20.4, D = 16.4;
const NAMES = ['', 'Sandwich', 'Cheese', 'Berries', 'Lemonade', 'Lemonade', 'Lemonade', 'Biscuit', 'Cupcake', 'Slice of cake', 'Cream', 'Pie', 'Basket', 'Boiled egg', 'Grapes', 'Olives', 'Soup', 'Teapot', 'Checked cloth', 'Ice lolly', 'Cracker', 'Cracker', 'Cracker', 'Cracker', 'Melon', 'Orange', 'Pineapple', 'Fruit', 'Fruit', 'Fruit', 'Second helping', 'Spoon', 'Shopping list'];
const DOES = ['', 'Two: 5', 'Three: 10', '1  3  6  10  15', 'Most: 6. Next: 3', 'Most: 6. Next: 3', 'Most: 6. Next: 3', '1 point', '2 points', '3 points', 'Next cake × 3', 'Counts at the end', 'Later: take two', 'One: −3. More: 7', '1: 2.  2: 6.  3: 0', '1 for each other', '3, if alone', '1 a card, one colour', 'Most colours: 4', 'At the end: 4 = 12', ...Array(4).fill('1  4  9  16'), ...Array(6).fill('At the end'), 'Copies a card', 'Ask for a card', 'Choose one of four'];
const ART = ['', '🥪', '🧀', '🍓', '🍋', '🍋', '🍋', '🍪', '🧁', '🍰', '🍦', '🥧', '🧺', '🥚', '🍇', '🫒', '🍲', '🫖', '🏁', '🍡', '🍘', '🍘', '🍘', '🍘', '🍉', '🍊', '🍍', '🍉🍊', '🍊🍍', '🍉🍍', '🍽️', '🥄', '📝'];
// A second helping laid as a copy: this much and the card it counts as.
const COPY = 32;
const COLOURS = ['', '#3f7fa8', '#d59a1c', '#b8405e', '#6f9c2f', '#6f9c2f', '#6f9c2f', '#a8703d', '#a05aa8', '#7a4632', '#4f9a94', '#c0662c', '#6b5a3a', '#c79a4b', '#6a4a9c', '#77803a', '#c25a3a', '#3f7d8c', '#b03a3a', '#d0568c', ...Array(4).fill('#8a6a2f'), ...Array(6).fill('#c8574a'), '#4d6a8a', '#7d6f9c', '#247477'];
const CHART = [[1, 'Sandwich', 'every two: 5'], [2, 'Cheese', 'every three: 10'], [3, 'Berries', '1, 3, 6, 10, 15'], [4, 'Lemonade', 'most glasses 6, second 3'], [8, 'Cakes', '1, 2 or 3 as shown'], [10, 'Cream', 'the next cake counts three times'],
    [11, 'Pie', 'after three rounds: most +6, fewest −6'], [12, 'Basket', 'later on, swap it for a second card'], [13, 'Boiled eggs', 'only one: −3; two or more: 7'], [14, 'Grapes', '1: 2 points; 2: 6; 3 or more: 0'], [15, 'Olives', 'each 1 for every other player with olives'],
    [16, 'Soup', '3, but thrown away if two are laid at once'], [17, 'Teapot', '1 for each card of your commonest colour'], [18, 'Checked cloth', '4 if nobody has more colours'], [19, 'Ice lolly', 'after three rounds: every four 12'], [20, 'Crackers', 'different shapes: 1, 4, 9, 16'],
    [24, 'Fruit', 'at the end, for each of three: −2, 0, 1, 3, 6, 10'], [30, 'Second helping', 'counts as a card you laid this round'], [31, 'Spoon', 'later on, ask the others for a card'], [32, 'Shopping list', 'choose one of four cards']];

/** What counts at the end, for one and for more. */
const ENDS = { pies: ['pie', 'pies'], lollies: ['lolly', 'lollies'], fruit: ['fruit card', 'fruit cards'] };

function where(i) {
    if (i === MENU) return { kind: 'menu', seat: 0 };
    if (i >= 400 && i < 404) return { kind: 'offer', seat: 0, k: i - 400 };
    if (i >= 368 && i < 399) {
        const k = i - 368, seat = 6;
        if (k < 12) return k < 10 ? { kind: 'hand', seat, k } : { kind: 'pick', seat, k: k - 10 };
        return k < 28 ? { kind: 'table', seat, k: k - 12 } : { kind: ['pies', 'points', 'gain'][k - 28], seat };
    }
    const row = Math.floor(i / N), c = i % N;
    if (row < 3 && c > 11) { const k = c - 12, seat = 5; return row === 0 ? k < 10 ? { kind: 'hand', seat, k } : { kind: 'pick', seat, k: k - 10 } : row === 1 ? { kind: 'table', seat, k } : k < 3 ? { kind: ['pies', 'points', 'gain'][k], seat } : null; }
    if (row < 4) return c < 10 ? { kind: 'hand', seat: row + 1, k: c } : c < 12 ? { kind: 'pick', seat: row + 1, k: c - 10 } : null;
    if (row > 7) return null;
    return c < 16 ? { kind: 'table', seat: row - 3, k: c } : c > 17 && c < 21 ? { kind: ['pies', 'points', 'gain'][c - 18], seat: row - 3 } : null;
}

const across = (seat, s) => { const n = s.players ?? 2; return (seat - (s.viewer ?? 1) + n) % n; }; // 0 is the viewer, then the others from left to right
const tight = s => s.players === 6 ? 0.6 : s.players === 5 ? 0.75 : 1; // four others across the table leave less room for each
const middle = (r, s) => (r - (s.players ?? 2) / 2) * 6.6 * tight(s);

function place(i, s) {
    if (i === MENU) return [0, 0.725];
    const { kind, seat, k } = where(i), r = across(seat, s), x = middle(r, s), t = tight(s);
    if (r === 0) return {
        hand: () => [(k - 4.5) * 1.92, -6.6], pick: () => [2.2 + k * 1.3, -3.1], table: () => [-9.1 + (k % 8) * 1.25, k < 8 ? -2.25 : -3.95],
        points: () => [6.4, -2.55], pies: () => [8.6, -2.55], gain: () => [6.4, -3.75],
    }[kind]();
    return {
        hand: () => [x + (k * 0.17 - 2.7) * t, 7], pick: () => [x + (0.1 + k * 0.4) * t, 7], table: () => [x + (k % 8 - 3.5) * 0.79 * t, k < 8 ? 4.5 : 3.3],
        points: () => [x - 1.5 * t, 5.75], pies: () => [x + 1.5 * t, 5.75], gain: () => [x + 2.1 * t, 7],
    }[kind]();
}

function gingham(ctx, x, y, w, h, colour, res) {
    ctx.save(); roundRect(ctx, x, y, w, h, 12); ctx.clip();
    ctx.fillStyle = '#f6efe2'; ctx.fillRect(x, y, w, h);
    ctx.fillStyle = colour; ctx.globalAlpha = 0.38; const q = res * 0.32;
    for (let a = x; a < x + w; a += q * 2) ctx.fillRect(a, y, q, h);
    for (let b = y; b < y + h; b += q * 2) ctx.fillRect(x, b, w, q);
    ctx.restore();
}

function build(B, scene, mats, s) {
    const n = s.players ?? 2;
    const board = startBoard(B, scene, mats, {
        name: `picnic-${n}`, w: W, d: D, res: 64, wood: ['#8a6238', '#543a1e', 59], beta: 0.4,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, D * res, '#5f8f3c', 'rgba(20,50,0,0.22)', 'rgba(220,255,150,0.12)', 26000);
            for (let r = 0; r < n; r++) {
                const [cx, cz, w, h] = r === 0 ? [-4.73, -3.1, 10.3, 3.6] : [middle(r, s), 3.9, 6.45 * tight(s), 2.6], [x, y] = px(cx - w / 2, cz + h / 2);
                gingham(ctx, x, y, w * res, h * res, '#c8453c', res);
            }
        },
    });
    for (let i = 0; i < 404; i++) {
        const w = where(i);
        if (!w || w.kind === 'offer' || w.seat > n) continue;
        if (w.kind === 'menu') { board.spot(i, ...place(i, s), 1); continue; }
        const near = across(w.seat, s) === 0, t = near ? 1 : tight(s), size = near ? { hand: 1.8, pick: 1.2, table: 1.18, points: 2, pies: 2, gain: 2 }[w.kind] : { hand: 0.3, pick: 0.4, table: 0.75, points: 2, pies: 2, gain: 1.4 }[w.kind];
        board.spot(i, ...place(i, s), size * t, ['points', 'pies', 'gain'].includes(w.kind) ? 0.8 : size * 1.4 * t);
    }
    return board;
}

/** What everything on the menu is worth, on a sheet between the blankets. */
function drawMenu(ctx, menu, w, h, six) {
    const res = w / 19.8;
    ctx.fillStyle = '#fcf4de'; ctx.fillRect(0, 0, w, h);
    const entries = CHART.filter(([c]) => c === 32 ? (menu >> 16 & 1) && (menu >> 30 & 1) : menu >> c % 31 & 1);
    const scale = 8 / entries.length;
    entries.forEach(([c, name, does], k) => {
        if (six && c === 4) does = 'first 6, second 4, third 2';
        const cx = w / 2 + (k - (entries.length - 1) / 2) * scale * 2.46 * res, cy = h / 2;
        ctx.fillStyle = '#000'; ctx.font = `${0.72 * res}px sans-serif`; ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; if (c === 20) drawCracker(ctx, 3, cx, cy - 0.78 * res, res / 80); else ctx.fillText(ART[c], cx, cy - 0.78 * res);
        text(ctx, name, cx, cy - 0.12 * res, 0.32 * res * scale, COLOURS[c]);
        wrap(ctx, does, cx, cy + 0.26 * res, 2.3 * res * scale, 0.27 * res * scale, '#3a2f20', { weight: 600 });
    });
}

/** A cracker, round, square, three-cornered or a star, with holes and salt. */
function drawCracker(ctx, shape, x, y, u) {
    const corners = [0, 4, 3, 10][shape], R = [27, 33, 34, 33][shape] * u, turn = shape === 1 ? Math.PI / 4 : -Math.PI / 2;
    ctx.beginPath();
    if (corners) for (let k = 0; k < corners; k++) {
        const a = turn + k * 2 * Math.PI / corners, q = shape === 3 && k % 2 ? R * 0.52 : R;
        ctx.lineTo(x + Math.cos(a) * q, y + Math.sin(a) * q);
    } else ctx.arc(x, y, R, 0, 2 * Math.PI);
    ctx.closePath();
    ctx.lineJoin = 'round'; ctx.lineWidth = 7 * u; ctx.strokeStyle = '#b9772c'; ctx.stroke();
    ctx.lineWidth = 3 * u; ctx.strokeStyle = '#e2a94f'; ctx.stroke();
    ctx.fillStyle = '#efc474'; ctx.fill();
    ctx.fillStyle = '#a8692a';
    for (const [a, b] of [[0, 0], [-10, 0], [10, 0], [0, -10], [0, 10]]) { ctx.beginPath(); ctx.arc(x + a * u, y + b * u, 1.8 * u, 0, 2 * Math.PI); ctx.fill(); }
    ctx.fillStyle = '#fffdf4';
    for (const [a, b] of [[-6, -6], [6, 5], [7, -7], [-7, 7]]) ctx.fillRect(x + a * u, y + b * u, 2.2 * u, 2.2 * u);
}

function drawCard(ctx, card, w, h, six) {
    const c = card > COPY ? card - COPY : card, u = w / 100, glasses = c >= 4 && c <= 6 ? c - 3 : 0;
    ctx.fillStyle = '#fffaf0'; ctx.fillRect(0, 0, w, h);
    ctx.fillStyle = COLOURS[c]; roundRect(ctx, 5 * u, 5 * u, w - 10 * u, h - 10 * u, 9 * u); ctx.fill();
    ctx.fillStyle = 'rgba(255,250,235,0.95)'; roundRect(ctx, 10 * u, 28 * u, 80 * u, 78 * u, 8 * u); ctx.fill();
    ctx.fillStyle = '#000'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
    if (glasses) {
        // Tall glasses of lemonade, as many as the card counts for.
        for (let k = 0; k < glasses; k++) {
            const x = (50 + (k - (glasses - 1) / 2) * 25) * u;
            ctx.fillStyle = '#f7e27a'; ctx.beginPath(); ctx.moveTo(x - 9 * u, 52 * u); ctx.lineTo(x + 9 * u, 52 * u); ctx.lineTo(x + 7 * u, 92 * u); ctx.lineTo(x - 7 * u, 92 * u); ctx.fill();
            ctx.strokeStyle = '#7f9a9a'; ctx.lineWidth = 2 * u; ctx.beginPath(); ctx.moveTo(x - 10.5 * u, 44 * u); ctx.lineTo(x - 7.5 * u, 94 * u); ctx.lineTo(x + 7.5 * u, 94 * u); ctx.lineTo(x + 10.5 * u, 44 * u); ctx.stroke();
            ctx.strokeStyle = '#d2453c'; ctx.lineWidth = 2.6 * u; ctx.beginPath(); ctx.moveTo(x, 86 * u); ctx.lineTo(x + 7 * u, 35 * u); ctx.stroke();
        }
    } else if (c >= 20 && c < 24) drawCracker(ctx, c - 20, 50 * u, (c === 22 ? 73 : 67) * u, u);
    else if (c > 26 && c < 30) { ctx.font = `${40 * u}px sans-serif`; [...ART[c]].forEach((fruit, k) => ctx.fillText(fruit, (33 + 34 * k) * u, (55 + 26 * k) * u)); }
    else { ctx.font = `${54 * u}px sans-serif`; ctx.fillText(ART[c], 50 * u, 69 * u); }
    text(ctx, NAMES[c], 50 * u, 17 * u, (NAMES[c].length > 13 ? 11 : NAMES[c].length > 9 ? 13 : 16) * u, '#fff');
    text(ctx, six && glasses ? '6 / 4 / 2 points' : DOES[c], 50 * u, 120 * u, (DOES[c].length > 14 ? 10 : 13) * u, '#fff', { weight: 700 });
    if (card <= COPY) return;
    ctx.fillStyle = COLOURS[30]; ctx.beginPath(); ctx.arc(80 * u, 38 * u, 15 * u, 0, 2 * Math.PI); ctx.fill();
    ctx.fillStyle = '#000'; ctx.font = `${19 * u}px sans-serif`; ctx.fillText(ART[30], 80 * u, 39.5 * u);
}

function piece(f, kind, owner, variant) {
    const [k, a, b, lift, six] = variant.split('|'), n = +a, w = +b, root = f.root('picnic-card');
    let node;
    if (k === 'none') return root;
    if (k === 'points') node = plate(f, owner, n, n === 1 ? 'point' : 'points', { w, d: 0.95 });
    else if (k === 'menu') node = slab(f, `picnic-menu-${n}-${six}`, { w: 19.8, d: 2.65, h: 0.03, body: '#efe4c8', res: 110, gloss: 0.1, draw: (ctx, cw, ch) => drawMenu(ctx, n, cw, ch, six) });
    else if (ENDS[k]) node = plate(f, owner, n, ENDS[k][n === 1 ? 0 : 1], { w, d: 0.95 });
    else if (k === 'gain') node = flatText(f, `gain-${a}-${w}`, `${n < 0 ? '−' : '+'}${Math.abs(n)} this round`, { w: 2.8 * w, d: 0.6, size: 0.32 * w, colour: '#fff7c8' });
    else node = slab(f, `picnic-${n || 'back'}-${w}-${six}`, { w, d: w * 1.4, h: 0.04, body: '#f6efdf', res: 200 / w, gloss: 0.35, draw: n ? (ctx, cw, ch) => drawCard(ctx, n, cw, ch, six) : (ctx, cw, ch) => backPattern(ctx, cw, ch, '#a03a34', 'rgba(255,245,225,0.45)') });
    node.parent = root; node.position.y = +lift;
    return root;
}

export default {
    build, piece, seats: true,
    variant(s, i) {
        const six = s.players === 6 ? 'six' : '';
        if (i === MENU) return `menu|${s.counts[i] ?? 0}|1|0|${six}`;
        const w = where(i), n = s.counts[i] ?? 0, near = across(w.seat, s) === 0, t = tight(s);
        if (w.kind === 'offer') return 'none'; // Responsive buttons in GameBoard.
        if (w.kind === 'points') return `points|${n - ZERO}|${near ? 2 : 1.9 * t}|0`;
        if (w.kind === 'gain') return `gain|${n - ZERO}|${near ? 1 : t}|0`;
        // The pies on the blanket count with those of the rounds before.
        if (w.kind === 'pies') { const row = w.seat === 6 ? 380 : w.seat === 5 ? N + 12 : (w.seat + 3) * N; let pies = n; for (let k = 0; k < (w.seat === 5 ? 12 : 16); k++) { const c = s.counts[row + k], as = c > COPY ? c - COPY : c; if (as === 11 || as === 19 || as > 23 && as < 30) pies++; } const menu = s.counts[MENU] ?? 0; return `${menu >> 24 & 1 ? 'fruit' : menu >> 19 & 1 ? 'lollies' : 'pies'}|${pies}|${near ? 2 : 1.9 * t}|0`; }
        if (!near && w.kind !== 'table') return `card|0|${0.75 * t}|${(0.012 * (w.k + (w.kind === 'pick' ? 1 : 0))).toFixed(3)}`;
        return `card|${n}|${near ? { hand: 1.8, pick: 1.2, table: 1.18 }[w.kind] : 0.76 * t}|0|${six}`;
    },
    sync(r, s, next) {
        const moved = swapPieces(r, next).filter(([i, was, now]) => ['pick', 'table'].includes(where(i).kind) && !(was && now));
        flyIn(r, moved, v => v.split('|')[1], { drop: 0.6, height: 0.6 });
        return true;
    },
    mark(r, i) { if (where(i)?.kind === 'offer') return; r.ring(i, r.colours.valid, where(i).kind === 'table' ? 1.3 : 1.9, 0.06); },
};
