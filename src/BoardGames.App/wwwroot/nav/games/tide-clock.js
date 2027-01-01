// Tide Clock (#262): Brass harbour tide-dial timing challenge.
export const GAME = {
    id: 'tide-clock',
    name: 'Tide Clock',
    like: { name: 'Harbour Tide Gauge', year: 1850 },
    tagline: 'Release the ferry exactly at High Water slack as the brass lunar hand sweeps 12 o’clock!',
    games: { a: '5 Tides', b: 'Spring Surge' },
    how: [
        'A rotating brass needle sweeps around the 12-hour lunar tide dial.',
        'Click the clock or press Space when the needle crosses High Water (top) or Low Water (bottom)!',
        'Tight slack-water timing earns +250 per berth.',
    ],
    controls: 'Click canvas or press Space at High Water slack.',
    about: 'Inspired by Victorian coastal brass tide clocks synced to the 12h25m lunar cycle.',
    create({ mode = 'a' } = {}) {
        const speed = mode === 'b' ? 2.4 : 1.5;
        return {
            angle: 0, speed, round: 1, maxRounds: 5, score: 0, over: false,
            message: 'Press Space or click at High Water (top)!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Tide ${Math.min(this.round, this.maxRounds)}/${this.maxRounds}`; },
            act() {
                if (this.over) return 0;
                const d = Math.abs(Math.sin(this.angle / 2)); // 0 at top
                const pts = d < 0.14 ? 250 : d < 0.3 ? 150 : 30;
                this.score += pts;
                this.message = pts === 250 ? 'PERFECT SLACK WATER! +250' : `Tide deviation +${pts}`;
                this.round++;
                if (this.round > this.maxRounds) { this.over = true; this.message = `Harbour shift complete! Score ${this.score}`; }
                return pts;
            },
            tick(dt) { if (!this.over) this.angle = (this.angle + this.speed * dt) % (Math.PI * 2); },
            draw(ctx, w, h) {
                ctx.fillStyle = '#040d14'; ctx.fillRect(0, 0, w, h);
                const cx = 240, cy = 180, r = 122;
                ctx.fillStyle = '#926f2b'; ctx.beginPath(); ctx.arc(cx, cy, r + 14, 0, Math.PI * 2); ctx.fill();
                ctx.fillStyle = '#082032'; ctx.beginPath(); ctx.arc(cx, cy, r, 0, Math.PI * 2); ctx.fill();
                // high/low arcs
                ctx.strokeStyle = '#38bdf8'; ctx.lineWidth = 10;
                ctx.beginPath(); ctx.arc(cx, cy, r - 12, -Math.PI / 2 - 0.25, -Math.PI / 2 + 0.25); ctx.stroke();
                ctx.fillStyle = '#bae6fd'; ctx.font = 'bold 14px ui-monospace, monospace'; ctx.textAlign = 'center';
                ctx.fillText('HIGH WATER', cx, cy - r + 42);
                ctx.fillText('LOW WATER', cx, cy + r - 28);
                // brass hand
                const a = this.angle - Math.PI / 2;
                ctx.strokeStyle = '#fde047'; ctx.lineWidth = 6;
                ctx.beginPath(); ctx.moveTo(cx, cy); ctx.lineTo(cx + Math.cos(a) * (r - 22), cy + Math.sin(a) * (r - 22)); ctx.stroke();
                ctx.fillStyle = '#d4a64a'; ctx.beginPath(); ctx.arc(cx, cy, 10, 0, Math.PI * 2); ctx.fill();
            },
        };
    },
};
