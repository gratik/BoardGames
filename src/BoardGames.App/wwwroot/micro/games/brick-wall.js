// Brick Wall (#220): 1976-style multi-row phosphor brick breaker.
const ROWS = ['#ef4444', '#f59e0b', '#facc15', '#4ade80', '#38bdf8'];

function makeBricks() {
    const out = [];
    for (let r = 0; r < 5; r++) for (let c = 0; c < 8; c++) {
        out.push({ x: 30 + c * 53, y: 42 + r * 24, w: 48, h: 18, col: ROWS[r], pts: (5 - r) * 10, alive: true });
    }
    return out;
}

export const GAME = {
    id: 'brick-wall',
    name: 'Brick Wall',
    like: { name: 'Breakout', year: 1976 },
    tagline: 'Deflect the glowing phosphor ball off your paddle to shatter every coloured brick row.',
    games: { a: 'Standard', b: 'Fast Ball' },
    how: [
        'Steer your bottom paddle left and right using ← / → or the buttons below.',
        'Hit bricks on higher rows for up to 50 points each.',
        'Clear all 40 bricks to advance to the next wall!',
    ],
    controls: '← / → (or A/D / pad buttons) moves paddle.',
    about: 'A crisp phosphor homage to 1976 brick-breaking arcade cabinets.',
    create({ mode = 'a' } = {}) {
        const spd = mode === 'b' ? 290 : 225;
        return {
            px: 240, pw: 84,
            bx: 240, by: 280, vx: spd * 0.65, vy: -spd * 0.85,
            left: false, right: false,
            bricks: makeBricks(),
            lives: 3, stage: 1, score: 0, over: false, sounds: [],
            message: 'Shatter every brick row!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Lv${this.stage} ♥${this.lives}`; },
            hold(dir, down) {
                if (dir === 'left') this.left = down;
                if (dir === 'right') this.right = down;
            },
            tick(dt) {
                if (this.over) return;
                if (this.left) this.px = Math.max(48, this.px - 340 * dt);
                if (this.right) this.px = Math.min(432, this.px + 340 * dt);
                this.bx += this.vx * dt; this.by += this.vy * dt;
                if (this.bx < 12) { this.bx = 12; this.vx = Math.abs(this.vx); this.sounds.push('hit'); }
                if (this.bx > 468) { this.bx = 468; this.vx = -Math.abs(this.vx); this.sounds.push('hit'); }
                if (this.by < 12) { this.by = 12; this.vy = Math.abs(this.vy); this.sounds.push('hit'); }
                if (this.by >= 338 && this.by <= 354 && Math.abs(this.bx - this.px) <= this.pw / 2 + 8 && this.vy > 0) {
                    const rel = (this.bx - this.px) / (this.pw / 2);
                    const s = Math.hypot(this.vx, this.vy);
                    this.vx = rel * s * 0.82;
                    this.vy = -Math.sqrt(Math.max(4000, s * s - this.vx * this.vx));
                    this.sounds.push('hit');
                }
                for (const b of this.bricks) {
                    if (!b.alive) continue;
                    if (this.bx + 7 > b.x && this.bx - 7 < b.x + b.w && this.by + 7 > b.y && this.by - 7 < b.y + b.h) {
                        b.alive = false; this.vy = -this.vy; this.score += b.pts; this.sounds.push('score'); break;
                    }
                }
                if (this.bricks.every((b) => !b.alive)) {
                    this.stage++; this.bricks = makeBricks(); this.message = `Stage ${this.stage}!`;
                }
                if (this.by > 382) {
                    this.lives--;
                    if (this.lives <= 0) { this.over = true; this.message = `Game over — Score ${this.score}`; this.sounds.push('miss'); }
                    else { this.bx = 240; this.by = 280; this.vy = -Math.abs(this.vy); }
                }
            },
            draw(ctx, w, h) {
                ctx.fillStyle = '#0b140d'; ctx.fillRect(0, 0, w, h);
                for (const b of this.bricks) if (b.alive) { ctx.fillStyle = b.col; ctx.fillRect(b.x, b.y, b.w, b.h); }
                ctx.fillStyle = '#4ade80'; ctx.fillRect(this.px - this.pw / 2, 342, this.pw, 12);
                ctx.fillStyle = '#fef08a'; ctx.beginPath(); ctx.arc(this.bx, this.by, 7, 0, Math.PI * 2); ctx.fill();
            },
        };
    },
};
