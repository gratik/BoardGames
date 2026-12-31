import { WIDTH, HEIGHT, VectorGame, clamp, dist, drawBox, drawRing, drawHud, isBlinking } from '../arcade.js';

export class SectorCommand extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = []; this.shots = [];
        this.x = WIDTH / 2; this.y = HEIGHT / 2; this.spawnCd = 550; this.raiders = [];
        this.shields = 100;
    }

    fire() {
        if (this.reload > 0 || this.shots.length >= 3) return;
        this.reload = 180;
        this.shots.push({ tx: this.x, ty: this.y, p: 0 });
        this.sounds.push('shot');
    }

    special() {
        if (this.specialCd > 0) return;
        this.specialCd = 3800;
        for (const r of this.raiders) this.explode(WIDTH / 2 + r.dx * r.z, HEIGHT / 2 + r.dy * r.z);
        this.point(this.raiders.length * 70, 'stage');
        this.raiders = [];
    }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        this.x = clamp(this.x + this.stickX * 190 * dt, 36, WIDTH - 36);
        this.y = clamp(this.y + this.stickY * 190 * dt, 54, HEIGHT - 54);
        if (this.fireHeld) this.fire();

        this.spawnCd -= ms;
        if (this.spawnCd <= 0 && this.raiders.length < 4 + Math.min(3, this.field)) {
            this.spawnCd = Math.max(480, 1100 - this.field * 80);
            this.raiders.push({ dx: (this.rng() - 0.5) * 240, dy: (this.rng() - 0.5) * 280, z: 0.12 });
        }

        for (const s of [...this.shots]) {
            s.p += dt * 3.4;
            if (s.p >= 1) {
                this.shots = this.shots.filter((o) => o !== s);
                const hit = this.raiders.find((r) => dist(WIDTH / 2 + r.dx * r.z, HEIGHT / 2 + r.dy * r.z, s.tx, s.ty) < 22 + r.z * 20);
                if (hit) {
                    this.raiders = this.raiders.filter((o) => o !== hit);
                    this.explode(s.tx, s.ty);
                    this.point(140);
                    this.field = 1 + Math.floor(this.score / 1200);
                }
            }
        }
        for (const r of [...this.raiders]) {
            r.z += (this.mode === 'b' ? 0.34 : 0.26) * dt;
            if (r.z >= 1.08) {
                this.raiders = this.raiders.filter((o) => o !== r);
                this.shields -= 35;
                this.triggerShake(5, 180);
                if (this.shields <= 0) {
                    this.shields = 100;
                    this.loseLife(() => { this.raiders = []; });
                    return;
                }
            }
        }
    }

    advise() {
        const t = [...this.raiders].sort((a, b) => b.z - a.z)[0];
        if (!t) return { x: 0, y: 0, fire: false };
        const tx = WIDTH / 2 + t.dx * t.z, ty = HEIGHT / 2 + t.dy * t.z;
        return { x: Math.sign(tx - this.x), y: Math.sign(ty - this.y), fire: dist(tx, ty, this.x, this.y) < 30, warp: this.raiders.length >= 4 && this.specialCd <= 0 };
    }

    draw(v, state) {
        drawBox(v, WIDTH / 2, HEIGHT / 2, WIDTH - 28, HEIGHT - 84, 0.7);
        for (const r of this.raiders) {
            const rx = WIDTH / 2 + r.dx * r.z, ry = HEIGHT / 2 + r.dy * r.z, sz = 6 + r.z * 26;
            v.stroke([[rx - sz, ry], [rx, ry - sz * 0.45], [rx + sz, ry], [rx, ry + sz * 0.45]], true, 1.05);
            drawRing(v, rx, ry, sz * 0.32, 6, 0, 0.8);
        }
        for (const s of this.shots) {
            const lx = 36 + (s.tx - 36) * s.p, ly = HEIGHT - 52 + (s.ty - (HEIGHT - 52)) * s.p;
            const rx = WIDTH - 36 + (s.tx - (WIDTH - 36)) * s.p;
            v.stroke([[lx, ly], [s.tx, s.ty]], false, 0.9);
            v.stroke([[rx, ly], [s.tx, s.ty]], false, 0.9);
        }
        if (!isBlinking(this)) {
            drawRing(v, this.x, this.y, 12, 8, this.elapsed / 320, 1.1);
            v.stroke([[this.x - 18, this.y], [this.x - 7, this.y]], false, 1);
            v.stroke([[this.x + 7, this.y], [this.x + 18, this.y]], false, 1);
            v.stroke([[this.x, this.y - 18], [this.x, this.y - 7]], false, 1);
            v.stroke([[this.x, this.y + 7], [this.x, this.y + 18]], false, 1);
        }
        this.drawBursts(v);
        drawHud(v, this, state, `SH ${this.shields}`, 'SHIELDS LOST');
    }
}

export default {
    id: 'sector-command', name: 'Sector Command',
    tagline: 'Lock the bridge reticle onto closing raiders and defend every sector.',
    like: { name: 'Star Trek: The Motion Picture', year: 1982 },
    overlay: 'rgba(92, 235, 255, 0.14)',
    buttons: ['Start', 'Pulse', 'Warp', 'Torp'],
    prompt: 'Clear the sector.',
    games: { a: 'Patrol', b: 'Red Alert' },
    how: ['Aim the bridge reticle with the stick.', 'Button 4 fires twin photon bolts at the reticle.', 'Button 2 clears every incoming raider with a shield pulse.'],
    scores: 'Raider 140. Pulse clear 70 each. Extra life at 10,000.',
    create: (o) => new SectorCommand(o),
};
