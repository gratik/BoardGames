// Homeworlds: a dark table of star systems. Stars stand up, ships lie down pointing away from their owner.
// Systems, kinds and cells must match HomeworldsRules (colour × 3 + size; two stars, then 12 + 12 ships a row).
// With three or four empires there are twelve systems in a 4 × 3 table, and West's and East's ships start in row 17.
// With five or six there are fifteen again, on a wider table. What has no room above lies from row 28: two rows a system,
// West and East in the first, Northwest and Southeast in the second. A row is 28 cells, however large the board is.
import { startBoard, text, swapPieces, hop, flatText } from './kit.js';

const N = 28, SYSTEMS = 15, BANK = 15, W = 17.4, D = 8.4, RW = 2.9, RH = 2.65, LEFT = -W / 2 + 0.25;
const HEX = ['#e8402f', '#ffdc3c', '#35b45a', '#2f86ee'], WORDS = ['attack', 'move', 'build', 'trade'];
// Where each system lies, as column and row of a 5 × 3 table: the homeworlds in the middle of the near and far rows.
const SPOTS = [[2, 2], [2, 0], [2, 1], [1, 1], [3, 1], [0, 1], [4, 1], [1, 0], [3, 0], [1, 2], [3, 2], [0, 0], [4, 0], [0, 2], [4, 2]];
const CROWD = [[1, 2], [2, 0], [0, 1], [3, 1], [1, 1], [2, 1], [0, 0], [3, 0], [1, 0], [0, 2], [2, 2], [3, 2]], CW = 3.62, MORE = 17 * N, FAR = 28 * N;
// Five and six: Northwest and Southeast have two of the corners, and the ships lie in six blocks round each star.
const WIDE = [[2, 2], [2, 0], [0, 1], [4, 1], [0, 0], [4, 2], [2, 1], [1, 1], [3, 1], [1, 0], [3, 0], [1, 2], [3, 2], [4, 0], [0, 2]];
const BLOCKS = [[0, -1], [0, 1], [-1, -1], [1, 1], [-1, 1], [1, -1]], SHORT = ['S', 'N', 'W', 'E', 'NW', 'SE'];
const NAMES = ['south', 'north', 'west', 'east', 'northwest', 'southeast'];
// Which way a lying ship points, away from its owner: a turn about the upright, from pointing north.
const YAW = [0, Math.PI, Math.PI / 2, -Math.PI / 2, Math.PI * 3 / 4, -Math.PI / 4];
const TWO = { spots: SPOTS, w: W, d: D, cw: RW, rh: RH, two: true }, FOUR = { spots: CROWD, w: W, d: D, cw: CW, rh: RH };
const SIX = { spots: WIDE, w: 22.6, d: 9.2, cw: 3.92, rh: 2.95, six: true };
// On a phone, whose picture is nearly square, the table is three or four systems across, with the bank in a strip along
// the near edge: everything comes out about half as large again.
const STRIP = 1.75, upright = (L, across, spots) => {
    const rows = Math.max(...spots.map(p => p[1])) + 1, d = rows * L.rh + STRIP + 0.2;
    return { ...L, spots, w: across * L.cw + 0.5, d, tall: true, top: d / 2 - 0.1 - L.rh / 2 };
};
const TALL = {
    two: upright(TWO, 4, [[1, 3], [2, 0], [1, 2], [2, 2], [1, 1], [2, 1], [0, 2], [3, 1], [0, 1], [3, 2], [2, 3], [1, 0], [0, 3], [3, 0], [0, 0]]),
    four: upright(FOUR, 3, [[1, 3], [1, 0], [0, 1], [2, 2], [1, 1], [1, 2], [0, 2], [2, 1], [0, 0], [2, 3], [2, 0], [0, 3]]),
    six: upright(SIX, 3, [[1, 4], [1, 0], [0, 2], [2, 2], [0, 0], [2, 4], [1, 2], [1, 1], [1, 3], [0, 1], [2, 3], [2, 1], [0, 3], [2, 0], [0, 4]]),
};
const layout = (s, tall = false) => (s.players ?? 2) > 4 ? tall ? TALL.six : SIX : (s.players ?? 2) > 2 ? tall ? TALL.four : FOUR : tall ? TALL.two : TWO;
const isFar = i => i >= FAR && i < FAR + SYSTEMS * 2 * N && i % N >= 2 && i % N < 26, isMore = i => i >= MORE && i < MORE + CROWD.length * 24;
const centre = (s, L) => [-L.w / 2 + 0.25 + L.cw * (L.spots[s][0] + 0.5), (L.top ?? L.rh) - L.rh * L.spots[s][1]];
const bankX = (k, L) => ((k + 0.5) / 12 - 0.5) * (L.w - 0.5) + (Math.floor(k / 3) - 1.5) * 0.1;
const shipKind = i => isMore(i) ? (i - MORE) % 12 : (i % N - 2) % 12, isShip = i => isFar(i) || isMore(i) || i < SYSTEMS * N && i % N >= 2;
const inBank = i => i >= BANK * N && i < BANK * N + 12;
const systemOf = i => isFar(i) ? Math.floor((i - FAR) / (2 * N)) : isMore(i) ? Math.floor((i - MORE) / 24) : Math.floor(i / N);
const sideOf = i => isFar(i) ? 2 + Math.floor((i - FAR) / N) % 2 * 2 + Math.floor((i % N - 2) / 12) : isMore(i) ? 2 + Math.floor((i - MORE) / 12) % 2 : Math.floor((i % N - 2) / 12);

function place(i, L) {
    if (inBank(i) && L.tall) return [bankX(i % N, L), 0.85 - L.d / 2];
    if (inBank(i)) { const k = i % N; return [L.w / 2 - 2.35 + Math.floor(k / 3) * 0.66, 2.3 - (k % 3) * 1.75]; }
    const [x, z] = centre(systemOf(i), L);
    if (!isShip(i)) return [x + (i % N ? 0.3 : -0.3), z];
    if (L.six) {
        // A block a side, its colours beside each other and its sizes behind each other, small ones nearest the star.
        const k = shipKind(i), [bx, bz] = BLOCKS[sideOf(i)];
        return [x + bx * 1.25 + (Math.floor(k / 3) - 1.5) * 0.3, z + bz * (0.48 + k % 3 * 0.34)];
    }
    if (!L.two) {
        // A side's colours beside each other, and its sizes one behind the other, small ones in front.
        const k = shipKind(i), across = (Math.floor(k / 3) - 1.5) * 0.4, out = k % 3 * 0.3;
        return [[x + across, z - 0.5 - out], [x + across, z + 0.5 + out], [x - 0.86 - out * 1.1, z + across], [x + 0.86 + out * 1.1, z + across]][sideOf(i)];
    }
    // Six kinds in the row by the star, six in the row behind it.
    const k = shipKind(i), down = sideOf(i) === 0 ? -1 : 1;
    return [x + ((k % 6) - 2.5) * 0.44, z + down * (0.52 + Math.floor(k / 6) * 0.5)];
}

function build(B, scene, mats, state) {
    const L = layout(state, state.compact), { w: W, d: D, cw: width, rh: RH } = L, big = !L.two, systems = L.spots.length, homes = big ? state.players : 2;
    const board = startBoard(B, scene, mats, {
        name: `homeworlds-${homes}`, w: W, d: D, res: 80, wood: ['#23262e', '#0f1116', 61], thick: 0.35, beta: L.tall ? 0.36 : 0.5, gloss: 0.3,
        draw: (ctx, px, res) => {
            ctx.fillStyle = '#161e3d'; ctx.fillRect(0, 0, W * res, D * res);
            for (const [x, y, r, c] of [[0.2, 0.3, 5, '#2a1f55'], [0.6, 0.7, 6, '#123454'], [0.75, 0.15, 4, '#3b1a40']]) {
                const g = ctx.createRadialGradient(x * W * res, y * D * res, 0, x * W * res, y * D * res, r * res);
                g.addColorStop(0, c); g.addColorStop(1, 'rgba(0,0,0,0)'); ctx.fillStyle = g; ctx.fillRect(0, 0, W * res, D * res);
            }
            for (let k = 0; k < 900; k++) { ctx.fillStyle = `rgba(255,255,255,${0.15 + (k % 7) / 10})`; const q = k % 23 === 0 ? 3 : 1.4; ctx.fillRect((k * 7919) % (W * res), (k * 104729) % (D * res), q, q); }
            for (let s = 0; s < systems; s++) {
                const [x, y] = px(...centre(s, L)), home = s < homes;
                ctx.strokeStyle = home ? 'rgba(255, 214, 120, 0.55)' : 'rgba(150, 180, 255, 0.2)'; ctx.lineWidth = home ? 3 : 2;
                ctx.strokeRect(x - width * res / 2 + 6, y - RH * res / 2 + 6, width * res - 12, RH * res - 12);
                if (L.six) { if (!home) text(ctx, 'ABCDEFGHIJKLM'[s - 2], x - width * res * 0.2, y, 24, 'rgba(170, 195, 255, 0.55)'); }
                else if (big) text(ctx, home ? NAMES[s].toUpperCase() : 'ABCDEFGHIJKLM'[s - 2], x - width * res * 0.36, y - RH * res * 0.4, home ? 15 : 20, home ? 'rgba(255, 214, 120, 0.8)' : 'rgba(170, 195, 255, 0.45)');
                else if (home) text(ctx, s ? 'NORTH' : 'SOUTH', x + RW * res * 0.36, y, 15, 'rgba(255, 214, 120, 0.8)');
                else text(ctx, 'ABCDEFGHIJKLM'[s - 2], x + RW * res * 0.42, y, 20, 'rgba(170, 195, 255, 0.45)');
            }
            for (let s = 0; L.six && s < systems; s++) for (let side = 0; side < homes; side++) {
                // Whose block is whose: in the gap beside the star, or by the edge for the two in the middle.
                const [x, z] = centre(s, L), [bx, bz] = BLOCKS[side], [tx, ty] = px(x + bx * 1.4, z + bz * (bx ? 0.17 : 1.37)), own = s === side;
                text(ctx, own ? NAMES[side].toUpperCase() : SHORT[side], tx, ty, !own ? 19 : side > 3 ? 14 : 17, own ? 'rgba(255, 214, 120, 0.95)' : 'rgba(170, 195, 255, 0.6)');
            }
            if (L.tall) {
                const [x, y] = px(0.15 - W / 2, STRIP - D / 2);
                ctx.fillStyle = 'rgba(150, 180, 255, 0.09)'; ctx.fillRect(x, y, (W - 0.3) * res, (STRIP - 0.12) * res);
                WORDS.forEach((w, c) => text(ctx, w, px(bankX(c * 3 + 1, L), 0)[0], y + 0.24 * res, 26, HEX[c]));
                return;
            }
            const [bx, by] = px(W / 2 - 2.7, D / 2 - 0.2);
            ctx.fillStyle = 'rgba(150, 180, 255, 0.09)'; ctx.fillRect(bx, by, 2.6 * res, (D - 0.4) * res);
            WORDS.forEach((w, c) => { const [x, y] = px(W / 2 - 2.35 + c * 0.66, D / 2 - 0.55); text(ctx, w, x, y, 15, HEX[c]); });
            const [tx, ty] = px(W / 2 - 1.36, -D / 2 + 0.55); text(ctx, 'BANK', tx, ty, 22, 'rgba(200, 215, 255, 0.7)');
        },
    });
    for (let i = 0; i < FAR + SYSTEMS * 2 * N; i++) {
        if (inBank(i)) { board.spot(i, ...place(i, L), 0.6, 1.2); continue; }
        if (!isShip(i) ? i >= SYSTEMS * N || i % N > 1 : i % N > 25 && !isMore(i)) continue;
        // West and East lie from row 28 only at the last three systems.
        if (systemOf(i) >= systems || isShip(i) && (sideOf(i) >= homes || isFar(i) && sideOf(i) < 4 && systemOf(i) < CROWD.length)) continue;
        board.spot(i, ...place(i, L), !isShip(i) ? 0.56 : L.six ? 0.3 : big ? 0.38 : 0.42, !isShip(i) ? 0.56 : L.six ? 0.34 : big ? 0.38 : 0.48);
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
    const [k, a, b, six] = variant.split('|'), n = +b, root = f.root(`home-${variant}`);
    if (k === 'star' || k === 'bank') {
        const { p, h } = pyramid(f, root, +a, k === 'star' ? 1.6 : 1.1);
        p.rotation.y = Math.PI / 4; p.position.y = h / 2;
    } else {
        for (let q = 0; q < Math.min(n, 4); q++) { // lying down, one behind the other
            const { p, w } = pyramid(f, root, +a, six ? 0.86 : 1.12);
            // Lying down, the point away from the owner.
            p.rotation.set(Math.PI / 2, YAW[NAMES.indexOf(k)], 0);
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
        return isShip(i) ? `${NAMES[sideOf(i)]}|${shipKind(i)}|${n}${layout(state).six ? '|6' : ''}` : `star|${n - 1}`;
    },
    mark(r, i) { r.ring(i, '#ffffff', inBank(i) ? 0.56 : 0.46, 0.03, true); },
};
