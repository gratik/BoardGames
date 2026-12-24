// Highstead: a 5×5 hilltop where houses grow storey by storey under the builders' feet.
import { startBoard, speckle, text, swapPieces, hop } from './kit.js';

const xz = i => [(i % 6) - 2, 2 - Math.floor(i / 6)];
const STOREY = [[0.9, 0.34, '#e9dcc3'], [0.76, 0.3, '#e2cfae'], [0.6, 0.26, '#d8bf98']];
/** The storeys in a count: 4 is three with a roof, 5 to 7 are none to two with a roof (the roofer's). */
const storeys = n => n > 4 ? n - 5 : Math.min(3, n);
/** How high the top of a building n storeys tall is. */
const top = n => STOREY.slice(0, storeys(n)).reduce((y, s) => y + s[1], 0);

function build(B, scene, mats) {
    const board = startBoard(B, scene, mats, {
        name: 'highstead', w: 5.7, d: 5.7, wood: ['#8d8f86', '#5e6159', 41], thick: 0.55, beta: 0.82,
        draw: (ctx, px, res) => {
            const w = 5.7 * res;
            speckle(ctx, w, w, '#7fa35c');
            for (let r = 0; r < 5; r++) for (let c = 0; c < 5; c++) {
                const [x, y] = px(c - 2, 2 - r);
                ctx.fillStyle = (r + c) % 2 ? '#a7bf7d' : '#97b26d';
                ctx.fillRect(x - 0.47 * res, y - 0.47 * res, 0.94 * res, 0.94 * res);
                ctx.strokeStyle = 'rgba(60, 80, 40, 0.55)'; ctx.lineWidth = 3; ctx.strokeRect(x - 0.47 * res, y - 0.47 * res, 0.94 * res, 0.94 * res);
            }
            for (let k = 0; k < 5; k++) {
                const [x, y] = px(k - 2, -2.67), [x2, y2] = px(-2.67, k - 2);
                text(ctx, 'abcde'[k], x, y, 20, '#2e3d1c'); text(ctx, `${k + 1}`, x2, y2, 20, '#2e3d1c');
            }
        },
    });
    for (let r = 0; r < 5; r++) for (let c = 0; c < 5; c++) { const i = r * 6 + c; board.spot(i, ...xz(i)); }
    return board;
}

/** The building n storeys tall (4 = roofed), with a builder on top if there is one. */
function piece(f, kind, owner, variant) {
    const B = f.B, [n, worker] = variant.split('|').map(Number);
    const root = f.root(`highstead-${variant}`);
    let y = 0;
    STOREY.slice(0, storeys(n)).forEach(([w, h, hex], k) => {
        const wall = B.MeshBuilder.CreateBox('house', { size: 1, width: w, height: h, depth: w }, f.scene);
        wall.position.y = y + h / 2; wall.parent = root;
        wall.material = f.mats.canvas(`house-${k}`, 256, 128, (ctx, cw, ch) => {
            speckle(ctx, cw, ch, hex, 'rgba(120,90,50,0.08)', 'rgba(255,255,255,0.12)', 1200);
            ctx.fillStyle = '#8a6a48'; ctx.fillRect(0, ch - 10, cw, 10);
            for (let q = 0; q < 3; q++) {
                const x = cw * (q + 0.5) / 3;
                ctx.fillStyle = q === 1 && k === 0 ? '#6b4428' : '#5a7d92';
                if (q === 1 && k === 0) ctx.fillRect(x - 15, 44, 30, 74); else { ctx.fillRect(x - 14, 36, 28, 44); ctx.strokeStyle = '#fff8e6'; ctx.lineWidth = 5; ctx.strokeRect(x - 14, 36, 28, 44); }
            }
        }, { gloss: 0.1 });
        const ledge = B.MeshBuilder.CreateBox('ledge', { width: w + 0.03, height: 0.03, depth: w + 0.03 }, f.scene);
        ledge.position.y = y + h - 0.013; ledge.material = f.mats.plastic('#b9a27a', { gloss: 0.15 }); ledge.parent = root;
        y += h;
    });
    if (n >= 4) {
        const roof = B.MeshBuilder.CreateCylinder('roof', { diameterTop: 0, diameterBottom: 0.86, height: 0.42, tessellation: 4 }, f.scene);
        roof.rotation.y = Math.PI / 4; roof.position.y = y + 0.21;
        roof.material = f.mats.plastic('#a8442f', { gloss: 0.3 }); roof.parent = root;
    }
    if (worker) {
        const man = f.root('builder'); man.parent = root; man.position.y = y; man.scaling.setAll(0.95);
        f.chessBody('Pawn', man, f.mats.plastic(f.ownerHex(owner), { gloss: 0.6 }), owner);
        const hat = B.MeshBuilder.CreateSphere('hard-hat', { diameter: 0.32, slice: 0.5, segments: 16 }, f.scene);
        hat.position.y = 0.6; hat.material = f.mats.plastic('#f2c230', { gloss: 0.7 }); hat.parent = man;
        const brim = B.MeshBuilder.CreateCylinder('hat-brim', { diameter: 0.38, height: 0.02 }, f.scene);
        brim.position.y = 0.6; brim.material = hat.material; brim.parent = man;
    }
    return root;
}

/** Builders hop from roof to roof (two of them, when one is pushed or swapped); a new storey settles into place. */
function sync(r, state, next) {
    const changed = swapPieces(r, next), who = e => e?.variant.endsWith('|1') ? e.owner : 0;
    let moved = false;
    for (const [i, was, now] of changed) {
        if (!who(now) || who(was) === who(now)) continue;
        const man = now.node.getChildTransformNodes(true).find(n => n.name.includes('builder'));
        if (!man) continue;
        moved = true;
        const from = changed.find(([, before, after]) => who(before) === who(now) && who(after) !== who(now));
        const end = man.position.clone();
        const start = from ? r.cellPos(from[0]).subtract(r.cellPos(i)).add(new r.B.Vector3(0, top(parseInt(from[1].variant, 10)), 0)) : end.add(new r.B.Vector3(0, 1.4, 0));
        hop(r, man, start, end, { height: from ? 0.45 : 0 });
    }
    if (!moved) for (const [i, , now] of changed) {
        if (!now) continue;
        const end = r.cellPos(i);
        hop(r, now.node, end.add(new r.B.Vector3(0, 0.35, 0)), end, { height: 0 });
    }
    return true;
}

export default {
    build, piece, sync,
    variant: (state, i, p) => `${state.counts[i] ?? 0}|${p === 'Pawn' ? 1 : 0}`,
    /** Rings float at the height of the roof they are on. */
    mark(r, i, state) {
        const y = top(state.counts[i] ?? 0), building = [2, 4, 5, 7].includes(state.counts[33] ?? 0); // the steps that build
        const ring = r.ring(i, building ? '#f2c230' : r.colours.valid, 0.62, 0.05, true);
        ring.position.y += y;
    },
};
