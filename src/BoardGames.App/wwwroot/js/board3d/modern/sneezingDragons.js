// Sneezing Dragons: the viewer's hand in front, the pack in the middle, the others across the table. The cells must match SneezingDragonsRules.
import { startBoard, speckle, slab, plate, flatText, swapPieces, flyIn, backPattern, roundRect, text, wrap } from './kit.js';

const N = 30, PACK = 5 * N, TOP = PACK + 1, OWED = PACK + 2, FACE_UP = PACK + 3, KNOWN = 6 * N, PLATES = 7 * N, KINDS = 8 * N, PICKED = 100, OUT = 200, ROW = 13, W = 20.4, D = 15.6;
const NAMES = ['', 'Dragon', 'Hanky', 'Nuh-uh', 'Shove', 'Tiptoe', 'Pretty Please', 'Stir', 'Peek', 'Burnt Toast', 'Goat in a Hat', 'Soggy Knight', 'Lost Wizard', 'Tax Collector',
    'Dragon with Flu', 'Dragon with Flu', "Somebody's Cousin", 'You There!', 'Tidy Up', 'From Below', 'About Turn'];
const DOES = ['', 'Draw it with no hanky and you are out', 'Catches one sneeze', 'Stops any card just played', 'No draw: the next player takes two turns', 'End a turn without drawing', 'Someone gives you a card',
    'Shuffle the pack', 'See the top three cards',,,,,, 'Goes back in the pack, face up', 'No hanky helps: you are out', 'Passes for any card that does nothing alone',
    'No draw: the player you choose takes two turns', 'Put the top three cards in order', 'Draw from the bottom of the pack', 'No draw: turns go the other way round'];
const ART = ['', '🐉', '🤧', '🙅', '💨', '👣', '🥺', '🌀', '🔦', '🍞', '🐐', '🤺', '🧙', '🧾', '🤒', '🤒', '🥸', '👉', '🧹', '👇', '🔄'];
const COLOURS = ['', '#b3261e', '#3f8f5f', '#8a3a7f', '#d07a1f', '#2f7f95', '#c24d7a', '#6a55b0', '#b08a18', '#8a5a34', '#6f7d3a', '#5b7288', '#44548f', '#75695d', '#5f8f1f', '#5f8f1f', '#7b6a8c', '#b85a1c', '#2c8a78', '#6b4a2c', '#3a6fb0'];

function where(i) {
    const row = Math.floor(i / N), c = i % N;
    if (row < 5) return { kind: 'hand', seat: row + 1, k: c };
    if (i === PACK) return { kind: 'pack' };
    if (i === TOP) return { kind: 'top' };
    if (i === OWED) return { kind: 'owed' };
    if (row === 6 && c < 25) return { kind: 'known', seat: Math.floor(c / 5) + 1, k: c % 5 };
    if (row === 7 && c < 5) return { kind: 'plate', seat: c + 1 };
    return row === 8 && c < 20 && c !== 14 ? { kind: 'kind', k: c > 14 ? c - 1 : c } : null;
}

const bigger = s => (s.variant ?? 0) >= 2; // the bigger pack has nineteen kinds to name, not thirteen
const across = (seat, s) => { const n = s.players ?? 2; return (seat - (s.viewer ?? 1) + n) % n; }; // 0 is the viewer, then the others from left to right
const middle = (r, s) => (r - (s.players ?? 2) / 2) * 5;

function place(i, s) {
    const w = where(i), r = w.seat ? across(w.seat, s) : 0;
    if (w.kind === 'pack') return [-1.4, -1.9];
    if (w.kind === 'top') return [0.6, -1.9];
    if (w.kind === 'owed') return [3.1, -1.9];
    if (w.kind === 'kind') return bigger(s) ? [(w.k - 9) * 1.04, 1.2] : [(w.k - 6) * 1.5, 1.2];
    if (w.kind === 'known') return r === 0 ? [-8.9 + w.k * 1.15, -1.75] : [middle(r, s), 6.9];
    if (w.kind === 'plate') return r === 0 ? [7.6, -1.9] : [middle(r, s), 3.75];
    if (r) return [middle(r, s) - 1.55 + w.k * 0.22 - (w.k >= 15 ? 3.3 : 0), w.k >= 15 ? 5.35 : 5.75];
    return w.k < ROW ? [(w.k - 6) * 1.5, -6.45] : [(w.k - ROW - 8) * 1.17, -4.3];
}

function build(B, scene, mats, s) {
    const n = s.players ?? 2, big = bigger(s), wide = { hand: 1.44, pack: 1.5, top: 1.5, owed: 1.9, kind: big ? 0.98 : 1.42, known: 1.05, plate: 2.6 };
    const board = startBoard(B, scene, mats, {
        name: `sneezing-dragons-${n}`, w: W, d: D, res: 64, wood: ['#6b4426', '#3b2413', 53], beta: 0.4,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, D * res, '#1f4a48', 'rgba(0,0,0,0.16)', 'rgba(190,255,230,0.05)', 18000);
            ctx.strokeStyle = 'rgba(240,190,90,0.5)'; ctx.lineWidth = 4;
            roundRect(ctx, 14, 14, W * res - 28, D * res - 28, 26); ctx.stroke();
            const [x, y] = px(-9.95, 2.45); ctx.fillStyle = 'rgba(0,0,0,0.22)'; roundRect(ctx, x, y, 19.9 * res, 2.5 * res, 18); ctx.fill();
            text(ctx, 'What you know of the top of the pack', ...px(-6.6, -0.62), 0.26 * res, 'rgba(255,240,205,0.75)', { weight: 600 });
        },
    });
    for (let i = 0; i < 9 * N; i++) {
        const w = where(i);
        if (!w || (w.seat ?? 1) > n || w.kind === 'kind' && w.k >= 13 && !big) continue;
        const far = w.seat && across(w.seat, s) > 0, size = far && w.kind !== 'plate' ? 0.4 : w.kind === 'hand' && w.k >= ROW ? 1.12 : wide[w.kind];
        board.spot(i, ...place(i, s), size, w.kind === 'plate' ? 1 : size * 1.4);
    }
    return board;
}

function drawCard(ctx, c, w, h) {
    const u = w / 100;
    ctx.fillStyle = '#fbf3df'; ctx.fillRect(0, 0, w, h);
    ctx.fillStyle = COLOURS[c]; roundRect(ctx, 5 * u, 5 * u, w - 10 * u, h - 10 * u, 8 * u); ctx.fill();
    ctx.fillStyle = 'rgba(255,248,226,0.93)'; ctx.beginPath(); ctx.ellipse(50 * u, 56 * u, 38 * u, 33 * u, 0, 0, 7); ctx.fill();
    ctx.fillStyle = '#000'; ctx.font = `${46 * u}px sans-serif`; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
    ctx.fillText(ART[c], 50 * u, 58 * u);
    text(ctx, NAMES[c], 50 * u, 15 * u, (NAMES[c].length > 15 ? 10 : NAMES[c].length > 11 ? 12.5 : 16) * u, '#fff');
    wrap(ctx, DOES[c] ?? 'Play two or three alike to steal', 50 * u, 98 * u, 88 * u, 11 * u, '#fff', { weight: 600 });
}

function piece(f, kind, owner, variant) {
    const [k, a, b, lift, word] = variant.split('|'), n = +a, w = +b, root = f.root('dragon-card');
    let node;
    if (k === 'none') return root;
    if (k === 'plate') node = plate(f, owner, n === OUT ? 'Out' : a, n === OUT ? 'sneezed on' : n === 1 ? 'card' : 'cards', { w: w, d: 1 });
    else if (k === 'owed') node = flatText(f, `owed-${n}`, `${n} turns to take`, { w: 3, d: 0.6, size: 0.34, colour: '#ffd98a' });
    else {
        if (lift === 'up') { // the dragon with flu lies face up on top
            const top = slab(f, 'dragon-15-1.5', { w, d: w * 1.4, h: 0.04, body: '#f4e8c8', res: 200 / w, gloss: 0.35, draw: (ctx, cw, ch) => drawCard(ctx, 15, cw, ch) });
            top.parent = root; top.position.y = 0.06 + n * 0.018;
        }
        const back = n === 0 || k === 'pack';
        node = slab(f, `dragon-${back ? 'back' : n}-${w}${k === 'pack' ? `-${n}` : ''}`, {
            w, d: w * 1.4, h: k === 'pack' ? 0.05 + n * 0.018 : 0.04, body: '#f4e8c8', res: 200 / w, gloss: 0.35,
            draw: back ? (ctx, cw, ch) => {
                backPattern(ctx, cw, ch, '#8f2b22', 'rgba(255,205,110,0.4)');
                if (k === 'pack') { ctx.fillStyle = 'rgba(50,10,5,0.75)'; ctx.beginPath(); ctx.arc(cw / 2, ch / 2, cw * 0.28, 0, 7); ctx.fill(); text(ctx, a, cw / 2, ch / 2, cw * 0.32, '#ffe9b0'); }
            } : (ctx, cw, ch) => drawCard(ctx, n, cw, ch),
        });
    }
    node.parent = root; node.position.y = +lift || 0;
    if (word === 'picked') node.position.z = 0.35;
    return root;
}

export default {
    build, piece, seats: true,
    variant(s, i) {
        const w = where(i), n = s.counts[i] ?? 0;
        if (w.kind === 'pack') return `pack|${n}|1.5|${s.counts[FACE_UP] ? 'up' : 0}`;
        if (w.kind === 'top') return `card|${n}|1.5|0`;
        if (w.kind === 'owed') return n > 1 ? `owed|${n}|0|0` : 'none|0|0|0';
        if (w.kind === 'kind') return `card|${n}|${bigger(s) ? 0.98 : 1.4}|0`;
        const near = across(w.seat, s) === 0;
        if (w.kind === 'plate') return `plate|${n}|${near ? 2.6 : 2.2}|0`;
        if (w.kind === 'known') return near && n ? `card|${n}|1.05|0` : 'none|0|0|0';
        return near ? `card|${n % PICKED}|${w.k < ROW ? 1.42 : 1.1}|${n > PICKED ? 0.3 : 0}|${n > PICKED ? 'picked' : ''}` : `card|0|0.95|${(0.012 * w.k).toFixed(3)}`;
    },
    sync(r, s, next) {
        const moved = swapPieces(r, next).filter(([i, was, now]) => ['hand', 'top'].includes(where(i).kind) && !(was && now && where(i).kind === 'hand'));
        flyIn(r, moved, v => v.split('|')[1], { drop: 0.6, height: 0.6 });
        return true;
    },
    mark(r, i) { const w = where(i); r.ring(i, r.colours.valid, w.kind === 'plate' ? 2 : w.kind === 'hand' ? 1.1 : 1.6, w.kind === 'pack' ? 1.1 : 0.06); },
};
