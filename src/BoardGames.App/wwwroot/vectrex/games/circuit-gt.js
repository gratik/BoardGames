import { WIDTH, HEIGHT, VectorGame, clamp, drawBox, drawHud, isBlinking } from '../arcade.js';

export class CircuitGt extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = [];
        this.x = 0; this.y = HEIGHT - 74; this.speed = 190; this.highGear = false;
        this.roadShift = 0; this.curve = 0; this.dist = 0; this.cars = []; this.spawnCd = 550;
    }

    fire() { this.highGear = !this.highGear; this.sounds.push('stage'); }
    special() { this.speed = Math.max(120, this.speed - 80); }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        const cap = this.highGear ? 350 : 250;
        const target = this.thrustHeld ? cap : 185;
        this.speed += (target - this.speed) * Math.min(1, dt * 3);
        this.curve = Math.sin(this.elapsed / 2600) * (this.mode === 'b' ? 0.85 : 0.55);
        this.x = clamp(this.x + (this.stickX * 1.9 - this.curve * 0.45) * dt, -1, 1);
        this.dist += this.speed * dt;
        this.roadShift = (this.roadShift + this.speed * dt * 0.45) % 40;
        if (Math.floor(this.dist / 130) > this.score / 30 - 0.1) this.point(30);
        this.field = 1 + Math.floor(this.dist / 3000);

        this.spawnCd -= ms;
        if (this.spawnCd <= 0 && this.cars.length < 4) {
            this.spawnCd = Math.max(460, 1100 - this.field * 70);
            this.cars.push({ lane: [-0.62, 0, 0.62][Math.floor(this.rng() * 3)], z: 0.08 });
        }
        for (const c of [...this.cars]) {
            c.z += (this.speed / 260) * 0.68 * dt;
            if (c.z > 0.88 && c.z < 1.04 && Math.abs(c.lane - this.x) < 0.34 && this.invulnerable <= 0) {
                this.cars = this.cars.filter((o) => o !== c);
                this.loseLife(() => { this.x = 0; this.cars = []; this.highGear = false; });
                return;
            }
            if (c.z >= 1.12) { this.cars = this.cars.filter((o) => o !== c); this.point(80); }
        }
    }

    advise() {
        const close = this.cars.filter((c) => c.z > 0.4).sort((a, b) => b.z - a.z)[0];
        if (!close || Math.abs(close.lane - this.x) > 0.4) return { x: this.curve * 0.4, thrust: true, fire: false };
        return { x: close.lane >= 0 ? -1 : 1, thrust: false, fire: false };
    }

    draw(v, state) {
        const horizon = 132;
        const cx = WIDTH / 2 + this.curve * 54;
        v.stroke([[0, horizon], [WIDTH, horizon]], false, 0.8);
        v.stroke([[cx - 18, horizon], [18, HEIGHT - 34]], false, 1.15);
        v.stroke([[cx + 18, horizon], [WIDTH - 18, HEIGHT - 34]], false, 1.15);
        for (let i = 0; i < 6; i++) {
            const z = ((i * 40 + this.roadShift) % 240) / 240;
            const y = horizon + z * z * (HEIGHT - 34 - horizon);
            const lx = cx + (WIDTH / 2 - cx) * z;
            v.stroke([[lx - 3 - z * 7, y], [lx + 3 + z * 7, y]], false, 0.8);
        }
        for (const c of this.cars) {
            const p = Math.min(1, c.z);
            const sx = (cx + (WIDTH / 2 - cx) * p) + c.lane * (18 + p * 145);
            const sy = horizon + p * p * (HEIGHT - 54 - horizon);
            drawBox(v, sx, sy, 10 + p * 34, 8 + p * 22, 1);
        }
        if (!isBlinking(this)) {
            const px = WIDTH / 2 + this.x * 130;
            drawBox(v, px, this.y, 42, 20, 1.2);
            v.stroke([[px - 14, this.y - 10], [px - 8, this.y - 18], [px + 8, this.y - 18], [px + 14, this.y - 10]], false, 1);
        }
        this.drawBursts(v);
        drawHud(v, this, state, `${this.highGear ? 'HI' : 'LO'} ${Math.round(this.speed)}`, 'OFF TRACK');
    }
}

export default {
    id: 'circuit-gt', name: 'Circuit GT',
    tagline: 'Hold curving apexes, shift into high gear, and pass rival racers.',
    like: { name: 'Pole Position', year: 1983 },
    overlay: 'rgba(255, 148, 86, 0.14)',
    buttons: ['Start', 'Brake', 'Gas', 'Gear'],
    prompt: 'Qualify on time.',
    games: { a: 'Qualify', b: 'Grand Prix' },
    how: ['Steer through sweeping turns with the stick.', 'Hold Button 3 or Up for throttle.', 'Button 4 shifts between low and high gear; Button 2 brakes.'],
    scores: 'Car passed 80. Distance bonus every stretch. Extra life at 10,000.',
    create: (o) => new CircuitGt(o),
};
