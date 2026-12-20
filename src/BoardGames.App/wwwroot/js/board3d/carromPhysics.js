// Carrom's physics, a line-for-line copy of Core/Services/CarromPhysics.cs: keep the two in step.
// Only + − × ÷ and square roots, in the same order, so a shot replayed here ends exactly where the
// server says it did. Millimetres and seconds; the board's centre is (0, 0), +y towards Black.

export const CARROM = {
    half: 370, coinR: 15.1, strikerR: 20.65, coinM: 5.5, strikerM: 15,
    pocketR: 22.25, pocketC: 347.75, decel: 1200, dt: 0.002, discBounce: 0.9, wallBounce: 0.75, maxSteps: 15000,
    speeds: [700, 1100, 1600, 2300, 3200],
    // As CarromRules: the cells and how positions are kept.
    size: 28, coins: 19, queen: 18, pocketed: 100000000,
    coinCell: k => k * 28 + 25, strikerCell: 19 * 28 + 25, state: k => k * 28 + 26,
    decodePos: c => ({ x: (Math.floor(c / 10000) - 4000) / 10, y: (c % 10000 - 4000) / 10 }),
    decodeAim: c => { if (!c) return null; c -= 1; return { x: Math.floor(c / 10000) - 5000, y: c % 10000 - 5000 }; },
};
CARROM.pockets = [[-CARROM.pocketC, -CARROM.pocketC], [CARROM.pocketC, -CARROM.pocketC], [-CARROM.pocketC, CARROM.pocketC], [CARROM.pocketC, CARROM.pocketC]];
CARROM.aimCell = CARROM.state(1);
CARROM.shotCell = CARROM.state(2);
CARROM.shotStrikerCell = CARROM.state(3);
CARROM.shotTargetCell = CARROM.state(4);
CARROM.shotPowerCell = CARROM.state(5);

export function launch(striker, tx, ty, power) {
    const dx = tx - striker.x, dy = ty - striker.y;
    const len = Math.sqrt(dx * dx + dy * dy);
    const speed = CARROM.speeds[Math.max(1, Math.min(5, power)) - 1];
    if (len <= 0) return;
    striker.vx = speed * dx / len;
    striker.vy = speed * dy / len;
}

/** One step; false once nothing is moving. */
export function step(discs, n) {
    const C = CARROM;
    let moving = false;
    const slow = C.decel * C.dt;
    for (const d of discs) {
        if (!d.live) continue;
        const speed = Math.sqrt(d.vx * d.vx + d.vy * d.vy);
        if (speed <= 0) continue;
        moving = true;
        const next = speed - slow;
        if (next <= 0) { d.vx = 0; d.vy = 0; continue; }
        const f = next / speed;
        d.vx = d.vx * f;
        d.vy = d.vy * f;
        d.x = d.x + d.vx * C.dt;
        d.y = d.y + d.vy * C.dt;
    }
    if (!moving) return false;

    for (const d of discs) {
        if (!d.live) continue;
        for (let p = 0; p < 4; p++) {
            const px = d.x - C.pockets[p][0], py = d.y - C.pockets[p][1];
            if (px * px + py * py < C.pocketR * C.pocketR) {
                d.live = false; d.pocket = p; d.pocketedAt = n;
                d.x = C.pockets[p][0]; d.y = C.pockets[p][1]; d.vx = 0; d.vy = 0;
                break;
            }
        }
        if (!d.live) continue;
        const lo = -C.half + d.r, hi = C.half - d.r;
        if (d.x < lo) { d.x = lo + lo - d.x; d.vx = -d.vx * C.wallBounce; }
        else if (d.x > hi) { d.x = hi + hi - d.x; d.vx = -d.vx * C.wallBounce; }
        if (d.y < lo) { d.y = lo + lo - d.y; d.vy = -d.vy * C.wallBounce; }
        else if (d.y > hi) { d.y = hi + hi - d.y; d.vy = -d.vy * C.wallBounce; }
    }

    for (let i = 0; i < discs.length; i++) {
        const a = discs[i];
        if (!a.live) continue;
        for (let j = i + 1; j < discs.length; j++) {
            const b = discs[j];
            if (!b.live) continue;
            const dx = b.x - a.x, dy = b.y - a.y;
            const rr = a.r + b.r;
            const d2 = dx * dx + dy * dy;
            if (d2 >= rr * rr || d2 <= 0) continue;
            const dist = Math.sqrt(d2);
            const nx = dx / dist, ny = dy / dist;
            const rel = (a.vx - b.vx) * nx + (a.vy - b.vy) * ny;
            const total = a.m + b.m;
            if (rel > 0) {
                const impulse = (1 + C.discBounce) * rel / (1 / a.m + 1 / b.m);
                a.vx = a.vx - impulse / a.m * nx; a.vy = a.vy - impulse / a.m * ny;
                b.vx = b.vx + impulse / b.m * nx; b.vy = b.vy + impulse / b.m * ny;
            }
            const push = rr - dist;
            a.x = a.x - nx * push * b.m / total; a.y = a.y - ny * push * b.m / total;
            b.x = b.x + nx * push * a.m / total; b.y = b.y + ny * push * a.m / total;
        }
    }
    return true;
}

/**
 * Replays the last shot from the counts before it: every `every` steps, each disc's position (and
 * whether it has dropped). Returns { frames, cells } where cells[k] is the cell of disc k (the
 * striker last), or null when there's nothing to replay.
 */
export function replay(before, after, every = 8) {
    const C = CARROM;
    const discs = [], cells = [];
    for (let k = 0; k < C.coins; k++) {
        const c = before[C.coinCell(k)] ?? 0;
        if (!c || c >= C.pocketed) continue;
        const p = C.decodePos(c);
        discs.push({ x: p.x, y: p.y, vx: 0, vy: 0, r: C.coinR, m: C.coinM, live: true, pocket: -1 });
        cells.push(C.coinCell(k));
    }
    const s = C.decodePos(after[C.shotStrikerCell] ?? 0);
    const t = C.decodeAim(after[C.shotTargetCell] ?? 0);
    if (!t) return null;
    const striker = { x: s.x, y: s.y, vx: 0, vy: 0, r: C.strikerR, m: C.strikerM, live: true, pocket: -1 };
    discs.push(striker);
    cells.push(C.strikerCell);
    launch(striker, t.x, t.y, after[C.shotPowerCell] ?? 3);
    const snap = () => discs.map(d => ({ x: d.x, y: d.y, live: d.live }));
    const frames = [snap()];
    for (let n = 0; n < C.maxSteps; n++) {
        if (!step(discs, n)) break;
        if (n % every === every - 1) frames.push(snap());
    }
    frames.push(snap());
    return { frames, cells };
}

/** Where the striker would first touch a disc going straight from (sx, sy) towards (tx, ty), or reach a cushion. */
export function firstContact(sx, sy, tx, ty, coins) {
    const C = CARROM;
    const dx = tx - sx, dy = ty - sy, len = Math.sqrt(dx * dx + dy * dy);
    if (len <= 0) return null;
    const ux = dx / len, uy = dy / len;
    let best = Infinity, hit = null;
    for (const c of coins) {
        const fx = c.x - sx, fy = c.y - sy, along = fx * ux + fy * uy;
        if (along <= 0) continue;
        const perp2 = fx * fx + fy * fy - along * along, rr = (C.coinR + C.strikerR) ** 2;
        if (perp2 > rr) continue;
        const d = along - Math.sqrt(rr - perp2);
        if (d < best) { best = d; hit = c; }
    }
    const lim = C.half - C.strikerR;
    let wall = Infinity;
    for (const [v, u] of [[sx, ux], [sy, uy]]) {
        if (u > 0) wall = Math.min(wall, (lim - v) / u);
        if (u < 0) wall = Math.min(wall, (-lim - v) / u);
    }
    if (wall < best) { best = wall; hit = null; }
    return { x: sx + ux * best, y: sy + uy * best, coin: hit, ux, uy };
}
