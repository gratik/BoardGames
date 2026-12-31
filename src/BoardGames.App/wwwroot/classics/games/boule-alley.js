// Boule Alley (#182): Sunlit gravel courtyard mini Pétanque / Bocce.
import { drawSphere3D } from '../../electromech/stage3d.js';

export const GAME = {
    id: 'boule-alley',
    name: 'Boule Alley',
    like: { name: 'Pétanque / Bocce', year: 1907 },
    tagline: 'Roll gleaming steel boules down sunlit Provençal gravel to finish closest to the wooden jack.',
    games: { a: 'vs AI', b: '2P Local' },
    how: [
        'Drag back from the bottom line and release to toss a steel boule down the gravel alley.',
        'Land closest to the golden wooden jack (cochonnet) — bump your rival’s balls out of the way!',
        'After 6 boules, the closest side scores +100 per boule nearer than the rival.',
    ],
    controls: 'Drag back and release on the gravel canvas to roll.',
    about: 'A sunlit Mediterranean courtyard take on classic Provençal pétanque.',
    create({ mode = 'a' } = {}) {
        const vsAi = mode === 'a';
        const jack = { x: 260, y: 145, r: 9 };
        let boules = [];
        let drag = null;
        let raf = null;

        const state = {
            vsAi, jack,
            left: 6, turn: 1, score: 0, over: false,
            message: 'Drag back and release to roll close to the golden jack!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Boules ${this.left}`; },
            toss(sx, _sy, dx, dy) {
                if (this.over || this.left <= 0) return false;
                const x = Math.max(90, Math.min(430, sx));
                const spd = Math.min(720, Math.hypot(dx, dy) * 3.8);
                const ang = Math.atan2(Math.min(-18, dy), dx * 0.5);
                boules.push({ p: this.turn, x, y: 468, vx: Math.cos(ang) * spd, vy: Math.sin(ang) * spd, r: 15 });
                this.left--;
                this.turn = this.turn === 1 ? 2 : 1;
                return true;
            },
            tick(dt) {
                for (const b of boules) {
                    b.x += b.vx * dt; b.y += b.vy * dt;
                    b.vx *= Math.pow(0.24, dt); b.vy *= Math.pow(0.24, dt);
                    if (b.x < 46) { b.x = 46; b.vx = Math.abs(b.vx) * 0.4; }
                    if (b.x > 474) { b.x = 474; b.vx = -Math.abs(b.vx) * 0.4; }
                    if (b.y < 36) { b.y = 36; b.vy = Math.abs(b.vy) * 0.4; }
                    if (Math.hypot(b.vx, b.vy) < 5) { b.vx = 0; b.vy = 0; }
                }
                for (let i = 0; i < boules.length; i++) for (let j = i + 1; j < boules.length; j++) {
                    const a = boules[i], b = boules[j];
                    const dx = b.x - a.x, dy = b.y - a.y, d = Math.hypot(dx, dy);
                    if (d < a.r + b.r && d > 0.01) {
                        const nx = dx / d, ny = dy / d, ov = (a.r + b.r - d) * 0.5;
                        a.x -= nx * ov; a.y -= ny * ov; b.x += nx * ov; b.y += ny * ov;
                        const vn = (b.vx - a.vx) * nx + (b.vy - a.vy) * ny;
                        if (vn < 0) { const imp = -0.85 * vn; a.vx -= imp * nx; a.vy -= imp * ny; b.vx += imp * nx; b.vy += imp * ny; }
                    }
                }
                const moving = boules.some((b) => Math.hypot(b.vx, b.vy) > 6);
                if (!moving && this.left <= 0 && !this.over) {
                    const sorted = [...boules].sort((a, b) => Math.hypot(a.x - jack.x, a.y - jack.y) - Math.hypot(b.x - jack.x, b.y - jack.y));
                    const winP = sorted[0]?.p ?? 1;
                    let count = 0;
                    for (const b of sorted) { if (b.p === winP) count++; else break; }
                    this.score = winP === 1 ? count * 100 : 0;
                    this.over = true;
                    this.message = winP === 1 ? `Blue closest (${count} boule${count > 1 ? 's' : ''})! +${this.score}` : `Red wins the end!`;
                }
            },
            stop() { if (raf) { cancelAnimationFrame(raf); raf = null; } },
            mount(el, { onChange, beep }) {
                this.stop();
                el.innerHTML = '';
                const canvas = document.createElement('canvas');
                canvas.width = 520; canvas.height = 520;
                const ctx = canvas.getContext('2d');
                const pt = (e) => {
                    const r = canvas.getBoundingClientRect();
                    return [((e.clientX - r.left) / r.width) * 520, ((e.clientY - r.top) / r.height) * 520];
                };
                canvas.addEventListener('pointerdown', (e) => {
                    if (this.over || this.left <= 0) return;
                    const [x, y] = pt(e); drag = { sx: x, sy: y, x, y };
                });
                canvas.addEventListener('pointermove', (e) => { if (!drag) return; const [x, y] = pt(e); drag.x = x; drag.y = y; });
                canvas.addEventListener('pointerup', () => {
                    if (!drag) return;
                    const d = drag; drag = null;
                    if (Math.hypot(d.sx - d.x, d.sy - d.y) > 8 && this.toss(d.sx, d.sy, d.sx - d.x, d.sy - d.y)) {
                        beep(520, 0.05);
                        if (this.vsAi && !this.over && this.turn === 2 && this.left > 0) {
                            setTimeout(() => { this.toss(240 + Math.random() * 60, 468, 0, -110 - Math.random() * 30); }, 700);
                        }
                    }
                });
                el.appendChild(canvas);

                let last = 0;
                const draw = (ts) => {
                    if (!last) last = ts;
                    const dt = Math.min(0.04, (ts - last) / 1000); last = ts;
                    const wasOver = this.over;
                    this.tick(dt);
                    if (!wasOver && this.over) onChange();
                    const g = ctx.createLinearGradient(0, 0, 0, 520);
                    g.addColorStop(0, '#d8c4a0'); g.addColorStop(0.5, '#c7b08a'); g.addColorStop(1, '#b59a72');
                    ctx.fillStyle = g; ctx.fillRect(0, 0, 520, 520);
                    ctx.strokeStyle = '#6c4928'; ctx.lineWidth = 14; ctx.strokeRect(7, 7, 506, 506);
                    drawSphere3D(ctx, jack.x, jack.y, jack.r, '#fff7cc', '#eab308', '#713f12', 0.8);
                    for (const b of boules) {
                        if (b.p === 1) drawSphere3D(ctx, b.x, b.y, b.r, '#e0f2fe', '#3b82f6', '#1e3a8a', 0.85);
                        else drawSphere3D(ctx, b.x, b.y, b.r, '#fee2e2', '#dc2626', '#7f1d1d', 0.85);
                    }
                    if (drag && !this.over && this.left > 0) {
                        ctx.strokeStyle = '#1e3a8a'; ctx.lineWidth = 3;
                        ctx.beginPath(); ctx.moveTo(drag.sx, 468); ctx.lineTo(drag.sx + (drag.sx - drag.x) * 0.6, 468 + (drag.sy - drag.y) * 0.8); ctx.stroke();
                    }
                    raf = requestAnimationFrame(draw);
                };
                raf = requestAnimationFrame(draw);
            },
        };
        return state;
    },
};
