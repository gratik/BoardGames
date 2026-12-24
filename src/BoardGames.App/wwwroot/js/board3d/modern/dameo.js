// Dameo: draughts on every square of the board. A cell's count of 1 marks a piece already jumped.
import { squareBoard } from './kit.js';

export default {
    build: (B, scene, mats) => squareBoard(B, scene, mats, {
        name: 'dameo', rows: 8, cols: 8, n: 9, edge: '#5a3522', ink: '#f0d9b0', wood: ['#5a3522', '#2f1a0e', 31],
        fill: (r, c) => (r + c) % 2 ? '#c89660' : '#dcb482',
    }),
    piece(f, kind, owner, variant) {
        const node = f.checker(owner, kind === 'King');
        if (variant === '1') { node.scaling.setAll(0.72); node.getChildMeshes().forEach(m => { m.visibility = 0.45; }); }
        return node;
    },
    variant: (state, i) => `${state.counts[i] ?? 0}`,
    lastMove: 'tile',
};
