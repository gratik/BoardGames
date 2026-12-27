// Lafo: a long pandanus mat with coconut-shell discs sliding along it. The cells must match LafoRules.
import { startBoard, speckle, slab, plate, swapPieces, text } from './kit.js';

const N = 24, DISCS = 10, DISC = 12, STATE = 13, OUT = 100000000, AIM = 4 * N + STATE;
const LAST_DISC = 6 * N + STATE, LAST_TARGET = 7 * N + STATE, LAST_EXTRA = 8 * N + STATE;
const HALF = 300, LENGTH = 1800, RADIUS = 40, DECEL = 900, DT = 0.002, BOUNCE = 0.8, MAX_STEPS = 5000;
const W = 11.4, D = 20.4, END = 9.1; // the board, and how far its middle is from the near end of the mat

const decode = n => ({ x: (Math.floor(n / 100000) - 4000) / 10, y: (n % 100000 - 1) / 10 });
const at = (x, y) => [x / 100, y / 100 - END + 0.25];
const aimPoint = i => at((i % N - 5) * 50, 1750 - Math.floor(i / N) * 100);
const isDisc = i => i % N === DISC && i < DISCS * N;

// ── The same physics as Core/Services/LafoPhysics.cs, step for step, so that a pitch ends where the rules say it did ──

function step(discs) {
    let moving = false;
    for (const d of discs) {
        if (!d.live) continue;
        const speed = Math.sqrt(d.vx * d.vx + d.vy * d.vy);
        if (speed <= 0) continue;
        moving = true;
        const next = speed - DECEL * DT;
        if (next <= 0) { d.vx = 0; d.vy = 0; continue; }
        const f = next / speed;
        d.vx = d.vx * f;
        d.vy = d.vy * f;
        d.x = d.x + d.vx * DT;
        d.y = d.y + d.vy * DT;
    }
    if (!moving) return false;
    for (const d of discs) if (d.x < -HALF || d.x > HALF || d.y < 0 || d.y > LENGTH) d.live = false;
    for (let i = 0; i < discs.length; i++) {
        const a = discs[i];
        if (!a.live) continue;
        for (let j = i + 1; j < discs.length; j++) {
            const b = discs[j];
            if (!b.live) continue;
            const dx = b.x - a.x, dy = b.y - a.y, d2 = dx * dx + dy * dy;
            if (d2 >= 4 * RADIUS * RADIUS || d2 <= 0) continue;
            const dist = Math.sqrt(d2), nx = dx / dist, ny = dy / dist;
            const closing = (a.vx - b.vx) * nx + (a.vy - b.vy) * ny;
            if (closing > 0) {
                const push = (1 + BOUNCE) * closing / 2;
                a.vx = a.vx - push * nx;
                a.vy = a.vy - push * ny;
                b.vx = b.vx + push * nx;
                b.vy = b.vy + push * ny;
                a.hit = b.hit = true;
            }
            const apart = (2 * RADIUS - dist) / 2;
            a.x = a.x - nx * apart;
            a.y = a.y - ny * apart;
            b.x = b.x + nx * apart;
            b.y = b.y + ny * apart;
        }
    }
    return true;
}

/** Every step of a pitch: lying is the counts of the discs on the mat before it, in order; the pitched disc comes last. */
export function replay(lying, target, extra) {
    const discs = [...lying.map(decode), { x: 0, y: 0 }].map(p => ({ ...p, vx: 0, vy: 0, live: true })), mine = discs[discs.length - 1], to = decode(target);
    const distance = Math.sqrt(to.x * to.x + to.y * to.y), frames = [];
    if (distance > 0) {
        const speed = Math.sqrt(2 * DECEL * (distance + extra));
        mine.vx = speed * to.x / distance;
        mine.vy = speed * to.y / distance;
    }
    for (let n = 0; n < MAX_STEPS && step(discs); n++) { frames.push(discs.map(d => ({ x: d.x, y: d.y, live: d.live, hit: d.hit }))); for (const d of discs) d.hit = false; }
    return frames;
}

// ── The table ─────────────────────────────────────────────────────────

/** Where a disc is: on the mat, or beside it, near the pitchers while in hand and farther along once out. */
function discPlace(i, n) {
    const row = Math.floor(i / N), side = row < 5 ? -1 : 1, k = row % 5;
    if (n > OUT) { const p = decode(n); return at(p.x, p.y); }
    return [side * 4.35, n === 0 ? -8.4 + k * 1.05 : 0.4 + k * 1.05];
}

function build(B, scene, mats, s) {
    const board = startBoard(B, scene, mats, {
        name: 'lafo', w: W, d: D, res: 64, wood: ['#6b4a2a', '#3c2716', 41], beta: 0.42,
        draw: (ctx, px, res) => {
            // Painted bark cloth under everything: bands of leaves and triangles, brown on cream.
            speckle(ctx, W * res, D * res, '#b98a56', 'rgba(60,30,10,0.12)', 'rgba(255,230,180,0.08)', 16000);
            const u = 1.14 * res;
            for (let r = 0; r * u < D * res; r++) for (let c = 0; c * u < W * res; c++) {
                const x = c * u, y = r * u;
                ctx.strokeStyle = 'rgba(66,34,16,0.55)'; ctx.lineWidth = 3; ctx.strokeRect(x, y, u, u);
                ctx.fillStyle = 'rgba(66,34,16,0.5)';
                if ((r + c) % 2) for (let k = 0; k < 4; k++) { ctx.beginPath(); ctx.moveTo(x + k * u / 4, y + u); ctx.lineTo(x + (k + 0.5) * u / 4, y + u * 0.45); ctx.lineTo(x + (k + 1) * u / 4, y + u); ctx.fill(); }
                else for (let k = 0; k < 4; k++) { ctx.save(); ctx.translate(x + u / 2, y + u / 2); ctx.rotate(k * Math.PI / 2 + Math.PI / 4); ctx.beginPath(); ctx.ellipse(u * 0.27, 0, u * 0.21, u * 0.08, 0, 0, 7); ctx.fill(); ctx.restore(); }
            }
            // The mat: pandanus strips woven over and under, with a dark border and a fringe at both ends.
            const [mx, my] = px(...at(-HALF, LENGTH)), mw = 6 * res, mh = 18 * res, q = 0.15 * res;
            ctx.fillStyle = 'rgba(0,0,0,0.35)'; ctx.fillRect(mx - 9, my - 5, mw + 22, mh + 18);
            ctx.strokeStyle = '#e9d6a4'; ctx.lineWidth = 3;
            for (let x = mx; x <= mx + mw; x += 9) for (const [y, dy] of [[my, -14], [my + mh, 14]]) { ctx.beginPath(); ctx.moveTo(x, y); ctx.lineTo(x + 2, y + dy); ctx.stroke(); }
            for (let r = 0; r * q < mh; r++) for (let c = 0; c * q < mw; c++) {
                const over = (r + c) % 2, tone = ((r * 7 + c * 13) % 5) * 1.6;
                ctx.fillStyle = `hsl(43, 56%, ${(over ? 79 : 73) - tone}%)`; ctx.fillRect(mx + c * q, my + r * q, q + 1, q + 1);
                ctx.fillStyle = 'rgba(110,76,30,0.2)'; if (over) ctx.fillRect(mx + c * q, my + r * q + q - 1.5, q, 1.5); else ctx.fillRect(mx + c * q + q - 1.5, my + r * q, 1.5, q);
            }
            ctx.strokeStyle = '#7a3524'; ctx.lineWidth = 7; ctx.strokeRect(mx + 4, my + 4, mw - 8, mh - 8);
            // Half metres, to aim by.
            for (const m of [500, 1000, 1500]) {
                const [x, y] = px(...at(-HALF, m));
                ctx.fillStyle = 'rgba(122,53,36,0.4)'; ctx.fillRect(x + 12, y - 1.5, mw - 24, 3);
                text(ctx, `${m / 1000} m`, x + 0.62 * res, y - 0.22 * res, 0.3 * res, 'rgba(122,53,36,0.75)');
            }
        },
    });
    for (let row = 0; row < 18; row++) for (let c = 0; c < 11; c++) board.spot(row * N + c, ...aimPoint(row * N + c), 0.5, 1);
    for (let k = 0; k < DISCS; k++) board.cells.set(k * N + DISC, { pos: new B.Vector3(0, 0, 0) });
    board.cells.set(AIM, { pos: new B.Vector3(0, 0, 0) });
    [STATE, N + STATE].forEach((i, k) => board.cells.set(i, { pos: new B.Vector3(k ? 4.35 : -4.35, 0, 8.6) }));
    board.cells.set(2 * N + STATE, { pos: new B.Vector3(-4.35, 0, 7.3) });
    setPlaces(B, board, s);
    return board;
}

function setPlaces(B, board, s) {
    for (let k = 0; k < DISCS; k++) { const i = k * N + DISC, [x, z] = discPlace(i, s.counts[i] ?? 0); board.cells.get(i).pos = new B.Vector3(x, 0, z); }
}

function shell(f, owner, out) {
    const root = f.root('lafo-disc'), B = f.B, hex = f.ownerHex(owner);
    const add = (name, opts, y, material) => { const m = B.MeshBuilder.CreateCylinder(name, { tessellation: 48, ...opts }, f.scene); m.position.y = y; m.material = material; m.parent = root; return m; };
    add('lafo-shell', { diameterBottom: 0.8, diameterTop: 0.7, height: 0.14 }, 0.07, f.mats.plastic('#3a2114', { gloss: 0.7 }));
    const face = B.MeshBuilder.CreateDisc('lafo-face', { radius: 0.345, tessellation: 48, sideOrientation: B.Mesh.DOUBLESIDE }, f.scene);
    face.rotation.x = Math.PI / 2; face.position.y = 0.143; face.parent = root;
    face.material = f.mats.canvas(`lafo-face-${hex}-${owner}`, 128, 128, ctx => {
        ctx.fillStyle = '#4a2b19'; ctx.fillRect(0, 0, 128, 128);
        ctx.fillStyle = hex; ctx.beginPath(); ctx.arc(64, 64, 47, 0, 7); ctx.fill();
        ctx.strokeStyle = 'rgba(255,255,255,0.75)'; ctx.lineWidth = 4; ctx.beginPath(); ctx.arc(64, 64, 34, 0, 7); ctx.stroke();
        // Player 2's discs have a cross as well, for those who can't tell the colours apart.
        if (owner === 2) for (const a of [Math.PI / 4, -Math.PI / 4]) { ctx.beginPath(); ctx.moveTo(64 - 34 * Math.cos(a), 64 - 34 * Math.sin(a)); ctx.lineTo(64 + 34 * Math.cos(a), 64 + 34 * Math.sin(a)); ctx.stroke(); }
    }, { gloss: 0.6 });
    if (out) add('lafo-shade', { diameter: 0.7, height: 0.004 }, 0.15, f.mats.canvas('lafo-shade', 8, 8, ctx => { ctx.fillStyle = 'rgba(40,24,14,0.6)'; ctx.fillRect(0, 0, 8, 8); }, { alpha: true, gloss: 0 }));
    return root;
}

function piece(f, kind, owner, variant) {
    const [k, a, b] = variant.split('|');
    if (k === 'disc') return shell(f, owner, a === `${OUT}`);
    if (k === 'total') return plate(f, owner, +a, +a === 1 ? 'point' : 'points', { w: 2.1, d: 1.3 });
    if (k === 'end') return slab(f, `lafo-end-${a}-${b}`, {
        w: 2.1, d: 0.95, h: 0.07, body: '#3a2a22', draw: (ctx, cw, ch) => {
            ctx.fillStyle = '#efe0bd'; ctx.fillRect(0, 0, cw, ch);
            text(ctx, `End ${a}`, cw / 2, ch * 0.34, ch * 0.4); text(ctx, `first to ${b}`, cw / 2, ch * 0.74, ch * 0.26, '#6a4a34');
        },
    });
    // The aim: a ring where the disc is meant to stop, and a line of dashes from the pitcher's hand.
    const root = f.root('lafo-aim');
    if (k === 'none') return root;
    const B = f.B, [x, z] = [+a, +b], [ox, oz] = at(0, 0), long = Math.hypot(x - ox, z - oz), ink = f.mats.plastic('#b3282d', { gloss: 0.2 });
    const ring = B.MeshBuilder.CreateTorus('lafo-aim-ring', { diameter: 0.82, thickness: 0.07, tessellation: 40 }, f.scene);
    ring.position.set(x, 0.03, z); ring.material = ink; ring.parent = root;
    for (let d = 0.5; d < long - 0.6; d += 0.55) {
        const dash = B.MeshBuilder.CreateBox('lafo-aim-dash', { width: 0.06, height: 0.012, depth: 0.28 }, f.scene);
        dash.position.set(ox + (x - ox) * d / long, 0.012, oz + (z - oz) * d / long); dash.rotation.y = Math.atan2(x - ox, z - oz);
        dash.material = ink; dash.parent = root;
    }
    root.getChildMeshes().forEach(m => { m.isPickable = false; });
    return root;
}

const TARGETS = [10, 5, 15]; // LafoRules.Targets

export default {
    build, piece,
    variant(s, i) {
        const n = s.counts[i] ?? 0;
        if (isDisc(i)) return `disc|${n}`;
        if (i === AIM) { if (!n) return 'none|0|0'; const [x, z] = isDisc(n - 1) ? discPlace(n - 1, s.counts[n - 1]) : aimPoint(n - 1); return `aim|${x}|${z}`; }
        return i === 2 * N + STATE ? `end|${n}|${TARGETS[s.variant ?? 0]}` : `total|${n}`;
    },
    sync(r, s, next) {
        const V = r.B.Vector3, had = [...Array(DISCS).keys()].map(k => +(r.pieces.get(k * N + DISC)?.variant.split('|')[1] ?? 0)), last = (s.counts[LAST_DISC] ?? 0) - 1;
        r.tweens.cancelOwner('lafo', true);
        setPlaces(r.B, r.board, s);
        const changed = swapPieces(r, next).map(([i]) => i);
        if (!r.gfx.animations || last < 0 || had[last] !== 0 || !changed.includes(last * N + DISC)) return true;

        // A pitch: every disc that lay on the mat, and then the pitched one, go through it again.
        const lying = [...Array(DISCS).keys()].filter(k => had[k] > OUT), frames = replay(lying.map(k => had[k]), s.counts[LAST_TARGET], s.counts[LAST_EXTRA] ?? 0);
        if (frames.length === 0) return true;
        const nodes = [...lying, last].map(k => r.pieces.get(k * N + DISC));
        // One that goes out darkens only when it has.
        const shade = on => nodes.forEach(e => e.node.getChildMeshes().filter(m => m.name === 'lafo-shade').forEach(m => m.setEnabled(on)));
        let shown = -1;
        const show = to => {
            for (let n = shown + 1; n <= to; n++) if (frames[n].some(d => d.hit)) { r.sfx('capture'); break; }
            shown = Math.max(shown, to);
            frames[to].forEach((d, k) => {
                const [x, z] = at(d.x, d.y);
                nodes[k].node.position.set(x, d.live ? 0 : -0.06, z);
            });
        };
        shade(false);
        show(0);
        r.sfx('land');
        r.tweens.add({
            // Its own owner, so that the next aim doesn't cut the slide short.
            owner: 'lafo', duration: frames.length * DT * 1000 * r.pace / 260, easing: t => t,
            update: t => show(Math.min(frames.length - 1, Math.floor(t * (frames.length - 1)))),
            done: () => { shade(true); nodes.forEach((e, k) => e.node.position.copyFrom(r.cellPos([...lying, last][k] * N + DISC))); },
        });
        return true;
    },
    mark(r, i) { if (isDisc(i)) r.ring(i, r.colours.valid, 0.98, 0.05); else r.dot(i, r.colours.valid, 0.1, 0.45); },
};
