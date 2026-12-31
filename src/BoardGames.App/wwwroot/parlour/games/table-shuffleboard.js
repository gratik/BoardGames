// Tabletop Shuffleboard (#161): Waxed butcher-block alley with weighted chrome/brass pucks.
import { drawWoodPlanks, drawSphere3D } from '../../electromech/stage3d.js';

const PUCK_R = 16;

export const GAME = {
    id: 'table-shuffleboard',
    name: 'Tabletop Shuffleboard',
    like: { name: 'Table Shuffleboard', year: 1532 },
    tagline: 'Slide weighted chrome pucks along the waxed maple alley into the 1–2–3–4 hanger zone.',
    games: { a: 'Solo 8 Pucks', b: '2P Match' },
    how: [
        'Drag back from the bottom end and release to glide a puck down the waxed wood alley.',
        'Zones score 1, 2, 3, and 4 points (right at the cliff edge!).',
        'Slide off the far end or into the side gutters and the puck is lost!',
    ],
    controls: 'Drag back and release to slide pucks down the alley.',
    about: 'An original take on classic waxed butcher-block pub shuffleboard.',
    create({ mode = 'a' } = {}) {
        const twoP = mode === 'b';
        return {
            twoP,
            turn: 1,
            pucksLeft: 8,
            pucks: [],
            score: 0,
            scoreP2: 0,
            over: false,
            sounds: [],
            message: 'Glide pucks into the high-value 3 & 4 edge zones!',
            get scoreLabel() { return twoP ? `P1 ${this.score} · P2 ${this.scoreP2}` : 'Score'; },
            get roundLabel() { return `Pucks ${this.pucksLeft}`; },
            busy() { return this.pucks.some((p) => Math.hypot(p.vx, p.vy) > 6); },
            shoot(sx, _sy, dx, dy) {
                if (this.over || this.busy() || this.pucksLeft <= 0) return false;
                const x = Math.max(150, Math.min(370, sx));
                const spd = Math.min(760, Math.hypot(dx, dy) * 3.9);
                const ang = Math.atan2(Math.min(-20, dy), dx * 0.4);
                this.pucks.push({ p: this.turn, x, y: 472, vx: Math.cos(ang) * spd, vy: Math.sin(ang) * spd, r: PUCK_R });
                this.pucksLeft--;
                if (twoP) this.turn = this.turn === 1 ? 2 : 1;
                this.sounds.push('clink');
                return true;
            },
            tally() {
                let p1 = 0, p2 = 0;
                for (const p of this.pucks) {
                    const pts = p.y < 92 ? 4 : p.y < 146 ? 3 : p.y < 210 ? 2 : p.y < 280 ? 1 : 0;
                    if (p.p === 1) p1 += pts; else p2 += pts;
                }
                this.score = p1; this.scoreP2 = p2;
            },
            tick(dt) {
                if (this.over) return;
                for (const p of this.pucks) {
                    p.x += p.vx * dt; p.y += p.vy * dt;
                    p.vx *= Math.pow(0.32, dt); p.vy *= Math.pow(0.32, dt);
                    if (Math.hypot(p.vx, p.vy) < 5) { p.vx = 0; p.vy = 0; }
                }
                for (let i = 0; i < this.pucks.length; i++) {
                    for (let j = i + 1; j < this.pucks.length; j++) {
                        const a = this.pucks[i], b = this.pucks[j];
                        const dx = b.x - a.x, dy = b.y - a.y, d = Math.hypot(dx, dy);
                        if (d < a.r + b.r && d > 0.01) {
                            const nx = dx / d, ny = dy / d, ov = (a.r + b.r - d) * 0.5;
                            a.x -= nx * ov; a.y -= ny * ov; b.x += nx * ov; b.y += ny * ov;
                            const vn = (b.vx - a.vx) * nx + (b.vy - a.vy) * ny;
                            if (vn < 0) { const imp = -0.9 * vn; a.vx -= imp * nx; a.vy -= imp * ny; b.vx += imp * nx; b.vy += imp * ny; this.sounds.push('clink'); }
                        }
                    }
                }
                this.pucks = this.pucks.filter((p) => {
                    if (p.x < 126 || p.x > 394 || p.y < 42) { this.sounds.push('drop'); return false; }
                    return true;
                });
                this.tally();
                if (this.pucksLeft <= 0 && !this.busy()) {
                    this.over = true;
                    this.message = twoP ? `Match over — P1: ${this.score}, P2: ${this.scoreP2}!` : `Done — Score: ${this.score}!`;
                    this.sounds.push('over');
                }
            },
            draw(ctx, w, h, drag) {
                ctx.fillStyle = '#190e07'; ctx.fillRect(0, 0, w, h);
                drawWoodPlanks(ctx, 126, 44, 268, h - 56, '#c89b63', '#8c5e31');
                ctx.strokeStyle = '#d4a64a'; ctx.lineWidth = 3; ctx.strokeRect(126, 44, 268, h - 56);

                for (const [y, label] of [[92, '4'], [146, '3'], [210, '2'], [280, '1']]) {
                    ctx.strokeStyle = '#7f1d1d'; ctx.lineWidth = 3;
                    ctx.beginPath(); ctx.moveTo(126, y); ctx.lineTo(394, y); ctx.stroke();
                    ctx.fillStyle = '#3b1e0c'; ctx.font = 'bold 20px Georgia, serif'; ctx.textAlign = 'center';
                    ctx.fillText(label, 260, y - 16);
                }

                for (const p of this.pucks) {
                    if (p.p === 1) drawSphere3D(ctx, p.x, p.y, p.r, '#ffb3a6', '#b42318', '#520f09', 0.7);
                    else drawSphere3D(ctx, p.x, p.y, p.r, '#e0f2fe', '#2563eb', '#1e3a8a', 0.7);
                }
                if (drag && !this.over && this.pucksLeft > 0 && !this.busy()) {
                    const bx = Math.max(150, Math.min(370, drag.sx));
                    ctx.strokeStyle = '#ffe9a8'; ctx.lineWidth = 3;
                    ctx.beginPath(); ctx.moveTo(bx, 472); ctx.lineTo(bx + (drag.sx - drag.x) * 0.5, 472 + (drag.sy - drag.y) * 0.8); ctx.stroke();
                    drawSphere3D(ctx, bx, 472, PUCK_R, '#fff3cf', this.turn === 1 ? '#b42318' : '#2563eb', '#1e1b18', 0.5);
                }
            },
        };
    },
};
