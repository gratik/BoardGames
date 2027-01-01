// Lucky Duck Pond (#245): Circular swirling carnival duck pond picker.
export const GAME = {
    id: 'duck-pond',
    name: 'Lucky Duck Pond',
    like: { name: 'Carnival Duck Pond', year: 1920 },
    tagline: 'Pluck bobbing rubber ducks from the swirling boardwalk tub to uncover hidden ★ prize tickets!',
    games: { a: '5 Picks', b: 'Fast Current' },
    how: [
        'Watch yellow rubber ducks glide around the oval carnival water trough.',
        'Click any floating duck to flip it over and reveal its hidden star ticket value.',
        'Find gold-star ducks (+250 tickets) before your picks run out!',
    ],
    controls: 'Click floating rubber ducks to lift and reveal their prize.',
    about: 'A bright seaside-midway classic dating back to early 20th-century travelling fairs.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const count = 8;
        const speed = mode === 'b' ? 1.15 : 0.65;
        const prizes = [250, 250, 150, 100, 100, 50, 50, 25].sort(() => rng() - 0.5);
        const ducks = Array.from({ length: count }, (_, i) => ({
            angle: (i / count) * Math.PI * 2,
            prize: prizes[i],
            picked: false,
            x: 240, y: 180,
        }));
        const updatePos = () => {
            ducks.forEach((d) => { d.x = 240 + Math.cos(d.angle) * 142; d.y = 185 + Math.sin(d.angle) * 86; });
        };
        updatePos();
        return {
            ducks, picks: 5, speed, score: 0, over: false,
            message: 'Click a swirling rubber duck to claim its ticket!',
            get scoreLabel() { return 'Tickets'; },
            get roundLabel() { return `Picks ${this.picks}`; },
            pickDuck(idx) {
                const d = this.ducks[idx];
                if (this.over || !d || d.picked) return false;
                d.picked = true; this.picks--; this.score += d.prize;
                this.message = d.prize === 250 ? '★ GOLD STAR DUCK! +250 tickets!' : `Revealed +${d.prize} tickets!`;
                if (this.picks <= 0) { this.over = true; this.message = `Pond complete! Won ${this.score} tickets!`; }
                return true;
            },
            click(x, y) {
                for (let i = 0; i < this.ducks.length; i++) {
                    const d = this.ducks[i];
                    if (!d.picked && Math.hypot(x - d.x, y - d.y) < 30) { this.pickDuck(i); return; }
                }
            },
            tick(dt) {
                this.ducks.forEach((d) => { d.angle = (d.angle + this.speed * dt) % (Math.PI * 2); });
                updatePos();
            },
            draw(ctx, w, h) {
                ctx.fillStyle = '#1b090e'; ctx.fillRect(0, 0, w, h);
                // outer wooden tub rim
                ctx.fillStyle = '#92400e'; ctx.beginPath(); ctx.ellipse(240, 185, 204, 134, 0, 0, Math.PI * 2); ctx.fill();
                // swirling water
                ctx.fillStyle = '#0284c7'; ctx.beginPath(); ctx.ellipse(240, 185, 188, 120, 0, 0, Math.PI * 2); ctx.fill();
                ctx.strokeStyle = 'rgba(186,230,253,0.45)'; ctx.lineWidth = 3;
                ctx.beginPath(); ctx.ellipse(240, 185, 142, 86, 0, 0, Math.PI * 2); ctx.stroke();
                // center fountain island
                ctx.fillStyle = '#fef3c7'; ctx.beginPath(); ctx.ellipse(240, 185, 76, 46, 0, 0, Math.PI * 2); ctx.fill();
                ctx.fillStyle = '#dc2626'; ctx.font = 'bold 14px ui-monospace, monospace'; ctx.textAlign = 'center';
                ctx.fillText('DUCK POND', 240, 190);
                // rubber ducks
                this.ducks.forEach((d) => {
                    if (d.picked) {
                        ctx.fillStyle = 'rgba(255,255,255,0.22)'; ctx.beginPath(); ctx.arc(d.x, d.y, 18, 0, Math.PI * 2); ctx.fill();
                        ctx.fillStyle = '#fde047'; ctx.font = 'bold 12px ui-monospace, monospace';
                        ctx.fillText(`+${d.prize}`, d.x, d.y + 4);
                        return;
                    }
                    // body
                    ctx.fillStyle = '#facc15'; ctx.beginPath(); ctx.ellipse(d.x, d.y + 4, 19, 13, 0, 0, Math.PI * 2); ctx.fill();
                    // head
                    ctx.beginPath(); ctx.arc(d.x + 8, d.y - 8, 9, 0, Math.PI * 2); ctx.fill();
                    // beak
                    ctx.fillStyle = '#ea580c'; ctx.beginPath(); ctx.moveTo(d.x + 15, d.y - 9); ctx.lineTo(d.x + 24, d.y - 6); ctx.lineTo(d.x + 15, d.y - 3); ctx.fill();
                    // eye
                    ctx.fillStyle = '#1e293b'; ctx.beginPath(); ctx.arc(d.x + 11, d.y - 10, 2, 0, Math.PI * 2); ctx.fill();
                });
            },
        };
    },
};
