import { WIDTH, HEIGHT, VectorGame, clamp, drawHud, isBlinking } from '../arcade.js';

export class RailRush extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = [];
        this.x = 0; this.y = HEIGHT - 76; this.scroll = 0; this.beamZ = 0.08;
        this.beamSide = 0; this.duck = 0;
    }

    fire() { this.duck = 420; this.sounds.push('drop'); }
    special() { this.duck = 420; this.sounds.push('stage'); }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        this.duck = Math.max(0, this.duck - ms);
        const speed = this.thrustHeld ? 1.45 : this.mode === 'b' ? 1.25 : 0.95;
        this.scroll = (this.scroll + 110 * speed * dt) % 40;
        const bank = Math.sin(this.elapsed / 1900) * 0.55;
        this.x = clamp(this.x + (this.stickX * 1.9 - bank * 0.35) * dt, -1, 1);

        this.beamZ += 0.44 * speed * dt;
        if (this.beamZ >= 1.05) {
            const hitCenter = this.beamSide === 0 && this.duck <= 0;
            const hitSide = this.beamSide !== 0 && Math.sign(this.x) === this.beamSide;
            if ((hitCenter || hitSide) && this.invulnerable <= 0) {
                this.loseLife(() => { this.beamZ = 0.08; });
                return;
            }
            this.point(120);
            this.field = 1 + Math.floor(this.score / 1200);
            this.beamZ = 0.08;
            this.beamSide = [-1, 0, 1][Math.floor(this.rng() * 3)];
        }
    }

    advise() {
        if (this.beamSide === 0) return { x: 0, fire: this.beamZ > 0.72, thrust: true };
        return { x: -this.beamSide, fire: false, thrust: true };
    }

    draw(v, state) {
        const hy = 128;
        const sw = Math.sin(this.elapsed / 1900) * 34;
        for (const side of [-1, 1]) {
            v.stroke([[WIDTH / 2 + sw + side * 14, hy], [WIDTH / 2 + side * 142, HEIGHT - 36]], false, 1.15);
            v.stroke([[WIDTH / 2 + sw + side * 26, hy + 8], [WIDTH / 2 + side * 162, HEIGHT - 28]], false, 0.7);
        }
        for (let i = 0; i < 6; i++) {
            const z = ((i * 40 + this.scroll) % 240) / 240;
            const cx = WIDTH / 2 + sw * (1 - z);
            const y = hy + z * z * (HEIGHT - 36 - hy);
            v.stroke([[cx - (14 + z * 128), y], [cx + (14 + z * 128), y]], false, 0.8);
        }
        const bz = this.beamZ;
        const bx = WIDTH / 2 + sw * (1 - bz) + this.beamSide * bz * 85;
        const by = hy + bz * bz * (HEIGHT - 78 - hy);
        v.stroke([[bx - bz * 68, by], [bx + bz * 68, by]], false, 1.6);
        if (!isBlinking(this)) {
            const px = WIDTH / 2 + this.x * 95;
            const py = this.duck > 0 ? this.y + 12 : this.y;
            v.stroke([[px - 22, py], [px, py - 14], [px + 22, py]], false, 1.25);
        }
        this.drawBursts(v);
        drawHud(v, this, state, `RL ${this.field}`, 'DERAILED');
    }
}

export default {
    id: 'rail-rush', name: 'Rail Rush',
    tagline: 'Bank down twin stereo coaster rails and duck beneath overhead steel beams.',
    like: { name: '3D Crazy Coaster', year: 1984 },
    overlay: 'rgba(255, 168, 92, 0.14)',
    buttons: ['Start', 'Brace', 'Fast', 'Duck'],
    prompt: 'Ride the rails.',
    games: { a: 'Track', b: 'Extreme' },
    how: ['Lean left and right with the stick to dodge side beams.', 'Press Button 4 or Button 2 to duck beneath centre beams.', 'Hold Button 3 for extra speed.'],
    scores: 'Beam cleared 120. Extra cart at 10,000.',
    create: (o) => new RailRush(o),
};
