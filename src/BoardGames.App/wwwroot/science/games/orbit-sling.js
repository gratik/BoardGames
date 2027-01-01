// Orbit Sling (#240): Slingshot a space probe around a star into the target planet.
export const GAME = {
    id: 'orbit-sling',
    name: 'Orbit Sling',
    like: { name: 'Newtonian Gravity Toy', year: 1687 },
    tagline: 'Slingshot a gleaming probe around the golden star to dock at the ringed target planet!',
    games: { a: 'Single Star', b: 'Strong Well' },
    how: [
        'Tune launch Angle and Power with the sliders below the starfield.',
        'Press Launch Probe (or Space) to bend your trajectory around the star’s gravity.',
        'Hit the glowing teal target planet to score a slingshot dock!',
    ],
    controls: 'Adjust Angle & Power sliders · Launch Probe or Space fires.',
    about: 'A pocket orbital-mechanics toy celebrating Newtonian slingshot physics.',
    create({ mode = 'a' } = {}) {
        const mu = mode === 'b' ? 520000 : 380000;
        const star = { x: 240, y: 185, r: 22 };
        const makeTarget = (lvl) => ({
            x: 345 + (lvl % 2) * 58,
            y: 78 + ((lvl * 53) % 210),
            r: 18,
        });
        return {
            star, mu, level: 1, target: makeTarget(1),
            angle: -38, power: 195,
            probe: null, trail: [],
            score: 0, over: false,
            message: 'Adjust Angle & Power, then press Launch Probe!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Orbit ${this.level}`; },
            launch() {
                const rad = (this.angle * Math.PI) / 180;
                this.probe = { x: 64, y: 240, vx: Math.cos(rad) * this.power, vy: Math.sin(rad) * this.power };
                this.trail = [{ x: this.probe.x, y: this.probe.y }];
                this.message = 'Probe in flight — watching gravity curve…';
            },
            act() { this.launch(); },
            tick(dt) {
                if (!this.probe) return;
                const steps = 4;
                const h = dt / steps;
                for (let s = 0; s < steps; s++) {
                    const dx = this.star.x - this.probe.x;
                    const dy = this.star.y - this.probe.y;
                    const d2 = Math.max(900, dx * dx + dy * dy);
                    const d = Math.sqrt(d2);
                    const acc = this.mu / d2;
                    this.probe.vx += (dx / d) * acc * h;
                    this.probe.vy += (dy / d) * acc * h;
                    this.probe.x += this.probe.vx * h;
                    this.probe.y += this.probe.vy * h;
                    if (d < this.star.r + 5) {
                        this.probe = null; this.message = 'Solar impact! Tweak angle or power and relaunch.'; return;
                    }
                    const tx = this.probe.x - this.target.x, ty = this.probe.y - this.target.y;
                    if (Math.hypot(tx, ty) < this.target.r + 7) {
                        this.probe = null; this.score += 250; this.level++;
                        this.target = makeTarget(this.level);
                        this.message = `DOCKED! +250 — Orbit ${this.level} ready!`;
                        return;
                    }
                }
                this.trail.push({ x: this.probe.x, y: this.probe.y });
                if (this.trail.length > 90) this.trail.shift();
                if (this.probe.x < -30 || this.probe.x > 510 || this.probe.y < -30 || this.probe.y > 390) {
                    this.probe = null; this.message = 'Escaped deep space — adjust and try again!';
                }
            },
            draw(ctx, w, h) {
                ctx.fillStyle = '#040a14'; ctx.fillRect(0, 0, w, h);
                // subtle stars
                ctx.fillStyle = 'rgba(226,232,240,0.45)';
                for (let i = 0; i < 36; i++) ctx.fillRect((i * 73) % w, (i * 41) % h, 2, 2);
                // preview arc
                const rad = (this.angle * Math.PI) / 180;
                ctx.strokeStyle = 'rgba(125,211,252,0.45)'; ctx.setLineDash([4, 4]); ctx.lineWidth = 2;
                ctx.beginPath(); ctx.moveTo(64, 240); ctx.lineTo(64 + Math.cos(rad) * 58, 240 + Math.sin(rad) * 58); ctx.stroke(); ctx.setLineDash([]);
                // trail
                if (this.trail.length > 1) {
                    ctx.strokeStyle = '#38bdf8'; ctx.lineWidth = 2;
                    ctx.beginPath(); this.trail.forEach((p, i) => (i ? ctx.lineTo(p.x, p.y) : ctx.moveTo(p.x, p.y))); ctx.stroke();
                }
                // golden star
                const sg = ctx.createRadialGradient(this.star.x, this.star.y, 4, this.star.x, this.star.y, 42);
                sg.addColorStop(0, '#fef08a'); sg.addColorStop(0.5, '#f59e0b'); sg.addColorStop(1, 'rgba(245,158,11,0)');
                ctx.fillStyle = sg; ctx.beginPath(); ctx.arc(this.star.x, this.star.y, 42, 0, Math.PI * 2); ctx.fill();
                ctx.fillStyle = '#fde047'; ctx.beginPath(); ctx.arc(this.star.x, this.star.y, this.star.r, 0, Math.PI * 2); ctx.fill();
                // target ringed planet
                ctx.strokeStyle = '#99f6e4'; ctx.lineWidth = 3;
                ctx.beginPath(); ctx.ellipse(this.target.x, this.target.y, 28, 8, -0.3, 0, Math.PI * 2); ctx.stroke();
                ctx.fillStyle = '#14b8a6'; ctx.beginPath(); ctx.arc(this.target.x, this.target.y, this.target.r, 0, Math.PI * 2); ctx.fill();
                // launcher pad
                ctx.fillStyle = '#e2e8f0'; ctx.beginPath(); ctx.arc(64, 240, 7, 0, Math.PI * 2); ctx.fill();
                // probe
                if (this.probe) {
                    ctx.fillStyle = '#f8fafc'; ctx.beginPath(); ctx.arc(this.probe.x, this.probe.y, 5, 0, Math.PI * 2); ctx.fill();
                }
            },
            mountControls(container, { onChange, beep }) {
                const row = document.createElement('div'); row.className = 'sc-controls';
                const aLbl = document.createElement('label'); aLbl.className = 'sc-slider-lbl';
                aLbl.innerHTML = `Angle <input type="range" min="-75" max="15" value="${this.angle}">`;
                const aIn = aLbl.querySelector('input');
                aIn.addEventListener('input', () => { this.angle = Number(aIn.value); });
                const pLbl = document.createElement('label'); pLbl.className = 'sc-slider-lbl';
                pLbl.innerHTML = `Power <input type="range" min="120" max="290" value="${this.power}">`;
                const pIn = pLbl.querySelector('input');
                pIn.addEventListener('input', () => { this.power = Number(pIn.value); });
                const btn = document.createElement('button'); btn.type = 'button'; btn.className = 'sc-btn primary'; btn.textContent = 'Launch Probe';
                btn.addEventListener('click', () => { this.launch(); beep(520, 0.06); onChange(); });
                row.append(aLbl, pLbl, btn);
                container.appendChild(row);
            },
        };
    },
};
