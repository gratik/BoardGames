// Market Town: the market in the middle, the viewer's hand in front, the others along the top. The cells must match MarketTownRules.
import { startBoard, speckle, slab, plate, swapPieces, flyIn, backPattern, roundRect, text, wrap } from './kit.js';

const N = 40, PLAYED = 4 * N + 10, KINDS = 9 * N + 10, W = 22.4, D = 17, CARD = 2.14;
const NAMES = ['', 'Penny', 'Florin', 'Crown', 'Cottage', 'Manor', 'Castle', 'Rumour', 'Bonfire', "Pedlar's Cart", 'Watchdog', 'Inn', 'Stall', 'Workshop', 'Goldsmith', 'Schoolhouse', 'Bailiff', 'Carpenter', 'Market Hall', 'Academy', 'Fair', 'Town Council', 'Gossip', 'Mint',
    'Back Street', 'Procession', 'Village Green', 'Landlady', 'Storehouse', 'Pickpocket'];
const COST = [0, 0, 3, 6, 2, 5, 8, 0, 2, 2, 2, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 5, 5, 3, 4, 3, 4, 3, 4];
const DOES = ['', '1 coin', '2 coins', '3 coins', '1 point', '3 points', '6 points', '−1 point', 'Get rid of up to four cards', '+1 action. Swap cards for new ones', 'Draw 2. In hand, stops red cards', 'Draw 1, +2 actions', '+1 buy, 2 coins', 'Take a card up to 4',
    'Give up a penny for 3 coins', 'Draw 3', '2 coins. Others keep three cards', 'Turn a card into one up to 2 dearer', 'Draw 1, +1 action, +1 buy, 1 coin', 'Draw 2, +1 action', '+2 actions, +1 buy, 2 coins', 'Draw 4, +1 buy. Others draw 1', 'Draw 2. Others get a Rumour', 'Penny to florin, or florin to crown',
    '+2 actions. No action in hand: draw 2', '2 coins. As 3rd action: +1 card, +1 action', 'Draw 1, +1 action. Worth 1 point', '+1 buy. Cottage for 4 coins, or take one', 'Draw 3, +1 action, then discard 3', '2 coins. Others discard a penny'];
const ART = ['', '🪙', '💰', '👑', '🛖', '🏡', '🏰', '💬', '🔥', '🛒', '🐕', '🍺', '⛺', '🔨', '💍', '🏫', '📜', '🪚', '🏛️', '🎓', '🎪', '⚖️', '🗣️', '🏭', '🏘️', '🎺', '🌳', '👵', '📦', '🧤'];
const hue = k => k <= 3 ? '#b98a1e' : k <= 6 || k === 26 ? '#3f7d43' : k === 7 ? '#6b3f86' : k === 10 ? '#3a6ea0' : k === 16 || k === 22 || k === 29 ? '#a03f34' : '#6d6455';

function where(i) {
    const row = Math.floor(i / N), c = i % N;
    if (row < 4) return { kind: 'hand', seat: row + 1, k: c };
    if (row === 4 && c > 10 && c < N) return { kind: 'played', k: c - 10 };
    if (row < 8) return c < 6 && c !== 4 ? { kind: ['pack', 'used', 'top', 'points', '', 'size'][c], seat: row - 3 } : null;
    return row === 8 && c < 17 ? { kind: 'pile', k: c } : null;
}

const across = (seat, s) => { const n = s.players ?? 2; return (seat - (s.viewer ?? 1) + n) % n; }; // 0 is the viewer, then the others from left to right
/** The kinds on sale lie in two rows: coins and houses first, then the actions by price. */
const spotOf = j => [(j % 9 - 4) * 2.34, j < 9 ? 4.35 : 1.45];

function place(i, s) {
    const w = where(i);
    if (w.kind === 'pile') return spotOf(w.k);
    if (w.kind === 'played') return [-9.6, -1.45];
    const r = across(w.seat, s), k = w.k ?? 0;
    if (r === 0) return w.kind === 'hand' ? (k < 9 ? [(k - 4) * 2.34, -4.65] : [(k - 9 - 15) * 0.69, -7.35]) : { pack: [6.9, -1.45], used: [8.5, -1.45], top: [8.5, -1.45], points: [10.15, -1.1], size: [10.15, -2] }[w.kind];
    const x = (r - (s.players ?? 2) / 2) * 7.3;
    return w.kind === 'hand' ? [x - 0.55 + k * 0.1, 7.3] : { points: [x - 2.6, 7.3], pack: [x + 1.55, 7.3], used: [x + 2.7, 7.3], top: [x + 2.7, 7.3], size: [x - 1.2, 7.3] }[w.kind];
}

function build(B, scene, mats, s) {
    const n = s.players ?? 2;
    const board = startBoard(B, scene, mats, {
        name: `market-town-${n}`, w: W, d: D, res: 60, wood: ['#7a5a35', '#4a3219', 71], beta: 0.36,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, D * res, '#a98d62', 'rgba(60,35,10,0.2)', 'rgba(255,240,200,0.12)', 24000);
            const box = (x, z, w, d, fill) => { const [a, b] = px(x - w / 2, z + d / 2); ctx.fillStyle = fill; roundRect(ctx, a, b, w * res, d * res, 14); ctx.fill(); };
            for (let r = 1; r < n; r++) box((r - n / 2) * 7.3, 7.25, 7, 1.75, 'rgba(60,35,10,0.28)');
            box(0, 2.9, 21.5, 6.1, 'rgba(70,95,50,0.5)');
            box(-2.6, -1.45, 16.4, 2.1, 'rgba(60,35,10,0.22)');
            text(ctx, 'in play', ...px(-9.9, -0.62), 0.27 * res, 'rgba(255,245,215,0.85)', { weight: 600 });
        },
    });
    const sizes = { hand: [CARD, 2.7], pile: [CARD, 2.7], played: [0.1, 0.1], pack: [1.25, 1.6], used: [1.25, 1.6], top: [1.25, 1.6], points: [1.5, 0.8], size: [1.5, 0.8] };
    for (let i = 0; i < 9 * N; i++) {
        const w = where(i);
        if (!w || (w.seat ?? 1) > n) continue;
        const far = w.seat && across(w.seat, s) > 0, small = w.kind === 'hand' && (far || w.k >= 9);
        board.spot(i, ...place(i, s), ...(small ? [0.6, 0.85] : sizes[w.kind]));
    }
    return board;
}

function drawCard(ctx, k, w, h, left) {
    const u = w / 100, base = hue(k);
    ctx.fillStyle = '#fbf3df'; ctx.fillRect(0, 0, w, h);
    ctx.fillStyle = base; roundRect(ctx, 4 * u, 4 * u, w - 8 * u, h - 8 * u, 7 * u); ctx.fill();
    ctx.fillStyle = '#fff8e6'; roundRect(ctx, 9 * u, 24 * u, 82 * u, h - 34 * u, 6 * u); ctx.fill();
    text(ctx, NAMES[k], 50 * u, 14.5 * u, (NAMES[k].length > 11 ? 11.5 : 14) * u, '#fff');
    ctx.fillStyle = '#000'; ctx.font = `${36 * u}px sans-serif`; ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText(ART[k], 50 * u, 46 * u);
    wrap(ctx, DOES[k], 50 * u, (DOES[k].length > 26 ? 71 : 75) * u, (DOES[k].length > 26 ? 80 : 76) * u, (DOES[k].length < 12 ? 14 : DOES[k].length > 26 ? 9.2 : 10.6) * u, '#2a2016', { weight: 700 });
    const badge = (x, s, fill, ink) => { ctx.fillStyle = fill; ctx.beginPath(); ctx.arc(x, h - 14 * u, 11 * u, 0, 7); ctx.fill(); text(ctx, s, x, h - 13 * u, 14 * u, ink); };
    badge(16 * u, `${COST[k]}`, '#e6bc3f', '#3a2804');
    if (left !== undefined) { badge(84 * u, `${left}`, '#2f2a24', '#fff'); if (!left) { ctx.fillStyle = 'rgba(40,35,30,0.62)'; ctx.fillRect(0, 0, w, h); text(ctx, 'sold out', 50 * u, h / 2, 20 * u, '#fff'); } }
}

function piece(f, kind, owner, variant) {
    const [k, a, b, lift, dx, extra] = variant.split('|'), n = +a, w = +b, root = f.root('town-card');
    let node;
    if (k === 'none') return root;
    if (k === 'points') node = plate(f, owner, n, n === 1 ? 'point' : 'points', { w, d: 0.8 });
    else if (k === 'size') node = plate(f, owner, n, 'in hand', { w, d: 0.8 });
    else if (k === 'back') node = slab(f, `town-back-${n}-${w}`, {
        w, d: w * 1.27, h: 0.04 + n * 0.012, body: '#f2e7cb', res: 150 / w,
        draw: (ctx, cw, ch) => { backPattern(ctx, cw, ch, '#5b4327', 'rgba(255,225,160,0.4)'); if (n) { ctx.fillStyle = 'rgba(30,18,5,0.75)'; ctx.beginPath(); ctx.arc(cw / 2, ch / 2, cw * 0.3, 0, 7); ctx.fill(); text(ctx, a, cw / 2, ch / 2, cw * 0.34, '#ffe9b0'); } },
    });
    else {
        const left = k === 'pile' ? +extra : undefined, times = k === 'played' ? +extra : 1;
        node = slab(f, `town-${n}-${w}-${k === 'pile' ? `p${left}` : times}`, {
            w, d: w * 1.27, h: k === 'pile' ? 0.05 + left * 0.02 : 0.05, body: '#f2e7cb', res: Math.min(150, 260 / w), gloss: 0.3,
            draw: (ctx, cw, ch) => { drawCard(ctx, n, cw, ch, left); if (times > 1) { ctx.fillStyle = '#2f2a24'; roundRect(ctx, cw * 0.52, ch * 0.8, cw * 0.42, ch * 0.17, 6); ctx.fill(); text(ctx, `×${times}`, cw * 0.73, ch * 0.89, cw * 0.17, '#fff'); } },
        });
    }
    node.parent = root; node.position.set(+dx || 0, +lift || 0, 0);
    return root;
}

export default {
    build, piece, seats: true,
    variant(s, i) {
        const w = where(i), n = s.counts[i] ?? 0;
        if (!w) return 'none|0|0|0|0';
        if (w.kind === 'pile') return `pile|${s.counts[KINDS + w.k]}|${CARD}|0|0|${n}`;
        if (w.kind === 'played') { let j = 0; for (let k = 1; k < w.k; k++) if (s.counts[PLAYED + k]) j++; return `played|${w.k}|1.42|0|${(j * 1.55).toFixed(2)}|${n}`; }
        const near = across(w.seat, s) === 0;
        switch (w.kind) {
            case 'hand': return near ? `card|${n}|${w.k < 9 ? CARD : 0.66}|0|0` : `back|0|0.85|${(0.006 * w.k).toFixed(3)}|0`;
            case 'pack': return n ? `back|${n}|${near ? 1.25 : 0.98}|0|0` : 'none|0|0|0|0';
            case 'used': return 'none|0|0|0|0';
            case 'top': return n ? `card|${n}|${near ? 1.25 : 0.98}|0|0` : 'none|0|0|0|0';
            default: return `${w.kind}|${n}|1.35|0|0`;
        }
    },
    sync(r, s, next) {
        const moved = swapPieces(r, next).filter(([i, was, now]) => ['hand', 'played', 'top'].includes(where(i)?.kind) && now && was?.variant.split('|')[1] !== now.variant.split('|')[1]);
        flyIn(r, moved, v => v.split('|')[1], { drop: 0.5, height: 0.6 });
        return true;
    },
    mark(r, i) { const w = where(i); r.ring(i, r.colours.valid, w.kind === 'hand' && w.k >= 9 ? 0.7 : 1.9, 0.07); },
};
