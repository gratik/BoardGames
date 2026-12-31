// Kubb (#162): Nordic throwing table — topple all 5 wooden kubbs before felling the central King!
import { drawBaize, drawSphere3D } from '../../electromech/stage3d.js';

function makeKubbs() {
    return Array.from({ length: 5 }, (_, i) => ({ x: 110 + i * 75, y: 120, up: true, pts: 50 }));
}

export const GAME = {
    id: 'kubb-table',
    name: 'Kubb Table',
    like: { name: 'Kubb', year: 1990 },
    tagline: 'Toss birch batons to topple all five baseline kubbs, then fell the red-crowned King.',
    games: { a: '6 Batons', b: '8 Batons' },
    how: [
        'Drag back from the bottom line and release to toss a wooden throwing baton.',
        'Topple all 5 field kubbs first (+50 each) before aiming for the central King!',
        'Felling the King early costs your match — clear the baseline first for +250 bonus!',
    ],
    controls: 'Drag back and release to toss batons up the lawn.',
    about: 'A sunlit tabletop adaptation of the classic Nordic courtyard game.',
    create({ mode = 'a' } = {}) {
        return {
            batonsLeft: mode === 'b' ? 8 : 6,
            kubbs: makeKubbs(),
            kingUp: true,
            baton: null,
            score: 0,
            over: false,
            sounds: [],
            message: 'Topple all 5 kubbs, then knock down the King!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Batons ${this.batonsLeft}`; },
            shoot(sx, _sy, dx, dy) {
                if (this.over || this.baton || this.batonsLeft <= 0) return false;
                const x = Math.max(80, Math.min(440, sx));
                const spd = Math.min(680, Math.hypot(dx, dy) * 3.8);
                const ang = Math.atan2(Math.min(-25, dy), dx * 0.55);
                this.baton = { x, y: 468, vx: Math.cos(ang) * spd, vy: Math.sin(ang) * spd, rot: 0, life: 0 };
                this.batonsLeft--;
                this.sounds.push('mallet');
                return true;
            },
            tick(dt) {
                if (this.over || !this.baton) return;
                const b = this.baton;
                b.x += b.vx * dt; b.y += b.vy * dt; b.rot += dt * 12; b.life += dt;
                b.vx *= Math.pow(0.45, dt); b.vy *= Math.pow(0.45, dt);

                for (const k of this.kubbs) {
                    if (k.up && Math.hypot(b.x - k.x, b.y - k.y) <= 28) {
                        k.up = false;
                        this.score += k.pts;
                        this.message = 'Kubb down! +50';
                        this.sounds.push('chime');
                    }
                }
                if (this.kingUp && Math.hypot(b.x - 260, b.y - 245) <= 28) {
                    this.kingUp = false;
                    if (this.kubbs.every((k) => !k.up)) {
                        this.score += 250;
                        this.over = true;
                        this.message = `Victory! King felled! Final score: ${this.score}`;
                        this.sounds.push('jackpot');
                    } else {
                        this.over = true;
                        this.message = 'Oops! Felled the King too early!';
                        this.sounds.push('miss');
                    }
                    this.baton = null;
                    return;
                }
                if (b.life > 1.8 || b.y < 30 || Math.hypot(b.vx, b.vy) < 40) {
                    this.baton = null;
                    if (this.batonsLeft <= 0 && !this.over) {
                        this.over = true;
                        this.message = `Out of batons — Score: ${this.score}!`;
                        this.sounds.push('over');
                    }
                }
            },
            draw(ctx, w, h, drag) {
                drawBaize(ctx, 0, 0, w, h, '#4f9c4e', '#265c29');
                ctx.strokeStyle = 'rgba(255,255,255,0.45)'; ctx.lineWidth = 3; ctx.strokeRect(42, 42, w - 84, h - 84);

                for (const k of this.kubbs) {
                    if (!k.up) continue;
                    ctx.fillStyle = '#e5cfa3'; ctx.strokeStyle = '#5c3b1c'; ctx.lineWidth = 2;
                    ctx.fillRect(k.x - 14, k.y - 24, 28, 48); ctx.strokeRect(k.x - 14, k.y - 24, 28, 48);
                }
                if (this.kingUp) {
                    ctx.fillStyle = '#e8d5af'; ctx.strokeStyle = '#5c3b1c'; ctx.lineWidth = 2;
                    ctx.fillRect(240, 215, 40, 62); ctx.strokeRect(240, 215, 40, 62);
                    ctx.fillStyle = '#b42318'; ctx.fillRect(240, 208, 40, 14);
                }
                if (this.baton) {
                    ctx.save(); ctx.translate(this.baton.x, this.baton.y); ctx.rotate(this.baton.rot);
                    ctx.fillStyle = '#c4965b'; ctx.strokeStyle = '#4a2e12'; ctx.lineWidth = 2;
                    ctx.fillRect(-8, -26, 16, 52); ctx.strokeRect(-8, -26, 16, 52);
                    ctx.restore();
                } else if (drag && !this.over && this.batonsLeft > 0) {
                    const bx = Math.max(80, Math.min(440, drag.sx));
                    ctx.strokeStyle = '#ffe9a8'; ctx.lineWidth = 3;
                    ctx.beginPath(); ctx.moveTo(bx, 468); ctx.lineTo(bx + (drag.sx - drag.x) * 0.6, 468 + (drag.sy - drag.y) * 0.8); ctx.stroke();
                    drawSphere3D(ctx, bx, 468, 12, '#fff5cf', '#c4965b', '#4a2e12', 0.4);
                }
            },
        };
    },
};
