// Shared parts for the childhood toys (marbles, sticks, the shark and the donkey): solid shapes and moves through the air.

import { ease } from '../tween.js';
import { text } from './kit.js';

/** Shape builders bound to one parent and one factory-like { B, scene, mats }. All return the mesh. */
export function shapes({ B, scene, mats }, parent) {
    const put = (m, mat, [x, y, z] = [0, 0, 0], [rx, ry, rz] = [0, 0, 0]) => {
        m.position.set(x, y, z); m.rotation.set(rx, ry, rz);
        m.material = typeof mat === 'string' ? mats.plastic(mat, { gloss: 0.4 }) : mat; m.parent = parent;
        return m;
    };
    return {
        box: (w, h, d, mat, at, turn) => put(B.MeshBuilder.CreateBox('toy-box', { width: w, height: h, depth: d }, scene), mat, at, turn),
        ball: (d, mat, at, scale) => { const m = put(B.MeshBuilder.CreateSphere('toy-ball', { diameter: d, segments: 20 }, scene), mat, at); if (scale) m.scaling.set(...scale); return m; },
        rod: (r, h, mat, at, turn, r2 = r) => put(B.MeshBuilder.CreateCylinder('toy-rod', { diameterBottom: r * 2, diameterTop: r2 * 2, height: h, tessellation: 24 }, scene), mat, at, turn),
        ring: (d, thick, mat, at, turn) => put(B.MeshBuilder.CreateTorus('toy-ring', { diameter: d, thickness: thick, tessellation: 32 }, scene), mat, at, turn),
        tube: (pts, r, mat) => put(B.MeshBuilder.CreateTube('toy-tube', { path: pts.map(p => new B.Vector3(...p)), radius: r, tessellation: 12, cap: B.Mesh.CAP_ALL }, scene), mat),
        flat: (w, d, mat, at, turn) => put(B.MeshBuilder.CreateGround('toy-flat', { width: w, height: d }, scene), mat, at, turn),
    };
}

/** A round tag with a number that always faces the viewer. */
export function tag(f, n, y, parent, size = 0.3) {
    const m = f.B.MeshBuilder.CreatePlane('toy-tag', { size }, f.scene);
    m.material = f.mats.canvas(`toy-tag-${n}`, 96, 96, ctx => {
        ctx.clearRect(0, 0, 96, 96);
        ctx.fillStyle = '#fffbe8'; ctx.beginPath(); ctx.arc(48, 48, 44, 0, 7); ctx.fill();
        ctx.strokeStyle = '#3a2a16'; ctx.lineWidth = 5; ctx.stroke();
        text(ctx, `${n}`, 48, 51, 58, '#2a1c10');
    }, { alpha: true, gloss: 0, emissive: 0.45 });
    m.billboardMode = 7; m.position.y = y; m.parent = parent; m.renderingGroupId = 1;
    return m;
}

/** Moves an entry's node through a list of points, with a hop of the given height on each leg; calls done at the end. */
export function fly(r, entry, from, to, { height = 0.6, delay = 0, slow = 1.5, spin = 0, sound = 'land', easing = ease.inOutCubic, done } = {}) {
    const node = entry.node ?? entry, a = from.clone(), b = to.clone();
    const end = () => { node.position.copyFrom(b); if (spin) node.rotation.x = 0; entry.animating = false; if (sound) r.sfx(sound); done?.(); };
    if (!r.gfx.animations) { end(); return; }
    entry.animating = true;
    node.position.copyFrom(a);
    r.tweens.add({
        owner: 'piece', delay, duration: Math.max(140, r.pace * slow), easing,
        update: t => { r.B.Vector3.LerpToRef(a, b, t, node.position); node.position.y += Math.sin(Math.PI * t) * height; if (spin) node.rotation.x = spin * t; },
        done: end,
    });
}

/** Drops a marble (or anything) from one height to another, gathering speed, then throws it away unless told to keep it. */
export function drop(r, entry, from, to, { delay = 0, time = 380, sound = 'seed', keep = true } = {}) {
    fly(r, entry, from, to, { delay, height: 0, slow: time / Math.max(1, r.pace), sound, easing: ease.inCubic, done: keep ? null : () => (entry.node ?? entry).dispose(false, false) });
}

/** A piece that is only there to be watched: made by the game's own factory, thrown away by whoever moves it. */
export function extra(r, piece, owner, variant, at) {
    const node = r.factory.create(r.state.game, piece, owner, variant);
    if (!node) return null;
    node.position.copyFrom(at);
    node.getChildMeshes().forEach(m => { m.isPickable = false; });
    node.parent = r.markerless ??= new r.B.TransformNode('toy-extras', r.scene);
    return node;
}

/**
 * The cell whose drawn points lie nearest the pointer, or -1 if none is near: so a thin or half-hidden thing can be
 * picked by pointing roughly at it. spots: [cell, points in the board's space, how much nearer to count it (pixels)]; within: how near will do.
 */
export function nearest(r, spots, within) {
    const { B, scene } = r, engine = scene.getEngine(), k = engine.getHardwareScalingLevel(), m = scene.getTransformMatrix();
    const port = scene.activeCamera.viewport.toGlobal(engine.getRenderWidth(), engine.getRenderHeight()), one = B.Matrix.Identity();
    const flat = v => { const p = B.Vector3.Project(v, one, m, port); return [p.x * k, p.y * k]; };
    const x = scene.pointerX, y = scene.pointerY, reach = within ?? (window.matchMedia?.('(pointer: coarse)').matches ? 48 : 44);
    let best = -1, least = reach;
    for (const [cell, points, bonus = 0] of spots) {
        const at = points.map(flat);
        for (let i = 0; i < at.length; i++) {
            // To the line between one point and the next, or to the point itself if there is only one.
            const [ax, ay] = at[i], [bx, by] = at[i + 1] ?? at[i];
            if (i > 0 && i === at.length - 1) break;
            const dx = bx - ax, dy = by - ay, long = dx * dx + dy * dy;
            const t = long ? Math.max(0, Math.min(1, ((x - ax) * dx + (y - ay) * dy) / long)) : 0;
            const d = Math.hypot(x - ax - dx * t, y - ay - dy * t) - bonus;
            if (d < least) { least = d; best = cell; }
        }
    }
    return best;
}

/** Makes the piece under the pointer a little larger, and puts the one before it back. */
export function swell(r, cell, by = 1.18) {
    if (r._swollen && !r._swollen.isDisposed()) r._swollen.scaling.setAll(1);
    const e = cell >= 0 && r.clickable.has(cell) ? r.pieces.get(cell) : null;
    r._swollen = e?.node ?? null;
    e?.node.scaling.setAll(by);
}

/** The cell of the piece drawn right under the pointer, if it is one of those that count, or -1. */
export function underPointer(r, counts) {
    const hit = r.scene.pick(r.scene.pointerX, r.scene.pointerY, m => m.isPickable && m.isEnabled() && counts(m.metadata?.pieceRoot?.metadata?.cell ?? -1));
    return hit?.hit ? hit.pickedMesh.metadata.pieceRoot.metadata.cell : -1;
}
