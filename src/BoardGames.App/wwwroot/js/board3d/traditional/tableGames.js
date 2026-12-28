// The fishing, beating and climbing games on the shared card table: here the cards in the middle lie in rows,
// pairs or fans rather than a card a seat.
import { cardTable } from './cards.js';
import { band } from './trickGames.js';

/** Cards lying loose: seven to a row, filled from the middle, the later rows between the first ones. */
const loose = rows => k => {
    const row = Math.floor(k / 7), c = k % 7;
    return [(c % 2 ? -1 : 1) * Math.ceil(c / 2) * 1.16 + (row > 2 ? 0.58 : 0), rows[Math.min(row, 3)], 0, row > 2 ? 0.05 : 0];
};
const fishing = { perRow: 4, slots: 25, table: loose([-0.2, 1.45, -1.85, 0.6]), stock: [-4.6, 1.25] };
/** One long row, which the C# side fills from its middle. */
const row = k => [(k - 9.5) * 0.5, 0.1, 0, k * 0.004];
const climbing = { slots: 20, table: row };

const dots = (colours, r, step) => band(step, (ctx, k) => { ctx.fillStyle = colours[k % colours.length]; ctx.beginPath(); ctx.arc(0, 0, r, 0, 7); ctx.fill(); });

/** Three cards each, or in Scopone the whole pack at once. */
const scopone = state => (state.variant ?? 0) >= 5;
const scopaHand = state => scopone(state) ? { 4: 10, 3: 13 }[state.players] ?? 20 : 3;

// Naples: a warm wine red with a wave along the edge.
export const scopa = cardTable({
    name: 'scopa', pack: 'Latin', mirror: true, cloth: '#7c2f2a', border: '#f0dfb4', wood: ['#8a5a30', '#4a2c14'], ...fishing, hand: scopaHand, perRow: state => scopone(state) ? 10 : 4,
    pattern: band(48, ctx => { ctx.strokeStyle = 'rgba(240, 223, 180, 0.8)'; ctx.lineWidth = 5; ctx.beginPath(); ctx.arc(-12, 0, 12, Math.PI, 0); ctx.arc(12, 0, 12, Math.PI, 0, true); ctx.stroke(); }),
});

// Tunis: the blue and white of Sidi Bou Said.
export const chkobba = cardTable({
    name: 'chkobba', hand: 3, mirror: true, cloth: '#2a6496', border: '#f4f1e6', wood: ['#7fb0d0', '#3d6c8c'], ...fishing,
    pattern: band(52, (ctx, k) => { ctx.fillStyle = '#f4f1e6'; ctx.rotate(Math.PI / 4); ctx.fillRect(-12, -12, 24, 24); ctx.fillStyle = k % 2 ? '#2a6496' : '#d9a520'; ctx.fillRect(-6, -6, 12, 12); }),
});

// Samoa and the drawing rooms: green, with a siapo (bark cloth) edge. Builds lie fanned behind the loose cards.
export const casino = cardTable({
    name: 'casino', hand: 4, cloth: '#2f5d46', border: '#e6d2a6', wood: ['#8b5e34', '#3f2814'], ...fishing, slots: 40,
    table: k => k < 25 ? loose([-0.2, -1.85, -1.0, -1.0])(k) : [-2.9 + Math.floor((k - 25) / 5) * 2.7 + (k % 5) * 0.4, 1.5, 0, 0.02 + (k % 5) * 0.012],
    pattern: band(46, (ctx, k) => { ctx.fillStyle = k % 2 ? '#6b3a1c' : '#d8b67c'; for (let p = 0; p < 4; p++) { ctx.save(); ctx.rotate(p * Math.PI / 2); ctx.beginPath(); ctx.moveTo(0, 0); ctx.lineTo(7, -14); ctx.lineTo(-7, -14); ctx.fill(); ctx.restore(); } }),
});

// Laos: deep red with a gold chain of leaves. The turned card lies by the pile while its player chooses.
export const piDeng = cardTable({
    name: 'pideng', hand: 10, mirror: true, cloth: '#5a1111', border: '#d6b15a',
    wood: ['#7a4a25', '#3d2010'], ...fishing, perRow: 10, turned: [-4.6, -0.35],
    pattern: band(48, ctx => { ctx.strokeStyle = '#d6b15a'; ctx.lineWidth = 4; ctx.beginPath(); ctx.moveTo(-16, 0); ctx.quadraticCurveTo(0, -18, 16, 0); ctx.quadraticCurveTo(0, 18, -16, 0); ctx.stroke(); }),
});

// A dacha's oilcloth, with khokhloma berries. A card that beats another lies across its corner.
export const durak = cardTable({
    name: 'durak', hand: 30, perRow: 12, slots: 12, cloth: '#1d3b36', border: '#d9a83a', wood: ['#9a6a3c', '#4e3018'], stock: [-4.6, 1.25], turned: [-4.6, 2.35],
    table: k => { const pair = k >> 1, on = k & 1; return [(pair % 3 - 1) * 2.2 + (on ? 0.38 : 0), (pair < 3 ? 1.0 : -1.25) - (on ? 0.4 : 0), 0, on ? 0.03 : 0]; },
    pattern: dots(['#c8262b', '#d9a83a', '#c8262b', '#3f8a4a'], 9, 34),
});

// Hungarian: a white cloth's red and green Kalocsa flowers, on deep red.
export const zsir = cardTable({
    name: 'zsir', pack: 'German', hand: 4, mirror: true, slots: 16, cloth: '#5a2230', border: '#f1ead8', wood: ['#a9814e', '#5a3a1c'],
    table: (k, state, trick) => { const round = k >> 2, [x, z, yaw] = trick(k & 3, state); return [x + round * 0.32, z - round * 0.1, yaw, round * 0.016]; },
    pattern: band(58, (ctx, k) => { for (let p = 0; p < 6; p++) { ctx.save(); ctx.rotate(p * Math.PI / 3); ctx.fillStyle = ['#e0433a', '#f1ead8', '#4a9a56'][k % 3]; ctx.beginPath(); ctx.arc(0, -9, 6, 0, 7); ctx.fill(); ctx.restore(); } }),
});

// Albania: black and red.
export const murlan = cardTable({
    name: 'murlan', hand: 15, cloth: '#7d1c20', border: '#e9d9b0', wood: ['#3a2a20', '#1a110b'], ...climbing,
    pattern: band(44, ctx => { ctx.fillStyle = '#1b1416'; ctx.beginPath(); ctx.moveTo(-16, 10); ctx.lineTo(0, -12); ctx.lineTo(16, 10); ctx.fill(); }),
});

// Vietnam: jade green and bamboo.
export const tienLen = cardTable({
    name: 'tienlen', hand: 15, cloth: '#1f6b58', border: '#e8cf7a', wood: ['#b8924a', '#6a4e22'], ...climbing,
    pattern: band(60, (ctx, k) => { ctx.strokeStyle = '#e8cf7a'; ctx.lineWidth = 6; ctx.beginPath(); ctx.moveTo(-22, 0); ctx.lineTo(22, 0); ctx.moveTo(0, -8); ctx.lineTo(0, 8); ctx.stroke(); }),
});

// China: red lacquer with a key fret.
export const douDizhu = cardTable({
    name: 'doudizhu', hand: state => state.players === 4 ? 33 : 20, perRow: state => state.players === 4 ? 17 : 20, backRow: state => state.players === 4 ? 33 : 20, mirror: true, cloth: '#1e5044', border: '#d8b04a', wood: ['#8e1f1c', '#4a0f0d'],
    slots: state => state.players === 4 ? 40 : 20,
    table: (k, state) => state.players === 4
        ? [((k % 20) - 9.5) * 0.36, k < 20 ? 0.85 : -0.85, 0, (k % 20) * 0.004] : row(k),
    pattern: band(50, ctx => { ctx.strokeStyle = '#d8b04a'; ctx.lineWidth = 4; ctx.beginPath(); ctx.moveTo(-18, 12); ctx.lineTo(-18, -12); ctx.lineTo(14, -12); ctx.lineTo(14, 5); ctx.lineTo(-7, 5); ctx.lineTo(-7, -3); ctx.lineTo(4, -3); ctx.stroke(); }),
});
