// Arimaa: animals as counters, taller and wider the stronger they are, on a board with four pits.
import { squareBoard, roundRect } from './kit.js';

const FACES = ['', '🐇', '🐈', '🐕', '🐎', '🐫', '🐘'];
const isTrap = (r, c) => (r === 2 || r === 5) && (c === 2 || c === 5);

function piece(f, kind, owner, variant) {
    const n = +variant, root = f.root(`animal-${owner}-${n}`), hex = f.ownerHex(owner);
    const r = 0.29 + n * 0.018, h = 0.08 + n * 0.055, mat = f.mats.plastic(hex, { gloss: 0.6 });
    f.lathe('counter', [[0, 0], [r, 0], [r + 0.02, 0.02], [r + 0.02, h - 0.02], [r, h], [0, h]], mat, root);
    const face = f.B.MeshBuilder.CreateGround('animal', { width: r * 1.92, height: r * 1.92 }, f.scene);
    face.position.y = h + 0.003; face.parent = root;
    face.material = f.mats.canvas(`animal-${n}`, 160, 160, (ctx, w) => {
        ctx.clearRect(0, 0, w, w);
        ctx.fillStyle = '#f8f1de'; ctx.beginPath(); ctx.arc(w / 2, w / 2, w * 0.47, 0, 7); ctx.fill();
        ctx.font = `${w * 0.62}px "Noto Color Emoji", "Apple Color Emoji", "Segoe UI Emoji", sans-serif`;
        ctx.fillStyle = '#2a2016'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
        ctx.fillText(FACES[n], w / 2, w * 0.53);
    }, { alpha: true, gloss: 0.3 });
    return root;
}

export default {
    build: (B, scene, mats) => squareBoard(B, scene, mats, {
        name: 'arimaa', rows: 8, cols: 8, n: 9, edge: '#3d4a2e', ink: '#e8e2c4', wood: ['#4b3a26', '#271a0e', 17],
        fill: (r, c) => isTrap(r, c) ? '#4a3524' : (r + c) % 2 ? '#c9b98a' : '#d6c89c', line: 'rgba(70,55,25,0.4)',
        extra: (ctx, px, res) => {
            for (const r of [2, 5]) for (const c of [2, 5]) { // the pits
                const [x, y] = px(c - 4, 4 - r);
                const g = ctx.createRadialGradient(x + res / 2, y + res / 2, res * 0.1, x + res / 2, y + res / 2, res * 0.6);
                g.addColorStop(0, '#120b06'); g.addColorStop(1, '#5b412b');
                roundRect(ctx, x + 6, y + 6, res - 12, res - 12, 14); ctx.fillStyle = g; ctx.fill();
            }
        },
    }),
    piece,
    variant: (state, i) => `${state.counts[i] ?? 0}`,
    lastMove: 'tile',
};
