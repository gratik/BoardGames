// Star Finder (#244): Connect numbered stars to trace classic constellations.
const SKY = [
    { name: 'Big Dipper', stars: [[70, 120], [140, 108], [208, 138], [268, 168], [292, 232], [386, 224], [392, 152]] },
    { name: 'Cassiopeia', stars: [[78, 118], [154, 212], [238, 148], [318, 226], [398, 126]] },
    { name: 'Lyra', stars: [[190, 96], [242, 142], [206, 206], [272, 248], [316, 178]] },
];

export const GAME = {
    id: 'star-finder',
    name: 'Constellation',
    like: { name: 'Planisphere Star Map', year: 1624 },
    tagline: 'Connect numbered stars across the velvet observatory sky to reveal classic constellations!',
    games: { a: 'Guided Dots', b: 'Dark Sky' },
    how: [
        'Click the glowing numbered stars in exact sequence (1 → 2 → 3 …).',
        'Each right connection draws a crisp silver star-map line across the sky.',
        'Complete all three constellations to earn your astronomer badge!',
    ],
    controls: 'Click each glowing star in order on the star chart.',
    about: 'A quiet planetarium toy inspired by classic brass planispheres.',
    create({ mode = 'a' } = {}) {
        return {
            skyIdx: 0, step: 0, score: 0, over: false, showNums: mode === 'a',
            message: `Trace ${SKY[0].name} starting at star 1!`,
            get cur() { return SKY[this.skyIdx]; },
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${Math.min(this.skyIdx + 1, SKY.length)}/${SKY.length}`; },
            clickStar(idx) {
                if (this.over) return false;
                if (idx !== this.step) { this.message = `Click star ${this.step + 1} next!`; return false; }
                this.step++;
                this.score += 50;
                if (this.step >= this.cur.stars.length) {
                    this.score += 150;
                    this.skyIdx++;
                    this.step = 0;
                    if (this.skyIdx >= SKY.length) {
                        this.over = true; this.message = `Observatory complete! All constellations traced (${this.score}).`;
                    } else this.message = `Complete! Now trace ${this.cur.name}!`;
                }
                return true;
            },
            click(x, y) {
                if (this.over) return;
                const stars = this.cur.stars;
                let best = -1, bestD = 30;
                stars.forEach(([sx, sy], i) => {
                    const d = Math.hypot(x - sx, y - sy);
                    if (d < bestD) { bestD = d; best = i; }
                });
                if (best >= 0) this.clickStar(best);
            },
            tick() {},
            draw(ctx, w, h) {
                ctx.fillStyle = '#050b18'; ctx.fillRect(0, 0, w, h);
                ctx.fillStyle = 'rgba(226,232,240,0.3)';
                for (let i = 0; i < 42; i++) ctx.fillRect((i * 89 + 13) % w, (i * 53 + 17) % h, 2, 2);
                const s = SKY[Math.min(this.skyIdx, SKY.length - 1)];
                // traced lines
                if (this.step > 1 || this.over) {
                    ctx.strokeStyle = '#7dd3fc'; ctx.lineWidth = 2.5;
                    ctx.beginPath();
                    const lim = this.over ? s.stars.length : this.step;
                    for (let i = 0; i < lim; i++) {
                        const [sx, sy] = s.stars[i];
                        if (i === 0) ctx.moveTo(sx, sy); else ctx.lineTo(sx, sy);
                    }
                    ctx.stroke();
                }
                s.stars.forEach(([sx, sy], i) => {
                    const done = this.over || i < this.step;
                    const next = !this.over && i === this.step;
                    ctx.fillStyle = done ? '#38bdf8' : next ? '#fde047' : '#e2e8f0';
                    ctx.beginPath(); ctx.arc(sx, sy, next ? 9 : 6, 0, Math.PI * 2); ctx.fill();
                    if (this.showNums || next) {
                        ctx.fillStyle = '#bae6fd'; ctx.font = 'bold 12px ui-monospace, monospace';
                        ctx.fillText(String(i + 1), sx + 12, sy + 4);
                    }
                });
                ctx.fillStyle = 'rgba(186,230,253,0.75)'; ctx.font = 'bold 15px ui-monospace, monospace';
                ctx.fillText(this.over ? 'SKY CHART COMPLETE' : s.name.toUpperCase(), 18, 28);
            },
        };
    },
};
