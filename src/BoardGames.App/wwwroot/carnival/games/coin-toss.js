// Coin Toss (#249): Carnival dime-pitch / plate-toss booth.
const PLATES = [
    { x: 120, y: 120, r: 34, pts: 100, col: '#38bdf8' },
    { x: 240, y: 92, r: 28, pts: 250, col: '#fde047' },
    { x: 360, y: 120, r: 34, pts: 100, col: '#f472b6' },
    { x: 180, y: 210, r: 36, pts: 75, col: '#4ade80' },
    { x: 300, y: 210, r: 36, pts: 75, col: '#fb923c' },
];

export const GAME = {
    id: 'coin-toss',
    name: 'Plate Toss',
    like: { name: 'Dime Pitch / Plate Toss', year: 1930 },
    tagline: 'Pitch shiny silver quarters onto glazed carnival saucers — stick cleanly inside the rim!',
    games: { a: '6 Coins', b: 'Steady Rim' },
    how: [
        'Aim directly over any coloured ceramic saucer on the booth counter.',
        'Click to toss a silver quarter with slight midway wobble.',
        'Land squarely inside the glowing gold back saucer for +250 tickets!',
    ],
    controls: 'Click anywhere over the saucer table to pitch a coin.',
    about: 'A classic vintage boardwalk dime-pitch game lined with colourful diner saucers.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const spread = mode === 'b' ? 14 : 24;
        return {
            coins: 6, landed: [], spread, score: 0, over: false,
            message: 'Click over a saucer to toss a silver quarter!',
            get scoreLabel() { return 'Tickets'; },
            get roundLabel() { return `Coins ${this.coins}`; },
            toss(x, y) {
                if (this.over) return 0;
                const cx = x + (rng() - 0.5) * this.spread * 2;
                const cy = y + (rng() - 0.5) * this.spread * 2;
                this.coins--;
                let pts = 0;
                for (const p of PLATES) {
                    if (Math.hypot(cx - p.x, cy - p.y) <= p.r - 4) { pts = p.pts; break; }
                }
                this.landed.push({ x: cx, y: cy, hit: pts > 0 });
                this.score += pts;
                this.message = pts >= 250 ? 'GOLD SAUCER! +250 tickets!' : pts > 0 ? `Stuck inside! +${pts} tickets!` : 'Clattered off the rim!';
                if (this.coins <= 0) { this.over = true; this.message = `Out of coins! Final tickets: ${this.score}`; }
                return pts;
            },
            click(x, y) { this.toss(x, y); },
            tick() {},
            draw(ctx, w, h) {
                ctx.fillStyle = '#581c28'; ctx.fillRect(0, 0, w, h);
                ctx.fillStyle = '#78350f'; ctx.fillRect(24, 24, w - 48, h - 48);
                ctx.fillStyle = '#1e293b'; ctx.fillRect(36, 36, w - 72, h - 72);
                PLATES.forEach((p) => {
                    ctx.fillStyle = p.col; ctx.beginPath(); ctx.arc(p.x, p.y, p.r, 0, Math.PI * 2); ctx.fill();
                    ctx.fillStyle = '#fff7ed'; ctx.beginPath(); ctx.arc(p.x, p.y, p.r * 0.65, 0, Math.PI * 2); ctx.fill();
                    ctx.fillStyle = '#1e293b'; ctx.font = 'bold 12px ui-monospace, monospace'; ctx.textAlign = 'center';
                    ctx.fillText(String(p.pts), p.x, p.y + 4);
                });
                this.landed.forEach((c) => {
                    ctx.fillStyle = c.hit ? '#e2e8f0' : '#94a3b8';
                    ctx.beginPath(); ctx.arc(c.x, c.y, 7, 0, Math.PI * 2); ctx.fill();
                    ctx.strokeStyle = '#334155'; ctx.lineWidth = 1.5; ctx.stroke();
                });
            },
        };
    },
};
