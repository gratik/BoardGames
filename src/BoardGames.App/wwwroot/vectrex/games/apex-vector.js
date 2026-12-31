import { WIDTH, HEIGHT, VectorGame, clamp, drawBox, drawHud, isBlinking } from '../arcade.js';

export class ApexVector extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = []; this.x = 0; this.y = HEIGHT - 76; this.speed = 180;
        this.cars = []; this.spawnCd = 600; this.roadShift = 0; this.dist = 0;
    }

    fire() { this.speed = Math.min(340, this.speed + 50); }
    special() { this.speed = Math.max(120, this.speed - 60); }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        const targetSp = this.thrustHeld ? 310 : this.mode === 'b' ? 250 : 210;
        this.speed += (targetSp - this.speed) * Math.min(1, dt * 3);
        this.x = clamp(this.x + this.stickX * 1.9 * dt, -1, 1);
        this.dist += this.speed * dt;
        this.roadShift = (this.roadShift + this.speed * dt * 0.4) % 40;
        if (Math.floor(this.dist / 120) > this.score / 50 - 0.1) this.point(25);
        this.field = 1 + Math.floor(this.score / 1500);

        this.spawnCd -= ms;
        if (this.spawnCd <= 0 && this.cars.length < 4) {
            this.spawnCd = Math.max(480, 1200 - this.field * 80);
            this.cars.push({ lane: [-0.65, 0, 0.65][Math.floor(this.rng() * 3)], z: 0.08 });
        }
        for (const c of [...this.cars]) {
            c.z += (this.speed / 260) * 0.65 * dt;
            if (c.z > 0.88 && c.z < 1.04 && Math.abs(c.lane - this.x) < 0.34 && this.invulnerable <= 0) {
                this.cars = this.cars.filter((o) => o !== c);
                this.loseLife(() => { this.x = 0; this.cars = []; });
                return;
            }
            if (c.z >= 1.12) { this.cars = this.cars.filter((o) => o !== c); this.point(60); }
        }
    }

    advise() {
        const close = this.cars.filter((c) => c.z > 0.45).sort((a, b) => b.z - a.z)[0];
        if (!close || Math.abs(close.lane - this.x) > 0.38) return { x: 0, thrust: true, fire: false };
        return { x: close.lane >= 0 ? -1 : 1, thrust: false, fire: false };
    }

    draw(v, state) {
        const horizon = 135;
        v.stroke([[0, horizon], [WIDTH, horizon]], false, 0.8);
        v.stroke([[WIDTH / 2 - 22, horizon], [20, HEIGHT - 32]], false, 1.1);
        v.stroke([[WIDTH / 2 + 22, horizon], [WIDTH - 20, HEIGHT - 32]], false, 1.1);
        for (let i = 0; i < 6; i++) {
            const z = ((i * 40 + this.roadShift) % 240) / 240;
            const y = horizon + z * z * (HEIGHT - 32 - horizon);
            v.stroke([[WIDTH / 2 - 4 - z * 8, y], [WIDTH / 2 + 4 + z * 8, y]], false, 0.8);
        }
        for (const c of this.cars) {
            const p = Math.min(1, c.z);
            const sx = WIDTH / 2 + c.lane * (20 + p * 145);
            const sy = horizon + p * p * (HEIGHT - 54 - horizon);
            drawBox(v, sx, sy, 10 + p * 34, 8 + p * 24, 1);
        }
        const px = WIDTH / 2 + this.x * 130;
        if (!isBlinking(this)) {
            drawBox(v, px, this.y, 44, 24, 1.2);
            v.stroke([[px - 18, this.y - 12], [px - 12, this.y - 22], [px + 12, this.y - 22], [px + 18, this.y - 12]], false, 1);
        }
        this.drawBursts(v);
        drawHud(v, this, state, `${Math.round(this.speed)}KPH`, 'CRASHED');
    }
}

export default {
    id: 'apex-vector', name: 'Apex Vector',
    tagline: 'Race down a glowing vector highway and weave through oncoming traffic.',
    like: { name: 'Hyperchase', year: 1982 },
    overlay: 'rgba(77, 232, 255, 0.14)',
    buttons: ['Start', 'Brake', 'Gas', 'Boost'],
    prompt: 'Hit the apex.',
    games: { a: 'Cruise', b: 'Grand Prix' },
    how: ['Steer left and right with the stick.', 'Hold Button 3 or Up to accelerate.', 'Button 2 brakes sharply into tight gaps.'],
    scores: 'Car passed 60. Distance bonus every stretch. Extra life at 10,000.',
    create: (o) => new ApexVector(o),
};
