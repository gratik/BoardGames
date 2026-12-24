// Zamma: 9×9 points on a sheet of tooled red leather, short dark pegs against pale camel-bone buttons.
import { alquerque } from '../boards.js';
import { startBoard, speckle } from '../modern/kit.js';

/** The grid is one wider than the points: 9×9 of them, or 5×5 set further apart. */
const gapOf = size => size === 6 ? 1.5 : 0.92;
const place = (p, size) => { const mid = size / 2 - 1; return [((p % size) - mid) * gapOf(size), (mid + 1 - Math.floor(p / size)) * gapOf(size)]; };

function build(B, scene, mats, state) {
    const size = state.size, xz = p => place(p, size);
    const W = size === 6 ? 7.9 : 9.1, { points, lines } = alquerque(size - 1, size, 1);
    const board = startBoard(B, scene, mats, {
        name: `zamma-${size}`, w: W, d: W, wood: ['#4a2a18', '#26130a', 1311], thick: 0.26, beta: 0.72, gloss: 0.18, res: 110,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, W * res, '#9c3f27', 'rgba(50,10,0,0.10)', 'rgba(255,190,140,0.07)', 14000);
            // A tooled border of triangles, as on Mauritanian cushions.
            const n = 26, q = W * res / n;
            for (let k = 0; k < n; k++) for (const side of [0, 1, 2, 3]) {
                ctx.save(); ctx.translate(W * res / 2, W * res / 2); ctx.rotate(side * Math.PI / 2); ctx.translate(-W * res / 2, -W * res / 2);
                ctx.fillStyle = k % 2 ? '#e3c48c' : '#1f4a40';
                ctx.beginPath(); ctx.moveTo(k * q, 4); ctx.lineTo((k + 1) * q, 4); ctx.lineTo((k + 0.5) * q, q * 0.85); ctx.fill();
                ctx.restore();
            }
            for (const [width, colour] of [[7, 'rgba(40, 8, 0, 0.55)'], [4, '#f0d9ac']]) {
                ctx.strokeStyle = colour; ctx.lineWidth = width; ctx.lineCap = 'round';
                for (const [a, b] of lines) { ctx.beginPath(); ctx.moveTo(...px(...xz(a))); ctx.lineTo(...px(...xz(b))); ctx.stroke(); }
            }
            ctx.fillStyle = '#f0d9ac';
            for (const p of points) { ctx.beginPath(); ctx.arc(...px(...xz(p)), 9, 0, Math.PI * 2); ctx.fill(); }
        },
    });
    for (const p of points) board.spot(p, ...xz(p), gapOf(size) * 0.96);
    return board;
}

export default {
    build, movement: true,
    variant: (state, i) => state.counts[i] === 1 && i >= state.size ? 'taken' : '', // jumped, but not lifted yet
    piece(f, kind, owner, variant) {
        if (kind !== 'Pawn' && kind !== 'King') return null;
        const root = f.root(`zamma-${owner}-${kind}`), king = kind === 'King';
        const mat = owner === 1 ? f.mats.wood('zamma-peg', '#3c2415', '#160b05', 1313, 0.5) : f.mats.plastic('#efe6d0', { gloss: 0.45 });
        const tall = king ? 0.62 : 0.34;
        f.lathe('zamma', owner === 1
            ? [[0, 0], [0.25, 0], [0.25, 0.05], [0.15, 0.09], [0.13, tall - 0.08], [0.18, tall - 0.04], [0.14, tall], [0, tall + 0.02]]
            : [[0, 0], [0.24, 0], [0.31, 0.07], [0.31, 0.13], [0.22, 0.2], [king ? 0.15 : 0.08, 0.22], ...(king ? [[0.13, 0.44], [0.2, 0.5], [0.12, 0.6]] : []), [0, king ? 0.62 : 0.22]], mat, root);
        if (king) {
            const ring = f.B.MeshBuilder.CreateTorus('mullah-ring', { diameter: 0.42, thickness: 0.07, tessellation: 28 }, f.scene);
            ring.position.y = 0.24; ring.material = f.mats.metal('#e8b931'); ring.parent = root;
        }
        if (variant === 'taken') { const lying = f.root('zamma-taken'); root.parent = lying; root.rotation.z = Math.PI / 2; root.position.set(0.15, 0.2, 0); return lying; }
        return root;
    },
};
