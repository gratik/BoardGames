// Crokinole (#159): Circular waxed-maple disc-flicking table with 8 brass pegs & 20-hole.
import { drawBrassPost, drawSphere3D } from '../../electromech/stage3d.js';

const CX = 260, CY = 260;
const R_OUT = 212;
const R_15 = 70, R_10 = 136, R_5 = 200;
const R_PEG = 68;
const HOLE_R = 16;
const DISC_R = 14;

const PEGS = Array.from({ length: 8 }, (_, i) => {
    const a = (i / 8) * Math.PI * 2;
    return { x: CX + Math.cos(a) * R_PEG, y: CY + Math.sin(a) * R_PEG, r: 5 };
});

export const GAME = {
    id: 'crokinole',
    name: 'Crokinole',
    like: { name: 'Crokinole', year: 1876 },
    tagline: 'Flick waxed wooden discs past eight brass pegs into the center 20-point hole.',
    games: { a: 'Solo 8 Discs', b: '2P Match' },
    how: [
        'Drag back from the bottom shooting arc and release to flick your disc.',
        'Land inside the recessed center hole for 20 points (removed immediately!).',
        'Rings score 15 (inner), 10 (middle), and 5 (outer) once all discs stop.',
    ],
    controls: 'Click & drag back to aim and set flick speed · Release to shoot.',
    about: 'An original digital tribute to the classic 1876 Canadian waxed-maple board game.',
    create({ mode = 'a' } = {}) {
        const twoP = mode === 'b';
        return {
            twoP,
            turn: 1,
            shotsLeft: 8,
            discs: [],
            twenties: [0, 0],
            score: 0,
            scoreP2: 0,
            over: false,
            sounds: [],
            message: 'Drag back and release to flick a disc!',
            get scoreLabel() { return twoP ? `P1 ${this.score} · P2 ${this.scoreP2}` : 'Score'; },
            get roundLabel() { return `Discs ${this.shotsLeft}`; },
            busy() { return this.discs.some((d) => Math.hypot(d.vx, d.vy) > 6); },
            shoot(sx, _sy, dx, dy) {
                if (this.over || this.busy() || this.shotsLeft <= 0) return false;
                const x = Math.max(CX - 150, Math.min(CX + 150, sx));
                const y = CY + R_OUT - 22;
                const spd = Math.min(760, Math.hypot(dx, dy) * 4.5);
                const ang = Math.atan2(dy, dx);
                this.discs.push({
                    p: this.turn,
                    x, y,
                    vx: Math.cos(ang) * spd,
                    vy: Math.sin(ang) * spd,
                    r: DISC_R,
                });
                this.shotsLeft--;
                if (twoP) this.turn = this.turn === 1 ? 2 : 1;
                this.sounds.push('mallet');
                return true;
            },
            tally() {
                let p1 = this.twenties[0] * 20;
                let p2 = this.twenties[1] * 20;
                for (const d of this.discs) {
                    const dist = Math.hypot(d.x - CX, d.y - CY);
                    const pts = dist <= R_15 ? 15 : dist <= R_10 ? 10 : dist <= R_5 ? 5 : 0;
                    if (d.p === 1) p1 += pts; else p2 += pts;
                }
                this.score = p1;
                this.scoreP2 = p2;
            },
            tick(dt) {
                if (this.over) return;
                for (const d of this.discs) {
                    d.x += d.vx * dt;
                    d.y += d.vy * dt;
                    d.vx *= Math.pow(0.24, dt);
                    d.vy *= Math.pow(0.24, dt);
                    if (Math.hypot(d.vx, d.vy) < 5) { d.vx = 0; d.vy = 0; }
                }
                // Peg bounces
                for (const d of this.discs) {
                    for (const peg of PEGS) {
                        const dx = d.x - peg.x, dy = d.y - peg.y;
                        const dist = Math.hypot(dx, dy);
                        const minD = d.r + peg.r;
                        if (dist < minD && dist > 0.01) {
                            const nx = dx / dist, ny = dy / dist;
                            d.x = peg.x + nx * minD; d.y = peg.y + ny * minD;
                            const vn = d.vx * nx + d.vy * ny;
                            if (vn < 0) { d.vx -= 1.7 * vn * nx; d.vy -= 1.7 * vn * ny; this.sounds.push('clink'); }
                        }
                    }
                }
                // Elastic disc-to-disc collisions
                for (let i = 0; i < this.discs.length; i++) {
                    for (let j = i + 1; j < this.discs.length; j++) {
                        const a = this.discs[i], b = this.discs[j];
                        const dx = b.x - a.x, dy = b.y - a.y;
                        const dist = Math.hypot(dx, dy);
                        const minD = a.r + b.r;
                        if (dist < minD && dist > 0.01) {
                            const nx = dx / dist, ny = dy / dist;
                            const ov = (minD - dist) * 0.5;
                            a.x -= nx * ov; a.y -= ny * ov; b.x += nx * ov; b.y += ny * ov;
                            const rvx = b.vx - a.vx, rvy = b.vy - a.vy;
                            const vn = rvx * nx + rvy * ny;
                            if (vn < 0) {
                                const imp = -0.92 * vn;
                                a.vx -= imp * nx; a.vy -= imp * ny; b.vx += imp * nx; b.vy += imp * ny;
                                this.sounds.push('clink');
                            }
                        }
                    }
                }
                // Check center 20-hole sink & outer ditch gutter drop
                const next = [];
                for (const d of this.discs) {
                    const dist = Math.hypot(d.x - CX, d.y - CY);
                    if (dist <= HOLE_R && Math.hypot(d.vx, d.vy) < 340) {
                        this.twenties[d.p - 1]++;
                        this.message = `20-HOLE! +20 pts!`;
                        this.sounds.push('jackpot');
                        continue;
                    }
                    if (dist > R_OUT + 10) {
                        this.sounds.push('drop');
                        continue;
                    }
                    next.push(d);
                }
                this.discs = next;
                this.tally();
                if (this.shotsLeft <= 0 && !this.busy()) {
                    this.over = true;
                    this.message = twoP ? `Match over — P1: ${this.score}, P2: ${this.scoreP2}!` : `Match over — Final score: ${this.score}!`;
                    this.sounds.push('over');
                }
            },
            draw(ctx, w, h, drag) {
                ctx.fillStyle = '#24140a'; ctx.fillRect(0, 0, w, h);
                // Recessed octagonal ditch
                ctx.fillStyle = '#120904';
                ctx.beginPath(); ctx.arc(CX, CY, 240, 0, Math.PI * 2); ctx.fill();
                // Circular waxed maple surface
                const g = ctx.createRadialGradient(CX - 30, CY - 30, 20, CX, CY, R_OUT);
                g.addColorStop(0, '#ebd3a7'); g.addColorStop(0.65, '#cfa66c'); g.addColorStop(1, '#a67a42');
                ctx.fillStyle = g;
                ctx.beginPath(); ctx.arc(CX, CY, R_OUT, 0, Math.PI * 2); ctx.fill();
                ctx.strokeStyle = '#3b210e'; ctx.lineWidth = 4; ctx.stroke();

                // Scoring rings
                for (const [r, label] of [[R_5, '5'], [R_10, '10'], [R_15, '15']]) {
                    ctx.strokeStyle = '#3b210e'; ctx.lineWidth = 2.5;
                    ctx.beginPath(); ctx.arc(CX, CY, r, 0, Math.PI * 2); ctx.stroke();
                    ctx.fillStyle = 'rgba(59,33,14,0.65)'; ctx.font = 'bold 12px Georgia, serif'; ctx.textAlign = 'center';
                    ctx.fillText(label, CX, CY - r + 15);
                }
                // Recessed center 20-hole
                ctx.fillStyle = '#1a0d05';
                ctx.beginPath(); ctx.arc(CX, CY, HOLE_R, 0, Math.PI * 2); ctx.fill();
                ctx.strokeStyle = '#d9ad4f'; ctx.lineWidth = 2; ctx.stroke();
                ctx.fillStyle = '#ffe9a8'; ctx.font = 'bold 10px ui-monospace, monospace'; ctx.fillText('20', CX, CY + 3);

                for (const p of PEGS) drawBrassPost(ctx, p.x, p.y, p.r);
                for (const d of this.discs) {
                    if (d.p === 1) drawSphere3D(ctx, d.x, d.y, d.r, '#ffb3a6', '#b42318', '#520f09', 0.8);
                    else drawSphere3D(ctx, d.x, d.y, d.r, '#fffdf5', '#d9ceb4', '#5c4f36', 0.8);
                }

                if (drag && !this.over && this.shotsLeft > 0 && !this.busy()) {
                    const bx = Math.max(CX - 150, Math.min(CX + 150, drag.sx));
                    const by = CY + R_OUT - 22;
                    ctx.strokeStyle = 'rgba(255,233,168,0.85)'; ctx.lineWidth = 3;
                    ctx.beginPath(); ctx.moveTo(bx, by); ctx.lineTo(bx + (drag.sx - drag.x) * 0.9, by + (drag.sy - drag.y) * 0.9); ctx.stroke();
                    drawSphere3D(ctx, bx, by, DISC_R, '#fff3c4', this.turn === 1 ? '#b42318' : '#e6dcc2', '#3a2208', 0.6);
                }
            },
        };
    },
};
