// Bit Switch (#236): 1970s front-panel 8-bit brass toggle switch trainer.
export const GAME = {
    id: 'binary-flip',
    name: 'Bit Switch',
    like: { name: 'Altair Front Panel', year: 1975 },
    tagline: 'Flip eight glowing brass binary switches to match the target decimal or hex byte!',
    games: { a: 'Decimal', b: 'Hex Byte' },
    how: [
        'Each brass switch carries a binary weight: 128, 64, 32, 16, 8, 4, 2, 1.',
        'Flip switches ON (amber) until their sum matches the target value above!',
        'Clear 5 bytes to complete the lab run.',
    ],
    controls: 'Click any of the 8 bit switches to toggle 0 / 1.',
    about: 'A tactile front-panel tribute to 1975 hobbyist minicomputers.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const hex = mode === 'b';
        const roll = () => 1 + Math.floor(rng() * 254);
        return {
            hex, target: roll(), bits: Array(8).fill(0),
            done: 0, total: 5, score: 0, over: false,
            message: 'Flip switches to match the target byte!',
            get value() { return this.bits.reduce((acc, b, i) => acc + (b << (7 - i)), 0); },
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${this.done}/${this.total}`; },
            toggle(i) {
                if (this.over) return false;
                this.bits[i] ^= 1;
                if (this.value === this.target) {
                    this.score += 150;
                    this.done++;
                    if (this.done >= this.total) {
                        this.over = true; this.message = `All 5 bytes matched! Score ${this.score}`;
                    } else {
                        this.target = roll(); this.bits.fill(0);
                        this.message = 'MATCH! Next byte loaded!';
                    }
                    return true;
                }
                return false;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const d = document.createElement('div'); d.className = 'ci-display';
                d.textContent = this.hex ? `TARGET: 0x${this.target.toString(16).toUpperCase().padStart(2, '0')}` : `TARGET: ${this.target}`;
                const sub = document.createElement('div'); sub.className = 'ci-sub';
                sub.textContent = this.hex ? `CURRENT: 0x${this.value.toString(16).toUpperCase().padStart(2, '0')} (${this.value})` : `CURRENT: ${this.value}`;
                const row = document.createElement('div'); row.className = 'ci-row';
                this.bits.forEach((b, i) => {
                    const btn = document.createElement('button');
                    btn.type = 'button'; btn.className = `ci-bit${b ? ' is-on' : ''}`;
                    btn.innerHTML = `${b}<br><small style="font-size:0.65rem">${1 << (7 - i)}</small>`;
                    btn.addEventListener('click', () => {
                        const hit = this.toggle(i);
                        beep(hit ? 880 : 480, 0.04);
                        onChange(); redraw();
                    });
                    row.appendChild(btn);
                });
                el.append(d, sub, row);
            },
        };
    },
};
