// Tiddlywinks (#163): Victorian felt-mat squidger disc flicking into the ivory pot cup.
import { drawBaize, drawSphere3D } from '../../electromech/stage3d.js';

const POT_X = 260, POT_Y = 230, POT_R = 26;

export const GAME = {
    id: 'tiddlywinks',
    name: 'Tiddlywinks',
    like: { name: 'Tiddlywinks', year: 1888 },
    tagline: 'Flick coloured winks across green baize into the central ivory cup with your squidger.',
    games: { a: '10 Winks', b: 'Pot Streak' },
    how: [
        'Drag back from the bottom shooting arc and release to snap a wink through the air.',
        'Land inside the central ivory cup to pot it (+100 points!).',
        'Near-misses inside the gold mat ring still score +25 points.',
    ],
    controls: 'Drag back and release to snap your squidger.',
    about: 'An original parlour adaptation of Joseph Assheton Fincher’s 1888 game.',
    create({ mode = 'a' } = {}) {
        return {
            winksLeft: mode === 'b' ? 12 : 10,
            wink: null,
            landed: [],
            score: 0,
            over: false,
            sounds: [],
            message: 'Flick winks into the center ivory cup!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Winks ${this.winksLeft}`; },
            shoot(sx, _sy, dx, dy) {
                if (this.over || this.wink || this.winksLeft <= 0) return false;
                const x = Math.max(90, Math.min(430, sx));
                const spd = Math.min(720, Math.hypot(dx, dy) * 3.8);
                const ang = Math.atan2(dy, dx);
                const col = ['#ef4444', '#3b82f6', '#facc15', '#22c55e'][this.winksLeft % 4];
                this.wink = { x, y: 462, vx: Math.cos(ang) * spd, vy: Math.sin(ang) * spd, z: 0, vz: 260, col };
                this.winksLeft--;
                this.sounds.push('clink');
                return true;
            },
            tick(dt) {
                if (this.over || !this.wink) return;
                const w = this.wink;
                w.x += w.vx * dt; w.y += w.vy * dt;
                w.z += w.vz * dt; w.vz -= 640 * dt;
                if (w.z <= 0) {
                    w.z = 0;
                    const d = Math.hypot(w.x - POT_X, w.y - POT_Y);
                    if (d <= POT_R + 4) {
                        this.score += 100;
                        this.message = 'Potted! +100';
                        this.sounds.push('jackpot');
                    } else if (d <= 85) {
                        this.score += 25;
                        this.message = 'Close! +25';
                        this.landed.push({ x: w.x, y: w.y, col: w.col });
                        this.sounds.push('chime');
                    } else {
                        this.landed.push({ x: w.x, y: w.y, col: w.col });
                        this.message = 'Try a firmer snap!';
                        this.sounds.push('drop');
                    }
                    this.wink = null;
                    if (this.winksLeft <= 0) {
                        this.over = true;
                        this.message = `Finished — Final score: ${this.score}!`;
                        this.sounds.push('over');
                    }
                }
            },
            draw(ctx, w, h, drag) {
                drawBaize(ctx, 0, 0, w, h, '#286e4c', '#103020');
                ctx.strokeStyle = 'rgba(243,210,128,0.45)'; ctx.lineWidth = 3;
                ctx.beginPath(); ctx.arc(POT_X, POT_Y, 85, 0, Math.PI * 2); ctx.stroke();

                // Ivory pot cup
                ctx.fillStyle = 'rgba(0,0,0,0.45)';
                ctx.beginPath(); ctx.arc(POT_X + 3, POT_Y + 6, POT_R + 4, 0, Math.PI * 2); ctx.fill();
                ctx.fillStyle = '#f8f2e1';
                ctx.beginPath(); ctx.arc(POT_X, POT_Y, POT_R + 4, 0, Math.PI * 2); ctx.fill();
                ctx.fillStyle = '#1b140d';
                ctx.beginPath(); ctx.arc(POT_X, POT_Y, POT_R - 4, 0, Math.PI * 2); ctx.fill();

                for (const l of this.landed) drawSphere3D(ctx, l.x, l.y, 10, '#ffffff', l.col, '#111', 0.5);
                if (this.wink) {
                    const s = 1 + this.wink.z * 0.008;
                    drawSphere3D(ctx, this.wink.x, this.wink.y - this.wink.z * 0.35, 11 * s, '#ffffff', this.wink.col, '#111', 1.4);
                } else if (drag && !this.over && this.winksLeft > 0) {
                    const bx = Math.max(90, Math.min(430, drag.sx));
                    ctx.strokeStyle = '#ffe9a8'; ctx.lineWidth = 3;
                    ctx.beginPath(); ctx.moveTo(bx, 462); ctx.lineTo(bx + (drag.sx - drag.x) * 0.7, 462 + (drag.sy - drag.y) * 0.7); ctx.stroke();
                    drawSphere3D(ctx, bx, 462, 11, '#fff', '#ef4444', '#520f09', 0.5);
                }
            },
        };
    },
};
