// Twin Paddle (#224): Iconic 1972 two-paddle CRT tennis duel.
export const GAME = {
    id: 'paddle-pong',
    name: 'Twin Paddle',
    like: { name: 'Pong', year: 1972 },
    tagline: 'Deflect the glowing blip past your rival paddle in a pure 1972 CRT tennis showdown.',
    games: { a: 'vs AI', b: '2P Local' },
    how: [
        'Use ↑ / ↓ (or pad buttons) to slide your left green paddle.',
        'In 2P Local mode, use W/S for the left green paddle and ↑/↓ for the right amber paddle!',
        'First paddle to score 7 points wins the match.',
    ],
    controls: '↑ / ↓ moves paddle (vs AI) · W/S & ↑/↓ in 2P Local.',
    about: 'A minimalist phosphor homage to 1972 arcade tennis cabinets.',
    create({ mode = 'a' } = {}) {
        const vsAi = mode === 'a';
        return {
            vsAi, p1: 190, p2: 190, bx: 240, by: 190, vx: 215, vy: 120,
            s1: 0, s2: 0, up: false, down: false, p2up: false, p2down: false, over: false, sounds: [],
            message: 'First to 7 wins!',
            get score() { return this.s1 * 100; },
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${this.s1} – ${this.s2}`; },
            hold(dir, isDown) {
                if (dir === 'up') this.up = isDown;
                if (dir === 'down') this.down = isDown;
                if (dir === 'p2up') this.p2up = isDown;
                if (dir === 'p2down') this.p2down = isDown;
            },
            tick(dt) {
                if (this.over) return;
                if (this.up) this.p1 = Math.max(42, this.p1 - 280 * dt);
                if (this.down) this.p1 = Math.min(338, this.p1 + 280 * dt);
                if (vsAi) {
                    if (this.by < this.p2 - 8) this.p2 = Math.max(42, this.p2 - 175 * dt);
                    else if (this.by > this.p2 + 8) this.p2 = Math.min(338, this.p2 + 175 * dt);
                } else {
                    if (this.p2up) this.p2 = Math.max(42, this.p2 - 280 * dt);
                    if (this.p2down) this.p2 = Math.min(338, this.p2 + 280 * dt);
                }
                this.bx += this.vx * dt; this.by += this.vy * dt;
                if (this.by < 10) { this.by = 10; this.vy = Math.abs(this.vy); this.sounds.push('hit'); }
                if (this.by > 370) { this.by = 370; this.vy = -Math.abs(this.vy); this.sounds.push('hit'); }
                if (this.bx <= 32 && this.vx < 0 && Math.abs(this.by - this.p1) <= 44) {
                    this.vx = Math.abs(this.vx) * 1.04; this.vy += (this.by - this.p1) * 3; this.sounds.push('hit');
                }
                if (this.bx >= 448 && this.vx > 0 && Math.abs(this.by - this.p2) <= 44) {
                    this.vx = -Math.abs(this.vx) * 1.04; this.vy += (this.by - this.p2) * 3; this.sounds.push('hit');
                }
                if (this.bx < 0) { this.s2++; this.bx = 240; this.by = 190; this.vx = 215; this.vy = 110; this.sounds.push('miss'); }
                if (this.bx > 480) { this.s1++; this.bx = 240; this.by = 190; this.vx = -215; this.vy = -110; this.sounds.push('score'); }
                if (this.s1 >= 7 || this.s2 >= 7) {
                    this.over = true;
                    this.message = this.s1 >= 7 ? `Left wins ${this.s1}–${this.s2}!` : `Right wins ${this.s2}–${this.s1}!`;
                }
            },
            draw(ctx, w, h) {
                ctx.fillStyle = '#0b140d'; ctx.fillRect(0, 0, w, h);
                ctx.strokeStyle = 'rgba(74,222,128,0.28)'; ctx.setLineDash([8, 8]); ctx.lineWidth = 3;
                ctx.beginPath(); ctx.moveTo(w / 2, 0); ctx.lineTo(w / 2, h); ctx.stroke(); ctx.setLineDash([]);
                ctx.fillStyle = '#4ade80'; ctx.fillRect(18, this.p1 - 38, 12, 76);
                ctx.fillStyle = '#f59e0b'; ctx.fillRect(w - 30, this.p2 - 38, 12, 76);
                ctx.fillStyle = '#fef08a'; ctx.fillRect(this.bx - 7, this.by - 7, 14, 14);
                ctx.font = 'bold 34px ui-monospace, monospace'; ctx.textAlign = 'center';
                ctx.fillStyle = '#4ade80'; ctx.fillText(String(this.s1), w * 0.35, 48);
                ctx.fillStyle = '#f59e0b'; ctx.fillText(String(this.s2), w * 0.65, 48);
            },
        };
    },
};
