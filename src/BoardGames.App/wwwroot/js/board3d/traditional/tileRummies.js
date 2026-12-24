// Okey and Remi pe tablă on the shared card table, with numbered tiles: the stock and the tile turned up in the
// middle, and each player's discards at their right hand, where the next player can reach them.
import { cardTable } from './cards.js';
import { band } from './trickGames.js';

const SPOTS = [[3.5, -2.55], [-3.1, -1.75], [-3.5, 2.55], [3.1, 1.75]]; // near, left, far, right
const discards = (k, state, trick) => { const yaw = trick(k, state)[2], p = yaw > 3 ? 2 : yaw > 1 ? 1 : yaw < -1 ? 3 : 0; return [...SPOTS[p], yaw]; };
const rack = { pack: 'Tiles', hand: 15, slots: 4, table: discards, mirror: true, stock: [-0.9, 0.1], turned: [1.25, 0.1] };

// A tea house: a green cloth, with tulips along the edge.
export const okey = cardTable({
    name: 'okey', ...rack, cloth: '#1c5b50', border: '#e0c27a', wood: ['#7a4a26', '#3d2210'],
    pattern: band(56, (ctx, k) => {
        ctx.fillStyle = k % 2 ? '#c8323c' : '#e0c27a'; ctx.beginPath(); ctx.moveTo(-9, -12); ctx.quadraticCurveTo(-12, 8, 0, 10); ctx.quadraticCurveTo(12, 8, 9, -12); ctx.lineTo(4, -4); ctx.lineTo(0, -14); ctx.lineTo(-4, -4); ctx.fill();
    }),
});

// Romania: red cross-stitch on a dark blue cloth.
export const remi = cardTable({
    name: 'remi', ...rack, cloth: '#24405e', border: '#f0e8d6', wood: ['#a67a46', '#5c3c1c'],
    pattern: band(50, (ctx, k) => {
        ctx.fillStyle = k % 2 ? '#d43a3a' : '#f0e8d6';
        for (const [x, y] of [[0, -2], [-1, -1], [1, -1], [-2, 0], [0, 0], [2, 0], [-1, 1], [1, 1], [0, 2]]) ctx.fillRect(x * 7 - 3, y * 7 - 3, 6, 6);
    }),
});
