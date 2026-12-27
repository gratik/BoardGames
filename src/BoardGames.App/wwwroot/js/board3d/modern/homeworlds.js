// Homeworlds: a dark table of star systems. Stars stand up, ships lie down pointing away from their owner.
// Systems, kinds and cells must match HomeworldsRules (colour × 3 + size; two stars, then 12 + 12 ships a row).
// With three or four empires there are twelve systems in a 4 × 3 table, and West's and East's ships start in row 17.
import { startBoard, text, swapPieces, hop, flatText } from './kit.js';

const N = 28, SYSTEMS = 15, BANK = 15, W = 17.4, D = 8.4, RW = 2.9, RH = 2.65, LEFT = -W / 2 + 0.25;
const HEX = ['#e8402f', '#ffdc3c', '#35b45a', '#2f86ee'], WORDS = ['attack', 'move', 'build', 'trade'];
// Where each system lies, as column and row of a 5 × 3 table: the homeworlds in the middle of the near and far rows.
const SPOTS = [[2, 2], [2, 0], [2, 1], [1, 1], [3, 1], [0, 1], [4, 1], [1, 0], [3, 0], [1, 2], [3, 2], [0, 0], [4, 0], [0, 2], [4, 2]];
const CROWD = [[1, 2], [2, 0], [0, 1], [3, 1], [1, 1], [2, 1], [0, 0], [3, 0], [1, 0], [0, 2], [2, 2], [3, 2]], CW = 3.62, MORE = 17 * N;
const NAMES = ['south', 'north', 'west', 'east'];
const many = s => (s.players ?? 2) > 2, isMore = i => i >= MORE && i < MORE + CROWD.length * 24;
const centre = (s, big) => big ? [LEFT + CW * (CROWD[s][0] + 0.5), RH * (1 - CROWD[s][1])] : [LEFT + RW * (SPOTS[s][0] + 0.5), RH * (1 - SPOTS[s][1])];
const shipKind = i => isMore(i) ? (i - MORE) % 12 : (i % N - 2) % 12, isShip = i => isMore(i) || i < SYSTEMS * N && i % N >= 2;
const inBank = i => i >= BANK * N && i < BANK * N + 12;
const sideOf = i => isMore(i) ? 2 + Math.floor((i - MORE) / 12) % 2 : Math.floor((i % N - 2) / 12);

function place(i, big) {
    if (inBank(i)) { const k = i % N; return [W / 2 - 2.35 + Math.floor(k / 3) * 0.66, 2.3 - (k % 3) * 1.75]; }
    const [x, z] = centre(isMore(i) ? Math.floor((i - MORE) / 24) : Math.floor(i / N), big);
    if (!isShip(i)) return [x + (i % N ? 0.3 : -0.3), z];
    if (big) {
        // A side's colours beside each other, and its sizes one behind the other, small ones in front.
        const k = shipKind(i), across = (Math.floor(k / 3) - 1.5) * 0.4, out = k % 3 * 0.3;
        return [[x + across, z - 0.5 - out], [x + across, z + 0.5 + out], [x - 0.86 - out * 1.1, z + across], [x + 0.86 + out * 1.1, z + across]][sideOf(i)];
    }
    // Six kinds in the row by the star, six in the row behind it.
    const k = shipKind(i), down = sideOf(i) === 0 ? -1 : 1;
    return [x + ((k % 6) - 2.5) * 0.44, z + down * (0.52 + Math.floor(k / 6) * 0.5)];
}

function build(B, scene, mats, state) {
    const big = many(state), systems = big ? CROWD.length : SYSTEMS, homes = big ? state.players : 2, width = big ? CW : RW;
    const board = startBoard(B, scene, mats, {
        name: `homeworlds-${homes}`, w: W, d: D, res: 80, wood: ['#23262e', '#0f1116', 61], thick: 0.35, beta: 0.5, gloss: 0.3,
        draw: (ctx, px, res) => {
            ctx.fillStyle = '#161e3d'; ctx.fillRect(0, 0, W * res, D * res);
            for (const [x, y, r, c] of [[0.2, 0.3, 5, '#2a1f55'], [0.6, 0.7, 6, '#123454'], [0.75, 0.15, 4, '#3b1a40']]) {
                const g = ctx.createRadialGradient(x * W * res, y * D * res, 0, x * W * res, y * D * res, r * res);
                g.addColorStop(0, c); g.addColorStop(1, 'rgba(0,0,0,0)'); ctx.fillStyle = g; ctx.fillRect(0, 0, W * res, D * res);
            }
            for (let k = 0; k < 900; k++) { ctx.fillStyle = `rgba(255,255,255,${0.15 + (k % 7) / 10})`; const q = k % 23 === 0 ? 3 : 1.4; ctx.fillRect((k * 7919) % (W * res), (k * 104729) % (D * res), q, q); }
            for (let s = 0; s < systems; s++) {
                const [x, y] = px(...centre(s, big)), home = s < homes;
                ctx.strokeStyle = home ? 'rgba(255, 214, 120, 0.55)' : 'rgba(150, 180, 255, 0.2)'; ctx.lineWidth = home ? 3 : 2;
                ctx.strokeRect(x - width * res / 2 + 6, y - RH * res / 2 + 6, width * res - 12, RH * res - 12);
                if (big) text(ctx, home ? NAMES[s].toUpperCase() : 'ABCDEFGHIJKLM'[s - 2], x - width * res * 0.36, y - RH * res * 0.4, home ? 15 : 20, home ? 'rgba(255, 214, 120, 0.8)' : 'rgba(170, 195, 255, 0.45)');
                else if (home) text(ctx, s ? 'NORTH' : 'SOUTH', x + RW * res * 0.36, y, 15, 'rgba(255, 214, 120, 0.8)');
                else text(ctx, 'ABCDEFGHIJKLM'[s - 2], x + RW * res * 0.42, y, 20, 'rgba(170, 195, 255, 0.45)');
            }
            const [bx, by] = px(W / 2 - 2.7, D / 2 - 0.2);
            ctx.fillStyle = 'rgba(150, 180, 255, 0.09)'; ctx.fillRect(bx, by, 2.6 * res, (D - 0.4) * res);
            WORDS.forEach((w, c) => { const [x, y] = px(W / 2 - 2.35 + c * 0.66, D / 2 - 0.55); text(ctx, w, x, y, 15, HEX[c]); });
            const [tx, ty] = px(W / 2 - 1.36, -D / 2 + 0.55); text(ctx, 'BANK', tx, ty, 22, 'rgba(200, 215, 255, 0.7)');
        },
    });
    for (let i = 0; big && i < systems * N; i++) if (i % N < 26) board.spot(i, ...place(i, big), isShip(i) ? 0.38 : 0.56, isShip(i) ? 0.38 : 0.56);
    for (let i = MORE; big && i < MORE + systems * 24; i++) if (sideOf(i) < homes) board.spot(i, ...place(i, big), 0.38, 0.38);
    for (let i = big ? BANK * N : 0; i < (BANK + 1) * N; i++) {
        if (i >= BANK * N ? i % N < 12 : i % N < 26) board.spot(i, ...place(i, big), i >= BANK * N ? 0.6 : isShip(i) ? 0.42 : 0.56, i >= BANK * N ? 1.2 : isShip(i) ? 0.48 : 0.56);
    }
    return board;
}

function pyramid(f, parent, kind, scale = 1) {
    const size = kind % 3, w = (0.24 + size * 0.08) * scale, h = w * 1.55;
    const p = f.B.MeshBuilder.CreateCylinder('pyramid', { diameterTop: 0, diameterBottom: w * Math.SQRT2, height: h, tessellation: 4 }, f.scene);
    p.convertToFlatShadedMesh?.();
    p.material = f.mats.plastic(HEX[Math.floor(kind / 3)], { gloss: 0.85 });
    p.parent = parent;
    return { p, w, h };
}

function piece(f, kind, owner, variant) {
    const [k, a, b] = variant.split('|'), n = +b, root = f.root(`home-${variant}`);
    if (k === 'star' || k === 'bank') {
        const { p, h } = pyramid(f, root, +a, k === 'star' ? 1.6 : 1.1);
        p.rotation.y = Math.PI / 4; p.position.y = h / 2;
    } else {
        for (let q = 0; q < Math.min(n, 4); q++) { // lying down, one behind the other
            const { p, w } = pyramid(f, root, +a, 1.12);
            // Lying down, the point away from the owner.
            const side = NAMES.indexOf(k);
            p.rotation.set(side === 0 ? Math.PI / 2 : side === 1 ? -Math.PI / 2 : 0, 0, side === 2 ? -Math.PI / 2 : side === 3 ? Math.PI / 2 : 0);
            p.rotationQuaternion = null;
            p.position.set(q * 0.05, w / 2 + q * w * 0.8, 0);
        }
    }
    if (k === 'bank' || n > 1) {
        const t = flatText(f, `n-${n}`, `×${n}`, { w: 0.5, d: 0.32, size: 0.25, colour: '#ffffff' });
        t.parent = root; t.position.set(0, k === 'bank' ? 0.01 : 0.02, k === 'bank' ? -0.42 : k === 'south' ? -0.3 : 0.3);
    }
    return root;
}

/** Whatever is new flies in from where the same kind of piece was lost, or drops from above. */
function sync(r, state, next) {
    const kindOf = v => v.split('|')[1], held = e => e ? +(e.variant.split('|')[2] ?? 1) : 0;
    const changed = swapPieces(r, next);
    const lost = changed.filter(([, was, now]) => held(was) > held(now));
    let first = true;
    for (const [i, was, now] of changed) {
        if (!now || held(now) <= held(was) || inBank(i)) continue;
        const from = lost.find(([, w]) => kindOf(w.variant) === kindOf(now.variant)), end = r.cellPos(i);
        hop(r, now.node, from ? r.cellPos(from[0]) : end.add(new r.B.Vector3(0, 1, 0)), end, { height: from ? 0.8 : 0, sound: first ? 'land' : null });
        first = false;
    }
    return true;
}

export default {
    build, piece, sync,
    variant(state, i) {
        const n = state.counts[i] ?? 0;
        if (inBank(i)) return `bank|${i % N}|${n}`;
        return isShip(i) ? `${NAMES[sideOf(i)]}|${shipKind(i)}|${n}` : `star|${n - 1}`;
    },
    mark(r, i) { r.ring(i, '#ffffff', inBank(i) ? 0.56 : 0.46, 0.03, true); },
};
