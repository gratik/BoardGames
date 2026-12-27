// Yut Nori, Sho and Tâb: race boards thrown with sticks or dice, on the cells of RaceState. The track lies in the
// middle, each side's waiting and finished pieces on the left, and the throw with its unused values on the right.
import { startBoard, speckle, swapPieces, hop, text, slab, flatText, roundRect } from '../modern/kit.js';

const HOME = 72, DONE = 76, THROWN = 81, PENDING = 84, PENDINGS = 12, SIDE = 2.5;
// Four in pairs share two sets of pieces: Sho always, Yut Nori in its last two rule sets.
const sidesOf = s => s.players === 4 && (s.game === 'Sho' || s.variant >= 4) ? 2 : s.players ?? 2;
const rowZ = seat => 2.1 - 1.4 * seat;

/** What lies in a cell: a stack on the track, a tray, the throw, or a value still to use. */
function variant(state, i) {
    const n = state.counts[i] ?? 0;
    if (i === THROWN) return `t|${n - 1}`;
    if (i >= PENDING) return `p|${n - 10}`;
    return i >= HOME ? `h|${n}` : `s|${n}|${state.pieces[i] === 'King' ? 1 : 0}`;
}

/** Builds a board with its track's spots from places (a list of [cell, x, z]), and the panels either side. */
function raceBoard(B, scene, mats, state, { name, width, depth, places, spot = 0.9, wood, cloth, dark, light, ink, trays = true, draw, beta }) {
    const W = width + SIDE * 2 + 0.4, edge = W / 2 - SIDE / 2 - 0.1, res = Math.round(1150 / W);
    const board = startBoard(B, scene, mats, {
        name, w: W, d: depth, wood, res, beta: beta ?? 0.66,
        draw: (ctx, px) => {
            speckle(ctx, W * res, depth * res, cloth, dark, light, 14000);
            const panel = (x, z, w, d) => {
                const [a, b] = px(x - w / 2, z + d / 2);
                roundRect(ctx, a, b, w * res, d * res, 0.2 * res); ctx.fillStyle = 'rgba(0,0,0,0.13)'; ctx.fill();
                ctx.lineWidth = 2; ctx.strokeStyle = 'rgba(255,255,255,0.22)'; ctx.stroke();
            };
            if (trays) for (let p = 0; p < sidesOf(state); p++) for (const x of [-0.6, 0.6]) panel(-edge + x, rowZ(p), 1.12, 1.2);
            if (trays) for (const [x, word] of [[-0.6, 'to enter'], [0.6, 'home']]) text(ctx, word, ...px(-edge + x, 2.9), 0.27 * res, ink, { weight: 600 });
            panel(edge, 0.95, 2.3, 2.3); panel(edge, -1.35, 2.3, 1.6);
            text(ctx, 'to use', ...px(edge, -0.75), 0.27 * res, ink, { weight: 600 });
            draw(ctx, px, res);
        },
    });
    for (const [i, x, z] of places) board.spot(i, x, z, spot);
    if (trays) for (let p = 0; p < sidesOf(state); p++) { board.spot(HOME + p, -edge - 0.6, rowZ(p), 1.1); board.spot(DONE + p, -edge + 0.6, rowZ(p), 1.1); }
    board.spot(THROWN, edge, 0.95, 2.2);
    for (let k = 0; k < PENDINGS; k++) board.spot(PENDING + k, edge + (k % 4 - 1.5) * 0.5, -1.1 - Math.floor(k / 4) * 0.42, 0.4);
    return board;
}

/** Four throwing sticks, flat side up where the throw has a bit. The one marked for back-do carries a cross. */
function sticks(f, fall, body, flat, marked) {
    const root = f.root(`sticks-${fall}`), B = f.B;
    for (let k = 0; k < 4; k++) {
        const up = fall >> k & 1, turn = new B.TransformNode('stick-turn', f.scene);
        turn.parent = root; turn.position.set((k - 1.5) * 0.48, up ? 0.17 : 0.02, k % 2 ? 0.12 : -0.08); turn.rotation.y = (k - 1.5) * 0.09;
        // A half-round log: the flat face is a separate strip, so that both sides read clearly from above.
        const log = B.MeshBuilder.CreateCylinder('stick-log', { diameter: 0.34, height: 1.75, tessellation: 20 }, f.scene);
        log.rotation.x = Math.PI / 2; log.scaling.z = up ? 0.35 : 0.85; log.position.y = up ? -0.1 : 0.12; log.material = f.mats.wood(`stick-${body}`, body, '#4a2a12', 77, 0.4); log.parent = turn;
        if (up) {
            const face = B.MeshBuilder.CreateBox('stick-face', { width: 0.32, height: 0.03, depth: 1.72 }, f.scene);
            face.position.y = -0.03; face.material = f.mats.plastic(flat, { gloss: 0.3 }); face.parent = turn;
            if (marked && k === 0) { const x = flatText(f, 'back-do', '×', { w: 0.3, d: 0.3, size: 0.34, colour: '#a02a1c' }); x.parent = turn; x.position.y = -0.008; }
        } else for (const z of [-0.45, 0, 0.45]) {
            const x = flatText(f, 'stick-cross', '×', { w: 0.26, d: 0.26, size: 0.28, colour: '#2a160a' }); x.parent = turn; x.position.set(0, 0.275, z);
        }
    }
    return root;
}

/** A value still to use, on a little tile. */
const value = (f, n) => slab(f, `use-${n}`, {
    w: 0.38, d: 0.36, h: 0.06, body: '#f3ead2', res: 160,
    draw: (ctx, w, h) => { ctx.fillStyle = '#f3ead2'; ctx.fillRect(0, 0, w, h); text(ctx, `${n}`.replace('-', '−'), w / 2, h * 0.54, h * 0.7); },
});

/** A number lying on top of a stack. */
function count(f, root, n, y, s = 0.4) {
    const t = flatText(f, `n-${n}-${s}`, `${n}`, { w: s, d: s, size: s * 0.8, colour: '#ffffff', res: 170 });
    t.parent = root; t.position.y = y;
}

/** The parts every race shares: one(f, root, owner, x, y, z, fresh) adds a piece and returns its height. */
function race({ build, one, thrown, tray = 0.3 }) {
    return {
        build, variant,
        piece(f, kind, owner, look) {
            const [k, a, b] = look.split('|'), n = +a;
            if (k === 't') return n < 0 ? null : thrown(f, n);
            if (k === 'p') return value(f, n);
            if (n <= 0) return null;
            const root = f.root(`race-${owner}-${look}`);
            if (k === 's') {
                let y = 0;
                for (let j = 0; j < n; j++) y += one(f, root, owner, 0, y, 0, b === '1');
                if (n > 1) count(f, root, n, y + 0.004);
            } else {
                const across = n > 4 ? 3 : 2;
                for (let j = 0; j < n; j++) one(f, root, owner, (j % across - (across - 1) / 2) * tray * (across === 3 ? 1 : 1.5), 0, ((Math.ceil(n / across) - 1) / 2 - Math.floor(j / across)) * tray * (across === 3 ? 1 : 1.5), false, across === 3 ? 0.62 : 0.8);
            }
            return root;
        },
        /** The pieces that moved hop from where they were; sticks and dice drop on the mat. */
        sync(r, state, next) {
            const [from, to] = state.lastMove?.length === 2 ? state.lastMove : [-1, state.lastMove?.at(-1) ?? -1];
            for (const [i, , now] of swapPieces(r, next)) {
                if (!now) continue;
                const end = r.cellPos(i);
                if (i === THROWN) hop(r, now.node, end.add(new r.B.Vector3(0, 1.3, -0.4)), end, { height: 0.2 });
                else if (i === to && r.board.cells.has(from)) hop(r, now.node, r.cellPos(from), end, { height: 0.55 });
            }
            return true;
        },
        /** A glowing mat asks for a throw; rings show what can move. */
        invite(r, i, state) {
            if (i === THROWN) r.ring(i, r.colours.submit, 1.9, 0.05, true, 0.8);
            else if (state.selected == null) r.ring(i, r.colours.valid, i >= HOME ? 1.05 : 0.8, 0.03, false, 0.6);
        },
        mark(r, i, state) {
            if (i === THROWN) return;
            const there = r.pieces.get(i);
            if (i < HOME && there) return r.ring(i, there.owner !== state.currentPlayer ? r.colours.capture : r.colours.valid, 0.82, 0.05, true);
            r.dot(i, r.colours.valid, 0.24, 0.85, true);
        },
    };
}

// ── Yut Nori ─────────────────────────────────────────────────────────

/** Where the stations lie: up the right side from the start, round the square, and the two diagonals. */
function yutPlaces() {
    const h = 2.9, s = h * 2 / 5, at = [];
    for (let k = 1; k <= 20; k++) {
        const side = Math.floor(k / 5) % 4, d = k % 5;
        at.push([k - 1, ...[[h, -h + d * s], [h - d * s, h], [-h, h - d * s], [-h + d * s, -h]][side]]);
    }
    const third = h / 3;
    at.push([20, 2 * third, 2 * third], [21, third, third], [22, 0, 0], [23, -third, -third], [24, -2 * third, -2 * third]);
    at.push([25, -2 * third, 2 * third], [26, -third, third], [27, third, -third], [28, 2 * third, -2 * third]);
    for (let p = 0; p < 4; p++) at.push([29 + p, h - 0.3 - (p % 2) * 0.62, -h + (p < 2 ? -0.62 : 0.72)]); // by the start, waiting for a back-do
    return at;
}

function yutHorse(f, root, owner, x, y, z, fresh, k = 1) {
    const mat = f.mats.plastic(f.ownerHex(owner), { gloss: 0.65 });
    const m = f.lathe('horse', [[0, 0], [0.3, 0], [0.33, 0.03], [0.33, 0.12], [0.29, 0.16], [0.24, 0.165], [0.22, 0.145], [0, 0.145]].map(([r, v]) => [r * k, v * k]), mat, root);
    m.position.set(x, y, z);
    return 0.15 * k;
}

export const yutNori = race({
    one: yutHorse, tray: 0.36, thrown: (f, fall) => sticks(f, fall, '#a8743e', '#f2e2bd', true),
    build: (B, scene, mats, state) => raceBoard(B, scene, mats, state, {
        name: 'yut-nori', width: 7, depth: 7.2, places: yutPlaces().filter(([i]) => i < 29 || state.variant === 3 && i < 29 + (state.players ?? 2)), wood: ['#6b4526', '#3b2210', 41],
        cloth: '#d9b777', dark: 'rgba(110,70,20,0.13)', light: 'rgba(255,240,200,0.16)', ink: '#4a2f12',
        draw: (ctx, px, res) => {
            const places = yutPlaces(), ink = '#3f2a14';
            ctx.strokeStyle = ink; ctx.lineWidth = 0.045 * res;
            const line = (...ids) => { ctx.beginPath(); ids.forEach(i => ctx.lineTo(...px(places[i][1], places[i][2]))); ctx.stroke(); };
            line(19, 4, 9, 14, 19); line(4, 14); line(9, 19);
            for (const [i, x, z] of places) {
                if (i > 28) continue;
                const big = [4, 9, 14, 19, 22].includes(i), [a, b] = px(x, z);
                for (const [rad, fill] of [[big ? 0.5 : 0.38, '#f3e3bb'], ...(big ? [[0.36, null]] : [])]) {
                    ctx.beginPath(); ctx.arc(a, b, rad * res, 0, Math.PI * 2);
                    if (fill) { ctx.fillStyle = fill; ctx.fill(); }
                    ctx.stroke();
                }
                if (i === 19) text(ctx, '출발', a, b, 0.27 * res, ink); // "start"
            }
        },
    }),
});

// ── Sho ──────────────────────────────────────────────────────────────

/** 64 shells evenly along a spiral, from the outside in. */
function shoPlaces() {
    const at = [], outer = 3.45, gap = 0.98 / (2 * Math.PI);
    let a = -Math.PI / 2;
    for (let k = 0; k < 64; k++) {
        const r = outer - gap * (a + Math.PI / 2);
        at.push([k, Math.cos(a) * r, Math.sin(a) * r]);
        a += 0.665 / r;
    }
    return at;
}

/** Sho coins: thin discs with a square hole. */
function shoCoin(f, root, owner, x, y, z, fresh, k = 1) {
    const mat = f.mats.plastic(f.ownerHex(owner), { gloss: 0.8 });
    const m = f.lathe('coin', [[0, 0], [0.25, 0], [0.265, 0.015], [0.265, 0.055], [0.25, 0.07], [0, 0.07]].map(([r, v]) => [r * k, v]), mat, root, 32);
    m.position.set(x, y, z);
    const hole = f.B.MeshBuilder.CreateBox('coin-hole', { width: 0.12 * k, height: 0.005, depth: 0.12 * k }, f.scene);
    hole.position.set(x, y + 0.071, z); hole.material = f.mats.plastic('#2a2018', { gloss: 0.1 }); hole.parent = root;
    return 0.076;
}

export const sho = race({
    one: shoCoin, tray: 0.36,
    thrown(f, fall) {
        const root = f.root(`sho-dice-${fall}`);
        const die = f.dice(`${Math.floor(fall / 6) + 1},${fall % 6 + 1}`);
        die.parent = root;
        return root;
    },
    build: (B, scene, mats, state) => raceBoard(B, scene, mats, state, {
        name: 'sho', width: 7.6, depth: 7.8, places: shoPlaces(), spot: 0.62, wood: ['#5a2f1c', '#2c140a', 43],
        cloth: '#8c2f26', dark: 'rgba(40,5,5,0.16)', light: 'rgba(255,200,140,0.07)', ink: '#f3d9a4',
        draw: (ctx, px, res) => {
            const places = shoPlaces(), [cx, cy] = px(0, 0);
            ctx.strokeStyle = '#d9a441'; ctx.lineWidth = 0.05 * res;
            ctx.beginPath(); ctx.arc(cx, cy, 3.78 * res, 0, Math.PI * 2); ctx.stroke();
            for (const [i, x, z] of places) { // a cowrie: an ivory oval with a toothed slit
                const [a, b] = px(x, z), next = places[Math.min(63, i + 1)], prev = places[Math.max(0, i - 1)];
                ctx.save(); ctx.translate(a, b); ctx.rotate(Math.atan2(-(next[2] - prev[2]), next[1] - prev[1]));
                ctx.fillStyle = '#efe2c4'; ctx.strokeStyle = '#8f6f45'; ctx.lineWidth = 2;
                ctx.beginPath(); ctx.ellipse(0, 0, 0.27 * res, 0.2 * res, 0, 0, Math.PI * 2); ctx.fill(); ctx.stroke();
                ctx.strokeStyle = '#5a3b20'; ctx.beginPath(); ctx.moveTo(-0.19 * res, 0); ctx.lineTo(0.19 * res, 0);
                for (let t = -3; t <= 3; t++) { ctx.moveTo(t * 0.05 * res, -0.045 * res); ctx.lineTo(t * 0.05 * res, 0.045 * res); }
                ctx.stroke(); ctx.restore();
            }
        },
    }),
});

// ── Tâb ──────────────────────────────────────────────────────────────

const TAB_WIDTHS = [7, 9, 13, 11, 15];

/** White stones for the first side and pieces of red brick for the second, in the players' colours. */
function tabMan(f, root, owner, x, y, z, fresh) {
    const mat = f.mats.plastic(f.ownerHex(owner), { gloss: 0.25 });
    const m = owner === 1
        ? f.lathe('dog', [[0, 0], [0.27, 0], [0.28, 0.04], [0.2, 0.2], [0.13, 0.29], [0, 0.32]], mat, root)
        : f.lathe('dog', [[0, 0], [0.27, 0], [0.27, 0.2], [0.2, 0.25], [0, 0.25]], mat, root, 6);
    m.position.set(x, y, z);
    if (fresh) { // still waiting for its tâb: a ring of rope round it
        const ring = f.B.MeshBuilder.CreateTorus('waiting', { diameter: 0.64, thickness: 0.05, tessellation: 28 }, f.scene);
        ring.position.set(x, y + 0.03, z); ring.material = f.mats.plastic('#c9a86a', { gloss: 0.1 }); ring.parent = root;
    }
    return owner === 1 ? 0.22 : 0.25;
}

export const tab = race({
    one: tabMan, thrown: (f, fall) => sticks(f, fall, '#4f7a3a', '#f3ecd6', false),
    build(B, scene, mats, state) {
        const cols = TAB_WIDTHS[state.variant ?? 0] ?? 7, s = cols > 9 ? 0.86 : 1, places = [];
        for (let r = 0; r < 4; r++) for (let c = 0; c < cols; c++) places.push([r * cols + c, (c - (cols - 1) / 2) * s, (1.5 - r) * s]);
        const right = (cols * s + 0.6) / 2;
        return raceBoard(B, scene, mats, state, {
            name: `tab-${cols}`, width: cols * s + 0.4, depth: 5.2, places, spot: 0.92 * s, trays: false, wood: ['#8a6840', '#54391c', 47],
            cloth: '#d3b483', dark: 'rgba(110,75,30,0.16)', light: 'rgba(255,240,205,0.2)', ink: '#5a3d1c',
            draw: (ctx, px, res) => {
                for (const [, x, z] of places) {
                    const [a, b] = px(x - s / 2, z + s / 2);
                    roundRect(ctx, a + 4, b + 4, s * res - 8, s * res - 8, 0.12 * res);
                    ctx.fillStyle = 'rgba(105,70,30,0.2)'; ctx.fill(); ctx.strokeStyle = 'rgba(80,50,20,0.55)'; ctx.lineWidth = 3; ctx.stroke();
                }
                // Which way each row runs.
                for (let r = 0; r < 4; r++) {
                    const way = r % 2 ? 1 : -1, [x, y] = px(-right - 0.35, (1.5 - r) * s), a = 0.2 * res;
                    ctx.strokeStyle = '#7a5226'; ctx.lineWidth = 0.05 * res; ctx.beginPath();
                    ctx.moveTo(x - a * way, y); ctx.lineTo(x + a * way, y); ctx.lineTo(x + a * way * 0.4, y - a * 0.5); ctx.moveTo(x + a * way, y); ctx.lineTo(x + a * way * 0.4, y + a * 0.5); ctx.stroke();
                }
            },
        });
    },
});
