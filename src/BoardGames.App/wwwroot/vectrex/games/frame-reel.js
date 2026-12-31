import { WIDTH, HEIGHT, VectorGame, clamp, drawBox, drawRing, drawHud } from '../arcade.js';

export class FrameReel extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = [];
        this.x = WIDTH / 2; this.y = HEIGHT / 2;
        this.frameIndex = 0;
        this.frames = [
            [{ x: 180, y: 205, r: 22 }],
            [{ x: 180, y: 235, r: 28 }],
            [{ x: 180, y: 270, r: 34 }],
            [{ x: 180, y: 235, r: 28 }],
        ];
    }

    fire() {
        this.frameIndex = (this.frameIndex + 1) % 4;
        this.field = this.frameIndex + 1;
        this.sounds.push('stage');
    }

    special() {
        this.frames[this.frameIndex] = [];
        this.sounds.push('drop');
    }

    update(ms) {
        const dt = ms / 1000;
        this.tickTimers(ms);
        this.x = clamp(this.x + this.stickX * 150 * dt, 34, WIDTH - 34);
        this.y = clamp(this.y + this.stickY * 150 * dt, 70, HEIGHT - 70);
        if (this.thrustHeld && this.reload <= 0) {
            this.reload = 180;
            this.frames[this.frameIndex].push({ x: this.x, y: this.y, r: 16 });
            if (this.frames[this.frameIndex].length > 16) this.frames[this.frameIndex].shift();
            this.point(10, 'point');
        }
        if (this.mode === 'b' && Math.floor((this.elapsed + ms) / 280) !== Math.floor(this.elapsed / 280)) {
            this.frameIndex = (this.frameIndex + 1) % 4;
            this.field = this.frameIndex + 1;
        }
    }

    advise() {
        return { x: Math.sin(this.elapsed / 600) * 0.4, y: 0, thrust: false, fire: false };
    }

    draw(v, state) {
        drawBox(v, WIDTH / 2, HEIGHT / 2, WIDTH - 48, HEIGHT - 118, 0.75);
        const prev = this.frames[(this.frameIndex + 3) % 4];
        for (const s of prev) drawRing(v, s.x, s.y, s.r, 8, 0, 0.45);
        for (const s of this.frames[this.frameIndex]) drawRing(v, s.x, s.y, s.r, 8, this.elapsed / 280, 1.2);
        drawRing(v, this.x, this.y, 6, 4, Math.PI / 4, 1);
        for (let i = 0; i < 4; i++) {
            drawBox(v, 114 + i * 44, HEIGHT - 48, 28, 12, i === this.frameIndex ? 1.4 : 0.65);
        }
        drawHud(v, this, state, `F ${this.frameIndex + 1}/4`, 'DONE');
    }
}

export default {
    id: 'frame-reel', name: 'Frame Reel',
    tagline: 'Sketch four phosphor key-frames and flip them into a looping vector animation.',
    like: { name: 'AnimAction', year: 1984 },
    overlay: 'rgba(255, 152, 208, 0.14)',
    buttons: ['Start', 'Clear', 'Stamp', 'Next'],
    prompt: 'Animate your reel.',
    games: { a: 'Edit', b: 'Playback' },
    how: ['Move the cursor with the stick and hold Button 3 to stamp glowing rings.', 'Button 4 advances to the next animation frame (1–4).', 'Button 2 clears the active frame; Playback mode auto-loops your reel.'],
    scores: 'Animation studio: points count every ring added to your reel.',
    create: (o) => new FrameReel(o),
};
