import { WIDTH, HEIGHT, VectorGame, clamp, dist, drawBox, drawRing, drawHud } from '../arcade.js';

const BUMPERS = [
    { x: 118, y: 170, r: 22 },
    { x: 242, y: 170, r: 22 },
    { x: 180, y: 248, r: 20 },
];

export class NeonTable extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = [];
        this.serve();
        this.flipL = 0; this.flipR = 0;
    }

    serve() {
        this.x = 180; this.y = 112;
        this.vx = (this.rng() < 0.5 ? -1 : 1) * (95 + this.rng() * 50);
        this.vy = -40;
    }

    fire() { this.flipR = 180; this.checkFlipper(1); }
    special() {
        if (this.specialCd > 0) return;
        this.specialCd = 1600;
        this.vx += (this.rng() - 0.5) * 80;
        this.vy -= 90;
        this.triggerShake(4, 140);
    }

    checkFlipper(side) {
        const fx = side < 0 ? 116 : WIDTH - 116;
        if (Math.abs(this.y - (HEIGHT - 78)) < 36 && Math.abs(this.x - fx) < 64) {
            this.vy = -310;
            this.vx = (this.x - fx) * 3.8;
            this.point(40, 'home');
            this.explode(this.x, this.y);
        }
    }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        this.flipL = Math.max(0, this.flipL - ms);
        this.flipR = Math.max(0, this.flipR - ms);
        if (this.thrustHeld || this.stickX < -0.3) { if (this.flipL <= 0) { this.flipL = 180; this.checkFlipper(-1); } }
        if (this.fireHeld || this.stickX > 0.3) { if (this.flipR <= 0) { this.flipR = 180; this.checkFlipper(1); } }

        this.vy += 245 * dt;
        this.x += this.vx * dt;
        this.y += this.vy * dt;
        if (this.x < 34) { this.x = 34; this.vx = Math.abs(this.vx) * 0.9; }
        if (this.x > WIDTH - 34) { this.x = WIDTH - 34; this.vx = -Math.abs(this.vx) * 0.9; }
        if (this.y < 58) { this.y = 58; this.vy = Math.abs(this.vy) * 0.9; }

        for (const b of BUMPERS) {
            const d = dist(this.x, this.y, b.x, b.y);
            if (d < b.r + 7) {
                const a = Math.atan2(this.y - b.y, this.x - b.x);
                this.x = b.x + Math.cos(a) * (b.r + 8);
                this.y = b.y + Math.sin(a) * (b.r + 8);
                this.vx = Math.cos(a) * 230;
                this.vy = Math.sin(a) * 230;
                this.point(120, 'point');
                this.explode(b.x, b.y);
                this.field = 1 + Math.floor(this.score / 1500);
            }
        }
        if (this.y > HEIGHT - 40) {
            this.loseLife(() => this.serve());
        }
    }

    advise() {
        const low = this.y > HEIGHT - 120;
        return { x: low ? (this.x < WIDTH / 2 ? -1 : 1) : 0, thrust: low && this.x < WIDTH / 2, fire: low && this.x >= WIDTH / 2 };
    }

    draw(v, state) {
        drawBox(v, WIDTH / 2, HEIGHT / 2 + 6, WIDTH - 44, HEIGHT - 84, 1.15);
        for (const b of BUMPERS) {
            drawRing(v, b.x, b.y, b.r, 10, this.elapsed / 320, 1.15);
            drawRing(v, b.x, b.y, b.r * 0.5, 6, -this.elapsed / 220, 0.8);
        }
        const ly = this.flipL > 0 ? HEIGHT - 96 : HEIGHT - 66;
        const ry = this.flipR > 0 ? HEIGHT - 96 : HEIGHT - 66;
        v.stroke([[64, HEIGHT - 80], [160, ly]], false, 1.4);
        v.stroke([[WIDTH - 64, HEIGHT - 80], [WIDTH - 160, ry]], false, 1.4);
        drawRing(v, this.x, this.y, 7, 8, 0, 1.25);
        this.drawBursts(v);
        drawHud(v, this, state, `TB ${this.field}`, 'BALL DRAIN');
    }
}

export default {
    id: 'neon-table', name: 'Neon Table',
    tagline: 'Work twin glowing flippers, chain bumper hits, and hold the ball aloft.',
    like: { name: 'Spinball', year: 1983 },
    overlay: 'rgba(255, 198, 92, 0.14)',
    buttons: ['Start', 'Nudge', 'Left', 'Right'],
    prompt: 'Keep it in play.',
    games: { a: 'Arcade', b: 'Turbo' },
    how: ['Button 3 or Stick Left fires the left flipper; Button 4 or Stick Right fires the right flipper.', 'Button 2 nudges the table gently.', 'Chain bumper strikes to build your score.'],
    scores: 'Bumper 120. Flipper hit 40. Extra ball at 10,000.',
    create: (o) => new NeonTable(o),
};
