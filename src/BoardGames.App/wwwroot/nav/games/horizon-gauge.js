// Horizon Gauge (#263): Keep a vintage cockpit artificial horizon level against crosswind gusts.
export const GAME = {
    id: 'horizon-gauge',
    name: 'Horizon Gauge',
    like: { name: 'Attitude Indicator', year: 1929 },
    tagline: 'Bank left and right to keep the brass cockpit wings locked on the glowing horizon!',
    games: { a: 'Clear Skies', b: 'Storm Gusts' },
    how: [
        'Crosswind gusts roll the blue-sky / brown-earth horizon bar off level.',
        'Steer Left / Right (or ← / → keys) to hold the miniature gold wings flat!',
        'Score climbs every tenth of a second inside the green level zone (±12°).',
    ],
    controls: '← / → or on-screen Bank buttons level the wings.',
    about: 'Inspired by Jimmy Doolittle’s pioneering 1929 blind-flight artificial horizon.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const gustStr = mode === 'b' ? 38 : 22;
        return {
            bank: 6, vel: 0, timeLeft: 20, score: 0, over: false,
            message: 'Hold the wings level with ← / → keys!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${Math.ceil(this.timeLeft)}s`; },
            steer(dir) { if (!this.over) this.bank = Math.max(-55, Math.min(55, this.bank + dir * 9)); },
            tick(dt) {
                if (this.over) return;
                this.timeLeft = Math.max(0, this.timeLeft - dt);
                this.vel += (rng() - 0.5) * gustStr * dt * 6;
                this.vel *= 0.96;
                this.bank = Math.max(-55, Math.min(55, this.bank + this.vel * dt));
                if (Math.abs(this.bank) <= 12) this.score += Math.round(dt * 100);
                if (this.timeLeft <= 0) { this.over = true; this.message = `Flight logged! Level score: ${this.score}`; }
            },
            draw(ctx, w, h) {
                ctx.fillStyle = '#040d14'; ctx.fillRect(0, 0, w, h);
                const cx = 240, cy = 180, r = 124;
                ctx.save();
                ctx.beginPath(); ctx.arc(cx, cy, r, 0, Math.PI * 2); ctx.clip();
                ctx.translate(cx, cy); ctx.rotate((this.bank * Math.PI) / 180);
                ctx.fillStyle = '#0284c7'; ctx.fillRect(-200, -200, 400, 200);
                ctx.fillStyle = '#78350f'; ctx.fillRect(-200, 0, 400, 200);
                ctx.strokeStyle = '#f8fafc'; ctx.lineWidth = 3;
                ctx.beginPath(); ctx.moveTo(-200, 0); ctx.lineTo(200, 0); ctx.stroke();
                ctx.restore();
                // fixed wings reticle
                ctx.strokeStyle = Math.abs(this.bank) <= 12 ? '#4ade80' : '#fde047'; ctx.lineWidth = 5;
                ctx.beginPath(); ctx.moveTo(cx - 56, cy); ctx.lineTo(cx - 16, cy); ctx.moveTo(cx + 16, cy); ctx.lineTo(cx + 56, cy); ctx.stroke();
                ctx.fillStyle = '#fde047'; ctx.beginPath(); ctx.arc(cx, cy, 5, 0, Math.PI * 2); ctx.fill();
                ctx.strokeStyle = '#d4a64a'; ctx.lineWidth = 6; ctx.beginPath(); ctx.arc(cx, cy, r, 0, Math.PI * 2); ctx.stroke();
            },
            mountControls(container) {
                const row = document.createElement('div'); row.className = 'nv-controls';
                const l = document.createElement('button'); l.type = 'button'; l.className = 'nv-btn'; l.textContent = '◀ Bank Left';
                l.addEventListener('click', () => this.steer(-1));
                const r = document.createElement('button'); r.type = 'button'; r.className = 'nv-btn'; r.textContent = 'Bank Right ▶';
                r.addEventListener('click', () => this.steer(1));
                row.append(l, r); container.appendChild(row);
            },
        };
    },
};
