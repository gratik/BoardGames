// The trick-taking games on the shared card table: only their packs, cloths and hand sizes differ.
import { cardTable } from './cards.js';

/** A band of repeated shapes round the edge of the cloth. */
export const band = (step, draw) => (ctx, px, res, w, h) => {
    for (let x = 60 + step / 2; x < w - 60; x += step) for (const y of [70, h - 70]) { ctx.save(); ctx.translate(x, y); draw(ctx, Math.round((x - 60) / step)); ctx.restore(); }
};
const diamond = (ctx, s) => { ctx.beginPath(); ctx.moveTo(0, -s); ctx.lineTo(s, 0); ctx.lineTo(0, s); ctx.lineTo(-s, 0); ctx.fill(); };

// Portuguese blue tiles.
export const sueca = cardTable({
    name: 'sueca', hand: 10, mirror: true, cloth: '#1f4f7a', border: '#f2ead0', wood: ['#7a4a28', '#3a2010'],
    pattern: band(44, (ctx, k) => { ctx.fillStyle = '#e9eef4'; ctx.fillRect(-20, -14, 40, 28); ctx.fillStyle = k % 2 ? '#2b62a0' : '#d9a520'; diamond(ctx, 11); }),
});

// Luxembourg: slate blue, with the capital's roses round the edge.
export const konter = cardTable({
    name: 'konter', hand: 6, perRow: 6, mirror: true, cloth: '#2f4a5e', border: '#efe6d6', wood: ['#7c5230', '#3c2413'],
    pattern: band(66, (ctx, k) => {
        ctx.fillStyle = '#5f8a57';
        for (const side of [-1, 1]) { ctx.save(); ctx.rotate(side * 0.35); ctx.beginPath(); ctx.ellipse(side * 19, 3, 9, 5, 0, 0, 7); ctx.fill(); ctx.restore(); }
        ctx.fillStyle = k % 2 ? '#c8323c' : '#e9a5a0';
        for (let p = 0; p < 5; p++) { ctx.save(); ctx.rotate(p * Math.PI * 0.4); ctx.beginPath(); ctx.arc(0, -7, 7, 0, 7); ctx.fill(); ctx.restore(); }
        ctx.strokeStyle = 'rgba(70, 12, 20, 0.55)'; ctx.lineWidth = 1.6; ctx.beginPath();
        for (let a = 0; a < 11; a += 0.4) ctx.lineTo(Math.cos(a) * a * 0.75, Math.sin(a) * a * 0.75);
        ctx.stroke();
    }),
});

// Catalonia and Andorra: a dark green cloth with striped ribbons of yellow and red.
export const botifarra = cardTable({
    name: 'botifarra', pack: 'Latin', hand: 12, perRow: 12, mirror: true, cloth: '#24473a', border: '#e8c04a', wood: ['#80552f', '#3d2513'],
    pattern: band(74, (ctx, k) => {
        if (k % 2) { ctx.fillStyle = '#c62f35'; for (let p = 0; p < 4; p++) { ctx.save(); ctx.rotate(p * Math.PI / 2); ctx.beginPath(); ctx.ellipse(0, -8, 5, 8, 0, 0, 7); ctx.fill(); ctx.restore(); } ctx.fillStyle = '#f2c84b'; ctx.beginPath(); ctx.arc(0, 0, 4, 0, 7); ctx.fill(); return; }
        ctx.fillStyle = '#f2c84b'; ctx.fillRect(-26, -13.5, 52, 27);
        ctx.fillStyle = '#c62f35'; for (let s = 0; s < 4; s++) ctx.fillRect(-26, -10.5 + s * 6, 52, 3);
    }),
});

// Papua New Guinea: a cloth of net-bag red with looped diamonds, and each player's two sets laid out before their hand.
export const kwin = cardTable({
    name: 'kwin', hand: 8, perRow: 8, slots: 40, middle: true, stock: [-0.66, 0], turned: [0.66, 0], cloth: '#7c2f2a', border: '#f0c85a', wood: ['#6b4526', '#2f1c0e'],
    table(k, state, trick, place) {
        const p = place(Math.floor(k / 8)), five = state.players === 5, side = p === 1 || p === 3;
        const x = (k % 8 < 4 ? -1.27 : 1.27) + (k % 4 - 1.5) * 0.42, z = -2.38, lift = k % 4 * 0.006;
        // With five, two share the far edge and take up its whole width, so those at the sides move towards the near player.
        if (side) return p === 1 ? [z * 1.4, -x + (five ? -0.85 : 0), Math.PI / 2, lift] : [-z * 1.4, x + (five ? -0.85 : 0), -Math.PI / 2, lift];
        return p === 0 ? [x, z, 0, lift] : [-x + (p === 4 ? -2.85 : p === 5 ? 2.85 : 0), -z, Math.PI, lift];
    },
    pattern: band(58, (ctx, k) => {
        ctx.lineWidth = 5;
        for (const [s, c] of [[24, '#f0c85a'], [15, '#1f1a17'], [7, k % 2 ? '#f4ead2' : '#4f8a4a']]) { ctx.strokeStyle = c; ctx.beginPath(); ctx.moveTo(0, -s); ctx.lineTo(s, 0); ctx.lineTo(0, s); ctx.lineTo(-s, 0); ctx.closePath(); ctx.stroke(); }
    }),
});

// A Levantine table: deep green with an eight-pointed star border.
export const tarneeb = cardTable({
    name: 'tarneeb', hand: 13, mirror: true, cloth: '#17493f', border: '#d9b45a', wood: ['#4a2e1a', '#22140a'],
    pattern: band(56, ctx => { ctx.fillStyle = 'rgba(217, 180, 90, 0.8)'; ctx.fillRect(-9, -9, 18, 18); ctx.rotate(Math.PI / 4); ctx.fillRect(-9, -9, 18, 18); }),
});

/** Three cards each, or eight with five players. */
const briscolaHand = state => state.players === 5 ? 8 : 3;

// A bar table's worn green baize.
export const briscola = cardTable({
    name: 'briscola', pack: 'Latin', hand: briscolaHand, perRow: briscolaHand, mirror: true, cloth: '#2d6a3e', border: '#efe3c0', wood: ['#8a5a30', '#4a2c14'],
    pattern: band(150, (ctx, k) => { ctx.fillStyle = ['rgba(240,240,230,0.5)', 'rgba(192,38,45,0.6)', 'rgba(20,60,30,0.6)'][k % 3]; ctx.fillRect(-60, -5, 120, 10); }),
});

// Latvian: dark red wool with the woven belt of Lielvārde round the edge.
export const zole = cardTable({
    name: 'zole', hand: 10, perRow: 10, cloth: '#7a1f22', border: '#f0e6d2', wood: ['#a9814e', '#6a4a28'],
    pattern: band(40, (ctx, k) => { ctx.strokeStyle = '#f0e6d2'; ctx.lineWidth = 4; ctx.beginPath(); if (k % 2) { ctx.moveTo(-12, -12); ctx.lineTo(12, 12); ctx.moveTo(12, -12); ctx.lineTo(-12, 12); } else { ctx.moveTo(0, -13); ctx.lineTo(13, 0); ctx.lineTo(0, 13); ctx.lineTo(-13, 0); ctx.closePath(); } ctx.stroke(); }),
});

// A German inn: plain oak-green cloth and a chequered edge.
export const skat = cardTable({
    name: 'skat', hand: 12, perRow: 12, cloth: '#2f5a35', border: '#e9dcb8', wood: ['#7a5228', '#3e2611'],
    pattern: band(28, (ctx, k) => { ctx.fillStyle = k % 2 ? 'rgba(255,255,255,0.75)' : 'rgba(38,84,150,0.8)'; ctx.fillRect(-14, -10, 14, 10); ctx.fillRect(0, 0, 14, 10); ctx.fillStyle = k % 2 ? 'rgba(38,84,150,0.8)' : 'rgba(255,255,255,0.75)'; ctx.fillRect(0, -10, 14, 10); ctx.fillRect(-14, 0, 14, 10); }),
});

// Moravian embroidery on a dark blue cloth.
export const marias = cardTable({
    name: 'marias', pack: 'German', hand: 12, perRow: 12, cloth: '#27375c', border: '#e8d9a8', wood: ['#8a5a30', '#4a2c14'],
    pattern: band(64, (ctx, k) => { for (let p = 0; p < 5; p++) { ctx.save(); ctx.rotate(p * Math.PI * 0.4); ctx.fillStyle = k % 2 ? '#d9483b' : '#e5b32c'; ctx.beginPath(); ctx.ellipse(0, -9, 5, 8, 0, 0, 7); ctx.fill(); ctx.restore(); } ctx.fillStyle = '#f4ead0'; ctx.beginPath(); ctx.arc(0, 0, 4, 0, 7); ctx.fill(); }),
});

// Alpine: slate grey felt with a row of edelweiss.
export const jass = cardTable({
    name: 'jass', hand: 9, perRow: 9, mirror: true, cloth: '#3b5a52', border: '#e8e4d4', wood: ['#b08a58', '#6e4a28'],
    pattern: band(70, ctx => { ctx.fillStyle = '#f2efe4'; for (let p = 0; p < 7; p++) { ctx.save(); ctx.rotate(p * Math.PI * 2 / 7); ctx.beginPath(); ctx.ellipse(0, -10, 4, 9, 0, 0, 7); ctx.fill(); ctx.restore(); } ctx.fillStyle = '#d9b23a'; ctx.beginPath(); ctx.arc(0, 0, 5, 0, 7); ctx.fill(); }),
});

// Australia: red earth, with gum leaves and wattle blossom round the edge.
export const fiveHundred = cardTable({
    name: 'fivehundred', hand: 13, doubled: true, cloth: '#8a4526', border: '#f0dcb0', wood: ['#a8683c', '#54301a'],
    pattern: band(60, (ctx, k) => { if (k % 2) { ctx.fillStyle = '#eac23a'; for (const [x, y] of [[0, -8], [-9, 2], [9, 2], [0, 8]]) { ctx.beginPath(); ctx.arc(x, y, 6, 0, 7); ctx.fill(); } } else { ctx.fillStyle = '#7f9a6a'; ctx.rotate(0.6); ctx.beginPath(); ctx.ellipse(0, 0, 20, 6, 0, 0, 7); ctx.fill(); } }),
});

// Slovenia: a lime-green cloth with red carnations.
export const tarok = cardTable({
    // Slots 4 to 9 hold the talon, laid open in a row for the lone player to pick from.
    table: (k, state, trick) => k < 4 ? trick(k, state) : [(k - 6.5) * 1.25, 0, 0],
    name: 'tarok', pack: 'Tarock', hand: 19, perRow: 10, slots: 10, mirror: true, cloth: '#33523a', border: '#efe6cf', wood: ['#9a6a3c', '#4e3018'],
    pattern: band(66, (ctx, k) => { ctx.fillStyle = k % 2 ? '#c8323a' : '#efe6cf'; for (let p = 0; p < 4; p++) { ctx.save(); ctx.rotate(p * Math.PI / 2); ctx.beginPath(); ctx.moveTo(0, 0); ctx.arc(0, -8, 7, Math.PI * 0.9, Math.PI * 2.1); ctx.fill(); ctx.restore(); } }),
});
