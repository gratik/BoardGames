// Diner Skittles (#207): Mini 10-pin bowling lane with maple planks & spare/strike scoring.
import { drawWoodPlanks, drawSphere3D } from '../../electromech/stage3d.js';

function makePins() {
    const out = [];
    let id = 0;
    for (let row = 0; row < 4; row++) {
        for (let i = 0; i <= row; i++) {
            out.push({ id: id++, x: 260 + (i - row / 2) * 44, y: 180 - row * 34, up: true });
        }
    }
    return out;
}

export const GAME = {
    id: 'diner-skittles',
    name: 'Diner Skittles',
    like: { name: 'Ten-Pin Bowling', year: 1895 },
    tagline: 'Roll a glossy bowling ball up the maple lane to shatter ten wooden pins for strikes!',
    games: { a: '5-Frame Match', b: '10-Frame Classic' },
    how: [
        'Drag back from the bottom line and release to bowl down the maple alley.',
        'Aim into the 1–3 pocket to trigger chain pin collisions and clear all 10 for a Strike!',
        'Each pin pays +20; clearing all 10 in one frame adds a +100 Strike bonus.',
    ],
    controls: 'Drag back and release to bowl straight or angled.',
    about: 'An original diner-alley mini bowling lane.',
    create({ mode = 'a' } = {}) {
        const totalFrames = mode === 'b' ? 10 : 5;
        return {
            frame: 1, totalFrames,
            pins: makePins(),
            ball: null,
            score: 0,
            over: false,
            sounds: [],
            message: 'Drag back and release to bowl a strike!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Frame ${Math.min(this.frame, this.totalFrames)}/${this.totalFrames}`; },
            shoot(sx, _sy, dx, dy) {
                if (this.over || this.ball) return false;
                const x = Math.max(150, Math.min(370, sx));
                const spd = Math.min(760, Math.hypot(dx, dy) * 4.2);
                const ang = Math.atan2(Math.min(-25, dy), dx * 0.4);
                this.ball = { x, y: 468, vx: Math.cos(ang) * spd, vy: Math.sin(ang) * spd, r: 16 };
                this.sounds.push('mallet');
                return true;
            },
            tick(dt) {
                if (this.over || !this.ball) return;
                const b = this.ball;
                b.x += b.vx * dt; b.y += b.vy * dt;
                for (const p of this.pins) {
                    if (p.up && Math.hypot(b.x - p.x, b.y - p.y) <= 32) {
                        p.up = false;
                        this.score += 20;
                        this.sounds.push('clink');
                        // Cascade neighboring pins
                        for (const o of this.pins) {
                            if (o.up && Math.hypot(o.x - p.x, o.y - p.y) <= 50) {
                                o.up = false; this.score += 20;
                            }
                        }
                    }
                }
                if (b.y < 30 || b.x < 110 || b.x > 410) {
                    const down = this.pins.filter((p) => !p.up).length;
                    if (down === 10) {
                        this.score += 100;
                        this.message = 'STRIKE! +100 bonus!';
                        this.sounds.push('jackpot');
                    } else {
                        this.message = `Knocked ${down} pins!`;
                        this.sounds.push('chime');
                    }
                    this.ball = null;
                    this.frame++;
                    if (this.frame > this.totalFrames) {
                        this.over = true;
                        this.message = `Match over — Final score: ${this.score}!`;
                        this.sounds.push('over');
                    } else {
                        this.pins = makePins();
                    }
                }
            },
            draw(ctx, w, h, drag) {
                ctx.fillStyle = '#190e07'; ctx.fillRect(0, 0, w, h);
                drawWoodPlanks(ctx, 126, 30, 268, h - 42, '#c89b63', '#8c5e31');
                ctx.fillStyle = '#0e0804'; ctx.fillRect(98, 30, 28, h - 42); ctx.fillRect(394, 30, 28, h - 42);

                for (const p of this.pins) {
                    if (!p.up) continue;
                    drawSphere3D(ctx, p.x, p.y, 11, '#ffffff', '#f1f5f9', '#64748b', 0.6);
                    ctx.strokeStyle = '#dc2626'; ctx.lineWidth = 3;
                    ctx.beginPath(); ctx.arc(p.x, p.y, 6, 0, Math.PI * 2); ctx.stroke();
                }
                if (this.ball) drawSphere3D(ctx, this.ball.x, this.ball.y, this.ball.r, '#93c5fd', '#1d4ed8', '#0f172a', 0.9);
                else if (drag && !this.over) {
                    const bx = Math.max(150, Math.min(370, drag.sx));
                    ctx.strokeStyle = '#ffe9a8'; ctx.lineWidth = 3;
                    ctx.beginPath(); ctx.moveTo(bx, 468); ctx.lineTo(bx + (drag.sx - drag.x) * 0.5, 468 + (drag.sy - drag.y) * 0.8); ctx.stroke();
                    drawSphere3D(ctx, bx, 468, 16, '#93c5fd', '#1d4ed8', '#0f172a', 0.6);
                }
            },
        };
    },
};
