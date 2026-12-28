import { startBoard, slab, text, swapPieces, roundRect, speckle } from './kit.js';
import { ease } from '../tween.js';

// Word tags pegged out on the orchard grass, five by five, with a wooden sign above for the clue. A guide's
// view has a coloured edge and a small fruit on each tag; a picked tag turns over to a card of its own colour.
const N = 12, NUMBER = 85, TURNS = 88;
const W = 11, D = 9.3, GAP_X = 2.12, GAP_Z = 1.52, TILE_W = 1.98, TILE_D = 1.38, SIGN_Z = 3.88;
const font = 'system-ui, sans-serif';
const TAG = '#fff8e3', KINDS = [
    null,
    { edge: '#c62828', card: '#d8453c', ink: '#ffffff' }, // apple
    { edge: '#5f8f14', card: '#a9cf4a', ink: '#1d2a08' }, // pear
    { edge: '#8a6a3c', card: '#c9ab74', ink: '#2a1c0a' }, // leaf
    { edge: '#1f6fb5', card: '#1d4f80', ink: '#ffffff' }, // frost
];

/** The picture of a kind, centred on x, y and about 2 × s high, so that colour is never the only sign. */
function draw(ctx, kind, x, y, s, plain = false) {
    ctx.save(); ctx.translate(x, y); ctx.scale(s, s);
    ctx.lineCap = 'round'; ctx.lineJoin = 'round';
    const stem = (dx, dy) => { ctx.strokeStyle = '#4b2e15'; ctx.lineWidth = 0.14; ctx.beginPath(); ctx.moveTo(0, dy); ctx.quadraticCurveTo(0, dy - 0.25, dx, dy - 0.45); ctx.stroke(); };
    const blade = (x0, y0) => { ctx.fillStyle = '#2f7d32'; ctx.beginPath(); ctx.moveTo(x0, y0); ctx.quadraticCurveTo(x0 + 0.2, y0 - 0.4, x0 + 0.62, y0 - 0.3); ctx.quadraticCurveTo(x0 + 0.45, y0 + 0.08, x0, y0); ctx.fill(); };
    const outline = () => { ctx.strokeStyle = plain ? 'rgba(0,0,0,0.25)' : '#ffffff'; ctx.lineWidth = 0.09; ctx.stroke(); };
    if (kind === 1) {
        ctx.fillStyle = '#c62828'; ctx.beginPath(); ctx.moveTo(0, -0.42);
        ctx.bezierCurveTo(0.45, -0.75, 1, -0.4, 0.86, 0.2); ctx.bezierCurveTo(0.75, 0.75, 0.35, 1.02, 0, 0.84);
        ctx.bezierCurveTo(-0.35, 1.02, -0.75, 0.75, -0.86, 0.2); ctx.bezierCurveTo(-1, -0.4, -0.45, -0.75, 0, -0.42);
        ctx.fill(); outline(); stem(0.14, -0.4); blade(0.12, -0.62);
        ctx.fillStyle = 'rgba(255,255,255,0.45)'; ctx.beginPath(); ctx.ellipse(-0.42, -0.08, 0.12, 0.26, 0.4, 0, 7); ctx.fill();
    } else if (kind === 2) {
        ctx.fillStyle = '#8fb92c'; ctx.beginPath(); ctx.moveTo(0, -0.72);
        ctx.bezierCurveTo(0.42, -0.72, 0.32, -0.2, 0.52, 0.08); ctx.bezierCurveTo(0.95, 0.6, 0.5, 1, 0, 0.98);
        ctx.bezierCurveTo(-0.5, 1, -0.95, 0.6, -0.52, 0.08); ctx.bezierCurveTo(-0.32, -0.2, -0.42, -0.72, 0, -0.72);
        ctx.fill(); outline(); stem(0.12, -0.68); blade(0.08, -0.84);
        ctx.fillStyle = 'rgba(255,255,255,0.5)'; ctx.beginPath(); ctx.ellipse(-0.36, 0.42, 0.1, 0.22, 0.4, 0, 7); ctx.fill();
    } else if (kind === 3) {
        ctx.rotate(0.6); ctx.fillStyle = '#8a6a3c'; ctx.beginPath(); ctx.moveTo(0, -0.95);
        ctx.bezierCurveTo(0.8, -0.45, 0.65, 0.45, 0, 0.75); ctx.bezierCurveTo(-0.65, 0.45, -0.8, -0.45, 0, -0.95);
        ctx.fill(); outline();
        ctx.strokeStyle = '#f3e4c4'; ctx.lineWidth = 0.07; ctx.beginPath(); ctx.moveTo(0, -0.7); ctx.lineTo(0, 1);
        for (const k of [-0.3, 0.05, 0.4]) { ctx.moveTo(0, k); ctx.lineTo(0.3, k - 0.24); ctx.moveTo(0, k); ctx.lineTo(-0.3, k - 0.24); }
        ctx.stroke();
    } else if (kind === 4) {
        ctx.strokeStyle = plain ? '#1f6fb5' : '#e6f4ff'; ctx.lineWidth = 0.15;
        for (let k = 0; k < 6; k++) {
            ctx.rotate(Math.PI / 3); ctx.beginPath(); ctx.moveTo(0, 0); ctx.lineTo(0, -0.95);
            ctx.moveTo(0, -0.58); ctx.lineTo(0.24, -0.82); ctx.moveTo(0, -0.58); ctx.lineTo(-0.24, -0.82); ctx.stroke();
        }
    }
    ctx.restore();
}

/** Writes a word as large as fits. */
function fit(ctx, s, x, y, maxW, size, colour, opts = {}) {
    ctx.font = `700 ${size}px ${font}`;
    text(ctx, s, x, y, Math.min(size, size * maxW / Math.max(1, ctx.measureText(s).width)), colour, { font, ...opts });
}

function tag(ctx, w, h, word, kind, picked, leaves) {
    const k = KINDS[kind];
    ctx.fillStyle = picked ? k.card : TAG; ctx.fillRect(0, 0, w, h);
    if (picked) {
        draw(ctx, kind, w / 2, h * 0.38, h * 0.27);
        fit(ctx, word, w / 2, h * 0.84, w * 0.9, h * 0.21, k.ink);
        return;
    }
    if (k) {
        ctx.strokeStyle = k.edge; ctx.lineWidth = h * 0.12; ctx.strokeRect(h * 0.06, h * 0.06, w - h * 0.12, h - h * 0.12);
        fit(ctx, word, w / 2, h * 0.4, w * 0.82, h * 0.3, '#21190e');
        draw(ctx, kind, w / 2, h * 0.73, h * 0.13, true);
    } else {
        ctx.strokeStyle = 'rgba(120,90,40,0.45)'; ctx.lineWidth = h * 0.018;
        roundRect(ctx, h * 0.07, h * 0.07, w - h * 0.14, h - h * 0.14, h * 0.1); ctx.stroke();
        fit(ctx, word, w / 2, h * 0.52, w * 0.84, h * 0.33, '#21190e');
    }
    if (leaves) {
        draw(ctx, 3, w * 0.2, h * 0.74, h * 0.12, true);
        fit(ctx, leaves === 3 ? '1+2' : String(leaves), w * 0.74, h * 0.74, w * 0.26, h * 0.25, '#543112');
    }
}

/** The sign: apples left, the clue in play, pears left. All of it is public. */
function sign(r, s) {
    const found = k => s.counts.filter((n, i) => i < 60 && s.pieces[i] === 'Queen' && Math.floor(n / 1000) === k).length;
    const n = s.counts[NUMBER], clue = s.orchardWords?.[NUMBER];
    const team = s.counts[TURNS] ? 2 - s.counts[TURNS] % 2 : 0;
    const middle = clue ? `${clue}  ${n === 10 ? '∞' : n}` : s.orchardWords ? 'Orchard Echo' : '';
    const together = s.players === 2 && s.variant > 0;
    const role = s.counts[136] === 2 ? 'Last picks' : clue ? 'Pick' : 'Give a clue';
    const turn = together ? (s.counts[143] === 2 ? 'Game over' : `Player ${s.currentPlayer} · ${role}`) : '';
    const left = together ? 8 + s.variant - s.counts[TURNS] : 0;
    const apples = 9 - found(1), pears = 8 - found(2), key = [middle, team, apples, pears, turn, left, s.orchardWords ? 1 : 0].join('|');
    if (r.orchardSign && !r.orchardSign.isDisposed() && r.orchardSign.parent === r.board.root && r.orchardSign.metadata.key === key) return;
    r.orchardSign?.dispose(false, false);
    const m = r.B.MeshBuilder.CreateGround('orchard-sign', { width: W - 0.5, height: 1.16 }, r.scene);
    m.position.set(0, 0.012, SIGN_Z); m.isPickable = false; m.parent = r.board.root; m.metadata = { key };
    m.material = r.mats.canvas(`orchard-sign-${key}`, 1260, 139, (ctx, w, h) => {
        ctx.fillStyle = '#7a5230'; ctx.fillRect(0, 0, w, h);
        ctx.strokeStyle = 'rgba(40,22,8,0.35)'; ctx.lineWidth = 2;
        for (let y = 12; y < h; y += 17) { ctx.beginPath(); ctx.moveTo(0, y); ctx.bezierCurveTo(w * 0.3, y + 6, w * 0.6, y - 6, w, y + 3); ctx.stroke(); }
        if (!s.orchardWords) return;
        if (together) {
            fit(ctx, `${left} turns left`, w * .22, h * .27, w * .4, h * .37, TAG);
            fit(ctx, `${15 - found(1)} of 15 left`, w * .22, h * .74, w * .4, h * .37, TAG);
            ctx.fillStyle = TAG;
            roundRect(ctx, w * .45, h * .06, w * .54, h * .88, 12); ctx.fill();
            fit(ctx, turn, w * .72, clue ? h * .28 : h * .5, w * .51, h * .36, '#543112');
            if (clue) fit(ctx, middle, w * .72, h * .72, w * .51, h * .4, '#21190e');
            return;
        }
        draw(ctx, 1, h * 0.55, h * 0.52, h * 0.32); text(ctx, `${apples}`, h * 1.25, h * 0.54, h * 0.56, '#fff', { font });
        draw(ctx, 2, w - h * 0.55, h * 0.52, h * 0.32); text(ctx, `${pears}`, w - h * 1.25, h * 0.54, h * 0.56, '#fff', { font });
        const x0 = h * 1.85, pw = w - h * 3.7;
        ctx.fillStyle = clue ? TAG : 'rgba(255,248,227,0.14)'; roundRect(ctx, x0, h * 0.12, pw, h * 0.76, h * 0.14); ctx.fill();
        if (clue) { ctx.strokeStyle = KINDS[team].edge; ctx.lineWidth = h * 0.06; ctx.stroke(); draw(ctx, team, x0 + h * 0.5, h * 0.5, h * 0.22); }
        fit(ctx, middle, w / 2, h * 0.53, pw - h * 1.8, h * 0.5, clue ? '#21190e' : '#fff3d6');
    }, { gloss: 0.1 });
    r.orchardSign = m;
}

export default {
    build(B, scene, mats) {
        const board = startBoard(B, scene, mats, {
            name: 'orchard', w: W, d: D, res: 80, beta: 0.3,
            draw(ctx, px, k) {
                const w = ctx.canvas.width, h = ctx.canvas.height;
                speckle(ctx, w, h, '#4d7038', 'rgba(20,45,12,0.22)', 'rgba(190,220,120,0.14)', 9000);
                for (let j = 0; j < 90; j++) { // fallen blossom
                    const x = (j * 7919) % w, y = (j * 5347) % h;
                    ctx.fillStyle = j % 3 ? 'rgba(255,255,255,0.75)' : 'rgba(255,190,205,0.8)';
                    for (let p = 0; p < 5; p++) { ctx.beginPath(); ctx.arc(x + Math.cos(p * 1.257) * k * 0.035, y + Math.sin(p * 1.257) * k * 0.035, k * 0.026, 0, 7); ctx.fill(); }
                }
            }
        });
        for (let r = 0; r < 5; r++)
            for (let c = 0; c < 5; c++)
                board.spot(r * N + c, (c - 2) * GAP_X, (2 - r) * GAP_Z - 0.62, TILE_W, TILE_D);
        return board;
    },
    variant(s, i) {
        const word = s.orchardWords?.[i];
        return i < 60 && word ? [word, Math.floor(s.counts[i] / 1000) % 10, Math.floor(s.counts[i] / 10000), s.pieces[i] === 'Queen' ? 1 : 0].join('|') : 'none';
    },
    piece(f, kind, owner, variant) {
        const root = f.root('orchard');
        if (variant === 'none') return root;
        const [word, colour, leaves, picked] = variant.split('|');
        slab(f, 'orchard-' + variant, {
            w: TILE_W, d: TILE_D, h: 0.09, body: +picked ? KINDS[colour].card : TAG, gloss: 0.12,
            draw: (ctx, w, h) => tag(ctx, w, h, word, +colour, +picked, +leaves)
        }).parent = root;
        return root;
    },
    sync(r, s, next) {
        for (const [, was, now] of swapPieces(r, next)) {
            if (!now || !was || !now.variant.endsWith('|1') || was.variant.endsWith('|1') || !r.gfx.animations) continue;
            const node = now.node; // a tag just picked turns over
            r.tweens.add({
                owner: 'piece', duration: 420, easing: ease.outCubic,
                update: t => { if (node.isDisposed()) return; node.rotation.x = Math.PI * (1 - t); node.position.y = r.cellPos(0).y + Math.sin(Math.PI * t) * 0.8; },
                done: () => { if (!node.isDisposed()) { node.rotation.x = 0; node.position.y = r.cellPos(0).y; } r.sfx('land'); }
            });
        }
        sign(r, s);
        return true;
    },
    mark(r, i) {
        // A bright edge showing from under the tag, so that the word stays clear.
        const m = r.B.MeshBuilder.CreateBox('orchard-mark', { width: TILE_W + 0.11, height: 0.03, depth: TILE_D + 0.11 }, r.scene);
        m.position.copyFrom(r.cellPos(i)); m.position.y = 0.014;
        r.addMarker(m, r.colours.valid, 0.8, false);
    }
};
