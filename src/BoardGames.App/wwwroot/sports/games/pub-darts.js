// Pub Darts (#206): Classic bristle sisal dartboard (301 countdown / High Score 9 darts).
import { drawSphere3D } from '../../electromech/stage3d.js';

const SECTORS = [20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5];

export const GAME = {
    id: 'pub-darts',
    name: 'Pub Darts',
    like: { name: 'British Pub Darts', year: 1896 },
    tagline: 'Aim steady across the sisal bristle board for triple-20s and double bullseyes!',
    games: { a: '9-Dart High Score', b: '301 Countdown' },
    how: [
        'Move your sight over the sisal board — watch out for slight natural hand sway!',
        'Click/tap (or press Space) to throw a brass-barrelled dart.',
        'Red center bullseye = 50, green outer bull = 25, outer narrow ring = 2×, inner = 3×.',
    ],
    controls: 'Aim with mouse/touch and click to throw · Space throws at crosshair.',
    about: 'A warm pub tribute to Brian Gamlin’s classic 1896 numbered dartboard.',
    create({ mode = 'a' } = {}) {
        const countdown = mode === 'b';
        return {
            countdown,
            dartsLeft: countdown ? 15 : 9,
            score: countdown ? 301 : 0,
            aimX: 260, aimY: 260,
            clock: 0,
            pins: [],
            over: false,
            sounds: [],
            message: countdown ? 'Count down cleanly from 301!' : 'Score as high as possible in 9 darts!',
            get scoreLabel() { return countdown ? 'Left' : 'Score'; },
            get roundLabel() { return `Darts ${this.dartsLeft}`; },
            movePointer(x, y) { this.aimX = x; this.aimY = y; },
            scoreAt(x, y) {
                const dx = x - 260, dy = y - 260;
                const d = Math.hypot(dx, dy);
                if (d <= 14) return 50;
                if (d <= 30) return 25;
                if (d > 195) return 0;
                const ang = (Math.atan2(dy, dx) + Math.PI / 2 + Math.PI * 2 + Math.PI / 20) % (Math.PI * 2);
                const sec = SECTORS[Math.floor((ang / (Math.PI * 2)) * 20) % 20];
                if (d >= 112 && d <= 128) return sec * 3;
                if (d >= 178 && d <= 195) return sec * 2;
                return sec;
            },
            tap(x, y) {
                if (this.over || this.dartsLeft <= 0) return false;
                const sx = x + Math.sin(this.clock * 3.1) * 7;
                const sy = y + Math.cos(this.clock * 2.7) * 7;
                const pts = this.scoreAt(sx, sy);
                this.pins.push({ x: sx, y: sy, pts });
                this.dartsLeft--;
                if (countdown) {
                    if (pts <= this.score) {
                        this.score -= pts;
                        this.message = pts === 50 ? 'BULLSEYE! -50!' : `Hit ${pts}! (${this.score} left)`;
                    } else {
                        this.message = `Bust! (${pts} > ${this.score})`;
                    }
                    if (this.score === 0) {
                        this.over = true;
                        this.message = 'CHECKOUT! 301 cleared!';
                        this.sounds.push('jackpot');
                        return true;
                    }
                } else {
                    this.score += pts;
                    this.message = pts >= 50 ? `GREAT SHOT! +${pts}!` : `+${pts} pts!`;
                }
                this.sounds.push(pts >= 50 ? 'jackpot' : pts >= 25 ? 'bell' : 'clink');
                if (this.dartsLeft <= 0 && !this.over) {
                    this.over = true;
                    this.message = `Done — Final: ${this.score}!`;
                    this.sounds.push('over');
                }
                return true;
            },
            tick(dt) { this.clock += dt; },
            draw(ctx, w, h) {
                ctx.fillStyle = '#24140a'; ctx.fillRect(0, 0, w, h);
                const cx = 260, cy = 260;
                ctx.fillStyle = '#141414'; ctx.beginPath(); ctx.arc(cx, cy, 224, 0, Math.PI * 2); ctx.fill();
                const slice = (Math.PI * 2) / 20;
                SECTORS.forEach((num, i) => {
                    const a0 = -Math.PI / 2 - slice / 2 + i * slice;
                    const even = i % 2 === 0;
                    ctx.fillStyle = even ? '#1a1a1a' : '#efe3c6';
                    ctx.beginPath(); ctx.moveTo(cx, cy); ctx.arc(cx, cy, 195, a0, a0 + slice); ctx.closePath(); ctx.fill();
                    // Double ring
                    ctx.fillStyle = even ? '#b91c1c' : '#166534';
                    ctx.beginPath(); ctx.arc(cx, cy, 195, a0, a0 + slice); ctx.arc(cx, cy, 178, a0 + slice, a0, true); ctx.closePath(); ctx.fill();
                    // Triple ring
                    ctx.beginPath(); ctx.arc(cx, cy, 128, a0, a0 + slice); ctx.arc(cx, cy, 112, a0 + slice, a0, true); ctx.closePath(); ctx.fill();
                    // Numbers
                    const mid = a0 + slice / 2;
                    ctx.fillStyle = '#f8f0dc'; ctx.font = 'bold 14px ui-monospace, monospace'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
                    ctx.fillText(String(num), cx + Math.cos(mid) * 209, cy + Math.sin(mid) * 209);
                });
                ctx.fillStyle = '#166534'; ctx.beginPath(); ctx.arc(cx, cy, 30, 0, Math.PI * 2); ctx.fill();
                ctx.fillStyle = '#b91c1c'; ctx.beginPath(); ctx.arc(cx, cy, 14, 0, Math.PI * 2); ctx.fill();

                for (const p of this.pins) drawSphere3D(ctx, p.x, p.y, 5, '#fff7cc', '#d4a03a', '#4a2e08', 0.5);

                const sx = this.aimX + Math.sin(this.clock * 3.1) * 7;
                const sy = this.aimY + Math.cos(this.clock * 2.7) * 7;
                ctx.strokeStyle = '#fde047'; ctx.lineWidth = 2;
                ctx.beginPath(); ctx.arc(sx, sy, 12, 0, Math.PI * 2);
                ctx.moveTo(sx - 18, sy); ctx.lineTo(sx + 18, sy);
                ctx.moveTo(sx, sy - 18); ctx.lineTo(sx, sy + 18); ctx.stroke();
            },
        };
    },
};
