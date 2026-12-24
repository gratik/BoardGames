// Dara: five rows of six holes in the sand, as for Yoté, with doum-palm nuts against peeled sticks.
import { buildYote } from '../boards.js';

function nut(f, parent, x, y, z, turn) {
    const s = f.B.MeshBuilder.CreateSphere('doum-nut', { diameter: 0.46, segments: 14 }, f.scene);
    s.scaling.set(1.05, 0.86, 0.95);
    s.position.set(x, y, z); s.rotation.y = turn;
    s.material = f.mats.wood('doum-nut', '#7a3a1c', '#40180a', 1301, 0.6); s.parent = parent;
    const cap = f.B.MeshBuilder.CreateCylinder('nut-cap', { diameterTop: 0.08, diameterBottom: 0.18, height: 0.06 }, f.scene);
    cap.position.set(x, y + 0.19, z); cap.material = f.mats.plastic('#d9b98a', { gloss: 0.1 }); cap.parent = parent;
}

function stick(f, parent, x, y, z, turn) {
    const s = f.B.MeshBuilder.CreateCylinder('peeled-stick', { diameter: 0.15, height: 0.68, tessellation: 10 }, f.scene);
    s.rotation.set(0, turn, Math.PI / 2); s.position.set(x, y, z);
    s.material = f.mats.wood('peeled-stick', '#f0e0bc', '#cdb283', 1303, 0.35); s.parent = parent;
}

export default {
    movement: true,
    build: buildYote,
    variant: (state, i) => i === 3 || i === 4 ? `h${state.counts[i] ?? 0}` : '', // pieces in hand, or one on the board
    piece(f, kind, owner, variant) {
        if (kind !== 'Pawn') return null;
        const root = f.root(`dara-${owner}-${variant}`), n = variant ? parseInt(variant.slice(1), 10) || 0 : 1;
        if (!n) return null;
        for (let k = 0; k < n; k++) {
            if (owner === 1) {
                if (n === 1) { nut(f, root, 0, 0.17, 0, 0); continue; }
                const a = k * 2.4, d = 0.25 * Math.sqrt(k % 7);
                nut(f, root, Math.cos(a) * d * 1.4, 0.2 + (k < 7 ? 0 : 0.34), Math.sin(a) * d * 1.4, k);
            } else if (n === 1) stick(f, root, 0, 0.08, 0, 0.6);
            else stick(f, root, 0, 0.08 + Math.floor(k / 4) * 0.14, (k % 4 - 1.5) * 0.17, k % 8 < 4 ? 0.1 : -0.15);
        }
        return root;
    },
};
