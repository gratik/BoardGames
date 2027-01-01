// Spiro Gear (#281): Interactive hypotrochoid mathematical spiral plotter.
export const GAME = {
    id: 'spiro-gear',
    name: 'Spiro Gear',
    like: { name: 'Spirograph', year: 1965 },
    tagline: 'Tune inner and outer gear teeth to spin luminous hypotrochoid ribbons across the slate!',
    games: { a: 'Rose Curve', b: 'Star Mesh' },
    how: [
        'Adjust Outer Ring (R), Inner Gear (r), and Pen Offset (d) sliders.',
        'Watch the neon curve weave new geometric petals instantaneously.',
        'Press Stamp Pattern to save your gear ratio and boost your Studio score!',
    ],
    controls: 'Drag R, r, and d sliders · click Stamp Pattern.',
    about: 'A digital drafting tribute to Denys Fisher’s 1965 Spirograph gears.',
    create({ mode = 'a' } = {}) {
        return {
            R: mode === 'b' ? 115 : 108,
            r: mode === 'b' ? 42 : 36,
            d: mode === 'b' ? 76 : 64,
            hue: 315, stamps: 0, score: 0, over: false,
            message: 'Dial the gears and stamp your favourite spiral!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Prints ${this.stamps}`; },
            stamp() { this.stamps++; this.score += 100; this.hue = (this.hue + 47) % 360; this.message = `Stamped design #${this.stamps}! +100`; },
            tick() {},
            draw(ctx, w, h) {
                ctx.fillStyle = '#090510'; ctx.fillRect(0, 0, w, h);
                const cx = w / 2, cy = h / 2;
                ctx.strokeStyle = `hsl(${this.hue}, 90%, 68%)`;
                ctx.lineWidth = 1.8;
                ctx.beginPath();
                const steps = 1600;
                for (let i = 0; i <= steps; i++) {
                    const t = (i / steps) * Math.PI * 2 * 18;
                    const x = cx + (this.R - this.r) * Math.cos(t) + this.d * Math.cos(((this.R - this.r) / this.r) * t);
                    const y = cy + (this.R - this.r) * Math.sin(t) - this.d * Math.sin(((this.R - this.r) / this.r) * t);
                    if (i === 0) ctx.moveTo(x, y); else ctx.lineTo(x, y);
                }
                ctx.stroke();
            },
            mountControls(container, { onChange, beep }) {
                const row = document.createElement('div'); row.className = 'st-row';
                const mk = (lbl, min, max, key) => {
                    const l = document.createElement('label'); l.className = 'st-slider';
                    l.innerHTML = `${lbl} <input type="range" min="${min}" max="${max}" value="${this[key]}">`;
                    const inp = l.querySelector('input');
                    inp.addEventListener('input', () => { this[key] = Number(inp.value); });
                    return l;
                };
                const btn = document.createElement('button'); btn.type = 'button'; btn.className = 'st-btn primary'; btn.textContent = 'Stamp';
                btn.addEventListener('click', () => { this.stamp(); beep(780, 0.05); onChange(); });
                row.append(mk('R', 70, 130, 'R'), mk('r', 18, 70, 'r'), mk('d', 20, 100, 'd'), btn);
                container.appendChild(row);
            },
        };
    },
};
