import { WIDTH, HEIGHT, VectorGame, clamp, dist, drawRing, drawHud, isBlinking } from '../arcade.js';

export class GridWeave extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = []; this.bullets = []; this.targets = [];
        this.x = WIDTH / 2; this.y = HEIGHT - 82; this.scroll = 0; this.spawnCd = 500;
    }

    fire() {
        if (this.reload > 0 || this.bullets.length >= 4) return;
        this.reload = 170;
        this.bullets.push({ x: this.x, y: this.y - 12, vy: -260, life: 1300 });
        this.sounds.push('shot');
    }

    special() {
        if (this.specialCd > 0) return;
        this.specialCd = 2800;
        const pods = this.targets.filter((t) => t.kind === 'pod' && dist(t.x, t.y, this.x, this.y) < 120);
        for (const p of pods) { this.explode(p.x, p.y); this.point(220, 'home'); }
        this.targets = this.targets.filter((t) => !pods.includes(t));
    }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        this.scroll = (this.scroll + (this.thrustHeld ? 140 : 90) * dt) % 44;
        this.x = clamp(this.x + this.stickX * 165 * dt, 34, WIDTH - 34);
        this.y = clamp(this.y + this.stickY * 130 * dt, 100, HEIGHT - 54);
        if (this.fireHeld) this.fire();

        this.spawnCd -= ms;
        if (this.spawnCd <= 0 && this.targets.length < 6) {
            this.spawnCd = Math.max(460, 1000 - this.field * 60);
            this.targets.push({ x: 46 + this.rng() * (WIDTH - 92), y: 74, kind: this.rng() < 0.35 ? 'pod' : 'weaver', sp: 56 + this.field * 6 });
        }
        this.bullets = this.bullets.filter((b) => { b.y += b.vy * dt; b.life -= ms; return b.life > 0 && b.y > 46; });

        for (const t of [...this.targets]) {
            t.y += t.sp * dt;
            const hit = this.bullets.find((b) => dist(b.x, b.y, t.x, t.y) < 18);
            if (hit) {
                this.bullets = this.bullets.filter((b) => b !== hit);
                this.targets = this.targets.filter((o) => o !== t);
                this.explode(t.x, t.y);
                this.point(t.kind === 'pod' ? 180 : 120);
                this.field = 1 + Math.floor(this.score / 1200);
                continue;
            }
            if (dist(t.x, t.y, this.x, this.y) < 18) {
                this.targets = this.targets.filter((o) => o !== t);
                if (t.kind === 'pod') this.point(220, 'home');
                else if (this.invulnerable <= 0) { this.loseLife(() => { this.targets = []; }); return; }
                continue;
            }
            if (t.y > HEIGHT - 28) this.targets = this.targets.filter((o) => o !== t);
        }
    }

    advise() {
        const t = this.targets[0];
        if (!t) return { x: 0, y: 0, fire: false };
        return { x: Math.sign(t.x - this.x), y: 0, fire: t.kind !== 'pod' && Math.abs(t.x - this.x) < 28, warp: t.kind === 'pod' && dist(t.x, t.y, this.x, this.y) < 110 };
    }

    draw(v, state) {
        for (let i = 0; i < 6; i++) {
            const x = 36 + i * 57;
            v.stroke([[WIDTH / 2 + (x - WIDTH / 2) * 0.25, 62], [x, HEIGHT - 36]], false, 0.6);
        }
        for (let y = 62 + this.scroll; y < HEIGHT - 36; y += 44) {
            v.stroke([[20, y], [WIDTH - 20, y]], false, 0.6);
        }
        for (const t of this.targets) {
            if (t.kind === 'pod') drawRing(v, t.x, t.y, 8, 4, this.elapsed / 140, 1.1);
            else v.stroke([[t.x - 12, t.y - 6], [t.x, t.y + 10], [t.x + 12, t.y - 6], [t.x, t.y - 12]], true, 1.1);
        }
        for (const b of this.bullets) v.stroke([[b.x, b.y - 5], [b.x, b.y + 5]], false, 1);
        if (!isBlinking(this)) {
            v.stroke([[this.x, this.y - 12], [this.x + 10, this.y + 8], [this.x, this.y + 4], [this.x - 10, this.y + 8]], true, 1.2);
        }
        this.drawBursts(v);
        drawHud(v, this, state, `WEB ${this.field}`);
    }
}

export default {
    id: 'grid-weave', name: 'Grid Weave',
    tagline: 'Race across a glowing wire-mesh web, blasting weavers and harvesting pods.',
    like: { name: 'Web Wars', year: 1983 },
    overlay: 'rgba(182, 132, 255, 0.14)',
    buttons: ['Start', 'Rod', 'Boost', 'Fire'],
    prompt: 'Harvest the web.',
    games: { a: 'Weave', b: 'Swarm' },
    how: ['Pilot across the mesh with the stick.', 'Button 4 fires lasers down your lane.', 'Button 2 activates the capture rod to harvest nearby diamond pods.'],
    scores: 'Weaver 120. Pod harvested 220. Extra ship at 10,000.',
    create: (o) => new GridWeave(o),
};
