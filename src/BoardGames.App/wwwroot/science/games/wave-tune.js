// Wave Tune (#243): CRT oscilloscope sine-wave frequency & amplitude matcher.
export const GAME = {
    id: 'wave-tune',
    name: 'Scope Tuner',
    like: { name: 'Cathode-Ray Oscilloscope', year: 1931 },
    tagline: 'Tune Frequency and Amplitude dials until your green trace locks onto the target wave!',
    games: { a: '5 Waves', b: 'Fine Tune' },
    how: [
        'Amber dashed trace is the target signal; bright green trace is your generator.',
        'Adjust Frequency (cycles) and Amplitude (height) sliders until both traces overlap.',
        'Press Lock Trace when matched for maximum precision bonus!',
    ],
    controls: 'Adjust Freq & Amp sliders · click Lock Trace or press Space.',
    about: 'An electronics-bench homage to classic phosphor cathode-ray oscilloscopes.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const makeTarget = () => ({
            f: 1 + Math.floor(rng() * (mode === 'b' ? 5 : 4)),
            a: 25 + Math.floor(rng() * 5) * 15,
        });
        return {
            target: makeTarget(), f: 2, a: 45, round: 1, total: 5, score: 0, over: false,
            message: 'Align the green wave over the amber dashed target!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Wave ${Math.min(this.round, this.total)}/${this.total}`; },
            get error() { return Math.abs(this.f - this.target.f) * 20 + Math.abs(this.a - this.target.a); },
            lock() {
                if (this.over) return 0;
                const err = this.error;
                const pts = err === 0 ? 300 : err <= 15 ? 180 : Math.max(20, 120 - err);
                this.score += pts;
                this.message = err === 0 ? `PHASE LOCKED! +${pts}` : `Locked (±${err}) +${pts}`;
                this.round++;
                if (this.round > this.total) { this.over = true; this.message = `Calibration complete! Score ${this.score}`; }
                else this.target = makeTarget();
                return pts;
            },
            act() { this.lock(); },
            tick() {},
            draw(ctx, w, h) {
                ctx.fillStyle = '#04120c'; ctx.fillRect(0, 0, w, h);
                ctx.strokeStyle = 'rgba(52,211,153,0.16)'; ctx.lineWidth = 1;
                for (let x = 0; x <= w; x += 48) { ctx.beginPath(); ctx.moveTo(x, 0); ctx.lineTo(x, h); ctx.stroke(); }
                for (let y = 0; y <= h; y += 45) { ctx.beginPath(); ctx.moveTo(0, y); ctx.lineTo(w, y); ctx.stroke(); }
                const mid = h / 2;
                // target wave
                ctx.strokeStyle = '#fbbf24'; ctx.setLineDash([6, 5]); ctx.lineWidth = 3;
                ctx.beginPath();
                for (let x = 0; x <= w; x += 3) {
                    const y = mid - Math.sin((x / w) * Math.PI * 2 * this.target.f) * this.target.a;
                    if (x === 0) ctx.moveTo(x, y); else ctx.lineTo(x, y);
                }
                ctx.stroke(); ctx.setLineDash([]);
                // player wave
                ctx.strokeStyle = '#34d399'; ctx.lineWidth = 3;
                ctx.beginPath();
                for (let x = 0; x <= w; x += 3) {
                    const y = mid - Math.sin((x / w) * Math.PI * 2 * this.f) * this.a;
                    if (x === 0) ctx.moveTo(x, y); else ctx.lineTo(x, y);
                }
                ctx.stroke();
            },
            mountControls(container, { onChange, beep }) {
                const row = document.createElement('div'); row.className = 'sc-controls';
                const fLbl = document.createElement('label'); fLbl.className = 'sc-slider-lbl';
                fLbl.innerHTML = `Freq <input type="range" min="1" max="6" step="1" value="${this.f}">`;
                const fIn = fLbl.querySelector('input'); fIn.addEventListener('input', () => { this.f = Number(fIn.value); });
                const aLbl = document.createElement('label'); aLbl.className = 'sc-slider-lbl';
                aLbl.innerHTML = `Amp <input type="range" min="20" max="110" step="5" value="${this.a}">`;
                const aIn = aLbl.querySelector('input'); aIn.addEventListener('input', () => { this.a = Number(aIn.value); });
                const btn = document.createElement('button'); btn.type = 'button'; btn.className = 'sc-btn primary'; btn.textContent = 'Lock Trace';
                btn.addEventListener('click', () => { const pts = this.lock(); beep(pts >= 180 ? 880 : 420, 0.06); onChange(); });
                row.append(fLbl, aLbl, btn); container.appendChild(row);
            },
        };
    },
};
