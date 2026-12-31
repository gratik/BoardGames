import { WIDTH, HEIGHT, VectorGame, clamp, dist, drawRing, drawHud, isBlinking } from '../arcade.js';

export class DepthMines extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = []; this.lasers = [];
        this.x = WIDTH / 2; this.y = HEIGHT / 2; this.spawnCd = 550; this.mines = [];
    }

    fire() {
        if (this.reload > 0 || this.lasers.length >= 3) return;
        this.reload = 160;
        this.lasers.push({ tx: this.x, ty: this.y, life: 160 });
        this.sounds.push('shot');
        const hit = this.mines.find((m) => dist(this.screenX(m), this.screenY(m), this.x, this.y) < 16 + m.z * 26);
        if (hit) {
            this.mines = this.mines.filter((o) => o !== hit);
            this.explode(this.screenX(hit), this.screenY(hit));
            this.point(140);
            this.field = 1 + Math.floor(this.score / 1200);
        }
    }

    special() {
        if (this.specialCd > 0) return;
        this.specialCd = 3600;
        for (const m of this.mines) this.explode(this.screenX(m), this.screenY(m));
        this.point(this.mines.length * 60, 'stage');
        this.mines = [];
    }

    screenX(m) { return WIDTH / 2 + m.dx * m.z; }
    screenY(m) { return HEIGHT / 2 + m.dy * m.z; }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        this.x = clamp(this.x + this.stickX * 195 * dt, 34, WIDTH - 34);
        this.y = clamp(this.y + this.stickY * 195 * dt, 58, HEIGHT - 58);
        this.lasers = this.lasers.filter((l) => { l.life -= ms; return l.life > 0; });
        if (this.fireHeld) this.fire();

        this.spawnCd -= ms;
        if (this.spawnCd <= 0 && this.mines.length < 6) {
            this.spawnCd = Math.max(460, 1050 - this.field * 65);
            this.mines.push({ dx: (this.rng() - 0.5) * 240, dy: (this.rng() - 0.5) * 290, z: 0.1 });
        }
        for (const m of [...this.mines]) {
            m.z += (this.mode === 'b' ? 0.34 : 0.25) * dt;
            if (m.z >= 1.12) {
                this.mines = this.mines.filter((o) => o !== m);
                if (this.invulnerable <= 0) { this.loseLife(() => { this.mines = []; }); return; }
            }
        }
    }

    advise() {
        const m = [...this.mines].sort((a, b) => b.z - a.z)[0];
        if (!m) return { x: 0, y: 0, fire: false };
        const tx = this.screenX(m), ty = this.screenY(m);
        return { x: Math.sign(tx - this.x), y: Math.sign(ty - this.y), fire: dist(tx, ty, this.x, this.y) < 28, warp: this.mines.length >= 4 && this.specialCd <= 0 };
    }

    draw(v, state) {
        for (let r = 0; r < 3; r++) drawRing(v, WIDTH / 2, HEIGHT / 2, 48 + r * 52, 8, this.elapsed / 900, 0.45);
        for (const m of this.mines) {
            const mx = this.screenX(m), my = this.screenY(m), r = 6 + m.z * 26;
            const sep = 1 + m.z * 5;
            drawRing(v, mx - sep, my, r, 6, this.elapsed / 260, 0.8);
            drawRing(v, mx + sep, my, r, 6, this.elapsed / 260, 1.1);
        }
        for (const l of this.lasers) {
            v.stroke([[WIDTH / 2 - 40, HEIGHT - 40], [l.tx, l.ty]], false, 0.9);
            v.stroke([[WIDTH / 2 + 40, HEIGHT - 40], [l.tx, l.ty]], false, 0.9);
        }
        if (!isBlinking(this)) {
            drawRing(v, this.x, this.y, 12, 6, 0, 1.15);
        }
        this.drawBursts(v);
        drawHud(v, this, state, `DP ${this.field}`, 'IMPACT');
    }
}

export default {
    id: 'depth-mines', name: 'Depth Mines',
    tagline: 'Track stereo wire-mines plunging out of deep space before impact.',
    like: { name: '3D MineStorm', year: 1983 },
    overlay: 'rgba(108, 255, 178, 0.14)',
    buttons: ['Start', 'Pulse', 'Thrust', 'Fire'],
    prompt: 'Clear deep space.',
    games: { a: 'Deep Field', b: 'Storm' },
    how: ['Steer the gunsight with the stick.', 'Button 4 blasts closing depth mines.', 'Button 2 clears every mine with a pulse wave.'],
    scores: 'Mine 140. Pulse clear 60 each. Extra ship at 10,000.',
    create: (o) => new DepthMines(o),
};
