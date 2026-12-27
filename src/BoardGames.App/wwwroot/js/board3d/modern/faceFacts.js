// Face Facts: two frames of 24 faces drawn from what the rules say of them. The cells must match FaceFactsRules.
import { startBoard, speckle, slab, plate, swapPieces, backPattern, roundRect, text } from './kit.js';
import { ease } from '../tween.js';

const N = 24, HIDDEN = 2 * N, ASK = 3 * N, LEFT = 5 * N, ROUNDS = LEFT + 2, FIRST = 4 * N + 7, QS = 19, W = 12.4, D = 11.4;
const NAMES = ['Ada', 'Bram', 'Cleo', 'Dev', 'Elsa', 'Finn', 'Gita', 'Hugo', 'Iris', 'Jonah', 'Kofi', 'Lena', 'Milo', 'Nora', 'Otis', 'Priya', 'Quinn', 'Rosa', 'Sami', 'Tess', 'Umar', 'Vera', 'Wilf', 'Xena', 'Yuki', 'Zack'];
const CARDS = ['Black hair', 'Brown hair', 'Fair hair', 'Red hair', 'White hair', 'Bald', 'Long hair', 'Curly hair', 'Blue eyes', 'Glasses', 'Hat', 'Beard', 'Moustache', 'Earrings', 'Bow tie', 'Rosy cheeks', 'Big nose', 'Freckles', 'Big smile'];
const HAIR = ['#1d1a1c', '#6b4226', '#e3bb5c', '#c4511d', '#e9e6e0'], SKIN = ['#f6d3b3', '#e2ac7d', '#b67a4c', '#7c4c2e'];
const BACKS = ['#7fb2d6', '#e6b45c', '#9cc48a', '#d98f8f', '#b79ad0', '#82c3bd'];

const near = (seat, s) => seat === (s.viewer ?? 1);
const NEAR_W = 1.32, FAR_W = 0.9;
function place(i, s) {
    if (i < HIDDEN) {
        const k = i % N;
        return near(Math.floor(i / N) + 1, s) ? [(k % 8 - 3.5) * 1.42, 0.62 - Math.floor(k / 8) * 1.72] : [(k % 12 - 5.5) * 0.98, 4.85 - Math.floor(k / 12) * 1.2];
    }
    if (i < ASK) return near(i - HIDDEN + 1, s) ? [-5.3, 2.35] : [5.3, 2.35];
    if (i < LEFT) { const k = i - ASK, row = k < 10 ? 0 : 1; return [(k % 10 - (row ? 4 : 4.5)) * 1.2, -4.45 - row * 0.58]; }
    if (i >= ROUNDS) return near(i - ROUNDS + 1, s) ? [-2.1, 2.3] : [2.1, 2.3];
    return near(i - LEFT + 1, s) ? [-3.7, 2.3] : [3.7, 2.3];
}

function build(B, scene, mats, s) {
    const board = startBoard(B, scene, mats, {
        name: 'face-facts', w: W, d: D, res: 80, wood: ['#2f6f8f', '#1d4a62', 9], beta: 0.42,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, D * res, '#2c6f92', 'rgba(0,0,0,0.08)', 'rgba(255,255,255,0.05)', 9000);
            const panel = (x0, z0, w, h, c) => { const [x, y] = px(x0, z0); ctx.fillStyle = c; roundRect(ctx, x, y, w * res, h * res, 22); ctx.fill(); };
            panel(-5.95, 1.62, 11.9, 5.3, 'rgba(10,30,45,0.45)');
            panel(-5.95, 5.55, 11.9, 2.5, 'rgba(10,30,45,0.45)');
        },
    });
    for (let i = 0; i < (s.variant === 2 ? ROUNDS : LEFT) + 2; i++) {
        const c = i % N;
        if (i >= HIDDEN && i < ASK && c > 1 || i >= ASK && i < ASK + N && c >= QS || i >= ASK + N && i < LEFT) continue;
        const [w, d] = i < HIDDEN ? (near(Math.floor(i / N) + 1, s) ? [NEAR_W, 1.62] : [FAR_W, 1.12]) : i < ASK ? [1.1, 1.36] : i < LEFT ? [1.14, 0.52] : [1.5, 0.8];
        board.spot(i, ...place(i, s), w, d);
    }
    return board;
}

const has = (p, q) => (p >> q & 1) === 1;

/** Draws a person into a w × h card, their name underneath. */
function drawFace(ctx, w, h, p) {
    const u = w / 100, skin = SKIN[p >> QS & 3], name = p >> QS + 2 & 31, hair = [0, 1, 2, 3, 4].find(q => has(p, q)), hc = hair === undefined ? null : HAIR[hair];
    ctx.fillStyle = '#fbf6e9'; ctx.fillRect(0, 0, w, h);
    ctx.fillStyle = BACKS[name % BACKS.length]; roundRect(ctx, 5 * u, 5 * u, 90 * u, h - 30 * u, 8 * u); ctx.fill();
    text(ctx, NAMES[name], w / 2, h - 12 * u, 17 * u, '#2a2016', { font: 'system-ui, sans-serif', weight: 800 });
    ctx.save(); roundRect(ctx, 5 * u, 5 * u, 90 * u, h - 30 * u, 8 * u); ctx.clip();
    ctx.translate(50 * u, (h - 30 * u) * 0.52 + 6 * u); ctx.scale(u * 0.98, u * 0.98);
    const disc = (c, x, y, rx, ry = rx) => { ctx.fillStyle = c; ctx.beginPath(); ctx.ellipse(x, y, rx, ry, 0, 0, 7); ctx.fill(); };
    const line = (c, width, f) => { ctx.strokeStyle = c; ctx.lineWidth = width; ctx.lineCap = 'round'; ctx.beginPath(); f(); ctx.stroke(); };
    const long = has(p, 6), curly = has(p, 7), dark = '#2b211c';
    // Behind the head: long hair, or curls.
    if (hc && long) { ctx.fillStyle = hc; roundRect(ctx, -31, -30, 62, 72, 24); ctx.fill(); }
    if (hc && curly) for (let k = 0; k <= 10; k++) { const a = Math.PI * (0.92 + k * 0.116); disc(hc, Math.cos(a) * 28, -4 + Math.sin(a) * 30, 9.5); }
    // Shoulders, neck, ears, head.
    disc(['#3f5f8a', '#8a4a4a', '#4a7a5a', '#6a5a8a', '#a0703a'][name % 5], 0, 62, 42, 26);
    ctx.fillStyle = skin; ctx.fillRect(-8, 24, 16, 16);
    disc(skin, -26, 2, 5, 7); disc(skin, 26, 2, 5, 7); disc(skin, 0, 0, 25, 30);
    if (has(p, 13)) for (const x of [-27, 27]) { disc('#e8b931', x, 12, 4); disc('#fff2b8', x - 1, 11, 1.5); }
    if (hc && !long && !curly) { ctx.fillStyle = hc; ctx.beginPath(); ctx.ellipse(0, -10, 26.5, 23, 0, Math.PI, 0); ctx.quadraticCurveTo(12, -19, 0, -18); ctx.quadraticCurveTo(-14, -19, -26.5, -10); ctx.fill(); }
    if (hc && long) { ctx.fillStyle = hc; ctx.beginPath(); ctx.ellipse(0, -8, 27, 25, 0, Math.PI, 0); ctx.quadraticCurveTo(18, -14, 4, -23); ctx.quadraticCurveTo(-14, -12, -27, -8); ctx.fill(); }
    if (hc && curly) for (const x of [-15, -5, 5, 15]) disc(hc, x, -26 + Math.abs(x) * 0.25, 8.5);
    if (!hc) line('rgba(255,255,255,0.65)', 3, () => ctx.arc(-6, -14, 11, Math.PI * 1.1, Math.PI * 1.5));
    if (has(p, 15)) for (const x of [-15, 15]) disc('rgba(232,72,72,0.5)', x, 10, 6.5, 5);
    if (has(p, 17)) for (const [x, y] of [[-16, 6], [-11, 8], [-18, 11], [-13, 13], [16, 6], [11, 8], [18, 11], [13, 13]]) disc('rgba(110,50,20,0.75)', x, y, 1.5);
    // Beard and moustache take the hair's colour, or grey for a bald head.
    const beard = hc ?? '#8b8580';
    if (has(p, 11)) { ctx.fillStyle = beard; ctx.beginPath(); ctx.moveTo(-24, 6); ctx.quadraticCurveTo(-26, 38, 0, 41); ctx.quadraticCurveTo(26, 38, 24, 6); ctx.quadraticCurveTo(14, 12, 0, 11.5); ctx.quadraticCurveTo(-14, 12, -24, 6); ctx.fill(); }
    // Eyes and brows.
    for (const x of [-9.5, 9.5]) {
        disc('#fff', x, -3, 5.6, 4.6); disc(has(p, 8) ? '#2f86e0' : '#5a3518', x, -3, 3.5); disc('#111', x, -3, 1.6);
        line(hc && hair !== 4 ? mix(hc) : '#7a7068', 2.4, () => { ctx.moveTo(x - 5.5, -10.5); ctx.quadraticCurveTo(x, -13, x + 5.5, -10.5); });
    }
    if (has(p, 9)) { for (const x of [-9.5, 9.5]) line('#1b1b22', 2.6, () => ctx.arc(x, -3, 8, 0, 7)); line('#1b1b22', 2.6, () => { ctx.moveTo(-1.8, -4); ctx.lineTo(1.8, -4); }); }
    const nose = 'rgba(90,40,15,0.45)';
    if (has(p, 16)) { disc(shade(skin), 0, 7, 7.5, 8.5); disc('rgba(255,255,255,0.3)', -2, 4, 2.2); } else line(nose, 2.2, () => { ctx.moveTo(0, 2); ctx.quadraticCurveTo(4, 8, -1, 8.5); });
    // The mouth: a big smile shows teeth.
    if (has(p, 18)) { ctx.fillStyle = '#7a1f22'; ctx.beginPath(); ctx.arc(0, 17, 10.5, 0, Math.PI); ctx.fill(); ctx.fillStyle = '#fff'; ctx.fillRect(-9, 17, 18, 3.6); }
    else line('#8a3530', 2.6, () => { ctx.moveTo(-5.5, 20.5); ctx.quadraticCurveTo(0, 22.5, 5.5, 20.5); });
    if (has(p, 12)) { ctx.fillStyle = has(p, 11) ? mix(beard) : beard; ctx.beginPath(); ctx.moveTo(0, 12.5); ctx.quadraticCurveTo(9, 9.5, 16, 17.5); ctx.quadraticCurveTo(7, 18, 0, 15.5); ctx.quadraticCurveTo(-7, 18, -16, 17.5); ctx.quadraticCurveTo(-9, 9.5, 0, 12.5); ctx.fill(); if (hair === 4 || has(p, 11)) line(dark, 0.8, () => { ctx.moveTo(-15, 17); ctx.quadraticCurveTo(-7, 18, 0, 15.5); ctx.quadraticCurveTo(7, 18, 15, 17); }); }
    if (has(p, 10)) { const c = ['#a3322b', '#2f5c3a', '#3a3f7a'][name % 3]; ctx.fillStyle = c; roundRect(ctx, -21, -46, 42, 27, 8); ctx.fill(); disc(c, 0, -20, 35, 5.5); ctx.fillStyle = 'rgba(255,255,255,0.65)'; ctx.fillRect(-21, -29, 42, 5); }
    if (has(p, 14)) { ctx.fillStyle = '#d02f4a'; ctx.beginPath(); ctx.moveTo(0, 42); ctx.lineTo(-15, 34); ctx.lineTo(-15, 50); ctx.closePath(); ctx.moveTo(0, 42); ctx.lineTo(15, 34); ctx.lineTo(15, 50); ctx.fill(); disc('#8e1a30', 0, 42, 4); }
    ctx.restore();
}
const channels = (hex, f) => '#' + [1, 3, 5].map(k => Math.max(0, Math.min(255, Math.round(f(parseInt(hex.slice(k, k + 2), 16))))).toString(16).padStart(2, '0')).join('');
const mix = hex => channels(hex, v => v < 90 ? v + 45 : v * 0.7), shade = hex => channels(hex, v => v * 0.88);

function piece(f, kind, owner, variant) {
    const [k, a, big] = variant.split('|'), n = +a;
    if (k === 'rounds') return plate(f, owner, n, 'of 3 rounds', { w: 1.4, d: 0.78 });
    if (k === 'left') return plate(f, owner, n, 'still up', { w: 1.4, d: 0.78 });
    if (k === 'ask') return slab(f, `face-ask-${n}${big ? '-first' : ''}`, { w: 1.12, d: 0.5, h: 0.07, body: big ? '#2f9e5b' : '#f3d27a', res: 200, draw: (ctx, w, h) => { ctx.fillStyle = big ? '#a9e8bf' : '#f9dd8f'; ctx.fillRect(0, 0, w, h); text(ctx, CARDS[n], w / 2, h / 2 + 2, h * (CARDS[n].length > 10 ? 0.33 : 0.38), '#3a2a10', { font: 'system-ui, sans-serif', weight: 800 }); } });
    const w = k === 'hidden' ? 1.04 : big === '1' ? NEAR_W - 0.04 : FAR_W - 0.02, d = w * 1.22, root = f.root(`face-${variant}`), lid = f.root('lid');
    lid.parent = root; lid.position.z = -d / 2;
    const face = slab(f, `face-${n}-${k === 'down'}-${big}`, {
        w, d, h: 0.06, body: f.ownerHex(owner), res: k === 'up' && big !== '1' ? 150 : 190, gloss: 0.15,
        draw: n === 0 ? (ctx, cw, ch) => { backPattern(ctx, cw, ch, '#7a2f55'); text(ctx, '?', cw / 2, ch / 2, ch * 0.5, '#ffe9b0'); }
            : k === 'down' ? (ctx, cw, ch) => { backPattern(ctx, cw, ch, '#1d3547', 'rgba(255,255,255,0.08)'); text(ctx, NAMES[n >> QS + 2 & 31], cw / 2, ch / 2, cw * 0.2, 'rgba(255,255,255,0.4)', { font: 'system-ui, sans-serif', weight: 700 }); }
                : (ctx, cw, ch) => drawFace(ctx, cw, ch, n),
    });
    face.parent = lid; face.position.z = d / 2;
    // Those still standing lean up to be seen; the rest lie flat.
    lid.rotation.x = k === 'down' ? 0 : -0.3;
    if (big === 'picked' || variant.endsWith('|picked')) { const ring = f.B.MeshBuilder.CreateBox('face-picked', { width: w + 0.14, height: 0.03, depth: d + 0.14 }, f.scene); ring.position.set(0, -0.01, d / 2); ring.material = f.mats.plastic('#ffd84a', { emissive: 0.6 }); ring.parent = lid; }
    return root;
}

export default {
    build, piece, seats: true,
    variant(s, i, kind) {
        const n = s.counts[i] ?? 0;
        if (i >= ROUNDS) return `rounds|${n}`;
        if (i >= LEFT) return `left|${n}`;
        if (i >= ASK) return `ask|${i - ASK}${s.counts[FIRST] === i - ASK + 1 ? '|first' : ''}`;
        if (i >= HIDDEN) return `hidden|${n}|1`;
        return `${kind === 'Miss' ? 'down' : 'up'}|${n}|${near(Math.floor(i / N) + 1, s) ? 1 : 0}${s.counts[4 * N + 3] === i + 1 ? '|picked' : ''}`;
    },
    sync(r, s, next) {
        let k = 0;
        for (const [i, was, now] of swapPieces(r, next)) {
            if (!now || !was || i >= HIDDEN || was.piece !== 'Pawn' || now.piece !== 'Miss' || !r.gfx.animations) continue;
            // It falls back: the lid swings from leaning to lying, one after another.
            const lid = now.node.getChildren()[0], first = k === 0;
            r.tweens.add({ owner: 'piece', delay: k++ * 45, duration: 260, easing: ease.outBounce, update: t => { if (lid && !lid.isDisposed()) lid.rotation.x = -0.9 * (1 - t); }, done: () => { if (first || k < 6) r.sfx('land'); } });
        }
        return true;
    },
    mark(r, i, s) {
        if (i >= ASK && i < LEFT) {
            const m = r.B.MeshBuilder.CreateBox('ask', { width: 1.19, height: 0.03, depth: 0.57 }, r.scene);
            m.position.copyFrom(r.cellPos(i)); m.position.y = 0.012;
            r.addMarker(m, r.colours.valid, 0.75, false);
        }
    },
};
