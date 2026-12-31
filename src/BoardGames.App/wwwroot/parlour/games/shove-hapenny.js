// Shove Ha'penny (#160): Traditional British pub slate board with 9 horizontal scoring beds.
import { drawSphere3D } from '../../electromech/stage3d.js';

const COIN_R = 16;
const BED_TOP = 64;
const BED_H = 42;
const BEDS = 9;

export const GAME = {
    id: 'shove-hapenny',
    name: 'Shove Ha’penny',
    like: { name: "Shove Ha'penny", year: 1840 },
    tagline: 'Slide gleaming brass ha’pennies cleanly inside incised pub slate beds — fill all nine to win.',
    games: { a: 'Solo 20 Coins', b: 'Quick 12' },
    how: [
        'Drag back from the bottom oak ledge and release to shove each brass coin up the slate.',
        'A coin resting completely between two incised lines scores a chalk mark in that bed!',
        'Hit the top wall or cross a line and the bed scores nothing.',
    ],
    controls: 'Drag back and release to shove · Aim between incised lines.',
    about: 'An original digital tribute to classic Victorian British pub slate boards.',
    create({ mode = 'a' } = {}) {
        const startCoins = mode === 'b' ? 12 : 20;
        return {
            coinsLeft: startCoins,
            marks: Array(BEDS).fill(0),
            coins: [],
            score: 0,
            over: false,
            sounds: [],
            message: 'Shove coins between the incised slate lines!',
            get scoreLabel() { return 'Beds'; },
            get roundLabel() { return `Coins ${this.coinsLeft}`; },
            busy() { return this.coins.some((c) => Math.hypot(c.vx, c.vy) > 6); },
            shoot(sx, _sy, dx, dy) {
                if (this.over || this.busy() || this.coinsLeft <= 0) return false;
                const x = Math.max(96, Math.min(424, sx));
                const spd = Math.min(720, Math.hypot(dx, dy) * 3.8);
                const ang = Math.atan2(Math.min(-10, dy), dx * 0.35);
                this.coins.push({ x, y: 484, vx: Math.cos(ang) * spd, vy: Math.sin(ang) * spd, r: COIN_R, scored: false });
                this.coinsLeft--;
                this.sounds.push('clink');
                return true;
            },
            tick(dt) {
                if (this.over) return;
                for (const c of this.coins) {
                    c.x += c.vx * dt; c.y += c.vy * dt;
                    c.vx *= Math.pow(0.20, dt); c.vy *= Math.pow(0.20, dt);
                    if (c.x < 86) { c.x = 86; c.vx = Math.abs(c.vx) * 0.4; }
                    if (c.x > 434) { c.x = 434; c.vx = -Math.abs(c.vx) * 0.4; }
                    if (c.y < BED_TOP + 8) { c.y = BED_TOP + 8; c.vy = Math.abs(c.vy) * 0.35; }
                    if (!c.scored && Math.hypot(c.vx, c.vy) < 6) {
                        c.vx = 0; c.vy = 0; c.scored = true;
                        for (let b = 0; b < BEDS; b++) {
                            const y0 = BED_TOP + b * BED_H;
                            const y1 = y0 + BED_H;
                            if (c.y - c.r >= y0 + 1 && c.y + c.r <= y1 - 1) {
                                this.marks[b]++;
                                this.score += 10;
                                this.message = `Clean bed ${BEDS - b}! +10`;
                                this.sounds.push('chime');
                                break;
                            }
                        }
                    }
                }
                if (this.coinsLeft <= 0 && !this.busy()) {
                    this.over = true;
                    this.message = `Done — Final score: ${this.score}!`;
                    this.sounds.push('over');
                }
            },
            draw(ctx, w, h, drag) {
                ctx.fillStyle = '#362114'; ctx.fillRect(0, 0, w, h);
                // Smooth charcoal Welsh slate bed
                const sg = ctx.createLinearGradient(0, BED_TOP, 0, h);
                sg.addColorStop(0, '#1e2226'); sg.addColorStop(0.5, '#2b3036'); sg.addColorStop(1, '#1b1e22');
                ctx.fillStyle = sg; ctx.fillRect(72, BED_TOP, 376, h - BED_TOP - 16);
                ctx.strokeStyle = '#d4a64a'; ctx.lineWidth = 4; ctx.strokeRect(72, BED_TOP, 376, h - BED_TOP - 16);

                for (let b = 0; b < BEDS; b++) {
                    const y = BED_TOP + b * BED_H;
                    ctx.strokeStyle = '#cbd5e1'; ctx.lineWidth = 1.5;
                    ctx.beginPath(); ctx.moveTo(72, y); ctx.lineTo(448, y); ctx.stroke();
                    // Chalk scoring marks in side margins
                    ctx.fillStyle = '#f8fafc'; ctx.font = 'bold 12px ui-monospace, monospace'; ctx.textAlign = 'center';
                    ctx.fillText(String(BEDS - b), 46, y + BED_H / 2 + 4);
                    ctx.fillStyle = '#ffe9a8';
                    ctx.fillText('●'.repeat(Math.min(4, this.marks[b])), 476, y + BED_H / 2 + 4);
                }
                ctx.strokeStyle = '#cbd5e1'; ctx.beginPath(); ctx.moveTo(72, BED_TOP + BEDS * BED_H); ctx.lineTo(448, BED_TOP + BEDS * BED_H); ctx.stroke();

                for (const c of this.coins) drawSphere3D(ctx, c.x, c.y, c.r, '#fff8cf', '#d4a03a', '#5e410d', 0.6);
                if (drag && !this.over && this.coinsLeft > 0 && !this.busy()) {
                    const bx = Math.max(96, Math.min(424, drag.sx));
                    ctx.strokeStyle = '#ffe9a8'; ctx.lineWidth = 3;
                    ctx.beginPath(); ctx.moveTo(bx, 484); ctx.lineTo(bx + (drag.sx - drag.x) * 0.4, 484 + (drag.sy - drag.y) * 0.8); ctx.stroke();
                    drawSphere3D(ctx, bx, 484, COIN_R, '#fff8cf', '#d4a03a', '#5e410d', 0.5);
                }
            },
        };
    },
};
