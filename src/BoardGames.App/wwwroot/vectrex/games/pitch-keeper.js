import { WIDTH, HEIGHT, VectorGame, clamp, dist, drawBox, drawRing, drawHud, isBlinking } from '../arcade.js';

export class PitchKeeper extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = [];
        this.kickoff();
    }

    kickoff() {
        this.x = WIDTH / 2; this.y = HEIGHT - 96;
        this.ball = { x: WIDTH / 2, y: HEIGHT / 2, vx: 0, vy: 58 };
        this.keeper = { x: WIDTH / 2, y: 74, vx: 72 + this.field * 10 };
        this.defender = { x: 96, y: 215, vx: 66 + this.field * 8 };
    }

    fire() {
        if (dist(this.x, this.y, this.ball.x, this.ball.y) < 34) {
            this.ball.vx = this.stickX * 140;
            this.ball.vy = -240;
            this.sounds.push('shot');
            this.point(25);
        }
    }

    special() {
        if (this.specialCd > 0) return;
        this.specialCd = 2000;
        this.y = Math.max(82, this.y - 44);
        this.fire();
    }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        this.x = clamp(this.x + this.stickX * 175 * dt, 30, WIDTH - 30);
        this.y = clamp(this.y + this.stickY * 155 * dt, 70, HEIGHT - 54);
        if (this.fireHeld) this.fire();

        // Keepers & defender patrol.
        this.keeper.x += Math.sign(this.ball.x - this.keeper.x) * Math.min(Math.abs(this.keeper.vx * dt), 220 * dt);
        this.keeper.x = clamp(this.keeper.x, 118, WIDTH - 118);
        this.defender.x += this.defender.vx * dt;
        if (this.defender.x < 50 || this.defender.x > WIDTH - 50) this.defender.vx *= -1;

        this.ball.x += this.ball.vx * dt;
        this.ball.y += this.ball.vy * dt;
        this.ball.vx *= Math.pow(0.86, dt);
        this.ball.vy *= Math.pow(0.86, dt);
        if (this.ball.x < 28 || this.ball.x > WIDTH - 28) this.ball.vx *= -1;

        if (dist(this.x, this.y, this.ball.x, this.ball.y) < 20) {
            this.ball.vy = -125; this.ball.vx = (this.ball.x - this.x) * 4.2 + this.stickX * 60;
        }
        if (dist(this.keeper.x, this.keeper.y, this.ball.x, this.ball.y) < 20 && this.ball.vy < 0) {
            this.ball.vy = 135;
        }
        if (dist(this.defender.x, this.defender.y, this.ball.x, this.ball.y) < 18) {
            this.ball.vy = Math.abs(this.ball.vy) || 120;
        }

        if (this.ball.y < 58) {
            if (Math.abs(this.ball.x - WIDTH / 2) < 62) {
                this.explode(this.ball.x, 60);
                this.field++;
                this.point(300, 'fanfare');
                this.kickoff();
            } else this.ball.vy = Math.abs(this.ball.vy);
        } else if (this.ball.y > HEIGHT - 42) {
            this.loseLife(() => this.kickoff());
        }
    }

    advise() {
        return { x: Math.sign(this.ball.x - this.x), y: Math.sign(this.ball.y - this.y), fire: dist(this.x, this.y, this.ball.x, this.ball.y) < 34 };
    }

    draw(v, state) {
        drawBox(v, WIDTH / 2, HEIGHT / 2 + 4, WIDTH - 44, HEIGHT - 92, 0.9);
        v.stroke([[22, HEIGHT / 2 + 4], [WIDTH - 22, HEIGHT / 2 + 4]], false, 0.65);
        drawRing(v, WIDTH / 2, HEIGHT / 2 + 4, 34, 12, 0, 0.65);
        drawBox(v, WIDTH / 2, 54, 124, 16, 1.15);
        drawBox(v, this.keeper.x, this.keeper.y, 28, 12, 1.1);
        drawRing(v, this.defender.x, this.defender.y, 9, 6, 0, 1);
        drawRing(v, this.ball.x, this.ball.y, 5, 6, this.elapsed / 120, 1.2);
        if (!isBlinking(this)) {
            drawRing(v, this.x, this.y, 10, 8, 0, 1.2);
            v.stroke([[this.x - 6, this.y], [this.x + 6, this.y]], false, 0.9);
        }
        this.drawBursts(v);
        drawHud(v, this, state, `GL ${this.field - 1}`, 'FULL TIME');
    }
}

export default {
    id: 'pitch-keeper', name: 'Pitch Keeper',
    tagline: 'Outrun defenders and drive shots past the keeper on a glowing pitch.',
    like: { name: 'Heads Up', year: 1983 },
    overlay: 'rgba(98, 255, 168, 0.14)',
    buttons: ['Start', 'Dive', 'Sprint', 'Kick'],
    prompt: 'Win the match.',
    games: { a: 'Friendly', b: 'Cup Final' },
    how: ['Move across the pitch with the stick.', 'Button 4 kicks the ball toward the top goal.', 'Button 2 lunges forward for a quick shot or save.'],
    scores: 'Goal 300. Kick touch 25. Extra life at 10,000.',
    create: (o) => new PitchKeeper(o),
};
