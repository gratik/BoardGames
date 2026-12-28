// Kharbga: seven rows of seven holes in the sand, as for Yoté, with dark river pebbles against pale shells.
import { buildYote } from '../boards.js';

function pebble(f, parent, x, y, z, turn) {
    const s = f.B.MeshBuilder.CreateSphere('kharbga-pebble', { diameter: 0.52, segments: 14 }, f.scene);
    s.scaling.set(1.1, 0.62, 0.92);
    s.position.set(x, y, z); s.rotation.y = turn;
    s.material = f.mats.plastic('#3b4654', { gloss: 0.35 }); s.parent = parent;
}

function shell(f, parent, x, y, z, turn) {
    const s = f.B.MeshBuilder.CreateSphere('kharbga-shell', { diameter: 0.54, segments: 16 }, f.scene);
    s.scaling.set(1.12, 0.6, 0.86);
    s.position.set(x, y, z); s.rotation.y = turn;
    s.material = f.mats.plastic('#f6ead2', { gloss: 0.6 }); s.parent = parent;
    // The ribs of a cockle, fanning from its hinge.
    for (const k of [-2, -1, 0, 1, 2]) {
        const rib = f.B.MeshBuilder.CreateTorus('shell-rib', { diameter: 0.5 - Math.abs(k) * 0.035, thickness: 0.025, tessellation: 24 }, f.scene);
        rib.scaling.set(1.12, 1, 0.62); rib.rotation.set(Math.PI / 2 + k * 0.32, 0, 0);
        rib.material = f.mats.plastic('#c98f62', { gloss: 0.4 }); rib.parent = s; rib.scaling.y = 1;
    }
}

export default {
    movement: true,
    build: (B, scene, mats, state) => buildYote(B, scene, mats, state, state.size - 1),
    variant: (state, i) => i === 3 || i === 4 ? `h${state.counts[i] ?? 0}` : state.counts[i] ? 'offer' : '', // stones in hand, or one on the board
    piece(f, kind, owner, variant) {
        if (kind !== 'Pawn') return null;
        const root = f.root(`kharbga-${owner}-${variant}`), n = variant.startsWith('h') ? parseInt(variant.slice(1), 10) || 0 : 1;
        if (!n) return null;
        const one = owner === 1 ? pebble : shell;
        if (n === 1) one(f, root, 0, 0.15, 0, 0.4);
        // A heap: twelve below, eight on them, four on top.
        else for (let k = 0; k < n; k++) {
            const [layer, first, count] = k < 12 ? [0, 0, 12] : k < 20 ? [1, 12, 8] : [2, 20, 4];
            const a = (k - first) * Math.PI * 2 / count + layer * 0.4, d = [0.56, 0.36, 0.16][layer] * (layer === 0 && k % 3 === 0 ? 0.45 : 1);
            one(f, root, Math.cos(a) * d, 0.17 + layer * 0.27, Math.sin(a) * d, k * 1.7);
        }
        if (variant === 'offer') {
            const ring = f.B.MeshBuilder.CreateTorus('offer', { diameter: 0.72, thickness: 0.07 }, f.scene);
            ring.position.y = 0.1;
            ring.material = f.mats.plastic('#00bdb4');
            ring.parent = root;
        }
        return root;
    },
};
