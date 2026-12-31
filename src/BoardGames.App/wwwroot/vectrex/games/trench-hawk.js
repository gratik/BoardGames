import { WIDTH, HEIGHT, VectorGame, clamp, dist, drawRing, drawHud, isBlinking } from '../arcade.js';

export class TrenchHawk extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = []; this.lasers = [];
        this.x = WIDTH / 2; this.y = HEIGHT / 2 + 12;
        this.scroll = 0; this.spawnCd = 450; this.ships = [];
    }

    fire() {
        if (this.reload > 0 || this.lasers.length >= 4) return;
        this.reload = 150;
        this.lasers.push({ tx: this.x, ty: this.y, life: 160 });
        this.sounds.push('shot');
        const hit = this.ships.find((s) => dist(this.screenX(s), this.screenY(s), this.x, this.y) < 18 + s.z * 18);
        if (hit) {
            this.ships = this.ships.filter((o) => o !== hit);
            this.explode(this.screenX(hit), this.screenY(hit));
            this.point(hit.kind === 'ace' ? 220 : 120);
            this.field = 1 + Math.floor(this.score / 1500);
        }
    }

    special() {
        if (this.specialCd > 0) return;
        this.specialCd = 3600;
        for (const s of this.ships) this.explode(this.screenX(s), this.screenY(s));
        this.point(this.ships.length * 60, 'stage');
        this.ships = [];
    }

    screenX(s) { return WIDTH / 2 + s.lane * (20 + s.z * 135); }
    screenY(s) { return 118 + s.z * 230 + Math.sin(this.elapsed / 260 + s.phase) * 18 * s.z; }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        this.scroll = (this.scroll + (this.thrustHeld ? 160 : 100) * dt) % 40;
        this.x = clamp(this.x + this.stickX * 200 * dt, 34, WIDTH - 34);
        this.y = clamp(this.y + this.stickY * 180 * dt, 78, HEIGHT - 68);
        this.lasers = this.lasers.filter((l) => { l.life -= ms; return l.life > 0; });
        if (this.fireHeld) this.fire();

        this.spawnCd -= ms;
        if (this.spawnCd <= 0 && this.ships.length < 5) {
            this.spawnCd = Math.max(420, 950 - this.field * 70);
            this.ships.push({
                lane: (this.rng() - 0.5) * 1.5,
                z: 0.08,
                phase: this.rng() * 6,
                kind: this.rng() < 0.35 ? 'ace' : 'drone',
            });
        }
        for (const s of [...this.ships]) {
            s.z += (this.mode === 'b' ? 0.36 : 0.27) * dt;
            if (s.z >= 1.12) {
                this.ships = this.ships.filter((o) => o !== s);
                if (this.invulnerable <= 0) { this.loseLife(() => { this.ships = []; }); return; }
            }
        }
    }

    advise() {
        const s = [...this.ships].sort((a, b) => b.z - a.z)[0];
        if (!s) return { x: 0, y: 0, fire: false };
        const tx = this.screenX(s), ty = this.screenY(s);
        return { x: Math.sign(tx - this.x), y: Math.sign(ty - this.y), fire: dist(tx, ty, this.x, this.y) < 26, warp: this.ships.length >= 4 && this.specialCd <= 0 };
    }

    draw(v, state) {
        const hy = 112;
        v.stroke([[WIDTH / 2 - 22, hy], [14, HEIGHT - 34]], false, 1);
        v.stroke([[WIDTH / 2 + 22, hy], [WIDTH - 14, HEIGHT - 34]], false, 1);
        for (let i = 0; i < 6; i++) {
            const z = ((i * 40 + this.scroll) % 240) / 240;
            const y = hy + z * z * (HEIGHT - 34 - hy);
            v.stroke([[WIDTH / 2 - 22 - z * 144, y], [WIDTH / 2 + 22 + z * 144, y]], false, 0.55);
        }
        for (const s of this.ships) {
            const sx = this.screenX(s), sy = this.screenY(s), sz = 5 + s.z * 18;
            v.stroke([[sx - sz, sy], [sx, sy - sz * 0.6], [sx + sz, sy], [sx, sy + sz * 0.35]], true, 1.05);
        }
        for (const l of this.lasers) {
            v.stroke([[46, HEIGHT - 40], [l.tx, l.ty]], false, 0.85);
            v.stroke([[WIDTH - 46, HEIGHT - 40], [l.tx, l.ty]], false, 0.85);
        }
        if (!isBlinking(this)) {
            drawRing(v, this.x, this.y, 10, 4, Math.PI / 4, 1.1);
            v.stroke([[this.x - 16, this.y], [this.x + 16, this.y]], false, 0.7);
            v.stroke([[this.x, this.y - 16], [this.x, this.y + 16]], false, 0.7);
        }
        this.drawBursts(v);
        drawHud(v, this, state, `WK ${this.field}`);
    }
}

export default {
    id: 'trench-hawk', name: 'Trench Hawk',
    tagline: 'Fly deep into the canyon trench and pick off incoming wing-fighters.',
    like: { name: 'Starhawk', year: 1982 },
    overlay: 'rgba(255, 212, 84, 0.14)',
    buttons: ['Start', 'Bomb', 'Boost', 'Fire'],
    prompt: 'Sweep the trench.',
    games: { a: 'Run', b: 'Blitz' },
    how: ['Steer the gunsight with the stick.', 'Button 4 fires converging trench lasers.', 'Button 2 detonates every ship in the canyon.'],
    scores: 'Drone 120. Ace 220. Bomb clear 60 each. Extra life at 10,000.',
    create: (o) => new TrenchHawk(o),
};
