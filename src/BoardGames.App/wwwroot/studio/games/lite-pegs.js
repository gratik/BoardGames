// Lite Pegs (#280): Translucent backlit colour peg light-box toy.
const COLORS = ['#f472b6', '#38bdf8', '#facc15', '#4ade80', '#a78bfa', '#fb923c'];

export const GAME = {
    id: 'lite-pegs',
    name: 'Lite Pegs',
    like: { name: 'Lite-Brite', year: 1967 },
    tagline: 'Press translucent glowing pegs into the dark velvet light-box to paint retro neon art!',
    games: { a: '6×6 Box', b: 'Rainbow Mix' },
    how: [
        'Pick a glowing peg colour from the palette bar below the box.',
        'Click any dark peg socket to snap in a lit translucent bulb (click again to clear).',
        'Every lit peg adds brilliance to your gallery score!',
    ],
    controls: 'Pick a colour swatch, then click any socket to place or remove a peg.',
    about: 'A glowing sandbox inspired by the classic 1967 backlit pegboard toy.',
    create({ mode = 'a' } = {}) {
        const pegs = Array(36).fill(null);
        // Seed a cute starter ring so preview & opening look bright!
        [7, 8, 9, 10, 13, 16, 19, 22, 25, 26, 27, 28].forEach((idx, k) => { pegs[idx] = COLORS[k % COLORS.length]; });
        return {
            pegs, color: mode === 'b' ? COLORS[0] : COLORS[1], score: 120, over: false,
            message: 'Select a glowing peg colour and paint the light-box!',
            get litCount() { return this.pegs.filter(Boolean).length; },
            get scoreLabel() { return 'Glow'; },
            get roundLabel() { return `Pegs ${this.litCount}/36`; },
            toggle(i) {
                this.pegs[i] = this.pegs[i] === this.color ? null : this.color;
                this.score = this.litCount * 10;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const pal = document.createElement('div'); pal.className = 'st-row';
                COLORS.forEach((c) => {
                    const b = document.createElement('button'); b.type = 'button';
                    b.style.cssText = `width:28px;height:28px;border-radius:50%;background:${c};border:${this.color === c ? '3px solid #fff' : '2px solid #2e1d47'};cursor:pointer;`;
                    b.addEventListener('click', () => { this.color = c; redraw(); });
                    pal.appendChild(b);
                });
                const g = document.createElement('div'); g.className = 'st-grid';
                g.style.gridTemplateColumns = 'repeat(6, 40px)';
                this.pegs.forEach((col, i) => {
                    const b = document.createElement('button'); b.type = 'button';
                    b.className = 'st-cell is-peg';
                    b.style.width = '40px'; b.style.height = '40px';
                    if (col) {
                        b.style.background = col;
                        b.style.boxShadow = `0 0 12px ${col}`;
                        b.style.borderColor = '#fff';
                    }
                    b.addEventListener('click', () => { this.toggle(i); beep(600, 0.03); onChange(); redraw(); });
                    g.appendChild(b);
                });
                el.append(pal, g);
            },
        };
    },
};
