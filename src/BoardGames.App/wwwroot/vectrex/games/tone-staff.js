import { WIDTH, HEIGHT, VectorGame, clamp, drawBox, drawRing, drawHud } from '../arcade.js';

const STEPS = 8;
const NOTES = 5;

export class ToneStaff extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = [];
        this.x = WIDTH / 2; this.y = HEIGHT / 2;
        this.step = 0; this.playing = true; this.playCd = 280;
        this.grid = Array.from({ length: STEPS }, (_, c) => (c % 2 === 0 ? (c / 2) % NOTES : -1));
    }

    fire() {
        const c = clamp(Math.floor((this.x - 42) / 34), 0, STEPS - 1);
        const r = clamp(Math.floor((this.y - 140) / 40), 0, NOTES - 1);
        this.grid[c] = this.grid[c] === r ? -1 : r;
        this.point(15, 'point');
    }

    special() {
        this.grid = Array(STEPS).fill(-1);
        this.sounds.push('drop');
    }

    update(ms) {
        const dt = ms / 1000;
        this.tickTimers(ms);
        this.x = clamp(this.x + this.stickX * 150 * dt, 42, 42 + STEPS * 34 - 4);
        this.y = clamp(this.y + this.stickY * 140 * dt, 140, 140 + NOTES * 40 - 4);
        if (this.thrustHeld && this.reload <= 0) { this.reload = 260; this.playing = !this.playing; }
        if (this.playing) {
            this.playCd -= ms;
            if (this.playCd <= 0) {
                this.playCd = this.mode === 'b' ? 210 : 300;
                this.step = (this.step + 1) % STEPS;
                if (this.grid[this.step] >= 0) this.sounds.push('low');
            }
        }
    }

    advise() {
        return { x: Math.sin(this.elapsed / 700) * 0.4, y: 0, thrust: false, fire: false };
    }

    draw(v, state) {
        for (let r = 0; r < NOTES; r++) {
            const y = 160 + r * 40;
            v.stroke([[36, y], [WIDTH - 36, y]], false, 0.7);
        }
        const sx = 58 + this.step * 34;
        v.stroke([[sx, 134], [sx, 344]], false, 0.9);
        for (let c = 0; c < STEPS; c++) {
            if (this.grid[c] < 0) continue;
            drawRing(v, 58 + c * 34, 160 + this.grid[c] * 40, c === this.step ? 10 : 7, 8, 0, c === this.step ? 1.4 : 1.05);
        }
        drawBox(v, this.x, this.y, 18, 18, 0.95);
        drawHud(v, this, state, `ST ${this.step + 1}/${STEPS}`, 'DONE');
    }
}

export default {
    id: 'tone-staff', name: 'Tone Staff',
    tagline: 'Place glowing notes across a five-line staff and play back your phosphor loop.',
    like: { name: 'Melody Master', year: 1984 },
    overlay: 'rgba(116, 228, 255, 0.14)',
    buttons: ['Start', 'Clear', 'Play', 'Note'],
    prompt: 'Compose on the staff.',
    games: { a: 'Moderate', b: 'Allegro' },
    how: ['Move the cursor over the five staff lines with the stick.', 'Button 4 toggles a note at the cursor.', 'Button 3 pauses or resumes playback; Button 2 clears the loop.'],
    scores: 'Music studio: compose and loop your own piezo pattern.',
    create: (o) => new ToneStaff(o),
};
