import { WIDTH, HEIGHT, TAU, VectorGame, clamp, dist, drawRing, drawHud, isBlinking } from '../arcade.js';

export class TrenchEscape extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = []; this.lasers = [];
        this.x = 0; this.y = 0; this.z = 0.1; this.spin = 0; this.gateHp = 2; this.spawnCd = 650;
    }

    fire() {
        if (this.reload > 0) return;
        this.reload = 170;
        this.lasers.push({ tx: WIDTH / 2 + this.x * 110, ty: HEIGHT / 2 + this.y * 120, life: 150 });
        this.sounds.push('shot');
        if (this.z > 0.25 && Math.hypot(this.x, this.y) < 0.45) {
            this.gateHp--;
            this.explode(WIDTH / 2, HEIGHT / 2);
            this.point(100);
            if (this.gateHp <= 0) {
                this.field++; this.point(250, 'fanfare');
                this.z = 0.1; this.gateHp = 2 + Math.min(3, Math.floor(this.field / 2));
            }
        }
    }

    special() {
        if (this.specialCd > 0) return;
        this.specialCd = 3400;
        this.z = 0.1; this.gateHp = 2;
        this.point(80, 'stage');
    }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        this.spin = (this.spin + 0.9 * dt) % TAU;
        this.x = clamp(this.x + this.stickX * 1.9 * dt, -1, 1);
        this.y = clamp(this.y + this.stickY * 1.7 * dt, -1, 1);
        this.lasers = this.lasers.filter((l) => { l.life -= ms; return l.life > 0; });
        if (this.fireHeld) this.fire();

        this.z += (this.mode === 'b' ? 0.34 : 0.24) * dt;
        if (this.z >= 1.05) {
            if (dist(this.x, this.y, Math.cos(this.spin) * 0.45, Math.sin(this.spin) * 0.45) < 0.42 && this.invulnerable <= 0) {
                this.loseLife(() => { this.z = 0.1; });
                return;
            }
            this.z = 0.1;
            this.point(90);
        }
    }

    advise() {
        return { x: Math.sign(-this.x) * 0.5, y: Math.sign(-this.y) * 0.5, fire: Math.hypot(this.x, this.y) < 0.42 };
    }

    draw(v, state) {
        for (let i = 0; i < 4; i++) {
            const p = ((i * 0.25 + this.z * 0.4) % 1);
            drawRing(v, WIDTH / 2, HEIGHT / 2, 26 + p * 145, 6, this.spin * 0.15, 0.55 + p * 0.4);
        }
        const gz = this.z;
        const px = WIDTH / 2 + Math.cos(this.spin) * gz * 105;
        const py = HEIGHT / 2 + Math.sin(this.spin) * gz * 105;
        drawRing(v, px, py, 12 + gz * 28, 4, this.spin, 1.2);
        for (const l of this.lasers) {
            v.stroke([[WIDTH / 2 - 42, HEIGHT - 40], [l.tx, l.ty]], false, 0.9);
            v.stroke([[WIDTH / 2 + 42, HEIGHT - 40], [l.tx, l.ty]], false, 0.9);
        }
        if (!isBlinking(this)) {
            const sx = WIDTH / 2 + this.x * 110, sy = HEIGHT / 2 + this.y * 120;
            v.stroke([[sx, sy - 10], [sx + 16, sy + 8], [sx, sy + 2], [sx - 16, sy + 8]], true, 1.2);
        }
        this.drawBursts(v);
        drawHud(v, this, state, `SC ${this.field}`, 'COLLISION');
    }
}

export default {
    id: 'trench-escape', name: 'Trench Escape',
    tagline: 'Thread a spinning hexagonal shaft and shatter closing bulkhead gates.',
    like: { name: '3D Narrow Escape', year: 1984 },
    overlay: 'rgba(128, 198, 255, 0.14)',
    buttons: ['Start', 'Nova', 'Roll', 'Fire'],
    prompt: 'Thread the pillars.',
    games: { a: 'Corridor', b: 'Gauntlet' },
    how: ['Steer around the spinning shaft with the stick.', 'Button 4 blasts closing bulkhead gates.', 'Button 2 resets the nearest bulkhead with a nova pulse.'],
    scores: 'Gate hit 100. Gate cleared 250. Extra ship at 10,000.',
    create: (o) => new TrenchEscape(o),
};
