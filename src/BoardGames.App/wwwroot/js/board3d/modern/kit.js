// Shared parts for the modern games: boards with a painted top, spots to click, cards, tiles and counters.

import { ease } from '../tween.js';

export const ROWS_DOWN = -Math.PI / 2; // the camera's side: the bottom of the board nearest the viewer
export const INK = '#2a2016';

/**
 * Starts a board: a wooden slab w × d with its top painted by draw(ctx, px, scale), where px(x, z) turns
 * board units into pixels. Returns the pieces of a buildBoard result plus spot(), which adds a cell.
 */
export function startBoard(B, scene, mats, { name, w, d, res = 96, wood = ['#6a4a2c', '#3a2614', 7], margin = 0.25, thick = 0.3, draw, beta = 0.7, gloss = 0.12 }) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const slab = B.MeshBuilder.CreateBox(`${name}-slab`, { width: w + margin * 2, height: thick, depth: d + margin * 2 }, scene);
    slab.position.y = -thick / 2 - 0.012;
    slab.material = mats.wood(`${name}-slab`, wood[0], wood[1], wood[2], 0.35);
    slab.receiveShadows = true; slab.isPickable = false; slab.parent = root;
    const top = B.MeshBuilder.CreateGround(`${name}-top`, { width: w, height: d }, scene);
    top.position.y = -0.006;
    top.material = mats.canvas(`${name}-top-${w}x${d}`, Math.round(w * res), Math.round(d * res), ctx => {
        draw(ctx, (x, z) => [(x + w / 2) * res, (d / 2 - z) * res], res);
    }, { gloss });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;
    const spot = (i, x, z, sw = 0.96, sd = sw, y = 0) => {
        const pick = B.MeshBuilder.CreateBox(`tile-${i}`, { width: sw, height: 0.05, depth: sd }, scene);
        pick.position.set(x, y - 0.025, z);
        pick.isVisible = false; pick.metadata = { cell: i }; pick.parent = root;
        cells.set(i, { pos: new B.Vector3(x, y, z), pick });
    };
    return { root, cells, spot, vertical: false, camera: { alpha: ROWS_DOWN, beta }, markerLift: 0.02 };
}

/** A rounded rectangle path. */
export function roundRect(ctx, x, y, w, h, r) {
    ctx.beginPath();
    ctx.moveTo(x + r, y);
    ctx.arcTo(x + w, y, x + w, y + h, r); ctx.arcTo(x + w, y + h, x, y + h, r);
    ctx.arcTo(x, y + h, x, y, r); ctx.arcTo(x, y, x + w, y, r);
    ctx.closePath();
}

/** Fills with a colour and a light speckle, the same every time. */
export function speckle(ctx, w, h, base, dark = 'rgba(0,0,0,0.07)', light = 'rgba(255,255,255,0.06)', n = 5000) {
    ctx.fillStyle = base; ctx.fillRect(0, 0, w, h);
    for (let k = 0; k < n; k++) { ctx.fillStyle = k % 2 ? dark : light; ctx.fillRect((k * 7919) % w, (k * 104729) % h, 3, 3); }
}

export function text(ctx, s, x, y, size, colour = INK, { font = 'Georgia, serif', weight = 700, align = 'center' } = {}) {
    ctx.fillStyle = colour; ctx.textAlign = align; ctx.textBaseline = 'middle';
    ctx.font = `${weight} ${size}px ${font}`;
    ctx.fillText(s, x, y);
}

/** Words wrapped into lines no wider than maxW, centred on x from y down; returns the y after the last. */
export function wrap(ctx, s, x, y, maxW, size, colour = INK, opts = {}) {
    ctx.font = `${opts.weight ?? 500} ${size}px ${opts.font ?? 'Georgia, serif'}`;
    let line = '';
    for (const word of String(s).split(' ')) {
        const next = line ? `${line} ${word}` : word;
        if (line && ctx.measureText(next).width > maxW) { text(ctx, line, x, y, size, colour, { weight: 500, ...opts }); y += size * 1.15; line = word; ctx.font = `${opts.weight ?? 500} ${size}px ${opts.font ?? 'Georgia, serif'}`; }
        else line = next;
    }
    if (line) { text(ctx, line, x, y, size, colour, { weight: 500, ...opts }); y += size * 1.15; }
    return y;
}

/**
 * A flat card or tile w × d × h with its face painted by draw(ctx, w, h) on a canvas, on a body of one
 * colour. key names the face, so equal ones share a texture.
 */
export function slab(f, key, { w, d, h = 0.05, body = '#f2ead8', res = 128, draw, gloss = 0.25, y = 0 }) {
    const B = f.B;
    const root = f.root(`slab-${key}`);
    const box = B.MeshBuilder.CreateBox('slab-body', { width: w, height: h, depth: d }, f.scene);
    box.position.y = h / 2 + y; box.material = f.mats.plastic(body, { gloss }); box.parent = root;
    if (draw) {
        const face = B.MeshBuilder.CreateGround('slab-face', { width: w * 0.985, height: d * 0.985 }, f.scene);
        face.position.y = h + 0.003 + y;
        face.material = f.mats.canvas(`slab-${key}`, Math.round(w * res), Math.round(d * res), draw, { gloss });
        face.parent = root;
    }
    return root;
}

/** Words lying flat on the table, on nothing. */
export function flatText(f, key, s, { w = 1.2, d = 0.6, size = 0.42, colour = INK, res = 128, weight = 800 }) {
    const root = f.root(`text-${key}`);
    const plane = f.B.MeshBuilder.CreateGround('flat-text', { width: w, height: d }, f.scene);
    plane.position.y = 0.006;
    plane.material = f.mats.canvas(`text-${key}-${s}-${colour}`, Math.round(w * res), Math.round(d * res), (ctx, cw, ch) => {
        ctx.clearRect(0, 0, cw, ch);
        text(ctx, s, cw / 2, ch / 2, size * res, colour, { weight });
    }, { alpha: true, gloss: 0.05, emissive: 0.2 });
    plane.parent = root;
    return root;
}

/** A player's plate: a tile in their colour with a big number and a small word under it. */
export function plate(f, owner, n, word, { w = 1.5, d = 0.8 } = {}) {
    const hex = f.ownerHex(owner);
    return slab(f, `plate-${owner}-${hex}-${n}-${word}-${w}`, {
        w, d, h: 0.07, body: hex, draw: (ctx, cw, ch) => {
            ctx.fillStyle = hex; ctx.fillRect(0, 0, cw, ch);
            ctx.fillStyle = 'rgba(0,0,0,0.22)'; roundRect(ctx, 5, 5, cw - 10, ch - 10, 12); ctx.fill();
            text(ctx, `${n}`, cw / 2, ch * (word ? 0.4 : 0.52), ch * 0.52, '#fff');
            if (word) text(ctx, word, cw / 2, ch * 0.8, ch * 0.2, 'rgba(255,255,255,0.92)', { weight: 600 });
        },
    });
}

/**
 * Swaps every changed cell's piece for its new look, without dropping it in or lifting it off. Returns
 * the changed cells as [cell, what was there, the new piece's entry], for the caller to animate.
 */
export function swapPieces(r, next) {
    const changed = [];
    for (const i of new Set([...r.pieces.keys(), ...next.keys()])) {
        const was = r.pieces.get(i), n = next.get(i);
        if (was?.key === n?.key) continue;
        r.pieces.delete(i);
        was?.node.dispose(false, false);
        changed.push([i, was, n ? r.spawn(i, n) : null]);
    }
    return changed;
}

/** Hops a node from one place to another (in its parent's space), then plays a sound. */
export function hop(r, node, from, to, { height = 0.5, delay = 0, sound = 'land', slow = 1.3 } = {}) {
    node.position.copyFrom(from);
    r.tweens.add({
        owner: 'piece', delay, duration: r.pace * slow, easing: ease.inOutCubic,
        update: t => {
            r.B.Vector3.LerpToRef(from, to, t, node.position);
            node.position.y += Math.sin(Math.PI * t) * height;
        },
        done: () => { node.position.copyFrom(to); if (sound) r.sfx(sound); },
    });
}

/**
 * A square board of rows × cols one-unit squares on a grid n wide, with letters along the bottom and
 * numbers up the side. fill(r, c) gives a square's colour; extra(ctx, px, res) paints over the top.
 */
export function squareBoard(B, scene, mats, { name, rows, cols, n, fill, line = 'rgba(0,0,0,0.25)', edge, ink = '#fff', wood, beta = 0.72, border = 0.7, extra, first = 0 }) {
    const w = cols + border, d = rows + border;
    const at = i => { const r = Math.floor(i / n) - first, c = i % n; return [c - (cols - 1) / 2, (rows - 1) / 2 - r]; };
    const board = startBoard(B, scene, mats, {
        name, w, d, wood, beta, draw: (ctx, px, res) => {
            speckle(ctx, w * res, d * res, edge);
            for (let r = 0; r < rows; r++) for (let c = 0; c < cols; c++) {
                const [x, y] = px(c - cols / 2, rows / 2 - r);
                ctx.fillStyle = fill(r, c); ctx.fillRect(x, y, res, res);
                ctx.strokeStyle = line; ctx.lineWidth = 2; ctx.strokeRect(x, y, res, res);
            }
            for (let c = 0; c < cols; c++) { const [x, y] = px(c - (cols - 1) / 2, -rows / 2 - border / 4); text(ctx, 'abcdefghij'[c], x, y, 22, ink); }
            for (let r = 0; r < rows; r++) { const [x, y] = px(-cols / 2 - border / 4, (rows - 1) / 2 - r); text(ctx, `${rows - r}`, x, y, 22, ink); }
            extra?.(ctx, px, res);
        },
    });
    for (let r = 0; r < rows; r++) for (let c = 0; c < cols; c++) { const i = (r + first) * n + c; board.spot(i, ...at(i)); }
    return board;
}

/** Where a seat (1, 2, 3…) sits, seen by the viewer: 0 near, 1 left, 2 far, 3 right. The module must say seats: true. */
export function sideOf(seat, state) {
    const n = state.players ?? 2, r = (seat - (state.viewer ?? 1) + n) % n;
    return n === 2 ? r * 2 : n === 3 ? [0, 1, 3][r] : r;
}

/** Turns a place worked out for the near side (x across, z negative) round to another side. */
export const turned = (side, x, z) => side === 0 ? [x, z] : side === 1 ? [z, -x] : side === 2 ? [-x, -z] : [-z, x];
/** How far a piece must turn to face the player on that side. */
export const facing = side => [0, Math.PI / 2, Math.PI, -Math.PI / 2][side];

/** The colour of a square card back or tile back: a plain pattern of diamonds. */
export function backPattern(ctx, w, h, base = '#2f4a6b', light = 'rgba(255,255,255,0.22)') {
    ctx.fillStyle = base; ctx.fillRect(0, 0, w, h);
    ctx.strokeStyle = light; ctx.lineWidth = Math.max(2, w / 50);
    const s = w / 6;
    for (let k = -h; k < w + h; k += s) { ctx.beginPath(); ctx.moveTo(k, 0); ctx.lineTo(k + h, h); ctx.moveTo(k, 0); ctx.lineTo(k - h, h); ctx.stroke(); }
    ctx.strokeRect(w * 0.05, h * 0.05, w * 0.9, h * 0.9);
}

/** Flies every new piece in from where one that looks the same (by keyOf) has just gone, or drops it from above. */
export function flyIn(r, changed, keyOf, { height = 0.8, sound = 'land', drop = 0.9, skip } = {}) {
    const gone = changed.filter(([, was, now]) => was && (!now || keyOf(now.variant) !== keyOf(was.variant)));
    let first = true;
    for (const [i, , now] of changed) {
        if (!now || skip?.(i, now)) continue;
        const k = gone.findIndex(([j, was]) => j !== i && keyOf(was.variant) === keyOf(now.variant)), end = r.cellPos(i).clone();
        const from = k >= 0 ? gone.splice(k, 1)[0] : null;
        hop(r, now.node, from ? r.cellPos(from[0]).clone() : end.add(new r.B.Vector3(0, drop, 0)), end, { height: from ? height : 0, sound: first ? sound : null });
        first = false;
    }
}
