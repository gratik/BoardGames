// The trick-taking games on the shared card table: only their packs, cloths and hand sizes differ.
import { cardTable } from './cards.js';

/** A band of repeated shapes round the edge of the cloth. */
const band = (step, draw) => (ctx, px, res, w, h) => {
    for (let x = 60 + step / 2; x < w - 60; x += step) for (const y of [70, h - 70]) { ctx.save(); ctx.translate(x, y); draw(ctx, Math.round((x - 60) / step)); ctx.restore(); }
};
const diamond = (ctx, s) => { ctx.beginPath(); ctx.moveTo(0, -s); ctx.lineTo(s, 0); ctx.lineTo(0, s); ctx.lineTo(-s, 0); ctx.fill(); };

// Portuguese blue tiles.
export const sueca = cardTable({
    name: 'sueca', hand: 10, mirror: true, cloth: '#1f4f7a', border: '#f2ead0', wood: ['#7a4a28', '#3a2010'],
    pattern: band(44, (ctx, k) => { ctx.fillStyle = '#e9eef4'; ctx.fillRect(-20, -14, 40, 28); ctx.fillStyle = k % 2 ? '#2b62a0' : '#d9a520'; diamond(ctx, 11); }),
});

// A Levantine table: deep green with an eight-pointed star border.
export const tarneeb = cardTable({
    name: 'tarneeb', hand: 13, mirror: true, cloth: '#17493f', border: '#d9b45a', wood: ['#4a2e1a', '#22140a'],
    pattern: band(56, ctx => { ctx.fillStyle = 'rgba(217, 180, 90, 0.8)'; ctx.fillRect(-9, -9, 18, 18); ctx.rotate(Math.PI / 4); ctx.fillRect(-9, -9, 18, 18); }),
});

// A bar table's worn green baize.
export const briscola = cardTable({
    name: 'briscola', pack: 'Latin', hand: 3, perRow: 3, mirror: true, cloth: '#2d6a3e', border: '#efe3c0', wood: ['#8a5a30', '#4a2c14'],
    pattern: band(150, (ctx, k) => { ctx.fillStyle = ['rgba(240,240,230,0.5)', 'rgba(192,38,45,0.6)', 'rgba(20,60,30,0.6)'][k % 3]; ctx.fillRect(-60, -5, 120, 10); }),
});
