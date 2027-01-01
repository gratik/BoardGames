// Compass Rose (#259): Rotate an antique brass ship's binnacle card to match requested bearings.
const BEARINGS = [
    ['N', 0], ['NE', 45], ['E', 90], ['SE', 135],
    ['S', 180], ['SW', 225], ['W', 270], ['NW', 315],
];

export const GAME = {
    id: 'compass-rose',
    name: 'Compass Rose',
    like: { name: 'Mariner’s Magnetic Compass', year: 1190 },
    tagline: 'Steer the antique brass binnacle needle onto each ordered magnetic heading!',
    games: { a: '8 Headings', b: 'Fine Degrees' },
    how: [
        'Read the target compass heading announced below the bezel.',
        'Turn the brass needle Left (−15°) / Right (+15°) or press ← / → keys.',
        'Press Lock Course when aligned within ±15° for bonus accuracy points!',
    ],
    controls: '← / → steers heading · Space or Lock Course confirms bearing.',
    about: 'A tribute to twelfth-century magnetic needle compasses and brass binnacles.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const pick = () => {
            if (mode === 'b') {
                const deg = Math.floor(rng() * 24) * 15;
                return { label: `${String(deg).padStart(3, '0')}°`, deg };
            }
            const [name, deg] = BEARINGS[Math.floor(rng() * BEARINGS.length)];
            return { label: `${name} (${String(deg).padStart(3, '0')}°)`, deg };
        };
        return {
            heading: 0, target: pick(), round: 1, maxRounds: 8, score: 0, over: false,
            message: 'Steer to the ordered magnetic heading!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Leg ${Math.min(this.round, this.maxRounds)}/${this.maxRounds}`; },
            steer(dir) { if (!this.over) this.heading = (this.heading + dir * 15 + 360) % 360; },
            lock() {
                if (this.over) return 0;
                let diff = Math.abs(this.heading - this.target.deg);
                if (diff > 180) diff = 360 - diff;
                const pts = diff === 0 ? 250 : diff <= 15 ? 160 : diff <= 30 ? 80 : 10;
                this.score += pts;
                this.message = diff === 0 ? `DEAD ON ${this.target.label}! +250` : `Off by ${diff}° (+${pts})`;
                this.round++;
                if (this.round > this.maxRounds) { this.over = true; this.message = `Voyage complete! Score ${this.score}`; }
                else this.target = pick();
                return pts;
            },
            act() { this.lock(); },
            tick() {},
            draw(ctx, w, h) {
                ctx.fillStyle = '#040d14'; ctx.fillRect(0, 0, w, h);
                const cx = w / 2, cy = h / 2, r = 126;
                // brass outer ring
                ctx.fillStyle = '#926f2b'; ctx.beginPath(); ctx.arc(cx, cy, r + 14, 0, Math.PI * 2); ctx.fill();
                ctx.fillStyle = '#0c2234'; ctx.beginPath(); ctx.arc(cx, cy, r, 0, Math.PI * 2); ctx.fill();
                // cardinal ticks
                ctx.strokeStyle = '#d4a64a'; ctx.lineWidth = 2;
                for (let i = 0; i < 24; i++) {
                    const a = (i * 15 - 90) * Math.PI / 180;
                    const len = i % 6 === 0 ? 18 : 8;
                    ctx.beginPath();
                    ctx.moveTo(cx + Math.cos(a) * (r - len), cy + Math.sin(a) * (r - len));
                    ctx.lineTo(cx + Math.cos(a) * r, cy + Math.sin(a) * r);
                    ctx.stroke();
                }
                ctx.fillStyle = '#fde68a'; ctx.font = 'bold 18px ui-monospace, monospace'; ctx.textAlign = 'center';
                ctx.fillText('N', cx, cy - r + 36);
                ctx.fillText('S', cx, cy + r - 24);
                ctx.fillText('E', cx + r - 28, cy + 6);
                ctx.fillText('W', cx - r + 28, cy + 6);
                // heading needle
                const na = (this.heading - 90) * Math.PI / 180;
                ctx.strokeStyle = '#ef4444'; ctx.lineWidth = 6;
                ctx.beginPath(); ctx.moveTo(cx, cy); ctx.lineTo(cx + Math.cos(na) * (r - 26), cy + Math.sin(na) * (r - 26)); ctx.stroke();
                ctx.strokeStyle = '#e2e8f0'; ctx.lineWidth = 5;
                ctx.beginPath(); ctx.moveTo(cx, cy); ctx.lineTo(cx - Math.cos(na) * 42, cy - Math.sin(na) * 42); ctx.stroke();
                ctx.fillStyle = '#d4a64a'; ctx.beginPath(); ctx.arc(cx, cy, 10, 0, Math.PI * 2); ctx.fill();
                // ordered readout
                ctx.fillStyle = '#7dd3fc'; ctx.font = 'bold 14px ui-monospace, monospace';
                ctx.fillText(`ORDER: ${this.over ? 'DOCKED' : this.target.label} · HDG ${String(this.heading).padStart(3, '0')}°`, cx, 26);
            },
            mountControls(container, { onChange, beep }) {
                const row = document.createElement('div'); row.className = 'nv-controls';
                const l = document.createElement('button'); l.type = 'button'; l.className = 'nv-btn'; l.textContent = '◀ −15°';
                l.addEventListener('click', () => { this.steer(-1); beep(460, 0.03); });
                const r = document.createElement('button'); r.type = 'button'; r.className = 'nv-btn'; r.textContent = '+15° ▶';
                r.addEventListener('click', () => { this.steer(1); beep(520, 0.03); });
                const ok = document.createElement('button'); ok.type = 'button'; ok.className = 'nv-btn primary'; ok.textContent = 'Lock Course';
                ok.addEventListener('click', () => { this.lock(); beep(820, 0.05); onChange(); });
                row.append(l, ok, r); container.appendChild(row);
            },
        };
    },
};
