import { WIDTH, HEIGHT, VectorGame, clamp, dist, drawRing, drawHud, isBlinking } from '../arcade.js';

const WALLS = [
    [100, 120, 100, 220], [260, 120, 260, 220],
    [100, 290, 100, 390], [260, 290, 260, 390],
    [130, 255, 230, 255],
];

const nearWall = (x, y, pad = 10) => WALLS.some(([x1, y1, x2, y2]) => {
    const dx = x2 - x1, dy = y2 - y1;
    const t = clamp(((x - x1) * dx + (y - y1) * dy) / (dx * dx + dy * dy), 0, 1);
    return dist(x, y, x1 + dx * t, y1 + dy * t) < pad;
});

export class MazeGuard extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = []; this.bullets = []; this.es = [];
        this.newRoom();
    }

    newRoom() {
        this.x = 46; this.y = HEIGHT / 2; this.angle = 0;
        this.bullets = []; this.es = [];
        this.orb = { x: WIDTH - 40, y: 76, vx: 62 + this.field * 6, vy: 58 + this.field * 5 };
        this.bots = Array.from({ length: 3 + Math.min(4, this.field) }, (_, i) => ({
            x: i % 2 ? 180 : 300,
            y: 88 + i * 54,
            cd: 1000 + i * 300,
        }));
    }

    fire() {
        if (this.reload > 0 || this.bullets.length >= 4) return;
        this.reload = 200;
        const a = Math.hypot(this.stickX, this.stickY) > 0.2 ? Math.atan2(this.stickY, this.stickX) : this.angle;
        this.angle = a;
        this.bullets.push({ x: this.x, y: this.y, vx: Math.cos(a) * 260, vy: Math.sin(a) * 260, life: 1100 });
        this.sounds.push('shot');
    }

    special() {
        if (this.specialCd > 0) return;
        this.specialCd = 3500;
        this.es = [];
        this.point(40, 'stage');
    }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        const mx = this.stickX, my = this.stickY;
        if (Math.hypot(mx, my) > 0.15) {
            this.angle = Math.atan2(my, mx);
            const nx = this.x + mx * 110 * dt;
            const ny = this.y + my * 110 * dt;
            if (nx < 16 || nx > WIDTH - 16 || ny < 48 || ny > HEIGHT - 42 || nearWall(nx, ny, 9)) {
                if (this.invulnerable <= 0) this.loseLife(() => this.newRoom());
            } else { this.x = nx; this.y = ny; }
        }
        if (this.fireHeld) this.fire();

        this.bullets = this.bullets.filter((b) => {
            b.x += b.vx * dt; b.y += b.vy * dt; b.life -= ms;
            return b.life > 0 && b.x > 12 && b.x < WIDTH - 12 && b.y > 42 && b.y < HEIGHT - 36 && !nearWall(b.x, b.y, 4);
        });
        this.es = this.es.filter((b) => {
            b.x += b.vx * dt; b.y += b.vy * dt; b.life -= ms;
            if (dist(b.x, b.y, this.x, this.y) < 11 && this.invulnerable <= 0) {
                this.loseLife(() => this.newRoom());
                return false;
            }
            return b.life > 0 && b.x > 12 && b.x < WIDTH - 12 && b.y > 42 && b.y < HEIGHT - 36 && !nearWall(b.x, b.y, 4);
        });

        for (const bot of [...this.bots]) {
            const a = Math.atan2(this.y - bot.y, this.x - bot.x);
            const nx = bot.x + Math.cos(a) * (24 + this.field * 4) * dt;
            const ny = bot.y + Math.sin(a) * (24 + this.field * 4) * dt;
            if (!nearWall(nx, ny, 11)) { bot.x = nx; bot.y = ny; }
            bot.cd -= ms;
            if (bot.cd <= 0) {
                bot.cd = Math.max(950, 2100 - this.field * 100);
                this.es.push({ x: bot.x, y: bot.y, vx: Math.cos(a) * 140, vy: Math.sin(a) * 140, life: 2000 });
            }
            const hit = this.bullets.find((b) => dist(b.x, b.y, bot.x, bot.y) < 12);
            if (hit) {
                this.bullets = this.bullets.filter((b) => b !== hit);
                this.bots = this.bots.filter((o) => o !== bot);
                this.explode(bot.x, bot.y);
                this.point(150);
                continue;
            }
            if (dist(bot.x, bot.y, this.x, this.y) < 14 && this.invulnerable <= 0) this.loseLife(() => this.newRoom());
        }

        // Bouncing sentry orb chases across walls.
        this.orb.x += this.orb.vx * dt; this.orb.y += this.orb.vy * dt;
        if (this.orb.x < 24 || this.orb.x > WIDTH - 24) this.orb.vx *= -1;
        if (this.orb.y < 54 || this.orb.y > HEIGHT - 48) this.orb.vy *= -1;
        if (dist(this.orb.x, this.orb.y, this.x, this.y) < 15 && this.invulnerable <= 0) this.loseLife(() => this.newRoom());

        if (this.bots.length === 0) { this.field++; this.point(350, 'fanfare'); this.newRoom(); }
    }

    advise() {
        const b = this.bots[0];
        if (!b) return { x: 0, y: 0, fire: false, warp: false };
        const a = Math.atan2(b.y - this.y, b.x - this.x);
        this.angle = a;
        return { x: Math.cos(a) * 0.2, y: Math.sin(a) * 0.2, fire: true, warp: this.es.length >= 3 && this.specialCd <= 0 };
    }

    draw(v, state) {
        v.stroke([[14, 44], [WIDTH - 14, 44], [WIDTH - 14, HEIGHT - 38], [14, HEIGHT - 38]], true, 1.15);
        for (const [x1, y1, x2, y2] of WALLS) v.stroke([[x1, y1], [x2, y2]], false, 1.1);
        for (const b of this.bots) {
            drawRing(v, b.x, b.y - 6, 4, 6, 0, 0.9);
            v.stroke([[b.x - 7, b.y + 8], [b.x - 5, b.y - 2], [b.x + 5, b.y - 2], [b.x + 7, b.y + 8]], false, 1);
        }
        drawRing(v, this.orb.x, this.orb.y, 9, 8, this.elapsed / 120, 1.1);
        for (const b of this.bullets) v.stroke([[b.x - 3, b.y], [b.x + 3, b.y]], false, 1);
        for (const b of this.es) drawRing(v, b.x, b.y, 2.5, 4, 0, 0.9);
        if (!isBlinking(this)) {
            v.stroke([[this.x, this.y - 10], [this.x + 7, this.y + 8], [this.x, this.y + 3], [this.x - 7, this.y + 8]], true, 1.15);
        }
        this.drawBursts(v);
        drawHud(v, this, state, `RM ${this.field}`);
    }
}

export default {
    id: 'maze-guard', name: 'Maze Guard',
    tagline: 'Outshoot patrol robots inside electrified rooms and evade the bouncing sentry orb.',
    like: { name: 'Berzerk', year: 1982 },
    overlay: 'rgba(86, 240, 255, 0.14)',
    buttons: ['Start', 'Clear', 'Move', 'Fire'],
    prompt: 'Clear the room.',
    games: { a: 'Room 1', b: 'Alert' },
    how: ['Move with the stick; avoid the electrified walls.', 'Button 4 fires in your facing direction.', 'Button 2 clears enemy bolts.'],
    scores: 'Robot 150. Room cleared 350. Extra life at 10,000.',
    create: (o) => new MazeGuard(o),
};
