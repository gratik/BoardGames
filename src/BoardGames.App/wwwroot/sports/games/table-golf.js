// Table Golf (#205): 3-hole felt putting green with oak bumpers, spinning windmill, and par scoring.
import { drawBaize, drawSphere3D } from '../../electromech/stage3d.js';

const HOLES = [
    { tee: [260, 445], cup: [260, 96], par: 2, wall: { x: 165, y: 270, w: 190, h: 18 }, spin: false },
    { tee: [120, 440], cup: [396, 106], par: 3, wall: { x: 245, y: 170, w: 18, h: 210 }, spin: false },
    { tee: [260, 448], cup: [260, 94], par: 3, wall: { x: 195, y: 260, w: 130, h: 16 }, spin: true },
];

export const GAME = {
    id: 'table-golf',
    name: 'Table Golf',
    like: { name: 'Miniature Golf', year: 1926 },
    tagline: 'Bank putts around oak rails and spinning windmill slats across three felt holes.',
    games: { a: '3-Hole Round', b: 'Par Run' },
    how: [
        'Drag back from the golf ball and release to putt across the baize.',
        'Bank off the outer wooden rails to slip past center obstacles.',
        'Finish each hole in as few strokes as possible for birdie bonuses!',
    ],
    controls: 'Drag back and release anywhere on the green to putt.',
    about: 'A pocket felt homage to classic 1926 miniature putting greens.',
    create({ mode = 'a' } = {}) {
        const holeIdx = 0;
        const h0 = HOLES[0];
        return {
            holeIdx,
            ball: { x: h0.tee[0], y: h0.tee[1], vx: 0, vy: 0, r: 10 },
            strokes: 0,
            totalStrokes: 0,
            score: 0,
            ang: 0,
            over: false,
            sounds: [],
            mode,
            message: 'Hole 1 (Par 2): drag back and release to putt!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Hole ${this.holeIdx + 1}/3`; },
            moving() { return Math.hypot(this.ball.vx, this.ball.vy) > 6; },
            shoot(_sx, _sy, dx, dy) {
                if (this.over || this.moving()) return false;
                const spd = Math.min(720, Math.hypot(dx, dy) * 4.0);
                const ang = Math.atan2(dy, dx);
                this.ball.vx = Math.cos(ang) * spd;
                this.ball.vy = Math.sin(ang) * spd;
                this.strokes++;
                this.totalStrokes++;
                this.sounds.push('mallet');
                return true;
            },
            tick(dt) {
                if (this.over) return;
                this.ang += dt * 1.4;
                const hole = HOLES[this.holeIdx];
                const b = this.ball;
                b.x += b.vx * dt; b.y += b.vy * dt;
                b.vx *= Math.pow(0.28, dt); b.vy *= Math.pow(0.28, dt);
                if (Math.hypot(b.vx, b.vy) < 5) { b.vx = 0; b.vy = 0; }

                // Outer rails
                if (b.x < 52) { b.x = 52; b.vx = Math.abs(b.vx) * 0.8; this.sounds.push('clink'); }
                if (b.x > 468) { b.x = 468; b.vx = -Math.abs(b.vx) * 0.8; this.sounds.push('clink'); }
                if (b.y < 52) { b.y = 52; b.vy = Math.abs(b.vy) * 0.8; this.sounds.push('clink'); }
                if (b.y > 468) { b.y = 468; b.vy = -Math.abs(b.vy) * 0.8; this.sounds.push('clink'); }

                // Center obstacle
                const w = hole.wall;
                if (b.x + b.r > w.x && b.x - b.r < w.x + w.w && b.y + b.r > w.y && b.y - b.r < w.y + w.h) {
                    if (w.w > w.h) b.vy = -b.vy * 0.8;
                    else b.vx = -b.vx * 0.8;
                    b.y += b.vy * 0.03; b.x += b.vx * 0.03;
                    this.sounds.push('clink');
                }

                if (Math.hypot(b.x - hole.cup[0], b.y - hole.cup[1]) <= 20 && Math.hypot(b.vx, b.vy) < 380) {
                    const bonus = Math.max(50, (hole.par + 2 - this.strokes) * 100);
                    this.score += bonus;
                    this.sounds.push('jackpot');
                    this.holeIdx++;
                    if (this.holeIdx >= HOLES.length) {
                        this.over = true;
                        this.message = `Round complete in ${this.totalStrokes} strokes! Score ${this.score}`;
                        this.sounds.push('over');
                    } else {
                        const nh = HOLES[this.holeIdx];
                        this.ball = { x: nh.tee[0], y: nh.tee[1], vx: 0, vy: 0, r: 10 };
                        this.strokes = 0;
                        this.message = `Sunk! +${bonus} · Hole ${this.holeIdx + 1} (Par ${nh.par})`;
                    }
                }
            },
            draw(ctx, w, h, drag) {
                ctx.fillStyle = '#4a2b16'; ctx.fillRect(0, 0, w, h);
                drawBaize(ctx, 40, 40, w - 80, h - 80, '#368a52', '#174729');
                ctx.strokeStyle = '#d9ad4f'; ctx.lineWidth = 4; ctx.strokeRect(40, 40, w - 80, h - 80);

                const hole = HOLES[Math.min(this.holeIdx, HOLES.length - 1)];
                // Cup & flag
                ctx.fillStyle = '#0c1810';
                ctx.beginPath(); ctx.arc(hole.cup[0], hole.cup[1], 18, 0, Math.PI * 2); ctx.fill();
                ctx.strokeStyle = '#f8fafc'; ctx.lineWidth = 2; ctx.stroke();

                // Obstacle block
                ctx.fillStyle = '#6b3e1b'; ctx.strokeStyle = '#e0b354'; ctx.lineWidth = 2;
                ctx.fillRect(hole.wall.x, hole.wall.y, hole.wall.w, hole.wall.h);
                ctx.strokeRect(hole.wall.x, hole.wall.y, hole.wall.w, hole.wall.h);
                if (hole.spin) {
                    ctx.save(); ctx.translate(260, 268); ctx.rotate(this.ang);
                    ctx.fillStyle = '#f5e6c8'; ctx.fillRect(-58, -6, 116, 12); ctx.fillRect(-6, -58, 12, 116);
                    ctx.restore();
                }

                drawSphere3D(ctx, this.ball.x, this.ball.y, this.ball.r, '#ffffff', '#e2e8f0', '#64748b', 0.8);
                if (drag && !this.over && !this.moving()) {
                    ctx.strokeStyle = '#ffe9a8'; ctx.lineWidth = 3;
                    ctx.beginPath(); ctx.moveTo(this.ball.x, this.ball.y);
                    ctx.lineTo(this.ball.x + (drag.sx - drag.x) * 0.8, this.ball.y + (drag.sy - drag.y) * 0.8); ctx.stroke();
                }
            },
        };
    },
};
