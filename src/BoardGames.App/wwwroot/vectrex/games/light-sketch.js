import { WIDTH, HEIGHT, VectorGame, clamp, drawRing, drawHud } from '../arcade.js';

export class LightSketch extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = [];
        this.x = WIDTH / 2; this.y = HEIGHT / 2;
        this.strokes = [[[120, 290], [180, 175], [240, 290], [135, 220], [225, 220], [120, 290]]];
        this.current = null;
        this.stamps = [];
    }

    fire() {
        this.stamps.push({ x: this.x, y: this.y, r: 10 + (this.stamps.length % 3) * 6 });
        if (this.stamps.length > 24) this.stamps.shift();
        this.point(20, 'point');
    }

    special() {
        this.strokes = [];
        this.stamps = [];
        this.current = null;
        this.sounds.push('drop');
    }

    update(ms) {
        const dt = ms / 1000;
        this.tickTimers(ms);
        this.x = clamp(this.x + this.stickX * 150 * dt, 26, WIDTH - 26);
        this.y = clamp(this.y + this.stickY * 150 * dt, 58, HEIGHT - 48);
        if (this.thrustHeld) {
            if (!this.current) { this.current = [[this.x, this.y]]; this.strokes.push(this.current); }
            else {
                const last = this.current.at(-1);
                if (Math.hypot(this.x - last[0], this.y - last[1]) > 6) {
                    this.current.push([this.x, this.y]);
                    this.point(5);
                }
            }
        } else {
            this.current = null;
        }
        if (this.strokes.length > 24) this.strokes.shift();
    }

    advise() {
        return { x: Math.cos(this.elapsed / 500) * 0.6, y: Math.sin(this.elapsed / 500) * 0.6, thrust: false, fire: false };
    }

    draw(v, state) {
        for (const s of this.strokes) if (s.length >= 2) v.stroke(s, false, 1.15);
        for (const st of this.stamps) drawRing(v, st.x, st.y, st.r, 5, this.elapsed / 320, 1);
        drawRing(v, this.x, this.y, 7, 4, this.elapsed / 220, 1.2);
        v.stroke([[this.x - 11, this.y], [this.x + 11, this.y]], false, 0.7);
        v.stroke([[this.x, this.y - 11], [this.x, this.y + 11]], false, 0.7);
        drawHud(v, this, state, `INK ${this.strokes.length + this.stamps.length}`, 'DONE');
    }
}

export default {
    id: 'light-sketch', name: 'Light Sketch',
    tagline: 'Trace glowing vector lines and stamp geometric stars across the phosphor glass.',
    like: { name: 'Art Master', year: 1983 },
    overlay: 'rgba(128, 255, 224, 0.14)',
    buttons: ['Start', 'Clear', 'Brush', 'Stamp'],
    prompt: 'Draw in phosphor.',
    games: { a: 'Freehand', b: 'Gallery' },
    how: ['Move the glowing stylus with the stick.', 'Hold Button 3 to draw continuous phosphor lines.', 'Button 4 stamps rotating stars; Button 2 clears the screen.'],
    scores: 'Creative studio: points count every stroke and star stamped.',
    create: (o) => new LightSketch(o),
};
